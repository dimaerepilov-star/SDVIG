using System;
using UnityEngine;

namespace Sdvig.Yard
{
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class YardWalk : MonoBehaviour
    {
        [Serializable]
        public sealed class Section
        {
            public GameObject root;
            public Renderer original, works;
            public Vector3 boxPosition;
            public Quaternion boxRotation;
            public Equipment[] stations;
            GameObject lowerCase;
            BoxCollider drums;

            internal bool DemoCleared=>lowerCase && !lowerCase.activeSelf && drums && drums.size.z<1.2f;
            internal void ShowDemo(bool show)
            {
                if(!lowerCase || !drums)
                {
                    // The two old prefabs share the x/z from the serialized case anchor.
                    // Locate the lower one once, including the inactive mirrored yard.
                    var below=new Vector3(boxPosition.x,0,boxPosition.z);
                    foreach(var part in root.GetComponentsInChildren<Transform>(true))
                        if((part.position-below).sqrMagnitude<.0001f){lowerCase=part.gameObject;break;}
                    var center=new Vector3(Mathf.Sign(boxPosition.x)*4.05f,.46f,19.08f);
                    foreach(var box in root.GetComponentsInChildren<BoxCollider>(true))
                        if((box.transform.position-center).sqrMagnitude<.0001f){drums=box;break;}
                }
                // Hide the entire demo plant, including its colliders and audio.
                // The sector still clones the individual equipment anchors.
                stations[0].anchor.parent.parent.gameObject.SetActive(show);
                if(lowerCase)lowerCase.SetActive(show);
                if(drums)
                {
                    drums.center=Vector3.forward*(show?0:.4f);
                    drums.size=new Vector3(1.38f,.92f,show?1.98f:1.18f);
                }
            }
        }

        public Camera view;
        public YardWorker worker;
        public YardHands hands;
        public YardCase supply;
        public Section east,west;
        public bool West => west.root.activeSelf;
        public int Seed => West ? 17005 : 17002;
        Section Current => West ? west : east;
        public Renderer originalGate => Current.original;
        public Renderer worksGate => Current.works;
        int soloSeed;
        internal bool Examine { get; set; }
        internal bool Filming { get; set; }
        internal Vector3 PlayerPosition => Following?worker.transform.position:transform.position;
        internal float Facing => heading;
        internal bool OrderTest { get; set; }
        internal bool ShowOrders => !paused && !help && !AtCase && !Filming && (!Reviewing || OrderTest);
        internal bool ShowPrompt => Time.unscaledTime>=outfitUntil;
        bool AtCase => ServiceVisible && supply.Near(PlayerPosition);
        internal bool ServiceVisible {get;private set;}=true;
        internal void ShowServiceCase(bool show)
        {
            if(ServiceVisible==show)return;
            if(!show)supply.CancelInspection();
            ServiceVisible=show;
            supply.gameObject.SetActive(show);
            east.ShowDemo(show);west.ShowDemo(show);
        }
        public bool Eyes { get; private set; }
        public Font lettering;
        public bool Following { get; private set; }
        public bool Reviewing { get; private set; }
        CharacterController observer;
        YardCoop coop;
        internal bool Muted => muted;
        internal YardMix Mix {get; private set;}
        Vector3 start;
        Quaternion startFacing;
        float heading, pitch, fall, followDistance;
        bool help, paused, muted;
        float hintUntil;
        string outfitHint;
        float outfitUntil;
        AudioSource[] sounds;
        GUIStyle title, row, key;
        Vector3 lastObserver;
        float lastHeading, lastPitch;

        internal bool AutomatedInput {get;private set;}

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            AutomatedInput = YardCoop.IsAutomatedInput(args);
            observer = GetComponent<CharacterController>();
            StartOrders();
            coop = GetComponent<YardCoop>();
            start = transform.position;
            startFacing = view.transform.rotation;
            heading = startFacing.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, startFacing.eulerAngles.x);
            Application.targetFrameRate = 120;
            sounds = FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            Mix=new YardMix();
            muted=Mix.Silent;
            if(muted)foreach(var a in sounds)if(a)a.mute=true;
            hintUntil = Time.unscaledTime + 8f;
            if (Array.IndexOf(args, "-yardProof") >= 0)
            {
                Reviewing = true;
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                gameObject.AddComponent<YardProof>();
            }
            else Capture(true);
        }

        // Automated clients retain the same intent without touching the desktop cursor.
        internal bool CaptureRequested => !paused;

        internal void Capture(bool on)
        {
            paused = !on;
            if (AutomatedInput) return;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        internal void NetworkMode(bool active,bool capture=true)
        {
            help = false;
            if(!active)ShowServiceCase(true);
            if (active) soloSeed=Seed;
            else SelectLayout(soloSeed);
            observer.enabled = !active && !Following;
            worker.gameObject.SetActive(!active);
            hands.Show(false);
            supply.NetworkMode(active);
            followDistance = 3.45f;
            if (!active)
            {
                hintUntil = Time.unscaledTime+6f;
                PositionCamera();
            }
            Capture(capture);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Reviewing && (!coop || !coop.Active)) Capture(false);
        }

        void OnDisable()
        {
            if (!Reviewing) Capture(false);
        }

        public void SwitchView()
        {
            hintUntil = 0;
            Eyes = false;
            Following = !Following;
            if (Following)
            {
                lastObserver = transform.position;
                lastHeading = heading;
                lastPitch = pitch;
                observer.enabled = false;
                worker.TakeControl();
                // Keep the player's direction when taking over. The worker starts facing us.
                pitch = Mathf.Clamp(pitch, 9f, 27f);
                followDistance = 3.45f;
                worker.transform.rotation = Quaternion.Euler(0,heading,0);
            }
            else
            {
                heading = lastHeading;
                pitch = lastPitch;
                transform.position = ReturnPosition();
                observer.enabled = true;
                fall = 0;
            }
            PositionCamera();
        }

        // The case and its stock are shared. Switch only scenery, props, lights and collisions.
        internal void SelectLayout(int seed)
        {
            if (seed==Seed) return;
            bool works=worksGate.enabled;
            Current.root.SetActive(false);
            var next=seed==17005 ? west : east;
            next.root.SetActive(true);
            supply.transform.SetPositionAndRotation(next.boxPosition,next.boxRotation);
            SetArt(works);
            Physics.SyncTransforms();
        }

        internal void ChangeLayout()
        {
            observer.enabled=false;
            worker.Motor.enabled=false;
            SelectLayout(West?17002:17005);
            transform.position=lastObserver=start;
            heading=lastHeading=startFacing.eulerAngles.y;
            lastPitch=Mathf.DeltaAngle(0f,startFacing.eulerAngles.x);
            pitch=Following?(Eyes?0:10):lastPitch;
            fall=0;
            followDistance=3.45f;
            worker.Restart(West,Following);
            if (coop) coop.LocalLayout(West);
            worker.Motor.enabled=true;
            observer.enabled=!Following;
            supply.CancelInspection();
            PositionCamera();
            hintUntil=0;
            outfitHint=West?"17005   Склад слева":"17002   Склад справа";
            outfitUntil=Time.unscaledTime+2.6f;
        }

        public void SwitchEyes()
        {
            if (!Following) SwitchView();
            Eyes = !Eyes;
            pitch = Eyes ? 0f : Mathf.Clamp(pitch,9f,27f);
            PositionCamera();
        }

        Vector3 ReturnPosition()
        {
            // The player can leave the worker standing on the original observation point.
            Vector3 offset = lastObserver - worker.transform.position;
            float clear = observer.radius + worker.Motor.radius + .08f;
            if (Mathf.Abs(offset.y) > observer.height || Vector3.ProjectOnPlane(offset,Vector3.up).sqrMagnitude > clear*clear)
                return lastObserver;
            for (int i=0; i<12; ++i)
            {
                var shift = Quaternion.Euler(0,lastHeading + 30*i,0) * Vector3.back * 1.1f;
                Vector3 p = lastObserver + shift;
                if ((p-worker.transform.position).sqrMagnitude < clear*clear) continue;
                if (Physics.Linecast(lastObserver+Vector3.up,p+Vector3.up,1)) continue;
                if (!Physics.Raycast(p+Vector3.up*.55f,Vector3.down,out var floor,1.1f,1)) continue;
                p = floor.point + Vector3.up*.035f;
                if (!Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.48f,observer.radius,1))
                    return p;
            }
            return start;
        }

        void Update()
        {
            if (AutomatedInput || Reviewing || (coop && (coop.Active || coop.MenuChanged))) return;
            if (coop && (coop.ShowingBoard || !paused) && coop.DispatchInput()) { help=false; return; }
            if (coop && Input.GetKeyDown(KeyCode.F2)) { coop.Open(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) Capture(paused);
            if (Input.GetKeyDown(KeyCode.F1)) ToggleHelp();
            if (Input.GetKeyDown(KeyCode.M)) ToggleSound();
            if (paused)
            {
                if (Input.GetMouseButtonDown(0)) Capture(true);
                return;
            }
            if (coop && Input.GetKeyDown(KeyCode.H)) coop.ToggleHud();
            if (Input.GetKeyDown(KeyCode.V)) SwitchView();
            if (Input.GetKeyDown(KeyCode.C)) SwitchEyes();
            if (Input.GetKeyDown(KeyCode.J)) ChangeClothes(true);
            if (Input.GetKeyDown(KeyCode.B)) ChangeClothes(false);
            if (Input.GetKeyDown(KeyCode.N)) ChangeWorker();
            if (Input.GetKeyDown(KeyCode.F3)) ChangeArt();
            if (Input.GetKeyDown(KeyCode.F4) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt))
                ChangeLayout();
            if (Input.GetKeyDown(KeyCode.E) && AtCase) supply.UseSolo();
            if (Input.GetKeyDown(KeyCode.F)) TryGreet();
            if(!supply.Inspecting)
            {
                heading += Input.GetAxisRaw("Mouse X") * 2.15f;
                bool behind = Following && !Eyes;
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.15f, behind ? -20 : -83, behind ? 65 : 83);
            }
            float horizontal = (Input.GetKey(KeyCode.D)?1:0) - (Input.GetKey(KeyCode.A)?1:0);
            float vertical = (Input.GetKey(KeyCode.W)?1:0) - (Input.GetKey(KeyCode.S)?1:0);
            var direction = Quaternion.Euler(0,heading,0) * Vector3.ClampMagnitude(new Vector3(horizontal,0,vertical),1);
            Tick(direction, Input.GetKey(KeyCode.LeftShift), Mathf.Min(Time.deltaTime,.0667f));
        }

        internal void ChangeClothes(bool coat)
        {
            if (coat) worker.Equip(!worker.jacket.enabled,worker.backpack.enabled);
            else worker.Equip(worker.jacket.enabled,!worker.backpack.enabled);
            outfitHint = coat ? (worker.jacket.enabled ? "Куртка надета" : "Куртка снята")
                              : (worker.backpack.enabled ? "Рюкзак надет" : "Рюкзак снят");
            outfitUntil = Time.unscaledTime+1.6f;
        }

        internal void ChangeWorker()
        {
            worker.SetForeman(!worker.IsForeman);
            outfitHint=worker.IsForeman?"Мастер участка":"Рабочий";
            outfitUntil=Time.unscaledTime+1.6f;
        }

        public void SetArt(bool works)
        {
            originalGate.enabled=!works;
            worksGate.enabled=works;
            supply.SetMetal(works);
        }

        internal void ChangeArt() => SetArt(!worksGate.enabled);

        public bool TryGreet()
        {
            if (!Following && !CanGreet()) return false;
            worker.Greet();
            return true;
        }

        bool CanGreet()
        {
            var face = worker.transform.position + Vector3.up*1.52f;
            var eye = view.transform.position;
            return (face-eye).sqrMagnitude < 16f &&
                   !Physics.Linecast(eye,face,1,QueryTriggerInteraction.Ignore);
        }

        public void Tick(Vector3 direction, bool fast, float dt)
        {
            if (Following)
            {
                worker.Step(direction*(fast?4.7f:1.75f),view.transform.position,dt);
                return;
            }
            if (observer.isGrounded || fall > -1f) fall = -2.4f;
            else fall = Mathf.Max(fall - 18f*dt,-25f);
            observer.Move((direction*(fast ? 6.1f : 3.75f)+Vector3.up*fall)*dt);
            worker.Patrol(transform.position,dt);
        }

        void LateUpdate()
        {
            if (!Reviewing && (!coop || !coop.Playing && !coop.AtTitle)) PositionCamera();
            if (!coop || !coop.ShowingSite) ShowEquipment();
        }

        public void PositionCamera()
        {
            Quaternion turn = Quaternion.Euler(pitch, heading, 0);
            bool visible=!Following;
            if (!Following || Eyes)
                view.transform.SetPositionAndRotation((Eyes?worker.transform:transform).position+Vector3.up*1.63f,turn);
            else visible=Follow(worker.transform.position,turn)>.72f;
            bool close=supply.Inspect(view,AtCase && !paused,Reviewing?Examine:!AutomatedInput && Input.GetMouseButton(1),worker.jacket.enabled);
            worker.Visible=visible && !close;
            hands.Show(Eyes && !close,worker.Motion,worker.jacket.enabled,cycles:worker.Cycles);
        }

        internal float Follow(Vector3 position, Quaternion turn, bool overShoulder=false)
        {
            var aim = position + Vector3.up*1.35f;
            // Sweep the full offset from the character, including the shoulder on tight stairs.
            Vector3 offset = overShoulder ? new Vector3(.69f,0,-4.05f) : new Vector3(0,0,-3.45f);
            Vector3 back = turn*offset.normalized;
            float distance = offset.magnitude;
            if (Physics.SphereCast(aim,.18f,back,out var wall,distance,1 << 0,QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(.06f, wall.distance-.055f);
            followDistance = Mathf.Min(distance,followDistance + 5.5f * (Filming?Time.deltaTime:Time.unscaledDeltaTime));
            view.transform.SetPositionAndRotation(aim + back*followDistance,turn);
            return followDistance;
        }

        public void Place(Vector3 position, float angle, float elevation)
        {
            observer.enabled = false;
            transform.position = position;
            observer.enabled = !Following;
            heading = angle;
            pitch = elevation;
            fall = 0;
            PositionCamera();
        }

        public void ToggleSound()
        {
            PreviewSound(!muted);
            Mix.Save();
        }

        internal void PreviewSound(bool silent)
        {
            if(muted==silent)return;
            muted=silent;
            Mix.Mute(muted);
            foreach (var source in sounds) if (source) source.mute = muted;
            if (coop) coop.Mute(muted);
        }

        public void ToggleHelp()
        {
            help = !help;
            hintUntil = 0;
        }

        void OnGUI()
        {
            if (AutomatedInput && !Reviewing || Filming || (coop && (coop.Active || coop.ShowingBoard))) return;
            bool hint = !paused && !help && (Reviewing && !OrderTest || !coop) && Time.unscaledTime < hintUntil;
            bool outfit = !paused && !help && Time.unscaledTime < outfitUntil;
            bool inspect = !paused && !help && AtCase;
            if (!paused && !help && !hint && !outfit && !inspect) return;
            title ??= new GUIStyle(GUI.skin.label) { font = lettering, fontSize = 22,
                normal = { textColor = new Color(.97f,.92f,.82f) } };
            row ??= new GUIStyle(title) { fontSize = 16 };
            key ??= new GUIStyle(row) { normal = { textColor = new Color(1f,.84f,.55f) } };
            float scale = Mathf.Min(Mathf.Clamp(Screen.width/1420f,.84f,1.35f), Screen.width/560f, Screen.height/638f);
            var prior = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            if (inspect && supply.Inspecting)
            {
                string text=supply.InspectionPrompt;
                float w=Mathf.Ceil(key.CalcSize(new GUIContent(text)).x)+40;
                float x=(Screen.width/scale-w)/2, y=Screen.height/scale-62;
                Panel(x,y,w,42,1);
                GUI.Label(new Rect(x+18,y+8,w-32,26),text,key);
            }
            else if (inspect)
            {
                float x=(Screen.width/scale-414)/2, y=Screen.height/scale-(supply.Open?103:74);
                Panel(x,y,414,supply.Open?76:46,1f);
                GUI.Label(new Rect(x+18,y+11,388,26),supply.Prompt,key);
                if (supply.Open) GUI.Label(new Rect(x+18,y+40,388,26),supply.Contents,row);
            }
            else if (outfit)
            {
                float x = 26, y = Screen.height/scale - 74;
                float w=key.CalcSize(new GUIContent(outfitHint)).x+38;
                Panel(x,y,w,46,Mathf.Clamp01((outfitUntil-Time.unscaledTime)*4));
                GUI.Label(new Rect(x+17,y+11,w-25,26),outfitHint,key);
            }
            else if (hint)
            {
                float y = Screen.height/scale - 74;
                Panel(26,y,500,46, Mathf.Clamp01((hintUntil-Time.unscaledTime)*3));
                GUI.Label(new Rect(43,y+11,26,26),"V",key);
                GUI.Label(new Rect(67,y+11,93,26),"Рабочий",row);
                GUI.Label(new Rect(159,y+11,34,26),"F2",key);
                GUI.Label(new Rect(193,y+11,74,26),"В сеть",row);
                GUI.Label(new Rect(268,y+11,33,26),"F1",key);
                GUI.Label(new Rect(303,y+11,96,26),"Клавиши",row);
                GUI.Label(new Rect(405,y+11,32,26),"F4",key);
                GUI.Label(new Rect(441,y+11,76,26),"Двор",row);
            }
            else
            {
                Panel(26,26,414,580,1f);
                GUI.Label(new Rect(46,41,362,33),"Двор 17    /    "+Seed,title);
                Line(0,"WASD","Ходьба");
                Line(1,"Shift","Бег");
                Line(2,"Мышь","Осмотреться");
                Line(3,"V",Following ? "Вернуться к наблюдателю" : "Управлять рабочим");
                Line(4,"C",Eyes ? "Вид со спины" : "Вид от первого лица");
                Line(5,"F",Following ? "Помахать рукой" : "Поздороваться вблизи");
                Line(6,"J",worker.jacket.enabled ? "Снять куртку" : "Надеть куртку");
                Line(7,"B",worker.backpack.enabled ? "Снять рюкзак" : "Надеть рюкзак");
                Line(8,"N",worker.IsForeman?"Выбрать рабочего":"Выбрать мастера");
                Line(9,"E  /  Tab","Пульт или ящик  /  Карта");
                Line(10,"ПКМ","Рассмотреть ящик");
                Line(11,"F3","Сменить вид ворот и ящика");
                Line(12,"F4",West?"Двор 17002, вернуться к КПП":"Двор 17005, вернуться к КПП");
                Line(13,"M",muted ? "Включить звук" : "Выключить звук");
                Line(14,"F1",help ? "Скрыть подсказку" : "Показать подсказку");
                Line(15,"F2  /  H","В сеть  /  Панели смены");
                Line(16,"Esc",paused ? "Продолжить игру" : "Освободить курсор");
            }
            GUI.matrix = prior;
            GUI.color = Color.white;
        }

        void Line(int index, string button, string action)
        {
            var y = 81 + index*30;
            GUI.Label(new Rect(46,y,87,27),button,key);
            GUI.Label(new Rect(142,y,274,27),action,row);
        }

        static void Panel(float x, float y, float w, float h, float alpha)
        {
            GUI.color = new Color(.15f,.192f,.17f,.93f*alpha);
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            GUI.color = new Color(1,1,1,alpha);
        }
    }
}

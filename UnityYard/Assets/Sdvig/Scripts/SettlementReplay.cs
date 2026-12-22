#if UNITY_EDITOR || SDVIG_LAB
using System;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed class SettlementReplay : MonoBehaviour
    {
        [Serializable] public sealed class Packet { public int rate; public Cue[] events; }
        [Serializable] public sealed class Cue
        {
            public int tick, magazine, reserve;
            public string actor, kind, weapon;
        }

        public Transform playerWeapon, npcWeapon;
        public AudioClip compactShot;
        public bool showAmmo = true;
        readonly float[] kick = new float[2];
        readonly int[] reloadEnd = new int[2], reloadTicks = new int[2];
        ReloadMotion[] motion;
        Vector3 playerHold, npcHold;
        AudioSource[] sources;
        AudioClip open, close, fallback;
        Packet packet;
        int cursor;
        double start;
        string ammo;
        public Transform viewArms;
        ArmPose arms,firstPersonArms;
        public static readonly Vector3 CrouchOffset=new Vector3(0,-.275f,-.04f);
        public bool crouched;
        public bool aiming;
        float stance, aim, playerAim;
        Vector3 standing;
        SkinnedMeshRenderer[] layers;
        Transform[] upper,wrists;
        readonly Transform[] magazines=new Transform[2], empty=new Transform[2];
        readonly Vector3[] releasePoint=new Vector3[2];
        readonly Quaternion[] releaseRotation=new Quaternion[2];
        readonly float[] releaseTime=new float[2];
#if UNITY_EDITOR
        public static Transform CreateRig(CampaignArt art,string[] kit,Transform parent) =>
            new CampaignLibrary(art).Rig(kit,parent,parent.gameObject.layer);
#endif

        void Awake()
        {
            playerHold=playerWeapon.localPosition;
            npcHold=npcWeapon.localPosition;
            for(int i=0;i<2;i++)
            {
                var gun=i==0?playerWeapon:npcWeapon;
                foreach(Transform child in gun)
                    if(child.name=="4/magazine")magazines[i]=child;
                var clone=empty[i]=Instantiate(magazines[i],transform,true);
                clone.name="PMX empty";
                clone.gameObject.SetActive(false);
            }
            motion=new[]{new ReloadMotion(playerWeapon,null,default,null),new ReloadMotion(npcWeapon,null,default,null)};
            var actor=npcWeapon.parent;
            standing=actor.localPosition;
            layers=actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            arms=new ArmPose(actor);
            firstPersonArms=new ArmPose(viewArms);
            upper=new[]{actor.Find("Root/LeftArm"),actor.Find("Root/RightArm"),
                viewArms.Find("Root/LeftArm"),viewArms.Find("Root/RightArm")};
            wrists=new Transform[upper.Length];
            for(int i=0;i<upper.Length;i++)
            {
                var wrist=wrists[i]=upper[i].GetChild(0).GetChild(0);
                foreach(Transform digit in wrist)
                {
                    float side=i%2==0?1:-1;
                    bool thumb=digit.name.Contains("Thumb");
                    bool index=i%2==1 && digit.name.Contains("Index");
                    digit.localRotation=thumb?Quaternion.Euler(i%2==0?-25:12,0,side*21):Quaternion.Euler(0,0,side*(index?3:i%2==0?42:49));
                    digit.GetChild(0).localRotation=Quaternion.Euler(0,0,side*(thumb?8:index?33:i%2==0?68:78));
                    digit.GetChild(0).GetChild(0).localRotation=Quaternion.Euler(0,0,side*(index?28:40));
                }
            }
            sources = new[]{playerWeapon.gameObject.AddComponent<AudioSource>(), npcWeapon.gameObject.AddComponent<AudioSource>()};
            sources[1].spatialBlend = 1;
            sources[1].rolloffMode = AudioRolloffMode.Linear;
            sources[1].maxDistance = 200;
            open = Resources.Load<AudioClip>("Range/Open");
            close = Resources.Load<AudioClip>("Range/Close");
            fallback = Resources.Load<AudioClip>("Range/First");
        }

        public int PlayedEventCount => cursor;
        public bool IsComplete => packet != null && cursor == packet.events.Length;

        public bool StartReplay()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath,
                Application.isEditor ? "../../artifacts/Lab201/events.json" : "../events.json"));
            try
            {
                var next = JsonUtility.FromJson<Packet>(File.ReadAllText(path));
                if (next == null || next.rate != 30 || next.events == null || next.events.Length == 0)
                    throw new InvalidDataException("Expected 30 Hz recording with events");
                int last = -1;
                foreach (var e in next.events)
                {
                    if (e == null || e.tick < 0 || e.tick < last || (e.actor != "player" && e.actor != "npc") ||
                        (e.kind != "shot" && e.kind != "reloadStart" && e.kind != "reloadEnd") ||
                        string.IsNullOrWhiteSpace(e.weapon) || e.magazine < 0 || e.reserve < 0)
                        throw new InvalidDataException("Invalid event after tick " + last);
                    last = e.tick;
                }
                packet = next;
                start = Time.timeAsDouble;
                cursor = 0;
                ammo = null;
                for (int i=0;i<2;i++)
                {
                    sources[i].Stop();
                    empty[i].gameObject.SetActive(false);
                    magazines[i].gameObject.SetActive(true);
                    kick[i]=reloadEnd[i]=reloadTicks[i]=0;
                    motion[i].Advance(0,0,0,true,true);
                }
            }
            catch (Exception ex) { Debug.LogWarning("Settlement replay: "+path+" — "+ex.Message); return false; }
            return true;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8)) StartReplay();
            if (Input.GetKeyDown(KeyCode.F9)) crouched=!crouched;
            if (Input.GetKeyDown(KeyCode.F10)) aiming=!aiming;
            if (packet == null) return;
            double tick = (Time.timeAsDouble-start)*packet.rate;
            while (cursor < packet.events.Length && packet.events[cursor].tick <= tick)
            {
                var e = packet.events[cursor++];
                int i = e.actor == "player" ? 0 : 1;
                AudioClip sound;
                if (e.kind == "shot")
                {
                    kick[i]=1;
                    sound=e.weapon=="compact" && compactShot ? compactShot : Resources.Load<AudioClip>("Range/"+e.weapon.ToLowerInvariant()+"-First") ?? fallback;
                }
                else
                {
                    if(e.kind=="reloadStart")
                    {
                        var end=Array.FindIndex(packet.events,cursor,x=>x.actor==e.actor && x.kind=="reloadEnd");
                        reloadEnd[i]=end<0 ? e.tick : packet.events[end].tick;
                        reloadTicks[i]=reloadEnd[i]-e.tick;
                        sound=open;
                    }
                    else sound=close;
                }
                // Both actors start on the same tick, often with overlapping tails.
                if (sound) sources[i].PlayOneShot(sound, i==0 ? .245f : .17f);
                if (i==0) ammo=e.magazine+" / "+e.reserve;
            }
            for (int i=0;i<2;i++)
            {
                var model=i==0 ? playerWeapon : npcWeapon;
                motion[i].Advance((float)(reloadEnd[i]-tick)/packet.rate,(float)reloadTicks[i]/packet.rate,0,true,true);
                if(i==0)
                {
                    model.SetLocalPositionAndRotation(playerHold,Quaternion.Euler(0,-90,0));
                    motion[i].Apply(0,0,0);
                }
                else motion[i].Observe(npcHold,0);
                kick[i]=Mathf.MoveTowards(kick[i],0,Time.deltaTime*7);
            }
        }

        void ChangeMagazine(int i,Transform gun)
        {
            var mag=magazines[i];
            var old=empty[i];
            float phase=motion[i].Phase;
            // Transfer the outgoing mesh into world space before the hand goes to the belt.
            if(phase>=.345f && phase<.47f && !old.gameObject.activeSelf && gun.gameObject.activeInHierarchy)
            {
                releaseTime[i]=Time.time;
                releasePoint[i]=mag.position;
                releaseRotation[i]=mag.rotation;
                old.gameObject.SetActive(true);
            }
            mag.gameObject.SetActive(phase<.345f || phase>=.47f);
            if(!old.gameObject.activeSelf)return;
            float dt=Time.time-releaseTime[i];
            Vector3 p=releasePoint[i]+new Vector3(i==0?-.19f:.19f,-.42f,-.13f)*dt+Physics.gravity*(.5f*dt*dt);
            if(p.y<.10f){old.gameObject.SetActive(false);return;}
            old.SetPositionAndRotation(p,releaseRotation[i]*Quaternion.Euler(0,0,dt*153));
        }

        void LateUpdate()
        {
            bool raised=aiming || (packet!=null && !IsComplete);
            aim=Mathf.MoveTowards(aim,raised?1:0,Time.deltaTime*3);
            playerAim=Mathf.MoveTowards(playerAim,raised || Input.GetMouseButton(1)?1:0,Time.deltaTime*3);
            float t=Mathf.SmoothStep(0,1,aim);
            float sight=Mathf.SmoothStep(0,1,playerAim);
            for(int i=0;i<2;i++)
            {
                var gun=i==0?playerWeapon:npcWeapon;
                float lift=i==0?sight:t;
                var low=i==0?new Vector3(.14f,-.21f,.47f):new Vector3(.052f,1.176f,.478f);
                var high=i==0?new Vector3(0,-.118f,.535f):new Vector3(.101f,1.555f,.485f);
                var ready=Quaternion.Euler(i==0?11:21,i==0?-12:-29,0);
                var pose=Quaternion.Slerp(ready,Quaternion.Euler(0,i==0?0:-11,0),lift)*Quaternion.Euler(0,-90,0);
                float reload=motion[i].Weight;
                gun.localPosition=Vector3.Lerp(Vector3.Lerp(low,high,lift),gun.localPosition,reload);
                gun.localRotation=Quaternion.AngleAxis(-7*kick[i],Vector3.right)*Quaternion.Slerp(pose,gun.localRotation,reload);
                ChangeMagazine(i,gun);
            }
            stance=Mathf.MoveTowards(stance,crouched?1:0,Time.deltaTime*2);
            float blend=Mathf.SmoothStep(0,1,stance);
            npcWeapon.parent.localPosition=standing+CrouchOffset*blend;
            foreach(var layer in layers)
            {
                layer.SetBlendShapeWeight(0,100*blend);
                layer.SetBlendShapeWeight(1,100*t*(1-motion[1].Weight));
            }
            upper[0].localPosition=new Vector3(-.197f,1.457f,.035f+.042f*t);
            foreach(var arm in upper)
            {
                arm.localRotation=Quaternion.identity;
                arm.GetChild(0).localRotation=Quaternion.identity;
            }
            // Palm across the underside, with the wrist on the shooter's left.
            var support=new Vector3(.735f,-.065f,.52f);
            var grip=new Vector3(-1.97f,-.425f,-.21f);
            arms.Hold(npcWeapon,reloading:motion[1],support:support,grip:grip,aim:t);
            viewArms.gameObject.SetActive(playerWeapon.gameObject.activeSelf);
            firstPersonArms.Hold(playerWeapon,firstPerson:true,reloading:motion[0],support:support,grip:grip,aim:sight*.34f);
            for(int i=0;i<wrists.Length;i++)
            {
                var weapon=i<2?npcWeapon:playerWeapon;
                float reload=motion[i<2?1:0].Weight;
                var supportPose=Quaternion.Euler(0,90*(1-reload),Mathf.Lerp(76,8,reload))*Quaternion.Euler(-90,0,0);
                wrists[i].rotation=weapon.rotation*Quaternion.Euler(0,90,0)*
                    (i%2==0?supportPose:Quaternion.Euler(-84,0,0));
            }
        }

        GUIStyle ammoStyle;
        void OnGUI()
        {
            if (showAmmo && ammo!=null)
            {
                ammoStyle ??= new GUIStyle(GUI.skin.label) { fontSize=26,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleRight };
                GUI.Label(new Rect(Screen.width-140,Screen.height-62,112,40),ammo,ammoStyle);
            }
        }
    }
}
#endif



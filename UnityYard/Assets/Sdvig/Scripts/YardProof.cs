using System.Collections;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    // Activated only by the local smoke-test command. Exercise the same movement as the player.
    public sealed partial class YardProof : MonoBehaviour
    {
        YardWalk walk;
        string folder;
        int errors;
        IEnumerator Start()
        {
            walk=GetComponent<YardWalk>();
            walk.worker.SetForeman(false);
            walk.SetArt(true);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-yardFilm")>=0)
            {
                yield return Film();
                Application.Quit(errors==0?0:1);
                yield break;
            }
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"..","YardProof"));
            Directory.CreateDirectory(folder);
            var args=System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args,"-yardOrderFilm")>=0)
            {
                yield return ShiftFilm();
                Application.Quit(errors==0?0:1);
                yield break;
            }
            if (System.Array.IndexOf(args,"-yardOrders")>=0)
            {
                yield return OrderCheck();
                Application.Quit(errors==0?0:1);
                yield break;
            }
            if (System.Array.IndexOf(args,"-yardStations")>=0)
            {
                yield return StationCheck();
                Application.Quit(errors==0?0:1);
                yield break;
            }
            int compare=System.Array.IndexOf(args,"-yardCompare");
            if (compare>=0 && compare+1<args.Length)
            {
                yield return CompareRoutes(args[compare+1],System.Array.IndexOf(args,"-yardMeasure")>=0);
                Application.Quit(errors==0?0:1);
                yield break;
            }
            Application.targetFrameRate=60;
            for (int k=0;k<12;k++) yield return null;
            var actor=walk.worker;
            var skin=actor.skin;
            Check(skin && skin.bones.Length>=18, "worker skin");
            Check(actor.jacket.enabled && actor.backpack.enabled &&
                System.Array.Exists(actor.backpack.bones,b=>b && b.name.EndsWith("Spine1") && System.Array.IndexOf(skin.bones,b)>=0) &&
                System.Array.Exists(actor.jacket.bones,b=>b && b.name.EndsWith("LeftForeArm") && System.Array.IndexOf(skin.bones,b)>=0),
                "jacket and backpack share the original skeleton");
            Check(actor.body.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.idle"),"idle animation");
            Check(!walk.TryGreet(),"greeting needs a nearby worker");
            yield return Shot("arrival");
            walk.ToggleHelp();
            yield return Shot("help");
            walk.ToggleHelp();
            walk.ToggleSound();
            var sources=FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            Check(sources.Length==7 && System.Array.TrueForAll(sources,s=>s.mute && s.clip),"mute sound");
            walk.ToggleSound();
            Check(System.Array.TrueForAll(sources,s=>!s.mute),"restore sound");
            yield return Shot("yard");
            var point=actor.transform.position;
            walk.Place(new Vector3(1,0.04f,3.7f),5,12);
            Check(walk.TryGreet(),"greeting in reach");
            var hand=System.Array.Find(skin.bones,b=>b && b.name.EndsWith("RightHand"));
            var initialHand=hand?hand.position:Vector3.zero;
            for(int k=0;k<42;k++){walk.Tick(Vector3.zero,false,1f/60f);yield return null;}
            Check(actor.Motion=="wave" && hand && (hand.position-initialHand).sqrMagnitude>.02f, "wave changes pose");
            yield return Shot("greeting");
            var controller=actor.body.runtimeAnimatorController;
            var initialModel=actor.IsForeman;
            walk.ChangeWorker();
            Check(actor.IsForeman!=initialModel && actor.foreman.enabled!=actor.skin.enabled &&
                actor.foreman.sharedMesh!=actor.skin.sharedMesh && actor.body.runtimeAnimatorController==controller &&
                System.Array.Exists(actor.foreman.bones,b=>b==hand) && actor.Motion=="wave","alternate mesh inherits the active greeting");
            yield return Shot("foreman-wave");
            walk.Place(point-Vector3.forward*.77f,0,9);
            var prior=walk.transform.position;
            walk.SwitchView();
            walk.SwitchView();
            Check(Vector3.Distance(prior,walk.transform.position)<.06f,"nearby view change preserves position");
            walk.SwitchView();
            Check(Vector3.Dot(walk.view.transform.forward,Vector3.forward)>.9f,"follow view retains heading");
            var foot=System.Array.Find(skin.bones,b=>b && b.name.EndsWith("LeftFoot"));
            var initialFoot=actor.transform.InverseTransformPoint(foot.position);
            float swing=0f;
            for (int k=0;k<55;k++)
            {
                walk.Tick(Vector3.forward,false,1f/60f);
                walk.PositionCamera();
                swing=Mathf.Max(swing,(actor.transform.InverseTransformPoint(foot.position)-initialFoot).magnitude);
                yield return null;
            }
            Check(swing>.065f && actor.body.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.walk"),"animated walk cycle");
            Check(actor.foreman.isVisible && System.Array.Exists(actor.foreman.bones,b=>b==foot)
                && actor.body.runtimeAnimatorController==controller,"second body walks on the original bones and controller");
            Check(actor.transform.position.z>point.z+.8f && actor.Motion=="walk","worker movement");
            Check(actor.GetComponent<YardFootsteps>().Steps>0,"footfalls on worker movement");
            yield return Shot("follow");
            walk.ChangeWorker();
            Check(!actor.IsForeman && actor.skin.enabled && actor.Motion=="walk","swap while walking preserves the motion");
            actor.Equip(false,false);
            Check(!actor.backpack.enabled && !actor.jacket.enabled && actor.Visible,"summer workwear");
            yield return Shot("summer");
            actor.Equip(true,false);
            walk.SwitchEyes();
            for(int k=0;k<16;k++) {walk.Tick(Vector3.zero,false,1f/60f); walk.PositionCamera(); yield return null;}
            Check(!actor.Visible && walk.hands.gloves.isVisible && walk.hands.sleeves.enabled &&
                !actor.backpack.enabled && walk.hands.rig.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.idle"),
                "eye camera with gloves and jacket");
            yield return Shot("hands");
            var wrist=System.Array.Find(walk.hands.gloves.bones,b=>b && b.name.EndsWith("RightHand"));
            var before=walk.view.transform.InverseTransformPoint(wrist.position);
            walk.TryGreet();
            for(int k=0;k<43;k++) {walk.Tick(Vector3.zero,false,1f/60f); walk.PositionCamera(); yield return null;}
            Check(walk.hands.rig.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.wave") &&
                walk.view.transform.InverseTransformPoint(wrist.position).y>before.y+.07f,"eye camera animated greeting");
            var handCamera=walk.hands.GetComponent<Camera>();
            var projected=handCamera.WorldToViewportPoint(wrist.position);
            Check(projected.x>.55f && projected.x<.92f && projected.y>.06f && projected.z>0,
                "right wrist inside eye view on greeting");
            yield return Shot("hands-wave");
            actor.Equip(false,true);
            walk.PositionCamera();
            Check(!walk.hands.sleeves.enabled && actor.backpack.enabled,"independent coat and bag");
            yield return Shot("hands-shirt");
            actor.Equip(true,true);
            walk.TryGreet();
            for (int k=0;k<25;k++){walk.Tick(Vector3.forward,true,1f/60f);walk.PositionCamera();yield return null;}
            Check(actor.Motion=="run" && actor.body.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.run"),"move cancels gesture and starts run");
            Check(walk.hands.rig.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.run") &&
                walk.hands.sleeves.enabled,"eye camera running animation");
            yield return Shot("hands-run");
            walk.SwitchEyes();
            Check(!walk.hands.gameObject.activeSelf && actor.Visible && actor.backpack.enabled &&
                actor.backpack.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.On,"view change restores body and backpack");
            walk.ChangeClothes(false);
            Check(!actor.backpack.enabled && actor.jacket.enabled,"bag key changes only the backpack");
            walk.ChangeClothes(true);
            Check(!actor.backpack.enabled && !actor.jacket.enabled,"jacket key changes only the jacket");
            walk.ChangeClothes(false);
            walk.ChangeClothes(true);
            yield return Shot("gear-feedback");
            walk.ChangeWorker();
            yield return Traverse(Vector3.forward,32.62f-actor.transform.position.z);
            Check(actor.transform.position.z>32.52f,"worker through gate");
            yield return Traverse(Vector3.right,6.14f-actor.transform.position.x);
            yield return Traverse(Vector3.forward,6.54f);
            Check(actor.transform.position.y>2.25f && actor.transform.position.z>38f,"worker reaches landing");
            Check(actor.IsForeman && actor.jacket.enabled && actor.backpack.enabled,"master reaches landing with equipment");
            walk.Place(walk.transform.position,222,15);
            for(int i=0;i<28;i++){ walk.Tick(Vector3.zero,false,1f/60f); walk.PositionCamera(); yield return null; }
            var eye=walk.view.transform.position;
            Check(!Physics.CheckSphere(eye,.045f,1) && !Physics.Linecast(eye,actor.transform.position+Vector3.up*1.35f,1),"camera clear on landing");
            yield return Shot("worker_rail");
            yield return Traverse(Vector3.back,6.9f);
            Check(actor.transform.position.y<.2f && actor.transform.position.z<33.1f,"worker returns to ground");
            walk.SwitchView();
            var box=walk.supply;
            Check(!box.Open && !box.Near(new Vector3(0,.035f,0)) && box.id==17,"closed case out of reach from checkpoint");
            walk.Place(new Vector3(-3.29f,.035f,17.08f),-21f,38f);
            Check(box.Near(transform.position),"service case reachable in front of drums");
            yield return Shot("case-closed");
            var lid=box.cover.rotation;
            var anchor=box.transform.position;
            walk.Examine=true;
            for(int i=0;i<22;i++){walk.PositionCamera();yield return null;}
            Check(box.Inspecting && !box.Open && !actor.Visible && !walk.hands.gameObject.activeSelf,
                "closed case can be examined with a clear view");
            yield return Shot("case-lid");
            var caseView=walk.view.transform.position;
            box.UseSolo();
            yield return CheckReach(true,"reach");
            for(int i=0;i<12;i++){walk.PositionCamera();yield return null;}
            Check(Vector3.Distance(caseView,walk.view.transform.position)<.01f,"opening the lid preserves the close-up");
            Check(box.Open && box.Inspecting && Quaternion.Angle(lid,box.cover.rotation)>96f &&
                !Physics.CheckSphere(walk.view.transform.position,.035f,1),"hinge opens, camera clears drums");
            yield return Shot("case-metal");
            var contents=box.Contents;
            var openLid=box.cover.rotation;
            walk.ChangeArt();
            yield return Shot("case-stock");
            Check(!box.Metal && box.basket.activeInHierarchy && box.Open && box.Contents==contents && anchor==box.transform.position &&
                Quaternion.Angle(openLid,box.cover.rotation)<.1f,"same open lid, world anchor and tray after model replacement");
            actor.Equip(false,actor.backpack.enabled);
            box.UseSolo();
            yield return CheckReach(false,"reach-shirt");
            actor.Equip(true,actor.backpack.enabled);
            Check(box.Inspecting && !box.Open && Vector3.Distance(caseView,walk.view.transform.position)<.01f,
                "closing the case preserves the close-up");
            walk.Examine=false;
            for(int i=0;i<36;i++){walk.PositionCamera();yield return null;}
            Check(!box.Open && !box.Inspecting && Quaternion.Angle(lid,box.cover.rotation)<.1f,"case closes and releases eye camera");
            walk.Place(new Vector3(0,.035f,19),0,-5);
            Check(walk.originalGate.enabled && !walk.worksGate.enabled && !Physics.Raycast(new Vector3(0,1.55f,19),Vector3.forward,15,1),
                "former facade has an open passage");
            yield return Shot("front-stock");
            walk.ChangeArt();
            Check(!walk.originalGate.enabled && walk.worksGate.enabled && box.Metal &&
                !Physics.Raycast(new Vector3(0,1.55f,19),Vector3.forward,15,1),"new facade preserves passage");
            walk.Place(new Vector3(0,.035f,0),0,-5);
            yield return Traverse(Vector3.forward,19);
            yield return Shot("front");
            yield return Traverse(Vector3.forward,16);
            Check(transform.position.z>34.5f,"gate entry");
            yield return Shot("workshop");
            walk.Place(new Vector3(-2.32f,.03f,39.4f),163,-1.7f);
            yield return Shot("inside");
            walk.Place(new Vector3(6.175f,.04f,32.9f),0,1.5f);
            yield return Traverse(Vector3.forward,6.1f);
            Check(transform.position.y>2.25f && transform.position.z>38f, "reach landing");
            walk.Place(transform.position,225,17);
            yield return Shot("landing");
            yield return Traverse(Vector3.back,6.75f);
            Check(transform.position.y<.2f && transform.position.z<33.1f, "return to ground");
            walk.Place(new Vector3(-12.4f,.03f,21.5f),0,0);
            yield return Traverse(Vector3.forward,4.2f);
            Check(transform.position.z<24 && transform.position.z>23,"wall blocks player");
            walk.Place(new Vector3(0,.035f,14.74f),75,2);
            yield return Shot("parking");
            yield return Traverse(Vector3.right,16);
            Check(transform.position.x>15.9f,"walk around truck");
            walk.Place(transform.position,0,0);
            yield return Traverse(Vector3.forward,8.75f);
            Check(transform.position.z>22.4f,"warehouse entrance");
            yield return Shot("depot");
            var truck=GameObject.Find("Truck").transform;
            var approach=-truck.forward;
            var bumperStart=truck.position-approach*4.25f+Vector3.up*.034f;
            walk.Place(bumperStart,41,0);
            yield return Traverse(approach,4.25f);
            var distance=Vector3.Dot(truck.position-transform.position,approach);
            Check(distance>2.65f && distance<3.12f,"truck blocks player at bumper");
            walk.Place(new Vector3(0,.035f,9.1f),194,-3);
            yield return Shot("checkpoint");
            yield return Traverse(Vector3.back,15);
            Check(transform.position.z>-3.54f && transform.position.z< -2.91f,"checkpoint closed");
            walk.Place(new Vector3(23,21,-21),-29,23);
            yield return Shot("overhead");
            yield return WestYard();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-yardBench")>=0)
                yield return MeasureWalk();
            Check(YardSocket.Address("localhost",out var local,out _) && local==YardSocket.Main &&
                YardSocket.Address("http://192.168.3.15:8821/#0123456789ABCDEF",out var host,out var code) &&
                host=="192.168.3.15:8821" && code=="0123456789ABCDEF","local and LAN invitation parsing");
            Check(!YardSocket.Address("https://example.com/",out _,out _) &&
                !YardSocket.Address("http://127.0.0.1:8806/play",out _,out _) &&
                !YardSocket.Address("127.0.0.1:8817/#broken",out _,out _),"reject unsuitable yard addresses");
            var coop=GetComponent<YardCoop>();
            coop.Open();
            Check(coop.Active && !coop.Playing && coop.ServerAddress==YardSocket.Local,"offline connection menu with east preset");
            yield return Shot("network-menu");
            Debug.Log("[Yard17] smoke-test failures = "+errors);
            Application.Quit(errors==0?0:1);
        }

        IEnumerator WestYard()
        {
            var box=walk.supply;
            var before=box.Contents;
            var gate=walk.worksGate;
            var count=FindObjectsByType<Collider>(FindObjectsSortMode.None).Length;
            var bulbs=box.bulbs;
            walk.ChangeLayout();
            Check(GetComponent<YardCoop>().ServerAddress==YardSocket.LocalWest,"west server preset");
            Check(walk.West && !gate.gameObject.activeInHierarchy && walk.worksGate.gameObject.activeInHierarchy &&
                !walk.east.root.activeInHierarchy && walk.west.root.activeInHierarchy && walk.Seed==17005 &&
                FindObjectsByType<Collider>(FindObjectsSortMode.None).Length==159,"west geometry replaces the previous yard");
            Check(walk.supply==box && box.bulbs==bulbs && box.Contents==before && box.transform.position.x>3.7f,
                "west case keeps the original tray on the other side");
            yield return Shot("west-start");
            walk.Place(new Vector3(-23,21,-21),29,23);
            yield return Shot("west-overhead");
            walk.Place(new Vector3(3.47f,.04f,17.35f),18,38);
            Check(box.Near(transform.position),"west case within reach");
            walk.Examine=true;
            for(int i=0;i<25;i++){walk.PositionCamera();yield return null;}
            box.UseSolo();
            yield return CheckReach(true,"west-reach");
            Check(box.Inspecting && box.Open && !Physics.CheckSphere(walk.view.transform.position,.035f,1),
                "west close-up clears the drums");
            yield return Shot("west-box");
            walk.Examine=false;
            box.UseSolo();
            for(int i=0;i<32;i++){walk.PositionCamera();yield return null;}
            walk.Place(new Vector3(0,.035f,14.74f),-65,0);
            yield return Shot("west-truck");
            yield return Traverse(Vector3.left,16);
            yield return Traverse(Vector3.back,1.45f);
            walk.Place(transform.position,0,-11);
            yield return Shot("west-depot");
            yield return Traverse(Vector3.forward,13.77f);
            Check(transform.position.z>27 && transform.position.x< -15.95f,"west warehouse through loading canopy");
            walk.Place(transform.position,-6,-2);
            yield return Shot("west-arch");
            yield return Traverse(Vector3.left,1);
            yield return Traverse(Vector3.forward,8f);
            Check(transform.position.z>35 && transform.position.x< -16.9f,"open rear door to receiving desk");
            yield return Traverse(Vector3.left,4.92f);
            Check(transform.position.x< -21.85f,"reach the receiving desk from warehouse");
            walk.Place(transform.position,-91,4);
            yield return Shot("west-receiving");
            yield return Traverse(Vector3.back,1.18f);
            yield return Traverse(Vector3.left,1.26f);
            walk.Place(transform.position,180,-5);
            yield return Shot("west-egress");
            yield return Traverse(Vector3.back,13.74f);
            Check(transform.position.z<20.35f && transform.position.x< -23,"west service exit reaches the yard");
            yield return Traverse(Vector3.back,5.46f);
            yield return Traverse(Vector3.right,23.18f);
            Check(Mathf.Abs(transform.position.x)<.22f && Mathf.Abs(transform.position.z-14.74f)<.21f,
                "west loading loop returns to main road");
            walk.Place(transform.position,0,-5);
            yield return Traverse(Vector3.forward,4.24f);
            yield return Shot("west-front");
            yield return Traverse(Vector3.forward,13.5f);
            yield return Traverse(Vector3.left,6.14f);
            walk.Place(transform.position,0,-7f);
            yield return Shot("west-steps");
            yield return Traverse(Vector3.forward,6.46f);
            Check(transform.position.y>2.25f && transform.position.z>38f,"west gate to opposite staircase");
            walk.Place(transform.position,139,15);
            yield return Shot("west-landing");
            walk.ChangeLayout();
            Check(walk.Seed==17002 && box.transform.position.x< -3.7f && gate.gameObject.activeInHierarchy &&
                FindObjectsByType<Collider>(FindObjectsSortMode.None).Length==count && transform.position.z<.1f &&
                !walk.west.root.activeInHierarchy && box.Contents==before,"switch back restores checkpoint and first yard");
        }

        IEnumerator MeasureWalk()
        {
            // Fixed playback distance and no screenshots or disk I/O in the measured interval.
            const int frames=540;
            var times=new double[frames];
            Application.targetFrameRate=120;
            walk.Place(new Vector3(0,.035f,0),0,-3);
            for (int i=0;i<60;i++) yield return null;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            double prior=0;
            for(int i=0;i<frames;i++)
            {
                walk.Tick(Vector3.forward,true,1f/90f);
                walk.PositionCamera();
                yield return null;
                double stamp=clock.Elapsed.TotalMilliseconds;
                times[i]=stamp-prior;
                prior=stamp;
            }
            System.Array.Sort(times);
            Check(transform.position.z>36,"benchmark route into workshop");
            Debug.LogFormat("[Yard17] walk {0}x{1} / {2} / {3} frames / {4:F1} fps / p95 {5:F2} ms / cap 120",
                Screen.width,Screen.height,SystemInfo.graphicsDeviceType,frames,frames*1000/prior,times[(int)(frames*.95)]);
        }

        IEnumerator Traverse(Vector3 direction,float metres)
        {
            int steps=Mathf.CeilToInt(metres/(walk.Following?4.7f:3.75f)*60);
            for(int i=0;i<steps;i++)
            {
                walk.Tick(direction,walk.Following,1f/60);
                if (i%12==0) { walk.PositionCamera(); yield return null; }
            }
            walk.PositionCamera();
            Physics.SyncTransforms();
            var end=walk.Following?walk.worker.transform:transform;
            Debug.Log("[Yard17] route "+end.position.ToString("F3"));
        }

        void Check(bool result,string name)
        {
            if(!result)errors++;
            Debug.Log("[Yard17] "+(result?"PASS ":"FAIL ")+name);
        }

        IEnumerator CheckReach(bool coat,string name)
        {
            var box=walk.supply;
            bool opened=box.Open;
            int samples=0;
            float error=0,penetration=0;
            var mesh=new Mesh();
            bool shot=false;
            for(int i=0;i<180;i++)
            {
                walk.PositionCamera();
                float t=opened?box.Progress:1-box.Progress;
                if (t>=1) break;
                if (t>.21f && t<.79f && box.Reaching)
                {
                    box.glove.BakeMesh(mesh);
                    var matrix=box.glove.transform.localToWorldMatrix;
                    float closest=float.MaxValue;
                    foreach(var vertex in mesh.vertices)
                    {
                        Vector3 p=matrix.MultiplyPoint3x4(vertex);
                        closest=Mathf.Min(closest,Vector3.SqrMagnitude(p-box.Rim));
                        penetration=Mathf.Max(penetration,box.transform.InverseTransformPoint(p).x+.25f);
                    }
                    error=Mathf.Max(error,Mathf.Sqrt(closest));
                    samples++;
                    if (!shot && t>.455f)
                    {
                        Check(box.cuff.enabled==coat && box.glove.enabled &&
                            Vector3.Distance(box.contact.position,box.Rim)<.002f,"reach socket and cuff "+name);
                        yield return Shot(name,0);
                        shot=true;
                    }
                }
                yield return null;
            }
            Destroy(mesh);
            Check(shot && !box.Reaching && samples>1 && error<.004f && penetration<.012f,
                $"rim contact {name} / {samples} poses / gap {error:F4} / overlap {penetration:F4}");
        }

        IEnumerator Shot(string name,int settle=3)
        {
            for(int i=0;i<settle;i++)yield return null;
            yield return new WaitForEndOfFrame();
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            var bytes=texture.EncodeToPNG();
            if(bytes.Length<texture.width*texture.height/12)
            {
                errors++;
                Debug.LogError("[Yard17] FAIL empty screenshot "+name);
            }
            File.WriteAllBytes(Path.Combine(folder,name+".png"),bytes);
            Destroy(texture);
        }
    }
}

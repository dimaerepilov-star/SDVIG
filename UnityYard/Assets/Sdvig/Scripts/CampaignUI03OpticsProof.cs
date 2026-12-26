using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal float opticsBob03,opticsRoll03;
        internal string LiveLens03=>look?[3]??"";
        internal bool LiveAim03=>Aim03;
    }

    public sealed partial class YardCoop
    {
        internal bool optics03;
        bool observedTalk03;

        internal void ObserveTalk03()
        {
            if(observedTalk03 || game.frame?.targets==null)return;
            foreach(var npc in game.frame.targets)
            {
                if(npc.rival?.mode!="talk")continue;
                observedTalk03=true;
                OpticsState03("NPC conversation mode=talk, server time "+game.frame.time);
                break;
            }
        }

        void OpticsState03(string label)
        {
            var cam=walk.view;
            var stack=VolumeManager.instance.stack;
            var urp=cam.GetComponent<UniversalAdditionalCameraData>();
            bool active=urp && urp.renderPostProcessing;
            bool absent=!active || stack!=null && !stack.GetComponent<MotionBlur>().IsActive() &&
                !stack.GetComponent<DepthOfField>().IsActive() && !stack.GetComponent<ChromaticAberration>().IsActive() &&
                !stack.GetComponent<FilmGrain>().IsActive();
            float eye=(cam.transform.position-game.player.Pos).magnitude;
            CheckCampaign(absent && eye>.3f && eye<2.1f && !cam.orthographic,
                $"UI03 {label} eye={eye} URP post={active} excluded effects absent={absent}");
        }

        IEnumerator OpticsNumber03()
        {
            OpenControls();
            var original=JsonUtility.ToJson(bindings.Current);
            string[] ids={"normal","vertical","free","aim","mini","iris","horizon","vehicle"};
            string[] labels={"Обычный обзор","Вертикальная чувствительность","Свободный взгляд","Прицеливание без оптики",
                "Блик","Открытый прицел","Меридиан","Обзор в транспорте"};
            for(int i=0;i<ids.Length;i++)
            {
                // Each filtered result reuses the same IMGUI control ID. Return to the
                // search field before changing its query, as in an interactive session.
                yield return UI01Click("search");
                if(testingDone)yield break;
                settings.Search=labels[i];
                yield return null;
                yield return UI01Click("mouse:"+ids[i]);
                if(testingDone)yield break;
                string value=(121+i).ToString();
                foreach(char ch in "^"+value)
                {
                    proofClick=ch=='^'?new Event{type=EventType.KeyDown,keyCode=KeyCode.A,control=true}:
                        new Event{type=EventType.KeyDown,keyCode=KeyCode.None,character=ch};
                    for(int j=0;j<12 && proofClick!=null;j++)yield return null;
                    if(proofClick!=null){proofClick=null;CheckCampaign(false,"UI03 missed numeric event");yield break;}
                }
                var c=settings.Draft.camera;
                int actual=new[]{c.normal,c.vertical,c.free,c.aim,c.mini,c.iris,c.horizon,c.vehicle}[i];
                CheckCampaign(actual==121+i,$"UI03 numeric {ids[i]}={actual}");
                if(testingDone)yield break;
            }
            yield return ShotCampaign("optics-numbers");
            settings.Tick(true);
            yield return null;
            CheckCampaign(JsonUtility.ToJson(bindings.Current)==original,"UI03 cancel numeric edits");
        }

        IEnumerator OpticsResize03(int w,int h)
        {
            if(Screen.width!=w || Screen.height!=h)
            {
                Screen.SetResolution(w,h,FullScreenMode.Windowed);
                yield return Until(()=>Screen.width==w && Screen.height==h,"UI03 window "+w+"x"+h,8);
            }
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
        }

        IEnumerator OpticsProjection03(string label,Vector3 landmark)
        {
            var cam=walk.view;
            var profile=bindings.Current;
            var origin=cam.transform.position;
            var rotation=cam.transform.rotation;
            bool central=profile.central;
            try
            {
                foreach(int angle in new[]{60,100,120})
                {
                    profile.camera.horizontal=angle;
                    game.proofAim=true;
                    yield return Until(()=>Mathf.Abs(cam.fieldOfView-game.state.me.stats.fieldOfView)<.15f,"UI03 aimed "+angle,4);
                    game.proofAim=false;
                    yield return Until(()=>Mathf.Abs(cam.fieldOfView-profile.camera.VerticalFov)<.15f,"UI03 leave aim "+angle,4);
                    if(testingDone)yield break;
                    Vector3 first=default;
                    for(int step=0;step<3;step++)
                    {
                        int w=step==1?2560:1920;
                        yield return OpticsResize03(w,1080);
                        if(testingDone)yield break;
                        profile.central=central;
                        string name=$"optics-{label}-{angle}-{step}";
                        yield return ShotCampaign(name);
                        var p=cam.WorldToScreenPoint(landmark);
                        float horizontal=Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView,cam.aspect);
                        double expected=360/Math.PI*Math.Atan(Math.Tan(angle*Math.PI/360)*w/1920);
                        if(step==0)first=p;
                        Debug.Log($"[UI03] {name} landmark={landmark:F4} screen={p:F3} pose={cam.transform.position:F5} rotation={cam.transform.eulerAngles:F4} V={cam.fieldOfView:F5} H={horizontal:F5}");
                        CheckCampaign(cam.pixelWidth==w && cam.pixelHeight==1080 && p.z>0 &&
                            Mathf.Abs(p.x-first.x-(w-1920)/2)<1 && Mathf.Abs(p.y-first.y)<1 &&
                            Vector3.Distance(origin,cam.transform.position)<.01f && Quaternion.Angle(rotation,cam.transform.rotation)<.1f &&
                            Math.Abs(horizontal-expected)<.1,"UI03 stable projection "+name);
                        if(testingDone)yield break;
                        if(step==1)
                        {
                            profile.central=!central;
                            yield return ShotCampaign(name+"-hud");
                            CheckCampaign(Vector3.Distance(p,cam.WorldToScreenPoint(landmark))<1 &&
                                Mathf.Abs(cam.fieldOfView-profile.camera.VerticalFov)<.15f,"UI03 HUD width independent "+name);
                            if(testingDone)yield break;
                        }
                    }
                }
            }
            finally{profile.central=central;game.proofAim=false;}
        }

        IEnumerator OpticsMotion03()
        {
            var c=bindings.Current.camera;
            var start=game.player.Pos;
            for(int i=0;i<4;i++)
            {
                c.bob=i%2==0?25:0;c.roll=i<2?25:0;
                float bob=0,roll=0;
                float direction=i%2==0?1:-1;
                var pos=game.player.Pos;
                game.Mouse03(new Vector2(9,0),true,false);
                float end=Time.unscaledTime+1f;
                while(Time.unscaledTime<end)
                {
                    game.Move(direction,0,false,false);
                    yield return new WaitForSecondsRealtime(.06f);
                    bob=Mathf.Max(bob,game.opticsBob03);
                    roll=Mathf.Max(roll,Mathf.Abs(game.opticsRoll03));
                }
                game.Move(0,0,false,false);
                var delta=game.player.Pos-pos;
                float serverYaw=game.player.yaw*Mathf.Rad2Deg;
                float viewYaw=walk.view.transform.eulerAngles.y;
                OpticsState03("walk "+i);
                CheckCampaign((bob>.00001f)==(c.bob>0) && (roll>.001f)==(c.roll>0) &&
                    delta.z*direction>.2f && Mathf.Abs(delta.x)<.2f && Mathf.Abs(Mathf.DeltaAngle(serverYaw,0))<1 &&
                    Mathf.Abs(Mathf.DeltaAngle(viewYaw,serverYaw))>5,
                    $"UI03 gait {i} bob={bob:R} roll={roll:R} server={serverYaw} view={viewYaw} displacement={delta:F3}");
                game.Mouse03(Vector2.zero,false,false);
                if(testingDone)yield break;
            }
            yield return UI03Walk(start,.35f,false);
            game.Look(0,0);game.Move(0,0,false,false);
        }

        IEnumerator OpticsInteraction03()
        {
            if(!optics03)yield break;
            var angle=game.CameraAngle;
            var prompt=game.player.prompt;
            game.Mouse03(new Vector2(5,0),true,false);
            game.Move(0,0,false,false);
            yield return ShotCampaign("optics-interaction");
            OpticsState03("interaction");
            CheckCampaign(prompt!=null && game.player.prompt?.id==prompt.id && game.CameraAngle==angle &&
                Mathf.Abs(Mathf.DeltaAngle(walk.view.transform.eulerAngles.y,angle.x))>3,"UI03 free head at interaction");
            game.Mouse03(Vector2.zero,false,false);
            if(!observedTalk03)Debug.Log("[UI03] NOT_RUN no NPC conversation observed before cabinet");
        }

        // Fit and trial use the live workshop and server. Only mouse deltas are supplied by the proof.
        IEnumerator UI03LensesProof()
        {
            var args=Environment.GetCommandLineArgs();
            CheckCampaign(campaignTest && walk.AutomatedInput && args.Contains("-testPort") &&
                !args.Contains("-yardServer") && address.StartsWith("127.0.0.1:",StringComparison.Ordinal) &&
                !Application.isBatchMode,"UI03 isolated range with real client");
            if(testingDone)yield break;
            EnterBase();
            yield return Until(()=>InGame && game.state?.rack!=null && game.state.me.zone==0,"UI03 range workshop",15);
            if(testingDone)yield break;
            var original=bindings.Current.camera;
            var c=original.Clone();
            c.normal=125;c.aim=80;c.mini=90;c.iris=70;c.horizon=60;c.vertical=50;
            c.invertX=false;c.invertY=false;
            bindings.Current.camera=c;
            try
            {
                foreach(string key in new[]{"iris","mini","horizon",""})
                {
                    string label=key==""?"bare":key;
                    string Mounted() => game.state.rack.FirstOrDefault(p=>p.id==3)?.kind??"";
                    if(Mounted()!=key)
                    {
                        int revision=game.state.rackRevision;
                        game.Command("fit",3,key,revision,modern:true);
                        yield return Until(()=>game.state.rackRevision>revision && Mounted()==key,
                            "UI03 accepted sight "+label,10);
                        if(testingDone)yield break;
                    }
                    game.Command("range",rev:game.state.rackRevision,modern:true,take:true);
                    yield return Until(()=>game.player!=null && game.map?.id==-1 && game.Captures && !game.Loading,
                        "UI03 range entered "+label,15);
                    if(testingDone)yield break;
                    string gear=game.state.me.gear.FirstOrDefault(part=>part.id==3)?.kind??"";
                    string weapon=game.state.me.gear.First(part=>part.id==0).kind;
                    int target=key=="iris"?44:key=="mini"?49:key=="horizon"?25:53;
                    CheckCampaign(gear==key && game.LiveLens03==key && game.state.me.stats.fieldOfView==target,
                        $"UI03 actual weapon={weapon} gear={gear} render={game.LiveLens03} serverFov={game.state.me.stats.fieldOfView} expected={target}");
                    if(testingDone)yield break;
                    game.Look(0,0);
                    game.proofAim=true;
                    yield return Until(()=>game.LiveAim03 && Mathf.Abs(walk.view.fieldOfView-target)<.1f,"UI03 live zoom "+label,4);
                    if(testingDone)yield break;
                    yield return ShotCampaign("lens-"+label);
                    float gain=key=="iris"?.7f:key=="mini"?.9f:key=="horizon"?.6f:.8f;
                    var raw=new Vector2(2,4);
                    var start=game.CameraAngle;
                    game.Mouse03(raw,false,game.LiveAim03);
                    var delta=game.CameraAngle-start;
                    CheckCampaign((delta-new Vector2(2*gain,-2*gain)).magnitude<.001f,
                        $"UI03 live lens {label} FOV={walk.view.fieldOfView:F3} raw={raw} measured={delta:F4} gain={gain:F2}");
                    if(testingDone)yield break;
                    game.proofAim=false;
                    yield return Until(()=>!game.LiveAim03 && Mathf.Abs(walk.view.fieldOfView-c.VerticalFov)<.1f,
                        "UI03 zoom released "+label,4);
                    if(testingDone)yield break;
                    start=game.CameraAngle;
                    game.Mouse03(raw,false,game.LiveAim03);
                    delta=game.CameraAngle-start;
                    CheckCampaign((delta-new Vector2(5.25f,-5.25f)).magnitude<.001f,
                        $"UI03 normal after {label} measured={delta:F4}");
                    if(testingDone)yield break;
                    game.Command("return");
                    yield return Until(()=>!game.InField && game.state.me.zone==0,"UI03 returned from "+label,12);
                    if(testingDone)yield break;
                }
            }
            finally{game.proofAim=false;bindings.Current.camera=original;}
            FinishCampaign();
        }

        IEnumerator UI03OpticsProof()
        {
            if(!campaignTest)yield break;
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"--ui03-numbers")>=0)
            {
                optics03=true;
                yield return OpticsNumber03();
                optics03=false;
                if(testingDone)yield break;
            }
            if(Array.IndexOf(args,"--ui03-optics")<0)yield break;
            optics03=true;
            int width=Screen.width,height=Screen.height;
            var original=bindings.Current.camera.Clone();
            try
            {
                yield return Until(()=>game.Captures,"UI03 optics field ready");
                var cam=walk.view;
                game.Look(0,0);
                yield return new WaitForSecondsRealtime(.8f);
                OpticsState03("street");
                yield return OpticsProjection03("street",cam.transform.position+Vector3.forward*18+Vector3.down*1.55f);
                if(testingDone)yield break;
                var opening=game.map.passages.OrderBy(p=>(p.Pos-game.player.Pos).sqrMagnitude).FirstOrDefault();
                var cabinet=game.map.blocks.Where(b=>b.prop=="cabinet").OrderBy(b=>(b.Pos-game.player.Pos).sqrMagnitude).FirstOrDefault();
                if(opening!=null || cabinet!=null)
                {
                    Vector3 point=opening!=null?opening.Pos+Vector3.up: cabinet.Pos+Vector3.up;
                    var d=point-cam.transform.position;
                    game.Look(Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg);
                    yield return new WaitForSecondsRealtime(.8f);
                    yield return OpticsProjection03(opening!=null?"opening":"cabinet",point);
                    if(testingDone)yield break;
                }
                if(opening==null)Debug.Log("[UI03] NOT_RUN mapped passage unavailable, cabinet is a separate landmark");
                yield return OpticsResize03(width,height);
                game.Look(0,0);game.Move(0,0,false,false);
                bindings.Current.camera.horizontal=100;
                yield return new WaitForSecondsRealtime(.6f);
                yield return OpticsMotion03();
            }
            finally
            {
                game.proofAim=false;
                bindings.Current.camera=original;
                if(Screen.width!=width || Screen.height!=height)Screen.SetResolution(width,height,FullScreenMode.Windowed);
            }
        }
    }
}

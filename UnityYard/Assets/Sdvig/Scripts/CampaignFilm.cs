using System;
using UnityEngine;
using System.Collections;
using System.IO;
namespace Sdvig.Yard
{
    // Capture the same client, renderer, sound mix and commands used during a live session.
    public sealed partial class YardCoop
    {
        bool recording,filmClosed;
        IEnumerator CaptureCampaign()
        {
            string folder=Path.Combine(campaignFolder,"Film");
            Directory.CreateDirectory(folder);
            int frame=0,limit=scenario=="expedition-film" || scenario=="merchants-film"?4200:2400;
            using(var sound=new YardProof.FilmAudio(folder))
            {
                var end=new WaitForEndOfFrame();
                while(recording && !testingDone && frame<limit)
                {
                    yield return end;
                    YardProof.CaptureFrame(sound,folder,frame++);
                    yield return null;
                }
            }
            filmClosed=true;
            bool shortClip=scenario is "lid-film" or "moves-film" or "care-film" or "feel-film" or "reload-film" or "shift-film" or "air-film" or "kit-film" or "collector-film";
            CheckCampaign(frame>=(shortClip?90:600) && frame<limit,"film frames "+frame);
        }
        IEnumerator AirFilm()
        {
            yield return Until(()=>InGame && game?.frame?.air is {duration:>0,box:0} && game.player!=null && !game.Loading,
                "flight in progress",18);
            if(testingDone)yield break;
            yield return Until(()=>game.frame.air.left<8.5f,"canopy in view",12);
            if(testingDone)yield break;
            var delta=game.frame.air.Pos-game.player.Pos;
            float yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            float distance=new Vector2(delta.x,delta.z).magnitude;
            float TargetPitch()=>-Mathf.Atan2(game.frame.air.left*3.22f+3.1f,distance)*Mathf.Rad2Deg;
            float tilt=TargetPitch();
            game.Look(yaw+6,tilt);game.Move(0,0,false,false);
            yield return HoldFrames(4);
            Application.targetFrameRate=30;
            Time.captureFramerate=30;
            recording=true;
            StartCoroutine(CaptureCampaign());
            float elapsed=0,after=0;
            while(elapsed<17 && after<3.5f && game.frame.air!=null)
            {
                elapsed+=Time.unscaledDeltaTime;
                if(game.frame.air.box>0)after+=Time.unscaledDeltaTime;
                float pitch=Mathf.Lerp(TargetPitch(),3,Mathf.SmoothStep(0,1,after/1.26f));
                tilt=Mathf.Lerp(tilt,pitch,.24f);
                game.Look(yaw+Mathf.Lerp(6,0,Mathf.SmoothStep(0,1,elapsed/9)),tilt);
                yield return null;
            }
            recording=false;
            yield return Until(()=>filmClosed,"airdrop clip saved");
            CheckCampaign(after>=3.5f && game.frame.air?.box>0,"landed on camera");
            FinishCampaign();
        }
        IEnumerator LidFilm()
        {
            yield return HomeWalk(1.25f,14.74f);
            yield return HomeWalk(-3.47f,17.35f);
            if(testingDone)yield break;
            var box=walk.supply;
            CheckCampaign(AtCase && !box.Open,"closed supply chest");
            Vector3 toward=box.Label-(own.Position+Vector3.up*1.63f);
            var aim=Quaternion.LookRotation(toward).eulerAngles;
            heading=aim.y;tilt=aim.x;
            if(!firstPerson)yield return Shortcut(KeyCode.V);
            examine=false;
            yield return HoldFrames(28);
            CheckCampaign(!box.Inspecting,"normal view before E");
            var before=walk.view.transform.position;
            Time.captureFramerate=30;
            Application.targetFrameRate=30;
            recording=true;
            StartCoroutine(CaptureCampaign());
            yield return HoldFrames(17);
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>box.Reaching && box.Progress>.36f,"hand on opening lid");
            // The hand is evaluated by YardCoop.LateUpdate, after the hinge moves.
            yield return new WaitForEndOfFrame();
            CheckCampaign(!examine && box.Inspecting && Vector3.Distance(box.Rim,box.contact.position)<.006f,"E alone brings camera and opening grip follows lid");
            yield return Until(()=>box.Progress>=1 && !box.Reaching && box.Open,"open with visible supplies");
            yield return HoldFrames(43);
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>box.Reaching && box.Progress<.66f,"hand on closing lid");
            yield return new WaitForEndOfFrame();
            CheckCampaign(Vector3.Distance(box.Rim,box.contact.position)<.006f,"closing grip follows lid");
            yield return Until(()=>box.Progress<=0 && !box.Reaching && !box.Open,"closed again");
            yield return Until(()=>!box.Inspecting,"camera returned without right button");
            yield return new WaitForEndOfFrame();
            CheckCampaign(Vector3.Distance(before,walk.view.transform.position)<.08f,"restored original view");
            yield return HoldFrames(14);
            recording=false;
            yield return Until(()=>filmClosed,"chest clip ready");
            FinishCampaign();
        }
        static IEnumerator HoldFrames(int n)
        {
            for(int i=0;i<n;i++)yield return null;
        }
        IEnumerator Pan(float angle,float pitch,int n)
        {
            bool home=!InGame;
            var start=home?new Vector2(heading,tilt):game.CameraAngle;
            for(int i=1;i<=n && !testingDone;i++)
            {
                float t=Mathf.SmoothStep(0,1,(float)i/n);
                float yaw=Mathf.LerpAngle(start.x,angle,t),y=Mathf.Lerp(start.y,pitch,t);
                if(home){heading=yaw;tilt=y;}
                else {game.Look(yaw,y);game.Move(0,0,false,false);}
                yield return null;
            }
        }
        IEnumerator InventoryFilm()
        {
            Time.captureFramerate=30;
            Application.targetFrameRate=30;
            recording=true;
            StartCoroutine(CaptureCampaign());
            yield return HoldFrames(16);
            yield return Shortcut(KeyCode.Escape);
            yield return HoldFrames(30);
            yield return DragAt(new Vector2(861,292),new Vector2(748,292),23);
            yield return PressAt(847,443);
            yield return HoldFrames(36);
            yield return PressAt(713,511);
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.PortraitActive,"inventory film model");
            yield return HoldFrames(43);
            yield return PressAt(905,638);
            yield return HoldFrames(30);
            yield return PressAt(784,638);
            yield return Until(()=>game.stock.width==5,"ordinary pack");
            yield return HoldFrames(25);
            yield return Shortcut(KeyCode.Tab);
            yield return HoldFrames(17);
            yield return Contract("sorting");
            yield return Until(()=>game.player.cargo==24 && game.stock.hidden==5 && game.player.prompt?.verb=="search","inventory film entry");
            if(testingDone)yield break;
            yield return Pan(-54,24,36);
            yield return HoldFrames(28);
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.stock.items.Length==5,"search in film");
            yield return HoldFrames(26);
            yield return PressAt(208,212,true);
            yield return HoldFrames(32);
            var metal=Array.Find(game.stock.bag,i=>i.key=="metal");
            var point=game.CellCenter(metal.col,metal.row);
            yield return PressAt(point.x,point.y,true);
            yield return Until(()=>game.stock.load.penalty==0,"load in film");
            yield return HoldFrames(36);
            yield return PressAt(196,333);
            yield return HoldFrames(26);
            yield return PressAt(196,333,true);
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.key=="wire"),"wire in film");
            yield return HoldFrames(18);
            var wire=Array.Find(game.stock.bag,i=>i.key=="wire");
            yield return DragAt(game.CellCenter(wire.col,wire.row),game.CellCenter(2,2),18);
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.key=="wire" && i.col==2 && i.row==2),"film drag");
            yield return Shortcut(KeyCode.R);
            yield return HoldFrames(30);
            yield return PressAt(446,626);
            yield return DragAt(new Vector2(565,364),new Vector2(390,364),62);
            yield return HoldFrames(20);
            yield return DragAt(new Vector2(390,364),new Vector2(565,364),57);
            yield return HoldFrames(16);
            yield return PressAt(201,211);
            yield return HoldFrames(26);
            yield return Shortcut(KeyCode.Tab);
            yield return Pan(1,7,30);
            for(int i=0;i<70;i++){game.Move(1,0,false,false);yield return null;}
            game.Move(0,0,false,false);
            yield return HoldFrames(20);
            recording=false;
            yield return Until(()=>filmClosed,"inventory film complete");
            FinishCampaign();
        }
        IEnumerator FilmWalk(float x,float z,int frames)
        {
            float a=Mathf.Atan2((walk.West?-x:x)-(self.x-site.startX),z-(site.startZ-self.z))*Mathf.Rad2Deg;
            yield return Pan(a,10,frames);
            yield return HomeWalk(x,z);
        }
        // Off-screen recordings use the live workshop camera, lights and production materials.
        IEnumerator SurfaceProof()
        {
            var end=new WaitForEndOfFrame();
            foreach(string key in new[]{"bag","rack","tank","container"})
            {
                bool bag=key=="bag";
                if(bag || key=="rack")
                {
                    yield return PressAt(bag?580:450,35);
                    yield return Until(()=>game.page==(bag?Campaign.Page.Bag:Campaign.Page.Rack),"workshop "+key);
                }
                if(testingDone)yield break;
                game.FrameForProof(key);
                string path=Path.Combine(campaignFolder,key);
                Directory.CreateDirectory(path);
                const int size=896, frames=150;
                var image=new Texture2D(size,size,TextureFormat.RGB24,false);
                var target=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
                var cam=walk.view;
                var original=cam.targetTexture;
                try
                {
                    cam.targetTexture=target;
                    for(int i=0;i<frames;i++)
                    {
                        game.RotateForProof((bag?9:-9)+360f*i/frames);
                        yield return end;
                        var previous=RenderTexture.active;
                        RenderTexture.active=target;
                        image.ReadPixels(new Rect(0,0,size,size),0,0,false);
                        RenderTexture.active=previous;
                        File.WriteAllBytes(Path.Combine(path,$"{i:D3}.jpg"),image.EncodeToJPG(97));
                        yield return null;
                    }
                }
                finally
                {
                    cam.targetTexture=original;
                    RenderTexture.ReleaseTemporary(target);
                    Destroy(image);
                }
                CheckCampaign(Directory.GetFiles(path,"*.jpg").Length==frames,"rotation "+key);
            }
            FinishCampaign();
        }
        IEnumerator CampaignFilm()
        {
            var trails=JsonUtility.FromJson<RouteFile>(File.ReadAllText(Path.Combine(campaignFolder,"route.json"))).trails;
            Time.captureFramerate=30;
            Application.targetFrameRate=30;
            recording=true;
            StartCoroutine(CaptureCampaign());
            yield return HoldFrames(40);
            yield return FilmWalk(1.25f,14.74f,12);
            yield return FilmWalk(-3.47f,17.35f,25);
            if(testingDone)yield break;
            examine=true;UseCase();
            yield return Until(()=>CanUnload && walk.supply.Progress>=.99f,"case open");
            yield return HoldFrames(50);
            Unload();
            yield return Until(()=>round.supply.emptied,"case delivered");
            yield return HoldFrames(25);
            examine=false;
            yield return HoldFrames(17);
            yield return FilmWalk(1.25f,14.74f,41);
            yield return FilmWalk(0,0,20);
            yield return Pan(0,9,37);
            yield return HoldFrames(25);
            CommandToServer("base");
            yield return Until(()=>InGame && game.stock?.zone==0,"base");
            if(testingDone)yield break;
            yield return HoldFrames(60);
            yield return PressAt(977,36);
            yield return HoldFrames(55);
            yield return PressAt(1294,69);
            yield return PressAt(450,35);
            yield return Until(()=>game.page==Campaign.Page.Rack,"workshop");
            for(int i=0;i<120;i++)
            {
                game.RotateForProof(-9+Mathf.SmoothStep(0,184,i/119f));
                yield return null;
            }
            yield return PressAt(292,36);
            yield return HoldFrames(26);
            yield return PressAt(1127,538);
            yield return Until(()=>game.window==Campaign.Window.Lines && game.Accepted(game.Choice),"remote");
            yield return HoldFrames(40);
            yield return PressAt(485,728);
            yield return Until(()=>game?.player!=null && game.stock?.box>0,"sector");
            if(testingDone)yield break;
            yield return HoldFrames(35);
            yield return Pan(-54,29,25);
            yield return HoldFrames(17);
            game.Action(false);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.hidden==0,"search");
            yield return HoldFrames(34);
            for(int i=0;i<2;i++)
            {
                int id=game.stock.items[0].id;
                yield return PressAt(249,211);
                yield return HoldFrames(15);
                yield return PressAt(1132,300);
                yield return Until(()=>Array.Exists(game.stock.bag,b=>b.id==id),"bag");
                yield return HoldFrames(20);
            }
            game.Open(Campaign.Window.None);
            yield return FollowTrail(trails[3]);
            if(testingDone)yield break;
            yield return Pan(0,12,25);
            yield return Until(()=>game.player.nearLine==1,"station");
            yield return HoldFrames(35);
            game.OpenLines(1);
            yield return HoldFrames(24);
            yield return PressAt(216,728);
            yield return HoldFrames(32);
            yield return SolveLine(1,dwell:12);
            yield return HoldFrames(36);
            yield return PressAt(471,729);
            yield return Until(()=>game.frame.count==1,"running");
            if(testingDone)yield break;
            game.Open(Campaign.Window.None);
            yield return HoldFrames(51);
            yield return FollowTrail(trails[4]);
            yield return HoldFrames(22);
            game.Command("extract",game.map.id);
            yield return Until(()=>game.window==Campaign.Window.Report,"return");
            yield return HoldFrames(68);
            recording=false;
            yield return Until(()=>filmClosed,"film closed");
            FinishCampaign();
        }
    }

    internal sealed partial class Campaign
    {
        internal void FrameForProof(string key)
        {
            if(!host.CampaignTesting)return;
            if(key=="tank" || key=="container")
            {
                display.gameObject.SetActive(false);
                display=CampaignLibrary.Root(showroom,key);
                display.position=origin;
                art.Piece(key,display);
            }
            display.localRotation=Quaternion.identity;
            var renderers=display.GetComponentsInChildren<MeshRenderer>();
            var box=renderers[0].bounds;
            foreach(var r in renderers)box.Encapsulate(r.bounds);
            foreach(Transform child in display)child.position-=box.center-origin;
            // Keep the entire turntable inside a square frame at any yaw.
            float radius=new Vector2(box.extents.x,box.extents.z).magnitude;
            display.position=origin+Vector3.down*(Rack?.83f:.58f);
            float size=Mathf.Max(radius,box.extents.y+.18f*radius);
            zoom=4.23f*1.77778f/(1.13f*size);
            orbit.y=9;
        }
    }
}

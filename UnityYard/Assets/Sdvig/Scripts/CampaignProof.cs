using System;
using UnityEngine;
using System.Collections;
using System.IO;
using System.Linq;

namespace Sdvig.Yard
{

    // Isolated client smoke test. Its only inputs are ordinary network commands and GUI events.
    public sealed partial class YardCoop
    {
        bool campaignTest,testingDone;
        KeyCode testKey;
        internal bool KeyDown(KeyCode key)
        {
            if(!campaignTest || (scenario=="ui01" || scenario=="ui02" || scenario=="ui02-resume" || scenario is "ui03-medic" or "ui03-patient" or "ui03-kit" or "ui03-wheel" or "ui04-a" or "ui04-b" or "ui04-rejoin-a" or "ui04-rejoin-b" or "ui05-storage" or "ui05-claim" or "ui05-claim-b" or "ui05-wide" or "ui05-resume" or "ui05-a" or "ui05-b" or "ui05-c" or "ui05-d") && ui01Keys!=null)
                return !Active?Input.GetKeyDown(key):key==KeyCode.Escape?escape:bindings.Down(key);
            if(testKey!=key)return false;
            testKey=KeyCode.None;
            return true;
        }
        IEnumerator Shortcut(KeyCode key)
        {
            if(testingDone)yield break;
            testKey=key;
            yield return Until(()=>testKey==KeyCode.None,"key "+key,2);
        }
        internal bool CampaignTesting=>campaignTest;
        internal static bool IsAutomatedInput(string[] args)=>Array.Exists(args,
            arg=>arg=="-campaignTest" || arg.StartsWith("-yard",StringComparison.Ordinal) &&
                arg.EndsWith("Proof",StringComparison.Ordinal));

        static bool IsIsolatedCampaignProof(string[] args)
        {
            int test=Array.IndexOf(args,"-campaignTest");
            return test>=0 && test+1<args.Length &&
                args[test+1] is "ui05-wide" or "ui05-resume" or "ui05-storage" or "ui05-claim" or "ui05-claim-b" or "ui05-a" or "ui05-b" or "ui05-c" or "ui05-d" or "ui04-a" or "ui04-b" or "ui04-rejoin-a" or "ui04-rejoin-b" or "ui04-med-a" or "ui04-med-b" or "ui04-base-a" or "ui04-base-b" or "ui01" or "foundation-a" or "foundation-b" or "hub-a" or "hub-b" or "settlement-a" or "settlement-b" or
                    "delivery-a" or "delivery-b" or "ordinary-a" or "ordinary-b" or "patrol-a" or "patrol-b" || test>=0 && test+1<args.Length && PatrolTrial(args[test+1])!=null;
        }
        string campaignFolder,scenario;
        float testedAt,campaignForward;
        void StartCampaignProof(string[] args)
        {
            int index=Array.IndexOf(args,"-campaignTest");
            if(index<0 || index+1>=args.Length)return;
            scenario=args[index+1];
            if(scenario is "ui03-medic" or "ui04-b" or "ui04-rejoin-b" or "ui04-base-b" or "ui04-med-b" or "ui05-b" or "ui05-claim-b")slot=2; if(scenario=="ui05-c")slot=3; if(scenario=="ui05-d")slot=4;
            campaignTest=true;
            Application.runInBackground=true;
            campaignFolder=Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"CampaignProof");
            directory=Path.Combine(campaignFolder,"Profiles");
            Directory.CreateDirectory(directory);
            if(isolatedCampaignProof && Application.isBatchMode && Array.IndexOf(args,"-friend204")>=0)
            {
                var exchange=Environment.GetEnvironmentVariable("SDVIG_EXCHANGE_204");
                campaignFolder=Path.Combine(exchange,scenario.EndsWith("-a",StringComparison.Ordinal)?"a":"b","CampaignProof");
                Directory.CreateDirectory(campaignFolder);
            }
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=0;
            testedAt=Time.unscaledTime;
            StartCoroutine(RunCampaignProof());
        }
        void CampaignWatch()
        {
            if(!testingDone && Time.unscaledTime-testedAt>(campaignMeasure==null?240:810))CheckCampaign(false,"global timeout");
        }
        void CheckCampaign(bool value,string name)
        {
            if(testingDone)return;
            if(value){Debug.Log("[Campaign] PASS "+name);return;}
            testingDone=true;
            Debug.LogError("[Campaign] FAIL "+name+" "+error+" "+game?.message);
            Application.Quit(1);
        }
        Vector2? campaignGoal;
        void CampaignMove(Axes input)
        {
            if(campaignGoal is Vector2 destination)
            {
                if(WalkTo(input,destination.x,destination.y))campaignGoal=null;
            }
            else input.forward=campaignForward;
        }
        IEnumerator Until(Func<bool> predicate,string label,float timeout=9)
        {
            float end=Time.unscaledTime+timeout;
            while(!testingDone && !predicate() && Time.unscaledTime<end)yield return null;
            CheckCampaign(!testingDone && predicate(),label);
        }
        RenderTexture proofSurface;
        int proofCaptionNpc,proofCaptionSequence,proofCaptionPaintFrame=-1;
        IEnumerator ShotCampaign(string label,int captionNpc=0,int captionSequence=0)
        {
            if(captionNpc==0)
                for(int i=0;i<(recording?44:9);i++)yield return new WaitForEndOfFrame();
            Texture2D tex=null;
            string captionFrame=null;
            if(captionNpc>0)
            {
                proofCaptionNpc=captionNpc;proofCaptionSequence=captionSequence;proofCaptionPaintFrame=-1;
                try
                {
                    yield return new WaitForEndOfFrame();
                    if(proofCaptionPaintFrame==Time.frameCount)captionFrame=ObserveSurrenderCapture(captionNpc,captionSequence);
                    tex=ScreenCapture.CaptureScreenshotAsTexture();
                }
                finally {proofCaptionNpc=0;}
            }
            else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-proofRT")>=0)
            {
                // Use the active gameplay camera for proofs when a hidden window has no backbuffer.
                var cam=walk.view;
                var before=cam.targetTexture;
                int w=Screen.width,h=Screen.height;
                proofSurface=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                cam.targetTexture=proofSurface;
                var render=new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=proofSurface};
                if(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam,render))
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam,render);
                Debug.Log("[Campaign] proof camera "+cam.name+" "+cam.enabled+" "+w+"x"+h);
                try
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    var old=RenderTexture.active;
                    try
                    {
                        if(live203Enabled && isolatedCampaignProof && label is "06-first203" or "08-encounter203")
                        {
                            string phase=label=="06-first203"?"first":"again";
                            CheckCampaign(game.frame.targets.Where(t=>t.rival?.team==1).Count(t=>game.Visible203(t,phase))==2,"203 both rendered "+phase);
                        }
                        RenderTexture.active=proofSurface;
                        tex=new Texture2D(w,h,TextureFormat.RGB24,false);
                        tex.ReadPixels(new Rect(0,0,w,h),0,0);
                        tex.Apply();
                    }
                    finally {RenderTexture.active=old;}
                }
                finally
                {
                    cam.targetTexture=before;
                    RenderTexture.ReleaseTemporary(proofSurface);
                    proofSurface=null;
                }
            }
            else tex=ScreenCapture.CaptureScreenshotAsTexture();
            if(!tex){CheckCampaign(false,"capture "+label);yield break;}
            byte[] png=tex.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(campaignFolder,label+".png"),png);
            bool captionPainted=captionFrame!=null && HasCaptionGlyphs(tex,game.PatrolCaptionTextWidth);
            if(captionPainted)
            {
                using var sha=System.Security.Cryptography.SHA256.Create();
                string hash=BitConverter.ToString(sha.ComputeHash(png)).Replace("-","");
                Debug.Log($"[L202] caption-frame {captionFrame} glyphTail=True sha256={hash}");
            }
            Destroy(tex);
            Debug.Log("[Campaign] shot "+label);
            if(captionNpc>0)CheckCampaign(captionPainted,"camera captured active patrol caption pixels");
        }
        string ObserveSurrenderCapture(int npc,int sequence)
        {
            var frame=game?.frame;
            var player=game?.player;
            var target=frame?.targets?.FirstOrDefault(t=>t.id==npc);
            if(player==null || player.down>0 || target?.rival is not {surrendered:true,gesture:>.1f} pose ||
                pose.sequence!=sequence || pose.reaction!="surrender" || !game.PatrolCaptionActive(npc,sequence) ||
                game.PatrolProofAvatar(npc)!="unarmed")return null;
            var eye=PatrolProofEye;
            var point=walk.view.WorldToViewportPoint(target.Pos);
            float distance=Vector3.Distance(eye,target.Pos);
            if(distance>=16 || point.z<=0 || point.x is <0 or >1 || point.y is <0 or >1 ||
                !game.PatrolProofClear(eye,target.Pos))return null;
            return FormattableString.Invariant($"actor={player.id} time={frame.time:F4} npc={npc} sequence={sequence} cache={pose.surrenderCache} distance={distance:F2} clear=True viewport=True avatar=unarmed conscious=True frame={Time.frameCount}");
        }
        static bool HasCaptionGlyphs(Texture2D frame,float textWidth)
        {
            if(textWidth<=0)return false;
            var pixels=frame.GetPixels32();
            int matches=0,tail=0;
            int min=Mathf.Max(0,Mathf.FloorToInt(frame.width*.5f-textWidth*.5f));
            int max=Mathf.Min(frame.width,Mathf.CeilToInt(frame.width*.5f+textWidth*.5f));
            int tailStart=max-Mathf.CeilToInt(.08f*textWidth);
            for(int y=frame.height*24/100;y<frame.height*30/100;y++)
            for(int x=min;x<max;x++)
            {
                var c=pixels[y*frame.width+x];
                if(c.r<180 || c.g<145 || c.r<=c.g+10 || c.g<=c.b+22)continue;
                matches++;
                if(x>=tailStart)tail++;
            }
            return matches>=35 && tail>=15;
        }
        IEnumerator PressAt(float x,float y,bool control=false)
        {
            foreach(var kind in new[]{EventType.MouseDown,EventType.MouseUp})
            {
                proofPosition=new Vector2(x,y);
                proofClick=new Event{type=kind,button=0,clickCount=1,control=control};
                for(int i=0;i<12 && proofClick!=null;i++)yield return null;
                if(proofClick!=null){proofClick=null;CheckCampaign(false,"button "+x+"/"+y);yield break;}
            }
            yield return null;
        }
        IEnumerator ArrivalProof()
        {
            // Use an empty district. Keep effects and steps audible to detect
            // any gate, notification or footstep played during the transition.
            walk.Mix.Set(YardMix.Bus.Environment,0);
            yield return new WaitForSecondsRealtime(.35f);
            Time.captureFramerate=30;
            using(var sound=new YardProof.FilmAudio(campaignFolder))
            {
                for(int i=0;i<24;i++){sound.Record();yield return null;}
                testKey=KeyCode.G;
                for(int i=0;i<240 && (!InGame || game.state?.routes==null);i++){sound.Record();yield return null;}
                CheckCampaign(InGame && game.state?.routes?.Length==8,"hub to garage");
                if(testingDone)yield break;
                long before=game.state.me.wallet;
                for(int i=0;i<30;i++){sound.Record();yield return null;}
                float hub=sound.Peak;
                game.Command("travel",8);
                for(int i=0;i<540 && (game.map?.region!=8 || game.Loading);i++){sound.Record();yield return null;}
                for(int i=0;i<48;i++){sound.Record();yield return null;}
                CheckCampaign(game.map?.region==8 && !game.Loading && game.state.me.wallet==before-game.state.routes[7].price &&
                    game.message?.Contains("Поездка")==true,"fare still shown on arrival");
                if(testingDone)yield break;
                float entry=sound.Peak;
                testKey=KeyCode.Tab;
                for(int i=0;i<36;i++){sound.Record();yield return null;}
                CheckCampaign(game.window==Campaign.Window.Pack && sound.Peak>.001f,"inventory audible after arrival "+sound.Peak);
                CheckCampaign(entry<.0001f,"quiet hub "+hub+" and paid arrival "+entry);
            }
            if(!testingDone)FinishCampaign();
        }

        IEnumerator MixProof()
        {
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>game.window==Campaign.Window.Pause,"pause with mixer");
            var mix=walk.Mix;
            yield return PressAt(748,292);
            yield return PressAt(590,337);
            yield return PressAt(813,386);
            CheckCampaign(mix[YardMix.Bus.Steps]==50 && mix[YardMix.Bus.Environment]==95 &&
                mix[YardMix.Bus.Effects]==77 && mix[YardMix.Bus.Master]==100,"independent slider positions");
            yield return ShotCampaign("81-mixer");
            yield return PressAt(556,441);
            CheckCampaign(walk.Muted && AudioListener.volume==0,"master mute");
            yield return PressAt(556,441);
            CheckCampaign(!walk.Muted && mix[YardMix.Bus.Steps]==50 && AudioListener.volume==1,"restore channel levels");
            yield return PressAt(713,511);
            yield return Until(()=>game.window==Campaign.Window.None,"continue from mixer");
            yield return Contract("sorting");
            if(testingDone)yield break;
            var map=game.map;
            var bridge=Array.Find(map.district.decks,d=>d.kind=="bridge");
            CheckCampaign(bridge!=null && YardMix.Field(map,new Vector3((bridge.x1+bridge.x2)*.5f,bridge.y,-(bridge.z1+bridge.z2)*.5f))==FloorSound.Metal,
                "sector bridge material");
            CheckCampaign(YardMix.Field(map,game.player.Pos)==FloorSound.Concrete,"sector gate material");
            CheckCampaign(YardMix.Yard(new Vector3(6.18f,1,35),false)==FloorSound.Metal &&
                YardMix.Yard(new Vector3(-6.18f,1,35),true)==FloorSound.Metal &&
                YardMix.Yard(new Vector3(5,0,9),false)==FloorSound.Earth &&
                YardMix.Yard(new Vector3(9,0,9),true)==FloorSound.Grass &&
                YardMix.Yard(Vector3.zero,false)==FloorSound.Concrete,"four yard materials and west mirror");
            yield return Shortcut(KeyCode.Escape);
            yield return ShotCampaign("82-sector-mixer");
            CheckCampaign(mix[YardMix.Bus.Steps]==50 && mix[YardMix.Bus.Environment]==95 && mix[YardMix.Bus.Effects]==77,
                "same local levels after deployment");
            mix.Set(YardMix.Bus.Steps,0);
            CheckCampaign(mix.Steps==0 && mix.Effects>.76f && mix.Environment>.94f && AudioListener.volume==1,
                "mute only footsteps");
            mix.Set(YardMix.Bus.Steps,100);
            mix.Set(YardMix.Bus.Environment,0);
            mix.Set(YardMix.Bus.Effects,0);
            CheckCampaign(mix.Steps>.251f && mix.Steps<.252f,"minus 12 dB at full step level");
            yield return new WaitForSecondsRealtime(1.05f);
            var source=walk.view.gameObject.AddComponent<AudioSource>();
            source.spatialBlend=0;
            Time.captureFramerate=30;
            int before=mix.Transfers;
            mix.Handle(source,YardMix.MaterialSound.Tools);
            CheckCampaign(mix.Transfers==before,"no item sound with effects muted");
            using(var sound=new YardProof.FilmAudio(campaignFolder))
            {
                var foley=new[]{YardMix.MaterialSound.Open,YardMix.MaterialSound.Fabric,YardMix.MaterialSound.Tools,
                    YardMix.MaterialSound.Packed,YardMix.MaterialSound.Glass,YardMix.MaterialSound.Paper,YardMix.MaterialSound.Case};
                for(int i=0;i<396;i++)
                {
                    if(i>=6 && (i-6)%15==0)
                    {
                        int n=(i-6)/15;
                        if(n<16)mix.Footstep(source,(FloorSound)(n/4),n,.76f);
                    }
                    if(i==248)mix.Set(YardMix.Bus.Effects,100);
                    if(i>=252 && (i-252)%20==0 && (i-252)/20<foley.Length)
                        mix.Handle(source,foley[(i-252)/20]);
                    sound.Record();
                    yield return null;
                }
            }
            CheckCampaign(File.Exists(Path.Combine(campaignFolder,"game.wav")) && mix.Transfers==before+6,
                "captured four surfaces and six transfer materials");
            Destroy(source);
            FinishCampaign();
        }

        IEnumerator RunCampaignProof()
        {
            yield return null;
            if(isolatedCampaignProof)
            {
                CheckCampaign(walk.AutomatedInput,"isolated proof uses scripted input");
                if(testingDone)yield break;
            }
            if(scenario is "invitation204-host" or "invitation204-first" or "invitation204-second")
            {
                yield return Invitation204();
                yield break;
            }
            if(scenario is "install204" or "patch204")
            {
                yield return Installed204();
                yield break;
            }
            if(scenario=="field-cycle"){yield return FieldCycle();yield break;}
            if(scenario is "equip2" or "kit-film" or "alone" or "areas"){yield return FieldKitProof();yield break;}
            if(scenario=="airdrop"){yield return AirViewProof();yield break;}
            if(scenario=="air-film"){yield return AirFilm();yield break;}
            if(scenario=="airloot"){yield return AirLootProof();yield break;}
            if(scenario.StartsWith("ui05-",StringComparison.Ordinal))
            {
                var args07=Environment.GetCommandLineArgs();
                bool early=args07.Any(a=>a.StartsWith("ui07",StringComparison.Ordinal) || a is "ui08" or "ui08resume");
                int target07=args07.Any(a=>a is "ui08" or "ui08resume")?HubStop.Power:
                    args07.Contains("ui07clinic")?HubStop.Clinic:args07.Contains("ui07resume")?HubStop.Garage:
                    args07.Contains("ui07make")?HubStop.Workshop:HubStop.Vendor;
                yield return Until(()=>InGame || Ready && game!=null && (Station==0 || early && NearDesk==target07),"connected UI05",40);
                if(testingDone)yield break;
                if(!InGame)
                {
                    if(early)
                    {
                        Debug.Log($"[UI07] entry station={Station} desk={NearDesk} target={target07} position={self?.x}/{self?.z}");
                        CheckCampaign(NearDesk==target07,"prepared yard approach "+target07);
                        if(testingDone)yield break;
                        if(target07 is HubStop.Clinic or HubStop.Garage)
                        {
                            yield return YardView07(target07,target07==HubStop.Garage?1:0,"before");
                            if(testingDone)yield break;
                        }
                        if(target07==HubStop.Power)yield return ShotCampaign("ui08-panel-yard");
                        yield return Shortcut(KeyCode.F);
                    }
                    else CommandToServer("base");
                }
                yield return Until(()=>InGame && game.state?.me!=null,"entered UI05",40);
                if(testingDone)yield break;
            }
            if(scenario is "ui05-wide" or "ui05-resume" or "ui05-storage" or "ui05-claim" or "ui05-claim-b"){yield return StorageProof05();yield break;}
            if(scenario.StartsWith("ui05-",StringComparison.Ordinal))
            {
                var options=Environment.GetCommandLineArgs();
                string mode=options[Array.IndexOf(options,"-mode05")+1];
                if(mode is "ui08" or "ui08resume"){yield return UI08Probe(mode);yield break;}
                if(mode.StartsWith("ui07",StringComparison.Ordinal)){yield return UI07Probe(mode);yield break;}
                if(mode is "map" or "mapraid" or "mapresume")yield return MapProof06(mode);
                else if(mode.StartsWith("comms",StringComparison.Ordinal))yield return CommsProof06();
                else yield return CoopProof05();
                yield break;
            }
            if(scenario.StartsWith("ui04-",StringComparison.Ordinal)){yield return PairProof04();yield break;}
            if(scenario=="ui03-hit"){yield return UI03HitProof();yield break;}
            if(scenario=="ui03-wheel"){yield return UI03WheelProof();yield break;}
            if(scenario=="ui03-kit"){yield return UI03KitProof();yield break;}
            if(scenario is "ui03-medic" or "ui03-patient"){yield return UI03CareProof();yield break;}
            if(scenario=="care" || scenario=="care-film"){yield return CareProof();yield break;}
            if(RootSlotTest(scenario)){yield return RootSlotProof();yield break;}
            if(scenario=="ui02" || scenario=="ui02-resume"){yield return UI02Proof();yield break;}
            if(scenario=="menu" || scenario=="hub"){yield return TitleProof();yield break;}
            if(scenario=="room-host" || scenario=="room-guest")
            {
                bool visitor=scenario=="room-guest";
                yield return InvitationProof(visitor);
                if(testingDone)yield break;
                bool extended=Array.IndexOf(Environment.GetCommandLineArgs(),"-roomOrder")>=0;
                scenario=extended?(visitor?"dispatcher":"crew"):(visitor?"twin":"duo");
            }
            if(Application.isBatchMode && isolatedCampaignProof && scenario is "delivery-a" or "delivery-b" &&
                Environment.GetCommandLineArgs().Contains("-revisit204"))
            {
                yield return Revisit204();
                yield break;
            }
            if(Continuity204 && Environment.GetCommandLineArgs().Contains("-resume204"))
            {
                yield return ResumePatrol204();
                yield break;
            }
            if(live203Enabled && isolatedCampaignProof && Environment.GetCommandLineArgs().Contains("-reload203"))
            {
                yield return Reload203();
                yield break;
            }
            yield return Until(()=>Ready && game!=null && !InGame && Station==0,"campaign courtyard",18);
            if(testingDone)yield break;
            if(scenario=="ui03-lenses"){yield return UI03LensesProof();yield break;}
            if(scenario=="ui01"){yield return UI01Proof();yield break;}
            if(isolatedCampaignProof && Application.isBatchMode && scenario.EndsWith("-a",StringComparison.Ordinal) &&
                Array.IndexOf(Environment.GetCommandLineArgs(),"-friend204")>=0)
            {
                RequestRoom("list");
                yield return Until(()=>room?.routes!=null && !waitingRoom,"204 routes");
                if(testingDone)yield break;
                selectedRoute=Array.FindIndex(room.routes,r=>r.ip==Environment.GetEnvironmentVariable("SDVIG_ROUTE_204"));
                CheckCampaign(selectedRoute>=0,"204 approved interface");
                if(testingDone)yield break;
                RequestRoom("open");
                yield return Until(()=>Sharing && !waitingRoom,"204 room opened");
                if(testingDone)yield break;
                var ticket=Path.Combine(campaignFolder,"join.tmp");
                File.WriteAllText(ticket,room.invitation);
                File.Move(ticket,Path.Combine(campaignFolder,"join.once"));
            }
            if(PatrolContactProof || scenario is "settlement-a" or "settlement-b" or "delivery-a" or "delivery-b" or "ordinary-a" or "ordinary-b")
            {yield return SettlementWalkProof();yield break;}
            if(scenario is "foundation-a" or "foundation-b" or "hub-a" or "hub-b"){yield return FoundationProof();yield break;}
            if(scenario is "raid-runner" or "raid-partner"){yield return RaidDeliveryProof();yield break;}
            int who=self.id;
            if(scenario=="arrival"){yield return ArrivalProof();yield break;}
            if(scenario=="economy-film")
            {
                Time.captureFramerate=30;
                Application.targetFrameRate=30;
                recording=true;
                StartCoroutine(CaptureCampaign());
            }
            yield return ShotCampaign("01-yard");
            if(scenario=="mix"){Open();yield return ShotCampaign("80-yard-mixer");Resume();}
            if(scenario=="moves" || scenario=="moves-film"){yield return MotionProof();yield break;}
            if(scenario=="fallen"){yield return FallenProof();yield break;}
            if(scenario=="cadence"){yield return CadenceProof();yield break;}
            if(scenario=="weather"){yield return WeatherProof();yield break;}
            if(scenario=="box"){yield return ServiceProof();yield break;}
            if(scenario=="lid-film"){yield return LidFilm();yield break;}
            if(scenario=="film"){yield return CampaignFilm();yield break;}
            campaignForward=1;
            yield return Until(()=>self!=null && Station<0,"left checkpoint");
            campaignForward=-1;
            yield return Until(()=>self!=null && Station==0,"came back to checkpoint");
            campaignForward=0;
            if(scenario=="local")
            {
                yield return Shortcut(KeyCode.F1);
                CheckCampaign(help,"key bindings opened");
                yield return ShotCampaign("01-keys");
                yield return Shortcut(KeyCode.F1);
                if(ModernHub)yield return CheckModernHub();
                else
                {
                    yield return Shortcut(KeyCode.E);
                    CheckCampaign(dispatch,"legacy checkpoint panel opened");
                }
                yield return ShotCampaign("01-checkpoint");
            }
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && !dispatch && game.state.me.zone==0 && game.state.me.id==who && game.state.missions.Length==3,"enter base, same profile");
            if(testingDone)yield break;
            yield return ShotCampaign("02-contracts");
            if(scenario=="district-jobs")
            {
                int job=game.state.missions[0].id;
                yield return PressAt(138,610);
                yield return Until(()=>game.Accepted(job),"district job accepted");
                yield return PressAt(336,610);
                yield return Until(()=>game.page==Campaign.Page.Garage,"district garage link");
                yield return ShotCampaign("03-garage");
                yield return PressAt(291,40);
                yield return PressAt(1086,119);
                yield return Until(()=>game.depot==Campaign.Depot.Trade && game.stock?.zone==0,"four faction desks");
                yield return ShotCampaign("04-factions");
                FinishCampaign();yield break;
            }
            if(scenario=="duty"){yield return DutyProof();yield break;}
            if(scenario=="local")
            {
                yield return Shortcut(KeyCode.Tab);
                CheckCampaign(game.window==Campaign.Window.Pack,"base inventory");
                yield return Shortcut(KeyCode.Escape);
                yield return Shortcut(KeyCode.F1);
                CheckCampaign(game.window==Campaign.Window.Help,"base help");
                yield return ShotCampaign("02-help");
                yield return Shortcut(KeyCode.Escape);
                yield return Shortcut(KeyCode.G);
                yield return Until(()=>Ready && !InGame && self!=null && self.id==who,"back at checkpoint");
                FinishCampaign();yield break;
            }
            if(scenario=="base"){FinishCampaign();yield break;}
            if(scenario=="patrol"){yield return PatrolProof();yield break;}
            if(scenario is "all-regions" or "collector" or "collector-film"){yield return TourProof();yield break;}
            if(scenario=="tower"){yield return TowerProof();yield break;}
            if(scenario=="reload-film"){yield return ReloadFilm();yield break;}
            if(scenario=="shift-film"){yield return ShiftFilm();yield break;}
            if(scenario is "range-audio" or "model-audio"){yield return RangeAudioProof();yield break;}
            if(scenario=="feel-film"){yield return RangeFilm();yield break;}
            if(scenario=="draft2"){yield return GearProof();yield break;}
            if(scenario=="catalog"){yield return CatalogProof();yield break;}
            if(scenario=="trade2"){yield return FactionProof();yield break;}
            if(scenario=="airorder"){yield return AirOrderProof();yield break;}
            if(scenario=="clothes")
            {
                yield return Shortcut(KeyCode.Tab);
                yield return Until(()=>game.stock?.items?.Length==7 && game.PortraitActive,"warehouse fixture");
                yield return ShotCampaign("144-clothes");
                yield return PressAt(1050,300);
                yield return Until(()=>game.stock.chest?.key=="coat23","vest slot");
                yield return PressAt(1050,300);
                yield return Until(()=>game.stock.head?.key=="helm24","helmet slot");
                yield return PressAt(1050,300);
                yield return Until(()=>Array.Exists(game.stock.bag,i=>i.key=="defib"),"packed field supplies");
                if(testingDone)yield break;
                yield return PressAt(460,596);
                yield return ShotCampaign("145-armor");
                yield return PressAt(460,675);
                yield return ShotCampaign("146-helmet");
                yield return PressAt(1012,299);
                yield return Until(()=>game.stock.head?.id>0!=true && Array.Exists(game.stock.items,i=>i.key=="helm24"),"helmet returned");
                FinishCampaign();yield break;
            }
            if(scenario=="work")
            {
                yield return Shortcut(KeyCode.Tab);
                yield return PressAt(693,70);
                yield return Until(()=>game.depot==Campaign.Depot.Craft,"workbench");
                if(testingDone)yield break;
                yield return PressAt(938,317);
                yield return ShotCampaign("120-batch");
                yield return PressAt(1124,630);
                yield return Until(()=>game.state.making?.qty==15,"15 reserved");
                if(testingDone)yield break;
                yield return ShotCampaign("121-timer");
                yield return Shortcut(KeyCode.G);
                yield return Until(()=>!InGame && Ready,"out of workshop during craft");
                yield return new WaitForSecondsRealtime(3.2f);
                yield return Shortcut(KeyCode.G);
                yield return Until(()=>InGame && game.stock?.zone==0 && StockCount("pouch")==15,"batch finished away from desk");
                FinishCampaign();yield break;
            }
            if(scenario=="parts")
            {
                yield return Shortcut(KeyCode.Tab);
                yield return Until(()=>game.stock?.items?.Length==56 && game.PortraitActive,"catalogue and 3D portrait");
                if(testingDone)yield break;
                CheckCampaign(game.stock.items[0].links?.Length>=2,"compatible items sent");
                game.proofHover=new Vector2(206,211);
                yield return ShotCampaign("116-related");
                game.proofHover=new Vector2(206,335);
                yield return ShotCampaign("117-inverse");
                game.proofHover=null;
                yield return PressAt(229,711);
                yield return ShotCampaign("118-industrial");
                yield return PressAt(229,711);
                yield return ShotCampaign("119-office");
                FinishCampaign();yield break;
            }
            if(scenario=="regions" || scenario=="crossing" || scenario=="garage")
            {yield return RegionProof();yield break;}
            if(scenario=="merchants" || scenario=="merchants-film"){yield return MerchantProof();yield break;}
            if(scenario=="expedition" || scenario=="expedition-film" || scenario=="route"){yield return ExpeditionProof();yield break;}
            if(scenario=="medic"){yield return MedicProof();yield break;}
            if(scenario=="recovery" || scenario=="courier"){yield return RecoveryProof();yield break;}
            if(scenario=="mix"){yield return MixProof();yield break;}
            if(scenario=="surfaces"){yield return SurfaceProof();yield break;}
            if(scenario=="duo" || scenario=="twin"){yield return SharedProof();yield break;}
            if(scenario=="economy" || scenario=="economy-film" || scenario=="economy-crew" || scenario=="supplier")
            {yield return SupplyProof();yield break;}
            if(scenario=="stock"){yield return StockProof();yield break;}
            if(scenario=="inventory"){yield return InventoryProof();yield break;}
            if(scenario=="inventory-film"){yield return InventoryFilm();yield break;}
            if(scenario=="district"){yield return DistrictProof();yield break;}
            if(scenario=="outing"){yield return OutingProof();yield break;}
            if(scenario=="optics"){yield return ViewsProof();yield break;}
            if(scenario=="crew" || scenario=="dispatcher")
            {
                yield return CrewTrade(scenario=="dispatcher");
                if(testingDone)yield break;
            }
            yield return PressAt(1127,538);
            yield return Until(()=>game.window==Campaign.Window.Lines && game.Accepted(game.Choice),"accept and open remote panel");
            yield return ShotCampaign("03-remote");
            if(scenario=="dispatcher"){yield return DispatcherProof();yield break;}
            if(scenario=="pair" || scenario=="crew"){yield return PairProof(who);yield break;}
            game.Open(Campaign.Window.None);
            yield return PressAt(735,34);
            yield return Until(()=>game.page==Campaign.Page.Skills,"skills");
            yield return ShotCampaign("04-skills");
            yield return PressAt(163,316);
            yield return Until(()=>game.state.me.progress.points==0,"spend point");
            yield return PressAt(862,33);
            yield return ShotCampaign("05-base");
            if(!game.state.manual)
            {
                yield return PressAt(580,35);
                yield return Until(()=>game.page==Campaign.Page.Bag,"bag workbench");
                yield return ShotCampaign("06-bag");
                int rev=game.state.revision;
                yield return PressAt(272,230);
                yield return Until(()=>game.state.revision>rev,"add item");
                yield return PressAt(885,102);
                yield return Until(()=>game.state.revision>rev+1,"undo own edit");
            }
            yield return PressAt(450,35);
            yield return Until(()=>game.page==Campaign.Page.Rack,"equipment workbench");
            yield return ShotCampaign("07-workshop");
            yield return PressAt(160,176);
            yield return PressAt(726,575);
            yield return ShotCampaign("08-preview");
            yield return PressAt(973,678);
            yield return Until(()=>game.state.rackRevision>1,"server accepted preview");
            yield return PressAt(1226,687);
            yield return Until(()=>game.map?.id==-1 && game.player!=null,"range");
            yield return ShotCampaign("09-range");
            game.proofAim=true;
            yield return new WaitForSecondsRealtime(.3f);
            yield return ShotCampaign("10-view");
            game.proofAim=false;
            game.Move(0,0,false,true);
            yield return Until(()=>game.player.shots>0,"range feedback");
            game.Move(0,0,false,false);
            yield return ShotCampaign("11-hit");
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>InGame && !game.InField,"base after range");
            foreach(string goal in new[]{"relay","drone","sorting"})
            {
                var m=Array.Find(game.state.missions,a=>a.goal==goal);
                game.Select(m.id);
                yield return PressAt(1204,658);
                yield return Until(()=>game.map?.id==m.id && game.player!=null,"deployed "+goal);
                if(testingDone)yield break;
                CheckCampaign(game.map.district.stairs.Length==6 && game.map.blocks.Length>100 && game.frame.players.Length>=1,"district "+goal);
                yield return ShotCampaign("12-"+goal);
                yield return Shortcut(KeyCode.M);
                CheckCampaign(game.window==Campaign.Window.Map,"field map");
                yield return ShotCampaign("13-"+goal);
                yield return Shortcut(KeyCode.Q);
                yield return Shortcut(KeyCode.Tab);
                CheckCampaign(game.window==Campaign.Window.Pack,"pack from map");
                if(goal=="sorting")yield return ShotCampaign("14-pack");
                yield return Shortcut(KeyCode.Tab);
                yield return Shortcut(KeyCode.E);
                yield return Until(()=>game.window==Campaign.Window.Report,"return and report "+goal);
                if(goal=="sorting")yield return ShotCampaign("15-report");
                game.Open(Campaign.Window.None);
            }
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>Ready && !InGame && self!=null && self.id==who && Station==0,"back to yard");
            yield return ShotCampaign("16-home");
            FinishCampaign();
        }
        IEnumerator CheckModernHub()
        {
            yield return new WaitForEndOfFrame();
            CheckCampaign(ModernHub && Station==0 && !InGame && !menu && !help && !dispatch && !inspection,
                $"hub ready: modern={ModernHub} station={Station} game={InGame} menu={menu} help={help} dispatch={dispatch} inspection={inspection}");
            if(testingDone)yield break;
            CheckCampaign(walk.Job==null && state.order==null && round?.points?.Length==0,
                $"no yard tasks: job={walk.Job!=null} order={state.order!=null} checkpoints={round?.points?.Length}");
            // JsonUtility can materialize a null inline object as a default ticket.
            var ticket=state.duty;
            bool empty=ticket==null || (ticket.serial==0 && ticket.qty==0 && ticket.reward==0 && ticket.have==0 &&
                !ticket.paid && string.IsNullOrEmpty(ticket.key) && string.IsNullOrEmpty(ticket.name));
            CheckCampaign(empty && attendant==null,
                $"no checkpoint duty: ticket={ticket!=null} serial={ticket?.serial} attendant={attendant!=null}");
            CheckCampaign(!walk.supply.gameObject.activeSelf && !walk.ServiceVisible && !AtCase &&
                walk.east.DemoCleared && walk.west.DemoCleared,"sample case and collision removed in both layouts");
            foreach(var layout in new[]{walk.east,walk.west})
            {
                // Check the plant itself even when its entire mirrored layout is inactive.
                CheckCampaign(layout.stations.Length==4 && Array.TrueForAll(layout.stations,s=>
                    !s.anchor.parent.parent.gameObject.activeSelf && !s.anchor.parent.gameObject.activeInHierarchy),
                    "console and three conveyors disabled in "+layout.root.name);
            }
            CheckCampaign(hubRoot && hubRoot.gameObject.activeInHierarchy && hubRoot.childCount>0,"hub services present");
            for(int i=1;i<=HubStop.Count;i++)
                if(HubStop.At(i,walk.West).Worker>0)
                    CheckCampaign(hosts[i]!=null && hosts[i].Root.gameObject.activeInHierarchy,"service worker "+i);
            if(testingDone)yield break;
            // Shortcut waits for a handler. These keys must be ignored for a full Update.
            foreach(var key in new[]{KeyCode.E,KeyCode.Tab,KeyCode.Q})
            {
                testKey=key;
                yield return null;
                testKey=KeyCode.None;
                CheckCampaign(Ready && !InGame && !dispatch && !inspection && !menu,"no legacy panel on "+key);
                if(testingDone)yield break;
            }
            yield return Until(()=>string.IsNullOrEmpty(hint) || Time.unscaledTime>=hintUntil,"startup notice cleared",6);
        }
        IEnumerator TitleProof()
        {
            yield return Until(()=>front && worlds.Count==0,"fresh title");
            yield return ShotCampaign("122-start");
            yield return PressAt(120,316);
            CheckCampaign(titlePage==TitlePage.Create,"open create");
            yield return PressAt(492,106+183);
            yield return PressAt(760,106+25);
            yield return PressAt(770,106+469);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hubWest")>=0)yield return PressAt(500,106+110);
            CheckCampaign(draft.rules.keepGear && draft.rules.mode==4,"custom rules");
            yield return ShotCampaign("123-new");
            yield return PressAt(279,106+508);
            yield return PressAt(279,106+508);
            yield return Until(()=>Ready && self!=null,"joined new slot",18);
            if(testingDone)yield break;
            yield return CheckModernHub();
            if(testingDone)yield break;
            yield return ShotCampaign("123-hub");
            yield return Shortcut(KeyCode.H);
            yield return ShotCampaign("123-hub-clean");
            yield return Shortcut(KeyCode.H);
            string original=socket.World;
            int playerId=self.id;
            CheckCampaign(Guid.Parse(original).ToString("N")==draft.id,"slot bound to server");
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.state.manual && game.state.keepGear && game.state.difficulty==1,"rules received");
            if(scenario=="hub")
            {
                var cash=game.state.me.wallet;
                yield return Shortcut(KeyCode.J);
                yield return Until(()=>game.page==Campaign.Page.Garage && game.state.routes?[0].garage!=null,"garage projects");
                if(testingDone)yield break;
                yield return PressAt(327,124);
                yield return Until(()=>game.garageProject,"garage upgrade open");
                yield return ShotCampaign("124-garage-project");
                yield return PressAt(120,202);
                yield return Until(()=>!game.garageProject,"garage routes restored");
                yield return PressAt(441,33);
                yield return Until(()=>game.page==Campaign.Page.Rack,"new player workshop");
                yield return PressAt(1212,688);
                yield return Until(()=>game.previewMotion!=null && game.player!=null &&
                    game.state.me.gear[0].kind=="ks-m" && game.state.me.stats.delay==80,"fresh KS-M sample at 750");
                if(testingDone)yield break;
                yield return Shortcut(KeyCode.E);
                yield return Until(()=>!game.InField && game.state.me.wallet==cash && game.state.me.gear[0].kind=="shift","free trial returned");
                if(testingDone)yield break;
            }
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>Ready && !InGame && self!=null,"return checkpoint");
            Open();
            yield return PressAt(130,507);
            yield return Until(()=>front && worlds.Count==1 && worlds[0].id==draft.id,"discover saved world");
            yield return PressAt(130,374);
            yield return Until(()=>titlePage==TitlePage.Load,"load menu");
            yield return ShotCampaign("124-saves");
            yield return Shortcut(KeyCode.Escape);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return PressAt(150,259);
            yield return Until(()=>Ready && self!=null && socket.World==original && self.id==playerId,"resume same player and world",18);
            if(testingDone)yield break;
            yield return CheckModernHub();
            if(testingDone)yield break;
            yield return ShotCampaign("125-continued");
            if(scenario=="hub")yield return HubProof();
            FinishCampaign();
        }
        IEnumerator FoundationProof()
        {
            bool hub=scenario is "hub-a" or "hub-b";
            bool first=scenario is "foundation-a" or "hub-a";
            string peerFolder=Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,
                first?"b":"a","CampaignProof");
            int who=self.id;
            string world=socket.World;
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.state?.me?.id==who && game.state.me.zone==0 &&
                game.page==Campaign.Page.Board && game.state.missions?.Length>0 &&
                game.state.team?.Length==2 && game.state.team.All(m=>m.zone==0),"both profiles at the hub board",30);
            if(testingDone)yield break;
            int peer=game.state.team.Single(m=>m.id!=who).id;
            var outskirts=game.state.routes.Single(r=>r.id==1);
            CheckCampaign(outskirts.open && outskirts.price==0,"free Outskirts route");
            if(testingDone)yield break;
            Debug.Log($"[Foundation] hub world={world} actor={who} peer={peer} board={game.state.missions.Length}");
            yield return ShotCampaign("01-hub");
            if(testingDone)yield break;
            if(hub)
            {
                yield return HubAcceptanceProof(first,who,peer,world,peerFolder);
                if(testingDone)yield break;
            }
            File.WriteAllText(Path.Combine(campaignFolder,"hub-ready"),"ready");
            yield return Until(()=>File.Exists(Path.Combine(peerFolder,"hub-ready")),"both saw the hub",20);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>Ready && !InGame && self?.id==who && Station==0,"back at the checkpoint");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Y);
            yield return Until(()=>InGame && game.map?.region==1 && !game.Loading && game.player?.id==who &&
                game.stock?.zone==game.map.id && game.frame?.players?.Any(p=>p.id==peer)==true,
                "both players in the live Outskirts frame",40);
            if(testingDone)yield break;
            var map=game.map;
            var before=game.player.Pos;
            if(hub)
            {
                yield return Until(()=>game.state?.me?.zone==map.id,"wallet frame after free departure");
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==hubWallet,"free departure preserved the wallet");
                if(testingDone)yield break;
                Debug.Log($"[Hub] free-route wallet={hubWallet} map={map.id}");
            }
            yield return FollowTrail(new Trail {points=new[]{new Vector2(map.startX+(first?-1.5f:1.5f),map.startZ-5)}});
            if(testingDone)yield break;
            var after=game.player.Pos;
            CheckCampaign((after-before).sqrMagnitude>4,"moved at least two metres with campaign input");
            if(testingDone)yield break;
            File.WriteAllText(Path.Combine(campaignFolder,"walked"),"ready");
            yield return Until(()=>File.Exists(Path.Combine(peerFolder,"walked")) &&
                game.frame?.players?.Any(p=>p.id==peer)==true,"both walked in the shared district",30);
            if(testingDone)yield break;
            Debug.Log(FormattableString.Invariant(
                $"[Foundation] field world={world} actor={who} peer={peer} map={map.id} seed={map.seed} size={map.width}x{map.depth} metres={Vector3.Distance(before,after):F2}"));
            yield return ShotCampaign("02-field");
            if(!testingDone)FinishCampaign();
        }

        void FinishCampaign()
        {
            if(testingDone)return;
            testingDone=true;
            Debug.Log("[Campaign] complete");
            Application.Quit(0);
        }
    }
}

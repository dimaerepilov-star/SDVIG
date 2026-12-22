using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        // Two separate inventories and sockets in a disposable expedition.
        IEnumerator FieldCycle()
        {
            yield return Until(()=>InGame && game?.player!=null && !game.Loading && game.stock?.bag!=null,"resumed expedition",24);
            if(testingDone)yield break;
            var mine=game.reloadPose;
            var motion=game.previewMotion;
            CheckCampaign(motion!=null && motion.AudioReady && mine.Ready && game.state.me.stats.delay==80 &&
                game.player.ammo==11 && game.player.reserve==11,"field model and initial stock");
            if(testingDone)yield break;
            using(var friend=new YardSocket(address,"",directory,2))
            {
                StartCoroutine(ReceiveHelper(friend));
                yield return Until(()=>game.frame.players.Length==2,"second local game profile");
                if(testingDone)yield break;
                var me=game.state.me;
                var id=System.Array.Find(game.frame.players,p=>p.id!=me.id).id;
                CampaignData.Actor Partner()=>System.Array.Find(game.frame.players,p=>p.id==id);
                yield return Until(()=>game.VisitorMotion(id)!=null,"visible partner");
                if(testingDone)yield break;
                var other=game.VisitorMotion(id);
                game.Look(-7,12);game.Move(0,0,false,false);
                yield return HoldFrames(15);
                void Send(bool fire)=>friend.Send(JsonUtility.ToJson(new CampaignData.InputPacket{
                    input=new CampaignData.Keys{zone=me.zone,yaw=-1.98f,fire=fire}}));
                Send(true);
                yield return Until(()=>Partner()?.shots>=2,"partner events");
                Send(false);
                if(testingDone)yield break;
                friend.Send(JsonUtility.ToJson(new CampaignData.Request{type="reload",id=me.zone}));
                yield return Until(()=>other.Displacement>.65f,"other avatar in motion");
                if(testingDone)yield break;
                yield return ShotCampaign("174-partner");
                yield return Until(()=>Partner()?.reload==0 && other.Weight==0 && other.Displacement<.001f,"other avatar returned to rest");
                if(testingDone)yield break;
                CheckCampaign(Partner().ammo==11 && Partner().reserve==11-Partner().shots && other.Cycles==1 && other.Cues==(other.Ready?4:0) &&
                    mine.Cycles==0 && mine.Cues==0 && game.player.reserve==11,"independent stock and local audio");
                game.Look(-54,15);
                float end=Time.unscaledTime+4;
                while(!testingDone && game.player.shots<3 && Time.unscaledTime<end)
                {
                    game.Move(0,0,false,true);
                    yield return null;
                }
                game.Move(0,0,false,false);
                yield return HoldFrames(11);
                int count=game.player.shots;
                CheckCampaign(count>=3 && count<=4 && motion.Pulses==count && game.player.ammo==11-count,"field events and mix");
                if(testingDone)yield break;
                yield return Shortcut(KeyCode.R);
                yield return Until(()=>mine.Displacement>.65f,"personal animation");
                if(testingDone)yield break;
                yield return ShotCampaign("175-field");
                yield return Until(()=>game.player.reload==0 && mine.Weight==0 && game.player.ammo==11,"personal cycle finished");
                CheckCampaign(game.player.reserve==11-count && mine.Cycles==1 && mine.Cues==4 && mine.Displacement<.001f &&
                    other.Cycles==1,"field reserve consumed once");
            }
            FinishCampaign();
        }

        IEnumerator RangeAudioProof()
        {
            bool all=scenario=="model-audio";
            foreach(string key in all?Campaign.Samples:new[]{"ks-d","promyslovik"})
            {
                if(key=="shift")game.Command("range");
                else
                {
                    if(game.state.rack[0].kind!=key)
                    {
                        game.Command("fit",0,key,game.state.rackRevision,modern:true);
                        yield return Until(()=>game.state.rack[0].kind==key,"draft "+key);
                        if(testingDone)yield break;
                    }
                    game.Command("range",rev:game.state.rackRevision,modern:true,take:true);
                }
                yield return Until(()=>game.map?.id==-1 && game.player!=null && !game.Loading,"trial "+key);
                if(testingDone)yield break;
                if(all)
                {
                    CheckCampaign(game.state.me.gear[0].kind==key && ModelAudio.For(key)!=null &&
                        game.previewMotion.AudioReady && game.reloadPose.Ready,"local mix "+key);
                    if(testingDone)yield break;
                }
                int marks=game.state.me.stats.rays;
                yield return HoldFrames(6);
                game.Move(0,0,false,true);
                yield return Until(()=>game.player.shots>0,"single input");
                game.Move(0,0,false,false);
                yield return Until(()=>game.EndMarks==marks,"all endpoints");
                if(testingDone)yield break;
                CheckCampaign(game.ContactSounds==1 && game.player.shots==marks && game.previewMotion.Pulses==1,
                    $"{key} marks={game.EndMarks} hits={game.player.hits} sounds={game.ContactSounds}");
                if(testingDone)yield break;
                if(!all || key=="promyslovik")yield return ShotCampaign("audio-"+key);
                if(all)
                {
                    yield return Shortcut(KeyCode.R);
                    yield return Until(()=>game.reloadPose.Cycles==1 && game.player.reload==0,"reload "+key);
                    if(testingDone)yield break;
                    CheckCampaign(game.reloadPose.Cues==4,"four reload cues "+key);
                    if(testingDone)yield break;
                }
                yield return Shortcut(KeyCode.E);
                yield return Until(()=>!game.InField,"return from trial");
                if(testingDone)yield break;
            }
            FinishCampaign();
        }

        IEnumerator ShiftFilm()
        {
            game.Command("range");
            yield return Until(()=>game.map?.id==-1 && game.player!=null && !game.Loading,"personal trial");
            if(testingDone)yield break;
            var pose=game.reloadPose;
            CheckCampaign(game.state.me.gear[0].kind=="shift" && pose.Ready,"Smena and audio");
            if(testingDone)yield break;
            Time.captureFramerate=30;
            Application.targetFrameRate=30;
            yield return HoldFrames(12);
            recording=true;
            StartCoroutine(CaptureCampaign());
            yield return HoldFrames(20);
            foreach(bool empty in new[]{false,true})
            {
                int cues=pose.Cues;
                float deadline=Time.unscaledTime+8;
                while(!testingDone && Time.unscaledTime<deadline &&
                    (empty?game.player.reload<=0:game.player.ammo==game.state.me.maxAmmo))
                {
                    game.Move(0,0,false,true);
                    yield return null;
                }
                game.Move(0,0,false,false);
                CheckCampaign(empty?game.player.reload>0:game.player.ammo<game.state.me.maxAmmo,"range input");
                if(testingDone)yield break;
                if(!empty)
                {
                    yield return HoldFrames(13);
                    yield return Shortcut(KeyCode.R);
                    yield return Until(()=>game.player.reload>0,"partial cycle");
                }
                float travel=0,peak=0,grip=0;
                while(!testingDone && game.player.reload>0)
                {
                    travel=Mathf.Max(travel,pose.SlideTravel);
                    peak=Mathf.Max(peak,pose.Displacement);
                    grip=Mathf.Max(grip,pose.GripError);
                    yield return null;
                }
                yield return HoldFrames(23);
                int expected=empty?(ModelAudio.For("shift")!=null?6:5):4;
                CheckCampaign(grip<.005f,$"Smena grip deviation {grip*1000:F2} mm");
                CheckCampaign(peak>1 && (empty?travel>.32f:travel==0) && pose.Cues-cues==expected &&
                    pose.SlideTravel==0 && pose.Displacement==0 && game.player.ammo==game.state.me.maxAmmo,
                    $"Smena empty={empty} travel={travel:F3} insert={peak:F2} cues={pose.Cues-cues} and reset");
                if(testingDone)yield break;
            }
            recording=false;
            yield return Until(()=>filmClosed,"Smena film");
            FinishCampaign();
        }

        IEnumerator ReloadFilm()
        {
            long funds=game.state.me.wallet;
            string owned=game.state.me.gear[0].kind;
            yield return PressAt(441,33);
            yield return Until(()=>game.page==Campaign.Page.Rack,"open workshop");
            if(testingDone)yield break;
            yield return ShotCampaign("171-sample");
            yield return PressAt(1212,688);
            yield return Until(()=>game.map?.id==-1 && game.player!=null,"workshop trial");
            if(testingDone)yield break;
            var motion=game.previewMotion;
            var pose=game.reloadPose;
            CheckCampaign(motion!=null && motion.AudioReady && pose.Ready && game.state.me.stats.delay==80,"750 and full mix");
            if(testingDone)yield break;
            yield return HoldFrames(16);
            yield return ShotCampaign("172-range");
            int total=0;
            float worst=0;
            IEnumerator WaitInput(int frames)
            {
                for(int i=0;i<frames;i++){game.Move(0,0,false,false);yield return null;}
            }
            IEnumerator Burst(int length)
            {
                int first=Time.frameCount;
                float deadline=Time.unscaledTime+5;
                total+=length;
                while(!testingDone && game.player.shots<total && Time.unscaledTime<deadline)
                {
                    game.Move(0,0,false,true);
                    yield return null;
                    if(game.proofAim && game.player.reload<=0)
                    {
                        var pixel=Vector2.Scale(motion.Sight-motion.Projected,new Vector2(Screen.width,Screen.height));
                        worst=Mathf.Max(worst,pixel.magnitude);
                    }
                }
                game.Move(0,0,false,false);
                CheckCampaign(game.player.shots==total && motion.Pulses==total,
                    "750 events "+total+" / span "+(Time.frameCount-first)+" frames");
            }
            IEnumerator Cycle(bool manual)
            {
                int n=manual?1:2;
                var saved=game.CameraAngle;
                if(manual)yield return Shortcut(KeyCode.R);
                yield return Until(()=>game.player.reload>0,"action started "+n);
                if(testingDone)yield break;
                float last=0,peak=0,error=0;
                int start=Time.frameCount;
                bool smooth=true;
                while(game.player.reload>0 && !testingDone && Time.frameCount-start<125)
                {
                    if(pose.Phase>=.218f && pose.Phase<=.734f)
                        error=Mathf.Max(error,pose.ReachError);
                    smooth &= pose.Phase>=last;
                    last=pose.Phase;peak=Mathf.Max(peak,pose.Displacement);
                    game.Move(0,0,false,false);
                    yield return null;
                }
                yield return WaitInput(16);
                CheckCampaign(error<.031f,"hand contact "+n+" / worst deviation "+(error*1000).ToString("F1")+"mm");
                int expected=n*4+(!manual && ModelAudio.For("ks-m")!=null?2:0);
                CheckCampaign(smooth && peak>1 && pose.Displacement<.001f && pose.Cycles==n && pose.Cues==expected &&
                    game.player.ammo==game.state.me.maxAmmo,"full cycle "+n+" / cues "+pose.Cues+" / frames "+(Time.frameCount-start-16));
                if(manual)CheckCampaign(game.CameraAngle==saved,"unchanged look across manual animation");
            }
            Time.captureFramerate=30;
            Application.targetFrameRate=30;
            recording=true;
            StartCoroutine(CaptureCampaign());
            yield return Pan(-12,3,15);
            yield return Pan(0,0,27);
            game.proofAim=true;
            yield return WaitInput(20);
            yield return Burst(4);
            if(testingDone)yield break;
            yield return WaitInput(24);
            yield return Cycle(true);
            if(testingDone)yield break;
            yield return WaitInput(16);
            game.proofAim=false;
            yield return Pan(13,0,32);
            yield return WaitInput(10);
            yield return Burst(game.state.me.maxAmmo);
            yield return Cycle(false);
            if(testingDone)yield break;
            yield return Pan(0,0,35);
            game.proofAim=true;
            yield return WaitInput(19);
            yield return Burst(6);
            if(testingDone)yield break;
            yield return WaitInput(12);
            var held=game.CameraAngle;
            yield return WaitInput(31);
            CheckCampaign(held==game.CameraAngle && Mathf.Abs(game.player.pitch*Mathf.Rad2Deg+held.y)<.09f,"no auto-return");
            game.proofAim=false;
            yield return Pan(-6,6,21);
            yield return WaitInput(23);
            recording=false;
            yield return Until(()=>filmClosed,"reload film ready");
            CheckCampaign(game.EndMarks==total && motion.Pulses==total && worst<1f,"marks "+game.EndMarks+" / max view error "+worst.ToString("0.000")+"px");
            yield return ShotCampaign("173-end");
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>!game.InField && game.previewMotion==null && game.reloadPose==null &&
                game.state.me.gear[0].kind==owned && game.state.me.wallet==funds,"trial ended, equipment and wallet preserved");
            FinishCampaign();
        }

        IEnumerator RangeFilm()
        {
            var old=game.state.me.gear[0].kind;
            game.Command("range",rev:game.state.rackRevision,modern:true,take:true);
            yield return Until(()=>game.map?.id==-1 && game.player!=null,"workshop range");
            if(testingDone)yield break;
            var motion=game.previewMotion;
            CheckCampaign(motion!=null && motion.AudioReady && game.state.me.gear[0].kind=="ks-m","sample motion");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>game.window==Campaign.Window.Pause,"motion preference");
            yield return PressAt(627,450);
            CheckCampaign(walk.Mix.CameraMotion==0 && walk.Mix.Effects==1,"independent motion control");
            yield return PressAt(785,450);
            CheckCampaign(walk.Mix.CameraMotion==65,"restore motion control");
            yield return ShotCampaign("169-camera");
            yield return Shortcut(KeyCode.Escape);
            yield return Shortcut(KeyCode.F3);
            if(testingDone)yield break;
            yield return Pan(-17,8,18);
            yield return HoldFrames(17);
            int start=game.player.shots,capacity=game.player.ammo;
            Time.captureFramerate=30;
            Application.targetFrameRate=30;
            recording=true;
            StartCoroutine(CaptureCampaign());
            // Walk across the painted line, then settle back on the centre lane.
            for(int i=0;i<39;i++)
            {
                game.Look(Mathf.SmoothStep(-17,0,i/38f),Mathf.SmoothStep(8,0,i/38f));
                game.Move(.48f,0,false,false);
                yield return null;
            }
            game.Move(0,0,false,false);
            float ViewOf(int id)
            {
                var board=System.Array.Find(game.frame.targets,t=>t.id==id);
                return Mathf.Atan2(board.x-game.player.x,game.player.z-board.z)*Mathf.Rad2Deg;
            }
            float maxError=0;
            void Compare()
            {
                if(!game.proofAim || game.player.reload>0)return;
                var error=Vector2.Scale(motion.Sight-motion.Projected,new Vector2(Screen.width,Screen.height));
                maxError=Mathf.Max(maxError,error.magnitude);
            }
            IEnumerator Sequence(int amount,bool continuous)
            {
                int shots=game.player.shots;
                float end=Time.unscaledTime+4;
                int count=motion.Pulses;
                float first=0;
                while(!testingDone && game.player.shots<shots+amount && Time.unscaledTime<end)
                {
                    game.Move(0,0,false,continuous || motion.Pulses==count);
                    yield return null;
                    Compare();
                    if(motion.Pulses>count && first==0)first=motion.Rise;
                }
                game.Move(0,0,false,false);
                yield return HoldFrames(10);
                Compare();
                CheckCampaign(game.player.shots==shots+amount && motion.Pulses==count+amount &&
                    (amount==1?motion.Opening:!motion.Opening && motion.Rise<first),"sequence "+amount+" / first "+first+" / last "+motion.Rise);
            }
            IEnumerator Steady(int frames)
            {
                var point=motion.Sight;
                var look=game.CameraAngle;
                var camera=walk.view.transform.rotation;
                for(int f=0;f<frames;f++)
                {
                    game.Move(0,0,false,false);
                    yield return null;
                    Compare();
                }
                CheckCampaign(Vector2.Distance(look,game.CameraAngle)<.0001f &&
                    (point-motion.Sight).magnitude<.00001f && Quaternion.Angle(camera,walk.view.transform.rotation)<.1f &&
                    Mathf.Abs(game.player.pitch*Mathf.Rad2Deg+look.y)<.09f,"no auto-return of dot, camera or server direction "+frames+" frames");
            }
            yield return Pan(ViewOf(2),0,16);
            game.proofAim=true;
            yield return HoldFrames(16);
            float baseline=motion.Sight.y;
            yield return Sequence(1,false);
            float afterOne=motion.Sight.y;
            CheckCampaign(afterOne>baseline+.015f,"visible rise "+((afterOne-baseline)*Screen.height).ToString("0.0")+"px");
            if(testingDone)yield break;
            yield return Steady(39);
            yield return Pan(ViewOf(2),0,18);
            yield return HoldFrames(8);
            CheckCampaign(Mathf.Abs(motion.Sight.y-baseline)<.001f,"manual input recentered");
            yield return Sequence(3,true);
            if(testingDone)yield break;
            CheckCampaign(motion.Sight.y>afterOne,"accumulated view change");
            yield return Steady(31);
            if(testingDone)yield break;
            game.proofAim=false;
            yield return Pan(ViewOf(4),0,26);
            yield return Sequence(2,true);
            if(testingDone)yield break;
            yield return Steady(17);
            yield return Pan(ViewOf(2),0,24);
            yield return Sequence(capacity-6,true);
            if(testingDone)yield break;
            yield return HoldFrames(47);
            yield return Pan(0,4,32);
            yield return HoldFrames(34);
            recording=false;
            yield return Until(()=>filmClosed,"range mix captured");
            if(testingDone)yield break;
            CheckCampaign(motion.Pulses==capacity && game.player.shots-start==capacity &&
                game.player.hits>0 && game.PlateCount>0 && maxError<1f,"live sight max error "+maxError.ToString("0.000")+"px, board reactions "+game.PlateCount);
            CheckCampaign(game.EndMarks==capacity && game.RedMarks==5,"confirmed range marks and last five");
            yield return ShotCampaign("170-workshop-range");
            yield return Shortcut(KeyCode.F3);
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>!game.InField && game.state.me.gear[0].kind==old &&
                game.previewMotion==null,"returned borrowed sample");
            FinishCampaign();
        }
    }
}

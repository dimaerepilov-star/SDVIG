using System;
using UnityEngine;
using System.Collections;
using System.IO;
using System.Linq;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        static IEnumerator ReceiveHelper(YardSocket peer)
        {
            while(!peer.Closed)
            {
                while(peer.Read(out _)){}
                yield return null;
            }
        }
        IEnumerator CareProof()
        {
            yield return Until(()=>InGame && game?.player?.body?.zones?.Length==7 && !game.Loading && game.stock?.bag!=null,
                "resumed a test expedition",24);
            if(testingDone)yield break;
            bool film=scenario=="care-film";
            // The partner has a real, independent socket, inventory and player file in the fixture.
            using(var friend=new YardSocket(address,"",directory,2))
            {
                StartCoroutine(ReceiveHelper(friend));
                yield return Until(()=>game.frame.players.Length==2,"second local game profile");
                if(testingDone)yield break;
                var me=game.state.me;
                var partner=game.frame.players.Single(p=>p.id!=me.id);
                game.Look(12,6);
                game.Move(0,0,false,false);
                yield return HoldFrames(5);
                CheckCampaign(game.player.body.bleeding==6 && game.player.down<=0,"ongoing injury before blackout");
                if(testingDone)yield break;
                if(film)
                {
                    yield return Until(()=>game.player.health<=30,"prelude to collapse");
                    if(testingDone)yield break;
                    Time.captureFramerate=30;
                    Application.targetFrameRate=30;
                    recording=true;
                    StartCoroutine(CaptureCampaign());
                    yield return Pan(15,3,32);
                }
                else
                {
                    yield return Shortcut(KeyCode.I);
                    yield return ShotCampaign("136-injury");
                    yield return Shortcut(KeyCode.I);
                }
                yield return Until(()=>game.player.body.state==1 && game.Dimming>.01f,"unconscious from bleeding",15);
                if(testingDone)yield break;
                float eye=game.Eye;
                yield return Until(()=>game.Dimming>=.26f,"iris closes");
                CheckCampaign(game.Fall==0 && Mathf.Abs(game.Eye-eye)<.005f,"vignette visible before any drop");
                if(testingDone)yield break;
                yield return Until(()=>game.Fall>.001f,"fall starts after iris");
                CheckCampaign(game.Dimming>=.44f && game.Dimming<.81f,"delay before fall");
                if(!film)yield return ShotCampaign("137-falling");
                yield return Until(()=>game.Dimming>.98f,"restricted vision");
                CheckCampaign(game.Fall<.98f,"tunnel vision before landing");
                if(!film)yield return ShotCampaign("138-vignette");
                yield return HoldFrames(film?20:7);
                CheckCampaign(!friend.Closed && game.frame.players.Length==2 && game.player.down>0 && game.player.body.bleeding==6,"await assistance");
                if(testingDone)yield break;
                friend.Send(JsonUtility.ToJson(new CampaignData.Request{type="interact",id=me.zone,text="stabilize",tile=me.id}));
                yield return Until(()=>game.frame.players.Any(a=>a.id==partner.id && a.action?.verb=="stabilize"),"partner helps in real time");
                if(!film)yield return ShotCampaign("139-stable");
                yield return Until(()=>game.player.down==0 && game.player.body.bleeding==0 && game.Dimming<.02f,"recovered with wounds");
                if(testingDone)yield break;
                CheckCampaign(game.player.body.zones[5]==18,"recovery did not reset injury");
                if(film)
                {
                    yield return Pan(10,6,40);
                    yield return HoldFrames(19);
                    recording=false;
                    yield return Until(()=>filmClosed,"blackout clip ready");
                }
                else yield return ShotCampaign("140-recovery");
                yield return Shortcut(KeyCode.I);
                yield return Until(()=>game.window==Campaign.Window.Care,"aftercare panel");
                yield return ShotCampaign("141-aftercare");
                yield return Shortcut(KeyCode.Escape);
                yield return Shortcut(KeyCode.H);
                yield return Until(()=>game.player.kits==0 && game.player.body.zones[5]>18,"one zone treated");
                if(testingDone)yield break;
                game.Command("return");
                yield return Until(()=>!game.InField && game.window==Campaign.Window.Report,"return after recovery");
                yield return PressAt(575,631);
                yield return Until(()=>game.window==Campaign.Window.Care && game.state.me.fee>0,"current injuries directly from report");
                yield return ShotCampaign("143-clinic");
                yield return PressAt(1090,635);
                yield return Until(()=>game.state.me.fee==0 && game.state.me.wallet<160000 && game.state.me.body.zones.All(v=>v==100),"clinic paid once");
            }
            FinishCampaign();
        }
    }
}

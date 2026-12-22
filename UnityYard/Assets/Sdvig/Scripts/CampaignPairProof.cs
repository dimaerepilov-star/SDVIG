using System;
using UnityEngine;
using System.Collections;
using System.IO;
#pragma warning disable 0649

namespace Sdvig.Yard
{

    public sealed partial class YardCoop
    {
        [Serializable] sealed class Trail { public Vector2[] points; public int id; }
        [Serializable] sealed class RouteFile { public Trail[] trails; }

        IEnumerator FollowTrail(Trail trail,bool walkOnly=false)
        {
            foreach(var end in trail.points)
            {
                if(recording && game?.player!=null)
                {
                    var p=game.player;
                    float a=Mathf.Atan2(end.x-p.x,p.z-end.y)*Mathf.Rad2Deg;
                    yield return Pan(a,5,Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(Mathf.DeltaAngle(game.CameraAngle.x,a))/4),6,44));
                }
                float limit=Time.unscaledTime+28;
                while(!testingDone && Time.unscaledTime<limit)
                {
                    var p=game?.player;
                    if(p==null){yield return null;continue;}
                    var diff=end-new Vector2(p.x,p.z);
                    float distance=diff.magnitude;
                    if(distance<.2f){game.Move(0,0,false,false);break;}
                    game.Look(Mathf.Atan2(diff.x,-diff.y)*Mathf.Rad2Deg,5);
                    game.Move(walkOnly?1:Mathf.Clamp(distance*1.45f,.25f,1),0,!walkOnly && distance>1.55f,false);
                    var at=Time.unscaledTime;
                    while(!testingDone && game?.player==p && Time.unscaledTime-at<.18f)yield return null;
                }
                if(testingDone)yield break;
                if(Time.unscaledTime>=limit)
                {
                    var p=game?.player;
                    CheckCampaign(false,"walk "+p?.x+" "+p?.z+" to "+end);yield break;
                }
            }
            game.Move(0,0,false,false);
            yield return new WaitForSecondsRealtime(.2f);
        }
        IEnumerator SolveLine(int id,string capture=null,int dwell=0)
        {
            CampaignData.Line Line()=>Array.Find(game.Current.lines,l=>l.id==id);
            if(capture!=null)
            {
                yield return PressAt(216,728);
                yield return ShotCampaign(capture);
            }
            for(int i=0;i<48 && !testingDone && !Line().ready;i++)
            {
                var g=Line().panel;
                int tile=ConveyorGrid.Hint(g.inlet,g.cells).Tile;
                if(tile<0){CheckCampaign(false,"invalid guide");yield break;}
                int rev=g.revisions[tile];
                yield return PressAt(230+97*(tile%4),242+97*(tile/4));
                float limit=Time.unscaledTime+4;
                while(!testingDone && !Line().ready && Line().panel.revisions[tile]==rev && Time.unscaledTime<limit)yield return null;
                if(Time.unscaledTime>=limit){CheckCampaign(false,"rotation "+id);yield break;}
                if(dwell>0)yield return HoldFrames(dwell);
            }
            CheckCampaign(!testingDone && Line().ready,"configured line "+id);
        }
        IEnumerator DispatcherProof()
        {
            var route=JsonUtility.FromJson<RouteFile>(File.ReadAllText(Path.Combine(campaignFolder,"route.json")));
            int job=game.Choice;
            yield return Until(()=>Array.Exists(game.active,a=>a.zone==job),"live map at desk");
            yield return PressAt(990,686);
            yield return SolveLine(1,"58-console");
            if(testingDone)yield break;
            yield return Until(()=>game.Current.count==1,"first start from field",40);
            yield return PressAt(525,147);
            yield return SolveLine(3);
            yield return ShotCampaign("59-remote-ready");
            yield return Until(()=>game.Current.count==2,"second start from field",55);
            if(testingDone)yield break;
            yield return PressAt(485,728);
            yield return Until(()=>game?.player!=null && game.map?.id==job && game.frame.players.Length==2,"leave desk to catch up",15);
            yield return FollowTrail(route.trails[0]);
            if(testingDone)yield break;
            yield return Until(()=>game.player.nearLine==3 && Array.TrueForAll(game.frame.players,p=>p.nearLine==3),"together at line three",45);
            if(testingDone)yield break;
            game.Look(-54,15);game.Move(0,0,false,false);
            yield return ShotCampaign("60-at-third");
            game.OpenLines(3);
            yield return ShotCampaign("61-takeover");
            yield return new WaitForSecondsRealtime(1.1f);
            yield return PressAt(471,729);
            yield return Until(()=>game.frame.complete && game.state.me.progress.wins==1,"operator receives shared credit");
            if(testingDone)yield break;
            yield return FollowTrail(route.trails[1]);
            if(testingDone)yield break;
            game.Command("extract",job);
            yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.lastTrip.complete,"operator returns");
            CheckCampaign(game.state.suppliesLeft[14]==2,"operator replenished for completed contract");
            yield return ShotCampaign("62-operator-report");
            yield return PressAt(473,635);
            yield return PressAt(282,125);
            yield return Until(()=>game.state.orders.chapter==1,"shared reward received from runner",46);
            yield return ShotCampaign("136-next");
            yield return PressAt(941,649);
            yield return Until(()=>game.state.orders.step==0 && game.state.orders.chapter==1,"second chain started by operator");
            FinishCampaign();
        }
        IEnumerator PairProof(int who)
        {
            var routes=JsonUtility.FromJson<RouteFile>(File.ReadAllText(Path.Combine(campaignFolder,"route.json")));
            int job=game.Choice;
            yield return PressAt(485,728);
            yield return Until(()=>game?.player!=null && game.map?.id==job && game.map.lines.Length==3,"walk with remote partner",15);
            if(testingDone)yield break;
            foreach(var leg in routes.trails)
            {
                yield return FollowTrail(leg);
                if(testingDone)yield break;
                if(leg.id==0)break;
                int i=leg.id;
                CampaignData.Line Line()=>Array.Find(game.map.lines,l=>l.id==i);
                var p=game.player;var l=Line();
                game.Look(Mathf.Atan2(l.x-p.x,p.z-l.z)*Mathf.Rad2Deg,12);
                game.Move(0,0,false,false);
                yield return Until(()=>game.player.nearLine==i,"reached line "+i);
                if(testingDone)yield break;
                yield return ShotCampaign("station-"+i);
                if(i==3)
                {
                    yield return Observe("69-assembly",p.x-4,p.z+5,-14);
                    game.Look(Mathf.Atan2(l.x-p.x,p.z-l.z)*Mathf.Rad2Deg,12);game.Move(0,0,false,false);
                }
                game.OpenLines(i);
                if(i==2)yield return SolveLine(2,"onsite-help");
                yield return Until(()=>Line().ready,"line ready "+i,40);
                if(testingDone)yield break;
                yield return ShotCampaign("panel-"+i);
                if(i==3 && scenario=="crew")
                {
                    game.Open(Campaign.Window.None);
                    yield return Until(()=>game.frame.players.Length==2 && Array.TrueForAll(game.frame.players,p=>p.nearLine==3),"met operator",45);
                    if(testingDone)yield break;
                    game.Look(74,10);game.Move(0,0,false,false);
                    yield return ShotCampaign("60-teammate");
                }
                else yield return PressAt(471,729);
                yield return Until(()=>game.frame.count==i,"line started "+i);
                if(testingDone)yield break;
                yield return ShotCampaign("running-"+i);
                if(i==1 && scenario=="pair")
                {
                    var before=game;
                    yield return Until(()=>game!=before,"interrupted server",25);
                    yield return Until(()=>game?.player!=null && game.frame.count==1 && game.player.id==who &&
                        game.map.id==job && game.player.nearLine==1,"same avatar and job after restart",26);
                    if(testingDone)yield break;
                    yield return ShotCampaign("reconnected");
                }
            }
            yield return Until(()=>game.frame.complete && game.player.exit>0 && game.state.me.progress.wins==1,"credit and walk to exit");
            if(testingDone)yield break;
            game.Command("extract",job);
            yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.lastTrip.complete,"delivered");
            yield return ShotCampaign("report");
            yield return PressAt(729,626);
            if(scenario=="crew")
            {
                yield return PressAt(282,125);
                yield return Until(()=>game.state.orders.step==3 && game.state.suppliesLeft[14]==2,"team contract and restock");
                yield return ShotCampaign("134-done");
                long before=game.state.balance;
                yield return PressAt(928,650);
                yield return Until(()=>game.state.orders.chapter==1 && game.state.balance>=before+12*Rubles.Unit,"one shared payout");
                yield return PressAt(211,669);
                yield return VisitLot(2,3);
                yield return ShotCampaign("135-refill");
                yield return Until(()=>game.state.orders.step==0,"operator starts second order",46);
                yield return PressAt(305,127);
            }
            yield return PressAt(881,34);
            yield return ShotCampaign("materials");
            if(game.state.balance>=game.state.upgradeCost)
            {
                yield return PressAt(300,573);
                yield return Until(()=>game.state.baseLevel==1,"shared upgrade");
            }
            game.Command("home");
            yield return Until(()=>Ready && !InGame && self!=null && self.id==who,"return to original shift");
            FinishCampaign();
        }
    }
}

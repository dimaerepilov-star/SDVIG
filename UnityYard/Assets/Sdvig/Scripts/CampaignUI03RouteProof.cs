using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        int job03;
        IEnumerator UI03Job()
        {
            var job=game.state.missions?.FirstOrDefault(m=>m.region==1);
            if(job==null){Debug.Log("[UI03] NOT_RUN no district job");yield break;}
            job03=job.id;
            if(!game.Accepted(job.id))game.Command("accept",job.id);
            yield return Until(()=>game.Accepted(job.id),"UI03 accepted district contract "+job.id,8);
        }

        IEnumerator UI03Pin()
        {
            if(job03==0)yield break;
            yield return Shortcut(KeyCode.M);
            yield return Until(()=>game.window==Campaign.Window.Map,"UI03 map for contract");
            if(testingDone)yield break;
            yield return PressAt(1010,71);
            yield return Until(()=>game.fieldOrders,"UI03 assignments tab",3);
            if(testingDone)yield break;
            yield return ShotCampaign("hud-job-list");
            yield return PressAt(1080,715);
            yield return Until(()=>game.hudTasksUntil>Time.unscaledTime,"UI03 pinned actual contract",3);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>game.Captures,"UI03 field after pin");
            if(testingDone)yield break;
            yield return UI01Key("N");
            yield return ShotCampaign("hud-job");
            yield return CareBoundary03("hud-progress",()=>game.hudTasksUntil);
        }

        // Follow the same public road as RegionalExitProof. All positions are
        // server snapshots. No teleportation, world edits or simulated rewards.
        IEnumerator UI03Walk(Vector3 target,float tolerance,bool sprint=true)
        {
            float end=Time.unscaledTime+45;
            while(!testingDone && game.player!=null && game.player.down<=0 && Time.unscaledTime<end)
            {
                var delta=target-game.player.Pos;
                delta.y=0;
                if(delta.sqrMagnitude<tolerance*tolerance)
                {
                    game.Move(0,0,false,false);
                    yield break;
                }
                game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,0);
                game.Move(1,0,sprint && delta.sqrMagnitude>4,false);
                yield return new WaitForSecondsRealtime(.06f);
            }
            if(game.player!=null)game.Move(0,0,false,false);
            CheckCampaign(false,"UI03 road blocked or actor down at "+game.player?.Pos+" target "+target);
        }

        IEnumerator UI03RouteProof()
        {
            testedAt=Time.unscaledTime;
            yield return Until(()=>game.Captures && game.player!=null && !game.Busy && game.stock?.zone==game.map.id,
                "UI03 route controls available");
            if(testingDone)yield break;
            yield return UI03Pin();
            if(testingDone)yield break;
            var map=game.map;
            var world=socket.World;
            int actor=game.state.me.id;
            CheckCampaign(map.region==1 && map.AutoExit && game.player.exit==0,"UI03 ordinary outskirts");
            if(testingDone)yield break;
            var cabinet=map.blocks.Where(b=>b.prop=="cabinet").OrderBy(b=>(b.Pos-game.player.Pos).sqrMagnitude).FirstOrDefault();
            CheckCampaign(cabinet!=null,"UI03 cabinet in district");
            if(testingDone)yield break;
            yield return UI03Walk(cabinet.Pos-Vector3.forward*1.65f,.38f,false);
            if(testingDone)yield break;
            game.Look(0,-15);
            game.Move(0,0,false,false);
            yield return Until(()=>game.player?.prompt?.verb=="search","UI03 cabinet prompt");
            if(testingDone)yield break;
            int box=game.player.prompt.id;
            yield return ShotCampaign("hud-interact");
            yield return OpticsInteraction03();
            if(testingDone)yield break;
            yield return UI01Key("F");
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock?.box==box &&
                game.stock.hidden==0 && game.stock.items.Length>0,"UI03 F opened live cabinet",20);
            if(testingDone)yield break;
            yield return ShotCampaign("hud-cabinet");
            yield return Shortcut(KeyCode.Escape);
            if(testingDone)yield break;
            var saved=bindings.Draft();
            var remapped=bindings.Draft();
            YardControls.Bind(remapped,"interact",0,"Mouse3",true);
            bindings.Apply(remapped);
            yield return Until(()=>game.Captures && game.player?.prompt?.id==box,"UI03 same cabinet after closing");
            if(testingDone)yield break;
            yield return ShotCampaign("hud-remapped");
            yield return UI01Key("Mouse3");
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock?.box==box &&
                game.stock.hidden==0 && game.stock.items.Length>0,"UI03 Mouse3 reopened live cabinet",20);
            if(testingDone)yield break;
            bindings.Apply(saved);
            var find=game.stock.items.Last();
            int before=game.stock.bag.Where(i=>i.key==find.key).Sum(i=>i.qty);
            game.Exchange("take",find.id);
            yield return Until(()=>game.stock.bag.Where(i=>i.key==find.key).Sum(i=>i.qty)==before+find.qty &&
                game.stock.items.All(i=>i.id!=find.id),"UI03 source removed and backpack gained "+find.key+" #"+find.id);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return ShotCampaign("hud-pickup");
            if(game.PickupUntil03>Time.unscaledTime)yield return CareBoundary03("hud-item",()=>game.PickupUntil03);
            else CheckCampaign(false,"UI03 expected pickup notification");
            if(testingDone)yield break;
            yield return UI03Walk(new Vector3(map.startX,0,-game.player.z),.75f);
            if(testingDone)yield break;
            var roads=map.district.trails;
            foreach(var node in roads[0].nodes.Skip(1).Take(8).Append(roads[4].nodes[1]))
            {
                yield return UI03Walk(node.Pos,1.15f);
                if(testingDone)yield break;
            }
            var exit=map.exits.Single(e=>e.id==4);
            var approach=(roads[4].nodes[1].Pos-exit.Pos).normalized;
            var outside=exit.Pos+approach*(exit.radius+2.5f);
            var inside=exit.Pos+approach*(exit.radius-.85f);
            yield return UI03Walk(outside,.65f);
            if(testingDone)yield break;
            int wins=game.state.me.progress.wins;
            long wallet=game.state.me.wallet;
            yield return UI03Walk(inside,.32f);
            if(testingDone)yield break;
            bool Countdown()=>game.player?.exit==exit.id && game.player.action?.verb=="exit" &&
                game.player.action.id==exit.id && game.player.action.left>0;
            yield return Until(Countdown,"UI03 first server countdown",3);
            if(testingDone)yield break;
            Debug.Log("[UI03] exit="+exit.name+" remaining="+game.player.action.left+" frame="+Time.frameCount);
            yield return UI01Key("B");
            CheckCampaign(Countdown() && game.hudSlotsUntil>Time.unscaledTime,"UI03 slots during evacuation");
            if(testingDone)yield break;
            yield return ShotCampaign("hud-exit-slots");
            if(testingDone)yield break;
            yield return UI03Walk(outside,.65f);
            yield return Until(()=>game.player?.exit==0 && !game.Busy && game.message?.Contains("отменена")==true,
                "UI03 departure cancelled evacuation");
            if(testingDone)yield break;
            CheckCampaign(game.state.me.zone==map.id && game.state.me.wallet==wallet &&
                game.state.me.progress.wins==wins,"UI03 interruption gave no award");
            yield return ShotCampaign("hud-exit-cancel");
            game.Command("extract",map.id);
            yield return Until(()=>game.message?.Contains("круг выхода")==true,"UI03 refusal outside zone");
            if(testingDone)yield break;
            yield return ShotCampaign("hud-exit-refusal");
            yield return UI03Walk(inside,.32f);
            if(testingDone)yield break;
            yield return Until(Countdown,"UI03 second server countdown",3);
            if(testingDone)yield break;
            yield return ShotCampaign("hud-exit-repeat");
            yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.zone==0 && game.stock?.zone==0,
                "UI03 arrived at report",18);
            if(testingDone)yield break;
            var trip=game.state.me.lastTrip;
            CheckCampaign(trip?.sector==map.id && trip.outcome=="delivered" && trip.exit==exit.name,
                "UI03 delivered at "+exit.name);
            if(testingDone)yield break;
            string receipt=JsonUtility.ToJson(trip);
            wallet=game.state.me.wallet;
            wins=game.state.me.progress.wins;
            Debug.Log("[UI03] receipt="+receipt+" wallet="+wallet+" wins="+wins);
            yield return ShotCampaign("hud-report");
            game.Command("extract",map.id);
            yield return Until(()=>game.message?.Contains("Сектор изменился")==true,"UI03 duplicate extraction refused");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>Ready && !InGame && self!=null,"UI03 hub after delivery",20);
            if(testingDone)yield break;
            yield return ShotCampaign("hud-return");
            Open();
            yield return PressAt(130,507);
            yield return Until(()=>front,"UI03 title after extraction");
            yield return AwaitSlotShutdown();
            if(testingDone)yield break;
            ReadSlots();SetTitleScene();
            yield return ShotCampaign("hud-title-return");
            yield return UI01Key("Return");
            yield return Until(()=>Ready && self!=null && socket.World==world && self.id==actor,"UI03 same world and actor",30);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.state?.me?.zone==0,"UI03 hub snapshot after login",20);
            if(testingDone)yield break;
            CheckCampaign(JsonUtility.ToJson(game.state.me.lastTrip)==receipt &&
                game.state.me.wallet==wallet && game.state.me.progress.wins==wins,"UI03 persisted delivery");
        }
    }
}




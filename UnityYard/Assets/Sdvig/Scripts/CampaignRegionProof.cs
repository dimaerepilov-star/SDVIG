using System;
using UnityEngine;
using System.Collections;
using System.Linq;
using System.IO;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator RaidDeliveryProof()
        {
            bool runner=scenario=="raid-runner";
            bool offline=Environment.GetCommandLineArgs().Contains("-offlineReceipt");
            var shared=Directory.GetParent(campaignFolder).Parent.FullName;
            string Mark(string label)=>Path.Combine(shared,label+".txt");
            int cabinet=int.Parse(File.ReadAllText(Mark("cabinet")));
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.state.me.zone==0 && game.state.missions?.Length==3,"district board");
            if(testingDone)yield break;
            var job=game.state.missions.Single(j=>j.region==1);
            int wins=game.state.me.progress.wins;
            game.Command("accept",job.id);
            yield return Until(()=>game.Accepted(job.id),"delivery accepted");
            if(testingDone)yield break;
            File.WriteAllText(Mark(scenario),"accepted");
            if(offline && !runner)
            {
                int profile=game.state.me.id;
                long due=game.state.me.wallet+job.reward/2;
                Leave();
                File.WriteAllText(Mark("offline"),"disconnected");
                yield return Until(()=>File.Exists(Mark("paid")),"paid while offline",165);
                for(int visit=1;visit<=2 && !testingDone;visit++)
                {
                    Join();
                    yield return Until(()=>Ready && game!=null && !InGame && Station==0,"reconnected "+visit,18);
                    if(testingDone)yield break;
                    yield return Shortcut(KeyCode.G);
                    yield return Until(()=>InGame && game.state.me.zone==0 && game.page==Campaign.Page.Board &&
                        game.window==Campaign.Window.None && game.state.missions?.Length==3,"board open "+visit);
                    if(testingDone)yield break;
                    var me=game.state.me;
                    var rows=me.offlinePayments;
                    CheckCampaign(me.id==profile && me.wallet==due && rows?.Length==1 &&
                        rows[0].contract==job.id && rows[0].amount==job.reward/2,
                        $"visit {visit}, one receipt #{job.id}, share {job.reward/2}, wallet {me.wallet}");
                    if(testingDone)yield break;
                    if(visit==1){Leave();yield return new WaitForSecondsRealtime(1);}
                    else yield return ShotCampaign("offline-receipt");
                }
                if(!testingDone)FinishCampaign();
                yield break;
            }
            if(offline)yield return Until(()=>File.Exists(Mark("offline")) && game.state.team.Length==1,"partner disconnected",40);
            else yield return Until(()=>File.Exists(Mark(runner?"raid-partner":"searched")),"partner ready",40);
            if(testingDone)yield break;
            game.Command("travel",1);
            yield return Until(()=>game.map?.region==1 && !game.Loading && game.player!=null &&
                game.stock?.zone==game.map.id,"entered outskirts",25);
            if(testingDone)yield break;
            var goal=new Vector3(game.map.startX+(runner?-.35f:1.55f),0,-game.map.startZ+6);
            var end=Time.unscaledTime+8;
            while(Time.unscaledTime<end)
            {
                var delta=goal-game.player.Pos;delta.y=0;
                if(delta.sqrMagnitude<.16f)break;
                game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,0);
                game.Move(1,0,false,false);
                yield return new WaitForSecondsRealtime(.06f);
            }
            game.Look(runner?40:-40,0);game.Move(0,0,false,false);
            game.Command("search",game.map.id,tile:cabinet);
            yield return Until(()=>game.stock.box==cabinet && game.stock.hidden==0 &&
                game.stock.items.Any(x=>x.key==job.goal),"walked to shared cabinet",12);
            if(testingDone)yield break;
            var cargo=game.stock.items.Where(x=>x.key==job.goal).Select(x=>x.id).OrderBy(id=>id).ToArray();
            CheckCampaign(job.count==0 && cargo.Length==job.required,"fresh complete shipment");
            if(!offline)
            {
                File.WriteAllText(Mark(runner?"searched":"second"),string.Join(",",cargo));
                yield return Until(()=>File.Exists(Mark("second")),"both see goods",30);
                if(testingDone)yield break;
                CheckCampaign(File.ReadAllText(Mark("searched"))==File.ReadAllText(Mark("second")),"same item identity");
            }
            if(runner)foreach(int id in cargo)
            {
                game.Exchange("take",id);
                yield return Until(()=>game.stock.bag.Any(x=>x.id==id),"secured item "+id);
                if(testingDone)yield break;
            }
            yield return Until(()=>game.stock.box==cabinet && game.stock.items.Length==1 && game.stock.items[0].key=="lamp"
                && game.stock.bag.Count(x=>cargo.Contains(x.id))==(runner?cargo.Length:0),"single owner and consistent remainder");
            if(testingDone)yield break;
            CheckCampaign(game.Accepted(job.id) && game.state.me.progress.wins==wins,"pickup is not delivery");
            if(!offline){
                game.Open(Campaign.Window.Pack);
                yield return ShotCampaign("10-shared-cabinet");
            }
            game.Open(Campaign.Window.None);
            if(!offline)yield return ShotCampaign("11-cargo");
            if(!runner)yield return new WaitForSecondsRealtime(6);
            yield return RegionalExitProof();
            if(testingDone)yield break;
            yield return Until(()=>!game.Accepted(job.id) && game.state.me.progress.wins==wins+1,"one shared reward",15);
            if(testingDone)yield break;
            CheckCampaign(game.state.me.lastTrip.contracts==1 && game.state.me.lastTrip.contractPay==job.reward/2,
                "report shows personal share");
            if(offline)File.WriteAllText(Mark("paid"),"delivered");
            else yield return ShotCampaign("20-delivered");
            FinishCampaign();
        }

        IEnumerator FieldKitProof()
        {
            if(scenario=="alone")
            {
                yield return Until(()=>InGame && game.state.me.zone==0 && game.state.me.lastTrip?.outcome=="down",
                    "automatic return after solo death",24);
                if(testingDone)yield break;
                CheckCampaign(game.window==Campaign.Window.Report,"solo failure report");
                yield return ShotCampaign("196-solo");
                FinishCampaign();yield break;
            }
            yield return Until(()=>InGame && game.player!=null && game.map?.exits?.Length==2 &&
                !game.Loading && game.stock?.zone==game.map.id,"loaded two exits",24);
            if(testingDone)yield break;
            if(scenario=="areas")
            {
                CheckCampaign(game.player.exit==0 && !game.Busy,"safe arrival");
                yield return WalkLevel(game.map.startX,game.map.startZ-5);
                yield return ShotCampaign("197-clear");
                yield return Shortcut(KeyCode.M);
                yield return ShotCampaign("198-areas");
                FinishCampaign();yield break;
            }
            yield return Until(()=>game.player.prompt?.verb=="search","fixture belongs to an adjacent cache");
            if(testingDone)yield break;
            if(scenario=="kit-film")
            {
                Time.captureFramerate=30;
                Application.targetFrameRate=30;
                recording=true;
                StartCoroutine(CaptureCampaign());
                yield return HoldFrames(28);
            }
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Length==3,"searched gear");
            if(testingDone)yield break;
            yield return PressAt(179,210);
            yield return ShotCampaign("190-swap");
            if(recording)yield return HoldFrames(36);
            yield return PressAt(1130,297);
            yield return Until(()=>game.stock.standby?.key=="ks-m" && game.stock.activeSlot==1 && game.stock.items.Length==2,"equipped second slot");
            if(testingDone)yield break;
            yield return PressAt(179,210);
            if(recording)yield return HoldFrames(31);
            yield return PressAt(1052,297);
            yield return Until(()=>game.stock.chest?.key=="coat23" && game.stock.bag.Any(t=>t.key=="coat11" && t.integrity==66),"vest kept its damage");
            if(testingDone)yield break;
            yield return PressAt(179,210);
            if(recording)yield return HoldFrames(31);
            yield return PressAt(1052,297);
            yield return Until(()=>game.stock.head?.key=="helm24","field helmet");
            if(testingDone)yield break;
            CheckCampaign(game.BagOnly,"no proximity list after last item");
            var oldVest=game.stock.bag.Single(t=>t.key=="coat11");
            if(recording)yield return HoldFrames(23);
            yield return DragAt(game.CellCenter(oldVest.col,oldVest.row),game.CellCenter(0,3),recording?27:9);
            yield return Until(()=>game.stock.bag.Any(t=>t.id==oldVest.id && t.col==0 && t.row==3 &&
                t.integrity==66),"drag in compact pack with preserved armor condition");
            if(testingDone)yield break;
            yield return PressAt(480-game.BagInset,570);
            yield return ShotCampaign("191-kitted");
            if(recording)yield return HoldFrames(32);
            yield return PressAt(1070-game.BagInset,297);
            yield return Until(()=>game.stock.activeSlot==2 && game.state.me.gear[0].kind=="ks-m","select reserve in compact layout");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Tab);
            yield return Shortcut(KeyCode.Alpha1);
            yield return Until(()=>game.stock.activeSlot==1,"back to slot one");
            yield return Shortcut(KeyCode.Alpha2);
            yield return Until(()=>game.stock.activeSlot==2 && game.state.me.gear[0].kind=="ks-m" && game.player.ammo==6,"key 2, field model");
            if(testingDone)yield break;
            yield return ShotCampaign("192-second");
            if(recording)yield return HoldFrames(35);
            yield return Shortcut(KeyCode.Alpha1);
            yield return Until(()=>game.stock.activeSlot==1 && game.state.me.gear[0].kind=="shift" &&
                game.stock.standby?.loaded==6,"key 1, reserve retained");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.M);
            yield return ShotCampaign("193-exits");
            if(recording)yield return HoldFrames(41);
            yield return Shortcut(KeyCode.M);
            var exit=game.map.exits[0];
            yield return WalkLevel(exit.x,exit.z+.8f);
            yield return Until(()=>game.player?.action?.verb=="exit","automatic extraction");
            if(testingDone)yield break;
            yield return ShotCampaign("194-countdown");
            if(!recording)
            {
                yield return WalkLevel(exit.x,exit.z+4);
                yield return Until(()=>!game.Busy && game.player.exit==0,"left green zone");
                if(testingDone)yield break;
                yield return WalkLevel(exit.x,exit.z);
            }
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0,"returned without pressing E",12);
            if(testingDone)yield break;
            CheckCampaign(game.state.me.lastTrip.exit==exit.name && game.stock.chest?.key=="coat23" &&
                game.stock.head?.key=="helm24" && game.stock.standby?.loaded==6,"correct exit and equipment delivered");
            yield return ShotCampaign("195-delivered");
            if(recording)
            {
                yield return HoldFrames(45);
                recording=false;
                yield return Until(()=>filmClosed,"equipment clip saved");
            }
            FinishCampaign();
        }

        IEnumerator TourProof()
        {
            yield return Until(()=>game.state.routes.Length==8 && game.state.routes.All(r=>r.open) &&
                game.stock?.ruck?.key=="bag30" && game.stock.bag.Any(t=>t.key=="plant_pliers"),"regional fixture");
            if(testingDone)yield break;
            var unique=game.stock.bag.First(t=>t.key=="plant_pliers");
            int ruck=game.stock.ruck.id;
            long wallet=game.state.me.wallet;
            foreach(var r in game.state.routes)
            {
                if(scenario!="all-regions" && r.id!=8)continue;
                testedAt=Time.unscaledTime; // Each district is a separate timed outing.
                float before=Time.realtimeSinceStartup;
                game.Command("travel",r.id);
                wallet-=r.price;
                yield return Until(()=>game.map?.region==r.id && !game.Loading && game.player!=null &&
                    game.stock?.zone==game.map.id && game.map.exits?.Length==2,"arrived "+r.name,24);
                if(testingDone)yield break;
                CheckCampaign(game.player.exit==0 && !game.Busy && game.VisibleCells>0 && game.VisibleCells<=40 && game.stock.width==6 &&
                    game.stock.ruck?.id==ruck && game.state.me.wallet==wallet &&
                    game.stock.bag.Any(i=>i.id==unique.id && i.col==3 && i.row==3),"grid and fare "+r.id+
                    " cells "+game.VisibleCells+" in "+(Time.realtimeSinceStartup-before).ToString("0.00"));
                if(testingDone)yield break;
                game.Look(0,-4);
                game.Move(1,0,false,false);
                yield return new WaitForSecondsRealtime(.29f);
                game.Move(0,0,false,false);
                yield return ShotCampaign("16"+r.id+"-entry");
                if(scenario!="all-regions")
                {
                    CheckCampaign(SectorView.IsTunnel(game.map),"new gallery geometry");
                    yield return Shortcut(KeyCode.M);
                    yield return ShotCampaign("200-underground");
                    yield return Shortcut(KeyCode.M);
                    if(scenario=="collector-film")
                    {
                        yield return new WaitForSecondsRealtime(2.5f);
                        Time.captureFramerate=30;Application.targetFrameRate=30;
                        recording=true;
                        StartCoroutine(CaptureCampaign());
                        yield return HoldFrames(19);
                    }
                }
                yield return RegionalExitProof();
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==wallet && game.stock.bag.Single(i=>!i.issued).id==unique.id &&
                    game.stock.ruck?.id==ruck && game.state.me.lastTrip.outcome=="delivered","delivered intact "+r.id);
                yield return Shortcut(KeyCode.Escape);
            }
            FinishCampaign();
        }

        IEnumerator RegionalExitProof()
        {
            var map=game.map;
            CheckCampaign(map.exits?.Length==2 && game.player.exit==0 && !game.Busy,"outside both evacuation zones");
            if(testingDone)yield break;
            // Follow the southern trunk to a junction and take a branch on the
            // streamed road network. End at the server marker, never at spawn.
            int region=map.region;
            int[] junction={0,8,1,6,5,6,6,6,5};
            var roads=map.district.trails;
            if(SectorView.IsTunnel(map))junction[8]=roads[0].nodes.Length-2;
            var turns=roads[0].nodes.Skip(1).Take(junction[region]).ToList();
            if(region==1)turns.Add(roads[4].nodes[1]);
            if(region==2)turns.AddRange(roads[3].nodes.Take(3).Reverse());
            bool west=scenario=="collector-film";
            if(west)
            {
                var room=map.district.buildings[0];
                turns=roads[0].nodes.Skip(1).Take(4).ToList();
                turns.Insert(2,new CampaignData.Point{x=(room.x1+room.x2)*.5f,z=(room.z1+room.z2)*.5f});
                turns.AddRange(roads[1].nodes.Skip(1).Take(roads[1].nodes.Length-2));
            }
            var exit=map.exits.Single(e=>e.id==(west || region==2 || region==3?1:4));
            turns.Add(exit);
            int leg=0;
            foreach(var turn in turns)
            {
                float deadline=Time.unscaledTime+60;
                while(!testingDone && game.player!=null && game.player.down<=0 && Time.unscaledTime<deadline)
                {
                    var delta=turn.Pos-game.player.Pos;delta.y=0;
                    if(delta.sqrMagnitude<1.44f)break;
                    game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,0);
                    game.Move(1,0,true,false);
                    yield return new WaitForSecondsRealtime(.06f);
                }
                if(testingDone)yield break;
                if(game.player==null || game.player.down>0 || Time.unscaledTime>=deadline)
                {
                    game.Move(0,0,false,false);
                    CheckCampaign(false,"road blocked or player down in "+region+" at "+turn.x+"/"+turn.z);
                    yield break;
                }
                leg++;
                if(recording && west && leg<=3)
                {
                    if(leg<3)yield return Pan(leg==1?90:0,-2,22);
                    else
                    {
                        var rack=map.blocks.Where(b=>b.prop=="rack").OrderBy(b=>(b.Pos-turn.Pos).sqrMagnitude).First();
                        yield return Pan(rack.x>turn.x?90:-90,-6,25);
                        yield return HoldFrames(27);
                        recording=false;
                        yield return Until(()=>filmClosed,"gallery clip recorded");
                        Time.captureFramerate=0;Application.targetFrameRate=60;
                        yield return ShotCampaign("204-pump");
                        yield return Pan(0,-2,17);
                    }
                }
                if(scenario=="collector" && leg<=3)
                {
                    game.Move(0,0,false,false);
                    var direction=turns[leg].Pos-turn.Pos;
                    game.Look(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,-2);
                    yield return new WaitForSecondsRealtime(.35f);
                    yield return ShotCampaign("20"+leg+"-gallery");
                }
            }
            game.Move(0,0,false,false);
            yield return Until(()=>game.player?.exit==exit.id && game.player.action?.verb=="exit" &&
                game.player.action.id==exit.id && game.player.action.left>0,"automatic evacuation "+region,3);
            if(testingDone)yield break;
            yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.zone==0 && game.stock?.zone==0,
                "extracted "+region,15);
            if(testingDone)yield break;
            CheckCampaign(game.state.me.lastTrip?.outcome=="delivered" && game.state.me.lastTrip.exit==exit.name,
                "delivered at "+exit.name);
        }

        IEnumerator RegionProof()
        {
            yield return Shortcut(KeyCode.J);
            CheckCampaign(game.page==Campaign.Page.Garage && game.state.routes?.Length==8,"garage catalogue");
            if(testingDone)yield break;
            bool walking=scenario=="crossing";
            bool offscreen=Array.IndexOf(Environment.GetCommandLineArgs(),"-proofRT")>=0;
            if(!offscreen)
            {
                yield return PressAt(120,331);
                yield return ShotCampaign("110-garage");
                yield return PressAt(1152,634);
            }
            else game.Command("driver",3);
            yield return Until(()=>game.state.routes[2].job,"driver assignment");
            if(testingDone)yield break;
            if(!offscreen)
            {
                yield return PressAt(122,201);
                yield return PressAt(1148,631);
            }
            else game.Command("travel",1);
            yield return Until(()=>game.map?.region==1 && !game.Loading && game.player!=null && game.stock?.zone==game.map.id,"outskirts streamed",20);
            if(testingDone)yield break;
            bool automatic=game.map.AutoExit;
            CheckCampaign(game.VisibleCells>0 && game.VisibleCells<64 && game.player.exit==(automatic?0:1) &&
                (!automatic || game.map.exits.Length==2 && !game.Busy),"bounded scenery and correct arrival");
            if(testingDone)yield break;
            yield return ShotCampaign("111-outskirts");
            if(!offscreen)
            {
                yield return Shortcut(KeyCode.M);
                yield return ShotCampaign("112-transitions");
                yield return Shortcut(KeyCode.M);
            }
            if(walking)
            {
                string cargo=string.Join(",",game.stock.bag.Select(i=>i.id));
                int old=game.map.id;
                float end=Time.unscaledTime+149;
                var road=game.map.district.trails[0].nodes;
                foreach(var turn in road.Skip(1))
                {
                    var goal=turn.Pos;goal.z=-Mathf.Max(12f,turn.z);
                    while(Time.unscaledTime<end && game.player.down<=0)
                    {
                        var delta=goal-game.player.Pos;delta.y=0;
                        if(delta.sqrMagnitude<2.8f)break;
                        game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,0);
                        game.Move(1,0,true,false);
                        yield return new WaitForSecondsRealtime(.06f);
                    }
                }
                game.Look(0,-8);
                game.Move(0,0,false,false);
                yield return Until(()=>game.player.prompt?.verb=="cross" && game.player.prompt.id==3,"walked to north crossing",3);
                if(testingDone)yield break;
                CheckCampaign(game.DiscardedCells>0 && game.VisibleCells<40,"released old scenery "+game.DiscardedCells+" / active "+game.VisibleCells);
                yield return ShotCampaign("113-north");
                yield return Shortcut(KeyCode.F);
                yield return Until(()=>game.map?.region==3 && game.map.id!=old && !game.Loading && game.player!=null && game.stock?.zone==game.map.id,"same outing, new area",20);
                if(testingDone)yield break;
                CheckCampaign(string.Join(",",game.stock.bag.Select(i=>i.id))==cargo && !game.state.routes[2].open,"same physical inventory, no early unlock");
                yield return ShotCampaign("114-village");
                testedAt=Time.unscaledTime;
                if(!automatic)
                {
                    game.Look(0,0);
                    end=Time.unscaledTime+7;
                    while(game.player.exit!=1 && Time.unscaledTime<end)
                    {
                        game.Move(1,0,false,false);
                        yield return new WaitForSecondsRealtime(.06f);
                    }
                    game.Move(0,0,false,false);
                }
            }
            if(automatic)yield return RegionalExitProof();
            else
            {
                yield return Shortcut(KeyCode.E);
                yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.zone==0,"regional extraction and report");
            }
            if(testingDone)yield break;
            CheckCampaign(game.state.routes[2].open==walking,"driver checks exit location");
            if(!offscreen)yield return ShotCampaign("115-delivery");
            FinishCampaign();
        }
    }
}

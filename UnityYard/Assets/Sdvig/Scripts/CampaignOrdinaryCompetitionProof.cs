using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        sealed class OrdinaryRun
        {
            public readonly bool First;
            public readonly int Actor;
            public readonly string PeerFolder;
            public int Job,Required,Stake,Wins,PlayerCloth,Charger;
            public long Cash,Wallet;

            public OrdinaryRun(bool first,int actor,string peerFolder)
            {
                First=first;Actor=actor;PeerFolder=peerFolder;
            }
        }

        IEnumerator OrdinaryBarrier(OrdinaryRun run,string phase,string value="ready")
        {
            string path=Path.Combine(campaignFolder,phase);
            File.WriteAllText(path+".tmp",value);
            File.Move(path+".tmp",path);
            yield return Until(()=>File.Exists(Path.Combine(run.PeerFolder,phase)),"pair "+phase,40);
        }

        IEnumerator AcceptOrdinaryCloth(OrdinaryRun run)
        {
            var job=game.state.missions.SingleOrDefault(m=>m.region==3 && m.goal=="cloth");
            CheckCampaign(job is {count:0,required:>0,reward:>0} && game.state.settlementBriefing?.job is null or 0,
                "ordinary cloth contract is available without the control briefing");
            if(testingDone)yield break;
            run.Job=job.id;run.Required=job.required;run.Stake=job.reward;
            run.Cash=game.state.balance;run.Wins=game.state.me.progress.wins;
            run.Wallet=game.state.me.wallet-12000;
            game.Command("accept",job.id);
            yield return Until(()=>game.Accepted(job.id) && game.state.missions.Any(m=>m.id==job.id && m.members==2),
                "both accepted the same ordinary cloth contract",25);
            if(!testingDone)Debug.Log($"[O202] accepted actor={run.Actor} job={job.id} required={run.Required} stake={run.Stake}");
        }

        IEnumerator ObserveOrdinaryPatrol(OrdinaryRun run,int map)
        {
            var last=new Dictionary<int,(string mode,int sequence)>();
            while(!testingDone && game?.map?.id==map)
            {
                var frame=game.frame;
                if(frame?.targets!=null)
                    foreach(var target in frame.targets)
                    {
                        if(target.rival is not {team:>0} pose)continue;
                        var status=(pose.mode,pose.sequence);
                        if(last.TryGetValue(target.id,out var previous) && previous==status)continue;
                        last[target.id]=status;
                        Debug.Log(FormattableString.Invariant($"[O202] patrol actor={run.Actor} time={frame.time:F2} id={target.id} team={pose.team} x={target.x:F2} z={target.z:F2} mode={pose.mode} reaction={pose.reaction} sequence={pose.sequence} gesture={pose.gesture:F2} ammo={pose.ammo} surrenderCache={pose.surrenderCache}"));
                    }
                yield return new WaitForSecondsRealtime(.075f);
            }
        }

        bool Continuity204=>Application.isBatchMode && isolatedCampaignProof &&
            scenario is "ordinary-a" or "ordinary-b" && Environment.GetCommandLineArgs().Contains("-continuity204");

        string PatrolIds204()=>string.Join(",",game.frame.targets.Where(t=>t.rival?.team==1)
            .Select(t=>t.rival.persistentId).OrderBy(id=>id));

        IEnumerator PausePatrol204(OrdinaryRun run,int cabinet)
        {
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.stock?.box==cabinet && game.stock.hidden==0 &&
                game.window==Campaign.Window.Pack,"204 post-patrol inventory");
            if(testingDone)yield break;
            var group=PatrolIds204();
            var items=game.stock.items;
            var charger=items.SingleOrDefault(i=>i.key=="plant_charger");
            CheckCampaign(group.Split(',').Length==2 && group.Split(',').All(s=>Guid.TryParse(s,out var id) && id!=Guid.Empty)
                && charger!=null && items.All(i=>i.key!="cloth"),"204 NPC first and known members");
            if(testingDone)yield break;
            var proof=group+" "+charger.id;
            yield return OrdinaryBarrier(run,"before204",proof);
            if(testingDone)yield break;
            CheckCampaign(File.ReadAllText(Path.Combine(run.PeerFolder,"before204"))==proof,"204 both saw same members and remainder");
            if(testingDone)yield break;
            Debug.Log($"[Patrol204] before actor={run.Actor} group={group} remainder={charger.id} time={game.frame.time}");
            if(!run.First)
            {
                game.Exchange("take",charger.id);
                yield return Until(()=>game.stock.bag.Count(i=>i.id==charger.id)==1,"204 accepted remaining item");
            }
            if(testingDone)yield break;
            game.Open(Campaign.Window.None);
            yield return OrdinaryBarrier(run,"accepted204");
            if(testingDone)yield break;
            if(run.First)
            {
                game.Command("return",game.map.id);
                yield return Until(()=>game.state.me.zone==0 && HubStockReady(),"204 observer in hub",25);
            }
            if(testingDone)yield break;
            yield return OrdinaryBarrier(run,"cut204");
            if(testingDone)yield break;
            if(!run.First)socket.Dispose();
            else yield return new WaitForSecondsRealtime(12);
            FinishCampaign();
        }

        IEnumerator ResumePatrol204()
        {
            bool first=scenario=="ordinary-a";
            var saved=File.ReadAllText(Path.Combine(campaignFolder,"before204")).Split(' ');
            if(first)
            {
                yield return Hub203();
                if(testingDone)yield break;
                yield return Until(()=>game.state.team.Any(m=>m.id!=game.state.me.id && m.zone>0),"204 survivor online",28);
                if(testingDone)yield break;
                game.Command("travel",3);
            }
            yield return Until(()=>accepted && InGame && !game.Loading && game.map?.region==3 &&
                game.frame?.players?.Length==2 && game.frame.targets.Any(t=>t.rival?.team==1),"204 after restart",40);
            if(testingDone)yield break;
            CheckCampaign(PatrolIds204()==saved[0] && game.state.me.progress.wins==0 &&
                game.state.balance==0 && game.state.me.id==(first?1:2),"204 same patrol and no undeserved credit");
            if(testingDone)yield break;
            Debug.Log($"[Patrol204] after actor={game.state.me.id} group={PatrolIds204()} time={game.frame.time}");
            yield return ShotCampaign("05-patrol-reloaded");
            var peer=Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,first?"b":"a","CampaignProof");
            yield return OrdinaryBarrier(new OrdinaryRun(first,game.state.me.id,peer),"seen204");
            if(!testingDone)FinishCampaign();
        }

        IEnumerator InspectOrdinaryCargo(OrdinaryRun run,int cabinet)
        {
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.stock?.box==cabinet && game.stock.hidden==0 &&
                game.window==Campaign.Window.Pack,"ordinary opened cabinet snapshot");
            if(testingDone)yield break;
            string observed=string.Join(",",game.stock.items.OrderBy(i=>i.id).Select(i=>$"{i.id}:{i.key}:{i.qty}"));
            Debug.Log(FormattableString.Invariant($"[O202] stock actor={run.Actor} time={game.frame.time:F2} cabinet={cabinet} rev={game.stock.ver} items={observed}"));
            yield return OrdinaryBarrier(run,"ordinary-stock",observed);
            if(testingDone)yield break;
            CheckCampaign(File.ReadAllText(Path.Combine(run.PeerFolder,"ordinary-stock"))==observed,
                "both clients saw the same post-patrol shelf");
            if(testingDone)yield break;

            if(run.First)
            {
                foreach(var item in game.stock.items.Where(i=>i.key is "cloth" or "plant_charger").ToArray())
                {
                    if(item.key=="cloth" && item.origin!=3)continue;
                    game.Exchange("take",item.id);
                    yield return Until(()=>game.stock.bag.Any(i=>i.id==item.id) ||
                        game.stock.items.All(i=>i.id!=item.id),"resolved ordinary pickup against live cabinet");
                    if(testingDone)yield break;
                }
                run.PlayerCloth=game.stock.bag.Where(i=>i.key=="cloth" && i.origin==3).Sum(i=>i.qty);
                run.Charger=game.stock.bag.FirstOrDefault(i=>i.key=="plant_charger")?.id??0;
            }
            yield return OrdinaryBarrier(run,"ordinary-picked",$"{run.PlayerCloth}/{run.Charger}");
            if(testingDone)yield break;
            if(!run.First)
            {
                string[] pickup=File.ReadAllText(Path.Combine(run.PeerFolder,"ordinary-picked")).Split('/');
                run.PlayerCloth=int.Parse(pickup[0]);run.Charger=int.Parse(pickup[1]);
            }
            CheckCampaign(run.First || game.stock.bag.All(i=>i.key!="cloth" && (run.Charger==0 || i.id!=run.Charger)),
                "partner did not receive a copy of the gathered items");
            if(testingDone)yield break;
            Debug.Log($"[O202] picked actor={run.Actor} carrier={run.First} cloth={run.PlayerCloth} charger={run.Charger} remaining={string.Join(",",game.stock.items.Select(i=>i.id))}");
            game.Open(Campaign.Window.None);
        }

        IEnumerator CompleteOrdinaryRun(OrdinaryRun run,Sector map)
        {
            if(run.PlayerCloth<run.Required)
            {
                yield return Until(()=>game.frame.caches?.Any(c=>c.kind=="left" && c.z>238)==true || game.frame.time>=158,
                    "observed the south handoff or the natural patrol deadline",75);
                if(testingDone)yield break;
                var handoff=game.frame.caches?.FirstOrDefault(c=>c.kind=="left" && c.z>238);
                Debug.Log($"[O202] handoff actor={run.Actor} cache={handoff?.id??0}");
            }
            yield return ProbeOrdinaryReaction(run);
            if(testingDone)yield break;
            var exit=map.exits.Single(x=>x.id==1);
            IEnumerator Walk(params Vector2[] steps)=>FollowTrail(new Trail {points=steps});
            yield return Walk(new Vector2(125,game.player.z),new Vector2(exit.x,78),new Vector2(exit.x,exit.z+5));
            if(testingDone)yield break;
            yield return FinishRaidMeasurement(map.id);
            if(testingDone)yield break;
            yield return OrdinaryBarrier(run,"ordinary-exit-ready");
            if(testingDone)yield break;
            bool complete=run.PlayerCloth>=run.Required;
            long pay=complete?((long)run.Stake*70+50)/100:0;
            long cash=run.Cash+(complete?((long)run.Stake*20+50)/100:0);
            if(run.First)
            {
                yield return Walk(new Vector2(exit.x,exit.z+.9f));
                if(testingDone)yield break;
                yield return Until(()=>game.state.me.zone==0 && HubStockReady(),"first ordinary evacuation",17);
                if(testingDone)yield break;
                Debug.Log($"[O202] first-exit actor={run.Actor} wallet={game.state.me.wallet} cash={game.state.balance}");
            }
            else
            {
                yield return Until(()=>game.state.team.Any(m=>m.id!=run.Actor && m.zone==0),"partner returned while this client remained in the district",25);
                if(testingDone)yield break;
                CheckCampaign(game.map?.id==map.id && game.state.me.wallet==run.Wallet+pay && game.state.balance==cash,
                    "ordinary outcome held in a still-occupied district");
                if(testingDone)yield break;
                Debug.Log($"[O202] still-inside actor={run.Actor} map={map.id} wallet={game.state.me.wallet} cash={game.state.balance}");
            }
            yield return OrdinaryBarrier(run,"first-delivered");
            if(testingDone)yield break;
            if(!run.First)
            {
                yield return new WaitForSecondsRealtime(3);
                yield return Walk(new Vector2(exit.x,exit.z+.9f));
                if(testingDone)yield break;
                yield return Until(()=>game.state.me.zone==0 && HubStockReady(),"second ordinary evacuation",17);
                if(testingDone)yield break;
            }
            yield return OrdinaryBarrier(run,"ordinary-all-delivered");
            if(testingDone)yield break;
            var job=game.state.missions.FirstOrDefault(m=>m.id==run.Job);
            CheckCampaign(game.state.me.lastTrip?.outcome=="delivered" && game.state.me.wallet==run.Wallet+pay &&
                game.state.balance==cash && game.state.me.progress.wins==run.Wins+(complete?1:0) &&
                (complete?job==null:job?.count==run.PlayerCloth),"ordinary payout and credited cloth agree with the real outcome");
            if(testingDone)yield break;
            Debug.Log($"[O202] outcome actor={run.Actor} job={run.Job} cloth={run.PlayerCloth} paid={pay} wallet={game.state.me.wallet} cash={cash} wins={game.state.me.progress.wins}");

            if(run.First && run.Charger>0)
            {
                yield return SellOrdinaryCharger(run);
                if(testingDone)yield break;
            }
            yield return OrdinaryBarrier(run,"ordinary-trade-finished");
            if(testingDone)yield break;
            CheckCampaign(run.First || game.state.me.wallet==run.Wallet+pay && game.stock.personal.All(i=>i.key!="bandage"),
                "other profile's balance and personal supplies were unaffected by trade");
            if(!testingDone)yield return ShotCampaign("04-ordinary-return");
        }

        IEnumerator ProbeOrdinaryReaction(OrdinaryRun run)
        {
            yield return OrdinaryBarrier(run,"encounter-ready");
            if(testingDone)yield break;
            if(run.First)
            {
                Vector3 Eye()=>game.player.Pos+Vector3.up*1.55f;
                Target Visible()=>game.frame.targets.Where(t=>t.hp>0 && t.rival is {surrendered:false} &&
                    (t.Pos-Eye()).sqrMagnitude is >36 and <3600 && !Physics.Linecast(Eye(),t.Pos))
                    .OrderBy(t=>(t.Pos-Eye()).sqrMagnitude).FirstOrDefault();
                var nearby=Visible();
                if(nearby==null && game.frame.targets.Any(t=>t.hp>0 && t.z>164))
                {
                    yield return FollowTrail(new Trail {points=new[]{new Vector2(125,game.player.z),new Vector2(125,162)}});
                    if(testingDone)yield break;
                    nearby=Visible();
                }
                if(nearby==null)Debug.Log("[O202] NOT_RUN near-miss: no visible close patrol actor from the courtyard");
                else
                {
                    var direction=nearby.Pos-Eye();
                    // Offset the view from the actor and send one ordinary trigger input.
                    var across=Vector3.Cross(Vector3.up,direction).normalized;
                    direction+=across*.9f;
                    int shots=game.player.shots,hits=game.player.hits,sequence=nearby.rival.sequence;
                    game.Look(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,
                        -Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg);
                    game.Move(0,0,false,true);
                    yield return new WaitForSecondsRealtime(.04f);
                    game.Move(0,0,false,false);
                    yield return new WaitForSecondsRealtime(1.2f);
                    var reaction=game.frame.targets.FirstOrDefault(t=>t.id==nearby.id)?.rival;
                    Debug.Log($"[O202] trigger actor={run.Actor} shots={game.player.shots-shots} hits={game.player.hits-hits} target={nearby.id} priorSequence={sequence} sequence={reaction?.sequence} reaction={reaction?.reaction} mode={reaction?.mode}");
                }
            }
            yield return OrdinaryBarrier(run,"encounter-finished");
        }

        IEnumerator SellOrdinaryCharger(OrdinaryRun run)
        {
            game.Open(Campaign.Window.None);
            game.OpenHubProofTrade();
            game.Exchange("unloadAll",0,fromBox:-1);
            yield return Until(()=>game.stock.personal.Any(i=>i.id==run.Charger),"ordinary charger stowed");
            if(testingDone)yield break;
            yield return Until(()=>InGame && HubStockReady() && game.state.factions?.contacts?[2].bids?.Any(b=>b.id==run.Charger)==true,
                "charger appears on the faction board directly after stow");
            if(testingDone)yield break;
            var bid=game.state.factions.contacts[2].bids.Single(i=>i.id==run.Charger);
            var item=game.stock.personal.Single(i=>i.id==run.Charger);
            int demand=Math.Min(game.state.factions.contacts[2].demand,item.qty);
            int premium=(int)(((long)item.price*demand+item.qty)/(2L*item.qty));
            CheckCampaign(bid.price==item.price+premium && bid.extra==premium && bid.price>0,"charger quote matches base value plus rounded demand");
            if(testingDone)yield break;
            long wallet=game.state.me.wallet;
            game.Exchange("supply",bid.id,slot:2,quantity:bid.price,fromBox:-1);
            yield return Until(()=>game.state.me.wallet==wallet+bid.price && game.stock.personal.All(i=>i.id!=bid.id),
                "one charger sold for the confirmed quote");
            if(testingDone)yield break;
            Debug.Log($"[O202] sale actor={run.Actor} id={bid.id} before={wallet} gain={bid.price} after={game.state.me.wallet}");
            var lot=game.state.factions.contacts[3].offers.Single(o=>o.code=="3.bandage");
            CheckCampaign(lot is {price:16000,qty:1,left:2,open:true},"ordinary bandage quote and two available lots");
            if(testingDone)yield break;
            wallet=game.state.me.wallet;
            game.Exchange("obtain",lot.id,slot:3,quantity:lot.price,code:lot.code,fromBox:-1);
            yield return Until(()=>game.state.me.wallet==wallet-lot.price && game.stock.personal.Any(i=>i.key==lot.key) &&
                game.state.factions.contacts[3].offers.Single(o=>o.code==lot.code).left==1,"ordinary consumable charged once");
            if(testingDone)yield break;
            Debug.Log($"[O202] purchase actor={run.Actor} id={game.stock.personal.Single(i=>i.key==lot.key).id} before={wallet} debit={lot.price} after={game.state.me.wallet}");
        }
    }
}

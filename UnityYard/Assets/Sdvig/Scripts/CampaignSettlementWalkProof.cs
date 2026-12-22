using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal CampaignSettlement SettlementView=>view?.settlement;
        internal bool SettlementCabinetVisible(int id)=>view.ContainerVisible(id);
    }

    public sealed partial class YardCoop
    {
        IEnumerator FinishRaidMeasurement(int zone)
        {
            if(campaignMeasure==null)yield break;
            // Both routes stop five metres from the north exit (radius two).
            // The existing pair barrier follows this wait, before either player exits.
            string marker=Path.Combine(campaignMeasureDirectory,"measure.complete");
            while(!testingDone && !File.Exists(marker))
            {
                if(game?.state?.me?.zone!=zone || game.player?.exit!=0 ||
                    game.state.team?.Length!=2 || game.state.team.Any(p=>p.zone!=zone))
                {
                    CheckCampaign(false,"left shared raid before measurement completed");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(.1f);
            }
            if(!testingDone)CheckCampaign(game.state.me.zone==zone,"network measurement closed in shared raid");
        }

        IEnumerator SettlementWalkProof()
        {
            int who=self.id;
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.state?.me?.zone==0 &&
                game.state.team?.Length==2 && game.state.team.All(m=>m.zone==0),"paired at the hub board",25);
            if(testingDone)yield break;
            int peer=game.state.team.Single(m=>m.id!=who).id;
            bool delivery=scenario is "delivery-a" or "delivery-b";
            bool ordinary=PatrolContactProof || scenario is "ordinary-a" or "ordinary-b";
            bool first=scenario is "settlement-a" or "delivery-a" or "ordinary-a" or "patrol-a" || PatrolTrial(scenario)!=null && scenario.EndsWith("-a",StringComparison.Ordinal);
            string peerFolder=Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,
                first?"b":"a","CampaignProof");
            if(delivery)
            {
                yield return HubAcceptanceProof(first,who,peer,socket.World,peerFolder,3);
                if(testingDone)yield break;
                yield return Until(()=>game.state.missions.Any(m=>m.region==3 && m.members==2),
                    "both accepted the same Settlement cloth job");
                if(testingDone)yield break;
            }
            var ordinaryRun=ordinary?new OrdinaryRun(first,who,peerFolder):null;
            if(ordinary)
            {
                yield return AcceptOrdinaryCloth(ordinaryRun);
                if(testingDone)yield break;
            }
            var road=game.state.routes.Single(r=>r.id==3);
            var deliveryProof=delivery?new DeliveryRun(game.state.missions.Single(m=>m.region==3).id,
                game.state.me.progress.wins,game.state.balance,who,first,peerFolder):null;
            long wallet=game.state.me.wallet;
            CheckCampaign(wallet==(delivery && first?110000:150000) && road is {price:12000,open:true,width:250,depth:250},
                "expected wallet and paid Settlement route");
            if(testingDone)yield break;
            if(!delivery)yield return Shortcut(KeyCode.J);
            yield return Until(()=>game.page==Campaign.Page.Garage,"garage route panel");
            if(testingDone)yield break;
            IEnumerator Barrier(string name)
            {
                File.WriteAllText(Path.Combine(campaignFolder,name),"ready");
                yield return Until(()=>File.Exists(Path.Combine(peerFolder,name)),"pair "+name,35);
            }
            yield return Barrier("garage-ready");
            if(testingDone)yield break;
            bool raidWindow=campaignMeasure!=null && !PatrolContactProof && (delivery || ordinary);
            if(raidWindow)
            {
                yield return Until(()=>campaignMeasure.SecondsToStart<=15,"departure before raid measurement",55);
                if(testingDone)yield break;
            }
            else if(campaignMeasure!=null)
            {
                yield return Until(()=>campaignMeasureStarted,"first live probe in the common measurement window",50);
                if(testingDone)yield break;
            }
            if(delivery && !first)
            {
                yield return Until(()=>game.state.me.zone==0 && game.state.team.Any(m=>m.id==peer && m.zone!=0),
                    "204 peer in district while partner remains in hub",25);
                if(testingDone)yield break;
                yield return ShotCampaign("00-late-hub");
            }
            game.Command("travel",road.id);
            if(delivery && first)
            {
                yield return Until(()=>!game.Loading && game.map?.settlement!=null && game.SettlementView,
                    "204 first arrival",25);
                if(testingDone)yield break;
                yield return ShotCampaign("00-first-arrival");
            }
            yield return Until(()=>!game.Loading && game.map?.settlement!=null && game.SettlementView &&
                game.frame?.players?.Any(a=>a.id==peer)==true && game.state.me.wallet==wallet-road.price,
                "live paid arrival with peer and rendered layout",35);
            if(testingDone)yield break;
            var map=game.map;
            var scene=game.SettlementView;
            if(raidWindow)
            {
                CheckCampaign(!campaignMeasureStarted && campaignMeasure.SecondsToStart>0,
                    "both players arrived before raid measurement");
                if(testingDone)yield break;
                yield return Until(()=>campaignMeasureStarted,"first live probe in shared raid",25);
                if(testingDone)yield break;
            }
            if(PatrolContactProof)
            {
                var trial=PatrolTrial(scenario);
                if(trial==null)yield return ContactPatrol(ordinaryRun,map);
                else yield return RunPatrolTrial(ordinaryRun,map,trial);
                if(campaignMeasure!=null && !testingDone)
                    yield return Until(()=>File.Exists(Path.Combine(campaignMeasureDirectory,"measure.complete")),"network measurement closed",675);
                if(!testingDone)FinishCampaign();
                yield break;
            }
            if(ordinary)
            {
                CheckCampaign(map.settlement.scenario=="ordinary" && game.frame.targets.Count(t=>t.rival?.team==1)==2,
                    "ordinary Settlement and two live group members");
                if(testingDone)yield break;
                StartCoroutine(ObserveOrdinaryPatrol(ordinaryRun,map.id));
            }
            if(delivery)
            {
                CheckCampaign(map.settlement.scenario=="control" && game.frame.targets.Count(t=>t.rival?.team==1)==2,
                    "controlled Settlement scene and two NPCs in patrol 1");
                if(testingDone)yield break;
                deliveryProof.FieldWallet=wallet-road.price;
            }
            var entry=map.settlement.points.Single(p=>p.id=="entry");
            var flat=map.settlement.points.Single(p=>p.id=="flat");
            var cabinet=game.frame.caches.Single(c=>c.kind=="cabinet" && Math.Abs(c.x-flat.x)<1 && Math.Abs(c.z-flat.z)<1);
            var ids=string.Join(",",game.frame.players.Select(a=>a.id).OrderBy(id=>id));
            var targets=string.Join(",",game.frame.targets.Select(a=>a.id).OrderBy(id=>id));
            var exits=string.Join(",",map.exits.Select(x=>x.id).OrderBy(id=>id));
            CheckCampaign(map.id==game.frame.id && game.state.me.zone==map.id && exits=="1,4" &&
                game.frame.targets.Length>=2 && game.frame.players.Length==2,"shared players, cache, patrol and exits");
            if(testingDone)yield break;
            Debug.Log($"[U202] shared world={socket.World} map={map.id} seed={map.seed} hash={map.settlement.layoutHash} players={ids} targets={targets} cabinet={cabinet.id} exits={exits}");
            Debug.Log($"[U202] fare actor={who} before={wallet} debit={road.price} after={game.state.me.wallet}");
            atmosphere.Preview=150;
            yield return Until(()=>Cycle.Rain>.98f && !atmosphere.Covered && !scene.InteriorLoaded,"rain outside, distant interior unloaded");
            if(testingDone)yield break;
            yield return ShotCampaign("01-settlement-arrival-rain");
            if(testingDone)yield break;

            IEnumerator Walk(params Vector2[] steps)=>FollowTrail(new Trail {points=steps});
            Vector2 At(float x,float z)=>new Vector2(x,z);
            yield return Walk(At(125,game.player.z),At(125,248.8f),At(119,248.8f),
                At(119,188),At(125,185),At(125,128));
            if(testingDone)yield break;
            CheckCampaign(!scene.InteriorLoaded && !game.SettlementCabinetVisible(cabinet.id),
                "interior and cabinet still unloaded within 46m on approach");
            if(testingDone)yield break;
            if(ordinary)
            {
                if(first)yield return Walk(At(123,128));
                if(testingDone)yield break;
                yield return Until(()=>game?.frame?.time>=83 && game.SettlementView && !game.Loading,"waited in the courtyard while the NPC patrol pursued its own goal",85);
                if(testingDone)yield break;
            }
            if(scene!=game.SettlementView)
            {
                CheckCampaign(game.SettlementView && game.map?.id==map.id && game.map.seed==map.seed,
                    "same district after transient disconnect");
                if(testingDone)yield break;
                scene=game.SettlementView;
                atmosphere.Preview=150;
                if(ordinary)StartCoroutine(ObserveOrdinaryPatrol(ordinaryRun,map.id));
            }
            yield return Walk(At(122,128));
            if(testingDone)yield break;
            yield return Until(()=>scene && scene.InteriorLoaded && game.SettlementCabinetVisible(cabinet.id),
                "interior and cabinet loaded within 42m");
            if(testingDone)yield break;
            Debug.Log("[U202] stream approach=44:unloaded/41:loaded");

            bool wall=Physics.Linecast(P(entry.x+3,1.55f,entry.z+3),P(entry.x+3,1.55f,entry.z-3));
            bool door=Physics.Linecast(P(entry.x,1.55f,entry.z+3),P(entry.x,1.55f,entry.z-3));
            CheckCampaign(wall && !door,"solid facade occludes the ray and the doorway leaves it clear");
            if(testingDone)yield break;
            yield return Walk(At(entry.x+3,entry.z+3),At(entry.x+3,entry.z+1));
            if(testingDone)yield break;
            float end=Time.unscaledTime+.55f;
            while(Time.unscaledTime<end)
            {
                game.Look(0,0);
                game.Move(1,0,false,false);
                yield return new WaitForSecondsRealtime(.05f);
            }
            game.Move(0,0,false,false);
            CheckCampaign(game.player.z>entry.z+.4f && game.player.z<entry.z+1.3f,
                $"server facade held at z={game.player.z:F2}");
            if(testingDone)yield break;
            float cabinetSide=first?-.8f:.8f;
            yield return Walk(At(entry.x+3,entry.z+3),At(entry.x,entry.z+3),At(cabinet.x+cabinetSide,cabinet.z+1));
            if(testingDone)yield break;
            yield return Until(()=>game.player.prompt is {verb:"search"} && game.player.prompt.id==cabinet.id &&
                atmosphere.Covered && scene.InteriorLit,"interior rain shelter, lamp and live search prompt");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock?.box==cabinet.id &&
                game.stock.hidden==0 && game.stock.items?.Length>0,"cabinet search completed from the normal inventory action",18);
            if(testingDone)yield break;
            var contents=string.Join(",",game.stock.items.Select(i=>i.id).OrderBy(id=>id));
            Debug.Log($"[U202] searched cabinet={cabinet.id} items={contents}");
            game.Open(Campaign.Window.None);
            yield return Barrier("interior-shot-ready");
            if(testingDone)yield break;
            game.Look(Mathf.Atan2(cabinet.x-game.player.x,game.player.z-cabinet.z)*Mathf.Rad2Deg,2);
            Debug.Log(FormattableString.Invariant($"[U202] interior-shot actor={who} x={game.player.x:F2} z={game.player.z:F2}"));
            yield return ShotCampaign("02-settlement-interior");
            if(testingDone)yield break;
            yield return Barrier("interior-shot-done");
            if(testingDone)yield break;
            if(delivery)
            {
                yield return TakeControlledDelivery(deliveryProof,cabinet.id);
                if(testingDone)yield break;
            }
            if(ordinary)
            {
                if(Continuity204)
                {
                    yield return PausePatrol204(ordinaryRun,cabinet.id);
                    yield break;
                }
                yield return InspectOrdinaryCargo(ordinaryRun,cabinet.id);
                if(testingDone)yield break;
            }
            yield return Walk(At(entry.x,entry.z+3),At(125,128));
            if(testingDone)yield break;
            CheckCampaign(scene.InteriorLoaded && !atmosphere.Covered,"on return near 44m, interior kept and rain outside");
            if(testingDone)yield break;
            yield return Walk(At(128,first?126:130));
            if(testingDone)yield break;
            yield return Until(()=>!scene.InteriorLoaded && !scene.InteriorLit && !game.SettlementCabinetVisible(cabinet.id),
                "interior, cabinet and interior light released after 46m");
            if(testingDone)yield break;
            atmosphere.Preview=510;
            yield return Until(()=>Cycle.Sun==0 && scene.StreetLights>0,"street lights at night");
            if(testingDone)yield break;
            yield return Barrier("street-shot-ready");
            if(testingDone)yield break;
            game.Look(-90,0);
            yield return ShotCampaign("03-settlement-return-night");
            if(testingDone)yield break;
            Debug.Log($"[U202] returned actor={who} x={game.player.x:F2} z={game.player.z:F2} interior=released lamps={scene.StreetLights}");
            yield return Barrier("returned");
            atmosphere.Preview=null;
            if(delivery && !testingDone)
            {
                yield return CompleteControlledDelivery(deliveryProof,map);
                if(testingDone)yield break;
            }
            if(ordinary && !testingDone)
            {
                yield return CompleteOrdinaryRun(ordinaryRun,map);
                if(testingDone)yield break;
            }
            if(!raidWindow && campaignMeasure!=null && !testingDone)
                yield return Until(()=>File.Exists(Path.Combine(campaignMeasureDirectory,"measure.complete")),"network measurement closed",675);
            if(ordinary && !testingDone)yield return Live203(first,who,peer,peerFolder);
            if(!testingDone)FinishCampaign();
        }
    }
}

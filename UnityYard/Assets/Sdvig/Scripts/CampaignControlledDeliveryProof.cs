using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        sealed class DeliveryRun
        {
            public readonly int Job,Wins,Actor;
            public readonly long Cash;
            public readonly bool First;
            public readonly string PeerFolder;
            public long FieldWallet;
            public int Calculator,ClothId;
            public bool Carrier;
            public DeliveryRun(int job,int wins,long cash,int actor,bool first,string peerFolder)
            {
                Job=job;Wins=wins;Cash=cash;Actor=actor;First=first;PeerFolder=peerFolder;
            }
        }

        IEnumerator DeliveryBarrier(DeliveryRun run,string phase,string value="ready")
        {
            string path=Path.Combine(campaignFolder,phase);
            File.WriteAllText(path+".tmp",value);
            File.Move(path+".tmp",path);
            yield return Until(()=>File.Exists(Path.Combine(run.PeerFolder,phase)),"pair "+phase,35);
        }

        IEnumerator TakeControlledDelivery(DeliveryRun run,int cabinet)
        {
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock?.box==cabinet &&
                game.stock.hidden==0 && game.stock.items?.Length==4,"opened uncovered control cabinet");
            if(testingDone)yield break;
            var cloth=game.stock.items.Where(i=>i.key=="cloth" && i.qty==1 && i.origin==3).OrderBy(i=>i.id).ToArray();
            var extra=game.stock.items.FirstOrDefault(i=>i.key=="plant_calculator" && i.qty==1);
            CheckCampaign(cloth.Length==3 && cloth.Select(i=>i.id).Distinct().Count()==3 && extra!=null,
                "three distinct pieces of Settlement cloth and a separate calculator");
            if(testingDone)yield break;
            run.Calculator=extra.id;
            string identity=string.Join(",",cloth.Select(i=>i.id).Append(extra.id));
            yield return DeliveryBarrier(run,"same-shipment",identity);
            if(testingDone)yield break;
            CheckCampaign(File.ReadAllText(Path.Combine(run.PeerFolder,"same-shipment"))==identity,
                "both saw the same source IDs before competing");
            if(testingDone)yield break;
            string raceClock=Path.Combine(run.First?campaignFolder:run.PeerFolder,"pickup-time");
            if(run.First)
            {
                File.WriteAllText(raceClock+".tmp",DateTime.UtcNow.AddSeconds(.5).Ticks.ToString());
                File.Move(raceClock+".tmp",raceClock);
            }
            yield return Until(()=>File.Exists(raceClock),"shared pickup timing");
            if(testingDone)yield break;
            long pickupTime=long.Parse(File.ReadAllText(raceClock));
            while(DateTime.UtcNow.Ticks<pickupTime)yield return null;
            var contested=cloth[0].id;
            run.ClothId=contested;
            Debug.Log($"[D202] request actor={run.Actor} cabinet={cabinet} item={contested} revision={game.stock.ver}");
            game.Exchange("take",contested);
            yield return Until(()=>game.stock?.box==cabinet && game.stock.items.All(i=>i.id!=contested),"contested item left the cabinet");
            if(testingDone)yield break;
            run.Carrier=game.stock.bag.Any(i=>i.id==contested);
            yield return DeliveryBarrier(run,"contested-owner",run.Carrier?"owns":"empty");
            if(testingDone)yield break;
            string peer=File.ReadAllText(Path.Combine(run.PeerFolder,"contested-owner"));
            CheckCampaign(peer==(run.Carrier?"empty":"owns"),"exactly one backpack owns the contested ID");
            if(testingDone)yield break;
            if(run.Carrier)
            {
                int units=1;
                foreach(var piece in cloth.Skip(1))
                {
                    units++;
                    game.Exchange("take",piece.id);
                    yield return Until(()=>game.stock.bag.Where(i=>i.key=="cloth").Sum(i=>i.qty)==units &&
                        game.stock.items.All(i=>i.id!=piece.id),"moved one piece without copying its source ID");
                    if(testingDone)yield break;
                }
                game.Exchange("take",extra.id);
                yield return Until(()=>game.stock.items.Length==0 && game.stock.bag.Any(i=>i.id==extra.id),
                    "calculator delivered to the same backpack");
                if(testingDone)yield break;
            }
            yield return Until(()=>game.stock?.zone==game.map.id && game.stock.items.Length==0 &&
                (game.stock.box==cabinet || game.stock.box==0) && game.player.prompt?.id!=cabinet,
                "both observed no accessible stock at the exhausted cabinet",20);
            if(testingDone)yield break;
            int bagCloth=game.stock.bag.Where(i=>i.key=="cloth").Sum(i=>i.qty);
            CheckCampaign(bagCloth==(run.Carrier?3:0) && game.stock.bag.Any(i=>i.id==extra.id)==run.Carrier,
                "shipment, remainder and extra item agree by player");
            if(testingDone)yield break;
            Debug.Log($"[D202] ownership actor={run.Actor} carrier={run.Carrier} source={identity} cloth={bagCloth} bagIds={string.Join(",",game.stock.bag.Where(i=>i.key is "cloth" or "plant_calculator").Select(i=>i.id))} left=0");
            game.Open(Campaign.Window.None);
        }

        IEnumerator CompleteControlledDelivery(DeliveryRun run,Sector map)
        {
            var exit=map.exits.Single(x=>x.id==1);
            Vector2 Point(float z)=>new Vector2(exit.x,z);
            IEnumerator Walk(params Vector2[] steps)=>FollowTrail(new Trail {points=steps});
            yield return Walk(new Vector2(125,game.player.z),Point(78),Point(exit.z+5));
            if(testingDone)yield break;
            yield return FinishRaidMeasurement(map.id);
            if(testingDone)yield break;
            yield return DeliveryBarrier(run,"reached-exit");
            if(testingDone)yield break;
            if(run.Carrier)
            {
                yield return Walk(Point(exit.z+1));
                if(testingDone)yield break;
                yield return Until(()=>game.player?.action?.verb=="exit","automatic exit countdown before interruption");
                if(testingDone)yield break;
                yield return Walk(Point(exit.z+4.5f));
                yield return Until(()=>game.player?.exit==0 && !game.Busy,"stepped out and cancelled evacuation");
                if(testingDone)yield break;
                CheckCampaign(game.state.me.zone==map.id && game.state.me.wallet==run.FieldWallet &&
                    game.state.balance==run.Cash && game.state.me.progress.wins==run.Wins &&
                    game.stock.bag.Where(i=>i.key=="cloth").Sum(i=>i.qty)==3,"interrupted exit gave no payment or credit");
                if(testingDone)yield break;
                Debug.Log($"[D202] interrupted actor={run.Actor} wallet={run.FieldWallet} cash={run.Cash} wins={run.Wins}");
                yield return Walk(Point(exit.z+.95f));
                if(testingDone)yield break;
                yield return Until(()=>game.state.me.zone==0 && game.stock?.zone==0 &&
                    game.state.me.wallet==run.FieldWallet+70000 && game.state.balance==run.Cash+20000 &&
                    game.state.me.progress.wins==run.Wins+1,"carrier returned with exactly one payment",17);
                if(testingDone)yield break;
                game.Command("extract",map.id);
                yield return Until(()=>game.message?.Contains("Сектор изменился")==true,"repeated delivery action rejected");
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==run.FieldWallet+70000 && game.state.balance==run.Cash+20000 &&
                    game.state.me.progress.wins==run.Wins+1 && game.state.me.lastTrip?.contracts==1,
                    "repeat did not change the delivery account");
                if(testingDone)yield break;
                Debug.Log($"[D202] first-exit actor={run.Actor} wallet={game.state.me.wallet} cash={game.state.balance} wins={game.state.me.progress.wins}");
            }
            else
            {
                yield return Until(()=>game.state.me.wallet==run.FieldWallet+70000 && game.state.balance==run.Cash+20000 &&
                    game.state.me.progress.wins==run.Wins+1,"partner paid while still in the district",45);
                if(testingDone)yield break;
                CheckCampaign(game.map?.id==map.id && game.frame.id==map.id &&
                    game.frame.targets.Count(t=>t.rival?.team==1)==2,"partner still sees the initial district and patrol");
                if(testingDone)yield break;
                Debug.Log($"[D202] still-inside actor={run.Actor} map={map.id} wallet={game.state.me.wallet} cash={game.state.balance}");
            }

            yield return DeliveryBarrier(run,"first-delivered");
            if(testingDone)yield break;
            // Give the server an ordinary persistence tick while the second player is still in the district.
            if(!run.Carrier)
            {
                yield return new WaitForSecondsRealtime(3);
                yield return Walk(Point(exit.z+.95f));
                if(testingDone)yield break;
                yield return Until(()=>game.state.me.zone==0 && game.stock?.zone==0,"second player completed the same exit",17);
                if(testingDone)yield break;
            }
            yield return DeliveryBarrier(run,"all-delivered");
            if(testingDone)yield break;

            var retained=game.stock.personal.Concat(game.stock.bag).Where(i=>i.key=="cloth").ToArray();
            CheckCampaign(game.state.me.wallet==run.FieldWallet+70000 && game.state.balance==run.Cash+20000 &&
                game.state.me.progress.wins==run.Wins+1 && retained.Sum(i=>i.qty)==(run.Carrier?3:0) &&
                retained.All(i=>i.id==run.ClothId && i.origin==0 && !i.brought && !i.issued),
                "one settlement credit; returned cloth stays with its carrier and loses raid origin");
            if(testingDone)yield break;
            string key=run.First?"aid":"bandage";
            var reward=game.state.me.districtRewards?.SingleOrDefault(r=>r.id==run.Job);
            CheckCampaign(reward?.options?.Select(i=>i.key).OrderBy(x=>x).SequenceEqual(new[]{"aid","bandage"})==true &&
                reward.options.All(i=>i.qty==1),"both consumable choices offered on the personal board");
            if(testingDone)yield break;
            game.Open(Campaign.Window.None);
            game.Command("claimDistrictReward",run.Job,key);
            yield return Until(()=>game.state.me.districtRewards?.Any(r=>r.id==run.Job)!=true &&
                game.stock.personal.Any(i=>i.key==key && i.qty==1),"selected personal reward issued once");
            if(testingDone)yield break;
            int rewardId=game.stock.personal.Single(i=>i.key==key).id;
            game.Command("claimDistrictReward",run.Job,key);
            yield return Until(()=>game.message?.Contains("Нет доступной личной награды за этот контракт")==true,
                "second personal claim rejected");
            if(testingDone)yield break;
            CheckCampaign(game.stock.personal.Count(i=>i.key==key)==1 && game.state.me.wallet==run.FieldWallet+70000,
                "repeat reward claim did not create an item");
            if(testingDone)yield break;
            Debug.Log($"[D202] reward actor={run.Actor} job={run.Job} key={key} id={rewardId}");
            yield return DeliveryBarrier(run,"reward-selected",rewardId.ToString());
            if(testingDone)yield break;
            CheckCampaign(File.ReadAllText(Path.Combine(run.PeerFolder,"reward-selected"))!=rewardId.ToString() &&
                game.stock.personal.All(i=>i.key!=(run.First?"bandage":"aid")),"each saw only their chosen reward");
            if(testingDone)yield break;
            TradeLot price=null;
            if(run.Carrier)
            {
                game.OpenHubProofTrade();
                if(game.stock.bag.Any(i=>i.id==run.Calculator))
                {
                    game.Exchange("unloadAll",0,fromBox:-1);
                    yield return Until(()=>game.stock.personal.Any(i=>i.id==run.Calculator),"calculator moved from bag to personal stash");
                    if(testingDone)yield break;
                }
                yield return Until(()=>InGame && game.state.me.zone==0 && HubStockReady() &&
                    game.state.factions?.contacts?[2].bids?.Any(b=>b.id==run.Calculator)==true,
                    "faction bid updates directly after private stow");
                if(testingDone)yield break;
                price=game.state.factions.contacts[2].bids.FirstOrDefault(b=>b.id==run.Calculator && b.key=="plant_calculator");
                CheckCampaign(price is {price:24000,extra:8000,qty:1},"neutral faction quotes 16000 plus 8000 demand for the calculator");
                if(testingDone)yield break;
                Debug.Log($"[D202] direct-quote actor={run.Actor} id={price.id} price={price.price}");
            }
            yield return DeliveryBarrier(run,"direct-quote-ready");
            if(testingDone)yield break;
            if(!run.Carrier)
            {
                CheckCampaign(game.state.factions.contacts[2].bids.All(b=>b.id!=run.Calculator) &&
                    game.stock.personal.Concat(game.stock.bag).All(i=>i.id!=run.Calculator),
                    "partner saw neither the calculator nor its personal bid");
                if(testingDone)yield break;
                Debug.Log($"[D202] quote-private actor={run.Actor} hiddenId={run.Calculator}");
            }
            yield return DeliveryBarrier(run,"direct-quote-checked");
            if(testingDone)yield break;
            if(run.Carrier)
            {
                long before=game.state.me.wallet;
                game.Exchange("supply",price.id,slot:2,quantity:price.price,fromBox:-1);
                yield return Until(()=>game.state.me.wallet==before+price.price && game.stock.personal.All(i=>i.id!=price.id),
                    "one calculator sold at its quoted price");
                if(testingDone)yield break;
                Debug.Log($"[D202] sale actor={run.Actor} id={price.id} before={before} price={price.price} after={game.state.me.wallet}");
            }
            else CheckCampaign(game.stock.personal.Concat(game.stock.bag).All(i=>i.id!=run.Calculator),"other player never received the calculator");
            if(testingDone)yield break;
            yield return DeliveryBarrier(run,"sale-checked");
            if(testingDone)yield break;
            if(run.Carrier)
            {
                var lot=game.state.factions.contacts[3].offers.Single(o=>o.code=="3.splint");
                CheckCampaign(lot is {open:true,left:2,qty:1,price:56000},"neutral doctor's offer for a splint");
                if(testingDone)yield break;
                long before=game.state.me.wallet;
                game.Exchange("obtain",lot.id,slot:3,quantity:lot.price,code:lot.code,fromBox:-1);
                yield return Until(()=>game.state.me.wallet==before-lot.price &&
                    game.state.factions.contacts[3].offers.Single(o=>o.code==lot.code).left==1 &&
                    game.stock.personal.Any(i=>i.key==lot.key && i.qty==1),"consumable purchase, item and party decrement");
                if(testingDone)yield break;
                Debug.Log($"[D202] purchase actor={run.Actor} id={game.stock.personal.Single(i=>i.key==lot.key).id} before={before} price={lot.price} after={game.state.me.wallet}");
            }
            else CheckCampaign(game.stock.personal.All(i=>i.key!="splint") && game.state.me.wallet==run.FieldWallet+70000 &&
                game.state.factions.contacts[3].offers.Single(o=>o.code=="3.splint").left==2,"purchase stayed personal");
            if(testingDone)yield break;
            yield return DeliveryBarrier(run,"trade-checked");
            if(testingDone)yield break;
            Debug.Log($"[D202] end actor={run.Actor} wallet={game.state.me.wallet} cash={game.state.balance} ids={string.Join(",",HubPersonalIds())} wins={game.state.me.progress.wins}");
            yield return ShotCampaign("04-controlled-delivery-return");
            if(!testingDone)File.WriteAllText(Path.Combine(campaignFolder,"delivery204.txt"),Ledger203());
        }

        IEnumerator Revisit204()
        {
            yield return Hub203();
            if(testingDone)yield break;
            CheckCampaign(Ledger203()==File.ReadAllText(Path.Combine(campaignFolder,"delivery204.txt")),
                "204 progress retained across restart");
            if(testingDone)yield break;
            var peer=Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,
                scenario=="delivery-a"?"b":"a","CampaignProof");
            File.WriteAllText(Path.Combine(campaignFolder,"ready204"),"ok");
            yield return Until(()=>File.Exists(Path.Combine(peer,"ready204")),"204 both saved accounts",25);
            if(testingDone)yield break;
            game.Command("travel",3);
            yield return Until(()=>!game.Loading && game.map?.region==3 && game.frame?.players?.Length==2 &&
                game.state.me.progress.wins==1 && game.state.balance==20000,"204 fresh joint visit",32);
            if(testingDone)yield break;
            yield return ShotCampaign("05-new-generation");
            File.WriteAllText(Path.Combine(campaignFolder,"revisit204"),"ok");
            yield return Until(()=>File.Exists(Path.Combine(peer,"revisit204")),"204 paired new visit",18);
            if(!testingDone)FinishCampaign();
        }
    }
}

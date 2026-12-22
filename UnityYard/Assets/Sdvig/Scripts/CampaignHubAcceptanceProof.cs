using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal void OpenHubProofTrade()=>OpenSupply(Depot.Trade);
    }

    public sealed partial class YardCoop
    {
        const long ExpectedHubGrant=150000;
        const string HubOffer="0.bolts";
        long hubWallet;

        CampaignData.TradeLot HubLot()=>game.state?.factions?.contacts?[0].offers?.FirstOrDefault(l=>l.code==HubOffer);
        bool HubStockReady()=>game.stock is {zone:0,personal:not null,items:not null};
        int[] HubPersonalIds()=>game.stock.personal.Select(i=>i.id).OrderBy(id=>id).ToArray();

        IEnumerator HubAcceptanceProof(bool buyer,int who,int peer,string world,string peerFolder,int region=1)
        {
            string Marker(string name)=>Path.Combine(campaignFolder,name);
            string PeerMarker(string name)=>Path.Combine(peerFolder,name);

            yield return Until(()=>HubStockReady() && HubLot()!=null,"profile stock and faction offers");
            if(testingDone)yield break;
            long startWallet=game.state.me.wallet;
            long cash=game.state.balance;
            var before=HubPersonalIds();
            var shared=game.stock.items.Select(i=>i.id).OrderBy(id=>id).ToArray();
            var lot=HubLot();
            CheckCampaign(game.state.me.gear?.Length>0 && lot is {open:true,left:2,qty:3,price:40000},
                "fresh gear and neutral offer: 2 available lots of 3 bolts at 40000 each");
            if(testingDone)yield break;
            Debug.Log($"[Hub] start actor={who} wallet={startWallet} expected={ExpectedHubGrant} cash={cash} lot={lot.code} price={lot.price} qty={lot.qty} left={lot.left} personal={string.Join(",",before)}");
            if(startWallet!=ExpectedHubGrant)
                Debug.Log($"[Hub] GAP grant expected={ExpectedHubGrant} actual={startWallet}");

            game.OpenHubProofTrade();
            yield return Until(()=>game.page==Campaign.Page.Base && game.depot==Campaign.Depot.Trade,"opened faction desk from board");
            if(testingDone)yield break;
            File.WriteAllText(Marker("stock-seen"),"ready");
            yield return Until(()=>File.Exists(PeerMarker("stock-seen")),"both read initial personal stock",20);
            if(testingDone)yield break;

            hubWallet=startWallet;
            int left=lot.left;
            int[] bought=Array.Empty<int>();
            bool affordable=startWallet>=lot.price;
            if(buyer)
            {
                if(affordable)
                {
                    game.Exchange("obtain",lot.id,slot:0,code:lot.code,quantity:lot.price,fromBox:-1);
                    hubWallet-=lot.price;
                    left--;
                    yield return Until(()=>HubStockReady() && game.state.me.wallet==hubWallet && HubLot()?.left==left &&
                        game.stock.personal.Where(i=>!before.Contains(i.id) && i.key==lot.key).Sum(i=>i.qty)==lot.qty,
                        "purchase debit, personal receipt and lot decrement");
                    if(testingDone)yield break;
                    bought=HubPersonalIds().Except(before).ToArray();
                    CheckCampaign(bought.Length>0 && before.All(afterId=>game.stock.personal.Any(i=>i.id==afterId)) &&
                        game.stock.items.Select(i=>i.id).OrderBy(id=>id).SequenceEqual(shared) && game.state.balance==cash,
                        "purchase kept existing items and left the shared stock and cash untouched");
                    if(testingDone)yield break;
                    Debug.Log($"[Hub] bought actor={who} before={startWallet} price={lot.price} after={hubWallet} left={lot.left}->{left} ids={string.Join(",",bought)}");
                }
                else
                {
                    CheckCampaign(game.state.me.wallet==startWallet && HubLot()?.left==left &&
                        HubPersonalIds().SequenceEqual(before),"unaffordable purchase left money, lots and items unchanged");
                    if(testingDone)yield break;
                    Debug.Log($"[Hub] GAP purchase requires {lot.price}, wallet={startWallet}");
                }
                // Publish only after closing the file, so an empty result cannot race the reader.
                File.WriteAllLines(Marker("bought.tmp"),bought.Select(id=>id.ToString()));
                File.Move(Marker("bought.tmp"),Marker("bought"));
            }
            else
            {
                yield return Until(()=>File.Exists(PeerMarker("bought")),"buyer finished the purchase step",25);
                if(testingDone)yield break;
                bought=File.ReadAllLines(PeerMarker("bought")).Select(int.Parse).ToArray();
                CheckCampaign(game.state.me.wallet==startWallet && HubLot()?.left==left &&
                    HubPersonalIds().SequenceEqual(before) && game.stock.items.All(i=>!bought.Contains(i.id)) &&
                    game.state.factions.contacts.All(side=>side.bids.All(i=>!bought.Contains(i.id))) &&
                    game.state.balance==cash,"peer's wallet, lot, personal stock and bids stayed independent");
                if(testingDone)yield break;
                Debug.Log($"[Hub] peer actor={who} buyer={peer} wallet={startWallet} left={left} hiddenIds={string.Join(",",bought)}");
            }
            var after=HubPersonalIds();

            var task=game.state.factions.contacts[0];
            if(!string.IsNullOrWhiteSpace(task.label) && task.target>0)
            {
                Debug.Log($"[Hub] errand actor={who} issuer={task.title} stage={task.stage} target={task.target} label={task.label}");
                game.Exchange("join",0,other:task.stage,slot:0,fromBox:-1);
                yield return Until(()=>game.state.factions?.contacts?[0].active==true,"faction errand accepted");
                if(testingDone)yield break;
            }
            else Debug.Log("[Hub] GAP faction errand has no story or objective");

            var priorSocket=socket;
            Leave();
            yield return Until(()=>priorSocket.Closed,"prior transport closed before rejoining",8);
            if(testingDone)yield break;
            // Leave clears the handshake guard. Bind the new socket to the same test world.
            expectedWorld=Guid.Parse(world).ToString("N");
            Join();
            yield return Until(()=>Ready && game!=null && !InGame && Station==0 && self?.id==who &&
                socket.World==world,"reconnected to original world and profile",18);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.page==Campaign.Page.Board && HubStockReady() &&
                HubLot()!=null && game.state.missions?.Length>0,"board and stock after reconnect");
            if(testingDone)yield break;
            CheckCampaign(game.state.me.wallet==hubWallet && game.state.balance==cash &&
                HubLot().left==left && HubPersonalIds().SequenceEqual(after),"same wallet, lot and item IDs after reconnect");
            if(testingDone)yield break;
            Debug.Log($"[Hub] rejoin actor={who} wallet={hubWallet} left={left} personal={string.Join(",",after)}");

            var job=game.state.missions.FirstOrDefault(m=>m.region==region);
            CheckCampaign(job!=null,"district contract present on board");
            if(testingDone)yield break;
            if(region==3)
            {
                var brief=game.state.settlementBriefing;
                CheckCampaign(job is {goal:"cloth",required:3,reward:100000,count:0} &&
                    brief?.job==job.id && !string.IsNullOrWhiteSpace(brief.title) &&
                    !string.IsNullOrWhiteSpace(brief.text),"control briefing binds to the fresh cloth contract");
                if(testingDone)yield break;
                Debug.Log($"[D202] briefing actor={who} job={job.id} title={brief.title} text={brief.text}");
            }
            game.Command("accept",job.id);
            yield return Until(()=>game.Accepted(job.id),"district board contract accepted");
            if(testingDone)yield break;
            Debug.Log($"[Hub] contract actor={who} id={job.id} region={job.region} item={job.goal} required={job.required} reward={job.reward}");
            yield return Shortcut(KeyCode.J);
            yield return Until(()=>game.page==Campaign.Page.Garage,"garage road panel");
            if(testingDone)yield break;
            var roads=game.state.routes;
            var free=roads.Single(r=>r.id==1);
            var settlement=roads.Single(r=>r.id==3);
            bool trial=region==3 || Environment.GetCommandLineArgs().Contains("-hubSettlement");
            CheckCampaign(free.open && free.price==0 && settlement.price==12000 &&
                (trial?settlement is {open:true,width:250,depth:250}:!settlement.open),
                "road panel: free Outskirts and 12000 Settlement fare with expected access");
            if(testingDone)yield break;
            Debug.Log($"[Hub] roads free={free.open}/{free.price} settlement={settlement.open}/{settlement.price} size={settlement.width}x{settlement.depth}");
        }
    }
}

using System;
using System.IO;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator SelectSupply(string key,bool quick=false)
        {
            if(testingDone)yield break;
            var list=game.privateShelf?game.stock.personal:game.stock.items;
            int index=Array.FindIndex(list,t=>t.key==key);
            CheckCampaign(index>=0 && index<8,"supply on page "+key);
            if(index<0 || testingDone)yield break;
            int ver=game.stock.ver,rev=game.stock.rev;
            yield return PressAt(178,211+index*62,quick);
            if(quick)yield return Until(()=>game.stock.ver!=ver || game.stock.rev!=rev,"transfer "+key);
        }

        IEnumerator RareSupply(string title,string key)
        {
            yield return Until(()=>game.stock.title==title && game.stock.risk==2,"found "+title);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.stock.hidden==0 && game.stock.items.Any(i=>i.key==key),"discovered "+key);
            if(testingDone)yield break;
            yield return SelectSupply(key);
            yield return ShotCampaign("94-"+key);
            yield return PressAt(187,715);
            yield return Until(()=>game.stock.bag.Any(i=>i.key==key) && game.stock.box==0,"collected "+key);
            yield return Shortcut(KeyCode.Tab);
        }

        IEnumerator ExpeditionProof()
        {
            var trail=JsonUtility.FromJson<RouteFile>(File.ReadAllText(Path.Combine(campaignFolder,"route.json"))).trails[0];
            yield return Until(()=>game.stock?.zone==0,"preparation ready");
            if(scenario=="route")
            {
                yield return PressAt(280,124);
                yield return ShotCampaign("137-route");
                yield return PressAt(887,652);
                yield return Until(()=>game.state.orders.chapter==1 && game.state.orders.step==0,"accept second chain");
                yield return PressAt(221,662);
                yield return VisitLot(0,0);
                yield return PressAt(151,669);
                yield return Until(()=>game.state.contacts[0].active,"haul assignment");
                yield return PressAt(269,34);
                yield return ShipCargo(12);
                if(testingDone)yield break;
                yield return Until(()=>game.state.orders.step==2 && game.state.contacts[0].done==5 &&
                    game.state.totals[1]==12 && game.state.effects.capacityBonus==500,"metal and cargo delivered in one run");
                yield return PressAt(727,39);
                yield return PressAt(820,129);
                yield return ShotCampaign("138-weight");
                yield return PressAt(875,37);
                yield return PressAt(473,128);
                yield return ShotCampaign("139-trip");
                yield return PressAt(280,34);
            }
            long balance=game.state.balance;
            if(scenario=="expedition-film")
            {
                Time.captureFramerate=30;
                Application.targetFrameRate=30;
                recording=true;
                StartCoroutine(CaptureCampaign());
                yield return HoldFrames(30);
            }
            yield return PressAt(155,695);
            yield return Until(()=>game.window==Campaign.Window.Pack && !game.privateShelf,"prepare selected contract");
            if(testingDone)yield break;
            yield return PressAt(882,71);
            yield return Until(()=>game.depot==Campaign.Depot.Trade,"open supplier");
            yield return VisitLot(2,3);
            yield return ShotCampaign("89-pass");
            yield return PressAt(1040,519);
            yield return Until(()=>StockCount("pass")==1 && game.state.balance==balance-3*Rubles.Unit,"buy one pass");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Tab);
            yield return PressAt(906,635);
            yield return Until(()=>game.stock.width==6,"30 slots");
            yield return SelectSupply("vest",true);
            yield return SelectSupply("pouch",true);
            yield return SelectSupply("pass");
            yield return PressAt(1179,300);
            yield return Until(()=>game.stock.personal.Length==1 && StockCount("pass")==0,"private pass");
            yield return PressAt(123,145);
            yield return Until(()=>game.privateShelf && game.stock.personal.Single().id==game.chosen,"select private stash");
            yield return ShotCampaign("90-private");
            yield return PressAt(1055,296);
            yield return Until(()=>game.stock.bag.Any(t=>t.key=="pass") && game.stock.personal.Length==0,"pack personal pass");
            if(testingDone)yield break;
            yield return PressAt(284,142);
            yield return SelectSupply("aid",true);
            yield return SelectSupply("wire",true);
            var wire=game.stock.bag.Single(i=>i.key=="wire");
            yield return DragAt(game.CellCenter(wire.col,wire.row),game.CellCenter(3,2),recording?23:4);
            yield return Until(()=>game.stock.bag.Any(i=>i.id==wire.id && i.row==2),"stage drag");
            yield return Shortcut(KeyCode.R);
            yield return Until(()=>game.stock.bag.Any(i=>i.id==wire.id && i.turned),"stage rotation");
            yield return ShotCampaign("91-layout");
            var cell=game.CellCenter(3,2);
            yield return PressAt(cell.x,cell.y,true);
            yield return Until(()=>StockCount("wire")==1 && game.stock.bag.Length==3,"return to selected storage");
            var pass=game.stock.bag.Single(i=>i.key=="pass");
            cell=game.CellCenter(pass.col,pass.row);
            yield return PressAt(cell.x,cell.y);
            int load=game.stock.load.total;
            yield return ShotCampaign("92-prepared");
            yield return PressAt(835,713);
            yield return Until(()=>game.map?.id==3 && game.player?.kits==2 && game.stock?.zone==3,"deploy prepared bag");
            if(testingDone)yield break;
            CheckCampaign(game.stock.load.total==load && game.stock.pouch>0 && game.stock.vest>0 &&
                game.stock.bag.Any(i=>i.id==pass.id),"same weight and gear");
            yield return FollowTrail(trail);
            yield return WalkLevel(118,56,5.21f);
            yield return WalkLevel(118,42,5.21f);
            yield return Observe("93-crossing",48,42,3);
            yield return WalkLevel(84.3f,42,5.21f);
            if(recording)yield return Pan(-90,32,27);
            yield return Observe("93-roof",83,42,32);
            yield return RareSupply("Ящик на крыше","relayUnit");
            if(testingDone)yield break;
            yield return WalkLevel(30,42,5.21f);
            yield return WalkLevel(30,51,5.21f);
            yield return WalkLevel(12,51,5.21f);
            yield return WalkLevel(12,42,5.21f);
            yield return WalkLevel(30,42);
            yield return WalkLevel(30,55);
            yield return WalkLevel(12,55);
            yield return WalkLevel(12,50);
            yield return WalkLevel(29,50,-4);
            yield return WalkLevel(72,50,-4);
            yield return WalkLevel(72,30.5f,-4);
            if(recording)yield return Pan(0,32,25);
            yield return Observe("94-tunnel",72,29,32);
            yield return RareSupply("Ящик ремонтника","bearing");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.M);
            yield return ShotCampaign("95-basement");
            yield return Shortcut(KeyCode.M);
            yield return WalkLevel(72,43,-4);
            if(recording)yield return Pan(90,-4,35);
            yield return Observe("96-freight",76,43,-4);
            CheckCampaign(game.player.exit==3,"lift service area");
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.player.action?.verb=="exit","lift called");
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.player.action?.verb!="exit" && game.stock.bag.Any(i=>i.id==pass.id),"cancel keeps ticket");
            if(recording)yield return HoldFrames(22);
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock.zone==0,"lift arrived");
            if(testingDone)yield break;
            CheckCampaign(game.state.me.lastTrip.exit=="Грузовой подъёмник" && StockCount("pass")==0 &&
                game.stock.personal.All(i=>i.key!="pass") && StockCount("bearing")==1 && StockCount("relayUnit")==1 &&
                game.stock.personal.Count(i=>i.key=="aid")==1,"cost, rare supplies and spare medicine");
            yield return ShotCampaign("97-delivery");
            yield return PressAt(1120,632);
            yield return PressAt(852,119);
            yield return PressAt(294,545);
            yield return ShotCampaign("98-project");
            yield return PressAt(1120,630);
            yield return Until(()=>game.state.projects.Contains("lift") && game.state.balance>=29*Rubles.Unit && StockCount("bearing")==0 &&
                StockCount("relayUnit")==0,"commission lift");
            if(testingDone)yield break;
            yield return ShotCampaign("99-upgraded");
            yield return PressAt(306,36);
            yield return PressAt(465,128);
            yield return ShotCampaign("99-open");
            if(scenario=="route")
            {
                yield return PressAt(283,126);
                yield return Until(()=>game.state.orders.step==3,"lift completes second order");
                yield return ShotCampaign("140-claim");
                long prev=game.state.balance;
                yield return PressAt(916,650);
                yield return Until(()=>game.state.orders.chapter==2 && game.state.balance==prev+18*Rubles.Unit,"paid last order once");
                yield return ShotCampaign("141-complete");
            }
            if(recording)
            {
                recording=false;
                yield return Until(()=>filmClosed,"expedition film");
            }
            FinishCampaign();
        }

        IEnumerator RecoveryProof()
        {
            yield return Until(()=>game.stock?.zone==0,"ready to retrieve");
            if(scenario=="courier")
            {
                var rescue=game.state.missions.Single(m=>m.goal=="drone");
                CheckCampaign(rescue.lost?.Length==1,"lost gear visible at base");
                if(testingDone)yield break;
                game.Select(rescue.id);
                yield return PressAt(619,704);
                yield return ShotCampaign("102-route");
                yield return Contract("drone");
                yield return Until(()=>game.stock.title?.StartsWith("Сумка")==true,"owner bag nearby");
                if(testingDone)yield break;
                yield return Shortcut(KeyCode.M);
                yield return ShotCampaign("102-marker");
                yield return Shortcut(KeyCode.M);
                yield return Shortcut(KeyCode.Tab);
                CheckCampaign(game.stock.items.Length==2 && game.stock.items.All(i=>i.Sealed),"two sealed items");
                yield return ShotCampaign("103-bag");
                int original=game.stock.box;
                yield return SelectSupply("wire",true);
                if(testingDone)yield break;
                var item=game.stock.bag.Single(i=>i.key=="wire");
                var point=game.CellCenter(item.col,item.row);
                yield return PressAt(point.x,point.y);
                yield return PressAt(1090,301);
                yield return Until(()=>game.stock.box!=original && game.stock.items.Any(i=>i.id==item.id && i.Sealed) &&
                    game.frame.caches.Count(b=>b.kind=="lost")==2,"two marked bags after placing a return item");
                if(testingDone)yield break;
                yield return Shortcut(KeyCode.Tab);
                yield return Shortcut(KeyCode.M);
                yield return PressAt(1262,671);
                yield return ShotCampaign("103-markers");
                yield return Shortcut(KeyCode.M);
                yield return Shortcut(KeyCode.Tab);
                yield return PressAt(190,712);
                yield return Until(()=>game.stock.box==original && game.stock.bag.Any(i=>i.id==item.id && i.Sealed) &&
                    game.frame.caches.Count(b=>b.kind=="lost")==1,"picked up sealed item at second marker");
                if(testingDone)yield break;
                yield return PressAt(190,712);
                yield return Until(()=>game.stock.bag.Count(i=>i.Sealed)==2,"carry partner items");
                yield return ShotCampaign("103-carry");
                yield return Shortcut(KeyCode.Tab);
                yield return Shortcut(KeyCode.E);
                yield return Until(()=>game.window==Campaign.Window.Report && game.stock.zone==0,"courier evacuated");
                if(testingDone)yield break;
                CheckCampaign(game.state.me.lastTrip.returned.Length==2 && game.stock.personal.Length==0 &&
                    StockCount("vest")==0 && StockCount("wire")==0,"not credited to courier");
                yield return ShotCampaign("104-courier");
            }
            else
            {
                yield return Shortcut(KeyCode.Tab);
                yield return SelectSupply("vest",true);
                yield return SelectSupply("wire",true);
                if(testingDone)yield break;
                int vest=game.stock.vest,wire=game.stock.bag.Single(i=>i.key=="wire").id;
                yield return Shortcut(KeyCode.Tab);
                yield return Contract("drone");
                if(testingDone)yield break;
                yield return WalkLevel(game.map.startX,game.map.startZ-.9f);
                yield return Until(()=>game.player.down>0,"emergency in field",48);
                if(testingDone)yield break;
                yield return ShotCampaign("100-help");
                yield return Shortcut(KeyCode.E);
                yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0 && game.stock.vest==0 &&
                    game.state.me.lastTrip.lostItems.Length==2,"lost bag waiting");
                if(testingDone)yield break;
                yield return ShotCampaign("101-loss");
                yield return PressAt(871,635);
                yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.personal.Length==0,"nothing home yet");
                yield return ShotCampaign("102-waiting");
                yield return Until(()=>game.stock.personal.Length==2,"received delivery from second client",55);
                if(testingDone)yield break;
                CheckCampaign(game.state.missions.Single(m=>m.goal=="drone").lost.Length==0,"lost marker cleared");
                CheckCampaign(game.stock.personal.Any(i=>i.id==vest) && game.stock.personal.Any(i=>i.id==wire) &&
                    game.stock.personal.All(i=>!i.Sealed) && StockCount("wire")==0,"same ids delivered privately");
                yield return PressAt(121,147);
                yield return SelectSupply("vest");
                yield return ShotCampaign("105-returned");
                yield return PressAt(1050,302);
                yield return Until(()=>game.stock.vest==vest && game.stock.personal.Length==1,"owner equipped returned vest");
            }
            FinishCampaign();
        }
    }
}

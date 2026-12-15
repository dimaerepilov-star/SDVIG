using System;
using UnityEngine;
using System.Collections;
using System.Linq;

namespace Sdvig.Yard
{

    public sealed partial class YardCoop
    {
        int StockCount(string key)=>game.stock.items.Where(a=>a.key==key).Sum(a=>a.qty);

        IEnumerator AllFromBox(int count)
        {
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Length==count,"open "+count+" stacks");
            if(testingDone)yield break;
            if(recording)yield return HoldFrames(28);
            yield return PressAt(252,711);
            yield return Until(()=>game.stock.box==0,"collect all with button");
            if(recording)yield return HoldFrames(24);
            yield return Shortcut(KeyCode.Tab);
        }
        IEnumerator GatherParts()
        {
            if(recording)
            {
                yield return PressAt(875,37);
                yield return PressAt(875,122);
                yield return HoldFrames(40);
                yield return PressAt(288,633);
                yield return Until(()=>game.state.orderList?.key=="lights","film request");
                yield return HoldFrames(32);
                yield return PressAt(278,32);
                yield return HoldFrames(27);
            }
            yield return Contract("sorting");
            if(testingDone)yield break;
            float x=game.map.startX,z=game.map.startZ;
            yield return Until(()=>game.player.prompt?.verb=="search","crate");
            if(recording)
            {
                yield return Pan(-54,29,25);
                yield return HoldFrames(31);
            }
            if(scenario=="merchants" || scenario=="merchants-film")yield return ShotCampaign("115-field");
            yield return AllFromBox(5);
            if(testingDone)yield break;
            yield return FollowTrail(new Trail {points=new[]{new Vector2(x+1.9f,z-2.65f)}});
            if(recording)yield return Pan(13,40,20);
            game.Look(13,40);game.Move(0,0,false,false);
            yield return Until(()=>game.stock.title=="Болты" && game.player.prompt?.verb=="search","floor find");
            yield return ShotCampaign("63-bolts");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.stock.bag.Any(i=>i.key=="bolts" && i.qty==5) && game.window==Campaign.Window.None,"one key pickup");
            yield return FollowTrail(new Trail {points=new[]{new Vector2(x-2.72f,z-4.37f)}});
            if(recording)yield return Pan(-19,13,24);
            game.Look(-19,13);game.Move(0,0,false,false);
            yield return Until(()=>game.stock.title=="Технический шкаф" && game.player.prompt?.verb=="search","technical cabinet");
            yield return ShotCampaign("64-cabinet");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Length==4,"cabinet open");
            yield return ShotCampaign("65-inspect");
            yield return PressAt(199,710);
            yield return Until(()=>game.stock.bag.Any(i=>i.key=="cloth") && game.stock.box==0,"cabinet emptied");
            yield return ShotCampaign("66-loot");
            yield return Shortcut(KeyCode.M);
            CheckCampaign(game.window==Campaign.Window.Map,"open map from pack");
            if(scenario=="merchants" || scenario=="merchants-film")
            {
                yield return PressAt(989,73);
                CheckCampaign(game.fieldOrders,"personal and shared objectives on the map");
                yield return ShotCampaign("116-field-orders");
                yield return Shortcut(KeyCode.Q);
                CheckCampaign(!game.fieldOrders,"floor key returns to map");
            }
            if(recording)yield return HoldFrames(28);
            yield return Shortcut(KeyCode.M);
            if(scenario=="economy-crew")
            {
                yield return Until(()=>game.state.team.Length==2 && game.state.orderList?.key=="lights","request from partner",35);
                if(testingDone)yield break;
                CheckCampaign(game.state.orderList.needs.Count()==4,"nested project on field HUD");
                game.Look(16,6);
                yield return ShotCampaign("66-request");
                game.Look(-67,5);
                yield return ShotCampaign("66-request-west");
            }
            if(testingDone)yield break;
            if(recording)yield return HoldFrames(18);
            yield return FollowTrail(new Trail{points=new[]{new Vector2(x,z)}});
            if(recording)yield return Pan(-25,7,48);
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0,"successful extraction");
            if(testingDone)yield break;
            CheckCampaign(StockCount("cloth")==2 && StockCount("bolts")==5 && StockCount("wire")==2 && StockCount("lamp")==2 &&
                game.state.me.lastTrip.kept.Length==8,"exact manifest");
            yield return ShotCampaign("67-return");
            yield return PressAt(1238,208);
            yield return ShotCampaign("68-return-page");
        }

        IEnumerator SupplyWork(bool guest)
        {
            if(guest)
            {
                yield return PressAt(874,34);
                yield return PressAt(640,128);
                yield return Until(()=>game.depot==Campaign.Depot.Craft,"production desk");
                yield return ShotCampaign("69-shortage");
                yield return PressAt(875,122);
                yield return PressAt(300,631);
                yield return Until(()=>game.state.orderList?.key=="lights","request a project from base");
                yield return ShotCampaign("69-order");
                yield return PressAt(655,123);
                yield return Until(()=>StockCount("cloth")==2,"received shipment",35);
                yield return new WaitForSecondsRealtime(1.3f);
            }
            else yield return PressAt(1034,638);
            yield return Until(()=>game.window==Campaign.Window.None && game.depot==Campaign.Depot.Craft,"production after report");
            yield return ShotCampaign("70-production");
            yield return PressAt(1120,632);
            yield return Until(()=>StockCount("pouch")==1 && StockCount("cloth")==1 && StockCount("tape")==1,"craft protective cover");
            yield return PressAt(293,401);
            yield return ShotCampaign("71-light-parts");
            yield return PressAt(1120,632);
            yield return Until(()=>StockCount("lampUnit")==1 && StockCount("lamp")==1 && StockCount("wire")==1,"assembled fixture");
            if(recording)yield return HoldFrames(33);
            yield return PressAt(297,520);
            if(recording)yield return HoldFrames(37);
            yield return PressAt(1120,632);
            yield return Until(()=>StockCount("fasteners")==1 && StockCount("nails")==8 && StockCount("bolts")==0,"assembled kit");
            if(testingDone)yield break;
            yield return PressAt(875,122);
            yield return ShotCampaign("72-plans");
            yield return PressAt(1072,129);
            yield return Until(()=>game.depot==Campaign.Depot.Trade,"supplier");
            yield return VisitLot(2,1);
            yield return ShotCampaign("73-exchange");
            yield return PressAt(1094,602);
            if(recording)yield return HoldFrames(23);
            yield return PressAt(1094,602);
            yield return Until(()=>game.state.balance==4*Rubles.Unit && StockCount("wire")==0,"one wire sold");
            if(recording)yield return HoldFrames(31);
            yield return PressAt(875,122);
            if(recording)yield return HoldFrames(45);
            yield return PressAt(1094,630);
            yield return Until(()=>game.state.projects.Contains("lights") && StockCount("lampUnit")==0 && game.state.balance==1*Rubles.Unit,"shared lights");
            CheckCampaign(string.IsNullOrEmpty(game.state.orderList?.key),"no outdated shopping list");
            if(testingDone)yield break;
            yield return ShotCampaign("74-lights");
            yield return PressAt(603,120);
            yield return PressAt(219,508);
            yield return PressAt(686,636);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Any(i=>i.id==game.chosen && i.key=="fasteners"),"locate product");
            if(recording)yield return HoldFrames(33);
            yield return PressAt(1310,300);if(recording)yield return HoldFrames(23);yield return PressAt(1310,300);
            yield return Until(()=>StockCount("fasteners")==0 && game.state.balance==9*Rubles.Unit,"sold crafted goods");
            yield return PressAt(865,70);
            yield return VisitLot(0,0);
            if(recording)yield return HoldFrames(30);
            yield return PressAt(1094,536);
            yield return Until(()=>StockCount("bolts")==3 && game.state.balance==3*Rubles.Unit,"bought exact batch");
            yield return ShotCampaign("75-purchased");
        }

        IEnumerator VisitLot(int shop,int index)
        {
            yield return PressAt(213,252+shop*77);
            yield return PressAt(583,248+index*61);
        }

        IEnumerator SupplyProof()
        {
            bool guest=scenario=="supplier",team=scenario=="economy-crew";
            yield return Until(()=>game.stock?.zone==0,"shared shelf ready");
            if(!guest)yield return GatherParts();
            if(testingDone)yield break;
            if(team)
            {
                yield return Until(()=>game.state.projects.Contains("lights") && StockCount("bolts")==3 && game.state.balance==3*Rubles.Unit,
                    "partner manufactured and traded",55);
                yield return PressAt(687,628);
            }
            else yield return SupplyWork(guest);
            if(testingDone)yield break;
            if(guest)
            {
                yield return Until(()=>StockCount("pouch")==0,"partner took pouch");
                yield return Until(()=>StockCount("lamp")==2,"partner kept one lamp",48);
                CheckCampaign(StockCount("wire")==0 && StockCount("nails")==8 && game.state.balance==3*Rubles.Unit,"no duplicate or unprotected cargo");
                yield return Shortcut(KeyCode.Tab);
                yield return ShotCampaign("79-partner-shelf");
                FinishCampaign();yield break;
            }
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.window==Campaign.Window.Pack,"base stock");
            yield return PressAt(291,142);
            int pouchIndex=Array.FindIndex(game.stock.items,x=>x.key=="pouch");
            yield return PressAt(192,211+pouchIndex*62,true);
            yield return Until(()=>game.stock.pouch>0 && StockCount("pouch")==0,"take personal pouch");
            yield return ShotCampaign("76-equipped");
            yield return Shortcut(KeyCode.Tab);
            yield return Contract(team?"drone":"relay");
            yield return Until(()=>game.player.prompt?.verb=="search","second cache");
            yield return AllFromBox(5);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Tab);
            var lamp=game.stock.bag.First(i=>i.key=="lamp");
            var point=game.CellCenter(lamp.col,lamp.row);
            yield return PressAt(point.x,point.y);
            yield return PressAt(1182,612);
            yield return Until(()=>game.stock.secured==lamp.id,"protect selected item");
            yield return ShotCampaign("77-secured");
            yield return Shortcut(KeyCode.Tab);
            if(team)
            {
                yield return FollowTrail(new Trail {points=new[]{new Vector2(game.map.startX,game.map.startZ-1.6f)}});
                yield return Until(()=>game.player.down>0,"emergency return available",35);
                yield return ShotCampaign("77-recovery");
            }
            else
            {
                yield return Shortcut(KeyCode.M);
                yield return ShotCampaign("77-map");
                yield return Shortcut(KeyCode.M);
                if(!recording)
                {
                    var x=game.map.startX;var z=game.map.startZ;
                    yield return FollowTrail(new Trail {points=new[]{new Vector2(x-2.7f,z-4.4f)}});
                    game.Look(-19,13);
                    yield return ShotCampaign("77-lit");
                    yield return FollowTrail(new Trail {points=new[]{new Vector2(x,z)}});
                }
            }
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0,"second return");
            if(testingDone)yield break;
            var result=game.state.me.lastTrip;
            if(team)CheckCampaign(result.outcome=="down" && result.kept.Length==1 && result.lostItems.Length==4 &&
                result.kept[0].key=="lamp" && game.stock.pouch==0 && StockCount("lamp")==2,"only secured item came back");
            else CheckCampaign(result.outcome=="delivered" && result.kept.Length==5 && game.stock.pouch!=0,"safe return preserves cover");
            yield return ShotCampaign("78-outcome");
            if(recording)
            {
                yield return HoldFrames(40);
                recording=false;
                yield return Until(()=>filmClosed,"supply film complete");
            }
            FinishCampaign();
        }
    }
}

using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator RoomShot(int room,string name)
        {
            yield return PressAt(room==0?763:room==1?941:1104,207);
            yield return Until(()=>game.RoomReady,"static room view "+room);
            yield return ShotCampaign(name);
        }
        // Two unseeded clients share a recipe, not progress or stock limits at a merchant.
        IEnumerator CrewTrade(bool operatorAtBase)
        {
            yield return Until(()=>game.stock?.zone==0,"base stock ready");
            yield return PressAt(282,125);
            if(!operatorAtBase)
            {
                yield return PressAt(940,645);
                yield return Until(()=>game.state.orders.step==0,"crew assignment ready");
            }
            yield return PressAt(216,661);
            yield return VisitLot(operatorAtBase?2:1,0);
            yield return PressAt(167,666);
            yield return Until(()=>game.state.contacts[operatorAtBase?2:1].active,"distinct personal assignment");
            if(operatorAtBase)
            {
                yield return PressAt(454,125);
                yield return Until(()=>game.state.orders.step==1 && StockCount("lamp")==2,"runner delivered the parts",50);
                if(testingDone)yield break;
                CheckCampaign(game.state.totals[0]==0 && game.state.contacts[1].done==0,"no practice or personal credit at desk");
                yield return ShotCampaign("130-received");
                yield return PressAt(959,646);
                yield return PressAt(1094,632);
                yield return Until(()=>game.state.orders.step==2 && game.state.contacts[2].done==1 && StockCount("lampUnit")==1,"craft for runner");
                yield return PressAt(1072,128);
                yield return VisitLot(2,5);
                yield return PressAt(191,671);
                yield return Until(()=>game.state.contacts[2].trust==1,"operator increased reputation");
                yield return PressAt(1094,602);
                yield return PressAt(1094,602);
                yield return Until(()=>game.state.balance==10*Rubles.Unit && StockCount("lampUnit")==0,"fund the shift");
                yield return VisitLot(2,3);
                yield return PressAt(1091,533);
                yield return Until(()=>game.state.suppliesLeft[14]==1,"operator used one");
                yield return Until(()=>StockCount("pass")==3 && game.state.balance==1*Rubles.Unit,"runner purchased independently",20);
                CheckCampaign(game.state.suppliesLeft[14]==1,"partner did not use operator stock");
                yield return ShotCampaign("133-operator");
            }
            else
            {
                yield return PressAt(277,37);
                yield return GatherParts();
                if(testingDone)yield break;
                yield return PressAt(298,632);
                yield return PressAt(282,125);
                yield return Until(()=>game.state.orders.step==2 && StockCount("pass")==1,"operator finished second step",40);
                CheckCampaign(game.state.contacts[2].trust==0 && game.state.contacts[1].done==2 &&
                    game.state.suppliesLeft[14]==2,"operator did not use runner stock or affect reputation");
                yield return ShotCampaign("131-shared");
                yield return PressAt(214,674);
                yield return VisitLot(2,3);
                for(int i=1;i<=2;i++)
                {
                    yield return PressAt(1091,533);
                    yield return Until(()=>game.state.suppliesLeft[14]==2-i && StockCount("pass")==1+i,"runner purchase "+i);
                }
                yield return ShotCampaign("132-runner");
            }
            yield return PressAt(278,37);
        }

        IEnumerator MedicProof()
        {
            yield return Contract("drone");
            if(testingDone)yield break;
            yield return WalkLevel(game.map.startX,game.map.startZ-.9f);
            yield return Until(()=>game.player.down>0 && game.player.kits==2,"clinic provided two kits",48);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.H);
            yield return Until(()=>game.player.action?.verb=="heal","start treatment");
            yield return Shortcut(KeyCode.X);
            yield return Until(()=>!game.Busy && game.player.kits==2 && game.state.totals[2]==0,"no practice for cancellation");
            for(int i=1;i<=2;i++)
            {
                yield return Shortcut(KeyCode.H);
                yield return Until(()=>game.player.action?.verb=="heal","started medical action "+i);
                if(i==1)
                {
                    yield return new WaitForSecondsRealtime(.39f);
                    yield return ShotCampaign("142-healing");
                }
                yield return Until(()=>game.state.totals[2]==i && game.player.kits==2-i,"credited completed action "+i);
                if(testingDone)yield break;
                yield return Until(()=>game.player.down>0,"return option "+i,48);
                if(testingDone)yield break;
            }
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0,"aid progress after return");
            yield return PressAt(284,634);
            yield return PressAt(728,37);
            yield return PressAt(824,124);
            CheckCampaign(Mathf.Abs(game.state.effects.heal-1.4f)<.001f,"treatment time after practice");
            yield return ShotCampaign("143-aid");
            FinishCampaign();
        }

        IEnumerator MerchantProof()
        {
            yield return Until(()=>game.stock?.zone==0,"career inventory");
            if(scenario=="merchants-film")
            {
                Time.captureFramerate=30;
                Application.targetFrameRate=30;
                recording=true;
                StartCoroutine(CaptureCampaign());
                yield return HoldFrames(28);
            }
            yield return PressAt(875,37);
            yield return RoomShot(0,"110-workshop");
            yield return RoomShot(1,"111-storage");
            yield return RoomShot(2,"112-medical");
            yield return PressAt(281,38);
            yield return PressAt(282,129);
            yield return Until(()=>game.depot==Campaign.Depot.Orders,"orders from board");
            yield return ShotCampaign("113-orders");
            yield return PressAt(961,652);
            yield return Until(()=>game.state.orders.step==0,"accepted for shift");
            yield return PressAt(226,670);
            yield return Until(()=>game.depot==Campaign.Depot.Trade,"market from shift");
            yield return VisitLot(0,3);
            yield return ShotCampaign("114-shortage");
            for(int i=0;i<3;i++)
            {
                yield return VisitLot(i,i==2?5:0);
                if(recording)yield return HoldFrames(19);
                yield return PressAt(186,670);
                yield return Until(()=>game.state.contacts[i].active,"personal errand "+i);
            }
            yield return ShotCampaign("115-locked");
            yield return PressAt(281,38);
            yield return GatherParts();
            if(testingDone)yield break;
            CheckCampaign(game.state.contacts[1].done==2 && game.state.totals[0]==2 &&
                game.state.orders.step==1 && game.state.totals[1]==game.state.me.lastTrip.cargo,"two searches credited and actual metal only");
            yield return PressAt(297,637);
            yield return PressAt(283,128);
            yield return ShotCampaign("116-team-progress");
            yield return PressAt(912,647);
            yield return Until(()=>game.depot==Campaign.Depot.Craft,"open stage recipe");
            if(recording)yield return HoldFrames(32);
            yield return PressAt(1120,632);
            yield return Until(()=>game.state.contacts[2].done==1 && game.state.orders.step==2 &&
                StockCount("lampUnit")==1,"one craft advances both stories");
            if(testingDone)yield break;
            yield return PressAt(1072,129);
            yield return VisitLot(2,5);
            yield return ShotCampaign("117-hand-in");
            yield return PressAt(182,666);
            yield return Until(()=>game.state.contacts[2].trust==1 && !game.state.contacts[2].active,"electrician reward");
            yield return ShotCampaign("118-reputation");
            yield return VisitLot(2,4);
            yield return ShotCampaign("119-barter");
            long alloy=game.state.balance;
            yield return PressAt(1107,535);
            yield return Until(()=>StockCount("pass")==1 && StockCount("lamp")==0,"lamp traded for a pass");
            CheckCampaign(game.state.balance==alloy && game.state.suppliesLeft[15]==0,"no hidden barter fee");
            yield return ShotCampaign("120-empty");
            yield return PressAt(1107,535);
            yield return VisitLot(2,3);
            for(int i=1;i<=2;i++)
            {
                yield return PressAt(1107,535);
                yield return Until(()=>StockCount("pass")==i+1 && game.state.suppliesLeft[14]==2-i,"limited lot "+i);
                if(recording)yield return HoldFrames(21);
            }
            yield return PressAt(1107,535);
            yield return ShotCampaign("121-limit");
            CheckCampaign(StockCount("pass")==3 && game.state.balance==alloy-6*Rubles.Unit,"sold out stays disabled");
            yield return VisitLot(1,1);
            yield return PressAt(185,670);
            yield return Until(()=>game.state.contacts[1].trust==1,"medic reward");
            yield return PressAt(185,670);
            yield return Until(()=>game.state.contacts[1].active,"next personal errand");
            yield return ShotCampaign("122-doctor");
            if(testingDone)yield break;
            yield return PressAt(875,122);
            string[] projects={"lights","shelves","clinic","lift"};
            for(int i=0;i<projects.Length;i++)
            {
                yield return PressAt(260,267+92*i);
                if(recording)yield return HoldFrames(16);
                yield return PressAt(1094,630);
                yield return Until(()=>game.state.projects.Contains(projects[i]),"built "+projects[i]);
                if(testingDone)yield break;
            }
            yield return PressAt(302,127);
            yield return RoomShot(2,"123-medical");
            yield return RoomShot(1,"124-storage");
            yield return PressAt(767,210);
            for(int i=1;i<=5;i++)
            {
                yield return PressAt(302,574);
                yield return Until(()=>game.state.baseLevel==i && game.RoomReady,"workshop upgrade "+i);
                if(recording)yield return HoldFrames(13);
            }
            yield return ShotCampaign("125-workshop");
            yield return PressAt(1312,208);
            yield return ShotCampaign("126-log");
            CheckCampaign(!game.RoomReady,"room camera and texture released");
            yield return PressAt(734,35);
            yield return PressAt(824,128);
            yield return ShotCampaign("127-practice");
            yield return PressAt(279,37);
            yield return Contract("relay");
            yield return Until(()=>game.player.prompt?.verb=="search","new untouched cache");
            yield return ShotCampaign("128-order-hud");
            yield return AllFromBox(5);
            yield return Until(()=>game.state.totals[0]==3,"first practice level");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0,"returned after practice");
            yield return PressAt(309,634);
            yield return PressAt(731,33);
            yield return ShotCampaign("129-level");
            if(recording)
            {
                recording=false;
                yield return Until(()=>filmClosed,"merchant film");
            }
            FinishCampaign();
        }
    }
}

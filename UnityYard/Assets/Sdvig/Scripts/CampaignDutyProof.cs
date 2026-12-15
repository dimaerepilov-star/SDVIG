using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator DutyProof()
        {
            yield return Until(()=>game.stock?.zone==0 && game.state.duty?.serial==1,"request at empty warehouse");
            if(testingDone)yield break;
            yield return PressAt(282,125);
            yield return ShotCampaign("180-orders");
            yield return PressAt(952,652);
            yield return Until(()=>game.state.orders.chapter==2 && game.state.orders.step==0,"accepted ventilation order");
            if(testingDone)yield break;
            yield return PressAt(952,652);
            yield return Contract("sorting");
            if(testingDone)yield break;
            float x=game.map.startX,z=game.map.startZ;
            yield return Observe("181-request",x+5.3f,z-6.5f,7);
            yield return Shortcut(KeyCode.M);
            yield return ShotCampaign("182-marker");
            yield return PressAt(1010,71);
            yield return Until(()=>game.fieldOrders,"current request from map");
            yield return ShotCampaign("182-duty-map");
            yield return Shortcut(KeyCode.M);
            yield return WalkLevel(x+3.7f,z-6.1f);
            if(testingDone)yield break;
            yield return Observe("183-parts",x+5.65f,z-7.75f,32);
            foreach(string key in new[]{"powerCell","airFilter","seal"})
            {
                var item=game.frame.caches.FirstOrDefault(b=>b.name==key);
                CheckCampaign(item!=null && item.kind=="loose","loose "+key);
                if(testingDone)yield break;
                yield return WalkLevel(item.x-.55f,item.z+.41f);
                yield return Until(()=>game.player.prompt?.verb=="search" && game.stock.box==item.id && game.stock.items.Length==1,"ready "+key);
                if(testingDone)yield break;
                yield return Shortcut(KeyCode.F);
                yield return Until(()=>game.stock.bag.Any(i=>i.key==key && i.qty==(key=="seal"?2:1))
                    && !game.frame.caches.Any(b=>b.id==item.id),"in bag and gone from scene "+key);
                if(testingDone)yield break;
            }
            yield return Shortcut(KeyCode.Tab);
            yield return ShotCampaign("184-parts");
            yield return Shortcut(KeyCode.Tab);
            yield return WalkLevel(x,z);
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock.zone==0 && game.state.orders.step==1 &&
                game.state.duty.have==1 && StockCount("airFilter")==1 && StockCount("seal")==2,"goods returned to warehouse");
            if(testingDone)yield break;
            game.Open(Campaign.Window.None);
            yield return PressAt(282,125);
            yield return ShotCampaign("185-due");
            int reward=game.state.duty.reward;long before=game.state.balance;
            yield return PressAt(951,656);
            yield return Until(()=>Ready && !InGame && attendant!=null && state.duty?.have==1,"return to patrolling attendant");
            if(testingDone)yield break;
            // HomeWalk already mirrors X for the western yard.
            yield return HomeWalk(1.65f,6.03f);
            yield return Until(()=>NearDuty,"near checkpoint");
            if(testingDone)yield break;
            var offset=attendant.Position-own.Position;
            heading=Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg;
            tilt=4;
            yield return new WaitForSecondsRealtime(.42f);
            yield return ShotCampaign("186-duty");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>state.duty.paid && state.duty.have==0 && state.balance==before+reward,"one request payout");
            if(testingDone)yield break;
            yield return ShotCampaign("187-paid");
            yield return HomeWalk(0,0);
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.stock?.zone==0 && game.state.orders.step==2 &&
                StockCount("powerCell")==0 && StockCount("seal")==2 && game.state.balance==before+reward,"warehouse and order advanced together");
            if(testingDone)yield break;
            yield return PressAt(282,125);
            yield return ShotCampaign("188-next");
            FinishCampaign();
        }
    }
}

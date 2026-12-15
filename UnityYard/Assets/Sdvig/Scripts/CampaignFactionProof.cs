using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator AirOrderProof()
        {
            yield return Shortcut(KeyCode.Tab);
            yield return PressAt(880,71);
            yield return Until(()=>game.depot==Campaign.Depot.Trade && game.state.factions?.airOrder is {normal:5,ordered:15,accepted:false},
                "server chances and unsigned air order");
            if(testingDone)yield break;
            yield return PressAt(168,360);
            yield return PressAt(1000,190);
            yield return ShotCampaign("181-order");
            yield return PressAt(584,644);
            yield return Until(()=>game.state.factions?.airOrder is {accepted:true,serial:1},"accepted air order");
            if(testingDone)yield break;
            yield return ShotCampaign("182-accepted");
            yield return Shortcut(KeyCode.Tab);
            game.Command("travel",1);
            yield return Until(()=>game.map?.region==1 && !game.Loading && game.player!=null,"arrival in outskirts",22);
            if(testingDone)yield break;
            game.Move(1,0,false,false);
            yield return new WaitForSecondsRealtime(.29f);
            game.Move(0,0,false,false);
            yield return Until(()=>game.frame?.air is {duration:>0,left:>0,freight:true,box:0},"server announcement",30);
            if(testingDone)yield break;
            yield return ShotCampaign("183-announcement");
            yield return Shortcut(KeyCode.M);
            yield return ShotCampaign("184-air-map");
            yield return Shortcut(KeyCode.M);
            FinishCampaign();
        }

        IEnumerator AirViewProof()
        {
            yield return Until(()=>InGame && game?.frame?.air is {duration:>0,box:0} && game.player!=null && !game.Loading,
                "flight resumed",20);
            if(testingDone)yield break;
            var delta=game.frame.air.Pos-game.player.Pos;
            float yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            yield return Until(()=>game.frame.air.left<4.2f,"approach",16);
            if(testingDone)yield break;
            game.Look(yaw+4,-37);game.Move(0,0,false,false);
            yield return ShotCampaign("185-descent");
            yield return Until(()=>game.frame.air.left<1.6f,"final approach",6);
            game.Look(yaw+2,-19);
            yield return ShotCampaign("186-guard");
            yield return Until(()=>game.frame.air.box>0 && game.frame.caches?.Any(c=>c.kind=="airdrop")==true,
                "one searchable crate after touchdown",6);
            if(testingDone)yield break;
            game.Look(yaw,3);
            yield return new WaitForSecondsRealtime(2.1f);
            yield return ShotCampaign("187-ground");
            CheckCampaign(game.frame.caches.Count(c=>c.kind=="airdrop")==1,"one shared crate");
            FinishCampaign();
        }

        IEnumerator AirLootProof()
        {
            yield return Until(()=>InGame && game?.frame?.air is {box:>0} && game.player!=null && !game.Loading &&
                game.stock?.box==game.frame.air.box && game.player.prompt?.verb=="search","airdrop available for inspection",20);
            if(testingDone)yield break;
            var delta=game.frame.air.Pos-game.player.Pos;
            game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,25);game.Move(0,0,false,false);
            yield return ShotCampaign("188-crate");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.hidden==0 &&
                game.stock.items.Length>=5 && game.stock.items[0].key=="parcel","sealed cargo and ordinary supplies",12);
            if(testingDone)yield break;
            yield return ShotCampaign("189-supplies");
            yield return PressAt(204,214,true);
            yield return Until(()=>game.stock.bag.Count(i=>i.key=="parcel")==1 && game.player.parcel &&
                game.frame.air is {freight:false},"single confirmed parcel transfer");
            if(testingDone)yield break;
            yield return ShotCampaign("190-parcel");
            FinishCampaign();
        }

        IEnumerator FactionProof()
        {
            yield return Shortcut(KeyCode.Tab);
            yield return PressAt(880,71);
            yield return Until(()=>game.depot==Campaign.Depot.Trade && game.state.factions?.papers>0,"personal factions");
            if(testingDone)yield break;
            yield return PressAt(168,360);
            yield return ShotCampaign("147-quartermaster");
            yield return PressAt(1148,661);
            yield return Until(()=>game.stock.personal.Any(i=>i.key=="coat11") && game.state.me.wallet==560000,"purchased jacket");
            yield return PressAt(877,187);
            yield return PressAt(567,646);
            yield return Until(()=>game.state.factions.contacts[1].active,"assignment taken");
            yield return ShotCampaign("148-assignment");
            yield return PressAt(158,250);
            yield return PressAt(628,189);
            yield return ShotCampaign("149-bid");
            long price=game.state.factions.contacts[0].bids.First().price;
            yield return PressAt(1148,661);
            yield return Until(()=>game.state.me.wallet==560000+price,"sale at quoted price");
            if(testingDone)yield break;
            yield return PressAt(158,440);
            yield return PressAt(988,185);
            yield return PressAt(695,639);
            yield return ShotCampaign("150-choices");
            CheckCampaign(game.state.factions.papers>0,"no silent choice");
            yield return PressAt(695,639);
            yield return Until(()=>game.state.factions.contacts[2].score==25 && game.state.factions.contacts[0].score==-15 && game.state.factions.papers==0,"explicit decision");
            yield return PressAt(132,545);
            yield return PressAt(615,517);
            yield return ShotCampaign("151-medical");
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.PortraitActive && game.privateShelf,"private stash after trade");
            FinishCampaign();
        }
    }
}

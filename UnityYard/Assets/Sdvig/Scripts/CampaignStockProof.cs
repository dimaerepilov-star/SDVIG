using System;
using UnityEngine;
using System.Collections;

namespace Sdvig.Yard
{

    public sealed partial class YardCoop
    {
        IEnumerator DragAt(Vector2 from,Vector2 to,int steps=1)
        {
            for(int i=0;i<=steps+1;i++)
            {
                var kind=i==0?EventType.MouseDown:i>steps?EventType.MouseUp:EventType.MouseDrag;
                proofPosition=Vector2.Lerp(from,to,Mathf.SmoothStep(0,1,(float)i/steps));
                proofClick=new Event{type=kind,button=0,clickCount=1};
                for(int wait=0;wait<12 && proofClick!=null;wait++)yield return null;
                if(proofClick!=null){proofClick=null;CheckCampaign(false,"drag");yield break;}
            }
        }
        IEnumerator InventoryProof()
        {
            yield return Contract("sorting");
            yield return Until(()=>game.player.cargo==24 && game.stock.load?.penalty>0 && game.stock.hidden==5 && game.player.prompt?.verb=="search","heavy test pickup, closed cache");
            if(testingDone)yield break;
            game.Look(-54,24);game.Move(0,0,false,false);
            yield return ShotCampaign("83-burden");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.PortraitActive && game.stock.searching && game.stock.items.Length>0 && game.stock.hidden>0,"partial search and portrait");
            if(testingDone)yield break;
            yield return ShotCampaign("84-search");
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>!game.PortraitActive && !game.stock.searching && game.stock.hidden>0,"closed pack pauses search");
            int left=game.stock.hidden;
            yield return new WaitForSecondsRealtime(.55f);
            CheckCampaign(game.stock.hidden==left,"no progress when closed");
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.PortraitActive && game.stock.searching,"resume from tab");
            var mix=walk.Mix;
            int current=mix.Transfers;
            yield return PressAt(208,212,true);
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.key=="lamp"),"ctrl-click found item before completion");
            yield return Until(()=>game.stock.hidden==0 && game.stock.items.Length==4,"finished searching");
            if(testingDone)yield break;
            CheckCampaign(mix.Transfers==current+1 && mix.LastTransfer==YardMix.MaterialSound.Glass,"one glass transfer despite search updates");
            var lamp=Array.Find(game.stock.bag,i=>i.key=="lamp");
            int revision=game.stock.rev;
            game.Exchange("move",lamp.id,col:lamp.col,row:lamp.row,flip:lamp.turned);
            yield return new WaitForSecondsRealtime(.18f);
            CheckCampaign(game.stock.rev==revision && mix.Transfers==current+1,"same cell has no transfer sound");
            var metal=Array.Find(game.stock.bag,i=>i.key=="metal");
            var point=game.CellCenter(metal.col,metal.row);
            yield return PressAt(point.x,point.y,true);
            yield return Until(()=>game.stock.load.penalty==0 && game.player.cargo==16 && game.stock.items.Length==5,"ctrl-click returns a stack and restores speed");
            CheckCampaign(mix.Transfers==current+2 && mix.LastTransfer==YardMix.MaterialSound.Tools,"confirmed metal stack sound");
            yield return DragAt(new Vector2(554,348),new Vector2(417,348));
            yield return PressAt(462,622);
            CheckCampaign(game.PortraitActive,"model still rendered after turn");
            yield return ShotCampaign("85-rotate");
            yield return DragAt(new Vector2(417,348),new Vector2(554,348));
            yield return PressAt(202,211,true);
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.key=="nails"),"quick transfer after slot view");
            yield return PressAt(202,211);
            yield return ShotCampaign("86-pack");
            yield return PressAt(199,711);
            yield return Until(()=>game.stock.box==0 && game.player.cargo==24 && game.stock.load.penalty>0,"bulk pickup, full weight");
            yield return ShotCampaign("87-overload");
            var wire=Array.Find(game.stock.bag,i=>i.key=="wire");
            current=mix.Transfers;
            point=game.CellCenter(wire.col,wire.row);
            yield return PressAt(point.x,point.y,true);
            yield return Until(()=>game.message?.Contains("открой ящик")==true && Array.Exists(game.stock.bag,i=>i.id==wire.id),"no accidental floor drop");
            CheckCampaign(mix.Transfers==current,"no sound on rejected transfer");
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.window==Campaign.Window.None && !game.PortraitActive,"released render target");
            game.Command("extract",game.map.id);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0 && game.stock.load.packed==450 && game.stock.bag.Length==1 && game.stock.bag[0].issued,"only next issue in pack");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.PortraitActive,"base portrait");
            yield return ShotCampaign("88-locker");
            yield return Shortcut(KeyCode.Tab);
            FinishCampaign();
        }

        IEnumerator StockProof()
        {
            yield return Until(()=>game.stock!=null && game.stock.zone==0,"base shelf");
            yield return PressAt(977,36);
            yield return Until(()=>game.window==Campaign.Window.Pack,"open shelf");
            yield return PressAt(661,638);
            yield return Until(()=>game.stock.width==4 && game.stock.load.limit==14000 && game.stock.height==4,"small bag");
            yield return PressAt(905,638);
            yield return Until(()=>game.stock.width==6 && game.stock.load.limit==23000 && game.stock.height==5,"large bag");
            yield return ShotCampaign("17-shelf");
            yield return PressAt(1294,69);
            yield return PressAt(1215,655);
            yield return Until(()=>game.player!=null && game.stock?.box>0 && game.player.prompt?.verb=="search","near first cache");
            if(testingDone)yield break;
            game.Look(-54,29);game.Move(0,0,false,false);
            yield return ShotCampaign("18-crate");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Length==5,"ordinary interact opens cache");
            yield return ShotCampaign("19-stock");
            for(int i=0;i<5 && !testingDone;i++)
            {
                int id=game.stock.items[0].id;
                yield return PressAt(249,211);
                yield return PressAt(1132,300);
                yield return Until(()=>Array.Exists(game.stock.bag,b=>b.id==id),"take "+i);
            }
            if(testingDone)yield break;
            yield return Until(()=>game.stock.box==0 && game.player.used==7,"empty cached container");
            var wire=Array.Find(game.stock.bag,i=>i.key=="wire");
            var from=game.CellCenter(wire.col,wire.row);
            yield return DragAt(from,game.CellCenter(4,2));
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.id==wire.id && i.col==4 && i.row==2),"dragged in grid");
            yield return DragAt(game.CellCenter(5,2),game.CellCenter(4,2));
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.id==wire.id && i.col==3 && i.row==2),"dragged by second cell");
            yield return Shortcut(KeyCode.R);
            yield return Until(()=>Array.Exists(game.stock.bag,i=>i.id==wire.id && i.turned),"rotated in grid");
            yield return ShotCampaign("20-packed");
            yield return PressAt(1277,300);
            yield return Until(()=>game.stock.box!=0 && game.stock.items.Length==1,"leave in world");
            yield return PressAt(1129,306);
            yield return Until(()=>game.stock.box==0 && game.stock.bag.Length==6,"retrieve dropped item");
            game.Open(Campaign.Window.None);
            game.Command("extract",game.map.id);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0 && game.stock.items.Length==4 && game.stock.personal.Length==1 && game.stock.personal[0].key=="ammo","split delivery");
            if(testingDone)yield break;
            yield return ShotCampaign("21-delivery");
            yield return PressAt(701,626);
            yield return PressAt(975,36);
            yield return PressAt(270,143);
            yield return ShotCampaign("22-warehouse");
            yield return PressAt(1302,301);
            yield return PressAt(1302,301);
            yield return Until(()=>game.stock.items.Length==3 && game.stock.personal.Length==1 && game.state.balance==2*Rubles.Unit,"recycled once");
            FinishCampaign();
        }
    }
}

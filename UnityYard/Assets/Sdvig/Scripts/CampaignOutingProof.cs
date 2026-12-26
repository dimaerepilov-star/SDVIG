using System;
using UnityEngine;
using System.Collections;
using System.Linq;

namespace Sdvig.Yard
{

    public sealed partial class YardCoop
    {
        IEnumerator Contract(string goal)
        {
            var m=Array.Find(game.state.missions,s=>s.goal==goal);
            game.Select(m.id);
            game.Command("deploy",m.id);
            yield return Until(()=>game.map?.id==m.id && game.player!=null && game.stock?.zone==m.id,"entered "+goal);
        }
        IEnumerator ShipCargo(int count)
        {
            yield return Until(()=>game.stock!=null,"storage channel");
            game.Exchange("width",0,quantity:6);
            yield return Until(()=>game.stock.width==6,"bag selection");
            yield return Contract("sorting");
            if(testingDone)yield break;
            game.Look(0,20);
            yield return Until(()=>game.player.prompt?.verb=="panel" && game.player.cargo==count,"automatic stack placement");
            game.Action(false);
            yield return Until(()=>game.Busy,"timed action");
            game.Command("cancel",game.map.id);
            yield return Until(()=>!game.Busy && !game.map.outing.unlocked,"cancellation");
            game.Action(false);
            if(!recording)
            {
                yield return Until(()=>game.player.action?.verb=="panel" && game.player.action.left<1.4f,"operating panel");
                yield return ShotCampaign("23-operate");
            }
            yield return Until(()=>game.map.outing.unlocked && game.player.prompt?.verb=="claim","alternate exit opened");
            yield return ShotCampaign("23-pickup");
            game.Action(false);
            yield return Until(()=>game.player.parcel && game.stock.bag.Any(i=>i.key=="parcel"),"2 x 2 parcel");
            game.Open(Campaign.Window.Pack);
            yield return ShotCampaign("24-parcel");
            game.Open(Campaign.Window.None);
            yield return FollowTrail(new Trail{points=new[]{new Vector2(game.map.startX,game.map.startZ-3)}});
            CheckCampaign(game.player.exit==0,"left original gate");
            float end=Time.unscaledTime+6;
            while(game.player.exit!=2 && !testingDone && Time.unscaledTime<end){game.Move(1,0,false,false);yield return new WaitForSecondsRealtime(.06f);}
            game.Move(0,0,false,false);
            CheckCampaign(game.player.exit==2,"alternate gate");
            if(testingDone)yield break;
            game.Command("extract",game.map.id);
            yield return Until(()=>game.Busy,"exit wait");
            yield return ShotCampaign("25-gate");
            yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.lastTrip.parcel>0 && game.state.me.lastTrip.cargo==count,"settlement");
            if(testingDone)yield break;
            yield return ShotCampaign("26-manifest");
            game.Open(Campaign.Window.None);
        }
        IEnumerator OutingProof()
        {
            yield return ShipCargo(11);
            if(testingDone)yield break;
            yield return Contract("drone");
            if(testingDone)yield break;
            game.Look(0,0);game.Move(0,0,false,false);
            yield return ShotCampaign("27-crew");
            var first=game.frame.targets[0];
            float limit=Time.unscaledTime+6;
            while(game.frame.targets[0].hp>0 && Time.unscaledTime<limit)
            {
                game.Move(0,0,false,true);
                yield return new WaitForSecondsRealtime(.08f);
            }
            game.Move(0,0,false,false);
            CheckCampaign(game.frame.targets[0].hp==0 && game.frame.count==1,"visible actor and shared progress");
            if(testingDone)yield break;
            yield return FollowTrail(new Trail{points=new[]{new Vector2(first.x,first.z+1.4f)}});
            game.Look(0,28);game.Move(0,0,false,false);
            yield return Until(()=>game.stock.title=="Снаряжение соперника","reachable provisions");
            if(testingDone)yield break;
            yield return ShotCampaign("28-salvage");
            game.Action(false);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.hidden==0,"open trophy inspector");
            yield return ShotCampaign("29-trophy");
            var body=game.stock.items[0];
            var expected=game.map.uniforms.Single(t=>t.id==0).gear;
            CheckCampaign(body.parts.Select(p=>p.kind).SequenceEqual(expected.Select(p=>p.kind)),"actual outfit");
            game.Exchange("detach",body.id,slot:3);
            yield return Until(()=>game.stock.items[0].parts.All(p=>p.id!=3),"field slot peeled off");
            var module=game.stock.bag.Single(a=>a.key==expected.Single(p=>p.id==3).kind);
            game.Exchange("take",body.id);
            yield return Until(()=>game.stock.bag.Any(i=>i.id==body.id),"trophy taken");
            var vest=game.stock.items.Single(i=>i.key=="vest");
            game.Exchange("take",vest.id);
            yield return Until(()=>game.stock.bag.Any(i=>i.id==vest.id),"gear stowed");
            yield return ShotCampaign("30-full");
            game.Open(Campaign.Window.None);
            yield return FollowTrail(new Trail{points=new[]{new Vector2(game.map.startX,game.map.startZ)}});
            game.Command("extract",game.map.id);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.personal?.Length==3,"three finds available");
            if(testingDone)yield break;
            game.Open(Campaign.Window.Pack);
            int index=Array.FindIndex(game.stock.personal,t=>t.id==body.id);
            yield return PressAt(252,211+62*index);
            yield return PressAt(1160,359);
            yield return ShotCampaign("31-parts");
            yield return PressAt(1308,406);
            yield return Until(()=>game.stock.personal.Length==2 && !game.stock.personal.Any(x=>x.id==module.id),"installed from storage");
            yield return PressAt(1056,361);
            yield return ShotCampaign("32-restored");
            yield return PressAt(1063,293);
            yield return Until(()=>game.stock.wearing==body.id && game.state.me.gear.Select(p=>p.kind).SequenceEqual(expected.Select(p=>p.kind)),"wear trophy");
            yield return PressAt(1063,293);
            yield return Until(()=>game.stock.vest==vest.id && game.stock.personal.Length==0,"distinct equipment slot");
            yield return ShotCampaign("33-loadout");
            int worn=game.stock.load.worn;
            yield return PressAt(473,628,true);
            yield return Until(()=>game.stock.vest==0 && game.stock.personal.Length==1 &&
                game.stock.load.worn+game.stock.personal[0].grams==worn,"ctrl-click returns worn vest and weight");
            yield return PressAt(204,207,true);
            yield return Until(()=>game.stock.vest==vest.id && game.stock.load.worn==worn && game.stock.personal.Length==0,"ctrl-click equips from stash");
            FinishCampaign();
        }

        IEnumerator ViewsProof()
        {
            foreach(var key in new[]{"iris","mini","horizon",""})
            {
                var ready=game.state.rack.FirstOrDefault(t=>t.id==3)?.kind??"";
                if(ready!=key)
                {
                    int rev=game.state.rackRevision;
                    game.Command("fit",3,key,rev,modern:true);
                    yield return Until(()=>game.state.rackRevision>rev,"view selection "+key);
                }
                game.Command("range",rev:game.state.rackRevision,modern:true,take:true);
                yield return Until(()=>game.player!=null && game.map?.id==-1,"testing view "+key);
                if(testingDone)yield break;
                game.proofAim=true;
                yield return new WaitForSecondsRealtime(.4f);
                yield return ShotCampaign("view-"+(key!=""?key:"bare"));
                CheckCampaign(Mathf.Abs(walk.view.fieldOfView-game.state.me.stats.fieldOfView)<.1f,"live lens");
                if(game.previewMotion!=null)
                {
                    var start=game.CameraAngle;
                    var dot=game.previewMotion.Sight;
                    int previous=game.player.shots;
                    game.Move(0,0,false,true);
                    yield return null;
                    game.Move(0,0,false,false);
                    yield return Until(()=>game.player.shots==previous+1,"view pulse");
                    if(testingDone)yield break;
                    yield return new WaitForSecondsRealtime(.35f);
                    var raised=game.previewMotion.Sight;
                    var final=game.CameraAngle;
                    yield return ShotCampaign("held-"+(key!=""?key:"bare"));
                    CheckCampaign(raised.y>dot.y && final.y<start.y && Vector2.Distance(raised,game.previewMotion.Projected)<.0003f &&
                        Vector2.Distance(raised,game.previewMotion.Sight)<.0001f && game.CameraAngle==final,"view remains raised after release");
                    if(testingDone)yield break;
                }
                var heldAngle=game.CameraAngle;
                var heldMark=game.previewMotion?.Sight??Vector2.zero;
                game.proofAim=false;
                yield return new WaitForSecondsRealtime(.4f);
                CheckCampaign(Mathf.Abs(walk.view.fieldOfView-bindings.Current.camera.VerticalFov)<.1f,"full view");
                if(game.previewMotion!=null)
                {
                    game.proofAim=true;
                    yield return new WaitForSecondsRealtime(.4f);
                    CheckCampaign(heldAngle==game.CameraAngle && Vector2.Distance(heldMark,game.previewMotion.Sight)<.0001f,
                        "view retained after zoom cycle");
                    if(testingDone)yield break;
                    game.proofAim=false;
                }
                game.Command("return");
                yield return Until(()=>!game.InField,"reset");
            }
            FinishCampaign();
        }
    }
}

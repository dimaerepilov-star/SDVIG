using System;
using UnityEngine;
using System.Collections;
using System.Linq;

namespace Sdvig.Yard
{

    public sealed partial class YardCoop
    {
        IEnumerator HomeWalk(float x,float z)
        {
            campaignGoal=new Vector2(x,z);
            yield return Until(()=>!campaignGoal.HasValue,"yard walk "+x+"/"+z,14);
        }
        IEnumerator ServiceProof()
        {
            yield return HomeWalk(1.25f,14.74f);
            yield return HomeWalk(-3.47f,17.35f);
            if(testingDone)yield break;
            CheckCampaign(AtCase,"at yard case");
            int lamps=round.supply.lamps,bolts=round.supply.bolts;
            examine=false;yield return Shortcut(KeyCode.E);
            yield return Until(()=>CanUnload && walk.supply.Progress>=.99f && walk.supply.Inspecting,"automatic service tray");
            yield return ShotCampaign("34-supplies");
            yield return Shortcut(KeyCode.T);
            yield return Until(()=>round.supply.emptied && walk.supply.Lamps==0 && !walk.supply.wire.activeSelf,"case empty");
            yield return ShotCampaign("35-empty");
            examine=false;
            yield return HomeWalk(1.25f,14.74f);
            yield return Until(()=>!walk.supply.Inspecting && walk.supply.Open,"walk away releases camera and leaves shared lid open");
            yield return HomeWalk(0,0);
            CommandToServer("base");
            yield return Until(()=>InGame && game.stock?.zone==0,"arrived with cargo");
            if(testingDone)yield break;
            var items=game.stock.items;
            CheckCampaign(items.Count(i=>i.key=="lamp")==lamps && items.Single(i=>i.key=="bolts").qty==bolts &&
                items.Count(i=>i.key=="wire")==1,"exact tray contents on shelf");
            game.Open(Campaign.Window.Pack);
            yield return ShotCampaign("36-depot");
            FinishCampaign();
        }
        IEnumerator FieldMovement(bool guest)
        {
            CampaignData.Actor Partner()=>game.frame.players.FirstOrDefault(p=>p.id!=game.player.id);
            yield return Until(()=>Partner()!=null,"field partner",35);
            if(testingDone)yield break;
            if(guest)
            {
                yield return WalkLevel(game.map.startX+2.25f,game.map.startZ-3.1f);
                game.Look(-54,0);game.Move(0,0,false,false);
                yield return Shortcut(KeyCode.C);
                yield return Until(()=>Partner()?.stance==1,"field crouch seen");
                yield return Shortcut(KeyCode.Z);
                yield return Until(()=>Partner()?.stance==0,"field prone seen");
                yield return Shortcut(KeyCode.Z);
                yield return Until(()=>game.player.stance==0,"field standing again");
            }
            else
            {
                yield return Until(()=>Partner()?.stance==1,"field guest lowered stance",20);
                if(testingDone)yield break;
                var p=Partner();
                yield return new WaitForSecondsRealtime(.41f);
                yield return Observe("38-crouched",p.x,p.z,13);
                yield return Shortcut(KeyCode.C);
                yield return Until(()=>Partner()?.stance==2,"field guest prone");
                yield return new WaitForSecondsRealtime(.97f);
                yield return Observe("38-prone",p.x,p.z,12);
                yield return Shortcut(KeyCode.C);
                yield return Until(()=>Partner()?.stance==0 && game.player.stance==0,"both standing");
            }
        }
        IEnumerator SharedProof()
        {
            bool guest=scenario=="twin";
            if(guest)
            {
                yield return Until(()=>game.active.Any(a=>a.zone==game.Choice),"partner on map");
                yield return ShotCampaign("37-partner-map");
            }
            yield return Contract("sorting");
            if(testingDone)yield break;
            yield return FieldMovement(guest);
            if(testingDone)yield break;
            if(guest)
            {
                yield return Until(()=>game.frame.players.Length==2,"joined live sector");
                yield return ShotCampaign("38-team");
                yield return FollowTrail(new Trail{points=new[]{new Vector2(game.map.startX-.47f,game.map.startZ-.3f)}});
            }
            yield return Until(()=>game.frame.players.Length==2 && game.stock.box!=0,"shared cache",45);
            if(testingDone)yield break;
            game.Open(Campaign.Window.Pack);
            yield return Until(()=>game.stock.hidden==0,"shared search complete");
            if(testingDone)yield break;
            bool Offered(string key)=>game.stock.items.Any(i=>i.key==key);
            if(guest)
            {
                game.Exchange("take",game.stock.items.First(i=>i.key=="nails").id);
                yield return Until(()=>!Offered("lamp") && !Offered("nails"),"saw partner take lamp");
                yield return Until(()=>Offered("lamp"),"lamp returned");
                game.Exchange("take",game.stock.items.First(i=>i.key=="lamp").id);
                yield return Until(()=>game.stock.bag.Count(i=>i.key=="lamp" || i.key=="nails")==2,"received both stacks");
                if(System.Array.IndexOf(Environment.GetCommandLineArgs(),"-testDelay")>=0)
                {
                    int who=game.state.me.id,area=game.map.id;
                    int[] cargo=game.stock.bag.Select(i=>i.id).OrderBy(i=>i).ToArray();
                    var previous=socket;
                    Debug.Log("[Campaign] connection break point");
                    yield return Until(()=>socket!=previous,"connection interrupted");
                    yield return Until(()=>Ready && game?.player!=null && game.map?.id==area && game.stock?.zone==area,"rejoined sector",20);
                    if(testingDone)yield break;
                    CheckCampaign(game.state.me.id==who && cargo.SequenceEqual(game.stock.bag.Select(i=>i.id).OrderBy(i=>i)),"same guest and cargo after outage");
                    game.Open(Campaign.Window.Pack);
                }
                yield return ShotCampaign("39-transferred");
            }
            else
            {
                yield return Until(()=>!Offered("nails"),"partner pickup");
                if(testingDone)yield break;
                int lamp=game.stock.items.First(i=>i.key=="lamp").id;
                game.Exchange("take",lamp);
                yield return Until(()=>game.stock.bag.Any(i=>i.id==lamp),"first owner");
                yield return ShotCampaign("39-shared");
                yield return new WaitForSecondsRealtime(.8f);
                game.Exchange("leave",lamp);
                yield return Until(()=>Offered("lamp") || !game.stock.bag.Any(i=>i.id==lamp),"returned");
                yield return Until(()=>!Offered("lamp") && !game.stock.bag.Any(i=>i.id==lamp),"second owner");
                game.Open(Campaign.Window.None);
                yield return Until(()=>game.frame.players.Length==1 && game.InField &&
                    game.state.team.Any(m=>m.id!=game.state.me.id && m.zone==0),"independent partner departure",26);
                yield return ShotCampaign("40-alone");
            }
            game.Open(Campaign.Window.None);
            game.Command("extract",game.map.id);
            yield return Until(()=>game.window==Campaign.Window.Report && game.stock?.zone==0,"team delivery");
            if(testingDone)yield break;
            if(game.state.manual)
            {
                CheckCampaign(game.stock.width==4 && game.stock.height==4,"issued 16 slots");
                if(guest)
                {
                    CheckCampaign(game.stock.bag.Count(i=>i.key=="lamp" || i.key=="nails")==2 &&
                        !game.stock.items.Any(i=>i.key=="lamp" || i.key=="nails"),"keep findings until manual deposit");
                    if(testingDone)yield break;
                    game.Open(Campaign.Window.Pack);
                    yield return ShotCampaign("41-before-unload");
                    yield return PressAt(844,713);
                }
                yield return Until(()=>game.stock.items.Any(i=>i.key=="lamp") && game.stock.items.Any(i=>i.key=="nails"),
                    "manual deposit visible to both",18);
                if(testingDone)yield break;
            }
            CheckCampaign(game.stock.items.Count(i=>i.key=="lamp")==1 && game.stock.items.Count(i=>i.key=="nails")==1,"exactly one copy on shelf");
            game.Open(Campaign.Window.Pack);
            yield return ShotCampaign("41-shared-shelf");
            if(guest)yield return new WaitForSecondsRealtime(.8f);
            FinishCampaign();
        }
    }
}

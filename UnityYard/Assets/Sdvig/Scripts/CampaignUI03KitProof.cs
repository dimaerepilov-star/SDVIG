using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal int KitGoals03=>HudObjectives(frame).Count();
        internal int KitPage03=>hudPinPage;
        internal string[] KitPinned03=>hudPins.ToArray();
        internal bool KitHasSearch03=>hudPins.Any(id=>id.StartsWith("faction/",StringComparison.Ordinal));
        internal string KitRows03=>string.Join(",",hudItems.Where(t=>t.until>Time.unscaledTime).Select(t=>t.key+"="+t.count));
        internal bool KitItemsShown03=>HudLayout.Visible("items") && PickupUntil03>Time.unscaledTime;
    }

    public sealed partial class YardCoop
    {
        IEnumerator UI03KitProof()
        {
            var args=Environment.GetCommandLineArgs();
            CheckCampaign(!Application.isBatchMode && walk.AutomatedInput && args.Contains("-testPort") &&
                !args.Contains("-yardServer") && !args.Contains("-proofRT") &&
                address.StartsWith("127.0.0.1:",StringComparison.Ordinal) && !string.IsNullOrEmpty(expectedWorld),
                "UI03 Kit isolated local server, real backbuffer");
            if(testingDone)yield break;
            yield return Until(()=>InGame && game.player!=null && !game.Loading && game.stock?.zone==game.map.id &&
                game.player.prompt?.verb=="search" && game.stock.hidden==6,"UI03 Kit undisturbed container",30);
            if(testingDone)yield break;
            CheckCampaign(game.KitGoals03==4 && game.state.factionJobs.Single().done==0,"UI03 Kit three district jobs and one faction search");
            if(testingDone)yield break;
            yield return UI01Key("K");
            yield return Until(()=>game.window==Campaign.Window.Map && game.fieldOrders,"UI03 Kit real journal");
            if(testingDone)yield break;
            for(int i=0;i<4;i++)
            {
                if(i>0)yield return PressAt(546,716);
                CheckCampaign(game.KitPage03==i,"UI03 Kit journal page "+i);
                if(testingDone)yield break;
                if(i!=2)yield return PressAt(1080,715);
            }
            var pinned=game.KitPinned03;
            CheckCampaign(pinned.Length==3 && game.KitHasSearch03,"UI03 Kit pinned 2 district and 1 faction");
            if(testingDone)yield break;
            yield return PressAt(150,716);
            yield return PressAt(1080,715);
            CheckCampaign(game.KitPage03==2 && game.KitPinned03.SequenceEqual(pinned),"UI03 Kit fourth pin refused without replacement");
            if(testingDone)yield break;
            yield return EventShot03("kit-01-fourth");
            yield return UI01Key("K");
            yield return Until(()=>game.Captures,"UI03 Kit field");
            if(testingDone)yield break;
            yield return UI01Key("N");
            yield return EventShot03("kit-02-three");
            float oldDeadline=game.hudTasksUntil;
            yield return UI01Key("F");
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.hidden==0 &&
                game.stock.items.Length==6 && game.state.factionJobs.Single().done==1 &&
                game.hudTasksUntil>oldDeadline,"UI03 Kit real search progressed 0 to 1 and renewed HUD",14);
            if(testingDone)yield break;
            int weapon=game.stock.items.Single(i=>i.key=="ks-m").id;
            game.Exchange("wear",weapon,slot:2);
            yield return Until(()=>game.stock.standby?.id==weapon && game.stock.items.Length==5,"UI03 Kit equipped second weapon");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return EventShot03("kit-03-progress");
            yield return CareBoundary03("kit-04-progress",()=>game.hudTasksUntil);
            if(testingDone)yield break;
            yield return UI01Key("N");
            yield return UI01Key("K");
            CheckCampaign(game.window==Campaign.Window.Map && game.fieldOrders && game.hudTasksUntil>Time.unscaledTime,
                "UI03 Kit journal from active notification");
            if(testingDone)yield break;
            yield return EventShot03("kit-05-journal");
            yield return UI01Key("K");
            int step=0;
            foreach(int hand in new[]{2,1,2})
            {
                float ammo=game.hudAmmoUntil,slots=game.hudSlotsUntil;
                yield return UI01Key("Alpha"+hand);
                yield return Until(()=>game.stock.activeSlot==hand && game.state.me.gear[0].kind==(hand==2?"ks-m":"shift") &&
                    (hand==2?game.player.ammo==6:game.stock.standby?.loaded==6) &&
                    game.hudSlotsUntil>slots && game.hudAmmoUntil>ammo,"UI03 Kit confirmed hand "+hand+" and renewed timers",4);
                if(testingDone)yield break;
                Debug.Log($"[UI03-kit] hand={hand} time={Time.unscaledTime:R} slotEnd={game.hudSlotsUntil:R} ammoEnd={game.hudAmmoUntil:R} item={weapon}");
                yield return EventShot03("kit-06-hand-"+(++step));
            }
            yield return CareBoundary03("kit-07-hands",()=>game.hudSlotsUntil);
            if(testingDone)yield break;
            yield return CareBoundary03("kit-08-ammo",()=>game.hudAmmoUntil);
            if(testingDone)yield break;
            yield return UI01Key("F");
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Length==5,"UI03 Kit searched pack reopened");
            if(testingDone)yield break;
            foreach(string key in new[]{"nails","tape","cloth","fuse","fuse"})
            {
                var item=game.stock.items.First(i=>i.key==key);
                int revision=game.stock.rev;
                int Total()=>game.stock.bag.Where(i=>i.key==key).Sum(i=>i.qty);
                int before=Total();
                game.Exchange("take",item.id);
                yield return Until(()=>game.stock.rev!=revision && Total()==before+item.qty &&
                    game.stock.items.All(i=>i.id!=item.id),"UI03 Kit owner gained "+key+" #"+item.id,3);
                if(testingDone)yield break;
                Debug.Log($"[UI03-kit] time={Time.unscaledTime:R} rev={game.stock.rev} key={key} item={item.id} count={Total()} rows={game.KitRows03}");
            }
            yield return Shortcut(KeyCode.Escape);
            yield return UI01Key("L");
            CheckCampaign(game.KitRows03=="fuse=2,cloth=1,tape=1" && game.KitItemsShown03 && game.hudAmmoUntil>Time.unscaledTime,
                "UI03 Kit fourth displaced first and two fuse pickups grouped above ammunition");
            if(testingDone)yield break;
            yield return EventShot03("kit-09-grouped");
            var profile=bindings.Current;
            var saved=profile.hud;
            try
            {
                profile.hud=new HudLayout.Data();
                profile.hud.layouts[0].elements[5].hidden=true;
                HudLayout.Use(profile);
                yield return EventShot03("kit-10-muted");
                CheckCampaign(!game.KitItemsShown03 && game.PickupUntil03>Time.unscaledTime,"UI03 Kit hide still-current notifications");
            }
            finally {profile.hud=saved;HudLayout.Use(profile);}
            if(testingDone)yield break;
            yield return CareBoundary03("kit-11-item",()=>game.PickupUntil03);
            if(testingDone)yield break;
            yield return Until(()=>game.player.prompt?.verb=="search" && game.stock.items.Length==1 &&
                game.stock.items[0].key=="lamp" && game.interactionPrompt?.Contains("Лампочка")==true,"UI03 Kit identified loose item",5);
            if(testingDone)yield break;
            int lamp=game.stock.items[0].id;
            yield return EventShot03("kit-12-loose");
            yield return UI01Key("F");
            yield return Until(()=>game.stock.bag.Any(i=>i.id==lamp) && game.stock.items.All(i=>i.id!=lamp),
                "UI03 Kit loose lamp transferred once");
            if(testingDone)yield break;
            yield return EventShot03("kit-13-taken");
            FinishCampaign();
        }
    }
}

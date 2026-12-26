using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal int eventsProbe03;
        internal bool eventsPainted03;
        internal float RangeHit03=>hudHitUntil;

        // Component-only fixtures. Restore every input during this Repaint, before the next
        // network tick. These inputs never participate in a command, inventory or save.
        void DrawEventsProbe03()
        {
            var original=player;
            var oldFrame=frame;
            var oldStock=stock;
            var jobs=state.factionJobs;
            var pins=hudPins.ToArray();
            var counts=hudCounts.ToArray();
            var items=hudItems.ToArray();
            var old=(hudWheelChoice,hudWheelTarget,hudWheelUntil,hudTasksUntil,interactionPrompt);
            try
            {
                hudPins.Clear();hudCounts.Clear();hudItems.Clear();
                float now=Time.unscaledTime;
                player=JsonUtility.FromJson<Actor>(JsonUtility.ToJson(original));
                frame=new Frame{players=oldFrame.players,openGates=oldFrame.openGates,
                    caches=new[]{new Point{id=823,kind="loose",name="aid"}}};
                player.prompt=new Work{id=823,verb="search",label="Аптечка"};
                player.nearGate=12;player.nearLine=0;
                stock=new Stock{zone=zone,box=823,hidden=1,items=new[]{new Find{key="aid",qty=1}},bag=Array.Empty<Find>()};
                string unknown=HudPrimary(player.prompt);
                stock.hidden=0;
                string known=HudPrimary(player.prompt);
                stock.hidden=eventsProbe03==1?1:0;
                hudWheelUntil=0;
                HudWheel(1,now);
                bool selected=hudWheelChoice==1 && hudWheelUntil==now+2;
                HudWheel(0,now+2);
                bool expired=hudWheelChoice==0;
                if(eventsProbe03==2)HudWheel(-1,now);

                state.factionJobs=Enumerable.Range(1,4).Select(n=>new Objective{
                    label="Проверка "+n,active=true,target=5,done=0,issuer="HUD"}).ToArray();
                var tasks=HudObjectives(frame).Where(t=>t.id.StartsWith("faction/",StringComparison.Ordinal)).ToArray();
                foreach(var t in tasks)HudTogglePin(t.id,t.done);
                hudTasksUntil=0;
                state.factionJobs[0].done=2;
                HudProgress(tasks[0].id,2,now);
                HudProgress(tasks[0].id,2,now+1);
                bool progress=hudPins.Count==3 && !hudPins.Contains(tasks[3].id) && hudTasksUntil==now+5;

                var keys=goods.Keys.Where(k=>!string.IsNullOrEmpty(goods[k].name)).OrderBy(k=>k,StringComparer.Ordinal).Take(4).ToArray();
                var previous=stock;
                foreach(int i in new[]{0,1,2,3,3})
                {
                    var next=new Stock{zone=zone,rev=previous.rev+1,items=Array.Empty<Find>(),
                        bag=previous.bag.Append(new Find{key=keys[i],qty=1}).ToArray()};
                    HudStock(previous,next);
                    previous=next;
                }
                bool grouped=hudItems.Count==3 && hudItems[0].key==keys[3] && hudItems[0].count==2 &&
                    hudItems.All(row=>row.key!=keys[0] && row.until==now+3);
                DrawFieldHud03();
                eventsPainted03=unknown=="Осмотреть находку" && known=="Взять   "+goods["aid"].name &&
                    selected && expired && progress && grouped && HudLayout.Visible("items")== (eventsProbe03!=3) &&
                    interactionPrompt!=null && interactionPrompt.Contains(eventsProbe03==1?unknown:eventsProbe03==2?"Ворота":known);
            }
            finally
            {
                player=original;frame=oldFrame;stock=oldStock;state.factionJobs=jobs;
                hudPins.Clear();hudPins.AddRange(pins);hudItems.Clear();hudItems.AddRange(items);
                hudCounts.Clear();foreach(var pair in counts)hudCounts[pair.Key]=pair.Value;
                (hudWheelChoice,hudWheelTarget,hudWheelUntil,hudTasksUntil,interactionPrompt)=old;
            }
        }
    }

    public sealed partial class YardCoop
    {
        IEnumerator EventShot03(string label)
        {
            yield return new WaitForEndOfFrame();
            if(testingDone)yield break;
            CareSave03(ScreenCapture.CaptureScreenshotAsTexture(),label,
                FormattableString.Invariant($"[UI03-events] {label} frame={Time.frameCount} client={Time.unscaledTime:R} server={game.frame.time:R} shots={game.player.shots} hits={game.player.hits} reload={game.player.reload:R} ammoUntil={game.hudAmmoUntil:R} hitUntil={game.RangeHit03:R}"));
        }

        IEnumerator UI03EventsProof()
        {
            if(!Environment.GetCommandLineArgs().Contains("--ui03-events"))yield break;
            bool range=!game.InField;
            if(range)
            {
                game.Command("range");
                yield return Until(()=>game.map?.id==-1 && game.player!=null && !game.Loading,"UI03 live personal range",25);
                if(testingDone)yield break;
                var target=game.frame.targets.First(t=>t.id==2);
                game.Look(Mathf.Atan2(target.x-game.player.x,game.player.z-target.z)*Mathf.Rad2Deg,0);
            }
            else game.Look(0,-65);
            game.Move(0,0,false,false);
            yield return HoldFrames(5);
            string label=range?"range":"raid";
            for(int i=1;i<=2;i++)
            {
                int shots=game.player.shots;
                float previous=game.hudAmmoUntil;
                float end=Time.unscaledTime+3;
                while(game.player.shots==shots && Time.unscaledTime<end && !testingDone)
                {
                    game.Move(0,0,false,true);
                    yield return new WaitForSecondsRealtime(.06f);
                }
                game.Move(0,0,false,false);
                CheckCampaign(game.player.shots>shots && game.hudAmmoUntil>previous && game.hudAmmoUntil-Time.unscaledTime>3.5f,
                    "UI03 live "+label+" shot "+i+" renewed ammunition deadline");
                if(testingDone)yield break;
                if(range && i==1)
                {
                    yield return Until(()=>game.RangeHit03>Time.unscaledTime,"UI03 live plate confirmation",2);
                    if(testingDone)yield break;
                }
                if(!range)CheckCampaign(game.RangeHit03==0,"UI03 raid suppresses range confirmation");
                yield return EventShot03("events-"+label+"-shot-"+i);
                previous=game.hudAmmoUntil;
                if(game.player.reload<=0 && (range || game.player.reserve>0))
                {
                    yield return UI01Key("R");
                    yield return Until(()=>game.player.reload>0 && game.hudAmmoUntil>previous,"UI03 live "+label+" reload "+i,3);
                    if(testingDone)yield break;
                    yield return EventShot03("events-"+label+"-reload-"+i);
                }
                else Debug.Log("[UI03] NOT_RUN separate reload "+label+" "+i+" reserve="+game.player.reserve);
                yield return Until(()=>game.player.reload<=0,"UI03 reload ended",8);
                if(testingDone)yield break;
                yield return new WaitForSecondsRealtime(.4f);
            }
            if(range)
            {
                game.Command("return");
                yield return Until(()=>!game.InField && game.window==Campaign.Window.None,"UI03 range returned to hub",20);
                yield break;
            }
            game.Look(0,0);game.Move(0,0,false,false);
            var profile=bindings.Current;
            var saved=profile.hud;
            try
            {
                profile.hud=new HudLayout.Data();
                for(int phase=1;phase<=3;phase++)
                {
                    profile.hud.layouts[0].elements[5].hidden=phase==3;
                    HudLayout.Use(profile);
                    game.eventsPainted03=false;
                    game.eventsProbe03=phase;
                    yield return null;
                    yield return EventShot03("events-component-"+phase);
                    CheckCampaign(game.eventsPainted03,"UI03 COMPONENT controlled DTOs loose item, wheel choice and expiry, three pins and fourth refused, progress update, grouped pickups, visibility phase "+phase);
                    if(testingDone)yield break;
                }
            }
            finally {game.eventsProbe03=0;profile.hud=saved;HudLayout.Use(profile);}
            yield return UI01Key("K");
            yield return Until(()=>game.window==Campaign.Window.Map && game.fieldOrders,"UI03 live journal shortcut");
            if(testingDone)yield break;
            yield return EventShot03("events-journal");
            yield return UI01Key("K");
            yield return Until(()=>game.Captures,"UI03 exit journal");
        }
    }
}

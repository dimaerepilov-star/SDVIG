using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal bool DiagramProbe08=>diagram08;
        const string NoticeProof08="Длинное уведомление для проверки доступности управления базой. Проверьте стоимость расширения личного схрона и общего склада перед подтверждением покупки. Изменения общего склада будут видны всем участникам.";
        internal void ShowNoticeProof08()=>Say(NoticeProof08,false,false);
        internal bool NoticeActive08=>HasNotice && message==NoticeProof08;
        internal bool ExpansionVisible08=>WorkshopRoom08 && windowOffset.x==0 &&
            (745-windowOffset.y)*lastWindowScale<=WorkspaceRect.height && 1115*lastWindowScale<=WorkspaceRect.width;
        internal bool WorkshopRoom08=>page==Page.Base && window==Window.None && tab07=="facilities" &&
            depot==Depot.Overview && room==Lounge;
        internal bool RoomReleased08=>!RoomReady && roomPicture==null && interior==null && roomVersion==-1;
        internal string RoomTrace08=>$"room={room} version={roomVersion} ready={RoomReady} frame={Time.frameCount} renderStart={renderStart}";
    }

    public sealed partial class YardCoop
    {
        WorldSlot card08;
        int cardFrames08;
        internal void DrawSlotProbe08()
        {
            if(card08==null)return;
            label??=new GUIStyle(GUI.skin.label){font=walk.lettering,richText=false,
                padding=new RectOffset(),clipping=TextClipping.Clip,wordWrap=false};
            SlotCard(card08,455,210,true);
            cardFrames08++;
        }

        IEnumerator SavedCards08()
        {
            WorldSlot Read(string file,string title)
            {
                string path=Path07(file+".json");
                var item=new WorldSlot{title=title,profile=slot,saved=File.GetLastWriteTimeUtc(path)};
                ReadSnapshot(item,path);
                CheckCampaign(item.snapshot!=null && item.WorldId!=null && item.problem==null,"read saved "+file);
                return item;
            }
            var before=Read("before08","До переключения");
            var after=Read("after08","После переключения");
            var other=Read("other08","Другой мир");
            if(testingDone)yield break;
            var grid=game.state.full08;
            var power=after.snapshot.locker?.early?.power;
            CheckCampaign(before.WorldId==after.WorldId && after.WorldId!=other.WorldId &&
                before.snapshot.baseLevel==0 && after.snapshot.baseLevel==0 && other.snapshot.baseLevel==1 &&
                after.snapshot.ClockMinutes>=before.snapshot.ClockMinutes,"separate worlds and ordered snapshots");
            CheckCampaign(power?.connected!=null && power.tripped!=null &&
                power.connected.SequenceEqual(grid.rooms.Where(r=>r.on).OrderBy(r=>r.order).Select(r=>r.key)) &&
                power.tripped.OrderBy(k=>k).SequenceEqual(grid.rooms.Where(r=>r.reason=="Перегрузка").Select(r=>r.key).OrderBy(k=>k)) &&
                after.snapshot.baseLevel==grid.level && after.snapshot.NetworkLabel!=before.snapshot.NetworkLabel,
                "saved network matches resumed server and changed since first snapshot");
            if(testingDone)yield break;
            var original=selection;
            try
            {
                int index=0;
                string expected=after.snapshot.NetworkLabel;
                foreach(var item in new[]{before,after,other,after})
                {
                    selection=item;
                    var s=selection.snapshot;
                    Debug.Log($"[UI08] scripted SlotCard index={index} world={selection.WorldId} day={s.Clock.Day+1} clock={s.Clock.TimeLabel} minutes={s.ClockMinutes} level={s.baseLevel} network={s.NetworkLabel}");
                    cardFrames08=0;
                    card08=selection;
                    yield return ShotCampaign("ui08resume-00-card-"+index++);
                    CheckCampaign(cardFrames08>0 && selection==item && after.snapshot.NetworkLabel==expected,
                        "rendered selected card and retained saved network");
                    if(testingDone)yield break;
                }
            }
            finally {card08=null;selection=original;}
        }

        string Grid08()
        {
            var g=game.state.full08;
            return $"{g.level}/{g.capacity}/{g.load}/"+string.Join(",",g.rooms.OrderBy(r=>r.key,StringComparer.Ordinal)
                .Select(r=>$"{r.key}:{r.kw}:{r.on}:{r.order}:{r.reason}"));
        }

        IEnumerator CompareGrid08(string label)
        {
            var g=game.state.full08;
            Debug.Log($"[UI08] {label} slot={slot} tick={game.atlas?.tick} wallet={game.state.me.wallet} cash={game.state.balance} full={JsonUtility.ToJson(g)}");
            CheckCampaign(g.level>=0 && g.level<=5 && g.capacity==new[]{2,5,7,10,13,16}[g.level] &&
                g.load==g.rooms.Where(r=>r.on).Sum(r=>r.kw) && g.load<=g.capacity,"generator and active load "+label);
            if(testingDone)yield break;
            string grid=Grid08();
            File.WriteAllText(Path07(label+"-grid"+slot),grid);
            yield return Pair07(label+"-written");
            if(testingDone)yield break;
            CheckCampaign(grid==File.ReadAllText(Path07(label+"-grid"+(3-slot))),"both players see same room state and order "+label);
        }

        IEnumerator SwitchLevel08(string label,string key,bool on,int actor,bool trip=false)
        {
            var g=game.state.full08;
            int row=Array.FindIndex(g.rooms,r=>r.key==key);
            CheckCampaign(row>=0 && g.rooms[row].on!=on && game.tab07=="power" && !game.DiagramProbe08,
                "switch available "+label);
            if(testingDone)yield break;
            int expected=g.load+(trip?0:on?g.rooms[row].kw:-g.rooms[row].kw);
            var order=g.rooms.Where(r=>r.on && r.key!=key).OrderBy(r=>r.order).Select(r=>r.key).ToList();
            if(on && !trip)order.Add(key);
            string prior=game.request07?.op;
            yield return Pair07(label+"-ready");
            if(testingDone)yield break;
            if(slot==actor)
            {
                yield return PressAt(1240,342+65*row);
                yield return Until(()=>game.request07?.action=="power" && game.request07.key==key &&
                    game.request07.shared==on && !string.IsNullOrEmpty(game.request07.op) && game.request07.op!=prior,
                    "new IMGUI request "+label);
                if(testingDone)yield break;
                string op=game.request07.op;
                Debug.Log("[UI08] "+label+" request "+JsonUtility.ToJson(game.request07));
                yield return Until(()=>ProjectState07.quote?.op==op,"reply "+label,15);
                if(testingDone)yield break;
                Debug.Log("[UI08] "+label+" response "+JsonUtility.ToJson(ProjectState07.quote));
                CheckCampaign(ProjectState07.quote.done && string.IsNullOrEmpty(ProjectState07.quote.error),"accepted "+label);
                if(testingDone)yield break;
            }
            yield return Until(()=>game.state.full08.load==expected && game.state.full08.rooms.Any(r=>
                r.key==key && r.on==(on && !trip) && (trip?r.reason=="Перегрузка":string.IsNullOrEmpty(r.reason))) &&
                game.state.full08.rooms.Where(r=>r.on).OrderBy(r=>r.order).Select(r=>r.key).SequenceEqual(order),
                "shared load, order and trip state "+label,20);
            if(testingDone)yield break;
            yield return CompareGrid08(label);
            if(!testingDone && trip)yield return ShotCampaign(label);
        }

        IEnumerator UpgradeLevels08()
        {
            var sets=new[]{
                new[]{"workshop","kitchen","storage","housing"},
                new[]{"workshop","clinic","kitchen"},
                new[]{"workshop","garage","kitchen","storage"},
                new[]{"workshop","garage","clinic","kitchen"},
                new[]{"workshop","garage","clinic","kitchen","storage","housing"}};
            var initial=game.state.balance;
            for(int level=1;level<=5;level++)
            {
                string label="ui08-level-"+level;
                int cost=new[]{120000,200000,280000,360000,440000}[level-1];
                var cash=game.state.balance;
                var wallet=game.state.me.wallet;
                var active=game.state.full08.rooms.Where(r=>r.on).OrderBy(r=>r.order).Select(r=>r.key).ToArray();
                yield return PressAt(875,240);
                yield return Until(()=>game.WorkshopRoom08 && game.RoomReady,"facilities ready "+label);
                if(testingDone)yield break;
                CheckCampaign(game.state.baseLevel==level-1 && game.state.upgradeCost==cost && cash>=cost,
                    "available upgrade at exact cost "+label);
                if(testingDone)yield break;
                yield return ShotCampaign(label+"-before");
                yield return Pair07(label+"-ready");
                if(testingDone)yield break;
                Debug.Log($"[UI08] {label} before={cash} cost={cost} wallet={wallet} actor=1 IMGUI (300,573)");
                if(slot==1)yield return PressAt(300,573);
                yield return Until(()=>game.state.baseLevel==level && game.state.full08.level==level &&
                    game.state.balance==cash-cost,"single exact upgrade debit "+label,20);
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==wallet && game.state.full08.rooms.Single(r=>r.key=="workshop").kw==level &&
                    game.state.full08.rooms.Where(r=>r.on).OrderBy(r=>r.order).Select(r=>r.key).SequenceEqual(active),
                    "workshop demand updated without auto-connecting rooms "+label);
                if(testingDone)yield break;
                yield return CompareGrid08(label+"-upgrade");
                if(testingDone)yield break;
                yield return PressAt(510,201);
                yield return Until(()=>game.tab07=="power","open upgraded panel "+label);
                if(testingDone)yield break;
                if(level==2)
                {
                    var upgraded=game.state.full08;
                    CheckCampaign(upgraded.rooms.Any(r=>r.key=="clinic" && !r.on && r.reason=="Перегрузка" &&
                        upgraded.load+r.kw<=upgraded.available),"capacity now suffices but tripped clinic stays off until manually restored");
                    if(testingDone)yield break;
                    yield return ShotCampaign(label+"-clinic-still-off");
                }
                int step=0;
                if(level==1)
                {
                    // The last connected room alone must trip, even if a smaller one could free enough power.
                    foreach(var action in new[]{"-workshop","-storage","+kitchen","+clinic","!storage",
                        "-kitchen","-clinic","+storage","+clinic","!kitchen","-clinic"})
                    {
                        yield return SwitchLevel08(label+"-trip-"+(++step),action.Substring(1),action[0]!='-',1,action[0]=='!');
                        if(testingDone)yield break;
                    }
                }
                var target=sets[level-1];
                var changes=game.state.full08.rooms.Where(r=>r.on!=target.Contains(r.key)).OrderByDescending(r=>r.on).ToArray();
                CheckCampaign(changes.Length>0,"new distribution needed "+label);
                if(testingDone)yield break;
                foreach(var room in changes)
                {
                    yield return SwitchLevel08(label+"-switch-"+(++step),room.key,!room.on,level%2+1);
                    if(testingDone)yield break;
                }
                var g=game.state.full08;
                CheckCampaign(g.load==g.capacity && g.rooms.All(r=>r.on==target.Contains(r.key)) &&
                    game.state.balance==cash-cost && game.state.me.wallet==wallet,"full rated GDD distribution with no extra charge "+label);
                if(testingDone)yield break;
                yield return ShotCampaign(label+"-full");
                if(level==1)
                {
                    yield return SwitchLevel08(label+"-free-kitchen", "kitchen",false,2);
                    if(testingDone)yield break;
                    yield return SwitchLevel08(label+"-trip-clinic","clinic",true,2,true);
                    if(testingDone)yield break;
                }
                yield return PressAt(500,115);
                yield return Until(()=>game.tab07=="overview","overview after "+label);
                if(testingDone)yield break;
            }
            CheckCampaign(game.state.balance==initial-1400000,"five upgrades cost exactly 1400000");
        }

        IEnumerator ExpandFacilities08()
        {
            yield return PressAt(875,240);
            yield return Until(()=>game.WorkshopRoom08 && game.RoomReady && game.stock?.zone==0,"facilities for paid storage");
            if(testingDone)yield break;
            var cash=game.state.balance;
            var wallet=game.state.me.wallet;
            CheckCampaign(game.stock.stashLevel==0 && game.stock.warehouseLevel==0 && cash>=160000 &&
                (slot!=1 || wallet>=100000),"unexpanded personal and shared storage");
            if(testingDone)yield break;
            var original=bindings.Draft();
            var zoom=bindings.Draft();
            zoom.ui=125;
            bindings.Apply(zoom);
            yield return null;
            proofPosition=new Vector2(385,51)+game.PageOffset07;
            proofClick=new Event{type=EventType.ScrollWheel,delta=new Vector2(0,100)};
            yield return Until(()=>proofClick==null,"facilities wheel dispatched");
            yield return null;
            Debug.Log($"[UI08] workspace={game.WorkspaceRect} offset={game.PageOffset07} visible={game.ExpansionVisible08}");
            yield return Until(()=>proofClick==null && game.PageOffset07.y>0 && game.ExpansionVisible08,
                "125% zoom scroll exposes both paid storage controls");
            if(testingDone)yield break;
            Debug.Log($"[UI08] scripted long notice ui=125 scroll={game.PageOffset07} slot={slot} wallet={wallet} cash={cash}");
            foreach(bool shared in new[]{false,true})
            {
                string label=shared?"ui08-expand-warehouse":"ui08-expand-stash";
                yield return Pair07(label+"-ready");
                if(testingDone)yield break;
                game.ShowNoticeProof08();
                yield return ShotCampaign(label+"-notice");
                CheckCampaign(game.NoticeActive08 && game.ExpansionVisible08,"notice active with visible controls "+label);
                if(testingDone)yield break;
                yield return Pair07(label+"-shown");
                if(testingDone)yield break;
                if(slot==1)
                {
                    CheckCampaign(game.NoticeActive08,"long notice remains at click "+label);
                    if(testingDone)yield break;
                    yield return PressAt(shared?850:300,720);
                }
                int own=slot==1?1:0;
                if(slot==1 || shared)
                    yield return Until(()=>game.stock.stashLevel==own && game.stock.warehouseLevel==(shared?1:0) &&
                        game.state.me.wallet==wallet-own*100000 && game.state.balance==cash-(shared?160000:0),
                        "server applied exact charge and storage level "+label,20);
                if(testingDone)yield break;
                yield return Pair07(label+"-committed");
                if(testingDone)yield break;
                CheckCampaign(game.stock.stashLevel==own && game.stock.warehouseLevel==(shared?1:0) &&
                    game.state.me.wallet==wallet-own*100000 && game.state.balance==cash-(shared?160000:0),
                    "personal change remains private and warehouse is shared "+label);
                if(testingDone)yield break;
                Debug.Log($"[UI08] {label} slot={slot} rev={game.stock.rev} stash={game.stock.stashLevel} warehouse={game.stock.warehouseLevel} wallet={game.state.me.wallet} cash={game.state.balance}");
                yield return ShotCampaign(label+"-after");
            }
            proofPosition=new Vector2(385,51)+game.PageOffset07;
            proofClick=new Event{type=EventType.ScrollWheel,delta=new Vector2(0,-100)};
            yield return Until(()=>proofClick==null && game.PageOffset07==Vector2.zero,"restore scroll before normal scale");
            if(testingDone)yield break;
            bindings.Apply(original);
            yield return null;
            yield return PressAt(510,201);
            yield return Until(()=>game.tab07=="power","back to power after expansion");
            if(testingDone)yield break;
            yield return PressAt(500,115);
            yield return Until(()=>game.tab07=="overview","back to overview after expansion");
        }

        IEnumerator UI08Probe(string mode)
        {
            bool resume=mode=="ui08resume";
            yield return Until(()=>game.state.full08?.rooms?.Length==6 && game.stock?.personal!=null &&
                game.state.full08.canSwitch && game.state.me.hubDesk==HubStop.Power && game.tab07=="power" &&
                game.coop05?.members?.Count(m=>m.online)>=2,"UI08 two players at power panel with six rooms",55);
            if(testingDone)yield break;
            Debug.Log($"[UI08] {mode} slot={slot} screen={Screen.width}x{Screen.height} prepared panel approach, scripted F and IMGUI clicks");
            CheckCampaign(Screen.width==(slot==1?1600:2100) && Screen.height==900,"requested player resolution");
            if(testingDone)yield break;
            game.Inject07=true;
            yield return PressAt(500,115);
            yield return Until(()=>game.tab07=="overview","overview via physical panel");
            if(testingDone)yield break;
            yield return ShotCampaign(mode+"-01-overview");
            yield return PressAt(570,240);
            yield return Until(()=>game.tab07=="power","open power panel from overview");
            if(testingDone)yield break;
            yield return CompareGrid08(mode+"-before");
            if(testingDone)yield break;
            if(resume)
            {
                string path=Path07("ui08-after-grid"+slot);
                CheckCampaign(File.Exists(path) && Grid08()==File.ReadAllText(path),"saved load and connection order survived restart");
                if(testingDone)yield break;
                yield return SavedCards08();
                if(testingDone)yield break;
            }
            yield return ShotCampaign(mode+"-02-list");
            yield return PressAt(1230,240);
            CheckCampaign(game.DiagramProbe08,"switch to connection diagram");
            if(testingDone)yield break;
            yield return ShotCampaign(mode+"-03-scheme");
            yield return PressAt(1230,240);
            CheckCampaign(!game.DiagramProbe08,"restore list");
            if(testingDone)yield break;
            if(!resume && game.state.full08.available==2)
            {
                var before=game.state.full08;
                int garage=Array.FindIndex(before.rooms,r=>r.key=="garage");
                CheckCampaign(garage>=0 && before.load==2 && !before.rooms[garage].on &&
                    string.IsNullOrEmpty(before.rooms[garage].reason),"start with no garage trip");
                if(testingDone)yield break;
                yield return Pair07("ui08-before-overload");
                if(testingDone)yield break;
                if(slot==1)yield return PressAt(1240,342+65*garage);
                yield return Until(()=>game.state.full08.rooms.Any(r=>r.key=="garage" && !r.on && r.reason=="Перегрузка"),
                    "new garage connection trips",20);
                if(testingDone)yield break;
                CheckCampaign(game.state.full08.load==2 && before.rooms.Where(r=>r.on).All(old=>
                    game.state.full08.rooms.Any(r=>r.key==old.key && r.on && r.order==old.order)),"prior connections unchanged");
                if(testingDone)yield break;
                if(slot==1)Debug.Log("[UI08] overload "+JsonUtility.ToJson(game.request07)+" reply "+JsonUtility.ToJson(ProjectState07.quote));
                yield return ShotCampaign(mode+"-03-trip");
                yield return CompareGrid08(mode+"-trip");
                if(testingDone)yield break;
            }
            var rooms=game.state.full08.rooms;
            int row=Array.FindIndex(rooms,r=>r.key=="workshop");
            CheckCampaign(row>=0 && rooms[row].on!=resume,"workshop starts powered and reconnects unpowered");
            if(testingDone)yield break;
            int load=game.state.full08.load+(resume?1:-1)*rooms[row].kw;
            yield return Pair07(mode+"-ready");
            if(testingDone)yield break;
            if(slot==(resume?2:1))
            {
                yield return PressAt(1240,342+65*row);
                yield return Until(()=>game.request07?.action=="power" && game.request07.key=="workshop" &&
                    game.request07.shared==resume && !string.IsNullOrEmpty(game.request07.op),"IMGUI sends desired workshop power");
                if(testingDone)yield break;
                string op=game.request07.op;
                Debug.Log("[UI08] request "+JsonUtility.ToJson(game.request07));
                yield return Until(()=>ProjectState07.quote?.op==op,"power response "+op,15);
                if(testingDone)yield break;
                Debug.Log("[UI08] response "+JsonUtility.ToJson(ProjectState07.quote));
                CheckCampaign(ProjectState07.quote.done && string.IsNullOrEmpty(ProjectState07.quote.error),"power operation accepted "+op);
            }
            yield return Until(()=>game.state.full08.load==load && game.state.full08.rooms.Any(r=>r.key=="workshop" && r.on==resume),
                "observed workshop change and matching load",25);
            if(testingDone)yield break;
            yield return CompareGrid08(mode+"-after");
            if(testingDone)yield break;
            yield return ShotCampaign(mode+"-04-result");
            yield return PressAt(500,115);
            yield return Until(()=>game.tab07=="overview","return to overview");
            if(testingDone)yield break;
            yield return ShotCampaign(mode+"-05-return");
            string expectedGrid=Grid08();
            yield return PressAt(875,240);
            yield return Until(()=>game.WorkshopRoom08,"overview opens workshop facilities");
            if(testingDone)yield break;
            yield return Until(()=>resume?game.RoomReady:game.RoomReleased08,
                resume?"powered workshop rendered":"unpowered workshop released render texture and interior");
            if(testingDone)yield break;
            yield return ShotCampaign(mode+(resume?"-06-workshop-on":"-06-workshop-off"));
            Debug.Log($"[UI08] facilities slot={slot} powered={resume} {game.RoomTrace08} grid={Grid08()}");
            CheckCampaign(game.WorkshopRoom08 && (resume?game.RoomReady:game.RoomReleased08) && Grid08()==expectedGrid &&
                game.state.full08.rooms.Any(r=>r.key=="workshop" && r.on==resume),"workshop view retains server power state");
            if(testingDone)yield break;
            yield return PressAt(510,201);
            yield return Until(()=>game.tab07=="power","facilities link opens power panel");
            if(testingDone)yield break;
            yield return ShotCampaign(mode+"-07-facilities-grid");
            yield return PressAt(500,115);
            yield return Until(()=>game.tab07=="overview" && Grid08()==expectedGrid,"return without changing power");
            if(testingDone)yield break;
            if(resume)yield return ExpandFacilities08();
            if(testingDone)yield break;
            if(resume)yield return UpgradeLevels08();
            if(testingDone)yield break;
            game.Inject07=false;
            yield return Pair07(mode+"-exit");
            if(!testingDone)FinishCampaign();
        }
    }
}

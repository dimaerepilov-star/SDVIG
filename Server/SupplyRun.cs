using System.Text.Json.Serialization;

namespace Sdvig;

// The home patrol can continue on the server in an empty district. No client can order an NPC to
// take an item. On arrival the server rechecks the cabinet and the exact stack.
public sealed class SupplyRun
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public Guid RunId {get;set;}
    public bool Background {get;set;}
    public int Carrier {get;set;}
    public int Box {get;set;}
    public int Item {get;set;}
    public Waypoint Shelf {get;set;}
    public Waypoint Approach {get;set;}
    public Waypoint Exit {get;set;}
    public Backpack Bag {get;set;}=new();
    public double Look {get;set;}
    public double Deadline {get;set;}
    [JsonIgnore] public bool Returning=>Bag.Items.Count!=0;
    [JsonIgnore] public Waypoint Destination=>Returning?Exit:Approach;

    static bool Safe(Cache box,Sector m,IEnumerable<Player> players,bool planning)=>
        box.Kind is "cabinet" or "case" && (m.Settlement!=null ||
            box.Discovered==0 && box.Revision==1 && box.Items.Count>=2 && box.Elapsed==0 &&
            !players.Any(p=>p.Zone==m.Id &&
                (p.SearchBox==box.Id || planning && Physics.Distance(p.X,p.Z,box.X,box.Z)<4.5)));

    internal static bool RegionalMaterial(Find item,int region)=>region>0 && item.Origin==region &&
        item.Key is ("wire" or "bolts" or "cloth") && item.Owner==0 && !item.Issued && !item.Brought;

    static SupplyRun? Plan(Sector map,Target carrier,IEnumerable<Player> players,Patrol? home=null,DistrictJob[]? jobs=null,EarlyBase? early=null)
    {
        var here=Waypoint.At(carrier);
        var path=new List<Waypoint>();
        bool Requested(Find item)=>RegionalMaterial(item,map.Region) &&
            (early?.Requested(map.Region,item)==true || jobs?.Any(j=>j.Region==map.Region && j.Goal==item.Key)==true);
        var candidates=map.Caches!.Where(b=>Safe(b,map,players,true) &&
            b.Items.Any(i=>Requested(i) || LocalTrade.TradeGood(i)) && !map.Patrols!.Any(g=>g.Errand?.Box==b.Id))
            .OrderByDescending(b=>b.Items.Any(Requested)).ThenBy(b=>Physics.Distance(here.X,here.Z,b.X,b.Z)).Take(5);
        foreach(var box in candidates)
        {
            var shelf=new Waypoint(box.X,box.Z);
            var exit=home?.Stops[0]??Routes.Crossings(map).Select(g=>new Waypoint(g.X,g.Z))
                .Where(map.Paths.Free).OrderBy(q=>shelf.Distance(q)).FirstOrDefault();
            if(exit==default)continue;
            for(int i=0;i<8;i++)
            {
                double a=i*Math.PI*.25;
                var approach=shelf.Offset(Math.Sin(a)*1.32,Math.Cos(a)*1.32);
                if(!map.Paths.Free(approach) || Math.Abs(map.Paths.Ground(approach)-box.Y)>1 ||
                    Physics.Wall(map,approach.X,box.Y+1.3,approach.Z,box.X-approach.X,-.75,box.Z-approach.Z,1)<.98 ||
                    !map.Paths.Plan(here,approach,path,1950))continue;
                if(map.Settlement!=null)
                {
                    // The closest border can require a long detour from an interior.
                    exit=Routes.Crossings(map).Select(g=>new Waypoint(g.X,g.Z))
                        .OrderBy(q=>shelf.Distance(q))
                        .FirstOrDefault(q=>map.Paths.Plan(approach,q,path));
                    if(exit==default)continue;
                }
                return new SupplyRun{Background=home!=null,Carrier=carrier.Id,Box=box.Id,Item=(box.Items.FirstOrDefault(Requested)??box.Items.First(LocalTrade.TradeGood)).Id,
                    Approach=approach,Exit=exit,Shelf=shelf,Deadline=map.Time+45+here.Distance(approach)*2,
                    Bag=new Backpack{Width=carrier.PackSize}};
            }
        }
        return null;
    }

    internal static void BackgroundTick(World world)
    {
        if(world.Rules==null || world.Locker==null)return;
        // The settlement dispatch is chosen during the raid. Continue that exact
        // order while the district is unobserved, without creating a new patrol.
        var settlement=world.Maps.Values.FirstOrDefault(m=>m.Region==3);
        if(settlement?.Patrols?.FirstOrDefault(p=>p.Errand!=null) is {} courier &&
            !world.Players.Values.Any(p=>p.Zone==settlement.Id && world.Online.Contains(p.Id)))
        {
            settlement.PatrolTrace=world.PatrolTrace;
            AdvanceUnobserved(world,settlement,courier);
        }
        var map=world.Maps.Values.FirstOrDefault(m=>m.Region==1);
        if(map?.Patrols?.FirstOrDefault() is not {} team || map.Caches==null ||
            world.Players.Values.Any(p=>p.Zone==map.Id && world.Online.Contains(p.Id)))return;
        PatrolOutfitter.Prepare(world,map,team);
        map.PatrolTrace=world.PatrolTrace;
        team.Track(map,false);
        var store=team.Outfitter!;
        if(team.Errand==null && store.RunResult=="" && map.Air?.Called(team.Id)!=true)
        {
            var carrier=map.Targets.FirstOrDefault(t=>t.Rival is {Team:1,Surrendered:false,Account.Pack:not null} &&
                t.Hp>0 && t.Condition?.Unconscious!=true);
            if(carrier!=null)
            {
                team.Errand=Plan(map,carrier,[],team);
                team.Dispatched=true;
                store.RunResult=team.Errand==null?"unavailable":"active";
                team.Record(map,team.Errand==null?"unavailable":"planned",carrier.Id);
                world.Changed=true;
            }
        }
        AdvanceUnobserved(world,map,team);
        RaidSites.FinishBackground(world,map);
    }

    static void AdvanceUnobserved(World world,Sector map,Patrol team)
    {
        map.Time+=Simulation.Step;
        team.Errand?.Advance(world,map,team,[]);
        foreach(var t in map.Targets)
            if(t.Rival is {} r && r.Team==team.Id)
            {
                r.ExpireReport(map,t,team);
                if(team.Errand!=null || r.AidTarget!=null || r.Reload>0 || r.Startle>map.Time || r.Focus!=0 || r.Memory>0 || r.Notice>0 || t.Condition?.Unconscious==true)
                    r.Update(world,map,t,[]);
            }
    }

    internal static void Schedule(World w,Sector m,IEnumerable<Player> players)
    {
        // One dispatch per region, plus one more on large expeditions. Route guards
        // and a late replacement squad never become a renewable source of stock.
        var groups=m.Patrols!;
        int limit=m.Region>=5?2:1,used=0;
        foreach(var patrol in groups)
        {
            if(patrol.Dispatched)used++;
            if(patrol.Errand is {} order)order.Advance(w,m,patrol,players);
        }
        if(used>=limit || m.Time<32+m.Region*2+used*145)return;
        bool Free(Patrol g)=>g.Errand==null && !g.Dispatched && m.Air?.Called(g.Id)!=true;
        var team=groups.FirstOrDefault(g=>Free(g) && g.Task=="supply") ??
                 groups.FirstOrDefault(g=>Free(g) && g.Task=="round");
        if(team==null || team.BusyUntil>m.Time)return;
        var carrier=m.Targets.FirstOrDefault(t=>t.Rival?.Team==team.Id && t.Hp>0 && t.PackSize>0);
        team.Dispatched=true;
        if(carrier!=null)team.Errand=Plan(m,carrier,players,jobs:w.Jobs,early:w.Locker?.Early);
        if(team.Errand!=null)team.Record(m,"planned",carrier!.Id);
        w.Changed=true;
    }

    void Advance(World w,Sector map,Patrol team,IEnumerable<Player> players)
    {
        var t=map.Targets.First(v=>v.Id==Carrier);
        if(t.Hp<=0)return; // The retirement transaction handles the contents.
        bool interrupted=t.Rival!.Surrendered || t.Condition?.Unconscious==true ||
            map.Settlement!=null && map.Air?.Called(team.Id)==true;
        if(!Returning && !map.Caches![Box-1].Items.Any(i=>i.Id==Item))
        {team.Record(map,"missing",t.Id);Finish(w,map,team);return;}
        if(!interrupted && (t.Rival.AidTarget!=null || team.BusyUntil>map.Time || t.Rival!.Memory>0 || t.Rival.Calm>map.Time ||
            t.Rival.Focus!=0 || t.Rival.Startle>map.Time))
        {
            Look=0;
            Deadline+=Simulation.Step;
            return;
        }
        if(!interrupted && t.Rival.interruptedMission && map.Time<=Deadline){Look=0;return;}
        if(interrupted || map.Time>Deadline)
        {
            team.Record(map,interrupted?"interrupted":"timeout",t.Id);
            // A blocked route must not destroy the instance or tie up the patrol forever.
            if(Returning)
            {
                var caches=map.Caches!;
                caches.Add(new(){Id=caches.Count+1,X=t.X,Y=t.Y-Physics.Eye,Z=t.Z,Kind="left",
                    Title="Оставленная поставка",Items=Bag.Items.Select(i=>i.Loose()).ToList()});
            }
            Finish(w,map,team);
            return;
        }
        if(Waypoint.At(t).Distance(Destination)>(Returning?1.6:.62)){Look=0;return;}
        if(Returning)
        {
            if(Background)
            {
                var store=team.Outfitter!;
                var cargo=Bag.Items.Single();
                store.Delivery=cargo.Loose();
                store.CompletedBy=t.Id;
                store.RunResult="delivered";
                t.Rival!.Account!.Rubles+=store.DeliveryBudget;
                store.DeliveryBudget=0;
                team.Record(map,"delivered",t.Id);
                w.Report($"Патруль вернулся с вылазки: {cargo.Type.Name}.");
                Finish(w,map,team);
                return;
            }
            team.Record(map,"handoff",t.Id);
            foreach(var item in Bag.Items)
            {
                if(w.Locker!.Early.Receive(w,map.Region,item))continue;
                if(RegionalMaterial(item,map.Region))
                {
                    var caches=map.Caches!;
                    caches.Add(new Cache {Id=caches.Count+1,Kind="left",Title="Материалы поставки",
                        X=t.X,Y=t.Y-Physics.Eye,Z=t.Z,Items=[item.Loose()]});
                }
                else w.Locker!.Trade.Deliver(map.Region,item);
            }
            if(Bag.Items.Any(LocalTrade.TradeGood))w.Report($"Поставка из района «{Routes.Get(map.Region).Name}» прибыла к торговцам.");
            Finish(w,map,team);
            return;
        }
        var box=map.Caches![Box-1];
        var find=box.Items.FirstOrDefault(i=>i.Id==Item);
        bool reachable=Physics.Distance(t.X,t.Z,box.X,box.Z)<=2.45 &&
            Math.Abs(t.Y-Physics.Eye-box.Y)<=1.1 &&
            Physics.Wall(map,t.X,t.Y,t.Z,box.X-t.X,box.Y+.55-t.Y,box.Z-t.Z,1)>=.98;
        if(!reachable || !Safe(box,map,players,false) || find==null || !(LocalTrade.TradeGood(find) || !Background && RegionalMaterial(find,map.Region)))
        {team.Record(map,"unavailable",t.Id);Finish(w,map,team);return;}
        if(Look==0)team.Record(map,"search",t.Id);
        if((Look+=Simulation.Step)<2.6)return;
        var available=t.Rival.Supplies is {} kit && t.Rival.Account!=null
            ?new Backpack{Width=Bag.Width,Items=kit.Items}:Bag;
        if(available.Locate(find) is not {} space){team.Record(map,"full",t.Id);Finish(w,map,team);return;}
        if(box.Items.IndexOf(find)<box.Discovered)box.Discovered--;
        box.Items.Remove(find);
        box.Revision++;
        Bag.Items.Add(space);
        team.Record(map,"pickup",t.Id);
        w.CommitAfterTick=true;
        if(t.Rival is {} carrier && carrier.AtEase(map))carrier.Say(map,"supply");
        Look=0;
        Deadline=map.Time+50+Exit.Distance(Approach)*1.5;
        w.Changed=true;
    }
    static void Finish(World w,Sector m,Patrol team)
    {
        if(team.Errand?.Returning==true)w.CommitAfterTick=true;
        if(team.Errand?.Background==true && team.Outfitter?.RunResult=="active")team.Outfitter.RunResult="interrupted";
        team.Errand=null;
        team.LeftAt=m.Time;
        team.Until=m.Time+1;
        w.Changed=true;
    }

    internal static void Recover(Sector m,Target t,List<Find> recipient)
    {
        if(t.Rival is not {Team:>0} r || m.Patrols==null)return;
        var team=m.Patrols[r.Team-1];
        if(team.Errand is not {} run || run.Carrier!=t.Id)return;
        team.Record(m,"carrierLost",t.Id);
        recipient.AddRange(run.Bag.Items.Select(i=>i.Loose()));
        if(team.Errand?.Background==true && team.Outfitter?.RunResult=="active")team.Outfitter.RunResult="interrupted";
        team.Errand=null;
        team.LeftAt=m.Time;
    }
}

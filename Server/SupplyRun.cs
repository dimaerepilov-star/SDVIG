using System.Text.Json.Serialization;

namespace Sdvig;

// Only simulated while the district is occupied. No client can order an NPC to
// take an item. On arrival the server rechecks the cabinet and the exact stack.
public sealed class SupplyRun
{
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

    static bool Safe(Cache box,Sector m,IEnumerable<Player> players)=>
        box.Kind is "cabinet" or "case" && box.Discovered==0 && box.Revision==1 &&
        box.Items.Count>=2 && box.Elapsed==0 && !players.Any(p=>p.Zone==m.Id &&
            (p.SearchBox==box.Id || Physics.Distance(p.X,p.Z,box.X,box.Z)<4.5));

    static SupplyRun? Plan(Sector map,Target carrier,IEnumerable<Player> players)
    {
        var here=Waypoint.At(carrier);
        var path=new List<Waypoint>();
        var candidates=map.Caches!.Where(b=>Safe(b,map,players) &&
            b.Items.Any(LocalTrade.TradeGood) && !map.Patrols!.Any(g=>g.Errand?.Box==b.Id))
            .OrderBy(b=>Physics.Distance(here.X,here.Z,b.X,b.Z)).Take(5);
        foreach(var box in candidates)
        {
            var shelf=new Waypoint(box.X,box.Z);
            var exit=Routes.Crossings(map.Region).Select(g=>new Waypoint(g.X,g.Z))
                .Where(map.Paths.Free).OrderBy(q=>shelf.Distance(q)).FirstOrDefault();
            if(exit==default)continue;
            for(int i=0;i<8;i++)
            {
                double a=i*Math.PI*.25;
                var approach=shelf.Offset(Math.Sin(a)*1.32,Math.Cos(a)*1.32);
                if(!map.Paths.Free(approach) || Math.Abs(map.Paths.Ground(approach)-box.Y)>1 ||
                    Physics.Wall(map,approach.X,box.Y+1.3,approach.Z,box.X-approach.X,-.75,box.Z-approach.Z,1)<.98 ||
                    !map.Paths.Plan(here,approach,path,1950))continue;
                return new SupplyRun{Carrier=carrier.Id,Box=box.Id,Item=box.Items.First(LocalTrade.TradeGood).Id,
                    Approach=approach,Exit=exit,Shelf=shelf,Deadline=map.Time+45+here.Distance(approach)*2,
                    Bag=new Backpack{Width=carrier.PackSize}};
            }
        }
        return null;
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
        bool Free(Patrol g)=>!g.Dispatched && m.Air?.Called(g.Id)!=true;
        var team=groups.FirstOrDefault(g=>Free(g) && g.Task=="supply") ??
                 groups.FirstOrDefault(g=>Free(g) && g.Task=="round");
        if(team==null || team.BusyUntil>m.Time)return;
        var carrier=m.Targets.FirstOrDefault(t=>t.Rival?.Team==team.Id && t.Hp>0 && t.PackSize>0);
        team.Dispatched=true;
        if(carrier!=null)team.Errand=Plan(m,carrier,players);
        w.Changed=true;
    }

    void Advance(World w,Sector map,Patrol team,IEnumerable<Player> players)
    {
        var t=map.Targets.First(v=>v.Id==Carrier);
        if(t.Hp<=0)return; // The retirement transaction handles the contents.
        if(team.BusyUntil>map.Time || t.Rival!.Memory>0 || t.Rival.Calm>map.Time ||
            t.Rival.Focus!=0 || t.Rival.Startle>map.Time)
        {
            Look=0;
            Deadline+=Simulation.Step;
            return;
        }
        if(map.Time>Deadline)
        {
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
            foreach(var item in Bag.Items)w.Locker!.Trade.Deliver(map.Region,item);
            w.Report($"Поставка из района «{Routes.Get(map.Region).Name}» прибыла к торговцам.");
            Finish(w,map,team);
            return;
        }
        var box=map.Caches![Box-1];
        var find=box.Items.FirstOrDefault(i=>i.Id==Item);
        if(!Safe(box,map,players) || find==null || !LocalTrade.TradeGood(find))
        {Finish(w,map,team);return;}
        if((Look+=Simulation.Step)<2.6)return;
        if(Bag.Locate(find) is not {} space){Finish(w,map,team);return;}
        box.Items.Remove(find);
        box.Revision++;
        Bag.Items.Add(space);
        if(t.Rival.AtEase(map))t.Rival.Say(map,"supply");
        Look=0;
        Deadline=map.Time+50+Exit.Distance(Approach)*1.5;
        w.Changed=true;
    }
    static void Finish(World w,Sector m,Patrol team)
    {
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
        recipient.AddRange(run.Bag.Items.Select(i=>i.Loose()));
        team.Errand=null;
        team.LeftAt=m.Time;
    }
}

using System.Text.Json.Serialization;

namespace Sdvig;

public sealed record SettlementPoint(string Id,double X,double Z,string? Kind=null,string? Via=null);
public sealed record SettlementSite(string LayoutHash,SettlementPoint[] Points,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? Scenario=null);

internal sealed class SettlementCampaign
{
    internal const int Region=3;
    const int ClothUnits=3, ControlReward=100000;
    // The ordinary loot generator produces a cloth stack in this generation.
    const int OrdinaryGeneration=6;
    const string BriefingText="В медпункте не осталось плотной ткани для перевязок. Заберите партию из шкафа в квартире рабочего посёлка и доставьте на базу.";
    readonly SettlementLive.Layout layout;
    readonly SettlementSite site;
    internal string Hash=>site.LayoutHash;
    internal string? Scenario {get;init;}

    internal SettlementCampaign(string path)
    {
        var (source,hash)=SettlementLive.ReadLayout(path);
        layout=source;
        if(source.Points is not {Length:>0 and <=32} points || points.Any(p=>p==null ||
            string.IsNullOrEmpty(p.Id) || !(p.X>0 && p.X<source.Width && p.Z>0 && p.Z<source.Depth) ||
            p.X!=(int)p.X || p.Z!=(int)p.Z ||
            p.Kind is not ("start" or "street" or "door" or "loot" or "exit")) ||
            points.Select(p=>p.Id).Distinct().Count()!=points.Length)
            throw new InvalidDataException("Invalid Settlement campaign points.");
        site=new(hash,points);
        var start=Point("arrival","start");
        if(start.X!=layout.StartX || start.Z!=layout.StartZ)
            throw new InvalidDataException("Settlement campaign arrival does not match the layout.");
        Point("entry","door"); Point("flat","loot"); Point("north","exit"); Point("east","exit");
        var map=Build(1);
        if(points.Any(p=>!Physics.Clear(map,p.X,p.Z)) ||
            Routes.Crossings(map).Any(g=>!Physics.Clear(map,g.X,g.Z)) ||
            map.Targets.Any(t=>!Physics.Clear(map,t.HomeX,t.HomeZ)) ||
            World.RaidArrivalOffsets.Any(p=>!Physics.Clear(map,map.StartX+p.X,map.StartZ+p.Z)))
            throw new InvalidDataException("Settlement campaign points or spawn pads are obstructed.");
    }

    SettlementPoint Point(string id,string kind)=>site.Points.FirstOrDefault(p=>p.Id==id && p.Kind==kind)
        ?? throw new InvalidDataException($"Missing Settlement campaign point {id}.");

    internal Sector Build(int id)
    {
        var map=new Sector{Id=id,Region=Region,Goal="region",Required=1,Theme="ice",
            Width=layout.Width,Depth=layout.Depth,Seed=layout.Seed,StartX=layout.StartX,StartZ=layout.StartZ,
            Settlement=site with {Scenario=Scenario},Blocks=[..layout.Blocks],HasServiceArea=true,District=new District
            {
                OffsetX=0,OffsetZ=0,Roads=[],
                Buildings=site.Points.Where(p=>p.Kind=="door").Select(p=>
                    new Building(p.Id=="shop"?"shop":"cottage",(int)p.X-9,(int)p.Z-18,(int)p.X+9,(int)p.Z,4)).ToList(),
                Trails=site.Points.Where(p=>p.Kind is "street" or "door" or "exit")
                    .Select(p=>site.Points.FirstOrDefault(q=>q.Id==p.Via) is {} from
                        ? new Lane("road",4,[new((int)from.X,(int)from.Z),new((int)p.X,(int)p.Z)])
                        : throw new InvalidDataException($"Missing approach to Settlement point {p.Id}.")).ToArray()
            }};
        map.Boundary();
        var entry=Point("entry","door");
        map.Targets.Add(Target.At(1,"drone",entry.X+4,entry.Z+2,100));
        map.Targets.Add(Target.At(2,"drone",entry.X+5.4,entry.Z+2,100));
        return map;
    }

    internal void Prepare(World w)
    {
        w.SettlementScenario=Scenario;
        var map=Build(w.NextMap++);
        if(Scenario=="control")
        {
            var jobs=w.Jobs!;
            var index=Array.FindIndex(jobs,j=>j.Goal=="cloth" && j.Region==Region);
            if(index<0)throw new InvalidDataException("Missing Settlement cloth contract.");
            var job=jobs[index];
            jobs[index]=job with {Required=ClothUnits,Reward=ControlReward};
            w.Report(BriefingText);

            var shop=Point("shop","door");
            map.Targets[0]=Target.At(1,"drone",shop.X+4,shop.Z+2,100);
            map.Targets[1]=Target.At(2,"drone",shop.X+5.4,shop.Z+2,100);
            if(map.Targets.Any(t=>!Physics.Clear(map,t.HomeX,t.HomeZ)))
                throw new InvalidDataException("Settlement control patrol post is obstructed.");
        }
        else map.Generation=OrdinaryGeneration;

        w.Maps.Add(map.Id,map);
        Patrol.Start(w,map);
        if(Scenario=="control")map.Patrols![0].Task="post";
        Salvage.Visit(w.Locker!,map,w.Rules);
    }

    internal static object? Briefing(World w)
    {
        if(w.SettlementScenario!="control" || w.Jobs?.FirstOrDefault(j=>j.Goal=="cloth" && j.Region==Region) is not {} job)
            return null;
        return new {job=job.Id,title="Ткань для медпункта",text=BriefingText};
    }

    internal static bool StockControl(Locker vault,Sector map)
    {
        if(map.Settlement?.Scenario!="control" || map.Generation!=0)return false;
        var flat=map.Settlement.Points.Single(p=>p.Id=="flat");
        var bin=RegionLayout.Cabinet(map,new Block(flat.X,flat.Z-.43,1,1,1),map.Caches!.Count+1);
        for(int i=0;i<ClothUnits;i++)bin.Items.Add(vault.Create("cloth"));
        bin.Items.Add(vault.Create("plant_calculator"));
        map.Caches.Add(bin);
        return true;
    }

    // The exported static geometry is immutable across sessions and generations.
    internal bool Valid(Sector m)
    {
        var expected=Build(m.Id);
        return m.Region==Region && m.Width==expected.Width && m.Depth==expected.Depth && m.Seed==expected.Seed &&
            m.StartX==expected.StartX && m.StartZ==expected.StartZ && m.Settlement?.LayoutHash==Hash &&
            m.Settlement.Scenario==Scenario &&
            m.Settlement.Points!=null && m.Settlement.Points.SequenceEqual(site.Points) &&
            m.Blocks!=null && m.Blocks.SequenceEqual(expected.Blocks) && m.Targets is {Count:<=48} &&
            m.District is {} d && d.OffsetX==0 && d.OffsetZ==0 &&
            d.Buildings!=null && d.Buildings.SequenceEqual(expected.District!.Buildings) &&
            d.Roads is {Length:0} && d.Hills is {Count:0} && d.Decks is {Count:0} && d.Stairs is {Count:0} &&
            d.Trails!=null && d.Trails.Length==expected.District.Trails.Length &&
            d.Trails.Zip(expected.District.Trails).All(pair=>pair.First!=null &&
                pair.First.Kind==pair.Second.Kind && pair.First.Width==pair.Second.Width &&
                pair.First.Nodes!=null && pair.First.Nodes.SequenceEqual(pair.Second.Nodes));
    }
}

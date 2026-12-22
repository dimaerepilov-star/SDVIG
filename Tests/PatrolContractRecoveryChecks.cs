using System.Reflection;
using Sdvig;

public static class PatrolContractRecoveryChecks
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception(message);
    }

    public static void Run()
    {
        for(int region=1;region<=3;region++)
        {
            var counts=new List<int>();
            int enough=0;
            for(int seed=0;seed<12;seed++)
            {
                var (w,m,_)=DeliveryChecks.Region(region,8866+region+seed);
                DistrictJobs.Migrate(w);
                var j=w.Jobs!.Single(j=>j.Region==region);

                counts.Add(m.Caches!.SelectMany(c=>c.Items).Where(i=>i.Key==j.Goal && i.Origin==region).Sum(i=>i.Qty));
                if(counts[^1]>=j.Required)enough++;
            }
            Console.WriteLine($"District {region}: {counts.Count(x=>x>0)}/12 with material, {enough}/12 with the generated quota; range {counts.Min()}..{counts.Max()}");
            Check(counts.Any(q=>q>0),"No generated contract material");
            Recover(region);
        }
    }

    static void Recover(int region)
    {
        var (world,map,p)=DeliveryChecks.Region(region);
        DistrictJobs.Migrate(world);
        var job=world.Jobs!.Single(j=>j.Region==region);
        Check(DistrictJobs.Accept(world,p,job.Id)==null,"Accept failed");
        var before=map.Caches!.SelectMany(c=>c.Items).ToDictionary(i=>i.Id);
        SupplyRun? run=null;
        for(int i=0;i<30*500 && run==null;i++)
        {
            Simulation.Tick(world);
            run=map.Patrols!.Select(g=>g.Errand).FirstOrDefault(r=>r is {Returning:true} &&
                r.Bag.Items.Any(f=>f.Key==job.Goal && f.Origin==region));
        }
        Check(run!=null,$"No naturally collected {job.Goal} in district {region}");
        var item=before[run!.Item];
        Check(!map.Caches!.SelectMany(c=>c.Items).Any(i=>i.Id==item.Id),"Pickup duplicated item");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        if(region==1)
        {
            var uninterrupted=save.File.Read();
            uninterrupted.Connect("a",true);
            var site=uninterrupted.Maps[map.Id];
            for(int i=0;i<30*400 && site.Patrols!.Any(g=>g.Errand?.Item==item.Id);i++)Simulation.Tick(uninterrupted);
            var receipt=site.Caches!.Single(c=>c.Items.Any(f=>f.Id==item.Id));
            Check(receipt.Kind=="left" && receipt.Items.Single().Origin==region &&
                uninterrupted.Jobs!.Single(j=>j.Id==job.Id).Count==0,"NPC delivery credited the player or lost cargo");
            Salvage.CheckWorld(uninterrupted);
        }
        world=save.File.Read();map=world.Maps[map.Id];p=world.Connect("a",true);
        var carrier=map.Targets.Single(t=>t.Id==run.Carrier);
        // Resolve a deterministic lethal hit via the same callback as live projectile impact.
        typeof(Simulation).GetMethod("ApplyHit",BindingFlags.Static|BindingFlags.NonPublic)!
            .Invoke(null,[world,map,p,carrier,5000,1,false,null]);
        var pack=map.Caches!.Single(c=>c.Items.Any(f=>f.Id==item.Id));
        var loot=pack.Items.Single(f=>f.Id==item.Id);
        Check(pack.Kind=="pack" && loot.Key==job.Goal && loot.Qty==item.Qty && loot.Origin==region,"Bad recovered provenance");
        Salvage.Retire(world,map,carrier);
        p.X=pack.X;p.Y=pack.Y;p.Z=pack.Z;
        Check(Commands.Apply(world,p,new("search",map.Id,Tile:pack.Id))==null,"Cannot search carrier");
        for(int i=0;i<600 && !pack.Items.Take(pack.Visible).Any(f=>f.Id==item.Id);i++)Simulation.Tick(world);
        var take=new Command("loot",map.Id,p.BagRevision,"take",Stock:new(Item:item.Id,Box:pack.Id,Ver:pack.Revision));
        Check(Commands.Apply(world,p,take)==null && Commands.Apply(world,p,take)!=null,"Take or replay");
        var carried=p.Grid!.Items.Single(f=>f.Id==item.Id);
        Check(carried.Origin==region && carried.Qty==item.Qty && carried.Key==job.Goal,"Lost contract origin");
        var exit=map.Exits[0];
        p.X=exit.X;p.Y=0;p.Z=exit.Z;p.Arriving=false;
        var err=Commands.Apply(world,p,new("extract",map.Id));
        Check(err==null,"Extraction: "+err);
        for(int i=0;i<150 && p.Zone==map.Id;i++)Simulation.Tick(world);
        var same=world.Jobs!.Single(j=>j.Goal==job.Goal);
        Check(p.Zone==0 && (item.Qty>=job.Required?same.Id!=job.Id:same.Id==job.Id &&
            same.Count==item.Qty && same.Contributors.Contains(p.Id)),"Missing contract credit");
        Console.WriteLine($"Recovered {item.Key} #{item.Id} x{item.Qty} from NPC {carrier.Id}, contract {job.Id} credited");
    }
}

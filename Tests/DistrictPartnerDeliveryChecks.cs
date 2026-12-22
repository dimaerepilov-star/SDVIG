using Sdvig;

public static class DistrictPartnerDeliveryChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new InvalidOperationException(error);
    }

    public static void Run()
    {
        string path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-district-contract-").FullName,"world.json");
        var save=new WorldFile(path);
        var w=World.New();
        w.Rules=new();
        Yard17.Attach(w,Yard17.East);
        DistrictJobs.Migrate(w);
        var job=w.Jobs!.Single(j=>j.Goal=="cloth");
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(job.Region),8866+job.Region,w.Rules.Difficulty);
        w.Maps.Add(map.Id,map);
        w.Routes.Add(job.Region);
        w.Locker!.Garage.Level=Garage.Required(job.Region);
        var runner=w.Connect("runner",true);
        var partner=w.Connect("partner",true);
        var observer=w.Connect("observer",true);
        foreach(var p in new[]{runner,partner,observer})
        {
            p.Wallet=100000;
            Check(Commands.Apply(w,p,new("base"))==null,"cannot reach board");
        }
        foreach(var member in new[]{runner,partner})
            Check(Commands.Apply(w,member,new("accept",job.Id))==null,"accept failed");
        var travel=Commands.Apply(w,runner,new("travel",job.Region));
        Check(travel==null && runner.Zone==map.Id,$"district travel {travel}, zone {runner.Zone}/{map.Id}");

        var cargo=new Dictionary<int,int>();
        foreach(var box in map.Caches!.Where(b=>b.Kind=="cabinet" && b.Items.Any(i=>i.Key==job.Goal && i.Origin==job.Region)))
        {
            // Use the ordinary cabinet, contents and search timer. Skip walking between cabinets.
            runner.X=box.X;runner.Y=box.Y;runner.Z=box.Z+.5;runner.Arriving=false;
            Check(Commands.Apply(w,runner,new("search",map.Id,Tile:box.Id))==null,"cabinet search refused");
            for(int i=0,limit=(box.Items.Count+1)*Salvage.TicksPerFind;i<limit && box.Hidden>0;i++)
            {
                map.Time+=Simulation.Step;
                Salvage.SearchStep(w,map,[runner]);
            }
            Check(box.Hidden==0,"search did not reveal cabinet contents");
            foreach(var item in box.Items.Where(i=>i.Key==job.Goal && i.Origin==job.Region).ToArray())
            {
                var claim=new Command("loot",map.Id,runner.BagRevision,"take",Stock:new(Item:item.Id,Box:box.Id,Ver:box.Revision));
                Check(Commands.Apply(w,runner,claim)==null && Commands.Apply(w,runner,claim)!=null,"claim or stale replay");
                cargo.Add(item.Id,item.Qty);
            }
            if(cargo.Values.Sum()>=job.Required)break;
        }
        Check(cargo.Values.Sum()>=job.Required && job.Count==0,"insufficient natural supply or premature delivery");
        var packed=runner.Grid!.Items.Where(i=>i.Key==job.Goal && i.Origin==job.Region).ToDictionary(i=>i.Id,i=>i.Qty);
        Check(packed.Values.Sum()==cargo.Values.Sum(),"pickup changed quantity");
        var paidBefore=w.Players.ToDictionary(k=>k.Key,k=>(k.Value.Wallet,k.Value.Progress.Points,k.Value.Progress.Wins,k.Value.Relations!.Supply));
        w.Disconnect(partner);
        save.Write(w);
        w=save.Read();
        runner=w.Connect("runner",true);
        map=w.Maps[runner.Zone];
        foreach(var (id,qty) in packed)
            Check(runner.Grid!.Items.Single(i=>i.Id==id).Qty==qty && !map.Caches!.Any(b=>b.Items.Any(item=>item.Id==id)),"lost or duplicated cargo");
        Check(!w.Online.Contains(w.Players["partner"].Id) && w.Players["partner"].Accepted.Contains(job.Id),"lost offline acceptance");
        var exit=map.Exits[0];
        runner.X=exit.X;runner.Y=exit.Y;runner.Z=exit.Z;runner.Arriving=false;
        Check(Commands.Apply(w,runner,new("extract",map.Id))==null,"extract refused");
        for(int tick=0;tick<100 && runner.Zone==map.Id;tick++)FieldActions.Step(w,map,runner);
        Check(runner.Zone==0 && runner.LastTrip?.Outcome=="delivered" && w.Jobs!.All(j=>j.Id!=job.Id),"delivery not settled");
        Check(packed.All(k=>runner.Prepared.Any(i=>i.Id==k.Key && i.Qty==k.Value && i.Origin==0)),"returned cargo identity or provenance");
        save.Write(w);
        w=save.Read();
        partner=w.Connect("partner",true);
        Check(Commands.Apply(w,partner,new("base"))==null && Commands.Apply(w,partner,new("accept",job.Id))!=null,"stale job reopened");
        var paid=new[]{w.Players["runner"],partner}.OrderBy(p=>p.Id).ToArray();
        foreach(var p in paid)
        {
            var before=paidBefore[p==partner?"partner":"runner"];
            Check(p.Wallet==before.Wallet+(7L*job.Reward+5)/10 && p.Progress.Points==before.Points+1 &&
                p.Progress.Wins==before.Wins+1 && p.Relations!.Supply==before.Supply+1 && !p.Accepted.Contains(job.Id),"wrong personal settlement");
        }
        observer=w.Players["observer"];
        Check((observer.Wallet,observer.Progress.Points,observer.Progress.Wins,observer.Relations!.Supply)==paidBefore["observer"],"nonparticipant rewarded");
        Console.WriteLine($"PASS district delivery: {job.Goal} x{cargo.Values.Sum()}, IDs {string.Join(",",cargo.Keys)}, reward {job.Reward}, offline partner credited");
    }
}

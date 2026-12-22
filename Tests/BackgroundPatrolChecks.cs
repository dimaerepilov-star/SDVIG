using Sdvig;

public static class BackgroundPatrolChecks
{
    static void Check(bool success,string message)
    {
        if(!success)throw new Exception(message);
    }

    public static void Run()
    {
        var (world,map,player)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(world);
        world.Return(player,false,true);
        int district=map.Id;
        map=world.Maps[district];
        var team=map.Patrols![0];
        Simulation.Tick(world);
        var run=team.Errand;
        Check(run is {Background:true},"No background route: "+team.Outfitter?.RunResult);
        int id=run!.Item,carrier=run.Carrier,box=run.Box;
        var store=team.Outfitter!;
        int wallet=map.Targets.Single(t=>t.Id==carrier).Rival!.Account!.Rubles;
        int reward=store.DeliveryBudget;
        for(int i=0;i<30*300 && team.Errand!=null && !run.Returning;i++)Simulation.Tick(world);
        Check(run.Returning && run.Bag.Items.Single().Id==id && !map.Caches![box-1].Items.Any(i=>i.Id==id),
            "No pickup: "+store.RunResult);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        world=save.File.Read();
        map=world.Maps[district];
        team=map.Patrols![0];
        store=team.Outfitter!;
        Check(team.Errand!.Bag.Items.Single().Id==id && store.DeliveryBudget==reward,"Lost pending settlement");
        var interrupted=save.File.Read();
        interrupted.Connect("a",true);
        var stopped=interrupted.Maps[district];
        var hurt=stopped.Targets.Single(t=>t.Id==carrier);
        hurt.Hp=0;
        Salvage.Retire(interrupted,stopped,hurt);
        Salvage.Retire(interrupted,stopped,hurt);
        var cancelled=stopped.Patrols![0].Outfitter!;
        Check(cancelled.RunResult=="interrupted" && cancelled.Delivery==null && cancelled.DeliveryBudget==reward &&
            hurt.Rival!.Account!.Rubles==wallet && stopped.Caches!.SelectMany(c=>c.Items).Count(i=>i.Id==id)==1,
            "Carrier loss duplicated cargo or paid an unfinished contract");
        player=world.Connect("a",true);
        world.Enter(player,map);
        Simulation.Tick(world);
        Check(store.RunResult=="active","Unexpected settlement on entry");
        world.Return(player,false,true);
        Check(world.Maps[district]==map && store.RefreshAfterRun,"Pending cargo lost on exit");
        for(int i=0;i<30*300 && store.RunResult=="active";i++)Simulation.Tick(world);
        Check(store.RunResult=="delivered" && store.CompletedBy==carrier && store.Delivery?.Id==id &&
            store.DeliveryBudget==0,"No delivery: "+store.RunResult);
        map=world.Maps[district];
        Check(map.Patrols![0].Outfitter==store && map.Targets.Single(t=>t.Id==carrier).Rival!.Account!.Rubles==wallet+reward,
            "Budget or result lost across deferred refresh");
        save.File.Write(world,true);
        world=save.File.Read();
        world.Connect("a",true);
        for(int i=0;i<90;i++)Simulation.Tick(world);
        map=world.Maps[district];
        Check(map.Patrols![0].Errand==null && map.Patrols[0].Outfitter!.Delivery!.Id==id &&
            map.Targets.Single(t=>t.Id==carrier).Rival!.Account!.Rubles==wallet+reward,
            "Replay duplicated the settlement");
    }
}

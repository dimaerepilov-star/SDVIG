using Sdvig;

internal static class DistrictRefreshReconnectChecks
{
    static void Check(bool value,string issue)
    {
        if(!value)throw new Exception(issue);
    }

    public static void Run()
    {
        var (world,map,a)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(world);
        world.Return(a,false,true);
        map=world.Maps[map.Id];
        Simulation.Tick(world);
        Check(map.Patrols![0].Errand is {Background:true},"background route missing");
        world.Enter(a,map);
        var b=world.Connect("partner",true);world.Enter(b,map);
        var cabinet=map.Caches!.First(c=>c.Kind=="cabinet" && c.Items.Count>0);
        var old=cabinet.Items[0];
        var locker=world.Locker!;
        locker.Projects.Add("clinic");
        var keepsake=locker.Create("lamp");locker.Store(keepsake);
        world.Disconnect(a);
        world.Return(b,true);
        long balance=world.Balance;
        int generation=map.Generation;
        Check(map.Patrols[0].Outfitter!.RefreshAfterRun,"reset was not deferred");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);world=save.File.Read();
        world.Connect("partner",true);
        for(int i=0;i<30*300 && world.Maps[map.Id].Generation==generation;i++)Simulation.Tick(world);
        var fresh=world.Maps[map.Id];
        Check(fresh.Generation==generation+1,"offline raider prevented deferred reset");
        var store=fresh.Patrols![0].Outfitter!;
        Check(store.RunResult=="delivered" && !store.RefreshAfterRun,"deferred delivery lost");
        var contents=fresh.Caches!.SelectMany(c=>c.Items).Select(i=>i.Id).ToArray();
        Check(!contents.Contains(old.Id),"stale cabinet contents");
        save.File.Write(world,true);world=save.File.Read();
        a=world.Connect("a",true);
        Check(a.Zone==fresh.Id && world.Maps[a.Zone].Generation==fresh.Generation &&
            contents.SequenceEqual(world.Maps[a.Zone].Caches!.SelectMany(c=>c.Items).Select(i=>i.Id)),"reconnect rerolled district");
        Check(world.Balance==balance && world.Locker!.Projects.Contains("clinic") &&
            world.Locker.Items.Count(i=>i.Id==keepsake.Id)==1,"base changed across reset");
    }
}

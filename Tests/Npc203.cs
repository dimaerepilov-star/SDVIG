using Sdvig;
using System.Text.Json;

internal static class Npc203
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }

    public static void Run(string? legacy=null)
    {
        var (w,m,p)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        int district=m.Id;
        Simulation.Tick(w);
        var team=m.Patrols![0];
        var group=team.History!.GroupId;
        Target[] Members()=>m.Targets.Where(t=>t.Rival?.Team==1).ToArray();
        var ids=Members().Select(t=>t.Rival!.PersistentId).ToArray();
        Check(!ids.Contains(Guid.Empty) && ids.Distinct().Count()==ids.Length,"identity");
        var leader=Members()[0];
        void Frame()
        {
            using var json=JsonDocument.Parse(Messages.Frame(w,m));
            var targets=json.RootElement.GetProperty("targets").EnumerateArray();
            foreach(var t in Members())
                Check(targets.Single(a=>a.GetProperty("id").GetInt32()==t.Id).GetProperty("rival")
                    .GetProperty("persistentId").GetGuid()==t.Rival!.PersistentId,"frame identity");
        }
        Frame();
        using var save=new CampaignChecks.TestWorld();
        if(legacy!=null)
        {
            // The frozen JSON companion is an independent pre-migration snapshot.
            var original=JsonSerializer.Deserialize<World>(File.ReadAllBytes(legacy),new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            string Snapshot(Sector map)=>JsonSerializer.Serialize(new {
                map.Time,map.Patrols![0].History,map.Patrols[0].Errand,map.Patrols[0].Outfitter,
                roster=map.Targets.Where(t=>t.Rival?.Team==1).Select(t=>new {
                    t.Id,t.Hp,t.Condition,t.HeldWeapon,t.Rival!.PersistentId,t.Rival.Account,t.Rival.Supplies,
                    t.Rival.Ammo,t.Rival.Special,t.Rival.Heard,t.Rival.ReportUntil,t.Rival.Suspect})});
            File.Copy(legacy+".sqlite",save.SavePath+".sqlite");
            w=save.File.Read();m=w.Maps[district];team=m.Patrols![0];
            Check(original.WorldId==w.WorldId && Snapshot(original.Maps[district])==Snapshot(m),"legacy state changed on migration");
            group=team.History!.GroupId;
            ids=Members().Select(t=>t.Rival!.PersistentId).ToArray();
            leader=Members()[0];
            p=w.Players.Values.Single();
            Check(!ids.Contains(Guid.Empty) && ids.Distinct().Count()==ids.Length,"legacy identity");
            Frame();
            Console.WriteLine($"legacy world={w.WorldId} group={group} step={w.ShiftTicks} seed={m.Seed}");
        }
        else
        {
            p.X=leader.X-1;p.Z=leader.Z;p.Y=leader.Y-Physics.Eye;p.Arriving=false;
            for(int i=0;i<60 && leader.Rival!.Focus==0;i++)leader.Rival.Update(w,m,leader,[p]);
            Check(leader.Rival!.Focus==p.Id,"direct observation");
            NpcBody.Strike(m,leader,6,3,false);
            leader.Rival.React(m,leader,p,6);
            w.Return(p,false,true);
            Simulation.Tick(w);
        }
        int hp=leader.Hp;
        var listener=Members().First(t=>t.Rival!.Heard!=0);
        double until=listener.Rival!.ReportUntil;
        Check(hp<leader.MaxHp && listener.Rival.Suspect==p.Id,"encounter");
        m=w.Maps[district];team=m.Patrols![0];
        var run=team.Errand!;
        var route=run.RunId;
        var item=m.Caches![run.Box-1].Items.Single(i=>i.Id==run.Item);
        Target Carrier()=>m.Targets.Single(t=>t.Id==run.Carrier);
        int wallet=Carrier().Rival!.Account!.Rubles,reward=team.Outfitter!.DeliveryBudget;
        var weapon=Carrier().HeldWeapon?.Id;
        string Equipment()=>JsonSerializer.Serialize(Members().Select(t=>new {t.HeldWeapon,t.Rival!.Supplies,t.Rival.Account,
            t.Rival.Ammo,t.Rival.Special,t.Rival.ReportUntil,t.Rival.Heard,t.Rival.Evidence,t.Rival.Decision}));
        void Reload()
        {
            var equipment=Equipment();
            save.File.Write(w,run.Returning || legacy!=null);
            w=save.File.Read();m=w.Maps[district];team=m.Patrols![0];
            Check(equipment==Equipment(),"gear, reserves or accounts changed during load");
            Check(team.History!.GroupId==group && Members().Select(t=>t.Rival!.PersistentId).SequenceEqual(ids)
                && Members()[0].Hp==hp && Members()[0].Condition!.Hits==1 && Carrier().HeldWeapon?.Id==weapon,"roster");
            Check(team.Errand?.RunId==route && route!=Guid.Empty,"route");
            run=team.Errand!;
        }
        Reload();
        double time=m.Time,x=Carrier().X,z=Carrier().Z;
        long seq=team.History!.Sequence;
        var frozen=Equipment();
        for(int i=0;i<300;i++)Simulation.Tick(w);
        Check(Equipment()==frozen && m.Time==time && x==Carrier().X && z==Carrier().Z && team.History.Sequence==seq &&
            Members().Single(t=>t.Id==listener.Id).Rival!.ReportUntil==until && until>time,"pause");
        Console.WriteLine("PASS frozen empty server and pending report");
        TakeFirst(save.File.Read(),district);
        Blocked(save.File.Read(),district);
        w.Connect("a",true);
        for(int i=0;i<9000 && team.Errand!=null && !run.Returning;i++)Simulation.Tick(w);
        Check(run.Returning && run.Bag.Items.Single().Id==item.Id && run.Bag.Items.Single().Qty==item.Qty &&
            !m.Caches![run.Box-1].Items.Any(i=>i.Id==item.Id) && (x!=Carrier().X || z!=Carrier().Z),"pickup "+team.Outfitter!.RunResult);
        x=Carrier().X;z=Carrier().Z;
        Check(Members()[0].Hp==hp || Members()[0].Condition!.TreatedHit==1 && Members()[0].Hp==leader.MaxHp,"unexplained healing");
        hp=Members()[0].Hp;
        Reload();
        Check(x==Carrier().X && z==Carrier().Z && run.Bag.Items.Single().Id==item.Id,"in transit");
        p=w.Connect("a",true);w.Enter(p,m);Simulation.Tick(w);
        Check(team.Errand==run && team.History!.Events.Last().Kind=="observed","active transition");
        w.Return(p,false,true);
        for(int i=0;i<9000 && team.Errand!=null;i++)Simulation.Tick(w);
        m=w.Maps[district];team=m.Patrols![0];
        w.Enter(p,m);Simulation.Tick(w);
        var store=team.Outfitter!;
        Check(store.RunResult=="delivered" && store.Delivery?.Id==item.Id && store.Delivery.Qty==item.Qty &&
            store.DeliveryBudget==0 && Carrier().Rival!.Account!.Rubles==wallet+reward,"settlement");
        Check(team.History!.GroupId==group && Members().Select(t=>t.Rival!.PersistentId).SequenceEqual(ids)
            && Members()[0].Hp==hp && Members().All(t=>t.Rival!.ReportUntil==0 && t.Rival.Heard==0),"revisit");
        Frame();
        var events=team.History.Events;
        Console.WriteLine($"Group {group} route {route} item {item.Key} #{item.Id} x{item.Qty} wallet {wallet}+{reward}");
        foreach(string kind in new[]{"planned","search","pickup","delivered"})
            Check(events.Single(e=>e.Kind==kind).RunId==route,kind);
        Check(events.Any(e=>e.Kind=="expired") && events[^1].Kind=="observed","history");
        Salvage.CheckWorld(w);
        foreach(var e in events)Console.WriteLine(JsonSerializer.Serialize(e));
        int Balance()=>Members().Sum(t=>t.Rival!.Account!.Rubles)+team.Outfitter!.Receipts;
        int total=Balance();
        save.File.Write(w,true);
        w=save.File.Read();m=w.Maps[district];team=m.Patrols![0];
        Check(Carrier().Rival!.Account!.Rubles==wallet+reward && Balance()==total,"reloaded payout");
        w.Connect("a",true);
        for(int i=0;i<300;i++)Simulation.Tick(w);
        Console.WriteLine($"After {team.Outfitter!.RunResult} {team.Outfitter.Delivery?.Id} {Carrier().Rival!.Account!.Rubles} receipts={team.Outfitter.Receipts} memories={string.Join(',',Members().Select(t=>t.Rival!.Memory))}");
        Check(team.History!.GroupId==group && team.History.Events.Count(e=>e.Kind=="delivered")==1 &&
            team.Errand==null && team.Outfitter!.Delivery?.Id==item.Id && Balance()==total &&
            Members().All(t=>t.Rival!.ReportUntil==0 && t.Rival.Heard==0 && t.Rival.Memory==0),"post-delivery replay");
        Frame();
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS post-delivery reload, frame identities and expired report");
        BackgroundPatrolChecks.Run();
        Console.WriteLine("PASS npc203");
    }

    static void Blocked(World w,int district)
    {
        w.Connect("a",true);
        var m=w.Maps[district];
        var team=m.Patrols![0];
        var run=team.Errand!;
        for(int i=0;i<9000 && run.Look<2;i++)Simulation.Tick(w);
        Check(run.Look>=2,"did not reach target");
        var box=m.Caches![run.Box-1];
        var t=m.Targets.Single(t=>t.Id==run.Carrier);
        m.Blocks.Add(new((t.X+box.X)/2,(t.Z+box.Z)/2,.3,.3,4));
        Simulation.Tick(w);
        Check(team.Errand==null && team.History!.Events.Last().Kind=="unavailable" &&
            box.Items.Any(i=>i.Id==run.Item) && !run.Returning && team.Outfitter!.Delivery==null,"blocked pickup");
        Console.WriteLine("PASS obstructed during search");
    }

    static void TakeFirst(World w,int district)
    {
        var m=w.Maps[district];
        var team=m.Patrols![0];
        var run=team.Errand!;
        var box=m.Caches![run.Box-1];
        var p=w.Connect("a",true);w.Enter(p,m);
        p.X=run.Approach.X;p.Z=run.Approach.Z;p.Y=box.Y;
        Check(Commands.Apply(w,p,new("search",m.Id,Tile:box.Id))==null,"search");
        for(int i=0;i<600 && !box.Items.Take(box.Visible).Any(f=>f.Id==run.Item);i++)Simulation.Tick(w);
        var take=new Command("loot",m.Id,p.BagRevision,"take",Stock:new(Item:run.Item,Box:box.Id,Ver:box.Revision));
        var error=Commands.Apply(w,p,take);
        Check(error==null && Commands.Apply(w,p,take)!=null,"legal pickup "+error);
        for(int i=0;i<9000 && team.Errand!=null;i++)Simulation.Tick(w);
        Check(team.Outfitter!.RunResult=="interrupted" && team.Outfitter.Delivery==null && team.Outfitter.DeliveryBudget>0 &&
            p.Grid!.Items.Count(i=>i.Id==run.Item)==1 && !run.Returning,"phantom cargo");
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS player first "+team.History!.Events.Last().Kind);
    }
}

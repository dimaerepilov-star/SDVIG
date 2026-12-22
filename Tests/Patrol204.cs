using Sdvig;

internal static class Patrol204
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception(message);
        Console.WriteLine("PASS "+message);
    }

    public static void Run(string? layout=null)
    {
        using var save=new CampaignChecks.TestWorld();
        var file=save.File;
        var (w,m,a)=layout==null?DeliveryChecks.Region(3):Ordinary(file,layout);
        DistrictJobs.Migrate(w);
        var job=w.Jobs!.Single(j=>j.Region==3);
        var b=w.Connect("b",true);
        w.Enter(b,m);
        Check(DistrictJobs.Accept(w,a,job.Id)==null && DistrictJobs.Accept(w,b,job.Id)==null,"both accepted settlement job");
        var original=m.Caches!.ToDictionary(c=>c.Id,c=>c.Items.Select(i=>(i.Id,i.Key,i.Qty)).ToArray());
        Patrol? patrol=null;
        for(int tick=0;tick<30*500 && patrol==null;tick++)
        {
            Simulation.Tick(w);
            patrol=m.Patrols!.SingleOrDefault(g=>g.Errand is {Returning:true} e && e.Bag.Items.Single().Key==job.Goal);
        }
        var run=patrol?.Errand??throw new Exception("No ordinary settlement pickup");
        var item=run.Bag.Items.Single();
        int group=patrol!.Id,area=m.Id,generation=m.Generation,carrier=run.Carrier,box=run.Box;
        var remaining=original[box].Where(i=>i.Id!=item.Id).ToArray();
        Check(remaining.Length>0 && original[box].Contains((item.Id,item.Key,item.Qty)),
            $"ordinary pickup seed={m.Seed} generation={generation} team={group} carrier={carrier} box={box} item={item.Id} {item.Key} x{item.Qty}");
        Target Courier()=>m.Targets.Single(t=>t.Id==carrier);
        var ids=m.Targets.Where(t=>t.Rival?.Team==group).Select(t=>t.Rival!.PersistentId).ToArray();
        var supplies=Courier().Rival!.Supplies?.Items.Select(i=>(i.Id,i.Key,i.Qty,i.Integrity)).ToArray()??[];
        var gear=(Courier().HeldWeapon?.Id,Courier().HeldWeapon?.Integrity,Courier().Hp,Courier().Rival!.Ammo);
        void Verify(string phase)
        {
            Salvage.CheckWorld(w);
            var team=m.Patrols!.Single(g=>g.Id==group);
            var current=team.Errand?.Bag.Items.Single();
            var copies=m.Caches!.SelectMany(c=>c.Items).Count(i=>i.Id==item.Id);
            Check(m.Generation==generation && ids.Length>=2 && ids.All(id=>id!=Guid.Empty) &&
                m.Targets.Where(t=>t.Rival?.Team==group).Select(t=>t.Rival!.PersistentId).SequenceEqual(ids) &&
                gear==(Courier().HeldWeapon?.Id,Courier().HeldWeapon?.Integrity,Courier().Hp,Courier().Rival!.Ammo) &&
                (Courier().Rival!.Supplies?.Items.Select(i=>(i.Id,i.Key,i.Qty,i.Integrity)).ToArray()??[]).SequenceEqual(supplies) &&
                m.Caches!.Single(c=>c.Id==box).Items.Select(i=>(i.Id,i.Key,i.Qty)).SequenceEqual(remaining) &&
                (current!=null ? copies==0 && team.Errand!.Carrier==carrier && current.Id==item.Id && current.Qty==item.Qty :
                    copies==1 && m.Caches!.Any(c=>c.Kind=="left" && c.Items.Any(i=>i.Id==item.Id && i.Qty==item.Qty))) &&
                w.Jobs!.Single(j=>j.Id==job.Id).Count==0 && w.Players.Values.All(p=>p.Grid?.Items.All(i=>i.Id!=item.Id)!=false),
                $"{phase} generation={m.Generation} members={string.Join(",",ids)} remaining={string.Join(",",remaining)} cargo={item.Id} owner={(current!=null?"carrier":"left")} credited=0");
        }
        Verify("both present");
        w.Return(b,false);
        w.Disconnect(a);
        var before=(Courier().X,Courier().Z);
        var time=m.Time;
        for(int i=0;i<60;i++)Simulation.Tick(w);
        Check(w.Online.SetEquals([b.Id]) && b.Zone==0 && m.Time>time && before!=(Courier().X,Courier().Z),
            $"hub active, disconnected player, background movement {before} -> {(Courier().X,Courier().Z)}");
        Verify("background");
        w.Disconnect(b);
        var frozen=(m.Time,Courier().X,Courier().Z,w.ShiftTicks);
        for(int i=0;i<90;i++)Simulation.Tick(w);
        Check(frozen==(m.Time,Courier().X,Courier().Z,w.ShiftTicks),"empty server paused");
        file.Write(w,false);
        w=file.Read();m=w.Maps[area];
        Check(frozen==(m.Time,Courier().X,Courier().Z,w.ShiftTicks),"checkpoint preserved position and time");
        a=w.Connect("a",true);
        Check(a.Zone==area,"return to unfinished settlement");
        Simulation.Tick(w);
        Verify("encounter after load");
        w.Connect("b",true);
        w.Disconnect(a);
        for(int i=0;i<30*400 && m.Patrols!.Single(g=>g.Id==group).Errand!=null;i++)Simulation.Tick(w);
        Check(m.Patrols!.Single(g=>g.Id==group).Errand==null,"background run finished");
        Verify("background handoff");
        w.Connect("a",true);
        w.Return(a,false);
        Check(w.Maps[area].Generation==generation+1,"last return permits normal generation refresh");
    }

    static (World,Sector,Player) Ordinary(WorldFile file,string layout)
    {
        // Use the server's own ordinary layout generator, without exposing test hooks.
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var slot=typeof(WorldFile).GetProperty("SettlementTrial",flags)!;
        var type=slot.PropertyType;
        var trial=type.GetConstructor(flags,null,[typeof(string)],null)!.Invoke([layout]);
        type.GetProperty("Scenario",flags)!.SetValue(trial,"ordinary");
        slot.SetValue(file,trial);
        var w=World.New();
        w.Rules=new(0);
        Yard17.Attach(w,17002);
        typeof(World).GetProperty("SettlementTrial",flags)!.SetValue(w,trial);
        w.SettlementLayoutHash=(string)type.GetProperty("Hash",flags)!.GetValue(trial)!;
        w.Routes.Add(3);
        w.Locker!.Garage.Level=Garage.Required(3);
        DistrictJobs.Migrate(w);
        type.GetMethod("Prepare",flags)!.Invoke(trial,[w]);
        var map=w.Maps.Values.Single(m=>m.Region==3);
        var a=w.Connect("a",true);
        w.Enter(a,map);
        return (w,map,a);
    }
}

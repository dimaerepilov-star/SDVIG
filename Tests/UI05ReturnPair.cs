using System.Text.Json;
using Sdvig;

public static class UI05ReturnPair
{
    static void Check(bool success,string label)
    {
        if(!success)throw new InvalidOperationException("UI05 return pair: "+label);
        Console.WriteLine("PASS UI05 return pair "+label);
    }

    public static void Seed(string dir,int port)
    {
        if(Directory.Exists(dir) || port is <21000 or >48000)throw new ArgumentException("Fresh UI05 return directory and port required.");
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
        DistrictJobs.Migrate(w);
        var l=w.Locker!;
        Player Profile(int index,string name)
        {
            string key=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
            var folder=Directory.CreateDirectory(Path.Combine(dir,index.ToString(),"CampaignProof","Profiles"));
            File.WriteAllText(Path.Combine(folder.FullName,$"127.0.0.1-{port}-{w.WorldId:N}-{index}.txt"),key);
            var p=w.Connect(key,true);p.Name=name;
            Check(p.Id==index && Commands.Apply(w,p,new("base"))==null,"base player="+index);
            return p;
        }
        var a=Profile(1,"Север");var b=Profile(2,"Миша");
        var pack=l.Create("bag20") with {Integrity=78,Dirt=14,Wet=7};
        a.BagItem=pack;a.PackWidth=pack.Type.PackWidth;
        int premium=Goods.Worth(pack)/10;long before=a.Wallet;
        Check(Commands.Apply(w,a,new("storageInsure",pack.Id,a.BagRevision,OperationId:"return-pair-premium"))==null &&
            a.Wallet==before-premium,"insurance id="+pack.Id+" premium="+premium);
        var free=l.Create("plant_motor");
        Check(BaseStorage.TryDeposit(l,a,free,false),"2x2 material id="+free.Id);
        for(int i=0;i<96;i++)
            if(!BaseStorage.TryDeposit(l,a,l.Create("lamp"),false))throw new InvalidOperationException("Cannot fill stash.");
        Check(a.Stash.Sum(i=>i.Width*i.Height)==100 && !BaseStorage.TryDeposit(l,a,new(l.Next,"lamp"),false),"full personal stash 100/100");
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,w.Rules.Difficulty);w.Maps.Add(map.Id,map);
        w.Enter(a,map);w.Enter(b,map);a.Arriving=b.Arriving=false;
        Body.Strike(w,a,100,0);w.Return(a,false,true);
        Check(a.Zone==0 && a.RaidDeath && l.Data05.Pending.ContainsKey(pack.Id) && !l.Returns.ContainsKey(a.Id),
            "owner dead, pending, no early issue");
        var cache=map.Caches!.Single(c=>c.Items.Any(i=>i.Id==pack.Id));
        var dropped=cache.Items.Single(i=>i.Id==pack.Id);
        Check(dropped.Owner==a.Id && b.Grid!.Insert(dropped)==1,"prepared transfer from lost cache to partner");
        cache.Items.Remove(dropped);cache.Discovered=Math.Min(cache.Discovered,cache.Items.Count);cache.Revision++;
        b.Grid!.Sync(b);b.BagRevision++;
        var exit=map.Exits.First(e=>e.Id==1);
        b.X=exit.X;b.Y=exit.Y;b.Z=exit.Z;b.ConfirmExit=true;
        Check(Outing.ExitAt(b,map,true)==exit.Id,"carrier at explicit exit");
        w.Disconnect(a);w.Disconnect(b);
        var file=new WorldFile(Path.Combine(dir,"world.json"));
        file.Write(w,false);
        var copy=file.Read(w.WorldId);
        var carrier=copy.Connect(copy.Players.Single(pair=>pair.Value.Id==2).Key,true);
        Check(carrier.Zone==map.Id && carrier.ConfirmExit && !carrier.Arriving &&
            carrier.Grid!.Items.Single(i=>i.Id==pack.Id).Owner==a.Id &&
            Commands.Apply(copy,carrier,new("extract",map.Id))==null && carrier.Action?.Verb=="exit",
            "reloaded copy accepts explicit extraction without moving");
        File.WriteAllText(Path.Combine(dir,"fixture.json"),JsonSerializer.Serialize(new {
            world=w.WorldId.ToString("N"),zone=map.Id,items=new[]{pack.Id,free.Id},pack=pack.Id,free=free.Id,
            owner=a.Id,carrier=b.Id,money=a.Wallet+b.Wallet,wallet=a.Wallet,premium,mode="return",exit=exit.Id
        }));
        Console.WriteLine($"UI05 return prepared world={w.WorldId:N} tick={w.ShiftTicks} zone={map.Id} pack={pack.Id} free={free.Id} wallet={a.Wallet} rev={a.BagRevision} ver={l.Revision}");
    }

    public static void Restore(string dir)
    {
        var fixturePath=Path.Combine(dir,"fixture.json");
        var fixture=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(fixturePath));
        if(fixture.GetProperty("mode").GetString()!="return")throw new InvalidDataException("Expected return fixture.");
        var target=Path.Combine(dir,"restored");
        if(Directory.Exists(target))throw new IOException("Use a fresh copy for each restore test.");
        int zone=fixture.GetProperty("zone").GetInt32(),pack=fixture.GetProperty("pack").GetInt32(),free=fixture.GetProperty("free").GetInt32();
        var expected=Guid.ParseExact(fixture.GetProperty("world").GetString()!,"N");
        var input=new WorldFile(Path.Combine(dir,"world.json"));
        var w=input.Read(expected);var map=w.Maps[zone];var team=map.Patrols![0];var run=team.Errand!;
        int generation=map.Generation;long originalTick=w.ShiftTicks;
        var store=team.Outfitter!;
        Check(map.RefreshPending && map.Region==1 && run.Background && run.RunId!=Guid.Empty &&
            store.RefreshAfterRun && store.RunResult=="active" && w.Players.Values.All(p=>p.Zone==0) && Routes.Valid(w),
            $"original restored world={expected:N} tick={originalTick} generation={generation} run={run.RunId} item={run.Item}");
        // Negative controls change one in-memory flag at a time, never the source files.
        store.RefreshAfterRun=false;Check(!Routes.Valid(w),"orphan pending flag rejected");store.RefreshAfterRun=true;
        team.Errand=null;Check(!Routes.Valid(w),"missing errand rejected");team.Errand=run;
        run.Background=false;Check(!Routes.Valid(w),"non-background errand rejected");run.Background=true;
        store.RunResult="interrupted";Check(!Routes.Valid(w),"inactive errand rejected");store.RunResult="active";
        Check(Routes.Valid(w),"original errand still valid");
        var a=w.Connect(w.Players.Single(x=>x.Value.Id==1).Key);
        var b=w.Connect(w.Players.Single(x=>x.Value.Id==2).Key);
        var l=w.Locker!;
        void Waiting(string phase)
        {
            Salvage.CheckWorld(w);
            Check(l.Returns[a.Id].Single().Id==pack && l.Data05.Sources[pack].Source=="Напарник" &&
                !l.Data05.Pending.ContainsKey(pack) && !l.Data05.Policies.ContainsKey(pack) &&
                a.Wallet==fixture.GetProperty("wallet").GetInt64() && a.Stash.Sum(i=>i.Width*i.Height)==100,
                phase+" one partner issue, full stash, unchanged wallet");
        }
        Waiting("immediate");
        Check(Commands.Apply(w,b,new("storageClaim",pack,b.BagRevision))!=null &&
            Commands.Apply(w,a,new("storageClaim",pack,a.BagRevision))!=null,"foreign and full claims rejected");
        for(int i=0;i<30*300 && w.Maps[zone].Generation==generation;i++)Simulation.Tick(w);
        var fresh=w.Maps[zone];
        var events=fresh.Patrols![0].History!.Events;
        Check(fresh.Generation==generation+1 && !fresh.RefreshPending && fresh.Patrols[0].Errand==null &&
            fresh.Patrols[0].Outfitter is {RefreshAfterRun:false,RunResult:"delivered",Delivery:{} delivery} &&
            delivery.Id==run.Item && events.Count(e=>e.Kind=="delivered" && e.RunId==run.RunId)==1 &&
            events.Count(e=>e.Kind=="refresh" && e.Generation==fresh.Generation)==1,
            $"original errand settled once tick={w.ShiftTicks} generation={fresh.Generation} result={store.RunResult}");
        Waiting("after refresh");
        Check(Commands.Apply(w,a,new("loot",Rev:a.BagRevision,Text:"transfer",Stock:new(Item:free,Box:-1,Ver:l.Revision)))==null &&
            Commands.Apply(w,a,new("storageClaim",pack,a.BagRevision))==null &&
            Commands.Apply(w,a,new("storageClaim",pack,a.BagRevision))!=null,"one claim after freeing space");
        w.Disconnect(a);w.Disconnect(b);
        Directory.CreateDirectory(target);
        File.Copy(fixturePath,Path.Combine(target,"fixture.json"));
        var file=new WorldFile(Path.Combine(target,"world.json"));file.Write(w,false);
        Audit(target);
        var loaded=file.Read(expected);
        loaded.Connect(loaded.Players.Single(x=>x.Value.Id==1).Key);
        for(int i=0;i<90;i++)Simulation.Tick(loaded);
        var after=loaded.Maps[zone];
        Check(after.Generation==generation+1 && after.Patrols![0].Outfitter?.Delivery?.Id==run.Item &&
            !after.RefreshPending && loaded.Locker!.Returns[1].Count==0 && loaded.Players.Values.Single(p=>p.Id==1).Stash.Count(i=>i.Id==pack)==1,
            "reload and 90 ticks without duplicate refresh, delivery or issue");
        Salvage.CheckWorld(loaded);
    }

    public static void Audit(string dir)
    {
        var fixture=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(dir,"fixture.json")));
        if(fixture.GetProperty("mode").GetString()!="return")throw new InvalidDataException("Expected return fixture.");
        var w=new WorldFile(Path.Combine(dir,"world.json")).Read(Guid.ParseExact(fixture.GetProperty("world").GetString()!,"N"));
        var l=w.Locker!;var d=l.Data05;
        var a=w.Players.Values.Single(p=>p.Id==1);var b=w.Players.Values.Single(p=>p.Id==2);
        int pack=fixture.GetProperty("pack").GetInt32(),free=fixture.GetProperty("free").GetInt32();
        Salvage.CheckWorld(w);
        Check(a.Zone<=0 && b.Zone<=0 && b.LastTrip?.Outcome=="delivered" && !a.RaidDeath && d.CurrentOuting==2,
            "last carrier extracted and outing closed");
        Check(a.Stash.Single(i=>i.Id==pack) is {Key:"bag20",Owner:0,Integrity:78,Dirt:14,Wet:7} &&
            a.Stash.Sum(i=>i.Width*i.Height)==100 && l.Items.Single(i=>i.Id==free).Key=="plant_motor" &&
            !l.Returns.Values.SelectMany(q=>q).Concat(d.Common).Any(i=>i.Id==pack) && !d.Sources.ContainsKey(pack),
            "world uniqueness, owner stash only, no entry left, 2x2 material on warehouse");
        var history=d.History.Where(h=>h.Id==pack).ToArray();
        Check(history.All(h=>h.Owner==a.Id) && history.Select(h=>h.Status).SequenceEqual(new[]{
            "Застраховано","Застраховано","Ожидается завершение вылазки","Возвращено напарником"}) &&
            !d.Pending.ContainsKey(pack) && !d.Policies.ContainsKey(pack) &&
            a.Wallet==fixture.GetProperty("wallet").GetInt64() && a.Wallet+b.Wallet==fixture.GetProperty("money").GetInt64(),
            "policy consumed once, partner return only, balances unchanged");
        // Exercise replay on the in-memory copy only. Do not write to the captured world.
        foreach(var p in new[]{a,b})
        {
            if(p.Zone!=0)Check(Commands.Apply(w,p,new("base"))==null,"return to base in audit copy player="+p.Id);
            Check(Commands.Apply(w,p,new("storageClaim",pack,p.BagRevision))!=null,"claim replay denied player="+p.Id);
        }
        Salvage.CheckWorld(w);
        Check(a.Stash.Count(i=>i.Id==pack)==1 && !d.Policies.ContainsKey(pack),"replay cannot mint or renew");
        Console.WriteLine($"UI05 return audit world={w.WorldId:N} tick={w.ShiftTicks} pack={pack} free={free} owner={a.Id} wallet={a.Wallet} rev={a.BagRevision} ver={l.Revision}");
    }
}

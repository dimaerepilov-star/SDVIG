using Sdvig;

internal static class ApproachChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    static void Yard(World w,int seed)
    {
        var m=w.Maps[w.YardId];
        var plan=Yard17.Route(seed);
        Check(Yard17.Valid(w,seed) && m.Blocks.Any(b=>b.Prop=="drum" && b.D==1.18 &&
            Math.Abs(Math.Abs(b.X-m.StartX)-4.05)<.001 && Math.Abs(m.StartZ-b.Z-19.48)<.001),"yard geometry");
        var p=w.Connect("mechanic",true);
        p.X=plan.Case.X;p.Z=plan.Case.Z;
        var store=w.Home!.Supplies;
        int previous=store.Revision;
        Check(Commands.Apply(w,p,new("supply",Id:plan.Case.Id,Rev:previous))!=null,"retired box opened");
        Check(Commands.Apply(w,p,new("unload",Id:plan.Case.Id,Rev:previous))!=null &&
            store.Revision==previous && !store.Emptied && !store.Open,"retired box emptied");
    }

    static void Entrance(Sector m)
    {
        bool factory=m.Region==4;
        double x=m.StartX-(factory?6:3.55),z=m.StartZ-(factory?6:6.7);
        Check(!m.Blocks.Any(b=>b.Prop is "cabinet" or "kiosk" &&
            Math.Abs(b.X-x)<.01 && Math.Abs(b.Z-z)<.6),"old blocker");
        Check(!m.Caches!.Any(c=>c.Title=="Ящик участка" || c.Kind=="cabinet" && Math.Abs(c.X-x)<.01 && Math.Abs(c.Z-z-.43)<.01 ||
            c.Kind=="loose" && Physics.Distance(c.X,c.Z,m.StartX,m.StartZ)<13),"old sample loot");
        Check(m.Caches!.Any(c=>c.Kind=="cabinet" && c.Items.Count>0 && Physics.Distance(c.X,c.Z,m.StartX,m.StartZ)>15),"all cabinets removed");
    }

    static void Legacy(int seed)
    {
        // Use the classic population code to recreate the original entrance in a v16 slot.
        var w=World.New();Yard17.Attach(w,seed);
        var m=w.Maps[1];
        var a=w.Connect("previous");
        w.Enter(a,m);
        var gate=m.Caches!.Single(b=>b.Title=="Ящик участка");
        var shelf=m.Caches!.Single(b=>b.Kind=="cabinet" && Physics.Distance(m.StartX,m.StartZ,b.X,b.Z)<9);
        var special=m.Caches!.Single(c=>c.Kind=="loose" && c.Items.Single().Key=="airFilter");
        Check(gate.Items.Count>0 && special.Items.Count==1,"v16 fixture");
        var saved=w.Locker!.Create("cloth",2);
        shelf.Items.Add(saved);shelf.Revision++;
        var left=new Cache{Id=m.Caches!.Count+1,Kind="left",Title="Оставленные вещи",X=gate.X,Z=gate.Z,Items=[w.Locker.Create("tape")]};
        m.Caches.Add(left);
        w.Return(a,true);w.Disconnect(a);w.Players.Remove("previous");
        w.Rules=new();
        var stranded=w.Connect("stranded",true);
        w.Enter(stranded,m);
        w.Disconnect(stranded);
        var factory=RegionLayout.Build(w.NextMap++,Routes.Get(4),199434,1);
        w.Maps.Add(factory.Id,factory);
        double x=factory.StartX-6,z=factory.StartZ-6;
        factory.Blocks.Add(new(x,z,1.08,.56,1.93,Prop:"cabinet"));
        factory.Blocks.Add(new(x,z-.55,3,.34,2.36,Prop:"kiosk"));
        var guest=w.Connect("visitor",true);
        w.Enter(guest,factory);
        // Current first-visit code cleans the doorway. Restore the legacy fixtures on disk.
        factory.Blocks.Add(new(x,z,1.08,.56,1.93,Prop:"cabinet"));
        factory.Blocks.Add(new(x,z-.55,3,.34,2.36,Prop:"kiosk"));
        var cabinet=new Cache{Id=factory.Caches!.Count+1,Kind="cabinet",Title="Шкаф",X=x,Z=z+.43,Items=[w.Locker.Create("cloth",2)]};
        factory.Caches.Add(cabinet);
        w.Disconnect(guest);
        w.Version=16;
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var copy=save.File.Read();
        Check(File.ReadAllBytes(save.SavePath+".v16.bak").SequenceEqual(File.ReadAllBytes(save.SavePath)),"original v16 backup");
        Yard17.Attach(copy,seed);
        var serial=copy.Locker!.Next;
        save.File.Write(copy);
        var again=save.File.Read();
        Yard17.Attach(again,seed);
        Check(again.Players["stranded"].Zone==m.Id && again.Jobs!.Any(j=>j.Id==m.Id) &&
            again.Jobs!.Where(j=>j.Id!=m.Id).All(j=>!again.Maps.ContainsKey(j.Id)),"legacy sector retirement");
        Entrance(again.Maps[m.Id]);Entrance(again.Maps[factory.Id]);
        var sites=again.Maps[m.Id].Caches!;
        Check(again.Version==World.CurrentVersion && again.Locker!.Next==serial && sites.Count==m.Caches.Count &&
            sites[shelf.Id-1].Kind=="left" && sites[shelf.Id-1].Items.Count(i=>i.Id==saved.Id)==1 &&
            sites[left.Id-1].Items.Single().Id==left.Items.Single().Id &&
            sites[gate.Id-1].Items.Count==0 && sites[special.Id-1].Items.Count==0 &&
            again.Maps[factory.Id].Caches![cabinet.Id-1].Items.Count==0,"v16 duplicated or lost deposits");
        Yard(again,seed);
    }

    public static void CheckAll()
    {
        int count=0;
        foreach(int seed in new[]{Yard17.East,Yard17.West})
        {
            Legacy(seed);
            for(int i=0;i<8;i++)
            {
                var w=World.New();w.Rules=new(i%3);Yard17.Attach(w,seed);
                Yard(w,seed);
                var p=w.Players["mechanic"];
                foreach(int id in new[]{1,2,3})
                {
                    var m=Sector.Generate(id,w.Maps[id].Goal,7330+i*59+id+seed);
                    w.Maps[id]=m;
                    Salvage.PrepareSite(m,false);
                    w.Enter(p,m);
                    Entrance(m);
                    foreach(var key in new[]{"powerCell","airFilter","seal"})
                        Check(m.Caches!.Any(c=>c.Kind is "cabinet" or "case" && c.Items.Any(l=>l.Key==key)),$"{m.Goal} {m.Seed} missing {key}");
                    w.Return(p,true);
                    count++;
                }
                var regional=RegionLayout.Build(w.NextMap++,Routes.Get(4),9987+i,i%3);
                w.Maps.Add(regional.Id,regional);
                w.Enter(p,regional);Entrance(regional);count++;
            }
        }
        Console.WriteLine($"      Clear entries: {count} visits, both gates and v16 saves, deposits retained");
    }
}

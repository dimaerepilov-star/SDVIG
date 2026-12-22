using Sdvig;

internal static partial class LootChecks
{
    // Only the test runner can create fixtures. The shipped server accepts no debug commands.
    public static void CareWorld(string root,int port,bool trade=false,bool survey=false,bool rangePair=false,string flight="",string field="",bool quiet=false)
    {
        if(Directory.Exists(root) || File.Exists(root) || port is <21000 or >48000)throw new IOException("Fresh test path needed.");
        var w=TestShift();w.Rules=new();
        Directory.CreateDirectory(root);
        var profiles=Path.Combine(root,"..","CampaignProof","Profiles");
        Directory.CreateDirectory(profiles);
        Player Guest(int index,string name)
        {
            string key=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
            File.WriteAllText(Path.Combine(profiles,$"127.0.0.1-{port}-{w.WorldId:N}-{index}.txt"),key);
            var user=w.Connect(key,true);user.Name=name;
            if(rangePair)
            {
                Ok(w,user,new("base"));
                var demo=w.Locker!.Create("ks-m",parts:Armory.Starter(),loaded:11);
                user.Stash.Add(demo);
                Ok(w,user,Private(w,user,"wear",demo.Id));
                user.Prepared.Add(w.Locker.Create("ammo2",11));
            }
            if(!trade)Ok(w,user,new("travel",1));
            return user;
        }
        var a=Guest(1,"Север");
        if(rangePair)
        {
            var partner=Guest(2,"Миша");
            a.Z-=7;
            partner.X=a.X-.36;
            partner.Z=a.Z-2.28;
            partner.Yaw=1.37;
            w.Disconnect(partner);
        }
        else if(trade)
        {
            a.Wallet=720000;
            // Repeatable long-distance navigation test. Normal survey worlds keep their patrols.
            if(quiet)
            {
                if(!survey)w.Locker!.Garage.Level=Garage.Required(3); // Crossing earns the driver credit in play.
                foreach(var route in Routes.All)
                {
                    var area=RegionLayout.Build(w.NextMap++,route,19200+route.Id);
                    area.Targets.Clear();
                    w.Maps.Add(area.Id,area);
                }
            }
            w.Locker!.Store(w.Locker.Create("bag30"));
            if(survey)
            {
                foreach(var r in Routes.All)w.Routes.Add(r.Id);
                w.Locker.Garage.Level=Garage.Required(8);
                a.BagItem=w.Locker.Create("bag30");a.PackWidth=6;
                a.Prepared.Add(w.Locker.Create("plant_pliers") with {Col=3,Row=3});
            }
            foreach(string key in new[]{"plant_pliers","plant_notebook","plant_measuring","plant_grease","plant_chain","plant_fuelCan","plant_meter"})
                a.Stash.Add(w.Locker!.Create(key));
        }
        else
        {
        var b=Guest(2,"Миша");
        b.VestItem=w.Locker!.Create("coat32");b.Helmet=w.Locker.Create("helm25");
        a.Wallet=160000;
        a.Z-=7;b.X=a.X+.55;b.Z=a.Z-2.02;b.Yaw=Math.PI-.26;
        a.Body!.Zones=[100,82,74,100,58,18,93];
        a.Body.Bleeding=6;a.Health=41;
        w.Disconnect(b);
        }
        if(field!="")
        {
            Ok(w,a,new("base"));
            if(field=="kit")
            {
                var store=w.Locker!;
                var district=RegionLayout.Build(w.NextMap++,Routes.Get(1),19932,1);
                w.Maps.Add(district.Id,district);
                a.BagItem=store.Create("bag30");a.PackWidth=6;
                a.VestItem=store.Create("coat11") with {Integrity=66};
                Ok(w,a,new("travel",1));
                var gate=district.Exits[0];
                a.X=gate.X;a.Z=gate.Z+7;a.Y=0;a.Yaw=0;
                if(!district.Paths.Free(new(a.X,a.Z)) || !district.Paths.Clear(new(a.X,a.Z),new(gate.X,gate.Z)))
                    throw new InvalidOperationException("test path blocked");
                var sample=new Cache{Id=district.Caches!.Count+1,Kind="pack",Title="Снаряжение",X=a.X+1.6,Z=a.Z,Items=[
                    store.Create("ks-m",parts:Armory.Starter(),loaded:6) with {Integrity=76},
                    store.Create("coat23") with {Integrity=87},store.Create("helm24") with {Integrity=79}]};
                district.Caches.Add(sample);
            }
            else
            {
                Ok(w,a,new("deploy",3));
                if(field=="solo")Body.Strike(w,a,100,2);
            }
        }
        if(flight!="")
        {
            var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),AirDropChecks.Seed(false,true,18100),2);
            w.Maps.Add(m.Id,m);
            if(flight is "view" or "loot")
            {
                Ok(w,a,new("base"));
                Ok(w,a,new("loot",0,a.BagRevision,"airOrder",Stock:new(Box:-1,Slot:1)));
                Ok(w,a,new("travel",1));
                a.Arriving=false;
                for(int i=0;i<665 && m.Air==null;i++)Simulation.Tick(w);
                var drop=m.Air??throw new Exception("Test flight missing");
                // Resume a real in-progress flight with the test observer in a clearing.
                if(flight=="loot")
                {
                    for(int i=0;i<30*18 && drop.Box==0;i++)Simulation.Tick(w);
                    if(drop.Box==0)throw new Exception("Test drop did not land");
                }
                double distance=flight=="loot"?2:17;
                for(int i=0;i<32;i++)
                {
                    var pos=drop.Site.Offset(distance*Math.Sin(Math.Tau*i/32),distance*Math.Cos(Math.Tau*i/32));
                    if(!m.Paths.Free(pos) || !m.Paths.Clear(pos,drop.Site))continue;
                    a.X=pos.X;a.Z=pos.Z;a.Y=m.Paths.Ground(pos);a.Arriving=true;
                    break;
                }
                if(!a.Arriving)throw new Exception("No clear view");
            }
        }
        w.Disconnect(a);
        var file=new WorldFile(Path.Combine(root,"world.json"));
        file.Write(w,false);
        file.Read();
    }

    public static void ProofWorld(string scenario,string root)
    {
        if(Directory.Exists(root) || File.Exists(root))throw new IOException("Use a fresh test directory.");
        var w=TestShift();
        var factory=w.Maps.Values.Single(m=>m.Goal=="sorting");
        switch(scenario)
        {
            case "inventory":
                factory.Drops.Add(new Drop(8001,factory.StartX,factory.StartZ,24));
                break;
            case "parts":
                var locker=w.Locker!;
                var kit=Armory.Starter();
                locker.Store(locker.Create(kit[0].Kind,parts:kit,loaded:4));
                foreach(var key in new[]{"ammo","horizon","range","airFilter","seal","ridge","powerCell"})
                    locker.Store(locker.Create(key));
                foreach(var kind in PlantGoods.List)w.Locker!.Store(w.Locker.Create(kind.Key));
                break;
            case "work":
                foreach(var key in new[]{"lamp","bolts","nails","tape","wire","fuse","cloth","seal"})
                    for(int i=0;i<5;i++)w.Locker!.Store(w.Locker.Create(key,Goods.ByKey[key].Cap));
                break;
            case "clothes":
                w.Rules=new();
                foreach(string key in new[]{"coat23","helm24","defib","splint","bandage","coat11","helm15"})
                    w.Locker!.Store(w.Locker.Create(key) with {Integrity=key=="coat23"?64:100});
                break;
            case "patrol":
                w.Rules=new();
                var contact=w.Maps.Values.Single(m=>m.Goal=="drone");
                w.Maps[contact.Id]=Sector.Generate(contact.Id,"drone",17003);
                break;
            case "survey":
                foreach(var r in Routes.All)w.Routes.Add(r.Id);
                break;
            default:throw new ArgumentException("Unknown test world.");
        }
        Directory.CreateDirectory(root);
        var file=new WorldFile(Path.Combine(root,"world.json"));
        file.Write(w,false);
        file.Read();
    }
}

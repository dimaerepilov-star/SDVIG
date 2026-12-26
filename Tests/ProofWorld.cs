using Sdvig;

internal static partial class LootChecks
{
    // Only the starting observation point is selected by this fixture. Use a standard
    // district, ordinary travel, the issued weapon and an untouched NPC on patrol.
    public static void UI03HitWorld(string root,int port)
    {
        if(Directory.Exists(root) || File.Exists(root) || port is <21000 or >48000)throw new IOException("Fresh test path needed.");
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),19932,1);
        w.Maps.Add(map.Id,map);
        string key=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
        var player=w.Connect(key,true);
        Ok(w,player,new("base"));
        Ok(w,player,new("travel",1));
        foreach(var npc in map.Targets.Where(t=>t.Hp>0 && t.Rival is {Team:>0}))
        for(int i=0;i<16;i++)
        {
            double angle=i*Math.PI/8;
            double x=npc.X+Math.Cos(angle)*6,z=npc.Z+Math.Sin(angle)*6;
            if(!map.Paths.Free(new(x,z)) || !map.Paths.Clear(new(x,z),new(npc.X,npc.Z)) ||
                map.Targets.Any(t=>t!=npc && t.Hp>0 && Physics.Distance(x,z,t.X,t.Z)<5.5))continue;
            double y=map.Paths.Ground(new(x,z)),eye=y+Physics.Eye;
            if(Physics.Wall(map,x,eye,z,npc.X-x,npc.Y-eye,npc.Z-z,1)<1)continue;
            player.X=x;player.Y=y;player.Z=z;player.Yaw=Math.Atan2(npc.X-x,z-npc.Z);player.Stop();
            Directory.CreateDirectory(root);
            var profiles=Directory.CreateDirectory(Path.Combine(root,"..","CampaignProof","Profiles"));
            File.WriteAllText(Path.Combine(profiles.FullName,$"127.0.0.1-{port}-{w.WorldId:N}-1.txt"),key);
            Console.WriteLine($"UI03 hit seed={map.Seed} district={map.Id} actor={player.Id} target={npc.Id} hp={npc.Hp} x={x} z={z}");
            w.Disconnect(player);
            var file=new WorldFile(Path.Combine(root,"world.json"));
            file.Write(w,false);
            file.Read();
            return;
        }
        throw new InvalidDataException("No unobstructed observation point near a live patrol.");
    }
    // The district campaign disables legacy production lines. Keep this proof on an
    // isolated, ordinary sorting contract where both actions exist on the server.
    public static void UI03WheelWorld(string root,int port)
    {
        if(Directory.Exists(root) || File.Exists(root) || port is <21000 or >48000)throw new IOException("Fresh test path needed.");
        var w=TestShift();
        string key=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
        var player=w.Connect(key,true);
        Ok(w,player,new("base"));
        Ok(w,player,new("deploy",3));
        var map=w.Maps[3];
        var bins=map.Caches??throw new InvalidDataException("Missing sorting caches.");
        foreach(var line in map.Lines.Where(l=>!l.Ready && !l.Running))
        foreach(double dz in new[]{2d,1.7,1.45,2.2,1.3})
        foreach(double dx in new[]{0d,.4,-.4,.8,-.8,1.2,-1.2})
        {
            player.X=line.X+dx;player.Z=line.Z+dz;player.Y=0;player.Yaw=0;player.Stop();
            if(!line.Near(map,player) || map.NearGate(player)!=null || !map.Paths.Free(new(player.X,player.Z)) ||
                Inventory.Nearest(map,player)!=null)continue;
            // Another nearby cache is fine. The fixture pack only needs to win the
            // server's closest-object selection at this approach.
            double bx=player.X+.25,bz=player.Z;
            if(!Outing.Near(player,map,bx,0,bz,.3) || bins.Any(b=>b.Items.Count>0 &&
                Math.Pow(b.X-player.X,2)+Math.Pow(b.Z-player.Z,2)<=.25*.25))continue;
            var box=new Cache{Id=bins.Count+1,Kind="pack",Title="Сумка у линии",X=bx,Z=bz,
                Items=[w.Locker!.Create("lamp")]};
            bins.Add(box);
            if(FieldActions.Prompt(w,map,player) is not {Verb:"search"} prompt || prompt.Id!=box.Id)
                throw new InvalidDataException("Missing simultaneous search and line action.");
            Directory.CreateDirectory(root);
            var profiles=Directory.CreateDirectory(Path.Combine(root,"..","CampaignProof","Profiles"));
            File.WriteAllText(Path.Combine(profiles.FullName,$"127.0.0.1-{port}-{w.WorldId:N}-1.txt"),key);
            Console.WriteLine($"UI03 wheel seed={map.Seed} line={line.Id} box={box.Id} actor={player.Id}");
            w.Disconnect(player);
            var file=new WorldFile(Path.Combine(root,"world.json"));
            file.Write(w,false);
            file.Read();
            return;
        }
        throw new InvalidDataException("No free southern approach to a sorting console.");
    }
    // Only the test runner can create fixtures. The shipped server accepts no debug commands.
    public static void CareWorld(string root,int port,bool trade=false,bool survey=false,bool rangePair=false,string flight="",string field="",bool quiet=false,string ui03="")
    {
        if(Directory.Exists(root) || File.Exists(root) || port is <21000 or >48000)throw new IOException("Fresh test path needed.");
        var w=TestShift();w.Rules=new();
        bool kit03=field=="kit03";
        if(kit03)DistrictJobs.Migrate(w);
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
            if(!trade && !kit03)Ok(w,user,new("travel",1));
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
        else if(!kit03)
        {
        var b=Guest(2,"Миша");
        b.VestItem=w.Locker!.Create("coat32");b.Helmet=w.Locker.Create("helm25");
        a.Wallet=160000;
        a.Z-=7;b.X=a.X+.55;b.Z=a.Z-2.02;b.Yaw=Math.PI-.26;
        if(ui03 is "29" or "299" or "30" or "301" or "31" or "wall" or "exit")
        {
            var map=w.Maps[a.Zone];
            b.X=a.X=map.StartX;b.Z=map.StartZ;
            if(ui03=="wall")
            {
                b.X-=6;a.X-=12;
                b.Z=a.Z=map.StartZ-3;
            }
            else if(ui03=="exit")
            {
                var gate=map.Exits.Single(e=>e.Id==4);
                var previous=map.District!.Trails[4].Nodes[1];
                double length=Math.Sqrt(Math.Pow(previous.X-gate.X,2)+Math.Pow(previous.Z-gate.Z,2));
                b.X=gate.X+4*(previous.X-gate.X)/length;
                b.Z=gate.Z+4*(previous.Z-gate.Z)/length;
                b.Body!.Zones[5]=24;b.Body.Bleeding=6;b.Health=95;
            }
            else a.Z=map.StartZ-int.Parse(ui03)/(ui03.Length==3?10d:1d);
            if(!map.Paths.Free(new(a.X,a.Z)) || !map.Paths.Free(new(b.X,b.Z)))
                throw new InvalidOperationException("UI03 endpoint blocked "+ui03);
        }
        else
        {
            a.Body!.Zones=[100,82,74,100,58,18,93];
            a.Body.Bleeding=6;a.Health=41;
            if(ui03 is "revive" or "nodefib" or "repeat")
            {
                // Let the live server resolve bleeding after both profiles connect.
                a.Health=16;
                a.Body.Revived=ui03=="repeat";
                if(ui03!="nodefib")
                {
                    if(b.Grid!.Add(w.Locker!,"defib",1)!=1)throw new InvalidOperationException("No space for test defibrillator");
                    b.Grid.Sync(b);
                }
            }
            else if(ui03 is "limb" or "control")
            {
                b.Body!.Zones[3]=0;b.Body.Zones[2]=52;b.Health=76;
                if(ui03=="limb"){a.Body.Zones[4]=0;a.Body.Zones[1]=37;}
            }
            else if(ui03=="empty")
            {
                var bag=b.Grid!;
                foreach(string key in new[]{"bandage","aid"})if(bag.Total(key)>0)bag.Consume(key,bag.Total(key));
                bag.Sync(b);
            }
            else if(ui03!="")b.Career.Totals[2]=new[]{0,2,6,12}[int.Parse(ui03)];
        }
        w.Disconnect(b);
        }
        if(field!="")
        {
            Ok(w,a,new("base"));
            if(field=="kit" || kit03)
            {
                var store=w.Locker!;
                if(kit03)
                {
                    foreach(var job in w.Jobs!)Ok(w,a,new("accept",job.Id));
                    Ok(w,a,new("loot",Rev:a.BagRevision,Text:"join",Stock:new(Box:-1,Slot:2,Other:a.Relations!.Seats[2].Stage)));
                }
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
                    store.Create("ks-m",parts:Armory.Starter(),loaded:6) with {Integrity=76}]};
                if(kit03)
                {

                    foreach(var key in new[]{"nails","tape","cloth","fuse","fuse"})sample.Items.Add(store.Create(key));
                }
                else
                {
                    sample.Items.Add(store.Create("coat23") with {Integrity=87});
                    sample.Items.Add(store.Create("helm24") with {Integrity=79});
                }
                district.Caches.Add(sample);
                if(kit03)district.Caches.Add(new Cache{Id=district.Caches.Count+1,Kind="loose",Title="Лампочка",
                    X=a.X+1.85,Z=a.Z,Items=[store.Create("lamp")]});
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

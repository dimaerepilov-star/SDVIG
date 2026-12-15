using System.Text.Json;
using Sdvig;

internal static class YardChecks
{
    public static void Test()
    {
        var directory = Directory.CreateTempSubdirectory("sdvig-yard-checks-");
        var yardPath = Path.Combine(directory.FullName, "yard.json");
        var standardPath = Path.Combine(directory.FullName, "standard.json");
        var westPath = Path.Combine(directory.FullName, "yard-west.json");
        try
        {
            var yardFile = new WorldFile(yardPath, yardMode: true);
            var standardFile = new WorldFile(standardPath);
            var world = yardFile.Read();
            var standard = standardFile.Read();
            var round = world.Yard!;
            var map = world.Maps[Yard17.Id];
            Check(round.Round == 1 && round.Owners.SequenceEqual([0, 0, 0]) &&
                standard.Yard == null && !standard.Maps.ContainsKey(Yard17.Id), "Fresh worlds use different modes");

            var filled = Yard17.Create();
            var team = Enumerable.Range(1, 4).Select(id => filled.Connect("vest-check-" + id)).ToArray();
            filled.Disconnect(team[1]);
            var replacement = filled.Connect("vest-check-5");
            Check(replacement.Vest == team[1].Vest &&
                filled.Players.Values.Where(p => filled.Online.Contains(p.Id)).Select(p => p.Vest).Distinct().Count() == 4,
                "Fifth profile must reuse only the vacant vest, even if preferred colour is occupied");

            var first = world.Connect("yard-check-first");
            var second = world.Connect("yard-check-second");
            Check(first.Zone == Yard17.Id && second.Zone == Yard17.Id && (first.X, first.Z) == (map.StartX, map.StartZ),
                "Both players enter the yard at the south gate");
            Check(first.Outfit is {Jacket:true,Backpack:true} && second.Outfit is {Jacket:true,Backpack:true},
                "Each worker starts with a coat and a backpack");
            Apply(world,first,new("jacket",Id:0));
            Apply(world,first,new("jacket",Id:0));
            Apply(world,second,new("bag",Id:0));
            Check(Commands.Apply(world,first,new("bag",Id:-1))!=null &&
                Commands.Apply(world,second,new("jacket",Id:2))!=null &&
                first.Outfit is {Jacket:false,Backpack:true} && second.Outfit is {Jacket:true,Backpack:false},
                "Clothing is per player, idempotent and rejects invalid flags");
            var classic = standard.Connect("yard-check-classic");
            Check(classic.Outfit==null && Commands.Apply(standard,classic,new("jacket",Id:1))!=null &&
                Commands.Apply(standard,classic,new("bag",Id:1))!=null, "Yard clothing cannot change a classic profile");
            standard.Disconnect(classic);
            var gate = new Command("inspect", Id: 1, Rev: 1);
            var depot = new Command("inspect", Id: 2, Rev: 1);
            var platform = new Command("inspect", Id: 3, Rev: 1);
            var next = new Command("nextRound", Rev: 1);
            Check(Commands.Apply(world, first, gate) != null && Commands.Apply(world, second, next) != null,
                "Inspection at spawn and an incomplete round must be rejected");

            var supply = new Command("supply", Id:Yard17.EastPlan.Case.Id, Rev:0);
            Check(Commands.Apply(world,first,supply)!=null && !round.Supplies.Open, "Cannot open the service case from spawn");
            Apply(world,first,new("foreman",Id:1));
            Apply(world,second,new("foreman",Id:0));
            Walk(world,first,67.1,72.55);
            Walk(world,second,66.45,72.9);
            Check(Commands.Apply(world,first,supply with {Id=11})!=null, "Unknown container rejected");
            var expected = (round.Supplies.Lamps,round.Supplies.Bolts);
            Apply(world,first,supply);
            Check(round.Supplies.Open && Commands.Apply(world,second,supply)!=null && round.Supplies.Open,
                "Two clients cannot reverse the same lid change");
            Apply(world,second,supply with {Rev=1});
            Check(!round.Supplies.Open && round.Supplies.Revision==2, "Partner can close the lid");
            Apply(world,first,supply with {Rev=2});
            Check(round.Owners.All(i=>i==0),"Looking inside is separate from the three inspections");
            Walk(world,second,70.8,75.26);
            Walk(world,first,70,74);
            Walk(world, first, 70, 60.9);
            Apply(world, first, gate);
            Check(Commands.Apply(world, first, gate) != null && Commands.Apply(world, second, gate) != null,
                "Duplicate inspection from either player must be rejected");

            // Turn at the loading apron to avoid the container pallets and the truck.
            Walk(world, second, second.X, 75.26);
            Walk(world, second, 86, 75.26);
            Walk(world, second, 86, 62.94);
            Apply(world, second, depot);

            // Reach the same X/Z as the upper mark along the ground from the west.
            Walk(world, first, 72.5, 60.9);
            Walk(world, first, 72.5, 51.1);
            Walk(world, first, 76.12, 51.1);
            Check(Math.Abs(first.Y) < .01 && Commands.Apply(world, first, platform) != null && round.Owners[2] == 0,
                "The platform cannot be inspected from directly underneath");

            Walk(world, first, 72.5, 51.1);
            Walk(world, first, 72.5, 57.65);
            Walk(world, first, 76.12, 57.65);
            Walk(world, first, 76.12, 54);
            Check(first.Y is > 1 and < 2, "Walking on the staircase must raise the server-side position");
            Walk(world, first, 76.12, 51.1);
            Check(Math.Abs(first.Y - Yard17.EastPlan.Points[2].Y) < .01, "Staircase must lead to the upper deck");
            Apply(world, first, platform);

            using (var frame = JsonDocument.Parse(Messages.Frame(world, map)))
            {
                var yard = frame.RootElement.GetProperty("yard");
                var store = yard.GetProperty("supply");
                Check(store.GetProperty("open").GetBoolean() && store.GetProperty("revision").GetInt32()==3 &&
                    (store.GetProperty("lamps").GetInt32(),store.GetProperty("bolts").GetInt32())==expected &&
                store.GetProperty("wire").GetInt32()==1 && store.GetProperty("by").GetInt32()==first.Id,
                "The network frame carries actual supply counts and the person opening the lid");
                var outfits = frame.RootElement.GetProperty("players").EnumerateArray().ToDictionary(
                    p=>p.GetProperty("id").GetInt32(),p=>(p.GetProperty("jacket").GetBoolean(),p.GetProperty("backpack").GetBoolean()));
                Check(outfits[first.Id]==(false,true) && outfits[second.Id]==(true,false),
                    "Snapshots show the right outfit to both players");
                Check(yard.GetProperty("round").GetInt32() == 1 &&
                    yard.GetProperty("points").EnumerateArray().Select(p => p.GetProperty("by").GetInt32())
                        .SequenceEqual([first.Id, second.Id, first.Id]), "The shared frame must attribute all three marks");
            }

            Check(Commands.Apply(world, second, next with { Rev = 0 }) != null && round.Round == 1,
                "A completed round must reject a stale advance");
            Apply(world, second, next);
            Check(round.Round == 2 && round.Owners.All(id => id == 0) &&
                Commands.Apply(world, second, next) != null && Commands.Apply(world, second, depot) != null &&
                round.Owners[1] == 0, "Round advance must clear progress and reject commands from the previous round");
            Apply(world, second, depot with { Rev = 2 });

            yardFile.Write(world);
            standardFile.Write(standard);
            RejectMode(new WorldFile(yardPath));
            RejectMode(new WorldFile(yardPath,true,Yard17.West));
            CheckWest(westPath);
            RejectMode(new WorldFile(standardPath, yardMode: true));
            var resumed = yardFile.Read();
            Check(standardFile.Read().WorldId == standard.WorldId && resumed.WorldId == world.WorldId &&
                resumed.Yard is { Round: 2 } restoredRound && restoredRound.Owners.SequenceEqual([0, second.Id, 0]),
                "Reading in the matching mode restores the world and the shared round");
            var reconnected = resumed.Connect("yard-check-first");
            var partner = resumed.Connect("yard-check-second");
            Check(resumed.Yard!.Supplies is {Open:true,Revision:3} &&
                (resumed.Yard.Supplies.Lamps,resumed.Yard.Supplies.Bolts)==expected &&
                reconnected.Outfit!.Foreman && !partner.Outfit!.Foreman,
                "Body, contents and open lid persist through a new round and process restart");
            Check(reconnected.Outfit is {Jacket:false,Backpack:true} && partner.Outfit is {Jacket:true,Backpack:false},
                "The next inspection and server restart preserve individual outfits");
            // Version 0.2 has no outfit field. Write that shape into the temporary fixture.
            second.Outfit=null;
            yardFile.Write(world);
            var legacy=yardFile.Read();
            var oldPlayer=legacy.Connect("yard-check-second");
            Check(oldPlayer.Outfit is {Jacket:true,Backpack:true} && oldPlayer.Id==second.Id &&
                legacy.Yard!.Owners[1]==second.Id && (oldPlayer.X,oldPlayer.Z)==(second.X,second.Z),
                "Existing yard saves receive clothing without resetting their location or shared marks");
            Check(reconnected.Id == first.Id && (reconnected.X, reconnected.Y, reconnected.Z) == (first.X, first.Y, first.Z) &&
                partner.Id == second.Id && (partner.X, partner.Y, partner.Z) == (second.X, second.Y, second.Z),
                "Reconnecting must restore both identities and positions, including the upper deck");
            Walk(resumed, reconnected, 76.12, 54);
            Check(reconnected.Y is > 1 and < 2, "The same stairs must allow descent");
            Walk(resumed, reconnected, 76.12, 58);
            Check(Math.Abs(reconnected.Y) < .01, "Descending must return the player to the ground");

            // A human can turn early or late and still take either side of the steps.
            foreach (var (x,z) in new[] { (75.92,57.56), (76.43,56.67) })
            {
                Walk(resumed, reconnected, 76.12, z);
                Walk(resumed, reconnected, 70, z);
                Walk(resumed, reconnected, x, z);
                Walk(resumed, reconnected, x, 51.1);
                Check(Math.Abs(reconnected.Y-Yard17.EastPlan.Points[2].Y)<.01, "Clear approach on both sides of the flight");
                Walk(resumed, reconnected, x, z);
                Check(Math.Abs(reconnected.Y)<.01, "Return on either side of the stairs");
            }
        }
        finally
        {
            File.Delete(yardPath);
            File.Delete(yardPath + ".tmp");
            File.Delete(standardPath);
            File.Delete(standardPath + ".tmp");
            File.Delete(westPath);
            File.Delete(westPath + ".tmp");
            directory.Delete();
        }
    }

    public static void Sorting()
    {
        var temp=Directory.CreateTempSubdirectory("sdvig-orders-");
        try
        {
            foreach(int seed in new[]{Yard17.East,Yard17.West})
                RunOrder(Path.Combine(temp.FullName,seed+".json"),seed);
            // The same layout generator and hint must work in the offline Windows player.
            for(int i=1;i<=500;i++)
            {
                var job=FactoryOrder.Create(i,new Random(i));
                Check(job.Valid(id=>id==0),"Fresh grid is unsolvable");
                foreach(var line in job.lines)
                {
                    int turns=0;
                    while(!line.Trace().Ready && turns++<50)
                    {
                        var hint=ConveyorGrid.Hint(line.inlet,line.cells);
                        Check(hint.Tile>=0 && hint.Turns>0,"Hint cannot advance");
                        line.cells[hint.Tile]=ConveyorGrid.Rotate(line.cells[hint.Tile]);
                    }
                    Check(line.Trace().Ready,"Hint did not finish");
                }
            }
        }
        finally { temp.Delete(true); }
    }

    static void RunOrder(string path,int seed)
    {
        var storage=new WorldFile(path,true,seed);
        var w=storage.Read();
        var map=w.Maps[Yard17.Id];
        var field=w.Connect("yard-runner");
        var desk=w.Connect("yard-dispatch");
        var order=w.Yard!.Order!;
        int side=seed==Yard17.West?-1:1;
        void Go(double x,double z) => Walk(w,field,map.StartX+x*side,map.StartZ-z);
        void Fail(Player p,Command cmd) => Check(Commands.Apply(w,p,cmd)!=null,"Invalid "+cmd.Type+" accepted");
        Command Turn(int id)
        {
            var l=order.lines[id-1];
            int t=ConveyorGrid.Hint(l.inlet,l.cells).Tile;
            return new("lineTurn",Id:order.number,Line:id,Tile:t,Rev:l.revisions[t]);
        }
        void Tune(Player p,int id)
        {
            for(int i=0;i<50 && !order.lines[id-1].Ready;i++)Apply(w,p,Turn(id));
            Check(order.lines[id-1].Ready && order.lines[id-1].tunedBy==p.Id,"Missing control room credit");
        }
        Command Start(int id) => new("lineStart",Id:order.number,Line:id);
        Check(Yard17.Station(map,field)==0 && Yard17.Station(map,desk)==0,"Operator pads");
        Fail(desk,new("newOrder",Id:1));
        Fail(field,new("lineTurn",Id:1,Tile:16,Line:1));
        Fail(field,new("lineTurn",Id:1,Tile:0,Line:4));
        var same=Turn(1);
        Apply(w,desk,same);
        Fail(field,same);
        Check(order.lines[0].revisions[same.Tile]==1,"Stale click changed a tile");
        Go(0,10);
        Fail(field,Turn(2));
        Fail(field,Start(1));
        Tune(desk,1);
        Fail(desk,Start(1));
        Go(0,21.04); Go(-5.95,21.04);
        Check(Yard17.Station(map,field)==1,"Outdoor switch");
        Apply(w,field,Start(1));
        Fail(field,Start(1));
        Fail(field,Turn(2));
        Go(0,21.04); Go(0,14.74); Go(16,14.74); Go(16,24.75); Go(13.13,24.75);
        Check(Yard17.Station(map,field)==2,"Warehouse switch");
        Fail(field,Start(2));
        var partial=Turn(2);
        Apply(w,field,partial);
        storage.Write(w);
        var key=w.WorldId;
        w=storage.Read();
        map=w.Maps[Yard17.Id];
        field=w.Connect("yard-runner");
        desk=w.Connect("yard-dispatch");
        order=w.Yard!.Order!;
        Check(w.WorldId==key && order.Count==1 && order.lines[0].startedBy==field.Id &&
            order.lines[1].revisions[partial.Tile]==1 && Yard17.Station(map,field)==2,"Lost unfinished order");
        Fail(desk,partial);
        Tune(field,2);
        Apply(w,field,Start(2));
        Go(16,24.75); Go(16,14.74); Go(0,14.74); Go(0,38.67);
        Check(Yard17.Station(map,field)==3,"Workshop switch");
        Tune(desk,3);
        using(var state=JsonDocument.Parse(Messages.State(w,desk)))
        {
            var data=state.RootElement.GetProperty("order").GetProperty("lines");
            Check(data.GetArrayLength()==3 && data[1].GetProperty("cells").GetArrayLength()==16 &&
                data[2].GetProperty("tunedBy").GetInt32()==desk.Id,"Order serialization");
        }
        w.Disconnect(desk);
        Apply(w,field,Start(3));
        Fail(field,Start(3));
        Fail(field,new("newOrder",Id:1));
        storage.Write(w);
        w=storage.Read();
        map=w.Maps[Yard17.Id];
        field=w.Connect("yard-runner");
        desk=w.Connect("yard-dispatch");
        var late=w.Connect("yard-late");
        order=w.Yard!.Order!;
        Check(order.Complete && w.Balance==12*Rubles.Unit && field.Outfit!.Credits==1 && desk.Outfit!.Credits==1 &&
            late.Outfit!.Credits==0 && w.Yard.Owners.All(i=>i==0),"Personal, late or shared credit");
        Apply(w,desk,new("newOrder",Id:1));
        Fail(desk,new("newOrder",Id:1));
        Fail(desk,same);
        Check(w.Yard.Order!.number==2 && w.Yard.Order.Count==0 && w.Balance==12*Rubles.Unit && late.Outfit!.JoinedOrder==2 &&
            Yard17.Station(map,field)==3,"Reset must keep player positions and balance");
        w.Yard.Order.lines[0].cells[0]=15;
        storage.Write(w);
        RejectMode(storage);

        // A 0.5 fixture occupies the future machine location. Only that character must move.
        w.Yard.Order=null;
        foreach(var p in w.Players.Values) p.Outfit!.JoinedOrder=p.Outfit.Credits=0;
        map.Blocks.RemoveAll(b=>b.Prop is "dispatch" or "conveyor");
        field.X=map.StartX;
        field.Z=map.StartZ-40.48;
        var keep=(desk.X,desk.Z);
        storage.Write(w);
        byte[] before=File.ReadAllBytes(path);
        w=storage.Read();
        field=w.Connect("yard-runner");
        desk=w.Connect("yard-dispatch");
        Check(w.WorldId==key && w.Yard!.Order!=null && (desk.X,desk.Z)==keep &&
            field.X==map.StartX && field.Z==map.StartZ && Yard17.Valid(w,seed) &&
            File.ReadAllBytes(path+".yard05.bak").SequenceEqual(before),"0.5 migration at new equipment");
        storage.Write(w);
        Check(storage.Read().Yard!.Order!=null,"Second read after upgrade");
    }

    static void CheckWest(string path)
    {
        var storage = new WorldFile(path,true,Yard17.West);
        var w=storage.Read();
        var p=w.Connect("west-check");
        var map=w.Maps[Yard17.Id];
        var plan=Yard17.Route(map.Seed);
        var classic=Sector.Generate(2,"drone",map.Seed);
        Check(map.Seed==17005 && p.X==74 && p.X==classic.StartX && p.Z==classic.StartZ &&
            plan.Case.X>p.X && plan.Points[1].X<p.X && plan.Points[2].X<p.X,
            "West start and sides must match 17005");
        void To(double x,double z) => Walk(w,p,map.StartX+x,map.StartZ-z);
        To(3.47,17.35);
        Apply(w,p,new("supply",Id:plan.Case.Id,Rev:0));
        To(0,14.74);
        To(-16,14.74);
        To(-16,27.06);
        Check(Yard17.Area(map,p)=="Склад" && Commands.Apply(w,p,new("inspect",Id:2,Rev:1))!=null,
            "Old depot location must not award the receiving mark");
        To(-17,30.05);
        To(-17,35.05);
        Check(Yard17.Area(map,p)=="Приёмка","Rear bay area");
        To(-21.92,35.05);
        Apply(w,p,new("inspect",Id:2,Rev:1));
        To(-21.92,33.87);
        To(-23.19,33.87);
        To(-23.19,20.15);
        To(-22.13,18.16);
        To(-22.13,14.74);
        To(0,14.74);
        To(0,29.1);
        Apply(w,p,new("inspect",Id:1,Rev:1));
        To(0,32.46);
        To(-6.14,32.46);
        To(-6.14,38.91);
        Apply(w,p,new("inspect",Id:3,Rev:1));
        Check(Yard17.Area(map,p)=="Площадка" && w.Yard!.Owners.All(id=>id==p.Id),"West 3/3");
        storage.Write(w);
        RejectMode(new WorldFile(path,true));
        var restored=storage.Read();
        var next=restored.Connect("west-check");
        Check(restored.WorldId==w.WorldId && restored.Yard!.Supplies.Open && next.Id==p.Id &&
            Math.Abs(next.Y-2.371)<.01,"West world is stable across restart");
        Console.WriteLine("PASS  Yard 17005, receiving bay, loading entrance, service lane, steps and isolated saves");
    }

    static void Walk(World world, Player player, double x, double z)
    {
        for (int tick = 0; tick < 300; tick++)
        {
            double distance = Physics.Distance(x, z, player.X, player.Z);
            if (distance < .001)
            {
                Apply(world, player, new("input", Input: new(Zone: Yard17.Id)));
                return;
            }
            double forward = Math.Min(1, distance / (player.Speed * Simulation.Step));
            double yaw = Math.Atan2(x - player.X, player.Z - z);
            Apply(world, player, new("input", Input: new(Forward: forward, Yaw: yaw, Zone: Yard17.Id)));
            Simulation.Tick(world);
        }
        throw new Exception($"Yard route to ({x:F2}, {z:F2}) blocked at ({player.X:F2}, {player.Y:F2}, {player.Z:F2})");
    }

    static void RejectMode(WorldFile file)
    {
        try
        {
            file.Read();
        }
        catch (InvalidDataException)
        {
            return;
        }
        throw new Exception("A save must be rejected in the other mode");
    }

    static void Apply(World world, Player player, Command command)
    {
        if (Commands.Apply(world, player, command) is string error)
            throw new Exception($"Yard {command.Type} {command.Id} failed: {error}");
    }

    static void Check(bool success, string error)
    {
        if (!success) throw new Exception(error);
    }
}

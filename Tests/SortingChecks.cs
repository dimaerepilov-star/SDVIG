using Sdvig;
using System.Text.Json;
using System.Text.Json.Nodes;

public static class SortingChecks
{
    static void Check(bool success, string what)
    {
        if (!success) throw new Exception(what);
    }

    static void Apply(World w, Player p, Command cmd)
    {
        if (Commands.Apply(w,p,cmd) is { } problem) throw new Exception($"{cmd.Type}: {problem}");
    }

    // Reconstruct the intended route from the occupied cells, without using the server trace or RNG.
    static int[] Solution(SortingLine line)
    {
        var path = new List<int>();
        int row = line.Inlet;
        for (int col=0; col<4; col++)
        {
            var rows = Enumerable.Range(0,4).Where(r => line.Cells[4*r+col]!=0).ToArray();
            if (rows.Last()==row) Array.Reverse(rows);
            Check(rows.First()==row,"Broken route");
            foreach (int r in rows) path.Add(4*r+col);
            row = rows.Last();
        }
        Check(row==line.Outlet,"Wrong exit");
        static int Port(int d) => d switch { 1 => 2, -1 => 8, 4 => 4, -4 => 1, _ => throw new Exception("Jump") };
        var solved = new int[16];
        for (int i=0;i<path.Count;i++)
            solved[path[i]] = (i==0 ? 8 : Port(path[i-1]-path[i])) | (i==path.Count-1 ? 2 : Port(path[i+1]-path[i]));
        return solved;
    }

    static void Solve(World w, Player p, Sector m, SortingLine l)
    {
        int[] target=Solution(l);
        for (int i=0;i<16 && !l.Ready;i++)
            for (int turn=0;l.Cells[i]!=target[i] && !l.Ready;turn++)
            {
                Check(turn<3,"Invalid section shape");
                Apply(w,p,new("turn",m.Id,l.Revisions[i],Line:l.Id,Tile:i));
            }
        Check(l.Ready && !l.Running,"Assembly must leave the line stopped");
    }

    static void Approach(World w, Sector m, Player p, SortingLine l)
    {
        double x=l.X, z=l.Z+2;
        foreach (var pt in Expedition.Route(m,p,x,z)) Expedition.Walk(w,m,p,pt.x,pt.z);
        Expedition.Walk(w,m,p,x,z);
        p.Stop();
        Check(l.Near(m,p),"Station inaccessible");
    }

    // A real campaign arrival at the final console for the restart test.
    internal static void LastConsole(World w,string runner)
    {
        var p=w.Connect(runner,true);var m=w.Maps[3];
        Apply(w,p,new("base"));
        Apply(w,p,new("accept",m.Id));
        foreach(var line in m.Lines)Solve(w,p,m,line);
        Apply(w,p,new("deploy",m.Id));
        foreach(var line in m.Lines)
        {
            Approach(w,m,p,line);
            if(line.Id<3)Apply(w,p,new("startLine",m.Id,Line:line.Id));
        }
        w.Disconnect(p);
    }

    static void Generated()
    {
        for(int seed=0;seed<500;seed++)
        {
            var w=World.New();
            var m=w.Maps[3]=Sector.Generate(3,"sorting",seed);
            DistrictChecks.Reachable(m);
            var p=w.Connect("desk");
            Apply(w,p,new("accept",3));
            Check(m.Required==3 && m.Lines.Select(l=>l.Room).Distinct().Count()==3 && m.Targets.Count==0,"Layout");
            foreach(var l in m.Lines)
            {
                Check(!l.Ready && !l.Running && l.Room!=m.RoomAt(m.StartX,m.StartZ) && l.Valid(),"Invalid initial line");
                Check(!Physics.Clear(m,l.X,l.Z) && m.Drops.All(d=>Physics.Stand(m,d.X,d.Z,d.Y,out var y)&&Math.Abs(y-d.Y)<.01),"Blocked pickup");
                Check(l.Cells.Zip(Solution(l)).Count(pair=>pair.First!=pair.Second)>=l.Id+2,"Trivial route");
                Solve(w,p,m,l);
            }
            Check(m.Count==0 && p.Progress.Wins==0,"Remote completion");
        }
    }

    static void Contested()
    {
        var w=World.New();
        var m=w.Maps[3];
        var l=m.Lines[0];
        var a=w.Connect("a"); var b=w.Connect("b"); var c=w.Connect("c");
        int[] tiles=Enumerable.Range(0,16).Where(i=>l.Cells[i]!=0).ToArray();
        var cmd=new Command("turn",3,Line:1,Tile:tiles[0]);
        bool Denied(Player p, Command action) => Commands.Apply(w,p,action)!=null;
        Check(Denied(a,cmd),"Unaccepted turn");
        Apply(w,a,new("accept",3)); Apply(w,b,new("accept",3)); Apply(w,c,new("accept",3));
        Check(Denied(a,cmd with {Tile=-1}) && Denied(a,cmd with {Tile=16}) &&
            Denied(a,cmd with {Line=0}) && Denied(a,cmd with {Id=2}),"Invalid command accepted");
        Apply(w,a,cmd);
        var after=l.Cells.ToArray();
        Check(Denied(b,cmd) && l.Cells.SequenceEqual(after),"Stale turn");
        Apply(w,b,cmd with {Tile=tiles[1]});
        Check(l.Revisions.Sum()==2 && w.LineUpdates.Contains(3),"Distinct turns lost");
        Apply(w,c,new("range"));
        Check(Denied(c,cmd with {Rev=1}),"Other zone accepted");
        Apply(w,c,new("return")); Apply(w,c,new("deploy",3));
        var start=new Command("startLine",3,Line:1);
        Check(Denied(c,cmd with {Rev=1}) && Denied(c,start),"Remote control in field");
        Approach(w,m,c,l);
        Check(Denied(c,start),"Unready start");
        m.Blocks.Add(new((l.X+c.X)/2,(l.Z+c.Z)/2,.4,.4,5));
        Check(Denied(c,cmd with {Rev=1}),"Through wall");
        m.Blocks.RemoveAt(m.Blocks.Count-1);
        Solve(w,a,m,l);
        Check(Denied(b,start) && Denied(c,cmd with {Rev=l.Revisions[tiles[0]]}),"Remote start or changed ready line");
        Apply(w,c,start);
        Check(Denied(c,start) && m.Count==1,"Duplicate start");
        using var telemetry=JsonDocument.Parse(Messages.Telemetry(w));
        var actor=telemetry.RootElement.GetProperty("active")[0];
        Check(actor.GetProperty("id").GetInt32()==c.Id && Math.Abs(actor.GetProperty("x").GetDouble()-c.X)<.001 &&
            Math.Abs(actor.GetProperty("z").GetDouble()-c.Z)<.001,"Incorrect crew location");
    }

    static void Complete()
    {
        for (int seed=0;seed<32;seed++)
        {
            var w=World.New();
            var m=w.Maps[3]=Sector.Generate(3,"sorting",seed);
            var pilot=w.Connect("pilot"); var crew=w.Connect("desk"); var offline=w.Connect("offline");
            var visitor=w.Connect("visitor");
            Apply(w,offline,new("accept",3));
            w.Disconnect(offline);
            Apply(w,crew,new("accept",3)); Apply(w,pilot,new("deploy",3));
            foreach(var l in m.Lines)
            {
                Approach(w,m,pilot,l);
                Solve(w,seed%2==0 ? crew : pilot,m,l);
                Apply(w,pilot,new("startLine",3,Line:l.Id));
            }
            w.Finish(m);
            Check(m.Complete && w.NextMap==5 && w.Maps[4].Goal=="sorting" && w.Balance==m.Reward,"Wrong replenishment");
            Check(new[]{pilot,crew,offline}.All(p=>p.Progress.Wins==1 && p.Progress.Points==2 && !p.Accepted.Contains(3)) &&
                visitor.Progress.Wins==0 && pilot.Zone==3 && crew.Zone==0,"Offline or shared credit");
            foreach (var pt in Expedition.Route(m,pilot,m.StartX,m.StartZ)) Expedition.Walk(w,m,pilot,pt.x,pt.z);
            Expedition.Extract(w,pilot);
            Check(!w.Maps.ContainsKey(3) && pilot.Zone==0 && w.Balance==m.Reward+pilot.Delivered,"Exit or duplicate payout");
        }
    }

    static void Restore()
    {
        string path=Path.Combine(Path.GetTempPath(),$"sdvig-sort-{Guid.NewGuid():N}.json");
        try
        {
            var storage=new WorldFile(path);
            var old=World.New();
            old.Version=4; old.Maps.Remove(3); old.NextMap=18;
            var p=old.Connect("returning");
            Apply(old,p,new("deploy",2)); p.Repairs=0; p.Cargo=7; old.Balance=0;
            storage.Write(old);
            LootChecks.MarkLegacySnapshot(path);
            var legacy=JsonNode.Parse(File.ReadAllText(path))!;
            legacy.AsObject().Remove("balance");legacy["alloy"]=23;
            foreach (var item in legacy["maps"]!.AsObject())
            {
                item.Value!.AsObject().Remove("lines");
                foreach (var block in item.Value["blocks"]!.AsArray()) block!.AsObject().Remove("line");
            }
            var json=legacy.ToJsonString();
            File.WriteAllText(path,json);
            var w=storage.Read();
            var back=w.Connect("returning");
            Check(w.WorldId==old.WorldId && w.Version==World.CurrentVersion && w.NextMap==19 && File.ReadAllText(path+".v4.bak")==json &&
                File.ReadAllText(path)==json && back.Zone==2 && back.Repairs==0 && back.Cargo==7 && back.Accepted.Contains(2) &&
                w.Balance==23*Rubles.Unit && old.Maps[2].Blocks.SequenceEqual(w.Maps[2].Blocks),"Legacy progress lost");
            var m=w.Maps[18];
            var op=w.Connect("op"); var floor=w.Connect("floor");
            Apply(w,op,new("accept",18)); Apply(w,floor,new("deploy",18));
            var l=m.Lines[0];
            Solve(w,op,m,l); Approach(w,m,floor,l); Apply(w,floor,new("startLine",18,Line:1));
            Solve(w,op,m,m.Lines[1]);
            Apply(w,op,new("turn",18,Line:3,Tile:Array.FindIndex(m.Lines[2].Cells,x=>x!=0)));
            storage.Write(w);
            var current=storage.Read();
            var restored=current.Maps[18];
            Check(current.NextMap==19 && current.Connect("floor").Zone==18 && restored.Count==1 &&
                restored.Lines[0].Running && restored.Lines[1].Ready && !restored.Lines[1].Running &&
                restored.Lines[2].Cells.SequenceEqual(m.Lines[2].Cells) && restored.Lines[2].Revisions.Sum()==1 &&
                File.ReadAllText(path+".v4.bak")==json,"Partial or running lines lost");
            restored.Lines[2].Cells=[1];
            storage.Write(current);
            try { storage.Read(); throw new Exception("Bad panel accepted"); } catch (InvalidDataException) { }
        }
        finally
        {
            File.Delete(path); File.Delete(path+".v4.bak");
        }
    }

    public static void Test()
    {
        Generated(); Console.WriteLine("PASS  500 reachable sorting sites, 1,500 scrambled conveyor routes solved through server commands");
        Contested(); Console.WriteLine("PASS  Concurrent turns, physical controls, wall test, live coordinates");
        Complete(); Console.WriteLine("PASS  32 sorting runs by movement, local and remote panels, offline credit, extraction");
        Restore(); Console.WriteLine("PASS  v4 migration and restart with running, ready and unfinished lines");
    }
}

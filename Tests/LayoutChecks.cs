using Sdvig;
using System.Text.Json;

public static class LayoutChecks
{
    static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    static void Travel(World w, Sector map, Player p, int x, int z)
    {
        foreach (var pt in Expedition.Route(map,p,x,z)) Expedition.Walk(w,map,p,pt.x,pt.z);
        p.Stop();
    }

    static (int x,int z) Approach(Passage gate, int room)
    {
        int offset=room==gate.A?-2:2;
        return ((int)gate.X+(gate.Vertical?offset:0),(int)gate.Z+(gate.Vertical?0:offset));
    }

    static int Steps(Sector m,int start,int end)
    {
        var q = new Queue<(int id,int n)>();
        var seen = new HashSet<int>();
        q.Enqueue((start,0));
        while(q.TryDequeue(out var here))
        {
            if(!seen.Add(here.id))continue;
            if(here.id==end)return here.n;
            foreach(var d in m.Passages.Where(d=>!m.Closed(d)&&(d.A==here.id||d.B==here.id)))
                q.Enqueue((d.A==here.id?d.B:d.A,here.n+1));
        }
        throw new Exception("Unreachable bay "+end);
    }

    static void Topology()
    {
        string[] goals=["sorting","relay","drone"];
        var layouts=new HashSet<string>();
        for(int seed=0;seed<600;seed++)
        {
            var m=Sector.Generate(3,goals[seed%3],seed);
            Check(m.Bays.Count==14 && m.Bays.Select(b=>b.Id).Distinct().Count()==14 &&
                m.Bays.All(b=>m.RoomAt(b.X,b.Z)==b.Id) && m.RoomAt(m.StartX,m.StartZ)==13 &&
                m.Bays.Count(b=>b.Points.Length>4)>=3 && m.Blocks.Count(b=>b.Angle!=0)>=2,"Factory footprint");
            var doors=m.Passages.Where(d=>d.A>10 || d.B>10).ToArray();
            Check(doors.Length==5 && m.Passages.Count(d=>d.Release>0)==2 && m.Passages.Count(d=>d.Span>=6)>=2 &&
                m.Passages.Count(d=>d.Release==0)>=15,"No alternate routes");
            foreach (var door in doors)
            {
                var a=Approach(door,door.A);var b=Approach(door,door.B);
                Check(Physics.Clear(m,door.X,door.Z) && Physics.Clear(m,a.x,a.z) && Physics.Clear(m,b.x,b.z)
                    && m.RoomAt(a.x,a.z)==door.A && m.RoomAt(b.x,b.z)==door.B,$"Exterior doorway {door} seed {seed}");
            }
            var gates=m.Passages.Where(d=>d.Release!=0).ToArray();
            foreach(var gate in gates)
            {
                Check(Steps(m,gate.A,gate.B)>=2 && !Physics.Clear(m,gate.X,gate.Z),"No actual detour");
                int other=gate.A==gate.Release?gate.B:gate.A;
                foreach (int side in new[]{other,gate.Release})
                {
                    var spot=Approach(gate,side);
                    Check(Physics.Clear(m,spot.x,spot.z) && m.RoomAt(spot.x,spot.z)==side,"Inaccessible gate control");
                }
            }
            foreach(var bay in m.Bays.Where(b=>b.Id<=10))Steps(m,13,bay.Id);
            foreach(var t in m.Targets.Where(t=>t.Kind=="drone"))
                for(int i=-15;i<=15;i++)Check(Physics.Clear(m,t.HomeX+i*.1,t.HomeZ),"Obstructed moving target");
            layouts.Add(string.Join(",",m.Passages.Where(d=>d.Release==0).Select(d=>$"{d.A}-{d.B}@{d.X},{d.Z}/{d.Span}")));
        }
        Check(layouts.Count>500,$"Only {layouts.Count} distinct initial routes");
        Console.WriteLine($"      {layouts.Count} distinct open passage networks before opening either gate");
    }

    static void BoundaryGeometry()
    {
        foreach (var goal in new[]{"relay","drone","sorting"})
        for(int seed=0;seed<12;seed++)
        {
            var site=Sector.Generate(3,goal,seed);
            Check(Physics.Wall(site,site.StartX,Physics.Eye,site.StartZ,0,1,0,25)==25,"Invisible roof in yard");
            foreach (var b in site.Bays.Where(b=>b.Points.Length>0))
                Check(Physics.Wall(site,b.X,Physics.Eye,b.Z,0,1,0,25)==5-Physics.Eye,"Hole in factory ceiling");
            foreach(var wall in site.Blocks.Where(b=>b.Prop=="facade"&&b.Angle!=0))
            {
                var (sin,cos)=Math.SinCos(wall.Angle);
                const double offset=.91;
                double x=wall.X+sin*offset,z=wall.Z-cos*offset;
                Check(!Physics.Clear(site,wall.X,wall.Z)&&Physics.Clear(site,x,z),"Oblique wall footprint");
                double hit=Physics.Wall(site,x,Physics.Eye,z,-sin,0,cos,2);
                Check(Math.Abs(hit-(offset-wall.D/2))<.001,"Oblique wall visibility");
            }
        }
    }

    static void Shutters()
    {
        var file=Path.Combine(Path.GetTempPath(),$"sdvig-shutter-{Guid.NewGuid():N}.json");
        try
        {
            for(int seed=0;seed<24;seed++)
            {
                var w=World.New();
                var m=w.Maps[3]=Sector.Generate(3,"sorting",seed);
                var a=w.Connect("a");var b=w.Connect("b");
                Commands.Apply(w,a,new("deploy",3));
                Commands.Apply(w,b,new("accept",3));
                foreach(var d in m.Passages.Where(d=>d.Release!=0))
                {
                    var action=new Command("openGate",3,Gate:d.Id);
                    Check(Commands.Apply(w,b,action)!=null && Commands.Apply(w,a,action with {Id=2})!=null,"Opened remotely");
                    var locked=Approach(d,d.A==d.Release?d.B:d.A);
                    var button=Approach(d,d.Release);
                    Travel(w,m,a,locked.x,locked.z);
                    Check(m.NearGate(a)==d && Commands.Apply(w,a,action)!=null && m.Closed(d),"Wrong side allowed");
                    Travel(w,m,a,button.x,button.z);
                    Check(m.NearGate(a)==d && Commands.Apply(w,a,action)==null && !m.Closed(d) && Physics.Clear(m,d.X,d.Z),"Release failed");
                    Check(Commands.Apply(w,a,action)!=null && Steps(m,d.A,d.B)==1,"Repeated release or no shortcut");
                    Expedition.Walk(w,m,a,locked.x,locked.z);
                    a.Stop();
                    using var frame=JsonDocument.Parse(Messages.Frame(w,m));
                    Check(frame.RootElement.GetProperty("openGates").EnumerateArray().Any(g=>g.GetInt32()==d.Id),"Closed in field");
                    using var state=JsonDocument.Parse(Messages.State(w,b));
                    var remote=state.RootElement.GetProperty("missions").EnumerateArray().Single(n=>n.GetProperty("id").GetInt32()==3);
                    Check(!remote.GetProperty("blocks").EnumerateArray().Any(n=>n.TryGetProperty("gate",out var id)&&id.GetInt32()==d.Id),"Closed on desk");
                }
                var storage=new WorldFile(file);
                storage.Write(w);
                var restored=storage.Read().Maps[3];
                Check(!restored.Passages.Any(d=>restored.Closed(d)) && restored.Blocks.SequenceEqual(m.Blocks),"Lost shortcut on load");
            }
        }
        finally { File.Delete(file); }
    }

    static void Legacy()
    {
        string file=Path.Combine(Path.GetTempPath(),$"sdvig-nine-bays-{Guid.NewGuid():N}.json");
        try
        {
            var w=World.New();
            w.Version=4;w.Maps.Remove(3);w.NextMap=3;
            foreach(var id in new[]{1,2})
            {
                var legacy=w.Maps[id]=new Sector{ Id=id, Seed=37, Goal=id==1?"relay":"drone", Required=1 };
                legacy.Blocks.Add(new(15,10,10,.45,5));
                legacy.Targets.Add(Target.At(1,legacy.Goal,15,5,80));
            }
            var p=w.Connect("offline");
            Commands.Apply(w,p,new("accept",1));
            w.Disconnect(p);
            var storage=new WorldFile(file);
            storage.Write(w);
            var back=storage.Read();
            Check(back.Maps[1].Width==30 && back.Maps[1].Blocks.SequenceEqual(w.Maps[1].Blocks) &&
                back.Connect("offline").Accepted.Contains(1),"Overwrote accepted legacy mission");
            Check(back.Maps[2].Bays.Count==14 && back.Maps[2].Seed==37 && back.Maps[3].Bays.Count==14,"Fresh contracts were not upgraded");
            storage.Write(back);
            Check(storage.Read().Maps[1].Bays.Count==0,"Legacy map no longer supported");
        }
        finally { File.Delete(file); File.Delete(file+".v4.bak"); }
    }

    public static void Test()
    {
        Topology(); Console.WriteLine("PASS  600 sites, 10 indoor bays, 4 yards, 5 exterior doorways, 2 return shortcuts");
        BoundaryGeometry(); Console.WriteLine("PASS  Open sky, factory roofs and oblique wall footprints and occlusion");
        Shutters(); Console.WriteLine("PASS  48 service shutters reached and crossed on foot, one-sided opening, remote map and restart");
        Legacy(); Console.WriteLine("PASS  Legacy accepted layout kept, only untouched listings expanded");
    }
}

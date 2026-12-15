using Sdvig;
using static Sdvig.Physics;

// Black-box input at the simulation boundary, with no teleports or writes to the live actor.
public static class Expedition
{
    internal static IEnumerable<(double x, double z)> Route(Sector m, Player p, double x, double z)
    {
        var start=((int)Math.Round(p.X),(int)Math.Round(p.Z));
        var end=((int)x,(int)z);
        var q = new Queue<(int x, int z)>();
        q.Enqueue(start);
        var parent = new Dictionary<(int x,int z),(int x,int z)> { [start]=start };
        while (q.TryDequeue(out var here))
        {
            if (here==end) break;
            foreach (var (dx,dz) in new[] { (1,0), (-1,0), (0,1), (0,-1) })
            {
                var cell = (here.x+dx,here.z+dz);
                if (parent.ContainsKey(cell) || !Clear(m,cell.Item1,cell.Item2) || !Clear(m,here.x+.5*dx,here.z+.5*dz)) continue;
                parent[cell]=here;
                q.Enqueue(cell);
            }
        }
        if (!parent.ContainsKey(end)) throw new Exception($"No route on {m.Seed} from {start} to {end}");
        var path = new Stack<(double,double)>();
        var next = end;
        for (var c=end; c!=start; c=parent[c])
        {
            var prev=parent[c];
            if (c==end || prev.Item1+next.Item1!=2*c.Item1 || prev.Item2+next.Item2!=2*c.Item2) path.Push(c);
            next=c;
        }
        return path;
    }

    internal static void Walk(World w, Sector m, Player p, double x, double z)
    {
        int ticks=0,advance=0;
        while (Distance(p.X,p.Z,x,z)>.17)
        {
            if (++ticks>350 || p.Zone!=m.Id)
                throw new Exception($"Travel interrupted, seed {m.Seed}, tick {ticks}, zone {p.Zone}, from ({p.X:F2},{p.Z:F2}) to ({x},{z}), score {p.Score}, shots {p.Shots}, aim ({p.Yaw:F2},{p.Pitch:F2})");
            var target=m.Targets.Where(t=>t.Hp>0 && Distance(p.X,p.Z,t.X,t.Z)<12 &&
                Wall(m,p.X,Eye,p.Z,t.X-p.X,t.Y-Eye,t.Z-p.Z,1)>=1)
                .OrderBy(t=>Distance(p.X,p.Z,t.X,t.Z)).FirstOrDefault();
            if (target!=null && advance==0)
            {
                double d=Distance(p.X,p.Z,target.X,target.Z);
                double yaw=Math.Atan2(target.X-p.X,p.Z-target.Z);
                p.Input(new(Yaw:yaw,Pitch:Math.Atan2(target.Y-Eye,d),Fire:true,Zone:m.Id));
            }
            else
            {
                if (advance>0) advance--;
                p.Input(new(Forward:1,Yaw:Math.Atan2(x-p.X,p.Z-z),Run:true,Zone:m.Id));
            }
            Simulation.Tick(w);
            // A doorway can expose the camera before it clears the model. Resume the route on a miss.
            if (w.Beams.Count>0 && w.Beams.All(b=>!b.Beam.Hit)) advance=3;
            w.Notices.Clear();
            w.Beams.Clear();
        }
    }

    internal static void Extract(World w,Player p)
    {
        p.Stop();
        if(Commands.Apply(w,p,new("extract",p.Zone)) is string reason)throw new Exception(reason);
        for(int i=0;i<89;i++) Simulation.Tick(w);
        if(p.Zone==0)throw new Exception("Premature exit");
        Simulation.Tick(w);
        if(p.Zone!=0||p.LastTrip?.Outcome!="delivered")throw new Exception($"Interrupted exit {p.X} {p.Z}");
    }

    public static void Test()
    {
        for(int seed=0;seed<32;seed++)
        {
            var w=World.New();
            int id=seed%2+1;
            var m=w.Maps[id]=Sector.Generate(id,w.Maps[id].Goal,seed);
            var p=w.Connect("pilot");
            var ally=w.Connect("crew");
            Commands.Apply(w,ally,new("accept",id));
            Commands.Apply(w,p,new("deploy",id));
            if (!Clear(m,p.X+Math.Sin(p.Yaw)*5,p.Z-Math.Cos(p.Yaw)*5)) throw new Exception("facing blocked door");
            var drop=m.Drops.First(d=>d.Sample!="");
            foreach(var pt in Route(m,p,drop.X,drop.Z)) Walk(w,m,p,pt.x,pt.z);
            Walk(w,m,p,drop.X,drop.Z);
            var room=m.Bays.Single(b=>b.Id==m.RoomAt(drop.X,drop.Z));
            foreach(var pt in Route(m,p,room.X,room.Z)) Walk(w,m,p,pt.x,pt.z);
            foreach(var t in m.Targets.Where(t=>t.Kind==m.Goal && t.Hp>0))
                foreach(var pt in Route(m,p,t.HomeX,t.HomeZ)) Walk(w,m,p,pt.x,pt.z);
            foreach(var pt in Route(m,p,m.StartX,m.StartZ)) Walk(w,m,p,pt.x,pt.z);
            Extract(w,p);
            if (p.Zone!=0 || !w.Research.Contains(drop.Sample) ||
                p.Progress.Wins!=1 || ally.Progress.Wins!=1 || w.Balance!=m.Reward+p.Delivered)
                throw new Exception($"Incomplete extraction, seed {seed}");
        }
        Console.WriteLine("PASS  32 generated expeditions, sample delivery and shared unlock using only movement, aim, pulse and extract");
    }
}

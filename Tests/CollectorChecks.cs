using Sdvig;

internal static class CollectorChecks
{
    static readonly Vertex[] Steps=[new(1,0),new(-1,0),new(0,1),new(0,-1)];

    public static void Run()
    {
        int[] seeds=[8874,12010,12509,19932,34873,915031];
        double longest=0;
        for(int i=0;i<seeds.Length;i++)
        {
            var (_,map,player)=DeliveryChecks.Region(8,seeds[i],i%3);
            longest=Math.Max(longest,CheckLayout(map,player));
        }
        UpgradeAfterVisit();
        Console.WriteLine($"      Collector: {seeds.Length} seeds, longest sampled sightline {longest:F1} m, safe conversion");
    }

    static void UpgradeAfterVisit()
    {
        var (world,old,one)=DeliveryChecks.Region(8);
        world.Routes.Add(8);
        var two=world.Connect("b",true);two.Wallet=500000;
        var lanes=old.District!.Trails;
        lanes[0]=lanes[0] with {Kind="pipe"};
        var caches=old.Caches!;
        var owned=world.Locker!.Create("helm24") with {Owner=one.Id,Integrity=51};
        caches.Add(new Cache{Kind="lost",Title="Сумка",Items=[owned],Id=caches.Count+1,X=one.X,Z=one.Z});
        caches[0].Discovered=1;
        var items=caches.SelectMany(c=>c.Items).OrderBy(i=>i.Id).ToArray();
        void Visit()
        {
            if(Routes.Book(world,two,new("travel",8)) is {} issue)throw new Exception(issue);
        }
        var garage=world.Locker!.Garage;
        garage.Level=2;
        long wallet=two.Wallet;
        int zone=two.Zone;
        if(Routes.Book(world,two,new("travel",8))==null || two.Zone!=zone || two.Wallet!=wallet ||
            world.Maps[old.Id]!=old)
            throw new Exception("Collector ride before garage level 3");
        garage.Level=3;
        Visit();
        if(world.Maps[old.Id]!=old)throw new Exception("Collector changed during a live raid");
        world.Return(one,true);
        if(world.Maps[old.Id]!=old || !items.SequenceEqual(old.Caches!.SelectMany(c=>c.Items).OrderBy(i=>i.Id)))
            throw new Exception("Collector changed before the final exit");
        world.Return(two,true);
        Visit();
        var next=world.Maps[old.Id];
        if(next==old || next.District!.Trails[0].Kind!="tunnel" || next.Generation!=1 ||
            next.Caches!.SelectMany(c=>c.Items).Select(i=>i.Id).Intersect(items.Select(i=>i.Id)).Any())
            throw new Exception("Collector conversion retained items from a finished raid");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        var restored=save.File.Read();
        var m=restored.Maps[next.Id];
        var visitor=restored.Players["b"];
        if(m.Caches!.Any(c=>c.Kind=="lost") || visitor.Zone!=m.Id || !Physics.Clear(m,visitor.X,visitor.Z))
            throw new Exception("Stale bag or blocked spawn after collector conversion");
    }

    static double CheckLayout(Sector m,Player p)
    {
        void Check(bool ok,string issue)
        {
            if(!ok)throw new Exception($"Collector seed {m.Seed}: {issue}");
        }
        var site=m.District!;
        Check(RegionLayout.Valid(m,Routes.Get(8)) && site.Trails[0].Kind=="tunnel" &&
            site.Trails.Any(l=>l.Kind=="service" && l.Width==4),"missing tunnel network");
        var walls=m.Blocks.Where(b=>b.Prop=="tunnelWall").ToArray();
        Check(walls.Length>0 && walls.All(b=>Math.Abs(b.H-5.2)<.001 && Math.Abs(Math.Min(b.W,b.D)-.6)<.001),"wall dimensions");
        var start=new Vertex((int)m.StartX,(int)m.StartZ);
        bool Clear(double x,double z)=>Physics.Stand(m,x,z,0,out double floor) && Math.Abs(floor)<.01;
        Check(Clear(start.X,start.Z),"blocked spawn");
        double front=Physics.Wall(m,start.X,Physics.Eye,start.Z,0,0,-1,156);
        Check(front>=12 && front<=40,$"entrance sightline {front:F1} m");

        // Flood the actual floor rather than trusting that the authored trails connect.
        // Each metre of motion includes the halfway point to catch thin dividers.
        Dictionary<Vertex,Vertex> Flood(Vertex? block=null)
        {
            var reached=new Dictionary<Vertex,Vertex>{{start,start}};
            var queue=new Queue<Vertex>();
            queue.Enqueue(start);
            while(queue.TryDequeue(out var a))
            foreach(var d in Steps)
            {
                var b=new Vertex(a.X+d.X,a.Z+d.Z);
                if(reached.ContainsKey(b) || block is {} c && Math.Abs(b.X-c.X)<=10 && Math.Abs(b.Z-c.Z)<=10)continue;
                if(!Clear(b.X,b.Z) || !Clear(a.X+.5*d.X,a.Z+.5*d.Z))continue;
                reached.Add(b,a);
                queue.Enqueue(b);
            }
            return reached;
        }
        var floor=Flood();
        void Reach(double x,double z,string label)
        {
            if(Clear(x,z))
                for(int u=(int)Math.Floor(x);u<=Math.Ceiling(x);u++)
                for(int v=(int)Math.Floor(z);v<=Math.Ceiling(z);v++)
                    if(floor.ContainsKey(new(u,v)) && m.Paths.Clear(new(u,v),new(x,z)))return;
            throw new Exception($"Collector seed {m.Seed}: unreachable {label} at {x:F2}/{z:F2}");
        }
        foreach(var gate in Routes.Crossings(8))
        {
            Reach(gate.X,gate.Z,"crossing");
            Reach(gate.X+(gate.Side==1?-4.5:gate.Side==3?4.5:0),gate.Z+(gate.Side==0?4.5:gate.Side==2?-4.5:0),"arrival");
        }
        foreach(var room in site.Buildings)Reach((room.X1+room.X2)*.5,(room.Z1+room.Z2)*.5,room.Kind);
        var cabinets=m.Caches!.Where(c=>c.Kind=="cabinet").ToArray();
        Check(cabinets.Length>0 && cabinets.Length==m.Blocks.Count(b=>b.Prop=="cabinet"),"missing cabinet contents");
        foreach(var bin in cabinets)
        {
            p.X=bin.X;p.Z=bin.Z+1.25;p.Y=0;
            Reach(p.X,p.Z,"cabinet "+bin.Id);
            Check(Salvage.Nearby(p,m)==bin,"cannot search cabinet "+bin.Id);
        }
        Check(Patrol.Valid(m) && m.Patrols is {Count:>0},"missing patrols");
        foreach(var t in m.Targets)Reach(t.X,t.Z,"patrol member "+t.Id);
        foreach(var team in m.Patrols!)
            foreach(var stop in team.Stops)Reach(stop.X,stop.Z,"patrol stop "+team.Id);

        Check(m.Exits.Length==2,"exit count");
        foreach(var exit in m.Exits)
        {
            Reach(exit.X,exit.Z,exit.Name);
            var path=new List<Vertex>();
            for(var at=new Vertex((int)exit.X,(int)exit.Z);at!=start;at=floor[at])path.Add(at);
            // Close a whole section, not just one cell that can be sidestepped.
            // A shared entrance and the last few metres at the exit are allowed.
            Check(new[]{.5,.35,.65}.Any(t=>Flood(path[(int)(path.Count*t)]).ContainsKey(path[0])),
                "no alternate route to "+exit.Name);
        }

        double longest=0;
        void Sample(Vertex q)
        {
            for(int j=0;j<16;j++)
            {
                var (dx,dz)=Math.SinCos(j*Math.Tau/16);
                double sight=Physics.Wall(m,q.X,Physics.Eye,q.Z,dx,0,dz,156);
                if(sight>155)throw new Exception($"Collector seed {m.Seed}: open sightline at {q}, direction {j}/16");
                longest=Math.Max(longest,sight);
            }
        }
        // A breach into the void may be invisible from the centre of a bent corridor.
        foreach(var q in floor.Keys)if(q.X%16==0 && q.Z%16==0)Sample(q);
        foreach(var lane in site.Trails)
        {
            Check(lane.Width is 4 or 6 or 8,"unexpected tunnel width");
            for(int i=1;i<lane.Nodes.Length;i++)
            {
                var a=lane.Nodes[i-1];var b=lane.Nodes[i];
                Check((a.X==b.X)!=(a.Z==b.Z),"non-orthogonal segment");
                int length=Math.Abs(a.X-b.X)+Math.Abs(a.Z-b.Z);
                for(int step=0;step<=length;step++)
                {
                    var q=new Vertex(a.X+Math.Sign(b.X-a.X)*step,a.Z+Math.Sign(b.Z-a.Z)*step);
                    if(q.X==0 || q.Z==0 || q.X==m.Width || q.Z==m.Depth)continue;
                    if(!floor.ContainsKey(q))throw new Exception($"Collector seed {m.Seed}: disconnected corridor {q}");
                    if(step%12==0)Sample(q);
                }
            }
        }
        return longest;
    }
}

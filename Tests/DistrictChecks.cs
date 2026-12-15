using Sdvig;
using static Sdvig.Physics;

public static class DistrictChecks
{
    static void Check(bool success,string message)
    {
        if(!success)throw new Exception(message);
    }

    // Follow the same continuous floor selection as a player. Two points may
    // have the same X/Z but different elevations, including inside stairwells.
    static readonly (int dx,int dz)[] Dirs=[(1,0),(-1,0),(0,1),(0,-1)];
    public static void Reachable(Sector m)
    {
        int Key(int x,int z,double y)=>(int)Math.Round((y+5)*100)*20000+z*150+x;
        var visited=new HashSet<int>();
        var q=new Queue<(int x,int z,double y)>();
        q.Enqueue(((int)m.StartX,(int)m.StartZ,0));
        visited.Add(Key((int)m.StartX,(int)m.StartZ,0));
        while(q.TryDequeue(out var here))
        {
            foreach(var (dx,dz) in Dirs)
            {
                int x=here.x+dx,z=here.z+dz;
                double y=here.y;
                if(visited.Contains(Key(x,z,y)))continue;
                bool clear=true;
                for(int j=1;j<=4;j++)
                    if (!Stand(m,here.x+dx*j*.25,here.z+dz*j*.25,y,out y)){clear=false;break;}
                if(clear && visited.Add(Key(x,z,y)))q.Enqueue((x,z,y));
            }
        }
        void Reached(double x,double z,double y,string what)
        {
            if(!visited.Contains(Key((int)x,(int)z,y)))throw new Exception($"Unreachable {what} ({x},{y},{z}) on {m.Goal} seed {m.Seed}");
        }
        foreach(var t in m.Targets)Reached(t.X,t.Z,0,"target");
        foreach(var d in m.Drops)Reached(d.X,d.Z,d.Y,"drop "+d.Id);
        var op=m.Outing??throw new Exception("Missing events on district");
        foreach(var site in op.Stops.Append(op.Panel).Append(op.Exit))Reached(site.X,site.Z,site.Y,site.Name);
        foreach(var b in m.Bays)Reached(b.X,b.Z,0,"bay "+b.Id);
        foreach(var d in m.Passages.Where(d=>d.Release==0))Reached(d.X,d.Z,0,"door");
        foreach(var s in m.District!.Stairs)
        {
            int x=(int)((s.X1+s.X2)/2),z=(int)((s.Z1+s.Z2)/2);
            Reached(x,z,s.Surface(x,z),"stairs");
        }
        foreach(var d in m.District.Decks.Where(d=>d.Kind=="bridge"))Reached((int)((d.X1+d.X2)/2),42,d.Y,"bridge");
        foreach(var hill in m.District.Hills)Reached(hill.X,hill.Z,hill.Rise,"hilltop");
        for(double x=30;x<=117;x+=.25)
            Check(Stand(m,x,42,District.Roof,out var y)&&y==District.Roof,$"Broken roof crossing at {x} on {m.Goal} {m.Seed}");
        foreach(var b in m.Blocks.Where(b=>b.Prop is "tree" or "rock"))
            Check(!m.District.Roads.Any(r=>b.X>=r.X1&&b.X<=r.X2&&b.Z>=r.Z1&&b.Z<=r.Z2),"Obstacle in service road");
        Check(visited.Count>12000,"Missing grounds");
    }
    public static void Walkthrough()
    {
        const double roof=District.Roof,top=District.Top;
        var file=Path.Combine(Path.GetTempPath(),$"sdvig-levels-{Guid.NewGuid():N}.json");
        try
        {
            for(int seed=0;seed<12;seed++)
            {
                var w=World.New();
                var m=w.Maps[3]=Sector.Generate(3,"sorting",seed);
                var a=w.Connect("walker");
                Commands.Apply(w,a,new("deploy",3));
                void Go(int x,int z,double y=0)
                {
                    Expedition.Walk(w,m,a,x,z);
                    a.Stop();
                    // Leave a stack on the last landing when this circuit fills a six-slot bag.
                    if(a.Cargo>=32 && !m.District!.Stairs.Any(s=>s.Contains(a.X,a.Z)))
                        Check(Commands.Apply(w,a,new("drop",3,a.BagRevision,"material",Tile:8))==null,"Could not make room");
                    Check(Math.Abs(a.Y-y)<.12,$"Level {x} {z} expected {y} received {a.Y}");
                }
                void Travel(int x,int z)
                {
                    foreach(var p in Expedition.Route(m,a,x,z))Expedition.Walk(w,m,a,p.x,p.z);
                }
                // Synthetic pickups stacked inside separate floors, using the ordinary pickup loop.
                m.Drops.Add(new(500,12,50,5,Y:roof));
                m.Drops.Add(new(501,12,50,5,Y:0));
                Travel(22,62);
                Go(22,55);Go(12,55);Go(12,50);
                Check(m.Drops.Any(d=>d.Id==500)&&!m.Drops.Any(d=>d.Id==501),"Loot crossed a slab");
                Go(18,50,-2);
                var store=new WorldFile(file);
                store.Write(w);
                var position=(a.X,a.Y,a.Z,a.Cargo);
                w=store.Read();
                a=w.Connect("walker");m=w.Maps[3];
                Check(position==(a.X,a.Y,a.Z,a.Cargo),"Lost the position on the stairwell");
                Go(25,50,-4);Go(72,50,-4);
                Check(Wall(m,a.X,a.Y+Eye,a.Z,0,1,0,8)<-a.Y,"Missing basement ceiling");
                Check(Commands.Apply(w,a,new("extract"))!=null && a.Zone==3,"Extracted from the gallery");
                Go(72,20,-4);Go(72,6);
                Go(72,50,-4);Go(132,50);Go(132,55);Go(126,55);
                Go(126,70);Go(118,70);Go(118,56,roof);Go(118,70);
                Go(118,42,roof);Go(72,42,roof);Go(30,42,roof);
                Check(!m.Drops.Any(d=>d.Id==209),"Bridge cache not collected");
                foreach(var line in m.Lines)
                {
                    var probe=new Player{Zone=m.Id,X=line.X,Z=line.Z+2};
                    Check(line.Near(m,probe),"Unreachable console");
                    probe.Y=roof;
                    Check(!line.Near(m,probe),"Reached control from another floor");
                }
                Go(30,51,roof);Go(21,51,roof);Go(21,56,roof);
                Go(31,56,top);Go(21,56,roof);Go(21,51,roof);
                Go(12,51,roof);Go(12,50,roof);Go(12,42,roof);
                Check(!m.Drops.Any(d=>d.Id==500),"Upstairs cache not collected");
                Go(27,42);Go(12,42,roof);Go(27,42);Go(30,42);Go(30,55);Go(22,55);Go(22,62);
                Travel((int)m.StartX,(int)m.StartZ);
                var old=w.Balance;
                Check(a.Cargo>=10,"Missing cargo");Expedition.Extract(w,a);
                Check(a.Zone==0 && w.Balance>old,"Lost cargo");
            }
        }
        finally { File.Delete(file); }
    }
}

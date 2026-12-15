namespace Sdvig;

public readonly record struct Vertex(int X, int Z);
public record Bay(int Id, string Kind, int X, int Z, Vertex[] Points)
{
    public bool Contains(double x, double z)
    {
        bool inside = false;
        for (int i=0, j=Points.Length-1; i<Points.Length; j=i++)
        {
            var a=Points[i]; var b=Points[j];
            if ((a.Z>z)!=(b.Z>z) && x < (double)(b.X-a.X)*(z-a.Z)/(b.Z-a.Z)+a.X) inside=!inside;
        }
        return inside;
    }
}

// A is west or north of B. Release is the bay with the working control.
public record Passage(int Id, int A, int B, double X, double Z, bool Vertical, double Span, int Release);

internal static class Layout
{
    // Outdoor sectors are landmarks on one continuous apron. Only the buildings have walls.
    public static int YardAt(double x, double z) => z<=7 ? 14 : z>=52 ? 13 : x<15 ? 11 : x>61 ? 12 : z<25 ? 14 : 13;

    public static bool Valid(Sector map)
    {
        if ((map.District is {} site ? !site.Valid(map) : map.Width!=76 || map.Depth!=80) || map.Bays.Count!=14 ||
            map.Bays.Any(b=>b==null || b.Id is <1 or >14 || b.Points==null ||
                (b.Id<=10 ? b.Points.Length<4 || !b.Contains(b.X,b.Z) : b.Points.Length!=0)) ||
            map.Passages.Any(d=>d==null) || map.Passages.Count(d=>d.Release!=0)!=2) return false;
        var ids = map.Bays.Select(b=>b.Id).ToHashSet();
        return ids.Count==map.Bays.Count && map.RoomAt(map.StartX,map.StartZ)==13 &&
            map.Passages.Select(d=>d.Id).Distinct().Count()==map.Passages.Count &&
            map.Passages.All(d=>d.Id>0 && d.A!=d.B && ids.Contains(d.A) && ids.Contains(d.B) &&
                d.Span>=2.6 && (d.Release==0 || d.Release==d.A || d.Release==d.B)) &&
            map.Blocks.Where(b=>b.Gate!=0).All(b=>map.Passages.Any(d=>d.Id==b.Gate && d.Release!=0)) &&
            map.Lines.All(l=>l!=null && l.Room==map.RoomAt(l.X,l.Z));
    }

    // Clockwise footprints in the X/Z plane. The first opening faces the arrival road.
    static Vertex[] Plan(Sector map, bool flip)
    {
        int X(int x) => flip ? 76-x : x;
        void Bay(int x, int z, params int[] corners)
        {
            var points = new Vertex[corners.Length/2];
            for (int i=0;i<points.Length;i++) points[i]=new(X(corners[i*2]),corners[i*2+1]);
            if (flip) Array.Reverse(points);
            map.Bays.Add(new(map.Bays.Count+1,"",X(x),z,points));
        }
        Vertex[] entrances;
        switch (map.Goal)
        {
            case "relay":
                // The two wings enclose a deep delivery court.
                Bay(19,15, 10,14,15,9,28,9,28,22,10,22);
                Bay(36,14, 28,9,44,9,44,20,28,20);
                Bay(53,14, 44,7,60,7,65,12,65,20,44,20);
                Bay(15,31, 10,22,20,22,20,41,10,41);
                Bay(25,28, 20,22,28,22,28,20,35,20,35,31,30,31,30,37,20,37);
                Bay(42,25, 35,20,50,20,50,31,35,31);
                Bay(58,26, 50,20,65,20,65,34,54,34,54,31,50,31);
                Bay(25,42, 20,37,30,37,30,48,24,48,20,44);
                Bay(49,41, 44,31,54,31,54,48,44,48);
                Bay(59,41, 54,34,64,34,64,47,61,50,54,50);
                entrances=[new(39,31),new(53,7),new(10,33),new(65,26),new(27,48)];
                break;
            case "drone":
                // Staggered sheds, an offset yard and a projecting eastern annex.
                Bay(20,16, 11,10,28,10,28,22,16,22,11,17);
                Bay(34,19, 28,10,40,10,40,29,28,29);
                Bay(48,14, 40,8,51,8,56,13,56,20,40,20);
                Bay(48,26, 40,20,56,20,56,17,66,17,66,30,51,30,51,33,40,33);
                Bay(22,29, 16,22,28,22,28,36,16,36);
                Bay(35,36, 28,29,40,29,40,33,45,33,45,43,28,43);
                Bay(55,36, 45,33,51,33,51,30,63,30,63,42,45,42);
                Bay(14,42, 9,36,19,36,19,48,12,48,9,45);
                Bay(24,43, 19,36,28,36,28,43,32,43,32,50,19,50);
                Bay(52,47, 45,42,60,42,60,48,56,52,45,52);
                entrances=[new(36,43),new(20,10),new(9,41),new(66,23),new(52,52)];
                break;
            default:
                // Long cross-dock spanning bays 5 and 6.
                Bay(21,15, 11,14,16,9,29,9,29,21,11,21);
                Bay(36,14, 29,6,43,6,43,21,29,21);
                Bay(50,16, 43,12,57,12,57,21,43,21);
                Bay(60,26, 57,12,61,12,66,17,66,32,55,32,55,21,57,21);
                Bay(20,27, 11,21,36,21,36,31,26,31,26,34,11,34);
                Bay(42,27, 36,21,55,21,55,32,46,32,46,38,36,38);
                Bay(19,40, 11,34,26,34,26,46,15,46,11,42);
                Bay(31,39, 26,31,36,31,36,47,26,47);
                Bay(41,43, 36,38,46,38,46,48,36,48);
                Bay(53,39, 46,32,62,32,62,41,57,46,46,46);
                entrances=[new(31,47),new(36,6),new(11,28),new(66,24),new(52,46)];
                break;
        }
        map.StartX=X(entrances[0].X);
        map.Bays.Add(new(11,"west",6,35,[]));
        map.Bays.Add(new(12,"east",70,35,[]));
        map.Bays.Add(new(13,"entry",(int)map.StartX,(int)map.StartZ,[]));
        map.Bays.Add(new(14,"rail",38,3,[]));
        return entrances.Select(e=>new Vertex(X(e.X),e.Z)).ToArray();
    }

    readonly record struct Edge(bool Vertical, int Axis, int From, int To, int A, int B)
    {
        public int Length => To-From;
        public bool Outside => A==0 || B==0;
        public bool Has(Vertex p) => (Vertical ? p.X : p.Z)==Axis &&
            (Vertical ? p.Z : p.X)>From && (Vertical ? p.Z : p.X)<To;
    }

    // Split partially shared walls at T junctions, then join adjacent edges with the same neighbours.
    static List<Edge> Walls(Sector map)
    {
        var segments = new Dictionary<(bool vertical,int axis,int along),(int a,int b)>();
        foreach (var bay in map.Bays)
        for (int i=0;i<bay.Points.Length;i++)
        {
            var p=bay.Points[i]; var q=bay.Points[(i+1)%bay.Points.Length];
            if (p.X!=q.X && p.Z!=q.Z)
            {
                double angle=Math.Atan2(q.Z-p.Z,q.X-p.X);
                map.Blocks.Add(new((p.X+q.X)/2d,(p.Z+q.Z)/2d,Physics.Distance(p.X,p.Z,q.X,q.Z)+.16,.46,5,
                    Prop:"facade",Angle:angle));
                continue;
            }
            bool v=p.X==q.X;
            int first=v?p.Z:p.X, last=v?q.Z:q.X;
            for (int k=Math.Min(first,last);k<Math.Max(first,last);k++)
            {
                var key=(v,v?p.X:p.Z,k);
                var (a,b)=segments.GetValueOrDefault(key);
                segments[key]=(v==(first<last)) ? (bay.Id,b) : (a,bay.Id);
            }
        }
        var result=new List<Edge>();
        foreach (var ((v,axis,k),(a,b)) in segments.OrderBy(s=>s.Key))
        {
            if (result.Count>0 && result[^1] is var e && e.Vertical==v && e.Axis==axis && e.To==k && e.A==a && e.B==b)
                result[^1]=e with { To=k+1 };
            else result.Add(new(v,axis,k,k+1,a,b));
        }
        return result;
    }

    static int[] Distance(int origin, List<Edge> links)
    {
        int[] steps = Enumerable.Repeat(100, 15).ToArray();
        steps[origin] = 0;
        var queue = new Queue<int>();
        queue.Enqueue(origin);
        while (queue.TryDequeue(out var room))
            foreach (var e in links)
            {
                if (room != e.A && room != e.B) continue;
                int next = room == e.A ? e.B : e.A;
                if (steps[next] <= steps[room] + 1) continue;
                steps[next] = steps[room] + 1;
                queue.Enqueue(next);
            }
        return steps;
    }

    static void Openings(Sector map, Random rng, Vertex[] entrances)
    {
        var walls=Walls(map);
        var options=walls.Where(e=>!e.Outside && e.Length>=5)
            .GroupBy(e=>(Math.Min(e.A,e.B),Math.Max(e.A,e.B))).Select(g=>g.MaxBy(e=>e.Length)).ToArray();
        rng.Shuffle(options);
        // Keep all ten bays reachable indoors even while both service shutters are down.
        var links=new List<Edge>();
        var spare=new List<Edge>();
        foreach (var e in options.OrderByDescending(e=>(e.A,e.B) is (5,6) or (6,5)))
            if (Distance(e.A,links)[e.B]==100) links.Add(e);
            else spare.Add(e);
        int loops=Math.Min(spare.Count-2,rng.Next(1,3));
        if (links.Count!=9 || loops<1) throw new InvalidOperationException("Incomplete factory floor plan");
        links.AddRange(spare.Take(loops));
        int start=map.RoomAt(map.StartX,entrances[0].Z-1);
        var depth=Distance(start,links);
        var gates=spare.Skip(loops).OrderByDescending(e=>Distance(e.A,links)[e.B]+Math.Abs(depth[e.A]-depth[e.B]))
            .Take(2).ToArray();
        int n=0;
        foreach (var e in walls)
        {
            bool v=e.Vertical;
            int a=e.A,b=e.B;
            void Wall(double from, double to)
            {
                if (to<=from) return;
                double mid=(from+to)/2;
                map.Blocks.Add(new(v?e.Axis:mid,v?mid:e.Axis,v?.46:to-from,v?to-from:.46,5,
                    Prop:e.Outside?"facade":"wall"));
            }
            int entry=e.Outside ? Array.FindIndex(entrances,e.Has) : -1;
            bool gate=gates.Contains(e);
            if (entry<0 && !gate && !links.Contains(e)) { Wall(e.From,e.To); continue; }

            int center=(e.From+e.To)/2;
            double span;
            if (entry>=0)
            {
                var door=entrances[entry];
                center=v?door.Z:door.X;
                int yard=YardAt(door.X+(v?(a==0?-1:1):0),door.Z+(v?0:(a==0?-1:1)));
                if (a==0) a=yard; else b=yard;
                span=entry==0 ? 6.8 : entry==1 ? 4.4 : 3.8;
            }
            else if (gate) span=3.2;
            else if ((a,b) is (5,6) or (6,5)) span=8.4;
            else
            {
                int type=n++%4;
                span=type==0 ? 7.6 : type==1 ? 4.6 : 2.8;
                if (type>=2 && e.Length>=8) center+=rng.Next(2)==0?-1:1;
            }
            span=Math.Min(span,2*Math.Min(e.To-center,center-e.From)-1.2);
            Wall(e.From,center-span/2);
            Wall(center+span/2,e.To);
            double x=v?e.Axis:center,z=v?center:e.Axis;
            var passage=new Passage(map.Passages.Count+1,a,b,x,z,v,span,gate?(depth[a]>depth[b]?a:b):0);
            map.Passages.Add(passage);
            if (gate) map.Blocks.Add(new(x,z,v?.2:span,v?span:.2,4.1,Gate:passage.Id));
        }
    }

    static void Yard(Sector map, Random rng)
    {
        // Match every large outdoor prop to its collision footprint.
        foreach (int side in new[]{-1,1})
        {
            int X(int x)=>side<0 ? x : 76-x;
            foreach (int z in new[]{5,12,17,26,40,47,54,60,67,75})
                map.Blocks.Add(new(X(rng.Next(1,4)),z+rng.Next(-1,2),.62,.62,rng.Next(6,11),Prop:"tree"));
            map.Blocks.Add(new(X(10),56,.64,.64,9,Prop:"tree"));
            map.Blocks.Add(new(map.StartX+side*7,64+side,.64,.64,9,Prop:"tree"));
            map.Blocks.Add(new(map.StartX+side*11,68-side,.64,.64,7,Prop:"tree"));
            map.Blocks.Add(new(map.StartX+side*8,76,.64,.64,10,Prop:"tree"));
            map.Blocks.Add(new(X(9),69,.64,.64,10,Prop:"tree"));
            map.Blocks.Add(new(X(13),73,.64,.64,8,Prop:"tree"));
            map.Blocks.Add(new(X(18),61, .64,.64,8,Prop:"tree"));
            map.Blocks.Add(new(X(14),4, .64,.64,8,Prop:"tree"));
            map.Blocks.Add(new(X(24),3, .64,.64,10,Prop:"tree"));
            map.Blocks.Add(new(X(7),16,2,2,1.3,true));
            map.Blocks.Add(new(X(7),46,1.8,1.8,1.2,true));
            map.Blocks.Add(new(X(17),54,6.1,2.44,2.65,Prop:"container"));
            map.Blocks.Add(new(X(22),55,2,2,1.2,true));
        }
        int sign=map.StartX<38 ? 1 : -1;
        map.Blocks.Add(new(map.StartX+sign*11,55,7.6,2.55,3.2,Prop:"truck"));
        map.Blocks.Add(new(map.StartX-sign*6,51,1.7,1.7,1.25,true));
    }

    static void Equipment(Sector map, Bay bay, Random rng)
    {
        // Test the corners and reserve the clear area on either side of every doorway.
        var slots=(from dx in new[]{-5,5,-3,3,0} from dz in new[]{-3,3,-5,5}
                   select (x:bay.X+dx,z:bay.Z+dz)).ToArray();
        rng.Shuffle(slots);
        bool Place(double w,double d,double h,string? prop=null,double angle=0)
        {
            foreach (var (x,z) in slots)
            {
                double hw=w/2+.65,hd=d/2+.65;
                if (angle!=0) hd+=.7;
                if (!bay.Contains(x-hw,z-hd) || !bay.Contains(x-hw,z+hd) ||
                    !bay.Contains(x+hw,z-hd) || !bay.Contains(x+hw,z+hd) ||
                    map.Passages.Any(p=>Math.Abs(x-p.X)<hw+(p.Vertical?2.45:p.Span/2) &&
                                        Math.Abs(z-p.Z)<hd+(p.Vertical?p.Span/2:2.45)) ||
                    map.Blocks.Any(b=>Math.Abs(x-b.X)<hw+b.W/2+.45 && Math.Abs(z-b.Z)<hd+b.D/2+.45) ||
                    map.Drops.Any(t=>Math.Abs(t.X-x)<hw+.5 && Math.Abs(t.Z-z)<hd+.5)) continue;
                map.Blocks.Add(new(x,z,w,d,h,prop==null,Prop:prop,Angle:angle));
                return true;
            }
            return false;
        }
        switch (bay.Kind)
        {
            case "shelves": Place(2.9,1.3,3.55,"rack"); Place(1.3,2.9,3.55,"rack"); break;
            case "compressors": Place(2.2,2.2,3.4,"tank"); break;
            case "workshop": Place(2.75,1.3,1.14,"bench"); break;
            case "office": Place(3.9,.34,3.46,"screen",.44); Place(2.75,1.3,1.14,"bench"); break;
            case "conveyor": Place(2.9,1.3,3.55,"rack"); break;
            default: Place(2,2,2.4); break;
        }
        Place(2,2,1.2);
        if (bay.Id is 5 or 6) Place(3.9,.34,1.84,"screen",-.52);
    }

    public static void Build(Sector map, Random rng)
    {
        var entrances=Plan(map,rng.Next(2)==0);
        Openings(map,rng,entrances);
        Yard(map,rng);

        bool sorting=map.Goal=="sorting";
        int[] lines=[rng.Next(11,13),rng.Next(5,8),rng.Next(1,4)];
        int[] indoor=Enumerable.Range(1,10).ToArray();
        rng.Shuffle(indoor);
        string[] kinds=["shelves","compressors","workshop","freight","office"];
        rng.Shuffle(kinds);
        int contacts=sorting ? 0 : rng.Next(8,10);
        int relays=map.Goal=="relay" ? rng.Next(3,5) : 0;
        int[] goals=[11,12,..indoor.Take(Math.Max(0,contacts-2))];
        for (int i=0;i<contacts;i++)
        {
            var bay=map.Bays[goals[i]-1];
            bool relay=relays>0 && (i==0 || i>=contacts-relays+1);
            map.Targets.Add(Target.At(i,relay?"relay":"drone",bay.X,bay.Z,relay?140:82));
        }
        if (sorting)
        {
            foreach (int id in lines)
            {
                var bay=map.Bays[id-1];
                int n=map.Lines.Count+1;
                // Keep a free two-metre approach to the console from its southern side.
                int x=bay.X,z=bay.Z-2;
                map.Lines.Add(SortingLine.Create(rng,n,x,z,id));
                map.Blocks.Add(new(x,z,2.4,1.5,1.12,Line:n));
            }
        }
        else
        {
            var rare=map.Bays[rng.Next(3)];
            map.Drops.Add(new(50,rare.X+2,rare.Z-2,0,map.Goal=="relay"?"arc":"stasis"));
        }
        for (int i=0;i<12;i++)
        {
            var bay=map.Bays[i];
            if (i<10)
            {
                string kind=sorting && lines.Contains(bay.Id)?"conveyor":kinds[i%kinds.Length];
                bay=map.Bays[i]=bay with {Kind=kind};
            }
            map.Drops.Add(new(i,bay.X-2,bay.Z+2,rng.Next(2,4)));
            if (i<10) Equipment(map,bay,rng);
        }
        map.Required=sorting?3:relays>0?relays:contacts;
        map.Reward=Rubles.Unit*(sorting?12:5+map.Required*(relays>0?2:1));
    }
}

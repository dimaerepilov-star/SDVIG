namespace Sdvig;

// The survey and both collision systems use the very same tunnel centre lines.
// Positions are in metres, with positive Z towards the southern access shaft.
internal static class Collector
{
    static Lane Gallery(int width,params (int x,int z)[] route)=>
        new(width==4?"service":"tunnel",width,route.Select(p=>new Vertex(p.x,p.z)).ToArray());

    public static Lane[] Plan()=>[
        // Main gallery, from the southern shaft past the settling tanks.
        Gallery(8,(288,502),(288,460),(324,460),(324,416),(286,416),(286,354),(330,354),
            (330,304),(296,304),(296,240),(344,240),(344,188),(382,188),(382,134),(456,134),(456,100)),
        Gallery(6,(286,416),(228,416),(228,378),(176,378),(176,326),(126,326),(126,278),
            (164,278),(164,216),(122,216),(122,166),(88,166),(88,100),(116,100)),
        // West and east links to the neighbouring districts.
        Gallery(8,(10,256),(48,256),(48,290),(90,290),(90,256),(126,256),(126,278)),
        Gallery(8,(566,256),(518,256),(518,296),(482,296),(482,254),(428,254),(428,226),
            (390,226),(390,240),(344,240)),
        // Secondary collector, with a choice at each large pump room.
        Gallery(6,(324,416),(378,416),(378,372),(422,372),(422,324),(482,324),(482,296)),
        Gallery(6,(428,254),(428,184),(484,184),(484,142),(514,142),(514,94),(456,94),(456,100)),
        Gallery(6,(116,100),(176,100),(176,134),(222,134),(222,82),(276,82),(276,124),
            (332,124),(332,90),(382,90),(382,134)),
        Gallery(6,(164,216),(210,216),(210,180),(262,180),(262,214),(296,214),(296,240)),
        // Narrow bypasses, through the lower maintenance galleries.
        Gallery(4,(176,326),(226,326),(226,286),(264,286),(264,304),(296,304)),
        Gallery(4,(228,378),(254,378),(254,354),(286,354)),
        Gallery(4,(330,304),(374,304),(374,336),(422,336),(422,324)),
        Gallery(4,(222,134),(240,134),(240,180)),
        Gallery(4,(332,124),(332,152),(300,152),(300,188),(344,188)),
        Gallery(4,(122,166),(166,166),(166,134),(176,134)),
        Gallery(4,(176,378),(128,378),(128,412),(80,412),(80,360),(52,360),(52,314),(90,314),(90,290)),
        Gallery(4,(378,416),(378,454),(440,454),(440,414),(488,414),(488,374),(524,374),(524,324),(482,324))
    ];

    public static void Build(Sector m,int difficulty,Random random)
    {
        var district=m.District!;
        var rooms=district.Buildings;
        // Put doors on the through axis. The side walls remain available for
        // cabinets, and each bank has a free approach from the service aisle.
        void Room(int x,int z,bool pumps=false)
        {
            int a=pumps?12:8,b=pumps?10:7;
            rooms.Add(new(pumps?"pumpHall":"vault",x-a,z-b,x+a,z+b,5));
            void Solid(int dx,double dz,double w,double d,double height,string prop)=>
                m.Blocks.Add(new(x+dx,z+dz,w,d,height,Prop:prop));
            int side=random.Next(2)==0?1:-1;
            Solid(side*(a-2),-b+1,1.08,.56,1.93,"cabinet");
            Solid(-side*(a-2),-1,1.2,5,2.4,"rack");
            if(pumps)
            {
                Solid(-side*(a-3),b-3,1.08,.56,1.93,"cabinet");
                Solid(side*(a-3),b-3,3,1.2,.92,"bench");
            }
        }
        Room(324,438,true);
        Room(286,385);Room(330,330,true);Room(296,270);
        Room(344,214,true);Room(382,162);Room(456,117);
        Room(228,397);Room(176,350,true);Room(126,302);Room(164,246,true);
        Room(122,190);Room(88,134,true);Room(48,274);
        Room(378,394);Room(422,354);Room(428,209,true);Room(518,276);
        Room(514,118);Room(222,108,true);Room(276,102);Room(80,386);Room(440,434,true);
        Enclose(m);
        // Keep arrival points quiet. Each patrol starts in a distinct hall.
        foreach(var room in rooms.Where(b=>Distance(b)>95).OrderBy(_=>random.Next()).Take(5+difficulty))
        {
            double x=(room.X1+room.X2)*.5,z=(room.Z1+room.Z2)*.5;
            for(int i=-1;i<=1;i++)m.Targets.Add(Target.At(m.Targets.Count+1,"drone",x+i*1.35,z,100));
        }
        double Distance(Building b)=>Physics.Distance((b.X1+b.X2)*.5,(b.Z1+b.Z2)*.5,m.StartX,m.StartZ);
        m.Boundary();
    }

    // Replace the old open hall at the first unoccupied visit. The old
    // cabinets can contain player deposits. Move their actual contents instead
    // of granting a new loot roll or discarding items during a layout update.
    public static Sector Upgrade(World w,Sector old)
    {
        var m=RegionLayout.Build(old.Id,Routes.Get(8),old.Seed,w.Rules?.Difficulty??1);
        m.Generation=old.Generation;
        if(old.Caches==null)return m;
        Patrol.Start(w,m);
        m.Caches=[];
        foreach(var t in m.Targets.Where(t=>t.Rival!=null))Salvage.Dress(m,t,w.Rules);
        foreach(var b in m.Blocks.Where(b=>b.Prop=="cabinet"))
            m.Caches.Add(RegionLayout.Cabinet(m,b,m.Caches.Count+1));
        int cabinets=m.Caches.Count,at=0;
        foreach(var c in old.Caches.Where(c=>c.Kind=="cabinet"))
        {
            var into=m.Caches[at++%cabinets];
            into.Items.InsertRange(into.Discovered,c.Items);
            into.Discovered+=c.Discovered;
        }
        foreach(var team in old.Patrols??[])
            if(team.Errand is {} run)m.Caches[at++%cabinets].Items.AddRange(run.Bag.Items);

        // Keep ownership, individual search progress and stack ids of the
        // remaining bags. The through aisle in each hall is clear on both sides.
        var spots=m.District!.Buildings.SelectMany(r=>new[]{-4,0,4}
            .SelectMany(dz=>new[]{-2,2}.Select(dx=>new Waypoint((r.X1+r.X2)/2+dx,(r.Z1+r.Z2)/2+dz)))).ToArray();
        int next=0;
        foreach(var c in old.Caches.Where(c=>c.Kind!="cabinet" && c.Items.Count>0))
        {
            var p=spots[next++%spots.Length];
            m.Caches.Add(new Cache{Id=m.Caches.Count+1,Kind=c.Kind,Title=c.Title,Items=c.Items,
                Discovered=c.Discovered,Risk=c.Risk,X=p.X,Z=p.Z});
        }
        foreach(var d in old.Drops)
        {
            var p=spots[next++%spots.Length];
            m.Drops.Add(d with {X=p.X,Y=0,Z=p.Z});
        }
        return m;
    }

    // Unite all segment footprints before tracing the boundary. That leaves
    // turns, T-junctions and room entrances open, without clipping walls by hand.
    public static bool[,] Floor(Sector m)
    {
        int width=(int)m.Width,depth=(int)m.Depth;
        var open=new bool[width,depth];
        void Carve(int x1,int z1,int x2,int z2)
        {
            for(int x=Math.Max(0,x1);x<Math.Min(width,x2);x++)
                for(int z=Math.Max(0,z1);z<Math.Min(depth,z2);z++)open[x,z]=true;
        }
        foreach(var lane in m.District!.Trails)
        {
            int r=lane.Width/2;
            for(int i=1;i<lane.Nodes.Length;i++)
            {
                var a=lane.Nodes[i-1];var b=lane.Nodes[i];
                Carve(Math.Min(a.X,b.X)-r,Math.Min(a.Z,b.Z)-r,Math.Max(a.X,b.X)+r,Math.Max(a.Z,b.Z)+r);
            }
        }
        foreach(var b in m.District.Buildings)Carve(b.X1,b.Z1,b.X2,b.Z2);
        return open;
    }

    static void Enclose(Sector m)
    {
        int width=(int)m.Width,depth=(int)m.Depth;
        var open=m.District!.TunnelFloor(m);

        // A wall belongs to the streamed cell containing its centre. Keep spans
        // short enough to be resident before the player sees either endpoint.
        void Scan(bool across)
        {
            int rows=across?depth:width,columns=across?width:depth;
            for(int row=1;row<rows;row++)
            {
                int start=-1;
                for(int col=0;col<=columns;col++)
                {
                    bool wall=col<columns && (across?open[col,row-1]!=open[col,row]:open[row-1,col]!=open[row,col]);
                    if(start>=0 && (!wall || col-start==32))
                    {
                        double center=(start+col)*.5,length=col-start;
                        m.Blocks.Add(new(across?center:row,across?row:center,across?length:.6,across?.6:length,
                            5.2,Prop:"tunnelWall"));
                        start=-1;
                    }
                    if(wall && start<0)start=col;
                }
            }
        }
        Scan(true);
        Scan(false);
    }
}

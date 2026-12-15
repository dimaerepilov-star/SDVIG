namespace Sdvig;

// Feet are measured in metres above the yard. Decks and stairs use world coordinates
// so movement, the floor plans and the WebGL scene consume the same geometry.
public record Deck(double X1,double Z1,double X2,double Z2,double Y,string Kind)
{
    public bool Contains(double x,double z) => x>=X1 && x<=X2 && z>=Z1 && z<=Z2;
}
public record Stair(double X1,double Z1,double X2,double Z2,double From,double To,bool AlongX,bool Exterior=false)
{
    public bool Contains(double x,double z,double margin=0) =>
        x>=X1-margin && x<=X2+margin && z>=Z1-margin && z<=Z2+margin;
    public double Surface(double x,double z) => From+(To-From)*(AlongX?(x-X1)/(X2-X1):(z-Z1)/(Z2-Z1));
}
public record Road(int X1,int Z1,int X2,int Z2);
public record Hill(int X,int Z,int Rx,int Rz,double Rise);
public record Building(string Kind,int X1,int Z1,int X2,int Z2,double Height);

public sealed class District
{
    public const double Roof=5.21, Top=9.21, Below=-4;
    public int OffsetX { get; set; }=34;
    public int OffsetZ { get; set; }=16;
    public List<Deck> Decks { get; set; }=[];
    public List<Stair> Stairs { get; set; }=[];
    public List<Hill> Hills { get; set; }=[];
    public List<Building> Buildings { get; set; }=[];
    public Lane[] Trails { get; set; }=[];
    bool[,]? tunnelFloor;
    internal bool[,] TunnelFloor(Sector map)=>tunnelFloor??=Collector.Floor(map);
    public Road[] Roads { get; set; }=[
        new(19,60,25,67),new(25,61,40,67),new(32,52,40,58),new(112,58,130,67),new(104,61,112,67),
        new(104,39,112,45),new(104,27,126,33),new(120,33,126,34),new(34,19,110,24),
        new(57,3,64,19),new(80,3,87,19),new(36,75,41,95),new(103,75,108,95)
    ];

    // Broad phase for frequent footstep queries. Removing a shutter changes the block count.
    readonly Dictionary<(int col,int row),List<Block>> bins=[];
    int indexedCount=-1;
    internal List<Block> Nearby(List<Block> blocks,double x,double z)
    {
        if (indexedCount!=blocks.Count)
        {
            bins.Clear();
            foreach(var b in blocks)
            {
                double w=(b.Angle==0?b.W:b.W+b.D)*.5+Physics.Radius+.12;
                double d=(b.Angle==0?b.D:b.W+b.D)*.5+Physics.Radius+.12;
                for(int j=Row(b.Z-d);j<=Row(b.Z+d);j++)
                for(int i=Col(b.X-w);i<=Col(b.X+w);i++)
                    {
                    if(!bins.TryGetValue((i,j),out var cell))bins[(i,j)]=cell=[];
                    cell.Add(b);
                }
            }
            indexedCount=blocks.Count;
        }
        return bins.GetValueOrDefault((Col(x),Row(z)))??empty;
    }
    static readonly List<Block> empty=[];
    static int Row(double z)=>Math.Clamp((int)(z/8),0,128);
    static int Col(double x)=>Math.Clamp((int)(x/8),0,128);

    public bool Valid(Sector m) => m.Width==144 && m.Depth==120 && OffsetX==34 && OffsetZ==16 &&
        Roads is {Length:>0} && Roads.All(r=>r!=null && r.X1<r.X2 && r.Z1<r.Z2) &&
        Buildings is {Count:3} && Buildings.All(b=>b!=null && b.X2>b.X1 && b.Z2>b.Z1) &&
        Decks is {Count:>0} && Decks.All(d=>d!=null && d.X1<d.X2 && d.Z1<d.Z2 && d.Y is >=Below and <=Top) &&
        Stairs is {Count:6} && Stairs.All(s=>s!=null && s.X1<s.X2 && s.Z1<s.Z2 && s.From!=s.To) &&
        Hills is {Count:>0} && Hills.All(h=>h!=null && h.Rx>0 && h.Rz>0);

    // One-metre triangles with the same diagonal as the rendered height field.
    public double Height(double x,double z)
    {
        foreach (var hill in Hills)
        {
            if (Math.Abs(x-hill.X)>hill.Rx || Math.Abs(z-hill.Z)>hill.Rz) continue;
            double Node(double u,double v)
            {
                double t=Math.Max(0,1-Physics.Square((u-hill.X)/hill.Rx)-Physics.Square((v-hill.Z)/hill.Rz));
                return t*t*hill.Rise;
            }
            double a=Math.Floor(x),b=Math.Floor(z),u=x-a,v=z-b;
            double elevation=u+v<=1?Node(a,b)*(1-u-v)+Node(a+1,b)*u+Node(a,b+1)*v:
                Node(a+1,b+1)*(u+v-1)+Node(a+1,b)*(1-v)+Node(a,b+1)*(1-u);
            // Bounding boxes can touch where the sloped area of the first hill has ended.
            if (elevation>0)return elevation;
        }
        return 0;
    }

    public static void Expand(Sector m,Random rng)
    {
        var site=m.District=new District();
        int ox=site.OffsetX,oz=site.OffsetZ;
        m.Width=144; m.Depth=120;
        m.StartX+=ox; m.StartZ+=oz;
        m.Bays=m.Bays.Select(b=>b with {X=b.X+ox,Z=b.Z+oz,
            Points=b.Points.Select(p=>new Vertex(p.X+ox,p.Z+oz)).ToArray()}).ToList();
        m.Passages=m.Passages.Select(p=>p with {X=p.X+ox,Z=p.Z+oz}).ToList();
        m.Blocks=m.Blocks.Select(b=>b with {X=b.X+ox,Z=b.Z+oz}).ToList();
        m.Drops=m.Drops.Select(d=>d with {X=d.X+ox,Z=d.Z+oz}).ToList();
        foreach (var t in m.Targets) { t.X=t.HomeX+=ox; t.Z=t.HomeZ+=oz; }
        foreach (var l in m.Lines) { l.X+=ox; l.Z+=oz; }

        site.Hills=[
            new(18,88,17,21,5.2+rng.NextDouble()*1.7),new(126,91,17,22,4.4+rng.NextDouble()*2),
            new(18,15,17,18,4+rng.NextDouble()*2.2),new(126,15,17,17,5+rng.NextDouble()),
            new(48,106,14,10,2.4+rng.NextDouble()),new(97,106,14,10,2.4+rng.NextDouble())];
        site.Buildings=[new("dispatch",10,36,32,60,Top), new("depot",112,34,134,58,Roof), new("pump",64,2,80,18,4.4)];
        site.Stairs=[
            new(14,48,22,52,0,Below,true),new(122,48,130,52,Below,0,true),
            new(70,8,74,16,0,Below,false),
            new(14,40,25,44,Roof,0,true),new(23,54,30,58,Roof,Top,true),
            new(116,58,120,69,Roof,0,false,true)];
        site.BuildLevels(m);
        site.Rooftops(m);
        site.Furnish(m,rng);
    }

    void FloorWithOpening(int x1,int z1,int x2,int z2,double y,string kind,Stair hole)
    {
        void Slab(double a,double b,double c,double d)
        {
            if (a<c && b<d) Decks.Add(new(a,b,c,d,y,kind));
        }
        Slab(x1,z1,x2,hole.Z1);
        Slab(x1,hole.Z2,x2,z2);
        Slab(x1,hole.Z1,hole.X1,hole.Z2);
        Slab(hole.X2,hole.Z1,x2,hole.Z2);
    }

    static void Wall(Sector m,double x1,double z1,double x2,double z2,double floor,double h,string kind,double width=.32)
    {
        double dx=x2-x1,dz=z2-z1;
        if (dx==0 && dz==0)return;
        m.Blocks.Add(new((x1+x2)/2,(z1+z2)/2,dx==0?width:Math.Abs(dx),dz==0?width:Math.Abs(dz),h,Prop:kind,Y:floor));
    }

    void BuildLevels(Sector m)
    {
        // The three stairwells are genuine openings. Each slab ends at the lips of the stairs.
        for(int i=0;i<Buildings.Count;i++)
        {
            var b=Buildings[i];
            FloorWithOpening(b.X1,b.Z1,b.X2,b.Z2,0,b.Kind,Stairs[i]);
        }
        FloorWithOpening(10,36,32,60,Roof,"dispatch",Stairs[3]);
        FloorWithOpening(10,36,32,60,Top,"terrace",Stairs[4]);
        Decks.Add(new(112,34,134,58,Roof,"terrace"));
        Decks.Add(new(64,2,80,18,4.4,"cover"));
        Decks.Add(new(22,46,122,54,Below,"tunnel"));
        Decks.Add(new(68,16,76,46,Below,"tunnel"));

        // Vertical openings face the service roads. Upper east doorway leads to the bridge.
        void WallAt(int x1,int z1,int x2,int z2,double y,double h,string kind)=>Wall(m,x1,z1,x2,z2,y,h,kind);
        void Facade(Building b,double y,double h,int? north,int? south,int? west,int? east,int gap)
        {
            string kind=y>0?"loft":b.Kind;
            void Edge(int x1,int z1,int x2,int z2,int? door)
            {
                if (door is not int at) { WallAt(x1,z1,x2,z2,y,h,kind);return; }
                bool v=x1==x2;
                WallAt(x1,z1,v?x2:at-gap,v?at-gap:z2,y,h,kind);
                WallAt(v?x1:at+gap,v?at+gap:z1,x2,z2,y,h,kind);
                WallAt(v?x1:at-gap,v?at-gap:z1,v?x2:at+gap,v?at+gap:z2,y+3.12,h-3.12,"lintel");
            }
            Edge(b.X1,b.Z1,b.X2,b.Z1,north);
            Edge(b.X1,b.Z2,b.X2,b.Z2,south);
            Edge(b.X1,b.Z1,b.X1,b.Z2,west);
            Edge(b.X2,b.Z1,b.X2,b.Z2,east);
        }
        Facade(Buildings[0],0,Roof,null,22,null,55,2);
        Facade(Buildings[0],Roof,Top-Roof,null,null,null,42,2);
        Facade(Buildings[1],0,Roof,123,126,42,null,3);
        Facade(Buildings[2],0,4.4,null,null,6,6,2);

        void Tunnel(int x1,int z1,int x2,int z2)=>WallAt(x1,z1,x2,z2,Below,-Below,"tunnel");
        Tunnel(22,46,68,46); Tunnel(76,46,122,46); Tunnel(22,54,122,54);
        Tunnel(68,16,68,46); Tunnel(76,16,76,46);
        Tunnel(68,16,70,16); Tunnel(74,16,76,16);
        foreach (int x in new[]{22,122}) { Tunnel(x,46,x,48); Tunnel(x,52,x,54); }
        foreach (var s in Stairs)
        {
            double low=Math.Min(s.From,s.To),high=Math.Max(s.From,s.To);
            // Stone returns close the sides of the underground entrances. Rails guard open upper edges.
            foreach (double lateral in s.AlongX?new[]{s.Z1,s.Z2}:new[]{s.X1,s.X2})
            {
                double x1=s.AlongX?s.X1:lateral,x2=s.AlongX?s.X2:lateral;
                double z1=s.AlongX?lateral:s.Z1,z2=s.AlongX?lateral:s.Z2;
                if (low<0) Wall(m,x1,z1,x2,z2,low,high-low,"return");
                Wall(m,x1,z1,x2,z2,low,high-low+.94,"stringer",.12);
            }
            double x=s.From<s.To?s.X1:s.X2,z=s.From<s.To?s.Z1:s.Z2;
            if (!s.Exterior)
                Wall(m,s.AlongX?x:s.X1,s.AlongX?s.Z1:z,s.AlongX?x:s.X2,s.AlongX?s.Z2:z,high,.98,"rail",.12);
        }
        // Perimeter rails leave only the two actual staircase and bridge openings.
        void Guard(int x1,int z1,int x2,int z2,double y)=>Wall(m,x1,z1,x2,z2,y,1,"rail",.13);
        Guard(10,36,32,36,Top);Guard(10,36,10,60,Top);Guard(32,36,32,60,Top);Guard(10,60,32,60,Top);
        Guard(112,34,134,34,Roof);Guard(134,34,134,58,Roof);
        Guard(112,34,112,40,Roof);Guard(112,44,112,58,Roof);
        Guard(112,58,116,58,Roof);Guard(120,58,134,58,Roof);
    }

    void Rooftops(Sector m)
    {
        int west=32,east=112;
        while (west<72 && m.RoomAt(west+.01,42)>10) west++;
        while (east>72 && m.RoomAt(east-.01,42)>10) east--;
        Decks.Add(new(32,40,west,44,Roof,"bridge"));
        Decks.Add(new(east,40,112,44,Roof,"bridge"));
        foreach (var z in new[]{40,44})
        {
            Wall(m,32,z,west,z,Roof,1,"rail",.13);
            Wall(m,east,z,112,z,Roof,1,"rail",.13);
        }
        // Build parapets from the actual perimeter, cutting through both landings.
        foreach(var b in m.Blocks.Where(b=>b.Prop=="facade").ToArray())
        {
            if ((b.X==west||b.X==east) && b.D>b.W && b.Z+b.D*.5>40 && b.Z-b.D*.5<44)
            {
                if(b.Z-b.D*.5<40)Wall(m,b.X,b.Z-b.D*.5,b.X,40,Roof,.91,"parapet",.24);
                if(b.Z+b.D*.5>44)Wall(m,b.X,44,b.X,b.Z+b.D*.5,Roof,.91,"parapet",.24);
            }
            else m.Blocks.Add(b with {Y=Roof,H=.91,Prop="parapet"});
        }
        foreach(var p in m.Passages.Where(p=>p.A>10||p.B>10))
        {
            if (p.Vertical)
            {
                double start=p.Z-p.Span*.5,end=p.Z+p.Span*.5;
                if (start<40)Wall(m,p.X,start,p.X,Math.Min(40,end),Roof,.91,"parapet",.24);
                if (end>44)Wall(m,p.X,Math.Max(44,start),p.X,end,Roof,.91,"parapet",.24);
            }
            else Wall(m,p.X-p.Span*.5,p.Z,p.X+p.Span*.5,p.Z,Roof,.91,"parapet",.24);
        }
        foreach(var bay in m.Bays.Where(b=>b.Id<=10))
        {
            if (bay.Id==(m.Goal=="relay"?4:7))
            {
                foreach (var side in new[]{-1,1})
                    m.Blocks.Add(new(bay.X+side*2.53,bay.Z+(m.Goal=="relay"?3.4:-3.4),2.4,2.4,side>0?14.79:11.79,Prop:"stack",Y:Roof));
            }
            else if(Math.Abs(bay.Z-42)>6)
            {
                bool monitor=bay.Id%3==0 || bay.Id==5;
                m.Blocks.Add(new(bay.X,bay.Z,monitor?6.83:3.88,monitor?4.83:1.04,monitor?1.95:1.42,
                    Prop:monitor?"skylight":"vent",Y:Roof));
            }
        }
        // Keep the crossing itself clear of trucks, trees and rooftop machinery.
        m.Blocks.RemoveAll(b=>b.Prop=="tree" && (Math.Abs(b.Z-42)<3.8 || OnRoad(b.X,b.Z)));
    }

    bool OnRoad(double x,double z) => Roads.Any(r=>x>r.X1-.6 && x<r.X2+.6 && z>r.Z1-.6 && z<r.Z2+.6);

    void Furnish(Sector m,Random rng)
    {
        void Prop(int x,int z,double w,double d,double h,string kind,double y=0) =>
            m.Blocks.Add(new(x,z,w,d,h,Prop:kind,Y:y));
        void Cargo(int x,int z,double y=0) =>
            m.Blocks.Add(new(x,z,2,2,rng.Next(2)==0?1.2:2.4,true,Y:y));
        void Supply(int id,double y,params (int x,int z)[] options)
        {
            var (x,z)=options[rng.Next(options.Length)];
            m.Drops.Add(new(id,x,z,rng.Next(4,8),Y:y));
        }

        // Dispatch building, loading depot and the north pump house. Furniture stays
        // away from the straight approaches at the ends of every stair flight.
        Prop(13,57,2.75,1.3,1.14,"bench"); Prop(29,38,2.9,1.3,3.55,"rack");
        Prop(27,49,1.3,2.9,3.55,"rack");
        Prop(16,54,2.75,1.3,1.14,"bench",Roof);
        Prop(27,47,2.75,1.3,1.14,"bench",Roof);
        Prop(21,46,3.9,.34,1.85,"screen",Roof);
        Cargo(13,38,Roof);Cargo(18,38,Top);
        Prop(14,50,3.88,1.04,1.42,"vent",Top);
        Prop(132,38,1.3,2.9,3.55,"rack");
        Prop(115,37,2.2,2.2,3.4,"tank");
        Prop(116,51,2.9,1.3,3.55,"rack");
        Prop(127,39,3.88,1.04,1.42,"vent",Roof);
        Prop(125,52,2.2,2.2,3.4,"tank",Roof);
        Prop(67,14,2.2,2.2,3.4,"tank");Prop(77,14,2.2,2.2,3.4,"tank");
        Prop(90,9,4.2,4.2,15,"tower");
        m.Blocks.Add(new(m.StartX-4.35,m.StartZ-8.5,.23,.23,3.42,Prop:"guide"));
        foreach(var x in new[]{36,55,91,109})Cargo(x,rng.Next(2)==0?48:52,Below);
        Cargo(rng.Next(2)==0?70:74,31,Below);
        Cargo(rng.Next(2)==0?25:29,57);
        Cargo(rng.Next(2)==0?115:119,55);
        Cargo(rng.Next(2)==0?115:120,37,Roof);

        Supply(200,0,(18,55),(28,54),(27,40));
        Supply(201,Roof,(29,50),(20,56),(13,47));
        Supply(202,Top,(14,42),(22,49),(28,40));
        Supply(203,Below,(29,50),(44,51),(61,48));
        Supply(204,Below,(72,22),(73,40),(70,36));
        Supply(205,Below,(84,50),(99,51),(116,49));
        Supply(206,0,(129,55),(125,45),(117,45));
        Supply(207,Roof,(129,47),(120,48),(131,55));
        Supply(208,0,(67,10),(77,10),(72,5));
        Supply(209,Roof,(54,42),(68,42),(81,42),(93,42));
        // Outer hills and small groves are traversable. The two signal posts have supply cases.
        for(int i=0;i<Hills.Count;i++)
        {
            var hill=Hills[i];
            if (i<2)
            {
                int x=hill.X+rng.Next(-2,3),z=hill.Z+rng.Next(-2,3);
                Supply(210+i,Height(x,z),(x,z));
                Prop(hill.X+4,hill.Z,.43,.43,6,"marker",Height(hill.X+4,hill.Z));
            }
            for(int j=0;j<20;j++)
            {
                int x=hill.X+rng.Next(-hill.Rx,hill.Rx+1),z=hill.Z+rng.Next(-hill.Rz,hill.Rz+1);
                if (x<2||x>142||z<2||z>114||Math.Abs(x-hill.X)<2.7||Math.Abs(z-hill.Z)<2.9||
                    Height(x,z)<.06 || OnRoad(x,z) || m.Blocks.Any(b=>Physics.Square(x-b.X)+Physics.Square(z-b.Z)<7) ||
                    m.Drops.Any(d=>Physics.Square(x-d.X)+Physics.Square(z-d.Z)<7))continue;
                bool rock=rng.Next(4)==0;
                Prop(x,z,rock?1.8:.61,rock?1.8:.61,rock?1.2:rng.Next(6,11),rock?"rock":"tree",Height(x,z));
            }
        }
        // Keep one patrol in sight on the approach to the assembly shop.
        // Leave the starting circle outside its contact radius.
        if(m.Goal=="drone")
        {
            var patrol=m.Targets[2];
            patrol.X=patrol.HomeX=m.StartX+1;
            patrol.Z=patrol.HomeZ=m.StartZ-18;
        }
        // Give the secondary buildings a role in the regular contracts as well.
        if (m.Goal!="sorting")
        {
            var objective=m.Targets.Last(t=>t.Kind==m.Goal);
            int x=m.Goal=="relay"?22:125,z=m.Goal=="relay"?55:42;
            objective.X=objective.HomeX=x; objective.Z=objective.HomeZ=z;
        }
    }
}

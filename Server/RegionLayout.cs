namespace Sdvig;

// The world owns the permanent footprint and the contents. A client can discard and
// re-create the scenery for any 64 m cell without rolling another piece of loot.
public static class RegionLayout
{
    static readonly string[][] Uses=[
        ["garage","cottage","post","yard"],
        ["store","depotHall","store","yard"],
        ["cottage","clinic","cottage","shop"],
        ["mill","power","depotHall","mill"],
        ["station","depotHall","store","yard"],
        ["cabin","sawmill","cabin","post"],
        ["office","clinic","office","shop"]
    ];
    public static bool Valid(Sector m,Destination r)
    {
        if(m.Width!=r.Width || m.Depth!=r.Depth || m.StartX!=r.Width/2 || m.StartZ!=r.Depth-32 ||
            m.District is not {} d || d.Roads==null || d.Trails is not {Length:>0} ||
            d.Trails.Any(l=>l==null || l.Width is <2 or >12 || l.Nodes is not {Length:>=2 and <=48} ||
                l.Nodes.Any(n=>n.X<0 || n.Z<0 || n.X>r.Width || n.Z>r.Depth)) || d.Buildings is not {Count:>0} ||
            d.Hills==null || d.Stairs==null || d.Decks==null || m.Blocks==null ||
            m.Blocks.Count>6000 || m.Targets==null || m.Targets.Count>48 ||
            d.Buildings.Any(b=>b==null || b.X1<0 || b.X2>m.Width || b.X2<=b.X1 ||
                b.Z1<0 || b.Z2>m.Depth || b.Z2<=b.Z1 || b.Height<=0) ||
            d.Hills.Any(h=>h==null || h.Rx<=0 || h.Rz<=0 || !double.IsFinite(h.Rise)) ||
            d.Roads.Any(a=>a==null || a.X2<=a.X1 || a.Z2<=a.Z1) ||
            m.Blocks.Any(b=>b==null || !double.IsFinite(b.X+b.Z+b.W+b.D+b.Y+b.H+b.Angle) ||
                b.W<=0 || b.D<=0 || b.H<=0 || b.W>m.Width+2 || b.D>m.Depth+2))return false;
        return Physics.Clear(m,m.StartX,m.StartZ) && Routes.Crossings(r.Id).All(g=>Physics.Clear(m,g.X,g.Z));
    }

    public static Sector Build(int id,Destination r,int seed,int difficulty=1)
    {
        int w=r.Width,h=r.Depth,cx=w/2,cz=h/2;
        var rng=new Random(seed);
        var d=new District{OffsetX=0,OffsetZ=0,Roads=[]};
        var m=new Sector{Id=id,Seed=seed,Goal="region",Region=r.Id,Theme=r.Id is 3 or 6?"ice":"amber",
            Width=w,Depth=h,StartX=cx,StartZ=h-32,Required=1,District=d,HasServiceArea=true};
        bool woodland=r.Id==6;
        d.Trails=RegionTrails.Plan(r);
        if(r.Id==8)
        {
            Collector.Build(m,difficulty,rng);
            return m;
        }
        double Space(int x,int z)
        {
            double near=double.MaxValue;
            foreach(var lane in d.Trails)near=Math.Min(near,lane.Clearance(x,z));
            return near;
        }
        void Solid(double x,double z,double width,double depth,double height,string prop,double y=0)
            =>m.Blocks.Add(new(x,z,width,depth,height,Prop:prop,Y:y));
        void BuildingAt(string kind,int x,int z,int a,int b,int height)
        {
            int x1=x-a,z1=z-b,x2=x+a,z2=z+b;
            d.Buildings.Add(new(kind,x1,z1,x2,z2,height));
            // Walk-through, double-ended halls. The central aisle is always clear.
            double wing=a-1.8;
            foreach(int edge in new[]{z1,z2})
            {
                Solid(x1+wing/2,edge,wing,.36,height,"outer");
                Solid(x2-wing/2,edge,wing,.36,height,"outer");
                Solid(x,edge,3.6,.36,height-2.85,"header",2.85);
            }
            foreach(int edge in new[]{x1,x2})Solid(edge,z,.36,b*2,height,"outer");
            Solid(x-a*.55,z-b+1,1.08,.56,1.93,"cabinet");
            if(b>9)
            {
                Solid(x+a*.54,z-2,2,Math.Max(4,b-4),2.6,"rack");
                Solid(x-a*.55,z+3,4,1.3,1.15,"bench");
                Solid(x+4,z+b-4,1.08,.56,1.93,"cabinet");
            }
            else Solid(x+a*.56,z+.7,2.4,.85,.85,"bench");
        }
        var patrols=new List<(double x,double z)>();
        var kinds=Uses[r.Id-1];
        // Distances are measured forward from the southern exit. Keep the road
        // and the cabinet accessible on either side of the approach.
        void At(double dx,double ahead,double w,double d,double height,string kind)
            =>Solid(cx+dx,h-32-ahead,w,d,height,kind);
        void House(string kind,int dx,int ahead,int a,int b,int high)
            =>BuildingAt(kind,cx+dx,h-32-ahead,a,b,high);
        if(r.Id!=4)
        {
            At(-6,6,1.08,.56,1.93,"cabinet");
            At(-6,6.55,3,.34,2.36,"kiosk");
        }
        switch(r.Id)
        {
            case 1:
                House("post",-16,7,7,6,4);House("garage",24,27,11,8,6);
                At(8,11,5.9,2.45,2.64,"truck");At(-12,37,4.8,4.8,17,"waterTower");
                for(int i=0;i<4;i++)At(-7.3,15+i*5.4,.55,.55,6+i%2*2,"tree");
                break;
            case 2:
                House("depotHall",-29,24,12,17,9);House("store",25,40,15,12,7);
                for(int j=0;j<3;j++)
                {
                    At(-10.8,15+j*5,7,2.65,j==1?2.65:5.3,"freight");
                    At(10.5,4+j*6,7,2.7,j==2?5.3:2.65,"freight");
                }
                At(-7.1,35,1.45,3,9.35,"hoist");
                At(7.1,35,1.45,3,9.35,"hoist");
                break;
            case 3:
                House("shop",-18,17,8,6,4);House("cottage",26,23,8,9,4);
                House("cottage",-20,43,9,8,4);
                At(7.4,9,3.4,6.8,3.45,"shelter");
                for(int i=0;i<3;i++)At(-7,15+i*8,.48,.48,7+i,"tree");
                At(15,30,.51,.51,10,"tree");At(26,42,4.9,2.25,1.9,"van");
                break;
            case 4:
                House("mill",-27,22,15,14,10);House("power",28,11,13,10,7);
                foreach(double dx in new[]{-7.6,8.2})At(dx,20,.92,1.22,6.6,"pipePier");
                At(-11,46,6.9,6.9,13.6,"silo");At(-20,46,6.9,6.9,13.6,"silo");
                At(8,8,5.9,2.45,2.64,"truck");At(10,14,5,2.4,2.42,"container");
                break;
            case 5:
                House("station",23,25,12,15,8);
                At(-10,24,3.94,34,4.76,"carriage");
                for(int j=0;j<4;j++)At(7.3,8+j*8,.46,.46,4.6,"platform");
                At(-7,10,.52,.52,6.2,"railSignal");
                break;
            case 6:
                House("cabin",-22,13,8,6,4);House("sawmill",30,31,12,10,7);
                At(7.8,10,4.35,7.3,2.35,"logs");
                for(int i=0;i<6;i++)
                {
                    At(-6.5-i*.81,10+i*3.23,.64,.64,11+i%3*2,"fir");
                    At(6.5+i*1.72,17+i*3.58,.64,.64,12+i%2*4,"fir");
                }
                At(11,38,4.35,7.3,2.35,"logs");At(-5,40,.68,.68,13,"fir");
                break;
            case 7:
                House("office",-27,34,14,12,13);House("clinic",25,19,13,12,8);
                At(-9,16,3.6,3.6,5.35,"monument");
                for(int i=0;i<5;i++)At(7.1,9+i*6,.49,.49,6.5+i%2*2,"tree");
                At(-7,32,2.1,11,.74,"planter");At(7,44,2.1,11,.74,"planter");
                break;
        }
        var approach=m.Blocks.ToArray();
        int count=r.Id switch {1=>26,2=>29,3=>39,4=>33,5=>30,6=>17,7=>35,_=>32};
        bool TooNear(int x,int z,double a,double b)=>d.Buildings.Any(t=>
            x+a>t.X1 && x-a<t.X2 && z+b>t.Z1 && z-b<t.Z2) ||
            approach.Any(t=>Math.Abs(t.X-x)<t.W*.5+a && Math.Abs(t.Z-z)<t.D*.5+b);
        // Lots follow the road network with setbacks. Variations in distance, size and
        // clustering leave clearings, separate neighborhoods and service yards.
        for(int tries=0;d.Buildings.Count<count && tries<3200;tries++)
        {
            int number=d.Buildings.Count;
            string kind=kinds[number%kinds.Length];
            bool home=kind is "cottage" or "cabin" or "post";
            bool industrial=kind is "mill" or "store" or "sawmill" or "depotHall" or "vault" or "power";
            int a=home?rng.Next(6,9):industrial?rng.Next(13,21):rng.Next(9,15);
            int b=home?rng.Next(6,9):industrial?rng.Next(11,17):rng.Next(8,12);
            int height=home?4:industrial?rng.Next(7,11):kind=="office"?10:6;
            int x=rng.Next(a+12,w-a-12),z=rng.Next(b+12,h-b-12);
            if(Physics.Distance(x,z,cx,h-32)<65 || TooNear(x,z,a+8,b+12))continue;
            double radius=Math.Sqrt(a*a+b*b),gap=Space(x,z);
            if(gap<radius+3 || gap>radius+(woodland?48:tries<800?22:47))continue;
            BuildingAt(kind,x,z,a,b,height);
            patrols.Add((x,z+b+5));
            if(rng.Next(4)!=0)
            {
                Solid(x+a-3,z+b+4,4.7,2.1,2.1,rng.Next(3)==0?"truck":"van");
                if(a>10)Solid(x-a+3,z+b+3.1,5,2.38,2.42,rng.Next(3)==0?"tank":"container");
            }
        }
        {
            int hills=woodland?60:r.Id==1?29:19;
            for(int i=0;i<1200 && d.Hills.Count<hills;i++)
            {
                int rx=rng.Next(11,woodland?58:44),rz=rng.Next(10,woodland?53:39);
                int x=rng.Next(4,w-4),z=rng.Next(4,h-4);
                if(Space(x,z)<Math.Max(rx,rz)+2 || TooNear(x,z,rx+7,rz+9) ||
                    d.Hills.Any(a=>Math.Abs(x-a.X)<a.Rx+rx-1 && Math.Abs(z-a.Z)<a.Rz+rz-1))continue;
                double maxHeight=Math.Min(rx,rz)*(woodland?.34:.27);
                d.Hills.Add(new(x,z,rx,rz,Math.Round(maxHeight*(.54+rng.NextDouble()*.45),3)));
            }
        }
        int trees=woodland?1570:r.Id is 1 or 3?543:302;
        var clusters=Enumerable.Range(0,woodland?93:48).Select(_=>(x:rng.Next(3,w-3),z:rng.Next(3,h-3))).ToArray();
        int placed=0;
        for(int i=0;i<(trees+90)*6 && placed<trees+90;i++)
        {
            int x=rng.Next(4,w-4),z=rng.Next(4,h-4);
            bool tree=placed<trees;
            if(tree && i%4!=0)
            {
                var cl=clusters[rng.Next(clusters.Length)];
                x=cl.x+rng.Next(-22,23);z=cl.z+rng.Next(-21,22);
                if(x<4 || z<4 || x>w-4 || z>h-4)continue;
            }
            double gap=Space(x,z);
            if(gap<(tree?2:5) || TooNear(x,z,4,9) ||
                Physics.Distance(x,z,cx,h-32)<23 ||
                m.Blocks.Any(v=>Math.Abs(v.X-x)<v.W*.5+(tree?2:4) && Math.Abs(v.Z-z)<v.D*.5+(tree?2:4)))continue;
            double y=Math.Round(d.Height(x,z),4);
            if(tree)Solid(x,z,.51,.51,rng.Next(5,14),woodland && placed%3!=0?"fir":"tree",y);
            else if(y>.2 || gap>25 || woodland)Solid(x,z,1.65,1.61,1.35,"rock",y);
            else if(r.Id is 2 or 4 or 5 && i%2==0)Solid(x,z,6,2.6,2.6,"container");
            else if(i%4==0)Solid(x,z,5,2.4,2.25,"van");
            else Solid(x,z,1.2,1.2,1.65,"tank");
            placed++;
        }
        // There must be three ordinary routes available even in a quiet new district.
        // The fixed guard at a special post never leaves for a supply drop.
        int groups=Math.Max(r.Id is 2 or 4 or 5?4:3,1+difficulty+(r.Id+1)/2);
        foreach(var point in patrols.Where(v=>Physics.Distance(v.x,v.z,m.StartX,m.StartZ)>75)
            .OrderBy(_=>rng.Next()).Take(groups))
        {
            int size=r.Id<4?2:3;
            for(int n=0;n<size;n++)
            {
                double x=point.x+(n==0?0:n==1?1.31:-1.31),z=point.z;
                if(!Physics.Clear(m,x,z))continue;
                m.Targets.Add(Target.At(m.Targets.Count+1,"drone",x,z,100));
            }
        }
        m.Boundary();
        return m;
    }

    internal static Cache Cabinet(Sector m,Block b,int id)=>new()
    {
        Id=id,X=b.X,Y=b.Y,Z=b.Z+.43,Kind="cabinet",Title="Шкаф",Risk=Salvage.RiskAt(m,b.X,b.Y,b.Z)
    };

    internal static void Stock(Locker vault,Sector m)
    {
        if(SettlementCampaign.StockControl(vault,m))return;
        var rng=new Random(m.LootSeed^17223);
        var sites=m.Caches!;
        string[] supplies=["bolts","nails","cloth","tape","fuse","lamp","wire","seal","metal"];
        var cabinets=m.Blocks.Where(b=>b.Prop=="cabinet");
        if(m.Settlement is {} settlement)
        {
            var flat=settlement.Points.Single(p=>p.Id=="flat");
            cabinets=cabinets.Append(new Block(flat.X,flat.Z-.43,1,1,1));
        }
        foreach(var b in cabinets)
        {
            var room=m.District!.Buildings.Find(p=>b.X>=p.X1 && b.X<=p.X2 && b.Z>=p.Z1 && b.Z<=p.Z2);
            string pool=room?.Kind switch{
                "mill" or "sawmill"=>"conveyor","depotHall" or "station" or "yard"=>"freight",
                "power" or "pumpHall" or "vault"=>"compressors","store" or "shop"=>"shelves",
                "office" or "clinic" or "cottage" or "cabin" or "post"=>"office",_=>"workshop"};
            var box=Cabinet(m,b,sites.Count+1);
            box.Items.Add(PlantGoods.Pick(vault,pool,rng,true));
            string item=room?.Kind=="clinic"?"aid":supplies[rng.Next(supplies.Length)];
            box.Items.Add(vault.Create(item,Math.Min(Goods.ByKey[item].Cap,rng.Next(1,4))));
            if(room?.Kind=="clinic")box.Items.Add(vault.Create((box.Id+m.Region)%3==0?"splint":"bandage"));
            if(room!=null && rng.Next(4)==0)box.Items.Add(PlantGoods.Pick(vault,pool,rng));
            if(room!=null && rng.Next(12)==0 && m.Region>=4)
                box.Items.Add(vault.Create(pool=="compressors"?"relayUnit":"bearing"));
            sites.Add(box);
        }
    }
}

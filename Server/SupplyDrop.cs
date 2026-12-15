namespace Sdvig;

// A single optional order for the crew. Taking it twice never stacks the bonus.
// The roll is made on the server and consumed before announcing a flight.
public sealed class AirContract
{
    public const int BaseChance=5,OrderChance=15;
    public bool Accepted {get;set;}
    public int Serial {get;set;}
    public int Rolls {get;set;}
    public object View()=>new {Accepted,Serial,normal=BaseChance,ordered=OrderChance,value=Outing.ParcelValue};
    public string? Accept(World w,Player p,int serial)
    {
        if(p.Zone!=0 || p.Relations==null || Accepted || serial!=Serial)return "Заказ уже изменился.";
        Accepted=true;
        Serial++;
        w.Report($"{p.Name} взял заказ на вывоз груза. Шанс сброса для смены повышен до {OrderChance}%.");
        foreach(int id in w.Online)w.Notices.Add(new(id,w.Log[0],"ok"));
        return null;
    }
    public void Complete(World w)
    {
        Accepted=false;
        Serial++;
        foreach(int id in w.Online)w.Notices.Add(new(id,"Заказ Коменданта закрыт. Груз доставлен.","ok"));
        w.Changed=true;
    }
    public bool Draw(int seed)
    {
        // Avoid correlated successive results on repeat visits to the same district.
        uint key=unchecked((uint)seed+0x9e3779b9u*(uint)++Rolls);
        key=unchecked((key^(key>>16))*0x85ebca6bu);
        key=unchecked((key^(key>>13))*0xc2b2ae35u);
        int value=(int)((key^(key>>16))%100);
        return value<(Accepted?OrderChance:BaseChance);
    }
}

public sealed class SupplyDrop
{
    public const double Descent=16;
    public Waypoint Site {get;set;}
    public int[] Teams {get;set;}=[];
    public double Landing {get;set;}
    public int Box {get;set;}
    public bool Freight {get;set;}
    public int Manifest {get;set;}

    public bool Called(int team)=>Array.IndexOf(Teams,team)>=0;
    public object View(Sector map)=>new {Site.X,Site.Z,y=map.Paths.Ground(Site),Box,
        left=Math.Round(Math.Max(0,Landing-map.Time),3),duration=Descent,Freight};
    public bool Valid(Sector m)=>Routes.Known(m.Region) && m.Region!=8 && Manifest>0 && m.Patrols!=null && Teams is {Length:3} &&
        Teams.Distinct().Count()==3 && Teams.All(id=>id>=1 && id<=m.Patrols.Count && m.Patrols[id-1] is {Errand:null,Task:not "post"}) &&
        double.IsFinite(Landing+Site.X+Site.Z) && Landing>0 && Site.X>0 && Site.X<m.Width && Site.Z>0 && Site.Z<m.Depth &&
        (Box==0 ? Landing<=m.Time+Descent+.001 :
            Box>0 && Box<=m.Caches?.Count && m.Caches[Box-1] is {Kind:"airdrop"} box &&
            box.X==Site.X && box.Z==Site.Z && Landing<=m.Time+.001);

    internal Waypoint Rally(Sector map,int team,int place)
    {
        double angle=Array.IndexOf(Teams,team)*Math.Tau/3+place*.48;
        for(int i=0;i<8;i++)
        {
            double a=angle+i*.75,d=4+place*.92;
            var point=Site.Offset(d*Math.Cos(a),d*Math.Sin(a));
            if(map.Paths.Free(point) && map.Paths.Clear(Site,point))return point;
        }
        return Site;
    }

    static SupplyDrop? Choose(Sector map,IEnumerable<Player> players)
    {
        // Choose a clearing beside an existing patrol. The other two teams
        // must be distinct, alive, available and able to walk to this site.
        var groups=map.Targets.Where(t=>t.Hp>0 && t.Rival is {Team:>0,Focus:0,Memory:<=0} &&
            t.Rival.Calm<=map.Time && t.Rival.Startle<=map.Time)
            .GroupBy(t=>t.Rival!.Team).Where(g=>g.Count()>=2 && map.Patrols![g.Key-1].Errand==null &&
                map.Patrols[g.Key-1].BusyUntil<=map.Time)
            .Select(g=>(team:map.Patrols![g.Key-1],loc:Waypoint.At(g.First()),members:g.ToArray())).ToArray();
        if(groups.Length<3)return null;
        var path=new List<Waypoint>();
        var buildings=map.District!.Buildings;
        foreach(var local in groups.OrderBy(g=>players.Min(p=>g.loc.Distance(new(p.X,p.Z)))))
        {
            if(local.team.Task=="post" || local.members.Count(t=>Waypoint.At(t).Distance(local.loc)<=9)<2)continue;
            for(int i=0;i<12;i++)
            {
                double a=i*Math.Tau/12;
                var point=local.loc.Offset(5.5*Math.Sin(a),5.5*Math.Cos(a));
                if(!map.Paths.Free(point) || !map.Paths.Clear(local.loc,point) ||
                    point.Distance(new(map.StartX,map.StartZ))<28 ||
                    players.Any(p=>p.Zone==map.Id && point.Distance(new(p.X,p.Z))<24) ||
                    buildings.Any(b=>point.X>=b.X1-4 && point.X<=b.X2+4 && point.Z>=b.Z1-4 && point.Z<=b.Z2+4) ||
                    map.Caches!.Any(b=>point.Distance(new(b.X,b.Z))<6) ||
                    map.Blocks.Any(b=>Math.Abs(point.X-b.X)<b.W*.5+(b.H>4?4:1.6) && Math.Abs(point.Z-b.Z)<b.D*.5+(b.H>4?4:1.6)))continue;
                var incoming=groups.Where(g=>g.team!=local.team && g.team.Task!="post" && g.loc.Distance(point)>16)
                    .OrderBy(g=>g.loc.Distance(point))
                    .Where(g=>map.Paths.Plan(g.loc,point,path)).Take(2).ToArray();
                if(incoming.Length==2)return new SupplyDrop{Site=point,Teams=[local.team.Id,incoming[0].team.Id,incoming[1].team.Id]};
                break;
            }
        }
        return null;
    }

    static bool NeedsCargo(World w,IEnumerable<Player> players)=>w.Locker!.Dispatch.Accepted ||
        (w.Rules==null && w.Locker.Orders is {Chapter:1,Step:1}) || players.Any(p=>p.Relations?.Seats[1] is {Active:true} seat &&
            Factions.Current(1,seat).Event=="parcel");

    internal static void Tick(World w,Sector m,IEnumerable<Player> players)
    {
        if(m.Region==8)return; // The collector is entirely underground.
        void ShareRoll()
        {
            foreach(var p in players)if(p.Zone==m.Id && !p.AirChecked){p.AirChecked=true;w.Changed=true;}
        }
        if(m.Air is {} flight)
        {
            ShareRoll();
            if(flight.Box==0 && m.Time>=flight.Landing)flight.Land(w,m);
            if(flight.Box!=0 && m.Caches![flight.Box-1].Items.Count==0)
            {
                foreach(var team in m.Patrols!)if(flight.Called(team.Id))team.LeftAt=m.Time;
                m.Air=null;
                w.Changed=true;
            }
            return;
        }
        if(!players.Any(p=>p.Zone==m.Id && !p.AirChecked))return;
        // A late join, crossing a district border, or reconnecting cannot buy another roll.
        if(players.Any(p=>p.Zone==m.Id && p.AirChecked)){ShareRoll();return;}
        if(m.Time<m.NextAirCheck || !players.Any(p=>p.Zone==m.Id && !p.Arriving && !p.Down && p.TripTime>=22))return;
        // Check feasibility before consuming the single draw. A patrol inside a
        // building can reach a clearing later without reducing the stated chance.
        m.NextAirCheck=m.Time+4;
        if(m.Patrols!.Count(g=>g.Task!="post" && g.Errand==null)<3)return;
        var drop=Choose(m,players);
        if(drop==null)return;
        ShareRoll();
        var contract=w.Locker!.Dispatch;
        if(!contract.Draw(m.Seed))return;
        drop.Manifest=contract.Rolls;
        drop.Landing=m.Time+Descent;
        drop.Freight=NeedsCargo(w,players);
        m.Air=drop;
        foreach(var p in players)if(p.Zone==m.Id)
            w.Notices.Add(new(p.Id,w.Rules!=null?"Эйрдроп · зона поиска отмечена на карте.":"Эйрдроп · сброс снабжения. Место отмечено на карте.","ok"));
    }

    void Land(World w,Sector m)
    {
        var vault=w.Locker!;
        var rng=new Random(unchecked(m.Seed*61+Manifest*197));
        var caches=m.Caches!;
        var previous=caches.FirstOrDefault(b=>b.Kind=="airdrop" && b.Items.Count==0);
        var container=new Cache{Kind="airdrop",Title="Эйрдроп · снабжение",Id=previous?.Id??caches.Count+1,
            X=Site.X,Z=Site.Z,Y=m.Paths.Ground(Site),Risk=2,Revision=(previous?.Revision??0)+1};
        if(Freight)container.Items.Add(vault.Create("parcel"));
        string[] supplies=["aid","bandage","splint","cloth","tape","wire","bolts","nails","fuse"];
        rng.Shuffle(supplies);
        foreach(var key in supplies.Take(3))container.Items.Add(DistrictJobs.Supply(vault.Create(key,Math.Min(3,Goods.ByKey[key].Cap)),m.Region));
        container.Items.Add(PlantGoods.Pick(vault,"workshop",rng));
        if(rng.Next(100)<14)container.Items.Add(vault.Create(rng.Next(2)==0?"defib":"bag20"));
        if(previous==null)caches.Add(container);
        else caches[container.Id-1]=container;
        Box=container.Id;
        w.Changed=true;
    }
}

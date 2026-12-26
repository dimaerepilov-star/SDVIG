namespace Sdvig;

// Directions are ordered north, east, south, west. Route ids are stable across campaigns.
// A sector id, on the other hand, is allocated only when that territory is first visited.
public record Destination(int Id,string Name,int Width,int Depth,int Price,int Shop,int Trust,int[] Links);
public record Crossing(int Id,string Name,double X,double Z,int Side);

public static class Routes
{
    public static readonly Destination[] All=[
        new(1,"Окраина",512,512,0,0,0,[3,2,0,0]),
        new(2,"Склады",576,512,8000,0,1,[4,5,0,1]),
        new(3,"Рабочий посёлок",640,512,12000,1,1,[6,4,1,0]),
        new(4,"Завод",640,576,16000,2,1,[5,7,2,3]),
        new(5,"Станция",704,576,24000,0,2,[8,6,4,2]),
        new(6,"Лес",832,640,32000,1,2,[0,8,3,5]),
        new(7,"Управление",640,640,40000,2,2,[8,0,0,4]),
        new(8,"Коллектор",576,512,48000,2,2,[0,5,7,6])
    ];
    public static bool Known(int id)=>id>0 && id<=All.Length;
    public static Destination Get(int id)=>All[id-1];
    public static IEnumerable<Crossing> Crossings(int id)=>Known(id)?Crossings(Get(id),12):[];

    internal static IEnumerable<Crossing> Crossings(Sector map)=>map.Settlement==null?Crossings(map.Region):
        Crossings(Get(map.Region) with {Width=(int)map.Width,Depth=(int)map.Depth},6);

    static IEnumerable<Crossing> Crossings(Destination r,int edge)
    {
        for(int side=0;side<4;side++)
        {
            int to=r.Links[side];
            if(to==0)continue;
            yield return new Crossing(to,Get(to).Name,side switch{1=>r.Width-edge,3=>edge,_=>r.Width/2},
                side switch{0=>edge,2=>r.Depth-edge,_=>r.Depth/2},side);
        }
    }

    public static object? Board(World w,Player p)=>w.Home==null?null:All.Select(r=>new {
        r.Id,r.Name,r.Price,width=TrialRoute(w,r.Id)?SettlementLive.Size:r.Width,
        depth=TrialRoute(w,r.Id)?SettlementLive.Size:r.Depth,r.Links,open=Open(w,r.Id),credited=w.Routes.Contains(r.Id),requiredGarage=Garage.Required(r.Id),
        garage=r.Id==1 && w.Rules!=null?w.Locker?.Garage.View():null,job=p.DriverJob==r.Id,
        shop=p.Relations!=null?Factions.All[Factions.Shop(r.Id)].Title:Career.Merchants[r.Shop].Name,
        trust=p.Relations!=null?Factions.Threshold(r.Id):r.Trust,
        rank=p.Relations?.Seats[Factions.Shop(r.Id)].Score??p.Career.Contacts[r.Shop].Trust,
        zone=w.Maps.Values.FirstOrDefault(m=>m.Region==r.Id)?.Id??0
    });

    internal static bool Open(World w,int id)=>w.Routes.Contains(id) &&
        (w.Rules==null || w.Locker!.Garage.Level>=Garage.Required(id));

    static void Unlock(World w,Destination r)
    {
        if(!w.Routes.Add(r.Id))return;
        foreach(var q in w.Players.Values)if(q.DriverJob==r.Id)q.DriverJob=0;
        w.Report("Гараж · зачтено направление «"+r.Name+"» для всей смены.");
        foreach(int id in w.Online)w.Notices.Add(new(id,(Open(w,r.Id)?"Доступна поездка · ":"Зачтено направление · ")+r.Name,"ok"));
    }

    public static void CheckTrust(World w,Player p)
    {
        if(w.Home==null)return;
        foreach(var r in All)
            if(p.Relations!=null?p.Relations.Seats[Factions.Shop(r.Id)].Score>=Factions.Threshold(r.Id):
                p.Career.Contacts[r.Shop].Trust>=r.Trust)Unlock(w,r);
    }

    public static void ArrivedHome(World w,Player p,Sector m)
    {
        if(m.Region!=0 && p.DriverJob==m.Region)Unlock(w,Get(m.Region));
    }

    static bool TrialRoute(World w,int id)=>id==SettlementCampaign.Region && w.SettlementTrial!=null;

    static Sector Area(World w,Destination route)
    {
        var existing=w.Maps.Values.FirstOrDefault(m=>m.Region==route.Id);
        if(existing!=null)
        {
            if(route.Id!=8 || existing.District!.Trails[0].Kind=="tunnel" ||
                RaidSites.Occupied(w,existing))
                return existing;
            // Never replace a live district under another player, including a
            // disconnected participant who can resume an unfinished crossing.
            var upgraded=Collector.Upgrade(w,existing);
            w.Maps[existing.Id]=upgraded;
            return upgraded;
        }
        int id=w.NextMap++;
        var area=TrialRoute(w,route.Id)?w.SettlementTrial!.Build(id):
            RegionLayout.Build(id,route,Random.Shared.Next(10000,1000000),w.Rules?.Difficulty??1);
        w.Maps.Add(area.Id,area);
        return area;
    }

    public static string? Book(World w,Player p,Command cmd)
    {
        if(w.Home==null || w.Locker==null || !Known(cmd.Id) || !p.Native)return "Маршрут недоступен.";
        bool atGate=w.InYard(p.Zone) && Yard17.Station(w.Maps[w.YardId],p)==0;
        if(p.Zone!=0 && !atGate)return "Вернись к КПП.";
        if(cmd.Type is "garageFund" or "garageCancel" or "garageFinish")return w.Locker.Garage.Apply(w,cmd);
        var r=Get(cmd.Id);
        if(cmd.Type=="driver")
        {
            if(w.Routes.Contains(r.Id))return "Маршрут уже открыт.";
            if(p.DriverJob!=cmd.Rev)return "Задание водителя изменилось.";
            p.DriverJob=p.DriverJob==r.Id?0:r.Id;
            w.Notices.Add(new(p.Id,p.DriverJob==0?"Поручение снято.":"Эвакуируйся из района «"+r.Name+"».","ok"));
            w.Changed=true;
            return null;
        }
        if(p.RaidDeath)return "После гибели дождись окончания вылазки.";
        if(!w.Routes.Contains(r.Id))return "Сначала открой маршрут у водителя.";
        if(!Open(w,r.Id))return $"Требуется уровень гаража {Garage.Required(r.Id)}.";
        if(p.Wallet<r.Price)return "В кошельке недостаточно денег на поездку.";
        var m=Area(w,r);
        p.Wallet-=r.Price;
        p.Wave=0;
        w.Enter(p,m);
        if(r.Price>0)w.Notices.Add(new(p.Id,"Поездка · "+r.Name+"   /   −"+Rubles.Format(r.Price),"quiet"));
        return null;
    }

    public static Crossing? Nearby(Player p,Sector m)
    {
        if(m.Region==0 || p.Down || p.Action!=null || Math.Abs(p.Feet)>.35)return null;
        foreach(var gate in Crossings(m))
            if(Physics.Distance(p.X,p.Z,gate.X,gate.Z)<=3.25)return gate;
        return null;
    }

    // Only the position and transient controls change. Enter/Return would give out fresh
    // supplies, settle the trip and destroy the original bag including its placement data.
    public static string? Cross(World w,Player p,Sector m,int destination)
    {
        if(w.Locker==null || p.Zone!=m.Id || p.Grid==null || !p.Native ||
            Nearby(p,m)?.Id!=destination)return "Подойди к переходу.";
        var next=Area(w,Get(destination));
        var back=Crossings(next).Single(g=>g.Id==m.Region);
        Patrol.Start(w,next);
        Salvage.Visit(w.Locker,next,w.Rules);
        double dx=back.Side==1?-1:back.Side==3?1:0,dz=back.Side==0?1:back.Side==2?-1:0;
        double x=back.X+dx*4.5,z=back.Z+dz*4.5;
        (x,z)=RaidSites.Arrival(w,p,next,x,z,new[]{0d,1.3,-1.3,2.6,-2.6}.Select(d=>(d*dz,-d*dx)),.96);
        if(w.Rules!=null)(p.PreviousAreas??=[]).Add(m.Id);
        w.LeaveScene(p);
        p.EntryFrom=m.Region;
        p.Zone=next.Id;p.X=x;p.Z=z;p.Y=next.District!.Height(x,z);p.Yaw=Math.Atan2(dx,-dz);p.Pitch=0;
        p.SearchBox=0;p.AutoSearch=false;p.Dragging=0;p.Grounded(true);p.Stop();p.Arriving=true;
        w.Changed=true;
        return null;
    }

    public static bool Valid(World w)
    {
        if(w.Locker!=null && w.Locker.Garage?.Valid()!=true)return false;
        if(w.Routes==null || !w.Routes.Contains(1) || w.Routes.Any(id=>!Known(id)) ||
            w.Players.Values.Any(p=>p.DriverJob!=0 && (!Known(p.DriverJob)||w.Routes.Contains(p.DriverJob))))return false;
        var seen=new HashSet<int>();
        foreach(var m in w.Maps.Values)
        {
            if(m.Generation is <0 or int.MaxValue || (m.Generation!=0 || m.RefreshPending) &&
                (w.Rules==null || m.Id<=0 || m.Caches==null))return false;
            // Older saves could retain both flags while the home supplier
            // finished an active background errand after the last exit.
            if(m.RefreshPending && !RaidSites.Occupied(w,m) &&
                !(m.Region==1 && w.Locker!=null && m.Patrols?.FirstOrDefault() is
                    {Id:1,Dispatched:true,Errand:{Background:true},Outfitter:{RefreshAfterRun:true,RunResult:"active"}}))
                return false;
            if(m.Region==0){if(m.Goal=="region" || m.Settlement!=null)return false;continue;}
            if(w.Home==null || m.Id<=0 || m.Goal!="region" || !Known(m.Region) || !seen.Add(m.Region) ||
                m.Lines.Count!=0 || m.Bays.Count!=0 || m.Passages.Count!=0 || m.Complete || m.Outing!=null ||
                !(TrialRoute(w,m.Region)?w.SettlementTrial!.Valid(m):m.Settlement==null && RegionLayout.Valid(m,Get(m.Region))))return false;
        }
        // A saved route can revisit its current district. Older saves have
        // no history. Each individual route must remain connected.
        foreach(var p in w.Players.Values)
        {
            if(p.PreviousAreas is not {Count:>0} areas)continue;
            if(w.Rules==null || !w.Maps.TryGetValue(p.Zone,out var current) || !Known(current.Region))return false;
            var remaining=new HashSet<int>();
            foreach(int id in areas)
            {
                if(!w.Maps.TryGetValue(id,out var prior) || !Known(prior.Region) || prior.Caches==null)return false;
                remaining.Add(prior.Region);
            }
            remaining.Remove(current.Region);
            var queue=new Queue<int>();
            queue.Enqueue(current.Region);
            while(queue.TryDequeue(out int region))
                foreach(int next in Get(region).Links)
                    if(remaining.Remove(next))queue.Enqueue(next);
            if(remaining.Count!=0)return false;
        }
        return true;
    }
}

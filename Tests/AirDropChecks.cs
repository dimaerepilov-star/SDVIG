using Sdvig;

internal static class AirDropChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    static (World world,Sector map,Player player) Restore(World w, Sector map)
    {
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var copy=save.File.Read();
        return (copy,copy.Maps[map.Id],copy.Connect("a",true));
    }

    static Command Request(Player p,int serial=0)=>new("loot",0,p.BagRevision,"airOrder",Stock:new(Box:-1,Slot:1,Other:serial));

    internal static int Seed(bool normal,bool ordered,int after=17554)
    {
        for(int i=after;i<after+10000;i++)
            if(new AirContract().Draw(i)==normal && new AirContract{Accepted=true}.Draw(i)==ordered)return i;
        throw new Exception("No matching seed");
    }

    static void Chance()
    {
        var baseline=new AirContract();var order=new AirContract{Accepted=true};
        int regular=0,boost=0;
        for(int i=0;i<10000;i++)
        {
            bool a=baseline.Draw(777),b=order.Draw(777);
            if(a)regular++;
            if(b)boost++;
            Check(!a || b,"order reduced the chance");
        }
        Check(AirContract.BaseChance==5 && AirContract.OrderChance==15 &&
            regular is >410 and <590 && boost is >1340 and <1660,"drop chance distribution");
        Console.WriteLine($"      Rolls per 10000: {regular} regular, {boost} with order");
        var (w,m,p)=DeliveryChecks.Region(6,Seed(false,false));
        var agent=w.Connect("commander");
        Check(Commands.Apply(w,p,Request(p))!=null && Commands.Apply(w,agent,Request(agent,7))!=null &&
            Commands.Apply(w,agent,Request(agent))==null && Commands.Apply(w,agent,Request(agent,1))!=null,
            "remote, stale or duplicate order");
        p.Arriving=false;p.TripTime=25;
        Simulation.Tick(w);
        Check(p.AirChecked && m.Air==null && w.Locker!.Dispatch is {Accepted:true,Rolls:1},"guaranteed drop");
        (w,m,p)=Restore(w,m);
        var guest=w.Connect("guest",true);
        w.Enter(guest,m);guest.TripTime=26;guest.Arriving=false;
        Simulation.Tick(w);
        Check(m.Air==null && guest.AirChecked && w.Locker!.Dispatch.Rolls==1,"roll duplicated on reconnect or join");
        var gate=Routes.Crossings(m.Region).First();
        p.X=gate.X;p.Z=gate.Z;p.Y=0;
        Check(Routes.Cross(w,p,m,gate.Id)==null && p.AirChecked,"reroll on crossing");
        p.Arriving=false;
        Simulation.Tick(w);
        Check(w.Locker!.Dispatch.Rolls==1,"one chance across districts");
    }

    static void OrdinarySupplies()
    {
        var (w,m,p)=DeliveryChecks.Region(1,Seed(true,true),1);
        p.Arriving=false;p.TripTime=25;
        for(int i=0;i<30*75 && m.Air?.Box is null or 0;i++)Simulation.Tick(w);
        Check(m.Air is {Box:>0,Freight:false} && !w.Locker!.Dispatch.Accepted,"regular delivery missing");
        var bin=m.Caches![m.Air!.Box-1];
        Check(bin.Items.Count is 4 or 5 && bin.Items.All(i=>!i.Type.Quest) &&
            bin.Items.Any(i=>i.Key.StartsWith("plant_")),"order required or guaranteed rare contents");
        var teams=m.Air.Teams;
        m.Air.Teams=[teams[0],teams[0],teams[1]];
        bool rejected=false;
        try{Restore(w,m);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"malformed flight was accepted");
        m.Air.Teams=teams;
        p.X=bin.X;p.Z=bin.Z;p.Y=bin.Y;
        Check(Commands.Apply(w,p,new("search",m.Id,Tile:bin.Id))==null,"ordinary search");
        for(int i=0;i<Salvage.TicksPerFind*bin.Items.Count+1;i++)
        {
            m.Time+=Simulation.Step;
            Salvage.SearchStep(w,m,[p]);
        }
        Check(Commands.Apply(w,p,new("loot",m.Id,p.BagRevision,"takeAll",Stock:new(Box:bin.Id,Ver:bin.Revision)))==null &&
            bin.Items.Count==0 && !p.Parcel,"ordinary supplies did not fit");
        p.Arriving=true;
        Simulation.Tick(w);
        Check(m.Air==null && w.Locker!.Dispatch.Rolls==1,"marker was not retired");
        Restore(w,m);
    }

    static void NoRequiredLottery()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
        var p=w.Connect("a");var m=w.Maps.Values.Single(x=>x.Goal=="sorting");
        w.Enter(p,m);
        var old=m.Outing!;
        p.Arriving=false;
        for(int i=0;i<30*200;i++)old.Advance(w,m,[p]);
        Check(old.AirService && !old.Available && old.Clock==0,"legacy 135s cargo timetable is still active");
        w.Locker!.Orders.Chapter=1;w.Locker.Orders.Step=1;
        w.Locker.Dispatch.Accepted=true;w.Locker.Dispatch.Serial=1;
        var seat=p.Relations!.Seats[1];seat.Stage=3;seat.Active=true;
        old.Unlocked=true;
        p.X=old.Exit.X;p.Y=old.Exit.Y;p.Z=old.Exit.Z;
        w.Return(p,true);
        Check(seat.Done==1 && w.Locker.Orders.Step==1 && w.Locker.Dispatch.Accepted && p.LastTrip?.Parcel==0,
            "gate must advance faction only, never the retired orders or the optional parcel");
    }

    public static void Matrix()
    {
        int completed=0,eligible=0;
        foreach(int difficulty in new[]{0,1,2})for(int route=1;route<=7;route++)
        {
            int matches=0;
            for(int i=0;i<3;i++)
            {
                var (w,m,p)=DeliveryChecks.Region(route,Seed(true,true,26000+route*1000+i*200),difficulty);
                p.Arriving=false;
                for(int frame=0;frame<30*105 && !p.AirChecked;frame++)Simulation.Tick(w);
                if(m.Air is not {} air)
                {
                    Console.WriteLine($"      No site at {difficulty}/{route}/{m.Seed}, free groups {m.Patrols!.Count(g=>g.Task!="post" && g.Errand==null)}");
                    continue;
                }
                eligible++;
                var teams=air.Teams.Skip(1).ToHashSet();
                for(int frame=0;frame<30*410 && teams.Count>0;frame++)
                {
                    Simulation.Tick(w);
                    if(frame%15!=0)continue;
                    foreach(var a in m.Targets)
                        if(a.Rival!=null && Waypoint.At(a).Distance(air.Site)<10)teams.Remove(a.Rival.Team);
                }
                if(teams.Count==0){matches++;completed++;}
                else Console.WriteLine($"      Stalled at {difficulty}/{route}/{m.Seed}, teams {string.Join(",",teams)}");
            }
            Console.WriteLine($"      Difficulty {difficulty}, district {route}: {matches}/3");
        }
        Console.WriteLine($"      {completed} completed, {eligible}/63 eligible");
        Check(eligible==63 && completed==eligible,"unreachable drop or approach");
    }

    public static void Event()
    {
        Chance();
        OrdinarySupplies();
        NoRequiredLottery();
        int drops=0;
        for(int route=1;route<=8;route++)
        {
            var (w,m,p)=DeliveryChecks.Region(route,Seed(false,true,18000+route*100));
            var partner=w.Connect("b",true);w.Enter(partner,m);
            var worker=w.Connect("c");
            Check(Commands.Apply(w,worker,Request(worker))==null,"could not accept");
            int count=m.Targets.Count;
            p.Arriving=false;
            m.Reserve=0;
            for(int i=0;i<30*105 && !p.AirChecked;i++)Simulation.Tick(w);
            var drop=m.Air;
            if(route==8)Check(drop==null && !p.AirChecked && w.Locker!.Dispatch.Rolls==0,"underground supply roll");
            Console.WriteLine($"      District {route} at {m.Time:F1}s: {m.Patrols!.Count} patrols, roll {w.Locker!.Dispatch.Rolls}, " +
                (drop==null?"no drop":$"site {drop.Site.X:F1},{drop.Site.Z:F1} teams {string.Join(',',drop.Teams)}"));
            if(drop==null)continue;
            drops++;
            var ids=drop.Teams;
            double Distance(int team)=>m.Targets.Where(t=>t.Rival?.Team==team).Min(t=>Waypoint.At(t).Distance(drop.Site));
            Check(drop.Box==0 && drop.Freight && drop.Teams.Distinct().Count()==3 && Distance(ids[0])<8 &&
                Distance(ids[1])>15 && Distance(ids[2])>15 && !m.Caches!.Any(c=>c.Kind=="airdrop") &&
                m.Targets.Count==count && w.Notices.Where(n=>n.Message.StartsWith("Эйрдроп")).Select(n=>n.To).Order().SequenceEqual([p.Id,partner.Id]),
                "missing local guard, sudden arrivals, early container or duplicate notice");
            double before=drop.Landing-m.Time;
            (w,m,p)=Restore(w,m);
            partner=w.Connect("b",true);
            drop=m.Air!;
            Check(drop!=null && drop.Box==0 && Math.Abs(drop.Landing-m.Time-before)<.001 && p.AirChecked && partner.AirChecked,
                "load did not resume descent");
            while(m.Time+Simulation.Step<m.Air!.Landing)Simulation.Tick(w);
            Check(drop!.Box==0,"opened before touchdown");
            Simulation.Tick(w);
            Check(drop.Box>0 && m.Caches!.Count(c=>c.Kind=="airdrop")==1,"no single landing");
            var bin=m.Caches![drop.Box-1];
            Check(bin.Items.Count>=5 && bin.Items.Count(i=>i.Key=="parcel")==1 && bin.Visible==0 &&
                bin.Items.Count(i=>i.Key!="parcel" && i.Key!="defib" && i.Key!="bag20")>=4,"wrong contents");
            double[] closest=ids.Select(Distance).ToArray();
            for(int i=0;i<30*300;i++)
            {
                Simulation.Tick(w);
                if(i%30!=0)continue;
                for(int n=0;n<3;n++)closest[n]=Math.Min(closest[n],Distance(ids[n]));
                if(i>=30*145 && closest.Max()<9)break;
            }
            Console.WriteLine($"      Closest approach: {string.Join(", ",closest.Select(d=>d.ToString("0.0")))}");
            Check(closest.Max()<9 && m.Targets.Count==count && m.Air==drop && w.Locker!.Dispatch.Rolls==1 &&
                m.Patrols!.Where(t=>drop.Called(t.Id)).All(t=>t.Errand==null),"lost escort or repeated flight");
            (w,m,p)=Restore(w,m);partner=w.Connect("b",true);
            Check(m.Air?.Box==bin.Id,"lost crate after former deadline");
            bin=m.Caches![bin.Id-1];
            foreach(var who in new[]{p,partner})
            {
                who.X=bin.X;who.Z=bin.Z;who.Y=bin.Y;who.Arriving=false;
                Check(Commands.Apply(w,who,new("search",m.Id,Tile:bin.Id))==null,"search failed");
            }
            for(int i=0;i<Salvage.TicksPerFind*bin.Items.Count+1;i++)
            {
                m.Time+=Simulation.Step;
                Salvage.SearchStep(w,m,[p,partner]);
            }
            var part=new Transfer(Item:bin.Items.Single(i=>i.Key=="parcel").Id,Box:bin.Id,Ver:bin.Revision);
            Command Claim(Player who)=>new("loot",m.Id,who.BagRevision,"take",Stock:part);
            Check(Commands.Apply(w,p,Claim(p))==null && p.Parcel && Commands.Apply(w,partner,Claim(partner))!=null &&
                !partner.Parcel && bin.Items.All(i=>i.Key!="parcel"),"duplicate claim");
            Check(Commands.Apply(w,partner,new("loot",m.Id,partner.BagRevision,"takeAll",Stock:new(Box:bin.Id,Ver:bin.Revision)))==null,"supplies inaccessible");
            w.Return(p,true);
            Check(p.LastTrip?.Parcel==Outing.ParcelValue && !w.Locker!.Dispatch.Accepted && w.Locker.Dispatch.Serial==2,
                "order did not settle on extraction");
            Check(Commands.Apply(w,p,Request(p,0))!=null,"stale request reopened a completed contract");
            w.Return(partner,true);
            Check(partner.LastTrip?.Parcel==0,"duplicate payment");
            Restore(w,m);
        }
        Check(drops==7,"expected an eligible site in each above-ground district");
    }
}

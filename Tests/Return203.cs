using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

internal static class Return203
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException(message);
        Console.WriteLine("PASS "+message);
    }

    static bool Visible(World w,Sector m,Player p)
    {
        using var frame=JsonDocument.Parse(Messages.Frame(w,m));
        return frame.RootElement.GetProperty("players").EnumerateArray().Any(v=>v.GetProperty("id").GetInt32()==p.Id);
    }

    static void Tick(World w,int n)
    {
        for(int i=0;i<n;i++)Simulation.Tick(w);
    }

    static (World,Sector,Player,Player) Pair(bool hub=false)
    {
        var (w,m,a)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        var b=w.Connect("b",true);
        if(hub)b.Zone=0;else w.Enter(b,m);
        return (w,m,a,b);
    }

    static void Timing()
    {
        var (w,m,a,b)=Pair(true);
        Check(a.Grid!.Add(w.Locker!,"lamp",1)==1,"test cargo packed");
        a.Grid.Sync(a);
        int lamp=a.Grid.Items.Single(i=>i.Key=="lamp").Id;
        a.TripTime=41;a.Reload=1.2;a.Energy=20;
        Body.Strike(w,a,4,1,true);
        var state=(a.X,a.Y,a.Z,a.Health,a.Body!.Bleeding,a.TripTime,a.Reload,a.Energy,a.Wallet,a.LastTrip);
        var generation=m.Generation;
        w.Disconnect(a);
        Check(!w.Online.Contains(a.Id) && Visible(w,m,a),"broken connection retains field presence without input");
        Tick(w,3599);
        Check(Visible(w,m,a) && a.PresentUntil-w.ShiftTicks==1,"hub partner, visible at tick 3599");
        w.Disconnect(b);
        var paused=(w.ShiftTicks,m.Time,a.PresentUntil,w.Balance);
        Tick(w,7200);
        Check(paused==(w.ShiftTicks,m.Time,a.PresentUntil,w.Balance),"empty world pauses all clocks and grace");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();m=w.Maps[m.Id];a=w.Players["a"];
        Check(Visible(w,m,a) && a.PresentUntil-w.ShiftTicks==1,"remaining grace survives SQLite reload");
        w.Connect("b");
        Tick(w,1);
        Check(!Visible(w,m,a) && a.Zone==m.Id,"tick 3600 removes presence only");
        Tick(w,3600);
        a=w.Connect("a",true);
        Check(w.Maps[m.Id].Generation==generation && a.Zone==m.Id && Visible(w,m,a) &&
            a.Grid!.Items.Count(i=>i.Id==lamp && i.Qty==1)==1 &&
            state==(a.X,a.Y,a.Z,a.Health,a.Body!.Bleeding,a.TripTime,a.Reload,a.Energy,a.Wallet,a.LastTrip),
            "late return, same route, position, injury, resources and timers");
    }

    static void Crossing()
    {
        var (w,m,a,b)=Pair();
        var gate=Routes.Crossings(m.Region).First();
        a.X=gate.X;a.Z=gate.Z;
        Check(Routes.Cross(w,a,m,gate.Id)==null,"enter second district via crossing");
        var next=w.Maps[a.Zone];
        var arrival=(a.X,a.Z);
        w.Disconnect(a);
        Tick(w,3600);
        Check(!Visible(w,next,a) && b.Zone==m.Id && b.TripTime>119,"partner continues in another district after grace");
        a.X=-50;a.Z=-50;
        w.Connect("a",true);
        Check(a.Zone==next.Id && Physics.Distance(a.X,a.Z,arrival.X,arrival.Z)<.01,"recover original crossing in same district");
    }

    static void Positions()
    {
        var (w,m,a,b)=Pair();
        var point=(a.X,a.Z);
        var start=(b.X,b.Z);
        w.Disconnect(a);
        b.Input(new(Forward:1,Zone:b.Zone));
        Tick(w,8);
        Check(start!=(b.X,b.Z) && b.TripTime>0 && a.TripTime==0 && Visible(w,m,a),"partner moves during grace");
        w.Connect("a",true);
        Check(point==(a.X,a.Z) && a.PresentUntil==0,"early reconnect at saved point");
        w.Disconnect(a,true);
        Check(!Visible(w,m,a) && a.Zone==m.Id && a.LastTrip==null && a.Grid!=null,"voluntary departure does not settle raid");
        (b.X,b.Z)=point;
        w.Connect("a",true);
        double distance=Physics.Distance(a.X,a.Z,b.X,b.Z);
        Check(distance>=2*Physics.Radius && distance<.91 && Physics.Clear(m,a.X,a.Z),"nearest free point beside occupied location");
        w.Disconnect(a);a.X=-20;a.Z=-20;
        w.Connect("a",true);
        Check(Physics.Distance(a.X,a.Z,m.StartX,m.StartZ)<1 && Physics.Clear(m,a.X,a.Z),"entry fallback when local area unavailable");
        w.Disconnect(a);
        var before=(a.Wallet,a.Progress.Wins,a.TripTime);
        var old=m.Caches!.SelectMany(c=>c.Items).Select(i=>i.Id).ToHashSet();
        w.Return(b,true);
        var fresh=w.Maps[m.Id];
        var ids=fresh.Caches!.SelectMany(c=>c.Items).Select(i=>i.Id).ToArray();
        Check(fresh.Generation==m.Generation+1 && !Visible(w,fresh,a) && old.Count>0 && !ids.Any(old.Contains),"last extraction refreshes without stale loot");
        w.Connect("a",true);
        Check(a.Zone==fresh.Id && before==(a.Wallet,a.Progress.Wins,a.TripTime) && a.LastTrip==null &&
            ids.SequenceEqual(w.Maps[a.Zone].Caches!.SelectMany(c=>c.Items).Select(i=>i.Id)),"fresh district, no repeated award or loot");
    }

    static void Death()
    {
        var (w,m,a,b)=Pair();
        Body.Strike(w,a,100,0);
        Tick(w,43);
        Check(a.Zone==0 && a.RaidDeath && b.Zone==m.Id,"final death while partner continues");
        w.Disconnect(a);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();
        b=w.Connect("b",true);a=w.Connect("a",true);
        long wallet=a.Wallet;
        Check(Commands.Apply(w,a,new("travel",1))!=null && a.Zone!=m.Id && a.Wallet==wallet && a.RaidDeath,
            "death lock survives reconnect and reload without charging fare");
        w.Return(b,true);
        Check(!a.RaidDeath && Commands.Apply(w,a,new("travel",1))==null && a.Zone==m.Id,"new expedition releases death lock");
        var (solo,area,p)=DeliveryChecks.Region(1);
        Body.Strike(solo,p,100,0);
        Tick(solo,43);
        Check(p.Zone==0 && !p.RaidDeath && solo.Maps[area.Id].Generation==area.Generation+1,"solo death automatically ends expedition");
        (w,m,a,b)=Pair();
        Body.Strike(w,a,100,0);
        w.Disconnect(a);
        Check(a.Zone==0 && a.RaidDeath && !Visible(w,m,a),"disconnect during final countdown cannot bypass death");
    }

    public static async Task Run()
    {
        Timing();Positions();Crossing();Death();
        DistrictRefreshReconnectChecks.Run();
        Console.WriteLine("PASS deferred district refresh and single cargo across reload");
        await Online.ReturnWire203();
    }
}

static partial class Online
{
    internal static async Task ReturnWire203()
    {
        var (w,m,a)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        var b=w.Connect("b",true);w.Enter(b,m);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        using var server=Start(port,save.SavePath,null,false,"--campaign","--room-loopback");
        try
        {
            using var observer=await new Peer().Join(port,"b",true,true);
            static bool Count(JsonElement e,int n)=>e.GetProperty("type").GetString()=="frame" &&
                e.GetProperty("players").GetArrayLength()==n;
            using(var first=await new Peer().Join(port,"a",true,true))
            {
                await observer.Next(e=>Count(e,2));
            }
            await observer.State(s=>s.GetProperty("team").GetArrayLength()==1);
            await observer.Next(e=>Count(e,2) && e.GetProperty("players").EnumerateArray()
                .Any(v=>v.GetProperty("id").GetInt32()==a.Id && !v.GetProperty("connected").GetBoolean()));
            using var again=await new Peer().Join(port,"a",true,true);
            if(again.Token!="a")throw new Exception("profile not recovered");
            await again.Next(e=>Count(e,2));
            await again.Send(new{type="leaveCampaign"});
            await observer.Next(e=>Count(e,1));
            using var last=await new Peer().Join(port,"a",true,true);
            await last.Next(e=>Count(e,2));
            if(last.Token!="a")throw new Exception("voluntary return changed profile");
            Console.WriteLine("PASS loopback WebSocket abort, visible offline actor, reconnect, voluntary exit and return");
        }
        finally {await Stop(server,save.SavePath);}
    }
}

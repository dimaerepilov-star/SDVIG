using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task AirDropPeers(int port=0)
    {
        if(port==0)
        {
            using var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            port=((IPEndPoint)listener.LocalEndpoint).Port;
        }
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception("Air drop peers: "+label);
        }
        static int N(JsonElement p,string key)=>p.GetProperty(key).GetInt32();
        static bool Packet(JsonElement p,string type)=>p.GetProperty("type").GetString()==type;
        static JsonElement[] Parcels(JsonElement p,string key)=>p.GetProperty(key).EnumerateArray()
            .Where(i=>i.GetProperty("key").GetString()=="parcel").ToArray();
        static bool Refusal(JsonElement p)=>Packet(p,"notice") && p.GetProperty("tone").GetString()=="bad";

        // Generate a real ordered flight, then save just before touchdown. Keep
        // arrival protection while the two clients inspect the same container.
        using var save=new CampaignChecks.TestWorld();
        var (world,map,a)=DeliveryChecks.Region(1,AirDropChecks.Seed(false,true,18100));
        var b=world.Connect("b",true);
        world.Enter(b,map);
        var order=world.Locker!.Dispatch;
        Check(order.Accept(world,world.Connect("dispatcher"),0)==null,"order");
        a.Arriving=false;map.Reserve=0;
        for(int tick=0;tick<30*105 && !a.AirChecked;tick++)Simulation.Tick(world);
        var flight=map.Air??throw new Exception("No flight for fixture seed");
        Check(flight.Freight && flight.Box==0 && order.Rolls==1,"one ordered descent");
        while(map.Time+2<flight.Landing)Simulation.Tick(world);
        Player[] players=[a,b];
        foreach(var p in players)
        {
            p.Arriving=true;p.X=flight.Site.X;p.Z=flight.Site.Z;p.Y=map.Paths.Ground(flight.Site);
        }
        save.File.Write(world,false);
        using var host=Start(port,save.SavePath,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign");
        int winner,parcel;
        try
        {
            using var first=await new Peer().Join(port,"a",true,true);
            using var second=await new Peer().Join(port,"b",true,true);
            Peer[] peers=[first,second];
            var descent=await Task.WhenAll(peers.Select(peer=>peer.Next(p=>Packet(p,"frame") &&
                N(p,"id")==map.Id && p.GetProperty("players").GetArrayLength()==2)));
            foreach(var f in descent)
            {
                var air=f.GetProperty("air");
                Check(N(air,"box")==0 && air.GetProperty("left").GetDouble()>0 && air.GetProperty("freight").GetBoolean(),
                    "both clients see descending freight");
            }
            var landed=await Task.WhenAll(peers.Select(peer=>peer.Next(p=>Packet(p,"stock") && N(p,"box")>0)));
            int box=N(landed[0],"box");
            Check(landed.All(s=>N(s,"box")==box && N(s,"hidden")>=5 && s.GetProperty("items").GetArrayLength()==0),
                "same sealed drop");
            await Task.WhenAll(peers.Select(peer=>peer.Send(new{type="search",id=map.Id,tile=box})));
            var open=await Task.WhenAll(peers.Select(peer=>peer.Next(p=>Packet(p,"stock") && N(p,"box")==box && N(p,"hidden")==0)));
            parcel=N(Parcels(open[0],"items").Single(),"id");
            int version=N(open[0],"ver");
            Check(open.All(s=>N(s,"ver")==version && N(Parcels(s,"items").Single(),"id")==parcel),"shared manifest");
            await Task.WhenAll(peers.Select((peer,i)=>peer.Send(new{type="loot",id=map.Id,rev=N(open[i],"rev"),
                text="take",stock=new{item=parcel,box,ver=version}})));
            bool[] rejected=new bool[2];
            var result=await Task.WhenAll(peers.Select((peer,i)=>peer.Next(p=>
            {
                if(Refusal(p))rejected[i]=true;
                return Packet(p,"stock") && N(p,"box")==box && N(p,"ver")==version+1;
            })));
            winner=Enumerable.Range(0,2).Single(i=>Parcels(result[i],"bag").Length==1);
            int loser=1-winner;
            Check(result.All(s=>Parcels(s,"items").Length==0) && N(Parcels(result[winner],"bag").Single(),"id")==parcel &&
                N(result[winner],"rev")==N(open[winner],"rev")+1 && N(result[loser],"rev")==N(open[loser],"rev") &&
                Parcels(result[loser],"bag").Length==0 && !rejected[winner],"single transfer");
            // The refusal may arrive after the broadcast when the commands straddle a tick.
            if(!rejected[loser])await peers[loser].Next(Refusal);
            var updates=await Task.WhenAll(peers.Select(peer=>peer.Next(p=>Packet(p,"frame") &&
                p.GetProperty("air") is {ValueKind:JsonValueKind.Object} air && N(air,"box")==box && !air.GetProperty("freight").GetBoolean())));
            foreach(var frame in updates)
                Check(N(frame.GetProperty("players").EnumerateArray().Single(p=>p.GetProperty("parcel").GetBoolean()),"id")==players[winner].Id,
                    "clients disagree on carrier");
            await peers[loser].Send(new{type="loot",id=map.Id,rev=N(result[loser],"rev"),text="takeAll",stock=new{box,ver=version+1}});
            await Task.WhenAll(peers.Select(peer=>peer.Next(p=>Packet(p,"frame") && p.GetProperty("air").ValueKind==JsonValueKind.Null)));
            await Task.Delay(1400);
        }
        finally{await Stop(host,save.SavePath);}
        var saved=save.File.Read();
        var carrier=saved.Players.Values.Single(p=>p.Parcel);
        Check(carrier.Id==players[winner].Id && carrier.Grid!.Items.Single(i=>i.Key=="parcel").Id==parcel &&
            saved.Maps[map.Id].Air==null && saved.Locker!.Dispatch is {Accepted:true,Rolls:1},"persisted single claim without premature payment");
        Console.WriteLine("PASS  Air drop: shared descent and search, competing WebSocket claims, one carrier, remaining supplies and saved ownership");
    }
}

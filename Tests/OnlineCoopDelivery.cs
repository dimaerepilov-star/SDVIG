using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static void PrepareUnityRaid(string folder)
    {
        if(folder.Length==0 || !folder.All(char.IsAsciiLetterOrDigit))throw new ArgumentException("Proof name");
        var (world,map,setup)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(world);
        var job=world.Jobs!.Single(j=>j.Region==1);
        var cabinet=map.Caches!.First(c=>c.Kind=="cabinet");
        cabinet.X=map.StartX+.75;cabinet.Z=map.StartZ-7;cabinet.Y=0;
        cabinet.Items.Clear();
        if(job.Count!=0)throw new InvalidDataException("A fresh job must start empty");
        for(int i=0;i<job.Required;i++)
            cabinet.Items.Add(DistrictJobs.Supply(world.Locker!.Create(job.Goal),1));
        cabinet.Items.Add(world.Locker.Create("lamp"));
        world.Disconnect(setup);
        world.Players.Clear();
        var dir=Directory.CreateDirectory(Path.Combine("artifacts",folder));
        var path=Path.Combine(dir.FullName,"world.json");
        if(File.Exists(path))throw new IOException("Use a new proof directory");
        var file=new WorldFile(path);
        file.Write(world,false);
        if(file.Read().Maps[map.Id].Caches!.Single(c=>c.Id==cabinet.Id).Items.Count!=job.Required+1)
            throw new InvalidDataException("Test cabinet was not saved");
        File.WriteAllText(Path.Combine(dir.FullName,"cabinet.txt"),cabinet.Id.ToString());
    }
    public static async Task CoopDelivery()
    {
        var (world,map,setup)=DeliveryChecks.Region(3);
        DistrictJobs.Migrate(world);
        world.Routes.Add(3);
        world.Locker!.Garage.Level=Garage.Required(3);
        var job=world.Jobs!.Single(j=>j.Region==3);
        var exit=map.Exits[0];

        var bin=map.Caches!.First(c=>c.Kind=="cabinet");
        bin.X=map.StartX+.5;bin.Z=map.StartZ+.5;bin.Y=0;
        bin.Items.Clear();
        var cargo=DistrictJobs.Supply(world.Locker!.Create(job.Goal,job.Required),3);
        bin.Items.Add(cargo);
        bin.Items.Add(world.Locker.Create("lamp"));
        world.Disconnect(setup);
        world.Players.Clear();
        string[] tokens=["runner","partner"];
        foreach(var token in tokens)world.Connect(token,true).Wallet=100000;
        var path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-coop-").FullName,"world.json");
        var file=new WorldFile(path);
        file.Write(world,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var exe=Environment.GetEnvironmentVariable("SDVIG_CURRENT")??Path.Combine(AppContext.BaseDirectory,"Sdvig.exe");
        static int N(JsonElement s,string k)=>s.GetProperty(k).GetInt32();
        static string? Type(JsonElement s)=>s.GetProperty("type").GetString();
        static Task<JsonElement> Stock(Peer p,int zone,Func<JsonElement,bool>? pred=null)=>p.Next(s=>Type(s)=="stock" && N(s,"zone")==zone && (pred==null||pred(s)));
        static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
        async Task<Peer> Join(int i)
        {
            var peer=await new Peer().Join(port,tokens[i],true,true);
            Check(peer.Token==tokens[i],"join: "+peer.Refusal);
            return peer;
        }
        async Task Travel(Peer peer)
        {
            await peer.Send(new{type="travel",id=3});

            await peer.Send(new{type="input",input=new{zone=map.Id,forward=1}});
            await Task.Delay(120);
            await peer.Send(new{type="input",input=new{zone=map.Id,forward=0}});
        }
        var host=Start(port,path,exe,false,"--campaign","--room-loopback");
        Peer[] peers=new Peer[2];
        int winner,loser;
        try
        {
            for(int i=0;i<2;i++){
                peers[i]=await Join(i);
                await peers[i].State(s=>N(s.GetProperty("me"),"zone")==world.YardId);
                await peers[i].Send(new{type="base"});
                await Stock(peers[i],0);
                await peers[i].Send(new{type="accept",id=job.Id});
            }
            await Travel(peers[0]);
            await peers[0].Send(new{type="search",id=map.Id,tile=bin.Id});
            bool Visible(JsonElement s)=>N(s,"box")==bin.Id && N(s,"hidden")==0 && s.GetProperty("items").EnumerateArray().Any(i=>N(i,"id")==cargo.Id);
            var first=await Stock(peers[0],map.Id,Visible);
            await Travel(peers[1]);
            await peers[1].Send(new{type="search",id=map.Id,tile=bin.Id});
            var second=await Stock(peers[1],map.Id,Visible);
            Check(N(first,"ver")==N(second,"ver"),"late join inventory differs");
            var packets=new[]{first,second};
            await Task.WhenAll(peers.Select((p,i)=>p.Send(new{type="loot",id=map.Id,rev=N(packets[i],"rev"),text="take",
                stock=new{item=cargo.Id,box=bin.Id,ver=N(first,"ver")}})));
            var results=await Task.WhenAll(peers.Select(p=>Stock(p,map.Id,s=>N(s,"box")==bin.Id && N(s,"ver")>N(first,"ver"))));
            winner=Enumerable.Range(0,2).Single(i=>results[i].GetProperty("bag").EnumerateArray().Any(item=>N(item,"id")==cargo.Id));
            loser=1-winner;

            peers[winner].Dispose();
            await Task.Delay(500);
            peers[winner]=await Join(winner);
            await Stock(peers[winner],map.Id,s=>s.GetProperty("bag").EnumerateArray().Any(item=>N(item,"id")==cargo.Id));
            // Skip the long walk in this protocol test. Move only the two saved
            // poses in the stopped disposable world, then resume both clients.
            foreach(var peer in peers)peer.Dispose();
            await Stop(host,path);host.Dispose();
            var staged=file.Read();
            Check(staged.Players.Values.All(p=>p.Progress.Wins==0 && p.Accepted.Contains(job.Id)),"premature payout");
            foreach(var (token,offset) in tokens.Select((t,i)=>(t,i))){
                var player=staged.Players[token];
                player.X=exit.X+.4*offset;player.Z=exit.Z;player.Y=0;player.Arriving=offset==loser;
            }

            file.Write(staged);
            host=Start(port,path,exe,false,"--campaign","--room-loopback");
            for(int i=0;i<2;i++){peers[i]=await Join(i);await Stock(peers[i],map.Id);}
            await peers[winner].Send(new{type="extract",id=map.Id});
            await Stock(peers[winner],0);
            await Task.Delay(1500);

        }
        finally{foreach(var p in peers)p?.Dispose();await Stop(host,path);host.Dispose();}
        var mid=file.Read();
        Check(mid.Players[tokens[loser]].Zone==map.Id && mid.Maps[map.Id].Generation==map.Generation &&
            mid.Players.Values.All(p=>p.Progress.Wins==1) && mid.Jobs!.All(j=>j.Id!=job.Id),$"split exit zone {mid.Players[tokens[loser]].Zone}/{map.Id}, gen {mid.Maps[map.Id].Generation}/{map.Generation}, wins {mid.Players.Count}, active {mid.Jobs!.Any(j=>j.Id==job.Id)}");
        var wallets=tokens.Select(t=>mid.Players[t].Wallet).ToArray();
        for(int i=0;i<2;i++)Check(wallets[i]==100000-Routes.Get(3).Price+(7L*job.Reward+5)/10,"personal reward");
        using var restarted=Start(port,path,exe,false,"--campaign","--room-loopback");
        try
        {
            using var carrier=await Join(winner);
            using var other=await Join(loser);
            await Stock(other,map.Id);
            await other.Send(new{type="input",input=new{zone=map.Id,forward=1}});
            await Task.Delay(120);
            await other.Send(new{type="input",input=new{zone=map.Id,forward=0}});
            await other.Send(new{type="extract",id=map.Id});
            await Stock(other,0);
            await other.Send(new{type="accept",id=job.Id});
            await other.Next(p=>Type(p)=="notice" && p.GetProperty("tone").GetString()=="bad");
            await Task.Delay(1500);
        }
        finally{await Stop(restarted,path);}
        var final=file.Read();
        for(int i=0;i<tokens.Length;i++)
        {
            var report=final.Players[tokens[i]].LastTrip;
            Check(report is {Contracts:1} && report.ContractPay==wallets[i]-100000+Routes.Get(3).Price,
                "trip receipt differs from actual credited amount");
        }
        Check(tokens.Select(t=>final.Players[t].Wallet).SequenceEqual(wallets) && final.Players.Values.All(p=>p.Progress.Wins==1) &&
            final.Maps[map.Id].Generation>map.Generation,"restart duplicated payout or failed to reset district");
        await SoloClosure(exe,port);
        Console.WriteLine("PASS coop delivery: two WebSockets, shared contract, single cargo, reconnect, split exit, restart and payout");
    }
    static async Task SoloClosure(string executable,int port)
    {
        var (world,map,player)=DeliveryChecks.Region(3);
        DistrictJobs.Migrate(world);
        var vault=world.Locker!;
        if(player.Grid!.Add(vault,"lamp",1)!=1)throw new Exception("Solo fixture inventory");
        var lamp=player.Grid.Items.Single(i=>i.Key=="lamp").Id;
        var path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-solo-").FullName,"world.json");
        var file=new WorldFile(path);
        file.Write(world,false);
        async Task Visit(Func<Peer,Task> observe)
        {
            using var server=Start(port,path,executable,false,"--campaign","--room-loopback","--stop-when-empty");
            try
            {
                using(var peer=await new Peer().Join(port,"a",true,true))
                {
                    if(peer.Token!="a")throw new Exception("Solo reconnect refused");
                    await observe(peer);
                }
                await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
                if(server.ExitCode!=0)throw new Exception($"Empty server exit {server.ExitCode}");
            }
            finally{if(!server.HasExited)await Stop(server,path);}
        }
        Task<JsonElement> Bag(Peer peer,int zone)=>peer.Next(packet=>packet.GetProperty("type").GetString()=="stock" &&
            packet.GetProperty("zone").GetInt32()==zone && packet.GetProperty("bag").EnumerateArray()
                .Any(i=>i.GetProperty("id").GetInt32()==lamp));
        for(int visit=0;visit<2;visit++)
        {
            await Visit(async peer=>{await Bag(peer,map.Id);});
            var saved=file.Read();
            var p=saved.Players["a"];
            if(saved.Players.Count!=1 || p.Zone!=map.Id || p.LastTrip!=null || p.X!=player.X || p.Z!=player.Z ||
                saved.Maps[map.Id].Generation!=map.Generation || p.Grid!.Items.Count(i=>i.Id==lamp)!=1)
                throw new Exception("Last disconnect changed raid, pose or ownership");
        }
        // Start the fatal run just before bleeding exhausts the last health point.
        var wounded=file.Read();
        var solo=wounded.Players["a"];
        solo.Health=1;solo.Body!.Bleeding=1;solo.Body.Zones[0]=20;solo.Body.Loss=.95;
        file.Write(wounded);
        await Visit(async peer=>{
            await Bag(peer,map.Id);
            await peer.Next(p=>p.GetProperty("type").GetString()=="stock" && p.GetProperty("zone").GetInt32()==0);
        });
        var dead=file.Read();
        var after=dead.Players["a"];
        if(after.Zone!=0 || after.Body?.LastState!=Body.Final || after.LastTrip is not {Outcome:"down"} trip ||
            trip.LostItems?.Count(i=>i.Key=="lamp" && i.Qty==1)!=1 || dead.Maps[map.Id].Generation!=map.Generation+1 ||
            after.Prepared.Any(i=>i.Id==lamp) || after.Progress.Wins!=player.Progress.Wins || after.Wallet!=player.Wallet)
            throw new Exception("Solo death was not settled exactly once");
        var report=JsonSerializer.Serialize(trip);
        await Visit(async peer=>{await peer.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==dead.YardId);});
        var again=file.Read();
        var returned=again.Players["a"];
        if(JsonSerializer.Serialize(returned.LastTrip)!=report || returned.Body?.LastState!=Body.Final ||
            again.Maps[map.Id].Generation!=dead.Maps[map.Id].Generation || returned.Wallet!=after.Wallet ||
            returned.Progress.Wins!=after.Progress.Wins || returned.Prepared.Any(i=>i.Id==lamp))
            throw new Exception("Reopening replayed solo death");
        Console.WriteLine("PASS last client disconnect, automatic shutdown, resumed raid, solo death and persisted single loss");
    }
}

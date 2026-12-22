using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task OfflineDistrictPayout()
    {
        var world=World.New();
        world.Rules=new();
        Yard17.Attach(world,Yard17.East);
        DistrictJobs.Migrate(world);
        var job=world.Jobs!.Single(j=>j.Region==3);
        var carrier=world.Connect("a",true);
        if(Commands.Apply(world,carrier,new("base"))!=null || Commands.Apply(world,carrier,new("accept",job.Id))!=null)
            throw new Exception("Carrier could not accept at base");
        var map=RegionLayout.Build(world.NextMap++,Routes.Get(3),8869,world.Rules.Difficulty);
        world.Maps.Add(map.Id,map);
        world.Enter(carrier,map);
        var exit=map.Exits[0];
        carrier.X=exit.X;carrier.Y=exit.Y;carrier.Z=exit.Z;carrier.Arriving=true;
        var partner=world.Connect("partner",true);
        var cargo=DistrictJobs.Supply(world.Locker!.Create(job.Goal,job.Required),map.Region);
        var box=map.Caches!.First(c=>c.Kind=="cabinet");
        box.X=exit.X;box.Y=exit.Y;box.Z=exit.Z+.5;
        box.Items.Clear();
        box.Items.Add(cargo);
        int expectedPay=(int)((7L*job.Reward+5)/10);
        long carrierDue=carrier.Wallet+expectedPay,partnerDue=partner.Wallet+expectedPay;
        var pointsBefore=world.Players.ToDictionary(entry=>entry.Key,entry=>entry.Value.Progress.Points);
        var path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-offline-pay-").FullName,"world.json");
        var file=new WorldFile(path);
        file.Write(world,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var server=Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign","--room-loopback");
        static string? Type(JsonElement p)=>p.GetProperty("type").GetString();
        bool Accepted(JsonElement me)=>me.GetProperty("accepted").EnumerateArray().Any(id=>id.GetInt32()==job.Id);
        async Task Accept(Peer who){
            await who.Send(new{type="accept",id=job.Id});
            await who.State(s=>s.GetProperty("me").TryGetProperty("accepted",out _) && Accepted(s.GetProperty("me")));
        }
        async Task Replay(Peer who,object cmd){
            await who.Send(cmd);
            await who.Next(p=>Type(p)=="notice" && p.GetProperty("tone").GetString()=="bad");
        }
        async Task CheckReceipt(Peer who)
        {
            await who.Send(new{type="base"});
            var state=await who.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
            var me=state.GetProperty("me");
            var payment=me.GetProperty("offlinePayments").EnumerateArray().Single();
            if(me.GetProperty("wallet").GetInt64()!=partnerDue || Stat(state,"wins")!=1 ||
               payment.GetProperty("contract").GetInt32()!=job.Id || payment.GetProperty("amount").GetInt32()!=expectedPay)
                throw new Exception("Wrong offline payment on the contract board");
        }
        try
        {
            using var runner=await new Peer().Join(port,"a",true,true);
            using(var guest=await new Peer().Join(port,"partner",true,true)){
                await guest.Send(new{type="base"});
                await guest.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
                await Accept(guest);
                await runner.Send(new{type="search",id=map.Id,tile=box.Id});
                var stock=await runner.Next(p=>Type(p)=="stock" && p.GetProperty("box").GetInt32()==box.Id &&
                    p.GetProperty("items").EnumerateArray().Any(i=>i.GetProperty("id").GetInt32()==cargo.Id));
                await runner.Send(new{type="loot",id=map.Id,text="take",rev=stock.GetProperty("rev").GetInt32(),
                    stock=new{item=cargo.Id,box=box.Id,ver=stock.GetProperty("ver").GetInt32()}});
                await runner.Next(p=>Type(p)=="stock" && p.GetProperty("bag").EnumerateArray().Any(i=>i.GetProperty("id").GetInt32()==cargo.Id));
            }
            await runner.State(s=>s.TryGetProperty("team",out var team) && team.GetArrayLength()==1);
            await runner.Send(new{type="input",input=new{zone=map.Id,forward=.1}});
            await Task.Delay(100);
            await runner.Send(new{type="input",input=new{zone=map.Id,forward=0}});
            var extract=new{type="extract",id=map.Id};
            await runner.Send(extract);
            await runner.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0 &&
                s.GetProperty("me").GetProperty("wallet").GetInt64()==carrierDue);
            var timer=Stopwatch.StartNew();
            while(true){
                using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                using var doc=JsonDocument.Parse(stream);
                var offline=doc.RootElement.GetProperty("players").GetProperty("partner");
                if(offline.GetProperty("wallet").GetInt64()==partnerDue && !Accepted(offline))break;
                if(timer.Elapsed.TotalSeconds>5)throw new Exception("Offline payout was not saved before reconnect");
                await Task.Delay(60);
            }
            using var back=await new Peer().Join(port,"partner",true,true);
            if(back.Token!="partner")throw new Exception("Reconnection created another profile");
            await CheckReceipt(back);
            await Replay(back,new{type="accept",id=job.Id});
            await Replay(runner,extract);
        }
        finally{await Stop(server,path);}
        using var restarted=Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign","--room-loopback");
        try
        {
            using var again=await new Peer().Join(port,"partner",true,true);
            await CheckReceipt(again);
        }
        finally{await Stop(restarted,path);}
        var saved=file.Read();
        if(saved.Players["a"].OfflinePayments.Count!=0 ||
           saved.Players["partner"].OfflinePayments.Single()!=new OfflinePayment(job.Id,expectedPay))
            throw new Exception("Incorrect persisted receipt after restart");
        foreach(var (token,due) in new[]{("a",carrierDue),("partner",partnerDue)}){
            var p=saved.Players[token];
            if(p.Wallet!=due || p.Progress.Wins!=1 || p.Progress.Points!=pointsBefore[token]+1 || p.Accepted.Contains(job.Id))
                throw new Exception($"Settlement {token}: wallet {p.Wallet}/{due}, wins {p.Progress.Wins}, points {p.Progress.Points}/{pointsBefore[token]+1}");
        }
        if(saved.Jobs!.Any(j=>j.Id==job.Id))throw new Exception("Closed contract remains active");
        Console.WriteLine($"PASS offline district payout: job {job.Id}, item {cargo.Id}, total reward {job.Reward}");
    }
}

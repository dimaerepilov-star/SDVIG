using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task NpcFirstFind()
    {
        var (world,map,first)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(world);
        world.Return(first,false,true);
        Simulation.Tick(world);
        map=world.Maps[map.Id];
        var team=map.Patrols![0];
        var run=team.Errand??throw new Exception("No planned route");
        var box=map.Caches![run.Box-1];
        var find=box.Items.Single(i=>i.Id==run.Item);
        var rest=box.Items.First(i=>i.Id!=find.Id);
        box.Items=[find,rest];
        var npc=map.Targets.Single(t=>t.Id==run.Carrier);
        npc.X=run.Approach.X;npc.Z=run.Approach.Z;npc.Y=Physics.Eye+map.Paths.Ground(run.Approach);
        NpcBody.Strike(map,npc,6,3,false);
        int hp=npc.Hp,initialWallet=npc.Rival!.Account!.Rubles;
        string[] tokens=["a","witness"];
        foreach(var token in tokens)
        {
            var p=world.Connect(token,true);
            world.Enter(p,map);
            p.X=run.Approach.X;p.Z=run.Approach.Z;p.Y=map.Paths.Ground(run.Approach);
            if(Salvage.Nearby(p,map)!=box)throw new Exception("Observers cannot inspect the selected cabinet");
        }
        var path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-npc-first-").FullName,"world.json");
        var file=new WorldFile(path);
        file.Write(world,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        var exe=Environment.GetEnvironmentVariable("SDVIG_CURRENT");
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        static int N(JsonElement e,string key)=>e.GetProperty(key).GetInt32();
        static bool Type(JsonElement e,string type)=>e.GetProperty("type").GetString()==type;
        Task<JsonElement> Stock(Peer p,int hidden)=>p.Next(s=>Type(s,"stock") && N(s,"zone")==map.Id &&
            N(s,"box")==box.Id && N(s,"hidden")==hidden);
        async Task<Peer> Join(string token,bool compact=false)
        {
            var peer=await new Peer().Join(port,token,true,true,compact:compact);
            Check(peer.Token==token,"Wrong identity after join");
            return peer;
        }
        void Owner(World copy)
        {
            Salvage.CheckWorld(copy);
            var district=copy.Maps[map.Id];var group=district.Patrols![0];
            var cargo=group.Errand?.Bag.Items.SingleOrDefault()??group.Outfitter?.Delivery;
            Check(cargo?.Id==find.Id && cargo.Key==find.Key && cargo.Qty==find.Qty &&
                cargo.Integrity==find.Integrity && (group.Errand?.Carrier??group.Outfitter!.CompletedBy)==npc.Id,"Lost or substituted NPC cargo");
            if(district.Generation==map.Generation)
                Check(district.Caches![box.Id-1].Items.Single().Id==rest.Id,"Cabinet changed within the raid");
            Check(!district.Caches!.SelectMany(c=>c.Items).Any(i=>i.Id==find.Id) &&
                copy.Players.Values.All(p=>p.Grid?.Items.All(i=>i.Id!=find.Id)!=false),"Duplicate player or cabinet item");
        }
        var host=Start(port,path,exe,false,"--campaign","--room-loopback");
        try
        {
            using var a=await Join(tokens[0]);
            using var b=await Join(tokens[1],true);
            await Task.WhenAll(Stock(a,2),Stock(b,2));
            var changed=await Task.WhenAll(Stock(a,1),Stock(b,1));
            Check(N(changed[0],"ver")==N(changed[1],"ver"),"Observers disagree on pickup revision");
            var carrying=Stopwatch.StartNew();
            while(true)
            {
                var saved=file.Read();
                if(saved.Maps[map.Id].Patrols![0].Errand is {Returning:true}){Owner(saved);break;}
                Check(carrying.Elapsed.TotalSeconds<3,"No persisted NPC pickup");
                await Task.Delay(100);
            }
            await a.Send(new{type="search",id=map.Id,tile=box.Id});
            var views=await Task.WhenAll(Stock(a,0),Stock(b,0));
            foreach(var view in views)
            {
                var only=view.GetProperty("items").EnumerateArray().Single();
                Check(N(only,"id")==rest.Id && N(only,"qty")==rest.Qty && N(view,"ver")==N(views[0],"ver"),"Different remaining item");
            }
            await b.Send(new{type="loot",id=map.Id,rev=N(views[1],"rev"),text="take",stock=new{item=find.Id,box=box.Id,ver=N(views[1],"ver")}});
            await b.Next(s=>Type(s,"notice") && s.GetProperty("tone").GetString()=="bad");
            a.Dispose();
            await b.Next(s=>Type(s,"frame") && N(s,"id")==map.Id && s.GetProperty("players").EnumerateArray().Count(p=>p.GetProperty("connected").GetBoolean())==1);
            await b.Send(new{type="return"});
            await b.Next(s=>Type(s,"stock") && N(s,"zone")==0);
            var timer=Stopwatch.StartNew();
            bool deferred=false,delivered=false;
            while(timer.Elapsed.TotalSeconds<60)
            {
                await Task.Delay(150);
                var saved=file.Read();var sector=saved.Maps[map.Id];
                if(saved.Players[tokens[1]].Zone!=0)continue;
                var store=sector.Patrols![0].Outfitter!;
                if(store.RefreshAfterRun && sector.Patrols[0].Errand is {Returning:true})deferred=true;
                if(store.RunResult=="delivered"){Owner(saved);delivered=true;break;}
            }
            Check(deferred && delivered,"Missing background transit or delivery checkpoint");
        }
        finally{await Stop(host,path);host.Dispose();}
        Owner(file.Read());
        using var restarted=Start(port,path,exe,false,"--campaign","--room-loopback");
        try
        {
            using var again=await Join(tokens[0]);
            var state=await again.Next(s=>Type(s,"frame") && N(s,"id")==map.Id);
            var actor=state.GetProperty("targets").EnumerateArray().Single(t=>N(t,"id")==npc.Id);
            Check(N(actor,"hp")==hp && N(actor.GetProperty("rival"),"team")==team.Id,"Encounter consequences lost");
            Check(N(actor.GetProperty("body"),"state")==Body.Awake &&
                actor.GetProperty("body").GetProperty("zones")[3].GetInt32()==npc.Condition!.Zones[3],"Injury replaced on reconnect");
        }
        finally{await Stop(restarted,path);}
        var final=file.Read();
        Owner(final);
        var g=final.Maps[map.Id].Patrols![0];
        Check(final.Maps[map.Id].Targets.Single(t=>t.Id==npc.Id).Rival!.Account!.Rubles==
            initialWallet+(g.Outfitter!.RunResult=="delivered"?8000:0),"Incorrect payment");
    }
}

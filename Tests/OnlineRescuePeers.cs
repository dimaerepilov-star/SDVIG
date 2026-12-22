using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task RescuePeers()
    {
        await RescuePeers(false);
        await RescuePeers(true);
        await RescuePeers(false,true);
        await RescuePeers(true,true);
        await RescueBoundaryPeers();
    }

    public static async Task RescueBoundaryPeers()
    {
        foreach(string timing in new[]{"patient-last","rescuer-last","both-last","both-after"})
            await RescuePeers(true,boundary:timing);
    }

    static async Task RescuePeers(bool carry,bool interruptCountdown=false,string? boundary=null)
    {
        var (world,map,rescuer)=DeliveryChecks.Region(1);
        var patient=world.Connect("patient",true);
        world.Enter(patient,map);
        var exit=map.Exits[0];
        rescuer.X=exit.X;rescuer.Z=exit.Z+1;rescuer.Y=0;rescuer.Arriving=true;
        patient.X=exit.X;patient.Z=rescuer.Z+1.65;patient.Y=0;
        Body.Strike(world,patient,22,4);Body.Strike(world,patient,23,6);
        int Pack(Player p,string key){
            if(p.Grid!.Add(world.Locker!,key,1)!=1)throw new Exception("Test cargo did not fit");
            p.Grid.Sync(p);
            return p.Grid.Items.Single(i=>i.Key==key).Id;
        }
        var third=world.Connect("third",true);
        world.Enter(third,map);
        third.X=exit.X-1;third.Z=exit.Z;third.Y=0;third.Arriving=true;
        int thirdItem=Pack(third,"bolts");
        int lamp=Pack(rescuer,"lamp"),wire=Pack(patient,"wire");
        var path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-rescue-").FullName,"world.json");
        var file=new WorldFile(path);
        file.Write(world,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var host=Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign","--room-loopback","--stop-when-empty");
        async Task<Peer> Join(string token){
            var p=await new Peer().Join(port,token,true,true,"",true);
            if(p.Token!=token)throw new Exception("Missing original profile");
            return p;
        }
        Task<JsonElement> Frame(Peer p,Func<JsonElement[],bool> match)=>p.Next(packet=>
            packet.GetProperty("type").GetString()=="frame" && packet.GetProperty("id").GetInt32()==map.Id &&
            match(packet.GetProperty("players").EnumerateArray().Where(a=>a.GetProperty("connected").GetBoolean()).OrderBy(a=>a.GetProperty("id").GetInt32()).ToArray()));
        async Task Linked(Peer observer){
            await Frame(observer,actors=>{
                if(actors.Length!=3 || actors[0].GetProperty("dragging").GetInt32()!=patient.Id ||
                    actors[1].GetProperty("body").GetProperty("state").GetInt32()!=Body.Unconscious)return false;
                double gap=Math.Abs(actors[0].GetProperty("z").GetDouble()-actors[1].GetProperty("z").GetDouble());
                return carry ? gap<.02 : gap is >1 and <1.2;
            });
        }
        var link=new{type="drag",id=map.Id,text=carry?"carry":""};
        Peer? helper=null,injured=null,witness=null;
        try{
            helper=await Join("a");injured=await Join("patient");witness=await Join("third");
            if(boundary!=null)
            {
                await helper.Send(link);
                await Task.WhenAll(Linked(helper),Linked(injured),Linked(witness));
                // Start reading before activating the exit. The server sends a frame per tick.
                var edge=Frame(witness,actors=>actors.Length==3 && actors[0].GetProperty("dragging").GetInt32()==patient.Id &&
                    actors[0].GetProperty("action") is {ValueKind:JsonValueKind.Object} action &&
                    action.GetProperty("verb").GetString()=="exit" &&
                    Math.Abs(action.GetProperty("left").GetDouble()-Simulation.Step)<.0001);
                await helper.Send(new{type="input",input=new{zone=map.Id,forward=.1}});
                await Task.Delay(100);
                await helper.Send(new{type="input",input=new{zone=map.Id,forward=0}});
                await edge;
                if(boundary=="both-after")
                    await Frame(witness,actors=>actors.Length==1 && actors[0].GetProperty("id").GetInt32()==third.Id);
                if(boundary.StartsWith("both",StringComparison.Ordinal)){
                    await Task.WhenAll(Task.Run(helper.Dispose),Task.Run(injured.Dispose));
                    helper=null;injured=null;
                }else if(boundary=="patient-last"){
                    injured.Dispose();injured=null;
                    await helper.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
                    helper.Dispose();helper=null;
                }else{
                    helper.Dispose();helper=null;
                }
                // A frame only lists actors in this sector. Verify actual socket removal as well.
                int expectedOnline=injured==null?1:2;
                bool removed=false;
                for(int n=0;n<40 && !removed;n++){
                    await witness.Send(new{type="ping",id=n});
                    var pong=await witness.Next(p=>p.GetProperty("type").GetString()=="pong");
                    removed=pong.GetProperty("online").GetInt32()==expectedOnline;
                    if(!removed)await Task.Delay(50);
                }
                if(!removed)throw new Exception("Disconnect was not observed");
                injured?.Dispose();injured=null;
                witness.Dispose();witness=null;
                await host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
                if(host.ExitCode!=0)throw new Exception("Campaign shutdown failed");
                var checkpoint=file.Read();
                var h=checkpoint.Players["a"];var q=checkpoint.Players["patient"];var t=checkpoint.Players["third"];
                bool Delivered(Player person)=>person.Zone==0 && person.LastTrip is {Outcome:"delivered"} trip && trip.Exit==exit.Name;
                bool Waiting(Player person)=>person.Zone==map.Id && person.LastTrip==null;
                bool joint=Delivered(h)&&Delivered(q);
                bool solo=Delivered(h)&&Waiting(q);
                bool neither=Waiting(h)&&Waiting(q);
                if(!(joint||solo||neither) || (boundary=="both-after" && !joint) ||
                    (boundary=="patient-last" && neither) || (boundary=="rescuer-last" && solo) ||
                    h.Rescues!=(joint?1:0) || !Waiting(t) || checkpoint.Maps[map.Id].Generation!=map.Generation ||
                    checkpoint.Maps[map.Id].RefreshPending!=Delivered(h))
                    throw new Exception($"Invalid last-tick settlement: {boundary}, zones {h.Zone}/{q.Zone}/{t.Zone}");
                foreach(var (owner,id) in new[]{(h,lamp),(q,wire),(t,thirdItem)}){
                    var pack=owner.Zone==0?owner.Prepared:owner.Grid!.Items;
                    var copies=checkpoint.Players.Values.SelectMany(p=>p.Prepared.Concat(p.Stash).Concat(p.Grid?.Items??[]))
                        .Concat(checkpoint.Locker!.Items).Concat(checkpoint.Maps.Values.SelectMany(m=>m.Caches??[]).SelectMany(b=>b.Items));
                    if(pack.Count(i=>i.Id==id && i.Qty==1)!=1 || copies.Count(i=>i.Id==id)!=1)
                        throw new Exception("Lost or duplicated rescue cargo: "+id);
                }
                Console.WriteLine($"PASS {boundary}: {(joint?"joint exit":solo?"rescuer exited alone":"both remained")}, rescues {h.Rescues}, generation {map.Generation}, three unique cargo IDs");
                return;
            }            var witnessEvent=Frame(witness,actors=>interruptCountdown ?
                actors.Length==3 && actors[0].GetProperty("action") is {ValueKind:JsonValueKind.Object} action &&
                action.GetProperty("verb").GetString()=="exit" && action.GetProperty("left").GetDouble() is >1 and <2.9 &&
                actors[0].GetProperty("dragging").GetInt32()==patient.Id :
                actors.Length==1 && actors[0].GetProperty("id").GetInt32()==third.Id);
            await helper.Send(link);
            await Task.WhenAll(Linked(helper),Linked(injured));
            if(carry){
                helper.Dispose();helper=null;
                await Frame(injured,a=>a.Length==2 && a[0].GetProperty("id").GetInt32()==patient.Id);
                helper=await Join("a");
            }else{
                injured.Dispose();injured=null;
                await Frame(helper,a=>a.Length==2 && a[0].GetProperty("dragging").GetInt32()==0);
                injured=await Join("patient");
            }
            await Frame(helper,a=>a.Length==3 && a[0].GetProperty("dragging").GetInt32()==0);
            await helper.Send(link);
            await Task.WhenAll(Linked(helper),Linked(injured));
            await helper.Send(new{type="input",input=new{zone=map.Id,forward=.1}});
            await Task.Delay(120);
            await helper.Send(new{type="input",input=new{zone=map.Id,forward=0}});
            await helper.Send(new{type="extract",id=map.Id});
            Task AtBase(Peer p)=>p.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
            await witnessEvent;
            if(interruptCountdown){
                if(carry){helper.Dispose();helper=null;}
                else{injured.Dispose();injured=null;}
                await Frame(witness,actors=>actors.Length==2);
                // Allow the original three-second exit to expire with one participant offline.
                if(carry)await Task.Delay(3200);
                else await AtBase(helper!);
                if(carry)helper=await Join("a");
                else injured=await Join("patient");
            }else{
                await Task.WhenAll(AtBase(helper),AtBase(injured));
            }
            // Read only the published JSON while the server holds the lease.
            async Task Checkpoint(Func<World,bool> match){
                var clock=System.Diagnostics.Stopwatch.StartNew();
                while(clock.Elapsed.TotalSeconds<6){
                    using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                    var current=JsonSerializer.Deserialize<World>(stream,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                    if(match(current))return;
                    await Task.Delay(100);
                }
                throw new Exception($"Missing raid checkpoint (carry={carry}, interrupted={interruptCountdown})");
            }
            bool Owns(Player p,int id)=>p.Zone==0 ? p.Prepared.Count(i=>i.Id==id)==1 : p.Grid?.Items.Count(i=>i.Id==id)==1;
            await Checkpoint(w=>w.Players["third"].Zone==map.Id && w.Maps[map.Id].Generation==map.Generation &&
                Owns(w.Players["third"],thirdItem) && Owns(w.Players["patient"],wire) && Owns(w.Players["a"],lamp) &&
                (interruptCountdown ? w.Players["patient"].Zone==map.Id && w.Players["patient"].LastTrip==null &&
                    w.Players["a"].Rescues==0 && (carry?w.Players["a"].LastTrip==null:w.Players["a"].Zone==0) :
                    w.Maps[map.Id].RefreshPending && w.Players["a"].Rescues==1 && w.Players["patient"].Zone==0));
            if(!interruptCountdown){
                await witness.Send(new{type="input",input=new{zone=map.Id,forward=.1}});
                await Task.Delay(120);
                await witness.Send(new{type="input",input=new{zone=map.Id,forward=0}});
                await witness.Send(new{type="extract",id=map.Id});
                await AtBase(witness);
            }
            helper!.Dispose();helper=null;injured!.Dispose();injured=null;witness.Dispose();witness=null;
            await host.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
            if(host.ExitCode!=0)throw new Exception("Campaign did not close normally");
        }finally{
            helper?.Dispose();injured?.Dispose();witness?.Dispose();
            if(!host.HasExited)await Stop(host,path);
        }
        var saved=file.Read();
        if(interruptCountdown){
            if(saved.Maps[map.Id].Generation!=map.Generation || saved.Players["a"].Rescues!=0 ||
                saved.Players["patient"].Grid!.Items.Count(i=>i.Id==wire)!=1 || saved.Players["third"].Grid!.Items.Count(i=>i.Id==thirdItem)!=1)
                throw new Exception("Disconnect duplicated rescue or lost raid cargo");
            Console.WriteLine($"PASS countdown interrupted by {(carry?"rescuer":"patient")}, third player's raid retained");
            return;
        }
        if(saved.Players["third"].Prepared.Count(i=>i.Id==thirdItem)!=1)throw new Exception("Third player's cargo lost");
        foreach(var (token,item,other) in new[]{("a",lamp,wire),("patient",wire,lamp)}){
            var p=saved.Players[token];
            if(p.Zone!=0 || p.Down || p.LastTrip?.Outcome!="delivered" || p.LastTrip.Exit!=exit.Name ||
                p.Prepared.Count(i=>i.Id==item && i.Qty==1)!=1 || p.Prepared.Any(i=>i.Id==other))
                throw new Exception($"Joint exit or loot mismatch for {token} (carry={carry})");
        }
        if(saved.Players["a"].Rescues!=1 || saved.Maps[map.Id].Generation!=map.Generation+1)
            throw new Exception("Rescue credit or raid reset count differs");
        Console.WriteLine($"PASS {(carry?"carry, rescuer reconnect":"drag, patient reconnect")}: joint exit, one rescue, cargo {lamp}/{wire}");
    }
}

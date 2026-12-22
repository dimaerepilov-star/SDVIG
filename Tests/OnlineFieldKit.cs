using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task FieldKitPeers(int port=0)
    {
        if(port==0)
        {
            using var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            port=((IPEndPoint)listener.LocalEndpoint).Port;
        }
        static int N(JsonElement obj,string key)=>obj.GetProperty(key).GetInt32();
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception("Field kit peers: "+label);
        }
        static bool Packet(JsonElement p,string type)=>p.GetProperty("type").GetString()==type;
        static bool Empty(JsonElement stock)=>stock.GetProperty("standby").ValueKind==JsonValueKind.Null &&
            !stock.GetProperty("standbyLoan").GetBoolean() && N(stock,"wearing")==0 && N(stock,"activeSlot")==1;
        static Task<JsonElement> Stock(Peer who,Func<JsonElement,bool> match)=>
            who.Next(p=>Packet(p,"stock") && N(p,"zone")==3 && match(p));
        static Task Select(Peer who,JsonElement stock,int slot)=>
            who.Send(new{type="loot",id=3,rev=N(stock,"rev"),text="switchSlot",stock=new{slot}});
        using var save=new CampaignChecks.TestWorld();
        var world=World.New();world.Rules=new(1,false);Yard17.Attach(world,Yard17.East);
        var map=world.Maps[3];
        string[] tokens=["fixture-alpha","fixture-beta"];
        var players=tokens.Select(token=>world.Connect(token,true)).ToArray();
        foreach(var player in players)world.Enter(player,map);
        var tool=world.Locker!.Create("ks-m",parts:Armory.Starter(),loaded:7);
        var coat=world.Locker.Create("coat12") with {Integrity=45};
        var box=new Cache{Id=map.Caches!.Count+1,Kind="pack",Title="Проверка",Discovered=2,
            X=map.StartX,Z=map.StartZ,Y=players[0].Y,Items=[tool,coat]};
        map.Caches.Add(box);
        foreach(var p in players)
        {
            p.X=box.X;p.Z=box.Z;p.Y=box.Y;
            Check(Salvage.Nearby(p,map)==box,"fixture proximity");
        }
        save.File.Write(world,false);
        var executable=Environment.GetEnvironmentVariable("SDVIG_CURRENT");
        int winner;
        async Task Observe(Peer observer,bool active,int cut)
        {
            await observer.State(s=>
            {
                var team=s.GetProperty("team");
                if(team.GetArrayLength()!=2)return false;
                var member=team.EnumerateArray().Single(m=>N(m,"id")==players[winner].Id);
                foreach(string key in new[]{"standby","standbyLoan","activeSlot","loanLinks","tool","stash"})
                    Check(!member.TryGetProperty(key,out _),"private team field "+key);
                if(N(member,"cut")!=cut)return false;
                var gear=member.GetProperty("gear");
                if(active)return gear.GetRawText()==System.Text.Encoding.UTF8.GetString(Messages.Pack(tool.Parts!));
                return gear.GetArrayLength()==1 && N(gear[0],"id")==0 &&
                    gear[0].GetProperty("kind").GetString()=="shift" &&
                    N(gear[0],"wear")==100-LoadoutDraft.LoanIntegrity;
            });
        }
        using(var host=Start(port,save.SavePath,executable,false,"--campaign"))
        {
            try
            {
                using var a=await new Peer().Join(port,tokens[0],true,true);
                using var b=await new Peer().Join(port,tokens[1],true,true);
                Peer[] peers=[a,b];
                var initial=await Task.WhenAll(peers.Select(p=>Stock(p,s=>N(s,"box")==box.Id)));
                Check(initial.All(s=>Empty(s) && N(s,"ver")==box.Revision && s.GetProperty("items").GetArrayLength()==2),"initial stock");
                Task Wear(int i,JsonElement s,int item,int slot)=>peers[i].Send(new{type="loot",id=3,rev=N(s,"rev"),
                    text="wear",stock=new{box=box.Id,ver=N(s,"ver"),item,slot}});
                await Task.WhenAll(Wear(0,initial[0],tool.Id,2),Wear(1,initial[1],tool.Id,2));
                bool[] rejected=new bool[2];
                static bool Bad(JsonElement p)=>Packet(p,"notice") && p.GetProperty("tone").GetString()=="bad";
                var after=await Task.WhenAll(Enumerable.Range(0,2).Select(i=>peers[i].Next(p=>
                {
                    if(Bad(p))rejected[i]=true;
                    return Packet(p,"stock") && N(p,"box")==box.Id && N(p,"ver")==box.Revision+1;
                })));
                winner=Enumerable.Range(0,2).Single(i=>!Empty(after[i]));
                int loser=1-winner;
                if(!rejected[loser])await peers[loser].Next(Bad);
                Check(!rejected[winner] && after.All(s=>s.GetProperty("items").GetArrayLength()==1 &&
                    N(s.GetProperty("items")[0],"id")==coat.Id) && N(after[winner].GetProperty("standby"),"id")==tool.Id &&
                    N(after[winner],"activeSlot")==1 && N(after[loser],"rev")==N(initial[loser],"rev"),"single winner");
                var owner=peers[winner];var observer=peers[loser];
                await Wear(winner,after[winner],coat.Id,-1);
                var dressed=await Stock(owner,s=>N(s,"vest")==coat.Id);
                Check(N(dressed.GetProperty("chest"),"integrity")==45,"armor condition");
                await Observe(observer,false,coat.Type.Cut);
                await Select(owner,dressed,2);
                var held=await Stock(owner,s=>N(s,"activeSlot")==2);
                Check(N(held,"wearing")==tool.Id && held.GetProperty("standbyLoan").GetBoolean(),"selected slot");
                await Observe(observer,true,coat.Type.Cut);
                await Task.Delay(1400);
            }
            finally{await Stop(host,save.SavePath);}
        }
        using(var host=Start(port,save.SavePath,executable,false,"--campaign"))
        {
            try
            {
                using var owner=await new Peer().Join(port,tokens[winner],true,true);
                using var other=await new Peer().Join(port,tokens[1-winner],true,true);
                var restored=await Stock(owner,_=>true);
                Check(N(restored,"activeSlot")==2 && N(restored,"vest")==coat.Id &&
                    N(restored.GetProperty("tool"),"id")==tool.Id && N(restored.GetProperty("tool"),"loaded")==7 &&
                    Empty(await Stock(other,_=>true)),"restart ownership and load");
                await Select(owner,restored,1);
                var back=await Stock(owner,s=>N(s,"activeSlot")==1);
                Check(N(back.GetProperty("standby"),"id")==tool.Id && N(back.GetProperty("standby"),"loaded")==7,"switch back after restart");
                await Observe(other,false,coat.Type.Cut);
            }
            finally{await Stop(host,save.SavePath);}
        }
        Console.WriteLine("PASS  Field kit: two WebSocket peers, one cache winner, public outfit, private standby, restart and switch back");
    }
}

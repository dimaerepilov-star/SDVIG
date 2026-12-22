using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    readonly record struct CombatState(int Id,int Shots,int Ammo);

    public static async Task CombatReconnect()
    {
        var dir=Directory.CreateTempSubdirectory("sdvig-combat-resume-").FullName;
        var path=Path.Combine(dir,"world.json");
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        Process Launch()=>Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign","--room-loopback");
        static async Task<CombatState> Frame(Peer peer,int id,int roster,Func<JsonElement,bool>? match=null)
        {
            JsonElement actor=default;
            await peer.Next(packet=>{
                if(packet.GetProperty("type").GetString()!="frame" || packet.GetProperty("id").GetInt32()!=2)return false;
                var players=packet.GetProperty("players");
                if(players.GetArrayLength()!=roster)return false;
                actor=players.EnumerateArray().SingleOrDefault(p=>p.GetProperty("id").GetInt32()==id);
                return actor.ValueKind==JsonValueKind.Object && (match==null || match(actor));
            });
            return new(id,actor.GetProperty("shots").GetInt32(),actor.GetProperty("ammo").GetInt32());
        }
        static async Task<int> Deploy(Peer peer)
        {
            await peer.Send(new{type="base"});
            await peer.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
            await peer.Send(new{type="deploy",id=2});
            var state=await peer.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==2);
            return state.GetProperty("me").GetProperty("id").GetInt32();
        }
        static async Task<CombatState> Fire(Peer peer,int id,int initial)
        {
            await peer.Send(new{type="input",input=new{zone=2,seq=1,fire=true}});
            await Frame(peer,id,2,p=>p.GetProperty("shots").GetInt32()>initial);
            await peer.Send(new{type="input",input=new{zone=2,seq=2,fire=false}});
            return await Frame(peer,id,2,p=>p.GetProperty("ack").GetInt32()==2);
        }
        string guestToken,ownerToken;
        CombatState guestState,ownerState;
        using(var first=Launch()){
            try{
                using var owner=await new Peer().Join(port,"",true,true);
                ownerToken=owner.Token;
                int ownerId=await Deploy(owner);
                using(var guest=await new Peer().Join(port,"",true,true)){
                    guestToken=guest.Token;
                    int id=await Deploy(guest);
                    var shots=await Task.WhenAll(Fire(owner,ownerId,0),Fire(guest,id,0));
                    ownerState=shots[0];guestState=shots[1];
                }
                await Frame(owner,ownerId,1);
                using var resumed=await new Peer().Join(port,guestToken,true,true);
                if(resumed.Token!=guestToken || await Frame(resumed,guestState.Id,2)!=guestState ||
                    await Frame(owner,guestState.Id,2)!=guestState)
                    throw new Exception("Combat reconnect lost profile or replayed fire");
                guestState=await Fire(resumed,guestState.Id,guestState.Shots);
                await Frame(owner,guestState.Id,2,p=>p.GetProperty("shots").GetInt32()==guestState.Shots &&
                    p.GetProperty("ammo").GetInt32()==guestState.Ammo);
                resumed.Dispose();
                owner.Dispose();
                // Wait for the disconnect save to become visible before killing the server.
                    var deadline=Stopwatch.StartNew();
                    while(true){
                        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                        using var doc=JsonDocument.Parse(input);
                        var players=doc.RootElement.GetProperty("players");
                        if(players.TryGetProperty(guestToken,out var saved) && saved.GetProperty("shots").GetInt32()==guestState.Shots &&
                            players.GetProperty(ownerToken).GetProperty("shots").GetInt32()==ownerState.Shots)break;
                        if(deadline.Elapsed.TotalSeconds>=5)throw new Exception("Combat checkpoint timed out");
                        await Task.Delay(50);
                    }
            }finally{await Stop(first,path);}
        }
        void Verify(World w){
            foreach(var (key,s) in new[]{(guestToken,guestState),(ownerToken,ownerState)}){
                var p=w.Players[key];
                if(p.Zone!=2 || p.Id!=s.Id || p.Shots!=s.Shots || (int)(p.Energy/Simulation.Cost)!=s.Ammo)
                    throw new Exception($"Persisted zone {p.Zone}, profile {p.Id}, shots {p.Shots}, energy {p.Energy}; expected {s}");
            }
        }
        var isolated=Path.Combine(dir,"snapshot-only.json");
        File.Copy(path+".sqlite",isolated+".sqlite");
        Verify(new WorldFile(isolated).Read());
        Verify(new WorldFile(path).Read());
        using var restarted=Launch();
        try{
            using var guest=await new Peer().Join(port,guestToken,true,true);
            using var owner=await new Peer().Join(port,ownerToken,true,true);
            if(guest.Token!=guestToken || owner.Token!=ownerToken || await Frame(guest,guestState.Id,2)!=guestState ||
                await Frame(owner,ownerState.Id,2)!=ownerState)throw new Exception("Restart changed combat state");
            var next=await Fire(guest,guestState.Id,guestState.Shots);
            if(next.Ammo>=guestState.Ammo)throw new Exception("Post-restart fire did not consume ammunition");
            Console.WriteLine($"PASS combat reconnect and restart: owner {ownerState.Shots}/{ownerState.Ammo}, guest {guestState.Shots}/{guestState.Ammo}, guest after new fire {next.Shots}/{next.Ammo} (shots/ammo)");
        }finally{await Stop(restarted,path);}
    }
}

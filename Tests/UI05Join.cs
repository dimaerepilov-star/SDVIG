using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;
using Sdvig.Yard;

public static class UI05Join
{
    public static void Run()=>Online.Join05().GetAwaiter().GetResult();
}

static partial class Online
{
    // Launch the real executable with the Unity slot-creation options, then
    // restart the same test world as a standalone host. No Unity process here.
    internal static async Task Join05()
    {
        static void Check(bool success,string label)
        {
            if(!success)throw new InvalidOperationException("UI05 join: "+label);
            Console.WriteLine("PASS UI05 join "+label);
        }
        static bool Packet(JsonElement p,string type)=>p.GetProperty("type").GetString()==type;
        static async Task<JsonElement> Manage(Peer owner,string action)
        {
            await owner.Send(new{type="room",text=action,network=ShiftAddress.Local});
            var response=await owner.Next(p=>Packet(p,"room"));
            if(response.GetProperty("error").GetString()!="")throw new InvalidOperationException("room "+action);
            return response;
        }
        static (int port,string access) Invitation(JsonElement response)
        {
            if(!ShiftAddress.Parse(response.GetProperty("invitation").GetString()!,out var endpoint,out var code,out _) ||
                !endpoint.StartsWith("127.0.0.1:",StringComparison.Ordinal) || code.Length!=32)
                throw new InvalidOperationException("Expected private loopback invitation");
            return (int.Parse(endpoint.Split(':')[1]),code);
        }
        static async Task<long> Count(Peer peer,int want)
        {
            for(int i=1;i<=35;i++)
            {
                await peer.Send(new {type="ping",id=i,take=true});
                var pong=await peer.Next(p=>Packet(p,"pong") && p.GetProperty("id").GetInt32()==i);
                var team=pong.GetProperty("team");
                if(pong.GetProperty("online").GetInt32()==want && team.GetArrayLength()==want &&
                    team.EnumerateArray().Select(p=>p.GetProperty("id").GetInt32()).Distinct().Count()==want &&
                    pong.GetProperty("saving").GetBoolean())return pong.GetProperty("shiftTicks").GetInt64();
                await Task.Delay(50);
            }
            throw new InvalidOperationException("Expected unique connected players: "+want);
        }
        using var save=new CampaignChecks.TestWorld();
        var id=Guid.NewGuid();
        string[] tokens=["","","",""];
        foreach(bool automatic in new[]{true,false})
        {
            using var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
            string[] mode=automatic?["--stop-when-empty","--create-slot",id.ToString("N"),"--difficulty","1"]:
                ["--resume-slot",id.ToString("N")];
            Console.WriteLine(automatic?"UI05 process create-slot, stop-when-empty":"UI05 process standalone resume-slot");
            using var server=Start(port,save.SavePath,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,
                ["--campaign","--room-loopback","--home-layout","17002",..mode]);
            try
            {
                using var owner=await new Peer().Join(port,tokens[0],true,true);
                var closed=await Manage(owner,"list");
                Check(closed.GetProperty("invitation").GetString()=="" && closed.GetProperty("routes").GetArrayLength()==1 &&
                    closed.GetProperty("routes")[0].GetProperty("ip").GetString()==ShiftAddress.Local,"closed by default, loopback only");
                var invite=Invitation(await Manage(owner,"open"));
                using var wrong=await new Peer().Join(invite.port,"",true,true);
                Check(wrong.Refusal=="access","missing invitation refused");
                using var first=await new Peer().Join(invite.port,tokens[1],true,true,invite.access);
                using var second=await new Peer().Join(invite.port,tokens[2],true,true,invite.access);
                using var third=await new Peer().Join(invite.port,tokens[3],true,true,invite.access);
                string[] connected=[owner.Token,first.Token,second.Token,third.Token];
                Check(connected.All(t=>t.Length>0) && connected.Distinct().Count()==4 &&
                    (automatic || connected.SequenceEqual(tokens)),"four distinct profiles in the same world");
                tokens=connected;
                await Count(owner,4);
                var roster=await first.Next(p=>Packet(p,"coop") && p.GetProperty("coop").GetProperty("members")
                    .EnumerateArray().Count(m=>m.GetProperty("online").GetBoolean())==4);
                Check(roster.GetProperty("coop").GetProperty("members").EnumerateArray().All(m=>
                    m.GetProperty("online").GetBoolean() && !m.TryGetProperty("x",out _) && !m.TryGetProperty("z",out _)),
                    "four online in group without coordinates");
                using var fifth=await new Peer().Join(invite.port,"",true,true,invite.access);
                Check(fifth.Refusal=="full","fifth refused");
                using var busy=await new Peer().Join(invite.port,second.Token,true,true,invite.access);
                Check(busy.Refusal=="busy" && busy.Replacement?.Length==32,"profile replacement requires confirmation");
                await Count(second,4);
                using var replacement=await new Peer().Join(invite.port,second.Token,true,true,invite.access,replaceSession:busy.Replacement);
                Check(replacement.Token==second.Token && Packet(await replacement.Next(_=>true),"state"),"confirmed replacement at capacity");
                using var replay=await new Peer().Join(invite.port,second.Token,true,true,invite.access,replaceSession:busy.Replacement);
                Check(replay.Refusal=="busy" && replay.Replacement!=busy.Replacement,"stale replacement refused");
                await Count(replacement,4);
                var revoked=await Manage(owner,"revoke");
                using var history=await new Peer().Join(invite.port,third.Token,true,true,invite.access);
                Check(revoked.GetProperty("invitation").GetString()=="" && history.Refusal=="access" &&
                    history.Replacement==null,"revoked invitation refused before takeover");
                var next=Invitation(await Manage(owner,"open"));
                using var old=await new Peer().Join(next.port,third.Token,true,true,invite.access);
                Check(next.access!=invite.access && old.Refusal=="access","old invitation remains invalid after reissue");
                owner.Dispose();
                long before=await Count(first,3);
                await first.Send(new{type="base"});
                await first.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0 &&
                    s.GetProperty("team").GetArrayLength()==3);
                await Task.Delay(150);
                long after=await Count(third,3);
                Check(after>before && !server.HasExited,"three guests continue and world advances without owner");
                using var back=await new Peer().Join(port,tokens[0],true,true);
                Check(back.Token==tokens[0] && Invitation(await Manage(back,"list"))==next,"owner resumes live room");
                await Count(back,4);
                var closing=Manage(back,"close");
                await first.Next(p=>Packet(p,"roomClosed"));
                first.Dispose();replacement.Dispose();third.Dispose();
                await closing;
                await Count(back,1);
                var fresh=Invitation(await Manage(back,"open"));
                using(var guest=await new Peer().Join(fresh.port,tokens[1],true,true,fresh.access))
                {
                    Check(guest.Token==tokens[1],"fresh invitation resumes existing guest");
                    await Count(guest,2);
                }
                await Count(back,1);
                await Manage(back,"close");
                // Let the simulation observe a closed room with one local owner
                // before testing the eight-second empty-server shutdown policy.
                await Task.Delay(150);
                await Count(back,1);
                back.Dispose();
                if(automatic)
                {
                    await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
                    Check(server.ExitCode==0,"automatic server exits when empty");
                }
                else
                {
                    await Task.Delay(9000);
                    Check(!server.HasExited,"standalone remains available past automatic idle timeout");
                    using var reconnect=await new Peer().Join(port,tokens[0],true,true);
                    await Count(reconnect,1);
                    Check(reconnect.Token==tokens[0],"standalone accepts returning owner");
                }
            }
            finally{await Stop(server,save.SavePath);}
            var persisted=save.File.Read(id);
            Check(persisted.Players.Count==4 && tokens.All(persisted.Players.ContainsKey) && persisted.Rules!=null,
                "same four persistent profiles, no extra member");
        }
    }
}

using Sdvig;
using Sdvig.Yard;
using System.Net;
using System.Text.Json;

static partial class Online
{
    static async Task RoomChecks(int port)
    {
        static void Expect(bool value,string label)
        {
            if(!value)throw new Exception("Room: "+label);
        }
        const string example="1234567890ABCDEF1234567890ABCDEF";
        ShiftAddress.Route[] virtualNets=[new("Radmin VPN","26.0.0.10"),new("Hamachi","25.1.1.2"),new("Tailscale","100.65.0.3")];
        foreach(var route in virtualNets)
        {
            var link=ShiftAddress.Invite(route.ip,8828,example);
            Expect(ShiftAddress.Parse(link,out var target,out var key,out _,virtualNets) && target==route.ip+":8828" && key==example,"virtual invite");
            Expect(!ShiftAddress.Parse(link,out _,out _,out _,[]),"adapter not connected");
            Expect(ShiftAddress.Network(IPAddress.Parse(route.ip),"ordinary ethernet")=="","no raw virtual addresses");
            Expect(ShiftAddress.Network(IPAddress.Parse(route.ip),route.name)==route.name,"adapter classification");
        }
        Expect(ShiftAddress.Parse("http://192.168.10.8:8827/#1234567812345678",out _,out _,out _),"classic LAN");
        Expect(ShiftAddress.Parse("localhost",out var home,out _,out _) && home=="127.0.0.1:8827","east shortcut");
        foreach(var invalid in new[]{ "", "http://127.0.0.1:65536", "127.1:82", "127.0.0.1:0", "127.0.0.1/other", "sdvig://192.168.1.10:8828/",
            "sdvig://192.168.1.10:8828/#ZZZZZZZZZZZZZZZZ", "sdvig://10.2.3.4:20/?x#"+example,"8.8.8.8:8827/#"+example,
            "http://u@10.0.0.1:8/#"+example, "file:///C:/test", "sdvig://192.168.0.2:3/#"+example+"#"+example, "10.1.1.1", "sdvig://localhost\\foo:80" })
            Expect(!ShiftAddress.Parse(invalid,out _,out _,out _,[]),"accepted malformed link");
        // Verify enumeration without writing any actual machine addresses to test logs.
        var routes=ShiftAddress.Interfaces();
        Expect(routes.All(r=>ShiftAddress.Network(IPAddress.Parse(r.ip),r.name)!=""),"enumerated network");
        Console.WriteLine("PASS  Invitations: private LAN, three VPN adapters, invalid address and disconnected VPN checks");

        var temp=Directory.CreateTempSubdirectory("sdvig-room-");
        try
        {
            var path=Path.Combine(temp.FullName,"room.json");
            var exe=Environment.GetEnvironmentVariable("SDVIG_CURRENT");
            using var server=Start(port,path,exe,false,"--campaign","--home-layout","17005","--room-loopback","--stop-when-empty");
            static bool Packet(JsonElement p,string kind)=>p.GetProperty("type").GetString()==kind;
            static async Task<JsonElement> Manage(Peer peer,string verb,string ip="127.0.0.1")
            {
                await peer.Send(new{type="room",text=verb,network=ip});
                return await peer.Next(p=>Packet(p,"room"));
            }
            static (int port,string access) ReadInvite(JsonElement p)
            {
                Expect(ShiftAddress.Parse(p.GetProperty("invitation").GetString()!,out var endpoint,out var code,out _)
                    && endpoint.StartsWith("127.0.0.1:") && code.Length==32,"room was not opened");
                return (int.Parse(endpoint.Split(':')[1]),code);
            }
            static async Task<int> Count(Peer peer,int want)
            {
                for(int i=1;i<=30;i++)
                {
                    await peer.Send(new{type="ping",id=i,take=true});
                    var response=await peer.Next(p=>Packet(p,"pong"));
                    Expect(response.GetProperty("id").GetInt32()==i && response.GetProperty("seed").GetInt32()==17005 &&
                        response.GetProperty("saving").GetBoolean(),"heartbeat");
                    var team=response.GetProperty("team");
                    if(team.GetArrayLength()==want && response.GetProperty("online").GetInt32()==want)return want;
                    await Task.Delay(60);
                }
                throw new Exception("Room: incorrect online count");
            }
            try
            {
                using var owner=await new Peer().Join(port,"",true,true);
                var closed=await Manage(owner,"list");
                Expect(closed.GetProperty("invitation").GetString()=="" && closed.GetProperty("routes").GetArrayLength()==1,"closed by default");
                var first=closed.GetProperty("routes")[0];
                Expect(first.GetProperty("name").GetString()=="На этом ПК" && first.GetProperty("ip").GetString()==ShiftAddress.Local,"route carries a label and an address");
                var stale=await Manage(owner,"open","192.168.0.50");
                Expect(stale.GetProperty("error").GetString()!="" && stale.GetProperty("address").GetString()=="","stale network rejected");
                var invite=ReadInvite(await Manage(owner,"open"));
                Expect(invite.port!=port && ReadInvite(await Manage(owner,"open"))==invite,"duplicate opening");
                using(var wrong=await new Peer().Join(invite.port,"",true,true,""))
                    Expect(wrong.Refusal=="access","missing key");
                using(var wrong=await new Peer().Join(invite.port,"",true,true,example))
                    Expect(wrong.Refusal=="access","wrong key");
                using(var wrong=await new Peer().Join(invite.port,"",false,true,invite.access))
                    Expect(wrong.Refusal=="version","require Unity guest");
                using var guest=await new Peer().Join(invite.port,"",true,true,invite.access,true);
                string guestKey=guest.Token;
                Expect(guestKey!="" && owner.Token!=guestKey,"separate profiles");
                await guest.Send(new{type="room",text="close"});
                var denied=await guest.Next(p=>Packet(p,"notice") || Packet(p,"room"));
                Expect(Packet(denied,"notice") && !denied.GetRawText().Contains(invite.access),"guest cannot manage or retrieve invitations");
                await Count(owner,2);
                using(var third=await new Peer().Join(invite.port,"",true,true,invite.access))
                using(var fourth=await new Peer().Join(invite.port,"",true,true,invite.access))
                {
                    await Count(guest,4);
                    using var full=await new Peer().Join(invite.port,"",true,true,invite.access);
                    Expect(full.Refusal=="full","capacity");
                }
                await Count(guest,2);
                Console.WriteLine("PASS  Shared room: opt-in, stale interface, access code, guest separation, 4 players, 5th refused and heartbeat");
                await guest.Send(new{type="base"});
                await guest.Send(new{type="deploy",id=3});
                await guest.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==3);
                await owner.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==Yard17.HomeId &&
                    s.GetProperty("team").EnumerateArray().Any(a=>a.GetProperty("zone").GetInt32()==3));
                Console.WriteLine("PASS  Yard roster keeps a partner visible in another sector");
                var initial=await guest.Next(p=>Packet(p,"frame") && p.GetProperty("id").GetInt32()==3);
                Expect(!initial.GetProperty("reuseCaches").GetBoolean() && initial.GetProperty("caches").GetArrayLength()>0,"first sector frame has markers");
                await guest.Send(new{type="input",input=new{zone=3,seq=115}});
                var delta=await guest.Next(p=>Packet(p,"frame") && p.GetProperty("players")[0].GetProperty("ack").GetInt32()==115);
                Expect(delta.GetProperty("reuseCaches").GetBoolean() && delta.GetProperty("caches").ValueKind==JsonValueKind.Null &&
                    delta.GetRawText().Length<initial.GetRawText().Length,"unchanged markers omitted");
                Console.WriteLine($"PASS  Incremental sector frame: {initial.GetRawText().Length} vs {delta.GetRawText().Length} chars, input acknowledged");
                string ownerKey=owner.Token;
                owner.Dispose();
                await Count(guest,1);
                using var back=await new Peer().Join(port,ownerKey,true,true);
                Expect(ReadInvite(await Manage(back,"list"))==invite,"owner reconnect");
                await Count(back,2);
                var closing=Manage(back,"close");
                await guest.Next(p=>Packet(p,"roomClosed"));
                guest.Dispose();
                await closing;
                await Count(back,1);
                var fresh=ReadInvite(await Manage(back,"open"));
                Expect(fresh.access!=invite.access,"rotate access");
                using(var expired=await new Peer().Join(fresh.port,guestKey,true,true,invite.access))
                    Expect(expired.Refusal=="access","expired invite");
                using(var resume=await new Peer().Join(fresh.port,guestKey,true,true,fresh.access,true))
                {
                    Expect(resume.Token==guestKey,"preserved guest");
                    await resume.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==3);
                    var freshFrame=await resume.Next(p=>Packet(p,"frame"));
                    Expect(!freshFrame.GetProperty("reuseCaches").GetBoolean() && freshFrame.GetProperty("caches").GetArrayLength()>0,"restore all markers on reconnect");
                }
                await Manage(back,"close");
                await Count(back,1);
                var saved=new WorldFile(path).Read();
                Expect(saved.Players.Count==4 && saved.Players[guestKey].Zone==3,"guest persisted");
                Expect(!File.ReadAllText(path).Contains(invite.access),"no invite in world");
                Console.WriteLine("PASS  Shared room: owner leaves, field guest continues, close, key rotation, guest resumes in same sector");
            }
            finally {await Stop(server,path);}
        }
        finally {temp.Delete(true);}
    }
}

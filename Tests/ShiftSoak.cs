using Sdvig;
using Sdvig.Yard;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

static partial class Online
{
    // A real-time run covering two warehouse rotations and a rain shower.
    // Always a fresh, isolated world. No calls to the user's game or VPN.
    public static async Task ShiftSoak()
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var temp=Directory.CreateTempSubdirectory("sdvig-shift-");
        var path=Path.Combine(temp.FullName,"test.json");
        using var server=Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,
            "--campaign","--room-loopback","--home-layout","17002","--stop-when-empty");
        static bool Packet(JsonElement p,string kind)=>p.GetProperty("type").GetString()==kind;
        static void Expect(bool condition,string text){if(!condition)throw new Exception("Shift run: "+text);}
        try
        {
            using var host=await new Peer().Join(port,"",true,true,"",true);
            await host.Send(new{type="room",text="open",network="127.0.0.1"});
            var setup=await host.Next(p=>Packet(p,"room"));
            Expect(ShiftAddress.Parse(setup.GetProperty("invitation").GetString()!,out var endpoint,out var code,out _)
                && endpoint.StartsWith("127.0.0.1:"),"loopback only");
            int guestPort=int.Parse(endpoint.Split(':')[1]);
            async Task<Peer> Visit(int sector)
            {
                var member=await new Peer().Join(guestPort,"",true,true,code,true);
                Expect(member.Token.Length>0,"guest admission");
                await member.Send(new{type="base"});
                if(sector>0)await member.Send(new{type="deploy",id=sector});
                await member.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==sector);
                return member;
            }
            using var desk=await Visit(0);
            using var a=await Visit(3);
            using var b=await Visit(3);
            var elapsed=Stopwatch.StartNew();
            async Task Watch(Peer player,int zone,int number)
            {
                int serial=0,frames=0,seq=0,lastAck=0,pulses=0,compact=0;
                long ticks=0;
                bool wet=false,air=false,prone=false,low=false;
                string[] moves=["crouch","prone","prone","jump"];
                while(ticks<ShiftCycle.Frequency*(ShiftDuty.Span*2+8))
                {
                    if(elapsed.Elapsed.TotalSeconds>440)throw new TimeoutException("Shift clock stopped");
                    if(zone!=0)
                    {
                        if(seq%20==0)await player.Send(new{type=moves[(seq/20+number)%moves.Length],id=zone});
                        await player.Send(new{type="input",input=new{zone,seq=++seq,yaw=Math.Sin(.02*seq)}});
                    }
                    int id=++pulses;
                    await player.Send(new{type="ping",id,take=id%10==1});
                    var echo=await player.Next(p=>
                    {
                        if(Packet(p,"frame") && p.GetProperty("id").GetInt32()==zone)
                        {
                            frames++;
                            if(zone>0 && p.GetProperty("reuseCaches").GetBoolean())compact++;
                            foreach(var person in p.GetProperty("players").EnumerateArray())
                            {
                                lastAck=Math.Max(lastAck,person.GetProperty("ack").GetInt32());
                                air|=person.GetProperty("air").GetBoolean();
                                low|=person.GetProperty("stance").GetInt32()==1;
                                prone|=person.GetProperty("stance").GetInt32()==2;
                            }
                        }
                        if(Packet(p,"state"))serial=Math.Max(serial,p.GetProperty("duty").GetProperty("serial").GetInt32());
                        return Packet(p,"pong") && p.GetProperty("id").GetInt32()==id;
                    });
                    Expect(echo.GetProperty("online").GetInt32()==4 && echo.GetProperty("saving").GetBoolean(),"roster and save");
                    long now=echo.GetProperty("shiftTicks").GetInt64();
                    Expect(now>=ticks,"clock went backwards");
                    if(zone==0 && now/(60*ShiftCycle.Frequency)!=ticks/(60*ShiftCycle.Frequency))
                        Console.WriteLine($"Shift {now/ShiftCycle.Frequency}s, request {serial}, four connected");
                    ticks=now;
                    wet|=new ShiftCycle(ticks/(double)ShiftCycle.Frequency).Rain>.9;
                    await Task.Delay(100);
                }
                Expect(wet && serial==3,"rain and requests");
                Expect(zone==0 || frames>9000 && lastAck>=seq-10 && air && low && prone,"movement and input confirmation");
                Expect(zone<=0 || compact>frames*.98,"stable site packets");
                Console.WriteLine($"PASS  Profile {number+1}, zone {zone}, {pulses} heartbeats, {frames} frames, {compact} reused marker sets, request {serial}");
            }
            await Task.WhenAll(Watch(host,Yard17.HomeId,0),Watch(desk,0,1),Watch(a,3,2),Watch(b,3,3));
            await host.Send(new{type="room",text="close"});
            await host.Next(p=>Packet(p,"room"));
            host.Dispose();
            await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(18));
            var w=new WorldFile(path).Read();
            Expect(w.Players.Count==4 && w.Players.Values.Count(p=>p.Zone==3)==2 && ShiftDuty.Number(w)==3,"persistence");
            Console.WriteLine($"PASS  Shared world saved in {elapsed.Elapsed.TotalSeconds:0.0}s, server stopped, four profiles");
        }
        finally
        {
            await Stop(server,path);
            temp.Delete(true);
        }
    }
}

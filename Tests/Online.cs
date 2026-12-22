using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;
using Sdvig;

sealed class Peer : IDisposable
{
    readonly ClientWebSocket socket = new();
    readonly byte[] buffer = new byte[512 * 1024];
    public string Token = "";
    public string Refusal = "";
    public string? Replacement;

    public async Task<Peer> Join(int port, string token = "", bool campaign=false, bool search=false,string access="",bool compact=false,string? replaceSession=null)
    {
        socket.Options.SetRequestHeader("Origin", $"http://127.0.0.1:{port}");
        using var limit = new CancellationTokenSource(5000);
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/play"), limit.Token);
        await Send(new { token,campaign,search,access,compact,replaceSession });
        var reply = await Next(_ => true);
        if(reply.TryGetProperty("replaceSession",out var replacement))Replacement=replacement.GetString();
        if (reply.GetProperty("type").GetString() == "refused") Refusal = reply.GetProperty("reason").GetString()!;
        else Token = reply.GetProperty("token").GetString()!;
        return this;
    }

    public async Task Send(object packet) =>
        await socket.SendAsync(Messages.Pack(packet), WebSocketMessageType.Text, true, CancellationToken.None);

    public async Task<JsonElement> Next(Func<JsonElement, bool> match)
    {
        using var limit = new CancellationTokenSource(6000);
        while (true)
        {
            int length = 0;
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), limit.Token);
                if (length==buffer.Length && !result.EndOfMessage)throw new Exception("test packet too large");
                if (result.MessageType == WebSocketMessageType.Close) throw new Exception("socket closed");
                length += result.Count;
            } while (!result.EndOfMessage);
            var packet = JsonSerializer.Deserialize<JsonElement>(buffer.AsSpan(0, length));
            if (match(packet)) return packet;
        }
    }

    public Task<JsonElement> State(Func<JsonElement, bool> match) =>
        Next(p => p.GetProperty("type").GetString() == "state" && match(p));

    public void Dispose() => socket.Dispose();
}

static partial class Online
{
    static Process Start(int port, string path,string? executable=null, bool yard=false, params string[] flags)
    {
        var info = new ProcessStartInfo(executable??Path.Combine(AppContext.BaseDirectory, "Sdvig.exe"))
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true,
            ArgumentList = { "--port", port.ToString(), "--world", path }
        };
        if (yard) info.ArgumentList.Add("--yard");
        foreach(var flag in flags)info.ArgumentList.Add(flag);
        var process = Process.Start(info)!;
        if (process.StandardOutput.ReadLine() == null) throw new Exception("server failed to start");
        return process;
    }

    static int Stat(JsonElement s, string key) => s.GetProperty("me").GetProperty("progress").GetProperty(key).GetInt32();

    static async Task Stop(Process server,string path)
    {
        if(!server.HasExited)server.Kill();
        await server.WaitForExitAsync();
        // On Windows a terminated process can leave its lease busy for a few milliseconds.
        for(int i=0;;i++)
        {
            try { using var lease=new WorldFile(path).Acquire(); return; }
            catch(IOException) when(i<20) { await Task.Delay(50); }
        }
    }

    // Optional real cross-version migration. Give both processes the same disposable file explicitly.
    static async Task Upgrade(string previous,int port,int version)
    {
        var suffixBackup=$".v{version}.bak";
        int width=version==5?76:144;
        var path=Path.Combine(Path.GetTempPath(),$"sdvig-v{version}-{Guid.NewGuid():N}.json");
        JsonElement Mission(JsonElement state,int id)=>state.GetProperty("missions").EnumerateArray().Single(m=>m.GetProperty("id").GetInt32()==id);
        JsonElement Panel(JsonElement state)=>Mission(state,3).GetProperty("lines")[0].GetProperty("panel");
        try
        {
            string token;int tile;
            using(var old=Start(port,path,Path.GetFullPath(previous)))
            {
                try
                {
                    using var p=await new Peer().Join(port);
                    token=p.Token;
                    await p.Send(new{type="accept",id=3});
                    var active=await p.State(s=>Panel(s).ValueKind==JsonValueKind.Object);
                    tile=Array.FindIndex(Panel(active).GetProperty("cells").EnumerateArray().ToArray(),c=>c.GetInt32()!=0);
                    await p.Send(new{type="turn",id=3,line=1,tile,rev=0});
                    await p.Next(s=>s.GetProperty("type").GetString() switch {
                        "lines"=>s.GetProperty("lines")[0].GetProperty("panel").GetProperty("revisions")[tile].GetInt32()==1,
                        "state"=>Panel(s).GetProperty("revisions")[tile].GetInt32()==1,
                        _=>false
                    });
                    await p.Send(new{type="deploy",id=1});
                    await p.Next(s=>s.GetProperty("type").GetString()=="frame" && s.GetProperty("id").GetInt32()==1);
                    await Task.Delay(1450);
                }
                finally{await Stop(old,path);}
            }
            var before=File.ReadAllBytes(path);
            using var current=Start(port,path);
            try
            {
                using var p=await new Peer().Join(port,token);
                var state=await p.State(_=>true);
                if(state.GetProperty("me").GetProperty("zone").GetInt32()!=1 ||
                    Mission(state,1).GetProperty("width").GetInt32()!=width ||
                    Mission(state,2).GetProperty("width").GetInt32()!=144 ||
                    Mission(state,3).GetProperty("width").GetInt32()!=width ||
                    Panel(state).GetProperty("revisions")[tile].GetInt32()!=1 ||
                    Mission(state,2).GetProperty("outing").ValueKind!=JsonValueKind.Object ||
                    (version==6&&Mission(state,1).GetProperty("outing").ValueKind!=JsonValueKind.Object) ||
                    !before.SequenceEqual(File.ReadAllBytes(path+suffixBackup)))
                    throw new Exception($"v{version} world upgrade");
                var frame=await p.Next(s=>s.GetProperty("type").GetString()=="frame");
                if(frame.GetProperty("players")[0].GetProperty("health").GetInt32()!=100||
                    frame.GetProperty("targets").EnumerateArray().Where(t=>t.GetProperty("kind").GetString()=="drone")
                        .Any(t=>t.GetProperty("rival").ValueKind!=JsonValueKind.Object))
                    throw new Exception("Missing 0.6 actor state");
                Console.WriteLine($"PASS  Live 0.{version-1} to 0.6 migration, exact backup, active map, conveyor and new actor state");
            }
            finally{await Stop(current,path);}
        }
        finally
        {
            foreach(var suffix in new[]{"",".tmp",".lock",suffixBackup}) File.Delete(path+suffix);
        }
    }

    static async Task YardCapacity(int port)
    {
        var path = Path.Combine(Path.GetTempPath(), $"sdvig-yard-online-{Guid.NewGuid():N}.json");
        using var server = Start(port, path, yard: true);
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            using var info = JsonDocument.Parse(await http.GetStringAsync($"http://127.0.0.1:{port}/yard-info"));
            if (info.RootElement.GetProperty("yard").GetString() != Yard17.Protocol ||
                info.RootElement.GetProperty("worldId").GetGuid() == Guid.Empty) throw new Exception("yard preflight");
            using var host = await new Peer().Join(port);
            using var busy = await new Peer().Join(port, host.Token);
            if (busy.Refusal != "busy") throw new Exception("busy yard profile");
            await host.Send(new { type = "rename", text = "Смена 17" });
            using var friend = await new Peer().Join(port);
            using var third = await new Peer().Join(port);
            using var fourth = await new Peer().Join(port);
            using var extra = await new Peer().Join(port);
            if (extra.Refusal != "full") throw new Exception("yard capacity");

            var group = await fourth.State(s => s.GetProperty("team").GetArrayLength() == 4 &&
                s.GetProperty("team").EnumerateArray().Any(p => p.GetProperty("name").GetString() == "Смена 17"));
            if (group.TryGetProperty("rack", out _) || group.TryGetProperty("missions", out _))
                throw new Exception("yard should not send unrelated loadouts or maps");
            var snapshot = await host.Next(s => s.GetProperty("type").GetString() == "frame" && s.GetProperty("players").GetArrayLength() == 4);
            var positions = snapshot.GetProperty("players").EnumerateArray()
                .Select(p => (p.GetProperty("x").GetDouble(),p.GetProperty("z").GetDouble())).Distinct().Count();
            if (positions != 4) throw new Exception("yard spawn overlap");

            await host.Send(new { type = "bag", id = 0 });
            await friend.Send(new { type = "jacket", id = 0 });
            static bool DifferentKits(JsonElement s)
            {
                if (s.GetProperty("type").GetString()!="frame") return false;
                var clothes=s.GetProperty("players").EnumerateArray()
                    .OrderBy(p=>p.GetProperty("id").GetInt32())
                    .Select(p=>(p.GetProperty("jacket").GetBoolean(),p.GetProperty("backpack").GetBoolean()));
                return clothes.SequenceEqual([(true,false),(false,true),(true,true),(true,true)]);
            }
            await fourth.Next(DifferentKits);
            // Consume the initial three-person roster from the join sequence before testing a leave.
            await friend.State(s => s.GetProperty("team").GetArrayLength() == 4);
            host.Dispose();
            await friend.State(s => s.GetProperty("team").GetArrayLength() == 3 &&
                s.GetProperty("team").EnumerateArray().All(p=>p.GetProperty("name").GetString()!="Смена 17"));
            using var back = await new Peer().Join(port, host.Token);
            if (back.Refusal.Length!=0) throw new Exception("yard rejoin refused after the host left");
            await back.State(s => s.GetProperty("me").GetProperty("name").GetString() == "Смена 17");
            await back.Next(DifferentKits);
            await back.Send(new { type = "wave" });
            await third.Next(s => s.GetProperty("type").GetString()=="frame" &&
                s.GetProperty("players").EnumerateArray().Any(p => p.GetProperty("wave").GetDouble()>0));
            Console.WriteLine("PASS  Yard 17 four players, individual clothing, rejoin, name, wave, full and busy profiles");
        }
        finally
        {
            await Stop(server,path);
            foreach (var suffix in new[] { "", ".tmp", ".lock" }) File.Delete(path+suffix);
        }
    }

    public static async Task Test()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        await RoomChecks(port);
        await YardCapacity(port);
        await SupplyContest(port);
        await OfflineRestock(port);
        await FieldKitPeers(port);
        await AirDropPeers(port);
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_11") is string v11)
            await NamedUpgrade(Path.GetFullPath(v11),port);
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_10") is string v10)
            await InventoryUpgrade(Path.GetFullPath(v10),port,"1.0");
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_08") is string v80)
            await InventoryUpgrade(Path.GetFullPath(v80),port,"0.8");
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_081") is string v81)
            await InventoryUpgrade(Path.GetFullPath(v81),port,"0.8.1");
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_082") is string v82)
            await InventoryUpgrade(Path.GetFullPath(v82),port,"0.8.2");
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_09") is string v90)
            await InventoryUpgrade(Path.GetFullPath(v90),port,"0.9");
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_091") is string v91)
            await InventoryUpgrade(Path.GetFullPath(v91),port,"0.9.1");
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_07") is string campaign)
            await InventoryUpgrade(Path.GetFullPath(campaign),port);
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_06") is string previous)
            await CampaignUpgrade(Path.GetFullPath(previous),port);
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_04") is string old)await Upgrade(old,port,5);
        if(Environment.GetEnvironmentVariable("SDVIG_PREVIOUS_05") is string last)await Upgrade(last,port,6);

        var path = Path.Combine(Path.GetTempPath(), $"sdvig-online-{Guid.NewGuid():N}.json");
        var fixture = World.New();
        var sector = fixture.Maps[1];
        // Real commands only. A compact fixture makes the last objective visible from the entrance.
        sector.Targets = [Target.At(0, "relay", sector.StartX, sector.StartZ - 3, 50)];
        sector.Required = 1;
        new WorldFile(path).Write(fixture);

        using var process = Start(port, path);
        try
        {
            using var basePlayer = await new Peer().Join(port);
            using var pilot = await new Peer().Join(port);
            using var friend = await new Peer().Join(port);
            using var other = await new Peer().Join(port);
            using var extra = await new Peer().Join(port);
            if (extra.Refusal != "full") throw new Exception("room limit");

            await basePlayer.Send(new { type = "accept", id = 1 });
            await friend.Send(new { type = "accept", id = 1 });
            await friend.State(s => s.GetProperty("me").GetProperty("accepted").GetArrayLength() > 0);
            friend.Dispose();
            await basePlayer.State(s => s.GetProperty("team").GetArrayLength() == 3 && s.GetProperty("me").GetProperty("accepted").GetArrayLength() == 1);
            using var duplicate = await new Peer().Join(port, basePlayer.Token);
            if (duplicate.Refusal != "busy") throw new Exception("concurrent profile");

            await pilot.Send(new { type = "preview", rev = 1, pointer = Workshop.Starter()[1] });
            await basePlayer.Next(s => s.GetProperty("type").GetString() == "preview"
                && s.GetProperty("part").GetProperty("kind").GetString() == "spark");
            await other.Send(new { type = "deploy", id = 2 });
            await other.Next(s => s.GetProperty("type").GetString() == "scene" && s.GetProperty("id").GetInt32() == 2);
            await pilot.Send(new { type = "deploy", id = 1 });
            await pilot.Next(s => s.GetProperty("type").GetString() == "scene" && s.GetProperty("id").GetInt32() == 1);
            await basePlayer.Send(new { type = "edit", rev = 1, parts = Workshop.Starter()[..3] });
            var edit = await pilot.State(s => s.GetProperty("revision").GetInt32() == 2);
            if (edit.GetProperty("me").GetProperty("gear")[0].GetProperty("kind").GetString() != "ks-m")
                throw new Exception("swapped live loadout");
            await pilot.Send(new { type = "input", input = new { zone = 1, fire = true } });
            var win = await basePlayer.State(s => Stat(s, "wins") == 1);
            if (win.GetProperty("me").GetProperty("zone").GetInt32() != 0) throw new Exception("base moved");
            await pilot.State(s => Stat(s, "wins") == 1);
            await other.State(s => s.GetProperty("balance").GetInt64() > 0 && Stat(s, "wins") == 0);
            using var rejoin = await new Peer().Join(port, friend.Token);
            await rejoin.State(s => Stat(s, "wins") == 1 && Stat(s, "points") == 2);

            var line=fixture.Maps[3].Lines[0];
            var cells=Enumerable.Range(0,line.Cells.Length).Where(i=>line.Cells[i]!=0).Take(2).ToArray();
            bool Revisions(JsonElement packet, int first, int second)
            {
                var kind=packet.GetProperty("type").GetString();
                if(kind is not ("state" or "lines"))return false;
                var map=kind=="lines"?packet:packet.GetProperty("missions").EnumerateArray().Single(m=>m.GetProperty("id").GetInt32()==3);
                var panel=map.GetProperty("lines")[0].GetProperty("panel");
                if(panel.ValueKind==JsonValueKind.Null)return false;
                var revisions=panel.GetProperty("revisions");
                return revisions[cells[0]].GetInt32()==first && revisions[cells[1]].GetInt32()==second;
            }
            await basePlayer.Send(new { type = "accept",id=3 });
            await rejoin.Send(new { type = "accept",id=3 });
            await Task.WhenAll(basePlayer.State(s=>Revisions(s,0,0)),rejoin.State(s=>Revisions(s,0,0)));
            object Turn(int tile,int rev)=>new {type="turn",id=3,line=1,tile,rev};
            await Task.WhenAll(basePlayer.Send(Turn(cells[0],0)),rejoin.Send(Turn(cells[1],0)));
            await Task.WhenAll(basePlayer.Next(s=>Revisions(s,1,1)),rejoin.Next(s=>Revisions(s,1,1)));
            await Task.WhenAll(basePlayer.Send(Turn(cells[0],1)),rejoin.Send(Turn(cells[0],1)));
            await Task.WhenAll(basePlayer.Next(s=>Revisions(s,2,1)),rejoin.Next(s=>Revisions(s,2,1)));

            // Wait for the regular checkpoint while the expedition is still live.
            await Task.Delay(1300);
            await Stop(process,path);
            using var restart = Start(port, path);
            try
            {
                using var desk = await new Peer().Join(port, basePlayer.Token);
                await desk.State(s=>Revisions(s,2,1));
                Console.WriteLine("PASS  Concurrent WebSocket turns on distinct and identical cells, persisted through restart");
                using var restored = await new Peer().Join(port, pilot.Token);
                await restored.State(s => Stat(s, "wins") == 1 && s.GetProperty("me").GetProperty("zone").GetInt32() == 1);
                await restored.Send(new { type = "extract" });
                await restored.State(s => s.GetProperty("me").GetProperty("zone").GetInt32() == 0);
                Console.WriteLine("PASS  Four WebSockets, capacity, busy profile, accepted offline, simultaneous sectors, live edit, server restart");
            }
            finally
            {
                await Stop(restart,path);
            }
        }
        finally
        {
            await Stop(process,path);
            foreach (var file in new[] {path, path + ".tmp", path + ".lock"}) File.Delete(file);
        }
    }
}

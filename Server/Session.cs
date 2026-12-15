using System.Diagnostics;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;

namespace Sdvig;

public sealed class Session(World world, WorldFile file, string access) : BackgroundService
{
    sealed class Client(Player player, WebSocket socket,bool compact,bool invited)
    {
        public readonly Player Who = player;
        public readonly bool Invited=invited;
        public readonly TaskCompletionSource Disconnected=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Ending;
        public readonly Channel<byte[]> Outgoing = Channel.CreateBounded<byte[]>(90);
        public int Scene;
        readonly List<Messages.Marker> known=[];
        bool haveMarkers;
        public bool ReuseMap(Sector map,bool entered)
        {
            if(!compact || map.Caches==null || map.Id<=0)
            {
                haveMarkers=false;
                return false;
            }
            int n=0;
            bool same=haveMarkers && !entered;
            foreach(var box in map.Caches)
            {
                if(box.Items.Count==0)continue;
                var marker=Messages.Marker.From(box);
                if(known.Count==n){known.Add(marker);same=false;}
                else if(known[n]!=marker){known[n]=marker;same=false;}
                n++;
            }
            if(n!=known.Count){known.RemoveRange(n,known.Count-n);same=false;}
            haveMarkers=true;
            return same;
        }
        public (int zone,int bag,int box,int revision,int visible,int searching)? Stock;
        public void Send(byte[] packet)
        {
            if (!Ending && !Outgoing.Writer.TryWrite(packet)) socket.Abort();
        }
        public void Error(string message) => Send(Messages.Pack(new { type = "notice", message, tone = "bad" }));
    }

    record Login(string? Token, string? Access, bool Campaign=false, bool Search=false,bool Compact=false);
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly Lock gate = new();
    readonly List<Client> clients = [];
    bool dirty;
    bool writeError;
    public SharedRoom? Room {get;set;}
    public Action? StopWhenEmpty {get;set;}

    internal async Task EndVisits()
    {
        Task[] pending;
        lock(gate)
        {
            var guests=clients.Where(c=>c.Invited).ToArray();
            foreach(var c in guests)
            {
                c.Send(Messages.Pack(new {type="roomClosed"}));
                c.Ending=true;
                c.Outgoing.Writer.TryComplete();
            }
            pending=guests.Select(c=>c.Disconnected.Task).ToArray();
        }
        // A slow client must not prevent a local player from closing the listener.
        try { await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(1)); }
        catch(TimeoutException) { }
    }

    static async Task<T?> Receive<T>(WebSocket socket, CancellationToken stop)
    {
        var buffer = new byte[8192];
        int size = 0;
        while (size < buffer.Length)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(size), stop);
            if (result.MessageType != WebSocketMessageType.Text) return default;
            size += result.Count;
            if (result.EndOfMessage) return JsonSerializer.Deserialize<T>(buffer.AsSpan(0, size), Json);
        }
        return default;
    }

    public async Task Serve(WebSocket socket, CancellationToken stop, bool local, string? roomKey=null)
    {
        Client? client = null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        try
        {
            cts.CancelAfter(6000);
            var login = await Receive<Login>(socket, cts.Token);
            if (login == null) return;
            string? refusal = null;
            lock (gate)
            {
                string key = login.Token ?? "";
                string expected=roomKey??access;
                if (roomKey!=null && Room?.Open!=true) refusal="closed";
                else if (!local && (expected.Length == 0 || login.Access != expected)) refusal = "access";
                else if (roomKey!=null && !login.Campaign) refusal="version";
                else if (clients.Count >= 4) refusal = "full";
                else if (world.Players.TryGetValue(key, out var current) && world.Online.Contains(current.Id)) refusal = "busy";
                else
                {
                    if (!world.Players.ContainsKey(key)) key = RandomNumberGenerator.GetHexString(40);
                    client = new Client(world.Connect(key,login.Campaign),socket,login.Campaign && login.Compact,roomKey!=null);
                    // Older Unity builds do not send a panel-open command.
                    client.Who.AutoSearch=login.Campaign && !login.Search;
                    clients.Add(client);
                    client.Send(Messages.Hello(key, world.WorldId, world.Yard == null ? null : Yard17.Protocol, world.Home!=null,world.Rules!=null));
                }
            }
            if (client == null)
            {
                await socket.SendAsync(Messages.Pack(new { type = "refused", reason = refusal }), WebSocketMessageType.Text, true, cts.Token);
                await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, refusal, cts.Token);
                return;
            }

            cts.CancelAfter(Timeout.Infinite);
            var sendLoop = Flush(socket, client, cts.Token);
            var timer = Stopwatch.StartNew();
            int commands = 0;
            try
            {
                while ((!sendLoop.IsCompleted || client.Ending) && socket.State is WebSocketState.Open or WebSocketState.CloseSent)
                {
                    var cmd = await Receive<Command>(socket, cts.Token);
                    if (cmd == null) break;
                    if (timer.ElapsedMilliseconds > 1000) { timer.Restart(); commands = 0; }
                    if (++commands > 150) break;
                    if(cmd.Type=="room")
                    {
                        // Listener changes must never block the simulation lock. Guests
                        // cannot request the network list or receive the invite key.
                        if(!local || Room==null || !login.Campaign)
                            client.Error("Только локальный игрок может управлять входом.");
                        else client.Send(await Room.Handle(cmd,cts.Token));
                        continue;
                    }
                    lock (gate)
                    {
                        if(client.Ending)continue;
                        if(cmd.Type=="ping")
                        {
                            client.Send(Messages.Pack(new {type="pong",cmd.Id,online=clients.Count,world.ShiftTicks,
                                saving=!writeError,seed=world.Home==null?0:world.Maps[Yard17.HomeId].Seed,
                                team=cmd.Take?clients.Select(c=>new {c.Who.Id,c.Who.Name,c.Who.Zone}):null}));
                            continue;
                        }
                        if (cmd.Type == "preview")
                        {
                            // A collaborator sees an outline. Only a validated edit changes the bench.
                            if (client.Who.Zone == 0 && cmd.Rev == world.Revision && cmd.Pointer is { } part
                                && Math.Abs(part.X) <= 3.5 && Math.Abs(part.Y) <= 2 && Math.Abs(part.Z) <= 1.5
                                && Workshop.Catalog.Any(m => m.Key == part.Kind))
                            {
                                var packet = Messages.Pack(new { type = "preview", client.Who.Id, part });
                                foreach (var other in clients.Where(c => c != client && c.Who.Zone == 0)) other.Send(packet);
                            }
                            continue;
                        }
                        if (Commands.Apply(world, client.Who, cmd) is { } problem)
                        {
                            client.Error(problem);
                            if (cmd.Type != "input") client.Send(Messages.State(world, client.Who));
                        }
                        // A private stock packet is sufficient for a rearrangement. Persist it even
                        // if everyone is on the base and there are no world frames to broadcast.
                        else if(cmd.Type=="loot")dirty=true;
                    }
                }
            }
            finally
            {
                client.Outgoing.Writer.TryComplete();
                cts.CancelAfter(500);
                await sendLoop;
            }
        }
        catch (Exception ex) when (ex is WebSocketException or JsonException or OperationCanceledException or IOException) { }
        finally
        {
            if (client != null)
            {
                lock (gate)
                {
                    clients.Remove(client);
                    world.Disconnect(client.Who);
                    Save();
                }
                client.Disconnected.TrySetResult();
            }
        }
    }

    static async Task Flush(WebSocket socket, Client client, CancellationToken stop)
    {
        try
        {
            await foreach (var packet in client.Outgoing.Reader.ReadAllAsync(stop))
                await socket.SendAsync(packet, WebSocketMessageType.Text, true, stop);
            if(client.Ending && socket.State==WebSocketState.Open)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"closed",stop);
        }
        catch (WebSocketException) { socket.Abort(); }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Simulation.Step));
        int ticks = 0;
        int idleSeconds=32;
        var idle=Stopwatch.StartNew();
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                lock (gate)
                {
                    if(StopWhenEmpty!=null)
                    {
                        if(clients.Count>0){idleSeconds=Room?.Open==true?60:8;idle.Restart();}
                        else if(idle.Elapsed.TotalSeconds>=idleSeconds){StopWhenEmpty();break;}
                    }
                    if (clients.Count == 0 && !dirty) continue;
                    Simulation.Tick(world);
                    var frames = new Dictionary<(int zone,bool reuse),byte[]>();
                    byte[]? telemetry = null;
                    foreach (var c in clients)
                    {
                        var p = c.Who;
                        if (world.Changed) c.Send(Messages.State(world, p));
                        else foreach (int id in world.LineUpdates)
                            if (p.Accepted.Contains(id) && (p.Zone == id || world.Rules==null && p.Zone==0))
                                c.Send(Messages.LinesChanged(world.Maps[id], p));
                        bool entered=c.Scene!=p.Zone;
                        if (entered)
                        {
                            c.Scene = p.Zone;
                            if (p.Zone != 0) c.Send(Messages.Scene(world.Maps[p.Zone], p,world.Rules!=null));
                        }
                        if (p.Native && world.Locker!=null && p.Zone>=0)
                        {
                            var nearby=p.Zone>0?Salvage.Nearby(p,world.Maps[p.Zone]):null;
                            var stamp=(p.Zone,p.BagRevision,nearby?.Id??0,p.Zone==0?world.Locker.Revision:nearby?.Revision??0,nearby?.Visible??0,p.SearchBox);
                            if(c.Stock!=stamp)
                            {
                                c.Send(Salvage.Snapshot(world,p,nearby));
                                c.Stock=stamp;
                            }
                        }
                        else c.Stock=null;
                        if (p.Zone == 0)
                        {
                            if (world.Changed || world.Home!=null && ticks%60==0 || ticks % 12 == 0 && clients.Any(a => a.Who.Zone > 0))
                                c.Send(telemetry ??= Messages.Telemetry(world));
                            continue;
                        }
                        var map=world.Maps[p.Zone];
                        var stampKey=(p.Zone,c.ReuseMap(map,entered));
                        if (!frames.TryGetValue(stampKey, out var frame))
                            frames[stampKey] = frame = Messages.Frame(world,map,stampKey.Item2);
                        c.Send(frame);
                    }
                    foreach (var n in world.Notices)
                        foreach (var c in clients.Where(c => c.Who.Id == n.To))
                            c.Send(Messages.Pack(new { type = "notice", n.Message, n.Tone }));
                    world.Notices.Clear();
                    world.Beams.Clear();
                    dirty |= world.Changed || world.LineUpdates.Count > 0 || frames.Count > 0 ||
                        world.Home!=null && clients.Count>0 && ticks%450==0;
                    world.LineUpdates.Clear();
                    world.Changed = false;
                    if (++ticks % 30 == 0 && dirty) Save();
                }
            }
        }
        finally { lock (gate) Save(); }
    }

    void Save()
    {
        try
        {
            file.Write(world);
            dirty = writeError = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            dirty = true;
            if (!writeError)
            {
                Console.Error.WriteLine($"Ошибка сохранения. {ex.Message}");
                var folder = world.Yard!=null?"YardData":world.Home!=null?"CampaignData":"Data";
                foreach (var c in clients) c.Error($"Сервер не может записать мир. Проверьте доступ к папке {folder}.");
            }
            writeError = true;
        }
    }
}

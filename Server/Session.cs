using System.Diagnostics;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;

namespace Sdvig;

public sealed class Session(World world, WorldFile file, string access, Sector? settlement = null) : BackgroundService
{
    sealed class Client(Player player, WebSocket socket,bool compact,bool invited)
    {
        public readonly Player Who = player;
        public readonly bool Invited=invited;
        public readonly string Replacement=RandomNumberGenerator.GetHexString(32);
        public readonly TaskCompletionSource Disconnected=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public volatile bool Ending;
        public readonly Channel<byte[]> Outgoing = Channel.CreateBounded<byte[]>(90);
        readonly Lock trafficLock=new();
        long sentMessages,sentBytes,receivedMessages,receivedBytes;
        public void Sent(int bytes)
        {
            lock(trafficLock){sentMessages++;sentBytes+=bytes;}
        }
        public void Received(int bytes)
        {
            lock(trafficLock){receivedMessages++;receivedBytes+=bytes;}
        }
        public object Traffic()
        {
            lock(trafficLock)return new{sentMessages,sentBytes,receivedMessages,receivedBytes};
        }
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
        public (int zone,int bag,int box,int revision,int visible,int searching,int progress)? Stock;
        public void Send(byte[] packet)
        {
            if (!Ending && !Outgoing.Writer.TryWrite(packet)) socket.Abort();
        }
        public void Abort()=>socket.Abort();
        public void Error(string message) => Send(Messages.Pack(new { type = "notice", message, tone = "bad" }));
    }

    record Login(string? Token, string? Access, bool Campaign=false, bool Search=false,bool Compact=false,
        string? ReplaceSession=null,bool Sections=false);
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly Lock gate = new();
    readonly List<Client> clients = [];
    bool dirty;
    bool writeError;
    CampaignNetworkTelemetry? measurement;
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

    static async Task<T?> Receive<T>(WebSocket socket, CancellationToken stop,Client? client=null)
    {
        var buffer = new byte[8192];
        int size = 0;
        while (size < buffer.Length)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(size), stop);
            if (result.MessageType != WebSocketMessageType.Text) return default;
            size += result.Count;
            if (result.EndOfMessage)
            {
                client?.Received(size);
                return JsonSerializer.Deserialize<T>(buffer.AsSpan(0, size), Json);
            }
        }
        return default;
    }

    public async Task Serve(WebSocket socket, CancellationToken stop, bool local, string? roomKey=null)
    {
        Client? client = null;
        bool voluntary=false;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        try
        {
            cts.CancelAfter(6000);
            var login = await Receive<Login>(socket, cts.Token);
            if (login == null) return;
            string? refusal = null;
            string? replaceSession = null;
            lock (gate)
            {
                string key = login.Token ?? "";
                string expected=roomKey??access;
                var previous=world.Players.TryGetValue(key,out var current)
                    ? clients.Find(c=>c.Who==current) : null;
                if (storageFault) refusal="storage";
                else if (roomKey!=null && Room?.Open!=true) refusal="closed";
                else if (roomKey!=null && Room?.Accepts(roomKey)!=true || !local && (expected.Length == 0 || login.Access != expected)) refusal = "access";
                else if (roomKey!=null && !login.Campaign) refusal="version";
                else if (previous!=null && (!login.Campaign || previous.Ending ||
                    previous.Invited!=(roomKey!=null) || login.ReplaceSession!=previous.Replacement))
                {
                    refusal="busy";
                    if(login.Campaign && !previous.Ending && previous.Invited==(roomKey!=null))
                        replaceSession=previous.Replacement;
                }
                else if (previous==null && clients.Count >= 4) refusal = "full";
                else
                {
                    if (!world.Players.ContainsKey(key)) key = RandomNumberGenerator.GetHexString(40);
                    if(previous!=null)
                    {
                        // Transfer the existing actor atomically. The old socket's finally
                        // must never disconnect its successor or start the absence timer.
                        previous.Ending=true;
                        clients.Remove(previous);
                        UI05Coop.Reset(world,previous.Who);
                        previous.Who.Stop();
                        previous.Abort();
                    }
                    client = new Client(previous?.Who??world.Connect(key,login.Campaign),socket,login.Campaign && login.Compact,roomKey!=null);
                    if (settlement != null && previous==null) SettlementLive.Join(world, settlement, client.Who);
                    // Older Unity builds do not send a panel-open command.
                    Salvage.CloseSearch(client.Who);
                    client.Who.SectionSearch=login.Campaign && login.Sections;
                    client.Who.AutoSearch=login.Campaign && !login.Search && !login.Sections;
                    clients.Add(client);
                    client.Send(Messages.Hello(key, world.WorldId, world.Yard == null && settlement == null ? null : Yard17.Protocol, world.Home!=null,world.Rules!=null));
                    // Replacement skips World.Connect, so no change broadcast is guaranteed.
                    if(previous!=null)client.Send(Messages.State(world,client.Who));
                }
            }
            if (client == null)
            {
                await socket.SendAsync(Messages.Pack(new { type = "refused", reason = refusal, replaceSession }), WebSocketMessageType.Text, true, cts.Token);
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
                    var cmd = await Receive<Command>(socket, cts.Token,client);
                    if (cmd == null) break;
                    if(cmd.Type=="leaveCampaign" && login.Campaign)
                    {
                        voluntary=true;
                        client.Ending=true;
                        break;
                    }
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
                        if(storageFault)return;
                        if(client.Ending)continue;
                        if(cmd.Type is "voice06" or "chat06" or "quick06" or "tune06")
                        {
                            var error=UI06Comms.Route(world,client.Who,cmd,(recipient,packet)=>
                                clients.FirstOrDefault(c=>c.Who==recipient && !c.Ending)?.Send(packet));
                            if(error!=null && cmd.Type!="voice06")client.Error(error);
                            continue;
                        }
                        if(cmd.Type=="ping")
                        {
                            if(measurement?.Reply(cmd.Text??"",cmd.Id,client.Who.Id,clients.Count,world) is {} sample)
                            {
                                client.Send(sample);
                                continue;
                            }
                            client.Send(Messages.Pack(new {type="pong",cmd.Id,online=clients.Count,world.ShiftTicks,
                                calendarMinutes=world.ClockMinutes,dayMinutes=world.Rules is {Mode:>=0} rules?rules.DayMinutes:0,
                                traffic=cmd.Text=="network"?client.Traffic():null,
                                saving=!writeError,seed=world.Home==null?0:world.Maps[Yard17.HomeId].Seed,
                                team=cmd.Take?clients.Where(c=>c==client || UI06Atlas.Group(client.Who,c.Who)).Select(c=>new {c.Who.Id,c.Who.Name,c.Who.Zone}):null}));
                            continue;
                        }
                        if(client.Who.NeedsCharacter && cmd.Type is "input" or "preview")continue;
                        if(client.Who.Watching!=0 && cmd.Type is "input" or "preview")continue;
                        if (settlement?.SettlementVehicle is { } truck)
                        {
                            if (cmd.Type == "settlementVehicle" && cmd.Id == settlement.Id)
                            {
                                truck.Use(world, client.Who);
                                continue;
                            }
                            bool driving = truck.Driver == client.Who.Id;
                            if (cmd.Type == "input" && cmd.Input is { } axes)
                            {
                                if (axes.Drive != driving) continue;
                                if (driving && axes.Fire) cmd = cmd with { Input = axes with { Fire = false } };
                            }
                            else if (driving) continue;
                        }
                        if (settlement != null && cmd.Type is not ("input" or "reload") &&
                            cmd is not { Type: "interact", Text: "take", Tile: SettlementLive.ItemId }) continue;
                        if (cmd.Type == "preview")
                        {
                            // A collaborator sees an outline. Only a validated edit changes the bench.
                            if (UI06Atlas.Member(client.Who) && client.Who.Zone == 0 && cmd.Rev == world.Revision && cmd.Pointer is { } part
                                && Math.Abs(part.X) <= 3.5 && Math.Abs(part.Y) <= 2 && Math.Abs(part.Z) <= 1.5
                                && Workshop.Catalog.Any(m => m.Key == part.Kind))
                            {
                                var packet = Messages.Pack(new { type = "preview", client.Who.Id, part });
                                foreach (var other in clients.Where(c => c != client && UI06Atlas.Member(c.Who) && c.Who.Zone == 0)) other.Send(packet);
                            }
                            continue;
                        }
                        if (Apply(client,cmd) is { } problem)
                        {
                            client.Error(problem);
                            if (cmd.Type != "input" && client.Who.Watching==0) client.Send(Messages.State(world, client.Who));
                        }
                        // A private stock packet is sufficient for a rearrangement. Persist it even
                        // if everyone is on the base and there are no world frames to broadcast.
                        else if (settlement != null && cmd.Type == "interact")
                        {
                            dirty = true;
                            Console.WriteLine($"Settlement take player={client.Who.Id} item={cmd.Tile} x={client.Who.X:F2} z={client.Who.Z:F2} remaining={settlement.Drops.Count}");
                        }
                        else if(cmd.Type=="loot" && world.Rules==null)dirty=true;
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
                    if(clients.Remove(client))
                    {
                        settlement?.SettlementVehicle?.Disconnect(client.Who);
                        world.Disconnect(client.Who,voluntary || socket.CloseStatus==WebSocketCloseStatus.NormalClosure);
                        Save();
                    }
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
            {
                await socket.SendAsync(packet, WebSocketMessageType.Text, true, stop);
                client.Sent(packet.Length);
            }
            if(client.Ending && socket.State==WebSocketState.Open)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"closed",stop);
        }
        catch (WebSocketException) { socket.Abort(); }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var probeLog=CampaignNetworkTelemetry.Open(world);
        string? tickPath = probeLog?.TickPath ?? (settlement == null ? null : Environment.GetEnvironmentVariable("SDVIG_SETTLEMENT_TICK_LOG"));
        using var tickLog = string.IsNullOrEmpty(tickPath) ? null :
            new StreamWriter(new FileStream(tickPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read));
        tickLog?.WriteLine("tick,qpc,simulationEndQpc,simulationStep,frequency,online"+
            (probeLog==null?"":","+CampaignNetworkTelemetry.RaidColumns));
        int ticks = 0;
        int idleSeconds=32;
        var idle=Stopwatch.StartNew();
        int weaponSequence = 0;
        var weaponPackets = new List<byte[]>();
        void SendSettlementWeapon(Player player, string kind)
        {
            if (player.Zone != settlement!.Id) return;
            int seq = ++weaponSequence, tick = (int)Math.Round(settlement.Time / Simulation.Step);
            int magazine = player.Ammo, reserve = FieldSupply.Available(player);
            weaponPackets.Add(Messages.Pack(new { type = "settlementWeapon", zone = settlement.Id, actor = player.Id,
                seq, tick, kind, weapon = player.Display[0].Kind, magazine, reserve, duration = player.Reload }));
            Console.WriteLine($"Settlement weapon seq={seq} tick={tick} actor={player.Id} kind={kind} magazine={magazine} reserve={reserve}");
        }
        if (settlement != null) world.SettlementWeaponEvent += SendSettlementWeapon;
        lock (gate) measurement=probeLog;
        try
        {
            // Schedule from a monotonic origin. Rounding each period to 33 ms
            // would run the world at 30.30 Hz instead of 30 Hz.
            long origin=Stopwatch.GetTimestamp(),slot=0;
            int catchUp=0;
            while (!stoppingToken.IsCancellationRequested)
            {
                long due=origin+(long)Math.Round(++slot*Simulation.Step*Stopwatch.Frequency);
                long remaining=due-Stopwatch.GetTimestamp();
                if(remaining>0)catchUp=0;
                while(remaining>0)
                {
                    await Task.Delay((int)Math.Ceiling(remaining*1000.0/Stopwatch.Frequency),stoppingToken);
                    remaining=due-Stopwatch.GetTimestamp();
                }
                lock (gate)
                {
                    // Include time waiting for the world lock. After a stall, run
                    // one normal step and rebase instead of replaying the pause.
                    long now=Stopwatch.GetTimestamp();
                    if(now-due>=5*Simulation.Step*Stopwatch.Frequency || ++catchUp>=5)
                    {
                        origin=now;
                        slot=0;
                        catchUp=0;
                    }
                    if(storageFault)break;
                    if(StopWhenEmpty!=null)
                    {
                        if(clients.Count>0){idleSeconds=Room?.Open==true?60:8;idle.Restart();}
                        else if(idle.Elapsed.TotalSeconds>=idleSeconds){StopWhenEmpty();break;}
                    }
                    if (clients.Count == 0 && !dirty) continue;
                    long tickStart = now;
                    // Commands and disconnects already save their own changes. Delayed
                    // exits and cargo transfers must commit before any state or stock reply.
                    world.CommitAfterTick=false;
                    Simulation.Tick(world);
                    bool committed=world.Rules!=null && world.CommitAfterTick;
                    if(committed)
                    {
                        try { file.Write(world);dirty=writeError=false; }
                        catch { AbortUncommitted();throw; }
                    }
                    if (tickLog != null)
                    {
                        tickLog.WriteLine(FormattableString.Invariant(
                            $"{ticks + 1},{tickStart},{Stopwatch.GetTimestamp()},{Simulation.Step:R},{Stopwatch.Frequency},{clients.Count}")+
                            (probeLog==null?"":","+CampaignNetworkTelemetry.Raid(world)));
                        if ((ticks + 1) % 30 == 0) tickLog.Flush();
                    }
                    var truckState = settlement?.SettlementVehicle is { } truck ? Messages.Pack(truck.Snapshot()) : null;
                    var frames = new Dictionary<(int zone,bool reuse),byte[]>();
                    byte[]? telemetry = null;
                    foreach (var c in clients)
                    {
                        var p = c.Who;
                        if(world.Rules!=null && p.Native)
                        {
                            UI05Coop.Refresh(world,p);
                            if(ticks%15==0)c.Send(UI06Comms.Status(world,p));
                            if(world.Changed || ticks%15==0)c.Send(Messages.Pack(new {type="atlas",atlas=UI06Atlas.View(world,p)}));
                            if(world.Changed || ticks%15==0)c.Send(Messages.Pack(new {type="coop",coop=UI05Coop.View(world,p)}));
                            if(UI05Coop.Target(world,p) is {} watched)
                            {
                                if(c.Scene!=watched.Zone)
                                {
                                    c.Scene=watched.Zone;
                                    var area=world.Maps[watched.Zone];
                                    c.Send(Messages.Pack(new {type="scene",area.Id,area.Seed,area.Theme,area.Goal,area.Width,area.Depth,
                                        area.StartX,area.StartZ,area.Blocks,area.Bays,area.Passages,area.District,area.Region,area.Settlement,area.Exits,crossings=Routes.Crossings(area),
                                        watched.Yaw,watched.Pitch}));
                                }
                                c.Send(UI05Coop.Spectate(world,watched));
                                c.Stock=null;
                                continue;
                            }
                        }
                        // The campaign board quotes the owner's stash. Private changes also need
                        // a fresh state packet even when the common world revision did not change.
                        bool privateBaseStockChanged=world.Rules!=null && p.Native && p.Zone==0 &&
                            c.Stock is {} previousStock && previousStock.zone==0 && previousStock.bag!=p.BagRevision;
                        bool refreshBaseClock=world.Rules!=null && p.Zone==0 && ticks%ShiftCycle.Frequency==0;
                        if (world.Changed || privateBaseStockChanged || refreshBaseClock) c.Send(Messages.State(world, p));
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
                            var nearby=p.Zone>0?Salvage.SearchTarget(p,world.Maps[p.Zone]):null;
                            bool observing=!p.SectionSearch || nearby==p.Inspecting;
                            var stamp=(p.Zone,p.BagRevision,nearby?.Id??0,p.Zone==0?world.Locker.Revision:observing?nearby?.Revision??0:0,observing?nearby?.Visible??0:0,p.SearchBox,p.SearchVersion);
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
                                c.Send(UI06Atlas.Member(p)?telemetry ??= Messages.Telemetry(world):Messages.Pack(new {type="crew",active=Array.Empty<object>()}));
                            continue;
                        }
                        var map=world.Maps[p.Zone];
                        var stampKey=(p.Zone,c.ReuseMap(map,entered));
                        if (!frames.TryGetValue(stampKey, out var frame))
                            frames[stampKey] = frame = Messages.Frame(world,map,stampKey.Item2);
                        if (truckState != null && p.Zone == settlement!.Id) c.Send(truckState);
                        c.Send(frame);
                        if (settlement != null && p.Zone == settlement.Id)
                            foreach (var packet in weaponPackets) c.Send(packet);
                    }
                    weaponPackets.Clear();
                    foreach (var n in world.Notices)
                        foreach (var c in clients.Where(c => c.Who.Id == n.To))
                            c.Send(Messages.Pack(new { type = "notice", n.Message, n.Tone }));
                    world.Notices.Clear();
                    world.Beams.Clear();
                    dirty |= world.Changed || world.LineUpdates.Count > 0 || frames.Count > 0 ||
                        world.Home!=null && clients.Count>0 && ticks%450==0;
                    world.LineUpdates.Clear();
                    world.Changed = false;
                    if (file.BackgroundDue(world, ++ticks, dirty) && !committed) Save();
                }
            }
        }
        finally
        {
            lock (gate)
            {
                measurement=null;
                if (settlement != null) world.SettlementWeaponEvent -= SendSettlementWeapon;
                Save();
            }
        }
    }

    // Called under gate. No simulation tick or peer may observe the mutation before publication.
    bool storageFault;
    string? Apply(Client client,Command cmd)
    {
        var p=client.Who;
        if(world.Rules==null || cmd.Type is "input" or "jump" or "prone" or "crouch" or "reload" or "search")
            return Commands.Apply(world,p,cmd);
        if(cmd is {Type:"loot",Text:"obtain" or "supply"} && !EarlyBase.Near(world,p,HubStop.Vendor))
            return "Подойдите к снабженцу.";
        if(cmd is {Type:"loot",Text:"make"} && !EarlyBase.Near(world,p,HubStop.Workshop))
            return "Подойдите к верстаку.";
        if(cmd.OperationId is {Length:0 or >96})return "Некорректный номер операции.";

        // Older inventory clients already send a persistent bag revision with every request.
        string? key=null;
        string digest="";
        // UI-07 previews and refreshed estimates must never consume the idempotency key.
        // Confirmations have a persistent, per-life receipt in EarlyBase.Completed.
        if(cmd is not {Type:"loot",Text:"early"} && (cmd.Type=="loot" || cmd.OperationId!=null))
        {
            digest=Convert.ToHexString(SHA256.HashData(Messages.Pack(cmd)));
            string actor=p.Generation==1?$"{p.Id}":$"{p.Id}:life:{p.Generation}";
            key=cmd.OperationId==null ? $"{actor}:bag:{digest}" : $"{actor}:op:{cmd.OperationId}";
            if(world.Operations.TryGetValue(key,out var prior))
            {
                if(prior.Request!=digest)return "Номер операции уже использован для другой команды.";
                client.Send(Messages.Pack(new {type="operation",cmd.OperationId,result=prior}));
                return null;
            }
        }

        long wallet=p.Wallet;
        // A consignment keeps its ID. A purchase may instead top up an existing
        // stack, consuming a sequence number without creating a new instance.
        var quantities=cmd is {Type:"loot",Text:"obtain"} && world.Locker!=null
            ? p.Stash.Concat(world.Locker.Items).ToDictionary(i=>i.Id,i=>i.Qty)
            : null;
        if(Commands.Apply(world,p,cmd) is {} problem)return problem;
        OperationReceipt? receipt=null;
        try
        {
            if(key!=null)
            {
                var action=cmd.Type=="loot" ? cmd.Text : cmd.Type;
                int item=cmd.Stock?.Item??0;
                if(quantities!=null)
                    item=p.Stash.Concat(world.Locker!.Items).First(i=>i.Qty>quantities.GetValueOrDefault(i.Id)).Id;
                receipt=new(digest,p.Id,action,p.Wallet,p.Wallet-wallet,p.BagRevision,item);
                // Private journal. World.Report would broadcast personal inventory changes.
                world.Operations.Add(key,receipt);
            }
            file.Write(world);
            dirty=writeError=false;
        }
        catch
        {
            AbortUncommitted();
            throw;
        }
        if(receipt!=null)client.Send(Messages.Pack(new {type="operation",cmd.OperationId,result=receipt}));
        return null;
    }

    void AbortUncommitted()
    {
        // In-memory state may now differ from disk. Never save it on disconnect or shutdown.
        storageFault=true;
        foreach(var peer in clients)peer.Abort();
        Console.Error.WriteLine("Не удалось подтвердить операцию. Требуется перезапуск из сохранения.");
    }

    void Save()
    {
        if(storageFault)return;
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

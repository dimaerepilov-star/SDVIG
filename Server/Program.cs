using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Security.Cryptography;
using Sdvig;

string? Option(string name)
{
    int index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static bool IsPrivate(IPAddress address)
{
    if (address.AddressFamily != AddressFamily.InterNetwork) return false;
    var ip = address.GetAddressBytes();
    return ip[0] == 10 || ip[0] == 192 && ip[1] == 168 || ip[0] == 172 && ip[1] is >= 16 and <= 31;
}

bool yard = args.Contains("--yard");
bool campaign=args.Contains("--campaign");
string? sourceWorld=Option("--import-world");
if(args.Contains("--import-world") && (!campaign || string.IsNullOrWhiteSpace(sourceWorld)))
{
    Console.Error.WriteLine("Для импорта укажите --campaign и --import-world с путём к сохранению 0.6 или 0.7.");
    return 1;
}
if (yard && campaign) { Console.Error.WriteLine("Выберите один режим сервера."); return 1; }
int homeSeed=Yard17.East;
if (args.Contains("--home-layout") && (!campaign || !int.TryParse(Option("--home-layout"),out homeSeed) ||
    homeSeed is not (Yard17.East or Yard17.West)))
{
    Console.Error.WriteLine("Планировка проходной должна быть 17002 или 17005.");
    return 1;
}
int yardSeed=Yard17.East;
if (args.Contains("--yard-layout") && (!yard || !int.TryParse(Option("--yard-layout"),out yardSeed) ||
    yardSeed is not (Yard17.East or Yard17.West)))
{
    Console.Error.WriteLine("Для двора выберите планировку 17002 или 17005.");
    return 1;
}
bool west=(campaign?homeSeed:yardSeed)==Yard17.West;
if (!int.TryParse(Option("--port") ?? (campaign ? west ? "8828" : "8827" : west ? "8818" : yard ? "8817" : "8787"), out int port) || port is < 1 or > 65535)
{
    Console.Error.WriteLine("Нужен номер порта от 1 до 65535.");
    return 1;
}
bool lan = args.Contains("--lan");
var access = lan ? RandomNumberGenerator.GetHexString(16) : "";
string local = $"http://127.0.0.1:{port}/";
var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "127.0.0.1", "localhost" };
IPAddress[] addresses = lan ? Dns.GetHostAddresses(Dns.GetHostName()).Where(IsPrivate).Distinct().ToArray() : [];
foreach (var ip in addresses) hosts.Add(ip.ToString());

var savePath = Option("--world") ?? Path.Combine(AppContext.BaseDirectory, yard ? "YardData" : campaign ? "CampaignData" : "Data",
    west ? "world-17005.json" : "world.json");
var storage=new WorldFile(savePath,yard,yardSeed);
using var lease = LockWorld(storage);
if (lease == null) return 1;
World world;
try
{
    if(args.Contains("--create-slot") || args.Contains("--resume-slot"))
    {
        if(!campaign || sourceWorld!=null || args.Contains("--create-slot") && Option("--create-slot")==null ||
            args.Contains("--resume-slot") && Option("--resume-slot")==null)
            throw new InvalidDataException("Неверные параметры сохранения.");
    }
    world=sourceWorld==null?storage.Read():storage.ImportCampaign(sourceWorld,homeSeed);
    ExpeditionRules.CheckSlot(world,savePath,Option("--create-slot"),Option("--resume-slot"),Option("--difficulty"),args.Contains("--keep-gear"));
    if (campaign && sourceWorld==null) Yard17.Attach(world,homeSeed,args.Contains("--home-layout"));
    if (campaign && world.Rules!=null) DistrictJobs.Migrate(world);
    if (!campaign && world.Home!=null) throw new InvalidDataException("Откройте мир через сервер кампании.");
    storage.Write(world,sourceWorld==null && !args.Contains("--create-slot"));
    if(sourceWorld!=null)
    {
        Console.WriteLine("Мир перенесён в новый слот. Исходный файл сохранён.");
        return 0;
    }
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine($"Не удалось открыть сохранение. {ex.Message}");
    return 1;
}
var session = new Session(world, storage, access);
await using var room = campaign && !lan
    ? new SharedRoom(session,port,world.Maps[Yard17.HomeId].Seed,world.WorldId,args.Contains("--room-loopback"),args.Contains("--room-self-check"))
    : null;
session.Room=room;
var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
{
    ContentRootPath = AppContext.BaseDirectory, Args = []
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Listen(IPAddress.Loopback, port);
    foreach (var ip in addresses) server.Listen(ip, port);
    server.Limits.MaxConcurrentUpgradedConnections = 12;
});
builder.Services.AddHostedService(_ => session);
var app = builder.Build();
if(campaign && !lan && args.Contains("--stop-when-empty"))session.StopWhenEmpty=app.Lifetime.StopApplication;
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(10), KeepAliveTimeout = TimeSpan.FromSeconds(15) });
var assembly = Assembly.GetExecutingAssembly();
var assets = assembly.GetManifestResourceNames().Where(n => n.EndsWith(".js") || n.EndsWith(".css") || n.EndsWith(".html") || n.EndsWith(".svg"))
    .ToDictionary(n => "/" + n, n =>
    {
        using var stream = assembly.GetManifestResourceStream(n)!;
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    });

// Scope browser profiles before opening the socket, even if a test server reuses the 0.6 port.
if (yard)
{
    var html = Encoding.UTF8.GetString(assets["/index.html"]);
    assets["/index.html"] = Encoding.UTF8.GetBytes(html.Replace("<html ", "<html data-yard "));
}

app.Run(async ctx =>
{
    var req = ctx.Request;
    var res = ctx.Response;
    if (!hosts.Contains(req.Host.Host) || req.Method != "GET") { res.StatusCode = 403; return; }
    var path = req.Path.Value == "/" ? "/index.html" : req.Path.Value!;
    if (campaign && path=="/yard-info")
    {
        res.Headers.CacheControl="no-store";
        await res.WriteAsJsonAsync(new { yard=Yard17.Campaign,world.WorldId,seed=world.Maps[Yard17.HomeId].Seed,managed=room!=null });
        return;
    }
    if (yard && path == "/yard-info")
    {
        res.Headers.CacheControl = "no-store";
        await res.WriteAsJsonAsync(new { yard = Yard17.Protocol, world.WorldId, seed=yardSeed });
        return;
    }
    if (path == "/play" && ctx.WebSockets.IsWebSocketRequest)
    {
        if (req.Headers.Origin.ToString() != $"http://{req.Host}") { res.StatusCode = 403; return; }
        using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
        await session.Serve(socket, ctx.RequestAborted, IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress!));
        return;
    }
    if (!assets.TryGetValue(path, out var bytes)) { res.StatusCode = 404; return; }
    res.ContentType = Path.GetExtension(path) switch
    {
        ".js" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".svg" => "image/svg+xml",
        _ => "text/html; charset=utf-8"
    };
    res.Headers.CacheControl = "no-store";
    res.Headers.ContentSecurityPolicy = "default-src 'self'; connect-src 'self' ws://" + req.Host + "; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'";
    res.Headers.XContentTypeOptions = "nosniff";
    await res.Body.WriteAsync(bytes);
});
app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine(campaign ? $"СДВИГ  /  Кампания  /  КПП {world.Maps[Yard17.HomeId].Seed}  /  {local}" : yard ? $"СДВИГ  /  Двор 17  /  Сервер запущен  {local}" : $"СДВИГ  /  Сервер запущен  {local}");
    if (lan && addresses.Length == 0) Console.WriteLine("Не найден частный IPv4-адрес. Доступна игра на этом компьютере.");
    foreach (var host in addresses) Console.WriteLine($"Приглашение для локальной сети  http://{host}:{port}/#{access}");
    Console.WriteLine("Оставьте это окно открытым на время игры. Ctrl+C сохранит мир и остановит сервер.");
    if ((yard || campaign) && args.Contains("--start-yard-client"))
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "SdvigYard.exe"));
        try
        {
            using var client = Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)!,
                ArgumentList = { "-yardServer", $"127.0.0.1:{port}" }
            });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Console.Error.WriteLine("Сервер работает. Откройте SdvigYard.exe и нажмите F2 для подключения.");
        }
    }
    if (args.Contains("--open"))
    {
        try { Process.Start(new ProcessStartInfo(local) { UseShellExecute = true }); }
        catch (Exception) { Console.WriteLine("Откройте ссылку в браузере."); }
    }
});
try { await app.RunAsync(); }
catch (IOException)
{
    Console.Error.WriteLine($"Не удалось запустить сервер на порту {port}. Проверьте адрес и порт.");
    return 1;
}
return 0;

static FileStream? LockWorld(WorldFile storage)
{
    try { return storage.Acquire(); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine("Мир уже открыт другим сервером или папка недоступна для записи.");
        return null;
    }
}

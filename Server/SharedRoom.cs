using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Sdvig.Yard;

namespace Sdvig;

// The campaign always starts on loopback. Opening this second listener is
// an explicit action by a local player. Both listeners serve the same Session.
public sealed class SharedRoom(Session session, int port, int seed, Guid worldId, bool isolated, bool selfCheck,
    string? allowedAddress=null) : IAsyncDisposable
{
    readonly SemaphoreSlim change = new(1,1);
    WebApplication? guest;
    CancellationTokenSource? lifetime;
    string address = "", invitation = "";
    string? activeKey;
    int publicPort;
    bool disposed;

    internal bool Accepts(string key)=>key.Length>0 && key==Volatile.Read(ref activeKey);

    void Issue()
    {
        var key=RandomNumberGenerator.GetHexString(32);
        invitation=ShiftAddress.Invite(address,publicPort,key);
        Volatile.Write(ref activeKey,key);
    }

    public bool Open => Volatile.Read(ref guest) != null;

    internal static bool HasInterface(string address)=>ShiftAddress.Interfaces().Any(r=>r.ip==address);

    ShiftAddress.Route[] Available()
    {
        if(isolated)return [new("На этом ПК",ShiftAddress.Local)];
        var routes=ShiftAddress.Interfaces();
        // Recheck on every open. A removed interface must not fall back to another one.
        return allowedAddress==null ? routes : routes.Where(r=>r.ip==allowedAddress).ToArray();
    }

    public async Task<byte[]> Handle(Command cmd, CancellationToken stop)
    {
        await change.WaitAsync(stop);
        try
        {
            var routes = Available();
            string error = "";
            if(disposed) error="Смена завершается.";
            else if(cmd.Text=="open")
            {
                if(Open && invitation.Length==0)Issue();
                else if(Open) error="Смена уже открыта. Скопируй действующее приглашение.";
                else if(cmd.Id<0 || cmd.Id>=routes.Length || routes[cmd.Id].ip!=cmd.Network)
                    error="Сеть изменилась. Выбери её ещё раз.";
                else
                {
                    try { await Start(routes[cmd.Id].ip,stop); }
                    catch(Exception ex) when(ex is IOException or SocketException or UnauthorizedAccessException or InvalidOperationException)
                    {
                        error="Не удалось открыть вход. Проверь подключение к сети и свободен ли порт "+port+".";
                    }
                }
            }
            else if(cmd.Text=="revoke" && Open)
            {
                Volatile.Write(ref activeKey,null);
                invitation="";
            }
            else if(cmd.Text=="close" && Open) await Close();
            return Messages.Pack(new {type="room",routes=routes.Select(r=>new {r.name,r.ip}),seed,address,invitation,error});
        }
        finally { change.Release(); }
    }

    async Task Start(string ip,CancellationToken stop)
    {
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args=[],ContentRootPath=AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server=>
        {
            server.AddServerHeader=false;
            server.Listen(IPAddress.Parse(ip),isolated?0:port);
            server.Limits.MaxConcurrentConnections=24;
            server.Limits.MaxConcurrentUpgradedConnections=10;
        });
        var app=builder.Build();
        var life=new CancellationTokenSource();
        var roomStop=life.Token;
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval=TimeSpan.FromSeconds(6),KeepAliveTimeout=TimeSpan.FromSeconds(9) });
        app.Run(async ctx=>
        {
            var req=ctx.Request;
            var res=ctx.Response;
            if(selfCheck && !Equals(ctx.Connection.RemoteIpAddress,ctx.Connection.LocalIpAddress))
            { res.StatusCode=403;return; }
            if(req.Method!="GET" || req.Host.Host!=ip || req.Host.Port!=ctx.Connection.LocalPort || roomStop.IsCancellationRequested)
            { res.StatusCode=403;return; }
            if(req.Path=="/yard-info")
            {
                res.Headers.CacheControl="no-store";
                await res.WriteAsJsonAsync(new {yard=Yard17.Campaign,worldId,seed,guest=true});
                return;
            }
            if(req.Path!="/play" || !ctx.WebSockets.IsWebSocketRequest)
            { res.StatusCode=404;return; }
            if(req.Headers.Origin.ToString()!="http://"+req.Host)
            { res.StatusCode=403;return; }
            using var socket=await ctx.WebSockets.AcceptWebSocketAsync();
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(roomStop,ctx.RequestAborted);
            await session.Serve(socket,linked.Token,false,Volatile.Read(ref activeKey)??"");
        });
        try
        {
            await app.StartAsync(stop);
            publicPort=new Uri(app.Urls.Single()).Port;
            address=ip;
            Issue();
            lifetime=life;
            Volatile.Write(ref guest,app);
        }
        catch
        {
            life.Cancel();
            await app.DisposeAsync();
            life.Dispose();
            throw;
        }
    }

    async Task Close()
    {
        var app=Interlocked.Exchange(ref guest,null);
        if(app==null)return;
        Volatile.Write(ref activeKey,null);
        address=invitation="";
        await session.EndVisits();
        lifetime!.Cancel();
        try { await app.StopAsync(TimeSpan.FromSeconds(3)); }
        finally
        {
            await app.DisposeAsync();
            lifetime.Dispose();
            lifetime=null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await change.WaitAsync();
        try { disposed=true;await Close(); }
        finally { change.Release(); }
    }
}

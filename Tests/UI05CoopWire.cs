using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;
using Sdvig;

// Exercise the real session persistence boundary without running simulation ticks.
// The probe closes the receiving socket after SQLite publication, before the reply.
internal static class UI05CoopWire
{
    sealed record Link(WebSocket Socket,Task Serving,CancellationToken Stop) : IAsyncDisposable
    {
        public async Task Send(object msg)=>await Socket.SendAsync(Messages.Pack(msg).AsMemory(),WebSocketMessageType.Text,true,Stop);
        public async Task<string> Read(string type)
        {
            var bytes=new byte[262144];
            int n=0;
            while(true)
            {
                var chunk=await Socket.ReceiveAsync(bytes.AsMemory(n),Stop);
                if(chunk.MessageType!=WebSocketMessageType.Text)throw new IOException("Session closed");
                n+=chunk.Count;
                if(chunk.EndOfMessage)break;
            }
            using var doc=JsonDocument.Parse(bytes.AsMemory(0,n));
            var text=System.Text.Encoding.UTF8.GetString(bytes,0,n);
            if(doc.RootElement.GetProperty("type").GetString()!=type)throw new IOException(text);
            return text;
        }
        public async ValueTask DisposeAsync()
        {
            Socket.Abort();
            await Serving.WaitAsync(Stop);
            Socket.Dispose();
        }
    }

    static async Task<Link> Join(Session session,string token,CancellationToken stop)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var tcp=new TcpClient();
        await tcp.ConnectAsync((IPEndPoint)listener.LocalEndpoint,stop);
        var server=await listener.AcceptTcpClientAsync(stop);
        var peer=new Link(WebSocket.CreateFromStream(tcp.GetStream(),false,null,Timeout.InfiniteTimeSpan),
            session.Serve(WebSocket.CreateFromStream(server.GetStream(),true,null,Timeout.InfiniteTimeSpan),stop,true),stop);
        await peer.Send(new {token,campaign=true});
        await peer.Read("hello");
        return peer;
    }

    public static async Task Run()
    {
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var stop=deadline.Token;
        using var save=new CampaignChecks.TestWorld();
        var file=save.File;
        var seed=World.New();Yard17.Attach(seed,Yard17.East);seed.Rules=new();DistrictJobs.Migrate(seed);
        var a=seed.Connect("a");var b=seed.Connect("b");
        var first=seed.Locker!.Create("bandage") with {Origin=1};
        var second=seed.Locker.Create("splint");
        a.Stash.Add(first);b.Stash.Add(second);
        var treasury=seed.Balance;
        file.Write(seed,false);
        var world=file.Read();
        var session=new Session(world,file,"");
        Command Cmd(string name,int peer,int rev,string op,int amount=0,string? items=null)=>
            new("coop",peer,rev,name,Network:items,Line:amount,OperationId:op);
        async Task Ack(Link link,Command command)
        {
            await link.Send(command);
            await link.Read("operation");
        }
        void Validate(bool committed)
        {
            var saved=file.Read();
            var x=saved.Players["a"];var y=saved.Players["b"];
            if(x.Wallet!=a.Wallet-(committed?100:0) || y.Wallet!=b.Wallet+(committed?100:0) ||
                x.Stash.Single().Id!=(committed?second:first).Id || y.Stash.Single().Id!=(committed?first:second).Id ||
                (committed?y:x).Stash.Single().Origin!=1 || saved.Balance!=treasury || x.LastExchange!=y.LastExchange ||
                (x.LastExchange.Length>0)!=committed || saved.Operations.Values.Count(r=>r.Delta!=0)!=(committed?1:0))
                throw new InvalidOperationException("Broken bilateral settlement");
            Console.WriteLine($"PASS UI05 wire committed={committed} wallets={x.Wallet}/{y.Wallet} IDs={x.Stash.Single().Id}/{y.Stash.Single().Id} receipt={x.LastExchange}");
        }
        var final=Cmd("accept",a.Id,5,"accept-B");
        string response;
        await using(var left=await Join(session,"a",stop))
        {
            await using(var early=await Join(session,"b",stop))
            {
                await Ack(left,Cmd("start",b.Id,0,"open-1"));
                await Ack(left,Cmd("offer",b.Id,1,"edit-1",125,first.Id.ToString()));
                await Ack(left,Cmd("accept",b.Id,2,"first-A"));
            }
            Validate(false);
            await using(var right=await Join(session,"b",stop))
            {
                await Ack(left,Cmd("start",b.Id,0,"open-2"));
                await Ack(left,Cmd("offer",b.Id,3,"edit-2",125,first.Id.ToString()));
                await Ack(right,Cmd("offer",a.Id,4,"edit-3",25,second.Id.ToString()));
                await Ack(left,Cmd("accept",b.Id,5,"accept-A"));
                var probe=typeof(WorldFile).GetProperty("PublicationProbe",BindingFlags.NonPublic|BindingFlags.Instance)!;
                probe.SetValue(file,(Action<bool>)(after=>{
                    if(!after)return;
                    probe.SetValue(file,null);
                    right.Socket.Abort();
                }));
                await right.Send(final);
                await right.Serving.WaitAsync(stop);
            }
            Validate(true);
            await using var again=await Join(session,"b",stop);
            await again.Send(final);
            response=await again.Read("operation");
        }
        using var restarted=new Session(file.Read(),file,"");
        await using(var replay=await Join(restarted,"b",stop))
        {
            await replay.Send(final);
            if(await replay.Read("operation")!=response)throw new InvalidOperationException("Changed receipt");
        }
        Validate(true);
        Console.WriteLine("PASS UI05 replay after response loss and Session restart "+response);
    }
}

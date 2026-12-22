using Sdvig;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;

internal static class Tx203
{
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static readonly CancellationToken Stop=new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token;
    static void Probe(WorldFile file,Action<bool>? probe)=>typeof(WorldFile)
        .GetProperty("PublicationProbe",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(file,probe);

    sealed record Peer(WebSocket Socket,Task Serving)
    {
        public async Task Send(object msg)=>await Socket.SendAsync(Messages.Pack(msg).AsMemory(),WebSocketMessageType.Text,true,Stop);
        public async Task<string> Read()
        {
            var bytes=new byte[262144];
            int n=0;
            while(true)
            {
                var chunk=await Socket.ReceiveAsync(bytes.AsMemory(n),Stop);
                Check(chunk.MessageType==WebSocketMessageType.Text,"socket closed");
                n+=chunk.Count;
                if(chunk.EndOfMessage)return System.Text.Encoding.UTF8.GetString(bytes,0,n);
            }
        }
        public async Task Drop()
        {
            Socket.Abort();
            await Serving.WaitAsync(Stop);
            Socket.Dispose();
        }
    }

    static async Task<Peer> Join(Session session,string token)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var tcp=new TcpClient();
        await tcp.ConnectAsync((IPEndPoint)listener.LocalEndpoint,Stop);
        var server=await listener.AcceptTcpClientAsync(Stop);
        var peer=new Peer(WebSocket.CreateFromStream(tcp.GetStream(),false,null,Timeout.InfiniteTimeSpan),
            session.Serve(WebSocket.CreateFromStream(server.GetStream(),true,null,Timeout.InfiniteTimeSpan),Stop,true));
        await peer.Send(new {token});
        Check((await peer.Read()).Contains("hello"),"login");
        return peer;
    }

    static Command Buy()=>new("loot",Rev:0,Text:"obtain",Stock:new(Box:-1,Slot:2,Code:"2.coat12",Quantity:112000));
    static World Seed(string path)
    {
        var w=World.New();
        Yard17.Attach(w,Yard17.East);
        w.Rules=new();
        w.Connect("a");w.Connect("b");
        DistrictJobs.Migrate(w);
        w.Locker!.Store(w.Locker.Create("plant_pliers"));
        new WorldFile(path).Write(w);
        return new WorldFile(path).Read();
    }
    static void Verify(World w,bool paid)
    {
        var a=w.Players["a"];
        var count=paid?1:0;
        var left=1-a.Relations!.Bought.GetValueOrDefault("2.coat12");
        Console.WriteLine($"wallet={a.Wallet} stash={a.Stash.Count} left={left} receipts={w.Operations.Count}");
        Check(a.Wallet==150000-count*112000 && a.Stash.Count==count && left==1-count &&
            w.Operations.Count==count && w.Players["b"].Wallet==150000 && w.Players["b"].Stash.Count==0,"partial transaction");
        if(paid)
        {
            var id=a.Stash.Single().Id;
            Check(a.Stash.Single().Key=="coat12" && w.Operations.Values.Single() is {Delta:-112000,PlayerId:1} r &&
                r.ItemId==id && r.Action=="obtain" && r.Wallet==a.Wallet,"receipt or log");
        }
        Salvage.CheckWorld(w);
    }

    public static async Task Run(string[] args)
    {
        if(args.Length==3)
        {
            var file=new WorldFile(args[1]);
            using var lease=file.Acquire();
            var session=new Session(file.Read(),file,"");
            var peer=await Join(session,"a");
            Probe(file,after=>{
                if(after!=(args[2]=="after"))return;
                File.WriteAllText(args[1]+".stop",$"{Environment.ProcessId} {args[2]}");
                Process.GetCurrentProcess().Kill();
            });
            await peer.Send(Buy());
            throw new Exception(await peer.Read());
        }
        var dir=Directory.CreateTempSubdirectory("sdvig-tx203-").FullName;
        Console.WriteLine(dir);
        foreach(var point in new[]{"before","after"})
        {
            var path=Path.Combine(dir,point+".json");
            var seed=Seed(path);
            Verify(seed,false);
            var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};
            if(Path.GetFileNameWithoutExtension(start.FileName)=="dotnet")start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
            foreach(var arg in new[]{"--tx203",path,point})start.ArgumentList.Add(arg);
            using var proc=Process.Start(start)!;
            await proc.WaitForExitAsync(Stop);
            var marker=File.ReadAllText(path+".stop");
            Check(proc.ExitCode!=0 && marker==$"{proc.Id} {point}" && File.ReadAllText(path).Contains("coat12"),"child did not reach publication");
            Console.WriteLine($"Killed {marker} SQLite publication, exit={proc.ExitCode}");
            var file=new WorldFile(path);
            using var lease=file.Acquire();
            var w=file.Read();
            Verify(w,point=="after");
            var session=new Session(w,file,"");
            var peer=await Join(session,"a");
            await peer.Send(Buy());
            var reply=await peer.Read();
            Console.WriteLine(reply);
            Verify(file.Read(),true);
            await peer.Send(Buy());
            Check(reply==await peer.Read(),"different repeat result");
            await peer.Drop();
            Verify(file.Read(),true);
        }
        await Race(Path.Combine(dir,"race.json"));
        Console.WriteLine("PASS AC-2715");
    }

    static async Task Race(string path)
    {
        var w=Seed(path);
        var file=new WorldFile(path);
        var session=new Session(w,file,"");
        var a=await Join(session,"a");
        var b=await Join(session,"b");
        int id=w.Locker!.Items.Single(i=>i.Key=="plant_pliers").Id;
        var take=new Command("loot",Text:"transfer",Stock:new(Item:id,Box:0,Ver:w.Locker.Revision),OperationId:"take-1");
        var accepted=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Probe(file,after=>{
            if(!after)return;
            Probe(file,null);
            int winner=w.Operations.Values.Single().PlayerId;
            (winner==1?a:b).Socket.Abort();
            accepted.SetResult(winner);
        });
        await Task.WhenAll(a.Send(take),b.Send(take));
        int who=await accepted.Task.WaitAsync(Stop);
        var loser=who==1?b:a;
        var error=await loser.Read();
        Check(error.Contains("notice"),"second owner");
        await (who==1?a:b).Serving.WaitAsync(Stop);
        var token=who==1?"a":"b";
        var prior=file.Read().Operations.Values.Single();
        var back=await Join(session,token);
        await back.Send(take);
        var result=await back.Read();
        Check(result==System.Text.Encoding.UTF8.GetString(Messages.Pack(new {type="operation",take.OperationId,result=prior})),"lost response");
        await back.Send(take with {Text="obtain"});
        Check((await back.Read()).Contains("notice"),"operation ID reused");
        await back.Drop();
        await loser.Drop();
        var saved=file.Read();
        Check(saved.Operations.Count==1 && saved.Players[token].Stash.Single().Id==id &&
            saved.Players.Values.Sum(p=>p.Stash.Count(i=>i.Id==id))==1 && saved.Locker!.Items.All(i=>i.Id!=id) &&
            prior.Action=="transfer" && prior.ItemId==id && prior.PlayerId==who && prior.Delta==0,"duplicate owner or log");
        Salvage.CheckWorld(saved);
        Console.WriteLine($"Race winner={who} item={id} loser={error} replay={result}");
    }
}

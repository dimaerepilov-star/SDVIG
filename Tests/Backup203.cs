using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Sdvig;

internal static class Backup203
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }
    static World Seed()
    {
        var world=World.New();
        Yard17.Attach(world,Yard17.East);
        world.Rules=new();
        world.Connect("a");
        DistrictJobs.Migrate(world);
        return world;
    }
    static string[] Copies(string path)=>Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".snapshot-*.bak").Order().ToArray();
    const int Minute=60*30;
    public static async Task Run()
    {
        var dir=Directory.CreateTempSubdirectory("sdvig-backup203-").FullName;
        Console.WriteLine($"Controlled active clock, 30 Hz, {dir}");
        Schedule(Path.Combine(dir,"schedule.json"));
        Recovery(Path.Combine(dir,"repair.json"));
        ForeignCopies(dir);
        MissingPrimary(dir);
        BusyBackup(dir);
        await Delete(Path.Combine(dir,"delete.json"));
        await Online.Save203(dir);
        await Online.Schedule203(dir);
        Console.WriteLine("PASS AC-2716/2717");
    }

    static void BusyBackup(string dir)
    {
        foreach(bool older in new[]{false,true})
        {
            var path=Path.Combine(dir,$"busy-{older}.json");
            var file=new WorldFile(path);
            var w=Seed();
            w.ShiftTicks=30*Minute;
            file.Write(w);
            var stale=File.ReadAllBytes(path);
            w.ShiftTicks=60*Minute;
            file.Write(w);
            File.Delete(path+".sqlite");
            File.WriteAllBytes(path,stale);
            var copies=Copies(path);
            if(!older)File.Delete(copies.First());
            var latest=File.ReadAllBytes(copies.Last());
            using(File.Open(copies.Last(),FileMode.Open,FileAccess.Read,FileShare.None))
            {
                try {file.Read(w.WorldId);throw new Exception("accepted busy backup");}
                catch(IOException){}
                Check(!File.Exists(path+".sqlite") && File.ReadAllBytes(path).SequenceEqual(stale),"busy changed inputs");
            }
            Check(latest.SequenceEqual(File.ReadAllBytes(copies.Last())) && file.Read(w.WorldId).ShiftTicks==108000,
                "retry failed after busy backup");
            Console.WriteLine($"PASS busy backup older={older} refused unchanged, retry 108000");
        }
    }

    static void MissingPrimary(string dir)
    {
        foreach(var mode in new[]{"stale","broken","locked","locked-missing"})
        {
            var path=Path.Combine(dir,mode+".json");
            var file=new WorldFile(path);
            var w=Seed();
            w.ShiftTicks=30*Minute;
            file.Write(w);
            var stale=File.ReadAllBytes(path);
            w.ShiftTicks=60*Minute;
            file.Write(w);
            File.Delete(path+".sqlite");
            if(mode=="locked")File.WriteAllText(path+".sqlite","broken");
            if(mode=="broken")File.WriteAllText(path,"{");
            else File.WriteAllBytes(path,stale);
            if(mode.StartsWith("locked"))
            {
                using var guard=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                try {file.Read(w.WorldId);throw new Exception("accepted locked mirror");}
                catch(IOException){}
                Check(File.ReadAllBytes(path).SequenceEqual(stale) &&
                    (mode=="locked" ? File.ReadAllText(path+".sqlite")=="broken" : !File.Exists(path+".sqlite")),"partial recovery");
            }
            else Check(file.Read(w.WorldId).ShiftTicks==108000 && file.Read().ShiftTicks==108000,"missing primary rollback");
            Console.WriteLine($"PASS recovery {mode}");
        }
    }

    static void Schedule(string path)
    {
        var w=Seed();
        var file=new WorldFile(path);
        file.Write(w);
        int writes=0,elapsed=0;
        void Advance(int ticks)
        {
            for(int i=0;i<ticks;i++)
            {
                if(w.Online.Count>0)w.ShiftTicks++;
                if(!file.BackgroundDue(w,++elapsed,true))continue;
                file.Write(w);
                writes++;
            }
        }
        Advance(Minute-1);
        Check(writes==0 && file.Read().ShiftTicks==0,"early autosave");
        Advance(1);
        Check(writes==1 && file.Read().ShiftTicks==Minute,"60 seconds");
        Console.WriteLine("PASS 1799 ticks no write, tick 1800 persisted");
        Advance(19*Minute);
        Check(writes==20 && Copies(path).Length==0,"20 active");
        w.Disconnect(w.Players["a"]);
        Advance(40*Minute);
        Check(writes==20 && Copies(path).Length==0 && w.ShiftTicks==20*Minute,"pause");
        Console.WriteLine("PASS 20 active + 40 empty, 20 writes, 0 copies");
        w.Connect("a");
        Advance(10*Minute);
        Check(Copies(path).Length==1,"first");
        file.Write(w);
        Check(Copies(path).Length==1,"duplicate backup at boundary");
        Advance(30*Minute);
        Check(Copies(path).Length==2,"second");
        Console.WriteLine("PASS 30 and 60 active minutes, two copies");
        Advance(240*Minute);
        File.SetLastWriteTimeUtc(Copies(path)[0],DateTime.UtcNow.AddDays(1));
        Advance(30*Minute);
        var copies=Copies(path);
        Check(copies.Length==10 && writes==330,"rotation");
        for(int i=0;i<10;i++)
        {
            var slot=path+".read"+i;
            File.Copy(copies[i],slot+".sqlite");
            var copy=new WorldFile(slot).Read();
            Check(copy.WorldId==w.WorldId && copy.ShiftTicks==(i+2)*30*Minute,"generation "+i);
            Console.WriteLine($"copy {i+2} reopened minute={copy.ShiftTicks/Minute}");
        }
        var limited=new WorldFile(path+".limited",backupCount:2);
        for(int i=1;i<=3;i++){w.ShiftTicks=i*30*Minute;limited.Write(w);}
        Check(Copies(path+".limited").Length==2,"custom count");
    }

    static void Recovery(string path)
    {
        var w=Seed();
        var file=new WorldFile(path);
        var db=path+".sqlite";
        w.ShiftTicks=30*Minute;
        file.Write(w);
        var expected=File.ReadAllBytes(path);
        w.ShiftTicks=60*Minute;
        file.Write(w);
        w.ShiftTicks=61*Minute;
        file.Write(w);
        var exact=File.ReadAllBytes(path);
        var damaged=File.ReadAllBytes(db);
        var start=damaged.AsSpan().IndexOf(Encoding.ASCII.GetBytes(Convert.ToBase64String(exact)[..24]));
        Check(start>0,"payload location");
        damaged[start]=(byte)'X';
        File.WriteAllBytes(db,damaged);
        Check(file.Read().ShiftTicks==w.ShiftTicks && File.ReadAllBytes(path).SequenceEqual(exact),"mirror repair");
        Check(Directory.GetFiles(Path.GetDirectoryName(path)!,"repair.json.sqlite.damaged.*").Any(p=>File.ReadAllBytes(p).SequenceEqual(damaged)),"original database");
        Check(file.Read().ShiftTicks==w.ShiftTicks,"reopen repair");
        Console.WriteLine("PASS repaired using verified mirror, original archived");
        File.WriteAllText(db,"broken primary");
        var copies=Copies(path);
        File.WriteAllText(copies[^1],"bad newest");
        Check(file.Read().ShiftTicks==30*Minute && File.ReadAllBytes(path).SequenceEqual(expected),"fallback");
        Check(File.ReadAllText(copies[^1])=="bad newest" && file.Read().ShiftTicks==30*Minute,"consumed backup");
        Check(Directory.GetFiles(Path.GetDirectoryName(path)!,"repair.json.damaged-*").Any(p=>File.ReadAllBytes(p).SequenceEqual(exact)),"original mirror");
        Console.WriteLine("PASS skipped damaged latest, restored minute 30 from minute 61");
        File.WriteAllText(db,"final primary");
        File.WriteAllText(copies[0],"bad oldest");
        try {file.Read();throw new Exception("accepted damage");}
        catch(InvalidDataException ex){Console.WriteLine(ex.Message);}
        Check(File.ReadAllText(db)=="final primary" && File.ReadAllBytes(path).SequenceEqual(expected) &&
            File.ReadAllText(copies[0])=="bad oldest" && File.ReadAllText(copies[^1])=="bad newest","wrote on failure");
        Console.WriteLine("PASS no valid version, no overwrite");
    }

    static void ForeignCopies(string dir)
    {
        var other=Seed();
        other.ShiftTicks=270*Minute;
        var alien=Path.Combine(dir,"alien.json");
        new WorldFile(alien).Write(other);
        foreach(bool own in new[]{false,true})
        {
            var path=Path.Combine(dir,$"foreign-{own}.json");
            var file=new WorldFile(path);
            var w=Seed();
            if(own)
            {
                w.ShiftTicks=30*Minute;
                file.Write(w);
                w.ShiftTicks=60*Minute;
                file.Write(w);
                var originals=Copies(path);
                File.SetLastWriteTimeUtc(originals[0],DateTime.UtcNow.AddDays(1));
                File.Move(originals[0],path+".snapshot-999999999999999.bak");
            }
            w.ShiftTicks=61*Minute;
            file.Write(w);
            var foreign=path+".snapshot-000000000486000.bak";
            File.Copy(alien+".sqlite",foreign);
            File.SetLastWriteTimeUtc(foreign,DateTime.UtcNow.AddDays(2));
            File.WriteAllText(path+".sqlite","broken");
            var json=File.ReadAllBytes(path);
            if(own)
            {
                var restored=file.Read(w.WorldId);
                Check(restored.WorldId==w.WorldId && restored.ShiftTicks==60*Minute &&
                    file.Read().ShiftTicks==60*Minute,"wrong recovery generation");
            }
            else
            {
                try {file.Read(w.WorldId);throw new Exception("accepted foreign backup");}
                catch(InvalidDataException){}
                Check(File.ReadAllBytes(path).SequenceEqual(json) && File.ReadAllText(path+".sqlite")=="broken" &&
                    !Directory.GetFiles(dir,Path.GetFileName(path)+"*.damaged*").Any(),"published unrelated backup");
            }
            Check(File.ReadAllBytes(foreign).SequenceEqual(File.ReadAllBytes(alien+".sqlite")),"changed foreign backup");
            Console.WriteLine($"PASS requested ID {w.WorldId}, own copies={own}, foreign skipped");
        }
        try {new WorldFile(alien).Read(Guid.NewGuid());throw new Exception("accepted wrong primary ID");}
        catch(InvalidDataException){}
    }

    static async Task Delete(string path)
    {
        var world=Seed();
        world.ShiftTicks=30*Minute;
        new WorldFile(path).Write(world);
        var id=world.WorldId.ToString("N");
        var data=File.ReadAllBytes(path+".sqlite");
        async Task Invoke(bool confirm,bool success)
        {
            var info=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"Sdvig.exe")){
                CreateNoWindow=true,UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,
                ArgumentList={"--campaign","--world",path,"--delete-slot",id}};
            if(confirm){info.ArgumentList.Add("--confirm-delete");info.ArgumentList.Add(id);}
            using var proc=Process.Start(info)!;
            await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            Console.Write(await proc.StandardOutput.ReadToEndAsync());
            Console.Write(await proc.StandardError.ReadToEndAsync());
            Check(proc.ExitCode==(success?0:1),"delete exit code");
            if(!success)Check(File.ReadAllBytes(path+".sqlite").SequenceEqual(data) && File.Exists(path) && Copies(path).Length==1,"lost on cancel");
        }
        await Invoke(false,false);
        File.WriteAllText(path+".deleted","blocked destination");
        await Invoke(true,false);
        File.Move(path+".deleted",path+".blocker");
        await Invoke(true,true);
        Check(!File.Exists(path) && !File.Exists(path+".sqlite") && Copies(path).Length==0,"slot remains");
        var copy=Directory.GetFiles(path+".deleted","world.json",SearchOption.AllDirectories).Single();
        Check(new WorldFile(copy).Read().WorldId==world.WorldId && File.ReadAllBytes(copy+".sqlite").SequenceEqual(data),"delete backup");
        Console.WriteLine("PASS cancellation, blocked destination, confirmed removal, verified archive");
    }
}

static partial class Online
{
    internal static async Task Schedule203(string dir)
    {
        var path=Path.Combine(dir,"boundary.json");
        var w=World.New();
        Yard17.Attach(w,Yard17.East);
        w.Rules=new();
        w.Connect("a");
        DistrictJobs.Migrate(w);
        w.ShiftTicks=53995;
        var file=new WorldFile(path);
        file.Write(w);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var server=Start(port,path,null,false,"--campaign","--room-loopback");
        try
        {
            using var peer=await new Peer().Join(port,"a");
            await peer.State(_=>true);
            await Task.Delay(1500);
            await peer.Send(new {type="ping",id=2716});
            var pong=await peer.Next(x=>x.GetProperty("type").GetString()=="pong");
            var tick=pong.GetProperty("shiftTicks").GetInt64();
            var committed=file.Read().ShiftTicks;
            int copies=Directory.GetFiles(dir,"boundary.json.snapshot-*.bak").Length;
            Console.WriteLine($"Live server active tick={tick} committed={committed} scheduled copies={copies}");
            if(tick<=54000 || committed!=54000 || copies!=1)
                throw new Exception("Session missed active minute 30 or wrote ahead of minute 31");
        }
        finally{await Stop(server,path);}
    }

    internal static async Task Save203(string dir)
    {
        foreach(bool raid in new[]{false,true})
        {
            var (w,map,p)=DeliveryChecks.Region(1);
            DistrictJobs.Migrate(w);
            if(!raid)w.Return(p,true);
            var path=Path.Combine(dir,raid?"raid.json":"base.json");
            var file=new WorldFile(path);
            file.Write(w);
            using var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            int port=((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            using var server=Start(port,path,null,false,"--campaign","--room-loopback");
            try
            {
                using var peer=await new Peer().Join(port,"a");
                await peer.Send(new Command("saveWorld",OperationId:"manual"));
                var reply=await peer.Next(x=>x.GetProperty("type").GetString() is "notice" or "operation");
                if(reply.GetProperty("type").GetString()!=(raid?"notice":"operation") ||
                    raid && reply.GetProperty("tone").GetString()!="bad")throw new Exception("manual save response");
                var copy=file.Read();
                if(copy.Operations.Count!=(raid?0:1) || BackupCount()!=0)throw new Exception("manual save persistence");
                int BackupCount()=>Directory.GetFiles(dir,Path.GetFileName(path)+".snapshot-*.bak").Length;
                Console.WriteLine($"PASS saveWorld raid={raid} receipts={copy.Operations.Count}");
                if(!raid)
                {
                    var owner=copy.Players["a"];
                    await peer.Send(new Command("loot",Rev:owner.BagRevision,Text:"obtain",
                        Stock:new(Box:-1,Slot:2,Code:"2.coat12",Quantity:112000)));
                    var result=await peer.Next(x=>x.GetProperty("type").GetString()=="operation");
                    var committed=file.Read();
                    if(committed.Players["a"].Wallet!=owner.Wallet-112000 || committed.Operations.Count!=2 ||
                        committed.Players["a"].Stash.Single(i=>i.Key=="coat12").Id!=result.GetProperty("result").GetProperty("itemId").GetInt32() ||
                        committed.ShiftTicks>=1800 || BackupCount()!=0)throw new Exception("trade not immediate");
                    Console.WriteLine($"PASS trade before first autosave, ticks={committed.ShiftTicks} copies=0");
                }
            }
            finally{await Stop(server,path);}
        }
    }
}

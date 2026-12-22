using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    internal static void MarkLegacySnapshot(string path)
    {
        // Pre-2.0.3 used the same schema with SQLite user_version=0 (header bytes 60..63).
        using var stream=File.OpenWrite(path+".sqlite");
        stream.Position=60;
        stream.Write(new byte[4]);
    }

    static void CheckLegacyPairs(string dir,World original,World paid)
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web){IgnoreReadOnlyProperties=true};
        byte[] Encode(World w)=>JsonSerializer.SerializeToUtf8Bytes(w,options);
        foreach(var (name,json,db) in new[]{
            ("same",original,original),("json-new",paid,original),("json-old",original,paid),
            ("foreign",original,World.New())})
        {
            var path=Path.Combine(dir,name+".json");
            var file=new WorldFile(path);
            file.Write(db);
            MarkLegacySnapshot(path);
            var prior=File.ReadAllBytes(path+".sqlite");
            var input=Encode(json);
            File.WriteAllBytes(path,input);
            if(name=="foreign")
            {
                try {file.Read();throw new Exception("accepted foreign world");}
                catch(InvalidDataException ex){Console.WriteLine(ex.Message);}
                Expect(File.ReadAllBytes(path).SequenceEqual(input) && File.ReadAllBytes(path+".sqlite").SequenceEqual(prior),"foreign modified");
                continue;
            }
            Expect(Encode(file.Read()).SequenceEqual(input),"legacy selection "+name);
            Expect(File.ReadAllBytes(Directory.GetFiles(dir,name+".json.legacy-*.bak").Single()).SequenceEqual(input),"legacy JSON copy");
            Expect(File.ReadAllBytes(Directory.GetFiles(dir,name+".json.sqlite.legacy-*.bak").Single()).SequenceEqual(prior),"legacy SQLite copy");
            File.WriteAllBytes(path,Encode(db));
            Expect(Encode(new WorldFile(path).Read()).SequenceEqual(input),"migrated selection "+name);
            Console.WriteLine($"PASS {name} full state, both backups and stale JSON");
        }
        foreach(bool withBackup in new[]{false,true})
        {
            var path=Path.Combine(dir,$"checksum-{withBackup}.json");
            var file=new WorldFile(path);
            file.Write(original);
            MarkLegacySnapshot(path);
            var prior=File.ReadAllBytes(path+".sqlite");
            if(withBackup)File.Copy(path+".sqlite",path+".snapshot-old.bak");
            prior[^1]^=1;
            File.WriteAllBytes(path+".sqlite",prior);
            var paidJson=Encode(paid);
            File.WriteAllBytes(path,paidJson);
            Expect(Encode(file.Read()).SequenceEqual(paidJson),"damaged companion rolled back paid JSON");
            Expect(File.ReadAllBytes(Directory.GetFiles(dir,Path.GetFileName(path)+".legacy-*.bak").Single()).SequenceEqual(paidJson),"lost original JSON");
            Expect(File.ReadAllBytes(Directory.GetFiles(dir,Path.GetFileName(path)+".sqlite.legacy-*.bak").Single()).SequenceEqual(prior),"lost damaged database");
            File.WriteAllBytes(path,Encode(original));
            Expect(Encode(file.Read()).SequenceEqual(paidJson),"stale JSON overruled new database");
            Console.WriteLine($"PASS checksum v0 backup={withBackup}, paid coat12 #1 wallet=11888000, both originals archived");

            // The same damage after migration must never import an unverified stale mirror.
            if(withBackup)File.Copy(path+".sqlite",path+".snapshot-new.bak");
            var damaged=File.ReadAllBytes(path+".sqlite");
            damaged[^1]^=1;
            File.WriteAllBytes(path+".sqlite",damaged);
            if(withBackup)
            {
                File.SetLastWriteTimeUtc(path+".snapshot-new.bak",DateTime.UtcNow.AddSeconds(1));
                Expect(Encode(file.Read()).SequenceEqual(paidJson),"v203 stale mirror rollback");
            }
            else
            {
                try {file.Read();throw new Exception("accepted stale JSON on v203 damage");}
                catch(InvalidDataException){}
                Expect(File.ReadAllBytes(path+".sqlite").SequenceEqual(damaged) && File.ReadAllBytes(path).SequenceEqual(Encode(original)),"changed unverified v203");
            }
            Console.WriteLine($"PASS checksum v203 backup={withBackup}, stale JSON rejected");
        }
        {
            var path=Path.Combine(dir,"unknown.json");
            var file=new WorldFile(path);
            file.Write(original);
            MarkLegacySnapshot(path);
            File.Copy(path+".sqlite",path+".snapshot-old.bak");
            File.WriteAllText(path+".sqlite","damaged header");
            File.WriteAllBytes(path,Encode(paid));
            try {file.Read();throw new Exception("unknown generation overwritten");}
            catch(InvalidDataException){}
            Expect(File.ReadAllText(path+".sqlite")=="damaged header" &&
                File.ReadAllBytes(path).SequenceEqual(Encode(paid)),"unknown pair modified");
            Console.WriteLine("PASS unknown generation, no overwrite from legacy snapshot");
        }
        foreach(string field in new[]{"version","worldId","locker"})
        {
            var node=System.Text.Json.Nodes.JsonNode.Parse(Encode(original))!.AsObject();
            Expect(node.Remove(field),"missing fixture field");
            var path=Path.Combine(dir,field+"-missing.json");
            var raw=JsonSerializer.SerializeToUtf8Bytes(node);
            File.WriteAllBytes(path,raw);
            try {new WorldFile(path).Read();throw new Exception("accepted missing "+field);}
            catch(InvalidDataException ex){Console.WriteLine(ex.Message);}
            Expect(!File.Exists(path+".sqlite") && File.ReadAllBytes(path).SequenceEqual(raw),"incomplete world changed");
        }
    }

    public static void Sqlite203()
    {
        var dir=Directory.CreateTempSubdirectory("sdvig-sql203-").FullName;
        var path=Path.Combine(dir,"copy.json");
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web){IgnoreReadOnlyProperties=true};
        byte[] Encode(World world)=>JsonSerializer.SerializeToUtf8Bytes(world,options);
        var w=TestShift();
        w.Rules=new();
        w.Connect("a").Wallet=12000000;
        w.Connect("b").Wallet=11000000;
        var district=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,2);
        w.Maps.Add(district.Id,district);
        Patrol.Start(w,district);
        DistrictJobs.Migrate(w);
        Expect(district.Patrols is {Count:>0} && w.Jobs is {Length:>0},"district patrol and contracts");
        // Apply normal campaign startup adjustments before capturing the v20 fixture.
        var seed=new WorldFile(Path.Combine(dir,"seed.json"));
        seed.Write(w);
        w=seed.Read();
        var source=Encode(w);
        File.WriteAllBytes(path,source);
        var first=new WorldFile(path).Read();
        Expect(File.ReadAllBytes(Directory.GetFiles(dir,"*.legacy-*.bak").Single()).SequenceEqual(source),"backup");
        Expect(source.SequenceEqual(Encode(first)),"import state");
        var loaded=new WorldFile(path).Read();
        Expect(Encode(first).SequenceEqual(Encode(loaded)) && loaded.Players.Count==2,"restart");
        var p=loaded.Players.Values.Single(x=>x.Wallet==12000000);
        var lot=Factions.Lots.Single(x=>x.Code=="2.coat12");
        var seat=p.Relations!.Seats[lot.Shop];
        var price=Factions.Price(lot,seat.Score,loaded.Locker!);
        Ok(loaded,p,new("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Item:0,Box:-1,Slot:lot.Shop,Quantity:price,Other:seat.Stage,Code:lot.Code)));
        Expect(p.Wallet==12000000-price && p.Stash.Count==1,"trade");
        Expect(p.Wallet==11888000 && p.Stash.Single().Id==1,"coat12 #1");
        CheckLegacyPairs(dir,first,loaded);
        Online.SqliteStartup(dir,first,source).GetAwaiter().GetResult();
        new WorldFile(path).Write(loaded);
        File.WriteAllBytes(path,source);
        var db=File.ReadAllBytes(path+".sqlite");
        Expect(Encode(new WorldFile(path).Read()).SequenceEqual(Encode(loaded)),"stale JSON");
        foreach(var name in new[]{"version","map"})
        {
            var bad=Path.Combine(dir,name+".json");
            if(name=="version")w.Version=World.CurrentVersion+1;
            else {w.Version=World.CurrentVersion;w.Maps.Remove(-1);}
            var bytes=Encode(w);
            File.WriteAllBytes(bad,bytes);
            try {new WorldFile(bad).Read();throw new Exception("accepted "+name);}
            catch(InvalidDataException ex){Console.WriteLine(ex.Message);}
            Expect(!File.Exists(bad+".sqlite") && File.ReadAllBytes(bad).SequenceEqual(bytes) &&
                db.SequenceEqual(File.ReadAllBytes(path+".sqlite")),"changed files");
        }
        CurrencyVersions();
        Console.WriteLine("PASS CurrencyVersions");
        SortingChecks.Test();
        Console.WriteLine($"SQLite v{loaded.Version}, two profiles, backup, restart, trade {price}, stale JSON and invalid inputs OK. {dir}");
    }
}

static partial class Online
{
    internal static async Task SqliteStartup(string dir,World original,byte[] source)
    {
        var path=Path.Combine(dir,"server.json");
        new WorldFile(path).Write(original);
        LootChecks.MarkLegacySnapshot(path);
        var old=File.ReadAllBytes(path+".sqlite");
        foreach(string phase in new[]{"buy","old-database","old-json"})
        {
            if(phase=="old-database")
            {
                path=Path.Combine(dir,"conflict.json");
                File.Copy(Path.Combine(dir,"server.json"),path);
                File.WriteAllBytes(path+".sqlite",old);
            }
            if(phase=="old-json")File.WriteAllBytes(path,source);
            var prior=File.ReadAllBytes(path);
            using var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
            listener.Start();
            int port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            using var server=Start(port,path,null,false,"--campaign","--room-loopback","--resume-slot",original.WorldId.ToString("N"));
            try
            {
                using var peer=await new Peer().Join(port,"a");
                if(peer.Token!="a")throw new Exception("profile not resumed");
                if(phase=="buy")
                {
                    await peer.Send(new Command("loot",Rev:original.Players["a"].BagRevision,Text:"obtain",
                        Stock:new(Box:-1,Slot:2,Code:"2.coat12",Quantity:112000)));
                    var result=(await peer.Next(x=>x.GetProperty("type").GetString()=="operation")).GetProperty("result");
                    if(result.GetProperty("wallet").GetInt64()!=11888000 || result.GetProperty("itemId").GetInt32()!=1)
                        throw new Exception("wrong purchase reply");
                }
                await peer.Send(new {type="ping",id=203});
                await peer.Next(x=>x.GetProperty("type").GetString()=="pong");
            }
            finally{await Stop(server,path);}
            if(phase!="old-json" && !File.ReadAllBytes(Directory.GetFiles(dir,Path.GetFileName(path)+".legacy-*.bak").Single()).SequenceEqual(prior))
                throw new Exception("startup lost original");
            var saved=new WorldFile(path).Read();
            var a=saved.Players["a"];
            if(saved.WorldId!=original.WorldId || a.Wallet!=11888000 || a.Stash.Single() is not {Id:1,Key:"coat12"} ||
               saved.Operations.Count!=1)throw new Exception("server rollback "+phase);
            Console.WriteLine($"PASS server {phase} pid={server.Id} port={port} world={saved.WorldId} coat12 #1 wallet={a.Wallet}");
        }
    }
}

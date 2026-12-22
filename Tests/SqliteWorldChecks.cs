using System.Text.Json;
using Sdvig;

public static class SqliteWorldChecks
{
    public static void Run()
    {
        PartialWriteFailure();
        CorruptLatestSnapshot();
        var dir=Directory.CreateTempSubdirectory("sdvig-storage-").FullName;
        var path=Path.Combine(dir,"world.json");
        var file=new WorldFile(path,backupCount:2,backupInterval:TimeSpan.Zero);
        var world=World.New();
        var json=JsonSerializer.SerializeToUtf8Bytes(world,new JsonSerializerOptions(JsonSerializerDefaults.Web){IgnoreReadOnlyProperties=true});
        File.WriteAllBytes(path,json);
        world=file.Read();
        if(!File.ReadAllBytes(Directory.GetFiles(dir,"*.legacy-*.bak").Single()).SequenceEqual(json))
            throw new Exception("Legacy copy differs");
        for(int i=1;i<=4;i++){world.ShiftTicks=i;file.Write(world);}
        if(file.Read().ShiftTicks!=4 || Directory.GetFiles(dir,"*.snapshot-*.bak").Length!=2)
            throw new Exception("Save or rotation failed");
        using(var doc=JsonDocument.Parse(File.ReadAllBytes(path)))
            if(doc.RootElement.GetProperty("shiftTicks").GetInt64()!=4)throw new Exception("JSON reader saw stale state");
        File.WriteAllText(path,"broken");
        if(file.Read().ShiftTicks!=4)throw new Exception("Latest SQLite snapshot lost");
        File.WriteAllText(path+".sqlite","damaged database");
        File.WriteAllText(path,"broken");
        if(file.Read().ShiftTicks!=3 || file.Read().ShiftTicks!=3 ||
            Directory.GetFiles(dir,"world.json.damaged-*").Any(f=>File.ReadAllText(f)!="broken"))
            throw new Exception("Recovery failed");
        var good=Directory.GetFiles(dir,"*.snapshot-*.bak").OrderBy(File.GetLastWriteTimeUtc).Last();
        var retained=File.ReadAllBytes(good);
        File.WriteAllText(path+".sqlite","broken again");
        File.WriteAllText(path,"broken again");
        if(file.Read().ShiftTicks!=3 || !retained.SequenceEqual(File.ReadAllBytes(good)) || Directory.GetFiles(dir,"*.snapshot-*.bak").Length!=2)
            throw new Exception("Repeat recovery consumed backup");
    }
    static void PartialWriteFailure()
    {
        // Windows denies replacement while allowing WorldFile to read the old JSON.
        if(!OperatingSystem.IsWindows())return;
        string dir=Directory.CreateTempSubdirectory("sdvig-partial-write-").FullName;
        string path=Path.Combine(dir,"world.json");
        var file=new WorldFile(path);
        var world=World.New();
        world.ShiftTicks=41;
        file.Write(world,false);
        var json=File.ReadAllBytes(path);
        var database=File.ReadAllBytes(path+".sqlite");
        world.ShiftTicks=42;
        foreach(var target in new[]{path,path+".sqlite"})
        {
            using(var held=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                try{file.Write(world);throw new Exception("Expected a denied replacement");}
                catch(IOException ex) when((ex.HResult & 0xffff) is 32 or 33){}
            }
            if(!File.ReadAllBytes(path).SequenceEqual(json) || !File.ReadAllBytes(path+".sqlite").SequenceEqual(database))
                throw new Exception("A failed save published part of the new generation");
        }
        File.WriteAllText(path,"damaged after failed save");
        var reopened=new WorldFile(path);
        if(reopened.Read().ShiftTicks!=41)throw new Exception("Recovered an uncommitted generation");
        reopened.Write(world);
        if(new WorldFile(path).Read().ShiftTicks!=42)throw new Exception("Retry failed");
    }
    static void CorruptLatestSnapshot()
    {
        var dir=Directory.CreateTempSubdirectory("sdvig-snapshot-fallback-").FullName;
        var path=Path.Combine(dir,"world.json");
        var file=new WorldFile(path,backupCount:2,backupInterval:TimeSpan.Zero);
        var world=World.New();
        for(int generation=1;generation<=3;generation++)
        {
            world.ShiftTicks=generation;
            file.Write(world);
        }
        // Mark the newest backup explicitly to avoid filesystem timestamp ties.
        var copies=Directory.GetFiles(dir,"*.snapshot-*.bak");
        long Generation(string source)
        {
            var inspect=Path.Combine(dir,Guid.NewGuid().ToString("N")+".json");
            File.Copy(source,inspect+".sqlite");
            return new WorldFile(inspect).Read().ShiftTicks;
        }
        var newest=copies.Single(copy=>Generation(copy)==2);
        var oldest=copies.Single(copy=>copy!=newest);
        File.SetLastWriteTimeUtc(newest,DateTime.UtcNow.AddSeconds(1));
        var retained=File.ReadAllBytes(oldest);
        File.WriteAllBytes(path+".sqlite",[]);
        File.WriteAllText(newest,"unreadable backup");
        File.WriteAllText(path,"unreadable JSON");
        if(file.Read().ShiftTicks!=1 || !File.ReadAllBytes(oldest).SequenceEqual(retained) ||
            File.ReadAllText(newest)!="unreadable backup" ||
            !Directory.GetFiles(dir,"world.json.sqlite.damaged.*").Any(f=>new FileInfo(f).Length==0))
            throw new Exception("Did not skip corrupt generations or retain original files");
        // Verify the repaired database independently of both JSON and backups.
        var probe=Path.Combine(dir,"independent.json");
        File.Copy(path+".sqlite",probe+".sqlite");
        var recovered=new WorldFile(probe).Read();
        if(recovered.WorldId!=world.WorldId || recovered.ShiftTicks!=1)
            throw new Exception("Restored SQLite snapshot cannot reopen independently");
    }
}

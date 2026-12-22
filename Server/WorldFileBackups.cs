using System.Text.Json;

namespace Sdvig;

public partial class WorldFile
{
    const int Second=ShiftCycle.Frequency;
    public bool BackgroundDue(World world,int ticks,bool dirty)
    {
        if(world.Rules==null)return dirty && ticks%Second==0;
        return world.Online.Count>0 && world.ShiftTicks>0 && world.ShiftTicks%(60*Second)==0;
    }

    void PlanBackup(World world,byte[] committed)
    {
        // Zero retains the explicit per-write history mode used by legacy recovery tests.
        if(backupInterval==TimeSpan.Zero || world.Online.Count==0 || world.ShiftTicks<=0)return;
        long period=Math.Max(1,(long)((backupInterval??TimeSpan.FromMinutes(30)).TotalSeconds*Second));
        if(world.ShiftTicks%period!=0)return;
        var target=path+$".snapshot-{world.ShiftTicks:D15}.bak";

        var temp=Temp(target);
        try
        {
            var copies=VerifiedCopies(world.WorldId).Select(c=>(c.Path,c.World.ShiftTicks)).ToList();
            if(copies.Any(c=>c.ShiftTicks==world.ShiftTicks))return;
            if(File.Exists(target))target=path+$".snapshot-{world.ShiftTicks:D15}-{Guid.NewGuid():N}.bak";
            File.Copy(Database,temp);
            if(!Matches(temp,committed))throw new IOException("Не совпадает контрольная сумма копии.");
            File.Move(temp,target);
            copies.Add((target,world.ShiftTicks));
            foreach(var old in copies.OrderByDescending(c=>c.ShiftTicks).Skip(backupCount))
                File.Delete(old.Path);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            // Publication already committed. A failed scheduled copy cannot revoke a receipt.
            Console.Error.WriteLine($"Плановая копия {target} не создана или не завершена ротация. {ex.Message}");
        }
        finally
        {
            try {File.Delete(temp);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            {Console.Error.WriteLine($"Временная копия осталась в {temp}. {ex.Message}");}
        }
    }

    static bool Unusable(Exception ex)=>Damaged(ex) || ex is IOException or UnauthorizedAccessException
        or InvalidOperationException or ArgumentException or KeyNotFoundException or NullReferenceException;

    static void RequireIdentity(World world,Guid? expected)
    {
        if(expected!=null && world.WorldId!=expected)
            throw new InvalidDataException($"Чужой мир {world.WorldId}, ожидался {expected}.");
    }

    // Only the validated payload establishes identity and active time. Names and timestamps are external.
    IEnumerable<(string Path,World World,byte[] Data)> VerifiedCopies(Guid? expected,bool requireMarked=false)
    {
        foreach(var backup in Backups().Order(StringComparer.Ordinal))
        {
            World world;
            byte[] data;
            try
            {
                data=SqliteSnapshot.Read(backup,out int format);
                if(format is not (0 or 203) || requireMarked && format!=203)
                    throw new InvalidDataException("Поколение копии не подходит для восстановления.");
                world=Decode(data);
                RequireIdentity(world,expected);
                world=Restore(world,import:true);
            }
            catch(Exception ex) when(Unusable(ex) && ex is not (IOException or UnauthorizedAccessException))
            {
                Console.Error.WriteLine($"Пропущена копия {backup}. {ex.Message}");
                continue;
            }
            yield return (backup,world,data);
        }
    }

    World? Recover(Exception cause,Guid? expected,bool requireMarkedBackup=false,bool allowLegacyFallback=false)
    {
        long? hint=null;
        if(File.Exists(path))
        {
            World? verified=null;
            byte[] mirror=[];
            try
            {
                mirror=File.ReadAllBytes(path);
                using var doc=JsonDocument.Parse(mirror);
                var root=doc.RootElement;
                if(root.TryGetProperty("worldId",out var id) && id.ValueKind==JsonValueKind.String &&
                    id.TryGetGuid(out var identity) && identity!=Guid.Empty)
                {
                    expected??=identity;
                    if(expected==identity && root.TryGetProperty("shiftTicks",out var ticks) && ticks.TryGetInt64(out long value))
                        hint=value;
                }
                if(File.Exists(Database) && SqliteSnapshot.Confirms(Database,mirror))
                {
                    var candidate=Decode(mirror);
                    RequireIdentity(candidate,expected);
                    verified=Restore(candidate,import:true);
                }
            }
            catch(Exception ex) when(Unusable(ex))
            {
                Console.Error.WriteLine($"Проверка зеркала не удалась. {ex.Message}");
            }
            if(verified!=null)return Repair(verified,mirror,path,cause,0);
        }
        (string Path,World World,byte[] Data)? best=null;
        foreach(var copy in VerifiedCopies(expected,requireMarkedBackup))
        {
            if(best is {} prior)
            {
                if(prior.World.WorldId!=copy.World.WorldId)
                    throw new InvalidDataException("Копии относятся к разным мирам. Укажите идентификатор слота.");
                if(prior.World.ShiftTicks>=copy.World.ShiftTicks)continue;
            }
            best=copy;
        }
        if(best is {} newest)
        {
            var ticks=newest.World.ShiftTicks;
            return Repair(newest.World,newest.Data,newest.Path,cause,hint>=ticks ? (hint-ticks)/Second : null);
        }
        if(allowLegacyFallback)return null;
        throw new InvalidDataException($"Нет целой версии мира {path}. Исходные файлы оставлены на месте. {cause.Message}",cause);
    }

    World Repair(World world,byte[] data,string source,Exception cause,long? seconds)
    {
        var temp=Temp(Database);
        var json=Temp(path);
        var archive=Temp(Database+".damaged");
        try
        {
            SqliteSnapshot.Create(temp,data);
            if(!Matches(temp,data))throw new IOException("Не удалось проверить восстановленный снимок.");
            if(source!=path)WriteJson(json,data);
            Publish(temp,Database,archive);
            try
            {
                if(source!=path)Publish(json,path,path+".damaged-"+Guid.NewGuid().ToString("N"));
            }
            catch
            {
                if(File.Exists(archive))Publish(archive,Database);
                else File.Delete(Database);
                throw;
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Восстановление из {source} не завершено. {ex.Message}");
            throw;
        }
        finally {File.Delete(temp);File.Delete(json);}
        var lost=seconds==null ? "неизвестен, счётчик повреждён" :
            source==path ? "0 с" : $"около {seconds} с по счётчику JSON";
        Console.Error.WriteLine($"Восстановлен {source}. Архив {(File.Exists(archive)?archive:"отсутствует")}. Активное время {world.ShiftTicks/Second} с. Потерянный интервал {lost}. Причина {cause.Message}");
        return world;
    }

    // Only the local, locked slot-management command can delete a campaign.
    public string DeleteConfirmed(Guid confirmed)
    {
        if(!File.Exists(Database))throw new InvalidDataException("Нет подтверждённой базы мира.");
        var data=SqliteSnapshot.Read(Database,out int format);
        var world=Restore(Decode(data),import:true);
        if(format!=203 || confirmed==Guid.Empty || world.WorldId!=confirmed || world.Rules==null)
            throw new InvalidDataException("Идентификатор или формат мира не подтверждён.");
        var root=Directory.CreateDirectory(path+".deleted").FullName;
        var folder=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N"))).FullName;
        var copy=Path.Combine(folder,"world.json.sqlite");
        File.Copy(Database,copy);
        if(!Matches(copy,data))throw new IOException("Копия перед удалением не прошла проверку.");
        WriteJson(Path.Combine(folder,"world.json"),data);
        var restored=new WorldFile(Path.Combine(folder,"world.json")).Read();
        if(restored.WorldId!=confirmed)throw new IOException("Копия не открывается.");
        // Remove the slot by moving its files into the archive. Keep the originals for rollback.
        var originals=Directory.CreateDirectory(Path.Combine(folder,"originals")).FullName;
        var moved=new Stack<(string from,string to)>();
        try
        {
            foreach(var file in Backups().Append(path).Append(Database).Where(File.Exists).ToArray())
            {
                var dest=Path.Combine(originals,Path.GetFileName(file));
                File.Move(file,dest);
                moved.Push((file,dest));
            }
        }
        catch
        {
            foreach(var (from,to) in moved)File.Move(to,from);
            throw;
        }
        return copy;
    }
}

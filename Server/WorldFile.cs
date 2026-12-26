using System.Text.Json;

namespace Sdvig;

public partial class WorldFile(string path, bool yardMode = false, int yardSeed = Yard17.East, int backupCount = 10, TimeSpan? backupInterval = null)
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { IgnoreReadOnlyProperties = true };
    internal SettlementCampaign? SettlementTrial {get;set;}

    static bool ValidBoard(World w)
    {
        if (!DistrictJobs.ValidRewards(w)) return false;
        if (w.Home!=null)
        {
            if (!w.Maps.TryGetValue(Yard17.HomeId,out var yard) || yard.Seed is not (Yard17.East or Yard17.West) ||
                !Yard17.Valid(w,yard.Seed)) return false;
        }
        else if(w.Maps.ContainsKey(Yard17.HomeId)) return false;
        if (!w.Maps.ContainsKey(-1) || w.Maps.Keys.Max() >= w.NextMap) return false;
        foreach (var (id, map) in w.Maps)
        {
            if (id==Yard17.HomeId) continue;
            if (id != map.Id || !Patrol.Valid(map) || map.Lines == null || map.Bays == null || map.Passages == null) return false;
            if (map.Bays.Count > 0 && !Layout.Valid(map)) return false;
            if (map.Goal != "sorting")
            {
                if (map.Lines.Count != 0) return false;
                continue;
            }
            if (w.Version < 5 || map.Required != 3 || map.Lines.Count != 3 ||
                map.Lines.Any(l => l == null || !l.Valid() || !map.Blocks.Any(b => b.Line == l.Id && b.X == l.X && b.Z == l.Z)) ||
                !map.Lines.Select(l => l.Id).SequenceEqual([1, 2, 3])) return false;
        }
        if(w.Jobs!=null)return Routes.Valid(w) && DistrictJobs.Valid(w);
        string[] goals = w.Version < 5 ? ["drone", "relay"] : ["drone", "relay", "sorting"];
        return Routes.Valid(w) && w.Maps.Values.Where(m => m.Id > 0 && m.Region==0 && !m.Complete).Select(m => m.Goal).Order().SequenceEqual(goals);
    }

    public FileStream Acquire()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    internal Action<bool>? PublicationProbe {get;set;}
    string Database => path+".sqlite";
    static string Temp(string target)=>target+"."+Guid.NewGuid().ToString("N")+".tmp";
    static void Publish(string temp,string target,string? archive=null)
    {
        if(File.Exists(target))File.Replace(temp,target,archive);
        else File.Move(temp,target,false);
    }

    public World Read()=>Read(null);

    public World Read(Guid? expectedWorld)
    {
        if(!File.Exists(path) && !File.Exists(Database) && !Backups().Any())
        {
            if(expectedWorld!=null)throw new InvalidDataException("Сохранение не найдено.");
            return yardMode ? Yard17.Create(yardSeed) : World.New();
        }
        bool hasDatabase=File.Exists(Database);
        // A verified campaign backup establishes migration even if the primary disappeared.
        if(!hasDatabase && Backups().Any() &&
            Recover(new FileNotFoundException("Отсутствует основная SQLite.",Database),expectedWorld,
                requireMarkedBackup:true,allowLegacyFallback:true) is {} recovered)
            return recovered;
        int format=hasDatabase ? -1 : 0;
        bool legacyPair=hasDatabase && File.Exists(path);
        byte[]? companion=null;
        byte[] data;
        try
        {
            data=hasDatabase ? SqliteSnapshot.Read(Database,out format) : Payload(path);
        }
        catch(Exception ex) when(format==0 && legacyPair && Damaged(ex))
        {
            // A recognised pre-migration companion cannot overrule the primary JSON.
            // Keep the damaged database as an archive when publishing the verified import.
            Console.Error.WriteLine($"Повреждён вспомогательный снимок {Database}. Проверяем исходный JSON. {ex.Message}");
            data=Payload(path);
            legacyPair=false;
        }
        catch(Exception ex) when(Damaged(ex) || ex is FileNotFoundException)
        {
            return Recover(ex,expectedWorld,requireMarkedBackup:format<0 && legacyPair)!;
        }
        if(format==0 && legacyPair)
        {
            companion=data;
            data=Payload(path);
        }
        if(format is not (0 or 203))throw new InvalidDataException($"Неизвестный формат SQLite {format}.");
        if(format==203)
        {
            World current;
            try {current=Restore(Decode(data),import:true);}
            catch(Exception ex) when(Damaged(ex)){return Recover(ex,expectedWorld)!;}
            RequireIdentity(current,expectedWorld);
            return current;
        }
        var input=Decode(data);
        RequireIdentity(input,expectedWorld);
        if(companion!=null && !companion.AsSpan().SequenceEqual(data))
        {
            using var old=JsonDocument.Parse(companion);
            if(old.RootElement.ValueKind!=JsonValueKind.Object ||
                !old.RootElement.TryGetProperty("worldId",out var id) || id.ValueKind!=JsonValueKind.String ||
                !id.TryGetGuid(out var companionId) || companionId!=input.WorldId)
                throw new InvalidDataException("Не совпадают идентификаторы JSON и старого снимка SQLite. Оба файла сохранены.");
        }
        bool upgrade=input.Version<World.CurrentVersion;
        var world=Restore(input);


        // Before 2.0.3 the JSON was authoritative, even with a valid companion database.
        if(File.Exists(path))
        {
            var legacy=path+".legacy-"+Guid.NewGuid().ToString("N")+".bak";
            File.Copy(path,legacy);
            if(!Payload(legacy).AsSpan().SequenceEqual(data))
                throw new IOException("Исходный мир изменился во время переноса.");
        }
        if(upgrade)data=JsonSerializer.SerializeToUtf8Bytes(world,Options);
        StoreSnapshot(data,importing:true);
        if(File.Exists(path) && SqliteSnapshot.IsDatabase(path))
        {
            var temp=Temp(path);
            WriteJson(temp,data);
            Publish(temp,path);
        }
        return world;
    }

    static World Decode(byte[] data)
    {
        using var doc=JsonDocument.Parse(data);
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("version",out var version) ||
            version.ValueKind!=JsonValueKind.Number || !version.TryGetInt32(out int number))
            throw new InvalidDataException("Отсутствует или неверна версия мира.");
        if(number==World.CurrentVersion)
        {
            if(!root.TryGetProperty("worldId",out var id) || id.ValueKind!=JsonValueKind.String ||
                !id.TryGetGuid(out var guid) || guid==Guid.Empty)
                throw new InvalidDataException("Отсутствует или неверен worldId.");
            bool campaign=root.TryGetProperty("rules",out var rules) && rules.ValueKind!=JsonValueKind.Null ||
                root.TryGetProperty("home",out var home) && home.ValueKind!=JsonValueKind.Null;
            if(campaign &&
                (!root.TryGetProperty("locker",out var locker) || locker.ValueKind!=JsonValueKind.Object))
                throw new InvalidDataException("Отсутствует хранилище кампании locker.");
        }
        return root.Deserialize<World>(Options) ?? throw new InvalidDataException("Пустой мир.");
    }

    static byte[] Payload(string file)=>SqliteSnapshot.IsDatabase(file) ? SqliteSnapshot.Read(file) : File.ReadAllBytes(file);
    static bool Damaged(Exception ex)=>ex is InvalidDataException or JsonException or FormatException;
    static bool Matches(string file,byte[] data)
    {
        if(!File.Exists(file))return false;
        try{return data.AsSpan().SequenceEqual(SqliteSnapshot.Read(file));}
        catch(Exception ex) when(Damaged(ex)){return false;}
    }
    // Imports always use a different file. Never write an upgrade or a backup into the source folder.
    public World ImportCampaign(string source,int seed)
    {
        if(yardMode || File.Exists(path) || File.Exists(Database))throw new InvalidDataException("Слот уже занят. Выберите новый файл назначения.");
        var copy=JsonSerializer.Deserialize<World>(SqliteSnapshot.IsDatabase(source) ? SqliteSnapshot.Read(source) : File.ReadAllBytes(source),Options);
        if(copy==null || copy.Version is <7 or >World.CurrentVersion || copy.Yard is {Order:null} ||
            copy.Home!=null && (copy.Locker==null || copy.Version!=7))
            throw new InvalidDataException("Выберите сохранение двора или браузера 0.6 либо кампании 0.7.");
        var w=new WorldFile(path,copy.Yard!=null,seed).Restore(copy,import:true);
        if(w.Yard is {} shift)
        {
            var yard=w.Maps[Yard17.Id];
            w.Maps.Remove(yard.Id);
            yard.Id=Yard17.HomeId;
            w.Maps.Add(yard.Id,yard);
            w.Home=shift;w.Yard=null;
            foreach(var p in w.Players.Values){p.Zone=yard.Id;p.Stop();}
            w.NextMap=1;
            w.Maps.Add(-1,Sector.Range());
            foreach(string goal in new[]{"relay","drone","sorting"})w.CreateMission(goal);
        }
        Yard17.Attach(w,seed);
        if(!ValidBoard(w))throw new InvalidDataException("Не удалось перенести карту.");
        w.Locker?.Early.RestoreOrders();
        Salvage.CheckWorld(w);
        return w;
    }

    World Restore(World? w,bool import=false)
    {
        if(w!=null)
        {
            if(w.Version is <1 or >World.CurrentVersion)
                throw new InvalidDataException($"Несовместимая версия мира {w.Version}.");
            if(w.Maps==null || !w.Maps.ContainsKey(-1) && w.Yard==null)
                throw new InvalidDataException("Отсутствует обязательная карта мира.");
            if(w.SettlementLayoutHash!=SettlementTrial?.Hash || w.SettlementScenario!=SettlementTrial?.Scenario)
                throw new InvalidDataException("Settlement test world, layout or scenario does not match.");
            w.SettlementTrial=SettlementTrial;
        }
        bool Invalid(Part[] parts) => Armory.IsModern(parts) ? Armory.Validate(parts, w!.Research) != null : Workshop.Validate(parts) != null;
        if (w == null || w.Rules?.Valid()==false || !double.IsFinite(w.CalendarMinutes) || w.CalendarMinutes<0 || w.RuleHistory==null || w.Rules!=null && w.Home==null || w.Duty==null || !double.IsFinite(w.Duty.Position) || w.Duty.Position is <3.94 or >8.11 || w.ShiftTicks is < 0 or > 900000000000 || w.Version is < 1 or > World.CurrentVersion || Workshop.Validate(w.Bench) != null ||
            Armory.Validate(w.Rack, w.Research) != null ||
            (yardMode ? w.Home!=null || !Yard17.Valid(w,yardSeed) : w.Yard != null || !ValidBoard(w)) ||
            w.Maps.Values.Any(m=>m.RivalGear==null||Armory.Validate(m.RivalGear,w.Research)!=null) ||
            w.Players.Values.Any(p => p.Stance is <0 or >2 || !double.IsFinite(p.Perch) || p.Perch is <0 or >.79 || Workshop.Validate(p.Pack) != null ||
                !(w.Rules!=null && LoadoutDraft.Issued(p.Gear)) && (Invalid(p.Gear) || w.Version>=4 && !Armory.IsModern(p.Gear)) || p.Zone != 0 && !w.Maps.ContainsKey(p.Zone)) ||
            w.Library.Any(b => Invalid(b.Parts)))
            throw new InvalidDataException("Сохранение несовместимо или повреждено. Исходный файл оставлен на месте.");
        if (yardMode && w.Yard!.Order==null)
        {
            string backup=path+".yard05.bak";
            if(!import && !File.Exists(backup)) File.Copy(path,backup);
            Yard17.UpgradeInspection(w);
        }
        if (w.Version == 1)
        {
            // Existing expeditions predate rare samples. Never reroll their layout or progress.
            foreach (var m in w.Maps.Values.Where(m => m.Id > 0 && !m.Complete && !m.Drops.Any(d => d.Id == 50)))
            {
                var room = m.Targets.First();
                double x = room.HomeX + 3, z = room.HomeZ - 3;
                if (!Physics.Clear(m, x, z)) z = room.HomeZ + 3;
                m.Drops.Add(new(50, x, z, 0, m.Goal == "relay" ? "arc" : "stasis"));
            }
        }
        if (!import && w.Version < World.CurrentVersion)
        {
            string backup = path + $".v{w.Version}.bak";
            if (!File.Exists(backup)) File.Copy(path, backup);
        }
        Economy.Restore(w);
        if (w.Version < 4)
        {
            // A legacy free-form loadout is now a pack. Always carry a separate armory item.
            foreach (var p in w.Players.Values)
            {
                if (!Armory.IsModern(p.Gear))
                {
                    p.Pack = p.Gear;
                    p.Gear = Armory.Starter();
                }
                p.Kit = Workshop.Describe(p.Pack);
                p.Stats = Armory.Describe(p.Gear);
                p.Repairs = p.MaxRepairs;
                p.Shield = Math.Min(p.Shield, p.MaxShield);
                p.Energy = Math.Min(p.Energy, p.MaxEnergy);
            }
        }
        if (w.Version < 5) w.CreateMission("sorting");
        if (w.Version < 6)
        {
            // In-progress and accepted missions remain on their original floor plan, including offline crews.
            foreach (var m in w.Maps.Values.Where(m=>m.Id>0 && m.District==null && m.Time==0 && m.Count==0 &&
                !m.Supported && m.Lines.All(l=>l.Revisions.All(r=>r==0)) &&
                  !w.Players.Values.Any(p=>p.Zone==m.Id || p.Accepted.Contains(m.Id))).ToArray())
                w.Maps[m.Id]=Sector.Generate(m.Id,m.Goal,m.Seed);
            w.Version=6;
        }
        if (w.Version<7)
        {
            foreach(var m in w.Maps.Values.Where(m=>m.Id>0))
            {
                Outing.Prepare(m);
                foreach(var t in m.Targets.Where(t=>t.Kind=="drone"))t.Rival??=new();
                if(w.Players.Values.FirstOrDefault(p=>p.Zone==m.Id) is {} first)m.EquipRivals(first.Gear);
            }
            w.Version=7;
        }
        foreach(var m in w.Maps.Values)
            if(m.Outing is {} op && (op.Panel==null || op.Exit==null || op.Stops is not {Length:>0} || op.Stops.Any(s=>s==null)))
                throw new InvalidDataException("Сохранение маршрута повреждено.");
        // Before v9 all medical supplies in a field pack expired on return.
        if(w.Version<9)
            foreach(var member in w.Players.Values)
                if(member.Grid is {} pack)
                    for(int i=0;i<pack.Items.Count;i++)
                        if(pack.Items[i] is {Key:"aid"} aid)pack.Items[i]=aid with {Issued=true};
        LoadoutDraft.Restore(w);
        FieldPacks.Restore(w);
        if(w.Version<19 && w.Locker!=null)FieldSupply.RestoreCapacity(w);
        w.Locker?.Early.RestoreOrders();
        Salvage.CheckWorld(w);
        if(w.Rules!=null)
        {
            // Older packs didn't track the origin of gear that could only be
            // equipped at home. They still require extraction for found gear.
            if(w.Version<17)
                foreach(var member in w.Players.Values)
                    if(member.Grid is {} bag)
                        for(int i=0;i<bag.Items.Count;i++)
                            if(!bag.Items[i].Brought)bag.Items[i]=Salvage.FromField(bag.Items[i]);
            foreach(var p in w.Players.Values)
                if(p.Relations!=null)UnifiedTrade.Restore(w,p);
            DistrictJobs.Migrate(w);
            Yard17.PrepareHub(w.Maps[w.YardId]);
            foreach(var m in w.Maps.Values)
            {
                if(m.Outing!=null)m.Outing.AirService=true;
                if(w.Version<17)Salvage.ClearApproach(m);
            }
        }
        foreach(var map in w.Maps.Values)
            foreach(var actor in map.Targets)
                if(actor.Rival is {Team:>0} rival)
                {
                    if(rival.PersistentId==Guid.Empty)rival.PersistentId=Guid.NewGuid();
                    rival.InitializeMind(map,actor);
                }
        w.Version=World.CurrentVersion;
        return w;
    }

    public void Write(World world,bool replace=true)
    {
        if(world.SettlementLayoutHash!=SettlementTrial?.Hash || world.SettlementScenario!=SettlementTrial?.Scenario)
            throw new InvalidDataException("Settlement test world, layout or scenario does not match.");
        if(!replace && (File.Exists(path) || File.Exists(Database)))throw new IOException("Слот уже занят.");
        var data=JsonSerializer.SerializeToUtf8Bytes(world,Options);
        var temp=Temp(path);
        bool exists=File.Exists(path);
        bool legacy=exists && SqliteSnapshot.IsDatabase(path);
        string? previous=exists ? (legacy ? path+".legacy-"+Guid.NewGuid().ToString("N")+".bak" : Temp(path)) : null;
        bool published=false;
        try
        {
            WriteJson(temp,data);
            StoreSnapshot(data,()=>{
                if(!replace || !exists)File.Move(temp,path,false);
                else File.Replace(temp,path,previous);
                published=true;
            });
        }
        catch
        {
            // SQLite publication failed after JSON was installed. Its old snapshot
            // is still live. Restore the matching JSON before reporting failure.
            if(published)
            {
                if(previous==null)File.Delete(path);
                else File.Replace(previous,path,null);
            }
            throw;
        }
        finally{File.Delete(temp);}
        if(previous!=null && !legacy)File.Delete(previous);
        PlanBackup(world,data);
    }
    static void WriteJson(string temp,byte[] data)
    {
        using var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(data);
        stream.Flush(true);
    }

    void StoreSnapshot(byte[] data,Action? publishJson=null,bool importing=false)
    {
        if(backupCount<1 || backupInterval<TimeSpan.Zero)throw new ArgumentOutOfRangeException();
        var temp=Temp(Database);
        try
        {
            SqliteSnapshot.Create(temp,data);
            string? archive=null;
            if(importing && File.Exists(Database))
                archive=Database+".legacy-"+Guid.NewGuid().ToString("N")+".bak";
            else if(backupInterval==TimeSpan.Zero && File.Exists(Database))
            {
                try
                {
                    var previous=SqliteSnapshot.Read(Database);
                    var copies=VerifiedCopies(Decode(previous).WorldId)
                        .Select(c=>(c.Path,c.World.ShiftTicks)).OrderBy(c=>c.ShiftTicks).ToArray();
                    var copy=Temp(Database);
                    File.Copy(Database,copy);
                    if(!Matches(copy,previous))throw new IOException("Ошибка проверки резервной копии.");
                    var target=copies.Length>=backupCount ? copies[0].Path : path+".snapshot-"+Guid.NewGuid().ToString("N")+".bak";
                    Publish(copy,target);
                }
                catch(Exception ex) when(Damaged(ex)){archive=Temp(Database+".damaged");}
            }
            else if(!importing && !File.Exists(Database) && File.Exists(path))
            {
                var legacy=path+".legacy-"+Guid.NewGuid().ToString("N")+".bak";
                File.Copy(path,legacy);
                if(!File.ReadAllBytes(legacy).AsSpan().SequenceEqual(File.ReadAllBytes(path)))
                    throw new IOException("Ошибка проверки исходной копии.");
            }
            publishJson?.Invoke();
            PublicationProbe?.Invoke(false);
            Publish(temp,Database,archive);
            PublicationProbe?.Invoke(true);
        }
        finally{File.Delete(temp);}
    }
    IEnumerable<string> Backups()=>!Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(path))) ? [] : Directory.EnumerateFiles(Path.GetDirectoryName(Path.GetFullPath(path))!,
        Path.GetFileName(path)+".snapshot-*.bak");
}

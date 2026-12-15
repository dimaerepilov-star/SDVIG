using System.Text.Json;

namespace Sdvig;

public class WorldFile(string path, bool yardMode = false, int yardSeed = Yard17.East)
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { IgnoreReadOnlyProperties = true };

    static bool ValidBoard(World w)
    {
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

    public World Read()
    {
        if (!File.Exists(path)) return yardMode ? Yard17.Create(yardSeed) : World.New();
        return Restore(JsonSerializer.Deserialize<World>(File.ReadAllBytes(path),Options));
    }

    // Imports always use a different file. Never write an upgrade or a backup into the source folder.
    public World ImportCampaign(string source,int seed)
    {
        if(yardMode || File.Exists(path))throw new InvalidDataException("Слот уже занят. Выберите новый файл назначения.");
        var copy=JsonSerializer.Deserialize<World>(File.ReadAllBytes(source),Options);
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
        Salvage.CheckWorld(w);
        return w;
    }

    World Restore(World? w,bool import=false)
    {
        bool Invalid(Part[] parts) => Armory.IsModern(parts) ? Armory.Validate(parts, w!.Research) != null : Workshop.Validate(parts) != null;
        if (w == null || w.Rules is {Difficulty:<0 or >2} || w.Rules!=null && w.Home==null || w.Duty==null || !double.IsFinite(w.Duty.Position) || w.Duty.Position is <3.94 or >8.11 || w.ShiftTicks is < 0 or > 900000000000 || w.Version is < 1 or > World.CurrentVersion || Workshop.Validate(w.Bench) != null ||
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
            if(!File.Exists(backup)) File.Copy(path,backup);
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
        w.Version=World.CurrentVersion;
        return w;
    }

    public void Write(World world,bool replace=true)
    {
        File.WriteAllBytes(path + ".tmp", JsonSerializer.SerializeToUtf8Bytes(world, Options));
        File.Move(path + ".tmp", path, replace);
    }
}

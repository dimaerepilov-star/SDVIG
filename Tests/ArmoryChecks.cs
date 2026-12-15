using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Sdvig;

static class ArmoryChecks
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static Part[] Fit(Part[] current, int slot, string key)
    {
        var option = Armory.Fit(current, [], slot, key);
        Check(option.Preview != null, $"Missing preview for {key}: {option.Reason}");
        var result = Armory.FromKeys(option.Preview!);
        Check(Armory.Validate(result, []) == null && option.Stats == Armory.Describe(result), "Invalid preview");
        return result;
    }

    static void Slots()
    {
        var original = Armory.Starter();
        var w = World.New();
        Check(Armory.Validate(original, []) == null && original.Length == 9, "Initial slots");
        foreach (var f in Armory.Options(w))
        {
            if (f.Reason != null)
            {
                Check(f.Key is "slow" or "chain" && f.Preview == null && f.Stats == null, "Incorrect initial lock");
                continue;
            }
            var parts = Armory.FromKeys(f.Preview!);
            Check(Armory.Validate(parts, []) == null && f.Stats == Armory.Describe(parts), "Mismatched preview");
        }
        Check(Armory.Validate([..original, original[2]], []) != null, "Duplicate slot");
        Check(Armory.Validate([..original.Skip(1)], []) != null, "Required slot missing");
        Check(Armory.Validate([original[0],null!], []) != null, "Empty node");
        Check(Armory.Validate([original[0] with { X = 1 }, ..original.Skip(1)], []) != null, "Invalid offset");
        Check(Armory.Validate([original[0] with { Kind = "unknown" }, ..original.Skip(1)], []) != null, "Unknown item");
        Check(Armory.Fit(original, [], 0, "mini").Reason != null && Armory.Fit(original, [], 1, "").Reason != null, "Wrong type");
        var noGlass = Fit(original, 3, "");
        Check(noGlass.All(p => p.Id != 7 && p.Id != 3), "Cleared parent kept child");
        Check(Armory.Fit(noGlass, [], 7, "sync").Reason != null, "Missing parent");
        Check(Fit(original, 3, "mini").All(p => p.Id != 7), "Parent swap kept incompatible child");
        var front = Fit(Fit(original, 5, "wave"), 1, "swift");
        Check(front.All(p => p.Id != 5 && p.Id != 6), "Two unseated slots");
        var heavy = Fit(original, 1, "range");
        Check(Armory.Fit(heavy, [], 0, "ks-d").Reason != null, "Mandatory part discarded");
        Check(Armory.Fit(Fit(original, 4, "double"), [], 6, "guard").Reason != null, "Conflict");
        Check(Armory.Fit(Fit(original, 6, "guard"), [], 4, "double").Reason != null, "Reverse conflict");
        var rare = Armory.Fit(original, ["arc"], 7, "chain");
        Check(rare.Stats?.Delay < Armory.Describe(original).Delay && Armory.Validate(Armory.FromKeys(rare.Preview!), []) != null, "Locked edit bypass");
        var slow = Armory.Fit(original, ["stasis"], 7, "slow");
        Check(slow.Stats?.Armor == Armory.Describe(original).Armor + 12 && Armory.Validate(Armory.FromKeys(slow.Preview!), ["stasis"]) == null, "Research");
        Check(original.SequenceEqual(Armory.Starter()), "Preview mutated rack");
    }

    static void Shared()
    {
        var w = World.New();
        var a = w.Connect("user-a");
        var b = w.Connect("user-b");
        var gear = b.Gear.ToArray();
        Check(Commands.Apply(w,a,new("fit", 0, 1, "ks-d", Modern:true)) == null, "Platform");
        Check(Commands.Apply(w,b,new("fit", 2, 1, "loop", Modern:true)) != null, "Stale edit");
        Check(Commands.Apply(w,b,new("range", Rev:1, Take:true, Modern:true)) != null && b.Zone == 0, "Stale take");
        Check(w.RackRevision == 2 && w.Revision == 1 && w.Bench.SequenceEqual(Workshop.Starter()), "Separate revisions");
        Check(Commands.Apply(w,a,new("save", Rev:2, Text:"Резерв", Modern:true)) == null, "Save");
        Check(Commands.Apply(w,b,new("load", 1, 1)) != null, "Wrong editor");
        Check(Commands.Apply(w,a,new("equip", Rev:2, Modern:true)) == null && a.Stats.Rays == 11, "Personal equip");
        Check(Commands.Apply(w,b,new("reset", Rev:2, Modern:true)) == null, "Revert");
        Check(w.Rack.SequenceEqual(gear) && b.Gear.SequenceEqual(gear) && a.Stats.Rays == 11, "Personal isolation");
        Check(Commands.Apply(w,b,new("load", 1, 3, Modern:true)) == null && w.Rack.SequenceEqual(a.Gear), "Load");
        Check(Commands.Apply(w,b,new("range", Rev:4, Take:true, Modern:true)) == null && b.Stats.Rays == 11, "Atomic take");
        Check(Commands.Apply(w,b,new("fit", 0, 4, "ks-m", Modern:true)) != null, "Edit in range");
        using var state = JsonDocument.Parse(Messages.State(w,b));
        Check(state.RootElement.GetProperty("fittings").ValueKind == JsonValueKind.Null, "Catalog sent to field");
    }

    static (World world, Player player) OnRange(string key, string tip="focus")
    {
        var world = World.New();
        var player = world.Connect("range-user");
        world.Rack = Fit(Fit(world.Rack, 0, key), 5, tip);
        world.Equip(player, true);
        world.Enter(player, world.Maps[-1]);
        world.Maps[-1].Targets.Clear();
        return (world, player);
    }

    static void Pattern()
    {
        const int n = 12000;
        var rng = new Random(710);
        int[] quadrants = new int[4];
        double sum = 0;
        for (int i=0; i<n; i++)
        {
            var point = Simulation.Scatter(rng) / Simulation.Spread;
            double radius2 = point.LengthSquared();
            Check(radius2 <= 1.00001 && radius2 > 0, "Outside reticle");
            sum += radius2;
            quadrants[(point.X > 0 ? 2 : 0)+(point.Y > 0 ? 1 : 0)]++;
        }
        Check(quadrants.All(q => q is > 2800 and < 3200) && Math.Abs(sum/n-.5)<.013, "Directional or radial bias");

        var (w,p) = OnRange("ks-d");
        var seen = new HashSet<(int x, int y)>();
        for (int i=0; i<10; i++)
        {
            p.Input(new(Fire:true,Zone:-1));
            for (int j=0; j<120 && w.Beams.Count==0; j++)
            {
                p.Input(new(Fire:true,Zone:-1));
                Simulation.Tick(w);
            }
            Check(w.Beams.Count==11 && p.Shots==(i+1)*11, "Shotgun volley size");
            Check(w.Beams.Select(b=>(b.Beam.X,b.Beam.Y,b.Beam.Z)).Distinct().Count()==1,"Multiple pellet origins");
            foreach (var (_,shot) in w.Beams)
            {
                double x=(shot.Tx-p.X)/(p.Z-shot.Tz), y=(shot.Ty-Physics.Eye)/(p.Z-shot.Tz);
                Check(x*x+y*y <= Simulation.Spread*Simulation.Spread+.00001, "Server spread exceeds reticle");
                seen.Add(((int)Math.Round(x*1000),(int)Math.Round(y*1000)));
            }
            w.Beams.Clear();
        }
        Check(seen.Count>80 && seen.Select(t=>t.y).Distinct().Count()>40, "Repeated horizontal fan");
        using var scene = JsonDocument.Parse(Messages.Scene(w.Maps[-1],p));
        Check(scene.RootElement.GetProperty("spread").GetSingle()==Simulation.Spread, "Reticle radius");
    }

    static void Origin()
    {
        foreach (var (key,tip) in new[]{("ks-m","focus"),("ks-k",""),("ks-m","wave"),("ks-k","vortex")})
        {
            var (w,p)=OnRange(key,tip);
            const double yaw=.18, pitch=.106;
            p.Input(new(Yaw:yaw,Pitch:pitch,Fire:true,Zone:-1));
            Simulation.Tick(w);
            var shot = w.Beams.Single().Beam;
            var forward = new Vector3((float)(Math.Sin(yaw)*Math.Cos(pitch)),(float)Math.Sin(pitch),(float)(-Math.Cos(yaw)*Math.Cos(pitch)));
            var eye=new Vector3((float)p.X,(float)Physics.Eye,(float)p.Z);
            var right=Vector3.Normalize(Vector3.Cross(forward,Vector3.UnitY));
            var expected=eye+right*.25f-Vector3.Cross(right,forward)*.28f+forward*(.48f+.14f*(float)p.Stats.Model!.Tip);
            var start=new Vector3((float)shot.X,(float)shot.Y,(float)shot.Z);
            var end=new Vector3((float)shot.Tx,(float)shot.Ty,(float)shot.Tz);
            Check(Vector3.Distance(start,expected)<.00001, "Model tip");
            Check(Vector3.Distance(Vector3.Normalize(end-eye),forward)<.00001, "Carbine aim drift");
            Check(Vector3.Distance(eye+forward*p.AimDepth,end)<.0001, "Rendered focus vs carbine endpoint");
            using var scene = JsonDocument.Parse(Messages.Scene(w.Maps[-1],p));
            Check(scene.RootElement.GetProperty("spread").GetDouble()==0, "Carbine spread");
        }
        var (near,person)=OnRange("ks-m");
        near.Maps[-1].Blocks.Add(new(person.X,person.Z-.69,2,.12,3));
        near.Maps[-1].Targets.Add(Target.At(4,"plate",person.X,person.Z-3,90));
        person.Input(new(Fire:true,Zone:-1));
        Simulation.Tick(near);
        var blocked=near.Beams.Single().Beam;
        Check(!blocked.Hit && blocked.Z==blocked.Tz && blocked.Z>person.Z-.7 && person.Hits==0, "Near wall leak");
        Check(person.AimDepth>0 && person.AimDepth<person.Stats.Model!.Depth,"Blocked reticle depth");
        var (range,shooter)=OnRange("ks-d");
        var targets=range.Maps[-1].Targets;
        targets.Add(Target.At(2,"plate",shooter.X,shooter.Z-4,90));
        Simulation.Tick(range);
        float aim=shooter.AimDepth;
        Check(aim>3 && aim<4 && range.Beams.Count==0,"Aim at rest");
        shooter.Input(new(Fire:true,Zone:-1));
        Simulation.Tick(range);
        Check(shooter.AimDepth==aim,"Scatter changed model orientation");
        targets.Clear();
        Simulation.Tick(range);
        Check(shooter.AimDepth>aim,"Focus did not follow new depth");
    }

    static void Balance()
    {
        var (w,p) = OnRange("ks-d");
        var expected = new[]{0,5,10,15,20,25,29,34,39,44,49,54};
        Check(p.Stats.VolleyDamage==54 && Math.Abs(p.Stats.Power-54d/11)<.00001, "Default pellet budget");
        Check(Enumerable.Range(0,12).Select(p.Stats.DamageForHits).SequenceEqual(expected), "Partial hit rounding");
        // At a 50% chance per pellet every hit mask is equally likely. Compare all masks, without simulation noise.
        var oldRolls=Enumerable.Range(0,1<<3).Select(mask=>18*BitOperations.PopCount((uint)mask)).ToArray();
        var rolls=Enumerable.Range(0,1<<11).Select(mask=>p.Stats.DamageForHits(BitOperations.PopCount((uint)mask))).ToArray();
        static double Deviation(int[] rolls) => Math.Sqrt(rolls.Average(v=>Math.Pow(v-27,2)));
        Check(rolls.Average()==oldRolls.Average() && rolls.Average()==27 && Deviation(rolls)<Deviation(oldRolls),
            "Expected damage changed or spread increased");
        Console.WriteLine($"      Half-hit model: mean 27, standard deviation {Deviation(oldRolls):F2} -> {Deviation(rolls):F2}");
        var map=w.Maps[-1];
        map.Targets.Add(Target.At(0,"plate",p.X,p.Z-3,54));
        map.Targets.Add(Target.At(2,"plate",p.X,p.Z-5,90));
        p.Input(new(Fire:true,Zone:-1));
        Simulation.Tick(w);
        Check(p.Hits==11 && p.LastRangeHits==11 && p.Score==1 && map.Targets[0].Hp==0 && map.Targets[1].Hp==90, "One snapshot per volley");
        foreach (var (tip,damage) in new[]{("",42),("vortex",42),("focus",54),("wave",66)})
        {
            var (group,user) = OnRange("ks-d",tip);
            group.Research.Add("arc");
            group.Rack = Armory.FromKeys(Armory.Fit(group.Rack,group.Research,7,"chain").Preview!);
            group.Equip(user,true);
            var targets=group.Maps[-1].Targets;
            targets.Add(Target.At(0,"plate",user.X,user.Z-3,200));
            targets.Add(Target.At(2,"plate",user.X+2,user.Z-3,200));
            user.Input(new(Fire:true,Zone:-1));
            Simulation.Tick(group);
            Check(user.Stats.VolleyDamage==damage && targets[0].Hp==200-damage, $"Damage for {tip}");
            Check(targets[1].Hp==200 && group.Beams.Count==11, "Unrelated target hit");
        }
        var modified=Armory.Describe(Fit(w.Rack,3,"horizon"));
        Check(modified.VolleyDamage==63 && modified.DamageForHits(11)==63, "Power module scaled with pellet count");
        var carbine=Armory.Describe(Armory.Starter());
        Check(carbine.VolleyDamage==30 && carbine.DamageForHits(1)==30 && carbine.Rays==1, "Carbine changed");
    }

    static void Reload()
    {
        var (w,p)=OnRange("ks-d");
        Check(Commands.Apply(w,p,new("reload",Id:-1))==null && p.Reload==0, "Reload full");
        p.Input(new(Fire:true,Zone:-1));
        Simulation.Tick(w);
        Check(p.Ammo==p.MaxAmmo-1 && p.Shots==11, "One round per volley");
        Check(Commands.Apply(w,p,new("reload",Id:42))!=null && p.Reload==0, "Stale reload");
        Check(Commands.Apply(w,p,new("reload",Id:-1))==null && p.Reload==p.ReloadTime, "Manual reload");
        for (int i=0;i<18;i++)
        {
            p.Input(new(Fire:true,Zone:-1));
            Simulation.Tick(w);
        }
        var remaining=p.Reload;
        Commands.Apply(w,p,new("reload",Id:-1));
        Check(remaining==p.Reload && remaining>0 && p.Shots==11, "Repeated reload or shot during reload");
        p.Stop();
        for (int i=0;i<90;i++) Simulation.Tick(w);
        Check(p.Reload==0 && p.Ammo==p.MaxAmmo, "Manual reload never finished");
        for (int i=0;i<200 && p.Reload==0;i++)
        {
            p.Input(new(Fire:true,Zone:-1));
            Simulation.Tick(w);
        }
        Check(p.Ammo==0 && p.Reload>0 && p.Shots==(1+p.MaxAmmo)*11, "Empty magazine");
        p.Stop();
        for (int i=0;i<90;i++) Simulation.Tick(w);
        Check(p.Ammo==p.MaxAmmo && p.Reload==0, "Automatic reload never finished");
    }

    static void Migrate()
    {
        string path=Path.Combine(Path.GetTempPath(), $"sdvig-v2-{Guid.NewGuid():N}.json");
        try
        {
            var storage=new WorldFile(path);
            var original=World.New();
            original.Version=2;
            original.Maps.Remove(3);
            original.NextMap=3;
            original.Bench[1]=original.Bench[1] with { Turn=15 };
            var pilot=original.Connect("profile-a");
            pilot.Gear=original.Bench.ToArray(); // v2 stored the free-form layout in the only gear slot.
            Commands.Apply(original,pilot,new("save",Rev:1,Text:"Старый"));
            storage.Write(original);
            var v2=JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            v2.Remove("rack");
            v2.Remove("rackRevision");
            v2["players"]!["profile-a"]!.AsObject().Remove("reload");
            v2["players"]!["profile-a"]!.AsObject().Remove("pack");
            var snapshot=v2.ToJsonString();
            File.WriteAllText(path,snapshot);
            var current=storage.Read();
            Check(current.Version==World.CurrentVersion && File.ReadAllText(path+".v2.bak")==snapshot, "Missing backup");
            Check(current.Bench.SequenceEqual(original.Bench) && current.Library.Single().Parts.SequenceEqual(original.Bench), "Lost blueprint");
            Check(current.Connect("profile-a").Pack.SequenceEqual(original.Bench), "Replaced carried item");
            Check(current.Rack.SequenceEqual(Armory.Starter()), "Missing rack");
            var b=current.Connect("profile-b");
            Commands.Apply(current,b,new("fit",0,1,"ks-d",Modern:true));
            Commands.Apply(current,b,new("save",Rev:2,Text:"Новый",Modern:true));
            Commands.Apply(current,b,new("range",Rev:2,Take:true,Modern:true));
            b.Input(new(Fire:true,Zone:-1));Simulation.Tick(current);
            Commands.Apply(current,b,new("reload",Id:-1));
            storage.Write(current);
            var restored=storage.Read();
            var back=restored.Connect("profile-b");
            Check(restored.Library.Count==2 && restored.Rack.SequenceEqual(back.Gear)
                && restored.Library[0].Parts.SequenceEqual(back.Gear) && restored.RackRevision==2, "Lost modern design");
            Check(back.Zone==-1 && back.Reload>0 && back.Ammo==6 && back.Stats.Model!.Shotgun, "Interrupted reload");
            Check(restored.Connect("profile-a").Gear.SequenceEqual(Armory.Starter()) && restored.Connect("profile-a").Pack.SequenceEqual(original.Bench) && File.ReadAllText(path+".v2.bak")==snapshot, "Replaced old profile");
        }
        finally
        {
            File.Delete(path);
            File.Delete(path+".v2.bak");
        }
    }

    public static void Test()
    {
        Slots();Console.WriteLine("PASS  Slot dependencies, compatibility, conflicts, stats and research");
        Shared();Console.WriteLine("PASS  Independent rack versions, shared presets and private gear");
        Pattern();Console.WriteLine("PASS  12,000 disk samples and 10 eleven-pellet server volleys");
        Origin();Console.WriteLine("PASS  Model endpoints, crosshair convergence, carbine precision and near walls");
        Balance();Console.WriteLine("PASS  Shotgun damage for 0-11 hits, attachments, no chain damage, single score and no double hit");
        Reload();Console.WriteLine("PASS  Manual and automatic reload, one round per volley, stale input");
        Migrate();Console.WriteLine("PASS  v2 backup, mixed v4 library, carried designs and resuming reload");
    }
}

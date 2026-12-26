using Sdvig;
using System.Text.Json;

var folder = Path.GetFullPath(args[0]);
if (args.Length == 2 && args[1] == "verify")
{
    foreach (var path in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories)
                 .Where(p => Path.GetFileName(p) is "world.json" or "world-17005.json" or "third.json"))
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var json = doc.RootElement;
        var id = json.GetProperty("worldId").GetGuid();
        var count = json.GetProperty("players").EnumerateObject().Count();
        var expected = path.Contains("ui02-root-ok") ? 1 : 0;
        if (count != expected) throw new Exception($"Unexpected actor count {count} in {path}");
        if (expected == 1)
        {
            var saved = new WorldFile(path).Read(id);
            if (saved.Rules != new ExpeditionRules(1,true) || saved.Players.Count != 1)
                throw new Exception("Legacy rules or actors changed");
        }
        Console.WriteLine($"PASS {Path.GetRelativePath(folder,path)} actors={count}");
    }
    return;
}
void Write(string path, int seed)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    if (File.Exists(path) || File.Exists(path+".sqlite")) throw new Exception("Use fresh folder");
    var world = World.New();
    world.Rules = new(1,true);
    Yard17.Attach(world,seed);
    DistrictJobs.Migrate(world);
    new WorldFile(path).Write(world,false);
}
foreach (string mode in new[]{"ok","mismatch","busy"})
{
    var dir = Path.Combine(folder,"ui02-root-"+mode,"TestData");
    foreach (int seed in new[]{17002,17005})
    {
        var path = Path.Combine(dir,seed==17002?"world.json":"world-17005.json");
        Write(path,seed);
        if (mode=="ok") continue;
        var wrong = Path.Combine(folder,"sources",mode+seed+".json");
        Write(wrong,seed);
        File.Copy(wrong+".sqlite",path+".sqlite",true);
    }
}
Write(Path.Combine(folder,"third.json"),17002);

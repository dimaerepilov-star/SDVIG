using Sdvig;
using Sdvig.Yard;
using static Sdvig.Yard.SettlementLab;

internal static class SettlementChecks
{
    static void Check(bool ok,string error)
    {
        if(!ok)throw new InvalidDataException(error);
    }

    static void Invalid(Action<Point[]> mutate,string field)
    {
        var points=Create();
        mutate(points);
        try { Validate(points); }
        catch(InvalidDataException e) when(e.Message.Contains(field)){return;}
        throw new Exception("Invalid lab accepted: "+field);
    }

    public static void CheckLayout(string file)
    {
        using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(file));
        var root=doc.RootElement;
        if(root.ValueKind==System.Text.Json.JsonValueKind.Object)root=root.GetProperty("points");
        var points=root.EnumerateArray().Select(p=>new Point(
            p.GetProperty("id").GetString()!,p.GetProperty("kind").GetString()!,
            p.GetProperty("x").GetInt32(),p.GetProperty("z").GetInt32(),
            p.GetProperty("via").GetString()!)).ToArray();
        BuildScene(points);
        Console.WriteLine($"PASS {points.Length} points, reachable entrances and exits");
    }

    static void CheckGrid()
    {
        Invalid(p=>p[1].id=p[0].id,"id");
        Invalid(p=>p[3].via="absent","yard via");
        Invalid(p=>p[1].via=p[3].id,"lane via");
        Invalid(p=>p[2].x=Size,"house x/z");
        Invalid(p=>p[2].x=p[1].x,"overlap");
        Invalid(p=>p[7].z=230,"distance");
        Invalid(p=>p[2].x=4,"house footprint");
        Invalid(p=>{p[2].x=84;p[2].z=129;},"footprint overlap");
        Invalid(p=>p[2].kind="typo","kind");
        Check(DistrictGrid.Count(250)==4 && DistrictGrid.Count(257)==5 &&
              DistrictGrid.Count(256)==4 && DistrictGrid.Span(192,250)==58,"grid span");
        for(int v=0;v<=Size;v++)
        {
            int start=DistrictGrid.Index(v,4)*DistrictGrid.Step;
            int end=start+DistrictGrid.Span(start,Size);
            Check(start<=v && (v<end || v==Size && end==Size) && end<=Size,"edge");
        }

    }

    static Sector BuildScene(Point[] points)
    {
        Validate(points);
        var start=points.Single(p=>p.kind=="start");
        // Separate test sector, never entered into the campaign route catalogue.
        var scene=new Sector{Id=1,Region=3,Goal="region",Seed=Seed,Width=Size,Depth=Size,
            StartX=start.x,StartZ=start.z};
        // Simple footprints with open doorways, independent of decorative meshes.
        foreach(var door in points.Where(p=>p.kind=="door"))
        {
            foreach(int side in new[]{-1,1})
            {
                scene.Blocks.Add(new(door.x+side*9,door.z-9,.4,18,4));
                scene.Blocks.Add(new(door.x+side*5.5,door.z,7,.4,4));
            }
            scene.Blocks.Add(new(door.x,door.z-18,18,.4,4));
            Check(!Physics.Clear(scene,door.x+9,door.z-9),door.id+" wall");
        }
        var path=new List<Waypoint>();
        Check(scene.Paths.Free(new(start.x,start.z)),start.id+" blocked");
        foreach(var p in points.Where(p=>p!=start))
        {
            var from=points.Single(q=>q.id==p.via);
            path.Clear();
            Check(Physics.Clear(scene,p.x,p.z) &&
                scene.Paths.Plan(new(from.x,from.z),new(p.x,p.z),path,12500),p.id+" path");
        }
        return scene;
    }

    public static void Run()
    {
        var dir=Directory.CreateDirectory(Path.Combine("artifacts","Lab2000",Name)).FullName;
        var points=Create();
        CheckGrid();
        var scene=BuildScene(points);
        File.WriteAllText(Path.Combine(dir,"server.csv"),Manifest(points));
        ErrandChecks.CheckScenario(dir,scene,points);
        CheckLayout(Path.Combine(dir,"simulation.json"));
        var trace=new List<string>{"time,id,observation,notice,morale,intent,previous,reason"};
        PatrolChecks.Awareness(trace.Add);
        var repeat=new List<string>();
        PatrolChecks.Awareness(repeat.Add);
        Check(trace.Skip(1).SequenceEqual(repeat),"non-repeatable trace");
        File.WriteAllLines(Path.Combine(dir,"decisions.csv"),trace);

        var (world,map,a)=DeliveryChecks.Region(3,Seed,1);
        Check(a.Grid!.Add(world.Locker!,"lamp",1)==1,"fixture");
        a.Grid.Sync(a);
        var item=a.Grid.Items.Single(i=>i.Key=="lamp");
        var gate=Routes.Crossings(map.Region).First();
        a.X=gate.X;a.Z=gate.Z;a.Y=0;
        Check(Routes.Cross(world,a,map,gate.Id)==null && a.Zone!=map.Id,"cross");
        int zone=a.Zone;
        var save=new WorldFile(Path.Combine(dir,"fixture.json"));
        save.Write(world);
        var restored=save.Read();
        var owner=restored.Players["a"];
        var copy=owner.Grid!.Items.Single(i=>i.Id==item.Id);
        Check(owner.Zone==zone && copy==item,"ownership after crossing and reload");
        File.WriteAllText(Path.Combine(dir,"ownership.json"),System.Text.Json.JsonSerializer.Serialize(
            new {person="a",from=map.Region,region=restored.Maps[zone].Region,copy.Id,copy.Key,copy.Qty,copy.Integrity,copy.Loaded}));
        Console.WriteLine($"PASS {Name}: {points.Length} points, 9 invalid plans, grid, {repeat.Count} transitions, item {item.Id}");
    }
}

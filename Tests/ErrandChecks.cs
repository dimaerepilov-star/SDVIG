using Sdvig;
using System.Text.Json;
using System.Text.Json.Serialization;
using static Sdvig.Yard.SettlementLab;

internal static class ErrandChecks
{
    static void Check(bool value,string issue)
    {
        if(!value)throw new InvalidDataException(issue);
    }

    static readonly JsonSerializerOptions Json=new()
    {
        IncludeFields=true,Converters={new JsonStringEnumConverter()}
    };

    static (Run run,List<Choice> log,Backpack bag) Play(Sector scene,Point[] points)
    {
        var start=points.Single(p=>p.kind=="start");
        var flat=points.Single(p=>p.kind=="loot");
        var home=new Waypoint(start.x,start.z);
        var actor=Target.At(1,"drone",home.X,home.Z,100);
        scene.Targets=[actor];
        var box=new Cache{Id=1,X=flat.x,Z=flat.z,Discovered=2,Items=[new(10,"lamp"),new(11,"bandage",2)]};
        scene.Caches=[box];
        var bag=new Backpack();
        var board=new GroupBoard();
        var log=new List<Choice>();
        var plan=new Rival.Errand{Changed=log.Add};
        var frames=new List<Sample>();
        board.Observe(2,box,90);
        for(int tick=0;tick<9000;tick++)
        {
            scene.Time=tick*Simulation.Step;
            if(tick==120)board.Observe(2,box,9000);
            double stress=tick is >=210 and <230 ? 1 : .05;
            plan.Step(tick,scene,actor,Array.Empty<Player>(),board,bag,home,stress,.4);
            Check(scene.Paths.Free(Waypoint.At(actor)),"actor outside walkable area");
            if(tick%10==0 || plan.Finished)
                frames.Add(new Sample{tick=tick,x=(float)actor.X,z=(float)actor.Z,intent=plan.Goal.ToString()});
            if(plan.Finished)break;
        }
        Check(plan.Finished && plan.Collected && box.Items.Count==0 && bag.Total("lamp")==1,"incomplete trip");
        Check(log.Any(r=>r.Reason=="expired" && r.Source==null) &&
            log.Any(r=>r.Reason=="stress" && r.Previous==ErrandGoal.Collect) &&
            log.Last().Reason=="cargo","missing cancellation or return");
        Check(ActorActions.Use(bag,"bandage",11) && bag.Total("bandage")==1,"supply mismatch");
        var run=new Run{seed=Seed,points=points,samples=frames.ToArray()};
        ValidateRun(run);
        return (run,log,bag);
    }

    public static void CheckScenario(string dir,Sector scene,Point[] points)
    {
        var first=Play(scene,points);
        var second=Play(scene,points);
        string payload=JsonSerializer.Serialize(first.run,Json);
        Check(first.log.SequenceEqual(second.log) && payload==JsonSerializer.Serialize(second.run,Json),"replay drift");
        File.WriteAllText(Path.Combine(dir,"simulation.json"),payload);
        File.WriteAllLines(Path.Combine(dir,"choices.jsonl"),first.log.Select(c=>JsonSerializer.Serialize(c,Json)));

        // Compare both controllers at the same inventory boundary.
        var cache=new Cache{Kind="case",Items=[new(19,"bandage",2)]};
        var a=new Backpack();
        var b=new Backpack();
        int rev=cache.Revision;
        Check(ActorActions.Take(a,cache,rev,19,false,true)==ActorActions.Pickup.Missing,"hidden item");
        cache.Discovered=1;
        Check(ActorActions.Take(a,cache,rev,19,false,true)==ActorActions.Pickup.Taken,"single pickup");
        Check(ActorActions.Take(b,cache,rev,null,false,true)==ActorActions.Pickup.Missing && b.Used==0,"stale request");
        Check(ActorActions.Use(a,"bandage",19) && a.Total("bandage")==1,"use");
        Check(ActorActions.Use(a,"bandage",19) && !ActorActions.Use(a,"bandage",19),"repeated use");

        // The background copy only carries inventory, without the live scene.
        var item=first.bag.Items.Single(i=>i.Id==10);
        var snapshot=JsonSerializer.Serialize(first.bag,Json);
        var restored=JsonSerializer.Deserialize<Backpack>(snapshot,Json)!;
        Check(restored.Items.Single(i=>i.Id==item.Id)==item && restored.Total("bandage")==1,
            "item after background round trip");
        var loose=new Cache{Kind="left"};
        Check(ActorActions.DropOne(restored,loose,item.Id) &&
            !ActorActions.DropOne(restored,loose,item.Id) && restored.Items.All(i=>i.Id!=item.Id) &&
            loose.Items.Single()==item.Loose(),"drop ownership");
        var saved=JsonSerializer.Serialize(loose,Json);
        var reloaded=JsonSerializer.Deserialize<Cache>(saved,Json)!;
        Check(ActorActions.Take(b,reloaded,reloaded.Revision,item.Id,false,true)==ActorActions.Pickup.Taken
            && reloaded.Items.Count==0 && b.Items.Single().Id==item.Id,"recovery after reload");
        File.WriteAllText(Path.Combine(dir,"npc-item.json"),JsonSerializer.Serialize(
            new {before=item,after=b.Items.Single(),cacheRemaining=reloaded.Items.Count,
                npcRemaining=restored.Items.Select(i=>i.Id)},Json));
        Console.WriteLine($"PASS lab trip {first.run.samples.Length} frames, {first.log.Count} decisions, item {item.Id}");
    }
}

using System.Text.Json;
using Sdvig;

internal static class SettlementEvents
{
    sealed record Entry(int tick,string actor,string kind,string weapon,int magazine,int reserve);

    public static void Export()
    {
        var world=World.New();
        var map=world.Maps[2]=new Sector{Id=2,Width=40,Depth=40,StartX=16,StartZ=16,Required=1};
        var player=world.Connect("lab");
        world.Enter(player,map);
        player.Arriving=false;
        player.Gear[0]=player.Gear[0] with {Kind="compact"};
        var target=Target.At(1,"drone",player.X,player.Z-5,100);
        target.Outfit=player.Gear.ToArray();
        map.Targets=[target];
        var npc=target.Rival!;
        player.Stats=target.Appearance(map);
        player.Body=new Body();
        player.Grid=new Backpack();
        npc.Supplies=new Backpack();
        npc.Ammo=0;

        // Acquire the target before the common command. Both weapons start the
        // measured interval with two loaded rounds and three compatible spares.
        for(int i=0;i<45;i++)Simulation.Tick(world);
        npc.Ammo=2;
        player.Energy=2*Simulation.Cost;
        string family=player.Stats.Family;
        npc.Supplies.Items.Add(new Find(101,family,3));
        player.Grid.Items.Add(new Find(102,family,3));
        var events=new List<Entry>();
        int tick=0;
        world.WeaponEvent+=(actor,kind,weapon,magazine,reserve)=>
            events.Add(new(tick,actor,kind,weapon,magazine,reserve));
        for(tick=0;tick<240;tick++)
        {
            player.Input(new(Fire:true,Yaw:Math.PI,Zone:map.Id));
            Simulation.Tick(world);
        }
        var a=events.Where(e=>e.actor=="player").ToArray();
        var b=events.Where(e=>e.actor=="npc").Select(e=>e with {actor="player"});
        if(!a.SequenceEqual(b) || !a.Select(e=>(e.kind,e.magazine,e.reserve)).SequenceEqual(
            new[]{("shot",1,3),("shot",0,3),("reloadStart",0,3),("reloadEnd",3,0),
                ("shot",2,0),("shot",1,0),("shot",0,0)}) || a[3].tick<=a[2].tick)
            throw new InvalidDataException("Weapon event mismatch: "+JsonSerializer.Serialize(events));

        var dir=Directory.CreateDirectory(Path.Combine("artifacts","Lab201"));
        var path=Path.Combine(dir.FullName,"events.json");
        File.WriteAllText(path,JsonSerializer.Serialize(new{rate=(int)Math.Round(1/Simulation.Step),events},
            new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"PASS {events.Count} matched server events: {path}");
    }
}

using Sdvig;

internal static class MovingReloadChecks
{
    readonly record struct Notice(int Tick,string Kind,string Platform,int Magazine,int Reserve);

    public static void Run()
    {
        foreach(string platform in new[]{"ks-m","ks-k","ks-d","rubezh"})CheckPlatform(platform);
    }

    static void CheckPlatform(string platform)
    {
        var world=World.New();
        var map=world.Maps[2]=new Sector{Id=2,Width=48,Depth=48,StartX=20,StartZ=24,Required=1};
        var player=world.Connect("moving");
        world.Enter(player,map);
        var observer=world.Connect("observer");
        world.Enter(observer,map);
        observer.Arriving=false;
        observer.X=20;observer.Z=24;
        observer.Shield=100000;
        player.X=36;player.Z=32;
        player.Arriving=false;
        player.Gear[0]=player.Gear[0] with {Kind=platform};
        var target=Target.At(1,"drone",20,10,100);
        target.Outfit=player.Gear.ToArray();
        map.Targets=[target];
        var npc=target.Rival!;
        player.Stats=target.Appearance(map);
        player.Grid=new Backpack();
        player.Body=new Body();
        player.Energy=0;
        npc.Ammo=0;
        npc.Supplies=new Backpack();
        string family=player.Stats.Family;
        var playerLog=new List<Notice>();
        var npcLog=new List<Notice>();
        int tick=0;
        void Require(bool ok,string reason)
        {
            if(!ok)throw new Exception($"{platform}, tick {tick}: {reason}");
        }
        world.WeaponEvent+=(actor,kind,weapon,magazine,reserve)=>
            (actor=="npc"?npcLog:playerLog).Add(new(tick,kind,weapon,magazine,reserve));
        void Step(bool moving,bool firing=false)
        {
            tick++;
            player.Input(new(Right:moving?.2:0,Fire:firing,Yaw:Math.PI,Zone:2));
            Simulation.Tick(world);
            Require(player.Ammo==npc.Ammo && player.Reload==npc.Reload &&
                player.Grid.Total(family)==npc.Supplies.Total(family),$"ammo {player.Ammo}/{npc.Ammo}, reload {player.Reload}/{npc.Reload}, reserve {player.Grid.Total(family)}/{npc.Supplies.Total(family)}, down={player.Down}, hands={player.Body.Hands}, mode={npc.Mode}, shots={npc.Shots}");
            Require(playerLog.SequenceEqual(npcLog),"event order, tick or payload diverged");
        }
        void AddReserve(int count)
        {
            player.Grid.Items.Add(new Find(100+tick,family,count));
            npc.Supplies.Items.Add(new Find(200+tick,family,count));
        }

        double initialZ=target.Z,initialX=player.X;
        Step(true);
        Require(target.Z>initialZ && player.X!=initialX && playerLog.Count==0,"approach before reload");
        AddReserve(2);
        double stopped=target.Z;
        Step(true);
        Require(player.Reload>0 && target.Z==stopped && npc.Mode=="reload","NPC did not transition from pursuit to reload");
        double lastX=player.X;
        Step(false);
        Require(player.X==lastX && playerLog.Count==1,"player stop interrupted reload");
        int limit=tick+150;
        while(player.Reload>0 && tick<limit)
        {
            bool finishing=player.Reload<=Simulation.Step;
            lastX=player.X;
            Step(finishing);
            if(finishing)Require(player.X!=lastX && target.Z>stopped,"movement did not resume on completion");
        }
        Require(player.Ammo==2 && playerLog.Count==2,"first refill");

        // Approach within signalling distance. The player aims away from the NPC.
        observer.Z=target.Z+5;
        AddReserve(3);
        for(int i=0;i<80 && npc.Wind+Simulation.Step<.89;i++)Step(false);
        Require(npc.Wind>0 && playerLog.Count==2,"unexpected shots during acquisition");
        int loadedShots=0;
        limit=tick+240;
        while(loadedShots<5 && tick<limit)
        {
            bool ready=player.Reload<=Simulation.Step && player.Cooldown<=Simulation.Step+1e-9;
            bool fire=platform!="rubezh" || ready;
            lastX=player.X;
            bool moving=player.Reload==0 || player.Reload<=Simulation.Step;
            Step(moving,fire);
            if(playerLog.Any(e=>e.Tick==tick && e.Kind=="shot"))
            {
                Require(player.X!=lastX,"expected a moving shot");
                loadedShots++;
            }
        }
        var expected=new (string Kind,int Magazine,int Reserve)[]{
            ("reloadStart",0,2),("reloadEnd",2,0),("shot",1,3),("shot",0,3),
            ("reloadStart",0,3),("reloadEnd",3,0),("shot",2,0),("shot",1,0),("shot",0,0)};
        Require(playerLog.All(e=>e.Platform==platform) &&
            playerLog.Select(e=>(e.Kind,e.Magazine,e.Reserve)).SequenceEqual(expected),"incorrect event ledger");
        Require(playerLog[3].Tick==playerLog[4].Tick && playerLog[5].Tick==playerLog[6].Tick,
            "last shot or first post-reload shot slipped a tick");
        for(int i=0;i<12;i++)Step(i%2==0,true);
        Require(npc.Shots==5 && playerLog.Count==9,"empty reserve produced another event");
    }
}

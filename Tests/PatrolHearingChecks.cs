using Sdvig;

public static class PatrolHearingChecks
{
    static void Check(bool success,string message)
    {
        if(!success)throw new Exception(message);
    }

    public static void Run()
    {
        var world=World.New();Yard17.Attach(world,Yard17.East);world.Rules=new();
        var map=new Sector{Id=8,Width=80,Depth=60,Goal="region",Region=1,Patrols=[],Seed=202};
        world.Maps.Add(map.Id,map);
        Target Guard(int id,double x)
        {
            var t=Target.At(id,"drone",x,15,100);
            t.Rival!.Team=id;t.Timer=300;
            map.Targets.Add(t);
            map.Patrols!.Add(new Patrol{Id=id,Count=1,Until=300,Stops=[new(x,15),new(x,18)]});
            return t;
        }
        var caller=Guard(1,18).Rival!;
        var neighbor=Guard(2,31).Rival!;
        var distant=Guard(3,49).Rival!;
        var isolated=Guard(4,18);
        isolated.Z=26;map.Patrols![3].Stops=[new(18,26),new(18,28)];
        map.Blocks.Add(new Block(18,21.5,4,.5,4));
        map.Blocks.Add(new Block(14,18,1,35,4));
        var p=world.Connect("observer",true);p.Zone=map.Id;p.Arriving=false;
        p.X=10.35;p.Z=15.6;p.Energy=p.MaxEnergy;
        Simulation.Tick(world);
        Check(caller.Memory==0 && neighbor.Memory==0,"Silent player triggered alert");
        p.Tap=true;
        Simulation.Tick(world);
        Check(p.Shots>0 && caller.Memory>0 && caller.Reaction=="alarm" && neighbor.Heard==2 &&
            caller.Focus==0 && caller.Suspect==0 && neighbor.Focus==0 && neighbor.Suspect==0,"Missing anonymous call");
        var cue=new Waypoint(caller.LastX,caller.LastZ);
        Check(cue==new Waypoint(neighbor.LastX,neighbor.LastZ) && cue.Distance(new(p.X,p.Z))>2 &&
            distant.Memory==0 && isolated.Rival!.Memory==0,"Sound exposed position or propagated beyond caller");
        p.X=7;p.Z=21;
        for(int i=0;i<12;i++)Simulation.Tick(world);
        Check(new Waypoint(neighbor.LastX,neighbor.LastZ)==cue && neighbor.Focus==0 && caller.Focus==0,"Tracked unseen player");
        p.X=69;p.Z=45;
        for(int i=0;i<220;i++)Simulation.Tick(world);
        Check(caller.Memory==0 && neighbor.Memory==0 && neighbor.Heard==0 && distant.Memory==0,"Alarm echoed or did not expire");
        var observer=map.Targets[0];
        p.X=observer.X;p.Z=observer.Z+2;caller.Yaw=0;
        var shots=p.Shots;
        for(int i=0;i<60 && caller.Focus==0;i++)Simulation.Tick(world);
        Check(p.Shots==shots && caller.Focus==p.Id,"Personal sight did not confirm the player");
    }
}

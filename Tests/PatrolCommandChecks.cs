using System.Text.Json;
using Sdvig;

public static class PatrolCommandChecks
{
    static void Check(bool success,string message)
    {
        if(!success)throw new Exception(message);
    }

    static void Loss(string cause)
    {
        var world=World.New();
        var old=Target.At(0,"drone",9,9,100);
        var scout=Target.At(1,"drone",12,9,100);
        var veteran=Target.At(2,"drone",14,9,100);
        var team=new Patrol {Id=1,Count=3,Stops=[new(9,9),new(9,14)]};
        var map=new Sector {Id=3,Time=1,Targets=[old,scout,veteran],Patrols=[team]};
        var player=new Player {Id=8,Zone=3,X=12,Z=22};
        for(int i=0;i<3;i++)
        {
            var r=map.Targets[i].Rival!;
            r.Team=1;r.Place=i;r.Focus=r.Suspect=player.Id;
        }
        veteran.Origin=5;
        var wing=scout.Rival!;
        wing.Update(world,map,scout,[player]);
        Check(team.Commander==old.Id && wing.Flanking,"No initial command or flank");
        switch(cause)
        {
            case "death":old.Hp=0;break;
            case "surrender":old.Rival!.Surrendered=true;break;
            case "unconscious":old.Condition=new NpcBody {State=Body.Unconscious,Clock=2};break;
        }
        wing.Follow=1;
        wing.Update(world,map,scout,[player]);
        Check(team.Commander==null && !wing.Flanking && wing.Goal==Waypoint.At(scout) &&
            wing.Mode=="listen","Dependent flank survived leader loss");
        var copy=JsonSerializer.Deserialize<Patrol>(JsonSerializer.Serialize(team))!;
        map.Patrols![0]=copy;
        map.Time=copy.ElectionAt-.01;
        wing.Update(world,map,scout,[player]);
        Check(copy.Commander==null,"Skipped hesitation after reload");
        wing.Morale=veteran.Rival!.Morale=.2;
        map.Time=copy.ElectionAt+.01;
        wing.Update(world,map,scout,[player]);
        Check(copy.Commander==null && !wing.Flanking,"Unwilling group accepted command");
        wing.Morale=veteran.Rival.Morale=1;
        wing.Calm=0;wing.Follow=0;
        wing.Focus=wing.Suspect=player.Id;
        player.X=scout.X;player.Z=scout.Z+13;wing.Yaw=0;
        map.Time=copy.ElectionAt+.01;
        wing.Update(world,map,scout,[player]);
        for(int i=0;i<60 && !wing.Flanking;i++)
        {
            map.Time+=Simulation.Step;
            wing.Update(world,map,scout,[player]);
        }
        Check(copy.Commander==veteran.Id && wing.Flanking,$"Successor after {cause}: leader={copy.Commander}, wing={wing.Mode}, focus={wing.Focus}, notice={wing.Notice}, range={Physics.Distance(player.X,player.Z,scout.X,scout.Z)}, leader focus={veteran.Rival.Focus}");
        veteran.Rival.Reload=1;
        wing.Reload=1;
        wing.Update(world,map,scout,[player]);
        Check(!wing.Flanking && copy.Commander==veteran.Id,"Flank persisted without supporting fire");
    }

    public static void Run()
    {
        Loss("death");Loss("surrender");Loss("unconscious");
    }
}

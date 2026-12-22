using Sdvig;

public static class PatrolAidPostChecks
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception(message);
    }

    public static void Run()
    {
        var world=World.New();world.Rules=new();world.Locker=new();
        var patient=Target.At(0,"drone",9,10,100);
        var medic=Target.At(1,"drone",9,11.2,100);
        var guard=Target.At(2,"drone",12,10,100);
        var team=new Patrol{Id=1,Count=3,Until=300,Stops=[new(9,10),new(9,14)]};
        var wall=new Block(15,10,.5,3,2);
        var map=new Sector{Id=1,Time=2,Targets=[patient,medic,guard],Patrols=[team],Blocks=[wall]};
        for(int i=0;i<3;i++){map.Targets[i].Rival!.Team=1;map.Targets[i].Rival!.Place=i;}
        NpcBody.Strike(map,patient,18,3,false);
        var helper=medic.Rival!;
        void Step(params Player[] players)
        {
            map.Time+=Simulation.Step;
            foreach(var t in map.Targets)t.Rival!.Update(world,map,t,players);
        }
        var screen=new Block(10.6,10,.35,3,3);
        map.Blocks.Add(screen);
        Step();
        Check(helper.AidTarget==patient.Id && helper.AidGuard==null && helper.AidPost==null,"Guard assigned through a wall");
        map.Blocks.Remove(screen);
        Step();
        Check(helper.AidPost.HasValue && helper.AidGuard==guard.Id && guard.Rival!.Mode=="shift","No move to cover");
        var post=helper.AidPost!.Value;
        Check(post.X>12.5 && map.Paths.Free(post) && map.Paths.Clear(new(12,10),post) &&
            Physics.Wall(map,post.X,1.05,post.Z,1,0,0,2.1)<2.1 &&
            Physics.Wall(map,post.X,Physics.Eye,post.Z,patient.X-post.X,0,patient.Z-post.Z,1)>=.999,"Invalid cover geometry");
        for(int i=0;i<25 && guard.Rival!.Mode!="cover";i++)Step();
        Check(guard.Rival!.Mode=="cover" && Waypoint.At(guard).Distance(post)<=.18,"Did not reach cover");
        map.Blocks.Remove(wall);
        Step();
        Check(helper.AidPost==null && helper.AidGuard==guard.Id,"Removed cover retained");
        // New cover becomes available while the guard is watching from the open.
        map.Blocks.Add(wall);
        guard.X=12;guard.Z=10;
        Step();
        for(int i=0;i<55 && guard.Rival.Mode!="shift";i++)Step();
        Check(guard.Rival.Mode=="shift" && helper.AidPost.HasValue,"No second approach");
        var threat=new Player{Id=7,Zone=map.Id,X=guard.X,Z=guard.Z+1};
        guard.Rival.Update(world,map,guard,[threat]);
        Check(helper.AidPost==null && helper.AidGuard==null && helper.AidProgress==0 &&
            helper.Supplies!.Total("aid")==1,"Approach survived contact");
    }
}

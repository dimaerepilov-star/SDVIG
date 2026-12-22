using Sdvig;

public static class PatrolAidCoverChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    public static void Run()
    {
        var (world,map,player)=DeliveryChecks.Region(2);
        var team=map.Patrols![0];
        var squad=map.Targets.Where(t=>t.Rival?.Team==team.Id).OrderBy(t=>t.Rival!.Place).ToArray();
        var patient=squad[0];var medic=squad[1];var guard=squad[2];var reserve=squad[3];
        var center=team.Stops[0];
        Waypoint[] points=[];
        for(int dx=-8;dx<=8 && points.Length==0;dx++)
        for(int dz=-8;dz<=8 && points.Length==0;dz++)
        {
            var a=center.Offset(dx,dz);
            Waypoint[] q=[a,a.Offset(1.2,0),a.Offset(0,3),a.Offset(-2,1)];
            if(q.All(b=>map.Paths.Free(b) && map.Paths.Clear(a,b)))points=q;
        }
        Check(points.Length==4,"No clear space at the patrol post");
        for(int i=0;i<4;i++)
        {
            squad[i].X=points[i].X;squad[i].Z=points[i].Z;
            squad[i].Y=Physics.Eye+map.Paths.Ground(points[i]);
        }
        player.Arriving=true;
        team.Until=map.Time+300;
        NpcBody.Strike(map,patient,18,3,false);
        int hp=patient.Hp;
        void Step()
        {
            map.Time+=Simulation.Step;
            foreach(var t in squad)t.Rival!.Update(world,map,t,[player]);
        }
        Step();Step();
        var helper=medic.Rival!;
        Check(helper.AidProgress>0 && helper.AidGuard==guard.Id && guard.Rival!.Mode=="cover" &&
            reserve.Rival!.Mode!="cover" && squad.Count(t=>t.Rival!.AidTarget==patient.Id)==1,"Role assignment");
        var post=Waypoint.At(guard);
        for(int i=0;i<12;i++)Step();
        Check(Waypoint.At(guard)==post && guard.Rival!.Shots==0 && helper.AidGuard==guard.Id,"Guard abandoned post or fired without contact");
        player.Arriving=false;player.X=guard.X;player.Z=guard.Z+1.5;player.Y=guard.Y-Physics.Eye;
        guard.Rival!.Update(world,map,guard,[player]);
        Check(helper.AidGuard==null && helper.AidTarget==null && helper.AidProgress==0 &&
            patient.Hp==hp && helper.Supplies!.Total("aid")==1,"Guard contact did not interrupt");
        player.Arriving=true;
        for(int i=0;i<600 && patient.Hp==hp;i++)Step();
        Check(patient.Hp>hp && helper.Supplies!.Total("aid")==0 && helper.AidGuard==null &&
            squad.All(t=>t.Rival!.AidTarget==null),"Treatment did not settle once after danger passed");
    }
}

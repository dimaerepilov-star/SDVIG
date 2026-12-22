using Sdvig;
using System.Numerics;
using System.Reflection;

public static class PatrolAidChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    public static void Run()
    {
        var world=World.New();world.Locker=new();world.Rules=new();
        var patient=Target.At(0,"drone",9,9,100);
        var medic=Target.At(1,"drone",13,9,100);
        var guard=Target.At(2,"drone",10,10,100);
        var map=new Sector{Id=1,Time=2,Targets=[patient,medic,guard],Patrols=[
            new Patrol{Id=1,Count=3,Until=300,Stops=[new(9,9),new(9,14)]}]};
        for(int i=0;i<3;i++){map.Targets[i].Rival!.Team=1;map.Targets[i].Rival!.Place=i;}
        var r=medic.Rival!;
        void Step()
        {
            map.Time+=Simulation.Step;
            patient.Rival!.Update(world,map,patient,[]);
            r.Update(world,map,medic,[]);
        }
        NpcBody.Strike(map,patient,20,3,false);
        int hp=patient.Hp,arm=patient.Condition!.Zones[3];
        guard.Rival!.Focus=77;
        for(int i=0;i<12;i++)Step();
        Check(r.AidTarget==null && r.Supplies!.Total("aid")==1,"Unsafe start");
        guard.Rival.Focus=0;
        var wall=new Block(11,9,.5,5,3);
        map.Blocks.Add(wall);
        Step();
        Check(r.AidTarget==null,"Detected casualty behind wall");
        map.Blocks.Remove(wall);
        for(int i=0;i<200 && r.AidProgress<.4;i++)Step();
        Check(r.AidTarget==patient.Id && r.Mode=="assist" && medic.X<12 && r.AidProgress>=.4,"Did not approach and help");
        guard.Rival.Supplies=new Backpack();
        guard.Rival.Supplies.Add(world.Locker,"aid",1);
        guard.Rival.Update(world,map,guard,[]);
        Check(guard.Rival.AidTarget==null && guard.Rival.Supplies.Total("aid")==1,"Two helpers claimed one casualty");
        var from=new Vector3((float)patient.X-.8f,(float)patient.Y,(float)patient.Z-3);
        typeof(Simulation).GetMethod("PatrolMiss",BindingFlags.Static|BindingFlags.NonPublic)!
            .Invoke(null,[map,from,from+new Vector3(0,0,6),null]);
        Check(r.AidTarget==null && r.AidProgress==0 && patient.Hp==hp && r.Supplies!.Total("aid")==1,"Near miss did not interrupt");
        for(int i=0;i<20;i++)Step();
        Check(r.AidTarget==null,"Did not wait for quiet");
        for(int i=0;i<200 && r.AidProgress<.4;i++)Step();
        Check(r.AidProgress>=.4,"Did not retry");
        NpcBody.Strike(map,medic,5,2,false);
        r.React(map,medic,new Player{Id=77},5);
        Check(r.AidProgress==0 && r.Supplies!.Total("aid")==1,"Hit did not cancel treatment");
        for(int i=0;i<500 && patient.Hp==hp;i++)Step();
        Check(patient.Hp==hp+17 && patient.Condition.Zones[3]==arm+34 && r.Supplies!.Total("aid")==0,"Treatment or debit");
        for(int i=0;i<120;i++)Step();
        Check(patient.Hp==hp+17 && patient.Condition.TreatedHit==patient.Condition.Hits,"Repeated treatment");
    }
}

using Sdvig;
using System.Text.Json;

public static class EvacuationChecks
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }
    public static void Run()
    {
        for(int level=0;level<3;level++)
        {
            foreach(var r in Routes.All)Verify(RegionLayout.Build(5,r,12507+level,level));
            foreach(string goal in new[]{"relay","drone","sorting"})Verify(Sector.Generate(3,goal,12507+level));
        }
        var w=World.New();
        w.Rules=new();
        var p=w.Connect("evac",true);
        var m=w.Maps[3];
        p.Zone=m.Id;p.X=m.StartX;p.Z=m.StartZ;p.Y=0;p.Arriving=false;
        void Tick()=>FieldActions.Step(w,m,p);
        Tick();
        Check(p.Action==null && FieldActions.Command(w,p,new("extract",m.Id))!=null,"spawn exit");
        using var scene=JsonDocument.Parse(Messages.Scene(m,p,true));
        Check(scene.RootElement.GetProperty("exits").GetArrayLength()==2,"missing exit markers");
        var gate=m.Outing!.Exit;
        p.X=gate.X;p.Z=gate.Z;
        Tick();Check(p.Action==null,"locked gate");
        m.Outing.Unlocked=true;
        Tick();Check(p.Action is {Verb:"exit",Id:2},"unlocked gate");
        p.X=m.StartX;p.Z=m.StartZ;Tick();
        var locker=w.Locker=new Locker();
        p.Grid=new Backpack();
        p.Grid.Add(locker,"pass",1);
        p.X=Outing.Lift.X;p.Y=Outing.Lift.Y;p.Z=Outing.Lift.Z;
        Tick();Check(p.Action==null && p.Grid.Total("pass")==1,"spent pass automatically");
        Check(FieldActions.Command(w,p,new("extract",m.Id))==null && p.Action?.Id==3,"paid lift");
        p.Y=0;Tick();
        locker.Projects.Add("lift");
        p.Y=Outing.Lift.Y;Tick();
        Check(p.Action is {Verb:"exit",Id:3},"free lift");
        p.Y=0;Tick();
        p.Grid=null;w.Locker=null;
        var e=m.Exits[1];
        p.X=e.X;p.Z=e.Z;p.Arriving=true;
        Tick();Check(p.Action==null,"arriving exit");
        p.Arriving=false;p.DownTime=10;
        Tick();Check(p.Action==null,"down exit");
        p.DownTime=0;p.Action=new("heal",p.Id,2);
        Tick();Check(p.Action is {Verb:"exit",Id:4},"no automatic countdown");
        p.X+=e.Radius+.1;
        Tick();Check(p.Action==null,"left circle");
        p.X=e.X;
        for(int i=0;i<90;i++)Tick();
        Check(p.Zone==0 && p.LastTrip?.Exit==e.Name,"delivery");
    }
    static void Verify(Sector m)
    {
        var a=m.Exits[0];var b=m.Exits[1];
        Check(Physics.Distance(a.X,a.Z,b.X,b.Z)>m.Width*.3,"clustered exits "+m.Region);
        foreach(var e in m.Exits)
        {
            string label=$"{m.Region} {m.Goal} {m.Seed} {e.X} {e.Z}";
            Check(Physics.Distance(m.StartX,m.StartZ,e.X,e.Z)>m.Depth*.45 &&
                Routes.Crossings(m.Region).All(g=>Physics.Distance(g.X,g.Z,e.X,e.Z)>50),"spawn overlap "+label);
            Check(m.Paths.Plan(new(m.StartX,m.StartZ),new(e.X,e.Z),[],100000),"blocked exit "+label);
        }
    }
}

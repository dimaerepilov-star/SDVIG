using System.Text.Json;
using Sdvig;

internal static class MotionChecks
{
    static void Check(bool pass,string message){if(!pass)throw new Exception(message);}
    public static void Time()
    {
        using var temp=new CampaignChecks.TestWorld();
        var w=temp.File.Read();
        Yard17.Attach(w,17002);
        var a=w.Connect("a",true);
        var b=w.Connect("b");
        for(int i=0;i<30;i++)Simulation.Tick(w);
        Check(w.ShiftTicks==30,"two players must not double the clock rate");
        w.Disconnect(a);
        for(int i=0;i<30;i++)Simulation.Tick(w);
        w.Disconnect(b);
        for(int i=0;i<30;i++)Simulation.Tick(w);
        Check(w.ShiftTicks==60,"continues at base and stops when empty");
        w.ShiftTicks=150*30;
        temp.File.Write(w);
        var again=temp.File.Read();
        var c=new ShiftCycle(again.ShiftTicks/30.0);
        Check(c.TimeLabel=="17:00" && c.Rain>.99 && c.Cloud>.99,"rain after restart");
        Check(new ShiftCycle(270).Twilight>.9 && new ShiftCycle(510).Sun==0,"sunset then night");
        Check(new ShiftCycle(570).Day==1 && new ShiftCycle(570).TimeLabel=="00:00","day boundary");
    }

    public static void Traverse()
    {
        using var temp=new CampaignChecks.TestWorld();
        var w=temp.File.Read();
        Yard17.Attach(w,17005);
        var p=w.Connect("a",true);
        var guest=w.Connect("b",true);
        var map=w.Maps[p.Zone];
        string? Press(string type)=>Commands.Apply(w,p,new(type,map.Id));
        Check(Commands.Apply(w,p,new("prone",0))!=null && p.Stance==0,"stale location");
        var normal=p.Pace;
        Check(Press("crouch")==null && p.Stance==1 && p.Pace<normal && p.BodyHeight<1.4,"crouch");
        Check(Press("prone")==null && p.Stance==2 && p.Pace<normal*.3 && p.EyeHeight<.5,"go prone");
        p.Input(new(Run:true,Zone:p.Zone));
        Check(!p.Sprint && guest.Stance==0,"separate player states");
        Check(Press("jump")==null && p.Vertical==0 && p.Stance==0,"stand up before jumping");
        Check(Press("jump")==null && p.Vertical>0,"jump input");
        for(int i=0;i<9;i++)Simulation.Tick(w);
        Check(p.Lift is >.72 and <.79 && p.Y==0 && p.Ammo==p.MaxAmmo,"controlled height");
        using(var frame=JsonDocument.Parse(Messages.Frame(w,map)))
        {
            var online=frame.RootElement.GetProperty("players").EnumerateArray().Single(t=>t.GetProperty("id").GetInt32()==p.Id);
            Check(online.GetProperty("air").GetBoolean() && online.GetProperty("y").GetDouble()>.72,"peer sees jump");
        }
        double before=p.Vertical;
        Press("jump");Press("prone");
        Check(p.Vertical==before && p.Stance==0,"no mid-air relaunch");
        for(int i=0;i<12;i++)Simulation.Tick(w);
        Check(p.Lift==0 && p.Landing>0,"landing");
        Press("jump");Check(p.Vertical==0,"landing cooldown");
        Press("crouch");
        w.Disconnect(p);
        temp.File.Write(w);
        var restored=temp.File.Read().Connect("a",true);
        Check(restored.Stance==1 && restored.Lift==0,"save on floor");

        // In a test section of the yard, pass under a low lintel and over a shallow step.
        p=w.Connect("a",true);
        map.Blocks.Add(new(30,30,3,3,.22,Y:1.47));
        p.X=30;p.Z=30;
        Check(Press("crouch")!=null && p.Stance==1,"cannot stand through lintel");
        Check(Press("jump")!=null && p.Vertical==0,"cannot jump through lintel");
        Press("prone");
        Check(p.Stance==2,"can lower posture below lintel");
        p.X=24;p.Z=30;Press("prone");
        map.Blocks.Add(new(25,30,.9,.85,.45,Crate:true));
        Locomotion.Tick(p,map,25,30);
        Check(p.X==24,"blocked while on foot");
        Press("jump");
        for(int i=0;i<6;i++)Locomotion.Tick(p,map,24,30);
        Locomotion.Tick(p,map,25,30);
        Check(p.X==25 && Math.Abs(p.Perch-.45)<.001,"clears shallow step");
        for(int i=0;i<16;i++)Locomotion.Tick(p,map,25,30);
        Check(p.Lift==0 && Math.Abs(p.Feet-.45)<.001,"rests on low prop");
        for(int i=0;i<15;i++)Locomotion.Tick(p,map,24,30);
        Check(p.Feet==0 && p.Perch==0,"steps down");
        var stairs=map.District!.Stairs.First();
        var x=(stairs.X1+stairs.X2)*.5;
        var z=(stairs.Z1+stairs.Z2)*.5;
        p.X=x;p.Z=z;p.Y=stairs.Surface(x,z);p.Grounded();
        Press("jump");
        for(int i=0;i<25;i++)Locomotion.Tick(p,map,x,z-.1);
        Check(Math.Abs(p.Feet-stairs.Surface(x,z-.1))<.001 && p.Lift==0,"lands on stairs");
    }
}

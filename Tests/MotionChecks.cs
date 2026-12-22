using System.Text.Json;
using Sdvig;

internal static class MotionChecks
{
    static void Check(bool pass,string message){if(!pass)throw new Exception(message);}
    public static void EqualWalk()
    {
        PostureObstacles();
        ElevationParity();
        foreach(int stance in new[]{0,1,2})
        foreach(int cut in new[]{1,3})
        foreach(int leg in new[]{100,40,0})
        {
            var w=World.New();
            var map=w.Maps[2]=new Sector{Id=2,Width=40,Depth=40,StartX=8,StartZ=8,Required=1};
            var p=w.Connect("walker");
            w.Enter(p,map);
            p.X=8;p.Z=8;p.Body=new Body();p.Body.Zones[5]=leg;
            p.Kit=p.Kit with {Mobility=0};
            if(cut==3)p.VestItem=new Find(25,"coat23");
            var t=Target.At(1,"drone",8,12,100);
            t.Cut=cut;t.Condition=new NpcBody();t.Condition.Zones[5]=leg;
            p.Stance=stance;
            Check(t.Rival!.TryStance(map,t,stance),"NPC stance on open floor");
            var errand=new Rival.Errand();
            var board=new GroupBoard();
            board.Observe(1,new Cache{Id=1,X=30,Z=12},90);
            var bag=new Backpack();
            for(int tick=0;tick<30;tick++)
            {
                p.Input(new(Right:2/ActorActions.WalkSpeed,Zone:p.Zone));
                Simulation.Tick(w);
                errand.Step(tick,map,t,[],board,bag,new(8,12),0,1);
                Check(t.X>8 && Math.Abs(p.X-t.X)<1e-8 && p.Z==8 && t.Z==12,
                    $"Walk differs at tick {tick}, leg {leg}: {p.X} vs {t.X}");
            }
        }
    }

    public static void PostureObstacles()
    {
        foreach(var (clearance,stance) in new[]{(1.47,1),(.8,2),(.55,-1)})
        {
            var w=World.New();
            var map=w.Maps[2]=new Sector{Id=2,Width=20,Depth=12,StartX=4,StartZ=5,Required=1};
            map.Blocks.Add(new(6,6,1,12,.3,Y:clearance));
            var p=w.Connect("walker");
            w.Enter(p,map);
            p.X=4;p.Z=5;p.Body=new Body();p.Kit=p.Kit with {Mobility=0};
            var npc=Target.At(1,"drone",4,7,100);
            npc.Cut=1;
            var errand=new Rival.Errand();
            var board=new GroupBoard();
            board.Observe(1,new Cache{Id=1,X=10,Z=7},1000);
            var bag=new Backpack();
            int crawl=stance<0?2:stance;
            Check(Locomotion.Request(w,p,new(crawl==2?"prone":"crouch",map.Id))==null,"player posture");
            bool crossed=false;
            for(int tick=0;tick<600;tick++)
            {
                p.Input(new(Right:2/ActorActions.WalkSpeed,Zone:p.Zone));
                Simulation.Tick(w);
                errand.Step(tick,map,npc,[],board,bag,new(4,7),0,1);
                if(stance<0)continue;
                if(p.Stance!=0 && npc.Rival!.Stance==0 && p.X>6.8)
                    Check(Locomotion.Request(w,p,new(stance==2?"prone":"crouch",map.Id))==null,"stand after lintel");
                Check(npc.Rival!.Stance==p.Stance && Math.Abs(p.X-npc.X)<1e-8,$"clearance {clearance} tick {tick} stance {npc.Rival.Stance} player {p.X} NPC {npc.X}");
                if(Math.Abs(p.X-6)<.2)
                {
                    Check(!npc.Rival.TryStance(map,npc,0),"NPC stood through lintel");
                    Check(Locomotion.Request(w,p,new(stance==2?"prone":"crouch",map.Id))!=null,"player stood through lintel");
                }
                if(p.X>7.1){crossed=true;break;}
            }
            if(stance<0)Check(p.X>4.5 && p.X<5.15 && npc.X==4,"solid barrier crossed");
            else Check(crossed && npc.Rival!.Stance==0 && p.Stance==0,"failed exit from low passage");
        }
    }

    static void ElevationParity()
    {
        static void Walk(Sector map,Waypoint start,double floor,Waypoint goal,double end,double minimumRise)
        {
            var player=new Player {X=start.X,Z=start.Z,Y=floor,Zone=map.Id,Body=new Body()};
            player.Kit=player.Kit with {Mobility=0};
            var npc=Target.At(9000,"drone",start.X,start.Z,100);
            npc.Cut=1;npc.Y=floor+Physics.Eye;
            var board=new GroupBoard();
            board.Observe(1,new Cache{Id=1,X=goal.X,Z=goal.Z,Y=end},2000);
            var job=new Rival.Errand();
            var bag=new Backpack();
            double min=floor,max=floor;
            double length=start.Distance(goal),step=ActorActions.Stride(player.Pace,2/ActorActions.WalkSpeed);
            for(int tick=0;tick<2000 && Waypoint.At(npc).Distance(goal)>.35;tick++)
            {
                map.Time+=Simulation.Step;
                Locomotion.Tick(player,map,player.X+step*(goal.X-start.X)/length,
                    player.Z+step*(goal.Z-start.Z)/length);
                job.Step(tick,map,npc,[],board,bag,start,0,1);
                Check(Math.Abs(player.X-npc.X)+Math.Abs(player.Z-npc.Z)<1e-7 &&
                    Math.Abs(player.Feet-(npc.Y-Physics.Eye))<1e-7,
                    $"Elevation parity {map.Seed} tick {tick}: player ({player.X},{player.Feet},{player.Z}) NPC ({npc.X},{npc.Y-Physics.Eye},{npc.Z})");
                min=Math.Min(min,player.Feet);max=Math.Max(max,player.Feet);
            }
            Check(Waypoint.At(npc).Distance(goal)<=.35 && Math.Abs(player.Feet-end)<.32 && max-min>=minimumRise,"incomplete elevation traversal");
        }
        var factory=Sector.Generate(3,"sorting",19041);
        var stair=factory.District!.Stairs.Single(s=>s.Exterior);
        double x=(stair.X1+stair.X2)/2;
        var bottom=new Waypoint(x,stair.Z2+1);
        var landing=new Waypoint(x,stair.Z1-1);
        Walk(factory,bottom,0,landing,stair.From,5);
        Walk(factory,landing,stair.From,bottom,0,5);

        // West edge of the depot roof, away from its exterior staircase.
        var edge=new Waypoint(112.25,47);
        var walker=new Player {X=edge.X,Y=District.Roof,Z=edge.Z};
        var guard=Target.At(9001,"drone",edge.X,edge.Z,100);
        guard.Y=District.Roof+Physics.Eye;
        var below=new Cache{Id=1,X=111,Z=47,Y=0};
        var board=new GroupBoard();
        board.Observe(1,below,200);
        var errand=new Rival.Errand();
        var inventory=new Backpack();
        for(int tick=0;tick<60;tick++)
        {
            factory.Time+=Simulation.Step;
            Locomotion.Tick(walker,factory,walker.X-.07,walker.Z);
            errand.Step(tick,factory,guard,[],board,inventory,edge,0,1);
            Check(walker.Feet==District.Roof && Math.Abs(guard.Y-Physics.Eye-District.Roof)<1e-8 &&
                walker.X>=112 && guard.X>=112,"walked off depot roof without a stair");
        }

        var region=RegionLayout.Build(5,Routes.Get(6),86753,1);
        var hill=region.District!.Hills.First();
        var foot=new Waypoint(hill.X-hill.Rx,hill.Z);
        var summit=new Waypoint(hill.X,hill.Z);
        Walk(region,foot,region.District.Height(foot.X,foot.Z),summit,hill.Rise,1);
        Walk(region,summit,hill.Rise,foot,region.District.Height(foot.X,foot.Z),1);
    }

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

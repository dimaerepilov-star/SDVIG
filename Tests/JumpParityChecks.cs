using Sdvig;

internal static class JumpParityChecks
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }
    static void Same(Player p,Target t,int tick)
    {
        var npc=t.Rival!;
        Check(Math.Abs(p.Feet-(t.Y-Physics.Eye))<1e-8 && Math.Abs(p.Lift-npc.Lift)<1e-8 &&
            Math.Abs(p.Perch-npc.Perch)<1e-8 && Math.Abs(p.Vertical-npc.Vertical)<1e-8 &&
            Math.Abs(p.Landing-npc.Landing)<1e-8 && p.Stance==npc.Stance,"jump mismatch at tick "+tick);
    }

    public static void Run()
    {
        foreach(int stance in new[]{0,1,2})
        foreach(double ceiling in new[]{0d,1.58,2.1})
        {
            var w=World.New();
            var map=w.Maps[2]=new Sector{Id=2,Width=40,Depth=40,StartX=8,StartZ=8,Required=1};
            var p=w.Connect("walker");
            w.Enter(p,map);
            p.X=12;p.Z=12;p.Stance=stance;
            var t=Target.At(1,"drone",12,16,100);
            var npc=t.Rival!;
            npc.Wait=100;
            Check(npc.TryStance(map,t,stance),"initial stance");
            if(ceiling>0)map.Blocks.Add(new(12,14,4,10,.2,Y:ceiling));
            var jump=new Command("jump",map.Id);
            var error=Locomotion.Request(w,p,jump);
            bool launched=npc.TryJump(map,t);
            Check(launched==(ceiling!=1.58 && stance!=2) && (error!=null)==(ceiling==1.58),"jump eligibility");
            Same(p,t,0);
            if(ceiling==1.58)continue;
            if(stance==2){Locomotion.Request(w,p,jump);Check(npc.TryJump(map,t),"jump after rising");}
            double peak=0;
            int landed=0;
            for(int tick=1;tick<=40;tick++)
            {
                Locomotion.Tick(p,map,p.X,p.Z);
                npc.Update(w,map,t,[]);
                if(tick==2)
                {
                    Locomotion.Request(w,p,jump);
                    Check(!npc.TryJump(map,t) && !npc.TryStance(map,t,2),"airborne relaunch");
                }
                Same(p,t,tick);
                peak=Math.Max(peak,p.Lift);
                if(p.Landing>0 && landed==0)
                {
                    landed=tick;
                    Locomotion.Request(w,p,jump);
                    Check(!npc.TryJump(map,t),"landing delay");
                }
            }
            Check(landed>0 && (ceiling==0?peak is >.75 and <.77:peak>0 && peak<=ceiling-p.BodyHeight),"apex");
            Locomotion.Request(w,p,jump);
            Check(npc.TryJump(map,t),"second jump");
            Same(p,t,41);
        }
        CrossProp();
    }

    static void CrossProp()
    {
        var w=World.New();
        var map=w.Maps[2]=new Sector{Id=2,Width=40,Depth=40,StartX=2,StartZ=2,Required=1};
        map.Blocks.Add(new(9,12,.55,10,.45,Crate:true));
        var goal=w.Connect("goal");w.Enter(goal,map);
        goal.X=22.8;goal.Z=10;goal.Arriving=false;
        var t=Target.At(1,"drone",8,10,100);
        t.Cut=1;
        var npc=t.Rival!;
        var p=new Player{Zone=2,X=8,Z=14,Body=new Body()};
        p.Kit=p.Kit with {Mobility=0};
        var stride=ActorActions.Stride(p.Pace,2.18/ActorActions.WalkSpeed);
        bool launched=false,stoodOnProp=false;
        for(int tick=0;tick<100 && t.X<10.1;tick++)
        {
            Locomotion.Tick(p,map,p.X+stride,p.Z);
            npc.Update(w,map,t,[goal]);
            if(!launched && npc.Vertical>0)
            {
                Locomotion.Request(w,p,new("jump",2));
                launched=true;
            }
            Same(p,t,tick);
            Check(Math.Abs(t.X-p.X)<1e-8,"airborne horizontal stride");
            stoodOnProp|=npc.Perch==.45;
        }
        Check(launched && stoodOnProp && t.X>=10.1 && npc.Perch==0,"NPC did not clear the prop");
        for(int tick=0;tick<30;tick++)
        {
            Locomotion.Tick(p,map,p.X,p.Z);
            npc.Update(w,map,t,[]);
            Same(p,t,tick);
        }
        Check(p.Feet==0 && npc.Vertical==0 && npc.Landing==0,"did not settle after stepping off");
    }
}

using Sdvig;

internal static class LegJumpChecks
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }

    public static void Run()
    {
        foreach(bool heavy in new[]{false,true})
        {
            var w=World.New();
            var map=w.Maps[2]=new Sector{Id=2,Width=40,Depth=40,StartX=8,StartZ=8,Required=1};
            var p=w.Connect("walker");
            w.Enter(p,map);
            p.Body=new Body();p.Grid=new Backpack();p.PackWidth=4;p.Pack=[];
            var t=Target.At(42,"drone",12,12,100);
            t.Outfit=p.Gear.ToArray();t.Cut=1;t.Condition=new NpcBody();
            var npc=t.Rival!;
            npc.Wait=1000;npc.Supplies=new Backpack();
            if(heavy)
                for(int i=0;i<3;i++)
                {
                    p.Grid.Items.Add(new Find(500+i,"metal",8,Col:i));
                    npc.Supplies.Items.Add(new Find(600+i,"metal",8,Col:i));
                }
            var load=CarryLoad.Of(p);
            Check(load==CarryLoad.Of(t,map) && (load.Total>load.Limit)==heavy,"fixture load");
            double healthyImpulse=0,healthyDelay=0,healthySpeed=0;
            foreach(var (left,right,factor) in new[]{(100,100,1d),(55,100,1d),(100,54,.82),
                (54,100,.82),(100,0,.56),(0,100,.56),(0,54,.56),(100,100,1d)})
            {
                p.Body.Zones[5]=t.Condition.Zones[5]=left;
                p.Body.Zones[6]=t.Condition.Zones[6]=right;
                Check(Locomotion.Request(w,p,new("jump",2))==null && npc.TryJump(map,t),"takeoff");
                if(healthyImpulse==0){healthyImpulse=p.Vertical;healthySpeed=p.Pace;}
                Check(Math.Abs(p.Vertical-healthyImpulse*factor)<1e-8 && p.Vertical==npc.Vertical &&
                    Math.Abs(p.Pace-healthySpeed*factor)<1e-8,"takeoff or walking factor");
                double delay=0;
                for(int tick=0;tick<60;tick++)
                {
                    Locomotion.Tick(p,map,p.X,p.Z);
                    npc.Update(w,map,t,[]);
                    Check(Math.Abs(p.Lift-npc.Lift)<1e-8 && p.Vertical==npc.Vertical &&
                        p.Landing==npc.Landing,"trajectory or landing divergence");
                    delay=Math.Max(delay,p.Landing);
                }
                if(healthyDelay==0)healthyDelay=delay;
                Check(delay>0 && Math.Abs(delay-healthyDelay/factor)<1e-8 && p.Landing==0,"landing recovery");
            }
        }
    }
}

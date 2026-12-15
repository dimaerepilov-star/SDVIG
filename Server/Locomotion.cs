namespace Sdvig;

public static class Locomotion
{
    const double Gravity=16, Launch=4.94;

    public static string? Request(World world,Player p,Command cmd)
    {
        if(p.Zone==0 || cmd.Id!=p.Zone || p.Down || p.Action!=null)return "Сейчас нельзя сменить стойку.";
        if(p.Lift>0 || p.Vertical!=0)return null;
        var map=world.Maps[p.Zone];
        bool leap=cmd.Type=="jump";
        int desired=leap?0:cmd.Type=="crouch"?1:2;
        if(p.Stance==desired)desired=0;
        int from=p.Stance;
        p.Stance=desired;
        if(!Physics.RoomAbove(map,p.X,p.Y,p.Z,p.Perch,p.BodyHeight))
        {
            p.Stance=from;
            return "Сверху мало места.";
        }
        p.Wave=0;
        if(leap && from!=2 && p.Landing<=0)p.Vertical=Launch;
        return null;
    }

    public static void Tick(Player p,Sector map,double x,double z)
    {
        const double dt=Simulation.Step;
        p.Landing=Math.Max(0,p.Landing-dt);
        if(p.Lift>0 || p.Vertical!=0)
        {
            double hop=p.Lift+(p.Vertical-Gravity*dt*.5)*dt;
            p.Vertical-=Gravity*dt;
            if(hop<=0){p.Vertical=p.Lift=0;p.Landing=.18;}
            else if(Physics.RoomAbove(map,p.X,p.Y,p.Z,p.Perch+hop,p.BodyHeight))p.Lift=hop;
            else p.Vertical=Math.Min(0,p.Vertical);
        }
        if(p.Down)return;
        void Axis(double u,double v)
        {
            double feet=p.Perch+p.Lift;
            if(!Physics.Footing(map,u,v,p.Y,feet,p.BodyHeight,out var y,out var top))return;
            p.X=u;p.Z=v;p.Y=y;
            if(Math.Abs(top-p.Perch)>.00001)
            {
                p.Perch=top;
                p.Lift=Math.Max(0,feet-top);
            }
        }
        if(x!=p.X)Axis(x,p.Z);
        if(z!=p.Z)Axis(p.X,z);
    }
}

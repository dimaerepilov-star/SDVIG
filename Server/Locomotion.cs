namespace Sdvig;

public static class Locomotion
{
    const double Gravity=16;
    internal const double Launch=4.94;
    // Beyond capacity, one extra capacity of cargo consumes the remaining jump impulse.
    static double Overload(CarryLoad load)=>Math.Clamp((double)load.Total/load.Limit-1,0,1);
    internal static double LaunchSpeed(CarryLoad load,double legMobility)=>Launch*(1-Overload(load))*legMobility;
    internal static double JumpHeight(double speed)=>speed*speed/(2*Gravity);
    internal static double LandingDelay(CarryLoad load,double legMobility)=>.18*(1+Overload(load))/legMobility;

    public static double Height(int stance)=>stance switch {1=>1.38,2=>.67,_=>1.79};
    public static double PaceFactor(int stance)=>stance switch {1=>.30,2=>.18,_=>1};

    public static string? Request(World world,Player p,Command cmd)
    {
        if(p.CarryingPartner)return "Сначала опустите напарника.";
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
        if(leap && from!=2 && p.Landing<=0)
        {
            p.Vertical=LaunchSpeed(CarryLoad.Of(p),p.Body?.Mobility??1);
            if(p.Vertical==0)return "Слишком большой вес для прыжка.";
        }
        return null;
    }

    internal static (double lift,double velocity,double landing) AirStep(Sector map,double x,double floor,double z,
        double perch,double height,double lift,double velocity,double landing,out bool landed)
    {
        landed=false;
        const double dt=Simulation.Step;
        landing=Math.Max(0,landing-dt);
        if(lift==0 && velocity==0)return (0,0,landing);
        double hop=lift+(velocity-Gravity*dt*.5)*dt;
        velocity-=Gravity*dt;
        if(hop<=0){landed=true;return (0,0,0);}
        if(Physics.RoomAbove(map,x,floor,z,perch+hop,height))lift=hop;
        else velocity=Math.Min(0,velocity);
        return (lift,velocity,landing);
    }

    public static void Tick(Player p,Sector map,double x,double z)
    {
        (p.Lift,p.Vertical,p.Landing)=AirStep(map,p.X,p.Y,p.Z,p.Perch,p.BodyHeight,p.Lift,p.Vertical,p.Landing,out bool landed);
        if(landed)p.Landing=LandingDelay(CarryLoad.Of(p),p.Body?.Mobility??1);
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

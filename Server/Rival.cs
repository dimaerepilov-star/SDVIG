using static Sdvig.Physics;
using static Sdvig.Simulation;

namespace Sdvig;

// Opponents in the factory paint game share one pose and one focus across all
// clients. A patrol is anchored to its assigned workshop so objectives stay findable.
public sealed partial class Rival
{
    const double Windup=.89;
    public string Mode { get; set; }="patrol";
    public double Yaw { get; set; }
    public double Phase { get; set; }
    public double Speed { get; set; }
    public double Wait { get; set; }
    public double Wind { get; set; }
    public double Follow { get; set; }
    public double Pitch { get; set; }
    public double Depth { get; set; }=12;
    public double Reload { get; set; }
    public int Ammo { get; set; }=-1;
    public int Shots { get; set; }
    public int Focus { get; set; }
    public double LastX { get; set; }
    public double LastZ { get; set; }
    public double Memory { get; set; }
    public int Corner { get; set; }
    public double Retired { get; set; }

    public object Pose()=>new {Mode,Shots,Ammo,Team,Place,Reaction,gesture=Math.Round(Gesture,2),sequence=Event,reload=Math.Round(Reload,3),pitch=Math.Round(Pitch,4),
        depth=Math.Round(Depth,3),yaw=Math.Round(Yaw,4),phase=Math.Round(Phase,4),
        speed=Math.Round(Speed,3),follow=Math.Round(Follow,3),retired=Math.Round(Retired,3)};
    public double Charge=>Wind/Windup;

    void Face(double dx,double dz)
    {
        if(Math.Abs(dx)+Math.Abs(dz)<.001)return;
        double delta=Math.IEEERemainder(Math.Atan2(dx,dz)-Yaw,Math.Tau);
        Yaw=Math.IEEERemainder(Yaw+Math.Clamp(delta,-4.9*Step,4.9*Step),Math.Tau);
    }

    static bool Walkable(Sector m,Target t,IEnumerable<Player> group,double x,double z)
    {
        if(Distance(t.HomeX,t.HomeZ,x,z)>6.7||!Clear(m,x,z)||m.District?.Height(x,z)>.01)return false;
        if(Distance(m.StartX,m.StartZ,x,z)<3.15)return false;
        if(m.Outing is {Unlocked:true} op&&Distance(op.Exit.X,op.Exit.Z,x,z)<2.6)return false;
        foreach(var player in group)
            if(Math.Abs(player.Y)<1.9&&Distance(player.X,player.Z,x,z)<(player.Down?1.9:1.04))return false;
        foreach(var other in m.Targets)
            if(t!=other&&other.Hp>0&&Square(other.X-x)+Square(other.Z-z)<.66)return false;
        return true;
    }

    bool Move(Sector m,Target t,IEnumerable<Player> group,double x,double z,double speed)
    {
        speed*=t.Condition?.Mobility??1;
        double dx=x-t.X,dz=z-t.Z,d=Math.Sqrt(dx*dx+dz*dz);
        if(d<.12)return false;
        Face(dx,dz);
        double k=Math.Min(d,speed*Step)/d;
        double nextX=t.X+dx*k,nextZ=t.Z+dz*k;
        if(!Walkable(m,t,group,nextX,nextZ))
        {
            // Slide along shelving and door frames, without cutting across their corners.
            if(Math.Abs(dx)>.15*d&&Walkable(m,t,group,nextX,t.Z))nextZ=t.Z;
            else if(Math.Abs(dz)>.15*d&&Walkable(m,t,group,t.X,nextZ))nextX=t.X;
            else return false;
        }
        double moved=Distance(t.X,t.Z,nextX,nextZ);
        t.X=nextX;t.Z=nextZ;
        Speed=moved/Step;
        Phase=(Phase+moved*4.68)%Math.Tau;
        return true;
    }

    Player? Find(Sector map,Target t,IEnumerable<Player> group)
    {
        Player? picked=null;
        double nearest=double.MaxValue;
        foreach(var p in group)
        {
            if(p.Zone!=map.Id||p.Down||p.Arriving)continue;
            double dx=p.X-t.X,dy=p.Feet+p.EyeHeight*.8064516129-t.Y,dz=p.Z-t.Z;
            double dist=dx*dx+dy*dy+dz*dz;
            if(dist>15*15||Wall(map,t.X,t.Y,t.Z,dx,dy,dz,1)<1)continue;
            if(p.Id==Focus&&Wind>0)return p;
            if(dist>=nearest)continue;
            picked=p;
            nearest=dist*(p.Id==Focus?.8:1);
        }
        return picked;
    }

    public void Update(World world,Sector map,Target t,IEnumerable<Player> group)
    {
        Speed=0;
        if(t.Hp<=0)
        {
            Mode="out";Wind=0;Follow=0;
            Retired=Math.Min(1.5,Retired+Step);
            return;
        }
        if(t.Condition?.Advance(t)==true)return;
        var stats=t.Appearance(map);
        if(Ammo<0)Ammo=stats.Magazine;
        Follow=Math.Max(0,Follow-Step/.3);
        if(Reload>0)
        {
            Reload=Math.Max(0,Reload-Step);
            if(Reload==0)Ammo=stats.Magazine;
        }
        var team=Team>0 && map.Patrols!=null?map.Patrols[Team-1]:null;
        if(team!=null && Pause(world,map,t,team,group))return;
        var p=team!=null?Observe(map,t,group):Find(map,t,group);
        if(p!=null)
        {
            if(Focus!=p.Id)Wind=0;
            Focus=p.Id;LastX=p.X;LastZ=p.Z;Memory=3.7;
            double dx=p.X-t.X,dz=p.Z-t.Z,dy=p.Feet+p.EyeHeight*.8064516129-t.Y;
            double d=Math.Sqrt(dx*dx+dy*dy+dz*dz);
            // Commit to one animation early enough for the player to sidestep it.
            if(Wind<.39 && Follow==0)
            {
                Face(dx,dz);
                Pitch=Math.Atan2(dy,Math.Sqrt(dx*dx+dz*dz));
                Depth=Math.Max(1.7,d);
            }
            if(Reload>0){Mode="reload";return;}
            var turned=Math.Abs(Math.IEEERemainder(Math.Atan2(dx,dz)-Yaw,Math.Tau))<.2;
            if((d<=11.7&&turned||Wind>0) && t.Timer<=0)
            {
                Mode="signal";
                Wind+=Step;
                if(Wind<Windup*(Team>0?1.19-.054*Level:1)*(t.Condition?.Hands==true?1.3:1))return;
                RivalVolley(world,map,t,this,group);
                Shots++;
                if(--Ammo==0)Reload=stats.ReloadTime;
                Wind=0;Follow=1;t.Timer=1.48+stats.Delay/1000d+.13*(t.Id%3);Mode="watch";
                return;
            }
            Wind=0;
            Mode="watch";
            if(team!=null)Respond(map,t,group,p);
            else if(d>6.2&&Follow==0&&Move(map,t,group,p.X,p.Z,2.18))Mode="follow";
            return;
        }
        // Leave the downed avatar accessible for the other players.
        if(Focus!=0&&group.Any(q=>q.Id==Focus&&q.Down))Memory=0;
        Focus=0;
        Wind=0;
        if(Follow>0){Mode="watch";return;}
        Pitch*=.85;
        if(Reload>0){Mode="reload";return;}
        if(team!=null){Routine(map,t,group,team);return;}
        if(Memory>0)
        {
            Mode="search";
            Memory=Math.Max(0,Memory-Step);
            if(Memory>1.3&&Move(map,t,group,LastX,LastZ,1.64))return;
            Yaw+=Math.Sin(4.5*Memory)*1.76*Step;
            return;
        }
        if(Distance(t.X,t.Z,t.HomeX,t.HomeZ)>3.25)
        {
            Mode="return";
            if(Move(map,t,group,t.HomeX,t.HomeZ,1.55))return;
        }
        Mode="patrol";
        if((Wait-=Step)>0)return;
        double a=t.Id*2.174+Corner*1.571+.52;
        double x=t.HomeX+Math.Cos(a)*2.12,z=t.HomeZ+Math.Sin(a)*1.97;
        if(Move(map,t,group,x,z,.94))return;
        Corner=(Corner+1)%4;
        Wait=.67+.17*(t.Id%4);
    }
}

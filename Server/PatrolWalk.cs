using static Sdvig.Simulation;

namespace Sdvig;

public sealed partial class Rival
{
    public int Team {get;set;}
    public int Place {get;set;}
    public int Way {get;set;}=-1;
    public double Calm {get;set;}
    public double Notice {get;set;}
    public double Hesitate {get;set;}
    public double Recover {get;set;}
    public double Startle {get;set;}
    public double Called {get;set;}
    public double Gesture {get;set;}
    public int Heard {get;set;}
    public int Witnesses {get;set;}
    public int Mood {get;set;}
    public double TrustUntil {get;set;}
    readonly List<Waypoint> path=[];
    int cursor;
    Waypoint planned,station;
    double stuck,routeAfter;
    Navigation? lastNavigation;
    int lastBlockCount;

    static bool Available(Sector m,Target t,IEnumerable<Player> players,Waypoint q,out double floor,out double support)
    {
        var mind=t.Rival!;
        floor=mind.Floor(t);
        support=mind.Perch;
        if(q.X<.4 || q.Z<.4 || q.X>m.Width-.4 || q.Z>m.Depth-.4 ||
            !Physics.Footing(m,q.X,q.Z,floor,mind.Perch+mind.Lift,Locomotion.Height(mind.Stance),out floor,out support))return false;
        foreach(var other in m.Targets)
        {
            if(other.Hp<=0 || other==t || mind.CarryTarget==other.Id || Math.Abs(other.Y-Physics.Eye-floor)>=1.6)continue;
            double dx=other.X-q.X,dz=other.Z-q.Z;
            // When a passenger is released at the same position, allow only separation.
            double oldX=other.X-t.X,oldZ=other.Z-t.Z;
            if(dx*dx+dz*dz<.74*.74 && dx*dx+dz*dz<=oldX*oldX+oldZ*oldZ)return false;
        }
        foreach(var p in players)
            if(p.Zone==m.Id && Math.Abs(p.Feet-floor)<1.6 &&
                Physics.Distance(p.X,p.Z,q.X,q.Z)<(p.Down?1.35:.81))return false;
        return true;
    }

    bool Walk(Sector m,Target t,IEnumerable<Player> players,Waypoint goal,double speed,double tolerance=.28)
    {
        if(lastNavigation!=m.Paths || lastBlockCount!=m.Blocks.Count)
        {
            lastNavigation=m.Paths;
            lastBlockCount=m.Blocks.Count;
            ForgetPath();
        }
        var here=Waypoint.At(t);
        if(here.Distance(goal)<=tolerance || m.Time<routeAfter)return false;
        if(cursor>=path.Count || planned.Distance(goal)>.95)
        {
            cursor=0;
            planned=goal;
            bool plannedRoute=m.Paths.ForStance(Stance).PlanFromFloor(here,Floor(t),goal,path);
            for(int lower=Stance+1;!plannedRoute && lower<=2;lower++)
            {
                if(!m.Paths.ForStance(lower).PlanFromFloor(here,Floor(t),goal,path))continue;
                Stance=lower;
                plannedRoute=true;
            }
            if(!plannedRoute)
            {
                routeAfter=m.Time+1.6+.16*(t.Id%4);
                return false;
            }
        }
        while(cursor<path.Count && here.Distance(path[cursor])<.034)cursor++;
        if(cursor>=path.Count)return false;
        var point=path[cursor];
        double d=point.Distance(here);
        double dx=(point.X-t.X)/d,dz=(point.Z-t.Z)/d;
        Face(dx,dz);
        Waypoint next=default;
        bool found=false;
        double floor=Floor(t),support=Perch;
        double length=Math.Min(WalkStride(t,speed),d);
        for(int i=0;i<5;i++)
        {

            double forward=i==0?1:i<3?.56:.055,side=i==0?0:(i<3?.82:.99)*(i%2==0?1:-1);
            // Give way at doors. Each person prefers their right rather than mirroring the other.
            var test=here.Offset((forward*dx+side*dz)*length,(forward*dz-side*dx)*length);
            if(!Available(m,t,players,test,out floor,out support))continue;
            if(i!=0 && !m.Paths.ForStance(Stance).SurfaceLine(test,floor,point,out _))continue;
            next=test;found=true;break;
        }
        if(!found || next.Distance(point)>d-Math.Min(.01,length*.25))
        {
            stuck+=Step;
            if(stuck>.7)
            {
                path.Clear();
                routeAfter=m.Time+.15+.09*((t.Id+Team)%5);
                stuck=0;
            }
        }
        else stuck=0;
        if(!found)return false;
        double moved=here.Distance(next);
        t.X=next.X;t.Z=next.Z;LandStep(t,floor,support);
        if(Stance!=0 && !m.Paths.Free(here) && m.Paths.Free(next))
            TryStance(m,t,0);
        Speed=moved/Step;
        Phase=(Phase+moved*4.68)%Math.Tau;
        return true;
    }

    void ForgetPath()
    {
        path.Clear();
        cursor=0;
        routeAfter=0;
        stuck=0;
    }

    Waypoint Position(Sector m,Patrol team,Target t)
    {
        var pt=team.Stops[team.Index];
        if(team.Commander==t.Id)return pt;
        for(int j=0;j<8;j++)
        {
            double a=Place*2.39+team.Index*.69+j*.785398;
            var q=pt.Offset(1.47*Math.Cos(a),1.47*Math.Sin(a));
            if(m.Paths.Free(q) && m.Paths.Clear(pt,q))return q;
        }
        return pt;
    }

    void Routine(Sector m,Target t,IEnumerable<Player> players,Patrol team,bool search=true)
    {
        if(search && Memory>0)
        {
            Mode="search";
            Memory=Math.Max(0,Memory-Step);
            if(Memory>1.8 && Walk(m,t,players,new(LastX,LastZ),1.95,.87))return;
            Yaw+=Math.Sin(3.2*Memory)*1.25*Step;
            return;
        }
        if(HelpReply=="assist" && HelpUntil>m.Time && HelpFrom is int from &&
            m.Targets.Find(other=>other.Id==from && other.Hp>0 && other.Rival?.Team==Team) is {} caller &&
            Link(m,caller,t)!="" && Waypoint.At(t).Distance(HelpPoint)>2)
        {
            Mode=Walk(m,t,players,HelpPoint,2.16,1.8)?"aidApproach":"wait";
            return;
        }
        if(m.Air is {} flight && flight.Called(Team))
        {
            if(Way!=-2 || station==default)station=flight.Rally(m,Team,Place);
            Way=-2;
            var zone=station;
            if(Waypoint.At(t).Distance(zone)<1.9)
            {
                Mode="wait";
                Yaw+=Math.Sin(m.Time+Place)*.38*Step;
            }
            else Mode=Walk(m,t,players,zone,2.38,1.52)?"return":"wait";
            return;
        }
        if(team.Errand is {} job)
        {
            Way=-1;
            var stop=job.Destination;
            bool carrier=job.Carrier==t.Id;
            if(!carrier)stop=stop.Offset(1.7*Math.Cos(Place+Team),1.7*Math.Sin(Place+Team));
            if(!m.Paths.Free(stop))stop=job.Destination;
            double radius=carrier?.46:1.55;
            if(Waypoint.At(t).Distance(stop)<=radius)
            {
                Mode=carrier && !job.Returning?"inspect":"wait";
                if(Mode=="inspect")Face(job.Shelf.X-t.X,job.Shelf.Z-t.Z);
            }
            else
            {
                Mode=job.Returning?"return":"patrol";
                if(!Walk(m,t,players,stop,job.Returning?2.16:1.56,radius))Mode="wait";
            }
            return;
        }
        if(m.Meeting is {} meeting && meeting.Partner(m,t.Id) is {} partner && AtEase(m))
        {
            Mode="talk";
            Face(partner.X-t.X,partner.Z-t.Z);
            return;
        }
        if(Way!=team.Index || station==default)
        {
            Way=team.Index;
            station=Position(m,team,t);
        }
        if(m.Time<team.Until+Place*.26)
        {
            Mode=team.BreakMode;
            Yaw+=Math.Sin(m.Time+Place)*(Mode=="inspect"?1.2:.38)*Step;
            return;
        }
        var distance=Waypoint.At(t).Distance(station);
        if(distance<.45)
        {
            Mode="wait";
            return;
        }
        bool rejoin=distance>22 || m.Time<TrustUntil;
        Mode=rejoin?"return":"patrol";
        if(!Walk(m,t,players,station,rejoin?2.16:1.28+.07*(t.Id%4)))Mode="wait";
    }
}

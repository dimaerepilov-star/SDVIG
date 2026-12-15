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

    static bool Available(Sector m,Target t,IEnumerable<Player> players,Waypoint q)
    {
        if(!m.Paths.Free(q))return false;
        foreach(var other in m.Targets)
        {
            if(other.Hp<=0 || other==t)continue;
            double dx=other.X-q.X,dz=other.Z-q.Z;
            if(dx*dx+dz*dz<.74*.74)return false;
        }
        foreach(var p in players)
            if(p.Zone==m.Id && Math.Abs(p.Feet-(t.Y-Physics.Eye))<1.6 &&
                Physics.Distance(p.X,p.Z,q.X,q.Z)<(p.Down?1.35:.81))return false;
        return true;
    }

    bool Walk(Sector m,Target t,IEnumerable<Player> players,Waypoint goal,double speed,double tolerance=.28)
    {
        speed*=t.Condition?.Mobility??1;
        var here=Waypoint.At(t);
        if(here.Distance(goal)<=tolerance || m.Time<routeAfter)return false;
        if(cursor>=path.Count || planned.Distance(goal)>.95)
        {
            cursor=0;
            planned=goal;
            if(!m.Paths.Plan(here,goal,path))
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
        for(int i=0;i<5;i++)
        {
            double length=Math.Min(speed*Step,d);
            double forward=i==0?1:i<3?.56:.055,side=i==0?0:(i<3?.82:.99)*(i%2==0?1:-1);
            // Give way at doors. Each person prefers their right rather than mirroring the other.
            var test=here.Offset((forward*dx+side*dz)*length,(forward*dz-side*dx)*length);
            if(!Available(m,t,players,test))continue;
            if(i!=0 && !m.Paths.Clear(test,point))continue;
            next=test;found=true;break;
        }
        if(!found || next.Distance(point)>d-.01)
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
        t.X=next.X;t.Z=next.Z;t.Y=Physics.Eye+m.Paths.Ground(next);
        Speed=moved/Step;
        Phase=(Phase+moved*4.68)%Math.Tau;
        return true;
    }

    Waypoint Position(Sector m,Patrol team)
    {
        var pt=team.Stops[team.Index];
        if(Place==0)return pt;
        for(int j=0;j<8;j++)
        {
            double a=Place*2.39+team.Index*.69+j*.785398;
            var q=pt.Offset(1.47*Math.Cos(a),1.47*Math.Sin(a));
            if(m.Paths.Free(q) && m.Paths.Clear(pt,q))return q;
        }
        return pt;
    }

    void Routine(Sector m,Target t,IEnumerable<Player> players,Patrol team)
    {
        if(Memory>0)
        {
            Mode="search";
            Memory=Math.Max(0,Memory-Step);
            if(Memory>1.8 && Walk(m,t,players,new(LastX,LastZ),1.95,.87))return;
            Yaw+=Math.Sin(3.2*Memory)*1.25*Step;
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
            station=Position(m,team);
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

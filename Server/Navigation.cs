namespace Sdvig;

// Server-only walking graph. Nodes on a ground surface are lazy. Opening a shutter
// invalidates the affected sector's cache. No path or node cache goes into a save.
public readonly record struct Waypoint(double X,double Z)
{
    public double Distance(Waypoint other)=>Physics.Distance(X,Z,other.X,other.Z);
    public Waypoint Offset(double x,double z)=>new(X+x,Z+z);
    public static Waypoint At(Target t)=>new(t.X,t.Z);
    public static Waypoint Home(Target t)=>new(t.HomeX,t.HomeZ);
}

public sealed class Navigation(Sector map,int stance=0)
{
    Navigation? crouched,prone;
    internal Navigation ForStance(int posture)=>posture switch {
        1=>crouched??=new(map,1),2=>prone??=new(map,2),_=>this
    };
    const int Stride=2048;
    static readonly (int dx,int dz)[] steps=[(1,0),(0,1),(-1,0),(0,-1),(1,1),(-1,1),(-1,-1),(1,-1)];
    readonly Dictionary<int,byte> adjacent=[];
    readonly Dictionary<int,(int previous,double cost)> best=[];
    readonly PriorityQueue<int,double> open=new();
    int revision=-1;

    public bool Free(Waypoint q)=>q.X>=.4 && q.Z>=.4 && q.X<=map.Width-.4 && q.Z<=map.Depth-.4 &&
        Physics.Clear(map,q.X,q.Z,Locomotion.Height(stance));
    public double Ground(Waypoint q)=>map.District?.Height(q.X,q.Z)??0;

    // Sample the continuous segment, including the final part from a fractional position
    // to the nearest node. A thin fence between two free cells is still a fence.
    public bool Clear(Waypoint from,Waypoint to)
    {
        int n=Math.Max(1,(int)Math.Ceiling(from.Distance(to)/.228));
        double dx=(to.X-from.X)/n,dz=(to.Z-from.Z)/n;
        double y=Ground(from),padding=.5*Math.Sqrt(dx*dx+dz*dz);
        for(int i=1;i<=n;i++)
        {
            double x=from.X+dx*(i-.5),z=from.Z+dz*(i-.5);
            if(x<.4 || z<.4 || x>map.Width-.4 || z>map.Depth-.4 ||
                !Physics.WalkPoint(map,x,z,padding,out double next,Locomotion.Height(stance)))return false;
            if(Math.Abs(next-y)>.28)return false;
            y=next;
        }
        return true;
    }

    // A horizontal graph node cannot distinguish a roof from the room underneath.
    // Follow the current floor continuously for a direct approach over steps or decks.
    internal bool SurfaceLine(Waypoint from,double floor,Waypoint to,out double endFloor)
    {
        endFloor=floor;
        int n=Math.Max(1,(int)Math.Ceiling(from.Distance(to)/.18));
        for(int i=1;i<=n;i++)
        {
            double x=from.X+(to.X-from.X)*i/n,z=from.Z+(to.Z-from.Z)*i/n;
            if(x<.4 || z<.4 || x>map.Width-.4 || z>map.Depth-.4 ||
                !Physics.Footing(map,x,z,endFloor,0,Locomotion.Height(stance),out var next,out _))return false;
            endFloor=next;
        }
        return true;
    }

    internal bool PlanFromFloor(Waypoint from,double floor,Waypoint to,List<Waypoint> path)
    {
        if(map.District?.Stairs.Count>0 && SurfaceLine(from,floor,to,out _))
        {
            path.Clear();
            path.Add(to);
            return true;
        }
        return Plan(from,to,path);
    }

    static Waypoint Point(int key)=>new(key%Stride,key/Stride);
    byte Edges(int key)
    {
        if(adjacent.TryGetValue(key,out byte flags))return flags;
        Waypoint a=Point(key);
        for(int i=0;i<steps.Length;i++)
        {
            var (dx,dz)=steps[i];
            if(Clear(a,a.Offset(dx,dz)))flags|=(byte)(1<<i);
        }
        adjacent[key]=flags;
        return flags;
    }
    int Snap(Waypoint pos)
    {
        int x=(int)Math.Round(pos.X),z=(int)Math.Round(pos.Z);
        double best=2.51;
        int choice=-1;
        for(int a=-2;a<=2;a++)for(int b=-2;b<=2;b++)
        {
            Waypoint q=new(x+a,z+b);
            double distance=pos.Distance(q);
            if(distance>=best || !Clear(pos,q))continue;
            best=distance;choice=(z+b)*Stride+x+a;
            if(best<.49)return choice;
        }
        return choice;
    }
    public bool Plan(Waypoint from,Waypoint end,List<Waypoint> path,int budget=5500)
    {
        path.Clear();
        if(!Free(from) || !Free(end))return false;
        if(Clear(from,end)){path.Add(end);return true;}
        if(revision!=map.Blocks.Count){adjacent.Clear();revision=map.Blocks.Count;}
        int start=Snap(from),goal=Snap(end);
        if(start<0 || goal<0)return false;
        best.Clear();open.Clear();
        best[start]=(-1,0);open.Enqueue(start,0);
        Waypoint finish=Point(goal);
        while(open.TryDequeue(out int key,out double priority) && budget-->0)
        {
            var prev=best[key];
            if(key==goal)
            {
                path.Add(end);
                for(int at=key;at>=0;at=best[at].previous)
                    if(path[^1].Distance(Point(at))>.001)path.Add(Point(at));
                path.Reverse();
                int write=0;
                for(int i=0;i<path.Count;)
                {
                    int next=Math.Min(i+10,path.Count-1);
                    while(next>i && !Clear(from,path[next]))next--;
                    from=path[next];
                    if(write==0 || path[write-1].Distance(from)>.001)path[write++]=from;
                    i=next+1;
                }
                path.RemoveRange(write,path.Count-write);
                return true;
            }
            if(priority>prev.cost+Point(key).Distance(finish)*1.13+.00001)continue;
            byte bits=Edges(key);
            for(int i=0;i<8;i++)
            {
                if((bits&(1<<i))==0)continue;
                int next=key+steps[i].dz*Stride+steps[i].dx;
                double cost=prev.cost+(i<4?1:1.414214);
                if(best.TryGetValue(next,out var old) && old.cost<=cost)continue;
                best[next]=(key,cost);
                open.Enqueue(next,cost+1.13*Point(next).Distance(finish));
            }
        }
        return false;
    }
}

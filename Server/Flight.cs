using System.Numerics;
using static Sdvig.Physics;

namespace Sdvig;

// A transient effect belongs to one live district. Never restore it on a new
// connection, nor apply it to a player in a different district.
public static partial class Simulation
{
    internal sealed class Flight(Player? owner,Specs stats,bool special,double start)
    {
        public readonly Player? Owner=owner;
        public readonly Specs Profile=stats;
        public readonly double Started=start;
        public readonly bool Special=special;
        public readonly List<(Vector3 From,Vector3 Ray)> Path=new(stats.Rays);
        public void Add(Vector3 from,Vector3 ray)=>Path.Add((from,ray));
        public int Hits;
        public bool RangeSoundSent;
        public int Points(int count)
        {
            int score=Profile.DamageForHits(Hits+count)-Profile.DamageForHits(Hits);
            Hits+=count;
            return Special?(score*4+2)/5:score;
        }
    }

    // Normalised avatar coordinates, in the same seven regions as the portrait.
    static int RegionOf(Vector3 point,double x,double feet,double z,double height,double yaw)
    {
        double h=(point.Y-feet)/height;
        double side=(point.X-x)*Math.Cos(yaw)+(point.Z-z)*Math.Sin(yaw);
        if(h>.84)return 0;
        if(h<.42)return side<0?5:6;
        if(Math.Abs(side)>.22)return side<0?3:4;
        return h<.61?2:1;
    }

    static void AdvanceFlights(World world,Sector map,IEnumerable<Player> group)
    {
        const float limit=48, stride=4.5f;
        for(int k=map.Flights.Count-1;k>=0;k--)
        {
            var f=map.Flights[k];
            var p=f.Owner;
            if(map.Time<=f.Started)continue;
            int tick=(int)Math.Round((map.Time-f.Started)/Step)-1;
            float travelled=tick*stride;
            if(travelled>=limit || tick<0 || p!=null && (p.Zone!=map.Id || !world.Online.Contains(p.Id)))
            {
                map.Flights.RemoveAt(k);
                continue;
            }
            float length=Math.Min(stride,limit-travelled);
            // Resolve all contacts in this step against the same snapshot.
            Dictionary<Target,(int Count,int Area)>? opponents=null;
            Dictionary<Player,(int Count,int Area)>? players=null;
            for(int i=f.Path.Count-1;i>=0;i--)
            {
                var (from,ray)=f.Path[i];
                var start=from+ray*travelled;
                if(p!=null)
                {
                    var (end,hit)=Trace(map,start,ray,length);
                    if(hit==null && travelled+length<limit && (end-start).Length()>=length-.0002f)continue;
                    // Endpoints can arrive in different frames. Sound the first plate
                    // contact, or the last miss if the whole group missed.
                    bool silent=false;
                    if(map.Id==-1 && f.Profile.Rays>1)
                    {
                        silent=f.RangeSoundSent || (hit==null && f.Path.Count>1);
                        if(!silent)f.RangeSoundSent=true;
                    }
                    world.Beams.Add((map.Id,new(p.Id,from.X,from.Y,from.Z,end.X,end.Y,end.Z,hit!=null,Final:true,Silent:silent)));
                    if(hit!=null)
                    {
                        opponents??=new();
                        var prev=opponents.GetValueOrDefault(hit);
                        int area=RegionOf(end,hit.X,hit.Y-Eye,hit.Z,1.79,hit.Rival?.Yaw??0);
                        opponents[hit]=(prev.Count+1,prev.Count>0?prev.Area:area);
                        p.Hits++;
                    }
                }
                else
                {
                    double best=Wall(map,start.X,start.Y,start.Z,ray.X,ray.Y,ray.Z,length);
                    Player? match=null;
                    foreach(var player in group)
                    {
                        if(player.Arriving || player.Down || player.Zone!=map.Id)continue;
                        double Mark(double h)=>Sphere(ray.X,ray.Y,ray.Z,player.X-start.X,
                            player.Feet+h*player.BodyHeight/1.79-start.Y,player.Z-start.Z,.39);
                        double d=Math.Min(Mark(1.48),Math.Min(Mark(.96),Mark(.43)));
                        if(d>=best)continue;
                        best=d;match=player;
                    }
                    if(match==null && best>=length && travelled+length<limit)continue;
                    if(match!=null)
                    {
                        players??=new();
                        var prev=players.GetValueOrDefault(match);
                        int area=RegionOf(start+ray*(float)best,match.X,match.Feet,match.Z,match.BodyHeight,match.Yaw);
                        players[match]=(prev.Count+1,prev.Count>0?prev.Area:area);
                    }
                }
                f.Path.RemoveAt(i);
            }
            if(opponents!=null)foreach(var (target,impact) in opponents)
                ApplyHit(world,map,p!,target,f.Points(impact.Count),impact.Area,f.Special,f.Profile.Mode);
            if(players!=null)foreach(var (player,impact) in players)
                FieldActions.Damage(world,map,player,(f.Points(impact.Count)+1)/2,impact.Area,f.Special);
            if(f.Path.Count>0)continue;
            if(map.Id<0 && p!=null)p.LastRangeHits=f.Hits;
            map.Flights.RemoveAt(k);
        }
    }
}

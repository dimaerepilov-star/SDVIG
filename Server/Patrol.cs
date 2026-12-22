namespace Sdvig;

// Durable group schedule. Only the group assignment, route and current leg are saved.
// The path to a particular stop is computed against the current open doors.
public sealed partial class Patrol
{
    public int Id {get;set;}
    public Waypoint[] Stops {get;set;}=[];
    public int Index {get;set;}
    public double Until {get;set;}
    public double LeftAt {get;set;}
    public int Laps {get;set;}
    public HashSet<Guid> Departed {get;set;}=[];
    public int Count {get;set;}
    public string Task {get;set;}="round";
    public double BusyUntil {get;set;}
    public int Origin {get;set;}
    public PatrolOutfitter? Outfitter {get;set;}
    public SupplyRun? Errand {get;set;}
    public int? Commander {get;set;}
    public double ElectionAt {get;set;}
    [System.Text.Json.Serialization.JsonInclude] internal Guid? VacatedLeader {get;set;}
    public bool Dispatched {get;set;}

    public static bool Valid(Sector m)
    {
        if(m.Targets==null || m.Targets.Any(t=>t==null || t.Condition is {} body && !body.Valid(t)))return false;
        if(m.Patrols==null)return m.Meeting==null;
        if(m.Id<=0 || m.Patrols.Count>24 || m.Targets==null || m.Targets.Count>48 || m.Reserve is <0 or >2 ||
            !double.IsFinite(m.ArrivalTime) || !PatrolMeeting.Valid(m))return false;
        int n=0;
        foreach(var p in m.Patrols)
        {
            if(p==null || p.Id!=++n || p.Stops is not {Length:>=2 and <=24} || p.Index<0 || p.Index>=p.Stops.Length ||
                p.Count is <1 or >6 || !double.IsFinite(p.BusyUntil+p.Until+p.LeftAt+p.ElectionAt) || p.ElectionAt<0 ||
                p.Commander is int id && !m.Targets.Any(t=>t.Id==id && t.Rival?.Team==p.Id) ||
                p.Stops.Any(q=>!double.IsFinite(q.X+q.Z) || q.X<0 || q.Z<0 || q.X>m.Width || q.Z>m.Depth))return false;
        }
        return m.Targets.All(t=>t!=null && (t.Rival is not {} a || t.Grade is >=0 and <=5 && t.Cut is >=0 and <=3 && t.Hat is (0 or 4 or 5) &&
            t.PackSize is (0 or 5 or 6) && (!t.Settled || t.Hp==0) && a.Team>0 && a.Team<=n &&
            a.Place>=0 && a.Place<m.Patrols[a.Team-1].Count && t.Origin>=0 && t.Origin<=8 &&
            t.Hp>=0 && t.Hp<=t.MaxHp && double.IsFinite(t.X+t.Y+t.Z+a.LastX+a.LastZ+a.Memory+a.Calm+a.Notice)));
    }

    static Waypoint ClearSpot(Sector map,Waypoint around,int number)
    {
        for(int i=0;i<32;i++)
        {
            double a=number*2.39+i*Math.PI*.25,d=i==0?0:1.75+i/8*1.72;
            var spot=around.Offset(Math.Cos(a)*d,Math.Sin(a)*d);
            if(map.Paths.Free(spot) && spot.Distance(new(map.StartX,map.StartZ))>13 &&
                !map.Targets.Any(t=>Waypoint.At(t).Distance(spot)<1.02))return spot;
        }
        return default;
    }

    static Waypoint[] Circuit(Sector m,Waypoint home,bool visiting)
    {
        var points=new List<Waypoint>{home};
        void Add(Waypoint pt)
        {
            if(pt.Distance(new(m.StartX,m.StartZ))>13 && m.Paths.Free(pt) &&
                !points.Any(n=>n.Distance(pt)<2))points.Add(pt);
        }
        if(m.Region>0 && m.District is {} d)
        {
            var b=d.Buildings.MinBy(v=>home.Distance(new((v.X1+v.X2)*.5,v.Z2+5)))!;
            double x=(b.X1+b.X2)*.5;
            if(visiting)Add(new(x,b.Z2+4));
            Add(new(x,(b.Z1+b.Z2)*.5));
            Add(new(x,b.Z1-3.5));
            int side=x>m.Width/2?-1:1;
            double edge=side<0?b.X1-4:b.X2+4;
            Add(new(edge,b.Z1-4));
            var lane=d.Trails.SelectMany(l=>l.Nodes).Select(n=>new Waypoint(n.X,n.Z))
                .Where(q=>q.Distance(home)<68 && q.X>26 && q.Z>26 && q.X<m.Width-26 && q.Z<m.Depth-26)
                .OrderBy(q=>q.Distance(new(edge,b.Z1))).FirstOrDefault();
            if(lane!=default)Add(lane);
            Add(new(edge,b.Z2+6));
        }
        else
        {
            foreach(var q in m.Bays.Where(b=>b.Id<=10).Select(b=>new Waypoint(b.X,b.Z))
                .Where(n=>home.Distance(n)>3).OrderBy(n=>n.Distance(home)).Take(3))Add(q);
        }
        if(points.Count==1)for(int i=0;i<6;i++)Add(home.Offset(Math.Cos(i)*5,Math.Sin(i)*5));
        if(points.Count==1)points.Add(home);
        return points.ToArray();
    }

    static Patrol Assign(Sector m,List<Target> members,int origin,bool visiting,bool special)
    {
        int id=m.Patrols!.Count+1;
        var start=Waypoint.Home(members[0]);
        var team=new Patrol{Id=id,Stops=Circuit(m,start,visiting),Count=members.Count,Origin=origin,
            Until=m.Time+.4+(id*3+m.Seed%7)%6,LeftAt=m.Time,Task=special?"post":visiting?"arrival":id%3==0?"supply":"round"};
        m.Patrols.Add(team);
        for(int i=0;i<members.Count;i++)
        {
            var t=members[i];
            var a=t.Rival!;
            a.Team=id;a.Place=i;
            if(a.PersistentId==Guid.Empty)a.PersistentId=Guid.NewGuid();
            a.Yaw=(t.Id*2.39+id*.53)%Math.Tau;
            t.Origin=origin;
            t.Visiting=visiting;
            if(special && i==0)
            {
                t.Chief=m.Region switch {2=>"Смотритель",4=>"Литейщик",5=>"Диспетчер",_=>"Старший"};
                t.Origin=m.Region;
            }
            a.InitializeMind(m,t);
            t.MaxHp=t.Hp=t.Chief==null?100:148;
            t.Y=Physics.Eye+m.Paths.Ground(Waypoint.At(t));
        }
        return team;
    }

    public static void Start(World w,Sector m)
    {
        if(m.Id<=0 || m.Patrols!=null || m.Caches!=null || w.Home==null || (m.Region==0 && w.Rules==null))return;
        if(m.Targets.All(t=>t.Rival==null))return;
        m.Patrols=[];
        if(m.Region>0)
        {
            int higher=m.Region switch{2=>4,4=>5,5=>8,_=>0};
            var pending=m.Targets.Where(t=>t.Rival!=null).ToList();
            while(pending.Count>0)
            {
                var leader=pending[0];
                var members=pending.Where(t=>Waypoint.Home(t).Distance(Waypoint.Home(leader))<4).Take(4).ToList();
                foreach(var t in members)pending.Remove(t);
                bool special=higher!=0 && m.Patrols.Count==0;
                while(members.Count<(special?4:2))
                {
                    var q=ClearSpot(m,Waypoint.Home(leader),members.Count);
                    if(q==default)break;
                    var extra=Target.At(m.Targets.Max(t=>t.Id)+1,"drone",q.X,q.Z,100);
                    m.Targets.Add(extra);members.Add(extra);
                }
                Assign(m,members,special?higher:m.Region,false,special);
            }
            m.Reserve=m.Region>=3?1:0;
            m.ArrivalTime=m.Time+105+(m.Seed%61);
        }
        else
        {
            // Assemble existing contract actors before the first visitor arrives.
            var rivals=m.Targets.Where(t=>t.Rival!=null).OrderBy(t=>t.Id==2?0:1).ToList();
            while(rivals.Count>0)
            {
                var primary=rivals[0];rivals.RemoveAt(0);
                var members=new List<Target>{primary};
                int amount=rivals.Count==3 || rivals.Count==1?2:3;
                while(members.Count<amount && rivals.Count>0)
                {
                    var point=ClearSpot(m,Waypoint.Home(primary),members.Count);
                    if(point==default)break;
                    var t=rivals.MinBy(t=>Waypoint.Home(t).Distance(point))!;
                    rivals.Remove(t);
                    t.X=t.HomeX=point.X;t.Z=t.HomeZ=point.Z;
                    members.Add(t);
                }
                Assign(m,members,0,false,false);
            }
            if(m.Goal=="drone")m.Required=Math.Max(1,(m.Targets.Count(t=>t.Rival!=null)*2+2)/3);
        }
    }

    static void Arrival(World w,Sector m,IEnumerable<Player> players)
    {
        if(m.Reserve<1 || m.Region==0 || m.Time<m.ArrivalTime)return;
        m.ArrivalTime=m.Time+25;
        if(m.Targets.Count>=45 || m.Targets.Count(t=>t.Hp>0)<3 || m.Patrols!.Count>=23)
        {m.Reserve=0;return;}
        foreach(var gate in Routes.Crossings(m))
        {
            var q=new Waypoint(gate.X,gate.Z);
            if(players.Any(p=>p.Zone==m.Id && q.Distance(new(p.X,p.Z))<95))continue;
            var arrivals=new List<Target>();
            for(int i=0;i<2;i++)
            {
                var pos=ClearSpot(m,q,i+1);
                if(pos==default)break;
                var t=Target.At(m.Targets.Max(t=>t.Id)+1,"drone",pos.X,pos.Z,100);
                m.Targets.Add(t);arrivals.Add(t);
            }
            if(arrivals.Count==0)continue;
            Assign(m,arrivals,gate.Id,true,false);
            foreach(var guest in arrivals)Salvage.Dress(m,guest,w.Rules);
            m.Reserve--;w.Changed=true;
            return;
        }
    }

    public static void Tick(World w,Sector m,IEnumerable<Player> players)
    {
        if(m.Patrols is {Count:>0})
        {
            if(w.Rules!=null)m.Patrols[0].Track(m,true);
            m.Patrols[0].HearPlayerShots(m,players);
        }
        Arrival(w,m,players);
        if(w.Rules!=null && w.Locker!=null && m.Region>0 && m.Caches!=null)SupplyRun.Schedule(w,m,players);
        PatrolMeeting.Tick(m);
        foreach(var team in m.Patrols!)
        {
            PatrolOutfitter.Prepare(w,m,team);
            if(team.Errand!=null || m.Air?.Called(team.Id)==true)continue;
            if(m.Time<team.Until || m.Time<team.BusyUntil)continue;
            int near=0,alive=0;
            foreach(var t in m.Targets)
            {
                if(t.Hp==0 || t.Rival?.Team!=team.Id)continue;
                alive++;
                if(Waypoint.At(t).Distance(team.Stops[team.Index])<3.12)near++;
            }
            if(alive==0)continue;
            if(near==alive || near>0 && m.Time>team.LeftAt+4.5 ||
                m.Time>team.LeftAt+Math.Max(22,team.Stops[team.Index].Distance(team.Stops[(team.Index+team.Stops.Length-1)%team.Stops.Length])*1.9))
            {
                if(team.Index==0 && team.Outfitter is {} store)
                    foreach(var t in m.Targets.Where(t=>t.Rival?.Team==team.Id && Waypoint.At(t).Distance(team.Stops[0])<3.12))
                        store.Shop(w,m,t);
                team.NextStop(w,m,near>0);
            }
        }
    }

    void NextStop(World w,Sector map,bool arrived)
    {
        // A stop belongs to the leg just completed. Pick the next leg and the
        // length of the break once, so reconnecting cannot re-roll either.
        int reached=Index;
        // A shared patrol requires both departure and arrival with the same partners.
        if(reached==0)Departed.Clear();
        var present=map.Targets.Where(t=>arrived && t.Hp>0 && t.Condition?.Unconscious!=true &&
            t.Rival is {Surrendered:false} r && r.Team==Id && r.PersistentId!=Guid.Empty &&
            Waypoint.At(t).Distance(Stops[reached])<3.12).Select(t=>t.Rival!).ToArray();
        if(reached==0)foreach(var member in present)Departed.Add(member.PersistentId);
        var shift=new ShiftCycle((double)w.ShiftTicks/ShiftCycle.Frequency);
        uint variant=unchecked((uint)(map.LootSeed+Id*37+Laps*11+reached*7+shift.Day));
        Index++;
        // After the opening survey the post stays close to its building.
        // A regular patrol can take a shorter circuit on subsequent rounds.
        if(Index==Stops.Length || Laps>0 && (Task=="post" && Index>=3 ||
            Task=="round" && Stops.Length>4 && Index==Stops.Length-1 && variant%3==0))
        {
            Index=0;Laps++;
            foreach(var member in present)
                if(Departed.Contains(member.PersistentId))
                    foreach(var partner in present)
                        if(partner!=member && Departed.Contains(partner.PersistentId))
                            member.SharedRuns[partner.PersistentId]=member.SharedRuns.GetValueOrDefault(partner.PersistentId)+1;
            Departed.Clear();
        }
        bool rest=arrived && reached==0 && Laps>0;
        if(rest)
        {
            foreach(var member in present)
                foreach(var mate in present)
                    if(member!=mate)
                        member.Bonds[mate.PersistentId]=Math.Min(1,member.Bonds.GetValueOrDefault(mate.PersistentId,.4)
                            +.02*member.Traits.Attachment);
        }
        bool inspect=arrived && !rest && reached!=0 && (Task=="post" || variant%3==1);
        double pause=rest?(shift.Sun<.1f?7.4:5.3):inspect?2.8:1.2;
        Until=map.Time+(arrived?pause+.55*(variant%5):.45);
        LeftAt=Until;
        BreakMode=rest?"rest":inspect?"inspect":"wait";
        if(!arrived || variant%4!=0 || map.Meeting!=null || map.Time<8)return;
        foreach(var t in map.Targets)
        {
            if(t.Hp<=0 || t.Rival is not {} speaker || speaker.Team!=Id || !speaker.AtEase(map) ||
                Waypoint.At(t).Distance(Stops[reached])>3.12)continue;
            speaker.Say(map,rest?"rest":inspect?"check":"round");
            break;
        }
    }

    public string BreakMode {get;set;}="wait";
}

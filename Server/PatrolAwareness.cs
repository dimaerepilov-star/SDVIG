using static Sdvig.Simulation;

namespace Sdvig;

public sealed partial class Rival
{
    // One observer's short-lived cue, never a link to a player's current transform.
    public int Suspect {get;set;}
    public int Recent {get;set;}
    public string Reaction {get;set;}="";
    public int Event {get;set;}
    public double At {get;set;}
    public double Morale {get;set;}=1;
    public double EvaluateAt {get;set;}
    public Waypoint Goal {get;set;}
    public int Level {get;set;}

    internal bool AtEase(Sector m)=>Focus==0 && Memory<=0 && Notice<=0 && Follow<=0 && Reload<=0 &&
        m.Time>=TrustUntil && m.Time>=Startle && m.Time>=Calm && m.Time>=Hesitate;

    internal void Say(Sector map,string line,double duration=1.18)
    {
        // Ordinary conversation must never silence a fresh reaction.
        bool chatter=Reaction is "greet" or "reply" or "rest" or "check" or "round" or "supply";
        if(map.Time<At+1.9 && Event>0 && !chatter)return;
        Reaction=line;At=map.Time;Event++;Gesture=duration;
    }
    void Signal(Sector m,Target t,int suspect,Waypoint observed,bool sighting)
    {
        if(m.Time<Called)return;
        Called=m.Time+7+.31*(t.Id%4);
        Say(m,sighting?"alarm":"hurt");
        foreach(var other in m.Targets)
        {
            if(other==t || other.Hp<=0 || other.Rival is not {Team:>0} listener || listener.Focus!=0)continue;
            double radius=other.Rival.Team==Team?22:14;
            double dx=other.X-t.X,dz=other.Z-t.Z;
            double d=dx*dx+dz*dz;
            if(d>radius*radius)continue;
            if(Physics.Wall(m,t.X,t.Y,t.Z,dx,other.Y-t.Y,dz,1)<.999 && d>20)continue;
            listener.Heard=t.Id+1;
            listener.Suspect=suspect;
            listener.LastX=observed.X;listener.LastZ=observed.Z;
            listener.Hesitate=m.Time+.28+(other.Id%4)*.13;
            listener.Memory=Math.Max(4.4,listener.Memory);
            listener.Notice=Math.Max(listener.Notice,.31);
            listener.TrustUntil=m.Time+8;
        }
    }

    Player? Observe(Sector m,Target t,IEnumerable<Player> players)
    {
        Player? candidate=null;
        double best=double.MaxValue;
        int seen=0;
        foreach(var p in players)
        {
            if(p.Zone!=m.Id || p.Down || p.Arriving)continue;
            double dx=p.X-t.X,dz=p.Z-t.Z;
            double dist=dx*dx+dz*dz;
            double radius=14+Level*1.35;
            if(dist>radius*radius)continue;
            bool walking=p.Keys.Forward!=0 || p.Keys.Right!=0;
            double audible=!walking?0:p.Sprint?10:p.Stance==0?4.7:1.55;
            bool facing=dist<2.8*2.8 || dx*Math.Sin(Yaw)+dz*Math.Cos(Yaw)>.37*Math.Sqrt(dist);
            if(!facing && dist>audible*audible)continue;
            if(Physics.Wall(m,t.X,t.Y,t.Z,dx,p.Feet+p.EyeHeight*.8064516129-t.Y,dz,1)<.999)continue;
            if(!facing)
            {
                if(Memory<.32 && Focus==0)
                {
                    LastX=Math.Round(p.X/3)*3;LastZ=Math.Round(p.Z/3)*3;
                    Memory=2.3;TrustUntil=m.Time+5;
                    Say(m,"listen",.6);
                }
                continue;
            }
            seen++;
            double score=dist*(Focus==p.Id?.3:1);
            if(score<best){best=score;candidate=p;}
        }
        Witnesses=seen;
        if(candidate==null)
        {
            Notice=Math.Max(0,Notice-Step*.63);
            if(Focus>0 && Memory>0){Recent=Focus;TrustUntil=m.Time+8.5;Say(m,"lost");}
            return null;
        }
        if(Suspect!=candidate.Id)
        {
            Suspect=candidate.Id;
            Notice=0;
        }
        if(Focus!=candidate.Id && Notice<1)
        {
            Notice=Math.Min(1,Notice+Step*(1.12+.128*Level)*(candidate.Stance==0?1:.71)*(best<16?1.66:1));
            LastX=candidate.X;LastZ=candidate.Z;
            Memory=2.4;
            if(Notice<1)return null;
        }
        if(Focus!=candidate.Id)
        {
            Heard=0;
            Signal(m,t,candidate.Id,new(candidate.X,candidate.Z),true);
        }
        TrustUntil=m.Time+9;
        m.Patrols![Team-1].BusyUntil=m.Time+4;
        return candidate;
    }

    public void React(Sector m,Target t,Player p,int amount)
    {
        if(t.Hp<=0)
        {
            foreach(var mate in m.Targets)
                if(mate!=t && mate.Hp>0 && mate.Rival is {} a && a.Team==Team && Waypoint.At(mate).Distance(Waypoint.At(t))<23)
                    a.Morale=Math.Max(.08,a.Morale-.36+.023*a.Level);
            return;
        }
        Morale=Math.Max(.05,Morale-.18-.001*amount);
        Startle=Math.Max(Startle,m.Time+.19);
        if(Focus==0)
        {
            Memory=3.6;
            // The disturbance belongs to this part of the level, not to an unseen source.
            LastX=t.X;LastZ=t.Z;TrustUntil=m.Time+8;
        }
        Signal(m,t,Focus,new(LastX,LastZ),false);
    }

    bool Pause(World w,Sector m,Target t,Patrol team,IEnumerable<Player> players)
    {
        Gesture=Math.Max(0,Gesture-Step);
        Level=Math.Clamp((t.Origin+1)/2+(w.Rules?.Difficulty??1),0,6);
        Mood=(int)((uint)(t.Id*71+m.Seed)%3);
        if(Startle>m.Time){Mode="flinch";Wind=0;return true;}
        if(Hesitate>m.Time && Focus==0){Mode="listen";return true;}
        if(Heard>0 && Hesitate>0)
        {
            Hesitate=0;Face(LastX-t.X,LastZ-t.Z);
            Say(m,"heard");
        }
        Morale=Math.Min(1,Morale+Step*.009);
        if(Morale<.46+.055*(Mood-1)-.047*Level && t.Chief==null && m.Time>=Recover)
        {
            Recover=m.Time+10;
            Calm=m.Time+3.4;
            Focus=0;Memory=0;Wind=0;
            Say(m,"back");
        }
        if(m.Time<Calm)
        {
            Mode="retreat";
            Walk(m,t,players,team.Stops[(team.Index+team.Stops.Length-1)%team.Stops.Length],2.96,.6);
            return true;
        }
        return false;
    }

    void Respond(Sector m,Target t,IEnumerable<Player> players,Player p)
    {
        if(Follow>0)return;
        if(EvaluateAt<=m.Time)
        {
            EvaluateAt=m.Time+1.26+.1*(t.Id%4);
            var here=Waypoint.At(t);
            var guess=new Waypoint(LastX,LastZ);
            int nearby=1;
            foreach(var mate in m.Targets)
                if(mate!=t && mate.Hp>0 && mate.Rival is {} r && r.Team==Team &&
                    (r.Focus==Focus || r.Suspect==Focus && r.Memory>0) && here.Distance(Waypoint.At(mate))<19)nearby++;
            bool separate=nearby>Witnesses && Place!=0;
            double best=double.MaxValue;
            Goal=here;
            for(int i=0;i<16;i++)
            {
                double angle=Math.Tau*(i%8)*.125+Place*.21;
                double length=i<8?2.16:4.7;
                var q=here.Offset(Math.Cos(angle)*length,Math.Sin(angle)*length);
                if(!m.Paths.Free(q) || !m.Paths.Clear(here,q))continue;
                double a=q.Distance(guess);
                double score=Math.Abs(a-(Mood==1?7:9));
                if(separate)
                    score+=.52*q.Distance(guess.Offset((Place%2==0?1:-1)*6.8,(Place==2?-1:1)*3));
                else if(Physics.Wall(m,q.X,m.Paths.Ground(q)+1.08,q.Z,guess.X-q.X,.21,guess.Z-q.Z,1)<.93)score-=4;
                foreach(var other in m.Targets)
                    if(other!=t && other.Hp>0 && other.Rival is {} mate && mate.Team==Team &&
                        mate.Goal.Distance(q)<1.9)score+=12;
                if(score<best){best=score;Goal=q;}
            }
        }
        if(Walk(m,t,players,Goal,2.38,.49))Mode="shift";
        else Mode="cover";
    }
}

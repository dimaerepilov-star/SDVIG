namespace Sdvig;

// A conversation is a local encounter, not a new destination. The director
// only sees residents and the sector clock. Both keep their existing routes.
public sealed record PatrolMeeting(int Speaker,int Listener,double Start)
{
    public bool Replied {get;set;}

    internal static bool Valid(Sector m)=>m.Meetings is >=0 and <=4 &&
        double.IsFinite(m.NextMeeting) && m.NextMeeting>=0 &&
        (m.Meeting is not {} talk || m.Meetings>0 && talk.Speaker!=talk.Listener &&
            talk.Start>=0 && talk.Start<=m.Time && talk.Find(m,talk.Speaker)?.Rival!=null &&
            talk.Find(m,talk.Listener)?.Rival!=null);

    Target? Find(Sector m,int id)=>m.Targets.Find(t=>t?.Id==id);
    internal Target? Partner(Sector m,int id)=>id==Speaker?Find(m,Listener):id==Listener?Find(m,Speaker):null;

    static bool Free(Sector m,Target t)
    {
        if(t.Hp<=0 || t.Condition?.Unconscious==true || t.Rival is not {Team:>0} a || !a.AtEase(m))return false;
        var team=m.Patrols![a.Team-1];
        return team.Errand==null && team.BusyUntil<=m.Time && m.Air?.Called(a.Team)!=true;
    }
    static bool Together(Sector m,Target a,Target b)
    {
        double x=b.X-a.X,y=b.Y-a.Y,z=b.Z-a.Z;
        return x*x+y*y+z*z<=4.5*4.5 && Physics.Wall(m,a.X,a.Y,a.Z,x,y,z,1)>=.999;
    }

    internal static void Tick(Sector m)
    {
        if(m.Meeting is {} talk)
        {
            double elapsed=m.Time-talk.Start;
            if(elapsed>=3.55 || talk.Find(m,talk.Speaker) is not {} a || talk.Find(m,talk.Listener) is not {} b ||
                !Free(m,a) || !Free(m,b) || !Together(m,a,b))
            {
                m.Meeting=null;
                return;
            }
            if(!talk.Replied && elapsed>=1.85)
            {
                talk.Replied=true;
                b.Rival!.Say(m,"reply");
            }
            return;
        }
        if(m.Time<8 || m.Time<m.NextMeeting || m.Meetings>=(m.Region==0?1:4))return;
        m.NextMeeting=m.Time+7;
        var residents=m.Targets.Where(t=>Free(m,t) && (t.Rival!.Event==0 || m.Time-t.Rival.At>3)).ToArray();
        if(residents.Length<2)return;
        // Give priority to separate groups passing one another. A pair from
        // the same group will only chat during an actual scheduled break.
        int start=(int)(unchecked((uint)(m.LootSeed+m.Meetings*13))%residents.Length);
        foreach(bool same in new[]{false,true})
        for(int i=0;i<residents.Length;i++)
        {
            var a=residents[(i+start)%residents.Length];
            if(same && m.Patrols![a.Rival!.Team-1].Until<=m.Time)continue;
            foreach(var b in residents)
            {
                if(a==b || (a.Rival!.Team==b.Rival!.Team)!=same || !Together(m,a,b))continue;
                m.Meeting=new PatrolMeeting(a.Id,b.Id,m.Time);
                m.Meetings++;
                m.NextMeeting=m.Time+46+(a.Id+b.Id)%19;
                a.Rival.Say(m,"greet");
                return;
            }
        }
    }
}

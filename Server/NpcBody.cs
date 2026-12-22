using System.Text.Json.Serialization;

namespace Sdvig;

// Old saves and untouched opponents need no extra state. The first hit
// materializes the same starting outfit whether or not gear loss is enabled.
public sealed class NpcBody
{
    public int[] Zones {get;set;}=[100,100,100,100,100,100,100];
    public int Coat {get;set;}
    public int Helmet {get;set;}
    public int Hits {get;set;}
    public int TreatedHit {get;set;}
    internal int TreatableZone()
    {
        if(State==Body.Final || Hits<=TreatedHit)return -1;
        int worst=-1;
        for(int i=0;i<Zones.Length;i++)
            if(Zones[i]<100 && (i<3 || Zones[i]>0) && (worst<0 || Zones[i]<Zones[worst]))worst=i;
        return worst;
    }

    public int Serious {get;set;}
    public double Clock {get;set;}
    public bool Recovered {get;set;}
    public int State {get;set;}
    [JsonIgnore] public bool Unconscious=>State==Body.Unconscious;
    [JsonIgnore] public double Mobility=>ActorActions.LegMobility(Zones[5],Zones[6]);
    [JsonIgnore] public bool Hands=>Zones[3]<45 || Zones[4]<45;
    public object View()=>new {Zones,State,Coat,Helmet};

    public bool Valid(Target t)=>t.Rival!=null && t.Kind=="drone" && Zones is {Length:7} &&
        Zones.All(z=>z is >=0 and <=100) && Coat is >=0 and <=100 && Helmet is >=0 and <=100 &&
        Hits>0 && TreatedHit>=0 && TreatedHit<=Hits && Serious>=0 && Serious<=Hits && Clock is >=0 and <=6 &&
        State is Body.Awake or Body.Unconscious or Body.Final && (State==Body.Final)==(t.Hp==0) &&
        Unconscious==(Clock>0) && (!Unconscious || !Recovered);

    internal static NpcBody Initial(Sector m,Target t)
    {
        var rng=new Random(unchecked(m.Seed*397+t.Id*151+71));
        return new(){Coat=t.Cut==0?0:rng.Next(18,86),Helmet=t.Hat==0?0:rng.Next(18,86)};
    }

    public static void Strike(Sector m,Target t,int power,int area,bool special)
    {
        if(t.Hp<=0 || t.Rival is not {} rival || power<=0 || area is <0 or >6)return;
        Rival.InterruptAid(m,t,"hit");
        var body=t.Condition??=Initial(m,t);
        int now=area==0?body.Helmet:body.Coat;
        int amount=Wardrobe.Resolve(t.Id,++body.Hits,area,power,area==0?t.Hat:t.Cut,t.Grade,special,ref now);
        if(area==0)body.Helmet=now;else body.Coat=now;
        body.Zones[area]=Math.Max(0,body.Zones[area]-2*amount);
        t.Hp=body.Zones[0]==0?0:Math.Max(0,t.Hp-amount);
        if(rival.Account is {} account)
        {
            if(area==0 && account.Helmet is {} helmet)account.Helmet=helmet with {Integrity=body.Helmet};
            if(area!=0 && account.Coat is {} coat)account.Coat=coat with {Integrity=body.Coat};
        }
        if(t.Hp==0)
        {
            body.Clock=0;body.State=Body.Final;
            return;
        }
        if(amount>=20 || body.Zones[area]==0)body.Serious++;
        if(body.Serious<2 || body.Recovered || body.Unconscious)return;
        body.State=Body.Unconscious;
        body.Clock=3.5+.35*(t.Id%4);
        rival.Mode="down";rival.Wind=rival.Follow=rival.Speed=rival.Gesture=0;
        rival.Focus=0;
    }

    internal bool Advance(Target t)
    {
        if(!Unconscious)return false;
        Clock=Math.Max(0,Clock-Simulation.Step);
        if(Clock>0)return true;
        // Wake once, without restoring health or resetting clothing wear.
        State=Body.Awake;Recovered=true;
        t.Rival!.Mode="watch";
        t.Timer=Math.Max(t.Timer,.65);
        return true;
    }
}

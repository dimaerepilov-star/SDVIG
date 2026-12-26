using System.Text.Json.Serialization;

namespace Sdvig;

// Game state, shared across every leg of the same expedition. The seven colour
// channels have the same ordering on the server, in the portrait and in reports.
public sealed class Body
{
    public const int Awake=0,Unconscious=1,Fallen=2,Final=3;
    public int[] Zones {get;set;}=[100,100,100,100,100,100,100];
    public int State {get;set;}
    public int Bleeding {get;set;}
    public int Serious {get;set;}
    public bool Revived {get;set;}
    public int Hits {get;set;}
    public int Ward {get;set;}
    public int Loan {get;set;}=LoadoutDraft.LoanIntegrity;
    public double Clock {get;set;}
    public double Loss {get;set;}
    public int[]? Report {get;set;}
    public int LastState {get;set;}

    [JsonIgnore] public double Mobility=>ActorActions.LegMobility(Zones[5],Zones[6]);
    [JsonIgnore] public bool Hands=>Zones[3]<45 || Zones[4]<45;
    [JsonIgnore] public bool Hurt=>Zones.Any(v=>v<100) || Bleeding!=0;
    [JsonIgnore] public int Fee=>Zones.Sum(v=>100-v)*160;
    public bool Valid(Player p)=>Zones is {Length:7} && Zones.All(v=>v>=0 && v<=100) && State is >=0 and <=3 &&
        (State==Awake)==!p.Down && (State==Awake || p.Zone>0) && (State!=Fallen || !Revived) &&
        Loan is >=0 and <=100 && Bleeding is >=0 and <=7 && Serious>=0 && Hits>=0 && double.IsFinite(Clock+Loss) &&
        Clock>=0 && Loss>=0 && p.Health is >=0 and <=100 && (Report==null ||
            Report.Length==7 && Report.All(n=>n>=0 && n<=100));

    public static Body Fresh(Player p)=>new(){Zones=Enumerable.Repeat(Math.Clamp(p.Health,1,100),7).ToArray(),
        State=p.Down?Unconscious:Awake,Clock=p.Down?RecoverySeconds(p.Health,0):0};

    public static double RecoverySeconds(int health,int serious) =>
        15+Math.Clamp((80-health)*.3+Math.Max(0,serious-2)*2,0,25);

    public void Begin()
    {
        Revived=false;Loan=LoadoutDraft.LoanIntegrity;
        Hits=Serious=Bleeding=State=Ward=0;
        Clock=Loss=0;
    }
    public void Back(Player p)
    {
        Report=Zones.ToArray();LastState=State;
        // A free playable baseline is immediate. The clinic clears the residual penalties.
        for(int i=0;i<7;i++)Zones[i]=Math.Max(Zones[i],46);
        p.Health=Math.Max(55,p.Health);
        Begin();
        p.DownTime=0;
    }

    public object View()=>new{Zones,State,Bleeding,Revived};
    public int Worst()
    {
        if(Bleeding>0)return Bleeding-1;
        int choice=0;
        for(int i=1;i<7;i++)if(Zones[i]<Zones[choice])choice=i;
        return choice;
    }
    public int Roll(int seed)
    {
        // Repeatable game rolls, including after a reconnect.
        int n=(int)((uint)(seed*311+Hits++*149+57)%100);
        return n switch {<5=>0,<33=>1,<54=>2,<66=>3,<78=>4,<89=>5,_=>6};
    }

    public static void Strike(World w,Player p,int power,int zone,bool bleed=false)
    {
        if(p.Body is not {} body || p.Down || p.Zone<=0 || zone is <0 or >6 || power<=0)return;
        int before=body.Zones[zone];
        body.Zones[zone]=Math.Max(0,before-power*2);
        p.SearchVersion++;
        p.Health=Math.Max(0,p.Health-power);
        body.Ward=zone+1;
        if(bleed && body.Bleeding==0)body.Bleeding=zone+1;
        if(power>=20 || body.Zones[zone]==0)body.Serious++;
        if(zone==0 && body.Zones[0]==0)body.Collapse(w,p,Final);
        else if(p.Health==0)body.Collapse(w,p,body.Revived?Final:Fallen);
        else if(body.Serious>=2 || p.Health<=19)body.Collapse(w,p,Unconscious);
        p.RecordCare(w,zone,before,"strike");
        w.Changed=true;
    }
    void Collapse(World w,Player p,int state)
    {
        State=state;
        Clock=state switch {Unconscious=>RecoverySeconds(p.Health,Serious),Final=>1.35,_=>0};
        p.Stop();p.DownTime=1;p.Action=null;p.SearchBox=0;p.AutoSearch=false;
        p.Grounded(true);
        if(State>=Fallen){p.Health=0;Bleeding=0;}
        foreach(var q in w.Players.Values)
        {
            if(q==p || q.Zone!=p.Zone || !w.Online.Contains(q.Id))continue;
            string status=state switch {Final=>"погиб",Fallen=>"нуждается в дефибрилляторе",_=>"без сознания"};
            w.Notices.Add(new(q.Id,p.Name+" "+status+".","bad"));
        }
        w.Changed=true;
    }
    public void Wake(World w,Player p,bool revived)
    {
        State=Awake;
        Clock=Loss=0;Serious=0;Bleeding=0;
        p.DownTime=0;
        if(revived){Revived=true;p.Health=26;}
        p.Stop();
        w.Notices.Add(new(p.Id,"Сознание вернулось. Проверь состояние по I.","ok"));
        w.Changed=true;
    }

    public bool Advance(World w,Player p)
    {
        // Check the connected roster every tick. A helper can still arrive from
        // another area, or leave the session while a rescue is pending.
        if(State==Fallen && w.Online.Count==1 && w.Online.Contains(p.Id))
            Collapse(w,p,Final);
        if(State==Final)
        {
            Clock=Math.Max(0,Clock-Simulation.Step);
            if(Clock==0){w.Return(p,false,true);return true;}
            return false;
        }
        if(State==Fallen)return false;
        if(Bleeding>0)
        {
            Loss+=Simulation.Step*(Zones[Bleeding-1]<30?2.45:1.24);
            if(Loss>=1)
            {
                Loss-=1;
                p.Health=Math.Max(0,p.Health-1);
                if(p.Health==0)Collapse(w,p,Revived?Final:Fallen);
                else if(p.Health<=19 && State==Awake)Collapse(w,p,Unconscious);
            }
        }
        else if(State==Unconscious)
        {
            Clock=Math.Max(0,Clock-Simulation.Step);
            if(Clock==0)Wake(w,p,false);
        }
        return false;
    }

    internal static int Restoration(string key)=>key switch{"bandage"=>8,"splint"=>55,_=>34};
    public void Apply(Player p,int area,string key)
    {
        if(area==Bleeding-1 && key!="splint"){Bleeding=0;Loss=0;}
        int previous=Zones[area];
        int increase=Restoration(key);
        int next=Math.Min(100,previous+increase);
        Zones[area]=next;
        p.Health=Math.Min(100,p.Health+Math.Max(1,(next-previous+1)/2));
        if(next>=70)Serious=Math.Max(0,Serious-1);
    }
}

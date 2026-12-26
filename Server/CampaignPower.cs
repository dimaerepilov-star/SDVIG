namespace Sdvig;

public sealed class CampaignPower
{
    static readonly (string Key,string Name,int Kw)[] Rooms=[
        ("workshop","Мастерская",1),("garage","Гараж",4),("clinic","Медпункт",3),
        ("kitchen","Кухня",2),("storage","Общий склад",1),("housing","Жильё",1)];
    static readonly int[] Capacity=[2,5,7,10,13,16];
    public List<string> Connected {get;set;}=["workshop","storage"];
    public HashSet<string> Tripped {get;set;}=[];
    public double Charge {get;set;}
    static bool Known(string key)=>Rooms.Any(r=>r.Key==key);
    public bool Valid()=>Connected!=null && Tripped!=null && Connected.Distinct().Count()==Connected.Count &&
        Connected.All(Known) && Tripped.All(k=>Known(k) && !Connected.Contains(k)) && Charge is >=0 and <=144;
    static bool Built(World w,string key)=>w.Locker!.Early.Works.GetValueOrDefault(key)?.Level>0;
    static int Level(World w)=>Math.Clamp(w.BaseLevel,0,5);
    public static double Solar(ShiftCycle sky)=>4d*sky.Sun*(1-sky.Cloud);
    static double Panels(World w)=>Built(w,"solar")?Solar(new(w.ClockMinutes)):0;
    static double Generation(World w)=>Capacity[Level(w)]+(Built(w,"grid")?4:0)+Panels(w);
    double Available(World w)=>Generation(w)+(Built(w,"battery") && Charge>0?3:0);
    static int Demand(World w,string key)=>key=="workshop"?Math.Max(1,Level(w)):Rooms.First(r=>r.Key==key).Kw;
    int Load(World w)=>Connected.Sum(k=>Demand(w,k));
    public bool Workshop=>Connected.Contains("workshop");
    public object? View(World w,Player p)
    {
        if(w.Rules==null || p.Zone!=0 || !UI06Atlas.Member(p))return null;
        return new {minutes=w.ClockMinutes,level=Level(w),workshop=Level(w),capacity=Generation(w),available=Available(w),
            canSwitch=EarlyBase.Near(w,p,HubStop.Power),
            load=Load(w),charge=Charge,battery=Built(w,"battery"),grid=Built(w,"grid"),water=Built(w,"water"),
            solar=Built(w,"solar"),solarKw=Panels(w),paused=p.Making!=null && !Workshop,
            rooms=Rooms.Select(r=>new {r.Key,r.Name,kw=Demand(w,r.Key),on=Connected.Contains(r.Key),
                order=Connected.IndexOf(r.Key)+1,reason=Tripped.Contains(r.Key)?"Перегрузка":""})};
    }
    public string? Check(string key,bool on)=>!Known(key)?"Неизвестное помещение.":
        Connected.Contains(key)==on?"Состояние уже изменилось.":null;
    public void Switch(World w,string key,bool on)
    {
        Tripped.Remove(key);
        if(on)Connected.Add(key);else Connected.Remove(key);
        Balance(w);
    }
    void Balance(World w)
    {
        while(Load(w)>Available(w))
        {
            Tripped.Add(Connected[^1]);
            Connected.RemoveAt(Connected.Count-1);
            w.Changed=true;
        }
    }
    public static double Stored(double charge,double surplusKw,double hours)=>
        Math.Clamp(charge+Math.Max(-3,surplusKw)*hours,0,144);
    public void Advance(World w,double minutes)
    {
        bool battery=Built(w,"battery");
        if(battery || Built(w,"solar"))Balance(w);
        if(!battery || minutes<=0)return;
        double hours=minutes/60;
        double surplus=Generation(w)-Load(w);
        if(surplus<0 && Charge<=-surplus*hours)
        {
            // Once the battery runs out, shed the excess load with zero available
            // discharge. Only the rest of the interval can recharge the battery.
            hours=Math.Max(0,hours-Charge/(-surplus));
            Charge=0;
            Balance(w);
            surplus=Generation(w)-Load(w);
        }
        Charge=Stored(Charge,surplus,hours);
    }
}

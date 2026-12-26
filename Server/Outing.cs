using System.Text.Json.Serialization;
using static Sdvig.Physics;

namespace Sdvig;

public record SitePoint(double X,double Y,double Z,string Name);

// One shared timetable per sector. No wall clock or host player is required.
public class Outing
{
    public static readonly SitePoint Lift=new(72,District.Below,43,"Грузовой подъёмник");
    public const int Wait=10,Window=135,Interval=180,ParcelValue=14*Rubles.Unit;
    public required SitePoint Panel { get; set; }
    public required SitePoint Exit { get; set; }
    public required SitePoint[] Stops { get; set; }
    public double Clock { get; set; }
    public bool Unlocked { get; set; }
    public bool Claimed { get; set; }
    public bool AirService {get;set;}
    public int NextDrop { get; set; }=1000;
    [JsonIgnore] public int Cycle => (int)Math.Max(0,Clock-Wait)/Interval;
    [JsonIgnore] public bool Available => !AirService && !Claimed && Clock>=Wait && Clock-Wait-Cycle*Interval<Window;
    [JsonIgnore] public double Remaining => Claimed?0:Clock<Wait?Wait-Clock:
        Wait+Cycle*Interval+(Available?Window:Interval)-Clock;
    [JsonIgnore] public SitePoint Stop => Stops[(Cycle+(Clock>=Wait&&!Available?1:0))%Stops.Length];

    public static void Prepare(Sector m)
    {
        if(m.Id<=0||m.District is not {} d||m.Outing!=null)return;
        var rng=new Random(m.Seed^67193);
        int route=rng.Next(3);
        SitePoint[] panels=[new(28,District.Roof,39,"Диспетчерская · 2 эт."),new(77,0,6,"Насосная"),new(130,District.Roof,42,"Крыша депо")];
        SitePoint[] exits=[new(22,0,64,"Западные ворота"),new(60,0,7,"Северные ворота"),new(126,0,63,"Восточные ворота")];
        SitePoint Hill(int x,int z,string name)
        {
            var cache=m.Drops.FirstOrDefault(b=>b.Id is 210 or 211 && Distance(x,z,b.X,b.Z)<1.7);
            if(cache!=null)x+=cache.X>=x?-2:2;
            return new(x,d.Height(x,z),z,name);
        }
        SitePoint[] stops=[
            Hill(18,88,"Западный холм"),Hill(126,91,"Восточный холм"),
            new(72,District.Below,50,"Развилка в подвале"),new(27,District.Top,48,"Терраса"),
            new(118,District.Roof,47,"Крыша депо")];
        rng.Shuffle(stops);
        m.Outing=new(){Panel=panels[route],Exit=exits[route],Stops=stops};
        // Extra first-aid bags are picked up explicitly. They never fill the inventory in passing.
        m.Drops.Add(new(300,17,58,1,Kind:"aid"));
        m.Drops.Add(new(301,131,45,1,Kind:"aid"));
        m.Drops.Add(new(302,72,26,1,Y:District.Below,Kind:"aid"));
        m.Drops.Add(new(303,85,42,1,Y:District.Roof,Kind:"aid"));
    }

    public void Advance(World w,Sector m,IEnumerable<Player> group)
    {
        if(AirService || Claimed || !group.Any(p=>p.Zone==m.Id&&!p.Arriving))return;
        bool before=Available;
        Clock+=Simulation.Step;
        if(before==Available)return;
        foreach(var p in group)
            w.Notices.Add(new(p.Id,Available?$"Срочный груз · {Stop.Name}. Заберите до отъезда.":"Отгрузка завершена. Следующая через 45 с."));
    }

    public object Snapshot(Locker? locker=null)=>new {Panel,Exit,Unlocked,Claimed,Available,Stop,Cycle,AirService,
        lift=locker==null?null:Lift,freeLift=locker?.Projects.Contains("lift")==true,
        seconds=(int)Math.Ceiling(Remaining),value=ParcelValue};

    public static bool Near(Player p,Sector m,double x,double y,double z,double distance)
    {
        if(Math.Abs(p.Y-y)>1.1||Distance(p.X,p.Z,x,z)>distance)return false;
        return Wall(m,p.X,p.Y+Eye,p.Z,x-p.X,y+.55-p.Y-Eye,z-p.Z,1)>=1;
    }

    public static int ExitAt(Player p,Sector m,bool automatic=false)
    {
        if(m.Outing!=null && p.Grid!=null && Math.Abs(p.Y-Lift.Y)<=.45 &&
            Distance(p.X,p.Z,Lift.X,Lift.Z)<=2)return 3;
        if(Math.Abs(p.Y)>.45)return 0;
        if(automatic){if(Evacuation.At(m,p) is {} e)return e.Id;}
        else if(Distance(p.X,p.Z,m.StartX,m.StartZ)<=2)return 1;
        if(m.Outing is {Unlocked:true} o && Distance(p.X,p.Z,o.Exit.X,o.Exit.Z)<=2)return 2;
        return 0;
    }
}

public record FieldPrompt(string Verb,int Id,string Label);
public record TripResult(int Sector,string Goal,string Outcome,string Exit,int Cargo,int Bonus,int Saved,int Lost,
    int Parcel,string Sample,int Rescues,int Seconds,bool Complete,Ingredient[]? Kept=null,Ingredient[]? LostItems=null,bool LostParcel=false,
    Ingredient[]? Personal=null,Ingredient[]? Returned=null,bool ScrapInStorage=false,int Contracts=0,long ContractPay=0)
{
    // Keep the historical report's unit counts. The parcel is paid separately.
    public long ScrapPayment => ScrapInStorage ? 0 : Rubles.Scrap(Cargo + Bonus + Saved);
}
public sealed class Work(string verb,int id,double seconds)
{
    [System.Text.Json.Serialization.JsonIgnore] public Command? InventoryCommand {get;init;}
    public string Verb { get; }=verb;
    public int Id { get; }=id;
    public int Item { get; init; }
    public string Supply {get;init;}="";
    public int Area {get;init;}
    public double Duration { get; }=seconds;
    public double Left { get; set; }=seconds;
}

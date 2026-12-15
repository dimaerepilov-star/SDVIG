namespace Sdvig;

// The request and its payout belong to the world. The visible attendant is not a player
// and never consumes a room slot. The yard uses coordinates relative to its south gate.
public sealed class ShiftDuty
{
    public record Job(string Key,int Qty,int Reward);
    static readonly Job[] Schedule=[new("powerCell",1,8*Rubles.Unit),new("airFilter",1,7*Rubles.Unit),new("seal",2,7*Rubles.Unit)];
    internal static IReadOnlyList<Job> Jobs=>Schedule;
    public const int Span=180;
    public static int Number(World w)=>1+(int)(w.ShiftTicks/(Span*ShiftCycle.Frequency));
    public static Job Current(World w)=>Schedule[(Number(w)-1)%Schedule.Length];
    public static object? Ticket(World w)
    {
        if(w.Rules!=null || w.Locker==null)return null;
        int serial=Number(w);
        var job=Current(w);
        return new {serial,job.Key,job.Qty,job.Reward,name=Goods.ByKey[job.Key].Name,
            paid=w.Locker.DutyPaid==serial,have=w.Locker.Total(job.Key)};
    }

    public double Position {get;set;}=3.95;
    double yaw=180,wave;
    bool moving;
    int greeted,revision;
    static double X(Sector map)=>map.Seed==Yard17.West?-2.78:2.78;
    public object Pose(Sector map)=>new {x=X(map),z=Math.Round(Position,3),yaw=Math.Round(yaw,1),moving,wave=wave>0};
    double Distance(Sector map,Player p)=>Physics.Distance(p.X,p.Z,map.StartX+X(map),map.StartZ-Position);
    public void Advance(World w)
    {
        var map=w.Maps[w.YardId];
        int period=Span*ShiftCycle.Frequency;
        if(w.ShiftTicks%period==0 || revision!=w.Locker!.Revision)
        {
            w.Changed=true;
            revision=w.Locker!.Revision;
        }
        wave=Math.Max(0,wave-Simulation.Step);
        Player? next=null;
        double nearest=3;
        foreach(var p in w.Players.Values)
        {
            if(p.Zone!=w.YardId || !w.Online.Contains(p.Id))continue;
            double distance=Distance(map,p);
            if(distance>=nearest)continue;
            next=p;nearest=distance;
        }
        if(next!=null)
        {
            moving=false;
            yaw=Math.Atan2(next.X-map.StartX-X(map),map.StartZ-next.Z-Position)*180/Math.PI;
            if(next.Id!=greeted){greeted=next.Id;wave=1.52;}
            return;
        }
        greeted=0;
        double target=w.ShiftTicks/(ShiftCycle.Frequency*9)%2==0?3.95:8.1;
        double step=Math.Clamp(target-Position,-1.16*Simulation.Step,1.16*Simulation.Step);
        moving=Math.Abs(step)>.000001;
        yaw=moving?(step>0?0:180):X(map)>0?-106:106;
        Position+=step;
    }

    public string? Deliver(World w,Player p,Command input)
    {
        if(w.Rules!=null)return "Эта заявка недоступна.";
        if(w.Home==null || w.Locker is not {} store || p.Zone!=Yard17.HomeId ||
            Distance(w.Maps[w.YardId],p)>2.85 || p.Lift>0)return "Подойди к дежурному у КПП.";
        int number=Number(w);
        if(input.Id!=number || store.DutyPaid==number)return "Заявка уже закрыта или сменилась.";
        var job=Current(w);
        if(store.Total(job.Key)<job.Qty)return "На общем складе не хватает деталей.";
        store.Spend(job.Key,job.Qty);
        store.Revision++;
        store.DutyPaid=number;
        wave=1.7;
        w.Balance+=job.Reward;
        w.Report($"{p.Name} закрыл заявку КПП. В кассу {Rubles.Gain(job.Reward)}");
        foreach(int id in w.Online)w.Notices.Add(new(id,w.Log[0],"ok"));
        store.Orders.Record(w,"duty",1,p.Name);
        return null;
    }
}

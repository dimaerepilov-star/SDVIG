namespace Sdvig;

public sealed partial class EarlyBase
{
    public record Contribution(int Owner,int Wallet,int Cash,List<Find> Personal,List<Find> Common)
    {
        public int Generation {get;init;}=1;
    }
    // A previous life has no live wallet or UI05 queue. Preserve its refund without
    // granting the successor access to the prior character's property.
    public List<Contribution> PreviousLifeRefunds {get;set;}=[];
    public sealed class Project
    {
        public int Revision {get;set;}
        public int Level {get;set;}
        public long Due {get;set;}
        public List<Contribution> Entries {get;set;}=[];
        public int Paid=>Entries.Sum(e=>e.Wallet+e.Cash);
        public int Total(string key)=>Entries.SelectMany(e=>e.Personal.Concat(e.Common)).Where(i=>i.Key==key).Sum(i=>i.Qty);
    }
    public Dictionary<string,Project> Works {get;set;}=[];
    public record Plan(string Key,string Name,int Price,int Desk,Ingredient[] Parts);
    public static readonly Plan[] Utilities=[
        new("battery","Аккумулятор",240000,HubStop.Workshop,[new("wire",1),new("plant_charger",1)]),
        new("solar","Солнечная установка",320000,HubStop.Workshop,[new("wire",1),new("plant_board",1)]),
        new("grid","Внешняя сеть",400000,HubStop.Workshop,[new("wire",1),new("relayUnit",1)]),
        new("water","Водопровод",160000,HubStop.Workshop,[new("plant_pipe",1),new("plant_valve",1)])
    ];
    static IEnumerable<Plan> Plans(Locker l)
    {
        var g=l.Garage;
        yield return new("garage","Гараж",g.Level==3?0:Garage.Levels[g.Level].Price,HubStop.Garage,g.Level==3?[]:Garage.Levels[g.Level].Parts);
        int level=l.Clinic.Level(l);
        yield return new("clinic","Медпункт",level==3?0:Clinic.Prices[level],HubStop.Clinic,level==3?[]:Clinic.Parts[level]);
        foreach(var plan in Utilities)yield return plan;
    }
    internal static bool Near(World w,Player p,int desk)=>p.Zone==0 && p.HubDesk==desk && w.Maps.TryGetValue(w.YardId,out var yard) &&
        HubStop.Near(yard.Seed==Yard17.West,p.X-yard.StartX,p.Y,yard.StartZ-p.Z)==desk;
    int Level(Locker l,Plan plan)=>plan.Key switch{"garage"=>l.Garage.Level,"clinic"=>l.Clinic.Level(l),_=>Works.GetValueOrDefault(plan.Key)?.Level??0};
    static int Legacy(Locker l,string key,string? part=null)=>key switch{
        "garage"=>part==null?l.Garage.Paid:l.Garage.Materials.GetValueOrDefault(part),
        "clinic"=>part==null?l.Clinic.Paid:l.Clinic.Materials.GetValueOrDefault(part),_=>0};
    static int Revision(Locker l,Plan plan,Project project)=>plan.Key=="garage"?l.Garage.Revision:project.Revision;
    static bool Full(Locker l,Plan plan,Project project)=>plan.Price>0 && project.Paid+Legacy(l,plan.Key)==plan.Price &&
        plan.Parts.All(i=>project.Total(i.Key)+Legacy(l,plan.Key,i.Key)==i.Qty);
    internal IEnumerable<object> Projects(World w,Player p)
    {
        var l=w.Locker!;
        foreach(var plan in Plans(l))
        {
            var a=Works.GetValueOrDefault(plan.Key)??new();
            yield return new {plan.Key,plan.Name,price=a.Level>0?0:plan.Price,paid=a.Paid+Legacy(l,plan.Key),
                level=Level(l,plan),revision=Revision(l,plan,a),near=Near(w,p,plan.Desk),ready=Full(l,plan,a) && a.Due==0,
                seconds=(int)Math.Max(0,(a.Due-w.ShiftTicks+ShiftCycle.Frequency-1)/ShiftCycle.Frequency),
                parts=plan.Parts.Select(i=>new{i.Key,i.Qty,paid=a.Total(i.Key)+Legacy(l,plan.Key,i.Key)})};
        }
    }
    public bool Active(string key)=>Works.TryGetValue(key,out var a) && (a.Entries.Count!=0 || a.Due!=0);
    string? ProjectCommand(World w,Player p,Request r,List<(bool Shared,Find Item)> items,ref Quote q,out Action? commit)
    {
        commit=null;
        var l=w.Locker!;
        var plan=Plans(l).FirstOrDefault(t=>t.Key==r.Key);
        var a=Works.GetValueOrDefault(r.Key)??new();
        if(plan==null || plan.Price==0 || a.Level>0 || a.Due!=0 || r.Id!=Revision(l,plan,a))return "Проект изменился.";
        void Update()
        {
            Works[r.Key]=a;a.Revision++;
            if(r.Key=="garage")l.Garage.Revision++;
        }
        switch(r.Action)
        {
            case "fund":
                if(r.Wallet<0 || r.Cash<0 || r.Wallet>p.Wallet || r.Cash>w.Balance ||
                    (long)r.Wallet+r.Cash+a.Paid+Legacy(l,r.Key)>plan.Price || r.Wallet+r.Cash==0 && items.Count==0)
                    return "Проверьте взнос и остаток проекта.";
                foreach(var group in items.GroupBy(t=>t.Item.Key))
                    if(plan.Parts.FirstOrDefault(i=>i.Key==group.Key) is not {} part ||
                        group.Sum(t=>t.Item.Qty)+a.Total(group.Key)+Legacy(l,r.Key,group.Key)>part.Qty)return "Проверьте состав взноса.";
                q=q with {Wallet=p.Wallet-r.Wallet,Cash=w.Balance-r.Cash,Lines=r.Lines};
                commit=()=>{
                    a.Entries.Add(new(p.Id,r.Wallet,r.Cash,items.Where(i=>!i.Shared).Select(i=>i.Item).ToList(),
                        items.Where(i=>i.Shared).Select(i=>i.Item).ToList()){Generation=p.Generation});
                    Update();
                };
                break;
            case "cancel":
                if(a.Entries.Count==0 && Legacy(l,r.Key)==0 && !plan.Parts.Any(i=>Legacy(l,r.Key,i.Key)>0))return "Нет взносов.";
                commit=()=>{
                    void Return(Player owner,Find item,bool shared)
                    {
                        if(!BaseStorage.TryDeposit(l,owner,item,shared))UI05Storage.Issue(w,shared?0:owner.Id,item,plan.Name);
                    }
                    foreach(var e in a.Entries)
                    {
                        var owner=w.Players.Values.Single(t=>t.Id==e.Owner);
                        if(owner.Generation==e.Generation)
                        {
                            owner.Wallet+=e.Wallet;
                            foreach(var item in e.Personal)Return(owner,item,false);
                            owner.BagRevision++;
                        }
                        else if(e.Wallet!=0 || e.Personal.Count!=0)
                            PreviousLifeRefunds.Add(e with {Cash=0,Common=[]});
                        w.Balance+=e.Cash;
                        foreach(var item in e.Common)Return(owner,item,true);
                    }
                    w.Balance+=Legacy(l,r.Key);
                    foreach(var part in plan.Parts)
                        for(int n=Legacy(l,r.Key,part.Key);n>0;n--)Return(p,l.Create(part.Key),true);
                    Clear(l,r.Key,a);Update();
                };
                break;
            case "build":
                if(!Near(w,p,plan.Desk))return "Подойдите к объекту на базе.";
                if(!Full(l,plan,a))return "Смета ещё не собрана.";
                commit=()=>{a.Due=w.ShiftTicks+4*ShiftCycle.Frequency;Update();};
                break;
            default:return "Неизвестный проект.";
        }
        return null;
    }
    static void Clear(Locker l,string key,Project a)
    {
        a.Entries.Clear();a.Due=0;
        if(key=="garage"){l.Garage.Paid=0;l.Garage.Materials.Clear();}
        if(key=="clinic"){l.Clinic.Paid=0;l.Clinic.Materials.Clear();}
    }
    public void Advance(World w)
    {
        foreach(var (key,a) in Works)
        {
            if(a.Due<=0)continue;
            if(a.Due>w.ShiftTicks)
            {
                if((a.Due-w.ShiftTicks)%ShiftCycle.Frequency==0)w.Changed=true;
                continue;
            }
            var l=w.Locker!;
            Clear(l,key,a);
            if(key=="garage"){l.Garage.Level++;l.Garage.Revision++;}
            else if(key=="clinic")
            {
                if(!l.Projects.Add(key))l.Clinic.Upgrades++;
                else l.Trade.Project(key);
                if(l.OrderKey==key)l.OrderKey="";
            }
            else a.Level++;
            a.Revision++;l.Revision++;w.Changed=true;w.CommitAfterTick=true;
            w.Report("Строительство завершено · "+Plans(l).First(t=>t.Key==key).Name);
        }
    }
}

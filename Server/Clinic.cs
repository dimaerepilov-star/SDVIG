namespace Sdvig;

public sealed class Clinic
{
    static readonly Ingredient[][] Parts=[
        Production.Recipes.Single(r=>r.Key=="clinic").Needs,
        [new("fasteners",2),new("cloth",4),new("tape",2)],
        [new("fasteners",4),new("cloth",8),new("tape",4)]
    ];
    static readonly int[] Prices=[64000,160000,320000];
    static readonly Ingredient[] Treatment=[new("cloth",2),new("tape",1)];
    static readonly Recipe[] Medicines=[
        new("bandage","Бинт","Останавливает кровотечение.",[new("cloth",1)]),
        new("splint","Шина","Для тяжёлых травм конечностей.",[new("bolts",1),new("tape",1)]),
        new("aid","Аптечка","Восстанавливает выбранную зону.",[new("cloth",2),new("tape",1)])
    ];
    public int Upgrades {get;set;}
    public int Paid {get;set;}
    public Dictionary<string,int> Materials {get;set;}=[];
    int Level(Locker locker)=>locker.Projects.Contains("clinic")?1+Upgrades:0;
    public bool Valid(Locker locker)
    {
        int level=Level(locker);
        return Upgrades is >=0 and <=2 && (level!=0 || Upgrades==0) && Materials!=null &&
            (level==3?Paid==0 && Materials.Count==0:Paid>=0 && Paid<=Prices[level] &&
             Materials.All(pair=>Parts[level].Any(i=>i.Key==pair.Key && pair.Value>0 && pair.Value<=i.Qty)));
    }
    public static IEnumerable<Recipe> Available(World w)=>w.Rules!=null && w.Locker is {} l && l.Clinic.Level(l)>=2?Medicines:[];
    public object View(World w)
    {
        int level=Level(w.Locker!);
        return new {level,Paid,price=level==3?0:Prices[level],
            parts=level==3?null:Parts[level].Select(i=>new{i.Key,i.Qty,paid=Materials.GetValueOrDefault(i.Key)}),
            medicines=Available(w),treatment=level==3?Treatment:null};
    }
    public string? Apply(World w,Player p,string verb,Transfer a)
    {
        var locker=w.Locker!;
        if(w.Rules==null || p.Zone!=0)return "Только на базе кампании.";
        if(verb=="clinicSelf")
        {
            if(a.Box!=-1 || p.Body is not {} body || a.Slot is <0 or >6)return "Выберите зону травмы.";
            int index=p.Stash.FindIndex(i=>i.Id==a.Item && i.Owner==0 && !i.Issued);
            if(index<0)return "Медикамент отсутствует в личном схроне.";
            var item=p.Stash[index];
            int area=a.Slot;
            if(item.Key is not ("bandage" or "aid" or "splint") ||
                item.Key=="bandage" && body.Bleeding!=area+1 ||
                item.Key=="splint" && (area<3 || body.Zones[area]>=45) ||
                item.Key=="aid" && area>=3 && body.Zones[area]==0 ||
                body.Zones[area]==100 && body.Bleeding!=area+1)return "Средство не подходит для выбранной зоны.";
            if(item.Qty==1)p.Stash.RemoveAt(index);else p.Stash[index]=item with {Qty=item.Qty-1};
            body.Apply(p,area,item.Key);
            w.Changed=true;
            return null;
        }
        int level=Level(locker);
        if(a.Box!=0)return "Выберите общий склад.";
        if(verb=="clinicTreat")
        {
            if(level!=3 || p.Body is not {Hurt:true})return "Полное лечение недоступно.";
            if(Production.Exchange(locker,Treatment) is {} error)return error;
            FieldCare.Restore(w,p);
            return null;
        }
        if(level==3 || a.Other!=level+1)return "Уровень проекта изменился.";
        var parts=Parts[level];
        switch(verb)
        {
            case "clinicFund":
                int qty=a.Quantity;
                if(qty<=0)return "Укажите взнос.";
                if(a.Code=="rubles")
                {
                    if(qty>w.Balance || qty>Prices[level]-Paid)return "Проверьте сумму взноса.";
                    w.Balance-=qty;Paid+=qty;
                }
                else
                {
                    var part=parts.FirstOrDefault(i=>i.Key==a.Code);
                    if(part==null || qty>part.Qty-Materials.GetValueOrDefault(a.Code) || qty>locker.Total(a.Code))
                        return "Проверьте материалы взноса.";
                    locker.Spend(a.Code,qty);
                    Materials[a.Code]=Materials.GetValueOrDefault(a.Code)+qty;
                }
                return null;
            case "clinicCancel":
                if(Paid==0 && Materials.Count==0)return "Взносов нет.";
                var before=locker.Items.ToArray();
                int next=locker.Next;
                foreach(var (key,count) in Materials)
                    for(int left=count;left>0;)
                    {
                        int n=Math.Min(left,Goods.ByKey[key].Cap);
                        if(!BaseStorage.TryDeposit(locker,p,new Find(next++,key,n),true))
                        {
                            locker.Items.Clear();locker.Items.AddRange(before);
                            return "Освободите место для возврата материалов.";
                        }
                        left-=n;
                    }
                locker.Next=next;w.Balance+=Paid;
                break;
            case "clinicFinish":
                if(Paid!=Prices[level] || parts.Any(i=>Materials.GetValueOrDefault(i.Key)!=i.Qty))
                    return "Нужны все материалы и деньги.";
                if(level==0)
                {
                    locker.Projects.Add("clinic");locker.Trade.Project("clinic");
                    if(locker.OrderKey=="clinic")locker.OrderKey="";
                }
                else Upgrades++;
                w.Report($"{p.Name} завершил улучшение медпункта до уровня {level+1}.");
                break;
            default:return "Неизвестная операция медпункта.";
        }
        Paid=0;Materials.Clear();return null;
    }
}

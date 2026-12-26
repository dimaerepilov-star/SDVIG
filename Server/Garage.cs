namespace Sdvig;

public sealed class Garage
{
    sealed record Upgrade(int Price,params Ingredient[] Parts);
    static readonly Upgrade[] Levels=[
        new(40000,new("bolts",4),new("wire",1),new("fuse",1)),
        new(120000,new("bolts",8),new("wire",3),new("fasteners",2)),
        new(280000,new("bearing",2),new("relayUnit",1),new("fasteners",4))
    ];
    public int Level {get;set;}
    public int Revision {get;set;}
    public int Paid {get;set;}
    public Dictionary<string,int> Materials {get;set;}=[];
    public static int Required(int id)=>id switch {1=>0,2 or 3=>1,4 or 5 or 6=>2,_=>3};
    public object View()=>new {Level,Revision,Paid,spaces=new[]{0,1,3,6}[Level],
        price=Level==3?0:Levels[Level].Price,
        parts=Level==3?null:Levels[Level].Parts.Select(i=>new{i.Key,i.Qty,paid=Materials.GetValueOrDefault(i.Key)})};
    public bool Valid()=>Level is >=0 and <=3 && Revision>=0 && Materials!=null &&
        (Level==3?Paid==0 && Materials.Count==0:
            Paid>=0 && Paid<=Levels[Level].Price && Materials.All(pair=>
                Levels[Level].Parts.Any(i=>i.Key==pair.Key && pair.Value>0 && pair.Value<=i.Qty)));

    public string? Apply(World w,Command cmd)
    {
        if(w.Rules==null || w.Locker is not {} locker || Level>=3 ||
            cmd.Id!=Level+1 || cmd.Rev!=Revision)return "Проект гаража изменился.";
        var step=Levels[Level];
        switch(cmd.Type)
        {
            case "garageFund":
                if(cmd.Stock is not {} contribution || contribution.Quantity<=0)return "Укажите взнос.";
                int qty=contribution.Quantity;
                if(contribution.Code=="rubles")
                {
                    if(qty>step.Price-Paid || qty>w.Balance)return "Проверьте сумму в кассе и остаток проекта.";
                    w.Balance-=qty;
                    Paid+=qty;
                }
                else
                {
                    var part=Array.Find(step.Parts,i=>i.Key==contribution.Code);
                    if(part==null || qty>part.Qty-Materials.GetValueOrDefault(part.Key) || locker.Total(part.Key)<qty)
                        return "Проверьте материалы на складе и остаток проекта.";
                    locker.Spend(part.Key,qty);
                    Materials[part.Key]=Materials.GetValueOrDefault(part.Key)+qty;
                }
                break;
            case "garageCancel":
                if(Paid==0 && Materials.Count==0)return "В проект ещё ничего не внесено.";
                w.Balance+=Paid;
                foreach(var (key,count) in Materials)
                    for(int left=count;left>0;)
                    {
                        int n=Math.Min(left,Goods.ByKey[key].Cap);
                        var refund=locker.Create(key,n);
                        var recipient=w.Players.Values.FirstOrDefault()??new Player();
                        if(!BaseStorage.TryDeposit(locker,recipient,refund,true))UI05Storage.Issue(w,0,refund,"Гараж");
                        locker.Revision++;
                        left-=n;
                    }
                Paid=0;Materials.Clear();
                break;
            case "garageFinish":
                if(Paid!=step.Price || step.Parts.Any(i=>Materials.GetValueOrDefault(i.Key)!=i.Qty))
                    return "Для завершения нужны все рубли и материалы.";
                Level++;Paid=0;Materials.Clear();
                w.Report($"Группа завершила улучшение гаража до уровня {Level}.");
                break;
            default:return "Неизвестная операция гаража.";
        }
        Revision++;
        locker.Revision++;
        w.Changed=true;
        return null;
    }
}

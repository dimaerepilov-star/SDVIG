namespace Sdvig;

public static class UnifiedTrade
{
    // The old supplier, medic and electrician keep their achievements at one desk each.
    static int Desk(int trader)=>trader switch {0=>0,1=>3,2=>2,_=>throw new ArgumentOutOfRangeException(nameof(trader))};
    internal static readonly Factions.Lot[] Additions=Production.Offers
        .Where(o=>o.Needs!=null || o.Key is "lamp" or "fuse" or "fasteners" or "cloth")
        .Select(o=>new Factions.Lot(o.Key is "lamp" or "fuse"?0:Desk(o.Trader),
            o.Key,o.Price,o.Limit,o.Trust*20,o.Qty){Legacy=o}).ToArray();

    public static void Restore(World w,Player p)
    {
        if(w.Rules==null || p.Relations is not {} book)return;
        var old=p.Career;
        for(int i=0;i<old.Contacts.Length;i++)
        {
            var contact=old.Contacts[i];
            int shop=Desk(i);
            var seat=book.Seats[shop];
            // Finish a different accepted task before changing its stage. Work calls
            // this again on completion. Never pay out a second time for old trust.
            if(!seat.Active && contact.Trust>seat.Stage)
            {
                seat.Score=Math.Min(100,seat.Score+20*(contact.Trust-seat.Stage));
                seat.Stage=contact.Trust;
            }
            if(!contact.Active)continue;
            var oldTask=Career.Merchants[i].Jobs[contact.Trust];
            // The electrician's light fixture now belongs to the director's task list.
            if(oldTask.Event=="lampUnit"){shop=0;seat=book.Seats[shop];}
            var task=Factions.Current(shop,seat);
            if(oldTask.Event!=task.Event)continue;
            seat.Active=true;
            seat.Done=Math.Max(seat.Done,contact.Done==oldTask.Target?task.Target:Math.Min(task.Target,contact.Done));
            contact.Active=false;
            contact.Done=0;
        }
        // A purchase of the same product at both counters has used both allowances.
        // Consume these counters once so a later restock survives another load.
        foreach(var (code,count) in old.Spent)
        {
            var lot=Additions.FirstOrDefault(l=>l.Legacy!.Code==code) ??
                Factions.Lots.Single(l=>l.Key==code);
            book.Bought[lot.Code]=Math.Min(lot.Limit,book.Bought.GetValueOrDefault(lot.Code)+count);
        }
        old.Spent.Clear();
    }
}

// Personal affiliations and purchase limits live on the profile, even in a shared world.
public sealed class Standing
{
    public int Score {get;set;}
    public int Stage {get;set;}
    public int Done {get;set;}
    public bool Active {get;set;}
    public int Demand {get;set;}
}

public sealed class Relations
{
    public const int BaseReserve=2;
    public List<Consignment> Reserved {get;set;}=[];
    public Standing[] Seats {get;set;}=[new(),new(),new(),new()];
    public Dictionary<string,int> Bought {get;set;}=[];
    public Dictionary<string,int> BaseUsed {get;set;}=[];
    public bool Papers {get;set;}
    public int Supply {get;set;}

    public bool Valid()
    {
        if(Seats?.Length!=4 || Bought==null || BaseUsed==null || Reserved==null || Reserved.Count>4 || Supply<0)return false;
        for(int i=0;i<Seats.Length;i++)
        {
            var s=Seats[i];
            if(s==null || s.Score is <-100 or >100 || s.Stage is <0 or >1000000 || s.Done<0 ||
               s.Demand is <0 or >3 || s.Done>(s.Active?Factions.Current(i,s).Target:0))return false;
        }
        return Bought.All(k=>Factions.Catalog.Any(l=>l.Code==k.Key && k.Value>0 && k.Value<=l.Limit)) &&
            BaseUsed.All(k=>k.Value is >0 and <=BaseReserve && Factions.Catalog.Any(l=>l.Code==k.Key && l.Basic));
    }
    internal int ReserveLeft(Factions.Lot lot)=>BaseReserve-BaseUsed.GetValueOrDefault(lot.Code);
    public bool Restock()
    {
        bool used=Bought.Count>0 || Papers || Seats.Any(s=>s.Demand>0);
        Bought.Clear();Papers=false;Supply++;
        foreach(var seat in Seats)seat.Demand=0;
        return used;
    }
}

public static partial class Factions
{
    const int PaperReward=88000;
    static (int Gain,int Loss,int Change) Journal(Relations book,LocalTrade trade,int shop)
    {
        if(shop is not (0 or 2))return default;
        return (Math.Min(25,100-book.Seats[shop].Score),Math.Min(15,100+book.Seats[2-shop].Score),
            Math.Max(-6,-100-trade.Relation(0,2)));
    }
    public record Union(string Name,string Title,string Interest,Objective[] Jobs);
    public static readonly Union[] All=[
        new("Заводская дирекция","Директор","Материалы и производство",[
            new("scrap","Доставь через выход металлолом.",5),
            new("fasteners","Изготовь на базе монтажный набор."),
            new("contract","Выполни принятое задание района."),
            new("lampUnit","Изготовь светильник на базе."),
            new("district4","Эвакуируйся с Завода.")]),
        new("Охрана предприятия","Комендант","Грузы и снаряжение",[
            new("contract","Выполни принятое задание района."),
            new("search","До конца обыщи контейнеры.",4),
            new("district2","Эвакуируйся со Складов."),
            new("parcel","Доставь посылку или покинь район через северо-восточный выход."),
            new("district5","Эвакуируйся со Станции.")]),
        new("Вольные","Барыга","Снаряжение и редкие вещи",[
            new("search","До конца обыщи контейнеры.",2),
            new("district3","Эвакуируйся из Рабочего посёлка."),
            new("contract","Выполни два принятых задания районов.",2),
            new("gate","Покинь район через северо-восточный выход."),
            new("district6","Эвакуируйся из Леса.")]),
        new("Медицинская служба","Доктор","Медицина и первая помощь",[
            new("search","Проверь содержимое контейнеров.",3),
            new("covered","Вынеси вещь в гермочехле."),
            new("district3","Эвакуируйся из Рабочего посёлка."),
            new("contract","Выполни два принятых задания районов.",2),
            new("district7","Эвакуируйся из Управления.")])
    ];
    static readonly Objective Recovery=new("contract","Восстанови доверие. Выполни принятое задание района.");
    public static Objective Current(int shop,Standing s)=>s.Stage<All[shop].Jobs.Length?
        All[shop].Jobs[s.Stage]:StashCases.Hard(s.Stage)?new("contract","Выполни три принятых задания районов.",3):Recovery;
    internal static int Reward(Standing seat)=>seat.Stage>=5?32000:32000+seat.Stage*8000;
    public static int Shop(int region)=>region switch {2 or 5=>1,3=>3,6 or 8=>2,_=>0};
    public static int Threshold(int region)=>region switch {1=>0,2 or 3=>20,4 or 5=>40,6 or 7=>60,_=>80};
    public static string Level(int score)=>score switch {
        <-60=>"Враждебное",<-20=>"Недоверие",<20=>"Нейтральное",<40=>"Знакомый",
        <60=>"Надёжный",<80=>"Свой",_=>"Союзник"
    };

    public static void Record(World w,Player p,string action,int amount=1)
    {
        if(p.Relations is not {} book || amount<=0)return;
        for(int i=0;i<4;i++)
        {
            var seat=book.Seats[i];
            if(!seat.Active)continue;
            var task=Current(i,seat);
            if(!task.Matches(action) || seat.Done>=task.Target)continue;
            seat.Done=Math.Min(task.Target,seat.Done+amount);
            if(seat.Done==task.Target)w.Notices.Add(new(p.Id,"Поручение выполнено · "+All[i].Title,"ok"));
            w.Changed=true;
        }
    }

    static string? Work(World w,Player p,int shop,string verb,Transfer a)
    {
        var book=p.Relations!;
        var seat=book.Seats[shop];
        if(a.Other!=seat.Stage)return Stale;
        if(verb=="join" && !seat.Active)
        {
            seat.Active=true;
            w.Notices.Add(new(p.Id,"Принято · "+All[shop].Title,"ok"));
        }
        else if(verb=="collect" && seat.Active && seat.Done==Current(shop,seat).Target)
        {
            if(StashCases.Reward(shop,seat.Stage) is {} prize && StashCases.Grant(w,p,prize) is {} error)return error;
            int earned=Reward(seat);
            p.Wallet+=earned;
            UI06Atlas.Record(w,p,"history",All[shop].Title,Current(shop,seat).Label+" · "+Rubles.Gain(earned),All[shop].Name,"Завершено");
            seat.Active=false;seat.Done=0;seat.Stage++;
            seat.Score=Math.Min(100,seat.Score+20);
            UnifiedTrade.Restore(w,p);
            Routes.CheckTrust(w,p);
            w.Notices.Add(new(p.Id,$"{All[shop].Title} · {Rubles.Gain(earned)}   /   Репутация {seat.Score}","ok"));
        }
        else if(verb=="papers" && shop is 0 or 2 && !book.Papers)
        {
            var journal=p.Stash.FirstOrDefault(i=>i.Id==a.Item && i.Key=="plant_notebook");
            if(journal==null)return Stale;
            var trade=w.Locker!.Trade;
            var preview=Journal(book,trade,shop);
            p.Stash.Remove(journal);
            trade.Change(0,2,preview.Change);
            book.Papers=true;
            seat.Score+=preview.Gain;
            book.Seats[2-shop].Score-=preview.Loss;
            p.Wallet+=PaperReward;
            Routes.CheckTrust(w,p);
            w.Notices.Add(new(p.Id,$"Журнал передан · {All[shop].Title}   /   {Rubles.Gain(PaperReward)}","ok"));
        }
        else return Stale;
        return null;
    }
}

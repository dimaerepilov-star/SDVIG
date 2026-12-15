namespace Sdvig;

public record Objective(string Event,string Label,int Target=1)
{
    // The old progression steps must remain achievable without a random flight.
    public bool Matches(string action)=>Event==action || Event=="parcel" && action=="gate";
}
public record Merchant(string Name,string Role,Objective[] Jobs);
public record Practice(string Name,string Action,string Effect,int[] Marks);

public class Contact
{
    public int Trust {get;set;}
    public bool Active {get;set;}
    public int Done {get;set;}
}

// Stored on one profile. A contract refreshes only the shares of its participants.
public class Career
{
    public static readonly Merchant[] Merchants=[
        new("Глеб Титов","Снабженец",[
            new("scrap","Вывези металлолом через любой выход.",5),
            new("fasteners","Изготовь монтажный набор на базе.")]),
        new("Вера Соколова","Фельдшер",[
            new("search","До конца обыщи два контейнера.",2),
            new("covered","Вынеси вещь в гермочехле через любой выход.")]),
        new("Антон Лисов","Электрик",[
            new("lampUnit","Изготовь светильник на базе."),
            new("gate","Вернись через ворота, открытые с пульта.")])
    ];
    public static readonly Practice[] Skills=[
        new("Обыск","Полностью обыщи ящик, шкаф или сумку.","Каждый уровень ускоряет осмотр. При совместном обыске важен навык самого опытного.",[3,8,16]),
        new("Переноска","Доставь металлолом на базу. Бонусы не учитываются.","Каждый уровень добавляет 500 г к лимиту веса.",[12,35,80]),
        new("Первая помощь","Используй аптечки или поднимай напарников.","Каждый уровень сокращает время помощи на 0,2 с.",[2,6,12])
    ];
    public Contact[] Contacts {get;set;}=[new(),new(),new()];
    public Dictionary<string,int> Spent {get;set;}=[];
    public int[] Totals {get;set;}=[0,0,0];

    public int Left(Offer lot)=>lot.Limit-Spent.GetValueOrDefault(lot.Code);
    public int Rank(int skill)
    {
        int n=0;
        foreach(int mark in Skills[skill].Marks)if(Totals[skill]>=mark)n++;
        return n;
    }
    public int CapacityBonus=>Rank(1)*500;
    public int SearchTicks=>Salvage.TicksPerFind-Rank(0);
    public double AidSeconds(double normal)=>normal-.2*Rank(2);
    public double HealSeconds(bool down)=>AidSeconds(down?3:1.6);

    public static string? Errand(World w,Player p,Command cmd)
    {
        if(w.Rules!=null || w.Locker==null || cmd.Id<0 || cmd.Id>=Merchants.Length)return "Выбери торговца.";
        var shop=Merchants[cmd.Id];
        var contact=p.Career.Contacts[cmd.Id];
        if(contact.Trust!=cmd.Rev || contact.Trust>=shop.Jobs.Length)return "Поручение уже изменилось.";
        if(!contact.Active && cmd.Text=="accept")
        {
            contact.Active=true;
            w.Notices.Add(new(p.Id,"Поручение принято   /   "+shop.Name,"ok"));
        }
        else if(contact.Active && cmd.Text=="complete" && contact.Done==shop.Jobs[contact.Trust].Target)
        {
            contact.Active=false;
            contact.Done=0;
            contact.Trust++;
            Routes.CheckTrust(w,p);
            w.Notices.Add(new(p.Id,$"{shop.Name}   /   Репутация {contact.Trust}. Открыта новая партия.","ok"));
        }
        else return "Проверь условия поручения.";
        w.Changed=true;
        return null;
    }

    // Only completed server actions contribute. No progress is accepted from a client.
    public static void Record(World w,Player p,string action,int amount=1,bool shared=true)
    {
        if(w.Locker==null || amount<=0)return;
        var book=p.Career;
        int skill=action switch {"search"=>0,"scrap"=>1,"aid"=>2,_=>-1};
        if(skill>=0)
        {
            var spec=Skills[skill];
            int old=book.Rank(skill);
            if(old<spec.Marks.Length)
            {
                book.Totals[skill]=Math.Min(spec.Marks[^1],book.Totals[skill]+amount);
                w.Changed=true;
                if(old!=book.Rank(skill))
                    w.Notices.Add(new(p.Id,$"{spec.Name}   /   Уровень {book.Rank(skill)}","ok"));
            }
        }
        if(w.Rules==null)for(int i=0;i<Merchants.Length;i++)
        {
            var slot=book.Contacts[i];
            if(!slot.Active)continue;
            var merchant=Merchants[i];
            var job=merchant.Jobs[slot.Trust];
            if(!job.Matches(action) || slot.Done>=job.Target)continue;
            slot.Done=Math.Min(job.Target,slot.Done+amount);
            w.Changed=true;
            if(slot.Done==job.Target)w.Notices.Add(new(p.Id,"Сдай поручение   /   "+merchant.Name,"ok"));
        }
        Factions.Record(w,p,action,amount);
        if(shared)w.Locker.Orders.Record(w,action,amount,p.Name);
    }

    public bool Valid()
    {
        if(Contacts?.Length!=Merchants.Length || Totals?.Length!=Skills.Length || Spent==null)return false;
        for(int i=0;i<Contacts.Length;i++)
        {
            var c=Contacts[i];var jobs=Merchants[i].Jobs;
            if(c==null || c.Trust<0 || c.Trust>jobs.Length || c.Done<0)return false;
            if(c.Active ? c.Trust==jobs.Length || c.Done>jobs[c.Trust].Target : c.Done!=0)return false;
        }
        for(int i=0;i<Totals.Length;i++)if(Totals[i]<0 || Totals[i]>Skills[i].Marks[^1])return false;
        return Spent.All(pair=>pair.Value>0 && Production.Offers.Any(o=>o.Code==pair.Key && pair.Value<=o.Limit));
    }
}

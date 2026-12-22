namespace Sdvig;

// Prices are whole roubles. Only the server can debit a purse or award a contract.
public static class Economy
{
    const long MaxSavedBalance = 9_000_000_000_000_000;
    public static void Restore(World w)
    {
        static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok)
        {
            if(!ok)throw new InvalidDataException("Не удалось однозначно определить денежные суммы. Исходный мир сохранён.");
        }
        try
        {
            int scale=w.Version switch { <=11=>Rubles.Unit,12=>80,_=>1 };
            if(w.Version<=11)
            {
                Require(w.Balance==0 && w.LegacyAlloy is null or >=0);
                w.Balance=w.LegacyAlloy??0;
                w.LegacyAlloy=null;
            }
            else Require(w.LegacyAlloy==null);
            checked
            {
                w.Balance*=scale;
                Require(w.Balance is >=0 and <=MaxSavedBalance);
                var people=w.Players.Values.Select(p=>p.Id).ToHashSet();
                if(w.Courtyard is {} yard)Require(yard.Contributors!=null && yard.Contributors.IsSubsetOf(people));
                foreach(var p in w.Players.Values)
                {
                    Require(p.Wallet is >=0 and <=MaxSavedBalance && (scale==1 || p.Wallet==0));
                    p.Delivered*=scale;
                    Require(p.Delivered is >=0 and <=MaxSavedBalance);
                    if(p.LastTrip is {} trip)
                    {
                        Require(trip.Parcel>=0);
                        p.LastTrip=trip with {Parcel=trip.Parcel*scale};
                    }
                }
                foreach(var map in w.Maps.Values)
                {
                    if(w.Version==12)Require(map.Reward%100==0);
                    map.Reward*=scale;
                    Require(map.Reward>=0 && map.Contributors!=null && map.Contributors.IsSubsetOf(people));
                    var bonus=map.ExitBonus;
                    Require(bonus!=null && bonus.All(pair=>map.Complete && map.Contributors.Contains(pair.Key) && pair.Value>=0) &&
                        bonus.Values.Sum(x=>(long)x)<=map.Reward/4 && (bonus.Count==0 || scale==1));
                }
            }
        }
        catch(OverflowException ex){throw new InvalidDataException("Денежная сумма выходит за допустимые пределы.",ex);}
    }

    static void Credit(World w,Player p,int amount,string subject)
    {
        if(amount<=0)return;
        p.Wallet=checked(p.Wallet+amount);
        string note=$"{subject} · {Rubles.Gain(amount)}";
        w.Notices.Add(new(p.Id,note,"ok"));
        w.Report($"{p.Name} · {note}");
    }

    public static void PayCrew(World w,HashSet<int> ids,int reward,string subject,Sector? field=null,int? districtId=null)
    {
        // Old browser-only worlds have no store or personal inventory.
        if(w.Locker==null){w.Balance+=reward;return;}
        var crew=w.Players.Values.Where(p=>ids.Contains(p.Id)).OrderBy(p=>p.Id).ToArray();
        if(crew.Length==0)
        {
            // A legacy in-progress objective may have no recorded participants.
            w.Balance+=reward;
            w.Report($"{subject} · выплата смене {Rubles.Gain(reward)}");
            return;
        }
        int held=field==null?0:reward/4;
        int districtShare=0;
        if(districtId.HasValue)
        {
            int rate=90-10*Math.Min(crew.Length,4);
            districtShare=(int)(((long)reward*rate+50)/100);
            w.Balance+=((long)reward*20+50)/100;
        }
        for(int i=0;i<crew.Length;i++)
        {
            int Share(int total)=>total/crew.Length+(i<total%crew.Length?1:0);
            int after=Share(held);
            int now=districtId.HasValue?districtShare:Share(reward)-after;
            Credit(w,crew[i],now,subject);
            if(districtId is int contract)
            {
                if(crew[i].Zone>0)crew[i].RaidContractPay+=now;
                if(now>0 && !w.Online.Contains(crew[i].Id))
                {
                    var payments=crew[i].OfflinePayments;
                    payments.Insert(0,new(contract,now));
                    if(payments.Count>3)payments.RemoveAt(3);
                }
            }
            if(field!=null && after>0)field.ExitBonus.Add(crew[i].Id,after);
        }
    }

    public static void SettleExit(World w,Player p,Sector field)
    {
        if(field.ExitBonus.Count==0 || !field.Complete)return;
        foreach(var (id,amount) in field.ExitBonus)
            Credit(w,w.Players.Values.Single(member=>member.Id==id),amount,$"Вывоз · контракт №{field.Id}");
        field.ExitBonus.Clear();
        w.Report($"{p.Name} вывез результат контракта №{field.Id}. Доплата распределена.");
    }

    public static string? Fund(World w,Player p,int amount)
    {
        if(amount<=0 || amount>p.Wallet)return "Проверь сумму взноса и свой кошелёк.";
        p.Wallet-=amount;
        w.Balance+=amount;
        w.Report($"{p.Name} внёс в кассу базы {Rubles.Format(amount)}");
        w.Notices.Add(new(p.Id,$"Взнос в кассу · {Rubles.Format(amount)}","ok"));
        return null;
    }
}

namespace Sdvig;

// A drawing has no sale value. A preview belongs only to the range. Only inventory
// instances may be equipped outside the range, with one non-transferable fallback.
public static class LoadoutDraft
{
    public const int LoanIntegrity=35;
    static readonly Part Loan=new(0,"shift",0,0,0,0);
    public static Part[] Free()=>[Loan];
    public static bool Issued(Part[]? parts)=>parts is {Length:1} && parts[0]==Loan;
    public static readonly Variant Basic=new(0,"shift","Смена","Базовый комплект. Выдаётся на вылазку.");
    public static Part[] Table(World w,Player p)=>p.Draft??w.Rack;
    public static int Revision(World w,Player p)=>p.Draft==null?w.RackRevision:p.DraftRevision;
    public static void Change(World w,Player p,bool modern,Part[] parts)
    {
        if(modern && p.Draft!=null)
        {
            p.Draft=parts;p.DraftRevision++;
            w.Changed=true;
        }
        else w.Replace(modern,parts);
    }
    public static void Restore(World w)
    {
        if(w.Rules==null || w.Locker==null || w.Version>=15)return;
        foreach(var p in w.Players.Values)
        {
            // Preserve one copy of the pre-beta personal set, even under an equipped trophy.
            var previous=p.PersonalKit??p.Gear;
            if(!Issued(previous))
            {
                if(Armory.Validate(previous,w.Research)!=null)throw new InvalidDataException("Не удалось перенести личную сборку.");
                int capacity=Armory.Describe(previous,true).Magazine;
                var owned=w.Locker.Create(previous[0].Kind,parts:previous.ToArray(),
                    loaded:p.Trophy==null && p.Zone>0?Math.Min(capacity,p.Ammo):capacity) with {Source="Перенос"};
                if(p.Trophy==null)p.Trophy=owned;
                else Locker.Deposit(p.Stash,owned);
                p.PersonalKit=Free();
            }
            p.Draft=w.Rack.ToArray();
            p.Body??=Body.Fresh(p);p.Relations??=new();
            if(p.Zone==-1){p.Zone=0;p.Grounded(true);p.Stop();}
        }
    }

    public static void Trial(World w,Player p,bool table,bool modern)
    {
        p.Demo=table && modern?Table(w,p).ToArray():p.Gear;
        p.DemoPack=table && !modern?w.Bench.ToArray():p.Pack;
        p.Stats=Armory.Describe(p.Demo,true);
        p.Kit=Workshop.Describe(p.DemoPack);
        w.Enter(p,w.Maps[-1]);
    }
    public static void EndTrial(Player p)
    {
        p.Demo=p.DemoPack=null;
        p.Stats=Armory.Describe(p.Gear,true);
        p.Kit=Workshop.Describe(p.Pack);
        p.Energy=p.MaxEnergy;p.Reload=p.Cooldown=0;p.Shield=p.MaxShield;
    }

    public static int Price(Part part)=>part.Id switch {
        0=>part.Kind switch {"ks-m"=>280000,"ks-d"=>216000,"victoria"=>152000,"compact"=>196000,
            "forsa"=>264000,"granit"=>472000,"rubezh"=>536000,"promyslovik"=>208000,_=>248000},
        3 or 4=>40000,8=>16000,_=>24000
    };
    static int Rank(Part part)=>part.Kind switch {
        "double" or "horizon" or "forsa" or "lightkit"=>40,"wave" or "solid" or "ks-m" or "compact"=>20,
        "granit" or "heavykit" or "drum"=>60,"rubezh"=>80,
        "slow" or "chain"=>60,_=>0
    };

    public record Quote(int Cost,int Replacement,int Sale,int Weight,int Used,int Limit,int SourceId,
        int Bag,int Ver,int Revision,int Rank,string[] Private,string[] Shared,string[] Missing,string Reason);
    sealed record Plan(Quote Summary,Find? Item,List<Find> Personal,List<Find> Common);
    static Plan Prepare(World w,Player p,bool allowShared)
    {
        allowShared &= UI06Atlas.Member(p);
        var parts=Table(w,p);
        var locker=w.Locker!;
        var personal=new List<Find>();
        var common=new List<Find>();
        bool matches(Find f)=>f.Assembly && f.Integrity>0 && f.Parts!.SequenceEqual(parts);
        Find? item=p.Stash.FirstOrDefault(matches);
        if(item!=null)personal.Add(item);
        else if(allowShared && (item=locker.Items.FirstOrDefault(matches))!=null)common.Add(item);
        int total=parts.Sum(Price);
        var need=parts.ToList();
        void Use(List<Find> items,List<Find> chosen)
        {
            foreach(var entry in items.Where(e=>e.Type.Slot>0 && e.Integrity>0).OrderByDescending(e=>e.Parts?.Length??1))
            {
                var group=entry.Parts??Armory.FromKeys([entry.Key]);
                if(!group.All(need.Contains) || !Components.Matches(parts,entry))continue;
                foreach(var part in group)need.Remove(part);
                chosen.Add(entry);
            }
        }
        if(item==null)
        {
            Use(p.Stash,personal);
            if(allowShared)Use(locker.Items,common);
        }
        else need.Clear();
        int required=need.Select(Rank).DefaultIfEmpty().Max();
        int cost=need.Sum(Price);
        var contact=p.Relations!.Seats[1];
        string reason=p.Gear.SequenceEqual(parts)?"Уже надето":
            need.Any(k=>GameCatalog.Rare(k.Kind))?"Эта отделка доступна только на трофее":
            need.Count>0 && contact.Score<-60?"Комендант закрыл торговлю":
            required>0 && (contact.Score<required || contact.Stage<required/20)?
                $"Комендант · репутация {required}, поручений {required/20}":
            cost>p.Wallet?"Не хватает "+Rubles.Format(cost-p.Wallet):"";
        var preview=item??new Find(-5,parts[0].Kind,Parts:parts);
        var bag=Salvage.Preview(w,p,paidLoadout:true);
        var load=CarryLoad.Of(p,bag);
        // Confirm replaces only the active slot. The reserve stays on the player.
        var active=p.Trophy??new Find(0,Loan.Kind);
        int weight=load.Total-CarryLoad.Weigh(active)+CarryLoad.Weigh(preview);
        var summary=new Quote(cost,total,Goods.Worth(preview),weight,bag.Used,load.Limit,item?.Id??0,
            p.BagRevision,allowShared?locker.Revision:0,Revision(w,p),required,
            personal.Select(i=>i.Key).ToArray(),common.Select(i=>i.Key).ToArray(),need.Select(t=>t.Kind).ToArray(),reason);
        return new(summary,item,personal,common);
    }
    public static object? Preview(World w,Player p)=>p.Zone!=0 || p.Draft==null?null:
        new{personal=Prepare(w,p,false).Summary,shared=Prepare(w,p,true).Summary};

    public static string? Confirm(World w,Player p,Transfer? selection)
    {
        const string changed="Расчёт изменился. Проверь чертёж ещё раз.";
        if(selection is not {Box:0 or -1} a || p.Zone!=0 || p.Draft==null || w.Locker is not {} locker)return changed;
        var plan=Prepare(w,p,a.Box==0);
        if(plan.Common.Count>0 && (!UI05Storage.Allowed(locker,p,4) ||
            plan.Common.Any(i=>locker.Data05.Reserved.ContainsKey(i.Id))))return "Общие материалы недоступны.";
        if(plan.Personal.Any(i=>UI05Storage.Locked(locker,i)))return "Вещь защищена.";
        var q=plan.Summary;
        if(q.Bag!=a.Other || q.Ver!=a.Ver || q.SourceId!=a.Item || q.Cost!=a.Quantity)return changed;
        if(q.Reason!="")return q.Reason;
        if(Armory.Validate(p.Draft,w.Research) is {} problem)return problem;
        var assembly=plan.Item;
        if(assembly==null)
        {
            var parts=p.Draft.ToArray();
            var installed=plan.Personal.Concat(plan.Common).ToList();
            var supply=installed.FirstOrDefault(i=>i.Type.Slot==4);
            int load=supply?.Loaded??Armory.Describe(parts,true).Magazine;
            assembly=locker.Create(parts[0].Kind,parts:parts,loaded:load) with
            {
                Source="Мастерская",Integrity=installed.Select(i=>i.Integrity).DefaultIfEmpty(100).Min(),
                Stored=Components.Capture(installed),Special=supply?.Special??0
            };
        }
        foreach(var personal in plan.Personal)p.Stash.Remove(personal);
        foreach(var shared in plan.Common)locker.Items.Remove(shared);
        if(plan.Common.Count>0)locker.Revision++;
        p.Wallet-=q.Cost;
        Salvage.Unwear(p,false,p.Stash);
        p.PersonalKit=p.Gear;p.Trophy=assembly;p.Gear=assembly.Parts!;
        p.Stats=Armory.Describe(p.Gear,true);
        p.BagRevision++;
        w.Notices.Add(new(p.Id,q.Cost>0?"Готово · −"+Rubles.Format(q.Cost):"Комплект надет.","ok"));
        w.Changed=true;
        return null;
    }
}

namespace Sdvig;

// The home patrol in district one shares a finite delivery. Its members pay
// separately and leave their former packs at the supplier when upgrading.
public sealed class PatrolOutfitter
{
    public List<Find> Stock {get;set;}=[];
    public string RunResult {get;set;}="";
    public bool RefreshAfterRun {get;set;}
    public int DeliveryBudget {get;set;}=8000;
    public Find? Delivery {get;set;}
    public int CompletedBy {get;set;}
    public int Receipts {get;set;}

    static readonly Factions.Lot[] Packs=Factions.Lots.Where(l=>l.Shop==2 && l.Key is "bag20" or "bag30")
        .OrderByDescending(l=>l.Cost).ToArray();

    public List<Find> Ammunition {get;set;}=[];
    internal static bool Shared(Factions.Lot lot)=>Packs.Contains(lot) || lot.Shop==2 && !lot.Basic && GameCatalog.Ammo(lot.Key);
    internal List<Find> Inventory(Factions.Lot lot)=>GameCatalog.Ammo(lot.Key)?Ammunition:Stock;
    internal static PatrolOutfitter? For(World w)=>w.Locker?.PendingSupplier ??
        w.Maps.Values.FirstOrDefault(m=>m.Region==1)?.Patrols?.FirstOrDefault()?.Outfitter;

    // A purchase at the hub can precede the first visit to the district.
    // Allocate IDs only when the transaction commits.
    internal static PatrolOutfitter Initial(int next)
    {
        var store=new PatrolOutfitter();
        foreach(var lot in Packs)store.Stock.Add(new Find(next++,lot.Key,Source:"Снабжение патруля"));
        foreach(var lot in Factions.Lots.Where(l=>l.Shop==2 && GameCatalog.Ammo(l.Key)))
            store.Ammunition.Add(new Find(next++,lot.Key,lot.Qty,Source:"Снабжение патруля"));
        return store;
    }

    internal int Size=>Stock.Count+Ammunition.Count;

    internal static void Prepare(World w,Sector m,Patrol team)
    {
        if(w.Rules==null || w.Locker==null || m.Region!=1 || team.Id!=1 || team.Outfitter!=null)return;
        var store=w.Locker.PendingSupplier??Initial(w.Locker.Next);
        if(w.Locker.PendingSupplier==null)w.Locker.Next+=store.Size;
        w.Locker.PendingSupplier=null;
        foreach(var t in m.Targets.Where(t=>t.Rival?.Team==team.Id && t.Hp>0))
        {
            var r=t.Rival!;
            var account=r.Account=new PatrolAccount {Rubles=r.Place==1?460000:180000,Rank=r.Place==1?40:0};
            var body=t.Condition??NpcBody.Initial(m,t);
            if(t.Cut>0)account.Coat=w.Locker.Create($"coat{t.Grade}{t.Cut}") with {Integrity=body.Coat,Source="Стартовый комплект"};
            if(t.Hat>0)account.Helmet=w.Locker.Create($"helm{t.Grade}{t.Hat}") with {Integrity=body.Helmet,Source="Стартовый комплект"};
            if(t.PackSize is 5 or 6)
                account.Pack=w.Locker.Create(t.PackSize==5?"bag20":"bag30") with {
                    Source="Стартовый комплект",Integrity=PatrolKit.Condition(m,t)};
        }
        team.Outfitter=store;
        w.Changed=true;
    }

    internal void Shop(World world,Sector map,Target t)
    {
        if(t.Rival is not {Surrendered:false,Account:not null} r || t.Hp<=0 ||
            t.Condition?.Unconscious==true || !r.AtEase(map))return;
        foreach(var lot in Packs)
            if(Stock.FirstOrDefault(i=>i.Key==lot.Key) is {} pack && Buy(world,map,t,pack.Id))return;
        var family=GameCatalog.Family(t.Outfit??map.RivalGear);
        if(r.Supplies==null || FieldSupply.Available(r.Supplies,family)!=0)return;
        if(Factions.Lots.FirstOrDefault(l=>l.Shop==2 && l.Basic && l.Key==family) is {} basic)
        {
            // Use an existing stack first. A missing basic stack never exhausts
            // another member's quota. Reserve a new ID only on successful payment.
            var stack=Ammunition.FirstOrDefault(i=>i.Key==family);
            Purchase(world,map,t,stack??new Find(world.Locker!.Next,family,basic.Qty,Source:"Личный резерв"),stack==null);
            return;
        }
        foreach(var stack in Ammunition)
            if(Buy(world,map,t,stack.Id))return;
    }

    public bool Buy(World world,Sector map,Target t,int id)=>
        Stock.Concat(Ammunition).FirstOrDefault(i=>i.Id==id) is {} item && Purchase(world,map,t,item,false);

    bool Purchase(World world,Sector map,Target t,Find item,bool reserve)
    {
        if(t.Rival is not {Team:1,Surrendered:false,Account:{} a} r || t.Hp<=0 ||
            t.Condition?.Unconscious==true || !r.AtEase(map) || map.Patrols?.FirstOrDefault() is not {} team ||
            team.Outfitter!=this || !map.Targets.Contains(t) || team.Errand!=null ||
            Waypoint.At(t).Distance(team.Stops[0])>=3.12)return false;
        if(item.Integrity==0 || item.Owner!=0 || item.Issued)return false;
        var lot=Factions.Lots.FirstOrDefault(l=>l.Shop==2 && l.Key==item.Key && l.Qty==item.Qty);
        var seat=new Standing {Score=a.Rank,Stage=Math.Max(0,a.Rank/20)};
        if(lot==null || reserve && !lot.Basic || !Factions.Available(lot,seat))return false;
        int count=a.Bought.GetValueOrDefault(lot.Code);
        int price=Factions.Price(lot,a.Rank,world.Locker);
        if(count>=lot.Limit || lot.Basic && count>=Relations.BaseReserve || a.Rubles<price)return false;
        int? previous=null;
        if(Packs.Contains(lot))
        {
            if(item.Type.PackWidth<=t.PackSize || !Stock.Remove(item))return false;
            if(a.Pack!=null){previous=a.Pack.Id;Stock.Add(a.Pack);}
            a.Pack=item;
            t.PackSize=item.Type.PackWidth;
            if(r.Supplies!=null)r.Supplies.Width=t.PackSize;
        }
        else
        {
            if(r.Supplies==null || !FieldSupply.Matches(t.Outfit??map.RivalGear,item) ||
                r.Supplies.Locate(item) is not {} space)return false;
            if(reserve)world.Locker!.Next++;
            else if(!Ammunition.Remove(item))return false;
            r.Supplies.Items.Add(space);
        }
        a.Bought[lot.Code]=count+1;
        a.Rubles-=price;
        Receipts+=price;
        int remaining=lot.Basic?Relations.BaseReserve-count-1:Inventory(lot).Count(i=>i.Key==item.Key);
        team.Record(map,"purchase",t.Id,new(item.Id,previous,price,remaining));
        world.Changed=world.CommitAfterTick=true;
        return true;
    }
}

public sealed class PatrolAccount
{
    public Dictionary<string,int> Bought {get;set;}=[];
    public int Rubles {get;set;}
    public int Rank {get;set;}
    public Find? Pack {get;set;}
    public Find? Coat {get;set;}
    public Find? Helmet {get;set;}
}

public sealed partial class Rival
{
    public PatrolAccount? Account {get;set;}
}
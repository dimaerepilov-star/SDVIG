using System.Text.Json.Serialization;

namespace Sdvig;

public record Stock(string Key,string Name,int W,int H,int Cap=1,int Value=0,int Slot=-1,int Grams=0,string Area="",string Hint="",string Shape="",string Tint="",int Grade=0,int Cut=0,int PackWidth=0)
{
    public int Value {get;init;}=checked(Value*Rubles.Unit);
    public bool Quest=>Key is "parcel" or "powerCell" or "seal" or "airFilter" or "lampUnit" or "fasteners";
    public bool BenchOnly=>Slot>0 && Slot is not (3 or 4 or 5);
}
public record Find(int Id,string Key,int Qty=1,int Col=0,int Row=0,bool Turned=false,Part[]? Parts=null,int Loaded=-1,int Owner=0,bool Issued=false,int Integrity=100,bool Brought=false,int Ceiling=100,string Source="",int Trips=0,string Title="",StoredPart[]? Stored=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Dirt {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Wet {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Find>? Contents {get;init;}
    [JsonIgnore] public Stock Type=>Goods.ByKey[Key];
    [JsonIgnore] public int Width=>Turned?Type.H:Type.W;
    [JsonIgnore] public int Height=>Turned?Type.W:Type.H;
    [JsonIgnore] public bool Assembly=>Type.Slot==0;
    // A find worn in the field is still unextracted loot, even with gear loss disabled.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool FieldFind {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Origin {get;init;}
    // Unlike Owner (sealed raid recovery), a reward remains usable by its recipient.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int RewardOwner {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Special {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Feed {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Platform {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PurchaseReceipt? Purchase {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? CraftQuality {get;init;}
    public Find Loose()=>this with {Col=0,Row=0,Turned=false,Brought=false,FieldFind=false};
    internal bool StacksWith(Find other)=>Key==other.Key && Type.Cap>1 && Owner==other.Owner &&
        Origin==other.Origin && Brought==other.Brought && Issued==other.Issued && Ceiling==other.Ceiling && Integrity==other.Integrity &&
        CraftQuality==other.CraftQuality && Purchase==other.Purchase && RewardOwner==other.RewardOwner;
}

public static class Goods
{
    static Stock PartItem(Variant v)
    {
        (int w,int h)=v.Slot switch
        {
            0=>GameCatalog.Small(v.Key)?(2,1):(GameCatalog.Short(v.Key)?3:GameCatalog.Scatter(v.Key)?5:4,2),
            1 or 2=>(2,1),
            3 when v.Key=="horizon"=>(2,1),
            4=>(1,2),
            _=>(1,1)
        };
        return new(v.Key,v.Name,w,h,Value:v.Slot==0?6:1,Slot:v.Slot);
    }
    public static readonly Stock[] List=[
        new("jacket","Куртка",2,2,Shape:"jacket"),new("rig","Разгрузка",2,2,Shape:"rig"),new("belt","Пояс",2,1,Shape:"belt"),
        new("face","Маска",1,1,Shape:"face"),new("hood","Закрытая балаклава",1,2,Shape:"hood"),
        new("eyes","Очки",1,1,Shape:"eyes"),new("ears","Наушники",1,1,Shape:"ears"),
        new("hands","Перчатки",1,1,Shape:"hands"),new("legs","Брюки",2,2,Shape:"legs"),
        new("feet","Ботинки",2,1,Shape:"feet"),new("keys","Ключница",1,1,Shape:"keys"),new("wrist","Часы",1,1,Shape:"wrist"),
        new("shift","Смена",2,1,Value:0,Slot:0,Grams:870),new("aid","Аптечка",1,1,3,Value:2),new("metal","Металлолом",1,1,8,1),new("parcel","Посылка",2,2),
        new("lamp","Лампочка",1,1,Value:2),new("bolts","Болты",1,1,12,1),new("nails","Гвозди",1,1,30,1),new("tape","Изолента",1,1,3,2),
        new("wire","Бухта провода",2,1,Value:4),..GameCatalog.Supplies,new("vest","Бронежилет",3,2,Value:4),
        new("cloth","Плотная ткань",1,1,5,2),new("fuse","Предохранитель",1,1,6,3),
        new("lampUnit","Светильник",2,1,Value:10),new("fasteners","Монтажный набор",1,1,3,8),
        new("pouch","Гермочехол",1,1,Value:6),new("pass","Пропуск на подъёмник",1,1,Value:1),
        new("bearing","Подшипник",1,1,Value:12),new("relayUnit","Силовое реле",1,1,Value:14),
        new("powerCell","Аккумулятор",2,1,Value:5),new("airFilter","Воздушный фильтр",1,2,Value:4),
        new("seal","Уплотнение",1,1,4,2),
        new("bandage","Бинт",1,1,5,1,Grams:90,Shape:"bandage",Tint:"D6D1AB"),
        new("splint","Шина",1,2,Value:3,Grams:370,Shape:"splint",Tint:"BB9D6C"),
        new("ration","Паёк",1,1,5,1,Grams:300),new("water","Питьевая вода",1,1,5,1,Grams:500),
        new("radio","Рация",1,1,Value:3,Grams:320),
        new("defib","Дефибриллятор",2,2,Value:20,Grams:3200,Shape:"defib",Tint:"DB6742"),
        ..StashCases.Patterns.Select(p=>p.Shell), ..FieldPacks.List, ..Wardrobe.List, ..PlantGoods.List, ..CampaignRules.Items.Select(PartItem)];
    public static readonly IReadOnlyDictionary<string,Stock> ByKey=List.ToDictionary(k=>k.Key);
    public static bool Personal(Find item)=>Salvage.Clothing(item) || StashCases.For(item.Key)!=null || item.Type.Slot>=0 || item.Type.Cut!=0 || item.Type.PackWidth>0 || GameCatalog.Ammo(item.Key) || item.Key is "bandage" or "splint" or "defib" or "vest" or "pouch" or "aid" or "pass";
    public static int Worth(Find item)
    {
        if(item.Owner!=0 || item.Issued || item.RewardOwner!=0 || item.Contents is {Count:>0})return 0;
        if(item.Parts is {Length:>0} parts)
            return parts.Sum(part=>ByKey[part.Kind].Value)*item.Integrity/100;
        long value=(long)Rubles.Sale(item.Key,item.Type.Value,item.Qty)*item.Integrity;
        return (int)(value*(200+(item.CraftQuality??50))/25000);
    }

    public static int LocalBuyback(Find item,int? quote=null)
    {
        int price=quote??Worth(item);
        if(item.Purchase is not {} receipt)return price;
        // Use the amount actually paid per unit, including for split or merged purchases.
        return (int)Math.Min((price+1L)/2,((long)receipt.Paid*item.Qty+receipt.Quantity)/(2L*receipt.Quantity));
    }
}

// Coordinates are top-left cell indices. Identities belong to items, never to grid slots.
public sealed class Backpack
{
    [JsonIgnore] internal List<ReservedArea> Reserves {get;set;}=[];
    public int Width {get;set;}=5;
    [JsonIgnore] internal int? StorageRows {get;init;}
    public List<Find> Items {get;set;}=[];
    public int Secured {get;set;}
    [JsonIgnore] public int Height=>StorageRows??(Width==6?5:4);
    [JsonIgnore] public int Used=>Items.Sum(i=>i.Width*i.Height);
    // Sealed returns still occupy space and weigh the same, but cannot be spent.
    public int Total(string key)=>Items.Where(i=>i.Owner==0 && i.Key==key).Sum(i=>i.Qty);
    public int Remaining(string key,bool issued=false)
    {
        var incoming=new Find(0,key,Issued:issued);
        var item=incoming.Type;
        if(item.W*item.H==1)
        {
            int free=Width*Height-Used;
            if(Reserves.Count>0)
                for(int row=0;row<Height;row++)
                    for(int col=0;col<Width;col++)
                        if(Reserves.Any(r=>r.Covers(col,row,1,1) && !r.Matches(incoming)) &&
                           Fits(incoming with {Col=col,Row=row}))free--;
            return free*item.Cap+Items.Where(i=>i.StacksWith(incoming)).Sum(i=>item.Cap-i.Qty);
        }
        return Locate(incoming)!=null?1:0;
    }
    public bool Fits(Find item,int exclude=0)
    {
        if(item.Col<0||item.Row<0||item.Col>Width-item.Width||item.Row>Height-item.Height)return false;
        return !Items.Any(a=>a.Id!=exclude && a.Col<item.Col+item.Width && item.Col<a.Col+a.Width &&
            a.Row<item.Row+item.Height && item.Row<a.Row+a.Height);
    }
    internal Find? Locate(Find incoming)
    {
        Find? fallback=null;
        foreach(var rotated in new[]{incoming.Turned,!incoming.Turned})
        {
            var piece=incoming with {Turned=rotated};
            for(int row=0;row<=Height-piece.Height;row++)
                for(int col=0;col<=Width-piece.Width;col++)
                {
                    var at=piece with {Row=row,Col=col};
                    if(!Fits(at))continue;
                    if(Reserves.Count==0)return at;
                    var reserved=Reserves.Where(r=>r.Covers(col,row,at.Width,at.Height)).ToArray();
                    if(reserved.Length==0){fallback??=at;continue;}
                    if(reserved.All(r=>r.Matches(at)))return at;
                }
            if(piece.Width==piece.Height)break;
        }
        return fallback;
    }
    // Fill existing stacks before placing a new rectangle. A partial transfer never copies an id.
    public int Insert(Find item)=>Insert(item,null);
    internal int Insert(Find item,Transfer? destination)
    {
        if(StorageRows==null && item.Type.PackWidth>0 && item.Contents?.Any(i=>i.Type.PackWidth>0)==true)return 0;
        if(item.Qty<1 || item.Qty>item.Type.Cap || Items.Any(a=>a.Id==item.Id))return 0;
        // Only (-1,-1) requests automatic stacking and placement. A manual drop
        // must fit as a whole before either inventory is changed.
        if(destination is {} at && (at.Col!=-1 || at.Row!=-1))
        {
            var placed=item with {Col=at.Col,Row=at.Row,Turned=at.Flip};
            if(!Fits(placed))return 0;
            Items.Add(placed);
            return placed.Qty;
        }
        int left=item.Qty;
        for(int i=0;i<Items.Count && left>0 && item.Type.Cap>1;i++)
        {
            var dest=Items[i];
            if(!dest.StacksWith(item))continue;
            int n=Math.Min(left,item.Type.Cap-dest.Qty);
            Items[i]=dest with {Qty=dest.Qty+n};
            left-=n;
        }
        if(left>0 && Locate(item with {Qty=left}) is {} space){Items.Add(space);left=0;}
        return item.Qty-left;
    }
    public int Add(Locker locker,string key,int amount)=>Fill(locker,key,amount,false,0);
    internal int Issue(Locker? locker,string key,int amount,int previewId)=>Fill(locker,key,amount,true,previewId);
    // A preview reserves cells without advancing the world's id counter.
    int Fill(Locker? locker,string key,int amount,bool issued,int previewId)
    {
        int wanted=Math.Min(amount,Remaining(key,issued)),left=wanted;
        while(left>0)
        {
            int count=Math.Min(left,Goods.ByKey[key].Cap);
            var stack=locker?.Create(key,count)??new Find(previewId--,key,count);
            int delta=Insert(stack with {Issued=issued});
            if(delta<=0)break;
            left-=delta;
        }
        return wanted-left;
    }
    public bool Contains(string key,int id,int amount=1)=>amount>0 && Items.Any(a=>a.Id==id && a.Owner==0 && a.Key==key && a.Qty>=amount);
    public void Consume(string key,int amount=1,int id=0)
    {
        if(id==0?Total(key)<amount:!Contains(key,id,amount))throw new InvalidOperationException("Недостаточно вещей.");
        for(int i=Items.Count-1;i>=0&&amount>0;i--)
        {
            var a=Items[i];
            if(a.Owner!=0 || a.Key!=key || id!=0 && a.Id!=id)continue;
            int n=Math.Min(amount,a.Qty);
            if(n==a.Qty)
            {
                Items.RemoveAt(i);
                if(Secured==a.Id)Secured=0;
            }
            else Items[i]=a with {Qty=a.Qty-n};
            amount-=n;
        }
    }
    public void Sync(Player p)
    {
        p.Kits=Total("aid");p.Cargo=Total("metal");p.Parcel=Total("parcel")!=0;
        p.BagRevision++;
    }
}

public sealed partial class Cache
{
    public int Id {get;set;}
    public int Risk {get;set;}
    public int Discovered {get;set;}
    [JsonIgnore] public int Elapsed {get;set;}
    [JsonIgnore] public double LastSearch {get;set;}=-1;
    [JsonIgnore] public int Visible=>Kind is "loose" or "left" or "lost"?Items.Count:Discovered;
    [JsonIgnore] public int Hidden=>Items.Count-Visible;
    public string Title {get;set;}="";
    public string Kind {get;set;}="case";
    [JsonIgnore] public int Display
    {
        get
        {
            int mask=0;
            foreach(var item in Items)
                mask|=item.Key switch {"wire"=>1,"lamp"=>2,"bolts"=>4,_=>8};
            return mask;
        }
    }
    public double X {get;set;}
    public double Y {get;set;}
    public double Z {get;set;}
    public int Revision {get;set;}=1;
    public List<Find> Items {get;set;}=[];
}
public sealed class Locker
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PatrolOutfitter? PendingSupplier {get;set;}
    public EarlyBase Early {get;set;}=new();
    public UI05Storage Data05 {get;set;}=new();
    public Dictionary<int,int> StashLevels {get;set;}=[];
    public Dictionary<int,List<Find>> Returns {get;set;}=[];
    public Clinic Clinic {get;set;}=new();
    public Garage Garage {get;set;}=new();
    public int WarehouseLevel {get;set;}
    public LocalTrade Trade {get;set;}=new();
    public AirContract Dispatch {get;set;}=new();
    public ShiftOrders Orders {get;set;}=new();
    public int DutyPaid {get;set;}
    public HashSet<string> Projects {get;set;}=[];
    public string OrderKey {get;set;}="";
    public int Next {get;set;}=1;
    public int Revision {get;set;}=1;
    public List<Find> Items {get;set;}=[];
    public Find Create(string key,int count=1,Part[]? parts=null,int loaded=-1)
        =>new(Next++,key,count,Parts:parts,Loaded:loaded);
    public int Total(string key)=>Items.Where(i=>i.Key==key).Sum(i=>i.Qty-Data05.Reserved.GetValueOrDefault(i.Id));

    // All recipe inputs are checked together before this method is called.
    public void Spend(string key,int amount)
    {
        for(int i=Items.Count-1;i>=0 && amount>0;i--)
        {
            var a=Items[i];
            if(a.Key!=key)continue;
            int n=Math.Min(amount,a.Qty-Data05.Reserved.GetValueOrDefault(a.Id));
            if(n==a.Qty)Items.RemoveAt(i);else Items[i]=a with {Qty=a.Qty-n};
            amount-=n;
        }
        if(amount!=0)throw new InvalidOperationException("Не хватает вещей на стеллаже.");
    }
    public void Store(Find item)
    {
        Deposit(Items,item);
        Revision++;
    }
    public static void Deposit(List<Find> dest,Find item)
    {
        item=item.Loose() with {Origin=0};
        for(int i=0;i<dest.Count && item.Qty>0 && item.Type.Cap>1;i++)
        {
            var a=dest[i];
            if(!a.StacksWith(item) || a.Qty==a.Type.Cap)continue;
            int added=Math.Min(a.Type.Cap-a.Qty,item.Qty);
            dest[i]=a with {Qty=a.Qty+added};
            item=item with {Qty=item.Qty-added};
        }
        if(item.Qty>0)dest.Add(item);
    }
}

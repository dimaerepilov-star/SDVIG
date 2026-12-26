namespace Sdvig;

public sealed record PurchaseReceipt(int Region,int BasePrice,int Paid,int Quantity);

// A field delivery is the same instance all the way from a cabinet to a private
// offer. It is not a recipe for minting one copy for every connected client.
public sealed record Consignment(int Shop,int Region,Find Item,int Price)
{
    public bool PlayerSupply {get;init;}
    internal bool SuppliedByPlayer=>PlayerSupply || Region==0;
    internal string Code=>"delivery."+Item.Id;
    internal int Ask(int score,Locker? locker)=>Factions.MarketPrice(Price,Shop,score,locker);
    internal object Offer(int score,Locker? locker)=>new {Item.Key,Code,Item.Qty,rank=0,quality=Item.Integrity,
        price=Ask(score,locker),left=1,open=score>=-20};
}

public sealed class LocalTrade
{
    internal const int InboundLimit=24;
    // Symmetric links 01, 02, 03, 12, 13, 23. Relations with a character remain personal.
    public int[] Ties {get;set;}=[0,-10,0,0,0,0];
    public List<Consignment> Inbound {get;set;}=[];
    static int Pair(int a,int b)
    {
        if(b<a)(a,b)=(b,a);
        return a*(7-a)/2+b-a-1;
    }
    public int Relation(int a,int b)=>a==b?100:Ties[Pair(a,b)];
    public void Change(int a,int b,int delta)
    {
        if(a==b)return;
        int k=Pair(a,b);
        Ties[k]=Math.Clamp(Ties[k]+delta,-100,100);
    }
    // Called once per completed contract, independent of crew size.
    internal void Contract(string goal)
    {
        switch(goal)
        {
            case "relay": Change(1,3,4);break;
            case "drone": Change(0,1,4);break;
            case "sorting": Change(0,2,4);break;
        }
    }
    internal void Project(string key)
    {
        switch(key)
        {
            case "lights": Change(0,1,8);break;
            case "shelves": Change(2,3,8);break;
            case "clinic": Change(0,3,8);break;
            case "lift": Change(1,2,8);break;
        }
    }
    public static bool TradeGood(Find item)=>item.Owner==0 && !item.Issued && !item.Brought &&
        item.Key.StartsWith("plant_",StringComparison.Ordinal) && item.Key!="plant_notebook" &&
        item.Integrity>0 && item.Width*item.Height<=4 && Factions.Buyer(item.Type)>=0;
    internal void Deliver(int region,Find item)
    {
        int shop=Factions.Buyer(item.Type),origin=Factions.Shop(region);
        // Only new lots reflect the current relationship. Posted prices never change under a buyer.
        Change(origin,shop,5);
        Inbound.Add(new(shop,region,item.Loose(),RegionalPrice(item,region)));
    }
    internal int RegionalPrice(Find item,int region)
    {
        int rate=region==0?185:185-Relation(Factions.Shop(region),Factions.Buyer(item.Type))/4;
        return (int)Math.Max(1000,((long)Goods.Worth(item)*rate+99999)/100000*1000);
    }
    internal Consignment? Assign(Relations book)
    {
        // At most one extra lot per vendor and one new lot per completed contract.
        var next=Inbound.FirstOrDefault(c=>book.Seats[c.Shop].Score>=-20 && !book.Reserved.Any(r=>r.Shop==c.Shop));
        if(next==null)return null;
        Inbound.Remove(next);
        book.Reserved.Add(next);
        return next;
    }
    internal static string? Purchase(World w,Player p,Relations book,Transfer a)
    {
        var lot=book.Reserved.FirstOrDefault(q=>q.Shop==a.Slot && q.Code==a.Code);
        int score=book.Seats[a.Slot].Score;
        if(lot==null || score<-20 || lot.Ask(score,w.Locker)!=a.Quantity)return "Предложение изменилось.";
        if(p.Wallet<a.Quantity)return "Недостаточно денег в кошельке.";
        var purchased=lot.Item with {Purchase=new(lot.Region,lot.Price,a.Quantity,lot.Item.Qty)};
        if(!BaseStorage.TryDeposit(w.Locker!,p,purchased,false,preserveId:true))return "В личном схроне недостаточно места.";
        w.Locker!.Early.Funds[lot.Shop]=w.Locker.Early.Budget(lot.Shop)+a.Quantity;
        book.Reserved.Remove(lot);
        p.Wallet-=a.Quantity;
        w.Notices.Add(new(p.Id,"В тайнике · "+lot.Item.Type.Name+"   /   −"+Rubles.Format(a.Quantity),"ok"));
        w.Changed=true;
        return null;
    }
}

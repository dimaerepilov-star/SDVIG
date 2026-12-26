namespace Sdvig;

public static partial class Factions
{
    public record Lot(int Shop,string Key,int Cost,int Limit,int Rank=0,int Qty=1,int Quality=100)
    {
        public Offer? Legacy {get;init;}
        public string Code=>Legacy==null?Shop+"."+Key:"trade."+Legacy.Code;
        internal bool Basic=>Legacy?.Needs==null && Rank==0 &&
            Key is "bolts" or "nails" or "tape" or "lamp" or "fuse" or "cloth" or "ammo" or "ammo2" or "ammo3" or "bandage" or "aid" or "splint";
    }
    public static readonly Lot[] Lots=[
        new(0,"bolts",40000,4,Qty:3),new(0,"nails",28000,3,Qty:10),new(0,"wire",48000,2,20),
        new(0,"lampUnit",128000,2,40),new(0,"bearing",196000,1,60),new(0,"relayUnit",248000,1,80),
        ..Wardrobe.List.OrderBy(k=>k.Grade).ThenBy(k=>k.Cut)
          .Select(k=>new Lot(1,k.Key,Wardrobe.Price(k.Grade,k.Cut),k.Grade>2?1:2,(k.Grade-1)*20)),
        new(2,"tape",26000,2),new(2,"coat12",112000,1,0,Quality:61),new(2,"helm25",108000,1,20,Quality:72),
        new(2,"bag20",144000,2),new(2,"bag30",416000,1,40),
        new(2,"pass",32000,2,20),new(2,"coat32",428000,1,40,Quality:74),
        new(2,"coat43",985000,1,60,Quality:69),new(2,"helm55",640000,1,80,Quality:79),
        new(2,"ammo",32000,6,Qty:20),new(2,"ammo2",44000,5,Qty:20),new(2,"ammo3",40000,5,Qty:16),
        ..GameCatalog.Offers,
        new(3,"bandage",16000,5),new(3,"aid",40000,4),new(3,"splint",56000,3),
        new(3,"pouch",72000,1,20),new(3,"defib",480000,1,40)
    ];
    // Keep the cash catalogue stable. Additional lots include warehouse exchanges.
    public static IEnumerable<Lot> Catalog=>Lots.Concat(UnifiedTrade.Additions);
    const string Stale="Условия изменились. Проверь предложение ещё раз.";

    public static int Price(Lot lot,int score,Locker? locker=null)
    {
        if(lot.Legacy?.Needs!=null)return 0;
        int cost=lot.Cost;
        if(locker?.Projects.Contains("shelves")==true)
            cost=Math.Max(cost-Rubles.ShelfDiscount,Goods.Worth(new Find(0,lot.Key,lot.Qty,Integrity:lot.Quality)));
        return MarketPrice(cost,lot.Shop,score,locker);
    }
    internal static int MarketPrice(int basePrice,int shop,int score,Locker? locker)
    {
        // The common stock lowers demand from the neutral quote to half at three units.
        int demand=6-StockPressure(shop,locker);
        score=Math.Clamp(score,-100,100);
        int reputation=1000-score*(score<0?3:2);
        return AdjustedPrice(basePrice,demand,reputation);
    }
    public static int AdjustedPrice(int basePrice,int demandSixths,int reputationThousandths)
    {
        long demand=Math.Clamp(demandSixths,3,9);
        return checked((int)(((long)basePrice*demand*reputationThousandths+3000)/6000));
    }
    public static bool Available(Lot lot,Standing seat)=>seat.Score>=-60 &&
        (lot.Rank==0 || seat.Score>=lot.Rank && seat.Stage>=lot.Rank/20) &&
        (seat.Score>=-20 || lot==Lots.First(l=>l.Shop==lot.Shop));
    public static int Buyer(Stock def)=>def.Area switch{
        "workshop" or "conveyor"=>0,"freight"=>1,"office" or "compressors"=>2,"shelves"=>3,_=>-1
    };
    static int StockPressure(int shop,Locker? locker)=>Math.Min(3,
        locker?.Trade.Inbound.Where(lot=>lot.Shop==shop).Sum(lot=>lot.Item.Qty)??0);
    static int Bonus(int demand,int price,int qty)=>(int)(((long)price*Math.Min(demand,qty)+qty)/(2L*qty));
    public static int Bid(Find item,Standing seat,Locker? locker=null)
    {
        int worth=Goods.Worth(item);
        int price=worth+Bonus(3-(locker==null?seat.Demand:StockPressure(Buyer(item.Type),locker)),worth,item.Qty);
        return Goods.LocalBuyback(item,price);
    }
    internal static bool SaleGood(Find item)=>Buyer(item.Type)>=0 && !item.Issued && !item.Brought &&
        item.Owner==0 && Goods.Worth(item)>0;

    public static object? Board(Player p,Locker? locker=null,PatrolOutfitter? supplier=null,World? world=null)
    {
        if(p.Relations is not {} book || p.Zone!=0)return null;
        supplier??=locker?.PendingSupplier;
        int Remaining(Lot l)=>PatrolOutfitter.Shared(l)?Math.Min(Left(l,book),supplier?.Inventory(l).Count(i=>i.Key==l.Key)??1):Left(l,book);
        return new {
            papers=book.Papers?0:p.Stash.FirstOrDefault(i=>i.Key=="plant_notebook")?.Id??0,
            book.Supply,airOrder=locker?.Dispatch.View(),
            contacts=All.Select((u,shop)=>{
                var s=book.Seats[shop];
                var job=Current(shop,s);
                int demand=3-(locker==null?s.Demand:StockPressure(shop,locker));
                var preview=locker==null?default:Journal(book,locker.Trade,shop);
                return new { u.Name,u.Title,u.Interest,s.Score,s.Stage,s.Active,s.Done,
                    ties=locker==null?null:Enumerable.Range(0,All.Length).Select(i=>locker.Trade.Relation(shop,i)).ToArray(),
                    paperGain=preview.Gain,paperLoss=preview.Loss,paperChange=preview.Change,paperReward=PaperReward,
                    demand,budget=locker?.Early.Budget(shop),level=Level(s.Score),Label=job.Label+(StashCases.Reward(shop,s.Stage) is {} prize?" Награда: "+prize.Shell.Name:""),job.Target,reward=Reward(s),
                    offers=Catalog.Where(l=>l.Shop==shop).Select(l=>(object)new {l.Key,l.Code,l.Qty,l.Rank,
                        Quality=PatrolOutfitter.Shared(l)?supplier?.Inventory(l).FirstOrDefault(i=>i.Key==l.Key)?.Integrity??l.Quality:l.Quality,
                        stock=PatrolOutfitter.Shared(l)?supplier?.Inventory(l).Count(i=>i.Key==l.Key)??1:-1,limit=Left(l,book),
                        orderable=Remaining(l)<=0 && Available(l,s) && EarlyBase.OrderReason(l,world)=="" &&
                            locker?.Early.Orders.Any(o=>o.Owner==p.Id && o.Key==l.Key && o.Status!=EarlyBase.Closed)!=true,
                        orderSource=EarlyBase.SupplyName(EarlyBase.SupplyRoute(l)),
                        orderReason=locker?.Early.Orders.Any(o=>o.Owner==p.Id && o.Key==l.Key && o.Status!=EarlyBase.Closed)==true
                            ?"Заказ уже оформлен.":EarlyBase.OrderReason(l,world),
                        needs=l.Legacy?.Needs,price=Price(l,s.Score,locker),left=Remaining(l),open=Available(l,s)})
                        .Concat(book.Reserved.Where(c=>c.Shop==shop).Select(c=>c.Offer(s.Score,locker))),
                    bids=p.Stash.Where(i=>Buyer(i.Type)==shop && SaleGood(i)).Select(i=>{
                        int price=Bid(i,s,locker);
                        return new {i.Key,i.Id,i.Qty,price,extra=Math.Max(0,price-Goods.Worth(i))};
                    })
                };
            })
        };
    }
    static int Left(Lot lot,Relations book)
    {
        int limit=lot.Limit-book.Bought.GetValueOrDefault(lot.Code);
        return lot.Basic?Math.Min(limit,book.ReserveLeft(lot)):limit;
    }
    public static string? Command(World w,Player p,string verb,Transfer a)
    {
        if(w.Rules==null || w.Locker==null || p.Relations is not {} book || a.Slot is <0 or >3 || a.Box!=-1 || p.Zone!=0)
            return Stale;
        int shop=a.Slot;
        var seat=book.Seats[shop];
        if(verb=="obtain")
        {
            if(a.Code?.StartsWith("delivery.",StringComparison.Ordinal)==true)
                return LocalTrade.Purchase(w,p,book,a);
            var lot=Catalog.FirstOrDefault(l=>l.Shop==shop && l.Code==a.Code);
            if(lot==null || !Available(lot,seat) || a.Quantity!=Price(lot,seat.Score,w.Locker))return Stale;
            int count=book.Bought.GetValueOrDefault(lot.Code);
            if(count>=lot.Limit)return "Партия закончилась. Выполни принятое задание района.";
            if(lot.Basic && book.ReserveLeft(lot)<=0)return "Твой резерв закончился. Вернись из вылазки.";
            if(p.Wallet<a.Quantity)return "Недостаточно денег в кошельке.";
            if(PatrolOutfitter.Shared(lot))
            {
                var existing=PatrolOutfitter.For(w);
                var supplier=existing??PatrolOutfitter.Initial(w.Locker.Next);
                var inventory=supplier.Inventory(lot);
                var unit=inventory.FirstOrDefault(i=>i.Key==lot.Key);
                if(unit==null)return "У поставщика нет этого товара.";
                var item=unit with {Purchase=new(0,lot.Cost,a.Quantity,lot.Qty)};
                if(!BaseStorage.TryDeposit(w.Locker,p,item,false))return "В личном схроне недостаточно места.";
                if(existing==null){w.Locker.PendingSupplier=supplier;w.Locker.Next+=supplier.Size;}
                inventory.Remove(unit);
                supplier.Receipts+=a.Quantity;
                p.Wallet-=a.Quantity;
                var map=w.Maps.Values.FirstOrDefault(m=>m.Region==1);
                if(map?.Patrols is {Count:>0} groups)
                    groups[0].Record(map,"playerPurchase",p.Id,new(item.Id,null,a.Quantity,inventory.Count(i=>i.Key==lot.Key)));
                w.Notices.Add(new(p.Id,"В тайнике · "+item.Type.Name+"   /   −"+Rubles.Format(a.Quantity),"ok"));
            }
            else if(lot.Legacy is {Needs:{} inputs} exchange)
            {
                if(!UI05Storage.Allowed(w.Locker,p,8))return "Нет права торговли со склада.";
                if(a.Ver!=w.Locker.Revision)return Stale;
                var before=w.Locker.Items.ToArray();
                var output=new Find(w.Locker.Next,exchange.Key,exchange.Qty);
                bool shared=!Goods.Personal(output);
                var stashBefore=shared?null:p.Stash.ToArray();
                if(Production.Exchange(w.Locker,inputs) is {} error)return error;
                int cap=output.Type.Cap;
                int next=w.Locker.Next;
                for(int left=output.Qty;left>0;left-=cap)
                {
                    var stack=output with {Id=next++,Qty=Math.Min(left,cap)};
                    if(BaseStorage.TryDeposit(w.Locker,p,stack,shared))continue;
                    w.Locker.Items.Clear();
                    w.Locker.Items.AddRange(before);
                    if(stashBefore!=null)
                    {
                        p.Stash.Clear();
                        p.Stash.AddRange(stashBefore);
                    }
                    return "Недостаточно места для результата обмена.";
                }
                w.Locker.Next=next;
                w.Locker.Revision++;
                w.Notices.Add(new(p.Id,(shared?"На общем складе · ":"В схроне · ")+output.Type.Name+" ×"+output.Qty,"ok"));
            }
            else
            {
                var item=new Find(w.Locker.Next,lot.Key,lot.Qty){Purchase=new(0,lot.Cost,a.Quantity,lot.Qty)};
                if(lot.Quality<100)item=item with {Integrity=lot.Quality,Ceiling=Math.Min(95,lot.Quality+12)};
                if(!BaseStorage.TryDeposit(w.Locker,p,item,false))return "В личном схроне недостаточно места.";
                w.Locker.Next++;
                p.Wallet-=a.Quantity;
                w.Notices.Add(new(p.Id,"В тайнике · "+item.Type.Name+"   /   −"+Rubles.Format(a.Quantity),"ok"));
            }
            w.Locker.Early.Funds[shop]=w.Locker.Early.Budget(shop)+a.Quantity;
            book.Bought[lot.Code]=count+1;
            if(lot.Basic)book.BaseUsed[lot.Code]=book.BaseUsed.GetValueOrDefault(lot.Code)+1;
        }
        else if(verb=="supply")
        {
            var item=p.Stash.FirstOrDefault(i=>i.Id==a.Item);
            if(seat.Score<-60 || item==null || Buyer(item.Type)!=shop || !SaleGood(item) || a.Quantity<=0 || Bid(item,seat,w.Locker)!=a.Quantity)return Stale;
            if(w.Locker.Trade.Inbound.Count(lot=>lot.SuppliedByPlayer)>=LocalTrade.InboundLimit)return "У фракций нет места для поставки.";
            int region=item.Purchase?.Region??item.Origin;
            int price=item.Purchase is {} receipt
                ? (int)Math.Max(1,((long)receipt.BasePrice*item.Qty+receipt.Quantity/2)/receipt.Quantity)
                : w.Locker.Trade.RegionalPrice(item,region);
            if(w.Locker.Early.Budget(shop)<a.Quantity)return "Недостаточно денег у торговца.";
            w.Locker.Early.Funds[shop]=w.Locker.Early.Budget(shop)-a.Quantity;
            var stock=new Consignment(shop,region,item.Loose(),price){PlayerSupply=true};
            seat.Demand=Math.Min(3,seat.Demand+item.Qty);
            p.Stash.Remove(item);
            w.Locker.Trade.Inbound.Add(stock);
            p.Wallet+=a.Quantity;
            w.Notices.Add(new(p.Id,"За поставку · "+Rubles.Gain(a.Quantity),"ok"));
        }
        else if(Work(w,p,shop,verb,a) is {} problem)return problem;
        w.Changed=true;
        return null;
    }
}

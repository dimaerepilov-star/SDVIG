namespace Sdvig;

public static partial class Factions
{
    public record Lot(int Shop,string Key,int Cost,int Limit,int Rank=0,int Qty=1,int Quality=100)
    {
        public Offer? Legacy {get;init;}
        public string Code=>Legacy==null?Shop+"."+Key:"trade."+Legacy.Code;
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
        return score<-20?cost*5/4:cost;
    }
    public static bool Available(Lot lot,Standing seat)=>seat.Score>=-60 &&
        (lot.Rank==0 || seat.Score>=lot.Rank && seat.Stage>=lot.Rank/20) &&
        (seat.Score>=-20 || lot==Lots.First(l=>l.Shop==lot.Shop));
    public static int Buyer(Stock def)=>def.Area switch{
        "workshop" or "conveyor"=>0,"freight"=>1,"office" or "compressors"=>2,"shelves"=>3,_=>-1
    };
    static int Bonus(Standing s,int price,int qty)=>price*Math.Min(3-s.Demand,qty)/(2*qty);
    public static int Bid(Find item,Standing seat)=>Goods.Worth(item)+Bonus(seat,Goods.Worth(item),item.Qty);

    public static object? Board(Player p,Locker? locker=null)
    {
        if(p.Relations is not {} book || p.Zone!=0)return null;
        return new {
            papers=book.Papers?0:p.Stash.FirstOrDefault(i=>i.Key=="plant_notebook")?.Id??0,
            book.Supply,airOrder=locker?.Dispatch.View(),
            contacts=All.Select((u,shop)=>{
                var s=book.Seats[shop];
                var job=Current(shop,s);
                var preview=locker==null?default:Journal(book,locker.Trade,shop);
                return new { u.Name,u.Title,u.Interest,s.Score,s.Stage,s.Active,s.Done,
                    ties=locker==null?null:Enumerable.Range(0,All.Length).Select(i=>locker.Trade.Relation(shop,i)).ToArray(),
                    paperGain=preview.Gain,paperLoss=preview.Loss,paperChange=preview.Change,paperReward=PaperReward,
                    demand=3-s.Demand,level=Level(s.Score),job.Label,job.Target,reward=Reward(s),
                    offers=Catalog.Where(l=>l.Shop==shop).Select(l=>(object)new {l.Key,l.Code,l.Qty,l.Rank,l.Quality,
                        needs=l.Legacy?.Needs,price=Price(l,s.Score,locker),left=l.Limit-book.Bought.GetValueOrDefault(l.Code),open=Available(l,s)})
                        .Concat(book.Reserved.Where(c=>c.Shop==shop).Select(c=>c.Offer(s.Score))),
                    bids=p.Stash.Where(i=>Buyer(i.Type)==shop).Select(i=>new {i.Key,i.Id,i.Qty,price=Bid(i,s),extra=Bonus(s,Goods.Worth(i),i.Qty)})
                };
            })
        };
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
            if(p.Wallet<a.Quantity)return "Недостаточно денег в кошельке.";
            if(lot.Legacy is {Needs:{} inputs} exchange)
            {
                if(a.Ver!=w.Locker.Revision)return Stale;
                if(Production.Exchange(w.Locker,inputs) is {} error)return error;
                Production.Deliver(w.Locker,p,exchange);
                w.Notices.Add(new(p.Id,"На общем складе · "+Goods.ByKey[lot.Key].Name+" ×"+lot.Qty,"ok"));
            }
            else
            {
                var item=w.Locker.Create(lot.Key,lot.Qty);
                if(lot.Quality<100)item=item with {Integrity=lot.Quality,Ceiling=Math.Min(95,lot.Quality+12)};
                Locker.Deposit(p.Stash,item);
                p.Wallet-=a.Quantity;
                w.Notices.Add(new(p.Id,"В тайнике · "+item.Type.Name+"   /   −"+Rubles.Format(a.Quantity),"ok"));
            }
            book.Bought[lot.Code]=count+1;
        }
        else if(verb=="supply")
        {
            var item=p.Stash.FirstOrDefault(i=>i.Id==a.Item);
            if(seat.Score<-60 || item==null || Buyer(item.Type)!=shop || Bid(item,seat)!=a.Quantity)return Stale;
            seat.Demand=Math.Min(3,seat.Demand+item.Qty);
            p.Stash.Remove(item);
            p.Wallet+=a.Quantity;
            w.Notices.Add(new(p.Id,"За поставку · "+Rubles.Gain(a.Quantity),"ok"));
        }
        else if(Work(w,p,shop,verb,a) is {} problem)return problem;
        w.Changed=true;
        return null;
    }
}

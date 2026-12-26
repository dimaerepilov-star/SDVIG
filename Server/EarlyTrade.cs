namespace Sdvig;

public sealed partial class EarlyBase
{
    // Until merchant accounts exist, each desk starts with one catalogue rotation.
    public Dictionary<int,long> Funds {get;set;}=[];
    public long Budget(int shop)=>Funds.TryGetValue(shop,out var n)?n:
        Factions.Catalog.Where(t=>t.Shop==shop).Sum(t=>(long)t.Cost*t.Limit);
    static int Left(Factions.Lot lot,Relations book,PatrolOutfitter? store)
    {
        int n=lot.Limit-book.Bought.GetValueOrDefault(lot.Code);
        if(lot.Basic)n=Math.Min(n,book.ReserveLeft(lot));
        if(PatrolOutfitter.Shared(lot))n=Math.Min(n,store?.Inventory(lot).Count(i=>i.Key==lot.Key)??1);
        return n;
    }
    static string? Cart(World w,Player p,Request r,Locker draft,Player actor,List<(bool Shared,Find Item)> consumed,
        Func<Line,int,string?> take,ref Quote q,out Action? commit)
    {
        commit=null;
        if(r.Lines is not {Length:>0} lines)return "Корзина пуста.";
        var l=w.Locker!;var book=p.Relations!;var seat=book.Seats[r.Shop];
        var store=PatrolOutfitter.For(w);
        var purchases=new List<Factions.Lot>();
        var deliveries=new List<Consignment>();
        var sales=new List<Consignment>();
        var suppliers=new List<(Factions.Lot Lot,Find Item,int Price)>();
        var balance=new Dictionary<string,int>();
        var amounts=new List<Line>();
        var outputs=new List<(Find Item,bool Shared)>();
        long buy=0,sell=0;
        foreach(var line in lines.Where(t=>t.Id>0))
        {
            if(take(line,8) is {} problem)return problem;
            var item=consumed[^1].Item;
            if(line.Code=="input")
            {
                balance[item.Key]=balance.GetValueOrDefault(item.Key)+item.Qty;
                amounts.Add(line with {Price=0,Left=0});
                continue;
            }
            if(seat.Score< -60 || Factions.Buyer(item.Type)!=r.Shop || !Factions.SaleGood(item))return "Эту вещь нельзя продать здесь.";
            int bid=Factions.Bid(item,seat,l);
            if(bid<=0)return "Выкуп этой вещи недоступен.";
            int region=item.Purchase?.Region??item.Origin;
            int basePrice=item.Purchase is {} receipt?(int)Math.Max(1,((long)receipt.BasePrice*item.Qty+receipt.Quantity/2)/receipt.Quantity):
                l.Trade.RegionalPrice(item,region);
            sales.Add(new(r.Shop,region,item.Loose(),basePrice){PlayerSupply=true});
            amounts.Add(line with {Price=bid,Left=0});sell+=bid;
        }
        if(l.Trade.Inbound.Count(i=>i.SuppliedByPlayer)+sales.Count>LocalTrade.InboundLimit)return "Нет места для поставки торговцу.";
        foreach(var line in lines.Where(t=>t.Id==0))
        {
            if(book.Reserved.FirstOrDefault(c=>c.Shop==r.Shop && c.Code==line.Code) is {} delivery)
            {
                if(line.Qty!=1 || deliveries.Contains(delivery) || seat.Score< -20)return "Поставка недоступна.";
                int ask=delivery.Ask(seat.Score,l);
                deliveries.Add(delivery);buy+=ask;
                outputs.Add((delivery.Item with {Purchase=new(delivery.Region,delivery.Price,ask,delivery.Item.Qty)},false));
                amounts.Add(line with {Price=ask,Left=1});continue;
            }
            var lot=Factions.Catalog.FirstOrDefault(t=>t.Shop==r.Shop && t.Code==line.Code);
            if(lot==null || !Factions.Available(lot,seat))return "Предложение недоступно.";
            int left=Left(lot,book,store)-purchases.Count(t=>t.Code==lot.Code);
            if(line.Qty>left)return $"Остаток «{Goods.ByKey[lot.Key].Name}» ×{left}.";
            int price=Factions.Price(lot,seat.Score,l);
            amounts.Add(line with {Price=price,Left=left});
            for(int n=0;n<line.Qty;n++)
            {
                purchases.Add(lot);buy+=price;
                if(lot.Legacy?.Needs is {} needs)
                    foreach(var part in needs)balance[part.Key]=balance.GetValueOrDefault(part.Key)-part.Qty;
                if(PatrolOutfitter.Shared(lot))
                {
                    if(store==null){store=PatrolOutfitter.Initial(draft.Next);draft.Next+=store.Size;}
                    var piece=store.Inventory(lot).FirstOrDefault(i=>i.Key==lot.Key && !suppliers.Any(t=>t.Item.Id==i.Id));
                    if(piece==null)return "Товар закончился.";
                    suppliers.Add((lot,piece,price));outputs.Add((piece with {Purchase=new(0,lot.Cost,price,lot.Qty)},false));
                    continue;
                }
                int cap=Goods.ByKey[lot.Key].Cap;
                for(int rest=lot.Qty;rest>0;rest-=cap)
                {
                    var item=draft.Create(lot.Key,Math.Min(rest,cap));
                    if(price>0)item=item with {Purchase=new(0,lot.Cost,price,lot.Qty)};
                    if(lot.Quality<100)item=item with {Integrity=lot.Quality,Ceiling=Math.Min(95,lot.Quality+12)};
                    outputs.Add((item,price==0 && !Goods.Personal(item)));
                }
            }
        }
        if(balance.Values.Any(n=>n!=0) || lines.Any(t=>t.Id<0))return "Состав бартера изменился. Проверьте материалы.";
        q=q with {Buy=buy,Sell=sell,Wallet=p.Wallet+sell-buy,Lines=amounts.ToArray()};
        if(q.Wallet<0)return "Недостаточно денег в кошельке.";
        long funds=l.Early.Budget(r.Shop)+buy-sell;
        if(funds<0)return "Недостаточно денег у торговца.";
        foreach(var (item,shared) in outputs)
            if(!BaseStorage.TryDeposit(draft,actor,item,shared))
                return $"{(shared?"Общий склад":"Личный схрон")} · «{item.Type.Name}» ×{item.Qty} · требуется {item.Width}×{item.Height} яч.";
        commit=()=>{
            l.Early.Funds[r.Shop]=funds;
            foreach(var lot in purchases)
            {
                book.Bought[lot.Code]=book.Bought.GetValueOrDefault(lot.Code)+1;
                if(lot.Basic)book.BaseUsed[lot.Code]=book.BaseUsed.GetValueOrDefault(lot.Code)+1;
            }
            foreach(var delivery in deliveries)book.Reserved.Remove(delivery);
            foreach(var (lot,item,price) in suppliers)
            {
                if(PatrolOutfitter.For(w)==null)l.PendingSupplier=store;
                store!.Inventory(lot).Remove(item);store.Receipts+=price;
            }
            l.Trade.Inbound.AddRange(sales);
            seat.Demand=Math.Min(3,seat.Demand+sales.Sum(t=>t.Item.Qty));
        };
        return null;
    }

    public const string Accepted="Заказ принят",Waiting="Ожидается поставка",Transit="В пути",Ready="Готов к получению",
        Lost="Поставка сорвана",Closed="Заказ закрыт";
    const string NoSupply="Нет доступного источника поставки.";
    // The local patrol can pick these exact stack sizes from regional cabinets.
    // Other catalogue entries (including empty finite equipment stock) have no guaranteed
    // replenishment mechanism in this slice. An existing shipment remains collectable.
    internal static int SupplyRoute(Factions.Lot lot)=>lot.Legacy?.Needs==null
        ? (lot.Shop,lot.Key,lot.Qty) switch {(0,"wire",1) or (0,"bolts",3)=>1,(3,"cloth",1)=>3,_=>0}:0;
    internal static string SupplyName(int route)=>route==0?"":"Патруль · "+Routes.Get(route).Name;
    internal static string OrderReason(Factions.Lot lot,World? world)
    {
        int route=SupplyRoute(lot);
        if(route==0)return NoSupply;
        return world!=null && !Routes.Open(world,route)?"Маршрут поставки ещё не открыт.":"";
    }
    public sealed record Order(int Id,int Owner,int Shop,string Key,int Price,int Advance,int Route)
    {
        public string Status {get;set;}=Accepted;
        public string Reason {get;set;}="";
        public int Credit {get;set;}
        public bool Searching {get;set;}
        public bool Located {get;set;}
        public int SearchBox {get;set;}
        public string Code {get;set;}="";
        public int Qty {get;set;}=1;
        public Find? Cargo {get;set;}
        public int Due=>Status==Closed?0:Price-Advance-Credit;
        internal bool HasSource=>Factions.Catalog.Any(t=>t.Shop==Shop && t.Code==Code && t.Key==Key &&
            t.Qty==Qty && Route!=0 && SupplyRoute(t)==Route);
        internal bool RefundOnly=>Status!=Closed && Cargo==null && !HasSource;
        internal bool CanRetry=>Status==Lost && !Searching && HasSource;
        internal bool CanSearch=>Status==Lost && !Searching && Cargo!=null && Reason!="Поиск не удался";
        public object View()=>new {Id,Shop,Key,Price,Advance,Credit,Due,Status,Reason,Searching,
            source=HasSource?SupplyName(Route):Cargo!=null?"Груз фракции":"",RefundOnly,CanRetry,CanSearch};
    }
    public List<Order> Orders {get;set;}=[];
    public int NextOrder {get;set;}=1;
    internal void RestoreOrders()
    {
        // Old saves may hold a paid advance for a lot the patrol cannot bring.
        // Leave the wallet unchanged until the owner explicitly claims the refund.
        foreach(var o in Orders.Where(o=>o.RefundOnly))
        {
            o.Status=Lost;o.Searching=false;o.Located=false;o.SearchBox=0;
            o.Reason=NoSupply+" Верните аванс.";
        }
    }
    string? OrderCommand(World w,Player p,Request r,Locker draft,Player actor,ref Quote q,out Action? commit)
    {
        commit=null;
        if(r.Action=="order")
        {
            var book=p.Relations!;var seat=book.Seats[r.Shop];
            var lot=Factions.Catalog.FirstOrDefault(t=>t.Shop==r.Shop && t.Code==r.Key);
            if(lot==null || !Factions.Available(lot,seat) || lot.Legacy?.Needs!=null || Left(lot,book,PatrolOutfitter.For(w))>0 ||
                Orders.Any(o=>o.Owner==p.Id && o.Key==lot.Key && o.Status!=Closed))return "Заказ недоступен.";
            string unavailable=OrderReason(lot,w);
            if(unavailable!="")return unavailable;
            int price=Factions.Price(lot,seat.Score,w.Locker),advance=(price+2)/4;
            if(p.Wallet<advance)return "Не хватает денег на аванс.";
            q=q with {Buy=advance,Wallet=p.Wallet-advance,Lines=[new(lot.Code,Price:price)]};
            commit=()=>Orders.Add(new(NextOrder++,p.Id,r.Shop,lot.Key,price,advance,SupplyRoute(lot)){Code=lot.Code,Qty=lot.Qty});
            return null;
        }
        var order=Orders.FirstOrDefault(o=>o.Id==r.Id && o.Owner==p.Id);
        if(order==null)return "Заказ недоступен.";
        switch(r.Action)
        {
            case "refund" when order.Status==Lost && !order.Searching:
                q=q with {Wallet=p.Wallet+order.Advance};
                commit=()=>{order.Status=Closed;order.Cargo=null;order.Reason="Аванс возвращён";};break;
            case "retry" when order.CanRetry:
                commit=()=>{order.Status=Accepted;order.Cargo=null;order.Reason="Повторный заказ";};break;
            case "search" when order.CanSearch:
                commit=()=>{order.Searching=true;order.SearchBox=0;order.Located=false;order.Reason="Поиск груза · "+Routes.Get(order.Route).Name;};break;
            case "collect" when order.Status==Ready && order.Cargo is {} cargo:
                if(p.Wallet<order.Due)return "Не хватает денег на доплату.";
                if(!BaseStorage.TryDeposit(draft,actor,cargo with {Purchase=new(order.Route,order.Price,order.Price-order.Credit,cargo.Qty)},false,true))
                    return "Освободите место в личном схроне.";
                q=q with {Buy=order.Due,Wallet=p.Wallet-order.Due};
                commit=()=>{Funds[order.Shop]=Budget(order.Shop)+order.Price-order.Credit;order.Cargo=null;order.Status=Closed;order.Reason="Товар получен";};break;
            default:return "Заказ изменился.";
        }
        return null;
    }
    // A contract may restore a quota. Only an existing, uniquely owned unit can start a shipment.
    static bool Eligible(World w,Player p,Order o,out Factions.Lot? lot)
    {
        lot=Factions.Catalog.FirstOrDefault(t=>t.Shop==o.Shop && t.Code==o.Code);
        return lot!=null && p.Relations is {} book && Routes.Open(w,o.Route) &&
            Factions.Available(lot,book.Seats[o.Shop]) && book.Bought.GetValueOrDefault(lot.Code)<lot.Limit &&
            (!lot.Basic || book.ReserveLeft(lot)>0);
    }
    static void Ship(Order o,Find item,Relations book,Factions.Lot lot)
    {
        o.Cargo=item.Loose();o.Status=Transit;o.Reason="Груз отправлен";
        book.Bought[o.Code]=book.Bought.GetValueOrDefault(o.Code)+1;
        if(lot.Basic)book.BaseUsed[o.Code]=book.BaseUsed.GetValueOrDefault(o.Code)+1;
    }
    static void Journal(World w,Player p,Order o)
    {
        UI06Atlas.Record(w,p,"history",$"Заказ №{o.Id} · {Goods.ByKey[o.Key].Name}",
            $"{o.Reason} · Цена {Rubles.Format(o.Price)} · Аванс {Rubles.Format(o.Advance)} · Зачёт {Rubles.Format(o.Credit)} · Остаток {Rubles.Format(o.Due)}",
            "Снабженец",o.Status);
        w.Changed=true;
    }
    public void Dispatch(World w,Player p)
    {
        var l=w.Locker!;
        foreach(var o in Orders.Where(o=>o.Owner==p.Id && o.Status is Accepted or Waiting))
        {
            var before=(o.Status,o.Reason);
            o.Status=Waiting;o.Reason=Routes.Open(w,o.Route)?"Ожидается товар фракции":"Маршрут недоступен";
            if(before!=(o.Status,o.Reason))Journal(w,p,o);
            if(!o.HasSource || !Eligible(w,p,o,out var supply))continue;
            var incoming=l.Trade.Inbound.FirstOrDefault(t=>t.Shop==o.Shop && t.Region==o.Route &&
                t.Item.Key==o.Key && t.Item.Qty==o.Qty && !t.SuppliedByPlayer);
            if(incoming!=null)
            {
                l.Trade.Inbound.Remove(incoming);
                Ship(o,incoming.Item,p.Relations!,supply!);
                Journal(w,p,o);
            }
            else if(PatrolOutfitter.Shared(supply!))
            {
                var inventory=PatrolOutfitter.For(w)?.Inventory(supply!);
                if(inventory?.FirstOrDefault(t=>t.Key==o.Key && t.Qty==o.Qty) is not {} actual)continue;
                inventory.Remove(actual);
                Ship(o,actual,p.Relations!,supply!);
                Journal(w,p,o);
            }
        }
    }
    internal bool Requested(int region,Find item)=>Orders.Any(o=>o.Route==region && o.Status is Accepted or Waiting &&
        o.Key==item.Key && o.Qty==item.Qty);
    internal bool Receive(World w,int region,Find item)
    {
        foreach(var o in Orders.Where(o=>o.Route==region && o.Status is Accepted or Waiting && o.Key==item.Key && o.Qty==item.Qty))
        {
            var owner=w.Players.Values.FirstOrDefault(t=>t.Id==o.Owner);
            if(owner==null || !o.HasSource || !SupplyRun.RegionalMaterial(item,region) || !Eligible(w,owner,o,out var lot))continue;
            Ship(o,item,owner.Relations!,lot!);
            Journal(w,owner,o);
            return true;
        }
        return false;
    }
    public void Inspect(Player p,Sector m,Cache bin)
    {
        foreach(var o in Orders.Where(o=>o.Owner==p.Id && o.Route==m.Region && o.Searching && !o.Located && o.Cargo!=null))
        {
            if(o.SearchBox==0)
            {
                var boxes=m.Caches!.Where(b=>b.Kind is "cabinet" or "case" && (b.Hidden>0 || b==bin)).OrderBy(b=>b.Id).ToArray();
                if(boxes.Length==0)continue;
                o.SearchBox=boxes[o.Id%boxes.Length].Id;
            }
            if(o.SearchBox==bin.Id)o.Located=true;
        }
    }
    public void ReturnFromRaid(World w,Player p,Sector m,bool extract)
    {
        if(m.Region==0)return;
        foreach(var o in Orders.Where(o=>o.Owner==p.Id && o.Route==m.Region))
        {
            var before=(o.Status,o.Reason);
            if(o.Searching)
            {
                SearchResult(o,extract && o.Located?o.Cargo:null);
            }
            else if(o.Status==Transit)
            {
                if(!extract || !Routes.Open(w,o.Route))Disrupt(o);
                else if(o.Cargo!=null){o.Status=Ready;o.Reason="Груз прибыл";}
            }
            if(before!=(o.Status,o.Reason))Journal(w,p,o);
        }
        if(extract)Dispatch(w,p);
    }
    public static void Disrupt(Order o)
    {
        if(o.Status is not (Transit or Waiting))return;
        o.Status=Lost;o.Reason="Маршрут прерван";
    }
    public static void SearchResult(Order o,Find? cargo)
    {
        if(!o.Searching || o.Status!=Lost || cargo!=null && cargo.Key!=o.Key)return;
        o.Searching=false;
        if(cargo==null){o.Cargo=null;o.Reason="Поиск не удался";return;}
        o.Cargo=cargo;o.Status=Ready;o.Credit=o.Advance;o.Reason="Груз найден";
    }
}

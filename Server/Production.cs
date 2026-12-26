namespace Sdvig;

public record Ingredient(string Key,int Qty);
public record Recipe(string Key,string Name,string Effect,Ingredient[] Needs,int Cost=0,bool Project=false)
{
    public int Cost {get;init;}=checked(Cost*Rubles.Unit);
    public int Seconds=>Project?0:Key switch{"pouch"=>3,"lampUnit"=>5,_=>4};
}
public record Offer(string Key,int Qty,int Price,int Trader,int Limit,int Trust=0,Ingredient[]? Needs=null)
{
    public int Price {get;init;}=checked(Price*Rubles.Unit);
    public string Code=>Needs==null?Key:"swap-"+Key;
}
public record Batch(string Key,int Qty,long Due){public int? Quality {get;init;}}
public record SupplyList(string Key,string Name,Ingredient[] Needs,int MissingCost);

// Prices and quantities always come from this catalogue, never from a client.
public static class Production
{
    public static readonly Recipe[] Recipes=[
        new("pouch","Гермочехол","Возьми со склада и отметь одну находку в рюкзаке. При аварийном возврате чехол сбережёт её и израсходуется.",
            [new("cloth",1),new("tape",1)]),
        new("lampUnit","Светильник","Нужен для освещения участка. Лишние светильники можно продать.",
            [new("lamp",1),new("wire",1),new("bolts",2)]),
        new("fasteners","Монтажный набор","Пригодится для стеллажа и медпункта. Набор стоит дороже отдельных деталей.",
            [new("nails",10),new("bolts",3),new("tape",1)]),
        new("lights","Освещение участка","Включает свет у шкафов. Вещи на земле видны с 18 метров вместо 9.",
            [new("lampUnit",1),new("fuse",1)],3,true),
        new("shelves","Стеллаж снабжения","У всех торговцев покупка партии дешевле на 8 000 руб. Условия бартера прежние.",
            [new("fasteners",1),new("bolts",2)],5,true),
        new("clinic","Медпункт","На каждую следующую вылазку всем выдают две аптечки в одной стопке.",
            [new("fasteners",1),new("cloth",2),new("tape",1)],8,true),
        new("lift","Привод подъёмника","Вся смена сможет пользоваться грузовым подъёмником в подвале без разовых пропусков.",
            [new("bearing",1),new("relayUnit",1),new("fasteners",1)],10,true)
    ];
    public static readonly Offer[] Offers=[
        new("bolts",3,6,0,3),new("nails",10,4,0,3),new("tape",1,4,0,3),
        new("tape",1,0,0,2,Needs:[new("bolts",2),new("nails",5)]),
        new("fasteners",1,13,0,1,1),
        new("vest",1,0,0,1,2,[new("fasteners",1),new("cloth",1)]),
        new("cloth",1,5,1,4),new("aid",1,5,1,3),
        new("aid",1,0,1,2,Needs:[new("cloth",1),new("tape",1)]),
        new("pouch",1,9,1,1,1),
        new("cloth",3,0,1,1,2,[new("fuse",2)]),
        new("lamp",1,4,2,3),new("wire",1,6,2,3),new("fuse",1,5,2,2),new("pass",1,3,2,2),
        new("pass",1,0,2,1,Needs:[new("lamp",1)]),
        new("lampUnit",1,13,2,1,1),
        new("wire",2,0,2,1,2,[new("fuse",2),new("bolts",2)])
    ];
    public static int Price(Offer offer,Locker shelf)=>offer.Needs!=null?0:offer.Price-(shelf.Projects.Contains("shelves")?Rubles.ShelfDiscount:0);

    public static string? Track(World w,Player p,string key)
    {
        if(Recipes.FirstOrDefault(x=>x.Key==key) is not {} recipe)return "Выбери рецепт.";
        var shelf=w.Locker!;
        if(shelf.Projects.Contains(key))return "Проект уже завершён.";
        bool clear=shelf.OrderKey==key;
        shelf.OrderKey=clear?"":key;
        w.Report(clear?$"{p.Name} снял заявку «{recipe.Name}».":$"{p.Name} запросил детали для «{recipe.Name}».");
        foreach(int id in w.Online)w.Notices.Add(new(id,clear?"Список смены закрыт":"Заявка смены  ·  "+recipe.Name));
        return null;
    }

    // Expand a missing assembly, then subtract each raw stock total only once.
    // The list is informational and reserves neither items nor currency.
    public static SupplyList? Shopping(World w)
    {
        if(w.Locker is not {} shelf || shelf.OrderKey.Length==0)return null;
        var recipe=Recipes.Single(r=>r.Key==shelf.OrderKey);
        var parts=new Dictionary<string,int>();
        void Need(Ingredient i,int sets=1)=>parts[i.Key]=parts.GetValueOrDefault(i.Key)+i.Qty*sets;
        foreach(var need in recipe.Needs)
        {
            var product=Recipes.FirstOrDefault(r=>r.Key==need.Key && !r.Project);
            if(product==null){Need(need);continue;}
            int missing=need.Qty-shelf.Total(need.Key);
            if(missing>0)foreach(var part in product.Needs)Need(part,missing);
        }
        var shopping=parts.Select(pair=>new Ingredient(pair.Key,pair.Value-shelf.Total(pair.Key))).Where(i=>i.Qty>0).ToArray();
        return new(recipe.Key,recipe.Name,shopping,(int)Math.Max(0,recipe.Cost-w.Balance));
    }

    public static string? Buy(World w,Player p,string key)
    {
        if(w.Rules!=null)return "Выбери предложение у фракции.";
        if(Offers.FirstOrDefault(x=>x.Code==key) is not {} offer)return "Такой партии нет.";
        var shelf=w.Locker!;
        var book=p.Career;
        if(book.Contacts[offer.Trader].Trust<offer.Trust)return "Сначала выполни поручение торговца.";
        if(book.Left(offer)<=0)return "Твои партии закончились. Заверши принятый контракт.";
        int price=Price(offer,shelf);
        if(p.Wallet<price)return $"В кошельке не хватает {Rubles.Format(price-p.Wallet)}";
        if(offer.Needs is {} inputs && Exchange(shelf,inputs) is {} error)return error;
        p.Wallet-=price;
        book.Spent[offer.Code]=book.Spent.GetValueOrDefault(offer.Code)+1;
        Deliver(shelf,p,offer);
        if(offer.Needs==null)p.BagRevision++;
        string name=Goods.ByKey[offer.Key].Name;
        string cost=price==0?"Обмен":"−"+Rubles.Format(price);
        w.Report($"{p.Name} получил «{name}» ×{offer.Qty}. {cost}.");
        w.Notices.Add(new(p.Id,$"{(offer.Needs==null?"В тайнике":"На складе")}  ·  {name} ×{offer.Qty}    /    {cost}","ok"));
        return null;
    }
    internal static void Deliver(Locker shelf,Player p,Offer offer)
    {
        int cap=Goods.ByKey[offer.Key].Cap;
        for(int left=offer.Qty;left>0;left-=cap)
        {
            var purchase=shelf.Create(offer.Key,Math.Min(left,cap));
            if(offer.Needs==null)Locker.Deposit(p.Stash,purchase);
            else shelf.Store(purchase);
        }
    }
    internal static string? Exchange(Locker shelf,Ingredient[] inputs)
    {
        foreach(var part in inputs)if(shelf.Total(part.Key)<part.Qty)
            return "Не хватает на складе   /   "+Goods.ByKey[part.Key].Name;
        foreach(var part in inputs)shelf.Spend(part.Key,part.Qty);
        return null;
    }
    public static string? Make(World w,Player p,string key,int count=1)
    {
        if(Recipes.Concat(Clinic.Available(w)).FirstOrDefault(x=>x.Key==key) is not {} spec)return "Неизвестный заказ.";
        var shelf=w.Locker!;
        if(key=="clinic" && w.Rules!=null)return "Завершите строительство у медпункта.";
        if(key=="clinic" && (shelf.Clinic.Paid!=0 || shelf.Clinic.Materials.Count!=0))return "Завершите начатый проект медпункта.";
        if(w.Rules!=null && !UI05Storage.Allowed(shelf,p,4))return "Нет права производства.";
        if(shelf.Projects.Contains(key))return "Улучшение уже действует.";
        if(count<1 || count>30 || spec.Project && count!=1)return "Проверь размер партии.";
        if(w.Rules!=null && !spec.Project && shelf.Early.Durability.GetValueOrDefault(p.Id,100)<count*EarlyBase.Wear(key))
            return "Не хватает прочности инструмента.";
        if(w.Rules!=null && spec.Needs.Any(n=>shelf.Items.Any(i=>i.Key==n.Key && (UI05Storage.Locked(shelf,i) || p.Pinned.Contains(i.Id)))))
            return "Выберите свободные материалы в карточке партии.";
        if(!spec.Project && p.Making!=null)return "На верстаке уже идёт изготовление.";
        if(!spec.Project && w.Rules!=null && !shelf.Early.Power.Workshop)return "Включите питание мастерской.";
        if(w.Balance<spec.Cost)return $"В кассе не хватает {Rubles.Format(spec.Cost-w.Balance)}";
        foreach(var need in spec.Needs)
        {
            int missing=count*need.Qty-shelf.Total(need.Key);
            if(missing>0)return $"Не хватает «{Goods.ByKey[need.Key].Name}» ×{missing}.";
        }
        var before=w.Rules!=null && !spec.Project?shelf.Items.ToArray():null;
        foreach(var need in spec.Needs)shelf.Spend(need.Key,count*need.Qty);
        if(before!=null)
        {
            bool shared=UI05Storage.Material(new Find(0,key));
            int rows=shared?UI05Storage.Rows(shelf):10+2*shelf.StashLevels.GetValueOrDefault(p.Id);
            var grid=new Backpack{Width=10,StorageRows=rows,Items=BaseStorage.Layout(shared?shelf.Items:p.Stash,rows).ToList()};
            if(!shared)grid.Reserves=(shelf.Data05.Areas.GetValueOrDefault(p.Id)??[]).Select(a=>new ReservedArea(a.Col,a.Row,a.Width,a.Height,a.Category)).ToList();
            shelf.Data05.Outputs[p.Id]=new(p.Id,key,count,shared);
            if(grid.Items.Any(i=>i.Row<0) || !BaseStorage.FitsOutputs(shelf,p,grid,shared))
            {
                shelf.Data05.Outputs.Remove(p.Id);
                shelf.Items.Clear();shelf.Items.AddRange(before);
                return "Нет места для всей партии.";
            }
        }
        w.Balance-=spec.Cost;
        if(shelf.OrderKey==key)shelf.OrderKey="";
        if(spec.Project)
        {
            shelf.Projects.Add(key);
            if(w.Rules!=null)shelf.Trade.Project(key);
            w.Report($"{p.Name} завершил проект «{spec.Name}». Из кассы −{Rubles.Format(spec.Cost)}");
            foreach(var id in w.Online)w.Notices.Add(new(id,$"База смены  ·  {spec.Name}","ok"));
        }
        else
        {
            if(w.Rules!=null)shelf.Early.Durability[p.Id]=shelf.Early.Durability.GetValueOrDefault(p.Id,100)-count*EarlyBase.Wear(key);
            p.Making=new Batch(key,count,w.ShiftTicks+spec.Seconds*ShiftCycle.Frequency);
            w.Notices.Add(new(p.Id,$"Изготовление · {spec.Name} ×{count}   /   {spec.Seconds} с","ok"));
        }
        return null;
    }

    public static bool Valid(World w,Player p)
    {
        if(p.Making is not {} job)return true;
        var spec=Recipes.Concat(Clinic.Available(w)).FirstOrDefault(x=>x.Key==job.Key && !x.Project);
        return spec!=null && w.Locker!=null && job.Qty is >=1 and <=30 &&
            job.Due>w.ShiftTicks && job.Due<=w.ShiftTicks+(long)spec.Seconds*ShiftCycle.Frequency;
    }

    public static void Advance(World w)
    {
        // Time belongs to the world, so the owner can walk away or disconnect.
        foreach(var p in w.Players.Values)
        {
            if(p.Making is not {} batch || w.Rules!=null && !w.Locker!.Early.Power.Workshop || batch.Due>w.ShiftTicks)continue;
            var shelf=w.Locker!;

            string name=Goods.ByKey[batch.Key].Name;
            if(w.Rules!=null)
            {
                bool shared=UI05Storage.Material(new Find(0,batch.Key));
                shelf.Data05.Outputs.Remove(p.Id,out var output);
                var target=shared?shelf.Items:p.Stash;
                var before=target.ToArray();
                int completed=0;
                for(;completed<batch.Qty;completed++)
                    if(!BaseStorage.TryDeposit(shelf,p,new Find(shelf.Next+completed,batch.Key){CraftQuality=batch.Quality},shared))break;
                if(completed<batch.Qty)
                {
                    if(output!=null)shelf.Data05.Outputs[p.Id]=output;
                    target.Clear();
                    target.AddRange(before);
                    p.Making=batch with {Due=w.ShiftTicks+ShiftCycle.Frequency};
                    continue;
                }
                shelf.Next+=completed;
                shelf.Revision++;
                p.BagRevision++;
            }
            else for(int i=0;i<batch.Qty;i++)shelf.Store(shelf.Create(batch.Key));
            p.Making=null;
            w.Changed=true;w.CommitAfterTick=true;
            Career.Record(w,p,batch.Key,batch.Qty);
            w.Report($"{p.Name} изготовил «{name}» ×{batch.Qty} для смены.");
            w.Notices.Add(new(p.Id,$"На складе  ·  {name} ×{batch.Qty}","ok"));
        }
    }
}

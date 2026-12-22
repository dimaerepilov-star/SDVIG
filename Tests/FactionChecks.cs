using Sdvig;
using System.Reflection;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void PersonalTrade()
    {
        CampaignMarket();
        CourierBuyback();
        BaseReserve();
        LocalRecycle();
        var w=TestShift();w.Rules=new();
        var a=w.Connect("a");var b=w.Connect("b");
        var before=w.Balance;
        var l=w.Locker!;
        a.Wallet=b.Wallet=12000000;
        var book=a.Relations!;
        Command Order(Player p,string verb,int shop,int item=0,int cost=0,string code="")=>
            new("loot",Rev:p.BagRevision,Text:verb,Stock:new(Item:item,Box:-1,Slot:shop,Quantity:cost,
                Other:p.Relations!.Seats[shop].Stage,Code:code));
        Command Buy(Player p,string code)
        {
            var lot=Factions.Lots.Single(k=>k.Code==code);
            return Order(p,"obtain",lot.Shop,cost:Factions.Price(lot,p.Relations!.Seats[lot.Shop].Score,l),code:code);
        }
        Expect(PlantGoods.List.All(i=>Factions.Buyer(i) is >=0 and <4),"missing buyer");
        foreach(var lot in Factions.Lots)
        {
            var stock=Goods.ByKey[lot.Key];
            Expect(lot.Cost>Goods.Worth(new(1,lot.Key,lot.Qty,Integrity:lot.Quality)) && stock.Cap>=lot.Qty,"profitable lot "+lot.Code);
        }
        No(w,a,Buy(a,"1.coat53"));No(w,a,Buy(a,"3.defib"));
        var order=Buy(a,"2.coat12");Ok(w,a,order);No(w,a,order);No(w,a,Buy(a,"2.coat12"));
        Expect(a.Stash.Single().Integrity==61 && a.Wallet==11888000 && b.Stash.Count==0 && w.Balance==before,"secondhand");
        Ok(w,b,Buy(b,"2.coat12"));
        var altered=Buy(a,"3.aid");No(w,a,altered with {Stock=altered.Stock! with {Quantity=1}});
        Ok(w,a,Order(a,"join",1));
        Ok(w,b,Order(b,"join",1));
        DistrictJobs.Migrate(w);
        var m=w.Jobs!.Single(s=>s.Goal=="bolts");
        Ok(w,a,new("accept",m.Id));
        a.Grid=new Backpack();
        a.Grid.Items.Add(l.Create(m.Goal,m.Required) with {Origin=m.Region});
        DistrictJobs.Evacuated(w,a,m.Region);
        DistrictJobs.Evacuated(w,a,m.Region);
        a.Grid=null;
        Expect(book.Bought.Count==0 && b.Relations!.Bought.Count==1 && book.Supply==1 &&
            book.Seats[1].Done==1 && b.Relations.Seats[1].Done==0,"wrong refill or credit");
        var accept=Order(a,"collect",1);Ok(w,a,accept);No(w,a,accept);
        Expect(w.Routes.Contains(2) && book.Seats[1].Score==20,"route standing");
        Ok(w,a,Buy(a,"1.coat22"));
        var journal=l.Create("plant_notebook");
        a.Stash.Add(journal);
        No(w,b,Order(b,"papers",2,journal.Id));
        var decision=Order(a,"papers",2,journal.Id);Ok(w,a,decision);No(w,a,decision);
        Expect(book.Seats[0].Score==-15 && book.Seats[2].Score==25 && b.Relations!.Seats.All(s=>s.Score==0),"forced loyalty");
        book.Seats[0].Score=-76;
        No(w,a,Buy(a,"0.bolts"));Ok(w,a,Order(a,"join",0));
        Factions.Record(w,a,"scrap",5);
        Ok(w,a,Order(a,"collect",0));
        Expect(book.Seats[0].Score==-56,"no way back from hostility");
        Expect(Buy(a,"0.bolts").Stock!.Quantity==46720,"distrust price");
        Ok(w,a,Buy(a,"0.bolts"));No(w,a,Buy(a,"0.nails"));
        for(int i=0;i<4;i++)
        {
            var x=l.Create("plant_notebook");a.Stash.Add(x);
            int price=Factions.Bid(x,book.Seats[2]);
            Expect(price==Goods.Worth(x)*(i==3?2:3)/2,"demand price");
            No(w,a,Order(a,"supply",2,x.Id,price+1));
            var transfer=Order(a,"supply",2,x.Id,price);Ok(w,a,transfer);No(w,a,transfer);
        }
        book.Seats[1].Score=88;
        No(w,a,Buy(a,"1.coat53"));
        book.Seats[1].Stage=4;
        Ok(w,a,Buy(a,"1.coat53"));
        var temp=Directory.CreateTempSubdirectory("sdvig-contacts-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"world.json"));
            file.Write(w,false);
            var restored=file.Read();
            var saved=restored.Connect("a").Relations!;
            Expect(saved.Papers && saved.Seats[2].Demand==3 && saved.Bought["1.coat53"]==1 && saved.Seats[1].Score==88,"profile reset on load");
            saved.Seats[0].Score=-101;
            try{Salvage.CheckWorld(restored);throw new Exception("impossible reputation");}catch(InvalidDataException){}
        }
        finally{temp.Delete(true);}
    }

    static void CampaignMarket()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);DistrictJobs.Migrate(w);
        var a=w.Connect("seller",true);
        var b=w.Connect("buyer",true);
        Expect(a.Wallet==150000 && b.Wallet==150000 && a.Gear.Length>0 && b.Gear.Length>0,
            "campaign starting grant or gear missing");
        Ok(w,a,new("base"));Ok(w,b,new("base"));
        int region=3;
        w.Routes.Add(region);
        w.Locker!.Garage.Level=Garage.Required(region);
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(region),8869,w.Rules.Difficulty);
        w.Maps.Add(map.Id,map);
        Ok(w,a,new("travel",region));Ok(w,b,new("travel",region));
        Expect(a.Wallet==138000 && b.Wallet==138000,"fare differs from starting grant less 12000");
        w.Return(a,true);w.Return(b,true);
        w.Disconnect(a);
        Expect(w.Connect("seller").Wallet==138000,"reconnect repeated grant");
        var previous=w.Connect("existing-zero");
        previous.Wallet=0; // A saved pre-existing account with a zero balance.
        Expect(World.New().Connect("archive").Wallet==0,"grant leaked outside campaign");

        int Quote(Player p,string code)
        {
            var board=JsonSerializer.SerializeToElement(Factions.Board(p,w.Locker));
            return board.GetProperty("contacts").EnumerateArray().SelectMany(c=>c.GetProperty("offers").EnumerateArray())
                .Single(x=>x.GetProperty("Code").GetString()==code).GetProperty("price").GetInt32();
        }
        Command Obtain(Player p,string code,int amount)=>new("loot",Rev:p.BagRevision,Text:"obtain",
            Stock:new(Box:-1,Slot:0,Quantity:amount,Code:code));
        const string bolts="0.bolts";
        long balance=w.Balance;
        Expect(Quote(a,bolts)==40000 && Quote(b,bolts)==40000,"neutral quote mismatch");
        var found=w.Locker.Create("plant_pliers") with {Integrity=75};
        a.Stash.Add(found);
        var sell=new Command("loot",Rev:a.BagRevision,Text:"supply",Stock:new(Box:-1,Slot:0,Item:found.Id,Quantity:36000));
        Ok(w,a,sell);
        No(w,a,sell with {Rev=a.BagRevision});
        Expect(a.Wallet==174000 && b.Wallet==138000 && w.Balance==balance && a.Stash.All(i=>i.Id!=found.Id) &&
            w.Locker.Trade.Inbound.Single().Item==found,"sale failed to transfer one unchanged instance");
        Expect(Quote(a,bolts)==33333 && Quote(b,bolts)==33333,"market demand differed across profiles");
        b.Relations!.Seats[0].Score=25;
        Expect(Quote(b,bolts)==31667,"demand and reputation not applied to one rounded total");
        Expect(Factions.Price(new(0,"bolts",10005,1),40,w.Locker)==7671,"half-rouble result rounded down");
        No(w,b,Obtain(b,bolts,40000));
        int next=w.Locker.Next;
        Ok(w,b,Obtain(b,bolts,31667));
        Expect(b.Wallet==106333 && w.Balance==balance && b.Stash.Single(i=>i.Id==next) is {Key:"bolts",Qty:3} &&
            b.Relations.Bought[bolts]==1 && a.Relations!.Bought.Count==0,"purchase affected wrong wallet, stock or instance");

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();
        a=w.Connect("seller");b=w.Connect("buyer");
        Expect(a.Wallet==174000 && b.Wallet==106333 && w.Connect("existing-zero").Wallet==0 &&
            w.Locker!.Trade.Inbound.Single().Item==found && Quote(b,bolts)==31667 && b.Relations!.Bought[bolts]==1,
            "wallet, existing account, sold instance, quote or quota changed on reload");

        var job=w.Jobs!.Single(j=>j.Goal=="cloth");
        var storage=w.Locker!;
        var reservations=b.Relations!.Reserved;
        Ok(w,b,new("accept",job.Id));
        b.Grid=new Backpack();
        b.Grid.Items.Add(DistrictJobs.Supply(storage.Create(job.Goal,job.Required),job.Region));
        DistrictJobs.Evacuated(w,b,job.Region);
        b.Grid=null;
        var delivery=reservations.Single();
        Expect(delivery.Item==found && storage.Trade.Inbound.Count==0,"contract replenishment recreated the sold item");
        string code="delivery."+found.Id;
        const int resale=42750;
        No(w,a,Obtain(a,code,resale));
        long wallet=b.Wallet;
        Expect(Quote(b,code)==resale,"reserved offer omitted reputation");
        var stash=b.Stash.ToArray();
        for(int i=stash.Length;i<100;i++)b.Stash.Add(storage.Create("lamp"));
        No(w,b,Obtain(b,code,resale));
        Expect(b.Wallet==wallet && reservations.Single()==delivery,"full stash charged a reserved purchase");
        b.Stash.RemoveRange(stash.Length,b.Stash.Count-stash.Length);
        Ok(w,b,Obtain(b,code,resale));
        No(w,b,Obtain(b,code,resale));
        Expect(b.Wallet==wallet-resale && reservations.Count==0 &&
            b.Stash.Single(i=>i.Id==found.Id) is {Integrity:75},"reserved purchase lost the original ID or charged twice");
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS T202 campaign grant, per-profile fare, shared demand, sold item persistence, stale quote and resale ID");
    }

    static (World World,Player Buyer,Find Item) BuyCourierPliers()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);DistrictJobs.Migrate(w);
        var p=w.Connect("courier-buyer");
        var locker=w.Locker!;
        var item=locker.Create("plant_pliers");
        var transfer=typeof(LocalTrade).GetMethod("Deliver",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var assign=typeof(LocalTrade).GetMethod("Assign",BindingFlags.Instance|BindingFlags.NonPublic)!;
        transfer.Invoke(locker.Trade,[3,item]);
        var reserved=(Consignment)assign.Invoke(locker.Trade,[p.Relations])!;
        Expect(reserved.Price==59000 && reserved.Region==3,"courier regional base fixture");
        transfer.Invoke(locker.Trade,[3,locker.Create("plant_steelNut",3)]);
        string code="delivery."+item.Id;
        var board=JsonSerializer.SerializeToElement(Factions.Board(p,locker));
        int quote=board.GetProperty("contacts")[0].GetProperty("offers").EnumerateArray()
            .Single(o=>o.GetProperty("Code").GetString()==code).GetProperty("price").GetInt32();
        Expect(quote==29500,"courier purchase quote fixture");
        Ok(w,p,new("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Box:-1,Slot:0,Code:code,Quantity:quote)));
        return (w,p,item);
    }

    static void CourierBuyback()
    {
        var (w,p,item)=BuyCourierPliers();
        var locker=w.Locker!;
        var purchased=p.Stash.Single(i=>i.Id==item.Id);
        Expect(p.Wallet==120500 && purchased.Purchase==new PurchaseReceipt(3,59000,29500,1) &&
            Factions.Bid(purchased,p.Relations!.Seats[0],locker)==14750,"discounted courier lot bought back at a profit");
        var oldQuote=new Command("loot",Rev:p.BagRevision,Text:"supply",Stock:new(Item:item.Id,Box:-1,Slot:0,Quantity:32000));
        No(w,p,oldQuote);
        Expect(p.Wallet==120500 && p.Stash.Single(i=>i.Id==item.Id)==purchased,"old buyback quote changed the transaction");

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();p=w.Connect("courier-buyer");locker=w.Locker!;
        purchased=p.Stash.Single(i=>i.Id==item.Id);
        Expect(purchased.Purchase==new PurchaseReceipt(3,59000,29500,1),"purchase receipt lost on reload");
        var sale=new Command("loot",Rev:p.BagRevision,Text:"supply",Stock:new(Item:item.Id,Box:-1,Slot:0,Quantity:14750));
        No(w,p,sale with {Stock=sale.Stock! with {Quantity=32000}});
        Ok(w,p,sale);
        No(w,p,sale with {Rev=p.BagRevision});
        Expect(p.Wallet==135250 && p.Stash.All(i=>i.Id!=item.Id),"courier buyback paid twice or lost the discount");
        save.File.Write(w);
        w=save.File.Read();
        var sold=w.Locker!.Trade.Inbound.Single(l=>l.Item.Id==item.Id);
        Expect(sold.Region==3 && sold.Price==59000 && sold.PlayerSupply && sold.Item.Integrity==item.Integrity &&
            sold.Item.Purchase==purchased.Purchase,"resale changed the instance's regional base or provenance");
        Console.WriteLine("PASS T202 FIX courier: paid 29500, buyback 14750, base 59000 and source region 3 survive reload");
    }

    static void BaseReserve()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);DistrictJobs.Migrate(w);
        var a=w.Connect("basic-a",true);var b=w.Connect("basic-b",true);
        Ok(w,a,new("base"));Ok(w,b,new("base"));
        const string code="3.bandage";
        Command Buy(Player p)=>new("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Box:-1,Slot:3,Code:code,Quantity:16000));
        int Left(Player p)=>JsonSerializer.SerializeToElement(Factions.Board(p,w.Locker)).GetProperty("contacts")[3]
            .GetProperty("offers").EnumerateArray().Single(o=>o.GetProperty("Code").GetString()==code).GetProperty("left").GetInt32();
        Expect(Left(a)==2 && Left(b)==2,"basic offers show the full personal quota as reserve");
        Ok(w,a,Buy(a));Ok(w,a,Buy(a));
        No(w,a,Buy(a));
        Expect(a.Wallet==118000 && Left(a)==0 && Left(b)==2,"basic reserve was shared or third purchase charged");
        Ok(w,b,Buy(b));

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();a=w.Connect("basic-a",true);b=w.Connect("basic-b",true);
        Ok(w,a,new("base"));Ok(w,b,new("base"));
        Expect(Left(a)==0 && Left(b)==1 && a.Relations!.Bought[code]==2 && b.Relations!.Bought[code]==1,
            "loading changed the remaining reserve or personal quota");
        No(w,a,Buy(a));
        Ok(w,a,new("travel",1));
        w.Return(a,true);
        Expect(Left(a)==2 && Left(b)==1 && a.Relations!.Bought[code]==2,"ordinary raid did not restore only the caller's reserve");
        Ok(w,a,Buy(a));Ok(w,a,Buy(a));No(w,a,Buy(a));
        Ok(w,a,new("travel",1));
        w.Return(a,true);
        Expect(Left(a)==1 && a.Relations!.Bought[code]==4,"reserve refill reset the independent personal quota");
        Ok(w,a,Buy(a));No(w,a,Buy(a));
        Expect(a.Wallet==70000 && a.Relations!.Bought[code]==5 && Left(b)==1 && b.Wallet==134000,
            "personal quota or partner reserve changed unexpectedly");
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS T202 FIX basic reserve: two per profile, persisted across load, replenished by a raid, quota five retained");
    }

    static void LocalRecycle()
    {
        static int Price(World w,Player p,string storage,int id)
        {
            using var stock=JsonDocument.Parse(Salvage.Snapshot(w,p,null));
            return stock.RootElement.GetProperty(storage).EnumerateArray().Single(i=>i.GetProperty("id").GetInt32()==id)
                .GetProperty("price").GetInt32();
        }
        static Command Recycle(World w,Player p,int box,int id,int qty)=>new("loot",Rev:p.BagRevision,Text:"recycle",
            Stock:new(Item:id,Box:box,Ver:w.Locker!.Revision,Quantity:qty));

        var (courier,buyer,pliers)=BuyCourierPliers();
        var trade=courier.Locker!;
        long balance=courier.Balance;
        Ok(courier,buyer,new("loot",Rev:buyer.BagRevision,Text:"transfer",Stock:new(Item:pliers.Id,Box:-1,Ver:trade.Revision)));
        Expect(trade.Items.Single(i=>i.Id==pliers.Id).Purchase==new PurchaseReceipt(3,59000,29500,1) &&
            Price(courier,buyer,"items",pliers.Id)==14750,"warehouse transfer lost the courier receipt or quote");
        Ok(courier,buyer,new("loot",Rev:buyer.BagRevision,Text:"transfer",Stock:new(Item:pliers.Id,Box:0,Ver:trade.Revision)));
        int quoted=Price(courier,buyer,"personal",pliers.Id);
        int supplier=Factions.Bid(buyer.Stash.Single(i=>i.Id==pliers.Id),buyer.Relations!.Seats[0],trade);
        var command=Recycle(courier,buyer,-1,pliers.Id,1);
        courier.Changed=false;
        Ok(courier,buyer,command);
        No(courier,buyer,command);
        No(courier,buyer,Recycle(courier,buyer,-1,pliers.Id,1));
        Console.WriteLine($"T202 courier recycle: paid 29500, quoted {quoted}, credited {buyer.Wallet-120500}, supply {supplier}");
        bool courierCorrect=quoted==14750 && supplier==14750 && buyer.Wallet==135250 && courier.Balance==balance &&
            courier.Changed && buyer.Stash.All(i=>i.Id!=pliers.Id);
        using(var save=new CampaignChecks.TestWorld())
        {
            save.File.Write(courier,false);
            courier=save.File.Read();buyer=courier.Connect("courier-buyer");
            No(courier,buyer,command);No(courier,buyer,Recycle(courier,buyer,-1,pliers.Id,1));
            courierCorrect&=buyer.Wallet==135250 && courier.Balance==balance && buyer.Stash.All(i=>i.Id!=pliers.Id);
        }

        bool boltsCorrect=true;
        foreach(int box in new[]{-1,0})
        {
            var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);DistrictJobs.Migrate(w);
            var p=w.Connect("bolts-buyer");
            var shelf=w.Locker!;
            var deliver=typeof(LocalTrade).GetMethod("Deliver",BindingFlags.Instance|BindingFlags.NonPublic)!;
            deliver.Invoke(shelf.Trade,[3,shelf.Create("plant_steelNut",3)]);
            Command Buy()=>new("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Box:-1,Slot:0,Code:"0.bolts",Quantity:20000));
            Ok(w,p,Buy());Ok(w,p,Buy());
            var stack=p.Stash.Single(i=>i.Key=="bolts");
            var receipt=new PurchaseReceipt(0,40000,20000,3);
            Expect(p.Wallet==110000 && stack.Qty==6 && stack.Purchase==receipt,"two bought lots did not merge with their purchase receipt");
            if(box==0)
            {
                Ok(w,p,new("loot",Rev:p.BagRevision,Text:"prepare",Stock:new(Item:stack.Id,Box:-1,Ver:shelf.Revision)));
                var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,w.Rules.Difficulty);
                w.Maps.Add(map.Id,map);w.Enter(p,map);
                var grid=p.Grid!;
                var before=grid.Items.Single(i=>i.Id==stack.Id);
                var cell=Enumerable.Range(0,grid.Width*grid.Height).Select(i=>before with {Id=shelf.Next,Col=i%grid.Width,Row=i/grid.Width})
                    .First(i=>grid.Fits(i));
                Ok(w,p,new("loot",map.Id,p.BagRevision,"split",Stock:new(Item:stack.Id,Quantity:1,Col:cell.Col,Row:cell.Row)));
                var split=grid.Items.Single(i=>i.Id==cell.Id);
                Expect(split.Purchase==receipt && split.Qty==1 && grid.Items.Single(i=>i.Id==stack.Id).Qty==5,"split lost purchased quantities or origin");
                int splitQuote=Price(w,p,"bag",split.Id)+Price(w,p,"bag",stack.Id);
                boltsCorrect&=splitQuote==20000;
                Ok(w,p,new("loot",map.Id,p.BagRevision,"merge",Stock:new(Item:split.Id,Other:stack.Id)));
                Expect(grid.Items.Single(i=>i.Id==stack.Id).Purchase==receipt && grid.Items.All(i=>i.Id!=split.Id),"merge lost provenance or duplicated ID");
                w.Return(p,true);
                Ok(w,p,new("loot",Rev:p.BagRevision,Text:"unloadAll",Stock:new(Box:-1,Ver:shelf.Revision)));
                Ok(w,p,new("loot",Rev:p.BagRevision,Text:"transfer",Stock:new(Item:stack.Id,Box:-1,Ver:shelf.Revision)));
            }
            string packet=box==-1?"personal":"items";
            List<Find> Contents()=>box==-1?p.Stash:w.Locker!.Items;
            var found=shelf.Create("bolts");
            Contents().Add(found);
            int beforeLoad=Price(w,p,packet,stack.Id);
            using var save=new CampaignChecks.TestWorld();
            save.File.Write(w,false);
            w=save.File.Read();p=w.Connect("bolts-buyer");
            Expect(Contents().Single(i=>i.Id==stack.Id) is {Qty:6} saved && saved.Purchase==receipt &&
                Contents().Single(i=>i.Id==found.Id).Purchase==null,"reload mixed bought and found IDs");
            int afterLoad=Price(w,p,packet,stack.Id);
            int foundQuote=Price(w,p,packet,found.Id);
            long cash=w.Balance;
            var sale=Recycle(w,p,box,stack.Id,6);
            No(w,p,sale with {Stock=sale.Stock! with {Quantity=5}});
            Ok(w,p,sale);
            No(w,p,sale);No(w,p,Recycle(w,p,box,stack.Id,6));
            long credited=box==-1?p.Wallet-110000:w.Balance-cash;
            Console.WriteLine($"T202 bolts recycle Box={box}: paid 40000, quoted {beforeLoad}/{afterLoad}, credited {credited}, found quoted {foundQuote}");
            boltsCorrect&=beforeLoad==20000 && afterLoad==20000 && credited==20000 &&
                (box==-1?w.Balance==cash:p.Wallet==110000) && Contents().All(i=>i.Id!=stack.Id) && foundQuote==8000;
            Ok(w,p,Recycle(w,p,box,found.Id,1));
            boltsCorrect&=(box==-1?p.Wallet-110000:w.Balance-cash)==credited+8000 && Contents().Count==0;
            save.File.Write(w);
            w=save.File.Read();p=w.Connect("bolts-buyer");
            No(w,p,sale);No(w,p,Recycle(w,p,box,stack.Id,6));
            boltsCorrect&=(box==-1?p.Wallet-110000:w.Balance-cash)==credited+8000 && Contents().Count==0;
        }
        Expect(courierCorrect && boltsCorrect,"local resale quote, credit, identity or replay regression");
    }
}

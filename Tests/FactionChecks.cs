using Sdvig;

internal static partial class LootChecks
{
    public static void PersonalTrade()
    {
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
            return Order(p,"obtain",lot.Shop,cost:Factions.Price(lot,p.Relations!.Seats[lot.Shop].Score),code:code);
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
        Expect(Buy(a,"0.bolts").Stock!.Quantity==50000,"distrust price");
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
}

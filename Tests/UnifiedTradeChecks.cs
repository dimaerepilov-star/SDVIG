using Sdvig;
using System.Text.Json;

internal static class UnifiedTradeChecks
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception("Unified trade: "+message);
    }

    public static void Run()
    {
        var w=World.New();w.Rules=new();
        Yard17.Attach(w,Yard17.East);
        var a=w.Connect("one");var b=w.Connect("two");
        var shelf=w.Locker!;var book=a.Relations!;
        a.Wallet=500000;
        a.Career.Contacts[0].Trust=2;
        a.Career.Contacts[1]=new(){Active=true,Done=1};
        a.Career.Contacts[2].Trust=2;
        a.Career.Spent["bolts"]=1;a.Career.Spent["swap-aid"]=1;
        book.Bought["0.bolts"]=1;
        book.Seats[0].Stage=1;book.Seats[0].Score=5;
        UnifiedTrade.Restore(w,a);UnifiedTrade.Restore(w,a);
        Check(book.Seats[0] is {Stage:2,Score:25} && book.Seats[2] is {Stage:2,Score:40} &&
            book.Seats[3] is {Active:true,Done:1} && a.Wallet==500000,"repeated trust or lost progress");
        Check(book.Bought["0.bolts"]==2 && book.Bought["trade.swap-aid"]==1 &&
            a.Career.Spent.Count==0 && b.Relations!.Bought.Count==0,"private limits");
        Check(Production.Buy(w,a,"lamp")!=null &&
            Career.Errand(w,a,new("errand",1,Text:"accept"))!=null,"retired counter accepted");
        using(var json=JsonDocument.Parse(Messages.State(w,a)))
        {
            var desks=json.RootElement.GetProperty("factions").GetProperty("contacts");
            var offers=desks.EnumerateArray().SelectMany(d=>d.GetProperty("offers").EnumerateArray()).ToArray();
            Check(desks.GetArrayLength()==4 && offers.Select(o=>o.GetProperty("code").GetString()).Distinct().Count()==offers.Length,
                "duplicate listing");
            foreach(var old in Production.Offers)
                Check(offers.Any(o=>o.GetProperty("key").GetString()==old.Key &&
                    (old.Needs==null ? o.GetProperty("price").GetInt32()>0 :
                    o.GetProperty("code").GetString()=="trade."+old.Code &&
                    o.GetProperty("needs").GetArrayLength()==old.Needs.Length)),"missing "+old.Code);
        }
        Command Order(Player who,string code)
        {
            var lot=Factions.Catalog.Single(l=>l.Code==code);
            return new("loot",Rev:who.BagRevision,Text:"obtain",Stock:new(Box:-1,Ver:shelf.Revision,
                Slot:lot.Shop,Code:code,Quantity:Factions.Price(lot,who.Relations!.Seats[lot.Shop].Score,shelf)));
        }
        shelf.Projects.Add("shelves");
        Check(Factions.Price(Factions.Lots.First(l=>l.Key=="bolts"),0,shelf)==32000,"shelf discount on faction lots");
        foreach(var lot in Factions.Catalog.Where(l=>l.Legacy?.Needs==null))
            Check(Factions.Price(lot,0,shelf)>=Goods.Worth(new(0,lot.Key,lot.Qty,Integrity:lot.Quality)),
                "resale loop "+lot.Code);
        var buy=Order(a,"trade.lamp");
        Check(Commands.Apply(w,a,buy)==null && Commands.Apply(w,a,buy)!=null &&
            a.Wallet==500000-3*Rubles.Unit && a.Stash.Single().Key=="lamp","purchase or replay");
        shelf.Store(shelf.Create("fuse"));shelf.Store(shelf.Create("fuse"));
        var stale=Order(a,"trade.swap-wire");
        Check(Commands.Apply(w,a,stale)!=null && shelf.Total("fuse")==2,"incomplete exchange charged");
        shelf.Store(shelf.Create("bolts",2));
        Check(Commands.Apply(w,a,stale)!=null && shelf.Total("bolts")==2,"stale shared stock");
        Check(Commands.Apply(w,b,Order(b,"trade.swap-wire"))!=null,"rank bypass");
        long wallet=a.Wallet;
        Check(Commands.Apply(w,a,Order(a,"trade.swap-wire"))==null && a.Wallet==wallet &&
            shelf.Total("fuse")==0 && shelf.Total("bolts")==0 && shelf.Items.Count(i=>i.Key=="wire" && i.Qty==1)==2,
            "shared exchange or stack limit");
        Salvage.CheckWorld(w);
        book.Restock();UnifiedTrade.Restore(w,a);
        Check(book.Bought.Count==0 && book.Seats[0].Score==25,"restock undone by migration");

        var archive=World.New();Yard17.Attach(archive,Yard17.East);
        var veteran=archive.Connect("archive");veteran.Wallet=100000;
        Check(Career.Errand(archive,veteran,new("errand",0,Text:"accept"))==null &&
            Production.Buy(archive,veteran,"lamp")==null,"archived shop unavailable");
    }
}

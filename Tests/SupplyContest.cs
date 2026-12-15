using System.Text.Json;
using Sdvig;

static partial class Online
{
    static async Task OfflineRestock(int port)
    {
        var temp=Directory.CreateTempSubdirectory("sdvig-personal-limits-");
        try
        {
            var server=Environment.GetEnvironmentVariable("SDVIG_CURRENT");
            var path=Path.Combine(temp.FullName,"shift.json");
            var w=World.New();Yard17.Attach(w,Yard17.East);w.Connect("test-observer",true).Wallet=15*Rubles.Unit;
            w.Connect("test-absent",true).Wallet=15*Rubles.Unit;
            const string runner="test-operator";
            SortingChecks.LastConsole(w,runner);
            var file=new WorldFile(path);file.Write(w);
            var offer=Array.FindIndex(Production.Offers,o=>o.Code=="pass");
            int Left(JsonElement s)=>s.GetProperty("suppliesLeft")[offer].GetInt32();
            static bool Home(JsonElement s)=>s.GetProperty("me").GetProperty("zone").GetInt32()==0;
            async Task BuyOnce(Peer who)
            {
                await who.Send(new{type="base"});
                var stock=await who.Next(s=>s.GetProperty("type").GetString()=="stock" && s.GetProperty("zone").GetInt32()==0);
                await who.Send(new{type="loot",text="buy",stock=new{code="pass",ver=stock.GetProperty("ver").GetInt32()}});
                await who.State(s=>Home(s) && Left(s)==1);
            }
            string absent,observer;
            using(var service=Start(port,path,server,false,"--campaign"))
            {
                try
                {
                    using var b=await new Peer().Join(port,"test-observer",true,true);
                    observer=b.Token;
                    await BuyOnce(b);
                    using(var a=await new Peer().Join(port,"test-absent",true,true))
                    {
                        absent=a.Token;
                        await BuyOnce(a);
                        await a.Send(new{type="accept",id=3});
                        await a.State(s=>Home(s) && s.GetProperty("me").GetProperty("accepted").EnumerateArray().Any(id=>id.GetInt32()==3));
                    }
                    using var crew=await new Peer().Join(port,runner,true,true);
                    await crew.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==3 && s.GetProperty("team").GetArrayLength()==2);
                    await crew.Send(new{type="startLine",id=3,line=3});
                    await crew.State(s=>Stat(s,"wins")==1);
                    var state=await b.State(s=>Home(s) && !s.GetProperty("missions").EnumerateArray().Any(m=>m.GetProperty("id").GetInt32()==3));
                    if(Left(state)!=1 || Stat(state,"wins")!=0)throw new Exception("observer restocked without an accepted contract");
                    await Task.Delay(1300);
                }
                finally{await Stop(service,path);}
            }
            using(var restart=Start(port,path,server,false,"--campaign"))
            {
                try
                {
                    foreach(var (token,wins) in new[]{(absent,1),(observer,0)})
                    {
                        using var peer=await new Peer().Join(port,token,true,true);
                        await peer.Send(new{type="base"});
                        var state=await peer.State(Home);
                        if(Left(state)!=wins+1 || Stat(state,"wins")!=wins)
                            throw new Exception("restart lost personal stock or offline participation");
                    }
                    if(file.Read().Players.Values.SelectMany(p=>p.Stash).Count(i=>i.Key=="pass")!=2)throw new Exception("restock affected existing purchases");
                }
                finally{await Stop(restart,path);}
            }
            Console.WriteLine("PASS  Three WebSockets: accepted offline restock, no observer refill, existing stock and restart");
        }
        finally{temp.Delete(true);}
    }

    static async Task SupplyContest(int port)
    {
        var temp=Directory.CreateTempSubdirectory("sdvig-two-makers-");
        try
        {
            string path=Path.Combine(temp.FullName,"competition.json");
            var server=Environment.GetEnvironmentVariable("SDVIG_CURRENT");
            var w=World.New();Yard17.Attach(w,Yard17.East);
            var locker=w.Locker!;
            locker.Store(locker.Create("cloth",2));locker.Store(locker.Create("tape",2));
            locker.Store(locker.Create("lamp",1));
            w.Connect("test-first",true).Wallet=15*Rubles.Unit;
            w.Connect("test-second",true).Wallet=15*Rubles.Unit;
            var file=new WorldFile(path);file.Write(w);
            string owner;
            int pouch;
            using(var service=Start(port,path,server,false,"--campaign"))
            {
                try
                {
                    using var a=await new Peer().Join(port,"test-first",true);
                    using var b=await new Peer().Join(port,"test-second",true);
                    Task<JsonElement> Stock(Peer who,int rev)=>who.Next(p=>p.GetProperty("type").GetString()=="stock" &&
                        p.GetProperty("zone").GetInt32()==0 && p.GetProperty("ver").GetInt32()>rev);
                    await Task.WhenAll(a.Send(new{type="base"}),b.Send(new{type="base"}));
                    var stock=await Task.WhenAll(Stock(a,0),Stock(b,0));
                    int version=stock[0].GetProperty("ver").GetInt32();
                    async Task Race(string verb,string code,int id=0)
                    {
                        if(stock[1].GetProperty("ver").GetInt32()!=version)throw new Exception("inconsistent stock revisions");
                        var action=new{type="loot",text=verb,stock=new{item=id,code,ver=version}};
                        await Task.WhenAll(a.Send(action),b.Send(action));
                        stock=await Task.WhenAll(Stock(a,version),Stock(b,version));
                        version=stock[0].GetProperty("ver").GetInt32();
                    }
                    static int Total(JsonElement s,string key)=>s.GetProperty("items").EnumerateArray()
                        .Where(i=>i.GetProperty("key").GetString()==key).Sum(i=>i.GetProperty("qty").GetInt32());
                    await Race("make","pouch");
                    if(stock.Any(s=>Total(s,"pouch")!=0 || Total(s,"tape")!=1 || Total(s,"cloth")!=1))
                        throw new Exception("missing material reservation or instant crafting");
                    stock=await Task.WhenAll(Stock(a,version),Stock(b,version));
                    version=stock[0].GetProperty("ver").GetInt32();
                    if(stock.Any(s=>Total(s,"pouch")!=1 || Total(s,"tape")!=1 || Total(s,"cloth")!=1))
                        throw new Exception("two recipes billed on one revision");
                    pouch=stock[0].GetProperty("items").EnumerateArray().Single(i=>i.GetProperty("key").GetString()=="pouch").GetProperty("id").GetInt32();
                    await Race("wear","",pouch);
                    if(stock.Any(s=>Total(s,"pouch")!=0) || stock.Count(s=>s.GetProperty("pouch").GetInt32()==pouch)!=1)
                        throw new Exception("two players with one cover");
                    owner=stock[0].GetProperty("pouch").GetInt32()==pouch?a.Token:b.Token;
                    await Race("buy","bolts");
                    if(stock.Sum(s=>s.GetProperty("personal").EnumerateArray().Where(i=>i.GetProperty("key").GetString()=="bolts").Sum(i=>i.GetProperty("qty").GetInt32()))!=3)throw new Exception("double purchase");
                    await Race("buy","swap-pass");
                    if(stock.Any(s=>Total(s,"lamp")!=0 || Total(s,"pass")!=1))throw new Exception("double barter");
                    await Race("track","lights");
                    async Task StoreSeparately(Peer who,int pos,string key)
                    {
                        var row=stock[pos].GetProperty("items").EnumerateArray().Single(i=>i.GetProperty("key").GetString()==key);
                        int rev=stock[pos].GetProperty("rev").GetInt32();
                        await who.Send(new{type="loot",text="transfer",rev,stock=new{item=row.GetProperty("id").GetInt32(),ver=version}});
                        stock=await Task.WhenAll(Stock(a,version),Stock(b,version));
                        version=stock[0].GetProperty("ver").GetInt32();
                        if(stock[pos].GetProperty("personal").EnumerateArray().Count(i=>i.GetProperty("key").GetString()==key)!=1 ||
                            stock[1-pos].GetProperty("personal").EnumerateArray().Any(i=>i.GetProperty("key").GetString()==key))
                            throw new Exception("private shelf was exposed");
                    }
                    await StoreSeparately(a,0,"cloth");
                    await StoreSeparately(b,1,"tape");
                    async Task Pack(Peer who,int pos,string key)
                    {
                        int rev=stock[pos].GetProperty("rev").GetInt32();
                        int item=stock[pos].GetProperty("personal").EnumerateArray().Single(i=>i.GetProperty("key").GetString()==key).GetProperty("id").GetInt32();
                        await who.Send(new{type="loot",text="prepare",rev,stock=new{item,box=-1,ver=version}});
                        var updated=await who.Next(p=>p.GetProperty("type").GetString()=="stock" && p.GetProperty("rev").GetInt32()>rev);
                        if(updated.GetProperty("ver").GetInt32()!=version || updated.GetProperty("personal").EnumerateArray().Any(i=>i.GetProperty("key").GetString()==key) ||
                            updated.GetProperty("bag").EnumerateArray().Single(i=>!i.GetProperty("issued").GetBoolean()).GetProperty("key").GetString()!=key)
                            throw new Exception("private packing changed shared version or crossed owners");
                    }
                    await Task.WhenAll(Pack(a,0,"cloth"),Pack(b,1,"tape"));
                    await Task.Delay(1300);
                    var onDisk=file.Read();
                    var lot=Production.Offers.Single(l=>l.Code=="swap-pass");
                    var left=new[]{a,b}.Select(who=>onDisk.Players[who.Token].Career.Left(lot)).Order().ToArray();
                    if(!left.SequenceEqual(new[]{lot.Limit-1,lot.Limit}))throw new Exception("barter charged both profiles");
                    if(onDisk.Players[a.Token].Prepared.Single().Key!="cloth" || onDisk.Players[b.Token].Prepared.Single().Key!="tape")
                        throw new Exception("private stock not saved before disconnect");
                }
                finally{await Stop(service,path);}
            }
            var restored=file.Read();
            if(restored.Balance!=0 || restored.Players.Values.Sum(p=>p.Wallet)!=24*Rubles.Unit || restored.Locker!.OrderKey!="lights" || restored.Players[owner].Pouch?.Id!=pouch)
                throw new Exception("inventory rights lost at restart");
            using(var restart=Start(port,path,server,false,"--campaign"))
            {
                try
                {
                    using var player=await new Peer().Join(port,owner,true);
                    await player.Send(new{type="base"});
                    var state=await player.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
                    var list=state.GetProperty("orderList");
                    if(list.GetProperty("key").GetString()!="lights" || list.GetProperty("needs").GetArrayLength()!=4 ||
                        !list.GetProperty("needs").EnumerateArray().Any(n=>n.GetProperty("key").GetString()=="bolts" && n.GetProperty("qty").GetInt32()==2))
                        throw new Exception("stale shopping list");
                    await player.Next(s=>s.GetProperty("type").GetString()=="stock" && s.GetProperty("pouch").GetInt32()==pouch);
                }
                finally{await Stop(restart,path);}
            }
            Console.WriteLine("PASS  Two WebSockets: concurrent production, equipping, trade, personal barter, private loadouts, request and restart");
        }
        finally{temp.Delete(true);}
    }
}

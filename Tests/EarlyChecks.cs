using Sdvig;
using System.Text.Json;
using Request07=Sdvig.EarlyBase.Request;
using Line07=Sdvig.EarlyBase.Line;

internal static partial class LootChecks
{
    static void Desk07(World w,Player p,int desk)
    {
        var m=w.Maps[w.YardId];
        var stop=HubStop.At(desk,m.Seed==Yard17.West);
        p.X=m.StartX+stop.X;p.Z=m.StartZ-stop.Z;p.Y=0;p.Zone=0;p.HubDesk=desk;
    }
    static void Approach07(World w,Player p,int desk)
    {
        Desk07(w,p,desk);
        var yard=w.Maps[w.YardId];
        double side=yard.Seed==Yard17.West?-1:1;
        var (x,z)=desk switch {
            HubStop.Vendor=>(5.36,16.79),
            HubStop.Power=>(1.25,32.37),
            HubStop.Garage=>(-10.99,17.13),HubStop.Clinic=>(-8.67,9.19),
            _=>throw new ArgumentOutOfRangeException(nameof(desk))
        };
        var stop=HubStop.At(desk,yard.Seed==Yard17.West);
        double shift=p.Id%2==1?-.30:.30;
        foreach(double offset in new[]{shift,0,-shift})
        {
            double px=yard.StartX+side*(x+offset),pz=yard.StartZ-z;
            if(HubStop.Near(yard.Seed==Yard17.West,px-yard.StartX,0,yard.StartZ-pz)!=desk ||
                !Physics.Stand(yard,px,pz,0,out double floor) || Math.Abs(floor)>=.01)continue;
            double dx=yard.StartX+stop.X-px,dz=yard.StartZ-stop.Z-pz,d=Math.Sqrt(dx*dx+dz*dz);
            if(d>.1 && Physics.Wall(yard,px,1.3,pz,dx/d,0,dz/d,d)<d-.08)continue;
            p.X=px;p.Z=pz;p.Yaw=Math.Atan2(dx,-dz);
            Console.WriteLine($"UI07 approach actor={p.Id} desk={desk} x={px:F2} z={pz:F2} floor={floor:F2} distance={d:F2}");
            return;
        }
        throw new InvalidOperationException($"No walkable approach for desk {desk}");
    }
    static void Seed07(World w,IEnumerable<Player> team)
    {
        var l=w.Locker!;
        w.Balance=500000;
        foreach(var p in team)
        {
            Desk07(w,p,HubStop.Vendor);
            p.Wallet=500000;
            foreach(int shop in new[]{0,2}){p.Relations!.Seats[shop].Score=50;p.Relations.Seats[shop].Stage=2;}
            p.Relations!.Bought["2.pass"]=2;
            l.Early.Durability[p.Id]=3;
            p.Stash.AddRange([l.Create("bolts",4),l.Create("fuse",2),l.Create("plant_meter")]);
        }
        foreach(var (key,count) in new[]{("bolts",8),("fuse",4),("wire",1),("wire",1),("cloth",5),("tape",3),("fasteners",1)})
            l.Store(l.Create(key,count));
    }
    static void SearchSeed07(World w,Player a,Player b)
    {
        foreach(var p in new[]{a,b})
        {
            Ok(w,p,new("travel",1));
            p.Studied.Add("lampUnit");p.Arriving=false;p.Yaw=0;
            var map=w.Maps[p.Zone];
            p.X=map.StartX+(p==a?-2:2);p.Z=map.StartZ-7;
            p.Y=map.District?.Height(p.X,p.Z)??0;
            var caches=map.Caches!;
            var box=new Cache{Id=caches.Count+1,Kind="cabinet",Title="Шкаф",X=p.X,Y=p.Y,Z=p.Z-.7,
                Items=[w.Locker!.Create("lampUnit")]};
            caches.Add(box);
            Expect(Salvage.Nearby(p,map)==box,"search seed proximity");
            Console.WriteLine($"AC-2432 prepared player={p.Id} zone={p.Zone} box={box.Id} item={box.Items[0].Id} closed={!box.LidOpen}");
        }
    }
    static Command Cmd07(Request07 r)=>new("loot",Text:"early",Stock:new(Code:JsonSerializer.Serialize(r,JsonSerializerOptions.Web)));
    static void Build07(World w,Player p,string key)
    {
        var l=w.Locker!;
        Desk07(w,p,key=="garage"?HubStop.Garage:HubStop.Clinic);
        int revision=key=="garage"?l.Garage.Revision:l.Early.Works.GetValueOrDefault(key)?.Revision??0;
        var cmd=Cmd07(new("build",Guid.NewGuid().ToString("N"),Key:key,Id:revision));
        Ok(w,p,cmd);
        var due=l.Early.Works[key].Due;
        Expect(due-w.ShiftTicks==120,"four-second construction");
        w.ShiftTicks=due;l.Early.Advance(w);
    }
    static void Capacity07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        void Fill(bool common,int leave=0)
        {
            var list=common?l.Items:a.Stash;
            while(list.Sum(i=>i.Width*i.Height)<100-leave)
                if(!BaseStorage.TryDeposit(l,a,l.Create("lamp"),common))throw new Exception("fill failed");
        }
        void Commit(Request07 request)
        {
            Ok(w,a,Cmd07(request));var preview=l.Early.Last[a.Id];
            Ok(w,a,Cmd07(request with {Token=preview.Token}));
            Expect(l.Early.Last[a.Id].Done,"capacity commit "+request.Op);
        }
        l.Items.Clear();a.Stash.Clear();
        var bolts=l.Create("bolts",2);var fuses=l.Create("fuse",2);
        l.Items.Add(bolts);a.Stash.Add(fuses);
        var swap=new Request07("cart","full",Shop:2,Lines:[new("trade.swap-wire"),new("input",fuses.Id,2),new("input",bolts.Id,2,true)]);
        Fill(true);No(w,a,Cmd07(swap));
        Expect(l.Early.Last[a.Id].Error.Contains("Общий склад") && l.Data05.Common.Count==0 && l.Returns.Count==0,"barter overflow detail");
        l.Items.RemoveRange(l.Items.Count-4,4);
        Ok(w,a,Cmd07(swap));var token=l.Early.Last[a.Id].Token;
        for(int i=0;i<4;i++)Expect(BaseStorage.TryDeposit(l,b,l.Create("lamp"),true),"peer occupied cell");
        No(w,a,Cmd07(swap with {Token=token}));
        Expect(a.Stash.Single().Id==fuses.Id && l.Total("bolts")==2,"race consumed input");
        l.Items.Clear();a.Stash.Clear();
        var cloth=l.Create("cloth");var tape=l.Create("tape");
        a.Stash.Add(cloth);a.Stash.Add(tape);
        Fill(false);
        Desk07(w,a,HubStop.Workshop);
        var make=new Request07("make","fit",Key:"pouch",Qty:1);
        Commit(make);
        Expect(BaseStorage.TryDeposit(l,a,l.Create("lamp"),false),"first free cell");
        Expect(!BaseStorage.TryDeposit(l,a,l.Create("lamp"),false),"private reservation stolen");
        w.ShiftTicks=a.Making!.Due;Production.Advance(w);
        Expect(a.Stash.Count(i=>i.Key=="pouch")==1 && l.Returns.Count==0,"reserved delivery");
        a.Stash.Clear();l.Items.Clear();
        var p1=l.Create("bolts");var p2=l.Create("bolts") with {Purchase=new(0,40000,40000,3)};var c1=l.Create("wire");
        a.Stash.AddRange([p1,p2]);l.Items.Add(c1);
        var fund=new Request07("fund","overflow",Key:"garage",Wallet:15000,Cash:25000,
            Lines:[new("input",p1.Id),new("input",p2.Id),new("input",c1.Id,1,true)]);
        Commit(fund);Fill(false,1);Fill(true);w.Disconnect(a);
        var cancel=Cmd07(new("cancel","return",Key:"garage",Id:l.Garage.Revision));
        Ok(w,b,cancel);Ok(w,b,cancel);
        Expect(a.Stash.Single(i=>i.Key=="bolts").Qty==1 && l.Returns[a.Id].Single().Id==p2.Id && l.Data05.Common.Single().Id==c1.Id && w.Balance==500000,"return stack and shared overflow");
        using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);w=save.File.Read();l=w.Locker!;
        b=w.Connect("b");a=w.Connect("a");
        a.Stash.RemoveAt(0);
        var own=new Command("storageClaim",Id:p2.Id,Rev:a.BagRevision);
        Ok(w,a,own);No(w,a,own with {Rev=a.BagRevision});
        Expect(l.Returns[a.Id].Count==0 && a.Stash.Single(i=>i.Id==p2.Id).Purchase!=null,"personal overflow ownership");
        l.Items.RemoveRange(l.Items.Count-2,2);
        var claim=new Command("storageClaim",Id:c1.Id,Rev:b.BagRevision,Line:1);
        Ok(w,b,claim);No(w,b,claim with {Rev=b.BagRevision});
        Expect(l.Data05.Common.Count==0 && l.Total("wire")==1,"claim duplicated");
        Console.WriteLine($"AC-517 AC-527 AC-1405 overflow={c1.Id} private={p1.Id},{p2.Id} peer={b.Id} issued={l.Data05.Common.Count}");
    }
    static void Utilities07()
    {
        foreach(bool purchased in new[]{false,true})
        {
            var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
            var p=w.Connect("builder");var l=w.Locker!;w.Balance=1120000;
            Desk07(w,p,HubStop.Workshop);
            foreach(var plan in EarlyBase.Utilities)
            {
                var parts=plan.Parts.Select(t=>l.Create(t.Key,t.Qty)).ToArray();
                var node=parts[^1];
                if(purchased)
                {
                    if(Factions.Catalog.FirstOrDefault(t=>t.Key==node.Key && t.Legacy==null) is {} lot)
                    {
                        var seat=p.Relations!.Seats[lot.Shop];seat.Score=100;seat.Stage=5;
                        p.Wallet=1000000;
                        Ok(w,p,new("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Box:-1,Slot:lot.Shop,Code:lot.Code,Quantity:Factions.Price(lot,100,l))));
                    }
                    else
                    {
                        int shop=Factions.Buyer(node.Type);
                        var shipment=new Consignment(shop,1,node,100000);
                        p.Relations!.Reserved.Add(shipment);p.Wallet=1000000;
                        Ok(w,p,new("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Box:-1,Slot:shop,Code:"delivery."+node.Id,Quantity:100000)));
                    }
                    parts[^1]=p.Stash.Single(i=>i.Key==node.Key);
                    Expect(parts[^1].Purchase!=null,"missing receipt");
                }
                else p.Stash.Add(node);
                p.Stash.Add(parts[0]);
                var first=new Request07("fund","cost-"+plan.Key,Key:plan.Key,Cash:plan.Price,Lines:[new("input",parts[0].Id)]);
                Ok(w,p,Cmd07(first));Ok(w,p,Cmd07(first with {Token=l.Early.Last[p.Id].Token}));
                No(w,p,Cmd07(new("build","incomplete-"+plan.Key,Key:plan.Key,Id:1)));
                var last=new Request07("fund","node-"+plan.Key,Key:plan.Key,Id:1,Lines:[new("input",parts[^1].Id)]);
                Ok(w,p,Cmd07(last));Ok(w,p,Cmd07(last with {Token=l.Early.Last[p.Id].Token}));
                Ok(w,p,Cmd07(new("build","complete-"+plan.Key,Key:plan.Key,Id:2)));
                w.ShiftTicks+=120;l.Early.Advance(w);
                Expect(l.Early.Works[plan.Key].Level==1,"utility level");
                Console.WriteLine($"AC-1901 key={plan.Key} price={plan.Price} node={parts[^1].Key} id={parts[^1].Id} purchased={purchased} cash={w.Balance} tick={w.ShiftTicks}");
            }
            Expect(w.Balance==0,"utility charged twice");
        }
    }
    static void Durations07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var p=w.Connect("craft");var l=w.Locker!;
        Desk07(w,p,HubStop.Workshop);
        l.Projects.Add("clinic");l.Clinic.Upgrades=1;
        foreach(var recipe in Production.Recipes.Concat(Clinic.Available(w)).Where(t=>!t.Project))
        {
            long first=0;
            foreach(int count in new[]{1,30})
            {
                l.Items.Clear();p.Stash.Clear();l.Early.Durability[p.Id]=100;
                foreach(var input in recipe.Needs)
                    for(int n=input.Qty*count;n>0;n-=Goods.ByKey[input.Key].Cap)
                        l.Store(l.Create(input.Key,Math.Min(n,Goods.ByKey[input.Key].Cap)));
                var r=new Request07("make",$"{recipe.Key}-{count}",Key:recipe.Key,Qty:count);
                Ok(w,p,Cmd07(r));
                var q=l.Early.Last[p.Id];
                if(recipe.Key=="pouch")Expect(q.PersonalFree==100-count,"new batch omitted from private free space");
                if(recipe.Key=="lampUnit")Expect(q.SharedFree==100-2*count,"new batch omitted from shared free space");
                Expect(q.Qty==count && q.Wear>0 && p.Making==null && l.Data05.Outputs.Count==0,"forecast changed workbench");
                Ok(w,p,Cmd07(r with {Token=q.Token}));
                var duration=p.Making!.Due-w.ShiftTicks;
                if(count==1)first=duration;
                Expect(duration==first && duration is >=90 and <=150 && l.Data05.Outputs[p.Id].Qty==count,"batch duration or reserve");
                w.ShiftTicks+=duration-1;Production.Advance(w);
                Expect(p.Making!=null && l.Items.Count==0 && p.Stash.Count==0,"premature batch");
                w.ShiftTicks++;Production.Advance(w);
                Expect(p.Making==null && l.Items.Concat(p.Stash).Where(i=>i.Key==recipe.Key).Sum(i=>i.Qty)==count,"batch count");
                Console.WriteLine($"AC-524 op={r.Op} seconds={duration/30} qty={count} wear={q.Wear} result={string.Join(",",l.Items.Concat(p.Stash).Select(i=>i.Id))}");
            }
        }
        foreach(var key in new[]{"lampUnit","fasteners"})
        {
            l.Early.Durability[p.Id]=1;
            var spec=Production.Recipes.Single(t=>t.Key==key);
            foreach(var input in spec.Needs)l.Store(l.Create(input.Key,input.Qty));
            No(w,p,Cmd07(new("make","one-"+key,Key:key)));
            Expect(l.Early.Last[p.Id].Error.Contains("прочности") && l.Early.Durability[p.Id]==1,"one unit allowed complex product");
        }
    }

    static void TradeConflicts07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        Command Quote(Player p,Request07 r)
        {
            Ok(w,p,Cmd07(r));var q=l.Early.Last[p.Id];
            Expect(!q.Done && q.Token.Length>0,"quote "+r.Op);
            Console.WriteLine($"AC-1411 op={r.Op} player={p.Id} wallet={p.Wallet} price={q.Buy} proceeds={q.Sell} free={q.PersonalFree} token={q.Token}");
            return Cmd07(r with {Token=q.Token});
        }
        var meter=l.Create("plant_meter");l.Store(meter);
        var rights=Quote(a,new("cart","rights",Shop:2,Lines:[new("2.tape"),new(Id:meter.Id,Shared:true)]));
        l.Data05.Rights[a.Id]=7;No(w,a,rights);l.Data05.Rights.Remove(a.Id);
        Expect(l.Items.Any(i=>i.Id==meter.Id) && a.Wallet==500000,"revoked right consumed goods");
        var stock=Quote(a,new("cart","stock",Shop:2,Lines:[new("2.bag20")]));
        var other=Quote(b,new("cart","peer",Shop:2,Lines:[new("2.bag20")]));
        Ok(w,b,other);No(w,a,stock);
        Expect(b.Stash.Single(i=>i.Key=="bag20").Purchase!=null && a.Stash.All(i=>i.Key!="bag20") && a.Wallet==500000,"double sold last physical unit");
        var quota=Quote(a,new("cart","limit",Shop:2,Lines:[new("2.tape")]));
        a.Relations!.Bought["2.tape"]=2;No(w,a,quota);a.Relations.Bought.Remove("2.tape");
        var space=Quote(a,new("cart","space",Shop:2,Lines:[new("2.tape")]));
        while(a.Stash.Sum(i=>i.Width*i.Height)<100)
            Expect(BaseStorage.TryDeposit(l,a,l.Create("lamp"),false),"fill personal");
        No(w,a,space);Expect(a.Wallet==500000 && l.Early.Last[a.Id].Error.Contains("схрон"),"personal space changed");
        a.Stash.Clear();
        var purchase=Quote(a,new("cart","merge",Shop:0,Lines:[new("0.bolts",Qty:2)]));
        Ok(w,a,purchase);
        var stack=a.Stash.Single(i=>i.Key=="bolts");
        Expect(stack.Qty==6 && stack.Purchase is {Quantity:3,BasePrice:40000},"receipt after stack merge");
        int bought=Goods.LocalBuyback(stack);
        Ok(w,a,new("loot",Rev:a.BagRevision,Text:"transfer",Stock:new(Item:stack.Id,Box:-1,Ver:l.Revision)));
        using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);w=save.File.Read();l=w.Locker!;a=w.Connect("a");
        var moved=l.Items.Single(i=>i.Id==stack.Id);
        Expect(moved.Qty==6 && moved.Purchase==stack.Purchase && Goods.LocalBuyback(moved)==bought &&
            l.Items.Any(i=>i.Key=="bolts" && i.Purchase==null),"transfer or load lost provenance");
        var recycle=new Command("loot",Rev:a.BagRevision,Text:"recycle",Stock:new(Item:moved.Id,Box:0,Ver:l.Revision,Quantity:moved.Qty));
        long cash=w.Balance;
        Ok(w,a,recycle);No(w,a,recycle with {Rev=a.BagRevision,Stock=recycle.Stock! with {Ver=l.Revision}});
        Expect(w.Balance==cash+bought && bought<=stack.Purchase!.Paid,"repeated or profitable buyback");
        Console.WriteLine($"AC-1411 merged={stack.Id} qty={stack.Qty} paid={stack.Purchase!.Paid*2} buyback={bought} before={cash} after={w.Balance}");
    }

    static void NeedsAndDiscovery07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a",true);var b=w.Connect("b",true);
        Ok(w,a,new("base"));Ok(w,b,new("base"));
        var l=w.Locker!;
        var stock=l.Create("bolts",7);l.Store(stock);
        string[] uses=["Светильник","Монтажный набор","Обмен на провод","Гараж","Вручную"];
        int[] counts=[2,3,2,4,1];
        for(int i=0;i<uses.Length;i++)
            Ok(w,a,Cmd07(new("need","need-"+i,Key:"bolts",Qty:counts[i],Priority:5-i,Purpose:uses[i],Shared:true)));
        int[] Missing(Player p)=>JsonSerializer.SerializeToElement(l.Early.View(w,p),JsonSerializerOptions.Web).GetProperty("needs")
            .EnumerateArray().Where(x=>x.GetProperty("shared").GetBoolean()).Select(x=>x.GetProperty("missing").GetInt32()).ToArray();
        Expect(Missing(a).SequenceEqual([0,0,0,4,1]),"stock counted twice");
        Ok(w,a,Cmd07(new("need","priority",Key:"bolts",Qty:3,Priority:6,Purpose:uses[4],Shared:true)));
        Expect(Missing(b).SequenceEqual([0,0,1,2,4]),"priority ignored");
        Ok(w,a,new("storageReserve",Id:stock.Id,Rev:a.BagRevision,Line:3));
        Expect(Missing(a).SequenceEqual([0,1,3,2,4]),"reserved stock covered needs");
        l.Store(l.Create("bolts",3));Expect(Missing(a).Sum()==7,"replenishment");
        l.Spend("bolts",2);Expect(Missing(a).Sum()==9,"consumption");
        Ok(w,a,Cmd07(new("need","private",Key:"lampUnit",Qty:1,Purpose:"Светильник")));
        using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);w=save.File.Read();l=w.Locker!;
        a=w.Connect("a");b=w.Connect("b");
        Expect(Missing(a).SequenceEqual(Missing(b)) && Missing(a).Sum()==9,"deficit changed on load");
        string Keys(Player p)=>JsonSerializer.SerializeToElement(l.Early.View(w,p),JsonSerializerOptions.Web).GetProperty("needs").GetRawText();
        Expect(Keys(a).Contains("lampUnit") && !Keys(b).Contains("lampUnit"),"private need leaked");
        a.Native=b.Native=true;
        SearchSeed07(w,a,b);
        var map=w.Maps[a.Zone];var bin=Salvage.Nearby(a,map)!;
        JsonElement Items()=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,a,bin)).GetProperty("items");
        a.Studied.Remove("lampUnit");
        Expect(Items().GetArrayLength()==0,"closed cache exposed item");
        Ok(w,a,new("search",map.Id,Text:"open",Tile:bin.Id));
        Look(w,map,60,a);
        Expect(Items().GetArrayLength()==1 && Items()[0].GetProperty("key").GetString()=="unknown","undiscovered properties exposed");
        a.Studied.Add("lampUnit");
        Expect(Items()[0].GetProperty("key").GetString()=="lampUnit","known item hidden");
        Console.WriteLine($"AC-2432 shared={string.Join(",",Missing(a))} personal={a.Id} peer={b.Id} box={bin.Id} item={bin.Items[0].Id} closed=0 opened=unknown studied=lampUnit");
    }

    public static void Relocate07(string path)
    {
        path=Path.GetFullPath(path);
        if(Path.GetFileName(path)!="world.json")throw new InvalidDataException("A UI07 pair copy is required.");
        using var fixture=JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!,"fixture.json")));
        var info=fixture.RootElement;
        if(info.GetProperty("mode").GetString()!="ui07")throw new InvalidDataException("Unexpected fixture.");
        var file=new WorldFile(path);
        var w=file.Read(Guid.Parse(info.GetProperty("world").GetString()!));
        if(w.Players.Count!=4 || w.Locker?.Early.Works.GetValueOrDefault("garage")?.Paid!=40000)
            throw new InvalidDataException("UI07 garage fixture is not funded.");
        foreach(var p in w.Players.Values.Where(p=>p.Id<=2))Approach07(w,p,HubStop.Garage);
        file.Write(w);file.Read(w.WorldId);
        Console.WriteLine($"UI07 prepared positions only: {w.WorldId:N} desk={HubStop.Garage} tick={w.ShiftTicks}");
    }
    public static void EarlyChecks()
    {
        Edges07();
        ReviewFixes07();
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        EarlyBase.Quote Preview(Request07 r)
        {
            Ok(w,a,Cmd07(r));
            var q=l.Early.Last[a.Id];
            Expect(!q.Done && q.Token.Length>0 && q.Error=="","preview "+r.Op);
            return q;
        }
        Command Confirm(Request07 r)
        {
            var preview=Preview(r);
            Console.WriteLine(JsonSerializer.Serialize(new{phase="before",w.ShiftTicks,a.Id,a.Wallet,w.Balance,revision=l.Revision,
                rights=l.Data05.Rights.GetValueOrDefault(a.Id,15),reserved=l.Data05.Reserved,request=r,preview}));
            var cmd=Cmd07(r with {Token=preview.Token});Ok(w,a,cmd);
            Console.WriteLine(JsonSerializer.Serialize(new{phase="after",w.ShiftTicks,a.Id,a.Wallet,w.Balance,revision=l.Revision,
                op=r.Op,privateIds=a.Stash.Select(i=>new{i.Id,i.Key,i.Qty}),commonIds=l.Items.Select(i=>new{i.Id,i.Key,i.Qty}),
                merchant=l.Early.Budget(r.Shop),limits=a.Relations!.Bought,outputs=l.Data05.Outputs}));
            Expect(l.Early.Last[a.Id].Done,"commit "+r.Op);return cmd;
        }
        void Reload()
        {
            using var save=new CampaignChecks.TestWorld();
            save.File.Write(w,false);w=save.File.Read();l=w.Locker!;
            a=w.Connect("a");b=w.Connect("b");
            Desk07(w,a,HubStop.Vendor);Desk07(w,b,HubStop.Vendor);
        }
        var meter=a.Stash.Single(i=>i.Key=="plant_meter");
        var basket=new Request07("cart","mixed",Shop:2,Lines:[new("2.tape"),new(Id:meter.Id)]);
        var estimate=Preview(basket);
        a.Relations!.Seats[2].Score--;
        Ok(w,a,Cmd07(basket with {Token=estimate.Token}));
        Expect(a.Wallet==500000 && a.Stash.Contains(meter) && !l.Early.Last[a.Id].Done,"stale forecast charged");
        Expect(Factions.AdjustedPrice(10000,9,800)==12000,"demand then reputation");
        var newPrice=Preview(basket);
        l.Data05.Locks.Add(meter.Id);No(w,a,Cmd07(basket with {Token=newPrice.Token}));l.Data05.Locks.Remove(meter.Id);
        long originalBudget=l.Early.Budget(2);
        l.Early.Funds[2]=0;No(w,a,Cmd07(basket with {Token=newPrice.Token}));l.Early.Funds[2]=originalBudget;
        a.Relations.Bought["2.tape"]=2;No(w,a,Cmd07(basket with {Token=newPrice.Token}));a.Relations.Bought.Remove("2.tape");
        var sale=Confirm(basket);
        Expect(l.Early.Budget(2)==originalBudget+newPrice.Buy-newPrice.Sell,"merchant balance");
        long after=a.Wallet;
        Expect(a.Stash.All(i=>i.Id!=meter.Id) && b.Relations!.Bought.GetValueOrDefault("2.tape")==0,"private limits");
        Reload();Ok(w,a,sale);Expect(after==a.Wallet && l.Trade.Inbound.Count==1,"lost response");
        var bolts=l.Items.First(i=>i.Key=="bolts");
        var fuse=a.Stash.Single(i=>i.Key=="fuse");
        var swap=new Request07("cart","swap",Shop:2,Lines:[new("trade.swap-wire"),new("input",fuse.Id,2),new("input",bolts.Id,2,true)]);
        var quote=Preview(swap);
        l.Data05.Rights[a.Id]=7;No(w,a,Cmd07(swap with {Token=quote.Token}));l.Data05.Rights.Remove(a.Id);
        l.Data05.Reserved[bolts.Id]=bolts.Qty;No(w,a,Cmd07(swap with {Token=quote.Token}));l.Data05.Reserved.Clear();
        l.Items.Remove(bolts);No(w,a,Cmd07(swap with {Token=quote.Token}));
        Expect(a.Stash.Contains(fuse),"partial exchange");l.Items.Add(bolts);
        int wires=l.Total("wire");
        var exchange=Confirm(swap);Ok(w,a,exchange);
        Expect(l.Total("wire")==wires+2 && l.Items.Where(i=>i.Key=="wire").DistinctBy(i=>i.Id).Count()==wires+2,"wire identity");
        Console.WriteLine($"AC-1405 AC-1410 AC-1411 wallet={a.Wallet} wires={l.Total("wire")} inbound={l.Trade.Inbound.Count}");
        a.Relations!.Bought["0.wire"]=2;
        var orderReq=new Request07("order","order",Shop:0,Key:"0.wire");
        Confirm(orderReq);
        var o=l.Early.Orders.Single();Expect(o.Advance==(o.Price+2)/4,"advance");
        No(w,b,Cmd07(new("refund","foreign",Id:o.Id)));
        l.Early.Dispatch(w,a);Expect(o.Status==EarlyBase.Waiting,"awaiting consignment");
        o.Cargo=l.Create("wire");o.Status=EarlyBase.Transit;EarlyBase.Disrupt(o);
        Ok(w,a,Cmd07(new("search","find",Id:o.Id)));EarlyBase.SearchResult(o,null);
        var refund=Cmd07(new("refund","return",Id:o.Id));Ok(w,a,refund);Reload();Ok(w,a,refund);
        Expect(a.Wallet==after && l.Early.Orders.Single().Status==EarlyBase.Closed,"refund repeated");
        foreach(bool found in new[]{false,true})
        {
            var obligation=new EarlyBase.Order(l.Early.NextOrder++,a.Id,0,"wire",100000,25000,1){Status=EarlyBase.Lost,Code="0.wire",Cargo=l.Create("wire")};
            l.Early.Orders.Add(obligation);a.Wallet-=25000;
            if(found)
            {
                Ok(w,a,Cmd07(new("search","search",Id:obligation.Id)));
                EarlyBase.SearchResult(obligation,obligation.Cargo);
            }
            else
            {
                Ok(w,a,Cmd07(new("retry","retry",Id:obligation.Id)));
                l.Early.Dispatch(w,a);
                obligation.Cargo=l.Create("wire");obligation.Status=EarlyBase.Transit;
                l.Early.ReturnFromRaid(w,a,new Sector{Region=1},true);
                l.Early.Dispatch(w,a);
            }
            Expect(obligation.Due==(found?50000:75000),"search credit");
            var collect=Cmd07(new("collect","collect"+found,Id:obligation.Id));
            Ok(w,a,collect);Reload();Ok(w,a,collect);
            No(w,a,Cmd07(new("refund","closed"+found,Id:obligation.Id)));
        }
        Expect(a.Wallet==after-175000 && a.Stash.Count(i=>i.Key=="wire")==2,"order ownership");
        Console.WriteLine($"AC-1406 AC-1412 wallet={a.Wallet} closed={l.Early.Orders.Count}");
        Ok(w,a,Cmd07(new("need","own",Key:"bolts",Qty:10,Purpose:"личное")));
        Ok(w,a,Cmd07(new("need","team",Key:"bolts",Qty:9,Shared:true,Purpose:"общее")));
        var peer=JsonSerializer.SerializeToElement(l.Early.View(w,b),JsonSerializerOptions.Web);
        Expect(peer.GetProperty("needs").GetArrayLength()==1 && peer.GetProperty("orders").GetArrayLength()==0,"private lists");
        var fund=new Request07("fund","fund",Key:"garage",Wallet:15000,Cash:25000,Lines:[
            new("input",a.Stash.First(i=>i.Key=="bolts").Id,2),new("input",bolts.Id,2,true),
            new("input",l.Items.First(i=>i.Key=="wire").Id,1,true),new("input",l.Items.First(i=>i.Key=="fuse").Id,1,true)]);
        var balance=a.Wallet;
        var payment=Preview(fund);
        var lastFuse=l.Items.First(i=>i.Key=="fuse");
        l.Items.Remove(lastFuse);No(w,a,Cmd07(fund with {Token=payment.Token}));l.Items.Add(lastFuse);
        Expect(a.Wallet==balance && w.Balance==500000,"lost material charged money");
        Confirm(fund);Reload();Expect(a.Wallet==balance-15000 && w.Balance==475000,"four sources");
        w.Disconnect(a);
        Ok(w,b,Cmd07(new("cancel","undo",Key:"garage",Id:l.Garage.Revision)));
        Expect(a.Wallet==balance && w.Balance==500000 && a.Stash.Where(i=>i.Key=="bolts").Sum(i=>i.Qty)==4,"offline cancellation");
        a=w.Connect("a");
        fund=fund with {Id=l.Garage.Revision,Op="again",Lines=[..fund.Lines!.Select(t=>t.Shared && t.Id!=bolts.Id &&
            l.Items.All(i=>i.Id!=t.Id)?t with {Id=l.Items.First(i=>i.Key=="fuse").Id}:t)]};
        Confirm(fund);Reload();
        a.HubDesk=0;
        No(w,a,Cmd07(new("build","remote",Key:"garage",Id:l.Garage.Revision)));
        Desk07(w,b,HubStop.Garage);Desk07(w,a,HubStop.Garage);
        int rev=l.Garage.Revision;
        Ok(w,a,Cmd07(new("build","winner",Key:"garage",Id:rev)));
        No(w,b,Cmd07(new("build","loser",Key:"garage",Id:rev)));
        No(w,b,Cmd07(new("cancel","late",Key:"garage",Id:rev)));
        w.ShiftTicks+=120;l.Early.Advance(w);Expect(l.Garage.Level==1 && w.Balance==475000,"one upgrade");
        Expect(EarlyBase.Utilities.Sum(t=>t.Price)==1120000,"communications estimates");
        Console.WriteLine($"AC-513 AC-517 AC-1901 AC-2432 garage={l.Garage.Level} balance={w.Balance} tick={w.ShiftTicks}");
        Desk07(w,a,HubStop.Workshop);
        l.Early.Durability[a.Id]=7;
        for(int i=0;i<3;i++){l.Store(l.Create("lamp"));l.Store(l.Create("wire"));l.Store(l.Create("bolts",2));}
        var make=new Request07("make","manual",Key:"lampUnit",Qty:5);
        var batch=Preview(make);
        Expect(batch.Qty==3 && batch.Wear==6 && l.Early.Durability[a.Id]==7,"partial forecast");
        l.Early.Durability[a.Id]=5;
        Ok(w,a,Cmd07(make with {Token=batch.Token}));
        Expect(l.Early.Last[a.Id].Qty==2 && !l.Early.Last[a.Id].Done && a.Making==null,"durability change");
        Desk07(w,a,HubStop.Workshop);
        l.Early.Durability[a.Id]=7;
        Confirm(make);Reload();
        Expect(l.Early.Durability[a.Id]==1 && l.Data05.Outputs[a.Id].Qty==3 && a.Making!.Due-w.ShiftTicks==150,"reserve on load");
        w.ShiftTicks+=150;Production.Advance(w);Production.Advance(w);
        Expect(l.Total("lampUnit")==3 && !l.Data05.Outputs.ContainsKey(a.Id),"output once");
        Desk07(w,a,HubStop.Workshop);
        No(w,a,Cmd07(make with {Op="worn"}));
        Expect(EarlyBase.Quality(80,60,55,70)==67,"weighted recipe");
        Durations07();
        TradeConflicts07();
        NeedsAndDiscovery07();
        Capacity07();
        Utilities07();
        Console.WriteLine($"AC-524 AC-527 batch={l.Total("lampUnit")} wear={l.Early.Durability[a.Id]} tick={w.ShiftTicks}");
    }
}

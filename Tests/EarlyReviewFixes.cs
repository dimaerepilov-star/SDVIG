using System.Reflection;
using System.Text.Json;
using Sdvig;
using FixRequest=Sdvig.EarlyBase.Request;

internal static partial class LootChecks
{
    static void ReviewFixes07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        void Reload()
        {
            using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);
            w=save.File.Read();l=w.Locker!;a=w.Connect("a");b=w.Connect("b");
        }
        Command Preview(FixRequest r)
        {
            Ok(w,a,Cmd07(r));
            var q=l.Early.Last[a.Id];
            Expect(!q.Done && q.Token.Length!=0,"preview required "+r.Op);
            return Cmd07(r with {Token=q.Token});
        }
        var buy=new FixRequest("cart","wrong-trader",Shop:2,Lines:[new("2.tape")]);
        var make=new FixRequest("make","wrong-workshop",Key:"pouch");
        Desk07(w,a,HubStop.Garage);No(w,a,Cmd07(buy));No(w,a,Cmd07(make));
        Desk07(w,a,HubStop.Vendor);var buyNow=Preview(buy);
        Desk07(w,a,HubStop.Workshop);No(w,a,buyNow);
        var makeNow=Preview(make);
        Desk07(w,a,HubStop.Garage);No(w,a,makeNow);
        a.HubDesk=HubStop.Vendor;No(w,a,Cmd07(buy));
        Expect(a.Wallet==500000 && a.Making==null && l.Total("cloth")==5,"remote execution charged");
        Desk07(w,a,HubStop.Workshop);
        w.Balance=3000000;
        for(int level=0;level<=5;level++)
        {
            if(level>0)Ok(w,a,new("upgrade"));
            var launch=Preview(make with {Op="quality-"+level});
            var q=l.Early.Last[a.Id];
            Expect(q.Quality==45+level*3 && q.PersonalFree==95,"quality or placement at "+level);
            Console.WriteLine($"AC-2408 level={level} quality={q.Quality} free={q.PersonalFree} wallet={a.Wallet} cash={w.Balance}");
            if(level==5)Ok(w,a,launch);
        }
        w.ShiftTicks=a.Making!.Due;Production.Advance(w);
        Expect(a.Stash.Single(i=>i.Key=="pouch").CraftQuality==60 && 100-a.Stash.Sum(i=>i.Width*i.Height)==95,"quality or actual layout");
        w.Balance=500000;
        var bolts=a.Stash.Single(i=>i.Key=="bolts");var wire=l.Items.First(i=>i.Key=="wire");
        var fund=new FixRequest("fund","generation",Key:"garage",Wallet:15000,Cash:25000,
            Lines:[new("input",bolts.Id,4),new("input",wire.Id,1,true)]);
        Ok(w,a,Preview(fund));Reload();
        typeof(World).GetMethod("Successor",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(w,[a]);
        while(l.Items.Sum(i=>i.Width*i.Height)<100)
            Expect(BaseStorage.TryDeposit(l,b,l.Create("lamp"),true),"fill common before cancellation");
        var undo=Cmd07(new("cancel","generation-cancel",Key:"garage",Id:l.Garage.Revision));
        Ok(w,b,undo);Reload();Ok(w,b,undo);
        var archived=l.Early.PreviousLifeRefunds.Single();
        Expect(a.Generation==2 && a.Wallet==150000 && a.Stash.Count==0 && !l.Returns.ContainsKey(a.Id) &&
            archived.Generation==1 && archived.Owner==a.Id && archived.Wallet==15000 && archived.Personal.Single().Id==bolts.Id &&
            l.Data05.Common.Single().Id==wire.Id && w.Balance==500000,"successor inherited private contribution");
        Console.WriteLine($"AC-517 owner={a.Id} generation={a.Generation} wallet={a.Wallet} prior={archived.Generation} priorWallet={archived.Wallet} priorItem={bolts.Id} commonIssue={wire.Id}");
        ArchivedOrders07();
        Delivery07();
    }

    static void ArchivedOrders07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var p=w.Connect("owner");var peer=w.Connect("peer");Seed07(w,[p,peer]);var l=w.Locker!;
        void Reload()
        {
            using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);
            w=save.File.Read();l=w.Locker!;p=w.Connect("owner");peer=w.Connect("peer");
            Desk07(w,p,HubStop.Vendor);Desk07(w,peer,HubStop.Vendor);
        }
        foreach(string status in new[]{EarlyBase.Accepted,EarlyBase.Waiting})
        {
            var order=new EarlyBase.Order(l.Early.NextOrder++,p.Id,2,"pass",28800,7200,6){Code="2.pass",Status=status};
            l.Early.Orders.Add(order);p.Wallet-=order.Advance;
            long paid=p.Wallet;
            Reload();
            var row=JsonSerializer.SerializeToElement(l.Early.Orders.Single(o=>o.Id==order.Id).View(),JsonSerializerOptions.Web);
            Expect(row.GetProperty("refundOnly").GetBoolean() && row.GetProperty("status").GetString()==EarlyBase.Lost &&
                row.GetProperty("reason").GetString()!.Contains("Верните аванс") && p.Wallet==paid,"legacy liability missing");
            var refund=Cmd07(new("refund","legacy-"+order.Id,Id:order.Id));
            No(w,peer,refund);
            foreach(string action in new[]{"retry","search","collect"})No(w,p,Cmd07(new(action,action+order.Id,Id:order.Id)));
            Ok(w,p,refund);Reload();Ok(w,p,refund);
            No(w,p,Cmd07(new("refund","second-"+order.Id,Id:order.Id)));
            Expect(p.Wallet==500000 && peer.Wallet==500000 && l.Early.Orders.All(o=>o.Status==EarlyBase.Closed && o.Cargo==null),
                "legacy advance not refunded exactly once");
            Console.WriteLine($"AC-1412 saved={status} order={order.Id} before={paid} after replay={p.Wallet} foreign={peer.Wallet}");
        }
        l.Garage.Level=2;w.Routes.Add(3);
        foreach(var seat in p.Relations!.Seats){seat.Score=100;seat.Stage=5;}
        foreach(var lot in Factions.Catalog)p.Relations.Bought[lot.Code]=lot.Limit;
        var board=JsonSerializer.SerializeToElement(Factions.Board(p,l,null,w),JsonSerializerOptions.Web);
        var offers=board.GetProperty("contacts").EnumerateArray().SelectMany(c=>c.GetProperty("offers").EnumerateArray())
            .ToDictionary(o=>o.GetProperty("code").GetString()!);
        int allowed=0;
        foreach(var lot in Factions.Catalog)
        {
            var offer=offers[lot.Code];
            bool known=lot.Code is "0.wire" or "0.bolts" or "trade.cloth";
            Expect(offer.GetProperty("orderable").GetBoolean()==known &&
                (offer.GetProperty("orderSource").GetString()!.Length>0)==known &&
                (offer.GetProperty("orderReason").GetString()!.Length==0)==known,"source mismatch "+lot.Code);
            var cmd=Cmd07(new("order","lot-"+lot.Code,Shop:lot.Shop,Key:lot.Code));
            if(known){Ok(w,p,cmd);allowed++;}else No(w,p,cmd);
            Expect((l.Early.Last[p.Id].Token.Length>0)==known && p.Wallet==500000 && l.Early.Orders.Count==2,"preview "+lot.Code);
        }
        Expect(allowed==3,"missing regional supply");
        Console.WriteLine($"AC-1412 catalogue={offers.Count} patrol={allowed} advance debited=0");
    }

    static void Delivery07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var p=w.Connect("delivery");Seed07(w,[p]);var l=w.Locker!;
        l.Garage.Level=2;w.Routes.Add(6);
        void Place(string code,int shop)
        {
            var r=new FixRequest("order","order-"+code,Shop:shop,Key:code);
            Ok(w,p,Cmd07(r));Ok(w,p,Cmd07(r with {Token=l.Early.Last[p.Id].Token}));
        }
        No(w,p,Cmd07(new("order","reject-pass",Shop:2,Key:"2.pass")));
        Expect(l.Early.Last[p.Id] is {Done:false,Token:"",Error:"Нет доступного источника поставки."} &&
            p.Wallet==500000 && l.Early.Orders.Count==0,"undeliverable advance");
        p.Relations!.Bought["0.bolts"]=4;Place("0.bolts",0);
        p.Relations!.Bought["0.wire"]=2;Place("0.wire",0);
        int next=l.Next;
        var reward=typeof(World).GetMethod("RewardContract",BindingFlags.NonPublic|BindingFlags.Instance)!;
        foreach(int id in new[]{1201,1202})
        {
            p.Accepted.Add(id);
            reward.Invoke(w,[id,"sorting",0,new HashSet<int>{p.Id},null]);
            Expect(l.Early.Orders.All(o=>o.Status==EarlyBase.Waiting && o.Cargo==null) && l.Next==next,"quota minted a shipment");
        }
        var wire=l.Early.Orders.Single(o=>o.Key=="wire");
        var cargo=l.Create("wire") with {Origin=1};
        var carrier=new Target{Id=1,Hp=100,MaxHp=100,PackSize=5,Rival=new(){Team=1},X=6,Z=6};
        var route=new Sector{Id=901,Region=1,Targets=[carrier],Time=10};
        var run=new SupplyRun{Carrier=1,Item=cargo.Id,Exit=new(6,6),Deadline=100,Bag=new(){Width=5,Items=[cargo]}};
        var patrol=new Patrol{Id=1,Errand=run,Dispatched=true};
        typeof(SupplyRun).GetMethod("Advance",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(run,[w,route,patrol,Array.Empty<Player>()]);
        Expect(patrol.Errand==null && wire.Status==EarlyBase.Transit && wire.Cargo?.Id==cargo.Id,"patrol handoff did not transfer instance");
        l.Early.Dispatch(w,p);
        Expect(wire.Status==EarlyBase.Transit,"contract completed transit");
        l.Early.ReturnFromRaid(w,p,route,true);
        Expect(wire.Status==EarlyBase.Ready && l.Early.Orders.Single(o=>o.Key=="bolts").Status==EarlyBase.Waiting,"unrelated order advanced");
        var collect=Cmd07(new("collect","pickup",Id:wire.Id));
        long before=p.Wallet;
        Ok(w,p,collect);Ok(w,p,collect);
        Expect(p.Stash.Count(i=>i.Id==cargo.Id)==1 && p.Wallet==before-wire.Price+wire.Advance && wire.Cargo==null,"delivery double charge");
        Console.WriteLine($"AC-1412 no cargo after two contracts next={next} prepared patrol cargo={cargo.Id} order={wire.Id} before={before} after={p.Wallet}");
    }
}

using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void PatrolDelivery08()
    {
        const string token="patrol08",code="0.wire";
        const int seed=8867;
        var w=TestShift();w.Rules=new(2);DistrictJobs.Migrate(w);
        var p=w.Connect(token);
        Seed07(w,[p]);
        var l=w.Locker!;
        long start=p.Wallet;
        No(w,p,Cmd07(new("order","no-source08",Shop:2,Key:"2.pass")));
        Expect(l.Early.Last[p.Id].Error=="Нет доступного источника поставки." &&
            p.Wallet==start && l.Early.Orders.Count==0,"AC-1413 unavailable source");
        p.Relations!.Bought[code]=Factions.Catalog.Single(x=>x.Code==code).Limit;
        var request=new EarlyBase.Request("order","place08",Key:code);
        Ok(w,p,Cmd07(request));
        var accept=Cmd07(request with {Token=l.Early.Last[p.Id].Token});
        Ok(w,p,accept);Ok(w,p,accept);
        var order=l.Early.Orders.Single();
        long prepaid=start-order.Advance;
        Expect(order.Route==1 && p.Wallet==prepaid,"AC-1413 advance");
        void Status(string expected)
        {
            var entry=p.Atlas06.Entries.Last(e=>e.Kind=="history" && e.Title.StartsWith($"Заказ №{order.Id} ·"));
            var view=JsonSerializer.SerializeToElement(l.Early.View(w,p),JsonSerializerOptions.Web).GetProperty("orders")[0];
            Expect(order.Status==expected && view.GetProperty("status").GetString()==expected && entry.Status==expected &&
                entry.Zone==0 && view.GetProperty("due").GetInt32()==order.Due &&
                !view.TryGetProperty("cargo",out _) && !view.TryGetProperty("searchBox",out _),"AC-1413 journal "+expected);
            Console.WriteLine($"AC-1413 tick={w.ShiftTicks} order={order.Id} journal={entry.Id}@{entry.Tick} status={entry.Status} cargo={order.Cargo?.Id} wallet={p.Wallet} due={order.Due}");
        }
        Status(EarlyBase.Accepted);
        int next=l.Next;
        p.Relations.Restock();l.Early.Dispatch(w,p);
        Status(EarlyBase.Waiting);
        Expect(order.Cargo==null && l.Next==next && p.Wallet==prepaid,"AC-1413 quota alone");
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),seed,2);
        w.Maps.Add(map.Id,map);
        int district=map.Id;
        void Load(CampaignChecks.TestWorld checkpoint)
        {
            w=checkpoint.File.Read();p=w.Connect(token);l=w.Locker!;
            map=w.Maps[district];order=l.Early.Orders.Single();
        }
        using var pickup=new CampaignChecks.TestWorld();
        using var transit=new CampaignChecks.TestWorld();
        int Run(bool first)
        {
            w.Enter(p,map);
            // Fixture only. SupplyRun chooses the cabinet, carrier, route and individual item.
            foreach(var box in map.Caches!.Where(b=>b.Kind is "cabinet" or "case" && b.Revision==1 && b.Discovered==0))
                box.Items.Insert(0,l.Create("wire") with {Origin=1});
            Salvage.CheckWorld(w);
            int item=0,team=0,boxId=0;
            bool taken=false;
            for(int frame=0;frame<30*300;frame++)
            {
                Simulation.Tick(w);
                Expect(p.Zone==district,"AC-1413 observer left district");
                if(order.Status==EarlyBase.Transit)
                {
                    Expect(taken && order.Cargo?.Id==item && map.Patrols![team-1].Errand==null &&
                        !map.Caches!.SelectMany(b=>b.Items).Any(i=>i.Id==item),"AC-1413 patrol handoff");
                    Status(EarlyBase.Transit);
                    return item;
                }
                var patrol=map.Patrols!.FirstOrDefault(t=>t.Errand!=null);
                if(patrol?.Errand is not {} run)continue;
                if(item==0)
                {
                    item=run.Item;team=patrol.Id;boxId=run.Box;
                    Expect(!run.Background && !run.Returning && map.Caches![boxId-1].Items.Any(i=>i.Id==item && i.Key=="wire" && i.Origin==1),
                        "AC-1413 missing cabinet source");
                    Console.WriteLine($"AC-1413 prepared cabinets seed={seed} generation={map.Generation} tick={w.ShiftTicks} patrol={team} carrier={run.Carrier} box={boxId} item={item} approach={run.Approach} exit={run.Exit}");
                }
                if(taken || !run.Returning)continue;
                Expect(run.Bag.Items.Single().Id==item && !map.Caches![boxId-1].Items.Any(i=>i.Id==item) &&
                    order.Cargo==null && p.Wallet==prepaid,"AC-1413 pickup accounting");
                taken=true;
                Console.WriteLine($"AC-1413 pickup tick={w.ShiftTicks} item={item}");
                if(!first)continue;
                pickup.File.Write(w,false);
                Load(pickup);
                Expect(map.Patrols![team-1].Errand?.Bag.Items.Single().Id==item,"AC-1413 reload en route");
                Status(EarlyBase.Waiting);
            }
            throw new Exception($"AC-1413 no autonomous handoff seed={seed} generation={map.Generation} team={team} item={item} taken={taken}");
        }
        void Collect(int item,string op)
        {
            using var delivered=new CampaignChecks.TestWorld();
            w.Return(p,true);
            Status(EarlyBase.Ready);
            Desk07(w,p,HubStop.Vendor);
            long before=p.Wallet;
            int due=order.Due;
            var collect=Cmd07(new("collect",op,Id:order.Id));
            Ok(w,p,collect);Ok(w,p,collect);
            Status(EarlyBase.Closed);
            Expect(p.Wallet==before-due && order.Cargo==null && p.Stash.Count(i=>i.Id==item)==1,"AC-1413 duplicate charge");
            delivered.File.Write(w,false);Load(delivered);
            Status(EarlyBase.Closed);
            Expect(p.Wallet==before-due && p.Stash.Count(i=>i.Id==item)==1,"AC-1413 reload after collection");
        }
        int cargo=Run(true);
        transit.File.Write(w,false);
        Collect(cargo,"collect08");

        Load(pickup);
        var convoy=map.Patrols!.Single(t=>t.Errand?.Item==cargo);
        var carrier=map.Targets.Single(t=>t.Id==convoy.Errand!.Carrier);
        carrier.Hp=0; // Controlled interception, actual retirement and recovery transaction.
        Salvage.Retire(w,map,carrier);Salvage.Retire(w,map,carrier);
        Expect(convoy.Errand==null && map.Caches!.SelectMany(b=>b.Items).Count(i=>i.Id==cargo)==1 &&
            order.Cargo==null && p.Wallet==prepaid,"AC-1413 carrier recovery");
        Status(EarlyBase.Waiting);
        Salvage.CheckWorld(w);
        Console.WriteLine($"AC-1413 prepared carrier loss before handoff item={cargo} recovered once");

        Load(transit);
        Status(EarlyBase.Transit);
        w.Return(p,false,true);
        Status(EarlyBase.Lost);
        Desk07(w,p,HubStop.Vendor);
        long wallet=p.Wallet;
        var retry=Cmd07(new("retry","retry08",Id:order.Id));
        Ok(w,p,retry);Ok(w,p,retry);
        Status(EarlyBase.Accepted);
        Expect(order.Cargo==null && p.Wallet==wallet && wallet==prepaid,"AC-1413 repeated advance");
        map=w.Maps[district];
        int replacement=Run(false);
        Expect(replacement!=cargo,"AC-1413 retry reused lost item");
        Collect(replacement,"collect-retry08");
    }
}

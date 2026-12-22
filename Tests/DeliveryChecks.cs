using Sdvig;

internal static class DeliveryChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    internal static (World world,Sector map,Player player) Region(int route,int seed=0,int difficulty=2)
    {
        var world=World.New();Yard17.Attach(world,Yard17.East);world.Rules=new(difficulty);
        var map=RegionLayout.Build(world.NextMap++,Routes.Get(route),seed==0?8866+route:seed,difficulty);
        world.Maps.Add(map.Id,map);
        var player=world.Connect("a",true);world.Enter(player,map);
        return (world,map,player);
    }

    static void Validate(World w)
    {
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var copy=save.File.Read();
        Check(copy.Locker!.Trade.Inbound.Count==w.Locker!.Trade.Inbound.Count,"delivery did not survive load");
        Check(copy.Locker.Trade.Ties.SequenceEqual(w.Locker.Trade.Ties),"lost faction relations");
    }

    public static void RoutesAndSales()
    {
        int collected=0,delivered=0;
        bool recovered=false,purchased=false;
        for(int route=1;route<=8;route++)
        {
            var (w,map,p)=Region(route);
            var locker=w.Locker!;
            var first=map.Caches!.ToDictionary(c=>c.Id,c=>c.Items.Select(i=>i.Id).ToArray());
            var orders=new HashSet<int>();
            var removed=new HashSet<int>();
            int limit=route<5?1:2;
            for(int frame=0;frame<30*560;frame++)
            {
                Simulation.Tick(w);
                if(frame%10!=0)continue;
                foreach(var team in map.Patrols!)
                {
                    if(team.Errand is not {} run)continue;
                    orders.Add(run.Box);
                    if(!run.Returning || !removed.Add(run.Item))continue;
                    collected++;
                    var box=map.Caches![run.Box-1];
                    Check(first[run.Box].Contains(run.Item) && box.Items.Count>=1 && box.Revision==2 &&
                        !box.Items.Any(i=>i.Id==run.Item) && run.Bag.Items.Single().Id==run.Item,
                        "cabinet and carrier have inconsistent copies");
                    if(!recovered)
                    {
                        using var save=new CampaignChecks.TestWorld();
                        save.File.Write(w,false);
                        var copy=save.File.Read();
                        var site=copy.Maps[map.Id];
                        var person=site.Targets.Single(t=>t.Id==run.Carrier);
                        person.Hp=0;Salvage.Retire(copy,site,person);Salvage.Retire(copy,site,person);
                        Check(site.Caches!.SelectMany(b=>b.Items).Count(i=>i.Id==run.Item)==1 &&
                            site.Patrols![team.Id-1].Errand==null,"interrupted delivery duplicated");
                        Validate(copy);
                        recovered=true;
                    }
                }
                if(locker.Trade.Inbound.Count==limit)break;
            }
            Console.WriteLine($"      District {route}: {orders.Count} jobs, {removed.Count} collected, {locker.Trade.Inbound.Count} delivered");
            Check(orders.Count<=limit && removed.Count<=limit,"quota exceeded");
            Validate(w);
            delivered+=locker.Trade.Inbound.Count;
            foreach(var shipment in locker.Trade.Inbound)
                Check(removed.Contains(shipment.Item.Id) && LocalTrade.TradeGood(shipment.Item),"created duplicate or protected item");
            if(purchased || locker.Trade.Inbound.Count==0)continue;
            var lot=locker.Trade.Inbound[0];
            var buyer=w.Connect("buyer");
            var visitor=w.Connect("visitor");
            buyer.Wallet=visitor.Wallet=1_000_000;
            var contract=w.Maps.Values.First(m=>m.Goal=="relay");
            buyer.Accepted.Add(contract.Id);
            foreach(var t in contract.Targets)t.Hp=0;
            w.Finish(contract);
            Check(buyer.Relations!.Reserved.Single().Item.Id==lot.Item.Id && visitor.Relations!.Reserved.Count==0 &&
                p.Relations!.Reserved.Count==0 && !locker.Trade.Inbound.Contains(lot),"restock is not personal");
            Validate(w);
            int quote=Factions.Price(new(lot.Shop,lot.Item.Key,lot.Price,1,Qty:lot.Item.Qty,Quality:lot.Item.Integrity),0,locker);
            var part=new Transfer(Box:-1,Slot:lot.Shop,Quantity:quote,Code:"delivery."+lot.Item.Id);
            Check(Factions.Command(w,visitor,"obtain",part)!=null && Factions.Command(w,buyer,"obtain",part with{Quantity=1})!=null,
                "accepted a foreign or stale lot");
            Check(Factions.Command(w,buyer,"obtain",part)==null && Factions.Command(w,buyer,"obtain",part)!=null &&
                buyer.Wallet==1_000_000-quote && buyer.Stash.Single().Id==lot.Item.Id,"double charged a restock");
            Validate(w);
            purchased=true;
        }
        Check(recovered && purchased && collected>=8 && delivered>=8,"not enough deliveries across eight sites");
    }
}

using Sdvig;
using System.Text.Json;

public static class Gear203
{
    static void Check(bool ok,string message)
    {
        if(!ok)throw new Exception(message);
    }

    static Player Buyer(World w)
    {
        var p=w.Connect("buyer");
        p.Wallet=1000000;
        p.Relations!.Seats[2].Score=40;
        p.Relations.Seats[2].Stage=2;
        return p;
    }

    static string? Buy(World w,Player p,Factions.Lot lot)=>Commands.Apply(w,p,new("loot",Rev:p.BagRevision,
        Text:"obtain",Stock:new(Box:-1,Slot:2,Code:lot.Code,Quantity:Factions.Price(lot,40,w.Locker))));

    public static void Run()
    {
        PatrolBudgetChecks.Run();
        PersonalReserve(1,7);
        PersonalReserve(7,1);
        TrophyModes();
        var lot=Factions.Lots.Single(l=>l.Code=="2.bag30");
        var (w,m,p)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        var buyer=Buyer(w);
        var error=Buy(w,buyer,lot);
        Check(error==null && buyer.Stash.Any(i=>i.Key==lot.Key),"player first "+error);
        int first=buyer.Stash.Single(i=>i.Key==lot.Key).Id;
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();m=w.Maps[m.Id];p=w.Connect("a",true);
        Simulation.Tick(w);
        var team=m.Patrols![0];
        var t=m.Targets.Single(t=>t.Rival is {Team:1,Place:1});
        t.X=team.Stops[0].X;t.Z=team.Stops[0].Z;
        var shop=team.Outfitter!;
        Check(shop.Stock.All(i=>i.Key!=lot.Key) && !shop.Buy(w,m,t,first) &&
            t.Rival!.Account!.Bought.Count==0 && t.Rival.Account.Rubles==460000,"player exhausted common supply");
        Console.WriteLine($"PASS player first #{first}, no restock on initial spawn");
        (w,m,p)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        Simulation.Tick(w);
        buyer=Buyer(w);
        team=m.Patrols![0];shop=team.Outfitter!;
        t=m.Targets.Single(t=>t.Rival is {Team:1,Place:1});
        t.X=team.Stops[0].X;t.Z=team.Stops[0].Z;
        var r=t.Rival!;
        var account=r.Account!;
        var former=account.Pack!;
        int old=former.Id;
        var upgrade=shop.Stock.Single(i=>i.Key==lot.Key);
        int price=Factions.Price(lot,account.Rank,w.Locker);
        Check(shop.Buy(w,m,t,upgrade.Id) && account.Pack?.Id==upgrade.Id && shop.Stock.Single(i=>i.Id==old).Integrity<100 &&
            account.Rubles==460000-price && shop.Receipts==price && account.Bought[lot.Code]==1,"exchange");
        Check(Buy(w,buyer,lot)!=null && buyer.Wallet==1000000 && buyer.Relations!.Bought.Count==0,"player limit or stock");
        var board=JsonSerializer.SerializeToElement(Factions.Board(buyer,w.Locker,shop));
        var offer=board.GetProperty("contacts")[2].GetProperty("offers").EnumerateArray().Single(o=>o.GetProperty("Code").GetString()==lot.Code);
        Check(offer.GetProperty("left").GetInt32()==0 && offer.GetProperty("price").GetInt32()==price,"board");
        Console.WriteLine($"PASS NPC first #{old} -> #{upgrade.Id} price={price} stock=0 personal limit unchanged for player");
        var used=Factions.Lots.Single(l=>l.Code=="2.bag20");
        int quoted=Factions.Price(used,40,w.Locker);
        long before=buyer.Wallet;
        Check(Buy(w,buyer,used)==null && Buy(w,buyer,used)==null && Buy(w,buyer,used)!=null &&
            buyer.Wallet==before-2*quoted && buyer.Stash.Single(i=>i.Id==old).Integrity==former.Integrity &&
            shop.Stock.All(i=>i.Id!=old) && shop.Receipts==price+2*quoted && account.Bought.Count==1,"former pack handover");
        Console.WriteLine($"PASS former pack #{old} transferred to player, integrity={former.Integrity}, receipts={shop.Receipts}");
        var kit=r.Supplies!;
        var ammo=shop.Ammunition.Single(i=>i.Key==GameCatalog.Family(t.Outfit!));
        int money=account.Rubles;
        Check(!shop.Buy(w,m,t,shop.Ammunition.First(i=>!FieldSupply.Matches(t.Outfit!,i)).Id) &&
            account.Rubles==money && account.Bought.Count==1,"wrong family");
        var saved=kit.Items;
        kit.Items=[];
        for(int i=0;i<kit.Width*kit.Height;i++)kit.Items.Add(new Find(10000+i,"aid",Col:i%kit.Width,Row:i/kit.Width));
        Check(!shop.Buy(w,m,t,ammo.Id) && account.Rubles==money && shop.Ammunition.Contains(ammo),"space");
        kit.Items=saved;
        string code="2."+ammo.Key;
        account.Bought[code]=Relations.BaseReserve;
        Check(!shop.Buy(w,m,t,ammo.Id) && account.Rubles==money,"personal limit");
        account.Bought.Remove(code);
        kit.Consume(ammo.Key,kit.Total(ammo.Key));
        team.Index=0;team.BusyUntil=team.Until=0;team.LeftAt=m.Time-10;
        foreach(var other in m.Targets.Where(a=>a!=t && a.Rival?.Team==1))other.X=team.Stops[0].X+10;
        Patrol.Tick(w,m,[p]);
        Check(kit.Items.Any(i=>i.Id==ammo.Id) && !shop.Buy(w,m,t,ammo.Id),"autonomous compatible purchase");
        r.Ammo=0;
        for(int i=0;i<200 && r.Ammo==0;i++)r.Update(w,m,t,[]);
        var stack=kit.Items.Single(i=>i.Id==ammo.Id);
        Check(stack.Qty>0 && stack.Qty+r.Ammo==ammo.Qty && t.HeldWeapon!.Loaded==r.Ammo,"real reload");
        Console.WriteLine($"PASS incompatible, space, limit, reload #{ammo.Id} {ammo.Qty}={stack.Qty}+{r.Ammo}");
        var mount=t.HeldWeapon!.Parts!.First(part=>part.Id==3);
        var stored=new StoredPart(w.Locker!.Next++,mount.Kind,37,79);
        var weapon=t.HeldWeapon=t.HeldWeapon with {Stored=[stored]};
        using var frame=JsonDocument.Parse(Messages.Frame(w,m));
        var view=frame.RootElement.GetProperty("targets").EnumerateArray().Single(e=>e.GetProperty("id").GetInt32()==t.Id).GetProperty("rival");
        Check(view.GetProperty("gear").GetProperty("weapon").GetInt32()==weapon.Id &&
            view.GetProperty("gear").GetProperty("pack").GetInt32()==upgrade.Id,"frame gear");
        Guid actor=r.PersistentId;
        w.Return(p,false,true);
        Simulation.Tick(w);
        m=w.Maps[m.Id];
        save.File.Write(w,true);
        w=save.File.Read();m=w.Maps[m.Id];p=w.Connect("a",true);
        t=m.Targets.Single(t=>t.Rival?.PersistentId==actor);
        r=t.Rival!;
        Check(r.Account!.Pack!.Id==upgrade.Id && r.Account.Bought[lot.Code]==1 && r.Account.Rubles==account.Rubles &&
            r.Supplies!.Items.Single(i=>i.Id==ammo.Id).Qty==stack.Qty && r.Ammo==weapon.Loaded &&
            JsonSerializer.Serialize(t.HeldWeapon)==JsonSerializer.Serialize(weapon),"background load");
        Console.WriteLine($"PASS persisted actor {actor} weapon #{weapon.Id} integrity {weapon.Integrity} modules {weapon.Parts!.Length}");
        Death(save.File.Read(),m.Id,actor,ammo.Id,stack.Qty);
        var fieldPack=w.Locker!.Create("bag20");
        p.Stash.Add(fieldPack);
        Check(FieldPacks.Change(p,p.Stash,fieldPack)==null,"equip collector");
        w.Enter(p,m);
        t.Hp=20;r.Morale=.1;r.Memory=2;
        r.Update(w,m,t,[p]);
        Check(r.Surrendered && r.Ammo==0 && t.HeldWeapon==null,"surrender");
        Simulation.Tick(w);
        save.File.Write(w,true);w=save.File.Read();p=w.Connect("a",true);m=w.Maps[m.Id];
        t=m.Targets.Single(t=>t.Rival?.PersistentId==actor);
        Check(t.Rival!.Surrendered && t.HeldWeapon==null && t.Rival.Ammo==0,"surrender after restart");
        var box=m.Caches!.Single(b=>b.Items.Any(i=>i.Id==weapon.Id));
        Check(JsonSerializer.Serialize(box.Items.Single())==JsonSerializer.Serialize(weapon),"weapon state");
        p.X=box.X;p.Z=box.Z;p.Y=box.Y;
        Check(Commands.Apply(w,p,new("search",m.Id,Tile:box.Id))==null,"search");
        for(int i=0;i<600 && box.Visible==0;i++)Simulation.Tick(w);
        var take=new Command("loot",m.Id,p.BagRevision,"take",Stock:new(Item:weapon.Id,Box:box.Id,Ver:box.Revision));
        error=Commands.Apply(w,p,take);
        Check(error==null && Commands.Apply(w,p,take)!=null && p.Grid!.Items.Single(i=>i.Id==weapon.Id).Loaded==weapon.Loaded,"one trophy "+error);
        save.File.Write(w,true);w=save.File.Read();p=w.Connect("a",true);m=w.Maps[m.Id];
        for(int i=0;i<30;i++)Simulation.Tick(w);
        t=m.Targets.Single(t=>t.Rival?.PersistentId==actor);
        Check(t.HeldWeapon==null && t.Rival!.Surrendered && t.Rival.Ammo==0 && p.Grid!.Items.Any(i=>i.Id==weapon.Id),"free rearm");
        var trophy=p.Grid!.Items.Single(i=>i.Id==weapon.Id);
        Check(trophy.Stored!.Single()==stored && trophy.Parts!.SequenceEqual(weapon.Parts!) &&
            trophy.Integrity==weapon.Integrity && trophy.Special==weapon.Special,"module transfer");
        Console.WriteLine($"PASS stored module #{stored.Id} {stored.Key} {stored.Integrity}/{stored.Ceiling}");
        t.Hp=0;Salvage.Retire(w,m,t);
        Check(m.Caches!.All(b=>b.Items.All(i=>i.Id!=weapon.Id)),"second weapon");
        Salvage.CheckWorld(w);
        var events=m.Patrols![0].History!.Events;
        Check(events.Single(e=>e.Kind=="trophy").Transfer!.Item==weapon.Id &&
            events.Single(e=>e.Kind=="surrender").Transfer!.Item==weapon.Id,"ownership trace");
        foreach(var e in events)Console.WriteLine(JsonSerializer.Serialize(e));
        Console.WriteLine("PASS gear203 surrender, take once, reload, no rearm on death");
    }

    static void PersonalReserve(int first,int second)
    {
        var (w,m,p)=DeliveryChecks.Region(1,8874);
        DistrictJobs.Migrate(w);
        Simulation.Tick(w);
        var lot=Factions.Lots.Single(l=>l.Code=="2.ammo");
        var ids=new HashSet<int>();
        Target Actor(int id)=>m.Targets.Single(t=>t.Id==id && t.Rival?.Team==1);
        int Price(Target t)=>Factions.Price(lot,t.Rival!.Account!.Rank,w.Locker);
        void Empty(Target t)
        {
            var r=t.Rival!;
            r.Supplies!.Items.RemoveAll(i=>GameCatalog.Ammo(i.Key));
            r.Ammo=r.Special=0;
            t.HeldWeapon=t.HeldWeapon! with {Loaded=0,Special=0};
        }
        foreach(int id in new[]{first,second})
        {
            var t=Actor(id);
            Check(GameCatalog.Family(t.Outfit!)==lot.Key && Price(t)==(id==1?32000:29440),"reserve fixture");
            Empty(t);
            t.Rival!.Account!.Rubles=Price(t)*2;
        }
        using var save=new CampaignChecks.TestWorld();
        int total=0;
        for(int round=1;round<=3;round++)
        {
            var team=m.Patrols![0];
            var store=team.Outfitter!;
            foreach(int id in new[]{first,second})
            {
                var t=Actor(id);
                var r=t.Rival!;
                var a=r.Account!;
                int price=Price(t);
                Check(a.Bought.GetValueOrDefault(lot.Code)==round-1 && a.Rubles==(3-round)*price &&
                    store.Receipts==total,"persisted reserve ledger");
                if(round==3)a.Rubles=price;
                int before=a.Rubles,next=w.Locker!.Next;
                var other=Actor(id==first?second:first);
                t.X=team.Stops[0].X;t.Z=team.Stops[0].Z;
                other.X=t.X+10;other.Z=t.Z;
                team.Index=0;team.BusyUntil=team.Until=0;team.LeftAt=m.Time-10;
                Patrol.Tick(w,m,[p]);
                var bag=r.Supplies!;
                if(round==3)
                {
                    Check(a.Rubles==before && store.Receipts==total && a.Bought[lot.Code]==2 && w.Locker.Next==next &&
                        !bag.Items.Any(i=>GameCatalog.Ammo(i.Key)),"over personal quota");
                    continue;
                }
                var stack=bag.Items.Single(i=>i.Key==lot.Key);
                total+=price;
                Check(ids.Add(stack.Id) && stack.Qty==20 && a.Rubles==before-price && store.Receipts==total &&
                    a.Bought[lot.Code]==round && team.History!.Events.Last(e=>e.Kind=="purchase").Transfer==
                        new PatrolTransfer(stack.Id,null,price,2-round),"personal reserve purchase");
                Console.WriteLine($"8874 round={round} actor={id} #{stack.Id} x{stack.Qty} {before}->{a.Rubles} receipts={total}");
                for(int i=0;i<200 && r.Ammo==0;i++)r.Update(w,m,t,[]);
                Check(r.Ammo>0 && r.Ammo+bag.Total(lot.Key)==20,"reserve reload");
                Empty(t);
            }
            if(round==3)break;
            save.File.Write(w,round>1);
            w=save.File.Read();m=w.Maps[m.Id];p=w.Connect("a",true);
            Salvage.CheckWorld(w);
        }
        var buyer=Buyer(w);
        Check(Buy(w,buyer,lot)==null && Buy(w,buyer,lot)==null && Buy(w,buyer,lot)!=null &&
            buyer.Stash.Where(i=>i.Key==lot.Key).Sum(i=>i.Qty)==40 && total==122880 && ids.Count==4,"player reserve");
        Console.WriteLine($"PASS 8874 order {first}->{second}, third refused after reload, buyer 40");
    }

    static void TrophyModes()
    {
        // Select a fixed seed where the first weapon roll passes both thresholds.
        int seed=Enumerable.Range(8870,200).First(n=>new Random(unchecked(n*397+151+71)).Next(10000)<1600);
        foreach(bool keep in new[]{false,true})
        {
            var (world,map,_)=DeliveryChecks.Region(1,seed);
            world.Rules=new(2,keep);
            DistrictJobs.Migrate(world);
            Simulation.Tick(world);
            var member=map.Targets.Single(a=>a.Id==1);
            var gun=member.HeldWeapon!;
            var mind=member.Rival!;
            mind.Account!.Rubles=0;
            mind.Supplies!.Items.Clear();
            mind.Ammo=0;
            for(int i=0;i<90;i++)Simulation.Tick(world);
            Check(mind.Ammo==0 && mind.Supplies.Items.Count==0,"empty reserve replenished");
            member.Hp=0;
            Salvage.Retire(world,map,member);
            var drop=map.Caches!.Last();
            var item=drop.Items.Single(i=>i.Id==gun.Id);
            Check(item.Loaded==0 && item.Integrity==world.Rules.Integrity(PatrolKit.Condition(map,member)) &&
                item.Parts!.SequenceEqual(gun.Parts!) && !drop.Items.Any(i=>GameCatalog.Ammo(i.Key)),"exhausted trophy");
            Salvage.CheckWorld(world);
            Console.WriteLine($"PASS keep={keep} seed={seed} gun #{gun.Id}, wear={item.Integrity}, zero reserve");
        }
    }

    static void Death(World w,int district,Guid actor,int id,int qty)
    {
        var m=w.Maps[district];
        var t=m.Targets.Single(t=>t.Rival?.PersistentId==actor);
        var held=t.HeldWeapon!;
        var pack=t.Rival!.Account!.Pack!;
        var coat=t.Rival.Account.Coat!;
        t.Hp=0;
        Salvage.Retire(w,m,t);Salvage.Retire(w,m,t);
        var box=m.Caches!.Last();
        Check(t.HeldWeapon==null && t.Rival!.Supplies!.Items.Count==0 && t.Rival.Account!.Pack==null &&
            box.Items.Single(i=>GameCatalog.Ammo(i.Key)) is {} left && left.Id==id && left.Qty==qty &&
            box.Items.Single(i=>i.Id==pack.Id).Integrity==pack.Integrity && box.Items.Contains(coat) &&
            box.Items.Count(i=>i.Id==held.Id)<=1,"death");
        Salvage.CheckWorld(w);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();m=w.Maps[district];
        t=m.Targets.Single(t=>t.Rival?.PersistentId==actor);
        Salvage.Retire(w,m,t);
        Check(t.Settled && t.HeldWeapon==null && m.Caches!.SelectMany(c=>c.Items).Count(i=>i.Id==id)==1 &&
            m.Caches!.SelectMany(c=>c.Items).Count(i=>i.Id==pack.Id)==1,"death replay");
        Console.WriteLine($"PASS death {string.Join(",",box.Items.Select(i=>$"{i.Key}#{i.Id}x{i.Qty}"))}");
    }
}

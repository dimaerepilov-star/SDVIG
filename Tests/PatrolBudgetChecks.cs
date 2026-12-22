using Sdvig;

public static class PatrolBudgetChecks
{
    static void Check(bool success,string message)
    {
        if(!success)throw new Exception(message);
    }

    public static void Run()
    {
        var (world,map,player)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(world);
        var team=map.Patrols![0];
        var member=map.Targets.Single(t=>t.Rival is {Team:1,Place:1});
        team.Until=map.Time+100;
        Patrol.Tick(world,map,[player]);
        var account=member.Rival!.Account!;
        var store=team.Outfitter!;
        var initial=account.Pack!;
        var upgrade=store.Stock.Single(p=>p.Key=="bag30");
        int budget=account.Rubles;
        int price=Factions.Price(Factions.Lots.Single(l=>l.Key=="bag30"),account.Rank,world.Locker);
        void Visit()
        {
            foreach(var other in map.Targets.Where(t=>t!=member && t.Rival?.Team==1))
                other.X=team.Stops[0].X+10;
            member.X=team.Stops[0].X;member.Z=team.Stops[0].Z;
            team.Index=0;team.BusyUntil=team.Until=0;team.LeftAt=map.Time-10;
            Patrol.Tick(world,map,[player]);
        }
        account.Rubles=price-1;
        Visit();
        Check(store.Stock.Contains(upgrade) && store.Receipts==0 && account.Pack==initial && account.Rubles==price-1,"Insufficient budget");
        account.Rubles=budget;account.Rank=0;
        Visit();
        Check(store.Stock.Contains(upgrade) && account.Rubles==budget && account.Pack==initial,"Restricted catalogue");
        account.Rank=40;
        store.Stock.Remove(upgrade);
        Visit();
        Check(account.Rubles==budget && account.Pack==initial && store.Receipts==0,"Unavailable item");
        store.Stock.Add(upgrade);
        Visit();Visit();
        Check(account.Rubles==budget-price && store.Receipts==price && account.Pack==upgrade &&
            member.PackSize==6 && !store.Stock.Contains(upgrade) && store.Stock.Contains(initial),"Settlement or replay");
        var otherAccount=map.Targets.Single(t=>t.Rival is {Team:1,Place:0}).Rival!.Account!;
        Check(otherAccount.Rubles==180000,"Other member charged");
        Salvage.CheckWorld(world);
        var index=store.Stock.FindIndex(i=>i.Id==initial.Id);
        store.Stock[index]=upgrade;
        bool rejected=false;
        try { Salvage.CheckWorld(world); }
        catch(InvalidDataException){rejected=true;}
        Check(rejected,"Supplier and wearer could own the same instance");
        store.Stock[index]=initial;
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        var restored=save.File.Read();
        void Verify(Sector sector)
        {
            var owner=sector.Targets.Single(t=>t.Id==member.Id);
            var held=owner.Rival!.Account!;
            var supply=sector.Patrols![0].Outfitter!;
            Check(held.Rubles==budget-price && held.Pack==upgrade && owner.PackSize==6 && supply.Receipts==price &&
                supply.Stock.Count(i=>i.Id==initial.Id)==1 && supply.Stock.All(i=>i.Id!=upgrade.Id),"Lost persisted settlement");
        }
        Verify(restored.Maps[map.Id]);
        restored.Return(restored.Players.Values.Single(p=>p.Id==player.Id),false,true);
        Check(restored.Maps[map.Id].Generation==map.Generation+1,"District did not refresh");
        Verify(restored.Maps[map.Id]);
        save.File.Write(restored,true);
        Verify(save.File.Read().Maps[map.Id]);
    }
}

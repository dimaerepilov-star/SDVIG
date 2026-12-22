using Sdvig;

internal static class DistrictJobChecks
{
    static void Check(bool ok,string issue)
    {
        if(!ok)throw new Exception("District jobs: "+issue);
    }

    public static void Run()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
        var a=w.Connect("a");var b=w.Connect("b");
        var old=w.Maps.Values.Single(m=>m.Goal=="sorting");
        old.Lines[0].Running=true;
        a.Accepted.Add(old.Id);
        DistrictJobs.Migrate(w);
        Check(w.Jobs!.Select(j=>j.Goal).Order().SequenceEqual(["bolts","cloth","wire"]),"unexpected board");
        var job=w.Jobs!.Single(j=>j.Goal=="cloth");
        Check(job.Id==old.Id && job.Count==1 && a.Accepted.Contains(job.Id),"lost legacy progress");
        Check(Commands.Apply(w,b,new("accept",job.Id))==null &&
            Commands.Apply(w,b,new("accept",job.Id))==null && b.Accepted.Count(id=>id==job.Id)==1,"repeat acceptance");
        Check(Commands.Apply(w,b,new("deploy",job.Id))!=null && b.Zone==0,"legacy deployment allowed");

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();
        a=w.Connect("a");b=w.Connect("b");
        job=w.Jobs!.Single(j=>j.Goal=="cloth");
        Check(job.Id==old.Id && job.Count==1 && a.Accepted.Contains(job.Id) && b.Accepted.Contains(job.Id),
            "reload changed the active job");

        var map=RegionLayout.Build(w.NextMap++,Routes.Get(job.Region),8866+job.Region, w.Rules!.Difficulty);
        w.Maps.Add(map.Id,map);
        w.Enter(a,map);
        var bag=a.Grid!;
        Check(map.Caches!.SelectMany(box=>box.Items).Any(item=>item.Origin==job.Region && item.Key==job.Goal),
            "district supplies were not marked");
        Find Sample()=>w.Locker!.Create(job.Goal) with {Origin=job.Region};
        Locker.Deposit(b.Stash,Sample());
        Check(b.Stash.Single(i=>i.Key==job.Goal).Origin==0,"a returned item can be delivered twice");
        var invalid=new[]{Sample() with {Origin=job.Region%8+1},Sample() with {Brought=true},
            Sample() with {Issued=true},Sample() with {Owner=b.Id}};
        bag.Items.AddRange(invalid);
        DistrictJobs.Evacuated(w,a,job.Region);
        Check(w.Jobs!.Single(j=>j.Id==old.Id).Count==1,"counted unrelated or ineligible goods");
        foreach(var item in invalid)bag.Items.Remove(item);

        int need=job.Required-job.Count;
        Check(need>0 && bag.Add(w.Locker!,job.Goal,need)==need,"cargo did not fit");
        for(int i=0;i<bag.Items.Count;i++)
            if(bag.Items[i].Key==job.Goal)bag.Items[i]=bag.Items[i] with {Origin=job.Region};
        bag.Sync(a);
        var before=new[]{a,b}.Select(p=>(Player:p,p.Wallet,p.Progress.Points,p.Progress.Wins,p.Relations!.Supply)).ToArray();
        foreach(var member in before)member.Player.Career.Spent["bolts"]=1;
        var exit=map.Exits[0];
        a.X=exit.X;a.Z=exit.Z;a.Y=exit.Y;a.Arriving=false;
        for(int i=0;i<100 && a.Zone==map.Id;i++)FieldActions.Step(w,map,a);
        Check(a.Zone==0 && a.LastTrip?.Outcome=="delivered","automatic exit failed");
        foreach(var (player,wallet,points,wins,supply) in before)
            Check(!player.Accepted.Contains(old.Id) && player.Progress.Points==points+1 && player.Progress.Wins==wins+1 &&
                player.Wallet>wallet && player.Relations!.Supply==supply+1 && player.Career.Spent.Count==0,
                "missing shared reward or restock");
        Check(before.All(m=>m.Player.Wallet-m.Wallet==(7L*job.Reward+5)/10),"incorrect personal payment");
        Check(a.Prepared.All(t=>t.Origin==0),"marked goods returned to base");
        Check(!w.Jobs!.Any(j=>j.Id==old.Id) && Commands.Apply(w,b,new("accept",old.Id))!=null,"stale job accepted");
    }

    public static void Settlements()
    {
        int[] rates=[80,70,60,50];
        for(int members=1;members<=4;members++)
        {
            var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
            DistrictJobs.Migrate(w);
            var board=w.Jobs!;
            int index=Array.FindIndex(board,j=>j.Goal=="cloth");
            int stake=members switch {2=>100000,3=>100003,_=>100005};
            var job=board[index]=board[index] with {Required=3,Reward=stake};
            var map=RegionLayout.Build(w.NextMap++,Routes.Get(job.Region),8869,w.Rules.Difficulty);
            w.Maps.Add(map.Id,map);
            w.Routes.Add(job.Region);
            w.Locker!.Garage.Level=Garage.Required(job.Region);
            var players=Enumerable.Range(1,members).Select(i=>w.Connect("member"+i)).ToArray();
            var carrier=players[0];
            var observer=w.Connect("observer");
            long firstWallet=carrier.Wallet;
            w.Disconnect(carrier);
            Check(w.Connect("member1",true).Wallet==firstWallet,"reconnect repeated starting grant");
            Check(Commands.Apply(w,carrier,new("base"))==null,"travel fixture cannot reach base");
            foreach(var p in players)p.Wallet=150000; // Fixture funding, separate from the observed grant.
            long balance=w.Balance;
            void Load(Player p,int qty)
            {
                var exit=w.Maps[p.Zone].Exits[0];
                Check(p.Grid!.Insert(DistrictJobs.Supply(w.Locker.Create(job.Goal,qty),job.Region))==qty,"fixture cargo");
                p.Grid.Sync(p);
                p.X=exit.X;p.Y=exit.Y;p.Z=exit.Z;p.Arriving=false;
            }
            var extract=new Command("extract",map.Id);
            void Extract(Player p)
            {
                Check(Commands.Apply(w,p,extract)==null,"extract refused");
                for(int i=0;i<100 && p.Zone==map.Id;i++)FieldActions.Step(w,map,p);
                Check(p.Zone==0,"extract did not finish");
            }
            void Accept(Player p)=>Check(Commands.Apply(w,p,new("accept",job.Id))==null,"accept refused");
            Accept(carrier);
            Check(Commands.Apply(w,carrier,new("travel",job.Region))==null && carrier.Zone==map.Id &&
                carrier.Wallet==138000 && w.Balance==balance,"fare differs from an independent 12,000 debit");
            Load(carrier,1);
            Check(Commands.Apply(w,carrier,extract)==null && Commands.Apply(w,carrier,new("cancel",map.Id))==null &&
                job.Count==0 && w.Balance==balance,"cancelled extraction changed the contract");
            // Credit a partial delivery within the same raid fixture and clear its origin on return.
            Extract(carrier);
            Check(job.Count==1 && carrier.Wallet==138000 && w.Balance==balance && carrier.Progress.Wins==0,
                "partial delivery paid out or counted twice");
            foreach(var p in players.Skip(1))Accept(p);
            if(members>1)w.Disconnect(players[^1]);

            var active=w.Maps[map.Id];
            w.Enter(carrier,active); // Controlled second extraction without a second trip charge.
            carrier.Grid!.Items.Clear();
            Load(carrier,2);
            Extract(carrier);
            int expected=(int)((stake*(long)rates[members-1]+50)/100);
            long cash=(stake+2L)/5;
            Check(w.Balance==balance+cash && players.All(p=>p.Wallet==(p==carrier?138000:150000)+expected &&
                p.Progress is {Wins:1,Points:2}) && observer.Progress.Wins==0,"wrong payout for crew of "+members);
            Check(Commands.Apply(w,carrier,extract)!=null && Commands.Apply(w,carrier,new("accept",job.Id))!=null &&
                carrier.Wallet==138000+expected && w.Balance==balance+cash,"replayed closure changed the payout");
            if(members>1)
                Check(players[^1].OfflinePayments.Single()==new OfflinePayment(job.Id,expected),"offline payment mismatch");
            if(members==2)
            {
                var partner=w.Connect("member2");
                Check(partner.OfflinePayments.Single().Amount==70000 && carrier.Wallet==208000,"two-person example mismatch");
                Check(Commands.Apply(w,carrier,new("skill",Text:"motion"))==null &&
                    Commands.Apply(w,partner,new("skill",Text:"tech"))==null && carrier.Progress.Rank("speed")==1 &&
                    carrier.Progress.Rank("reserve")==0 && partner.Progress.Rank("reserve")==1 &&
                    partner.Progress.Rank("speed")==0 && carrier.Progress.Points==1 && partner.Progress.Points==1,
                    "individual skill reward selection crossed profiles");
            }
            Console.WriteLine($"PASS E202 crew={members}, stake={stake}, each={expected}, cash={cash}, first grant observed={firstWallet}");
        }
    }

    public static void SettlementTrade()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
        var p=w.Connect("trader");
        var shelf=w.Locker!;
        p.Wallet=208000; // Balance from the two-person contract fixture.
        long balance=w.Balance;
        var found=shelf.Create("plant_pliers");
        p.Stash.Add(found);
        var relations=p.Relations!;
        var seat=relations.Seats[0];
        var sale=new Command("loot",Rev:p.BagRevision,Text:"supply",Stock:new(Box:-1,Slot:0,Item:found.Id,Quantity:48000));
        var saleError=Commands.Apply(w,p,sale);
        Check(saleError==null && p.Wallet==256000 && p.Stash.All(i=>i.Id!=found.Id) &&
            seat.Demand==1 && w.Balance==balance,$"sale error={saleError}, purse={p.Wallet}, demand={seat.Demand}, bid={Factions.Bid(found,seat)}");
        Check(Commands.Apply(w,p,sale with {Rev=p.BagRevision})!=null && p.Wallet==256000,"replayed sale paid twice");

        var lot=Factions.Lots.Single(l=>l.Code=="3.bandage");
        int next=shelf.Next;
        var purchase=new Command("loot",Rev:p.BagRevision,Text:"obtain",Stock:new(Box:-1,Slot:lot.Shop,Code:lot.Code,Quantity:16000));
        Check(Commands.Apply(w,p,purchase)==null && p.Wallet==240000 && w.Balance==balance &&
            p.Stash.Single() is {Key:"bandage",Qty:1} item && item.Id==next &&
            relations.Bought.GetValueOrDefault(lot.Code)==1 && lot.Limit-1==4,"purchase price, item or stock mismatch");
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS E202 neutral trade: 208000 -> 256000 -> 240000, one sale ID removed and one purchase ID issued");
    }
}

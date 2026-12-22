using System.Text.Json;
using Sdvig;

internal static class DistrictRewardChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new InvalidOperationException(error);
    }

    static JsonElement Rewards(World w,Player p)
    {
        using var state=JsonDocument.Parse(Messages.State(w,p));
        return state.RootElement.GetProperty("me").GetProperty("districtRewards").Clone();
    }

    public static void Run()
    {
        using var fixture=new CampaignChecks.TestWorld();
        var save=fixture.File;
        var w=World.New();
        w.Rules=new();
        Yard17.Attach(w,Yard17.East);
        DistrictJobs.Migrate(w);
        var board=w.Jobs!;
        int slot=Array.FindIndex(board,j=>j.Goal=="cloth");
        var job=board[slot]=board[slot] with {Required=3,Reward=100000};
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(job.Region),8869,w.Rules.Difficulty);
        w.Maps.Add(map.Id,map);
        w.Routes.Add(job.Region);
        var runner=w.Connect("runner");
        var partner=w.Connect("partner");
        var observer=w.Connect("observer");
        var aid=new Command("claimDistrictReward",job.Id,Text:"aid");
        var bandage=aid with {Text="bandage"};
        save.Write(w);
        w=save.Read();
        runner=w.Connect("runner");
        partner=w.Connect("partner");
        observer=w.Connect("observer");
        map=w.Maps[map.Id];
        job=w.Jobs![slot];
        bool AtBase(Player p)=>p.Zone==0 || Commands.Apply(w,p,new("base"))==null;
        foreach(var p in new[]{runner,partner,observer})
            Check(AtBase(p) && Rewards(w,p).ValueKind==JsonValueKind.Null,
                "existing world granted offers early");
        var locker=w.Locker!;
        foreach(var p in new[]{runner,partner})
            Check(Commands.Apply(w,p,new("accept",job.Id))==null,"could not accept delivery");
        long firstWallet=runner.Wallet, secondWallet=partner.Wallet, balance=w.Balance;
        int firstStock=runner.Stash.Count, secondStock=partner.Stash.Count;
        Check(Commands.Apply(w,runner,aid)!=null && runner.DistrictRewards==null,"accepted job granted a reward");
        w.Disconnect(partner);

        void Deliver(int qty)
        {
            map=w.Maps[map.Id];
            w.Enter(runner,map);
            Check(runner.Grid!.Insert(DistrictJobs.Supply(locker.Create("cloth",qty),map.Region))==qty,"fixture cargo did not fit");
            runner.Grid.Sync(runner);
            var exit=map.Exits[0];
            runner.X=exit.X;runner.Y=exit.Y;runner.Z=exit.Z;runner.Arriving=false;
            Check(Commands.Apply(w,runner,new("extract",map.Id))==null,"exit command refused");
            for(int tick=0;tick<100 && runner.Zone==map.Id;tick++)FieldActions.Step(w,map,runner);
            Check(runner.Zone==0,"exit did not complete");
        }

        Deliver(1);
        Check(job.Count==1 && runner.DistrictRewards==null && partner.DistrictRewards==null &&
            Commands.Apply(w,runner,aid)!=null && w.Balance==balance,"partial delivery granted a reward");
        Deliver(2);
        Check(runner.Wallet==firstWallet+70000 && partner.Wallet==secondWallet+70000 && w.Balance==balance+20000 &&
            !w.Online.Contains(partner.Id),"offline entitlement or E202 payment changed");
        Check(runner.Stash.Count==firstStock && partner.Stash.Count==secondStock &&
            Commands.Apply(w,runner,new("extract",map.Id))!=null,"delivery issued an item or allowed another exit");
        var offer=Rewards(w,runner).EnumerateArray().Single();
        Check(offer.GetProperty("id").GetInt32()==job.Id &&
            offer.GetProperty("options").EnumerateArray().Select(o=>o.GetProperty("key").GetString()).SequenceEqual(["aid","bandage"]) &&
            Rewards(w,observer).ValueKind==JsonValueKind.Null && Commands.Apply(w,observer,aid)!=null,
            "offer packet or personal ownership");

        save.Write(w);
        w=save.Read();
        runner=w.Connect("runner");
        partner=w.Connect("partner");
        observer=w.Connect("observer");
        locker=w.Locker!;
        Check(AtBase(partner) && Rewards(w,partner).GetArrayLength()==1,
            "offline offer lost after restart");
        var original=partner.Stash.ToArray();
        while(BaseStorage.TryDeposit(locker,partner,new Find(locker.Next,"aid"),false,preserveId:true))locker.Next++;
        var full=partner.Stash.ToArray();
        int next=locker.Next, revision=partner.BagRevision;
        Check(Commands.Apply(w,partner,bandage)!=null && locker.Next==next && partner.Stash.SequenceEqual(full) &&
            partner.BagRevision==revision && Rewards(w,partner).GetArrayLength()==1,"full stash consumed or changed the reward");
        partner.Stash.Clear();
        partner.Stash.AddRange(original);
        Check(Commands.Apply(w,partner,aid with {Text="cloth"})!=null && locker.Next==next,"unlisted key accepted");
        Check(Commands.Apply(w,runner,aid)==null && Commands.Apply(w,partner,bandage)==null,"distinct choices refused");
        Check(runner.Stash.Single(i=>i.Id==next) is {Key:"aid",Qty:1} &&
            partner.Stash.Single(i=>i.Id==next+1) is {Key:"bandage",Qty:1} &&
            !locker.Items.Any(i=>i.Id>=next),"reward identity, item or ownership changed");
        Check(Commands.Apply(w,observer,new("loot",Rev:observer.BagRevision,Text:"prepare",Stock:new(Item:next,Box:-1)))!=null,
            "observer accessed an item in another player's stash");
        Check(Commands.Apply(w,runner,bandage)!=null && Commands.Apply(w,partner,aid)!=null && locker.Next==next+2,
            "repeat choice minted another item");

        save.Write(w);
        w=save.Read();
        runner=w.Connect("runner");
        partner=w.Connect("partner");
        Check(AtBase(runner) && AtBase(partner) &&
            Rewards(w,runner).ValueKind==JsonValueKind.Null && Rewards(w,partner).ValueKind==JsonValueKind.Null &&
            Commands.Apply(w,runner,aid)!=null && Commands.Apply(w,partner,bandage)!=null &&
            runner.Stash.Any(i=>i.Id==next && i.RewardOwner==runner.Id) &&
            partner.Stash.Any(i=>i.Id==next+1 && i.RewardOwner==partner.Id) &&
            runner.Wallet==firstWallet+70000 && partner.Wallet==secondWallet+70000 && w.Balance==balance+20000,
            "restart reopened the choice, lost the items, or changed the payment");
        Console.WriteLine($"PASS P202: partial and full delivery, offline offer, aid #{next} and bandage #{next+1}, full stash retry, ownership, replay and restart.");
        BoundRewards(w,save,next);
    }

    static void BoundRewards(World w,WorldFile save,int firstId)
    {
        var a=w.Players["runner"];
        var b=w.Players["partner"];
        var locker=w.Locker!;
        int aidId=firstId, bandageId=firstId+1;
        var aid=a.Stash.Single(i=>i.Id==aidId);
        var bandage=b.Stash.Single(i=>i.Id==bandageId);
        string? Stock(Player p,string verb,int id,int box=-1,int other=0,int qty=0,int? ver=null)=>
            Commands.Apply(w,p,new("loot",p.Zone,p.BagRevision,verb,
                Stock:new(Item:id,Box:box,Other:other,Quantity:qty,Ver:ver??w.Locker!.Revision)));

        foreach(var (owner,item) in new[]{(a,aid),(b,bandage)})
        {
            long wallet=owner.Wallet;
            Check(Stock(owner,"transfer",item.Id)!=null && Stock(owner,"recycle",item.Id,qty:1)!=null &&
                owner.Wallet==wallet && owner.Stash.Contains(item),"personal reward reached base trade");
            Check(Stock(owner,"prepare",item.Id)==null && Stock(owner,"unpack",item.Id,box:0)!=null &&
                Stock(owner,"unpack",item.Id)==null && Stock(owner,"prepare",item.Id)==null,
                "private stash and bag round trip failed");
        }
        // Fixture stacks exercise the same merge and split code as repeated reward claims.
        var secondBound=locker.Create("bandage") with {RewardOwner=b.Id};
        var ordinary=locker.Create("bandage");
        Check(BaseStorage.TryDeposit(locker,b,ordinary,false,preserveId:true) &&
            Stock(b,"prepare",ordinary.Id)==null,"cannot prepare fixture supply");
        int outskirts=1;
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(outskirts),8867,w.Rules!.Difficulty);
        w.Maps.Add(map.Id,map);
        w.Routes.Add(outskirts);
        w.Enter(a,map);
        w.Enter(b,map);
        var grid=b.Grid!;
        var splitCell=(from row in Enumerable.Range(0,4)
                       from col in Enumerable.Range(0,grid.Width)
                       let item=secondBound with {Col=col,Row=row}
                       where grid.Fits(item)
                       select item).First();
        grid.Items.Add(splitCell);
        grid.Sync(b);
        Check(Stock(a,"leave",aidId,box:0)!=null && Stock(b,"leave",bandageId,box:0)!=null &&
            Commands.Apply(w,a,new("drop",map.Id,a.BagRevision,"aid",Stock:new(Item:aidId)))!=null,
            "bound reward could be dropped");
        Check(Stock(b,"merge",bandageId,box:0,other:ordinary.Id)!=null &&
            Stock(b,"merge",secondBound.Id,box:0,other:bandageId)==null,"bound and ordinary stacking rules");
        int splitId=locker.Next;
        Check(Commands.Apply(w,b,new("loot",map.Id,b.BagRevision,"split",
            Stock:new(Item:bandageId,Quantity:1,Col:splitCell.Col,Row:splitCell.Row)))==null &&
            grid.Items.Single(i=>i.Id==splitId).RewardOwner==b.Id &&
            Stock(b,"leave",splitId,box:0)!=null,"split removed the reward binding");
        Check(Stock(b,"leave",ordinary.Id,box:0)==null,"ordinary bandage could not be dropped");
        var left=map.Caches!.Single(c=>c.Items.Any(i=>i.Id==ordinary.Id));
        a.X=b.X;a.Y=b.Y;a.Z=b.Z;a.Yaw=b.Yaw;
        Check(Stock(a,"take",bandageId,left.Id,ver:left.Revision)!=null &&
            Stock(a,"take",ordinary.Id,left.Id,ver:left.Revision)==null &&
            a.Grid!.Items.Any(i=>i.Id==ordinary.Id && i.RewardOwner==0),"ordinary pickup or bound item isolation");

        save.Write(w);
        w=save.Read();
        a=w.Connect("runner");
        b=w.Connect("partner");
        map=w.Maps[map.Id];
        Check(a.Grid!.Items.Single(i=>i.Id==aidId).RewardOwner==a.Id &&
            b.Grid!.Items.Single(i=>i.Id==bandageId).RewardOwner==b.Id &&
            b.Grid.Items.Single(i=>i.Id==splitId).RewardOwner==b.Id &&
            Stock(a,"leave",aidId,box:0)!=null && Stock(b,"leave",bandageId,box:0)!=null,
            "field restart removed binding");
        a.Body!.Zones[0]=50;
        b.Body!.Zones[0]=50;
        b.Body.Bleeding=1;
        foreach(var (owner,item) in new[]{(a,aid),(b,bandage)})
        {
            Check(Commands.Apply(w,owner,new("heal",map.Id,owner.BagRevision,item.Key,Tile:0,
                Stock:new(Item:item.Id)))==null,"owner could not use reward");
            for(int i=0;i<180 && owner.Action!=null;i++)FieldActions.Step(w,map,owner);
            Check(owner.Action==null && owner.Grid!.Items.All(i=>i.Id!=item.Id),"reward was not consumed");
        }
        Check(b.Body.Bleeding==0 && a.Body.Zones[0]>50,"owner did not receive healing");
        w.Return(b,false);
        Check(map.Caches!.All(c=>c.Items.All(i=>i.Id!=splitId)) &&
            b.Prepared.All(i=>i.Id!=splitId),"lost bound reward became loot or survived ordinary loss");
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS P202 binding: private moves, sale and drop rejection, ordinary handoff, merge/split, saved raid, treatment and loss.");
    }
}

using Sdvig;

internal static partial class LootChecks
{
    static Command Order(Locker shelf,string key,bool buy=false)=>
        new("loot",Text:buy?"buy":"make",Stock:new(Ver:shelf.Revision,Code:key));

    public static void Sites()
    {
        int tested=0;
        var w=new World();
        Yard17.Attach(w,Yard17.East);
        var a=w.Connect("a");var b=w.Connect("b");
        foreach(string goal in new[]{"relay","drone","sorting"})
        for(int seed=12051;seed<12101;seed++)
        {
            var m=w.Maps[1]=Sector.Generate(1,goal,seed);
            Salvage.PrepareSite(m);
            Salvage.PrepareSite(m);
            w.Enter(a,m);
            var sites=m.Caches!;
            var lift=Outing.Lift;
            Expect(Physics.Stand(m,lift.X,lift.Z,lift.Y,out var floor) && Math.Abs(floor-lift.Y)<.05,"lift floor");
            Expect(sites[0].Risk==0 && sites.Any(c=>c.Risk==1) && sites.Any(c=>c.Risk==2),"missing risk grades");
            foreach(string rare in new[]{"bearing","relayUnit"})
            {
                var single=sites.Single(c=>c.Items.Any(i=>i.Key==rare));
                Expect(single.Risk==2 && single.Items.Sum(Goods.Worth)>sites[0].Items.Sum(Goods.Worth),"low value rare cache");
            }
            var cabinets=sites.Where(t=>t.Kind=="cabinet").ToArray();
            var loose=sites.Where(t=>t.Kind=="loose").ToArray();
            foreach(string kind in new[]{"powerCell","airFilter","seal"})
                Expect(loose.Count(c=>c.Items.Single().Key==kind)==1,$"{seed}/{goal} missing {kind}");
            Expect(cabinets.Length==6 && loose.Length==11,$"{seed}/{goal} generated {cabinets.Length} cabinets, {loose.Length} loose");
            Expect(cabinets.Where(t=>t.Title=="Технический шкаф").All(s=>s.Items.Any(i=>i.Key=="wire") &&
                s.Items.Any(i=>i.Key=="fuse")),"electric cabinet");
            if(goal!="sorting")Expect(sites.Any(s=>s.Title=="Ящик мастерской" && s.Items.Any(i=>i.Key=="bolts") &&
                s.Items.Any(i=>i.Key=="tape")),"workshop "+seed);
            foreach(var c in sites)
            {
                a.X=c.X;a.Y=c.Y;a.Z=c.Z+(c.Kind=="cabinet"?1:0);
                Expect(Physics.Stand(m,a.X,a.Z,a.Y,out var y) && Math.Abs(y-a.Y)<.08 && Salvage.Nearby(a,m)==c,
                    $"inaccessible {seed}/{goal}: {c.Title} {c.X}, {c.Y}, {c.Z}");
                if(c.Kind=="cabinet")
                {
                    Expect(!Physics.Stand(m,c.X,c.Z-.43,c.Y,out _),"walked through locker");
                    a.Z=c.Z-1.6;
                    Expect(Salvage.Nearby(a,m)!=c,"searched through locker back");
                }
            }
            w.Enter(b,m);
            var pile=loose[0];
            a.X=b.X=pile.X;a.Y=b.Y=pile.Y;a.Z=b.Z=pile.Z;
            int id=pile.Items.Single().Id;
            var old=Act(w,b,"take",id);
            Ok(w,a,Act(w,a,"take",id));
            No(w,b,old);
            Expect(a.Grid!.Total("bolts")==5 && pile.Items.Count==0,"exact loose quantity");
            w.Return(a,false);w.Return(b,false);
            tested+=sites.Count;
        }
        var (world,first,second,_,bin)=Begin();
        var bag=first.Grid!;
        for(int i=0;i<bag.Width*bag.Height-2;i++)bag.Add(world.Locker!,"lamp",1);
        bag.Add(world.Locker!,"nails",28);
        bag.Sync(first);
        var otherClaim=Act(world,second,"takeAll");
        Ok(world,first,Act(world,first,"takeAll"));
        Expect(bag.Total("nails")==30 && bin.Items.Single(i=>i.Key=="nails").Qty==16 && bin.Items.Count==5,"bulk partial");
        No(world,second,otherClaim);
        No(world,first,Act(world,first,"takeAll"));
        Ok(world,second,Act(world,second,"takeAll"));
        Expect(second.Grid!.Total("nails")==16 && bin.Items.Count==0,"remainders and contention");
        Console.WriteLine($"      {tested} reachable finds across 150 generated sectors");
    }

    public static void Economy()
    {
        var world=World.New();Yard17.Attach(world,Yard17.East);
        var a=world.Connect("a");var b=world.Connect("b");
        var shelf=world.Locker!;
        void Add(string key,int qty=1)=>shelf.Store(shelf.Create(key,qty));
        No(world,a,Order(shelf,"wire",true));
        No(world,a,Order(shelf,"not-a-recipe"));
        Add("bolts",2);Add("lamp");
        No(world,a,Order(shelf,"lampUnit"));
        Add("wire");
        var light=Order(shelf,"lampUnit");
        Craft(world,a,light);
        No(world,b,light);
        Expect(shelf.Items.Single().Key=="lampUnit" && world.Balance==0,"one fixture");
        Add("fuse");
        No(world,a,Order(shelf,"lights"));
        world.Balance=100*Rubles.Unit;a.Wallet=100*Rubles.Unit;
        Ok(world,b,Order(shelf,"lights"));
        No(world,a,Order(shelf,"lights"));
        Expect(shelf.Items.Count==0 && world.Balance==97*Rubles.Unit,"project consumed specific inputs");
        Add("bolts",12);Add("bolts",1);Add("nails",30);Add("nails",1);Add("tape",3);Add("cloth",2);
        Craft(world,b,Order(shelf,"fasteners"));
        Expect(shelf.Total("bolts")==10 && shelf.Total("nails")==21 && shelf.Total("tape")==2,"partial stacks");
        Ok(world,a,Order(shelf,"shelves"));
        Craft(world,b,Order(shelf,"fasteners"));
        Ok(world,b,Order(shelf,"clinic"));
        Expect(shelf.Projects.SetEquals(["shelves","lights","clinic"]) && world.Balance==84*Rubles.Unit,"upgrade cost");
        foreach(var offer in Production.Offers.Where(o=>o.Needs==null && o.Trust==0))
        {
            int Units()=>a.Stash.Where(x=>x.Key==offer.Key).Sum(x=>x.Qty);
            long before=a.Wallet,count=Units();
            var order=Order(shelf,offer.Key,true);
            Ok(world,a,order);No(world,b,order);
            Expect(Units()==count+offer.Qty && a.Wallet==before-offer.Price+Rubles.ShelfDiscount && world.Balance==84*Rubles.Unit,"discount, batch size");
        }
        foreach(var r in Production.Recipes.Where(r=>!r.Project))
        {
            double cost=r.Needs.Sum(i=>{
                var offer=Production.Offers.Single(o=>o.Key==i.Key && o.Needs==null);
                return (double)i.Qty*Production.Price(offer,shelf)/offer.Qty;
            });
            Expect(cost>Goods.ByKey[r.Key].Value,"profitable buy-resell loop");
        }
        wSave(world);
        static void wSave(World w)
        {
            var temp=Directory.CreateTempSubdirectory("sdvig-cost-");
            try
            {
                var store=new WorldFile(Path.Combine(temp.FullName,"cost.json"));
                store.Write(w);var restored=store.Read();
                Yard17.Attach(restored,Yard17.East);
                var a=restored.Connect("a");
                Expect(restored.Locker!.Projects.SetEquals(w.Locker!.Projects) && restored.Balance==w.Balance &&
                    restored.Locker.Items.SequenceEqual(w.Locker.Items),"restored projects and stacks");
                restored.Enter(a,restored.Maps[3]);
                Expect(a.Grid!.Total("aid")==2 && a.Kits==2,"clinic on next trip");
                No(restored,a,Order(restored.Locker,"wire",true));
                No(restored,a,Order(restored.Locker,"wire",true) with {Id=a.Zone,Rev=a.BagRevision});
            }
            finally{temp.Delete(true);}
        }
    }

    public static void Shopping()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);
        var a=w.Connect("a");var b=w.Connect("b");
        var shelf=w.Locker!;
        var track=Order(shelf,"shelves") with {Text="track"};
        Ok(w,a,track);
        No(w,b,track);
        No(w,b,Order(shelf,"unknown") with {Text="track"});
        int Need(string key)=>Production.Shopping(w)!.Needs.FirstOrDefault(i=>i.Key==key)?.Qty??0;
        Expect(Need("bolts")==5 && Need("nails")==10 && Need("tape")==1 && Production.Shopping(w)!.MissingCost==5*Rubles.Unit,"nested list");
        w.Enter(b,w.Maps[3]);
        b.Grid!.Add(shelf,"bolts",4);b.Grid.Sync(b);
        Expect(Need("bolts")==5,"private stock not deducted");
        w.Return(b,true);
        Expect(Need("bolts")==1 && shelf.Total("bolts")==4,"restock recalculated");
        w.Balance=5*Rubles.Unit;a.Wallet=b.Wallet=25*Rubles.Unit;
        void Contribute(Player owner,string key)
        {
            Ok(w,owner,Order(shelf,key,true));
            Ok(w,owner,Private(w,owner,"transfer",owner.Stash.Single(i=>i.Key==key).Id));
        }
        Contribute(a,"tape");Contribute(b,"nails");
        Craft(w,b,Order(shelf,"fasteners"));
        Expect(Need("bolts")==1 && Production.Shopping(w)!.Needs.Length==1 && shelf.Total("fasteners")==1,"assembly already in stock");
        Contribute(a,"bolts");
        Expect(Production.Shopping(w)!.Needs.Length==0 && Production.Shopping(w)!.MissingCost==0,"ready to build");
        Ok(w,b,Order(shelf,"shelves"));
        Expect(Production.Shopping(w)==null && shelf.Total("bolts")==2 && shelf.Total("fasteners")==0,"clear finished project");
        No(w,b,Order(shelf,"shelves") with {Text="track"});
        Ok(w,b,Order(shelf,"lights") with {Text="track"});
        Ok(w,b,Order(shelf,"lights") with {Text="track"});
        Expect(Production.Shopping(w)==null && shelf.Total("bolts")==2,"cancel without consumption");
    }

    public static void Protection()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);
        var a=w.Connect("a");var b=w.Connect("b");
        var s=w.Locker!;
        s.Store(s.Create("cloth"));s.Store(s.Create("tape"));
        Craft(w,a,Order(s,"pouch"));
        int pouch=s.Items.Single().Id;
        Ok(w,b,Act(w,b,"wear",pouch));
        No(w,a,Act(w,a,"wear",pouch));
        Ok(w,b,Act(w,b,"returnPouch"));
        Ok(w,a,Act(w,a,"wear",pouch));
        a.Progress.Perk="insurance";
        var m=w.Maps[3];
        Ok(w,b,new("accept",m.Id));
        Ok(w,a,new("deploy",m.Id));
        var bag=a.Grid!;
        bag.Add(s,"metal",7);bag.Add(s,"parcel",1);bag.Sync(a);
        var box=Salvage.Nearby(a,m)!;
        a.Native=true;
        InspectAll(w,a,m,box);
        int nails=box.Items.Single(i=>i.Key=="nails").Id;
        Ok(w,a,Act(w,a,"take",nails));
        Ok(w,a,Act(w,a,"take",box.Items.Single(i=>i.Key=="wire").Id));
        foreach(var item in bag.Items.Where(i=>i.Key is "metal" or "aid" or "parcel"))
            No(w,a,Act(w,a,"secure",item.Id));
        Ok(w,a,Act(w,a,"secure",nails));
        No(w,a,Act(w,a,"leave",nails));
        No(w,a,Act(w,a,"split",nails,col:4,row:3,quantity:1));
        var temp=Directory.CreateTempSubdirectory("sdvig-recovery-");
        try
        {
            var store=new WorldFile(Path.Combine(temp.FullName,"recover.json"));
            store.Write(w);w=store.Read();Yard17.Attach(w,Yard17.East);
            a=w.Connect("a");b=w.Connect("b");m=w.Maps[m.Id];s=w.Locker!;
            Expect(a.Pouch?.Id==pouch && a.Grid!.Secured==nails,"protection after restart");
            foreach(var line in m.Lines)line.Running=true;
            w.Finish(m);w.Finish(m);
            a.DownTime=10;
            Ok(w,a,new("extract",m.Id));
            var t=a.LastTrip!;
            Expect(a.Pouch==null && s.Items.Single(i=>i.Key=="nails").Id==nails && s.Total("nails")==18 && t.Kept!.Single().Qty==18 &&
                t.LostItems!.Single().Key=="wire" && t.LostParcel && t.Saved==4 && t.Lost==3,"exact recovery and losses");
            Expect(a.Progress.Wins==1 && b.Progress.Wins==1 && w.Balance==m.Reward && s.Total("metal")==4,"one shared reward");
            s.Store(s.Create("pouch"));Ok(w,a,Act(w,a,"wear",s.Items.Single(i=>i.Key=="pouch").Id));
            foreach(bool extract in new[]{true,false})
            {
                w.Enter(a,w.Maps[1]);
                a.Grid!.Add(s,"cloth",1);a.Grid.Sync(a);
                Ok(w,a,Act(w,a,"secure",a.Grid.Items.Single(i=>i.Key=="cloth").Id));
                w.Return(a,extract);
                Expect(s.Total("cloth")==1 && a.Pouch!=null,"cover only spent for emergency return");
            }
        }
        finally{temp.Delete(true);}
    }
}

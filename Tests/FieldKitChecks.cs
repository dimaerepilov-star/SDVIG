using Sdvig;
using System.Text.Json;

internal static class FieldKitChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    static Command Request(Player p,string verb,int id=0,int slot=-1,Cache? box=null)=>
        new("loot",p.Zone,p.BagRevision,verb,Stock:new(Item:id,Box:box?.Id??(p.Zone==0?-1:0),Ver:box?.Revision??0,Slot:slot));

    static void Ok(World w,Player p,string verb,int id=0,int slot=-1,Cache? box=null)
    {
        if(Commands.Apply(w,p,Request(p,verb,id,slot,box)) is {} issue)throw new Exception(verb+" "+issue);
        Salvage.CheckWorld(w);
    }

    static (World w,Player p,Sector m) Make(bool keep)
    {
        var w=World.New();w.Rules=new(1,keep);Yard17.Attach(w,Yard17.East);
        DistrictJobs.Migrate(w);
        var p=w.Connect("a");
        var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,1);
        w.Maps.Add(m.Id,m);
        return (w,p,m);
    }

    static (World w,Player p,Sector m) Load(World w,Sector m)
    {
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var loaded=save.File.Read();
        return (loaded,loaded.Connect("a",true),loaded.Maps[m.Id]);
    }

    static void Gear(bool keep)
    {
        var (w,p,m)=Make(keep);
        var locker=w.Locker!;
        Find Tool(int n)=>locker.Create("ks-m",parts:Armory.Starter(),loaded:n);
        var first=Tool(7);var spare=Tool(3);
        p.PackWidth=6;p.BagItem=locker.Create("bag30");
        var vest=locker.Create("coat23") with {Integrity=68};
        p.Stash.AddRange([first,spare,vest]);
        int QuoteWeight()
        {
            using var quote=JsonDocument.Parse(Messages.Pack(LoadoutDraft.Preview(w,p)!));
            return quote.RootElement.GetProperty("personal").GetProperty("weight").GetInt32();
        }
        int baseline=QuoteWeight();
        Ok(w,p,"wear",first.Id,2);
        Check(QuoteWeight()==baseline+CarryLoad.Weigh(first),"quote omitted the reserve slot");
        Check(p.ActiveSlot==1 && p.Standby==first && p.Trophy==null && LoadoutDraft.Issued(p.Gear),"slot 2 replaced slot 1");
        int both=CarryLoad.Of(p).Gear;
        Ok(w,p,"switchSlot",slot:2);
        Check(p.ActiveSlot==2 && p.Trophy==first && p.StandbyLoan && CarryLoad.Of(p).Gear==both,"loan lost or wrong weight");
        Ok(w,p,"switchSlot",slot:1);
        Ok(w,p,"returnGear",slot:2);
        Check(p.Standby==null && p.Stash.Contains(first),"second slot could not be emptied");
        Ok(w,p,"wear",first.Id,2);
        Ok(w,p,"wear",vest.Id);
        w.Enter(p,m);
        p.Arriving=false;
        p.Energy=2*Simulation.Cost;
        int oldRev=p.BagRevision;
        var swap=Request(p,"switchSlot",slot:2);
        p.Reload=1;
        Ok(w,p,"switchSlot",slot:2);
        Check(p.ActiveSlot==2 && p.Ammo==7 && p.Reload==0 && p.StandbyLoan && p.LoanRounds==2 &&
            Commands.Apply(w,p,swap)!=null && p.BagRevision==oldRev+1,"switch and stale replay");
        p.Energy=5*Simulation.Cost;
        using(var snapshot=JsonDocument.Parse(Salvage.Snapshot(w,p,null)))
        {
            var stock=snapshot.RootElement;
            Check(stock.GetProperty("loaded").GetInt32()==5 && stock.GetProperty("tool").GetProperty("loaded").GetInt32()==5,
                "stock reported the old load for the active slot");
        }
        Ok(w,p,"switchSlot",slot:1);
        Check(p.Ammo==2 && p.Standby?.Loaded==5,"loan refilled");
        p.Stash.Remove(spare);
        var coat=locker.Create("coat12") with {Integrity=45};
        var hat=locker.Create("helm24") with {Integrity=73};
        var box=new Cache{Id=m.Caches!.Count+1,Kind="pack",Title="Снаряжение",X=p.X,Z=p.Z,Items=[spare,coat,hat]};
        m.Caches.Add(box);
        Check(Commands.Apply(w,p,Request(p,"wear",spare.Id,1,box))!=null,"took undiscovered item");
        box.Discovered=3;
        var guest=w.Connect("b");w.Enter(guest,m);guest.X=p.X;guest.Z=p.Z;
        var race=Request(guest,"wear",spare.Id,1,box);
        Ok(w,p,"wear",spare.Id,1,box);
        Check(Commands.Apply(w,guest,race)!=null && guest.Trophy==null && p.Ammo==3,"concurrent wearer");
        Ok(w,p,"wear",coat.Id,box:box);
        Check(p.VestItem?.Integrity==45 && p.Shield==45 && p.Grid!.Items.Single(i=>i.Id==vest.Id).Brought==keep,
            "vest swap lost condition or ownership");
        Ok(w,p,"wear",hat.Id,box:box);
        Check(box.Items.Count==0 && box.Discovered==0 && p.Helmet?.Id==hat.Id,"helmet not worn");
        Ok(w,p,"wear",vest.Id);
        Check(p.Shield==68 && p.VestItem?.Id==vest.Id,"bag to worn");
        Ok(w,p,"returnHelmet");
        Ok(w,p,"wear",hat.Id);
        w.Return(guest,true);
        (w,p,m)=Load(w,m);
        Check(p.Trophy?.Id==spare.Id && p.Standby?.Id==first.Id && p.Ammo==3,"save lost second tool");
        Ok(w,p,"switchSlot",slot:2);
        Check(p.Ammo==5 && p.Standby?.Loaded==3 && p.ActiveSlot==2,"swapped loads after save");
        using var view=JsonDocument.Parse(Salvage.Snapshot(w,p,null));
        Check(view.RootElement.GetProperty("standby").GetProperty("id").GetInt32()==spare.Id,"private slot snapshot");
        var broken=p.Standby;p.Standby=p.Trophy;
        bool rejected=false;
        try{Salvage.CheckWorld(w);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"duplicate serialized item");
        p.Standby=broken;
        guest=w.Connect("b",true);
        w.Enter(guest,m);
        w.Return(p,false,true);
        Salvage.CheckWorld(w);
        var returns=w.Maps[m.Id].Caches!.Where(c=>c.Kind=="lost").SelectMany(c=>c.Items).ToList();
        Check(p.Standby==null && p.Helmet==null && returns.Any(i=>i.Id==spare.Id) && returns.Any(i=>i.Id==hat.Id) &&
            (keep?p.Trophy?.Id==first.Id && p.VestItem?.Id==vest.Id:
                p.Trophy==null && p.VestItem==null && returns.Any(i=>i.Id==first.Id && i.Loaded==5) && returns.Any(i=>i.Id==vest.Id)),
            "death retained unextracted finds or removed insured gear");
        w.Return(guest,false,true);
        Check(Routes.Book(w,p,new("travel",m.Region))==null,"could not enter the next raid");
        var fresh=w.Maps[p.Zone];
        var lostIds=returns.Select(i=>i.Id).ToHashSet();
        Check(fresh.Id==m.Id && fresh!=m && fresh.Generation==m.Generation+1 &&
            fresh.Caches!.All(c=>c.Kind!="lost" && c.Items.All(i=>!lostIds.Contains(i.Id))),
            "lost loot persisted into the next generation");
        Load(w,fresh);
    }

    static void ChangeAndLeave(bool keep,bool extract)
    {
        var (w,p,m)=Make(keep);
        var locker=w.Locker!;
        var spare=locker.Create("ks-m",parts:Armory.Starter(),loaded:7);
        var vest=locker.Create("coat12") with {Integrity=43};
        p.Stash.AddRange([spare,vest]);
        Ok(w,p,"wear",spare.Id,2);
        Ok(w,p,"wear",vest.Id);
        w.Enter(p,m);p.Arriving=false;
        Ok(w,p,"returnVest");
        (w,p,m)=Load(w,m);
        Ok(w,p,"wear",vest.Id);
        Ok(w,p,"returnGear",slot:2);
        Ok(w,p,"wear",spare.Id,2);
        var hat=w.Locker!.Create("helm24") with {Integrity=51};
        var box=new Cache{Id=m.Caches!.Count+1,Kind="pack",Title="Шлем",X=p.X,Z=p.Z,Items=[hat],Discovered=1};
        m.Caches.Add(box);
        Ok(w,p,"takeAll",box:box);
        (w,p,m)=Load(w,m);
        Check(p.Grid!.Items.Single(i=>i.Id==hat.Id).FieldFind,"unextracted helmet lost its origin on reload");
        Ok(w,p,"wear",hat.Id);
        Ok(w,p,"returnHelmet");
        if(extract)w.Return(p,true);
        else
        {
            Ok(w,p,"wear",hat.Id);
            Check(Commands.Apply(w,p,new("return"))==null,"cannot voluntarily leave");
        }
        Check(p.VestItem?.Id==vest.Id && p.VestItem.Integrity==43 && p.Standby?.Id==spare.Id &&
            p.Standby.Loaded==7,"re-equipping personal gear changed its origin or condition");
        Check(p.Helmet==null && p.Prepared.Any(i=>i.Id==hat.Id && !i.FieldFind && i.Integrity==51)==extract,
            "found helmet bypassed extraction or lost its condition");
        Load(w,w.Maps[m.Id]);
    }

    static void NoSpace()
    {
        var (w,p,m)=Make(false);
        var locker=w.Locker!;
        p.VestItem=locker.Create("coat23");
        w.Enter(p,m);
        var b=p.Grid!;
        while(b.Remaining("lamp")>0)b.Add(locker,"lamp",1);
        b.Sync(p);
        var bin=new Cache{Id=m.Caches!.Count+1,Kind="pack",X=p.X,Z=p.Z,Discovered=1,Items=[locker.Create("vest")]};
        m.Caches.Add(bin);
        string Before()=>JsonSerializer.Serialize(new{p.VestItem,bin,b,p.BagRevision,p.Shield});
        var old=Before();
        Check(Commands.Apply(w,p,Request(p,"wear",bin.Items.Single().Id,box:bin))!=null &&
              Commands.Apply(w,p,Request(p,"returnVest"))!=null && Before()==old,"full swap was not atomic");
        w.Return(p,true);
        Salvage.CheckWorld(w);
    }

    static void Reset()
    {
        var (w,p,m)=Make(false);

        w.Enter(p,m);p.Arriving=false;
        int id=m.Id;
        int job=w.Jobs![0].Id;p.Accepted.Add(job);
        var t=m.Targets.First(t=>t.Rival!=null);t.Hp=0;Salvage.Retire(w,m,t);
        var bin=m.Caches!.First(c=>c.Kind=="cabinet");var uid=bin.Items.First().Id;
        bin.Items.Clear();bin.Revision++;
        var dropped=w.Locker!.Create("cloth");
        m.Caches!.Add(new Cache{Id=m.Caches.Count+1,Kind="left",X=p.X,Z=p.Z,Items=[dropped]});
        var oldIds=m.Caches.SelectMany(c=>c.Items).Select(i=>i.Id).ToHashSet();
        p.Grid!.Add(w.Locker,"lamp",1);p.Grid.Sync(p);
        Body.Strike(w,p,100,1);
        for(int i=0;i<48;i++)FieldActions.Step(w,m,p);
        var again=w.Maps[id];
        Check(p.Zone==0 && p.Body!.LastState==Body.Final && p.LastTrip?.Outcome=="down" && p.Accepted.Contains(job) &&
            again.Generation==1 && !again.RefreshPending && again.Caches!.All(c=>c.Kind is not ("pack" or "lost" or "left" or "airdrop") &&
                c.Items.All(i=>!oldIds.Contains(i.Id))) &&
            again.Targets.All(t=>t.Hp>0) && again.Caches!.First(c=>c.Kind=="cabinet").Items[0].Id!=uid,"solo death and reset");
        var loaded=Load(w,again);
        Check(loaded.m.Generation==1 && loaded.m.Caches!.First(c=>c.Kind=="cabinet").Items[0].Id==again.Caches!.First(c=>c.Kind=="cabinet").Items[0].Id,"reroll on load");

        (w,p,m)=Make(false);
        w.Enter(p,m);
        var teammate=w.Connect("b");
        Body.Strike(w,p,100,1);
        for(int i=0;i<80;i++)FieldActions.Step(w,m,p);
        Check(p.Down && p.Body!.State==Body.Fallen && p.Zone==m.Id,"helper in hub ignored");
        w.Disconnect(teammate);
        for(int i=0;i<48;i++)FieldActions.Step(w,m,p);
        Check(p.Zone==0 && w.Maps[m.Id].Generation==1,"last helper left but victim stuck");

        (w,m,p)=DeliveryChecks.Region(1);
        Body.Strike(w,p,43,5);Body.Strike(w,p,24,3);
        Check(p.Body!.State==Body.Unconscious,"expected reversible state");
        for(int i=0;i<1201 && p.Down;i++)FieldActions.Step(w,m,p);
        Check(p.Zone==m.Id && !p.Down,"solo faint treated as death");
        teammate=w.Connect("b",true);w.Enter(teammate,m);
        var cross=Routes.Crossings(1).First();p.X=cross.X;p.Z=cross.Z;
        Check(Routes.Cross(w,p,m,cross.Id)==null,"crossing");
        var next=w.Maps[p.Zone];
        w.Return(p,false,true);
        Check(w.Maps[m.Id]==m && m.RefreshPending && w.Maps[next.Id]==next && next.RefreshPending,"active district replaced");
        w.Disconnect(teammate);
        (w,p,m)=Load(w,m);
        teammate=w.Connect("b",true);
        Check(m.RefreshPending && m.Generation==0 && teammate.Zone==m.Id && w.Maps[next.Id].RefreshPending,"pending reset not preserved");
        w.Return(teammate,true);
        Check(w.Maps[m.Id].Generation==1 && !w.Maps[m.Id].RefreshPending &&
            w.Maps[next.Id].Generation==1 && !w.Maps[next.Id].RefreshPending,"failed raid never reset after last exit");
        Load(w,w.Maps[m.Id]);
    }

    public static void Run()
    {
        Gear(true);Gear(false);NoSpace();Reset();
        foreach(bool keep in new[]{true,false}){ChangeAndLeave(keep,false);ChangeAndLeave(keep,true);}
        Console.WriteLine("      Dual slots, rejoin, death, bag claims, exit, recovery and route reset passed");
    }
}

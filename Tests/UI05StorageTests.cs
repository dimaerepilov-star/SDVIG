using Sdvig;
using System.Text.Json;

public static class UI05StorageTests
{
    static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException("UI05 storage: "+label);
        Console.WriteLine("PASS UI05 storage "+label);
    }
    static World Fresh()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
        DistrictJobs.Migrate(w);
        w.Connect("owner");w.Connect("partner");
        return w;
    }
    static string? Do(World w,Player p,string type,int id=0,int line=0,string text="",string? op=null)=>
        Commands.Apply(w,p,new(type,id,p.BagRevision,text,Line:line,OperationId:op));
    static string? Move(World w,Player p,string verb,int id,int other=0,int box=-1)=>
        Commands.Apply(w,p,new("loot",Rev:p.BagRevision,Text:verb,Stock:new(Item:id,Other:other,Box:box,Ver:w.Locker!.Revision)));
    public static void Seed(World w)
    {
        var l=w.Locker!;
        foreach(var p in w.Players.Values)
        {
            foreach(var (key,inside,n) in new[]{("case_med","aid",2),("case_ammo","ammo",5),("bag20","bandage",2)})
                Check(BaseStorage.TryDeposit(l,p,l.Create(key) with {Contents=[l.Create(inside,n)]},false),"seed "+key);
            var vest=l.Create("vest");
            Check(BaseStorage.TryDeposit(l,p,vest,false),"seed vest");
            p.BagItem=l.Create("bag30");p.PackWidth=6;
            p.Prepared.Add(l.Create("bolts",2));p.Prepared.Add(l.Create("aid") with {Col=1});
            UI05Storage.Issue(w,p.Id,l.Create("cloth",2),"Напарник");
            Check(Do(w,p,"storageInsure",vest.Id)==null,"seed policy");
        }
        var first=w.Players.Values.First();
        Check(BaseStorage.TryDeposit(l,first,l.Create("bolts",6),true) &&
            BaseStorage.TryDeposit(l,first,l.Create("plant_pliers"),true),"seed shared");
        UI05Storage.Issue(w,0,l.Create("wire"),"Гараж");
    }
    static void Cases()
    {
        foreach(var (key,inside,x,y,u,v) in new[]{
            ("case_med","aid",2,2,4,4),("case_ammo","ammo",2,2,4,4),("case_value","plant_disk",2,2,4,4),
            ("case_mod","horizon",3,2,6,4),("case_tools","plant_pliers",3,3,6,6),("case_weapon","ks-m",5,3,10,6),
            ("case_mag","standard",2,3,5,5),("case_docs","plant_notebook",2,2,5,4),("case_keys","plant_keys",2,2,6,6)})
        {
            var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
            var pattern=StashCases.For(key)!;
            Check((pattern.Shell.W,pattern.Shell.H,pattern.Width,pattern.Height)==(x,y,u,v) &&
                StashCases.Grant(w,p,pattern)==null,key+" dimensions");
            var shell=p.Stash.Single(i=>i.Key==key);
            var wrong=l.Create("keys");
            var right=l.Create(inside);
            p.Stash.AddRange([wrong,right]);
            Check(Move(w,p,"prepare",shell.Id)!=null && Move(w,p,"transfer",shell.Id)!=null &&
                Move(w,p,"casePut",wrong.Id,shell.Id)!=null && p.Stash.Contains(wrong) &&
                Move(w,p,"casePut",right.Id,shell.Id)==null && !p.Stash.Contains(right) &&
                Move(w,p,"prepare",shell.Id)!=null && Move(w,p,"transfer",shell.Id)!=null &&
                shell.Contents!.Single().Id==right.Id && p.Stash.Contains(shell),key+" category and containment");
        }
    }
    static void Access()
    {
        var w=Fresh();var l=w.Locker!;var a=w.Players["owner"];var b=w.Players["partner"];
        var bolts=l.Create("bolts",6);var tool=l.Create("plant_pliers");
        Check(BaseStorage.TryDeposit(l,a,bolts,true) && BaseStorage.TryDeposit(l,a,tool,true) &&
            !BaseStorage.TryDeposit(l,a,l.Create("vest"),true) && !BaseStorage.TryDeposit(l,a,l.Create("aid"),true),"warehouse categories");
        Check(Do(w,a,"storageReserve",bolts.Id,2)==null && l.Total("bolts")==4 &&
            Do(w,a,"storageRights",b.Id,0)==null && Do(w,b,"storageReserve",bolts.Id)==null &&
            l.Total("bolts")==6 && Move(w,b,"transfer",bolts.Id,box:0)!=null,"release without withdrawal");
        var wire=l.Create("wire");b.Stash.Add(wire);
        Check(Move(w,b,"transfer",wire.Id)!=null && b.Stash.Contains(wire) && Do(w,b,"storageRights",b.Id,15)!=null,"deny deposit and escalation");
        UI05Storage.Issue(w,0,l.Create("wire"),"Гараж");
        Check(Do(w,b,"storageClaim",line:1)!=null && Do(w,a,"storageClaim",line:1)==null &&
            Do(w,b,"storageClaim",line:1)!=null && l.Total("wire")==1,"one common recipient");
        Check(Do(w,a,"storageRights",b.Id,15)==null && Move(w,b,"transfer",wire.Id)==null,"rights restored");
        var aid=l.Create("aid");b.Prepared.Add(aid);
        Check(Do(w,b,"storageLock",aid.Id)==null && Do(w,b,"storageUnload")!=null &&
            Do(w,b,"storageLock",aid.Id)==null && Do(w,b,"storagePin",aid.Id)==null && Do(w,b,"storageUnload")!=null &&
            Do(w,b,"storagePin",aid.Id)==null && Do(w,b,"storageUnload")==null,"position and protection independent");
        Check(Do(w,b,"storageAuto")==null && l.Data05.Automatic.Contains(b.Id),"opt-in distribution");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var back=save.File.Read();
        Check(back.Locker!.Data05.Automatic.Contains(b.Id) && back.Locker.Total("wire")==2,"storage persisted");
    }
    static void Insurance()
    {
        var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
        var vest=l.Create("vest") with {Integrity=80};
        p.Stash.Add(vest);
        var before=p.Wallet;
        Check(Do(w,p,"storageInsure",vest.Id,op:"once")==null &&
            Do(w,p,"storageInsure",vest.Id,op:"once")==null && Do(w,p,"storageInsure",vest.Id)==null &&
            before-p.Wallet==Goods.Worth(vest)/10,"one premium "+(before-p.Wallet));
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();p=w.Players["owner"];l=w.Locker!;
        Check(Do(w,p,"storageInsure",vest.Id,op:"once")==null && before-p.Wallet==Goods.Worth(vest)/10,"retry after reload");
        p.Stash.RemoveAll(i=>i.Id==vest.Id);
        var bag=l.Create("bag20") with {Contents=[vest]};
        w.Maps[900]=new Sector{Id=900,Region=1,Caches=[new Cache{Id=1,Items=[bag]}]};
        UI05Storage.Lost(w,[bag]);
        Check(l.Data05.Pending.ContainsKey(vest.Id) && !l.Returns.ContainsKey(p.Id),"pending before final exit");
        UI05Storage.Close(w);UI05Storage.Close(w);
        Check(l.Returns[p.Id].Single().Id==vest.Id && l.Returns[p.Id].Single().Integrity==80 &&
            bag.Contents!.Count==0 && !l.Data05.Policies.ContainsKey(vest.Id),"nested policy alone, one return");
        var owner=w.Players["partner"];
        var kit=l.Create("bag30");owner.BagItem=kit;owner.PackWidth=6;
        Check(Do(w,owner,"storageInsure")==null && l.Data05.Policies.ContainsKey(kit.Id),"whole kit");
        owner.BagItem=null;owner.PackWidth=4;
        UI05Storage.Lost(w,[kit]);UI05Storage.Returned(w,owner.Id,kit);UI05Storage.Close(w);
        Check(l.Returns[owner.Id].Count==1 && !l.Data05.Policies.ContainsKey(kit.Id),"partner return excludes compensation");
    }
    static void Raid(bool carry)
    {
        var (w,map,a)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        var l=w.Locker!;
        var b=w.Connect("partner",true);w.Enter(b,map);
        var pack=l.Create("bag20") with {Integrity=78};
        a.BagItem=pack;a.Grid!.Width=a.PackWidth=5;
        l.Data05.Policies[pack.Id]=a.Id;
        for(int i=0;i<100;i++)a.Stash.Add(l.Create("metal",8));
        w.Return(a,false,true);
        Check(l.Data05.Pending.ContainsKey(pack.Id) && !l.Returns.ContainsKey(a.Id),"no early compensation after death");
        w.Disconnect(a);
        if(carry)
        {
            var box=map.Caches!.Single(c=>c.Items.Any(i=>i.Id==pack.Id));
            var found=box.Items.Single(i=>i.Id==pack.Id);
            Check(b.Grid!.Insert(found)==1,"prepared pickup from actual lost cache");
            box.Items.Remove(found);box.Revision++;b.Grid.Sync(b);
        }
        w.Return(b,true);
        Check(l.Returns[a.Id].Single().Id==pack.Id && l.Data05.History.Last(h=>h.Id==pack.Id).Status==
            (carry?"Возвращено напарником":"Возвращено по страховке"),"last exit outcome carry="+carry);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();l=w.Locker!;a=w.Players["a"];b=w.Players["partner"];
        Check(Do(w,b,"storageClaim",pack.Id)!=null && Do(w,a,"storageClaim",pack.Id)!=null &&
            l.Returns[a.Id].Single().Integrity==78,"offline owner and full stash after restart");
        a.Stash.RemoveRange(0,20);
        Check(Do(w,a,"storageClaim",pack.Id)==null && Do(w,a,"storageClaim",pack.Id)!=null &&
            a.Stash.Count(i=>i.Id==pack.Id)==1 && l.Returns[a.Id].Count==0,"single claim after freeing room");
    }
    static void PreparedFates()
    {
        var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
        var vehicle=l.Create("bag20");var live=l.Create("bag30");var dead=l.Create("vest") with {Integrity=83};
        foreach(var i in new[]{vehicle,live,dead})l.Data05.Policies[i.Id]=p.Id;
        UI05Storage.Lost(w,[vehicle,live,dead]);
        l.Data05.VehicleCargo.Add(vehicle);
        var npc=Target.At(1,"drone",1,1,100);
        npc.Rival!.Account=new(){Pack=live};
        w.Maps[900]=new Sector{Id=900,Region=1,Targets=[npc],Caches=[new Cache{Id=1,Kind="pack",Items=[dead with {Integrity=35}]}]};
        UI05Storage.Close(w);
        Check(l.Returns[p.Id].Single()==dead && l.Data05.VehicleCargo.Single()==vehicle &&
            npc.Rival.Account.Pack==live && l.Data05.Policies.Count==0 &&
            !l.Data05.History.Any(e=>e.Status.Contains("NPC")),"prepared cargo, surviving NPC and dead NPC cache");
        w.Maps.Remove(900);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        Check(save.File.Read().Locker!.Data05.VehicleCargo.Single()==vehicle,"prepared vehicle cargo survives reload");
    }
    static void Capacity()
    {
        var w=Fresh();var a=w.Players["owner"];var b=w.Players["partner"];var l=w.Locker!;
        w.Balance=1120000;l.StashLevels[b.Id]=10;
        var tool=l.Create("plant_spanner");
        Check(BaseStorage.TryDeposit(l,a,tool,true),"tool accepted");
        foreach(var (level,cells) in new[]{(0,100),(1,200),(2,350),(3,500)})
        {
            if(level!=0)Check(BaseStorage.Apply(w,a,new("expandWarehouse",level))==null,"warehouse upgrade "+level);
            Check(UI05Storage.Rows(l)*10==cells && l.Items.Single().Id==tool.Id && !l.StashLevels.ContainsKey(a.Id) &&
                l.StashLevels[b.Id]==10,"independent warehouse "+cells+" personal 100/300");
        }
        l.Returns[a.Id]=[l.Create("aid")];
        var old=JsonSerializer.SerializeToNode(l)!.AsObject();
        old.Remove("Data05");
        w.Locker=old.Deserialize<Locker>()!;
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();
        Check(w.Locker!.Items.Single().Id==tool.Id && w.Locker.Returns[a.Id].Single().Key=="aid" &&
            w.Locker.StashLevels[b.Id]==10 && w.Locker.Data05.Rights.Count==0,"legacy locker without Data05 round trip");
    }
    static void Orders()
    {
        var w=Fresh();var a=w.Players["owner"];var b=w.Players["partner"];var l=w.Locker!;
        l.Store(l.Create("bolts",2));l.Store(l.Create("nails",5));l.Store(l.Create("cloth"));l.Store(l.Create("tape"));
        var lot=Factions.Catalog.Single(x=>x.Code=="trade.swap-tape");
        Command Exchange()=>new("loot",Rev:b.BagRevision,Text:"obtain",Stock:new(Box:-1,Ver:l.Revision,Slot:lot.Shop,Code:lot.Code));
        var stale=Exchange();
        Check(Do(w,a,"storageRights",b.Id,7)==null && Commands.Apply(w,b,stale)!=null && Commands.Apply(w,b,Exchange())!=null &&
            l.Total("nails")==5 && l.Total("bolts")==2,"stale request and denied trade");
        Check(Do(w,a,"storageRights",b.Id,11)==null && Production.Make(w,b,"pouch")!=null &&
            l.Total("cloth")==1 && Commands.Apply(w,b,Exchange())==null,"separate production and trade rights");
        Check(Do(w,a,"storageRights",b.Id,15)==null,"production enabled");
        for(int i=0;i<100;i++)b.Stash.Add(l.Create("lamp"));
        Check(Production.Make(w,b,"pouch")!=null && l.Total("cloth")==1 && b.Making==null,"reject full batch before spending");
        b.Stash.RemoveAt(0);
        Check(Production.Make(w,b,"pouch")==null && !BaseStorage.TryDeposit(l,b,l.Create("lamp"),false) &&
            l.Data05.Outputs.ContainsKey(b.Id),"protect output capacity");
        w.ShiftTicks=b.Making!.Due;Production.Advance(w);
        Check(b.Stash.Single(i=>i.Key=="pouch")!=null && !l.Data05.Outputs.ContainsKey(b.Id),"reserved output released on delivery");
        b.Stash.RemoveAt(0);
        b.Prepared=[l.Create("bandage"),l.Create("aid") with {Col=1}];
        Check(Do(w,b,"storageUnload")==null && b.Prepared.Single().Key=="aid" &&
            b.Stash.Any(i=>i.Key=="bandage"),"partial unload leaves remainder");
    }
    static void Successes()
    {
        var w=Fresh();var l=w.Locker!;var p=w.Players["owner"];
        var bag=l.Create("bag20");p.BagItem=bag;p.PackWidth=5;
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,w.Rules!.Difficulty);w.Maps.Add(map.Id,map);
        var wallet=p.Wallet;
        for(int trip=0;trip<3;trip++)
        {
            Check(Do(w,p,"storageInsure",bag.Id)==null && Do(w,p,"storageInsure")==null,"kit and context quotes agree");
            w.Enter(p,w.Maps[map.Id]);w.Return(p,true);
            Check(p.Wallet==wallet-Goods.Worth(bag)/10 && l.Data05.Policies.GetValueOrDefault(bag.Id)==p.Id,
                "successful covered outing "+(trip+1));
        }
    }
    static void Placement()
    {
        var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
        var first=l.Create("case_med") with {Contents=[l.Create("aid",2)]};
        var second=l.Create("case_med") with {Contents=[]};
        Check(BaseStorage.TryDeposit(l,p,first,false) && BaseStorage.TryDeposit(l,p,second,false) &&
            Do(w,p,"storagePriority",second.Id)==null && !l.Data05.Automatic.Contains(p.Id),"manual by default");
        var stack=l.Create("aid",2);
        Check(BaseStorage.TryDeposit(l,p,stack,false) && p.Stash.Any(i=>i.Id==stack.Id) &&
            Do(w,p,"storageDistribute",stack.Id)==null &&
            p.Stash.Single(i=>i.Id==first.Id).Contents!.Single().Qty==3 &&
            p.Stash.Single(i=>i.Id==second.Id).Contents!.Single().Qty==1,"compatible stack precedes preferred case");
        var piece=p.Stash.Single(i=>i.Id==second.Id).Contents!.Single();
        Check(Move(w,p,"casePut",piece.Id,first.Id)==null && p.Stash.Single(i=>i.Id==second.Id).Contents!.Count==0,
            "direct case to case");
        string? Area(int x,int priority)=>Commands.Apply(w,p,new("storageArea",Rev:p.BagRevision,Text:"Сырьё",Line:priority,
            Stock:new(Col:x,Row:8,Quantity:2,Other:2,Code:"materials")));
        Check(Area(0,1)==null && Area(7,3)==null && Area(7,4)!=null &&
            BaseStorage.TryDeposit(l,p,l.Create("wire"),false) && p.Stash.Single(i=>i.Key=="wire") is {Col:7,Row:8},
            "higher priority area before main grid");
        var b=w.Players["partner"];
        Check(Do(w,b,"storageArea",1)!=null && l.Data05.Areas[p.Id].Count==2,"private area cannot be released by peer");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var back=save.File.Read();
        Check(back.Locker!.Data05.Priority[p.Id].First()==second.Id && back.Locker.Data05.Areas[p.Id].Count==2 &&
            back.Players["owner"].Stash.Single(i=>i.Key=="wire") is {Col:7,Row:8},"placement survives reload");
    }
    public static void Run()
    {
        Cases();Access();Insurance();Raid(false);Raid(true);PreparedFates();Capacity();Orders();Successes();Placement();
        var w=Fresh();Seed(w);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);var loaded=save.File.Read();
        Check(loaded.Locker!.Data05.Common.Count==1 && loaded.Locker.Data05.Policies.Count==2,"seed round trip");
    }
}

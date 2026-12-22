using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    static void Expect(bool ok,string text)
    {
        if(!ok)throw new Exception(text);
    }
    static (World w,Player a,Player b,Sector m,Cache cache) Begin(string goal="sorting",bool searched=true)
    {
        var w=World.New();
        Yard17.Attach(w,Yard17.East);
        var a=w.Connect("team-a",true);var b=w.Connect("team-b",true);
        var m=w.Maps.Values.Single(s=>s.Goal==goal);
        foreach(var p in new[]{a,b})
        {
            Expect(Commands.Apply(w,p,new("base"))==null,"door");
            Expect(Commands.Apply(w,p,new("deploy",m.Id))==null,"depart");
        }
        var cache=Salvage.Nearby(a,m)!;
        Expect(cache!=null && cache.Items.Any(i=>i.Key=="wire"),"arrival supplies");
        b.X=a.X;b.Y=a.Y;b.Z=a.Z;
        Expect(Salvage.Nearby(b,m)==cache,"same supplies");
        if(searched)InspectAll(w,a,m,cache!);
        return (w,a,b,m,cache!);
    }
    static Command Act(World w,Player p,string verb,int item=0,int other=0,int slot=-1,int col=-1,int row=-1,bool flip=false,int quantity=0)
    {
        var c=p.Zone>0?Salvage.Nearby(p,w.Maps[p.Zone]):null;
        return new("loot",p.Zone,p.BagRevision,verb,Stock:new(item,other,c?.Id??0,p.Zone==0?w.Locker!.Revision:c?.Revision??0,slot,col,row,flip,quantity));
    }
    static Command Private(World w,Player p,string verb,int item)
    {
        var cmd=Act(w,p,verb,item);
        return cmd with {Stock=cmd.Stock! with {Box=-1}};
    }
    static void Ok(World w,Player p,Command cmd)
    {
        if(Commands.Apply(w,p,cmd) is {} problem)throw new Exception(cmd.Text+" "+problem);
        Salvage.CheckWorld(w);
    }
    static void No(World w,Player p,Command cmd)
    {
        string old=JsonSerializer.Serialize(new{p.Career,p.Grid,p.BagRevision,p.Pouch,p.BagItem,p.Stash,p.Prepared,p.Trophy,p.VestItem,p.PackWidth,p.Wallet,w.Balance,w.Locker,boxes=w.Maps.Values.Select(m=>m.Caches)});
        Expect(Commands.Apply(w,p,cmd)!=null,"illegal "+cmd.Text);
        Expect(old==JsonSerializer.Serialize(new{p.Career,p.Grid,p.BagRevision,p.Pouch,p.BagItem,p.Stash,p.Prepared,p.Trophy,p.VestItem,p.PackWidth,p.Wallet,w.Balance,w.Locker,boxes=w.Maps.Values.Select(m=>m.Caches)}),"not atomic "+cmd.Text);
    }
    public static void Packing()
    {
        var b=new Backpack{Width=4};var vault=new Locker();
        for(int row=0;row<4;row++)
            for(int col=0;col<4;col++)
                if(col!=3 || row>1)b.Items.Add(vault.Create("lamp") with {Col=col,Row=row});
        Expect(!b.Fits(new(90,"wire",Col:3)) && b.Insert(vault.Create("wire"))==1 && b.Items.Last().Turned && b.Used==16,"rotated insertion");
        Expect(b.Insert(vault.Create("lamp"))==0,"full");
        b.Items.RemoveAt(0);
        Expect(b.Insert(vault.Create("nails",21))==21 && b.Insert(vault.Create("nails",12))==9 && b.Total("nails")==30,"partial stack");
        b.Items.RemoveAll(i=>i.Col==0 && i.Row==1 || i.Col==1 && i.Row==0 || i.Col==2 && i.Row==3);
        Expect(b.Remaining("wire")==0 && b.Remaining("parcel")==0 && b.Used==13,"fragmented space");
        foreach(int width in new[]{4,5,6})
        {
            b=new Backpack{Width=width};
            Expect(b.Add(vault,"metal",999)==b.Width*b.Height*8,"capacity");
            b.Consume("metal",9);
            Expect(b.Remaining("metal")==9 && b.Items.All(i=>b.Fits(i,i.Id)),"room in partial stack");
        }
    }
    public static void Selection()
    {
        var (w,a,_,m,_)=Begin();
        var bag=a.Grid!;
        bag.Add(w.Locker!,"metal",11);
        bag.Add(w.Locker!,"aid",1);
        bag.Sync(a);
        var first=bag.Items.First(f=>f.Key=="metal");
        var second=bag.Items.Last(f=>f.Key=="metal");
        int kit=bag.Items.First(f=>f.Key=="aid").Id;
        int expected=m.Drops.Count;
        var drop=new Command("drop",m.Id,a.BagRevision,"material",Tile:5,Stock:new(first.Id));
        No(w,a,drop with {Stock=new(second.Id)});
        No(w,a,drop with {Stock=new(kit)});
        Expect(a.Cargo==11 && m.Drops.Count==expected,"invalid stack mutated cargo");
        Ok(w,a,drop);
        Expect(bag.Items.Contains(second) && bag.Items.Single(f=>f.Id==first.Id).Qty==3 && a.Cargo==6,"wrong stack dropped");
        a.Health=30;
        var heal=new Command("heal",m.Id,a.BagRevision,Stock:new(kit));
        No(w,a,heal with {Stock=new(first.Id)});
        No(w,a,heal with {Rev=a.BagRevision-1});
        Ok(w,a,heal);
        for(int i=0;i<120 && a.Action!=null;i++)FieldActions.Step(w,m,a);
        Expect(a.Health>30 && a.Kits==1 && bag.Items.All(f=>f.Id!=kit),"wrong kit used");
        Salvage.CheckWorld(w);
    }
    public static void Contest()
    {
        var (w,a,b,m,box)=Begin();
        var lamp=box.Items.Single(i=>i.Key=="lamp");
        var lost=Act(w,b,"take",lamp.Id);
        Ok(w,a,Act(w,a,"take",lamp.Id));
        No(w,b,lost);
        Expect(a.Grid!.Items.Count(i=>i.Id==lamp.Id)==1 && b.Grid!.Total("lamp")==0,"two owners");
        var wire=box.Items.Single(i=>i.Key=="wire");
        Ok(w,a,Act(w,a,"take",wire.Id));
        No(w,a,Act(w,a,"move",wire.Id,col:int.MaxValue,row:1));
        No(w,a,Act(w,a,"move",wire.Id,col:0,row:0));
        Ok(w,a,Act(w,a,"move",wire.Id,col:4,row:2,flip:true));
        var nails=box.Items.Single(i=>i.Key=="nails");
        Ok(w,a,Act(w,a,"take",nails.Id));
        Ok(w,a,Act(w,a,"split",nails.Id,col:0,row:2,quantity:7));
        int piece=a.Grid.Items.Single(i=>i.Key=="nails" && i.Qty==7).Id;
        Ok(w,a,Act(w,a,"merge",piece,nails.Id));
        Expect(a.Grid.Total("nails")==18,"split+merge");
        Ok(w,a,Act(w,a,"leave",lamp.Id));
        Ok(w,b,Act(w,b,"take",lamp.Id));
        var distant=Act(w,b,"take",box.Items[0].Id);
        b.Y+=6;
        No(w,b,distant);
        b.Y-=6;
        var snapshot=Salvage.Snapshot(w,a,box);
        using var doc=JsonDocument.Parse(snapshot);
        Expect(doc.RootElement.GetProperty("bag").GetArrayLength()==3 && !a.Grid.Items.Any(i=>i.Id==lamp.Id),"private stock");
        w.Return(b,false);
        Expect(w.Locker!.Items.Count==0 && b.Grid==null,"failed outing");
        w.Return(a,true);
        Expect(w.Locker.Items.Count==2 && a.BroughtBack==2 && a.Grid==null,"shelf");
        var recycle=Act(w,a,"recycle",wire.Id,quantity:1);
        Ok(w,a,recycle);
        No(w,b,recycle);
        Expect(w.Balance==4*Rubles.Unit,"single credit");
    }
    public static void Trophy()
    {
        var (w,a,b,m,cache)=Begin("drone");
        var t=m.Targets.First(x=>x.Rival!=null && x.Outfit!.Any(p=>p.Id==7));
        Expect(m.Targets.Select(x=>x.Outfit![0].Kind).Distinct().Count()==3,"individual equipment");
        t.Rival!.Ammo=3;t.Hp=0;
        Salvage.Retire(w,m,t);
        a.X=b.X=t.X;a.Z=b.Z=t.Z;a.Y=b.Y=t.Y-Physics.Eye;
        var found=Salvage.Nearby(a,m)!;
        var gear=found.Items.Single(i=>i.Assembly);
        No(w,a,Act(w,a,"detach",gear.Id,slot:3));
        InspectAll(w,a,m,found);
        int grams=CarryLoad.Weigh(gear);
        Expect(gear.Parts!.SequenceEqual(t.Outfit!) && gear.Loaded==3,"copy actual instance");
        var claimant=Act(w,b,"take",gear.Id);
        No(w,a,Act(w,a,"detach",gear.Id,slot:2));
        var bag=a.Grid!;
        int supplied=bag.Add(w.Locker!,"metal",bag.Remaining("metal"));
        bag.Sync(a);
        No(w,a,Act(w,a,"detach",gear.Id,slot:3));
        bag.Consume("metal",supplied);bag.Sync(a);
        Ok(w,a,Act(w,a,"detach",gear.Id,slot:3));
        No(w,b,claimant);
        var optics=bag.Items.Single(i=>i.Type.Slot==3);
        Expect(optics.Parts!.Select(p=>p.Id).SequenceEqual([3,7]),"child bundled");
        Ok(w,a,Act(w,a,"take",gear.Id));
        Ok(w,a,Act(w,a,"detach",gear.Id,slot:4));
        var mag=bag.Items.Single(i=>i.Type.Slot==4);
        Expect(grams==CarryLoad.Weigh(bag.Items.Single(i=>i.Id==gear.Id))+CarryLoad.Weigh(optics)+CarryLoad.Weigh(mag),"detaching changed total weight");
        Expect(mag.Loaded==3 && bag.Items.Single(i=>i.Id==gear.Id).Loaded==-1,"stored count once");
        Ok(w,b,Act(w,b,"take",found.Items.First(i=>i.Key=="vest").Id));
        w.Return(a,true);w.Return(b,true);
        var store=w.Locker!;
        Expect(store.Items.Count==0 && a.Stash.Select(i=>i.Id).Order().SequenceEqual(new[]{gear.Id,mag.Id,optics.Id}.Order()) &&
            b.Stash.Single().Key=="vest","trophies to their owners");
        No(w,b,Private(w,b,"wear",gear.Id));
        foreach(var item in a.Stash.ToArray())Ok(w,a,Private(w,a,"transfer",item.Id));
        Ok(w,b,Private(w,b,"transfer",b.Stash.Single().Id));
        No(w,a,Act(w,a,"wear",gear.Id));
        Ok(w,a,Act(w,a,"install",gear.Id,mag.Id));
        Ok(w,a,Act(w,a,"install",gear.Id,optics.Id));
        Ok(w,a,Act(w,a,"detach",gear.Id,slot:2));
        var stock=store.Items.First(i=>i.Type.Slot==2);
        No(w,b,Act(w,b,"wear",gear.Id));
        var alt=Armory.Fit(t.Outfit!,w.Research,2,"solid");
        if(alt.Preview!=null && t.Outfit!.First(i=>i.Id==2).Kind!="solid")
        {
            w.Library.Add(new(5,"Проверка","Тест",Armory.FromKeys(alt.Preview)));
            No(w,a,Act(w,a,"plan",gear.Id,5));
        }
        w.Library.Add(new(6,"Восстановить","Тест",t.Outfit!));
        Ok(w,a,Act(w,a,"plan",gear.Id,6));
        Expect(!store.Items.Contains(stock),"charged once");
        var race=Act(w,b,"wear",gear.Id);
        Ok(w,a,Act(w,a,"wear",gear.Id));
        No(w,b,race);
        var vest=store.Items.Single(i=>i.Key=="vest");
        var before=a.MaxShield;
        Ok(w,a,Act(w,a,"wear",vest.Id));
        Expect(a.MaxShield-before==20,"outfit contributes protection");
        Expect(CarryLoad.Of(a).Worn==grams+CarryLoad.Weigh(vest)+CarryLoad.Pack(a.PackWidth)+a.Pack.Count(i=>i.Kind!="core")*220,"worn equipment counted once");
        w.Enter(a,m);
        Expect(a.Ammo==3 && a.Gear.SequenceEqual(t.Outfit!),"carried over");
        w.Return(a,false);
        Ok(w,a,Act(w,a,"returnGear"));
        Ok(w,a,Act(w,a,"returnVest"));
        Expect(store.Items.Count==2 && a.Gear.SequenceEqual(Armory.Starter()),"returned both");
    }
    public static void Save()
    {
        var temp=Directory.CreateTempSubdirectory("sdvig-stock-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"world.json"));
            var (w,a,b,m,bin)=Begin();
            var wire=bin.Items.Single(i=>i.Key=="wire");
            Ok(w,a,Act(w,a,"take",wire.Id));
            Ok(w,a,Act(w,a,"move",wire.Id,col:4,row:1,flip:true));
            a.Grid!.Add(w.Locker!,"parcel",1);a.Grid.Add(w.Locker!,"metal",11);a.Grid.Sync(a);
            w.Disconnect(a);w.Disconnect(b);file.Write(w);
            var oldRev=a.BagRevision;
            w=file.Read();Yard17.Attach(w,Yard17.East);a=w.Connect("team-a",true);
            Expect(a.Zone==m.Id && a.Parcel && a.Cargo==11 && a.BagRevision==oldRev && a.Grid!.Items.Single(i=>i.Id==wire.Id).Turned,"restart");
            var reopened=Salvage.Nearby(a,w.Maps[a.Zone])!;
            Expect(reopened.Hidden==0 && reopened.Visible==4 && a.SearchBox==0,"found items after restart");
            Ok(w,a,new("drop",a.Zone,a.BagRevision,"parcel"));
            Expect(!a.Parcel && a.Grid!.Total("parcel")==0,"parcel");
            Ok(w,a,new("drop",a.Zone,a.BagRevision,"material",Tile:6));
            Expect(a.Cargo==5 && a.Grid!.Total("metal")==5,"material");
            w.Return(a,true);file.Write(w);w=file.Read();
            Expect(w.Locker!.Items.Any(i=>i.Id==wire.Id) && w.Locker.Total("metal")>=5 && w.Balance==0,"after delivery");
            w.Locker.Items.Add(w.Locker.Items[0]);file.Write(w);
            bool invalid=false;
            try{file.Read();}catch(InvalidDataException){invalid=true;}
            Expect(invalid,"cloned instance accepted");
        }
        finally{temp.Delete(true);}
    }
    public static void Import()
    {
        var temp=Directory.CreateTempSubdirectory("sdvig-import-");
        try
        {
            foreach(int seed in new[]{Yard17.East,Yard17.West,0})
            {
                bool oldYard=seed!=0;
                var source=Path.Combine(temp.FullName,"from"+seed+".json");
                var original=oldYard?Yard17.Create(seed):World.New();
                var player=original.Connect("original");
                original.Balance=23*Rubles.Unit;
                if(oldYard)
                {
                    player.Outfit!.Jacket=false;
                    var m=original.Maps[Yard17.Id];
                    player.X=m.StartX+(seed==Yard17.East?-2.9:3.47);
                    player.Z=m.StartZ-17.45;
                    Ok(original,player,new("supply",17));
                }
                else
                {
                    original.Enter(player,original.Maps[3]);
                    player.Parcel=true;player.Cargo=19;player.Kits=2;
                }
                original.Disconnect(player);
                new WorldFile(source,oldYard,oldYard?seed:Yard17.East).Write(original);
                var before=File.ReadAllBytes(source);
                var destination=new WorldFile(Path.Combine(temp.FullName,"copy"+seed+".json"));
                var w=destination.ImportCampaign(source,oldYard?seed:Yard17.East);
                destination.Write(w,false);
                w=destination.Read();
                Expect(w.WorldId==original.WorldId && w.Balance==23*Rubles.Unit && w.Maps.Count==5,"world id and board");
                var returned=w.Connect("original",true);
                Expect(returned.Id==player.Id && returned.Zone==(oldYard?Yard17.HomeId:3),"restored member");
                if(oldYard)
                {
                    Expect(!returned.Outfit!.Jacket && w.Home!.Supplies.Open,"copied wardrobe and case");
                    var supply=w.Home!.Supplies;
                    var claim=new Command("unload",17,supply.Revision);
                    Ok(w,returned,claim);
                    Expect(w.Locker!.Items.Count==supply.Lamps+2 && supply.Emptied,"yard delivery");
                    No(w,returned,claim);
                    No(w,returned,claim with {Rev=supply.Revision});
                    destination.Write(w);
                    Expect(destination.Read().Home!.Supplies.Emptied,"empty service box on restart");
                }
                else Expect(returned.Grid!.Used==8 && returned.Grid.Total("metal")==19 && returned.Grid.Total("aid")==2 && returned.Grid.Total("parcel")==1 && returned.Parcel,"converted browser grid");
                bool refused=false;
                try{destination.ImportCampaign(source,Yard17.East);}catch(InvalidDataException){refused=true;}
                Expect(refused && File.ReadAllBytes(source).SequenceEqual(before),"protect both saves");
            }
        }
        finally{temp.Delete(true);}
    }

    public static void Balance()
    {
        var w=World.New();Yard17.Attach(w,Yard17.West);
        w.Research.UnionWith(["arc","stasis"]);
        var original=Armory.Describe(w.Rack,true);
        foreach(var f in Armory.Options(w).Where(f=>f.Preview!=null))
        {
            var stats=f.Stats!;
            var parts=Armory.FromKeys(f.Preview!);
            Expect(stats.Magazine==GameCatalog.Limit(parts[0].Kind,parts.Single(p=>p.Id==4).Kind),"capacity source");
            Expect(f.Slot==0 || stats.VolleyDamage==original.VolleyDamage,"score source");
            Expect(stats.Armor==original.Armor,"protection source");
            var optic=parts.SingleOrDefault(p=>p.Id==3)?.Kind;
            Expect(stats.FieldOfView==(optic switch {"mini"=>49,"iris"=>44,"horizon"=>25,_=>53}),"view source");
            Expect(stats.ReadyMs>=90,"animation");
        }
    }
}

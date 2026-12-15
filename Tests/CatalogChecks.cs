using Sdvig;

internal static class CatalogChecks
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }

    public static void Run()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
        var p=w.Connect("catalog");
        var locker=w.Locker!;
        var custom=Armory.FromKeys(["ks-m","range","solid","horizon","heavykit","wave","ridge","sync","pine"]);
        Check(Armory.Validate(custom,[])==null,"custom draft fixture");
        var original=custom.Select(part=>part.Kind).ToArray();
        foreach(var model in Armory.Options(w,p).Where(m=>m.Slot==0))
        {
            var fit=Armory.Fit(custom,[],0,model.Key,true);
            string[] expected=model.Key=="ks-m"?original:[model.Key,"fort","wedge","standard","sand"];
            Check(fit.Preview!=null && fit.Preview.SequenceEqual(expected) &&
                Armory.Validate(Armory.FromKeys(fit.Preview),[])==null,"switch preview "+model.Key);
        }
        Check(custom.Select(part=>part.Kind).SequenceEqual(original),"preview changed the source");
        Check(Armory.Fit(custom,[],0,"iris",true).Reason!=null,"invalid platform accepted");
        string[] families=["ammo","ammo2","ammo3","ammo4","ammo5"];
        Check(GameCatalog.Families.SequenceEqual(families),"family list");
        foreach(var (model,pack,index,limit) in new[]{
            ("victoria","standard",0,15),("compact","standard",0,30),("ks-m","standard",1,30),
            ("promyslovik","standard",2,11),("forsa","standard",3,30),("granit","standard",4,20),
            ("rubezh","standard",4,5),("rubezh","slim",4,3),("rubezh","double",4,10),
            ("ks-m","lightkit",3,30),("ks-m","heavykit",4,20),("ks-m","drum",1,60)})
        {
            var parts=Armory.FromKeys([model,"fort","wedge",pack,"sand"]);
            var spec=Armory.Describe(parts,true);
            Check(Armory.Validate(parts,[])==null && spec.Family==families[index] && spec.Magazine==limit,model+"/"+pack);
            foreach(var key in families)
            foreach(var suffix in new[]{"","ap"})
            {
                var item=locker.Create(key+suffix);
                Check(Goods.ByKey.ContainsKey(item.Key) && GameCatalog.Special(item.Key)==(suffix=="ap") &&
                    FieldSupply.Matches(parts,item)==(key==families[index]),model+"/"+item.Key);
            }
            p.Stash.Add(locker.Create(model,parts:parts,loaded:Math.Min(7,limit)) with {Special=2});
        }
        p.Stash.Add(locker.Create("ammo5ap",6));
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();p=w.Connect("catalog");
        Check(p.Stash.Count(i=>i.Assembly && i.Loaded==Math.Min(7,Armory.Describe(i.Parts!,true).Magazine) && i.Special==2)==12 &&
            p.Stash.Single(i=>i.Key=="ammo5ap").Qty==6,"catalog save round trip");
        Check(Commands.Apply(w,p,new("range"))==null,"range entry");
        var plate=w.Maps[-1].Targets.Single(t=>t.Id==2);
        int hp=plate.Hp;
        p.Input(new(Fire:true,Zone:-1));Simulation.Tick(w);
        Check(p.Shots==1 && p.Hits==0 && plate.Hp==hp,"instant range contact");
        p.Input(new(Zone:-1));
        for(int i=0;i<12;i++)Simulation.Tick(w);
        Check(p.Hits==1 && p.LastRangeHits==1 && plate.Hp<hp,"delayed range contact");
        RestoreOldStock();
    }

    static void RestoreOldStock()
    {
        using var save=new CampaignChecks.TestWorld();
        var old=World.New();old.Rules=new();Yard17.Attach(old,Yard17.East);
        var player=old.Connect("owner");
        old.Version=18;
        var locker=old.Locker!;
        var parts=Armory.FromKeys(["rubezh","fort","wedge","standard","coal"]);
        player.Stash.Add(locker.Create("rubezh",parts:parts,loaded:20) with {Special=8});
        var courier=old.Connect("courier");
        old.Enter(courier,old.Maps[2]);
        var bag=courier.Grid!;
        Check(bag.Insert(locker.Create("rubezh",parts:parts,loaded:14))==1,"field fixture");
        while(bag.Insert(locker.Create("lamp"))==1){}
        bag.Sync(courier);
        locker.Items.Add(locker.Create("rubezh",parts:Armory.FromKeys(["rubezh","fort","wedge","double","coal"]),loaded:30));
        save.File.Write(old,false);
        var world=save.File.Read();
        save.File.Write(world);
        var again=save.File.Read();
        var items=again.Connect("owner").Stash;
        Check(items.Single(i=>i.Key=="rubezh") is {Loaded:5,Special:5} &&
            items.Single(i=>i.Key=="ammo5ap").Qty==3 && items.Single(i=>i.Key=="ammo5").Qty==12 &&
            again.Locker!.Items.Single(i=>i.Assembly).Loaded==10 && again.Locker.Total("ammo5")==20 &&
            again.Locker.Next==world.Locker!.Next,"legacy overflow lost or duplicated");
        var field=again.Connect("courier");
        Check(field.Grid!.Items.Single(i=>i.Key=="rubezh").Loaded==5 &&
            again.Maps[field.Zone].Caches!.Single(c=>c.Title=="Запас после обновления").Items.Single() is {Key:"ammo5",Qty:9},
            "field overflow while bag full");
    }
}

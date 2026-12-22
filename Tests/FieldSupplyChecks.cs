using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void SupplyBalance()
    {
        foreach(var key in GameCatalog.Supplies.Select(s=>s.Key).Append("nails"))
            for(int n=2;n<=30;n++)for(int k=1;k<n;k++)
                Expect(Goods.Worth(new(1,key,k))+Goods.Worth(new(2,key,n-k))==Goods.Worth(new(1,key,n)),"split "+key);
        var w=TestShift();w.Rules=new(KeepGear:true);
        var a=w.Connect("active");var other=w.Connect("courier");var v=w.Locker!;
        var example=Salvage.Preview(w,a);
        Expect(example.Total("ammo")==60 && example.Items.Count(i=>i.Key=="ammo")==2,"starter preview");
        foreach(var (key,cap) in new[]{("aid",3),("bandage",5)})
        {
            var grid=new Backpack();
            Expect(grid.Add(v,key,cap+1)==cap+1 && grid.Items.Count==2 && grid.Items[0].Qty==cap,"stack limit "+key);
            grid.Consume(key,id:grid.Items[0].Id);
            Expect(grid.Items[0].Qty==cap-1 && grid.Total(key)==cap,"one unit "+key);
        }
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),86753,w.Rules.Difficulty);
        w.Maps.Add(map.Id,map);
        a.Pouch=v.Create("pouch");
        a.Prepared.Add(v.Create("ammo",7));a.Prepared.Add(v.Create("ammo2",11) with {Col=1});
        w.Enter(a,map);
        var bag=a.Grid!;
        var owned=bag.Items.Single(i=>i.Key=="ammo" && i.Brought);
        var sealedStack=v.Create("ammo",6) with {Owner=other.Id};
        Expect(bag.Insert(sealedStack)==6,"sealed stack");bag.Sync(a);
        Expect(FieldSupply.Available(a)==67 && a.Ammo==12,"starting numbers");
        using(var packet=JsonDocument.Parse(Salvage.Snapshot(w,a,null)))
        {
            var valid=packet.RootElement.GetProperty("equippedLinks").EnumerateArray().Select(i=>i.GetInt32()).ToArray();
            Expect(valid.Length==3 && valid.Contains(owned.Id) && !valid.Contains(sealedStack.Id),"hover stack leak");
        }
        a.Energy=0;
        Simulation.Tick(w);
        Expect(a.Reload>0 && bag.Total("ammo")==67 && a.Ammo==0,"charged too early");
        var temp=Directory.CreateTempSubdirectory("sdvig-stock-rejoin-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"world.json"));
            w.Disconnect(a);file.Write(w,false);w=file.Read();
            a=w.Connect("active");map=w.Maps[a.Zone];bag=a.Grid!;
            for(int i=0;i<120;i++)Simulation.Tick(w);
            Expect(a.Ammo==12 && bag.Total("ammo")==55 && bag.Items.Single(i=>i.Id==owned.Id).Qty==7,"resume or empty loan");
            int spend=42;
            foreach(var stack in bag.Items.Where(i=>i.Issued && i.Key=="ammo").ToArray())
            {
                int n=Math.Min(stack.Qty,spend);
                bag.Consume("ammo",n,stack.Id);spend-=n;
            }
            bag.Secured=owned.Id;
            a.Energy=0;
            for(int i=0;i<100;i++)Simulation.Tick(w);
            Expect(a.Ammo==6 && a.Reload==0 && FieldSupply.Available(a)==0,"partial refill");
            No(w,a,new("reload",a.Zone));
            a.Energy=0;
            for(int i=0;i<60;i++)Simulation.Tick(w);
            Expect(a.Ammo==0 && a.Reload==0 && bag.Total("ammo2")==11 &&
                bag.Items.Single(i=>i.Id==sealedStack.Id).Qty==6,"empty reserve or wrong item");
            bag.Secured=0;Simulation.Tick(w);
            Expect(a.Reload>0,"resume on restock");
            bag.Secured=owned.Id;
            for(int i=0;i<120;i++)Simulation.Tick(w);
            Expect(a.Ammo==0 && a.Reload==0,"moved stack still consumed");
            bag.Secured=0;
            for(int i=0;i<120;i++)Simulation.Tick(w);
            Expect(a.Ammo==7 && bag.Total("ammo")==0,"remaining stock");
            w.Return(a,true);
            var courier=w.Players["courier"];
            Expect(w.Locker!.Returns.TryGetValue(courier.Id,out var waiting) && waiting.Count==1,"sealed delivery count");
            var delivery=waiting![0];
            Expect(a.Prepared.Count==1 && a.Prepared[0].Key=="ammo2" && courier.Stash.Count==0 &&
                delivery.Id==sealedStack.Id && delivery.Key=="ammo" && delivery.Qty==6 && delivery.Owner==0,"ownership after use");
            var gear=Armory.Starter();
            var main=w.Locker!.Create(gear[0].Kind,parts:gear,loaded:2);
            a.Stash.Add(main);Ok(w,a,Private(w,a,"wear",main.Id));w.Enter(a,w.Maps[map.Id]);
            Expect(a.Ammo==2 && FieldSupply.Available(a)==11 && a.Grid!.Total("ammo")==0,"free paid refill");
            Ok(w,a,new("reload",a.Zone));
            for(int i=0;i<120;i++)Simulation.Tick(w);
            Expect(a.MaxAmmo==30 && a.Ammo==13 && FieldSupply.Available(a)==0,"wrong partial count");
            w.Return(a,true);
            Expect(a.Trophy?.Loaded==13 && a.Prepared.Count==0,"wrong return");
            Ok(w,a,new("range"));a.Energy=0;
            for(int i=0;i<120;i++)Simulation.Tick(w);
            Expect(a.Ammo==30 && a.Prepared.Count==0,"range billed");
            Ok(w,a,new("return"));
            Expect(a.Trophy?.Loaded==13,"range topped up personal item");
        }
        finally{temp.Delete(true);}
    }
}

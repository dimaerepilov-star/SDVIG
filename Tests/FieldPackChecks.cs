using Sdvig;

internal static partial class LootChecks
{
    static void FullGridSupplies()
    {
        foreach(int free in Enumerable.Range(0,5))
        {
            var w=TestShift();w.Rules=new();
            var p=w.Connect("packed");var v=w.Locker!;var map=w.Maps[2];
            v.Projects.Add("clinic");
            for(int i=0;i<16-free;i++)
                p.Prepared.Add(v.Create(i==0?"aid":i==1?"bandage":"lamp") with {Col=i%4,Row=i/4});
            int next=v.Next;
            var preview=Salvage.Preview(w,p);
            Expect(next==v.Next && preview.Items.Count(i=>i.Issued)==free,"preview minted or mixed supplies");
            w.Enter(p,map);
            var bag=p.Grid!;
            Expect(bag.Used==16 && p.Kits==(free==0?1:3) &&
                bag.Items.Select(i=>i with {Id=0}).SequenceEqual(preview.Items.Select(i=>i with {Id=0})),
                "departure differs from packed cells");
            if(free!=0)continue;
            Expect(bag.Remaining("aid")==2 && bag.Remaining("aid",true)==0,"personal room counted as issued");
            map.Drops.Add(new(98765,p.X,p.Z,1,Y:p.Y,Kind:"aid",Manual:true));
            Expect(Inventory.Take(w,map,p,98765)==null && p.Kits==2 && !map.Drops.Any(d=>d.Id==98765),
                "full grid rejected compatible pickup");
            var stack=v.Create("bandage",5);
            var box=new Cache{Id=1,Kind="left",X=p.X,Y=p.Y,Z=p.Z,Items=[stack]};
            map.Caches=[box];
            var take=Act(w,p,"take",stack.Id);
            Ok(w,p,take);
            No(w,p,take);
            Expect(bag.Total("bandage")==5 && box.Items.Single()==(stack with {Qty=1}) &&
                bag.Items.All(i=>i.Id!=stack.Id),"partial transfer lost remainder or reused its id");
            var first=bag.Items.Single(i=>i.Key=="bandage");
            bag.Consume(first.Key,id:first.Id);
            Ok(w,p,Act(w,p,"take",stack.Id));
            Expect(bag.Items.Single(i=>i.Id==first.Id).Qty==5 && box.Items.Count==0,"one unit consumed twice");
        }
    }

    public static void FieldBags()
    {
        FullGridSupplies();
        var w=TestShift();w.Rules=new();
        var a=w.Connect("one");var b=w.Connect("two");var v=w.Locker!;
        Expect(a.BagItem==null && a.PackWidth==4 && CarryLoad.Of(a).Limit==14000,"starter");
        No(w,a,Act(w,a,"width",quantity:6));
        var small=v.Create("bag20");var big=v.Create("bag30");v.Store(big);a.Stash.Add(small);
        var also=Act(w,b,"wear",big.Id);
        Ok(w,a,Act(w,a,"wear",big.Id));No(w,b,also);
        Expect(a.BagItem?.Id==big.Id && b.BagItem==null && a.PackWidth==6 && CarryLoad.Of(a).Limit==23000,"race or false capacity");
        for(int i=0;i<21;i++)a.Prepared.Add(v.Create("lamp") with {Col=i%6,Row=i/6});
        No(w,a,Private(w,a,"wear",small.Id));No(w,a,Private(w,a,"returnPack",0));
        Expect(a.BagItem?.Id==big.Id && a.Stash.Contains(small),"non-atomic swap");
        foreach(var item in a.Prepared.Take(18).ToArray())Ok(w,a,Private(w,a,"unpack",item.Id));
        var rest=a.Prepared.ToArray();
        Ok(w,a,Private(w,a,"wear",small.Id));
        Expect(a.Prepared.SequenceEqual(rest) && a.PackWidth==5 && a.Stash.Contains(big) && a.BagItem==small,"swapped grid");
        Ok(w,a,Private(w,a,"returnPack",0));
        Expect(a.PackWidth==4 && a.Stash.Contains(small),"slot cleared");
        Ok(w,a,Private(w,a,"wear",big.Id));
        a.Pouch=v.Create("pouch");var map=w.Maps[2];
        var kept=v.Create("fuse") with {Col=5,Row=4};a.Prepared.Add(kept);
        w.Enter(a,map);a.Grid!.Secured=kept.Id;
        w.Return(a,false,true);Salvage.CheckWorld(w);
        map=w.Maps[map.Id];
        var dropped=a.LastTrip!.LostItems!;
        Expect(a.PackWidth==4 && a.BagItem==null && a.Prepared.Single().Id==kept.Id &&
               dropped.Single(i=>i.Key==big.Key).Qty==1 && map.Caches!.All(c=>c.Kind!="lost"),"lost pack or pouch");
        w.Rules=new(KeepGear:true);
        Ok(w,a,Private(w,a,"wear",small.Id));
        w.Enter(a,map);w.Return(a,false,true);Salvage.CheckWorld(w);
        Expect(a.PackWidth==5 && a.BagItem?.Id==small.Id && a.Prepared.Single().Id==kept.Id,"retained pack");
        var swap=v.Create("bag30");v.Store(swap);
        Ok(w,a,Act(w,a,"wear",swap.Id));
        Expect(a.Stash.Contains(small) && !v.Items.Contains(small),"swapping exposed personal pack");
        Ok(w,a,Private(w,a,"unpack",kept.Id));
        var bulky=Enumerable.Range(0,3).Select(i=>v.Create("bag30") with {Col=2*i}).ToArray();
        a.Prepared.AddRange(bulky);
        var cable=v.Create("wire") with {Row=4};a.Prepared.Add(cable);
        Ok(w,a,Private(w,a,"wear",small.Id));
        var packed=new Backpack{Width=a.PackWidth,Items=a.Prepared};
        Expect(packed.Used==20 && packed.Items.All(i=>packed.Fits(i,i.Id)) &&
            a.Prepared.Select(i=>i.Id).Order().SequenceEqual(bulky.Append(cable).Select(i=>i.Id).Order()),"alternative rotation lost items");
        var equipped=a.BagItem;
        var snapshot=a.Prepared.ToArray();
        No(w,a,Private(w,a,"returnPack",0));
        Expect(equipped?.Id==small.Id && a.BagItem==equipped && a.Prepared.SequenceEqual(snapshot),"failed swap changed cells");
        Salvage.CheckWorld(w);

        var old=TestShift();old.Rules=new();old.Version=15;
        var player=old.Connect("old");player.PackWidth=6;
        var wire=old.Locker!.Create("wire") with {Col=4,Row=4};player.Prepared.Add(wire);
        old.Enter(player,old.Maps[2]);
        var temp=Directory.CreateTempSubdirectory("sdvig-bag-");
        try
        {
            string path=Path.Combine(temp.FullName,"world.json");
            var file=new WorldFile(path);file.Write(old,false);
            var bytes=File.ReadAllBytes(path);
            var migrated=file.Read();file.Write(migrated);var again=file.Read();
            var owner=again.Players["old"];
            Expect(bytes.SequenceEqual(File.ReadAllBytes(path+".v15.bak")) && owner.BagItem?.Key=="bag30" &&
                   owner.BagItem==migrated.Players["old"].BagItem && owner.Grid!.Items.Contains(wire) &&
                   again.Locker!.Next==old.Locker.Next+1,"field migration lost a cell, changed id or granted twice");
        }
        finally{temp.Delete(true);}
    }
}

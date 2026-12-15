using System.Text.Json;
using Sdvig;

internal static partial class LootChecks
{
    static Command BuyDraft(World w,Player p,bool shared)
    {
        using var doc=JsonDocument.Parse(Messages.State(w,p));
        var quote=doc.RootElement.GetProperty("quotes").GetProperty(shared?"shared":"personal");
        int Read(string property)=>quote.GetProperty(property).GetInt32();
        return new("equip",Rev:Read("revision"),Modern:true,Stock:new(Read("sourceId"),Read("bag"),shared?0:-1,Read("ver"),Quantity:Read("cost")));
    }

    public static void RifleCadence()
    {
        var w=TestShift();w.Rules=new();
        var trial=w.Connect("sample");
        var field=w.Connect("field");
        var baseline=Armory.Starter();
        Expect(Armory.Describe(Armory.FromKeys(["ks-m","fort","wedge"])).Delay==295,"changed the archived browser rules");
        Expect(Armory.Describe(baseline,true).Delay==80,"workshop timing");
        Expect(Armory.Describe(Armory.FromKeys(["ks-k","fort","wedge","iris","standard"]),true).Delay==214,
            "other campaign models must retain their own timing");
        Ok(w,trial,new("range",Rev:trial.DraftRevision,Modern:true,Take:true));
        No(w,trial,new("rangeTempo",450));
        var kit=w.Locker!.Create("ks-m",parts:baseline,loaded:11);
        field.Stash.Add(kit);
        Ok(w,field,Private(w,field,"wear",kit.Id));
        field.Prepared.Add(w.Locker.Create("ammo2",11));
        field.Native=true;
        Ok(w,field,new("travel",1));
        No(w,field,new("rangeTempo",450));
        Expect(field.Stats.Delay==80 && trial.Stats.Delay==80 && field.MaxAmmo==30 && field.Ammo==11 &&
            trial.MaxAmmo==30 && trial.Ammo==30,"wrong capacity or free refill");
        var players=new[]{trial,field};
        var ticks=players.ToDictionary(p=>p.Id,p=>new List<int>());
        for(int f=0;f<260;f++)
        {
            foreach(var p in players)p.Input(new(Fire:true,Zone:p.Zone));
            Simulation.Tick(w);
            foreach(var p in players)if(p.Shots>ticks[p.Id].Count)ticks[p.Id].Add(f);
            w.Beams.Clear();
        }
        foreach(var p in players)
        {
            int[] actual=ticks[p.Id].ToArray();
            int count=p==field?11:30;
            int[] expected=Enumerable.Range(0,count).Select(i=>(12*i+4)/5).ToArray();
            Expect(actual.Take(count).SequenceEqual(expected),"first cycle / "+string.Join(",",actual));
            int[] next=actual.Skip(count).Take(count).ToArray();
            Expect(next.Length==count && next.Select(f=>f-next[0]).SequenceEqual(expected),
                "repeat cycle / "+string.Join(",",actual));
        }
        Expect(field.Shots==22 && field.Ammo==0 && FieldSupply.Available(field)==0,"supply limit");
        Ok(w,trial,new("return"));
        Expect(trial.Demo==null && trial.Stats.Delay==252,"loan timing after trial");
        var legacy=TestShift();var owner=legacy.Connect("legacy");
        Ok(legacy,owner,new("range"));Expect(owner.Stats.Delay==80,"old campaign timing");
    }

    public static void Drawing()
    {
        var w=TestShift();w.Rules=new();
        var a=w.Connect("a");var b=w.Connect("b");var l=w.Locker!;
        Expect(LoadoutDraft.Issued(a.Gear) && a.Trophy==null && a.Stash.Count==0,"free loan");
        var common=w.Rack.ToArray();
        Ok(w,a,new("fit",0,a.DraftRevision,"ks-k",Modern:true));
        Expect(a.Draft![0].Kind=="ks-k" && b.Draft!.SequenceEqual(common) && w.Rack.SequenceEqual(common),"not private");
        Expect(a.Draft.SequenceEqual(Armory.FromKeys(["ks-k","fort","wedge","standard","sand"])),"inherited modules");
        Ok(w,a,new("fit",3,a.DraftRevision,"iris",Modern:true));
        Ok(w,a,new("save",Rev:a.DraftRevision,Text:"Один",Modern:true));
        Ok(w,b,new("load",w.Library.Single().Id,b.DraftRevision,Modern:true));
        Expect(a.Draft.SequenceEqual(b.Draft!),"published plan");
        No(w,b,new("equip",Rev:b.DraftRevision,Modern:true));
        No(w,b,new("deploy",2,Rev:b.DraftRevision,Modern:true,Take:true));
        var piece=l.Create("iris") with {Integrity=65,Ceiling=87};
        l.Store(piece);
        var foreign=l.Create("wedge") with {Platform="ks-m"};
        var quote=BuyDraft(w,a,false).Stock!.Quantity;
        a.Stash.Add(foreign);
        Expect(BuyDraft(w,a,false).Stock!.Quantity==quote,"incompatible module discounted");
        a.Stash.Remove(foreign);
        var own=l.Create("wedge") with {Platform="ks-k"};a.Stash.Add(own);
        var bid=BuyDraft(w,a,true);var opposition=BuyDraft(w,b,true);
        int price=bid.Stock!.Quantity;
        Expect(price>0 && price<BuyDraft(w,a,false).Stock!.Quantity,"shared discount");
        a.Wallet=price-1;
        No(w,a,bid);
        Expect(a.Stash.Contains(own) && l.Items.Contains(piece) && a.Wallet==price-1,"partial deduction");
        a.Wallet++;b.Wallet=5000000;
        using var shown=JsonDocument.Parse(Messages.State(w,a));
        var before=shown.RootElement.GetProperty("quotes").GetProperty("shared");
        Ok(w,a,bid);No(w,b,opposition);No(w,a,bid);
        var confirmed=Salvage.Preview(w,a);
        Expect(before.GetProperty("used").GetInt32()==confirmed.Used &&
            before.GetProperty("weight").GetInt32()==CarryLoad.Of(a,confirmed).Total,"preview included retired loan");
        Expect(a.Wallet==0 && a.Stash.Count==0 && !l.Items.Contains(piece) && b.Wallet==5000000,"double spend");
        int id=a.Trophy!.Id;
        Expect(a.Trophy.Stored?.Length==2 && a.Trophy.Integrity==65,"condition or identity reset");
        Ok(w,a,new("fit",0,a.DraftRevision,"ks-m",Modern:true));
        Expect(a.Draft!.All(part=>!Armory.Slots[part.Id].Optional) &&
            a.Gear.Any(part=>part.Kind=="iris") && w.Library.Single().Parts.SequenceEqual(b.Draft!) &&
            a.Wallet==0 && a.Stash.Count==0,"draft reset affected the owned kit, plan or wallet");
        Ok(w,a,new("range",Rev:a.DraftRevision,Modern:true,Take:true));
        Expect(a.Zone==-1 && a.Display[0].Kind=="ks-m" && a.Trophy.Id==id && a.Gear[0].Kind=="ks-k","temporary loadout");
        No(w,a,new("deploy",2));w.Disconnect(a);
        Expect(a.Zone==0 && a.Demo==null && a.Trophy.Id==id && a.Display==a.Gear,"disconnected sample survived");
        a=w.Connect("a");
        Ok(w,a,new("range",Rev:a.DraftRevision,Modern:true,Take:true));
        Ok(w,a,new("return"));
        Expect(a.Trophy!.Id==id && a.Demo==null && a.Stash.Count==0,"sample leaked");
        Ok(w,a,Private(w,a,"returnGear",0));
        Expect(LoadoutDraft.Issued(a.Gear) && a.Trophy==null && a.Stash.Single().Id==id,"stored return");
        var detach=Private(w,a,"detach",id);
        var stored=a.Stash.Single();
        Expect(Components.Separate(stored,[stored.Parts!.Single(t=>t.Id==2)],l.Next).Platform=="ks-k",
            "dedicated module lost its platform");
        var cross=l.Create("loop") with {Platform="ks-m"};
        a.Stash.Add(cross);
        var wrong=Private(w,a,"install",id);
        No(w,a,wrong with {Stock=wrong.Stock! with {Other=cross.Id}});
        Expect(a.Stash.Contains(cross) && a.Stash.Contains(stored),"incompatible installation mutated inventory");
        a.Stash.Remove(cross);
        Ok(w,a,detach with {Stock=detach.Stock! with {Slot=3}});
        Expect(a.Stash.Single(i=>i.Id==piece.Id).Integrity==65 && a.Stash.Single(i=>i.Id==piece.Id).Ceiling==87,"changed identity");
        Salvage.CheckWorld(w);
        var install=Private(w,a,"install",id);
        Ok(w,a,install with {Stock=install.Stock! with {Other=piece.Id}});
        Salvage.CheckWorld(w);
        var old=TestShift();old.Rules=new();old.Version=14;
        var player=old.Connect("pre");player.Gear=Armory.Starter();player.Draft=null;
        var twin=old.Connect("under");twin.Draft=null;twin.Gear=Armory.Starter();twin.PersonalKit=common;
        twin.Trophy=old.Locker!.Create("ks-m",parts:twin.Gear,loaded:4);
        var temp=Directory.CreateTempSubdirectory("sdvig-personal-");
        try
        {
            string path=Path.Combine(temp.FullName,"world.json");
            var file=new WorldFile(path);
            file.Write(old,false);
            var bytes=File.ReadAllBytes(path);
            var imported=file.Read();file.Write(imported);
            Expect(bytes.SequenceEqual(File.ReadAllBytes(path+".v14.bak")),"no backup");
            var again=file.Read();
            Expect(again.Players["pre"].Trophy?.Source=="Перенос" && again.Players["pre"].Stash.Count==0 &&
                again.Players["under"].Stash.Single().Source=="Перенос" && again.Players["under"].Trophy?.Id==twin.Trophy.Id &&
                again.Players["under"].Trophy?.Loaded==4,
                "lost or duplicated personal gear");
        }
        finally{temp.Delete(true);}
    }
}

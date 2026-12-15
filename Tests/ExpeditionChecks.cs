using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    static (World w,Player a,Player b,Sector m) AtBase()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);
        var a=w.Connect("owner");var b=w.Connect("carrier");
        a.Native=b.Native=true;
        return (w,a,b,w.Maps[3]);
    }

    public static void Preparation()
    {
        var (w,a,b,m)=AtBase();
        var shelf=w.Locker!;
        var pass=shelf.Create("pass");var wire=shelf.Create("wire");
        shelf.Store(pass);shelf.Store(wire);
        var stale=Act(w,b,"transfer",pass.Id);
        Ok(w,a,Act(w,a,"transfer",pass.Id));
        No(w,b,stale);
        No(w,b,Private(w,b,"transfer",pass.Id));
        No(w,b,Private(w,b,"prepare",pass.Id));
        No(w,b,Act(w,b,"prepare",pass.Id));
        var invalid=Private(w,b,"transfer",pass.Id);
        No(w,b,invalid with {Stock=invalid.Stock! with {Box=a.Id}});
        JsonElement Packet(Player p)=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,p,null));
        Expect(Packet(a).GetProperty("personal").GetArrayLength()==1 &&
            Packet(b).GetProperty("personal").GetArrayLength()==0,"private storage leak");
        var oldPersonal=Private(w,a,"prepare",pass.Id);
        Ok(w,a,oldPersonal);
        No(w,a,oldPersonal);
        Ok(w,a,Act(w,a,"prepare",wire.Id));
        No(w,a,Act(w,a,"arrange",wire.Id,col:0,row:0));
        var move=Act(w,a,"arrange",wire.Id,col:4,row:2,flip:true);
        Ok(w,a,move);
        No(w,a,move);
        Expect(Packet(b).GetProperty("bag").GetArrayLength()==1 &&
            Packet(b).GetProperty("bag")[0].GetProperty("issued").GetBoolean(),"staged items leaked");
        Ok(w,a,Act(w,a,"width",quantity:4));
        Ok(w,a,Private(w,a,"unpack",wire.Id));
        Expect(a.Prepared.Single().Id==pass.Id && a.Stash.Single().Id==wire.Id,"unpack to stash");
        Ok(w,a,Private(w,a,"transfer",wire.Id));
        Ok(w,b,Act(w,b,"prepare",wire.Id));
        w.Enter(a,w.Maps[-1]);w.Return(a,false);
        Expect(a.Prepared.Single().Id==pass.Id && a.Grid==null,"range ate reserved goods");
        a.Wallet=25*Rubles.Unit;
        Ok(w,a,Order(shelf,"aid",true));
        var aid=a.Stash.Single(i=>i.Key=="aid");
        Ok(w,a,Private(w,a,"prepare",aid.Id));
        var preview=Packet(a);
        var temp=Directory.CreateTempSubdirectory("sdvig-ready-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"ready.json"));
            file.Write(w);
            w=file.Read();Yard17.Attach(w,Yard17.East);
            a=w.Connect("owner");b=w.Connect("carrier");m=w.Maps[m.Id];
            Expect(a.Prepared.Count==2 && b.Prepared.Single().Id==wire.Id,"prepared save");
            Ok(w,a,new("deploy",m.Id));
            var bag=a.Grid!;
            Expect(a.Prepared.Count==0 && bag.Items.Count==3 && a.Kits==2 &&
                CarryLoad.Of(a).Total==preview.GetProperty("load").GetProperty("total").GetInt32(),"weight on departure");
            foreach(var i in bag.Items.Where(i=>!i.Issued))
                Expect(preview.GetProperty("bag").EnumerateArray().Any(j=>j.GetProperty("id").GetInt32()==i.Id &&
                    j.GetProperty("col").GetInt32()==i.Col && j.GetProperty("row").GetInt32()==i.Row),"packed layout changed");
            var free=bag.Items.Single(i=>i.Issued);
            Ok(w,a,new("drop",m.Id,a.BagRevision,"aid",Stock:new(free.Id)));
            var drop=m.Drops.Single(d=>d.Manual);
            Ok(w,a,new("interact",m.Id,Text:"take",Tile:drop.Id));
            Expect(bag.Items.Count(i=>i.Issued)==1,"free kit became permanent");
            w.Return(a,true);
            Expect(a.Stash.Count==2 && a.Stash.Any(i=>i.Id==aid.Id) && !a.Stash.Any(i=>i.Issued) &&
                w.Locker!.Items.Count==0,"issuance abuse");
            b.Stash.Add(a.Stash[0]);
            file.Write(w);
            try{file.Read();throw new Exception("duplicate across private stashes accepted");}
            catch(InvalidDataException){}
        }
        finally{temp.Delete(true);}
    }

    public static void AidPriority()
    {
        var (w,a,_,m)=AtBase();
        w.Locker!.Projects.Add("clinic");
        Ok(w,a,new("deploy",m.Id));
        var bag=a.Grid!;
        Expect(a.Kits==2 && bag.Items.All(i=>i.Issued),"clinic issue");
        bag.Add(w.Locker!,"aid",2);bag.Sync(a);
        int selected=bag.Items.Last().Id;
        a.Health=25;
        Ok(w,a,new("heal",m.Id));
        Ok(w,a,new("cancel",m.Id));
        Expect(a.Kits==4 && bag.Items.Count==2,"cancel took a supply");
        Ok(w,a,new("heal",m.Id));
        for(int n=0;n<50;n++)FieldActions.Step(w,m,a);
        Expect(a.Health==70 && a.Kits==3 && bag.Items.Count(i=>i.Issued)==1 &&
            bag.Items.Any(i=>i.Id==selected),"quick heal spent permanent supply first");
        Ok(w,a,new("heal",m.Id,a.BagRevision,Stock:new(selected)));
        for(int n=0;n<50;n++)FieldActions.Step(w,m,a);
        Expect(a.Health==100 && a.Kits==2 && bag.Items.Count(i=>i.Issued)==1 &&
            bag.Items.Single(i=>i.Id==selected).Qty==1,"selected item ignored");
        w.Return(a,true);
        Expect(a.Stash.Single().Key=="aid" && !a.Stash[0].Issued && w.Locker.Items.Count==0,"leftover supplies");
        Salvage.CheckWorld(w);
    }

    public static void Recovery()
    {
        var (w,a,b,m)=AtBase();
        var shelf=w.Locker!;
        var starter=Armory.Starter();
        var kit=shelf.Create(starter[0].Kind,parts:starter,loaded:3);
        var vest=shelf.Create("vest");var pouch=shelf.Create("pouch");
        foreach(var item in new[]{kit,vest,pouch}){shelf.Store(item);Ok(w,a,Act(w,a,"wear",item.Id));}
        Ok(w,b,Act(w,b,"width",quantity:6));
        Ok(w,a,new("deploy",m.Id));Ok(w,b,new("deploy",m.Id));
        b.X=a.X;b.Y=a.Y;b.Z=a.Z;
        var bag=a.Grid!;
        bag.Add(shelf,"nails",9);bag.Add(shelf,"relayUnit",1);bag.Add(shelf,"pass",1);bag.Add(shelf,"aid",1);bag.Sync(a);
        var rare=bag.Items.Single(i=>i.Key=="relayUnit");
        Ok(w,a,Act(w,a,"secure",rare.Id));
        FieldActions.Impact(w,m,a,1000);
        Expect(a.Down && a.Trophy==kit && m.Caches!.All(c=>c.Kind!="lost"),"premature loss");
        Ok(w,b,new("interact",m.Id,Text:"help",Tile:a.Id));
        for(int i=0;i<80;i++)FieldActions.Step(w,m,b);
        Expect(!a.Down && a.Grid==bag && a.VestItem==vest,"rescue changed inventory");
        FieldActions.Impact(w,m,a,1000);
        for(int i=0;i<725;i++)FieldActions.Step(w,m,a);
        Expect(a.Zone==0 && a.Pouch==null && a.VestItem==null && a.Trophy==null && a.PersonalKit==null &&
            a.LastTrip!.LostItems!.Length==5 && shelf.Items.Single().Id==rare.Id,"worn or protected items");
        var fallen=Salvage.Nearby(b,m)!;
        Expect(fallen.Kind=="lost" && fallen.Items.Count==5 && fallen.Items.All(i=>i.Owner==a.Id && !i.Issued)
            && fallen.Items.Single(i=>i.Id==kit.Id).Loaded==3,"death cache");
        w.Disconnect(a);
        var nails=fallen.Items.Single(i=>i.Key=="nails");
        b.Grid!.Add(shelf,"nails",2);b.Grid.Sync(b);
        int mine=b.Grid.Items.Single(i=>i.Key=="nails").Id;
        No(w,b,Act(w,b,"detach",kit.Id,slot:4));
        Ok(w,b,Act(w,b,"takeAll"));
        Expect(b.Grid.Items.Count(i=>i.Key=="nails")==2 && b.Grid.Total("nails")==2 &&
            b.Grid.Total("pass")==0 && b.Kits==1,"sealed items merged or usable");
        JsonElement Markers()=>JsonSerializer.Deserialize<JsonElement>(Messages.State(w,b))
            .GetProperty("missions").EnumerateArray().Single(entry=>entry.GetProperty("id").GetInt32()==m.Id).GetProperty("lost");
        Expect(Markers().GetArrayLength()==0,"marker left behind after pickup");
        // Dropping a sealed item next to a regular container must retain the owner
        // and allow the same cache id to be re-used at its new position.
        var ordinary=Salvage.Nearby(b,m)!;
        Expect(ordinary.Kind=="case","no ordinary container near spawn");
        b.X=ordinary.X;b.Y=ordinary.Y;b.Z=ordinary.Z;
        Ok(w,b,Act(w,b,"leave",nails.Id));
        var markers=Markers();
        Expect(markers.GetArrayLength()==1 && markers[0].GetProperty("name").GetString()!.Contains(a.Name) &&
            markers[0].GetProperty("id").GetInt32()==fallen.Id && markers[0].GetProperty("x").GetDouble()==b.X &&
            markers[0].GetProperty("z").GetDouble()==b.Z && Salvage.Nearby(b,m)==fallen &&
            fallen.Items.Single().Owner==a.Id && ordinary.Items.All(item=>item.Owner==0),"relocated marker or ownership");
        Ok(w,b,Act(w,b,"take",nails.Id));
        Expect(Markers().GetArrayLength()==0 && b.Grid.Items.Single(item=>item.Id==nails.Id).Owner==a.Id &&
            Salvage.Nearby(b,m)==ordinary,"second pickup or regular cache access");
        No(w,b,Act(w,b,"merge",mine,nails.Id));
        No(w,b,Act(w,b,"split",nails.Id,col:4,row:4,quantity:2));
        No(w,b,Act(w,b,"secure",nails.Id));
        b.Health=20;
        No(w,b,new("heal",m.Id,b.BagRevision,Stock:new(b.Grid.Items.Single(i=>i.Key=="aid" && i.Owner!=0).Id)));
        b.X=Outing.Lift.X;b.Y=Outing.Lift.Y;b.Z=Outing.Lift.Z;
        No(w,b,new("extract",m.Id));
        FieldActions.Impact(w,m,b,1000);
        Ok(w,b,new("extract",m.Id));
        var c=w.Connect("rescuer");Ok(w,c,Act(w,c,"width",quantity:6));
        Ok(w,c,new("deploy",m.Id));
        c.X=Outing.Lift.X;c.Y=Outing.Lift.Y;c.Z=Outing.Lift.Z;
        Ok(w,c,Act(w,c,"takeAll"));
        Expect(c.Grid!.Items.Count(i=>i.Owner==a.Id)==5 && c.Grid.Items.Count(i=>i.Owner==b.Id)==1,"changed owner on second death");
        var temp=Directory.CreateTempSubdirectory("sdvig-return-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"recovery.json"));
            file.Write(w);w=file.Read();Yard17.Attach(w,Yard17.East);
            c=w.Connect("rescuer");m=w.Maps[c.Zone];
            c.X=m.StartX;c.Y=0;c.Z=m.StartZ;
            Ok(w,c,new("extract",m.Id));
            for(int i=0;i<92;i++)FieldActions.Step(w,m,c);
            Expect(c.Zone==0 && c.LastTrip!.Returned!.Sum(i=>i.Qty)==15 && c.Stash.Count==0 &&
                w.Players["owner"].Stash.Count==5 && w.Players["carrier"].Stash.Single().Id==mine &&
                w.Locker!.Items.Single().Id==rare.Id,"offline delivery");
            file.Write(w);
            var after=file.Read();
            var owner=after.Players["owner"];
            Expect(owner.Stash.All(i=>i.Owner==0) && owner.Stash.Single(i=>i.Id==kit.Id).Loaded==3 &&
                owner.Stash.Single(i=>i.Key=="nails").Qty==9,"restart after recovery");
            Salvage.CheckWorld(after);
        }
        finally{temp.Delete(true);}
    }

    public static void Lift()
    {
        var (w,a,b,m)=AtBase();
        w.Balance=32*Rubles.Unit;a.Wallet=3*Rubles.Unit;
        var locker=w.Locker!;
        Ok(w,a,Order(locker,"pass",true));
        var pass=a.Stash.Single(i=>i.Key=="pass");
        Ok(w,a,Private(w,a,"prepare",pass.Id));
        Ok(w,a,new("deploy",m.Id));
        Ok(w,b,new("deploy",m.Id));
        foreach(var p in new[]{a,b}){p.X=Outing.Lift.X;p.Z=Outing.Lift.Z;p.Y=Outing.Lift.Y;}
        var go=new Command("extract",m.Id);
        No(w,b,go);
        Ok(w,a,go);
        a.Z+=2.5;FieldActions.Step(w,m,a);
        Expect(a.Action==null && a.Grid!.Total("pass")==1,"cancelled trip consumed a pass");
        a.Z-=2.5;Ok(w,a,go);
        for(int i=0;i<44;i++)FieldActions.Step(w,m,a);
        Expect(a.Zone==m.Id,"lift too early");
        FieldActions.Step(w,m,a);
        Expect(a.Zone==0 && a.LastTrip!.Exit==Outing.Lift.Name && !a.Stash.Any() && !locker.Items.Any(),"pass not charged");
        No(w,a,Order(locker,"bearing",true));
        No(w,a,Order(locker,"relayUnit",true));
        Ok(w,a,Order(locker,"lift") with {Text="track"});
        Expect(Production.Shopping(w)!.Needs.Any(i=>i.Key=="bearing"),"missing rare part request");
        foreach(string key in new[]{"bearing","relayUnit","fasteners"})
        {
            var box=m.Caches!.First(c=>c.Kind=="case" && c.Items.Any(i=>i.Key==key));
            var next=box.Items.Single(i=>i.Key==key);
            b.X=box.X;b.Y=box.Y;b.Z=box.Z;
            InspectAll(w,b,m,box);Ok(w,b,Act(w,b,"take",next.Id));
        }
        b.X=m.StartX;b.Z=m.StartZ;b.Y=0;
        Ok(w,b,go);
        for(int i=0;i<90;i++)FieldActions.Step(w,m,b);
        var project=Order(locker,"lift");
        Ok(w,a,project);No(w,b,project);
        Expect(w.Balance==22*Rubles.Unit && a.Wallet==0 && locker.Projects.Contains("lift") && locker.Items.Count==0 && Production.Shopping(w)==null,
            "upgrade did not spend recovered stock exactly once");
        Ok(w,b,new("deploy",m.Id));
        b.X=Outing.Lift.X;b.Z=Outing.Lift.Z;
        No(w,b,go);
        b.Y=Outing.Lift.Y;Ok(w,b,go);
        for(int i=0;i<45;i++)FieldActions.Step(w,m,b);
        Expect(b.Zone==0 && b.LastTrip!.Exit==Outing.Lift.Name,"upgrade not shared");
    }
}

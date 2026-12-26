using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sdvig.Tests;

public static class UI04Inventory
{
    static void Check(bool success,string detail)
    {
        if(!success)throw new InvalidOperationException(detail);
        Console.WriteLine($"PASS {detail}");
    }
    public static void Run()
    {
        LegacyLoad();
        StarterExchange();
        PartnerCare();
        var world=World.New();Yard17.Attach(world,Yard17.East);world.Rules=new();
        var p=world.Connect("inventory");var other=world.Connect("partner");
        var locker=world.Locker!;
        var map=world.Maps[2];
        string? Send(string verb,Transfer transfer)=>Commands.Apply(world,p,new("loot",p.Zone,p.BagRevision,verb,Stock:transfer));
        JsonElement Packet(Player who)=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(world,who,null));
        void Finish()
        {
            for(int i=0;i<240 && p.Action!=null;i++)FieldActions.Step(world,map,p);
            if(p.Action!=null)throw new InvalidOperationException("Action timeout");
        }
        var jacket=p.Carriers.First();
        other.Carriers.Clear();other.ReceivedClothes=false;
        int nextBefore=locker.Next;
        world.Connect("partner");world.Connect("partner");
        Check(other.Carriers.Count==3 && locker.Next==nextBefore+3,"legacy profile receives carriers once across reconnects");
        var foreign=locker.Create("bandage");
        other.Carriers[0]=other.Carriers[0] with {Contents=[foreign]};
        Check(Send("bind",new(foreign.Id,Slot:0))!=null && Send("unnest",new(foreign.Id,other.Carriers[0].Id))!=null &&
            Send("study",new(foreign.Id))!=null && other.Carriers[0].Contents!.Single()==foreign,"foreign children reject binding, removal and study");
        var supplies=Enumerable.Range(0,8).Select(i=>locker.Create("aid",2) with {Col=i%4,Row=i/4}).ToList();
        p.Prepared.AddRange(supplies);
        foreach(var supply in supplies)
        {
            int index=supplies.IndexOf(supply);
            if(Send("nest",new(supply.Id,jacket.Id))!=null || Send("bind",new(supply.Id,Slot:index))!=null)
                throw new InvalidOperationException("Bind failed");
        }
        Check(Packet(p).GetProperty("slots").GetArrayLength()==17 && p.Quick.SequenceEqual(supplies.Select(s=>s.Id)),"17 slots and 8 real supplies");
        Check(Send("carrier",new(jacket.Id))==null && p.Quick.All(i=>i==0) && p.Prepared.Single().Contents!.Count==8,"remove jacket retains items and clears all bindings");
        Check(Send("carrier",new(jacket.Id))==null && Send("bind",new(supplies[0].Id,Slot:0))==null,"restore carrier");
        var hood=locker.Create("hood") with {Wet=15,Dirt=8,Integrity=70};
        var glasses=locker.Create("eyes") with {Col=1};
        p.Prepared.AddRange([hood,glasses]);
        Check(Send("carrier",new(hood.Id))==null && Send("carrier",new(glasses.Id))!=null &&
            p.Prepared.Contains(glasses) && p.Carriers.Contains(hood),"incompatible clothing layers rejected without moving either item");
        Check(!Salvage.FitsPouch(glasses) && !Salvage.FitsPouch(hood) && Salvage.FitsPouch(new(0,"lamp")),"protected pouch excludes clothing");
        p.Prepared.Clear();
        var unknown=locker.Create("relayUnit");locker.Items.Add(unknown);
        JsonElement Visible(Player q)=>Packet(q).GetProperty("items").EnumerateArray().Single(i=>i.GetProperty("id").GetInt32()==unknown.Id);
        Check(!Visible(p).TryGetProperty("price",out _) && Send("study",new(unknown.Id))==null &&
            Visible(p).GetProperty("known").GetBoolean() && !Visible(other).GetProperty("known").GetBoolean(),"private study and redacted price");
        var stack=locker.Create("bolts",11);p.Prepared.Add(stack);
        Check(Send("split",new(stack.Id,Quantity:4))==null && p.Prepared.Sum(i=>i.Qty)==11,"split");
        Check(Send("merge",new(p.Prepared.Last().Id,stack.Id))==null && p.Prepared.Single().Qty==11,"merge");
        Check(Send("pin",new(stack.Id))==null && Send("sortPreview",new(Code:"size,mass"))==null && p.Prepared.Single()==stack &&
            Send("sortApply",new())==null && p.Prepared.Single()==stack,"pinned sort preview and apply");
        Check(Send("sortPreview",new(Ver:locker.Revision))==null,"forecast against locker revision");
        locker.Revision++;
        Check(Send("sortApply",new())!=null && p.Prepared.Single()==stack,"stale forecast rejected");
        Check(Send("reserve",new(Col:0,Row:0,Quantity:2,Slot:1,Code:"medical"))==null &&
            Send("reserve",new(Col:1,Row:0,Code:"ammo"))!=null && Send("reserve",new(Col:3,Row:3,Quantity:2,Code:"locked"))!=null,
            "reserve bounds and overlap");
        Check(Send("pin",new(stack.Id))==null && Send("sortPreview",new())==null && Send("sortApply",new())==null &&
            p.Prepared.Single().Col==2,"automatic placement respects reserved cells");
        Check(Send("reserve",new(Col:0,Row:0,Code:"clear"))==null,"remove reservation");
        Check(Send("reserve",new(Col:3,Row:3,Code:"medical"))==null,"retain medical reservation");
        p.Prepared.Clear();
        var first=locker.Create("bag20");var second=locker.Create("bag16") with {Col=2};
        p.Prepared.AddRange([first,second]);
        Check(Send("nest",new(first.Id,first.Id))!=null && Send("nest",new(first.Id,second.Id))!=null &&
            p.Prepared.SequenceEqual([first,second]),"no cycles or third pack");
        p.Prepared.Clear();
        var old=locker.Create("bag30");p.BagItem=old;p.PackWidth=6;
        for(int i=0;i<30;i++)p.Prepared.Add(locker.Create("lamp") with {Col=i%6,Row=i/6});
        world.Enter(p,map);
        var belt=p.Carriers.Single(c=>c.Key=="belt");
        int moving=supplies[7].Id;
        Check(Send("nest",new(moving,belt.Id,Col:0,Row:0))==null && p.Action!=null,"cross-carrier move takes time");
        Finish();
        Check(Send("nest",new(moving,belt.Id,Col:3,Row:1))==null && p.Action==null &&
            p.Carriers.Single(c=>c.Id==belt.Id).Contents!.Single() is {Col:3,Row:1},"same pocket moves immediately to requested cell");
        Check(Send("nest",new(moving,belt.Id,Col:4,Row:0))!=null &&
            p.Carriers.Single(c=>c.Id==belt.Id).Contents!.Single().Col==3,"invalid pocket move is atomic");
        Check(Send("nest",new(moving,jacket.Id,Col:3,Row:1))==null,"return to jacket");
        Finish();
        p.Body!.Zones[3]=30;
        var preview=Packet(p).GetProperty("treatments").EnumerateArray().Single(t=>t.GetProperty("item").GetInt32()==supplies[0].Id);
        Check(preview.GetProperty("after").GetInt32()==64 && preview.GetProperty("area").GetInt32()==3 &&
            p.Carriers.Single(c=>c.Id==jacket.Id).Contents![0].Qty==2,"medical preview exact ID, projected zone and zero charge");
        Check(Send("quick",new(Slot:0))==null && Commands.Apply(world,p,new("cancel",p.Zone))==null &&
            p.Body.Zones[3]==30 && p.TreatmentHistory.Count==0,"cancel before treatment leaves body and supply intact");
        Check(Send("quick",new(Slot:0))==null && p.Action?.Item==supplies[0].Id,"quick treatment selects exact ID");
        Finish();
        Check(p.Body.Zones[3]==64 && p.Carriers.Single(c=>c.Id==jacket.Id).Contents![0].Qty==1 && p.TreatmentHistory.Count==1,"one charge and history");
        p.Grid!.Items[0]=p.Grid.Items[0] with {Origin=1};
        var nested=locker.Create("bag20") with {Contents=[locker.Create("aid") with {Origin=2}]};
        var small=locker.Create("bag16") with {Contents=[nested]};
        var box=new Cache{Id=1,Kind="left",X=p.X,Y=p.Y,Z=p.Z,Items=[small]};map.Caches=[box];
        var request=new Transfer(small.Id,Box:1,Ver:box.Revision);
        var original=p.Grid!.Items.ToArray();
        int Mass()=>CarryLoad.Of(p).Total+box.Items.Sum(CarryLoad.Weigh);
        int before=Mass();
        Check(Send("packPreview",request)==null && p.PackRemainder!.Length>0 && p.Grid.Items.SequenceEqual(original),"smaller pack overflow forecast");
        JsonElement Forecast()=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(world,p,box));
        var forecast=Forecast();
        Check(forecast.GetProperty("packPreviewItem").GetInt32()==small.Id &&
            forecast.GetProperty("packOccupancy").GetInt32()==nested.Width*nested.Height,"preview belongs to this bag");
        box.Revision++;
        Check(Forecast().GetProperty("packPreviewItem").GetInt32()==0,"remote revision invalidates pack preview");
        request=request with {Ver=box.Revision};
        Check(Send("packPreview",request)==null,"refresh pack preview");
        Check(Send("packTransfer",request)==null,"start overfull transfer");Finish();
        Check(p.Grid.Items.SequenceEqual(original) && box.Items.Single()==small && Mass()==before,"overfull transfer retains both bags");
        Check(Send("swapPack",request)==null && Commands.Apply(world,p,new("cancel",p.Zone))==null && p.Grid.Items.SequenceEqual(original),"cancel preserves contents");
        Check(Send("swapPack",request)==null,"start swap");Finish();
        Check(p.BagItem?.Id==small.Id && p.Grid.Items.Single().Id==nested.Id && box.Items.Single().Contents!.SequenceEqual(original) && Mass()==before,
            $"whole swap old={old.Id} new={small.Id} nested={nested.Id} mass={before}");
        Check(box.Items.Single().Contents!.First().Origin==1,"whole swap preserves district of origin in the previous pack");
        Salvage.CheckWorld(world);
        var folder=Directory.CreateTempSubdirectory("ui04-inventory-");
        var file=new WorldFile(Path.Combine(folder.FullName,"world.json"));
        file.Write(world,false);var saved=file.Read();var owner=saved.Players["inventory"];
        Check(owner.Grid!.Items.Single().Contents!.Single().Id==nested.Contents![0].Id &&
            owner.Quick[0]==supplies[0].Id && owner.TreatmentHistory.Count==1 && owner.SortProfile=="size,mass" &&
            owner.Reserves.Single()==new ReservedArea(3,3,1,1,"medical") &&
            saved.Maps[map.Id].Caches!.Single().Items.Single().Contents!.Count==30,"world save and reload");
        Console.WriteLine($"World: {folder.FullName}");
        p.X+=.8;
        Check(Send("dropPack",new(small.Id))==null,"start quick pack drop");Finish();
        var ground=Salvage.Nearby(p,map)!;
        Check(p.BagItem==null && p.Grid.Items.Count==0 && ground.Items.Single().Id==small.Id &&
            ground.Items.Single().Contents!.Single().Id==nested.Id &&
            ground.Items.Single().Contents!.Single().Contents!.Single().Origin==2,"drop retains nested contents and district of origin");
        Check(Send("putPack",new(Box:ground.Id))==null,"start ground pickup without inventory");Finish();
        Check(p.BagItem?.Id==small.Id && p.Grid.Items.Single().Id==nested.Id && ground.Items.Count==0,"ground pickup restores exact IDs");
        world.Enter(other,map);
        other.X=p.X;other.Y=p.Y;other.Z=p.Z;
        other.Body!.Zones[4]=25;other.Body.Bleeding=5;other.Body.State=Body.Unconscious;other.DownTime=1;
        Check(Send("assessment",new(Other:other.Id))==null && Packet(p).GetProperty("partner").GetProperty("zones").ValueKind==JsonValueKind.Null,
            "quick assessment hides zones");
        Check(Send("inspectPartner",new(Other:other.Id))==null,"start low skill examination");Finish();
        Check(Packet(p).GetProperty("partner").GetProperty("zones")[1].GetInt32()==-1,"untrained partner sees unknown symptoms");
        p.Career.Totals[2]=6;
        Check(Send("inspectPartner",new(Other:other.Id))==null,"start trained examination");Finish();
        var examination=Packet(p).GetProperty("partner");
        Check(examination.GetProperty("zones")[4].GetInt32()==25 && examination.GetProperty("canHelp").GetBoolean(),"trained partner sees damage and help");
        var help=new Transfer(supplies[0].Id,other.Id,Code:"stabilize");
        other.X+=8;
        Check(Send("helpPartner",help)!=null && Packet(p).GetProperty("partner").ValueKind==JsonValueKind.Null,"range checked again before help");
        other.X=p.X;
        Check(Send("helpPartner",help)==null,"start aid with selected supply");Finish();
        Check(other.Body.Bleeding==0 && p.Quick[0]==0 && Send("helpPartner",help)!=null,"one charge, stale diagnosis and consumed binding rejected");
        other.Body.State=Body.Fallen;other.Health=0;
        var noDefib=Packet(p).GetProperty("partner");
        Check(!noDefib.GetProperty("canHelp").GetBoolean() && noDefib.GetProperty("supplyId").GetInt32()==0 &&
            Send("helpPartner",new(supplies[1].Id,other.Id,Code:"revive"))!=null,"missing defibrillator blocks both preview and execution");
        Salvage.CheckWorld(world);
    }

    static void PartnerCare()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
        var helper=w.Connect("helper");var patient=w.Connect("patient");var map=w.Maps[2];
        w.Enter(helper,map);w.Enter(patient,map);
        patient.X=helper.X;patient.Y=helper.Y;patient.Z=helper.Z;
        var body=patient.Body!;body.State=Body.Unconscious;patient.DownTime=1;body.Clock=20;
        body.Zones[1]=83;body.Zones[4]=26;
        var grid=helper.Grid!;grid.Items.Clear();grid.Sync(helper);
        string? Help(string code,int item=0)=>Commands.Apply(w,helper,new("loot",helper.Zone,helper.BagRevision,
            "helpPartner",Stock:new(Item:item,Other:patient.Id,Code:code)));
        string? Inspect()=>Commands.Apply(w,helper,new("loot",helper.Zone,helper.BagRevision,
            "inspectPartner",Stock:new(Other:patient.Id)));
        string? Prompt(string code)=>Commands.Apply(w,helper,new("interact",helper.Zone,Text:code,Tile:patient.Id));
        JsonElement View()=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,helper,null)).GetProperty("partner");
        void Finish()
        {
            for(int i=0;i<180 && helper.Action!=null;i++)FieldActions.Step(w,map,helper);
            if(helper.Action!=null)throw new InvalidOperationException("Aid timeout");
        }
        bool Cancel()=>Commands.Apply(w,helper,new("cancel",helper.Zone))==null;
        bool Near(double a,double b)=>Math.Abs(a-b)<1e-8;
        int[] totals=[0,2,6,12];
        for(int rank=0;rank<4;rank++)
        {
            helper.Career.Totals[2]=totals[rank];helper.PartnerId=0;helper.Examined=false;
            var quick=View();
            Check(quick.GetProperty("zones").ValueKind==JsonValueKind.Null && quick.GetProperty("canHelp").GetBoolean() &&
                quick.GetProperty("supplyId").GetInt32()==0 && Prompt("assist")==null &&
                Near(helper.Action!.Duration,1.55-.2*rank) && Near(quick.GetProperty("duration").GetDouble(),helper.Action.Duration) && Cancel(),
                $"rank {rank} stable without supply or inspection, aid seconds={1.55-.2*rank:F2}");
            Check(Inspect()==null && Near(helper.Action!.Duration,2-.2*rank),$"rank {rank} examination seconds={2-.2*rank:F2}");
            Finish();
            var report=View();
            int disclosed=report.GetProperty("zones")[1].GetInt32();
            Check(disclosed==(rank==0?-1:rank==1?75:83) && report.GetProperty("known").GetBoolean()==(rank>=2) &&
                body.Zones[1]==83 && body.Clock==20 && helper.Rescues==0,$"rank {rank} same patient, permitted zone={disclosed}, cancellation no effect");
        }
        helper.Career.Totals[2]=0;
        Check(Help("assist")==null,"stable assistance selected without a supply");Finish();
        Check(Near(body.Clock,.74) && helper.Rescues==1,"stable assistance shortened recovery");
        body.Bleeding=5;body.Clock=20;
        var denied=View();
        Check(!denied.GetProperty("canHelp").GetBoolean() && denied.GetProperty("reason").GetString()==Prompt("stabilize") &&
            Help("stabilize")==denied.GetProperty("reason").GetString(),"bleeding with no supplies has matching refusal");
        var bandage=w.Locker!.Create("bandage");
        helper.Carriers[0]=helper.Carriers[0] with {Contents=[bandage]};
        helper.PartnerId=0;helper.Examined=false;
        Check(View().GetProperty("supplyId").GetInt32()==bandage.Id && Prompt("stabilize")==null &&
            helper.Action!.Item==bandage.Id && Cancel() && helper.Carriers[0].Contents!.Single()==bandage && body.Bleeding==5,
            "urgent pocket bandage without examination, cancellation consumes nothing");
        Check(Help("stabilize",bandage.Id)==null,"start stabilization before target changes");
        body.Bleeding=0;Finish();
        Check(helper.Carriers[0].Contents!.Single()==bandage && helper.Rescues==1,"changed patient interrupts aid without consumption");
        body.Bleeding=5;
        Check(Help("stabilize",bandage.Id)==null,"start pocket stabilization");Finish();
        Check(body.Bleeding==0 && helper.Carriers[0].Contents!.Count==0,"pocket bandage consumed once");
        var aid=w.Locker.Create("aid");grid.Items.Add(aid);grid.Sync(helper);body.Bleeding=5;
        Check(Prompt("stabilize")==null && helper.Action!.Item==aid.Id,"first aid kit fallback");Finish();
        Check(body.Bleeding==0 && grid.Items.Count==0,"first aid kit spent once");
        body.State=Body.Fallen;patient.Health=0;
        Check(!View().GetProperty("canHelp").GetBoolean() && Prompt("revive")==View().GetProperty("reason").GetString(),
            "fallen requires defibrillator with matching refusal");
        var defib=w.Locker.Create("defib");grid.Items.Add(defib);grid.Sync(helper);
        helper.Career.Totals[2]=0;
        Check(View().GetProperty("supplyId").GetInt32()==defib.Id && Prompt("revive")==null &&
            Near(helper.Action!.Duration,3.8) && Cancel() && grid.Items.Single()==defib,"rank zero critical aid available without inspection, cancellation retains defibrillator");
        Check(Help("revive",defib.Id)==null,"start defibrillation before loss of supply");
        grid.Items.Clear();grid.Sync(helper);Finish();
        Check(body.State==Body.Fallen && !body.Revived,"unavailable supply interrupts before effect");
        grid.Items.Add(defib);grid.Sync(helper);
        Check(Help("revive",defib.Id)==null,"start critical aid");Finish();
        Check(body.Revived && !patient.Down && body.State==Body.Awake && grid.Items.Count==0,"one revival and one defibrillator");
        var spare=w.Locker.Create("defib");grid.Items.Add(spare);grid.Sync(helper);
        body.State=Body.Fallen;patient.DownTime=1;patient.Health=0;
        Check(!View().GetProperty("canHelp").GetBoolean() && Prompt("revive")==View().GetProperty("reason").GetString() &&
            grid.Items.Single()==spare,"second revival refused with supply intact");
        body.State=Body.Final;helper.PartnerId=patient.Id;
        Check(!View().GetProperty("canHelp").GetBoolean() && Help("revive",spare.Id)==View().GetProperty("reason").GetString() &&
            Prompt("revive")!=null && grid.Items.Single()==spare,"final state rejects aid and keeps supply");
        patient.X+=5;
        Check(Inspect()!=null && helper.Action==null,"out-of-reach examination rejected before start");
    }

    static void StarterExchange()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new(1,true);
        var p=w.Connect("starter");var locker=w.Locker!;var map=w.Maps[2];
        var brought=locker.Create("wire");p.Prepared.Add(brought);
        w.Enter(p,map);
        var nested=locker.Create("bag16") with {Origin=1,Contents=[
            locker.Create("coat12") with {Origin=2,FieldFind=true},
            locker.Create("bandage") with {Issued=true,Col=3,Row=3}]};
        var incoming=locker.Create("bag30") with {Origin=1,Contents=[nested]};
        var box=new Cache{Id=1,Kind="left",X=p.X,Y=p.Y,Z=p.Z,Items=[incoming]};
        map.Caches=[box];
        void Exchange(string verb)
        {
            var request=new Transfer(incoming.Id,Box:box.Id,Ver:box.Revision);
            if(Commands.Apply(w,p,new("loot",p.Zone,p.BagRevision,verb,Stock:request)) is {} issue)
                throw new InvalidOperationException(issue);
            for(int i=0;i<100 && p.Action!=null;i++)FieldActions.Step(w,map,p);
            if(p.Action!=null)throw new InvalidOperationException("Pack swap timeout");
        }
        int next=locker.Next;
        var original=p.Grid!.Items.ToArray();
        Exchange("swapPack");
        Check(locker.Next==next && p.BagItem==null && box.Items.Single()==incoming && p.Grid.Items.SequenceEqual(original),
            "nonempty starter cannot be discarded or mint a physical bag");
        Exchange("packTransfer");
        Check(locker.Next==next && p.BagItem?.Id==incoming.Id && box.Items.Count==0 &&
            p.Grid.Items.Select(i=>i.Id).Order().SequenceEqual(original.Select(i=>i.Id).Append(nested.Id).Order()),
            "starter transfer keeps all IDs without minting a bag");
        Salvage.CheckWorld(w);
        w.Return(p,true);
        var extracted=p.Prepared.Single(i=>i.Id==nested.Id);
        Check(extracted.Origin==0 && extracted.Contents!.Single() is {Origin:0,FieldFind:false,Brought:false,Issued:false} child &&
            child.Id==nested.Contents![0].Id && p.BagItem is {Origin:0} && p.Prepared.Single(i=>i.Id==brought.Id).Brought==false,
            "extraction resets worn and nested flags, retires only issued supplies");
        Salvage.CheckWorld(w);
        w.Enter(p,map);
        var worn=p.BagItem!;
        p.Grid!.Items.Clear();p.Grid.Sync(p);p.PackWidth=p.Grid.Width=4;p.BagItem=null;
        box=new Cache{Id=1,Kind="left",X=p.X,Y=p.Y,Z=p.Z,Items=[worn]};map.Caches=[box];
        next=locker.Next;
        Exchange("swapPack");
        Check(locker.Next==next && p.BagItem?.Id==worn.Id && box.Items.Count==0,"empty starter swap does not mint a bag");
        var recipient=w.Connect("recipient");
        var recovered=locker.Create("bag20") with {Owner=recipient.Id,Contents=[
            locker.Create("coat12") with {Origin=1,FieldFind=true},
            locker.Create("bandage") with {Col=3,Row=3,Issued=true}]};
        p.Grid.Items.Add(recovered);p.Grid.Sync(p);
        Salvage.CheckWorld(w);
        w.Return(p,true);
        var returned=locker.Returns[recipient.Id].Single();
        Check(returned.Owner==0 && returned.Id==recovered.Id && returned.Contents!.Single() is {Origin:0,FieldFind:false,Issued:false} saved &&
            saved.Id==recovered.Contents![0].Id && p.Prepared.All(i=>i.Id!=returned.Id),"sealed return clears nested raid flags once for the original owner");
        Salvage.CheckWorld(w);
    }

    static void LegacyLoad()
    {
        var world=World.New();Yard17.Attach(world,Yard17.East);world.Rules=new();
        var owner=world.Connect("legacy");
        var stack=world.Locker!.Create("bandage",3);owner.Prepared.Add(stack);
        var path=Path.Combine(Directory.CreateTempSubdirectory("ui04-old-").FullName,"copy.json");
        var json=JsonSerializer.SerializeToNode(world,new JsonSerializerOptions(JsonSerializerDefaults.Web){IgnoreReadOnlyProperties=true})!;
        var profile=json["players"]!["legacy"]!.AsObject();
        foreach(var key in new[]{"carriers","receivedClothes","reserves","quick","pinned","sortProfile","studied","treatmentHistory"})profile.Remove(key);
        File.WriteAllText(path,json.ToJsonString());
        var file=new WorldFile(path);var loaded=file.Read();var p=loaded.Connect("legacy");
        var ids=p.Carriers.Select(c=>c.Id).ToArray();file.Write(loaded);
        var again=file.Read().Connect("legacy");
        Check(ids.Length==3 && again.Carriers.Select(c=>c.Id).SequenceEqual(ids) && again.Prepared.Single()==stack &&
            again.Quick.Length==8 && again.Reserves.Count==0,"legacy JSON without UI04 properties migrated once, item ID and charges preserved");
    }
}

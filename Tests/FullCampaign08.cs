using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    static void FinalTick08(int trip)
    {
        var w=TestShift();w.Rules=ExpeditionRules.Preset(1);DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        Desk07(w,a,HubStop.Workshop);
        Desk07(w,b,HubStop.Power);
        l.Store(l.Create("lamp"));l.Store(l.Create("bolts",2));
        var request=new EarlyBase.Request("make","edge08",Key:"lampUnit");
        Ok(w,a,Cmd07(request));
        var token=l.Early.Last[a.Id].Token;
        Expect(token.Length>0,"preview before power cut");
        Ok(w,b,Cmd07(new("power","edge-off",Key:"workshop",Shared:false)));
        No(w,a,Cmd07(request with {Token=token}));
        No(w,a,Cmd07(request with {Op="off-preview"}));
        int wire=l.Total("wire");
        Expect(Production.Make(w,a,"lampUnit")=="Включите питание мастерской." &&
            a.Making==null && l.Total("lamp")==1 && l.Total("wire")==wire &&
            !l.Data05.Outputs.ContainsKey(a.Id) && l.Early.Durability[a.Id]==3,"power cut before charge");
        Ok(w,b,Cmd07(new("power","edge-on",Key:"workshop",Shared:true)));
        Ok(w,a,Cmd07(request));
        Ok(w,a,Cmd07(request with {Token=l.Early.Last[a.Id].Token}));
        var power=l.Early.Power;
        l.Early.Works["battery"]=new(){Level=1};
        power.Charge=(trip-.5)*2d/13500; // 2 kW deficit with 180-minute days.
        Ok(w,b,Cmd07(new("power","edge-bench",Key:"workshop",Shared:false)));
        Ok(w,b,Cmd07(new("power","edge-kitchen",Key:"kitchen",Shared:true)));
        Ok(w,b,Cmd07(new("power","edge-last",Key:"workshop",Shared:true)));
        int remaining=151-trip;
        for(int i=1;i<=180;i++)
        {
            Simulation.Tick(w);
            Expect(power.Workshop==(i<trip) && Production.Valid(w,a),"trip boundary "+trip+" tick "+i);
            if(i is not (148 or 150 or 180))continue;
            using var save=new CampaignChecks.TestWorld();
            save.File.Write(w,false);
            var loaded=save.File.Read();
            var owner=loaded.Players["a"];
            int left=Math.Max(remaining,150-i);
            Expect((owner.Making?.Due-loaded.ShiftTicks??0)==left &&
                loaded.Locker!.Data05.Outputs.ContainsKey(owner.Id)==(left!=0) &&
                loaded.Locker.Total("lampUnit")== (left==0?1:0),"SQLite trip "+trip+" tick "+i);
            Console.WriteLine($"AC-524 trip={trip} tick={i} remaining={left} powered={power.Workshop} charge={power.Charge} SQLite OK");
            if(i==180)w=loaded;
        }
        l=w.Locker!;
        a=w.Connect("a");b=w.Connect("b");
        Expect(l.Early.Power.Tripped.Contains("workshop") && l.Early.Power.Tripped.Contains("kitchen"),"overload order");
        Desk07(w,b,HubStop.Power);
        Ok(w,b,Cmd07(new("power","edge-return",Key:"workshop",Shared:true)));
        for(int i=0;i<remaining;i++)Simulation.Tick(w);
        Expect(a.Making==null && l.Total("lampUnit")==1 && !l.Data05.Outputs.ContainsKey(a.Id),"last tick resumed");
        Simulation.Tick(w);
        Expect(l.Total("lampUnit")==1 && l.Early.Durability[a.Id]==1 && l.Total("wire")==wire-1,"single charge and output");
        // Prepared 4 kW garage on a 2 kW source, 1 kWh stored. Demand falls
        // to zero after 30 minutes. Only the remaining 15 minutes recharge.
        power=l.Early.Power;
        power.Connected=["garage"];power.Charge=1;
        power.Advance(w,45);
        Expect(power.Tripped.Contains("garage") && power.Charge==.5,"partial interval conserved");
        Ok(w,b,Cmd07(new("power","edge-garage",Key:"garage",Shared:true)));
        power.Advance(w,15);
        Expect(power.Charge==0 && !power.Connected.Contains("garage"),"no charge at exact boundary");
        Console.WriteLine($"AC-524/1907 trip={trip} off rejects preview, confirmation and direct make; SQLite resume, one output; remaining 15 min +0.5 kWh");
    }

    static void ClinicHistory08()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
        var a=w.Connect("a");w.Connect("b");var l=w.Locker!;
        var kit=l.Create("aid",2);a.Stash.Add(kit);
        w.Enter(a,w.Maps[2]);Body.Strike(w,a,12,3);w.Return(a,false);
        var self=new Command("loot",0,a.BagRevision,"clinicSelf",Stock:new(Box:-1,Slot:3,Item:kit.Id));
        Ok(w,a,self);No(w,a,self);
        Expect(a.TreatmentHistory is [{Kind:"strike",Timed:true,Minutes:0},{Kind:"treat",Timed:true,Before:76,After:100}] &&
            a.TreatmentHistory[1].Injury==a.TreatmentHistory[0].Injury && a.TreatmentHistory[1].Item==kit.Id &&
            a.Stash.Single(i=>i.Id==kit.Id).Qty==1,"clinicSelf links exact item and zero-minute injury");
        var archived=JsonSerializer.Deserialize<TreatmentEntry>(
            """{"area":2,"supply":"aid","item":6,"before":60,"after":94,"tick":324000}""",JsonSerializerOptions.Web)!;
        a.TreatmentHistory.Insert(0,archived);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();a=w.Connect("a");l=w.Locker!;
        var history=JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,a,null)).GetProperty("treatmentHistory");
        Expect(history.GetArrayLength()==3 && !history[0].GetProperty("timed").GetBoolean() &&
            history[1].GetProperty("timed").GetBoolean() && history[1].GetProperty("minutes").GetDouble()==0 &&
            history[2].GetProperty("timed").GetBoolean() && history[2].GetProperty("item").GetInt32()==kit.Id &&
            history[2].GetProperty("related")[0].GetInt32()==1,"stock distinguishes legacy from minute zero after SQLite");
        Console.WriteLine("AC-2406 clinicSelf SQLite "+history.GetRawText());
        a.Wallet=100000;
        a.Body!.Zones[1]=80;
        int fee=a.Body.Fee;
        long wallet=a.Wallet;
        Ok(w,a,new("loot",0,a.BagRevision,"clinic",Stock:new(Box:-1)));
        Expect(a.Wallet==wallet-fee && a.TreatmentHistory[^1] is {Kind:"restore",Timed:true,Area:1,Before:80,After:100},
            "wallet clinic records recovery");
        l.Projects.Add("clinic");l.Clinic.Upgrades=2;
        a.Body.Zones[4]=64;
        l.Store(l.Create("cloth",2));l.Store(l.Create("tape"));
        var treatment=new Command("loot",0,a.BagRevision,"clinicTreat",Stock:new(Ver:l.Revision));
        Ok(w,a,treatment);No(w,a,treatment with {Stock=new(Ver:l.Revision)});
        Expect(a.TreatmentHistory.Count==5 && a.TreatmentHistory[^1] is {Kind:"restore",Timed:true,Area:4,Before:64,After:100} &&
            l.Total("cloth")==0 && l.Total("tape")==0,"level III clinic records one recovery");
        save.File.Write(w);
        Expect(save.File.Read().Players["a"].TreatmentHistory.Count==5,"clinic records persisted");
        Console.WriteLine("AC-2406 wallet and level III clinic recovered once after prepared injury, SQLite OK");
    }

    public static void FullCampaign08()
    {
        foreach(int trip in new[]{149,150,151})FinalTick08(trip);
        ClinicHistory08();
        var w=TestShift();w.Rules=ExpeditionRules.Preset(1);DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        int op=0;
        void Switch(Player p,string key,bool on)=>Ok(w,p,Cmd07(new("power","power-"+ ++op,Key:key,Shared:on)));
        void Tick(int n){for(int i=0;i<n;i++)Simulation.Tick(w);}
        JsonElement View(Player p)=>JsonSerializer.SerializeToElement(l.Early.Power.View(w,p),JsonSerializerOptions.Web);
        Expect(View(a).GetProperty("capacity").GetDouble()==2,"initial generator");
        Desk07(w,a,HubStop.Workshop);
        var remote=Cmd07(new("power","remote",Key:"workshop",Shared:false));
        No(w,a,remote);
        a.HubDesk=HubStop.Power;
        No(w,a,remote);
        Expect(l.Early.Power.Workshop && !View(a).GetProperty("canSwitch").GetBoolean(),"desk id alone grants no switch");
        Desk07(w,a,HubStop.Workshop);
        Desk07(w,b,HubStop.Power);
        Expect(View(b).GetProperty("canSwitch").GetBoolean() && !View(a).GetProperty("canSwitch").GetBoolean() &&
            View(a).GetProperty("rooms").GetRawText()==View(b).GetProperty("rooms").GetRawText(),"remote view, physical panel control");
        Console.WriteLine("AC-1907 remote and forged desk denied, shared view retained, partner at panel");
        l.Early.Durability[a.Id]=7;
        for(int i=0;i<3;i++){l.Store(l.Create("lamp"));l.Store(l.Create("wire"));l.Store(l.Create("bolts",2));}
        var request=new EarlyBase.Request("make","batch08",Key:"lampUnit",Qty:5);
        Ok(w,a,Cmd07(request));
        var quote=l.Early.Last[a.Id];
        Expect(quote.Qty==3 && quote.Wear==6 && l.Early.Durability[a.Id]==7,"partial preview");
        Ok(w,a,Cmd07(request with {Token=quote.Token}));
        Tick(60);Switch(b,"workshop",false);
        long remaining=a.Making!.Due-w.ShiftTicks;
        int wire=l.Total("wire");
        Tick(180);
        Expect(remaining==90 && a.Making!.Due-w.ShiftTicks==remaining && View(a).GetProperty("paused").GetBoolean(),"paused");
        w.Disconnect(a);Tick(4);w.Disconnect(b);
        long tick=w.ShiftTicks;double clock=w.ClockMinutes;
        Tick(60);Expect(w.ShiftTicks==tick && w.ClockMinutes==clock,"empty server");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();l=w.Locker!;
        a=w.Connect("a");b=w.Connect("b");
        Expect(!l.Early.Power.Workshop && a.Making!.Due-w.ShiftTicks==remaining && l.Data05.Outputs[a.Id].Qty==3,"reload paused");
        Desk07(w,b,HubStop.Power);
        Switch(b,"workshop",true);Tick(89);Expect(a.Making!=null,"no early completion");
        Tick(10);
        Expect(a.Making==null && l.Total("lampUnit")==3 && l.Total("wire")==wire && l.Early.Durability[a.Id]==1 &&
            !l.Data05.Outputs.ContainsKey(a.Id),"one output");
        Console.WriteLine($"AC-524 paused={remaining} ticks, resumed=90, output=3 wear=6 wire={wire} clock={clock} emptyTick={tick}");
        Desk07(w,a,HubStop.Power);
        Switch(a,"storage",false);Switch(a,"workshop",false);
        w.Balance=2_000_000; // Prepared test treasury for five real upgrades.
        string[][] plans=[["workshop","kitchen","storage","housing"],["workshop","clinic","kitchen"],
            ["workshop","garage","kitchen","storage"],["workshop","garage","clinic","kitchen"],
            ["workshop","garage","clinic","kitchen","storage","housing"]];
        foreach(var plan in plans)
        {
            Ok(w,a,new("upgrade"));
            foreach(var key in plan)Switch(b,key,true);
            Expect(l.Early.Power.Connected.SequenceEqual(plan) && View(a).GetRawText()==View(b).GetRawText(),"shared power");
            Console.WriteLine(View(a).GetRawText());
            foreach(var key in plan)Switch(a,key,false);
            if(w.BaseLevel!=1)continue;
            foreach(var keys in new[]{new[]{"kitchen","clinic","storage"},new[]{"storage","clinic","kitchen"}})
            {
                foreach(var key in keys)Switch(b,key,true);
                Expect(l.Early.Power.Tripped.Contains(keys[2]) && l.Early.Power.Connected.SequenceEqual(keys[..2]),"last tripped");
                foreach(var key in keys[..2])Switch(a,key,false);
            }
        }
        Expect(CampaignPower.Stored(144,-3,24)==72 && CampaignPower.Stored(144,-3,48)==0 &&
            CampaignPower.Stored(144,-1.5,96)==0 && CampaignPower.Stored(143,4,1)==144,"battery control");
        Expect(CampaignPower.Solar(new(0))==4 && CampaignPower.Solar(new(150))==0 &&
            CampaignPower.Solar(new(600))==0,"day,cloud,night");
        Console.WriteLine("AC-525 levels 0-V, overload both orders; AC-1907 model battery 144/72/0 and day/cloud/night passed");
        l.Early.Works["battery"]=new(){Level=1};
        l.Early.Works["grid"]=new(){Level=1};
        l.Early.Works["solar"]=new(){Level=1};
        Tick(30);
        Expect(l.Early.Power.Charge>0 && View(a).GetProperty("capacity").GetDouble()==24,"prepared sources in active world");
        save.File.Write(w);
        var saved=save.File.Read();
        Expect(saved.Locker!.Early.Power.Charge==l.Early.Power.Charge,"saved charge");
        Console.WriteLine($"AC-1907 prepared installed utilities, real ticks, charge={l.Early.Power.Charge} saved");
        Desk07(w,a,HubStop.Vendor);
        a.Relations!.Bought["0.wire"]=Factions.Catalog.Single(t=>t.Code=="0.wire").Limit;
        var order=new EarlyBase.Request("order","private08",Key:"0.wire");
        Ok(w,a,Cmd07(order));
        var confirm=Cmd07(order with {Token=l.Early.Last[a.Id].Token});
        Ok(w,a,confirm);Ok(w,a,confirm);
        Expect(a.Atlas06.Entries.Count(e=>e.Title.StartsWith("Заказ №"))==1 &&
            b.Atlas06.Entries.All(e=>!e.Title.StartsWith("Заказ №")),"private once");
        Console.WriteLine($"AC-1413 order={l.Early.Orders.Single().Id} private journal once");
        var medical=World.New();Yard17.Attach(medical,Yard17.East);medical.Rules=new();
        var patient=medical.Connect("patient");
        var pack=medical.Locker!.Create("aid",2);
        patient.Prepared.Add(pack);
        var area=medical.Maps[2];medical.Enter(patient,area);
        Body.Strike(medical,patient,7,3,true);
        Body.Strike(medical,patient,9,3);
        Expect(FieldCare.Self(patient,new("heal",patient.Zone,patient.BagRevision,"aid",Tile:3,Stock:new(pack.Id)))==null,"select aid");
        for(int i=0;i<240 && patient.Action!=null;i++){medical.ShiftTicks++;FieldActions.Step(medical,area,patient);}
        Expect(patient.Action==null && patient.Grid!.Items.Single(i=>i.Id==pack.Id).Qty==1,"one charge");
        using var health=new CampaignChecks.TestWorld();
        health.File.Write(medical,false);
        var restored=health.File.Read().Players["patient"];
        var care=restored.TreatmentHistory;
        Expect(care.Count==3 && care[0].Bleeding && care[1].Injury!=care[0].Injury &&
            care[2].Related.SequenceEqual([care[0].Injury,care[1].Injury]) && care[2].Item==pack.Id &&
            care[2].Kind=="treat" && care[2].Before==68 && care[2].After==100 && !care[2].Bleeding &&
            restored.Body!.Zones[3]==100,"linked injuries and treatment after reload");
        Console.WriteLine("AC-2406 "+JsonSerializer.Serialize(care));
    }
}

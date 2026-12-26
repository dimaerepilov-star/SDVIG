using Sdvig;
using System.Text.Json;

internal static class Ui02Checks
{
    static void Check(bool ok,string detail)
    {
        if(!ok)throw new Exception(detail);
    }

    static void Reject(Action action)
    {
        try{action();}catch(InvalidDataException){return;}
        throw new Exception("Invalid action admitted");
    }

    static World Create(ExpeditionRules rules)
    {
        var w=World.New();w.Rules=rules;
        Yard17.Attach(w,Yard17.East);DistrictJobs.Migrate(w);
        return w;
    }

    static void Death(int mode,bool pair)
    {
        var w=Create(ExpeditionRules.Preset(mode));
        var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,1);
        w.Maps.Add(m.Id,m);
        var p=w.Connect("a");var vault=w.Locker!;
        vault.Projects.Add("clinic");
        p.Wallet=987654;p.Progress.Ranks["speed"]=2;p.Progress.Focus=9;p.Stash.Add(vault.Create("cloth"));p.Accepted.Add(w.Jobs![0].Id);
        p.VestItem=vault.Create("vest");
        w.Enter(p,m);p.Arriving=false;p.Score=41;
        if(pair)w.Enter(w.Connect("b"),m);
        Body.Strike(w,p,100,0);
        for(int i=0;i<48;i++)FieldActions.Step(w,m,p);
        Check(p.Zone==0 && p.RaidDeath==pair && p.Generation==(mode==3?2:1),"death or raid exclusion");
        Check((p.VestItem!=null)==(mode==0),"wearable retention");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read(w.WorldId);p=w.Connect("a");
        Check(w.Locker!.Projects.Contains("clinic") && p.RaidDeath==pair,"base or raid exclusion lost");
        if(mode==3)Check(p.Generation==2 && p.Score==0 && p.Wallet==150000 && p.Stash.Count==0 &&
            p.Accepted.Count==0 && p.Body!.LastState!=Body.Final,"successor inherited progress");
        else Check(p.Generation==1 && p.Score==41 && p.Wallet==987654 && p.Stash.Count==1,"ordinary death reset");
        Check(p.NeedsCharacter==(mode==3) && p.Progress.Rank("speed")== (mode==3?0:2) &&
            p.Progress.Focus==(mode==3?0:9),"skill inheritance");
        if(mode==3)
        {
            Check(Commands.Apply(w,p,new("travel",1))!=null && Commands.Apply(w,p,new("rename",Text:""))!=null &&
                p.NeedsCharacter && Commands.Apply(w,p,new("rename",Text:"Второй"))==null && !p.NeedsCharacter,"creation gate");
            save.File.Write(w);w=save.File.Read(w.WorldId);p=w.Connect("a");
            Check(!p.NeedsCharacter && p.Name=="Второй" && p.Generation==2,"successor identity");
        }
        if(pair)
        {
            var q=w.Connect("b");
            p.Native=true;
            Check(q.Zone==m.Id && Routes.Book(w,p,new("travel",1))?.Contains("гибели")==true,"late join");
        }
        Console.WriteLine($"PASS death mode={mode} pair={pair} generation={p.Generation} raidLocked={p.RaidDeath}");
    }

    static void Trophies(bool keep)
    {
        var w=Create(ExpeditionRules.Preset(keep?0:1));
        var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,1);
        w.Maps.Add(m.Id,m);
        w.Enter(w.Connect("a"),m);
        int limit=keep?200:400;
        var found=new HashSet<string>();
        var ids=new HashSet<int>();
        for(int id=1000;id<1600;id++)
        {
            var t=Target.At(id,"drone",m.StartX,m.StartZ,100);
            t.Hp=0;t.Grade=1;t.Cut=1;t.Hat=4;t.PackSize=6;
            var rng=new Random(unchecked(m.Seed*397+t.Id*151+71));
            bool gun=rng.Next(10000)<limit;
            bool coat=rng.Next(10000)<limit;
            if(coat){rng.Next(18,86);rng.Next(64,96);}
            bool helmet=rng.Next(10000)<limit;
            if(helmet){rng.Next(18,86);rng.Next(64,96);}
            rng.Next(10000);rng.Next(10000);
            bool pack=rng.Next(10000)<limit;
            Salvage.Retire(w,m,t);
            var box=m.Caches!.Last();
            Check(box.Items.Any(i=>i.Assembly)==gun && box.Items.Any(i=>i.Key=="coat11")==coat &&
                box.Items.Any(i=>i.Key=="helm14")==helmet && box.Items.Any(i=>i.Key=="bag30")==pack,"equipment roll");
            foreach(var item in box.Items)
            {
                Check(ids.Add(item.Id),"duplicate item");
                if(item.Assembly || item.Key is "coat11" or "helm14" or "bag30")
                {
                    found.Add(item.Assembly?"gun":item.Key);
                    Check(!keep || item.Integrity<=21,"wear");
                }
            }
            Salvage.Retire(w,m,t);
            Check(m.Caches!.Last()==box,"duplicate retirement");
        }
        Check(found.Count==4,"some equipment untested");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var loaded=save.File.Read(w.WorldId);
        Check(loaded.Maps[m.Id].Caches!.SelectMany(b=>b.Items).Where(i=>ids.Contains(i.Id))
            .Select(i=>(i.Id,i.Integrity)).SequenceEqual(m.Caches!.SelectMany(b=>b.Items)
                .Where(i=>ids.Contains(i.Id)).Select(i=>(i.Id,i.Integrity))),"rerolled trophies");
        Console.WriteLine($"PASS 600 NPC keep={keep} weapon coat helmet backpack actual rolls wear unique reload");
    }

    static void PersistentWeapon(int from,int to,int? worn=null)
    {
        const int seed=8880;
        var w=Create(ExpeditionRules.Preset(from));
        var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),seed,1);
        w.Maps.Add(m.Id,m);
        var p=w.Connect("a",true);
        w.Enter(p,m);p.Arriving=false;Simulation.Tick(w);
        Target Member()=>m.Targets.Single(t=>t.Id==1);
        var gun=Member().HeldWeapon!;
        Check(Member().Rival!.Account!=null && gun.Integrity==67 && PatrolKit.Condition(m,Member())==67,"premature trophy wear");
        if(worn is int wear)Member().HeldWeapon=gun with {Integrity=wear};
        w.Return(p,true);
        m=w.Maps[m.Id];
        ExpeditionRules.Apply(w,ExpeditionRules.Preset(to),true,false);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read(w.WorldId);m=w.Maps[m.Id];p=w.Connect("a",true);
        w.Enter(p,m);p.Arriving=false;Simulation.Tick(w);
        var actor=Member();
        int physical=Math.Min(worn??67,PatrolKit.Condition(m,actor));
        Check(actor.HeldWeapon?.Id==gun.Id && actor.HeldWeapon.Integrity==physical,"lost physical wear");
        int expected=to==0?physical/4:physical;
        actor.Hp=0;Salvage.Retire(w,m,actor);Salvage.Retire(w,m,actor);
        Find Dropped(World world)=>world.Maps[m.Id].Caches!.SelectMany(box=>box.Items).Single(i=>i.Id==gun.Id);
        Check(actor.HeldWeapon==null && Dropped(w).Integrity==expected,"incorrect trophy transfer");
        save.File.Write(w);
        Check(Dropped(save.File.Read(w.WorldId)).Integrity==expected,"persisted trophy wear");
        Console.WriteLine($"PASS persistent NPC seed={seed} mode={from}->{to} id={gun.Id} physical={physical} trophy={expected} unique reload");
    }

    static void TimeAndIntegrity()
    {
        using var save=new CampaignChecks.TestWorld();
        var w=Create(new(2,false));
        var player=w.Connect("a");
        for(int i=0;i<30;i++)Simulation.Tick(w);
        Check(w.ClockMinutes==1,"legacy clock");
        ExpeditionRules.Apply(w,ExpeditionRules.Preset(1),true,false);
        for(int i=0;i<30;i++)Simulation.Tick(w);
        Check(Math.Abs(w.ClockMinutes-1-24d/180)<1e-8 && w.ShiftTicks==60,"180 minute day");
        var custom=ExpeditionRules.Preset(4) with {DayMinutes=60};
        ExpeditionRules.Apply(w,custom,true,false);
        for(int i=0;i<30;i++)Simulation.Tick(w);
        Check(Math.Abs(w.ClockMinutes-1-24d/180-.4)<1e-8 && w.ShiftTicks==90,"clock change");
        w.Disconnect(player);
        Simulation.Tick(w);
        Check(w.ShiftTicks==90,"empty clock");
        var file=save.File;
        file.Write(w,false);
        var loaded=file.Read(w.WorldId);
        Check(loaded.CalendarMinutes==w.CalendarMinutes && loaded.Rules==custom,"clock persistence");
        var other=loaded.Connect("b");
        Check(Commands.Apply(loaded,other,new("restoreWorld"))!=null &&
            Commands.Apply(loaded,other,new("setRules"))!=null && loaded.Rules==custom,"unauthorized rollback");
        var original=File.ReadAllBytes(save.SavePath);
        var database=File.ReadAllBytes(save.SavePath+".sqlite");
        using var locked=new FileStream(save.SavePath+".sqlite",FileMode.Open,FileAccess.Read,FileShare.Read);
        loaded.ShiftTicks++;
        try{file.Write(loaded);throw new Exception("fault not injected");}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        Check(File.ReadAllBytes(save.SavePath).SequenceEqual(original) &&
            File.ReadAllBytes(save.SavePath+".sqlite").SequenceEqual(database),"rollback damaged previous version");
        using var invalid=new CampaignChecks.TestWorld();
        File.WriteAllText(invalid.SavePath,"{}");
        Reject(()=>invalid.File.Read(w.WorldId));
        Check(File.ReadAllText(invalid.SavePath)=="{}","corrupt world rewritten");
        Console.WriteLine("PASS legacy calendar, 180/60 min days, empty pause, real timers, rollback refusal, publication fault preserved JSON and SQLite, corrupt source unchanged");
    }

    public static void Run()
    {
        foreach(int mode in Enumerable.Range(0,5))
        {
            var r=ExpeditionRules.Preset(mode);
            int need=new[]{80,100,120,120,100}[mode],loot=new[]{120,100,80,60,100}[mode];
            Check(r.Hunger==need && r.Thirst==need && r.Fatigue==need && r.Food==loot && r.Water==loot &&
                r.Medicine==loot && r.KeepGear==(mode==0) && r.Difficulty==1 && r.DayMinutes==180,"preset");
            if(mode==4)r=r with {Hunger=71,Thirst=84,Fatigue=120,Food=111,Water=87,Medicine=154};
            using var save=new CampaignChecks.TestWorld();
            var w=Create(r);
            var p=w.Connect("a");w.Connect("b");
            save.File.Write(w,false);
            var copy=save.File.Read(w.WorldId);
            Check(copy.Rules==r && copy.Players.Count==2,"reload");
            Reject(()=>save.File.Read(Guid.NewGuid()));
            Reject(()=>ExpeditionRules.Apply(copy,ExpeditionRules.Preset(4),false,false));
            ExpeditionRules.Apply(copy,ExpeditionRules.Preset(4) with {Food=77},true,false);
            save.File.Write(copy);copy=save.File.Read(w.WorldId);
            Check(copy.RuleHistory.Single().Before==r && copy.Rules!.Food==77,"owner history");
            using var doc=JsonDocument.Parse(File.ReadAllBytes(save.SavePath));
            var preview=doc.RootElement.GetProperty("preview");
            var heroes=preview.GetProperty("heroes");
            Check(preview.GetProperty("group").GetInt32()==2 && preview.GetProperty("garageLevel").GetInt32()==w.Locker!.Garage.Level &&
                heroes.GetArrayLength()==2 && heroes[0].GetProperty("id").GetInt32()==p.Id &&
                heroes[0].GetProperty("name").GetString()==p.Name && heroes[0].GetProperty("generation").GetInt32()==1 &&
                heroes[0].GetProperty("jacket").GetBoolean() && heroes[0].GetProperty("backpack").GetBoolean() &&
                heroes[0].GetProperty("armored").GetBoolean() && !heroes[0].GetProperty("pouch").GetBoolean(),"preview");
            foreach(var rule in new[]{r,save.File.Read().RuleHistory.Single().Before})
            foreach(int old in new[]{64,100,52,35})
            {
                int limit=rule.KeepGear?200:400;
                Check(Enumerable.Range(0,10000).Count(i=>rule.Trophy(old,i))==limit &&
                    rule.Trophy(old,limit-1) && !rule.Trophy(old,limit) &&
                    rule.Integrity(83)==(rule.KeepGear?20:83) && rule.Roll(80,999),"trophy threshold");
            }
            Console.WriteLine($"PASS mode={mode} needs={r.Hunger}/{r.Thirst}/{r.Fatigue} finds={r.Food}/{r.Water}/{r.Medicine} keep={r.KeepGear} reload preview owner history identity trophy");
        }
        TimeAndIntegrity();Trophies(false);Trophies(true);
        foreach(int from in new[]{0,1})foreach(int to in new[]{0,1})
        {
            PersistentWeapon(from,to);
            PersistentWeapon(from,to,39);
        }
        foreach(int legacy in Enumerable.Range(0,3))
        {
            using var save=new CampaignChecks.TestWorld();
            var w=Create(new(legacy,true));
            var json=JsonSerializer.SerializeToNode(w,JsonSerializerOptions.Web)!;
            json["rules"]=new System.Text.Json.Nodes.JsonObject{{"difficulty",legacy},{"keepGear",true}};
            json.AsObject().Remove("preview");
            File.WriteAllText(save.SavePath,json.ToJsonString());
            var original=File.ReadAllBytes(save.SavePath);
            var copy=save.File.Read(w.WorldId);
            Check(copy.Rules==new ExpeditionRules(legacy,true) && Directory.GetFiles(Path.GetDirectoryName(save.SavePath)!,
                "*.legacy-*.bak").Any(file=>File.ReadAllBytes(file).SequenceEqual(original)),"legacy migration");
            Console.WriteLine($"PASS legacy={legacy} no metadata backup preserved");
        }
        foreach(int percent in new[]{1,100,200,300})
        {
            var w=Create(ExpeditionRules.Preset(4) with {Food=percent,Water=percent==300?100:percent,Medicine=percent==300?200:percent});
            var player=w.Connect("a");var old=w.Locker!.Create("aid",2);player.Stash.Add(old);
            var m=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,1);
            m.Caches=Enumerable.Range(1,90).Select(id=>new Cache{Id=id,Kind="cabinet",Items=[w.Locker!.Create("aid")]}).ToList();
            FieldSupply.Stock(w.Locker!,m,w.Rules!);
            var items=m.Caches.SelectMany(c=>c.Items).ToArray();
            int Count(string key)=>items.Where(i=>i.Key==key).Sum(i=>i.Qty);
            Check(items.DistinctBy(i=>i.Id).Count()==items.Length && (percent==1?
                Count("ration")<5 && Count("water")<5 && Count("aid")<10:
                Count("ration")==30*percent/100 && Count("water")==30*w.Rules!.Water/100 && Count("aid")==90*w.Rules.Medicine/100),"finds");
            w.Maps.Add(m.Id,m);
            ExpeditionRules.Apply(w,ExpeditionRules.Preset(1),true,false);
            w.Enter(player,m);
            Check(player.Grid!.Total("aid")==1 && player.Grid.Total("bandage")==1 &&
                player.Grid.Total("ammo")==60 && player.Stash.Single()==old &&
                m.Caches.SelectMany(c=>c.Items).SequenceEqual(items),"recalculated stock or starting kit");
            Reject(()=>ExpeditionRules.Apply(w,ExpeditionRules.Preset(2),true,false));
            Console.WriteLine($"PASS stock={percent} food={Count("ration")} water={Count("water")} medicine={Count("aid")}");
        }
        foreach(int mode in new[]{0,1,2,3})foreach(bool pair in new[]{false,true})Death(mode,pair);
    }
}

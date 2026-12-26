using System.Text.Json;
using Sdvig;

public static class UI05StorageExtra
{
    static void Check(bool ok,string condition)
    {
        if(!ok)throw new InvalidOperationException("UI05 extra "+condition);
        Console.WriteLine("PASS UI05 extra "+condition);
    }
    static World Fresh()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
        DistrictJobs.Migrate(w);
        w.Connect("owner");w.Connect("partner");
        return w;
    }
    static JsonElement Packet(World w,Player p)=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,p,null));
    static string? Act(World w,Player p,string type,int id=0,int line=0,string text="",string? receipt=null,Transfer? stock=null)=>
        Commands.Apply(w,p,new(type,id,p.BagRevision,text,Stock:stock,Line:line,OperationId:receipt));
    static string? Move(World w,Player p,string verb,int id,int box,int other=0)=>
        Act(w,p,"loot",text:verb,stock:new(Item:id,Other:other,Box:box,Ver:w.Locker!.Revision));
    public static void Fill(World w)
    {
        var p=w.Players.Values.Single(q=>q.Id==1);
        var l=w.Locker!;
        var hidden=l.Create("relayUnit");
        Check(!p.Studied.Contains(hidden.Key) && BaseStorage.TryDeposit(l,p,hidden,false),"unidentified relay id="+hidden.Id);
        int cells=100+20*l.StashLevels.GetValueOrDefault(p.Id);
        int free=cells-p.Stash.Sum(i=>i.Width*i.Height);
        for(int i=0;i<free;i++)
            if(!BaseStorage.TryDeposit(l,p,l.Create("lamp"),false))throw new InvalidOperationException("Unfilled stash");
        Check(p.Stash.Sum(i=>i.Width*i.Height)==cells && !BaseStorage.TryDeposit(l,p,new(l.Next,"lamp"),false),
            $"full fixture player={p.Id} cells={cells} entries={p.Stash.Count}");
    }
    public static void FillFile(string directory)
    {
        var fixture=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(directory,"fixture.json")));
        if(fixture.GetProperty("mode").GetString()!="storage")throw new InvalidDataException("Expected a storage fixture.");
        var id=Guid.ParseExact(fixture.GetProperty("world").GetString()!,"N");
        var file=new WorldFile(Path.Combine(directory,"world.json"));
        var w=file.Read(id);
        if(w.Players.Count!=4 || w.Players.Values.Any(p=>p.Zone!=0 || !p.Stash.Any(i=>i.Key=="case_med")))
            throw new InvalidDataException("Expected a fresh UI05 storage fixture.");
        Fill(w);
        file.Write(w);
        var loaded=file.Read(id);
        Check(loaded.Players.Values.Single(p=>p.Id==1).Stash.Sum(i=>i.Width*i.Height)==100,
            "full storage fixture saved and reloaded world="+id.ToString("N"));
    }
    static IEnumerable<JsonElement> Tree(JsonElement value)
    {
        yield return value;
        if(value.TryGetProperty("children",out var children) && children.ValueKind==JsonValueKind.Array)
            foreach(var child in children.EnumerateArray())foreach(var i in Tree(child))yield return i;
    }
    static int Id(JsonElement item)=>item.GetProperty("id").GetInt32();
    static void Snapshot()
    {
        var w=Fresh();UI05StorageTests.Seed(w);Fill(w);
        var p=w.Players["owner"];var l=w.Locker!;
        var coords=p.Stash.Select(i=>(i.Id,i.Col,i.Row,i.Turned)).ToArray();
        var packet=Packet(w,p);
        var own=packet.GetProperty("personal").EnumerateArray().SelectMany(Tree)
            .Concat(packet.GetProperty("bag").EnumerateArray().Where(i=>Id(i)>0).SelectMany(Tree))
            .Concat(packet.GetProperty("carriers").EnumerateArray().SelectMany(Tree))
            .Append(packet.GetProperty("ruck")).ToArray();
        var source=p.Stash.Concat(p.Stash.SelectMany(i=>i.Contents??[])).Concat(p.Prepared).Concat(p.Carriers).Append(p.BagItem!).ToDictionary(i=>i.Id);
        Check(own.Select(Id).Distinct().Count()==own.Length && source.Keys.Order().SequenceEqual(own.Select(Id).Order()) &&
            own.All(i=>i.GetProperty("qty").GetInt32()==source[Id(i)].Qty),"full snapshot unique item ids and quantities across containers and gear");
        var hidden=own.Single(i=>source[Id(i)].Key=="relayUnit");
        Check(hidden.GetProperty("key").GetString()=="unknown" && !hidden.GetProperty("known").GetBoolean() &&
            new[]{"price","storageValue","integrity","construction","crafting","caliber","links"}.All(k=>!hidden.TryGetProperty(k,out _)),
            "unknown item has no private characteristics");
        int Display(JsonElement i)=>i.GetProperty(i.GetProperty("known").GetBoolean()?"storageValue":"estimate").GetInt32();
        int expected=source.Values.Sum(i=>(Goods.LocalBuyback(i with {Contents=null})+5000)/10000*10000);
        int categories=own.GroupBy(i=>i.GetProperty("key").GetString()).Sum(g=>g.Sum(Display));
        Check(categories==expected && own.Sum(Display)==expected && coords.SequenceEqual(p.Stash.Select(i=>(i.Id,i.Col,i.Row,i.Turned))),
            $"server estimates at rank 0 grouped by item key={categories} unique={source.Count} qty={source.Values.Sum(i=>i.Qty)}");
        Console.WriteLine("UI05 extra inventory "+string.Join(" ",own.Select(i=>$"{Id(i)}:{i.GetProperty("key").GetString()}:{i.GetProperty("qty").GetInt32()}:{Display(i)}")));
        Check(!Packet(w,w.Players["partner"]).GetProperty("personal").EnumerateArray().SelectMany(Tree).Any(i=>source.ContainsKey(Id(i))),
            "no foreign stash ids");
        var issue=l.Returns[p.Id].Single();
        Check(Act(w,p,"storageClaim",issue.Id)!=null && l.Returns[p.Id].Single()==issue,"complete stash retains issue");
    }
    static void Rights()
    {
        var w=Fresh();var a=w.Players["owner"];var b=w.Players["partner"];var l=w.Locker!;
        var bolts=l.Create("bolts",6);var wire=l.Create("wire");l.Items.Add(bolts);b.Stash.Add(wire);
        Check(Act(w,a,"storageRights",b.Id,14)==null && Move(w,b,"transfer",wire.Id,-1)!=null &&
            b.Stash.Single()==wire && Move(w,b,"transfer",bolts.Id,0)==null,"deposit denied with withdrawal enabled");
        Check(Act(w,a,"storageRights",b.Id,13)==null && Move(w,b,"transfer",bolts.Id,-1)==null &&
            Move(w,b,"transfer",bolts.Id,0)!=null && l.Total("bolts")==6,"withdrawal denied with deposit enabled");
        Check(Act(w,a,"storageReserve",bolts.Id,2)==null && l.Total("bolts")==4 &&
            Packet(w,b).GetProperty("storage").GetProperty("reserved")[0].GetProperty("qty").GetInt32()==2,
            "visible reserved=2 free=4 total=6");
        Check(Act(w,b,"storageReserve",bolts.Id)==null && Move(w,b,"transfer",bolts.Id,0)!=null && l.Total("bolts")==6,
            "release retains withdrawal denial");
        var shell=l.Create("case_med") with {Contents=[]};
        Check(BaseStorage.TryDeposit(l,b,shell,false) && Act(w,b,"storageCase",shell.Id,text:"Личные медикаменты",stock:new(Code:"База"))==null &&
            Act(w,b,"storagePin",wire.Id)==null && Act(w,b,"storageLock",wire.Id)==null &&
            Act(w,b,"storageReserve",bolts.Id,3)==null,"case caption, mark, separate pin and lock");
        using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);
        w=save.File.Read();l=w.Locker!;b=w.Players["partner"];
        Check(l.Data05.Marks[shell.Id]=="База" && b.Stash.Single(i=>i.Id==shell.Id).Title=="Личные медикаменты" &&
            b.Pinned.Contains(wire.Id) && l.Data05.Locks.Contains(wire.Id) && l.Total("bolts")==3 &&
            !UI05Storage.Allowed(l,b,2) && Move(w,b,"transfer",wire.Id,-1)!=null &&
            Act(w,b,"storageLock",wire.Id)==null && Move(w,b,"transfer",wire.Id,-1)==null,
            "reload preserves rights, reserve, mark, pin and lock; unpin not required for manual transfer");
    }
    static void Issues()
    {
        var w=Fresh();var a=w.Players["owner"];var b=w.Players["partner"];var l=w.Locker!;
        var first=l.Create("lamp");var next=l.Create("lamp");var other=l.Create("metal",8);
        UI05Storage.Issue(w,a.Id,first,"Напарник");UI05Storage.Issue(w,a.Id,next,"Напарник");UI05Storage.Issue(w,a.Id,other,"Проект");
        for(int i=0;i<99;i++)a.Stash.Add(l.Create("metal",8));
        string group="Напарник|"+l.Data05.Sources[first.Id].Date;
        Check(Act(w,b,"storageClaim",first.Id)!=null && Act(w,a,"storageClaim",text:group)==null &&
            l.Returns[a.Id].SequenceEqual(new[]{next,other}) && l.Data05.Sources.ContainsKey(next.Id) &&
            a.Stash.Single(i=>i.Id==first.Id).Key=="lamp","partial group claim keeps dated remainder and separate source");
        a.Stash.RemoveRange(0,2);
        Check(Act(w,a,"storageClaim",text:group)==null && l.Returns[a.Id].Single()==other &&
            Act(w,a,"storageClaim")==null && l.Returns[a.Id].Count==0 && Act(w,a,"storageClaim")!=null,
            "group then all then replay");
        var material=l.Create("wire");UI05Storage.Issue(w,0,material,"Гараж");
        var second=new Command("storageClaim",material.Id,b.BagRevision,Line:1);
        Check(Act(w,a,"storageClaim",material.Id,1)==null && Commands.Apply(w,b,second)!=null &&
            l.Items.Count(i=>i.Id==material.Id)==1 && l.Data05.Common.Count==0,"sequential competing common requests, one id");
    }
    static void CasePersistence()
    {
        var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
        string[] samples=["aid","ammo","plant_disk","horizon","plant_spanner","ks-m","standard","plant_notebook","plant_keys"];
        var ids=new Dictionary<int,int>();
        for(int n=0;n<samples.Length;n++)
        {
            var pattern=StashCases.Patterns[n];
            Check(StashCases.Grant(w,p,pattern)==null,"grant "+pattern.Shell.Key);
            var shell=p.Stash.Single(i=>i.Key==pattern.Shell.Key);
            var item=l.Create(samples[n],parts:n==5?Armory.Starter():null,loaded:n is 5 or 6?0:-1);
            Check(BaseStorage.TryDeposit(l,p,item,false) && Move(w,p,"casePut",item.Id,-1,shell.Id)==null,
                $"valid sample {shell.Key} shell={shell.Id} child={item.Id}");
            ids.Add(shell.Id,item.Id);
        }
        using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);
        w=save.File.Read();p=w.Players["owner"];
        var stored=p.Stash.Select(i=>(i.Id,i.Col,i.Row,i.Turned,i.Contents!.Single().Id)).ToArray();
        Check(stored.Length==9 && stored.All(x=>ids[x.Item1]==x.Item5),"all nine valid case payloads survive world validation");
        foreach(var pair in ids)
            Check(Move(w,p,"transfer",pair.Key,-1)!=null && Move(w,p,"prepare",pair.Key,-1)!=null &&
                Move(w,w.Players["partner"],"caseTake",pair.Value,-1,pair.Key)!=null,
                "reloaded case limited to owner stash id="+pair.Key);
        Check(stored.SequenceEqual(p.Stash.Select(i=>(i.Id,i.Col,i.Row,i.Turned,i.Contents!.Single().Id))),
            "rejected requests preserve all nine coordinates and contents");
    }
    static void Npc(bool died)
    {
        var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
        var pack=l.Create("bag20") with {Integrity=85,Dirt=14,Wet=7};
        p.Prepared.Add(pack);
        var quote=Packet(w,p).GetProperty("storage").GetProperty("policies").EnumerateArray().Single(q=>Id(q)==pack.Id);
        int price=Goods.Worth(pack)/10;
        long balance=p.Wallet;
        var request=new Command("storageInsure",pack.Id,p.BagRevision,OperationId:"original");
        Check(quote.GetProperty("price").GetInt32()==price && quote.GetProperty("kit").GetBoolean() &&
            Commands.Apply(w,p,request)==null && Commands.Apply(w,p,request)==null && p.Wallet==balance-price,
            $"same kit quote and context charge id={pack.Id} premium={price}");
        p.Prepared.Clear();
        UI05Storage.Lost(w,[pack]);
        var npc=Target.At(1,"drone",1,1,100);npc.Grade=1;npc.PackSize=5;
        npc.Rival!.WeaponLost=true;npc.Rival.Account=new(){Pack=pack with {Integrity=33}};
        // Fix the scenario seed so the ordinary 35% pack drop is exercised by Salvage.Retire.
        int seed=Enumerable.Range(1,100).First(s=>{
            var rng=new Random(s*397+npc.Id*151+71);rng.Next(10000);return rng.Next(10000)<3500;
        });
        var map=new Sector{Id=901,Seed=seed,Region=1,Targets=[npc],Patrols=[new Patrol{Id=1}],Caches=[]};
        w.Maps.Add(map.Id,map);
        if(died)npc.Hp=0;
        Salvage.Retire(w,map,npc);
        Check(map.Caches.SelectMany(c=>c.Items).Any(i=>i.Id==pack.Id)==died && npc.Settled==died &&
            !l.Returns.ContainsKey(p.Id) && l.Data05.Pending.ContainsKey(pack.Id),
            $"prepared NPC possession, production retirement seed={seed} died={died} before close");
        UI05Storage.Close(w);
        var visible=Packet(w,p).GetProperty("storage").GetProperty("history").EnumerateArray().Select(e=>e.GetProperty("status").GetString()).ToArray();
        Check(visible.SequenceEqual(new[]{"Застраховано","Ожидается завершение вылазки",died?"Возвращено по страховке":"Не возвращено"}) &&
            !l.Data05.Policies.ContainsKey(pack.Id) && !l.Data05.Pending.ContainsKey(pack.Id) &&
            !Packet(w,w.Players["partner"]).GetProperty("storage").GetProperty("history").EnumerateArray().Any(),
            "private status only, policy consumed died="+died);
        if(!died)
        {
            Check(!l.Returns.ContainsKey(p.Id) && npc.Rival.Account.Pack?.Id==pack.Id,"surviving NPC keeps single instance");
            return;
        }
        Check(l.Returns[p.Id].Single()==pack && !map.Caches.SelectMany(c=>c.Items).Any(i=>i.Id==pack.Id) &&
            Act(w,p,"storageClaim",pack.Id)==null && Commands.Apply(w,p,request)==null &&
            !l.Data05.Policies.ContainsKey(pack.Id) && p.Wallet==balance-price,"loss condition retained and stale paid request not renewed");
        Check(Act(w,p,"storageInsure",pack.Id,receipt:"second")==null && p.Wallet==balance-2*price &&
            l.Data05.Policies[pack.Id]==p.Id,"new policy charged once after first loss");
    }
    static void Rewards()
    {
        var all=StashCases.Patterns.Select(x=>x.Shell.Key).Order().ToArray();
        string[] At(IEnumerable<int> stages)=>stages.SelectMany(stage=>Enumerable.Range(0,4)
            .Select(shop=>StashCases.Reward(shop,stage)?.Shell.Key)).OfType<string>().Distinct().Order().ToArray();
        Check(At(Enumerable.Range(0,5)).SequenceEqual(all) && At(Enumerable.Range(6,8).Where(StashCases.Hard)).SequenceEqual(all),
            "all nine story and hard repeat rewards reachable");
        var w=Fresh();var p=w.Players["owner"];var seat=p.Relations!.Seats[0];
        foreach(var stage in new[]{4,10})
        {
            seat.Stage=stage;
            var job=Factions.Current(0,seat);
            var selection=new Transfer(Box:-1,Other:stage,Slot:0,Ver:w.Locker!.Revision);
            Check(Act(w,p,"loot",text:"join",stock:selection)==null,"join case_tools stage "+stage);
            Factions.Record(w,p,job.Event,job.Target);
            Check(Act(w,p,"loot",text:"collect",stock:selection)==null &&
                Act(w,p,"loot",text:"collect",stock:selection)!=null &&
                p.Stash.Count(i=>i.Key=="case_tools")== (stage==4?1:2),"earn tools case once stage "+stage);
        }
    }
    static void Outings()
    {
        var w=Fresh();var p=w.Players["owner"];var l=w.Locker!;
        var pack=l.Create("bag20");p.BagItem=pack;p.PackWidth=5;w.ShiftTicks=12;
        Check(Act(w,p,"storageInsure",pack.Id)==null && l.Data05.History.Single() is {Tick:12,Outing:0},
            "premium at authoritative tick outside raid");
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,w.Rules!.Difficulty);w.Maps.Add(map.Id,map);
        for(int i=1;i<=3;i++)
        {
            w.ShiftTicks+=30;
            w.Enter(p,w.Maps[map.Id]);
            w.Return(p,i<3,i==3);
            var entries=l.Data05.History.Where(h=>h.Id==pack.Id && h.Outing==i).ToArray();
            Check(entries.Length==(i==3?3:1) && entries[0].Status=="Застраховано" && entries[0].Tick==w.ShiftTicks &&
                (i<3 || entries[1].Status=="Ожидается завершение вылазки" && entries[2].Status=="Возвращено по страховке"),
                $"history outing={i} item={pack.Id} tick={w.ShiftTicks} entries={entries.Length}");
        }
        using var save=new CampaignChecks.TestWorld();save.File.Write(w,false);
        var loaded=save.File.Read();
        Check(loaded.Locker!.Data05.CurrentOuting==4 && loaded.Locker.Data05.History.SequenceEqual(l.Data05.History) &&
            Packet(loaded,loaded.Players["owner"]).GetProperty("storage").GetProperty("history").EnumerateArray()
                .Select(h=>h.GetProperty("outing").GetInt32()).SequenceEqual(new[]{0,1,2,3,3,3}),"outings persisted and visible");
    }
    static void VehicleExit()
    {
        var w=Fresh();var a=w.Players["owner"];var b=w.Players["partner"];var l=w.Locker!;
        var pack=l.Create("bag20") with {Integrity=85,Dirt=14,Wet=7};
        a.BagItem=pack;a.PackWidth=5;
        long wallet=a.Wallet;int premium=Goods.Worth(pack)/10;
        var payment=new Command("storageInsure",pack.Id,a.BagRevision,OperationId:"cargo-policy");
        Check(Commands.Apply(w,a,payment)==null && a.Wallet==wallet-premium,"vehicle premium once id="+pack.Id+" amount="+premium);
        var map=RegionLayout.Build(w.NextMap++,Routes.Get(1),8867,w.Rules!.Difficulty);w.Maps.Add(map.Id,map);
        w.Enter(a,map);w.Enter(b,map);w.Return(a,false,true);
        // The vehicle storage state is prepared. Death, pending loss, final exit and settlement use the game paths.
        var box=map.Caches!.Single(c=>c.Items.Any(i=>i.Id==pack.Id));
        var dropped=box.Items.Single(i=>i.Id==pack.Id);
        box.Items.Remove(dropped);box.Revision++;box.Discovered=Math.Min(box.Discovered,box.Items.Count);
        l.Data05.VehicleCargo.Add(dropped with {Owner=0});
        void CheckLocation(string phase)
        {
            Salvage.CheckWorld(w); // The shared item ID set includes VehicleCargo, player inventories, caches and both queues.
            Check(l.Data05.VehicleCargo.Single()==pack && !l.Returns.Values.SelectMany(q=>q).Concat(l.Data05.Common).Any(i=>i.Id==pack.Id)
                && a.Wallet==wallet-premium,$"vehicle {phase} id={pack.Id} vehicle=1 issues=0 wallet={a.Wallet} tick={w.ShiftTicks}");
        }
        CheckLocation("prepared");
        using var prepared=new CampaignChecks.TestWorld();prepared.File.Write(w,false);
        w=prepared.File.Read();l=w.Locker!;a=w.Players["owner"];b=w.Connect("partner");
        CheckLocation("loaded before last exit");
        Check(b.Zone==map.Id && l.Data05.Pending.ContainsKey(pack.Id) && l.Data05.Policies[pack.Id]==a.Id &&
            l.Data05.History.Last(h=>h.Id==pack.Id).Status=="Ожидается завершение вылазки","vehicle policy pending before final exit");
        w.Return(b,true);
        CheckLocation("after last World.Return");
        Check(b.Zone==0 && l.Data05.CurrentOuting==2 && !l.Data05.Pending.ContainsKey(pack.Id) &&
            !l.Data05.Policies.ContainsKey(pack.Id) && l.Data05.History.Last(h=>h.Id==pack.Id).Status=="Не возвращено",
            "vehicle settlement exhausted policy without return");
        using var settled=new CampaignChecks.TestWorld();settled.File.Write(w,false);
        w=settled.File.Read();l=w.Locker!;a=w.Players["owner"];
        Check(Commands.Apply(w,a,payment)==null && !l.Data05.Policies.ContainsKey(pack.Id) &&
            l.Data05.History.Count(h=>h.Id==pack.Id && h.Outing==0)==1,"vehicle retry after restart no second charge");
        CheckLocation("settled reload and replay");
    }
    public static void Run()
    {
        Snapshot();Rights();Issues();CasePersistence();Npc(false);Npc(true);Rewards();Outings();VehicleExit();
    }
}

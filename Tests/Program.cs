using Sdvig;
using static Sdvig.Physics;
if(args is ["--ui07-relocate",var path07,"garage"]){LootChecks.Relocate07(path07);return;}
if(args is ["--ui07-garage"]){LootChecks.GarageProgression();return;}
if(args is ["--ui07"]){LootChecks.EarlyChecks();return;}
if(args is ["--ui08"]){LootChecks.HubAccess();LootChecks.FullCampaign08();return;}
if(args is ["--ui08-patrol"]){LootChecks.PatrolDelivery08();return;}
if(args is ["--ui06-atlas"]){UI06AtlasTests.Run();return;}
if(args is ["--ui06-comms"]){UI06CommsTests.Run();return;}
if(args is ["--ui05-restore",var restore05]){UI05ReturnPair.Restore(restore05);return;}
if(args is ["--ui05-return",var dir05,var pairPort05]){UI05ReturnPair.Seed(dir05,int.Parse(pairPort05));return;}
if(args is ["--ui05-audit",var audit05]){UI05ReturnPair.Audit(audit05);return;}
if(args is ["--ui05-join"]){UI05Join.Run();return;}
if(args is ["--ui05-extra"]){UI05StorageExtra.Run();return;}
if(args is ["--ui05-fill",var fill05]){UI05StorageExtra.FillFile(fill05);return;}
if(args is ["--ui05-coop-world",var root05,var port05,var mode05]){LootChecks.Coop05(root05,int.Parse(port05),mode05);return;}
if(args is ["--ui05-storage"]){UI05StorageTests.Run();return;}
if(args is ["--ui05-coop"]){UI05CoopTests.Run();return;}
if(args is ["--ui04-med",var med04,var medPort04]){LootChecks.Pair04(med04,int.Parse(medPort04),medical:true);return;}
if(args is ["--ui04-base",var base04,var basePort04]){LootChecks.Pair04(base04,int.Parse(basePort04),true);return;}
if(args is ["--ui04-inventory"]){Sdvig.Tests.UI04Inventory.Run();return;}
if(args is ["--ui04-search"]){LootChecks.UI04Search();return;}
if(args is ["--ui04-legacy",var file04]){LootChecks.UI04Legacy(file04);return;}

if(args is ["--ui04-world",var root04,var port04]){LootChecks.Pair04(root04,int.Parse(port04));return;}
if(args is ["--ui04-audit",var save04]){LootChecks.Audit04(save04);return;}

if(args is ["--ai2032", ..]){Ai2032.Run(args.Skip(1).ToArray());return;}
if(args is ["--ai2031", ..]){Ai2031.Run(args.Skip(1).ToArray());return;}
if(args is ["--ui02"]){Ui02Checks.Run();return;}
if(args is ["--gear203"]){Gear203.Run();return;}
if(args is ["--npc203"]){Npc203.Run();return;}
if(args is ["--backup203"]){await Backup203.Run();return;}
if(args is ["--coop204"]){await Online.Coop204();return;}
if(args is ["--patrol204"]){Patrol204.Run();return;}
if(args is ["--patrol204",var layout204]){Patrol204.Run(layout204);return;}
if(args is ["--return203"]){await Return203.Run();return;}
if(args is ["--tx203", ..]){await Tx203.Run(args);return;}
if(args is ["--sqlite203"]){LootChecks.Sqlite203();return;}
if(args is ["--unity-raid",var folder]){Online.PrepareUnityRaid(folder);return;}
if(args is ["--raid-loop"])
{
    LootChecks.RepeatFreeKit();
    LootChecks.ProspectorUnlock();
    PatrolContractRecoveryChecks.Run();
    DistrictRefreshReconnectChecks.Run();
    LootChecks.RescueExit();
    DistrictPartnerDeliveryChecks.Run();
    await Online.CoopDelivery();
    await Online.OfflineDistrictPayout();
    await Online.RescuePeers();
    await Online.RescueBoundaryPeers();
    await Online.NpcFirstFind();
    Console.WriteLine("PASS raid loop");
    return;
}
if(args is ["--prospector-unlock"]){LootChecks.ProspectorUnlock();Console.WriteLine("PASS prospector unlock");return;}
if(args is ["--offline-payout"]){await Online.OfflineDistrictPayout();return;}
if(args is ["--q202"]){await Online.PrivateTradeQuotes();return;}
if(args is ["--e202"]){DistrictJobChecks.Settlements();DistrictJobChecks.SettlementTrade();DistrictPartnerDeliveryChecks.Run();return;}
if(args is ["--p202"]){DistrictRewardChecks.Run();return;}
if(args is ["--raid-team"]){PatrolAidPostChecks.Run();await Online.OfflineDistrictPayout();return;}
if(args is ["--combat-reconnect"]){await Online.CombatReconnect();return;}
if(args is ["--campaign-slice"])
{
    PatrolDecisionChecks.Run();
    PatrolBudgetChecks.Run();
    BackgroundPatrolChecks.Run();
    Console.WriteLine("PASS patrol decisions");
    SqliteWorldChecks.Run();
    Console.WriteLine("PASS SQLite recovery");
    BaseStorageChecks.Run();
    LootChecks.SpecializedCases();
    Console.WriteLine("PASS storage");
    return;
}

if(args is ["--settlement-events"]){SettlementEvents.Export();return;}
if(args is ["--settlement-live-drive"]){SettlementVehicleChecks.Run();return;}
if(args is ["--settlement-lab"]){SettlementChecks.Run();return;}
if(args is ["--check-district",var layoutFile])
{
    try { SettlementChecks.CheckLayout(layoutFile); }
    catch(Exception e) when(e is InvalidDataException or IOException or System.Text.Json.JsonException
        or KeyNotFoundException or InvalidOperationException or FormatException)
    {
        Console.Error.WriteLine($"{layoutFile}: {e.Message}");
        Environment.ExitCode=1;
    }
    return;
}
if(args is ["--actor-actions"])
{
    LootChecks.Packing();
    LootChecks.Selection();
    LootChecks.Contest();
    LootChecks.Trophy();
    LootChecks.Save();
    Console.WriteLine("PASS  Actor actions: packing, selection, contest, trophy, save");
    return;
}

if(args is ["--survey-world",var surveyDir,var surveyPort]){LootChecks.CareWorld(surveyDir,int.Parse(surveyPort),true,true);return;}
if(args is ["--tour-world",var tourDir,var tourPort]){LootChecks.CareWorld(tourDir,int.Parse(tourPort),true,true,quiet:true);return;}
if(args is ["--cross-world",var crossDir,var crossPort]){LootChecks.CareWorld(crossDir,int.Parse(crossPort),true,quiet:true);return;}
if(args is ["--kit-world" or "--solo-world" or "--areas-world",var fieldDir,var fieldPort])
{
    LootChecks.CareWorld(fieldDir,int.Parse(fieldPort),true,field:args[0].Split('-')[2]);return;
}
if(args is ["--air-world" or "--air-view-world" or "--air-loot-world",var airDir,var airPort])
{
    string mode=args[0] switch {"--air-world"=>"order","--air-loot-world"=>"loot",_=>"view"};
    LootChecks.CareWorld(airDir,int.Parse(airPort),true,true,flight:mode);return;
}
if(args is ["--trade-world",var tradeDir,var tradePort]){LootChecks.CareWorld(tradeDir,int.Parse(tradePort),true);return;}
if(args is ["--rifle-world",var pairDir,var pairPort]){LootChecks.CareWorld(pairDir,int.Parse(pairPort),rangePair:true);return;}
if(args is ["--ui03-hit-world",var hitDir03,var hitPort03]){LootChecks.UI03HitWorld(hitDir03,int.Parse(hitPort03));return;}
if(args is ["--ui03-wheel-world",var wheelDir03,var wheelPort03]){LootChecks.UI03WheelWorld(wheelDir03,int.Parse(wheelPort03));return;}
if(args is ["--ui03-kit-world",var kitDir03,var kitPort03]){LootChecks.CareWorld(kitDir03,int.Parse(kitPort03),field:"kit03");return;}
if(args is ["--ui03-world",var careDir,var carePort,var careCase]){LootChecks.CareWorld(careDir,int.Parse(carePort),ui03:careCase);return;}
if(args is ["--care-world",var dataDir,var testPort]){LootChecks.CareWorld(dataDir,int.Parse(testPort));return;}
if (args is ["--proof-world",var scenario,var root]) { LootChecks.ProofWorld(scenario,root); return; }
if (args is ["--campaign-art",var output]) { CampaignChecks.Art(output); return; }
if (args is ["--refactor"]) { HubChecks.Run(); DistrictJobChecks.Run(); UnifiedTradeChecks.Run(); Console.WriteLine("PASS  Hub, district jobs and unified trade");return; }
if (args is ["--terrain"]) {LootChecks.Terrain();Console.WriteLine("PASS  Terrain");return;}
if (args is ["--stock"]) {LootChecks.SupplyBalance();LootChecks.AidPriority();Console.WriteLine("PASS  Stock");return;}
if (args is ["--bags"]) {LootChecks.FieldBags();Console.WriteLine("PASS  Field bags");return;}
if (args is ["--tempo"]) {LootChecks.RifleCadence();Console.WriteLine("PASS  Range timing");return;}
if (args is ["--draft"]) {LootChecks.Drawing();Console.WriteLine("PASS  Draft");return;}
if (args is ["--trade"]) {LootChecks.PersonalTrade();Console.WriteLine("PASS  Trade");return;}
if (args is ["--care"]) {LootChecks.RescueExit();LootChecks.AidStates();LootChecks.FieldTreatment();LootChecks.Clothing();Console.WriteLine("PASS  Care");return;}
if (args is ["--equal-walk"]) {MotionChecks.EqualWalk();MotionChecks.Traverse();Console.WriteLine("PASS movement");return;}
if (args is ["--weapon-cycle"]) {OutingChecks.Rivals();OutingChecks.Occlusion();Console.WriteLine("PASS weapon cycle");return;}
if (args is ["--focus"]) {PatrolChecks.Awareness();return;}
if (args is ["--prizes"]) {PatrolChecks.Prizes();return;}
if (args is ["--groups"]) {PatrolChecks.Groups();return;}
if (args is ["--deliveries"]) {DeliveryChecks.RoutesAndSales();return;}
if (args is ["--air"]) {AirDropChecks.Event();return;}
if (args is ["--air-routes"]) {AirDropChecks.Matrix();return;}
if (args is ["--entrances"]) {ApproachChecks.CheckAll();return;}
if (args is ["--hub"]) {HubChecks.Run();return;}
if (args is ["--collector"]) {CollectorChecks.Run();return;}
if (args is ["--catalog"]) {CatalogChecks.Run();NpcBodyChecks.Run();FactionLinkChecks.Run();Console.WriteLine("PASS catalog, NPC and factions");return;}
if (args is ["--exits"]) {EvacuationChecks.Run();return;}
if (args is ["--field-kit"]) {FieldKitChecks.Run();return;}
if (args is ["--raid-reset"]) {RaidResetChecks.Run();return;}
if (args is ["--network-stats"]) {await Online.NetworkStatistics(Path.Combine("artifacts","network-2.0.3","hub-and-combat.json"));return;}
if (args is ["--coop-delivery"]) {await Online.CoopDelivery();return;}
if (args is ["--kit-peers"]) {await Online.FieldKitPeers();return;}
if (args is ["--air-peers"]) {await Online.AirDropPeers();return;}
if (args is ["--paths"]) {PatrolChecks.WalkGraph();return;}
if (args is ["--soak"]) { await Online.ShiftSoak(); return; }

static void Check(bool success, string what)
{
    if (!success) throw new Exception(what);
}
static void Test(string name, Action test)
{
    test();
    Console.WriteLine($"PASS  {name}");
}

Test("Patrol decisions",PatrolDecisionChecks.Run);
Test("Garage projects and route credit",LootChecks.GarageProgression);
Test("Patrol covering aid",PatrolAidCoverChecks.Run);
Test("Cooperative district deliveries",DistrictPartnerDeliveryChecks.Run);
Test("Joint evacuation with an unconscious partner",LootChecks.RescueExit);
Test("Patrol assistance",PatrolAidChecks.Run);
Test("Leg injury and jumping",LegJumpChecks.Run);
Test("Patrol succession",PatrolCommandChecks.Run);
Test("Loaded jump",LoadedJumpChecks.Run);
Test("Patrol memory after mercy",PatrolMercyChecks.Run);
Test("Jump parity",JumpParityChecks.Run);
Test("Moving reload parity",MovingReloadChecks.Run);
Test("Patrol purchases and budget",PatrolBudgetChecks.Run);
Test("Background patrol delivery",BackgroundPatrolChecks.Run);
Test("SQLite recovery",SqliteWorldChecks.Run);
Test("Campaign storage",BaseStorageChecks.Run);
Test("Specialized cases and rewards",LootChecks.SpecializedCases);
Test("Navigation: 1000 factory visits and 1059 continuous returns",PatrolChecks.WalkGraph);
Test("Prizes: named leader items and worn gear match the encounter, once per save",PatrolChecks.Prizes);
Test("Patrols: 11 layouts, traffic, staff, late arrival, bounded groups and reload",PatrolChecks.Groups);
Test("Deliveries: finite search, ownership, interception, restock and personal purchase",DeliveryChecks.RoutesAndSales);
Test("Air: optional order, flight, local response, persistent shared supplies and settlement",AirDropChecks.Event);
Test("Entrances: no samples or leftover collisions, fresh sites and v16 property",ApproachChecks.CheckAll);
Test("Hub: no yard controls, orders or obstructions, shared raid and saved worlds",HubChecks.Run);
Test("Collector: enclosed passages, both exits, detours and reachable halls",CollectorChecks.Run);
Test("Campaign: ten models, supply variants and animated contact",CatalogChecks.Run);
Test("Campaign: seven NPC health zones",NpcBodyChecks.Run);
Test("Campaign: faction ties, projects and personal effects",FactionLinkChecks.Run);
Test("Evacuation: 66 routes, automatic start, cancellation and safe spawn",EvacuationChecks.Run);
Test("Field kit: two slots, armor, races, automatic solo return and route refresh",FieldKitChecks.Run);
Test("Raid reset: live airdrop, discarded items, teammate crossing, reload and clean map",RaidResetChecks.Run);
Test("Encounters: uncertain contact, distant players, short-lived observations and recall",PatrolChecks.Awareness);
Test("Hub: every entrance, both layouts, identity, distance and independent visits",LootChecks.HubAccess);
Test("Care: stable and assisted recovery, cancellation, dragging, two helpers, single revive, black screen",LootChecks.AidStates);
Test("Wounds: seven independent zones, supplies, loss, crossing, reconnect, validation",LootChecks.FieldTreatment);
Test("Field supplies: split pricing, timed spend, restarts, sealed and protected stacks, free range",LootChecks.SupplyBalance);
Test("Physical pack slot, competing claims, capacity, safe downsizing, death, old saves",LootChecks.FieldBags);
Test("Campaign: fixed sample timing, field supply, consecutive cycles and prior worlds",LootChecks.RifleCadence);
Test("Drafts: private editing, shared plans, stale stock, ownership, trial disconnect and migration",LootChecks.Drawing);
Test("Four factions, standing, personal quotas, demand, papers, hostile recovery and persistence",LootChecks.PersonalTrade);
Test("Gear: 25 variants, issue policy, personal helmet, wear, speed, crossing and service",LootChecks.Clothing);
Test("World slots: identity, fixed settings, recovered kit, trophies, manual unloading and privacy",LootChecks.SlotRules);
Test("Workshop: concurrent batches, flat duration, restart, duplicate and shortage",LootChecks.Batches);
Test("Regions: all eight areas, walkable crossings, buildings, searchable loot and payload sizes",LootChecks.Terrain);
Test("Routes: two players, transit, full bag, no false rewards, save/reconnect, trust and garage",LootChecks.Travel);
Test("Rubles: v11 and v12 migration, recovery, mixed data and reload",LootChecks.CurrencyVersions);
Test("Rubles: one to four contributors, offline pay, spectator credit and failed exit",LootChecks.CrewPay);
Test("Rubles: private sale, public sale, voluntary funding and stale requests",LootChecks.MoneyFlow);
Test("Duty: two owners, three rotating requests, old save, one payout and two more chapters",LootChecks.DutyBoard);
Test("Movement: equal player and NPC walking distance",MotionChecks.EqualWalk);
Test("Movement: jump, landing, crawl, overhead clearance, low props, stairs, reconnect",MotionChecks.Traverse);
Test("Clock: synchronized campaign time, rain, sunset, midnight, idle world, restart",MotionChecks.Time);
Test("Unity campaign: connected yard, shared workshop and independent routes",CampaignChecks.RoundTrip);
Test("Search: timed discovery, visibility, interruption, two players, rejoin and deposit",LootChecks.Discovery);
Test("Weight: load, stack operations, three pack sizes, slowdown cap and recovery",LootChecks.Weight);
Test("Packing: rectangular fit, rotation, partially merged stacks and fragmentation",LootChecks.Packing);
Test("Inventory: drop and heal from selected cell, reject invalid stacks",LootChecks.Selection);
Test("Shared caches: arbitration, revisions, moves, sharing, drops and extraction",LootChecks.Contest);
Test("Trophies: per-actor items, atomic transfer, workshop and template",LootChecks.Trophy);
Test("Stock: restart, parcel footprint, split material, shelf and duplicate rejection",LootChecks.Save);
Test("Campaign: independent capacity, armor, score, handling and view",LootChecks.Balance);
Test("Import: copy both courtyards or browser 0.6, reject overwrite, move tray once",LootChecks.Import);
Test("Sites: cabinets, floor objects, distinct shop stock, approach and one claim",LootChecks.Sites);
Test("Economy: shared recipes, supplier prices, rival claims, restart and atomic cost",LootChecks.Economy);
Test("Shopping list: nested parts, no reservation, new delivery, co-op and completion",LootChecks.Shopping);
Test("Emergency: selected stack, shared credit, metal, parcel and voluntary return",LootChecks.Protection);
Test("Preparation: private stock, team transfer, issue limits, drag, exact weight, restart and duplicate rejection",LootChecks.Preparation);
Test("Aid: clinic, quick heal, cancel, explicit choice and spare supply after extraction",LootChecks.AidPriority);
Test("Recovery: rescue, death, changing markers, two couriers, protected supply, offline delivery and restart",LootChecks.Recovery);
Test("Lift: pass, cancellation, floor, rare deliveries, shared project and free extraction",LootChecks.Lift);
Test("Trade: separate limits, accepted offline credit, nonparticipants and no double restock",LootChecks.PersonalStock);
Test("Barter: complete catalogue, atomic inputs, reputation, missing parts, stale order and prices",LootChecks.Barter);
Test("Merchants: six personal assignments, distinct profiles and normal extraction",LootChecks.PersonalJobs);
Test("Shift: search, medical aid, carried weight, two shared chains and single payouts",LootChecks.PracticeAndOrders);
Test("Career: personal and common progress after restart and rejection of invalid profiles",LootChecks.CareerSave);
if(args is ["--sorties"])return;
Test("Yard 17: different clients share an inspection and resume both levels", YardChecks.Test);
Test("Yard sorting: checkpoint, local desks, handover, shared rewards and restart", YardChecks.Sorting);
Test("0.6 armor, interrupted healing, rescue, solo recovery and emergency return",OutingChecks.Aid);
Test("0.6 inventory limits, partial pickup, separate samples, transfer and stale requests",OutingChecks.InventoryAndSharing);
Test("0.6 contested shipment, shared panel and cancellable alternate evacuation",OutingChecks.Delivery);
Test("0.6 timed stops wait for players, expire and change locations",OutingChecks.Timetable);
Test("0.6 restart preserves rescue and delivery clocks, ground items, health and bag",OutingChecks.Restart);
Test("0.6 human rivals mirror all three loadouts, signal, reload, search and retire",OutingChecks.Rivals);
Test("0.6 solid walls interrupt contact, movement and rescue",OutingChecks.Occlusion);

Test("Bench geometry, linked branches, overlaps and malicious coordinates", () =>
{
    var s = Workshop.Starter();
    Check(Workshop.Validate(s) == null, "starter");
    Check(Workshop.Validate([s[0], new(2,"echo",2.4,0,0,0), new(1,"spark",1.3,0,0,90)]) == null, "reverse order");
    Check(Workshop.Validate([s[0], new(2,"echo",2.4,0,0,0)]) != null, "gap");
    Check(Workshop.Validate([..s, s[1] with {Id = 22}]) != null, "collision");
    Check(Workshop.Validate([..s, s[1] with {Id = 22, X = double.NaN}]) != null, "NaN");
    Check(Workshop.Validate([..s, s[1] with {Id = 22, Angle = int.MinValue}]) != null, "integer overflow");
    Check(Workshop.Validate([s[0], null!]) != null, "null");
    Check(Workshop.Describe([s[0], new(1,"echo",1,0,0,0)]).Saved == 1, "protected cargo");
});

Test("Pack pair bonuses, rotation axes, atomic take and travel", () =>
{
    var w = World.New();
    var p = w.Connect("ada");
    var before = Workshop.Describe(w.Bench);
    var copy = w.Bench.ToArray();
    copy[4] = copy[4] with { X = .43, Tilt = 90, Turn = -45 };
    Check(Commands.Apply(w,p,new("edit", Rev:1, Parts:copy)) == null, "rotate");
    Check(Workshop.Describe(w.Bench).Repair == before.Repair + 5, "no spatial bonus");
    Check(Commands.Apply(w,p,new("range",Rev:1,Take:true)) != null && p.Zone == 0, "stale equip");
    Check(Commands.Apply(w,p,new("range",Rev:2,Take:true)) == null && p.Kit.Repair == before.Repair + 5 && p.Stats.VolleyDamage == 30, "take");
});

Test("Contested edit, shared plan, independent carried copies", () =>
{
    var w = World.New();
    var a = w.Connect("alice");
    var b = w.Connect("bob");
    w.Equip(a);
    var copy = w.Bench.ToArray();
    copy[1] = copy[1] with { Kind = "echo" };
    Check(Commands.Apply(w, a, new("edit", Rev:1, Parts:copy)) == null, "commit");
    Check(Commands.Apply(w, b, new("edit", Rev:1, Parts:Workshop.Starter())) != null, "stale accepted");
    Check(Commands.Apply(w, b, new("equip", Rev:2)) == null && b.Kit.Saved == 1 && b.Stats.Rays == 1, "equip");
    Check(Commands.Apply(w, a, new("save", Rev:2, Text:"Рой")) == null, "save blueprint");
    Commands.Apply(w, a, new("reset", Rev:2));
    Check(Workshop.Describe(w.Bench).Saved == 0 && b.Kit.Saved == 1, "gear isolation");
    Commands.Apply(w, b, new("load", Id:1, Rev:3));
    Check(w.Bench.SequenceEqual(copy), "load blueprint");
});

Test("500 seeds, all rooms, drops and objectives reachable through real door widths", () =>
{
    for (int seed = 0; seed < 500; seed++)
    {
        var m = Sector.Generate(1, seed % 2 == 0 ? "relay" : "drone", seed);
        DistrictChecks.Reachable(m);
        Check(m.Blocks.SequenceEqual(Sector.Generate(1,m.Goal,seed).Blocks), "same seed");
    }
});

Test("Join in progress, independent locations, party/offline rewards exactly once, extraction", () =>
{
    var w = World.New();
    var a = w.Connect("a"); var b = w.Connect("b"); var c = w.Connect("c"); var d = w.Connect("d");
    var m = w.Maps[1];
    Commands.Apply(w, a, new("accept",1));
    Commands.Apply(w, b, new("deploy",1));
    Commands.Apply(w, c, new("deploy",2));
    Commands.Apply(w, d, new("accept",1));
    w.Disconnect(d);
    foreach (var target in m.Targets.Where(t => t.Kind == m.Goal))
    {
        b.X = target.X; b.Z = target.Z + 1.1;
        b.Input(new(Fire:true,Zone:1));
        for (int i = 0; i < 80 && target.Hp > 0; i++)
        {
            b.Input(new(Fire:true,Zone:1));
            Simulation.Tick(w);
        }
        Check(target.Hp == 0, "could not charge");
        if (m.Count == 1)
        {
            Commands.Apply(w, a, new("deploy",1));
            Check(a.Zone == 1 && m.Count == 1, "late join");
            Commands.Apply(w, a, new("return"));
        }
    }
    Check(a.Zone == 0 && b.Zone == 1 && c.Zone == 2 && m.Complete, "forced transition");
    Check(a.Progress.Wins == 1 && b.Progress.Wins == 1 && d.Progress.Wins == 1 && c.Progress.Wins == 0, "credit");
    w.Finish(m);
    Check(w.Balance == m.Reward && w.NextMap == 5 && !a.Accepted.Contains(1), "double payout");
    Check(Commands.Apply(w, a, new("accept",1)) != null, "expired quest");
    b.Cargo = 4;
    Check(Commands.Apply(w, b, new("extract")) != null, "remote extract");
    b.X = m.StartX; b.Z = m.StartZ;
    Expedition.Extract(w,b);
    Check(w.Balance == m.Reward + 4*Rubles.Unit && b.Delivered == 4*Rubles.Unit && !w.Maps.ContainsKey(1), "extraction");
    Check(w.Connect("d").Progress.Wins == 1, "rejoin");
});

Test("Four arrivals occupy distinct points in the extraction circle", () =>
{
    var w = World.New();
    var map = w.Maps[1];
    for (int i = 0; i < 4; i++)
    {
        var p = w.Connect(i.ToString());
        w.Enter(p, map);
        Check(Distance(p.X,p.Z,map.StartX,map.StartZ) <= 2 && Clear(map,p.X,p.Z), "outside pad");
        Check(w.Players.Values.All(other => other == p || Distance(p.X,p.Z,other.X,other.Z) > 1), "overlap");
    }
});

Test("Supply kits stay separate from the weapon, affect armor and delivery only", () =>
{
    var w = World.New();
    var p = w.Connect("nova");
    Part[] design = [w.Bench[0], new(1,"arc",1,0,0,0), new(2,"stasis",-1,0,0,0)];
    var edit = new Command("edit", Rev:1, Parts:design);
    Check(Commands.Apply(w,p,edit) != null, "unauthorized research");
    w.Research.UnionWith(["arc","stasis"]);
    Check(Commands.Apply(w,p,edit) == null, "unlocked research");
    Check(Workshop.Validate([..design,new(3,"arc",2,0,0,0)]) != null, "duplicate rare");
    Commands.Apply(w,p,new("range",Rev:2,Take:true));
    var m = w.Maps[-1];
    m.Bolts.Add(new(p.X+2,1,p.Z,0,0,-6));
    p.Input(new(Fire:true,Zone:-1));
    Simulation.Tick(w);
    Check(w.Beams.Count==1 && m.Targets.Count(t=>t.Hp<t.MaxHp)==1 && p.Kit.Armor==16 && p.Kit.Haul==2, "pack modifiers");
    Check(Math.Abs(m.Bolts.Single().Z - (p.Z-.2)) < .001, "paint flight changed");
    w.Return(p,false);
    w.Enter(p,w.Maps[1]);
    p.Cargo=3;
    w.Return(p,true);
    Check(p.Delivered==5*Rubles.Unit && w.Balance==5*Rubles.Unit,"pack delivery bonus");
});

Test("Finite repair kits, no passive regeneration, protected cargo and pack persistence", () =>
{
    var w=World.New();
    var p=w.Connect("loader");
    w.Bench=[w.Bench[0], new(1,"echo",1,0,0,0)];
    w.Equip(p);
    w.Enter(p,w.Maps[2]);
    p.Shield=10;
    p.Recovery=5;
    for (int i=0;i<149;i++) Simulation.Tick(w);
    Check(p.Shield==10 && p.Repairs==1,"repair before delay");
    for (int i=0;i<350;i++) Simulation.Tick(w);
    Check(p.Shield==38 && p.Repairs==0,"free regeneration");
    p.Cargo=3;
    w.Return(p,false,true);
    Check(w.Balance==Rubles.Unit && p.Cargo==0,"lost protected cargo");
});

Test("Shield loss, emergency return and cargo risk", () =>
{
    var w = World.New();
    var p = w.Connect("abc");
    w.Enter(p, w.Maps[2]);
    p.Shield = 10;
    p.Arriving = false;
    p.Cargo = 8;
    w.Maps[2].Bolts.Add(new(p.X,1,p.Z,0,0,-1));
    Simulation.Tick(w);
    Check(p.Zone==2&&p.Health==94&&p.Shield==0&&p.Cargo==8,"Armor and health split");
    FieldActions.Impact(w,w.Maps[2],p,94);
    Check(p.Down&&p.Cargo==8&&p.Zone==2,"Skipped rescue window");
    for(int i=0;i<721;i++) Simulation.Tick(w);
    Check(p.Zone == 0 && p.Cargo == 0 && w.Balance == 0, "cargo loss");
});

Test("Remote support requires acceptance and is spent once, perks require earned wins", () =>
{
    var w = World.New();
    var p = w.Connect("a"); var q = w.Connect("b"); var r = w.Connect("c");
    Commands.Apply(w,p,new("deploy",1));
    Commands.Apply(w,r,new("deploy",2));
    p.Shield = r.Shield = 7;
    Check(Commands.Apply(w,q,new("support",1)) != null, "support without acceptance");
    Commands.Apply(w,q,new("accept",1));
    Check(Commands.Apply(w,q,new("support",1)) == null && p.Shield == p.MaxShield && r.Shield == 7, "support scope");
    p.Shield = 4;
    Check(Commands.Apply(w,q,new("support",1)) != null, "infinite support");
    Check(Commands.Apply(w,q,new("perk",Text:"insurance")) != null, "unearned perk");
    q.Progress.Wins = 2;
    Check(Commands.Apply(w,q,new("perk",Text:"insurance")) == null, "earned perk");
    w.Enter(q,w.Maps[2]);
    q.Cargo = 6;
    w.Return(q,false,true);
    Check(w.Balance == 4*Rubles.Unit && q.Cargo == 0, "insurance");
});

Test("Authoritative speed, stale inputs, walls and line of sight", () =>
{
    var w = World.New();
    var p = w.Connect("a");
    var m = w.Maps[-1];
    w.Enter(p,m);
    p.Input(new(Forward:100,Zone:99));
    Simulation.Tick(w);
    Check(p.Z == 23, "stale input");
    p.Input(new(Forward:100, Zone:-1));
    for (int i=0;i<60;i++) Simulation.Tick(w);
    Check(p.Z is > 20 and < 22, "stuck movement after lost connection");
    m.Blocks.Add(new(8,18,5,1,4));
    for (int i=0;i<90;i++) {p.Input(new(Forward:1,Fire:true,Zone:-1)); Simulation.Tick(w);}
    Check(p.Z >= 18.5 + Radius && p.Hits == 0, "wall penetration");
    Check(p.Energy >= 0 && p.Shots is > 0 and < 15, "fire rate");
});

Test("Skill thresholds, all branches available, practice separated", () =>
{
    var p = new Progress { Points = 12 };
    Check(!p.Spend("shield") && !p.Spend("unknown"), "early skill");
    for (int i=0;i<3;i++) Check(p.Spend("motion"), "group");
    Check(!p.Spend("motion") && p.Spend("shield") && p.Spend("shield") && !p.Spend("shield"), "cap");
    Check(p.Rank("speed") == 3 && p.Rank("shield") == 5 && p.Spend("tech") && p.Spend("search"), "no lockout");
    p.Train("fan");
    Check(p.Fan == 1 && p.Focus == 0 && p.Points == 5, "practice");
});

Test("Atomic save, interrupted expedition and private profile restoration", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"sdvig-test-{Guid.NewGuid():N}.json");
    try
    {
        var file = new WorldFile(path);
        var w = file.Read();
        var p = w.Connect("private-token");
        Commands.Apply(w,p,new("deploy",2));
        p.Cargo = 3;
        w.Maps[2].Targets[0].Hp = 0;
        file.Write(w);
        file.Write(w);
        var restored = file.Read();
        Check(restored.Online.Count == 0 && restored.WorldId==w.WorldId && World.New().WorldId!=w.WorldId, "world identity or stale socket");
        var back = restored.Connect("private-token");
        Check(back.Zone == 2 && back.Cargo == 3 && back.Accepted.Contains(2) && restored.Maps[2].Count == 1, "world state");
        Check(!System.Text.Encoding.UTF8.GetString(Messages.State(restored,back)).Contains("private-token"), "token disclosure");
    }
    finally { File.Delete(path); }
});

Test("Early build migration keeps profiles, geometry and objective progress and creates a backup", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"sdvig-migration-{Guid.NewGuid():N}.json");
    try
    {
        var storage = new WorldFile(path);
        var w = World.New();
        w.Version = 1;
        w.Maps.Remove(3);
        w.NextMap = 3;
        var p = w.Connect("test");
        Commands.Apply(w,p,new("deploy",2));
        w.Maps[2].Targets[0].Hp = 0;
        foreach (var m in w.Maps.Values) m.Drops.RemoveAll(d => d.Id == 50);
        storage.Write(w);
        var original=File.ReadAllText(path).Replace(",\"sample\":\"\"", "");
        File.WriteAllText(path,original);
        var upgraded=storage.Read();
        Check(File.ReadAllText(path+".v1.bak")==original && upgraded.Version==World.CurrentVersion, "backup");
        Check(upgraded.Maps[2].Count==1 && upgraded.Maps[2].Blocks.SequenceEqual(w.Maps[2].Blocks)
            && upgraded.Connect("test").Zone==2, "progress");
        Check(upgraded.Maps[2].Drops.Count(d=>d.Sample.Length>0)==1, "rare drop");
        storage.Write(upgraded);
        Check(storage.Read().Maps[2].Drops.Count(d=>d.Sample.Length>0)==1, "duplicate drop");
    }
    finally
    {
        File.Delete(path);
        File.Delete(path+".v1.bak");
    }
});

Test("A world has only one writer and corrupt data stays untouched", () =>
{
    string path = Path.Combine(Path.GetTempPath(), $"sdvig-lock-{Guid.NewGuid():N}.json");
    try
    {
        var file = new WorldFile(path);
        using var owner = file.Acquire();
        try { using var other = file.Acquire(); throw new Exception("second writer"); }
        catch (IOException) { }
        File.WriteAllText(path, "broken");
        try { file.Read(); throw new Exception("ignored bad world"); }
        catch (System.Text.Json.JsonException) { }
        Check(File.ReadAllText(path) == "broken", "save overwritten");
    }
    finally
    {
        File.Delete(path);
        File.Delete(path+".lock");
    }
});
Test("12 district circuits, all stairs in both directions, stacked loot and stairwell restart",DistrictChecks.Walkthrough);
ArmoryChecks.Test();
await Online.CoopDelivery();
await Online.Test();
Expedition.Test();
SortingChecks.Test();
LayoutChecks.Test();

using System.Text.Json;

namespace Sdvig;

public static class Messages
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static byte[] Pack(object data) => JsonSerializer.SerializeToUtf8Bytes(data, Json);

    public static byte[] Hello(string token, Guid worldId, string? yard = null, bool campaign=false,bool modern=false) =>
        yard != null ? Pack(new { type = "hello", token, worldId, yard, outfits = true, supplies = true }) : Pack(new
    {
        type = "hello", token, worldId, campaign, goods = campaign?Goods.List.Append(new Stock("unknown","Неизученная вещь",1,1)):null,
        packLimits = campaign?new[]{CarryLoad.Capacity(4),CarryLoad.Capacity(5),CarryLoad.Capacity(6)}:null,
        merchants=modern?Array.Empty<object>():campaign?(object)Career.Merchants:null, practice=campaign?Career.Skills:null, assignments=campaign && !modern?ShiftOrders.Book:null,
        recipes=campaign?Production.Recipes:null,offers=modern?Array.Empty<object>():campaign?(object)Production.Offers:null, modules = Workshop.Catalog, branches = campaign?CampaignRules.Branches:Progress.Branches,
        slots = Armory.Slots, variants = campaign?CampaignRules.Items.Append(LoadoutDraft.Basic):Armory.Items,
        reach = Workshop.Reach, clearance = Workshop.Clearance, limit = Workshop.Limit,
        pairs = Workshop.Pairs, pairDistance = Workshop.PairDistance,
        common = Progress.CommonLevels, levels = Progress.Levels, perks = Progress.Perks, cost = Simulation.Cost
    });

    static object? Worn(Player p)=>Worn(p.Display,p.Demo!=null?100:p.Trophy?.Integrity??(LoadoutDraft.Issued(p.Gear)?LoadoutDraft.LoanIntegrity:100));
    internal static object? Worn(Part[]? parts,int integrity)=>integrity>=100 || parts==null?parts:
        parts.Select(piece=>new {piece.Id,piece.Kind,piece.X,piece.Y,piece.Z,piece.Angle,piece.Tilt,piece.Turn,
            wear=piece.Id==0?100-integrity:0});
    static object? Outfit(World w,Player p)=>w.Rules==null || p.Outfit==null?p.Outfit:new {p.Outfit.Jacket,backpack=true};

    static object[] Lines(Sector m, Player p,bool localOnly=false)
    {
        bool accepted = p.Accepted.Contains(m.Id) && (!localOnly || p.Zone==m.Id);
        return m.Lines.Select(l =>
        {
            var trace = l.Trace();
            return (object)new
            {
                l.Id, l.X, l.Z, l.Room, l.Running, trace.Ready,
                panel = accepted ? new { l.Inlet, l.Outlet, l.Cells, l.Revisions, trace.Path } : null
            };
        }).ToArray();
    }

    public static byte[] LinesChanged(Sector m, Player p) => Pack(new { type = "lines", m.Id, lines = Lines(m, p) });

    public static byte[] State(World w, Player p) => w.InYard(p.Zone) ? Pack(new
    {
        type = "state",
        me = w.Rules!=null?(object)new {p.Id,p.Name,p.Generation,p.NeedsCharacter,p.Zone,p.Wallet}:new { p.Id, p.Name, p.Zone, p.Wallet, p.Outfit!.Credits, p.Outfit.JoinedOrder },
        order=w.Rules==null?w.Courtyard!.Order:null, w.Balance, projects=w.Locker?.Projects,works07=w.Rules==null || !UI06Atlas.Member(p)?null:w.Locker?.Early.Projects(w,p),w.Rules,manual=w.Rules!=null,keepGear=w.Rules?.KeepGear==true,difficulty=w.Rules?.Difficulty??1,routes=Routes.Board(w,p),duty=ShiftDuty.Ticket(w),
        team = w.Players.Values.Where(m => w.Online.Contains(m.Id) && (m==p || UI06Atlas.Group(p,m))).Select(m => new { m.Id, m.Name, m.Zone })
    }) : Pack(new
    {
        type = "state",
        me = new { p.Id, p.Name,p.Generation,p.NeedsCharacter, p.Zone, p.HubDesk, gear=Worn(p),title=p.Trophy?.Title, p.Stats, pack=p.DemoPack??p.Pack, p.Kit, p.Accepted, p.Progress, p.Delivered, p.Wallet,
            offlinePayments=p.Zone==0?p.OfflinePayments:null,
            districtRewards=DistrictJobs.Rewards(p),
            cases=p.Zone==0?p.Stash.Where(i=>i.Contents!=null).Select(i=>new {i.Id,i.Key,items=i.Contents!.Select(t=>new {t.Id,t.Key,t.Row,t.Col,t.Qty,t.Turned})}):null,
            body=p.Body?.View(),fee=p.Body?.Fee,report=p.Body?.Report,lastState=p.Body?.LastState,
                p.MaxAmmo, p.ReloadTime, p.MaxShield, p.MaxRepairs, p.Speed, p.LastTrip, outfit=Outfit(w,p), p.BroughtBack, p.PackWidth, p.ProtectedCargo,
            ranks = Progress.Branches.SelectMany(b=>b.Skills).Select(t=>new { t.Key, level=p.Progress.Rank(t.Key) }) },
        w.Rules,manual=w.Rules!=null,keepGear=w.Rules?.KeepGear==true,difficulty=w.Rules?.Difficulty??1,routes=Routes.Board(w,p),
        early=w.Locker?.Early.View(w,p),
        full08=w.Locker?.Early.Power.View(w,p),
        clinic=p.Zone==0 && w.Rules!=null?w.Locker?.Clinic.View(w):null,
        making=p.Making is {} batch?new {batch.Key,batch.Qty,left=(batch.Due-w.ShiftTicks)*Simulation.Step}:null,
        factions=Factions.Board(p,w.Locker,PatrolOutfitter.For(w),w),contacts=w.Rules!=null?[]:w.Locker==null?null:p.Career.Contacts, totals=w.Locker==null?null:p.Career.Totals,
        effects=w.Locker==null?null:new { search=p.Career.SearchTicks*Simulation.Step, p.Career.CapacityBonus, heal=p.Career.HealSeconds(false) },
        suppliesLeft=w.Rules!=null?Array.Empty<int>():w.Locker==null?null:Production.Offers.Select(p.Career.Left),orders=w.Rules==null?w.Locker?.Orders:null,duty=ShiftDuty.Ticket(w),
        factionJobs=p.Relations?.Seats.Select((seat,i)=>(seat,i)).Where(x=>x.seat.Active).Select(x=>{
            var job=Factions.Current(x.i,x.seat);
            return new {issuer=Factions.All[x.i].Title,job.Event,job.Label,job.Target,x.seat.Done,x.seat.Active};
        }),
        w.Bench, w.Revision, specs = Workshop.Describe(w.Bench), bonds = Workshop.Bonds(w.Bench),
        rack=LoadoutDraft.Table(w,p),rackRevision=LoadoutDraft.Revision(w,p),rackStats=Armory.Describe(LoadoutDraft.Table(w,p),w.Home!=null),quotes=LoadoutDraft.Preview(w,p),
        visitors=p.Zone>0?w.Maps[p.Zone].Targets.Where(t=>t.Visiting && t.Outfit!=null).Select(t=>Uniform(t,w.Maps[p.Zone])):null,
        fittings = p.Zone == 0 ? Armory.Options(w,p) : null,
        settlementBriefing=p.Zone==0?SettlementCampaign.Briefing(w):null,
        w.Library, w.Log, w.Balance, w.BaseLevel, w.UpgradeCost, w.Research, projects=w.Locker?.Projects, orderList=Production.Shopping(w),
        team = w.Players.Values.Where(m => w.Online.Contains(m.Id) && (m==p || UI06Atlas.Group(p,m))).Select(m => new { m.Id, m.Name, m.Zone, gear=Worn(m), m.Pack, m.Accepted, m.Stats.Model, m.ReloadTime, outfit=Outfit(w,m),packWidth=w.Rules==null?0:m.PackWidth, armored=m.VestItem!=null || m.Body!=null,cut=m.VestItem?.Type.Cut??0,helmet=m.Helmet?.Type.Cut??0, pouch=m.Pouch!=null,
            clothes=m.Carriers.Select(c=>new {c.Key,c.Integrity,c.Dirt,c.Wet}) }),
        missions = w.Jobs!=null?UI06Atlas.Member(p)?DistrictJobs.Board(w,p):Array.Empty<object>():w.Maps.Values.Where(m => m.Id > 0 && m.Region==0 && !m.Complete).OrderBy(m => m.Goal).Select(m => new
        {
            m.Id, m.Seed, m.Theme, m.Goal, m.Required, m.Reward,participated=m.Contributors.Contains(p.Id),exitBonus=m.ExitBonus.GetValueOrDefault(p.Id), m.Count, m.Blocks, m.Supported,
            m.Width, m.Depth, m.StartX, m.StartZ, m.Bays, m.Passages, m.District, exits=w.Rules!=null?m.Exits:null,
            outing=m.Outing?.Snapshot(w.Locker), lines = Lines(m, p,w.Rules!=null),
            lost=m.Caches?.Where(b=>b.Kind=="lost" && b.Items.Count>0)
                .Select(b=>new{b.Id,b.X,b.Y,b.Z,name=b.Title}),
            members = w.Players.Values.Count(person => person.Accepted.Contains(m.Id))
        })
    });

    public static byte[] Telemetry(World w) => Pack(new
    {
        type = "crew",
        active = w.Players.Values.Where(m => m.Zone > 0 && w.Online.Contains(m.Id) && UI06Atlas.Member(m)).Select(p =>
            w.Rules!=null ? (object)new {p.Id,p.Zone,p.Down} : new { p.Id, p.Zone, x = Q(p.X), y = Q(p.Y), z = Q(p.Z), shield = (int)Math.Ceiling(p.Shield), p.MaxShield, p.Ammo, p.MaxAmmo, p.Cargo, p.Health, p.Down, p.Parcel })
    });

    public static byte[] Scene(Sector m, Player p,bool automatic=false) => Pack(new
    {
        type = "scene", m.Id, m.Seed, m.Theme, m.Goal, m.Required, m.Width, m.Depth, m.StartX, m.StartZ, m.Blocks,
        m.Bays, m.Passages, m.District,m.Region,exits=automatic?m.Exits:null,crossings=Routes.Crossings(m),
        settlement=m.Settlement,
        rivals=m.Targets.Any(t=>t.Kind=="drone")?new{gear=m.RivalGear,m.RivalStats.Model, m.RivalStats.ReloadTime}:null,
        uniforms=m.Targets.Where(t=>t.Outfit!=null).Select(t=>Uniform(t,m)),
        p.Yaw, p.Pitch, spread = p.Stats.Model.Shotgun ? Simulation.Spread : 0
    });

    static object Uniform(Target t,Sector map)=>new {t.Id,gear=Worn(t.Outfit,PatrolKit.Condition(map,t)),t.Appearance(map).ReloadTime,t.Cut,helmet=t.Hat,packWidth=t.PackSize};
    static double Q(double x) => Math.Round(x, 4);

    // Compare the exact public markers. Hidden contents and internal revisions
    // stay private and don't invalidate an otherwise identical map.
    public readonly record struct Marker(int Id,string Kind,double X,double Y,double Z,int Display,int Risk,string? Name)
    {
        public static Marker From(Cache b)=>new(b.Id,b.Kind,b.X,b.Y,b.Z,b.Display,b.Risk,
            b.Kind=="loose"?b.Items[0].Key:b.Kind=="lost"?b.Title:null);
    }

    public static byte[] Frame(World w, Sector map,bool reuseCaches=false) => w.InYard(map.Id) ? Pack(new
    {
        type = "frame", map.Id, time = Q(map.Time), yard = w.Courtyard!.Snapshot(w), attendant=w.Home==null || w.Rules!=null?null:w.Duty.Pose(map),
        players = w.Players.Values.Where(p => p.Zone==map.Id && w.Online.Contains(p.Id)).Select(p => new
        {
            p.Id, x = Q(p.X), y = Q(p.Feet), z = Q(p.Z), p.Stance, air=p.Lift>0, yaw = Q(p.Yaw), pitch = Q(p.Pitch),
            ack=p.Keys.Seq, speed=Q(p.Pace), p.Vest, p.Outfit!.Jacket, backpack=w.Rules!=null || p.Outfit.Backpack, packWidth=w.Rules==null?0:p.PackWidth, foreman=w.Rules==null && p.Outfit.Foreman, armored=p.VestItem!=null || p.Body!=null,cut=p.VestItem?.Type.Cut??0,helmet=p.Helmet?.Type.Cut??0, pouch=p.Pouch!=null, area = Yard17.Area(map,p,w.Rules!=null), station = Yard17.Station(map,p,w.Rules!=null),
            moving = p.Keys.Forward != 0 || p.Keys.Right != 0, running = p.Sprint, wave = Q(p.Wave)
        })
    }) : Pack(new
    {
        type = "frame", map.Id, time = Q(map.Time), map.Count,
        reuseCaches, caches=reuseCaches?null:map.Caches?.Where(b=>b.Items.Count>0).Select(Marker.From),
        map.Complete, map.Drops, outing=map.Outing?.Snapshot(w.Locker),air=map.Air?.View(map),
        lines = map.Lines.Select(l => new { l.Id, l.X, l.Z, l.Running, l.Ready }),
        openGates = map.Passages.Where(d => d.Release != 0 && !map.Closed(d)).Select(d => d.Id),
        players = w.Players.Values.Where(m => m.Zone == map.Id && RaidSites.Present(w,m)).Select(p => new
        {
            connected=w.Online.Contains(p.Id),
            p.Id, x = Q(p.X), y = Q(p.Feet), z = Q(p.Z), p.Stance, air=p.Lift>0, yaw = Q(p.Yaw), pitch = Q(p.Pitch), aimDepth = Q(p.AimDepth), p.Cargo, p.Sample,
            ack=p.Keys.Seq, speed=Q(p.Pace), p.Health, body=p.Body?.View(),p.Dragging,p.Kits, p.Slots, p.Used, p.Parcel, p.BagRevision, down=Q(p.DownTime),
            action=p.Action==null?null:new{p.Action.Verb, p.Action.Id,p.Action.Duration,left=Q(p.Action.Left)},
            prompt=FieldActions.Prompt(w,map,p),exit=Outing.ExitAt(p,map,w.Rules!=null),risk=Salvage.RiskAt(map,p.X,p.Y,p.Z),
            nearLine = map.Lines.FirstOrDefault(l => l.Near(map, p))?.Id,
            nearGate = map.NearGate(p)?.Id,
            shield = Q(p.Shield), p.Repairs, p.Ammo, reserve=FieldSupply.Available(p), reload = Q(p.Reload), p.Score, p.Shots, p.Hits,
            lastShot = p.LastRangeHits is int hits ? new { hits, count = p.Stats.Rays, damage = p.Stats.DamageForHits(hits) } : null,
            moving = !p.Down && (p.Keys.Forward != 0 || p.Keys.Right != 0)
        }),
        targets = map.Targets.Select(t => new { t.Id, t.Kind,t.Chief, x = Q(t.X), y = Q(t.Y), z = Q(t.Z), t.Hp, t.MaxHp,
            rival=t.Rival?.Pose(t),down=t.Condition?.Unconscious==true,body=t.Condition?.View(), charge=Q(t.Rival?.Charge??0) }),
        bolts = map.Bolts.Select(b => new { x = Q(b.X), y = Q(b.Y), z = Q(b.Z) }),
        beams = w.Beams.Where(b => b.Zone == map.Id).Select(b => b.Beam)
    });
}

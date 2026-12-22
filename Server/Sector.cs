using System.Text.Json.Serialization;

namespace Sdvig;

public record Block(double X, double Z, double W, double D, double H, bool Crate = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Line = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Gate = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Prop = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Angle = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Y = 0);
public record Drop(int Id, double X, double Z, int Value, string Sample = "", double Y = 0, string Kind = "material",bool Manual=false,bool Issued=false);
public record Bolt(double X, double Y, double Z, double Dx, double Dy, double Dz);
public record Beam(int Owner, double X, double Y, double Z, double Tx, double Ty, double Tz, bool Hit,bool Red=false,bool Final=false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Silent=false);

public class Target
{
    public int Id { get; set; }
    public string Kind { get; set; } = "drone";
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double HomeX { get; set; }
    public double HomeZ { get; set; }
    public double Timer { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public Rival? Rival { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public NpcBody? Condition {get;set;}
    public string? Chief {get;set;}
    public int Origin {get;set;}
    public int Grade {get;set;}
    public int Cut {get;set;}
    public int Hat {get;set;}
    public int PackSize {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Find? HeldWeapon {get;set;}
    public bool Settled {get;set;}
    public bool Visiting {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Part[]? Outfit { get; set; }
    Specs? cached;
    public Specs Appearance(Sector map)=>Outfit==null?map.RivalStats:cached??=Armory.Describe(Outfit,true);
    public double Radius => Kind == "relay" ? .85 : .65;

    public static Target At(int id, string kind, double x, double z, int health) => new()
    {
        Id = id, Kind = kind, HomeX = x, HomeZ = z, X = x, Y = 1.55, Z = z,
        Hp = health, MaxHp = health, Timer = 1 + .21 * (id % 4), Rival=kind=="drone"?new Rival():null
    };
}

public class Sector
{
    internal PatrolTrace? PatrolTrace {get;set;}
    internal SettlementVehicle? SettlementVehicle { get; set; }
    [JsonIgnore] internal List<Simulation.Flight> Flights {get;}=[];
    public int Id { get; set; }
    public int Seed { get; set; }
    public string Theme { get; set; } = "amber";
    public int Region {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SettlementSite? Settlement {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool RefreshPending {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Generation {get;set;}
    [JsonIgnore] public int LootSeed=>unchecked(Seed+Generation*9973);
    public List<Patrol>? Patrols {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PatrolMeeting? Meeting {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Meetings {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public double NextMeeting {get;set;}
    public int Reserve {get;set;}
    public double ArrivalTime {get;set;}
    Evacuation[]? exits;
    [JsonIgnore] public Evacuation[] Exits=>exits??=Evacuation.Plan(this);
    Navigation? navigation;
    [JsonIgnore] public Navigation Paths=>navigation??=new(this);
    public string Goal { get; set; } = "relay";
    public int Required { get; set; }
    public int Reward { get; set; }
    public HashSet<int> Contributors { get; set; } = [];
    public Dictionary<int,int> ExitBonus { get; set; } = [];
    public bool Supported { get; set; }
    public double Time { get; set; }
    public double Width { get; set; } = 30;
    public double Depth { get; set; } = 30;
    public double StartX { get; set; } = 5;
    public double StartZ { get; set; } = 25;
    public List<Block> Blocks { get; set; } = [];
    public List<Target> Targets { get; set; } = [];
    public List<Drop> Drops { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<Cache>? Caches {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool HasServiceArea {get;set;}
    // Everyone in this instance sees the same game loadout, including its finish.
    public Part[] RivalGear { get; set; } = Armory.Starter();
    Specs? rivalStats;
    public Specs RivalStats => rivalStats ??= Armory.Describe(RivalGear);

    public void EquipRivals(Part[] gear)
    {
        if(Id<=0||RivalGear.SequenceEqual(gear))return;
        var previous=RivalStats;
        RivalGear=gear.ToArray();
        rivalStats=null;
        foreach(var t in Targets)
            if(t.Rival is {} r && t.Outfit==null)
            {
                if(r.Ammo>=0)r.Ammo=previous.Family==RivalStats.Family?Math.Min(r.Ammo,RivalStats.Magazine):0;
                r.Special=Math.Clamp(r.Special,0,Math.Max(0,r.Ammo));
                r.Reload=0;r.Wind=0;r.Follow=0;
            }
    }

    public List<Bolt> Bolts { get; set; } = [];
    public List<SortingLine> Lines { get; set; } = [];
    public District? District { get; set; }
    public Outing? Outing { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SupplyDrop? Air {get;set;}
    [JsonIgnore] public double NextAirCheck {get;set;}
    public List<Bay> Bays { get; set; } = [];
    public List<Passage> Passages { get; set; } = [];
    public int RoomAt(double x, double z)
    {
        if (Region!=0)return 100+(int)(z/64)*16+(int)(x/64);
        if (Bays.Count==0) return (int)(z/10)*(int)(Width/10)+(int)(x/10)+1;
        foreach (var b in Bays) if (b.Contains(x,z)) return b.Id;
        return Layout.YardAt(x-(District?.OffsetX??0),z-(District?.OffsetZ??0));
    }
    public bool Closed(Passage door) => door.Release != 0 && Blocks.Any(b => b.Gate == door.Id);
    public Passage? NearGate(Player p) => Passages.FirstOrDefault(d => d.Release != 0 &&
        Math.Abs(p.Y)<.5 && Physics.Distance(p.X, p.Z, d.X, d.Z) <= 2.45 && Closed(d) &&
        Math.Abs(d.Vertical ? p.Z - d.Z : p.X - d.X) <= d.Span / 2 + .5 &&
        Physics.Wall(this, p.X, Physics.Eye, p.Z, d.X - p.X, 0, d.Z - p.Z, .65) >= .65);
    public int Count => Goal == "sorting" ? Lines.Count(l => l.Running) : Targets.Count(t => t.Kind == Goal && !t.Visiting && t.Hp <= 0);
    public bool Complete => Id > 0 && Count >= Required;

    internal void Boundary()
    {
        Blocks.Add(new(Width / 2, -.25, Width + 1, .5, 5));
        Blocks.Add(new(Width / 2, Depth + .25, Width + 1, .5, 5));
        Blocks.Add(new(-.25, Depth / 2, .5, Depth, 5));
        Blocks.Add(new(Width + .25, Depth / 2, .5, Depth, 5));
    }

    public static Sector Range()
    {
        var map = new Sector { Id = -1, Theme = "range", Goal = "plate", Width = 16, Depth = 26, StartX = 8, StartZ = 23 };
        map.Boundary();
        for (int i = 0; i < 5; i++)
            map.Targets.Add(Target.At(i, "plate", 2 + i * 3, 5 + i % 3 * 4, 90));
        return map;
    }

    public static Sector Generate(int id, string goal, int seed)
    {
        var rng = new Random(seed);
        var map = new Sector
        {
            Id = id, Goal = goal, Seed = seed, Theme = rng.Next(2) == 0 ? "amber" : "ice",
            Width = 76, Depth = 80, StartX = 38, StartZ = 74
        };
        Layout.Build(map, rng);
        District.Expand(map,rng);
        map.Boundary();
        Outing.Prepare(map);
        return map;
    }
}

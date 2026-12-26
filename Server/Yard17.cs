using System.Text.Json;

namespace Sdvig;

// Kept with the player's yard profile, separate from the classic game's cargo and capacity.
public sealed class YardOutfit
{
    public bool Jacket { get; set; } = true;
    public bool Backpack { get; set; } = true;
    public bool Foreman { get; set; }
    public int JoinedOrder { get; set; }
    public int Credits { get; set; }
}

// Contents belong to the world, regardless of which shell the client draws.
public sealed class YardSupplies
{
    public int Lamps { get; set; } = Random.Shared.Next(1,3);
    public int Bolts { get; set; } = Random.Shared.Next(2,5);
    public bool Open { get; set; }
    public bool Emptied { get; set; }
    public int Revision { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public int By { get; set; }
}

public sealed class YardRound
{
    public int Round { get; set; } = 1;
    public int[] Owners { get; set; } = new int[Yard17.EastPlan.Points.Count];
    public YardSupplies Supplies { get; set; } = new();
    public FactoryOrder? Order { get; set; }
    public HashSet<int> Contributors { get; set; } = [];

    public object Snapshot(World world)
    {
        if(world.Rules!=null)return new {points=Array.Empty<object>(),supply=(object?)null};
        var route=Yard17.Route(world.Maps[world.YardId].Seed);
        var box=route.Case;
        return new
        {
            Round,
            supply = world.Rules!=null?null:new { box.Id,box.X,box.Y,box.Z, Supplies.Lamps, wire = 1, Supplies.Bolts, Supplies.Open, Supplies.Emptied, Supplies.Revision, Supplies.By },
            points = route.Points.Select((point,index) => new
            {
                point.Id, point.Name, point.X, point.Y, point.Z, by = Owners[index],
                byName = Owners[index] == 0 ? "" : world.Players.Values.First(p => p.Id == Owners[index]).Name
            })
        };
    }
}

public static class Yard17
{
    public const int Id = 17;
    // Contract numbers increase indefinitely. Keep the shared courtyard outside their ID space.
    public const int HomeId = -17;
    public const string Campaign = Sdvig.Yard.ShiftAddress.Protocol;

    public static void Attach(World world, int seed, bool checkSeed=true)
    {
        if (world.Yard!=null) throw new InvalidDataException("Нужен мир основной игры.");
        if (world.Home!=null)
        {
            if (checkSeed && world.Maps[HomeId].Seed != seed)
                throw new InvalidDataException("Для этого мира выбрана другая проходная.");
            Salvage.Initialize(world);
            return;
        }
        var map=BuildMap(Route(seed),world.Rules==null);
        map.Id=HomeId;
        world.Maps.Add(HomeId,map);
        world.Home=new YardRound { Order=world.Rules==null?FactoryOrder.Create(1,Random.Shared):null };
        Salvage.Initialize(world);
    }
    public const string Protocol = "yard17-v1";
    public record Stop(int Id, string Name, double X, double Y, double Z);
    public const int East=17002, West=17005;
    public sealed record Plan(int Seed, double StartX, IReadOnlyList<Stop> Points, Stop Case);

    sealed record Box(string Kind, double X, double Y, double Z, double Width, double Height,
        double Depth, double Tilt, double Yaw);
    sealed record Prop(int Id,double X,double Y,double Z);
    sealed record LayoutData(Box[] Collisions,Prop[] Props);
    const double StartZ=90;
    static readonly LayoutData eastLayout=LoadLayout("");
    static readonly LayoutData westLayout=LoadLayout("17005");
    public static readonly Plan EastPlan=BuildPlan(East,70,eastLayout);
    static readonly Plan westPlan=BuildPlan(West,74,westLayout);
    public static Plan Route(int seed) => seed switch
    {
        East => EastPlan,
        West => westPlan,
        _ => throw new ArgumentOutOfRangeException(nameof(seed))
    };

    static LayoutData LoadLayout(string suffix)
    {
        using var stream = typeof(Yard17).Assembly.GetManifestResourceStream("Sdvig.Yard17.layout"+suffix)
            ?? throw new InvalidDataException("Нет плана двора в сборке.");
        return JsonSerializer.Deserialize<LayoutData>(stream, JsonSerializerOptions.Web)!;
    }

    static Plan BuildPlan(int seed,double x,LayoutData layout)
    {
        var prop=layout.Props.Single(p=>p.Id==17);
        var box=new Stop(prop.Id,"Ящик 17",x+prop.X,prop.Y,StartZ-prop.Z);
        Stop[] stops=[
            new(1,"Ворота цеха",x,0,60.9),
            seed==West ? new(2,"Приёмка",x-21.92,0,54.95) : new(2,"Склад",x+16,0,62.94),
            new(3,"Площадка",x+(seed==West?-6.22:6.22),2.371,51.1)
        ];
        return new Plan(seed,x,stops,box);
    }

    public static World Create(int seed=East)
    {
        var world = new World { Yard = new YardRound { Order = FactoryOrder.Create(1,Random.Shared) }, NextMap = Id + 1 };
        world.Maps.Add(Id, BuildMap(Route(seed)));
        return world;
    }

    public static bool Valid(World world,int seed=East)
    {
        bool campaign=world.Home!=null;
        if (world.Version is <7 or >World.CurrentVersion || world.Courtyard is not { Round: > 0, Owners: {} owners } ||
            world.Courtyard.Supplies is not { Lamps: >= 1 and <= 2, Bolts: >= 2 and <= 4, Revision: >= 0 and < int.MaxValue } ||
            owners.Length != Route(seed).Points.Count || !campaign && world.Maps.Count != 1 ||
            !world.Maps.TryGetValue(world.YardId, out var map) || map.Id!=world.YardId || map.Goal!="yard" || map.Seed!=seed ||
            world.Players.Values.Any(p => !campaign && p.Zone != Id || p.Id <= 0 || campaign && p.Zone==HomeId && p.Outfit==null) ||
            owners.Any(id => id != 0 && !world.Players.Values.Any(p => p.Id == id))) return false;
        // Never resume an obsolete collision map under an updated client.
        var order=world.Courtyard.Order;
        if (campaign && world.Rules==null && order==null) return false;
        if (order!=null && (!order.Valid(id=>id==0 || world.Players.Values.Any(p=>p.Id==id)) ||
            world.Players.Values.Any(p=>p.Outfit is {} suit && (suit.Credits<0 || suit.JoinedOrder<0 ||
                suit.JoinedOrder>order.number || suit.Credits>order.number)))) return false;
        var expected = BuildMap(Route(seed),order!=null);
        if(world.Rules!=null && !map.Blocks.SequenceEqual(expected.Blocks))
        {
            // Accept both shipped layouts before removing the retired machines.
            ClearSampleCase(expected);
            if(!map.Blocks.SequenceEqual(expected.Blocks))PrepareHub(expected);
        }
        return map.StartX==expected.StartX && map.StartZ==expected.StartZ && map.Width==expected.Width && map.Depth==expected.Depth &&
               map.District is { } site && map.Blocks.SequenceEqual(expected.Blocks) &&
               site.Decks.SequenceEqual(expected.District!.Decks) && site.Stairs.SequenceEqual(expected.District.Stairs) &&
               world.Players.Values.Where(p=>p.Zone==world.YardId).All(p => Physics.Footing(expected,p.X,p.Z,p.Y,p.Perch,p.BodyHeight,out var h,out var perch) && Math.Abs(p.Y-h)<.01 && Math.Abs(p.Perch-perch)<.01);
    }

    internal static void PrepareHub(Sector map)
    {
        map.Blocks.RemoveAll(b=>b.Prop is "dispatch" or "conveyor");
        ClearSampleCase(map);
    }

    // The sample crate and the three blue drums originally shared one box.
    // Leave the drums solid and give the player back the front 80 cm.
    static void ClearSampleCase(Sector map)
    {
        int index=map.Blocks.FindIndex(b=>b.Prop=="drum" && b.D==1.98 &&
            Math.Abs(Math.Abs(b.X-map.StartX)-4.05)<.001 && Math.Abs(map.StartZ-b.Z-19.08)<.001);
        if(index<0)return;
        var old=map.Blocks[index];
        map.Blocks[index]=old with {Z=old.Z-.4,D=1.18};
    }

    // Unity metres relative to the south gate. The original game's Z runs in the opposite direction.
    static Sector BuildMap(Plan plan,bool stations=true)
    {
        var district = new District { Roads = [] };
        var map = new Sector { Id = Id, Goal = "yard", Seed = plan.Seed, Width = 144, Depth = 120,
            StartX = plan.StartX, StartZ = StartZ, District = district, Required = plan.Points.Count };
        var boxes = (plan.Seed==West?westLayout:eastLayout).Collisions;
        var deck = boxes.Single(b => b.Kind == "deck");
        var level = deck.Y + deck.Height * .5;
        var edge = map.StartZ - deck.Z + deck.Depth * .5;
        foreach (var b in boxes)
        {
            var x = map.StartX + b.X;
            var z = map.StartZ - b.Z;
            var width = b.Width;
            var depth = b.Depth;
            var bottom = Math.Round(b.Y - b.Height * .5, 6);
            var height = b.Height;
            var prop = b.Kind;
            switch (prop)
            {
                case "ground": continue;
                case "stair":
                    var foot = z + depth * .5 * Math.Cos(b.Tilt * Math.PI / 180);
                    district.Stairs.Add(new(x-width/2, edge, x+width/2, foot, level, 0, false));
                    continue;
                case "stairRail":
                    depth *= Math.Cos(b.Tilt * Math.PI / 180);
                    prop = "rail";
                    bottom = 0;
                    height = level + b.Height;
                    break;
                case "deck":
                    district.Decks.Add(new(x-width/2,z-depth/2,x+width/2,z+depth/2,level,"landing"));
                    break;
            }
            map.Blocks.Add(new(x,z,width,depth,height,Prop:prop,Angle:-b.Yaw*Math.PI/180,Y:bottom));
        }
        if (stations) AddStations(map);
        return map;
    }

    static void AddStations(Sector map)
    {
        for(int i=0;i<4;i++)
        {
            var s=YardStation.At(i,map.Seed==West);
            map.Blocks.Add(new(map.StartX+s.X,map.StartZ-s.Z,s.Width,s.Depth,s.Height,Line:i,Prop:i==0?"dispatch":"conveyor"));
        }
    }

    public static void UpgradeInspection(World world)
    {
        var map=world.Maps[world.YardId];
        AddStations(map);
        world.Yard!.Order=FactoryOrder.Create(1,Random.Shared);
        foreach(var p in world.Players.Values)
        {
            // A new physical machine may occupy someone's old logout position.
            if(Physics.Stand(map,p.X,p.Z,p.Y,out var y) && Math.Abs(p.Y-y)<.01) continue;
            p.X=map.StartX;
            p.Grounded(true);
            p.Y=0;
            p.Z=map.StartZ;
        }
    }

    public static int Station(Sector map,Player player,bool hub=false)
    {
        int station=player.Zone!=map.Id ? -1 :
            YardStation.Near(map.Seed==West,player.X-map.StartX,player.Y,map.StartZ-player.Z);
        return hub && station>0?-1:station;
    }

    static string? Work(World world,Player player,Command cmd)
    {
        var shift=world.Courtyard!;
        var order=shift.Order!;
        int station=Station(world.Maps[world.YardId],player);
        if(cmd.Type=="newOrder")
        {
            if(station!=0) return "Возьмите новый заказ на КПП.";
            if(!order.Complete || cmd.Id!=order.number) return "Текущий заказ ещё в работе.";
            shift.Order=FactoryOrder.Create(order.number+1,Random.Shared);
            shift.Contributors.Clear();
            if(world.Rules==null && world.Locker!=null && shift.Supplies.Emptied)
                shift.Supplies=new YardSupplies{Revision=shift.Supplies.Revision==int.MaxValue-1?0:shift.Supplies.Revision+1};
            foreach(var member in world.Players.Values.Where(p=>p.Zone==world.YardId && world.Online.Contains(p.Id)))
                member.Outfit!.JoinedOrder=shift.Order.number;
            world.Report($"{player.Name} открывает заказ №{shift.Order.number}.");
            return null;
        }
        var error=order.Apply(player.Id,station,cmd.Type,cmd.Id,cmd.Line,cmd.Tile,cmd.Rev);
        if(error!=null) return error;
        world.Changed=true;
        shift.Contributors.Add(player.Id);
        var line=order.lines[cmd.Line-1];
        if(!line.Ready) return null;
        var notice=order.Complete ? $"Заказ №{order.number} выполнен. Награда {Rubles.Format(FactoryOrder.Reward)}" :
            $"{player.Name} {(line.Running?"запустил":"настроил")} линию {cmd.Line:00}.";
        if(order.Complete)
        {
            Economy.PayCrew(world,shift.Contributors,FactoryOrder.Reward,$"Заказ №{order.number}");
            foreach(var member in world.Players.Values)
                if(member.Outfit?.JoinedOrder==order.number) member.Outfit.Credits++;
        }
        world.Report(notice);
        foreach(int id in world.Online) world.Notices.Add(new(id,notice,"ok"));
        return null;
    }

    // Short place names stay useful when a crew member is behind a wall or out of view.
    public static string Area(Sector site, Player player,bool hub=false)
    {
        double x = (player.X-site.StartX)*(site.Seed==West?-1:1), z = site.StartZ-player.Z;
        if (player.Y > .001) return player.Y >= Route(site.Seed).Points[2].Y-.01 ? "Площадка" : "Лестница";
        if (site.Seed==West && x is > 9 and < 27 && z is >= 32 and < 44) return "Приёмка";
        if (x is > 9 and < 22.4 && z > 22 && z < (site.Seed==West?32:31)) return "Склад";
        if (x is > -8 and < 9 && z is >= 31 and < 43) return "Цех";
        if (Math.Abs(x) < 3.5 && z is > 26 and < 31) return "Ворота";
        return z<4 ? "КПП" : hub?"Хаб":"Двор";
    }

    public static string? Apply(World world, Player player, Command command)
    {
        if(world.Rules!=null && command.Type is "lineTurn" or "lineStart" or "newOrder" or "inspect" or "nextRound" or "foreman")
            return "Это действие недоступно в хабе.";
        var shift = world.Courtyard!;
        var route = Route(world.Maps[world.YardId].Seed);
        switch (command.Type)
        {
            case "desk" when world.Home!=null:
            case "base" when world.Home!=null:
                var yard=world.Maps[HomeId];
                int stop=0;
                if(command.Type=="desk")
                {
                    bool west=yard.Seed==West;
                    stop=HubStop.Near(west,player.X-yard.StartX,player.Y,yard.StartZ-player.Z);
                    if(stop==0 || command.Id!=stop || stop==HubStop.Power &&
                        (world.Rules==null || world.Locker==null || !UI06Atlas.Member(player)))return "Подойди к месту обслуживания.";
                    var place=HubStop.At(stop,west);
                    double dx=yard.StartX+place.X-player.X,dz=yard.StartZ-place.Z-player.Z;
                    double d=Math.Sqrt(dx*dx+dz*dz);
                    if(d>.1 && Physics.Wall(yard,player.X,1.3,player.Z,dx/d,0,dz/d,d)<d-.08)
                        return "Обойди препятствие.";
                    if(stop==HubStop.Range){world.Enter(player,world.Maps[-1]);return null;}
                }
                else if (Station(yard,player)!=0) return "Вход на базу у проходной.";
                player.HubDesk=stop;
                player.Wave=0;
                player.Zone=0;
                player.Grounded(true);
                player.Stop();
                world.Changed=true;
                return null;
            case "lineTurn" or "lineStart" or "newOrder":
                return Work(world,player,command);
            case "input" when command.Input is {} input:
                player.Input(input with { Fire = false });
                return null;
            case "wave":
                if (player.Wave <= 0) player.Wave = 1.94;
                return null;
            case "jacket" when command.Id is 0 or 1:
                player.Outfit!.Jacket = command.Id == 1;
                return null;
            case "bag" when command.Id is 0 or 1:
                if(world.Rules!=null)return "Рюкзак можно сменить в снаряжении на базе.";
                player.Outfit!.Backpack = command.Id == 1;
                return null;
            case "foreman" when command.Id is 0 or 1:
                player.Outfit!.Foreman = command.Id == 1;
                return null;
            case "supply" or "unload" when command.Id == route.Case.Id:
                if(world.Rules!=null)return "На базе используй личный тайник или общий склад.";
                var box=route.Case;
                var store = shift.Supplies;
                if (command.Rev != store.Revision) return "Напарник уже сдвинул крышку.";
                if (Math.Abs(player.Y-box.Y)>.65 || Physics.Distance(player.X,player.Z,box.X,box.Z)>1.65 ||
                    Physics.Wall(world.Maps[world.YardId],player.X,player.Y+1.35,player.Z,box.X-player.X,
                        box.Y+.71-player.Y-1.35,box.Z-player.Z,1)<.99)
                    return "Подойдите к ящику у синих бочек.";
                if(command.Type=="unload")
                {
                    if(world.Locker is not {} vault || !store.Open || store.Emptied)return "В ящике нет доступных вещей.";
                    for(int lamp=0;lamp<store.Lamps;lamp++)vault.Store(vault.Create("lamp"));
                    vault.Store(vault.Create("bolts",store.Bolts));
                    vault.Store(vault.Create("wire"));
                    store.Emptied=true;
                    world.Report($"{player.Name} передал содержимое ящика 17 на стеллаж.");
                    world.Notices.Add(new(player.Id,"Ящик 17 разгружен. Вещи на складе базы.","ok"));
                }
                else store.Open = !store.Open;
                store.By = player.Id;
                store.Revision = store.Revision == int.MaxValue-1 ? 0 : store.Revision+1;
                world.Changed = true;
                return null;
            case "inspect":
                if (command.Rev != shift.Round) return "Смена уже обновилась.";
                var point = route.Points.FirstOrDefault(p => p.Id == command.Id);
                if (point == null) return "Нет такой точки.";
                int i = point.Id - 1;
                if (shift.Owners[i] != 0) return "Напарник уже проверил эту точку.";
                if (Math.Abs(player.Y - point.Y) > .65 ||
                    Physics.Distance(player.X, player.Z, point.X, point.Z) > 2.2 ||
                    Physics.Wall(world.Maps[world.YardId],player.X,player.Y+1.1,player.Z,point.X-player.X,
                        point.Y-player.Y,point.Z-player.Z,1) < .99)
                    return "Подойдите к отметке на нужном уровне.";
                shift.Owners[i] = player.Id;
                world.Report($"{player.Name} отмечает точку «{point.Name}».");
                return null;
            case "nextRound":
                if (command.Rev != shift.Round || shift.Owners.Contains(0)) return "Сначала закончите обход.";
                shift.Round++;
                Array.Clear(shift.Owners);
                world.Report($"{player.Name} начинает обход {shift.Round}.");
                return null;
            default:
                return world.Rules==null?"Это действие недоступно во дворе.":"Это действие недоступно в хабе.";
        }
    }
}

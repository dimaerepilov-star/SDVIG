using System.Security.Cryptography;
using System.Text.Json;

namespace Sdvig;

// The build exports collision bounds from the same scene the two players load.
internal static class SettlementLive
{
    internal const int Size = 250, Seed = 2000;
    internal const int ItemId = 4000;
    internal sealed record Layout(int Width, int Depth, int Seed, double StartX, double StartZ, Block[] Blocks,
        SettlementPoint[]? Points, SettlementVehicle.Route? Vehicle);

    internal static (Layout Layout, string Hash) ReadLayout(string path)
    {
        var data = File.ReadAllBytes(path);
        var layout = JsonSerializer.Deserialize<Layout>(data, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (layout is not { Width: Size, Depth: Size, Seed: Seed, Blocks.Length: > 0 } ||
            !(layout.StartX >= 10 && layout.StartX <= Size - 10 &&
              layout.StartZ >= 10 && layout.StartZ <= Size - 10) ||
            layout.Blocks.Any(b => b == null || !double.IsFinite(b.X + b.Z + b.W + b.D + b.H + b.Y) ||
                b.W <= 0 || b.D <= 0 || b.H <= 0))
            throw new InvalidDataException("Invalid Settlement live layout.");
        return (layout,Convert.ToHexString(SHA256.HashData(data)));
    }

    public static Sector Load(World world, string path)
    {
        var (layout,hash)=ReadLayout(path);
        var sector = new Sector
        {
            Id = world.NextMap++, Width = Size, Depth = Size, Seed = Seed, Goal = "region", Region = 3,
            Theme = hash, StartX = layout.StartX, StartZ = layout.StartZ,
            Blocks = layout.Blocks.ToList()
        };
        for (int i = 0; i < 4; i++)
        {
            var (x, z) = Pad(sector, i);
            if (!Physics.Clear(sector, x, z)) throw new InvalidDataException($"Settlement spawn {i} is blocked.");
        }
        if (layout.Points?.FirstOrDefault(p => p is { Id: "flat" }) is { } flat &&
            layout.Points.FirstOrDefault(p => p is { Id: "entry" }) is { } entry)
        {
            double residentX = entry.X + 4, residentZ = entry.Z + 2;
            if (!Physics.Clear(sector, flat.X, flat.Z) || !Physics.Clear(sector, residentX, residentZ))
                throw new InvalidDataException("Settlement item or resident is blocked.");
            sector.Drops.Add(new(ItemId, flat.X, flat.Z, 1, Manual: true));
            sector.Targets.Add(new Target { Id = 1, Kind = "resident", X = residentX, Z = residentZ,
                HomeX = residentX, HomeZ = residentZ, Hp = 100, MaxHp = 100 });
        }
        world.Locker ??= new Locker();
        if (layout.Vehicle is { } route)
        {
            if (route.X != sector.StartX || route.South != sector.StartZ ||
                !(route.HalfWidth > .8 && route.HalfWidth < 2 && route.HalfLength > 1 && route.HalfLength < 4) ||
                !(route.North >= 8 && route.North < route.South - route.HalfLength * 2))
                throw new InvalidDataException("Invalid Settlement vehicle route.");
            new SettlementVehicle(sector, route).AddHull();
        }
        world.Maps.Add(sector.Id, sector);
        return sector;
    }

    static (double X, double Z) Pad(Sector sector, int index) =>
        (sector.StartX - 5 - 2 * (index / 2), sector.StartZ - 6 * (index % 2));

    public static void Join(World world, Sector sector, Player player)
    {
        var others = world.Players.Values.Where(p => p != player && world.Online.Contains(p.Id));
        int pad = Enumerable.Range(0, 4).MaxBy(i =>
        {
            var (x, z) = Pad(sector, i);
            return others.Select(p => Physics.Distance(x, z, p.X, p.Z)).DefaultIfEmpty(0).Min() >= 1 ? -i : -i - 4;
        });
        bool entering = player.Zone != sector.Id;
        if (entering) player.Gear[0] = player.Gear[0] with { Kind = "compact" };
        player.Stats = Armory.Describe(player.Gear, campaign: true);
        if (entering)
        {
            player.Body = new Body();
            player.Grid = new Backpack();
            player.Energy = player.MaxEnergy;
            player.Grid.Items.Add(world.Locker!.Create(player.Stats.Family, 12));
        }
        (player.X, player.Z) = Pad(sector, pad);
        player.Zone = sector.Id;
        player.Yaw = pad % 2 == 0 ? 0 : Math.PI;
        player.Input(new Controls(Yaw: player.Yaw, Zone: sector.Id));
        Console.WriteLine($"Settlement join world={world.WorldId} player={player.Id} zone={sector.Id} online={world.Online.Count} layout={sector.Theme}");
    }
}

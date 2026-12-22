namespace Sdvig;

// Isolated Settlement route. All coordinates here use server X/Z and yaw in radians.
public sealed class SettlementVehicle(Sector map, SettlementVehicle.Route route)
{
    public sealed record Route(double X, double South, double North, double HalfWidth, double HalfLength);
    public int Driver { get; private set; }
    double x = route.X, z = route.South, yaw, speed;
    int hullIndex = -1, revision;
    string action = "parked";
    bool blocked;
    const double DoorClearance = .8, HullBottom = .1, HullHeight = 3, Clearance = .025;

    public void AddHull()
    {
        if (map.SettlementVehicle != null || !Fits(x, z, yaw, []))
            throw new InvalidDataException("Settlement vehicle spawn is blocked or already initialized.");
        hullIndex = map.Blocks.Count;
        map.Blocks.Add(Hull());
        map.SettlementVehicle = this;
    }

    Block Hull() => new(x, z, 2 * route.HalfWidth, 2 * route.HalfLength, HullHeight, Angle: yaw, Y: HullBottom);

    public object Snapshot() => new
    {
        type = "settlementVehicle", zone = map.Id, x, z, yaw, speed, driver = Driver,
        doorX = DoorX, doorZ = DoorZ, blocked, revision, action
    };

    double DoorX => x - Math.Cos(yaw) * (route.HalfWidth + DoorClearance);
    double DoorZ => z - Math.Sin(yaw) * (route.HalfWidth + DoorClearance);
    IEnumerable<Player> Others(World world) => world.Players.Values.Where(p =>
        p.Zone == map.Id && p.Id != Driver && world.Online.Contains(p.Id));

    public void Use(World world, Player player)
    {
        if (player.Zone != map.Id || player.Down || player.Action != null) return;
        if (Driver != 0 && Driver != player.Id) return;
        if (Driver == 0)
        {
            if (Physics.Distance(player.X, player.Z, DoorX, DoorZ) >= 1.8 ||
                player.Feet > .3 || player.Stance != 0 || player.Reload > 0) return;
            Driver = player.Id;
            player.Stop();
            Seat(player);
            Log("boarded");
            return;
        }
        if (Math.Abs(speed) > .05) return;
        double cos = Math.Cos(yaw), sin = Math.Sin(yaw);
        for (double offset = route.HalfWidth + Physics.Radius + .05; offset <= route.HalfWidth + DoorClearance + .001; offset += .065)
        {
            if (ClearExit(world, x - cos * offset, z - sin * offset)) continue;
            Log("exitBlocked");
            return;
        }
        if (!ClearExit(world, DoorX, DoorZ))
        {
            Log("exitBlocked");
            return;
        }
        player.X = DoorX;
        player.Z = DoorZ;
        player.Y = 0;
        player.Grounded(reset: true);
        player.Stop();
        Driver = 0;
        blocked = false;
        Log("exited");
    }

    bool ClearExit(World world, double exitX, double exitZ) =>
        Physics.Clear(map, exitX, exitZ) &&
        !Others(world).Any(p => p.Feet < 1.8 && Physics.Distance(exitX, exitZ, p.X, p.Z) < 2 * Physics.Radius);

    public void Disconnect(Player player)
    {
        if (Driver != player.Id) return;
        Driver = 0;
        speed = 0;
        blocked = false;
        Log("released");
    }

    public void Step(World world, Player player)
    {
        const double dt = Simulation.Step / 2, turnRate = 4 * Math.PI / 180;
        player.Idle += Simulation.Step;
        if (player.Idle > .45) player.Stop();
        var input = player.Keys;
        var others = Others(world).ToArray();
        bool hit = false;
        for (int step = 0; step < 2; step++)
        {
            double target = input.Brake ? 0 : input.Forward * 10;
            double delta = (target == 0 ? 14 : 8) * dt;
            speed += Math.Clamp(target - speed, -delta, delta);
            double distance = speed * dt, angle = (yaw + input.Right * distance * turnRate) % Math.Tau;
            double nx = x + Math.Sin(angle) * distance, nz = z - Math.Cos(angle) * distance;
            if (!Fits(nx, nz, angle, others))
            {
                speed = 0;
                hit = true;
                break;
            }
            x = nx;
            z = nz;
            yaw = angle;
        }
        map.Blocks[hullIndex] = Hull();
        Seat(player);
        if (hit && !blocked) Log("stoppedAtObstacle");
        blocked = hit;
    }

    void Seat(Player player)
    {
        player.Grounded(reset: true);
        player.X = x;
        player.Z = z;
        player.Y = 1.4;
        player.Yaw = yaw;
        player.Pitch = 0;
    }

    bool Fits(double nx, double nz, double angle, Player[] others)
    {
        var (s, c) = Math.SinCos(angle);
        double width = Math.Abs(c) * route.HalfWidth + Math.Abs(s) * route.HalfLength;
        double length = Math.Abs(s) * route.HalfWidth + Math.Abs(c) * route.HalfLength;
        if (Math.Abs(nx - route.X) + width > 4 || nz - length < route.North - route.HalfLength ||
            nz + length > route.South + route.HalfLength) return false;
        for (int i = 0; i < map.Blocks.Count; i++)
        {
            var other = map.Blocks[i];
            if (i == hullIndex || other.Y + other.H <= HullBottom || other.Y >= HullBottom + HullHeight) continue;
            if (Math.Abs(other.X - nx) > width + other.W + other.D ||
                Math.Abs(other.Z - nz) > length + other.W + other.D) continue;
            if (Intersects(nx, nz, s, c, other)) return false;
        }
        foreach (var other in others)
        {
            if (other.Feet >= HullBottom + HullHeight) continue;
            double dx = other.X - nx, dz = other.Z - nz;
            double localX = Math.Max(0, Math.Abs(dx * c + dz * s) - route.HalfWidth);
            double localZ = Math.Max(0, Math.Abs(-dx * s + dz * c) - route.HalfLength);
            if (localX * localX + localZ * localZ < Physics.Square(Physics.Radius + Clearance)) return false;
        }
        return true;
    }

    bool Intersects(double nx, double nz, double s, double c, Block other)
    {
        var (os, oc) = Math.SinCos(other.Angle);
        double parallel = Math.Abs(c * oc + s * os), cross = Math.Abs(c * os - s * oc);
        double dx = other.X - nx, dz = other.Z - nz, w = other.W / 2, l = other.D / 2;
        return Math.Abs(dx * c + dz * s) <= route.HalfWidth + w * parallel + l * cross + Clearance &&
            Math.Abs(-dx * s + dz * c) <= route.HalfLength + w * cross + l * parallel + Clearance &&
            Math.Abs(dx * oc + dz * os) <= w + route.HalfWidth * parallel + route.HalfLength * cross + Clearance &&
            Math.Abs(-dx * os + dz * oc) <= l + route.HalfWidth * cross + route.HalfLength * parallel + Clearance;
    }

    void Log(string next)
    {
        action = next;
        revision++;
        Console.WriteLine(FormattableString.Invariant(
            $"Settlement vehicle action={action} revision={revision} driver={Driver} x={x:F4} z={z:F4} yaw={yaw:F4} doorX={DoorX:F4} doorZ={DoorZ:F4}"));
    }
}

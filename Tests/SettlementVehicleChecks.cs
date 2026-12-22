using Sdvig;

internal static class SettlementVehicleChecks
{
    public static void Run()
    {
        var world = World.New();
        var map = new Sector { Id = 4, Width = 250, Depth = 250, StartX = 125, StartZ = 232 };
        world.Maps.Add(map.Id, map);
        map.Blocks.Add(new(125, 209, 7.5, 1, 1.5, Y: .05));
        map.Blocks.Add(new(122.85, 212.7, .65, 2.6, 1.3, Y: .05));
        var truck = new SettlementVehicle(map, new SettlementVehicle.Route(125, 232, 14, 1.25, 3));
        truck.AddHull();
        var driver = world.Connect("driver");
        var observer = world.Connect("observer");
        driver.Zone = observer.Zone = map.Id;
        driver.X = 120; driver.Z = 232;
        observer.X = 118; observer.Z = 219;
        void Require(bool ok, string detail)
        {
            if (!ok) throw new InvalidDataException($"Settlement drive: {detail}");
        }
        void Tick(double throttle, double steer = 0, bool brake = false)
        {
            driver.Input(new(Forward: throttle, Right: steer, Zone: map.Id, Drive: true, Brake: brake));
            Simulation.Tick(world);
            var hull = map.Blocks[^1];
            double width = 1.25 * Math.Abs(Math.Cos(driver.Yaw)) + 3 * Math.Abs(Math.Sin(driver.Yaw));
            double length = 1.25 * Math.Abs(Math.Sin(driver.Yaw)) + 3 * Math.Abs(Math.Cos(driver.Yaw));
            Require(Math.Abs(hull.X - 125) + width <= 4.0001, "hull left the marked road");
            Require(hull.Z - length >= 209.5, "hull intersected the barrier");
        }

        truck.Use(world, driver);
        Require(truck.Driver == 0, "boarding from too far away");
        driver.X = 122.9;
        truck.Use(world, driver);
        Require(truck.Driver == driver.Id, "boarding");
        truck.Use(world, observer);
        Require(truck.Driver == driver.Id, "second player acquired the occupied seat");
        double lowest = 0, highest = 0;
        for (int i = 0; i < 145; i++)
        {
            double progress = 232 - driver.Z;
            double curve = progress < 13 ? .24 * Math.Sin(progress * Math.Tau / 13) : 0;
            Tick(1, (curve - .11 * (driver.X - 125) - driver.Yaw) / .12);
            lowest = Math.Min(lowest, driver.Yaw);
            highest = Math.Max(highest, driver.Yaw);
        }
        Require(lowest < -.06 && highest > .06, "both steering directions");
        double stopped = driver.Z;
        Tick(1);
        Require(driver.Z == stopped && stopped is > 212.45 and < 212.85, "stop at barrier");
        truck.Use(world, driver);
        Require(truck.Driver == driver.Id && driver.Z == stopped, "obstructed exit moved driver");
        for (int i = 0; i < 120 && driver.Z < 218; i++) Tick(-.55);
        for (int i = 0; i < 20; i++) Tick(0, brake: true);
        truck.Use(world, driver);
        Require(truck.Driver == 0 && driver.Y == 0 && Physics.Clear(map, driver.X, driver.Z) &&
            driver.Z >= 218, "safe exit");
        Console.WriteLine(FormattableString.Invariant(
            $"PASS board, both turns ({lowest:F4}..{highest:F4}), barrier Z={stopped:F4}, blocked exit, clear exit ({driver.X:F4},{driver.Z:F4})"));
    }
}

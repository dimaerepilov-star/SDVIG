namespace Sdvig;

public record Module(string Key, string Name, string Hint, int Armor = 0, int Repairs = 0,
    int Repair = 0, int Mobility = 0, int Pickup = 0, int Saved = 0, int Haul = 0, string Source = "");
public record KitStats(int Armor, int Repairs, int Repair, int Mobility, int Pickup, int Saved, int Haul);
public record Part(int Id, string Kind, double X, double Y, double Z, int Angle, int Tilt = 0, int Turn = 0);
public record Pair(string First, string Second, string Effect, int Repair = 0, int Pickup = 0, int Armor = 0);
public record Bond(int First, int Second, int Rule);
public record Blueprint(int Id, string Title, string Author, Part[] Parts);
public record Specs(int VolleyDamage, int Delay, int Capacity, int Recharge, int Rays, int Armor, RigShape Model, int ReadyMs = 175, int FieldOfView = 53, string Family="", int Vertical=100, int Horizontal=100)
{
    public double Power => (double)VolleyDamage / Rays;
    // Round once per target, never once per pellet. Full hits always add up to VolleyDamage.
    public int DamageForHits(int hits) => (VolleyDamage * hits + Rays / 2) / Rays;
    public string Mode => Rays == 1 ? "focus" : "fan";
    public int Magazine => (Capacity + Simulation.Cost / 2) / Simulation.Cost;
    public double ReloadTime => Math.Round(Math.Clamp(58d / Recharge, .85, 2.7), 2);
}

public static class Workshop
{
    // Stable inventory keys keep saved layouts and shared plans readable across releases.
    public const int Limit = 9;
    public const double Reach = 1.68;
    public const double Clearance = .84;
    public const double PairDistance = 1.46;
    public static readonly Pair[] Pairs =
    [
        new("spark", "tide", "+5 к ремонту", Repair: 5),
        new("cell", "flux", "+10 см к радиусу сбора", Pickup: 10),
        new("echo", "shell", "+8 к броне", Armor: 8)
    ];

    // At most one bonus per pairing, even when both kinds are repeated.
    public static IEnumerable<Bond> Bonds(Part[] parts)
    {
        for (int i = 0; i < Pairs.Length; i++)
        {
            var pair = Pairs[i];
            var near = (from a in parts where a.Kind == pair.First
                        from b in parts where b.Kind == pair.Second
                        let d = Distance(a, b) where d <= PairDistance
                        orderby d select new Bond(a.Id, b.Id, i)).FirstOrDefault();
            if (near != null) yield return near;
        }
    }

    public static readonly Module[] Catalog =
    [
        new("spark", "Ремнабор", "Один дополнительный ремонт защиты за вылазку.", Repairs: 1),
        new("echo", "Гермокейс", "Сохраняет одну единицу груза при потере брони.", Saved: 1),
        new("flux", "Фляга", "Добавляет 2% к скорости передвижения.", Mobility: 2),
        new("cell", "Перчатки", "Увеличивают радиус сбора на 10 см.", Pickup: 10),
        new("tide", "Стяжки", "Добавляют 4 единицы брони при каждом ремонте.", Repair: 4),
        new("shell", "Вставка", "Добавляет 8 единиц брони.", Armor: 8),
        new("arc", "Сумка", "Даёт ещё 2 единицы при доставке груза.", Haul: 2, Source: "Контрольная смена"),
        new("stasis", "Накладки", "Добавляют 16 единиц брони.", Armor: 16, Source: "Подвижный рубеж")
    ];

    public static Part[] Starter() =>
    [
        new(0, "core", 0, 0, 0, 0), new(1, "spark", 1.43, .06, 0, 0),
        new(2, "flux", -1.42, .04, 0, 0), new(3, "cell", -.63, -.98, 0, -18),
        new(4, "tide", .1, .99, -.08, 0)
    ];

    public static double Distance(Part a, Part b) =>
        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));

    public static string? Validate(Part[] parts)
    {
        if (parts.Length is < 1 or > Limit || parts.Any(part => part is null)
            || parts[0] != Starter()[0] || parts.Select(p => p.Id).Distinct().Count() != parts.Length)
            return "Проверьте основу рюкзака и число предметов.";
        foreach (var p in parts.Skip(1))
        {
            if (p.Id is < 1 or > 999999 || !Catalog.Any(m => m.Key == p.Kind)
                || !double.IsFinite(p.X + p.Y + p.Z) || Math.Abs(p.X) > 3.5
                || Math.Abs(p.Y) > 2 || Math.Abs(p.Z) > 1.5 || p.Angle is < -180 or > 180
                || p.Tilt is < -180 or > 180 || p.Turn is < -180 or > 180)
                return "Предмет за пределами стола.";
            if (parts.Any(q => q.Id != p.Id && Distance(p, q) < Clearance))
                return "Предметы слишком близко друг к другу.";
            if (p.Kind is "arc" or "stasis" && parts.Count(q => q.Kind == p.Kind) > 1)
                return "Каждый особый предмет можно взять один раз.";
        }
        var connected = new HashSet<int> { 0 };
        // Repeated expansion handles arbitrary list order, branches and loops.
        int before;
        do
        {
            before = connected.Count;
            foreach (var p in parts)
                if (parts.Any(q => connected.Contains(q.Id) && Distance(p, q) <= Reach))
                    connected.Add(p.Id);
        } while (connected.Count != before);
        return connected.Count == parts.Length ? null : "Стропа не дотянется. Подвиньте предмет ближе к соседнему.";
    }

    public static KitStats Describe(Part[] parts)
    {
        var items = parts.Skip(1).Select(p => Catalog.First(m => m.Key == p.Kind)).ToArray();
        var bonuses = Bonds(parts).Select(b => Pairs[b.Rule]).ToArray();
        return new(items.Sum(m => m.Armor) + bonuses.Sum(b => b.Armor), 1 + items.Sum(m => m.Repairs),
            28 + items.Sum(m => m.Repair) + bonuses.Sum(b => b.Repair), items.Sum(m => m.Mobility),
            135 + items.Sum(m => m.Pickup) + bonuses.Sum(b => b.Pickup), items.Sum(m => m.Saved), items.Sum(m => m.Haul));
    }
}

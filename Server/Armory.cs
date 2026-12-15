namespace Sdvig;

public record Slot(int Id, string Name, int Parent = -1, bool Optional = false);
public record Variant(int Slot, string Key, string Name, string Hint, int Power = 0, int Delay = 0,
    int Capacity = 0, int Recharge = 0, int Armor = 0, string[]? Fits = null, string Sample = "", int ReadyMs = 0, int View = 0,
    int Vertical=0, int Horizontal=0);
public record Fitting(int Slot, string Key, string? Reason, string[]? Preview, Specs? Stats);
public record RigShape(double Back, double Front, double Tip, bool Shotgun)
{
    // Both WebGL views rotate the mesh about this point in camera space.
    public float Scale => .14f;
    public float Side => .25f;
    public float Drop => .28f;
    public float Depth => .48f + (float)Tip * Scale;
}

// The slot tree is ordered parent-first. Keys belong to the game, never to external assets.
public static class Armory
{
    public const int ShotgunPellets = 11;
    public static readonly Slot[] Slots =
    [
        new(0, "Платформа"),
        new(1, "Цевьё", 0),
        new(2, "Приклад", 0),
        new(3, "Оптика", 0, true),
        new(4, "Магазин", 0),
        new(5, "Насадка", 1, true),
        new(6, "Нижний модуль", 1, true),
        new(7, "Крепление", 3, true),
        new(8, "Покрытие", 0)
    ];

    public static readonly Variant[] Items =
    [
        new(0, "ks-m", "Каскад М", "Карабин. Универсальная основа для всех вариантов цевья."),
        new(0, "ks-k", "Каскад К", "Компактный карабин. Высокий темп, меньше урона за выстрел.", Power:-4, Delay:-38),
        new(0, "ks-d", "Прибой", $"Дробовик. {ShotgunPellets} дробин со случайным разбросом по кругу.", Power:-12, Delay:240, Capacity:-40),
        new(1, "fort", "Форт", "Защищённая секция. Поддерживает оба нижних модуля.", Armor:5),
        new(1, "swift", "Стриж", "Короткое цевьё без нижнего слота. Ускоряет перезарядку.", Recharge:6),
        new(1, "range", "Горизонт", "Длинный профиль. Бонус к урону.", Power:4, Delay:25, Fits:["ks-m"]),
        new(2, "wedge", "Клин", "Облегчённая версия с бонусом к темпу.", Delay:-10),
        new(2, "loop", "Дуга", "Открытый профиль. Бонус к боезапасу.", Capacity:20),
        new(2, "solid", "Бастион", "Тяжёлый вариант. Бонус к броне.", Armor:18, Delay:12, Fits:["ks-m"]),
        new(3, "iris", "Ирис", "Открытая оптика с дополнительным слотом.", Recharge:2),
        new(3, "horizon", "Меридиан", "Закрытая оптика с бонусом к урону.", Power:3, Delay:18),
        new(3, "mini", "Блик", "Низкий профиль без дополнительного слота.", Delay:-14),
        new(4, "standard", "Штатный", "Стандартный боезапас.", Capacity:20),
        new(4, "slim", "Ритм", "Меньше боезапас, быстрее перезарядка.", Recharge:10),
        new(4, "double", "Каскад XL", "Увеличенный боезапас, медленная перезарядка.", Capacity:50, Recharge:-7),
        new(5, "focus", "Фокус", "Бонус к урону.", Power:4),
        new(5, "vortex", "Вихрь", "Бонус к темпу и скорости перезарядки.", Recharge:4, Delay:-20),
        new(5, "wave", "Волна", "Больше урона и дополнительный патрон.", Power:8, Capacity:10, Delay:50, Fits:["fort","range"]),
        new(6, "ridge", "Грань", "Сокращает задержку между выстрелами.", Delay:-15, Fits:["fort","range"]),
        new(6, "guard", "Рубеж", "Усиливает броню за счёт боезапаса.", Armor:14, Capacity:-10, Fits:["fort"]),
        new(7, "sync", "Кронштейн", "Ускоряет перезарядку.", Recharge:4, Fits:["iris","horizon"]),
        new(7, "chain", "Лёгкая рама", "Повышает темп и скорость перезарядки.", Delay:-12, Recharge:6, Fits:["iris","horizon"], Sample:"arc"),
        new(7, "slow", "Защитная рамка", "Добавляет 12 единиц брони. Немного снижает темп.", Armor:12, Delay:12, Fits:["iris","horizon"], Sample:"stasis"),
        new(8, "sand", "Песок", "Матовая керамика и тёмный композит."),
        new(8, "coal", "Графит", "Тёмно-серое сатиновое покрытие."),
        new(8, "pine", "Хвоя", "Приглушённая олива и чёрный композит."),
        new(8, "frost", "Иней", "Светло-серая керамика и графит.")
    ];

    static readonly Dictionary<string, Variant> ByKey = Items.Concat(GameCatalog.Extra).ToDictionary(m => m.Key);
    public static bool IsModern(Part[] parts) => parts.Length>0 && parts[0]?.Kind is {} key && ByKey.TryGetValue(key,out var model) && model.Slot==0;
    static Part Node(Variant m) => new(m.Slot, m.Key, 0, 0, 0, 0);
    public static Part[] Starter() => Slots.Select(s => Node(Items.First(m => m.Slot == s.Id))).ToArray();

    public static Specs Describe(Part[] parts,bool campaign=false)
    {
        if(LoadoutDraft.Issued(parts))return new(21,campaign?GameCatalog.Interval(315):315,120,44,1,0,new(-1.1,1.1,1.16,false),127,55,"ammo",72,83);
        var mods = parts.Select(p => campaign?CampaignRules.Catalog[p.Kind]:ByKey[p.Kind]).ToArray();
        bool compact = GameCatalog.Short(parts[0].Kind), shotgun = GameCatalog.Scatter(parts[0].Kind);
        double back = (compact ? -3.11 : shotgun ? -4.55 : -4.02) + (parts[2].Kind == "loop" ? .22 : 0);
        double front = (parts[1].Kind switch { "swift" => 2.07, "range" => 3.55, _ => 2.88 })
            + (compact ? -.69 : shotgun ? 1.23 : 0);
        // Display bounds of the individual meshes in the workbench.
        if(campaign)
        {
            back=parts[0].Kind switch {
                "compact"=>-2.15,"forsa"=>-2.95,"granit"=>-3.55,"rubezh"=>-4.45,"promyslovik"=>-4.85,_=>back};
            front+=parts[0].Kind switch {"granit"=>-.20,"rubezh"=>1.07,"promyslovik"=>.49,_=>0};
        }
        double tip = front + (mods.FirstOrDefault(m => m.Slot == 5)?.Key switch
            { "wave" => 1.15, "focus" => .75, "vortex" => .58, _ => .34 });
        // Round the score for the complete action independently of the number of effects.
        int volleyDamage = (26 + mods.Sum(m => m.Power)) * (shotgun ? 3 : 1);
        int delay=campaign && parts[0].Kind=="ks-m" ? 100 : 305 + mods.Sum(m=>m.Delay);
        var stats=new Specs(volleyDamage, delay, 90 + mods.Sum(m => m.Capacity),
            35 + mods.Sum(m => m.Recharge), shotgun ? ShotgunPellets : 1, 85 + mods.Sum(m => m.Armor),
            parts[0].Kind=="victoria"?new(-1.1,1.1,1.16,false):new(back, front, tip, shotgun), 175 + mods.Sum(m=>m.ReadyMs), mods.FirstOrDefault(m=>m.Slot==3)?.View is >0 and var view ? view : 53);
        return campaign?GameCatalog.Profile(stats,parts):stats;
    }

    static string? Blocked(Variant m, string?[] selection, HashSet<string> research)
    {
        int parent = Slots[m.Slot].Parent;
        if (parent >= 0 && selection[parent] == null) return $"Сначала выберите «{Slots[parent].Name}».";
        if (m.Fits != null && !m.Fits.Contains(selection[parent]))
            return "Совместимо с " + string.Join(" или ", m.Fits.Select(key => $"«{ByKey[key].Name}»")) + ".";
        if (m.Sample.Length > 0 && !research.Contains(m.Sample))
            return m.Sample == "arc" ? "Нужен комплект из контракта «Контрольная смена»." : "Нужен комплект из контракта «Подвижный рубеж».";
        return null;
    }

    static string? Conflict(string?[] selection) =>
        selection[4] == "double" && selection[6] == "guard" ? "«Каскад XL» и «Рубеж» несовместимы." : null;

    // Presets and undo also cross the trust boundary. Reject unknown, unsorted or displaced slots.
    public static string? Validate(Part[] parts, HashSet<string> research,bool partial=false)
    {
        var selection = new string?[Slots.Length];
        int previous = -1;
        foreach (var p in parts)
        {
            if (p?.Kind == null || !ByKey.TryGetValue(p.Kind, out var item) || p != Node(item) || p.Id <= previous)
                return "Проверьте набор модулей.";
            if (Blocked(item,selection,research) is { } problem) return problem;
            selection[p.Id] = p.Kind;
            previous = p.Id;
        }
        if (!partial && Slots.Any(s => !s.Optional && selection[s.Id] == null)) return "Не хватает обязательного модуля.";
        return Conflict(selection);
    }

    public static Fitting Fit(Part[] current, HashSet<string> research, int slot, string key,bool campaign=false)
    {
        Fitting Error(string reason) => new(slot, key, reason, null, null);
        if ((uint)slot >= Slots.Length) return Error("Неизвестный узел.");
        var selected = new string?[Slots.Length];
        if (campaign && slot == 0 && (current.Length == 0 || current[0].Kind != key))
        {
            // A new campaign drawing starts with the factory defaults for required slots only.
            foreach (var s in Slots)
                if (!s.Optional && s.Id != 0) selected[s.Id] = Items.First(m => m.Slot == s.Id).Key;
        }
        else foreach (var p in current) selected[p.Id] = p.Kind;
        if (key == "")
        {
            if (!Slots[slot].Optional) return Error("Обязательный узел можно только заменить.");
            selected[slot] = null;
        }
        else
        {
            if (!ByKey.TryGetValue(key, out var item) || item.Slot != slot) return Error("Неверный модуль для этого узла.");
            if (Blocked(item,selected,research) is { } reason) return Error(reason);
            selected[slot] = key;
        }

        // A parent replacement may unseat optional children. Return the entire proposed change for preview.
        foreach (var s in Slots)
        {
            if (selected[s.Id] is not { } k || Blocked(ByKey[k],selected,research) == null) continue;
            if (!s.Optional) return Error($"Сначала замените «{ByKey[k].Name}».");
            selected[s.Id] = null;
        }
        if (Conflict(selected) is { } conflict) return Error(conflict);
        var keys = selected.OfType<string>().ToArray();
        return new(slot,key,null,keys,Describe(FromKeys(keys),campaign));
    }

    public static Part[] FromKeys(string[] keys) => keys.Select(k => Node(ByKey[k])).ToArray();

    public static IEnumerable<Fitting> Options(World w,Player? p=null)
    {
        var current=p?.Draft??w.Rack;
        foreach (var m in w.Rules!=null?CampaignRules.Items:Items)
        {
            if(GameCatalog.Rare(m.Key))continue;
            if(w.Rules!=null && Components.Dedicated(m.Slot) && !Components.ValidStamp(m.Key,current[0].Kind))continue;
            yield return Fit(current,w.Research,m.Slot,m.Key,w.Home!=null);
        }
        foreach (var s in Slots.Where(s => s.Optional)) yield return Fit(current,w.Research,s.Id,"",w.Home!=null);
    }
}

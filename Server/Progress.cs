namespace Sdvig;

public record Talent(string Key, string Name, string Effect);
public record Branch(string Key, string Name, Talent[] Skills);
public record Perk(string Key, string Name, int Wins, string Effect);

public class Progress
{
    public static readonly Branch[] Branches =
    [
        new("motion", "Полевые навыки", [
            new("speed", "Подвижность", "+3% к скорости"), new("shield", "Стойкость", "+5 к броне")]),
        new("tech", "Снабжение", [
            new("reserve", "Резерв", "+1 патрон в магазине"), new("flow", "Сноровка", "+4% к скорости перезарядки")]),
        new("search", "Разведка", [
            new("magnet", "Сбор", "+0,3 м к радиусу сбора"), new("haul", "Доставка", "+1 к добыче при эвакуации")])
    ];
    public const int CommonLevels = 3, Levels = 5;
    public static readonly Perk[] Perks =
    [
        new("return", "Запасливость", 1, "Один дополнительный ремонт защиты за вылазку."),
        new("insurance", "Страховка", 2, "При потере брони на базу попадёт до 4 единиц материалов."),
        new("relay", "Экспедитор", 3, "За доставку груза после выполнения контракта база получает ещё 2 единицы материалов.")
    ];
    public string Perk { get; set; } = "";
    public int Wins { get; set; }
    public int Points { get; set; } = 1;
    public int Focus { get; set; }
    public int Fan { get; set; }
    public Dictionary<string, int> Ranks { get; set; } = [];
    public int Rank(string key) => Ranks.GetValueOrDefault(key);
    public int Practice(string mode) => mode == "focus" ? Focus : Fan;
    public void Train(string mode)
    {
        if (mode == "focus") Focus++;
        else Fan++;
    }

    public bool Spend(string key)
    {
        if (Points <= 0) return false;
        foreach (var b in Branches)
        {
            if (key == b.Key && b.Skills.All(s => Rank(s.Key) < CommonLevels))
            {
                foreach (var s in b.Skills) Ranks[s.Key] = Rank(s.Key) + 1;
            }
            else if (b.Skills.Any(s => s.Key == key) && Rank(key) >= CommonLevels && Rank(key) < Levels)
                Ranks[key]++;
            else continue;
            Points--;
            return true;
        }
        return false;
    }
}

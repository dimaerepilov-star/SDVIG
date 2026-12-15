namespace Sdvig;

// Ports clockwise from the top. A conveyor segment has exactly two open ends.
public class SortingLine
{
    const int Size = 4;
    public const double Reach = 2.45;
    public int Id { get; set; }
    public double X { get; set; }
    public double Z { get; set; }
    public int Inlet { get; set; }
    public int Outlet { get; set; }
    public int[] Cells { get; set; } = new int[Size * Size];
    public int[] Revisions { get; set; } = new int[Size * Size];
    public bool Running { get; set; }
    public int Room { get; set; }
    public string Location => Room>10 ? $"дворе {Room:00}" : $"цехе {Room:00}";
    public bool Ready => Trace().Ready;

    public static SortingLine Create(Random random, int id, double x, double z, int room)
    {
        var line = new SortingLine { Id = id, X = x, Z = z, Room = room };
        ConveyorGrid.Generate(random,id,line.Cells,out var inlet,out var outlet);
        line.Inlet=inlet;
        line.Outlet=outlet;
        return line;
    }

    public (int[] Path, bool Ready) Trace() => ConveyorGrid.Trace(Inlet,Outlet,Cells);

    public bool Valid() => Inlet is >= 0 and < Size && Outlet is >= 0 and < Size
        && Cells is { Length: Size * Size } && Revisions is { Length: Size * Size }
        && Cells.All(m => m is 0 or 3 or 5 or 6 or 9 or 10 or 12) && Revisions.All(r => r >= 0)
        && (!Running || Ready);

    public bool Near(Sector map, Player p) => p.Zone == map.Id && Math.Abs(p.Y)<.5 && Physics.Distance(p.X, p.Z, X, Z) <= Reach
        && Physics.Wall(map, p.X, Physics.Eye, p.Z, X - p.X, 0, Z - p.Z, 1) >= 1;

    public static string? Operate(World w, Player p, Command cmd)
    {
        if (!w.Maps.TryGetValue(cmd.Id, out var map) || map.Goal != "sorting" || map.Complete ||
            map.Lines.FirstOrDefault(l => l.Id == cmd.Line) is not { } line)
            return "Линия недоступна.";
        if (!p.Accepted.Contains(map.Id)) return "Сначала примите контракт.";
        if (line.Running) return "Эта линия уже работает.";
        if ((w.Rules!=null || cmd.Type == "startLine" || p.Zone != 0) && !line.Near(map, p))
            return $"Подойдите к линии {line.Id:00} в {line.Location}.";

        if (cmd.Type == "turn")
        {
            if (line.Ready) return $"Маршрут уже собран. Запустите линию в {line.Location}.";
            if (cmd.Tile < 0 || cmd.Tile >= line.Cells.Length || line.Cells[cmd.Tile] == 0)
                return "Здесь нет секции.";
            // Two people may edit different tiles at once. Never undo a teammate's turn on the same tile.
            if (line.Revisions[cmd.Tile] != cmd.Rev) return "Напарник уже повернул эту секцию.";
            line.Cells[cmd.Tile] = ConveyorGrid.Rotate(line.Cells[cmd.Tile]);
            line.Revisions[cmd.Tile]++;
            map.Contributors.Add(p.Id);
            if (!line.Ready)
            {
                w.LineUpdates.Add(map.Id);
                return null;
            }
            w.Report($"{p.Name} настроил линию {line.Id:00} в {line.Location}.");
        }
        else
        {
            if (!line.Ready) return "Сначала соедините вход и выход.";
            line.Running = true;
            map.Contributors.Add(p.Id);
            w.Report($"{p.Name} запустил линию {line.Id:00} · {map.Count} из {map.Required}.");
        }
        if (!map.Complete)
        {
            string status = line.Running ? "работает" : $"готова к запуску в {line.Location}";
            foreach (var member in w.Players.Values.Where(m => m.Accepted.Contains(map.Id) && w.Online.Contains(m.Id) && (w.Rules==null || m.Zone==map.Id)))
                w.Notices.Add(new(member.Id, $"Линия {line.Id:00} {status}.", "ok"));
        }
        else w.Finish(map);
        return null;
    }
}

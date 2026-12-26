namespace Sdvig;

// Mode -1 preserves the original 0–2 campaign scale and its loot rules.
public record ExpeditionRules(int Difficulty=1,bool KeepGear=false)
{
    public int Mode {get;init;}=-1;
    public int Hunger {get;init;}=100;
    public int Thirst {get;init;}=100;
    public int Fatigue {get;init;}=100;
    public int Food {get;init;}=100;
    public int Water {get;init;}=100;
    public int Medicine {get;init;}=100;
    public int Population {get;init;}=100;
    public int Loot {get;init;}=100;
    public int Economy {get;init;}=100;
    public int Recovery {get;init;}=100;
    public int DayMinutes {get;init;}=180;
    public int Seasons {get;init;}=100;
    public int Events {get;init;}=100;
    public int Experience {get;init;}=100;

    public static ExpeditionRules Preset(int mode)
    {
        if(mode is <0 or >4)throw new InvalidDataException("Неизвестный режим.");
        int needs=mode switch {0=>80,2 or 3=>120,_=>100};
        int stock=mode switch {0=>120,2=>80,3=>60,_=>100};
        return new(1,mode==0){Mode=mode,Hunger=needs,Thirst=needs,Fatigue=needs,
            Food=stock,Water=stock,Medicine=stock};
    }

    public bool Valid() => Mode is >=-1 and <=4 && Difficulty is >=0 and <=2 &&
        (Mode<0 || Difficulty==1 && (Mode==4 || this==Preset(Mode))) &&
        new[]{Hunger,Thirst,Fatigue,Food,Water,Medicine,Population,Loot,Economy,Recovery,
            DayMinutes,Seasons,Events,Experience}.All(n=>n is >=1 and <=500);

    public bool Trophy(int legacyChance,int value)=>Mode<0?Roll(legacyChance,value):
        value>=0 && value<(KeepGear?200:400);

    public static void Apply(World world,ExpeditionRules next,bool owner,bool creating)
    {
        if(!owner || !creating && world.Rules==null)throw new InvalidDataException("Только владелец может менять правила.");
        if(next.Mode<0 || !next.Valid())throw new InvalidDataException("Проверьте параметры режима.");
        if(!creating && world.Rules==next)return;
        if(!creating && world.Players.Values.Any(p=>p.Zone>0))
            throw new InvalidDataException("Сначала завершите вылазку.");
        if(!creating)world.RuleHistory.Add(new(world.ShiftTicks,world.Rules!,next));
        world.CalendarMinutes=world.ClockMinutes;
        world.Rules=next;
    }

    public int Chance(int ordinaryPercent)=>Math.Clamp(ordinaryPercent,0,100)* (KeepGear?25:100);
    public int Integrity(int ordinaryPercent)=>Math.Clamp(ordinaryPercent,0,100)/(KeepGear?4:1);

    public static void CheckSlot(World w,string path,string? create,string? resume,string? difficulty,bool keep)
    {
        if(create==null && resume==null)return;
        if(!Guid.TryParseExact(create??resume,"N",out var id) || id==Guid.Empty ||
           create!=null && resume!=null)throw new InvalidDataException("Неверный номер сохранения.");
        if(create!=null)
        {
            if(File.Exists(path))throw new InvalidDataException("Этот мир уже существует.");
            if(!int.TryParse(difficulty,out int level) || level is <0 or >2)
                throw new InvalidDataException("Неизвестная сложность.");
            w.WorldId=id;
            w.Rules=new(level,keep);
        }
        else if(!File.Exists(path) || w.WorldId!=id)
            throw new InvalidDataException("Сохранение не найдено или перемещено.");
    }

    public bool Roll(int chance,int value)=>value>=0 && value<Chance(chance);
}
public record RuleChange(long Tick, ExpeditionRules Before, ExpeditionRules After);

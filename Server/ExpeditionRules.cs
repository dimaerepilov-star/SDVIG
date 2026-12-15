namespace Sdvig;

// Chosen once, at creation. Reopening a slot cannot change its rules or its identity.
public record ExpeditionRules(int Difficulty=1,bool KeepGear=false)
{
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

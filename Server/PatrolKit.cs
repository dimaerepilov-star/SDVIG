namespace Sdvig;

// One assignment at the first meeting. The client, the simulation and the
// settlement of the encounter all use the same outfit and named item.
public static class PatrolKit
{
    public static int Condition(Sector m,Target t)
    {
        var start=32+(int)(unchecked((uint)(m.Seed*67+t.Id*719))%49);
        return Math.Max(1,start-Math.Min(24,(t.Condition?.Hits??0)*3)-Math.Min(10,(t.Rival?.Shots??0)/8));
    }

    static Part[]? Variety(Target t,int level,Random random)
    {
        if(t.Outfit==null || random.Next(2)==0)return t.Outfit;
        string[] choices=["victoria","promyslovik","compact","forsa","granit","rubezh"];
        string key=choices[random.Next(Math.Clamp(level+2,2,choices.Length))];
        var parts=t.Outfit.ToArray();
        parts[0]=parts[0] with {Kind=key};
        return parts;
    }
    public static string Inscription(Target t)=>t.Chief switch
    {
        "Смотритель"=>"Дозор", "Литейщик"=>"Отливка", "Диспетчер"=>"Последний рейс", _=>""
    };

    public static void Assign(Sector m,Target t)
    {
        int level=t.Origin;
        bool chief=t.Chief!=null;
        var rng=new Random(unchecked(m.Seed*67+t.Id*719+level*41));
        t.Grade=Math.Clamp(1+level/2+(chief?1:0),1,5);
        t.Cut=chief?3:level<2?1:level<5?rng.Next(1,3):rng.Next(2,4);
        t.Hat=chief?4:rng.Next(100)<24+level*9?rng.Next(4,6):0;
        t.PackSize=chief || level>=4 && rng.Next(3)==0?6:t.Rival?.Place==1 || rng.Next(3)==0?5:0;
        if(t.Rival?.Account is {} account)t.PackSize=account.Pack?.Type.PackWidth??0;
        t.Outfit=t.Chief switch
        {
            "Смотритель"=>Armory.FromKeys(["forsa","fort","loop","mini","standard","vortex","guard","watch"]),
            "Литейщик"=>Armory.FromKeys(["promyslovik","fort","wedge","iris","double","focus","ridge","sync","foundry"]),
            "Диспетчер"=>Armory.FromKeys(["rubezh","fort","wedge","horizon","standard","wave","ridge","sync","dispatch"]),
            _=>Variety(t,level,rng)
        };
    }
}

namespace Sdvig;

// Campaign content only. Identifiers, family markings and animation values are
// fictional game data. Old inventory IDs stay valid in existing saves.
public static class GameCatalog
{
    public static readonly Variant[] Extra=[
        new(0,"victoria","Вектория","Компактная модель. Лёгкая и быстрая в руках.",Power:-6,Delay:-32,ReadyMs:-39),
        new(0,"compact","Компакт","Лёгкая серия для коротких вылазок.",Power:-8,Delay:-199,ReadyMs:-26),
        new(0,"forsa","Форса","Короткая серия с быстрым откликом.",Power:-6,Delay:-188,ReadyMs:-20),
        new(0,"granit","Гранит","Тяжёлый профиль. Медленнее поднимается.",Power:7,Delay:-152,ReadyMs:34),
        new(0,"rubezh","Рубеж","Одиночный режим. Длинный профиль.",Power:14,Delay:61,ReadyMs:42),
        new(0,"promyslovik","Промысловик","Облегчённая охотничья серия.",Power:-14,Delay:180,ReadyMs:9),
        new(4,"drum","Резерв","60 единиц. Дольше смена.",Recharge:-10,Fits:["ks-m","ks-k","compact","forsa"]),
        new(4,"lightkit","Серия Л","Облегчённый вариант. Меньше отклонение и урон.",Fits:["ks-m","granit"]),
        new(4,"heavykit","Серия Т","Тяжёлый вариант. Больше отклонение и урон, меньше запас.",Fits:["ks-m","ks-k"]),
        new(8,"watch","Дозор","Личная окраска Смотрителя. Только находка."),
        new(8,"foundry","Отливка","Личная окраска Литейщика. Только находка."),
        new(8,"dispatch","Последний рейс","Личная окраска Диспетчера. Только находка.")
    ];
    public static bool Rare(string key)=>key is "watch" or "foundry" or "dispatch";
    public static bool Small(string key)=>key is "shift" or "victoria";
    public static bool Short(string key)=>key is "ks-k" or "compact" or "forsa";
    public static bool Scatter(string key)=>key is "ks-d" or "promyslovik";
    public static string Family(string key,string? pack=null)=>pack switch {
        "lightkit"=>"ammo4","heavykit"=>"ammo5",
        _=>key switch {"ks-m"=>"ammo2","ks-d" or "promyslovik"=>"ammo3","forsa"=>"ammo4",
            "granit" or "rubezh"=>"ammo5",_=>"ammo"}
    };
    public static string Family(Part[] parts)=>Family(parts[0].Kind,parts.FirstOrDefault(p=>p.Id==4)?.Kind);
    public static string Mark(string key)=>key switch {
        "ammo"=>"8,3","ammo2"=>"6,4","ammo3"=>"17,4","ammo4"=>"4,7","ammo5"=>"10,1",_=>""
    };
    public static bool Ammo(string key)=>key.StartsWith("ammo",StringComparison.Ordinal);
    public static bool Special(string key)=>Ammo(key) && key.EndsWith("ap",StringComparison.Ordinal);
    public static readonly string[] Families=["ammo","ammo2","ammo3","ammo4","ammo5"];
    public static IEnumerable<Stock> Supplies
    {
        get
        {
            foreach(var key in Families)
            {
                string hint=key switch{
                    "ammo"=>"Смена, Вектория, Компакт и Каскад К.",
                    "ammo2"=>"Каскад М.","ammo3"=>"Шторм и Промысловик.",
                    "ammo4"=>"Форса и серия Л.",_=>"Гранит, Рубеж и серия Т."
                };
                int mass=key switch {"ammo"=>25,"ammo2"=>30,"ammo3"=>38,"ammo4"=>18,_=>36};
                string label=Mark(key)+" мм";
                yield return new(key,"Патроны · "+label,1,1,30,1,Grams:mass,Hint:hint);
                yield return new(key+"ap","БП · "+label,1,1,30,2,Grams:mass,
                    Hint:hint+" Выше пробитие, ниже урон.",Tint:"D49A68");
            }
        }
    }

    public static IEnumerable<Factions.Lot> Offers=>[
        new(2,"ammo4",38000,4,20,20),new(2,"ammo5",58000,3,40,20),
        new(2,"ammoap",72000,3,20,20),new(2,"ammo2ap",96000,2,40,20),
        new(2,"ammo3ap",88000,2,40,16),new(2,"ammo4ap",84000,2,60,20),
        new(2,"ammo5ap",128000,1,80,20)
    ];

    public static int Limit(string model,string pack)
    {
        int n=pack switch {"slim"=>18,"double"=>45,"drum"=>60,"heavykit"=>20,_=>30};
        return model switch{
            "shift"=>12,"victoria"=>pack switch{"slim"=>10,"double"=>20,_=>15},
            "ks-d" or "promyslovik"=>pack switch {"slim"=>9,"double"=>14,_=>11},
            "rubezh"=>pack switch {"slim"=>3,"double"=>10,_=>5},
            "granit" when pack!="lightkit"=>pack switch {"slim"=>15,"double"=>30,_=>20},
            _=>n
        };
    }

    // Keep the cadence change in one place for the campaign, previews and loan.
    public static int Interval(int previousMs)=>(previousMs*4+2)/5;
    public static Specs Profile(Specs stats,Part[] parts)
    {
        string key=parts[0].Kind,pack=parts.First(p=>p.Id==4).Kind;
        int drift=key switch{
            "victoria"=>65,"ks-k"=>78,"compact"=>60,"forsa"=>54,"granit"=>128,
            "rubezh"=>135,"ks-d"=>150,"promyslovik"=>126,_=>100};
        int sway=key switch {"compact"=>92,"ks-k"=>110,"forsa"=>72,"granit"=>123,"rubezh"=>88,_=>100};
        foreach(var part in parts)
        {
            var v=CampaignRules.Catalog[part.Kind];
            drift+=v.Vertical;
            sway+=v.Horizontal;
        }
        return stats with {
            Delay=Interval(stats.Delay),
            Capacity=Limit(key,pack)*Simulation.Cost,Family=Family(key,pack),
            Vertical=Math.Max(30,drift),Horizontal=Math.Max(30,sway),
            VolleyDamage=stats.VolleyDamage+(pack=="heavykit"?5:pack=="lightkit"?-5:0)
        };
    }
}

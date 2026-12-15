namespace Sdvig;

// The browser 0.6 still reads its original table. In a campaign one slot governs each resource.
internal static class CampaignRules
{
    public static readonly Variant[] Items=Armory.Items.Select(Rebalance).Concat(GameCatalog.Extra.Select(v=>v.Key switch
    {
        "lightkit"=>v with {Vertical=-16,Horizontal=-12},
        "heavykit"=>v with {Vertical=18,Horizontal=15},
        "drum"=>v with {ReadyMs=24},
        _=>v
    })).ToArray();
    public static readonly IReadOnlyDictionary<string,Variant> Catalog=Items.ToDictionary(v=>v.Key);
    public static readonly Branch[] Branches=Progress.Branches.Select(b=>b with {
        Skills=b.Skills.Select(t=>t.Key=="reserve"?t with {Effect="+1 материал под защитой"}:t).ToArray()
    }).ToArray();

    static Variant Rebalance(Variant original)
    {
        var v=original with { Power=0,Delay=0,Capacity=0,Recharge=0,Armor=0 };
        return v.Key switch
        {
            "ks-m"=>v,
            "ks-k"=>v with {Power=-4,Delay=-38,ReadyMs=-15},
            "ks-d"=>v with {Name="Шторм",Power=-12,Delay=240,ReadyMs=17},
            "fort"=>v with {Hint="Оба нижних модуля доступны."},
            "swift"=>v with {Hint="Без нижнего слота. Быстрее переход к прицелу.",ReadyMs=-20},
            "range"=>v with {Hint="Удлинённый профиль. Медленнее переход к прицелу.",ReadyMs=12},
            "wedge"=>v with {Hint="Лёгкая версия. Быстрее переход к прицелу.",ReadyMs=-9,Horizontal=-4},
            "loop"=>v with {Hint="Открытый профиль. Быстрее переход к прицелу.",ReadyMs=-14},
            "solid"=>v with {Hint="Меньше подъём и увод. Медленнее переход к прицелу.",ReadyMs=16,Vertical=-15,Horizontal=-9},
            "iris"=>v with {Hint="Открытое окно. Поле зрения 44°. Есть крепление.",View=44},
            "horizon"=>v with {Hint="Круговое окно. Поле зрения 25°. Есть крепление.",View=25,ReadyMs=36},
            "mini"=>v with {Hint="Малое окно без крепления. Поле зрения 49°.",View=49,ReadyMs=-8},
            "standard" or "slim" or "double"=>original,
            "focus"=>v with {Hint="Меньше вертикальное отклонение.",Vertical=-7},
            "vortex"=>v with {Hint="Меньше увод вбок. Быстрее переход к прицелу.",ReadyMs=-6,Horizontal=-9},
            "wave"=>v with {Hint="Меньше подъём, дольше переход к прицелу.",ReadyMs=9,Vertical=-12},
            "ridge"=>v with {Hint="Меньше увод вбок. Быстрее переход к прицелу.",ReadyMs=-12,Horizontal=-8},
            "guard"=>v with {Hint="Меньше подъём. Несовместим с «Каскад XL».",Vertical=-8},
            "sync"=>v with {Hint="Стандартное крепление."},
            "chain"=>v with {Hint="Лёгкая рамка. Быстрее переход к прицелу.",ReadyMs=-10},
            "slow"=>v with {Hint="Усиленная рамка. Медленнее переход к прицелу.",ReadyMs=8},
            _=>v
        };
    }
}

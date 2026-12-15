namespace Sdvig;

// Item size, stack limit, base value, weight, usual source and artwork travel in the same catalogue.
public static class PlantGoods
{
    public static readonly Stock[] List=[
        new("plant_pliers","Плоскогубцы",2,1,1,4,Grams:310,Area:"workshop",Hint:"Мастерская",Shape:"tools",Tint:"EB8E46"),
        new("plant_spanner","Рожковый ключ",2,1,1,3,Grams:420,Area:"workshop",Hint:"Мастерская",Shape:"key",Tint:"ABBCC6"),
        new("plant_measuring","Рулетка",1,1,2,3,Grams:225,Area:"workshop",Hint:"Мастерская",Shape:"case",Tint:"EAB842"),
        new("plant_gloves","Рабочие перчатки",1,2,1,2,Grams:160,Area:"workshop",Hint:"Мастерская",Shape:"gloves",Tint:"AF9A69"),
        new("plant_grease","Смазка",1,1,3,2,Grams:340,Area:"workshop",Hint:"Мастерская",Shape:"jar",Tint:"D78D38"),
        new("plant_maskTape","Малярная лента",1,1,3,1,Grams:105,Area:"workshop",Hint:"Мастерская",Shape:"roll",Tint:"E0C89D"),
        new("plant_clamp","Струбцина",2,2,1,7,Grams:1220,Area:"workshop",Hint:"Мастерская",Shape:"clamp",Tint:"BC654B"),
        new("plant_steelNut","Гайки",1,1,8,1,Grams:75,Area:"workshop",Hint:"Мастерская",Shape:"nut",Tint:"97A9BB"),
        new("plant_meter","Мультиметр",1,2,1,6,Grams:350,Area:"office",Hint:"Диспетчерская",Shape:"meter",Tint:"E3BA4B"),
        new("plant_keys","Связка ключей",1,1,1,2,Grams:115,Area:"office",Hint:"Диспетчерская",Shape:"key",Tint:"C59D4B"),
        new("plant_notebook","Журнал обходов",2,1,1,3,Grams:260,Area:"office",Hint:"Диспетчерская",Shape:"book",Tint:"6E8D72"),
        new("plant_keypad","Клавиатура",3,1,1,5,Grams:650,Area:"office",Hint:"Диспетчерская",Shape:"panel",Tint:"93A49F"),
        new("plant_charger","Зарядный блок",1,1,2,3,Grams:140,Area:"office",Hint:"Диспетчерская",Shape:"case",Tint:"8C9C97"),
        new("plant_disk","Жёсткий диск",1,1,2,5,Grams:185,Area:"office",Hint:"Диспетчерская",Shape:"disk",Tint:"829FB6"),
        new("plant_clock","Настольные часы",2,1,1,3,Grams:540,Area:"office",Hint:"Диспетчерская",Shape:"meter",Tint:"AC8773"),
        new("plant_calculator","Калькулятор",1,1,1,2,Grams:155,Area:"office",Hint:"Диспетчерская",Shape:"panel",Tint:"649FA2"),
        new("plant_hose","Резиновый шланг",2,2,1,6,Grams:1800,Area:"compressors",Hint:"Насосная",Shape:"roll",Tint:"5B7A71"),
        new("plant_dial","Манометр",1,1,1,4,Grams:360,Area:"compressors",Hint:"Насосная",Shape:"gauge",Tint:"AEB9BE"),
        new("plant_valve","Вентиль",2,1,1,5,Grams:670,Area:"compressors",Hint:"Насосная",Shape:"valve",Tint:"B45A47"),
        new("plant_oil","Машинное масло",1,2,1,4,Grams:980,Area:"compressors",Hint:"Насосная",Shape:"can",Tint:"D59A44"),
        new("plant_gasket","Набор прокладок",1,1,4,1,Grams:80,Area:"compressors",Hint:"Насосная",Shape:"ring",Tint:"53656B"),
        new("plant_pipe","Отрезок трубы",3,1,1,4,Grams:1760,Area:"compressors",Hint:"Насосная",Shape:"pipe",Tint:"8E979B"),
        new("plant_flange","Фланец",2,1,2,3,Grams:670,Area:"compressors",Hint:"Насосная",Shape:"nut",Tint:"6997B4"),
        new("plant_coolant","Охлаждающая жидкость",2,2,1,7,Grams:2800,Area:"compressors",Hint:"Насосная",Shape:"can",Tint:"528C97"),
        new("plant_belt","Приводной ремень",2,1,1,4,Grams:625,Area:"conveyor",Hint:"Сортировочная",Shape:"ring",Tint:"5A6862"),
        new("plant_coil","Медная обмотка",2,1,2,5,Grams:760,Area:"conveyor",Hint:"Сортировочная",Shape:"spool",Tint:"C67943"),
        new("plant_terminals","Клеммная колодка",1,1,4,2,Grams:120,Area:"conveyor",Hint:"Сортировочная",Shape:"panel",Tint:"849EBA"),
        new("plant_roller","Ролик конвейера",3,1,1,5,Grams:1470,Area:"conveyor",Hint:"Сортировочная",Shape:"pipe",Tint:"B99F56"),
        new("plant_switch","Выключатель",1,1,3,1,Grams:125,Area:"conveyor",Hint:"Сортировочная",Shape:"case",Tint:"C99256"),
        new("plant_board","Печатная плата",2,1,2,6,Grams:270,Area:"conveyor",Hint:"Сортировочная",Shape:"board",Tint:"448B73"),
        new("plant_cableTies","Кабельные стяжки",1,1,6,1,Grams:55,Area:"conveyor",Hint:"Сортировочная",Shape:"band",Tint:"E1D2A9"),
        new("plant_motor","Электродвигатель",2,2,1,10,Grams:3650,Area:"conveyor",Hint:"Сортировочная",Shape:"motor",Tint:"649493"),
        new("plant_clothRoll","Рулон ткани",2,2,1,5,Grams:1020,Area:"shelves",Hint:"Склад",Shape:"roll",Tint:"91A58E"),
        new("plant_glass","Лист стекла",2,2,1,4,Grams:1190,Area:"shelves",Hint:"Склад",Shape:"pane",Tint:"87B5BA"),
        new("plant_rope","Верёвка",2,1,2,3,Grams:375,Area:"shelves",Hint:"Склад",Shape:"spool",Tint:"CAAA7D"),
        new("plant_tin","Пустая банка",1,1,3,1,Grams:90,Area:"shelves",Hint:"Склад",Shape:"jar",Tint:"A1B3B7"),
        new("plant_paint","Банка краски",1,2,1,3,Grams:1130,Area:"shelves",Hint:"Склад",Shape:"jar",Tint:"AB6050"),
        new("plant_apron","Рабочий фартук",2,2,1,3,Grams:690,Area:"shelves",Hint:"Склад",Shape:"apron",Tint:"A68D64"),
        new("plant_padlock","Навесной замок",1,1,2,3,Grams:285,Area:"shelves",Hint:"Склад",Shape:"lock",Tint:"CEAC58"),
        new("plant_plastic","Лист пластика",2,1,3,2,Grams:270,Area:"shelves",Hint:"Склад",Shape:"pane",Tint:"7FA39C"),
        new("plant_fuelCan","Пустая канистра",2,2,1,4,Grams:930,Area:"freight",Hint:"Погрузочная",Shape:"can",Tint:"82936B"),
        new("plant_chain","Цепь",2,1,1,3,Grams:1180,Area:"freight",Hint:"Погрузочная",Shape:"chain",Tint:"8B999F"),
        new("plant_ratchet","Стяжной ремень",1,2,2,3,Grams:560,Area:"freight",Hint:"Погрузочная",Shape:"band",Tint:"D08639"),
        new("plant_reflector","Светоотражатель",1,1,3,2,Grams:90,Area:"freight",Hint:"Погрузочная",Shape:"pane",Tint:"DA8143"),
        new("plant_handle","Дверная ручка",2,1,1,2,Grams:245,Area:"freight",Hint:"Погрузочная",Shape:"clamp",Tint:"9FADB8"),
        new("plant_brush","Щётка",2,1,1,2,Grams:320,Area:"freight",Hint:"Погрузочная",Shape:"brush",Tint:"D3B070"),
        new("plant_rubber","Резиновая лента",1,1,4,1,Grams:110,Area:"freight",Hint:"Погрузочная",Shape:"roll",Tint:"55615F"),
        new("plant_cartWheel","Колесо тележки",2,2,1,5,Grams:1670,Area:"freight",Hint:"Погрузочная",Shape:"wheel",Tint:"778A93"),
    ];
    static readonly Dictionary<string,Stock[]> Pools=List.GroupBy(i=>i.Area).ToDictionary(g=>g.Key,g=>g.ToArray());

    public static Find Pick(Locker store,string area,Random rng,bool cabinet=false)
    {
        var pool=Pools.GetValueOrDefault(area)??List;
        var item=pool[rng.Next(pool.Length)];
        return store.Create(item.Key,cabinet || item.Cap==1 ? 1 : rng.Next(1,Math.Min(3,item.Cap)+1));
    }
}

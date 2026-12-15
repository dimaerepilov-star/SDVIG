namespace Sdvig;

// Gameplay weights in grams. Count the parts of a composite item exactly once,
// whether it's worn, in a container, or split into separate pieces.
public readonly record struct CarryLoad(int Gear,int Backpack,int Vest,int Pouch,int Packed,int Limit)
{
    public int Worn=>Gear+Backpack+Vest+Pouch;
    public int Total=>Worn+Packed;
    public int Penalty=>Limit<=0 || Total<=Limit?0:Math.Clamp((Total-Limit)*60/Limit,1,35);
    public static int Capacity(int width)=>width switch {4=>14000,6=>23000,_=>18000};
    public static int Pack(int width)=>width switch {4=>650,6=>1450,_=>950};

    static int Unit(Stock type)=>type.Grams>0?type.Grams:type.Key switch
    {
        "aid"=>450,"metal"=>620,"parcel"=>5400,"lamp"=>160,"bolts"=>90,"nails"=>20,
        "tape"=>140,"wire"=>1250,"ammo"=>25,"vest"=>4800,"cloth"=>350,"fuse"=>90,
        "lampUnit"=>1400,"fasteners"=>650,"pouch"=>180,"pass"=>25,"bearing"=>850,"relayUnit"=>720,
        "powerCell"=>1780,"airFilter"=>580,"seal"=>145,
        _=>type.Slot switch {0=>2200,1 or 2=>280,8=>0,_=>160}
    };
    static int Parts(Part[] parts)
    {
        int grams=0;
        foreach(var part in parts)grams+=Unit(Goods.ByKey[part.Kind]);
        return grams;
    }
    public static int Weigh(Find item)=>item.Parts is {} parts?Parts(parts):Unit(item.Type)*item.Qty;

    public static CarryLoad Of(Player p,Backpack? preview=null)
    {
        int backpack=Pack(p.PackWidth);
        foreach(var component in p.Pack)if(component.Kind!="core")backpack+=220;
        int packed=0;
        if((preview??p.Grid) is {} contents)foreach(var item in contents.Items)packed+=Weigh(item);
        int standby=p.Standby!=null?Weigh(p.Standby):p.StandbyLoan?Unit(Goods.ByKey["shift"]):0;
        return new(Parts(p.Gear)+standby,backpack,Wardrobe.MassOn(p),
            p.Pouch==null?0:Weigh(p.Pouch),packed,Capacity(p.PackWidth)+p.Career.CapacityBonus);
    }
}

namespace Sdvig;

// A physical item belongs to exactly one character, storage location or sector.
public static partial class Salvage
{
    public static void Initialize(World w)
    {
        bool migrate=w.Locker==null;
        w.Locker??=new Locker();
        if(w.Rules!=null)Yard17.PrepareHub(w.Maps[w.YardId]);
        foreach(var map in w.Maps.Values.Where(m=>m.Id>0 && !w.Players.Values.Any(p=>p.Zone==m.Id)))PrepareSite(map,w.Rules==null);
        if(w.Rules==null)foreach(var map in w.Maps.Values.Where(m=>m.Id>0 && m.Caches!=null))StockServiceArea(w.Locker,map);
        foreach(var p in w.Players.Values)
        {
            p.Campaign=true;
            p.Stats=Armory.Describe(p.Gear,true);
            p.Kit=Workshop.Describe(p.Pack);
            if(migrate && p.Zone>0)
            {
                // A copied browser save can already contain a parcel and several stacks.
                if(p.Kits+(p.Cargo+7)/8+(p.Parcel?4:0)>20)p.PackWidth=6;
                Enter(w,w.Maps[p.Zone],p);
            }
        }
    }
    static Part[] Outfit(int seed,int id)
    {
        int n=(int)((uint)(seed+id)%6);
        string[] bases=["ks-m","ks-k","ks-d"];
        string[] colors=["coal","pine","sand","frost"];
        string[] optics=["mini","iris","horizon"];
        string[] magazines=["slim","standard","double"];
        string[] caps=["focus","wave","vortex"];
        var keys=new List<string>{bases[n%3],"fort",n%2==0?"loop":"wedge",optics[(n+1)%3],magazines[(n+2)%3]};
        if(n!=5)keys.Add(caps[n%3]);
        if(n%2==1)keys.Add("ridge");
        if(n%3==0)keys.Add("sync");
        keys.Add(colors[(uint)(seed+id)%4]);
        return Armory.FromKeys(keys.ToArray());
    }
    internal static void Dress(Sector map,Target t,ExpeditionRules? rules)
    {
        t.Outfit=Outfit(map.Seed,t.Id);
        if(rules!=null)PatrolKit.Assign(map,t);
        t.Rival!.Ammo=Math.Min(t.Rival.Ammo,t.Appearance(map).Magazine);
    }
    internal static void Visit(Locker vault,Sector map,ExpeditionRules? rules=null)
    {
        if(rules!=null)
        {
            if(map.Outing!=null)map.Outing.AirService=true;
            if(map.Caches==null)ClearApproach(map);
        }
        if(map.Caches!=null)
        {
            if(rules==null)StockServiceArea(vault,map);
            return;
        }
        map.Caches=[];
        foreach(var t in map.Targets.Where(t=>t.Rival!=null && t.Hp>0))Dress(map,t,rules);
        if(map.Region!=0)
        {
            RegionLayout.Stock(vault,map);
            if(rules!=null)DistrictJobs.MarkSupplies(map);
        }
        else FillSite(vault,map,rules==null);
        if(rules!=null)FieldSupply.Stock(vault,map,rules);
    }
    public static void Enter(World w,Sector m,Player p)
    {
        var vault=w.Locker!;
        Patrol.Start(w,m);
        Visit(vault,m,w.Rules);
        var b=Pack(w,p,p.Kits,p.CarriesLoan,vault);
        if(w.Rules!=null && m.Region!=0)UI05Storage.Depart(w,p);
        p.Prepared=[];
        if(w.Rules!=null)
            p.LoanRounds=p.CarriesLoan?Armory.Describe(LoadoutDraft.Free(),true).Magazine:0;
        if(p.Parcel && b.Add(vault,"parcel",1)!=1 || b.Add(vault,"metal",p.Cargo)!=p.Cargo)
            throw new InvalidDataException("Сохранённые вещи не помещаются в рюкзак.");
        p.Grid=b;
        b.Sync(p);
        p.BroughtBack=0;
        if(p.Trophy!=null)p.Energy=Math.Clamp(p.Trophy.Loaded,0,p.MaxAmmo)*Simulation.Cost;
    }
    public static bool FitsPouch(Find item)=>!item.Issued && item.Owner==0 && item.Key is not ("metal" or "aid" or "parcel" or "pouch")
        && !Clothing(item) && !Wearable(item) && item.Type.PackWidth==0 && item.Contents==null && item.Width*item.Height<=2;

    internal static Find Weapon(Locker vault,Sector map,Target target)
    {
        var kit=target.Outfit??map.RivalGear;
        return target.HeldWeapon??=vault.Create(kit[0].Kind,parts:kit) with {
            Title=PatrolKit.Inscription(target),
            Source=target.Chief??(map.Region>0?Routes.Get(map.Region).Name:"Сектор "+map.Id)
        };
    }

    internal static void SyncWeapon(ExpeditionRules rules,Sector map,Target t)
    {
        if(t.HeldWeapon is not {} held || t.Rival is not {Account:not null} r)return;
        int loaded=Math.Clamp(r.Ammo,0,t.Appearance(map).Magazine);
        int special=Math.Clamp(r.Special,0,loaded);
        // Legacy saves already keep the trophy penalty on the actor. For new
        // modes preserve physical wear independently of the current loot choice.
        int condition=PatrolKit.Condition(map,t);
        int wear=Math.Min(held.Integrity,rules.Mode<0?rules.Integrity(condition):condition);
        if(held.Loaded!=loaded || held.Special!=special || held.Integrity!=wear)
            t.HeldWeapon=held with {Loaded=loaded,Special=special,Integrity=wear};
    }

    static Find? ReleasedWeapon(World w,Sector map,Target t)
    {
        // A permanent character can only hand over an instance it still owns.
        if(t.Rival!.Account!=null)
        {
            var rules=w.Rules!;
            SyncWeapon(rules,map,t);
            if(t.HeldWeapon is not {} held)return null;
            return rules.Mode<0?held:held with {Integrity=rules.Integrity(held.Integrity)};
        }
        int loaded=Math.Clamp(t.Rival.Ammo,0,t.Appearance(map).Magazine);
        return Weapon(w.Locker!,map,t) with {
            Loaded=loaded,Special=Math.Clamp(t.Rival.Special,0,loaded),
            Integrity=w.Rules?.Integrity(PatrolKit.Condition(map,t))??100
        };
    }

    internal static int Disarm(World world,Sector map,Target target)
    {
        if(world.Locker==null || target.Rival!.Surrendered || target.Settled)return 0;
        if(ReleasedWeapon(world,map,target) is not {} item)return 0;
        map.Caches??=[];
        map.Caches.Add(new Cache {Id=map.Caches.Select(c=>c.Id).DefaultIfEmpty().Max()+1,
            Kind="left",Title="Оставленное оружие",X=target.X,Y=target.Y-Physics.Eye,Z=target.Z,Items=[item]});
        target.HeldWeapon=null;
        target.Rival.Ammo=0;
        target.Rival.Special=0;
        return map.Caches[^1].Id;
    }

    public static void Retire(World w,Sector m,Target t)
    {
        if(t.Settled || t.Rival==null || t.Rival.Account!=null && t.Hp>0)return;
        var held=t.HeldWeapon?.Id;
        if(t.Hp<=0)t.Settled=true;
        var vault=w.Locker!;
        m.Caches??=[];
        var kit=t.Outfit??m.RivalGear;
        var items=new List<Find>();
        if(t.Hp<=0)SupplyRun.Recover(m,t,items);
        var random=new Random(unchecked(m.Seed*397+t.Id*151+71));
        bool Drop(int chance)=>w.Rules?.Roll(chance,random.Next(10_000))??true;
        bool Gear(int chance)=>w.Rules?.Trophy(chance,random.Next(10_000))??true;
        int Wear()=>w.Rules?.Integrity(random.Next(18,86))??100;
        if(Gear(t.Chief==null?64:100) && !t.Rival!.Surrendered && !t.Rival.WeaponLost && ReleasedWeapon(w,m,t) is {} loot)
            items.Add(loot);
        if(t.Hp<=0)t.HeldWeapon=null;
        if(w.Rules==null)items.Add(vault.Create("vest"));
        else
        {
            int grade=t.Grade>0?t.Grade:Math.Clamp(1+(t.Origin+random.Next(0,2))/2,1,5);
            Find Clothing(int cut)
            {
                int baseline=random.Next(18,86);
                int wear=w.Rules.Integrity(t.Condition is {} state?(cut>=4?state.Helmet:state.Coat):baseline);
                return vault.Create((cut>=4?"helm":"coat")+grade+cut) with {Integrity=wear,Ceiling=Math.Max(wear,random.Next(64,96))};
            }
            if(t.Rival.Account==null)
            {
                if(Gear(52))items.Add(Clothing(t.Cut!=0?t.Cut:random.Next(1,4)));
                if(t.Hat>0 && Gear(52))items.Add(Clothing(t.Hat));
                if(Drop(40))items.Add(vault.Create("bandage"));
                if(Drop(16))items.Add(vault.Create("splint"));
            }
            if(t.Rival.Account is {} account)
            {
                if(account.Coat is {} coat && Gear(52))items.Add(coat with {Integrity=w.Rules.Integrity(coat.Integrity)});
                if(account.Helmet is {} helmet && Gear(52))items.Add(helmet with {Integrity=w.Rules.Integrity(helmet.Integrity)});
                account.Coat=account.Helmet=null;
                if(account.Pack is {} owned)
                {
                    if(Gear(35))items.Add(owned with {Integrity=w.Rules.Integrity(owned.Integrity)});
                    account.Pack=null;
                    t.PackSize=0;
                }
            }
            else if(t.PackSize!=0 && Gear(35))items.Add(vault.Create(t.PackSize==6?"bag30":"bag20") with {Integrity=Wear()});
        }
        if(t.Rival.Account!=null)
        {
            if(t.Rival.Supplies is {} supplies)
            {
                foreach(var stack in supplies.Items)
                    if(Drop(GameCatalog.Ammo(stack.Key)?80:40))items.Add(stack.Loose() with {Issued=false});
                supplies.Items.Clear();
            }
            t.Rival.Ammo=t.Rival.Special=0;
        }
        else if(Drop(80))items.Add(vault.Create(w.Rules==null?"ammo":GameCatalog.Family(kit),5+t.Id%7));
        items.Add(vault.Create("metal",2));
        m.Caches.Add(new Cache{
            Id=m.Caches.Count+1,Kind="pack",Title=t.Chief==null?"Снаряжение соперника":"Сумка · "+t.Chief,X=t.X,Y=t.Y-Physics.Eye,Z=t.Z,
            Items=items
        });
        if(t.Rival.Account!=null)m.Patrols![0].Record(m,"retired",t.Id,
            held is int id?new(id,null,0,items.Count(i=>i.Id==id)):null);
    }
    public static Cache? Nearby(Player p,Sector m)
    {
        if(p.Grid==null||p.Down||m.Caches==null)return null;
        Cache? best=null;double radius=2.45;
        foreach(var box in m.Caches)
        {
            if(box.Items.Count==0 || Math.Abs(p.X-box.X)>radius || Math.Abs(p.Z-box.Z)>radius)continue;
            double d=Physics.Distance(p.X,p.Z,box.X,box.Z);
            bool sameSpot=d==radius && best!=null && best.Kind!="lost" && box.Kind=="lost";
            if((d<radius || sameSpot) && Outing.Near(p,m,box.X,box.Y,box.Z,radius)){best=box;radius=d;}
        }
        return best;
    }
    public static void Unwear(Player p,bool armor,List<Find> dest)
    {
        if(armor)
        {
            if(p.VestItem!=null)Locker.Deposit(dest,p.VestItem);
            p.VestItem=null;
        }
        else if(p.Trophy!=null)
        {
            Locker.Deposit(dest,p.Trophy);
            p.Trophy=null;
            p.Gear=p.PersonalKit!;
            p.Stats=Armory.Describe(p.Gear,true);
            p.PersonalKit=null;
        }
    }
}

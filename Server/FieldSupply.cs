namespace Sdvig;

// These are inventory categories in the game catalog. Borrowed supplies never
// fill a transferable item, and a sealed return always belongs to its owner.
public static class FieldSupply
{
    public const int StartingStock=60;
    public static int Issue(Backpack bag,Locker? locker=null)=>bag.Issue(locker,"ammo",StartingStock,-4);

    // v18 and earlier. Move excess stock to the same owner without changing
    // the total or turning field loot into items already safe at home.
    internal static void RestoreCapacity(World world)
    {
        var locker=world.Locker!;
        Find Adjust(Find item,List<Find> extra)
        {
            if(item.Key!="rubezh" || item.Parts?.FirstOrDefault(p=>p.Id==4) is not {} pack)return item;
            int limit=GameCatalog.Limit(item.Key,pack.Kind);
            if(item.Loaded<=limit)return item;
            int old=pack.Kind switch {"slim"=>15,"standard"=>20,"double"=>30,_=>0};
            if(item.Loaded>old || item.Special<0 || item.Special>item.Loaded)
                throw new InvalidDataException("Сохранён неверный запас предмета.");
            int marked=Math.Min(limit,item.Special);
            void Save(string key,int count)
            {
                if(count>0)extra.Add(locker.Create(key,count) with {Owner=item.Owner,Brought=item.Brought});
            }
            Save("ammo5ap",item.Special-marked);
            Save("ammo5",item.Loaded-limit-(item.Special-marked));
            return item with {Loaded=limit,Special=marked};
        }
        void Update(List<Find> items,List<Find> extra)
        {
            for(int i=0;i<items.Count;i++)items[i]=Adjust(items[i],extra);
        }
        var common=new List<Find>();
        Update(locker.Items,common);
        locker.Items.AddRange(common);
        foreach(var p in world.Players.Values)
        {
            var home=new List<Find>();
            Update(p.Stash,home);
            Update(p.Prepared,home);
            var moved=p.Grid==null?home:new List<Find>();
            if(p.Trophy!=null)
            {
                p.Trophy=Adjust(p.Trophy,moved);
                if(p.Grid!=null && p.Trophy.Key=="rubezh")
                    p.Energy=Math.Min(p.Energy,p.Trophy.Loaded*Simulation.Cost);
            }
            if(p.Standby!=null)p.Standby=Adjust(p.Standby,moved);
            p.Stash.AddRange(home);
            if(p.Grid is not {} bag)continue;
            Update(bag.Items,moved);
            Cache? overflow=null;
            foreach(var stack in moved)
            {
                int left=stack.Qty-bag.Insert(stack);
                if(left==0)continue;
                var sites=world.Maps[p.Zone].Caches??=[];
                if(overflow==null)
                {
                    overflow=new Cache{Kind="left",Title="Запас после обновления",Id=sites.Count+1,X=p.X,Y=p.Y,Z=p.Z};
                    sites.Add(overflow);
                }
                overflow.Items.Add(stack.Loose() with {Qty=left});
            }
        }
        foreach(var map in world.Maps.Values)
        {
            foreach(var t in map.Targets)
                if(t.Rival is {Ammo:>0} rival && t.Outfit is {Length:>0} outfit && outfit[0].Kind=="rubezh")
                    rival.Ammo=Math.Min(rival.Ammo,t.Appearance(map).Magazine);
            if(map.Caches==null)continue;
            foreach(var box in map.Caches)
            {
                var extra=new List<Find>();
                Update(box.Items,extra);
                box.Items.AddRange(extra);
            }
        }
    }

    public static string Key(string model)=>GameCatalog.Family(model);
    public static bool Matches(string model,Find stack)=>Accept(Key(model),stack);
    public static bool Matches(Part[] parts,Find stack)=>Accept(GameCatalog.Family(parts),stack);
    static bool Accept(string key,Find stack)=>stack.Owner==0 && (stack.Key==key || stack.Key==key+"ap");
    internal static int Available(Backpack bag,string family)=>bag.Items
        .Where(item=>item.Id!=bag.Secured && Accept(family,item)).Sum(item=>item.Qty);

    public static bool Fits(Part[] parts,Find pack)=>pack.Loaded<=GameCatalog.Limit(parts[0].Kind,pack.Key) &&
        (pack.Loaded<=0 || pack.Feed==null || pack.Feed==GameCatalog.Family(parts[0].Kind,pack.Key));
    public static bool Finite(Player p)=>p.Zone>0 && p.Body!=null;
    static bool Eligible(Player p,Find stack)=>Accept(p.Stats.Family,stack) &&
        p.Grid?.Secured!=stack.Id && (!stack.Issued || p.Trophy==null);

    public static int Available(Player p)
    {
        if(!Finite(p) || p.Grid==null)return 0;
        int n=0;
        foreach(var item in p.Grid.Items)if(Eligible(p,item))n+=item.Qty;
        return n;
    }
    public static bool CanUse(Player p)=>!Finite(p) || Available(p)>0;

    public static bool Spend(Player p)
    {
        if(!Finite(p))return false;
        bool special=(p.Trophy?.Special??p.LoanSpecial)>0;
        if(p.Trophy is {} item)
            p.Trophy=item with {Loaded=p.Ammo,Special=Math.Max(0,item.Special-1)};
        else if(special)p.LoanSpecial--;
        return special;
    }

    // Resolve the current inventory at completion. Moving a stack, spending the
    // last item or disconnecting during the animation must not create resources.
    public static void Refill(Player p)
    {
        if(!Finite(p)){p.Energy=p.MaxEnergy;return;}
        if(p.Grid is not {} bag)return;
        var (added,special)=Withdraw(bag,p.Stats.Family,p.MaxAmmo-p.Ammo,p.Trophy==null);
        if(added==0)return;
        p.Energy+=added*Simulation.Cost;
        if(p.Trophy is {} kit)p.Trophy=kit with {Loaded=p.Ammo,Special=kit.Special+special};
        else p.LoanSpecial+=special;
        bag.Sync(p);
    }

    internal static (int added,int special) Withdraw(Backpack bag,string family,int left,bool allowIssued)
    {
        int added=0,special=0;
        // Use the issue first. For personal supplies, a stack of marked
        // rounds is always used before a normal stack, regardless of sorting.
        for(int pass=0;pass<3 && left>0;pass++)
        {
            for(int i=bag.Items.Count-1;i>=0 && left>0;i--)
            {
                var item=bag.Items[i];
                if((item.Issued?0:GameCatalog.Special(item.Key)?1:2)!=pass || !Accept(family,item) || bag.Secured==item.Id || item.Issued && !allowIssued)continue;
                int n=Math.Min(left,item.Qty);
                if(GameCatalog.Special(item.Key))special+=n;
                if(n==item.Qty)bag.Items.RemoveAt(i);
                else bag.Items[i]=item with {Qty=item.Qty-n};
                added+=n;left-=n;
            }
        }
        return (added,special);
    }

    // Scale only newly generated cabinets. Never revisit carried items or existing caches.
    static void StockNeeds(Locker vault,Sector m,ExpeditionRules rules)
    {
        var rng=new Random(unchecked(m.LootSeed*379+901));
        int Scale(int units,int percent)=>(units*percent+rng.Next(100))/100;
        foreach(var box in m.Caches!.Where(c=>c.Kind=="cabinet"))
        {
            void Add(string key,int units)
            {
                int cap=Goods.ByKey[key].Cap;
                for(;units>0;units-=cap)box.Items.Add(vault.Create(key,Math.Min(units,cap)));
            }
            foreach(var item in box.Items.Where(i=>i.Key is "aid" or "bandage" or "splint" or "defib").ToArray())
            {
                int units=Scale(item.Qty,rules.Medicine);
                if(units==0)box.Items.Remove(item);
                else
                {
                    int kept=Math.Min(units,item.Type.Cap);
                    box.Items[box.Items.IndexOf(item)]=item with {Qty=kept};
                    Add(item.Key,units-kept);
                }
            }
            if(box.Id%3==1)Add("ration",Scale(1,rules.Food));
            if(box.Id%3==2)Add("water",Scale(1,rules.Water));
        }
    }

    public static void Stock(Locker vault,Sector m,ExpeditionRules rules)
    {
        if(rules.Mode>=0)StockNeeds(vault,m,rules);
        var rng=new Random(unchecked(m.LootSeed*131+887));
        foreach(var c in m.Caches!)
        {
            if(c.Kind!="cabinet")continue;
            if(rng.Next(5)==0)
            {
                var key=GameCatalog.Families[rng.Next(m.Region>=5?5:m.Region>=3?4:3)];
                if(m.Region>=3 && rng.Next(100)<m.Region*2)key+="ap";
                c.Items.Add(vault.Create(key,rng.Next(7,19)));
            }
            int roll=rng.Next(10000);
            if(rules.Roll(m.Region>=4?6:4,roll))
                c.Items.Add(vault.Create(m.Region>=4 && rng.Next(4)==0?"bag30":"bag20")
                    with {Integrity=rules.Integrity(rng.Next(56,96))});
        }
    }
}

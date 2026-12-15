namespace Sdvig;

public static partial class Salvage
{
    // Solid cabinets are part of the layout even after the last item has been taken.
    // Old populated sectors must not receive a second set of supplies or moving walls.
    public static void PrepareSite(Sector m,bool legacy=true)
    {
        if(m.Region!=0 || m.Caches!=null || m.District==null || m.Blocks.Any(b=>b.Prop=="cabinet"))return;
        void Cabinet(double x,double z,double y=0)
        {
            if(Physics.Stand(m,x,z,y,out var h) && Math.Abs(y-h)<.05 &&
                Physics.Stand(m,x,z+1.4,y,out h) && Math.Abs(y-h)<.05)
                m.Blocks.Add(new(x,z,1.08,.56,1.93,Prop:"cabinet",Y:y));
        }
        if(legacy)Cabinet(m.StartX-3.55,m.StartZ-6.7);
        Cabinet(17.5,36.64);
        Cabinet(24.5,36.64,District.Roof);
        Cabinet(129,34.64);
        Cabinet(66,2.64);
        Cabinet(82,46.6,District.Below);
    }

    public static int RiskAt(Sector m,double x,double y,double z)
    {
        if(m.Id<=0 || Physics.Distance(x,z,m.StartX,m.StartZ)<=12)return 0;
        if(y< -1 || y>=District.Roof-.1 && x>32 && x<112)return 2;
        foreach(var t in m.Targets)
            if(t.Rival!=null && Physics.Distance(x,z,t.HomeX,t.HomeZ)<10)return 2;
        return 1;
    }

    static void FillSite(Locker vault,Sector map,bool legacy)
    {
        var sites=map.Caches!;
        var industrial=new Random(map.LootSeed^0x21c8b7);
        var rng=new Random(map.LootSeed);
        var rewards=new Random(map.LootSeed^8311);
        void Put(double x,double y,double z,string kind,string title,params Find[] items)
        {
            int risk=RiskAt(map,x,y,z);
            var box=new Cache{Id=sites.Count+1,X=x,Y=y,Z=z,Kind=kind,Title=title,Risk=risk,Items=[..items]};
            // Extra rolls use a separate seed. Never reroll a searched container on rejoin.
            if(kind is "case" or "cabinet" && risk>0)
            {
                if(risk==2)box.Items.Add(Item("fasteners"));
                else box.Items.Add(Item("fuse",rewards.Next(1,3)));
            }
            if(kind=="cabinet")
                box.Items.Add(PlantGoods.Pick(vault,x<33?"office":x>110?"shelves":"conveyor",industrial,true));
            sites.Add(box);
        }
        Find Item(string key,int qty=1)=>vault.Create(key,qty);
        void Loose(double x,double y,double z,string key,int qty=1)
        {
            if(Physics.Stand(map,x,z,y,out var h) && Math.Abs(h-y)<.05)
                Put(x,y,z,"loose",Goods.ByKey[key].Name,Item(key,qty));
        }

        // Historical campaigns and their test fixtures retain the original gate pickup.
        if(legacy)foreach(var (dx,dz) in new[]{(-1.6,-1.1),(1.6,-1.1),(-1.6,1.1),(1.6,1.1)})
        {
            var x=map.StartX+dx;var z=map.StartZ+dz;
            if(!Physics.Clear(map,x,z))continue;
            Put(x,0,z,"case","Ящик участка",Item("lamp"),Item("nails",18),Item("tape",2),Item("wire"),Item("ammo",14));
            break;
        }
        foreach(var cabinet in map.Blocks.Where(b=>b.Prop=="cabinet"))
        {
            double x=cabinet.X,y=cabinet.Y,z=cabinet.Z+.43;
            if(x<33 && y==0)
                Put(x,y,z,"cabinet","Шкаф смены",Item("cloth",3),Item("tape",2),Item("aid"));
            else if(x>110)
                Put(x,y,z,"cabinet","Шкаф кладовщика",Item("bolts",8),Item("nails",20),Item("cloth",2),Item("vest"));
            else
                Put(x,y,z,"cabinet","Технический шкаф",Item("wire"),Item("lamp"),Item("fuse",rng.Next(1,4)),Item("cloth",2));
        }
        if(map.District!=null)
        {
            if(legacy)Loose(map.StartX+2.35,0,map.StartZ-4.5,"bolts",5);
            Loose(14,0,45.5,"wire");
            Loose(21,District.Roof,52,"lamp");
            Loose(16,District.Top,56,"bolts",7);
            Loose(120,0,40,"bolts",5);
            Loose(131,District.Roof,42,"wire");
            Loose(77,0,4,"lamp");
            Loose(50,District.Below,52,"wire");
            Put(72,District.Below,29,"case","Ящик ремонтника",Item("vest"),Item("wire"),Item("tape",3),Item("bearing"));
            Put(83,District.Roof,42,"case","Ящик на крыше",Item("lamp"),Item("mini"),Item("ammo",20),Item("relayUnit"));
        }

        foreach(var place in map.Bays)
        {
            if(place.Kind=="entry")continue;
            foreach(var (dx,dz) in new[]{(-2,-1),(2,1),(-1,2),(1,-2),(0,0)})
            {
                int x=place.X+dx,z=place.Z+dz;
                if(Physics.Distance(x,z,map.StartX,map.StartZ)<5 || !Physics.Clear(map,x,z) ||
                    map.Lines.Any(l=>Physics.Distance(l.X,l.Z,x,z)<2.8) ||
                    sites.Any(s=>Math.Abs(s.Y)<1 && Physics.Distance(s.X,s.Z,x,z)<2.7))continue;
                (string title,Find[] items) cache=place.Kind switch
                {
                    "workshop"=>("Ящик мастерской",[Item("bolts",rng.Next(5,11)),Item("nails",rng.Next(14,27)),Item("tape",2)]),
                    "office"=>("Ящик диспетчера",[Item("cloth",rng.Next(1,4)),Item("lamp"),Item("fuse"),Item("powerCell")]),
                    "compressors"=>("Ящик механика",[Item("fuse",rng.Next(1,4)),Item("wire"),Item("bolts",4),Item("airFilter")]),
                    "conveyor"=>("Ящик линии",[Item("tape",2),Item("bolts",6),Item("wire")]),
                    "shelves"=>("Ящик со склада",[Item("cloth",rng.Next(1,4)),Item("tape"),Item("aid"),Item("seal",2)]),
                    "freight"=>("Транспортный ящик",[Item("nails",rng.Next(10,25)),Item("cloth",2),Item("vest")]),
                    _=>("Походный ящик",[Item("bolts",3),Item("tape"),Item("ammo",rng.Next(7,24))])
                };
                int bay=place.Id;
                Find extra;
                if(bay%5==1)
                {
                    var parts=Outfit(map.LootSeed,bay+9);
                    extra=vault.Create(parts[0].Kind,parts:parts,loaded:rng.Next(1,Armory.Describe(parts,true).Magazine+1));
                }
                else
                {
                    string[] pool=["swift","solid","focus","horizon","iris","double","sync","ridge","loop","guard","frost","vortex"];
                    var option=pool[(uint)(map.LootSeed+bay)%pool.Length];
                    extra=vault.Create(option,loaded:option=="double"?rng.Next(1,10):-1);
                    if(!legacy && Components.Dedicated(extra.Type.Slot))
                    {
                        var choices=CampaignRules.Items.Where(v=>v.Slot==0 && Components.ValidStamp(option,v.Key)).ToArray();
                        extra=extra with {Platform=choices[(uint)(map.LootSeed*17+bay*31)%choices.Length].Key};
                    }
                }
                Put(x,map.District?.Height(x,z)??0,z,"case",cache.title,[..cache.items,extra,PlantGoods.Pick(vault,place.Kind,industrial)]);
                break;
            }
        }
        if(legacy)StockServiceArea(vault,map);
        else
        {
            // Sorting lines can replace both rooms of the same kind.
            foreach(var job in ShiftDuty.Jobs)
                SpareShelf(map,job.Key)?.Items.Add(Item(job.Key,job.Qty));
        }
    }

    static Cache? SpareShelf(Sector map,string key)
    {
        var sites=map.Caches!;
        if(sites.Any(c=>c.Kind is "cabinet" or "case" && c.Items.Any(i=>i.Key==key)))return null;
        return sites.Where(c=>c.Kind=="cabinet" && c.Discovered==0 && c.Revision==1 &&
            Physics.Distance(c.X,c.Z,map.StartX,map.StartZ)>15).MinBy(c=>c.Items.Count);
    }

    // Retire only the old demonstration points, keeping every cache id stable.
    // Do not touch the player's own piles, recovery bags or a cabinet in a building.
    internal static void ClearApproach(Sector map)
    {
        if(map.Id<=0 || map.Region is not (0 or 4) || map.District==null)return;
        bool factory=map.Region==4;
        double x=map.StartX-(factory?6:3.55),z=map.StartZ-(factory?6:6.7);
        bool At(double a,double b,double c,double d)=>Math.Abs(a-c)<.001 && Math.Abs(b-d)<.001;
        map.Blocks.RemoveAll(b=>b.Y==0 && (b.Prop=="cabinet" && At(b.X,b.Z,x,z) ||
            factory && b.Prop=="kiosk" && At(b.X,b.Z,x,z-.55)));
        map.HasServiceArea=true;
        if(map.Caches==null)return;
        foreach(var box in map.Caches)
        {
            double dx=box.X-map.StartX,forward=map.StartZ-box.Z;
            bool sample=box.Kind=="cabinet" && At(box.X,box.Z,x,z+.43);
            if(!factory && box.Y==0)
            {
                sample|=box.Kind=="case" && box.Title=="Ящик участка" && At(Math.Abs(dx),Math.Abs(forward),1.6,1.1);
                sample|=box.Kind=="loose" && (At(dx,forward,2.35,4.5) ||
                    dx is >=3.7 and <=8.2 && forward is >=4.8 and <=11.3 &&
                    box.Items.All(i=>i.Key is "powerCell" or "airFilter" or "seal"));
            }
            if(!sample)continue;
            // Edited bins can contain deposits. Keep them as a visible belongings
            // pile rather than deleting an item that a player may have stored.
            if(box.Kind=="loose" && box.Items is [var item] && item.Type.Quest)
                SpareShelf(map,item.Key)?.Items.Add(item);
            if(box.Revision==1 || box.Kind=="loose")box.Items.Clear();
            box.Kind="left";
            box.Title="Оставленные вещи";
            box.Discovered=0;
            box.Revision++;
        }
    }

    // These are loose physical objects, with an empty marker retained after pickup.
    // Never refill a searched site, even after it has been saved and loaded again.
    static void StockServiceArea(Locker vault,Sector map)
    {
        if(map.Caches==null || map.District==null || map.HasServiceArea)return;
        map.HasServiceArea=true;
        void Part(string key,int count,double x,double z)
        {
            foreach(double dx in new[]{0d,.72,-.72,1.36,-1.36})
                foreach(double dz in new[]{0d,.83,-.83,1.66,-1.66})
                {
                    double px=x+dx,pz=z+dz;
                    if(!Physics.Stand(map,px,pz,0,out var y) || Math.Abs(y)>.05 ||
                        map.Caches.Any(c=>Math.Abs(c.Y)<1 && Physics.Distance(c.X,c.Z,px,pz)<1.23))continue;
                    map.Caches.Add(new Cache{Id=map.Caches.Count+1,Kind="loose",Title=Goods.ByKey[key].Name,
                        X=px,Y=y,Z=pz,Items=[vault.Create(key,count)]});
                    return;
                }
        }
        Part("powerCell",1,map.StartX+5.3,map.StartZ-6.5);
        Part("airFilter",1,map.StartX+6.8,map.StartZ-8);
        Part("seal",2,map.StartX+5.1,map.StartZ-9.6);
    }
}

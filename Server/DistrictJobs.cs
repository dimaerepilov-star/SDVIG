namespace Sdvig;

// Contract ids share the world counter with sectors. A stale UI action cannot
// accidentally accept the next delivery after the old one has paid out.
public sealed record DistrictJob(int Id,string Goal,int Region,int Required,int Reward)
{
    public int Count {get;set;}
    public HashSet<int> Contributors {get;set;}=[];
}

public static class DistrictJobs
{
    static readonly string[] Items=["wire","bolts","cloth"];
    static readonly string[] Previous=["relay","drone","sorting"];
    static readonly Ingredient[] SettlementRewards=[new("aid",1),new("bandage",1)];

    public static bool ValidRewards(World w)=>w.Players.Values.All(p=>p.DistrictRewards is not {} pending ||
        w.Rules!=null && w.Jobs!=null && pending.Count==pending.Distinct().Count() &&
        pending.All(id=>id>0 && id<w.NextMap && !p.Accepted.Contains(id) && !w.Jobs.Any(j=>j.Id==id)));

    public static object? Rewards(Player p)=>p.Zone==0?p.DistrictRewards?.Select(id=>new {id,options=SettlementRewards}):null;

    public static string? ClaimReward(World w,Player p,int id,string key)
    {
        if(p.Zone!=0 || w.Rules==null || w.Locker is not {} locker)
            return "Награду можно забрать на базе.";
        if(p.DistrictRewards is not {} pending || !pending.Contains(id))
            return "Нет доступной личной награды за этот контракт.";
        if(SettlementRewards.FirstOrDefault(option=>option.Key==key) is not {} choice)
            return "Выберите предмет из списка наград.";
        // Reserve the next id only after the whole item fits without merging.
        var reward=new Find(locker.Next,choice.Key,choice.Qty){RewardOwner=p.Id};
        if(!BaseStorage.TryDeposit(locker,p,reward,false,preserveId:true))
            return "Освободите место в личном схроне.";
        locker.Next++;
        pending.Remove(id);
        if(pending.Count==0)p.DistrictRewards=null;
        p.BagRevision++;
        w.Changed=true;
        return null;
    }

    public static void Migrate(World w)
    {
        if(w.Rules==null || w.Jobs!=null)return;
        var jobs=new List<DistrictJob>();
        foreach(var m in w.Maps.Values.Where(m=>m.Id>0 && m.Region==0 && !m.Complete).OrderBy(m=>m.Id).ToArray())
        {
            int slot=Array.IndexOf(Previous,m.Goal);
            if(slot<0)throw new InvalidDataException("Неизвестный контракт при переносе.");
            jobs.Add(new(m.Id,Items[slot],slot+1,m.Required,m.Reward)
            {
                Count=m.Count,Contributors=[..m.Contributors]
            });
            // An old raid may still be occupied, including by a disconnected player.
            // Let them take their gear out. The last exit retires the sector.
            if(!w.Players.Values.Any(p=>p.Zone==m.Id))w.Maps.Remove(m.Id);
        }
        w.Jobs=jobs.ToArray();
        foreach(var m in w.Maps.Values.Where(m=>m.Region>0 && m.Caches!=null))
            MarkSupplies(m);
        if(!Valid(w))throw new InvalidDataException("Не удалось перенести задания районов.");
        w.Changed=true;
    }

    public static bool Valid(World w)=>w.Rules!=null && w.Jobs is {Length:3} jobs &&
        jobs.All(j=>j!=null && j.Id>0 && j.Id<w.NextMap && Routes.Known(j.Region) &&
            j.Required>0 && j.Count>=0 && j.Count<j.Required && j.Reward>=0 &&
            j.Contributors!=null && j.Contributors.IsSubsetOf(w.Players.Values.Select(p=>p.Id)) &&
            (!w.Maps.TryGetValue(j.Id,out var map) || map.Region==0 && w.Players.Values.Any(p=>p.Zone==j.Id))) &&
        jobs.Select(j=>j.Id).Distinct().Count()==jobs.Length && Items.All(k=>jobs.Any(j=>j.Goal==k));

    public static string? Accept(World w,Player p,int id)
    {
        if(w.Jobs==null || !w.Jobs.Any(j=>j.Id==id))return "Это задание уже завершено.";
        if(!p.Accepted.Contains(id)){p.Accepted.Add(id);w.Changed=true;}
        return null;
    }

    public static object Board(World w,Player p)=>w.Jobs!.Select(j=>new
    {
        j.Id,j.Goal,j.Region,j.Required,j.Reward,j.Count,participated=j.Contributors.Contains(p.Id),
        members=w.Players.Values.Count(q=>UI06Atlas.Group(p,q) && q.Accepted.Contains(j.Id))
    });

    // Stamp at generation only. Depositing an item from home never gives it an origin.
    public static Find Supply(Find item,int origin)=>Items.Contains(item.Key)?item with {Origin=origin}:item;

    public static void MarkSupplies(Sector m)
    {
        foreach(var bin in m.Caches!)
        {
            if(bin.Kind is not ("cabinet" or "airdrop"))continue;
            for(int i=bin.Discovered;i<bin.Items.Count;i++)
            {
                var item=bin.Items[i];
                if(item.Owner==0 && !item.Brought)
                    bin.Items[i]=Supply(item,m.Region);
            }
        }
    }

    internal static bool Eligible(Find t,DistrictJob j)=>t.Key==j.Goal && t.Origin==j.Region &&
        !t.Issued && !t.Brought && t.Owner==0 && t.Integrity>0;

    public static void Evacuated(World w,Player p,int region)
    {
        if(!UI06Atlas.Member(p) || w.Jobs==null || p.Grid==null || !Routes.Known(region))return;
        for(int i=0;i<w.Jobs.Length;i++)
        {
            var j=w.Jobs[i];
            if(!p.Accepted.Contains(j.Id))continue;
            int delivered=p.Grid.Items.Where(t=>Eligible(t,j)).Sum(t=>t.Qty);
            if(delivered==0)continue;
            j.Count=Math.Min(j.Required,j.Count+delivered);
            j.Contributors.Add(p.Id);
            w.Changed=true;
            if(j.Count<j.Required)continue;
            var participants=w.Players.Values.Where(q=>q.Accepted.Contains(j.Id)).Select(q=>q.Id).ToHashSet();
            foreach(var member in w.Players.Values.Where(q=>participants.Contains(q.Id)))
                UI06Atlas.Record(w,member,"history",Goods.ByKey[j.Goal].Name,"Сдано "+j.Required+" · "+Rubles.Gain(j.Reward),"Общий контракт","Завершено");
            w.RewardContract(j.Id,Previous[Array.IndexOf(Items,j.Goal)],j.Reward,participants);
            if(j is {Goal:"cloth",Region:SettlementCampaign.Region})
                foreach(var member in w.Players.Values.Where(q=>participants.Contains(q.Id)))
                    (member.DistrictRewards??=[]).Add(j.Id);
            int next=j.Region%Routes.All.Length+1;
            w.Jobs[i]=new(w.NextMap++,j.Goal,next,j.Required,j.Reward);
        }
    }
}

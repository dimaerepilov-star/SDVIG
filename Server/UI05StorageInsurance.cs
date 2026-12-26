namespace Sdvig;

public sealed partial class UI05Storage
{
    public record Entry(int Owner,int Id,string Name,string Status,string Date,long Tick,int Outing=0);
    public int CurrentOuting {get;set;}=1;
    public record Quote(int Id,int Price,bool Active,bool Kit);
    public Dictionary<int,int> Policies {get;set;}=[];
    public List<Find> VehicleCargo {get;set;}=[];
    public Dictionary<int,Find> Pending {get;set;}=[];
    public HashSet<string> Receipts {get;set;}=[];
    public List<Entry> History {get;set;}=[];
    public static void TransferPolicy(Locker l,Find item,int recipient)
    {
        foreach(var i in Tree(item))
            if(l.Data05.Policies.ContainsKey(i.Id))l.Data05.Policies[i.Id]=recipient;
    }
    IEnumerable<Quote> Quotes(Player p)
    {
        var kit=Kit(p).Select(i=>i.Id).ToHashSet();
        foreach(var i in Own(p))
        {
            if(i.Issued || i.Owner!=0 || i.RewardOwner!=0 || GameCatalog.Ammo(i.Key) ||
               !(i.Type.Slot>=0 || i.Type.PackWidth>0 || i.Type.Cut>0 || i.Key is "vest" or "pouch" || Salvage.Clothing(i)))continue;
            int value=Goods.Worth(i with {Contents=null});
            if(value<=0)continue;
            bool active=Policies.GetValueOrDefault(i.Id)==p.Id;
            yield return new(i.Id,active?0:value/10,active,kit.Contains(i.Id));
        }
    }
    string? Insure(Player p,Command cmd,string selection,long tick)
    {
        if(cmd.OperationId?.Length>128)return "Слишком длинный номер операции.";
        var ids=selection.Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var quotes=Quotes(p).Where(q=>cmd.Id!=0?q.Id==cmd.Id:ids.Count==0?q.Kit:ids.Contains(q.Id.ToString())).ToArray();
        if(quotes.Length==0 || cmd.Id==0 && ids.Count>0 && quotes.Length!=ids.Count)return "Выберите доступную экипировку.";
        long total=quotes.Sum(q=>(long)q.Price);
        if(total>p.Wallet)return "Недостаточно денег в кошельке.";
        p.Wallet-=total;
        foreach(var q in quotes.Where(q=>!q.Active))
        {
            Policies[q.Id]=p.Id;
            var i=Own(p).First(f=>f.Id==q.Id);
            History.Add(new(p.Id,i.Id,i.Type.Name,"Застраховано",Today,tick));
        }
        if(cmd.OperationId is {Length:>0} op)Receipts.Add(p.Id+":"+op);
        return null;
    }
    internal static void Depart(World w,Player p)
    {
        var d=w.Locker!.Data05;
        foreach(var i in Kit(p))
            if(d.Policies.GetValueOrDefault(i.Id)==p.Id)
                d.History.Add(new(p.Id,i.Id,i.Type.Name,"Застраховано",Today,w.ShiftTicks,d.CurrentOuting));
    }
    public static void Lost(World w,IEnumerable<Find> items)
    {
        var d=w.Locker!.Data05;
        foreach(var i in items.SelectMany(Tree))
            if(d.Policies.TryGetValue(i.Id,out int owner) && d.Pending.TryAdd(i.Id,i.Loose() with {Contents=null,Owner=0,Origin=0}))
                d.History.Add(new(owner,i.Id,i.Type.Name,"Ожидается завершение вылазки",Today,w.ShiftTicks,d.CurrentOuting));
    }
    public static void Returned(World w,int owner,Find item)
    {
        var d=w.Locker!.Data05;
        Issue(w,owner,item,"Напарник");
        foreach(var i in Tree(item))
        {
            d.Pending.Remove(i.Id);d.Policies.Remove(i.Id);
            d.History.Add(new(owner,i.Id,i.Type.Name,"Возвращено напарником",Today,w.ShiftTicks,d.CurrentOuting));
        }
    }
    static bool RemoveFrom(List<Find> list,int id)
    {
        if(list.RemoveAll(i=>i.Id==id)>0)return true;
        return list.Any(i=>i.Contents is {} children && RemoveFrom(children,id));
    }
    public static void Close(World w)
    {
        var l=w.Locker!;
        var d=l.Data05;
        var boxes=w.Maps.Values.Where(m=>m.Region!=0).SelectMany(m=>m.Caches??[]).ToArray();
        Lost(w,boxes.SelectMany(b=>b.Items));
        var locations=boxes.SelectMany(b=>b.Items.SelectMany(Tree).Select(i=>(i.Id,Box:b))).ToDictionary(t=>t.Id,t=>t.Box);
        foreach(var (id,item) in d.Pending.ToArray())
        {
            if(!d.Policies.Remove(id,out var owner)){d.Pending.Remove(id);continue;}
            var box=locations.GetValueOrDefault(id);
            bool recover=box!=null;
            if(recover)
            {
                Issue(w,owner,item,"Страховка");
                // Remove only the covered instance. Other covered children are settled independently below.
                RemoveFrom(box!.Items,id);
                box.Discovered=Math.Min(box.Discovered,box.Items.Count);
                box.Revision++;
            }
            d.History.Add(new(owner,id,item.Type.Name,recover?"Возвращено по страховке":"Не возвращено",Today,w.ShiftTicks,d.CurrentOuting));
            d.Pending.Remove(id);
            if(w.Players.Values.FirstOrDefault(p=>p.Id==owner) is {} p)p.BagRevision++;
        }
        d.CurrentOuting++;
    }
}

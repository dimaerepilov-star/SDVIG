namespace Sdvig;

public sealed partial class UI05Storage
{
    public record IssueInfo(int Id,string Source,string Date,bool Shared);
    public record Area(int Col,int Row,int Width,int Height,string Category,string Name,int Priority);
    public record Output(int Owner,string Key,int Qty,bool Shared){public int? Quality {get;init;}}
    public Dictionary<int,int> Rights {get;set;}=[];
    public Dictionary<int,int> Reserved {get;set;}=[];
    public Dictionary<int,List<Area>> Areas {get;set;}=[];
    public Dictionary<int,List<int>> Priority {get;set;}=[];
    public HashSet<int> Automatic {get;set;}=[];
    public HashSet<int> Locks {get;set;}=[];
    public Dictionary<int,string> Marks {get;set;}=[];
    public Dictionary<int,IssueInfo> Sources {get;set;}=[];
    public List<Find> Common {get;set;}=[];
    public Dictionary<int,Output> Outputs {get;set;}=[];
    public static int Value(Player p,Find item)
    {
        int price=Goods.LocalBuyback(item with {Contents=null});
        return (price+5000)/10000*10000;
    }
    public static bool Need(World w,Find item,bool project)=>Production.Recipes.Concat(Clinic.Available(w))
        .Any(r=>r.Project==project && (!project || w.Locker?.Projects.Contains(r.Key)!=true) &&
            r.Needs.Any(n=>n.Key==item.Key));
    public static int Rows(Locker locker)=>locker.WarehouseLevel switch {0=>10,1=>20,2=>35,_=>50};
    public static bool Material(Find i)=>!Goods.Personal(i) && i.Owner==0 && !i.Issued && i.RewardOwner==0 &&
        (i.Key is "metal" or "lamp" or "bolts" or "nails" or "tape" or "wire" or "cloth" or "fuse" or "lampUnit" or
        "fasteners" or "bearing" or "relayUnit" or "powerCell" or "airFilter" or "seal" or "plant_meter" ||
        i.Type.Area is "workshop" or "compressors" or "shelves" or "freight" or "conveyor");
    static bool Admin(World w,Player p)=>UI06Atlas.Member(p) && w.Players.Values.Where(UI06Atlas.Member).MinBy(q=>q.Id)==p;
    public static bool Allowed(Locker l,Player p,int bit)=>UI06Atlas.Member(p) && (l.Data05.Rights.GetValueOrDefault(p.Id,15)&bit)==bit;
    public static bool Locked(Locker l,Find item)=>Tree(item).Any(i=>l.Data05.Locks.Contains(i.Id));
    internal static IEnumerable<Find> Tree(Find item)
    {
        yield return item;
        foreach(var child in item.Contents??[])foreach(var i in Tree(child))yield return i;
    }
    static IEnumerable<Find> Kit(Player p)=>p.Prepared.Concat(p.Carriers)
        .Concat(new[]{p.BagItem,p.Helmet,p.VestItem,p.Standby,p.Trophy,p.Pouch}.OfType<Find>()).SelectMany(Tree);
    static IEnumerable<Find> Own(Player p)=>p.Stash.SelectMany(Tree).Concat(Kit(p));
    static string Today=>DateTime.UtcNow.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
    IssueInfo GetSource(Find i,bool shared)=>Sources.GetValueOrDefault(i.Id)??new(i.Id,"Прежняя выдача","",shared);
    public static void Issue(World w,int owner,Find item,string source)
    {
        var l=w.Locker!;
        if(owner==0 && !Material(item))throw new InvalidOperationException("В общую выдачу допускаются только материалы.");
        var queue=l.Data05.Common;
        if(owner!=0)
        {
            if(!l.Returns.TryGetValue(owner,out var own))l.Returns[owner]=own=[];
            queue=own;
        }
        queue.Add(item);
        l.Data05.Sources[item.Id]=new(item.Id,source,Today,owner==0);
        l.Revision++;
    }
    public static object View(World w,Player p)
    {
        var l=w.Locker!;
        var d=l.Data05;
        var own=Own(p).ToArray();
        return new {
            rights=UI06Atlas.Member(p)?d.Rights.GetValueOrDefault(p.Id,15):0,admin=Admin(w,p),
            members=w.Players.Values.Where(q=>UI06Atlas.Group(p,q)).Select(q=>new {q.Id,q.Name,rights=d.Rights.GetValueOrDefault(q.Id,15)}),
            locked=own.Where(i=>d.Locks.Contains(i.Id)).Select(i=>i.Id),
            reserved=l.Items.Where(i=>UI06Atlas.Member(p) && d.Reserved.ContainsKey(i.Id)).Select(i=>new{i.Id,qty=d.Reserved[i.Id]}),
            issues=(l.Returns.GetValueOrDefault(p.Id)??[]).Select(i=>d.GetSource(i,false)).Concat(d.Common.Where(_=>UI06Atlas.Member(p)).Select(i=>d.GetSource(i,true))),
            auto=d.Automatic.Contains(p.Id),priority=d.Priority.GetValueOrDefault(p.Id)??[],areas=d.Areas.GetValueOrDefault(p.Id)??[],
            marks=p.Stash.Where(i=>d.Marks.ContainsKey(i.Id)).Select(i=>new{i.Id,mark=d.Marks[i.Id]}),
            policies=d.Quotes(p),history=d.History.Where(h=>h.Owner==p.Id),
            outputs=d.Outputs.Values.Where(x=>x.Shared?UI06Atlas.Member(p):x.Owner==p.Id)
        };
    }

    public static string? Apply(World w,Player p,Command cmd)
    {
        if(w.Rules==null || w.Locker is not {} l || p.Zone!=0 || p.Down || p.Action!=null)return "Только на базе.";
        var d=l.Data05;
        var text=cmd.Text?.Trim()??"";
        if(cmd.Type=="storageInsure" && cmd.OperationId is {Length:>0} op && d.Receipts.Contains(p.Id+":"+op))return null;
        if(cmd.Rev!=p.BagRevision)return "Содержимое изменилось.";
        var item=Own(p).FirstOrDefault(i=>i.Id==cmd.Id);
        switch(cmd.Type)
        {
            case "storageRights":
                if(!Admin(w,p) || cmd.Line is <0 or >15 || !w.Players.Values.Any(q=>q.Id==cmd.Id && UI06Atlas.Member(q)))return "Недоступно.";
                d.Rights[cmd.Id]=cmd.Line;
                break;
            case "storageReserve":
                if(!UI06Atlas.Member(p))return "Нет доступа к общему складу.";
                if(l.Items.Find(i=>i.Id==cmd.Id) is not {} stock || cmd.Line<0 || cmd.Line>stock.Qty)return "Проверьте общий запас.";
                if(cmd.Line==0)d.Reserved.Remove(cmd.Id);
                else if(Allowed(l,p,4))d.Reserved[cmd.Id]=cmd.Line;
                else return "Нет права производства.";
                break;
            case "storageClaim":
                if(cmd.Line is not (0 or 1) || cmd.Line==1 && !Allowed(l,p,2))return "Нет права изъятия.";
                bool shared=cmd.Line==1;
                var queue=shared?d.Common:l.Returns.GetValueOrDefault(p.Id);
                int moved=0;
                foreach(var entry in queue?.ToArray()??[])
                {
                    var src=d.GetSource(entry,shared);
                    if(cmd.Id!=0 && cmd.Id!=entry.Id || text!="" && text!=src.Source && text!=src.Source+"|"+src.Date)continue;
                    if(!BaseStorage.TryDeposit(l,p,entry,shared))continue;
                    queue!.Remove(entry);d.Sources.Remove(entry.Id);moved++;
                }
                if(moved==0)return "Выдача недоступна или нет места.";
                break;
            case "storageLock" when item!=null:
                if(!d.Locks.Add(item.Id))d.Locks.Remove(item.Id);
                break;
            case "storagePin" when item!=null:
                if(!p.Pinned.Add(item.Id))p.Pinned.Remove(item.Id);
                break;
            case "storageAuto":
                if(!d.Automatic.Add(p.Id))d.Automatic.Remove(p.Id);
                break;
            case "storagePriority" when item!=null && StashCases.For(item.Key)!=null:
                if(!d.Priority.TryGetValue(p.Id,out var list))d.Priority[p.Id]=list=[];
                list.Remove(item.Id);list.Insert(0,item.Id);
                break;
            case "storageCase" when item!=null && StashCases.For(item.Key)!=null:
                var mark=cmd.Stock?.Code??"";
                if(text.Length>24 || mark.Length>12 || (text+mark).Any(c=>char.IsControl(c) || c is '<' or '>'))return "Проверьте подпись.";
                p.Stash[p.Stash.IndexOf(item)]=item with {Title=text};d.Marks[item.Id]=mark;
                break;
            case "storageArea":
                var areas=d.Areas.GetValueOrDefault(p.Id)??[];
                if(cmd.Stock is {} a)
                {
                    if(a.Col<0 || a.Row<0 || a.Quantity is <1 or >10 || a.Other is <1 or >30 || a.Col>10-a.Quantity ||
                       a.Row>10+2*l.StashLevels.GetValueOrDefault(p.Id)-a.Other || text.Length>24 || text.Any(c=>char.IsControl(c) || c is '<' or '>') ||
                       areas.Count>=32 || a.Code is not ("medical" or "ammo" or "equipment" or "materials" or "locked") ||
                       areas.Any(r=>new ReservedArea(r.Col,r.Row,r.Width,r.Height,r.Category).Covers(a.Col,a.Row,a.Quantity,a.Other)))
                        return "Проверьте область.";
                    areas.Add(new(a.Col,a.Row,a.Quantity,a.Other,a.Code,text,cmd.Line));
                }
                else if(cmd.Id>0 && cmd.Id<=areas.Count)areas.RemoveAt(cmd.Id-1);
                else return "Выберите область.";
                d.Areas[p.Id]=areas;
                break;
            case "storageInsure":
                if(d.Insure(p,cmd,text,w.ShiftTicks) is {} problem)return problem;
                break;
            case "storageUnload":
            case "storageDistribute":
                var source=cmd.Type=="storageUnload"?p.Prepared:p.Stash;
                var ids=text.Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                int count=0;
                foreach(var entry in source.ToArray())
                {
                    if(cmd.Id!=0 && cmd.Id!=entry.Id || ids.Count>0 && !ids.Contains(entry.Id.ToString()) ||
                        Locked(l,entry) || p.Pinned.Contains(entry.Id) || StashCases.For(entry.Key)!=null)continue;
                    int at=source.FindIndex(i=>i.Id==entry.Id);
                    if(at<0)continue;
                    var actual=source[at];source.RemoveAt(at);
                    if(!BaseStorage.TryDeposit(l,p,actual,false,distribute:true))source.Insert(at,actual);
                    else count++;
                }
                if(count==0)return "Нет доступных вещей или места.";
                p.Quick=p.AccessibleQuick();
                break;
            default:return "Нет доступного предмета.";
        }
        p.BagRevision++;l.Revision++;w.Changed=true;
        return null;
    }
}

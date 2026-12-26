using System.Text.Json.Serialization;

namespace Sdvig;

public record TreatmentEntry(int Area,string Supply,int Item,int Before,int After,long Tick)
{
    public int Injury {get;init;}
    public int[] Related {get;init;}=[];
    public string Kind {get;init;}="treat";
    public double Minutes {get;init;}
    public bool Timed {get;init;}
    public bool Bleeding {get;init;}
}
public record ReservedArea(int Col,int Row,int Width,int Height,string Category)
{
    internal bool Valid=>Col>=0 && Row>=0 && Width is >=1 and <=6 && Height is >=1 and <=5 &&
        Col<=6-Width && Row<=5-Height && Category is "medical" or "ammo" or "equipment" or "materials" or "locked";
    internal bool Covers(int x,int y,int width,int height)=>x<Col+Width && y<Row+Height && Col<x+width && Row<y+height;
    internal bool Matches(Find item)=>Category==(item.Key is "aid" or "bandage" or "splint" or "defib"?"medical":
        GameCatalog.Ammo(item.Key)?"ammo":Goods.Personal(item)?"equipment":"materials");
}

public partial class Player
{
    public List<Find> Carriers {get;set;}=[];
    public bool ReceivedClothes {get;set;}
    public List<ReservedArea> Reserves {get;set;}=[];
    internal void IssueClothes(Locker locker)
    {
        if(ReceivedClothes)return;
        if(Carriers.Count==0 && !Prepared.Concat(Grid?.Items??[]).Concat(Stash).Any(Salvage.Clothing))
            Carriers=[locker.Create("jacket"),locker.Create("rig"),locker.Create("belt")];
        ReceivedClothes=true;
    }
    public List<TreatmentEntry> TreatmentHistory {get;set;}=[];
    public int InjurySequence {get;set;}
    internal void RecordCare(World w,int area,int before,string kind,string supply="",int item=0)
    {
        var body=Body!;
        int after=body.Zones[area];
        // A treatment operates on the whole zone. Keep all contributing hits
        // linked until recovery, without attributing healing to a guessed hit.
        var last=TreatmentHistory.LastOrDefault(e=>e.Area==area);
        var related=before<100 && last is {After:<100}?last.Related:Array.Empty<int>();
        int injury=kind=="strike"?++InjurySequence:related.LastOrDefault();
        if(kind=="strike")related=[..related.TakeLast(63),injury];
        TreatmentHistory.Add(new(area,supply,item,before,after,w.ShiftTicks){
            Kind=kind,Minutes=w.ClockMinutes,Timed=true,Injury=injury,Related=related,Bleeding=body.Bleeding==area+1});
        if(TreatmentHistory.Count>64)TreatmentHistory.RemoveAt(0);
    }
    public int[] Quick {get;set;}=new int[8];
    public HashSet<int> Pinned {get;set;}=[];
    public HashSet<string> Studied {get;set;}=[];
    public string SortProfile {get;set;}="size";
    [JsonIgnore] public int PartnerId {get;set;}
    [JsonIgnore] public int PartnerStatus {get;set;}
    [JsonIgnore] public bool Examined {get;set;}
    [JsonIgnore] public List<Find>? Sorted {get;set;}
    [JsonIgnore] public int[]? PackRemainder {get;set;}
    [JsonIgnore] public int PreviewRevision {get;set;}
    [JsonIgnore] public int PreviewBox {get;set;}
    [JsonIgnore] public int PreviewVersion {get;set;}
    [JsonIgnore] public int PackPreviewItem {get;set;}
    [JsonIgnore] public int OpenBag {get;set;}
    internal IEnumerable<Find> ReadyItems()=>Carriers.Where(Salvage.Carrier).SelectMany(i=>i.Contents??[]);
    internal int[] AccessibleQuick()
    {
        var ids=ReadyItems().Select(i=>i.Id).ToHashSet();
        return Quick.Select(id=>ids.Contains(id)?id:0).ToArray();
    }
}

public static partial class Salvage
{
    internal static bool Carrier(Find f)=>f.Key is "jacket" or "belt" or "rig" or "legs";
    internal static bool Clothing(Find f)=>Carrier(f) || f.Key is "face" or "eyes" or "ears" or "hands" or "feet" or "keys" or "wrist" or "hood";
    static string Layer(Find f)=>f.Key=="hood"?"face":f.Key;
    static readonly string[] SlotKeys=["head","face","eyes","ears","jacket","vest","rig","hands","legs","feet","belt","back","primary","secondary","keys","secure","wrist"];
    static object Slots(Player p)=>SlotKeys.Select(key=>new {key,item=(key switch
    {
        "head"=>p.Helmet,"vest"=>p.VestItem,"back"=>p.BagItem,"primary"=>InSlot(p,1),
        "secondary"=>InSlot(p,2),"secure"=>p.Pouch,_=>p.Carriers.Find(i=>Layer(i)==key)
    })?.Id??0});
    internal static bool Known(Player p,Find i)=>!p.Campaign || p.Studied.Contains(i.Key) ||
        (i.Key is not ("relayUnit" or "powerCell" or "airFilter" or "lampUnit" or "defib") && !(i.FieldFind && i.Type.Slot>=0)) || i.Issued || i.Brought;
    static bool InventoryVerb(string verb)=>verb is "bind" or "quick" or "pin" or "study" or "split" or "merge"
        or "nest" or "unnest" or "carrier" or "sortPreview" or "sortApply" or "packPreview" or "swapPack" or "packTransfer" or "openBag"
        or "assessment" or "inspectPartner" or "helpPartner" or "reserve" or "dropPack" or "putPack";
    static Player? Partner(World w,Player p,int id)=>p.Zone<=0?null:w.Players.Values.FirstOrDefault(q=>
        q.Id==id && q!=p && UI06Atlas.Group(p,q) && q.Zone==p.Zone && w.Online.Contains(q.Id) && q.Body!=null &&
        Outing.Near(p,w.Maps[p.Zone],q.X,q.Y,q.Z,2.4));
    static Player? CurrentPartner(World w,Player p)
    {
        if(p.PartnerId!=0)return Partner(w,p,p.PartnerId);
        if(p.Zone<=0 || p.Down || p.Body==null || p.Action!=null)return null;
        // Same order and reach as FieldActions.Friend. No examination is required for urgent aid.
        var q=w.Players.Values.FirstOrDefault(q=>q!=p && UI06Atlas.Group(p,q) && q.Zone==p.Zone && q.Down && w.Online.Contains(q.Id) &&
            Outing.Near(p,w.Maps[p.Zone],q.X,q.Y,q.Z,2.4));
        return q?.Body is {State:not Body.Final}?q:null;
    }
    internal static object? PartnerView(World w,Player p)
    {
        if(CurrentPartner(w,p) is not {} q)return null;
        var body=q.Body!;
        int skill=p.Career.Rank(2);
        var action=q.Down && body.State!=Body.Final?FieldCare.Verb(q):"";
        var supply=FieldCare.PartnerSupply(p,action);
        var reason=FieldCare.PartnerReason(p,q,action,supply);
        return new {q.Id,q.Name,body.State,bleeding=body.Bleeding>0,action,known=p.Examined && skill>=2,
            canHelp=reason==null,reason=reason??"",supplyId=reason==null?supply?.Id??0:0,
            duration=reason==null?FieldCare.PartnerSeconds(p,action):0,
            zones=p.Examined?body.Zones.Select(z=>skill>=2?z:z<45?0:skill>0?z/25*25:-1).ToArray():null};
    }
    internal static void RefreshPartner(World w,Player p)
    {
        var partner=CurrentPartner(w,p);
        if(partner?.Body is not {} body)
        {
            if(p.PartnerStatus!=0 || p.PartnerId!=0)p.SearchVersion++;
            p.PartnerId=p.PartnerStatus=0;p.Examined=false;
            return;
        }
        int status=HashCode.Combine(partner.Id,body.State,body.Bleeding,body.Revived,p.Career.Rank(2));
        foreach(int zone in body.Zones)status=HashCode.Combine(status,zone);
        if(status!=p.PartnerStatus){p.PartnerStatus=status;p.SearchVersion++;}
    }
    static IEnumerable<Find> SortItems(Player p,IEnumerable<Find> items,string criteria)
    {
        var result=items.OrderBy(_=>0);
        foreach(var criterion in criteria.Split(','))
            result=criterion switch
            {
                "mass"=>result.ThenByDescending(CarryLoad.Weigh),
                "value"=>result.ThenByDescending(i=>Known(p,i)?Goods.LocalBuyback(i):0),
                "condition"=>result.ThenByDescending(i=>Known(p,i)?i.Integrity:0),
                "name"=>result.ThenBy(i=>Known(p,i)?i.Type.Name:"",StringComparer.Ordinal),
                "category"=>result.ThenBy(i=>Known(p,i)?i.Type.Shape:"",StringComparer.Ordinal),
                "purpose"=>result.ThenBy(i=>Known(p,i)?i.Type.Area:"",StringComparer.Ordinal),
                _=>result.ThenByDescending(i=>i.Width*i.Height)
            };
        return result.ThenBy(i=>i.Id);
    }
    static Backpack ContainerGrid(Find shell)=>new()
    {
        Width=Carrier(shell)?4:shell.Type.PackWidth,StorageRows=Carrier(shell)?2:null,Items=[..shell.Contents??[]]
    };
    static string? InventoryCommand(World w,Player p,Command cmd,Transfer a)
    {
        if(w.Rules==null || cmd.Rev!=p.BagRevision)return Stale;
        if(cmd.Text is "assessment" or "inspectPartner" && Partner(w,p,a.Other)==null)
            return "Напарник недоступен. Подойди ближе.";
        if(cmd.Text=="putPack" && a.Item==0 && p.Zone>0)
        {
            var nearest=Nearby(p,w.Maps[p.Zone]);
            if(nearest is not {Kind:"left"} || a.Box!=nearest.Id ||
                nearest.Items.FirstOrDefault(i=>i.Type.PackWidth>0 && i.Owner==0) is not {} ground)return Missing;
            cmd=cmd with {Stock=a=a with {Item=ground.Id,Ver=nearest.Revision}};
        }
        if(cmd.Text=="nest" && p.Carriers.Any(c=>c.Id==a.Other && c.Contents?.Any(f=>f.Id==a.Item)==true))
            return FinishInventory(w,p,cmd);
        if(p.Zone>0 && cmd.Text is "nest" or "unnest" or "carrier" or "study" or "openBag" or "swapPack" or "packTransfer" or "inspectPartner" or "dropPack" or "putPack")
        {
            var entry=p.Grid?.Items.Find(i=>i.Id==a.Item);
            double seconds=cmd.Text switch
            {
                "study"=>Math.Max(1,3-.25*p.Career.Rank(0)),
                "inspectPartner"=>p.Career.AidSeconds(2),
                "openBag"=>1.5,
                _=>Math.Max(.3,(entry!=null && entry.Width*entry.Height>2?1.1:p.Carriers.Any(c=>c.Id==a.Other && c.Key=="rig")?.3:.5)-.04*p.Career.Rank(0))
            };
            p.Action=new Work("inventory",a.Item,seconds){InventoryCommand=cmd,Item=a.Item};
            return null;
        }
        return FinishInventory(w,p,cmd);
    }
    internal static string? FinishInventory(World w,Player p,Command cmd)
    {
        var a=cmd.Stock!;
        if(cmd.Id!=p.Zone || cmd.Rev!=p.BagRevision || p.Down || w.Locker is not {} locker)return Stale;
        var bag=p.Zone==0?new Backpack{Width=p.PackWidth,Items=p.Prepared,Reserves=p.Reserves}:p.Grid;
        if(bag==null)return Missing;
        var item=bag.Items.Find(i=>i.Id==a.Item);
        var other=bag.Items.Find(i=>i.Id==a.Other);
        var bin=p.Zone>0?Nearby(p,w.Maps[p.Zone]):null;
        var outside=bin!=null && (!p.SectionSearch || p.Inspecting==bin && bin.LidOpen || cmd.Text=="putPack" && bin.Kind=="left") &&
            a.Box==bin.Id && a.Ver==bin.Revision?bin.Items.Take(bin.Visible).FirstOrDefault(i=>i.Id==a.Item):null;
        if(item is {Owner:not 0} || cmd.Text is "merge" or "nest" or "unnest" && other is {Owner:not 0})return Sealed;
        var ready=p.ReadyItems().FirstOrDefault(i=>i.Id==a.Item);
        switch(cmd.Text)
        {
            case "reserve":
                if(a.Col<0 || a.Row<0 || a.Col>=bag.Width || a.Row>=bag.Height)return Missing;
                if(a.Code=="clear")
                {
                    if(p.Reserves.RemoveAll(r=>r.Covers(a.Col,a.Row,1,1))==0)return Missing;
                    break;
                }
                var area=new ReservedArea(a.Col,a.Row,Math.Max(1,a.Quantity),Math.Max(1,a.Slot),a.Code);
                if(!area.Valid || area.Col+area.Width>bag.Width || area.Row+area.Height>bag.Height ||
                    p.Reserves.Any(r=>r.Covers(area.Col,area.Row,area.Width,area.Height)))return Full;
                p.Reserves.Add(area);
                break;
            case "helpPartner":
                if(CurrentPartner(w,p) is not {} partner || partner.Id!=a.Other)
                    return "Напарник недоступен. Подойди ближе.";
                if(FieldCare.PartnerReason(p,partner,a.Code,FieldCare.PartnerSupply(p,a.Code,a.Item)) is {} issue)return issue;
                if(a.Code=="assist"?a.Item!=0:a.Item<=0)return Missing;
                return FieldCare.Assist(p,partner,a.Code,a.Item);
            case "assessment" or "inspectPartner":
                if(Partner(w,p,a.Other)==null)return "Напарник недоступен. Подойди ближе.";
                p.PartnerId=a.Other;p.Examined=cmd.Text=="inspectPartner";
                break;
            case "bind":
                if(a.Slot is <0 or >=8 || a.Item!=0 && ready==null)return Missing;
                if(a.Item!=0)p.Quick.AsSpan().Replace(a.Item,0);
                p.Quick[a.Slot]=a.Item;
                break;
            case "quick":
                if(a.Slot is <0 or >=8 || p.Quick[a.Slot]==0 || p.ReadyItems().FirstOrDefault(i=>i.Id==p.Quick[a.Slot]) is not {} supply)return Missing;
                if(a.Item!=0 && a.Item!=supply.Id)return Stale;
                return FieldCare.Self(p,cmd with {Text=supply.Key,Stock=a with {Item=supply.Id}});
            case "pin":
                if(item==null)return Missing;
                if(!p.Pinned.Add(item.Id))p.Pinned.Remove(item.Id);
                break;
            case "study":
                var found=item??ready??outside??(p.Zone==0?p.Stash.Concat(UI06Atlas.Member(p)?locker.Items:[]).FirstOrDefault(i=>i.Id==a.Item):null);
                if(found==null || found.Owner!=0)return Missing;
                p.Studied.Add(found.Key);
                break;
            case "split":
                if(item==null || item.Id==bag.Secured || a.Quantity<=0 || a.Quantity>=item.Qty)return Missing;
                var split=item with {Id=locker.Next,Qty=a.Quantity};
                var placed=a.Col<0?bag.Locate(split):split with {Col=a.Col,Row=a.Row};
                if(placed==null || !bag.Fits(placed))return Full;
                locker.Next++;
                bag.Items[bag.Items.IndexOf(item)]=item with {Qty=item.Qty-a.Quantity};
                bag.Items.Add(placed);
                break;
            case "merge":
                if(item==null || other==null || item==other || !item.StacksWith(other) || item.Id==bag.Secured || other.Id==bag.Secured)return Missing;
                int count=Math.Min(item.Qty,other.Type.Cap-other.Qty);
                if(count<=0)return Full;
                bag.Items[bag.Items.IndexOf(other)]=other with {Qty=other.Qty+count};
                if(count==item.Qty)bag.Items.Remove(item);
                else bag.Items[bag.Items.IndexOf(item)]=item with {Qty=item.Qty-count};
                break;
            case "carrier":
                if(p.Carriers.Find(i=>i.Id==a.Item) is {} worn)
                {
                    if(bag.Locate(worn) is not {} position)return Full;
                    p.Carriers.Remove(worn);bag.Items.Add(position);
                }
                else
                {
                    if(item==null || !Clothing(item) || p.Carriers.Any(i=>Layer(i)==Layer(item)) || item.Id==bag.Secured)return Missing;
                    if(item.Key=="hood" && p.Carriers.Any(i=>i.Key is "eyes" or "ears") ||
                        item.Key is "eyes" or "ears" && p.Carriers.Any(i=>i.Key=="hood"))return "Балаклава перекрывает глаза и уши.";
                    bag.Items.Remove(item);p.Carriers.Add(item);
                }
                break;
            case "openBag":
                if(item==null || item.Type.PackWidth==0)return Missing;
                p.OpenBag=item.Id;
                break;
            case "nest" or "unnest":
                var shells=other==null?p.Carriers:bag.Items;
                var shell=shells.Find(i=>i.Id==a.Other);
                if(shell==null || !Carrier(shell) && shell.Type.PackWidth==0 || shell.Id==a.Item)return Missing;
                var inner=ContainerGrid(shell);
                if(cmd.Text=="nest")
                {
                    var source=p.Carriers.Find(c=>Carrier(c) && c.Contents?.Any(i=>i.Id==a.Item)==true);
                    if(source!=null)
                    {
                        item=source.Contents!.Single(i=>i.Id==a.Item);
                        if(item.Owner!=0)return Sealed;
                        if(source.Id==shell.Id)inner.Items.Remove(item);
                    }
                    if(item==null || item.Id==bag.Secured || item.Type.PackWidth>0 || item.Contents!=null || Carrier(item) ||
                        item.RewardOwner!=0 || item.Issued || item.Key is "metal" or "parcel")return Missing;
                    var target=a.Col<0?inner.Locate(item):item with {Col=a.Col,Row=a.Row,Turned=a.Flip};
                    if(target==null || !inner.Fits(target))return Full;
                    if(source==null)bag.Items.Remove(item);
                    else if(source.Id!=shell.Id)source.Contents!.Remove(item);
                    inner.Items.Add(target);
                }
                else
                {
                    if(shell.Type.PackWidth>0 && p.Zone>0 && p.OpenBag!=shell.Id)return Missing;
                    var child=inner.Items.Find(i=>i.Id==a.Item);
                    if(child==null || child.Owner!=0)return Missing;
                    var position=a.Col<0?bag.Locate(child):child with {Col=a.Col,Row=a.Row,Turned=a.Flip};
                    if(position==null || !bag.Fits(position))return Full;
                    inner.Items.Remove(child);bag.Items.Add(position);
                }
                shells[shells.IndexOf(shell)]=shell with {Contents=inner.Items};
                break;
            case "sortPreview":
                string criteria=string.IsNullOrEmpty(a.Code)?p.SortProfile:a.Code;
                if(criteria.Length>80 || criteria.Split(',').Any(c=>c is not ("size" or "mass" or "value" or "name" or "category" or "condition" or "purpose")))return Missing;
                bool Fixed(Find f)=>p.Pinned.Contains(f.Id) || p.Reserves.Any(r=>r.Category=="locked" && r.Covers(f.Col,f.Row,f.Width,f.Height));
                var sorted=new Backpack{Width=bag.Width,Reserves=p.Reserves,Items=bag.Items.Where(Fixed).ToList()};
                foreach(var movable in SortItems(p,bag.Items.Where(i=>!Fixed(i)),criteria))
                {
                    if(sorted.Locate(movable) is not {} pos)return Full;
                    sorted.Items.Add(pos);
                }
                p.SortProfile=criteria;p.Sorted=sorted.Items;p.PackRemainder=null;p.PreviewRevision=p.BagRevision+1;
                p.PreviewBox=a.Box;p.PreviewVersion=a.Ver;
                break;
            case "sortApply":
                if(p.Sorted==null || p.PreviewRevision!=p.BagRevision)return Stale;
                if(p.PreviewBox>0 && (bin?.Id!=p.PreviewBox || bin.Revision!=p.PreviewVersion) ||
                    p.Zone==0 && p.PreviewBox==0 && p.PreviewVersion!=0 && locker.Revision!=p.PreviewVersion)return Stale;
                bag.Items.Clear();bag.Items.AddRange(p.Sorted);p.Sorted=null;
                break;
            case "dropPack":
                if(p.Zone<=0 || p.BagItem is not {} dropped || dropped.Id!=a.Item || bag.Secured!=0 ||
                    bag.Items.Any(i=>i.Owner!=0 || i.RewardOwner!=0 || i.Key=="parcel"))return Missing;
                var location=w.Maps[p.Zone];
                if(location.District?.Stairs.Any(s=>s.Contains(p.X,p.Z))==true)return "Сойди с лестницы.";
                var caches=location.Caches??=[];
                var ground=caches.Find(c=>c.Kind=="left" && c.Items.Count==0);
                if(ground==null)
                {
                    if(caches.Count>=(location.Region==0?96:200))return Full;
                    ground=new Cache{Id=caches.Count+1,Kind="left"};caches.Add(ground);
                }
                ground.Title=dropped.Type.Name;ground.X=p.X;ground.Y=p.Y;ground.Z=p.Z;
                ground.Items=[dropped with {Contents=bag.Items.Select(LeavePack).ToList()}];ground.Revision++;
                p.BagItem=null;bag.Width=p.PackWidth=FieldPacks.Basic;bag.Items=[];p.OpenBag=0;
                break;
            case "putPack" or "packPreview" or "swapPack" or "packTransfer":
                if(outside==null || outside.Type.PackWidth==0 || outside.Owner!=0 || bin==null || bag.Secured!=0 ||
                    bin.Kind is "lost" or "airdrop" or "loose" || bag.Items.Any(i=>i.Owner!=0 || i.RewardOwner!=0 || i.Key=="parcel"))return Missing;
                var incoming=ContainerGrid(outside);
                var remaining=new List<int>();
                if(cmd.Text is "packPreview" or "packTransfer")
                {
                    incoming.Reserves=p.Reserves;
                    foreach(var entry in bag.Items.OrderByDescending(i=>i.Width*i.Height))
                        if(incoming.Locate(entry) is {} position)incoming.Items.Add(position);else remaining.Add(entry.Id);
                    if(cmd.Text=="packPreview")
                    {
                        p.Sorted=null;p.PackRemainder=[..remaining];p.PreviewRevision=p.BagRevision+1;
                        p.PackPreviewItem=outside.Id;p.PreviewBox=bin.Id;p.PreviewVersion=bin.Revision;
                        break;
                    }
                    if(p.PackRemainder!=null && (p.PreviewRevision!=p.BagRevision || p.PackPreviewItem!=outside.Id ||
                        p.PreviewBox!=bin.Id || p.PreviewVersion!=bin.Revision))return Stale;
                    if(remaining.Count>0)return Full;
                }
                int cell=bin.Items.IndexOf(outside);
                if(p.BagItem is {} old)
                    bin.Items[cell]=old with {Contents=cmd.Text=="packTransfer"?[]:bag.Items.Select(LeavePack).ToList()};
                else
                {
                    // The starter pack is a capacity allowance, never a transferable item.
                    if(cmd.Text!="packTransfer" && bag.Items.Count!=0)
                        return "В стартовом рюкзаке остались вещи. Выбери перенос или освободи его.";
                    bin.Items.RemoveAt(cell);
                    if(bin.Discovered>0)bin.Discovered--;
                }
                bin.Revision++;
                AnnounceTake(w,w.Maps[p.Zone],p,bin,outside,cell);
                p.BagItem=outside with {Contents=null};bag.Width=p.PackWidth=incoming.Width;bag.Items=incoming.Items;
                break;
            default:return Missing;
        }
        if(p.Zone>0)bag.Sync(p);else p.BagRevision++;
        p.Quick=p.AccessibleQuick();
        w.Changed=true;
        return null;
    }
    // Dropping relinquishes personal protection, but the goods remain in this raid.
    static Find LeavePack(Find item)=>item with
    {
        Brought=false,Contents=item.Contents?.Select(LeavePack).ToList()
    };
    static Find EndTripFlags(Find item)=>item with
    {
        Brought=false,FieldFind=false,Origin=0,
        Contents=item.Contents?.Where(i=>!i.Issued).Select(EndTripFlags).ToList()
    };
}

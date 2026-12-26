using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sdvig;

public sealed partial class EarlyBase
{
    public CampaignPower Power {get;set;}=new();
    public record Line(string Code="",int Id=0,int Qty=1,bool Shared=false,int Price=0,int Left=0);
    public record Request(string Action,string Op,string Token="",int Shop=0,string Key="",int Id=0,int Qty=1,int Wallet=0,int Cash=0,
        bool Shared=false,int Priority=0,string Purpose="",Line[]? Lines=null);
    public record Need(int Owner,string Key,int Qty,int Priority,string Purpose,bool Shared);
    public record Quote(string Op,string Token="",string Error="",long Buy=0,long Sell=0,long Wallet=0,long Cash=0,int Qty=0,int Wear=0,
        int Quality=0,int PersonalFree=0,int SharedFree=0,bool Done=false,Line[]? Lines=null,string? RequestHash=null);
    public List<Need> Needs {get;set;}=[];
    public Dictionary<int,int> Durability {get;set;}=[];

    public Dictionary<string,Quote> Completed {get;set;}=[];
    [JsonIgnore] public Dictionary<int,Quote> Last {get;}=[];
    static bool Usable(Locker l,Player p,Find i)=>!UI05Storage.Locked(l,i) && !p.Pinned.Contains(i.Id) &&
        !i.Issued && i.Owner==0 && i.RewardOwner==0 && i.Contents==null && StashCases.For(i.Key)==null;
    static int Available(Locker l,Player p,Find i)=>Usable(l,p,i)?i.Qty-l.Data05.Reserved.GetValueOrDefault(i.Id):0;
    IEnumerable<object> Missing(Locker l,Player p)
    {
        var stock=new Dictionary<(bool,string),int>();
        foreach(var n in Needs.Where(n=>n.Owner==p.Id || n.Shared).OrderByDescending(n=>n.Priority))
        {
            var k=(n.Shared,n.Key);
            if(!stock.TryGetValue(k,out int available))
                available=n.Shared && !UI05Storage.Allowed(l,p,2)?0:(n.Shared?l.Items:p.Stash).Where(i=>i.Key==n.Key).Sum(i=>Available(l,p,i));
            stock[k]=Math.Max(0,available-n.Qty);
            yield return new {n.Key,n.Qty,n.Priority,n.Purpose,n.Shared,missing=Math.Max(0,n.Qty-available)};
        }
    }
    public object? View(World w,Player p)
    {
        if(w.Rules==null || !UI06Atlas.Member(p))return null;
        return new {quote=Last.GetValueOrDefault(p.Id),needs=Missing(w.Locker!,p),
            vendor=Near(w,p,HubStop.Vendor),workshop=Near(w,p,HubStop.Workshop),
            orders=Orders.Where(o=>o.Owner==p.Id).Select(o=>o.View()),projects=Projects(w,p),
            durability=Durability.GetValueOrDefault(p.Id,100)};
    }

    public string? Apply(World w,Player p,string json)
    {
        if(w.Rules==null || p.Zone!=0 || !UI06Atlas.Member(p) || p.Relations==null || json is not {Length:>0 and <=16384})
            return "Операция недоступна.";
        Request? r;
        try{r=JsonSerializer.Deserialize<Request>(json,JsonSerializerOptions.Web);}
        catch(JsonException){return "Некорректная заявка.";}
        if(r==null || r.Op is not {Length:>0 and <=96} || r.Shop is <0 or >3 || r.Key==null || r.Purpose is not {Length:<=96} ||
            r.Token==null || r.Lines?.Length>100 || r.Lines?.Any(t=>t==null || t.Qty is <1 or >1000 || t.Code==null)==true)
            return "Проверьте состав заявки.";
        string operation=$"{p.Id}:{p.Generation}:{r.Op}";
        string identity=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(r with {Token=""})));
        if(Completed.TryGetValue(operation,out var previous))
        {
            if(previous.RequestHash!=null && previous.RequestHash!=identity)return "Номер операции уже использован для другой команды.";
            Last[p.Id]=previous with {RequestHash=null};w.Changed=true;return null;
        }
        var l=w.Locker!;
        var q=new Quote(r.Op,Wallet:p.Wallet,Cash:w.Balance);
        string? Reject(string error){Last[p.Id]=q with {Error=error};w.Changed=true;return error;}
        if(r.Action is "cart" or "order" or "retry" or "refund" or "search" or "collect" && !Near(w,p,HubStop.Vendor))
            return Reject("Подойдите к снабженцу.");
        if(r.Action=="make" && !Near(w,p,HubStop.Workshop))return Reject("Подойдите к верстаку.");
        if(r.Action=="power" && !Near(w,p,HubStop.Power))return Reject("Подойдите к электрощиту.");
        Action? commit=null;
        List<Find>? outputLayout=null;
        bool outputShared=false;
        bool preview=r.Action is "cart" or "make" or "fund" or "order";
        var lines=r.Lines??[];
        var draft=new Locker{Next=l.Next,WarehouseLevel=l.WarehouseLevel,StashLevels=l.StashLevels,Data05=l.Data05,Items=[..l.Items]};
        var actor=new Player{Id=p.Id,Stash=[..p.Stash],Pinned=p.Pinned};
        var consumed=new List<(bool Shared,Find Item)>();
        string? Take(Line line,int permission)
        {
            var source=line.Shared?draft.Items:actor.Stash;
            var i=source.FirstOrDefault(i=>i.Id==line.Id);
            if(i==null || line.Shared && !UI05Storage.Allowed(l,p,permission) || Available(l,p,i)<line.Qty)
                return "Материал недоступен, защищён или зарезервирован.";
            var piece=i;
            if(i.Qty==line.Qty)source.Remove(i);
            else
            {
                source[source.IndexOf(i)]=i with {Qty=i.Qty-line.Qty};
                piece=i with {Id=draft.Next++,Qty=line.Qty};
            }
            consumed.Add((line.Shared,piece));
            return null;
        }
        void Publish()
        {
            l.Next=draft.Next;l.Items=draft.Items;p.Stash=actor.Stash;
            p.Wallet=q.Wallet;w.Balance=q.Cash;
        }
        string? error;
        switch(r.Action)
        {
            case "power":
                if(Power.Check(r.Key,r.Shared) is {} powerError)return Reject(powerError);
                commit=()=>Power.Switch(w,r.Key,r.Shared);
                break;
            case "need":
                if(r.Purpose.Any(c=>char.IsControl(c) || c is '<' or '>') || r.Shared && !UI05Storage.Allowed(l,p,4) || !Goods.ByKey.ContainsKey(r.Key) || r.Qty is <0 or >9999 || r.Priority is <0 or >100)return Reject("Проверьте количество и приоритет.");
                int owner=r.Shared?0:p.Id;
                commit=()=>{
                    Needs.RemoveAll(n=>n.Owner==owner && n.Key==r.Key && n.Purpose==r.Purpose);
                    if(r.Qty>0)Needs.Add(new(owner,r.Key,r.Qty,r.Priority,r.Purpose,r.Shared));
                };
                break;
            case "cart":
                error=Cart(w,p,r,draft,actor,consumed,Take,ref q,out commit);
                if(error!=null)return Reject(error);
                break;
            case "make":
                if(!Power.Workshop)return Reject("Включите питание мастерской.");
                if(!UI05Storage.Allowed(l,p,4) || p.Making!=null || r.Qty is <1 or >30 ||
                    Production.Recipes.Concat(Clinic.Available(w)).FirstOrDefault(t=>t.Key==r.Key && !t.Project) is not {} recipe)
                    return Reject("Заказ или верстак недоступен.");
                int wear=Wear(recipe.Key);
                int durability=Durability.GetValueOrDefault(p.Id,100);
                int count=Math.Min(r.Qty,durability/wear);
                if(count==0)return Reject("Недостаточно прочности инструмента.");
                var used=new List<Line>();
                foreach(var need in recipe.Needs)
                {
                    int left=count*need.Qty;
                    var candidates=lines.Length>0?lines:Auto(l,p,r.Purpose,need.Key);
                    foreach(var line in candidates)
                    {
                        var item=(line.Shared?draft.Items:actor.Stash).FirstOrDefault(i=>i.Id==line.Id && i.Key==need.Key);
                        if(item==null)continue;
                        int amount=Math.Min(left,Math.Min(Available(l,p,item),line.Qty));
                        if(amount<=0)continue;
                        var selected=new Line(item.Key,item.Id,amount,line.Shared);
                        if(Take(selected,4) is {} problem)return Reject(problem);
                        used.Add(selected);left-=amount;
                        if(left==0)break;
                    }
                    if(left!=0)return Reject($"Не хватает «{Goods.ByKey[need.Key].Name}» ×{left}.");
                }
                // The starter bench has standard tooling and no unlocked specialist skill.
                int units=consumed.Sum(t=>t.Item.Qty);
                int raw=consumed.Sum(t=>(100+(t.Item.CraftQuality??100))*t.Item.Qty);
                int quality=Quality((raw+units)/(2*units),0,25+15*Math.Clamp(w.BaseLevel,0,5),50);
                bool shared=UI05Storage.Material(new Find(0,r.Key));
                var target=shared?draft.Items:actor.Stash;
                var before=target.ToArray();
                for(int i=0;i<count;i++)
                    if(!BaseStorage.TryDeposit(draft,actor,new Find(draft.Next+i,r.Key){CraftQuality=quality},shared))
                        return Reject("Нет места для всей партии.");
                outputShared=shared;outputLayout=[..target];
                target.Clear();target.AddRange(before);

                q=q with {Qty=count,Wear=count*wear,Quality=quality,Lines=used.ToArray(),Cash=w.Balance-recipe.Cost};
                if(q.Cash<0)return Reject("Недостаточно денег в кассе.");
                commit=()=>{
                    Durability[p.Id]=durability-count*wear;
                    l.Data05.Outputs[p.Id]=new(p.Id,r.Key,count,shared){Quality=quality};
                    p.Making=new(r.Key,count,w.ShiftTicks+recipe.Seconds*ShiftCycle.Frequency){Quality=quality};
                    if(l.OrderKey==r.Key)l.OrderKey="";
                };
                break;
            case "fund":case "cancel":case "build":
                if(r.Action=="fund")foreach(var line in lines)if(Take(line,4) is {} issue)return Reject(issue);
                error=ProjectCommand(w,p,r,consumed,ref q,out commit);
                if(error!=null)return Reject(error);
                break;
            default:
                error=OrderCommand(w,p,r,draft,actor,ref q,out commit);
                if(error!=null)return Reject(error);
                break;
        }
        int Free(bool common)
        {
            int rows=common?UI05Storage.Rows(l):10+2*l.StashLevels.GetValueOrDefault(p.Id);
            var contents=outputLayout!=null && common==outputShared?outputLayout:common?draft.Items:actor.Stash;
            var grid=new Backpack{Width=10,StorageRows=rows,Items=BaseStorage.Layout(contents,rows).ToList()};
            if(!common)grid.Reserves=BaseStorage.PersonalAreas(l,p);
            if(grid.Items.Any(i=>i.Row<0))return 0;
            var layout=BaseStorage.PreviewOutputs(l,p,grid,common);
            return layout==null?0:Math.Max(0,rows*10-layout.Used);
        }
        q=q with {PersonalFree=Free(false),SharedFree=Free(true)};
        if(preview)
        {
            var digest=System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
                request=r with {Token=""},q,budget=Budget(r.Shop),l.Revision,p.BagRevision,tool=Durability.GetValueOrDefault(p.Id,100),consumed=consumed.Select(i=>i.Item)
            }));
            string token=Convert.ToHexString(digest);
            if(r.Token!=token || Last.GetValueOrDefault(p.Id)?.Token!=token)
            {
                Last[p.Id]=q with {Token=token,Error=r.Token==""?"":"Условия изменились. Подтвердите новый расчёт."};
                w.Changed=true;
                return null;
            }
        }
        Publish();
        commit!();
        if(r.Action is "order" or "retry" or "refund" or "search" or "collect")
            Journal(w,p,r.Action=="order"?Orders[^1]:Orders.Single(o=>o.Owner==p.Id && o.Id==r.Id));
        Last[p.Id]=q with {Done=true,Wallet=p.Wallet,Cash=w.Balance};
        Completed[operation]=Last[p.Id] with {RequestHash=identity};
        l.Revision++;p.BagRevision++;w.Changed=true;
        return null;
    }
    internal static int Wear(string key)=>key is "lampUnit" or "fasteners"?2:1;
    public static int Quality(int material,int skill,int workshop,int equipment)=>
        (3*material+3*skill+2*workshop+2*equipment+5)/10;
    static Line[] Auto(Locker l,Player p,string profile,string key)
    {
        var pool=l.Items.Select(i=>(Item:i,Shared:true)).Concat(p.Stash.Select(i=>(Item:i,Shared:false)))
            .Where(x=>x.Item.Key==key && Available(l,p,x.Item)>0);
        return (profile switch{
            "cheap"=>pool.OrderBy(x=>Goods.LocalBuyback(x.Item)/x.Item.Qty),
            "quality"=>pool.OrderByDescending(x=>x.Item.CraftQuality??100),
            "common"=>pool.OrderByDescending(x=>x.Item.Qty),
            _=>pool.OrderByDescending(x=>x.Shared)
        }).Select(x=>new Line(key,x.Item.Id,Available(l,p,x.Item),x.Shared)).ToArray();
    }
}

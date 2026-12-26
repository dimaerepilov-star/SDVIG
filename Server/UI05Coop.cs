using System.Text.Json.Serialization;

namespace Sdvig;

public partial class Player
{
    [JsonIgnore] public int Watching {get;set;}
    [JsonIgnore] internal CoopOffer? Offer {get;set;}
    [JsonIgnore] internal int RequestedBy,Allowed,Viewing;
    public int ExchangeRevision {get;set;}
    public string LastExchange {get;set;}="";
    public List<string> ExpeditionHistory {get;set;}=[];
}

internal sealed record CoopOffer(int Partner,int Revision,int Bag,int Zone,Find[] Items,int Money,bool Accepted=false);

public static class UI05Coop
{
    static Player? Peer(World w,int id)=>w.Online.Contains(id)?w.Players.Values.FirstOrDefault(q=>q.Id==id):null;
    static bool Home(Player p)=>p.Zone is 0 or Yard17.HomeId;
    static bool Near(World w,Player p,Player q)=>q.Zone==p.Zone && p.Zone>0 &&
        Outing.Near(p,w.Maps[p.Zone],q.X,q.Y,q.Z,2.4);
    static bool Together(World w,Player p,Player q)=>UI06Atlas.Group(p,q) && p!=q && !p.Down && !q.Down && p.Watching==0 && q.Watching==0 &&
        (Home(p) && Home(q) || Near(w,p,q));
    static List<Find> Stock(Player p)=>Home(p)?p.Stash:p.Grid?.Items??[];
    static bool PackRange(World w,Player p,Player q)=>UI06Atlas.Group(p,q) && p.Watching==0 && q.Watching==0 &&
        (Home(p) && Home(q) || q.Grid!=null && Near(w,p,q));
    static bool Restricted(Locker l,Find item)=>item.Owner!=0 || item.Issued || item.RewardOwner!=0 ||
        item.Type.Quest || UI05Storage.Locked(l,item) || item.Contents?.Any(i=>Restricted(l,i))==true;
    static void Cancel(World w,Player p)
    {
        if(p.Offer is not {} offer)return;
        if(Peer(w,offer.Partner) is {} q && q.Offer?.Partner==p.Id)q.Offer=null;
        p.Offer=null;
        w.Changed=true;
    }
    internal static void Reset(World w,Player p)
    {
        Cancel(w,p);
        p.RequestedBy=p.Allowed=p.Viewing=p.Watching=0;
        foreach(var q in w.Players.Values)
        {
            if(q.RequestedBy==p.Id)q.RequestedBy=0;
            if(q.Allowed==p.Id)q.Allowed=0;
            if(q.Viewing==p.Id)q.Viewing=0;
            if(q.Watching==p.Id)q.Watching=0;
        }
    }
    internal static Player? Target(World w,Player p)=>p.RaidDeath && Peer(w,p.Watching) is {} q &&
        q!=p && UI06Atlas.Group(p,q) && w.Maps.TryGetValue(q.Zone,out var m) && m.Region!=0 && q.Body?.State!=Body.Final?q:null;
    static bool Access(World w,Player p,Player q)=>!p.Down && p!=q && PackRange(w,p,q) &&
        (q.Body?.State is Body.Unconscious or Body.Fallen || q.Allowed==p.Id && !q.Down);
    internal static void Refresh(World w,Player p)
    {
        if(p.Watching!=0 && Target(w,p)==null){p.Watching=0;w.Changed=true;}
        if(p.Offer is {} a && (Peer(w,a.Partner) is not {} q || !Together(w,p,q) || p.Zone!=a.Zone || p.BagRevision!=a.Bag))
            Cancel(w,p);
        if(p.Allowed!=0 && (Peer(w,p.Allowed) is not {} viewer || p.Down || !Access(w,viewer,p)))p.Allowed=0;
        if(p.RequestedBy!=0 && (Peer(w,p.RequestedBy) is not {} requester || p.Down || requester.Down || !PackRange(w,p,requester)))p.RequestedBy=0;
        if(p.Viewing!=0 && (Peer(w,p.Viewing) is not {} owner || !Access(w,p,owner)))p.Viewing=0;
    }
    static bool Plan(Locker l,Player p,CoopOffer a,CoopOffer b,out List<Find> result)
    {
        result=Stock(p).Where(i=>!a.Items.Any(t=>i.Id==t.Id)).ToList();
        if(Home(p))
        {
            var copy=new Player{Id=p.Id,Stash=result,Pinned=p.Pinned};
            foreach(var i in b.Items)
            {
                if(!BaseStorage.TryDeposit(l,copy,i,false,preserveId:true))return false;
                int index=result.FindIndex(x=>x.Id==i.Id);
                var placed=result[index];
                result[index]=i with {Col=placed.Col,Row=placed.Row,Turned=placed.Turned};
            }
            return true;
        }
        if(p.Grid==null)return false;
        var grid=new Backpack{Width=p.Grid.Width,Reserves=p.Reserves,Items=result};
        foreach(var i in b.Items)
        {
            if(grid.Locate(i) is not {} placed)return false;
            result.Add(placed);
        }
        return true;
    }
    static bool Current(Locker l,Player p,CoopOffer a)=>p.BagRevision==a.Bag && p.Zone==a.Zone &&
        p.Wallet>=a.Money && a.Items.All(i=>(Stock(p).Contains(i) || Home(p) && p.Prepared.Contains(i)) &&
            i.Id!=p.Grid?.Secured && !Restricted(l,i));
    static void Commit(Locker l,Player p,CoopOffer a,CoopOffer b,List<Find> items,string receipt)
    {
        if(Home(p))
        {
            p.Stash=items;
            p.Prepared.RemoveAll(i=>a.Items.Any(t=>t.Id==i.Id));
        }
        else
        {
            var grid=p.Grid!;
            grid.Items=items;
            p.Kits=grid.Total("aid");p.Cargo=grid.Total("metal");p.Parcel=grid.Total("parcel")!=0;
        }
        foreach(var i in b.Items)UI05Storage.TransferPolicy(l,i,p.Id);
        foreach(var i in a.Items)p.Pinned.Remove(i.Id);
        p.Wallet+=b.Money-a.Money;
        p.LastExchange=receipt;
        p.BagRevision++;
        p.Offer=null;
    }
    public static string? Apply(World w,Player p,Command cmd)
    {
        const string unavailable="Напарник недоступен.";
        const string stale="Предложение изменилось.";
        if(w.Rules==null || w.Locker is not {} l || !w.Online.Contains(p.Id))return unavailable;
        if(cmd.Text=="leaveWatch"){p.Watching=0;w.Changed=true;return null;}
        if(Peer(w,cmd.Id) is not {} q || q==p || !UI06Atlas.Group(p,q))return unavailable;
        if(cmd.Text=="watch")
        {
            if(!p.RaidDeath || !Home(p) || !w.Maps.TryGetValue(q.Zone,out var m) || m.Region==0 || q.Body?.State==Body.Final)return unavailable;
            Reset(w,p);p.Stop();p.Watching=q.Id;w.Changed=true;return null;
        }
        if(p.Watching!=0 || p.Down || q.Watching!=0)return unavailable;
        Refresh(w,p);Refresh(w,q);
        if(cmd.Text is "request" or "allow" or "deny" or "pack")
        {
            if(!PackRange(w,p,q))return unavailable;
            if(cmd.Text=="pack")
            {
                if(!Access(w,p,q))return "Нет доступа к рюкзаку.";
                p.Viewing=q.Id;
            }
            else if(cmd.Text=="request" && !q.Down){q.RequestedBy=p.Id;q.Allowed=0;}
            else if(cmd.Text is "allow" or "deny" && (p.RequestedBy==q.Id || p.Allowed==q.Id))
            {
                p.RequestedBy=0;p.Allowed=cmd.Text=="allow"?q.Id:0;
                Refresh(w,q);
            }
            else return unavailable;
            w.Changed=true;
            return null;
        }
        if(!Together(w,p,q))return unavailable;
        if(cmd.Text=="start")
        {
            if(p.Offer!=null || q.Offer!=null)return "Обмен уже идёт.";
            int rev=Math.Max(p.ExchangeRevision,q.ExchangeRevision)+1;
            p.ExchangeRevision=q.ExchangeRevision=rev;
            p.Offer=new(q.Id,rev,p.BagRevision,p.Zone,[],0);
            q.Offer=new(p.Id,rev,q.BagRevision,q.Zone,[],0);
            w.Changed=true;
            return null;
        }
        if(p.Offer is not {} a || q.Offer is not {} b || a.Partner!=q.Id || b.Partner!=p.Id || cmd.Rev!=a.Revision || b.Revision!=a.Revision)return stale;
        if(cmd.Text=="cancel"){Cancel(w,p);return null;}
        if(cmd.Text=="offer")
        {
            if(cmd.Line<0 || p.Wallet<cmd.Line || cmd.Network?.Length>4096)return "Проверьте сумму и список.";
            var items=new List<Find>();
            foreach(string part in (cmd.Network??"").Split(',',StringSplitOptions.RemoveEmptyEntries))
            {
                if(!int.TryParse(part,out int id) || (Stock(p).Find(i=>i.Id==id)??(Home(p)?p.Prepared.Find(i=>i.Id==id):null)) is not {} item ||
                    items.Contains(item) || Restricted(l,item) || p.Grid?.Secured==id)return "Вещь нельзя передать.";
                items.Add(item);
            }
            int rev=a.Revision+1;
            p.ExchangeRevision=q.ExchangeRevision=rev;
            p.Offer=a=a with {Items=items.ToArray(),Money=cmd.Line,Revision=rev,Accepted=false};
            q.Offer=b=b with {Revision=rev,Accepted=false};
            w.Changed=true;
        }
        else if(cmd.Text!="accept")return unavailable;
        if(!Current(l,p,a) || !Current(l,q,b) || p.Wallet-a.Money>long.MaxValue-b.Money || q.Wallet-b.Money>long.MaxValue-a.Money)
        {Cancel(w,p);return stale;}
        if(!Plan(l,p,a,b,out var left) || !Plan(l,q,b,a,out var right)){Cancel(w,p);return "Недостаточно места для обмена.";}
        if(cmd.Text=="offer")return null;
        if(a.Items.Length+b.Items.Length==0 && a.Money==0 && b.Money==0)return "Предложение пусто.";
        w.Changed=true;
        if(!b.Accepted){p.Offer=a with {Accepted=true};return null;}
        string receipt=$"{Math.Min(p.Id,q.Id)}-{Math.Max(p.Id,q.Id)}-{a.Revision}";
        Commit(l,p,a,b,left,receipt);Commit(l,q,b,a,right,receipt);
        l.Revision++;
        return null;
    }
    static object Item(Player viewer,Find i)
    {
        bool known=Salvage.Known(viewer,i);
        return new {known,i.Id,key=known?i.Key:"unknown",name=known?i.Type.Name:"Неизученный предмет",
            i.Qty,i.Width,i.Height,grams=CarryLoad.Weigh(i)};
    }
    static IEnumerable<Find> VisiblePack(World w,Player p)=>
        Peer(w,p.Viewing) is {} owner && Access(w,p,owner)?
            (Home(owner)?owner.Prepared:owner.Grid!.Items.Where(i=>i.Id!=owner.Grid.Secured)):[];
    static object? Trade(World w,Player p)
    {
        if(p.Offer is not {} a || Peer(w,a.Partner) is not {} q || !UI06Atlas.Group(p,q) || q.Offer is not {} b)return null;
        int Mass(Player who,CoopOffer outgoing,CoopOffer incoming)=>(Home(who)?who.Stash.Concat(who.Prepared).Sum(CarryLoad.Weigh):CarryLoad.Of(who).Total)
            -outgoing.Items.Sum(CarryLoad.Weigh)+incoming.Items.Sum(CarryLoad.Weigh);
        int Free(Player who,CoopOffer outgoing,CoopOffer incoming)
        {
            var locker=w.Locker!;
            if(!Plan(locker,who,outgoing,incoming,out var items))return 0;
            Backpack grid;
            if(Home(who))
            {
                int rows=10+2*locker.StashLevels.GetValueOrDefault(who.Id);
                var stash=new Backpack{Width=10,StorageRows=rows,Items=BaseStorage.Layout(items,rows).ToList(),
                    Reserves=BaseStorage.PersonalAreas(locker,who)};
                if(BaseStorage.PreviewOutputs(locker,who,stash,false) is not {} reserved)return 0;
                grid=reserved;
            }
            else grid=new(){Width=who.Grid!.Width,Items=items,Reserves=who.Reserves};
            int free=grid.Width*grid.Height-grid.Used;
            foreach(var area in grid.Reserves)
            {
                if(incoming.Items.Any(area.Matches))continue;
                for(int y=area.Row;y<Math.Min(grid.Height,area.Row+area.Height);y++)
                for(int x=area.Col;x<Math.Min(grid.Width,area.Col+area.Width);x++)
                    if(grid.Fits(new Find(-1,"lamp",Col:x,Row:y)))free--;
            }
            return Math.Max(0,free);
        }
        return new {revision=a.Revision,mine=a.Items.Select(i=>i.Id),theirs=b.Items.Select(i=>i.Id),money=a.Money,otherMoney=b.Money,
            mineItems=a.Items.Select(i=>Item(p,i)),theirItems=b.Items.Select(i=>Item(p,i)),
            accepted=a.Accepted,otherAccepted=b.Accepted,partner=q.Id,mass=Mass(p,a,b),free=Free(p,a,b),otherMass=Mass(q,b,a),otherFree=Free(q,b,a)};
    }
    public static object View(World w,Player p)=>new
    {
        members=w.Players.Values.Where(q=>q==p || UI06Atlas.Group(p,q)).Select(q=>new {q.Id,q.Name,q.Zone,online=w.Online.Contains(q.Id),
            remaining=(int)(Math.Max(0,q.PresentUntil-w.ShiftTicks)+29)/30,dead=q.RaidDeath || q.Body?.State==Body.Final,
            q.Down,raids=q.ExpeditionHistory.Count,q.Score,q.Rescues,q.Shots,q.Hits,history=q.ExpeditionHistory}),
        trade=Trade(w,p),receipt=p.LastExchange,watch=p.Watching,requestedBy=p.RequestedBy,
        pack=VisiblePack(w,p).Select(i=>i.Id),packItems=VisiblePack(w,p).Select(i=>Item(p,i))
    };
    public static byte[] Spectate(World w,Player q)
    {
        var m=w.Maps[q.Zone];
        double y=q.Feet+q.EyeHeight;
        var k=q.Keys;
        const double rad=Math.PI/180;
        double maxVertical=2*Math.Atan(Math.Tan(60*rad)*9/16)/rad;
        // Trust no camera position, and accept a lens only from the watched actor's
        // current input. A missing or invalid sample cannot reveal any targets.
        bool camera=k.Camera && k.Zone==q.Zone && k.Aspect is >=.5 and <=3.6 &&
            k.VerticalFov is >=1 && k.VerticalFov<=maxVertical+.0001 &&
            double.IsFinite(k.ViewYaw) && Math.Abs(Math.IEEERemainder(k.ViewYaw-q.Yaw,Math.Tau))<=100.01*rad &&
            Math.Abs(k.ViewPitch)<=82.01*rad;
        double yaw=camera?k.ViewYaw:q.Yaw,pitch=camera?k.ViewPitch:q.Pitch;
        double verticalFov=camera?Math.Min(k.VerticalFov,maxVertical):0,aspect=camera?k.Aspect:0;
        double vertical=Math.Tan(verticalFov*.5*rad),horizontal=vertical*aspect;
        var (sy,cy)=Math.SinCos(yaw);
        var (sp,cp)=Math.SinCos(pitch);
        bool Visible(Target t)
        {
            if(!camera)return false;
            double x=t.X-q.X,h=t.Y+1-y,z=t.Z-q.Z,d=Math.Sqrt(x*x+h*h+z*z);
            if(t.Hp<=0 || d<.01)return false;
            double forward=x*sy-z*cy,depth=forward*cp+h*sp;
            return depth>0 && Math.Abs(x*cy+z*sy)<=horizontal*depth && Math.Abs(h*cp-forward*sp)<=vertical*depth &&
                Physics.Wall(m,q.X,y,q.Z,x/d,h/d,z/d,d)>=d;
        }
        return Messages.Pack(new {type="spectate",q.Id,zone=q.Zone,q.X,y,q.Z,yaw,pitch,q.Stance,verticalFov,aspect,
            targets=m.Targets.Where(Visible).Select(t=>new {t.Id,t.Kind,t.X,t.Y,t.Z})});
    }
}

using System.Text.Json.Serialization;

namespace Sdvig;

public record AtlasPoint(double X,double Z);
public record AtlasRequest(int Id=0,int Peer=0,int Zone=0,double X=0,double Z=0,int Floor=0,int Category=0,int Life=0,
    string Title="",string Kind="",AtlasPoint[]? Points=null,string Text="",string Link="",bool Pinned=false,int Choice=0,
    string Field="",string Preview="");
public record AtlasPosition(int Id,int Zone,double X,double Z,int Floor,long Tick,bool Live);
public record AtlasPlace(int Zone,double X,double Z,int Floor,string Title,string Source,string Kind);
public record AtlasMark(int Id,int Author,int Zone,double X,double Z,int Floor,int Category,int Life,string Title,long Tick);
public record AtlasRoute(int Id,string Title,int Zone,int Floor,string Kind,AtlasPoint[] Points);
public record AtlasItem(string Key,int Needed,int Given,int Carried,int Stash,int Common,bool Stale);
public record AtlasEntry(int Id,string Kind,string Title,string Text,string Detail,string Source,string Status,string Faction,
    int Zone,long Tick,string Link="",bool Pinned=false,string Type="",AtlasItem[]? Items=null);
public sealed class AtlasCampaign
{
    public int Next {get;set;}=1;
    public List<AtlasMark> Marks {get;set;}=[];
    public Dictionary<int,int> Results {get;set;}=[];
    public Dictionary<int,int[]> Voters {get;set;}=[];
    public Dictionary<int,int> Votes {get;set;}=[];
    public Dictionary<int,HashSet<int>> Exclusions {get;set;}=[];
}
public sealed class AtlasProfile
{
    public bool Left {get;set;}
    public int InvitedBy {get;set;}
    public int Next {get;set;}=1;
    public Dictionary<int,AtlasPosition> Last {get;set;}=[];
    public List<AtlasPlace> Places {get;set;}=[];
    public List<AtlasRoute> Routes {get;set;}=[];
    public List<AtlasEntry> Entries {get;set;}=[];
    public Dictionary<int,AtlasItem> Stock {get;set;}=[];
    [JsonIgnore] public (int Id,int Peer,string Field,string Value)? Preview;
}
public partial class Player
{
    public AtlasProfile Atlas06 {get;set;}=new();
}

public static partial class UI06Atlas
{
    public static bool Member(Player p)=>!p.Atlas06.Left;
    public static bool Group(Player p,Player q)=>Member(p) && Member(q);
    static bool Navigator(Player p)=>UI06Comms.Equipped(p) && p.Charge06>0 && !p.NeedsCharacter && p.Watching==0;
    // The collector uses a local zero at the bottom of the shaft. In open
    // districts the terrain itself can be higher than a roof.
    static int Surface(Sector m)=>m.Region==8?-1:0;
    static int Floor(Sector m,double x,double y,double z)
    {
        if(m.Region==8)return -1;
        double height=y-(m.District?.Height(x,z)??0);
        return height< -1?-1:height>=8?2:height>=3?1:0;
    }
    static bool Raid(World w,Player p)=>w.Maps.TryGetValue(p.Zone,out var m) && m.Region>0;
    static IEnumerable<AtlasPosition> Positions(World w,Player p)
    {
        foreach(var q in w.Players.Values)
        {
            if(q!=p && !Group(p,q))continue;
            if(Navigator(p) && Navigator(q) && w.Online.Contains(q.Id) && q.Zone!=0 &&
                (q==p || UI06Comms.Linked(w,p,q)))
            {
                var point=new AtlasPosition(q.Id,q.Zone,q.X,q.Z,Floor(w.Maps[q.Zone],q.X,q.Y,q.Z),w.ShiftTicks,true);
                if(q!=p)p.Atlas06.Last[q.Id]=point;
                yield return point;
            }
            else if(q!=p && p.Atlas06.Last.TryGetValue(q.Id,out var last))yield return last with {Live=false};
        }
    }

    static void Learn(World w,Player p,Sector m,string source)
    {
        var places=p.Atlas06.Places;
        bool seen=source=="Исследование";
        bool Near(double x,double z)=>!seen || Physics.Distance(p.X,p.Z,x,z)<14;
        void Add(double x,double z,int floor,string title,string kind)
        {
            if(!Near(x,z) || places.Any(a=>a.Zone==m.Id && a.Kind==kind && a.Floor==floor && a.X==x && a.Z==z))return;
            places.Add(new(m.Id,x,z,floor,title,source,kind));
        }
        // Coarse survey cells never report the actual player coordinate.
        if(seen)
        {
            int floor=Floor(m,p.X,p.Y,p.Z);
            Add(Math.Floor(p.X/16)*16+8,Math.Floor(p.Z/16)*16+8,floor,"Осмотрено","survey");
        }
        foreach(var e in m.Exits)Add(e.X,e.Z,Surface(m),e.Name,"exit");
        foreach(var c in Routes.Crossings(m))Add(c.X,c.Z,Surface(m),c.Name,"crossing");
        if(source!="Карта" || m.District is not {} district)return;
        // A ground-floor building plan does not require a separate raised deck.
        // Never invent an upstairs level for a single-storey district.
        if(district.Buildings.FirstOrDefault() is {} building)
            Add((building.X1+building.X2)/2d,(building.Z1+building.Z2)/2d,Surface(m),
                m.Region==8?"План коллектора":"План застройки","plan");
        foreach(var group in district.Decks.Where(d=>d.Kind!="cover").GroupBy(d=>DeckLevel(m,d)))
        {
            var d=group.First();
            if(!places.Any(a=>a.Zone==m.Id && a.Kind=="plan" && a.Floor==group.Key))
                Add((d.X1+d.X2)/2,(d.Z1+d.Z2)/2,group.Key,"План · "+d.Kind,"plan");
        }
    }

    static int DeckLevel(Sector m,Deck d)=>Floor(m,(d.X1+d.X2)/2,d.Y,(d.Z1+d.Z2)/2);

    static object Geography(Sector m,Player p)
    {
        var plans=p.Atlas06.Places.Where(a=>a.Zone==m.Id && a.Kind=="plan").Select(a=>a.Floor).ToHashSet();
        bool mapped=plans.Contains(Surface(m));
        var site=m.District;
        // Only structural map data may leave the scene. The shared marks layer
        // confers no right to see the author's terrain, loot or underground routes.
        return new {m.Id,m.Width,m.Depth,m.Region,
            blocks=m.Blocks.Where(b=>b.Prop is ("outer" or "facade" or "wall" or "tunnel") &&
                plans.Contains(Floor(m,b.X,b.Y,b.Z))),
            bays=Array.Empty<Bay>(),district=new {
                trails=site?.Trails.Where(t=>t.Kind=="road" || mapped && (t.Kind is not ("tunnel" or "service") || plans.Contains(-1)))??[],
                hills=site?.Hills??[],roads=Array.Empty<Road>(),
                buildings=mapped?site?.Buildings??[]:new List<Building>(),
                decks=site?.Decks.Where(d=>d.Kind!="cover" && plans.Contains(DeckLevel(m,d)))??[],
                stairs=mapped?site?.Stairs??[]:new List<Stair>()}};
    }
    public static void EndRaid(World w)
    {
        if(!w.Players.Values.Any(q=>Member(q) && Raid(w,q)))w.Atlas06.Marks.RemoveAll(a=>a.Life==1);
    }
    public static object View(World w,Player p)
    {
        var a=w.Atlas06;
        if(Raid(w,p) && p.Watching==0)Learn(w,p,w.Maps[p.Zone],"Исследование");
        a.Marks.RemoveAll(m=>m.Life==0 && w.ShiftTicks-m.Tick>=1800);
        EndRaid(w);
        var members=w.Players.Values.ToArray();
        var active=members.Where(Member).ToArray();
        int next=a.Results.Count+1;
        return new {tick=w.ShiftTicks,nav=Navigator(p),positions=Positions(w,p).ToArray(),places=p.Atlas06.Places,
            sectors=w.Maps.Values.Where(m=>m.Region>0 || m.Id==Yard17.HomeId).Select(m=>Geography(m,p)),
            marks=a.Marks.Where(m=>Member(p) && active.Any(q=>q.Id==m.Author)),routes=p.Atlas06.Routes,
            entries=Entries(w,p).ToArray(),preview=p.Atlas06.Preview?.Value??"",
            members=members.Where(q=>Member(p) || q==p || q.Id==p.Atlas06.InvitedBy).Select(q=>new {q.Id,q.Name,active=Member(q),
                online=w.Online.Contains(q.Id),invited=q.Atlas06.InvitedBy!=0,approved=a.Exclusions.GetValueOrDefault(q.Id)?.Contains(p.Id)==true}),
            decisions=Enumerable.Range(1,Member(p)?Math.Min(2,next):0).Select(id=>new {id,
                title=id==1?"Архив завода":"Дневник смены",
                text=id==1?"Определить хранителя найденных документов. Выбор останется в хронике.":"Выбрать хранителя дневника. Решение будет записано в историю.",
                options=id==1?new[]{"Передать дирекции","Передать Вольным"}:new[]{"Передать охране","Передать врачу"},
                result=a.Results.GetValueOrDefault(id),votes=(a.Voters.TryGetValue(id,out var voters)?members.Where(q=>voters.Contains(q.Id)):active).Select(q=>new {q.Id,q.Name,choice=id==next?a.Votes.GetValueOrDefault(q.Id):a.Results[id],online=w.Online.Contains(q.Id)})})};
    }

    static void Leave(World w,Player p)
    {
        UI05Coop.Reset(w,p);
        p.Atlas06.Left=true;
        p.Atlas06.InvitedBy=0;
        p.Atlas06.Last.Clear();
        p.Dragging=p.PartnerId=0;
        if(w.Locker!=null)w.Locker.Revision++;
        w.Atlas06.Votes.Remove(p.Id);
        w.Atlas06.Exclusions.Clear();
        foreach(var q in w.Players.Values)
        {
            q.Atlas06.Last.Remove(p.Id);
            if(q.PartnerId==p.Id){q.PartnerId=0;q.Examined=false;q.BagRevision++;}
            if(q.Dragging==p.Id)q.Dragging=0;
            if(q.Atlas06.InvitedBy==p.Id)q.Atlas06.InvitedBy=0;
            if(q==p || q.Atlas06.Preview?.Peer==p.Id)q.Atlas06.Preview=null;
        }
        EndRaid(w);
    }

    public static string? Apply(World w,Player p,string verb,AtlasRequest? request)
    {
        const string no="Сведения или действие недоступны.";
        if(w.Rules==null || !w.Online.Contains(p.Id) || !w.Players.Values.Contains(p))return no;
        var r=request??new();
        if(r.Title is null or {Length:>80} || r.Text is null or {Length:>1000} || r.Link is null or {Length:>128})return no;
        var b=p.Atlas06;
        var a=w.Atlas06;
        var other=w.Players.Values.FirstOrDefault(q=>q.Id==r.Peer && q!=p);
        var active=w.Players.Values.Where(Member).ToArray();
        if(!Member(p) && verb!="return")return "Сначала вернитесь в состав кампании по приглашению.";
        bool ValidPoint(double x,double z)=>w.Maps.TryGetValue(r.Zone,out var area) && r.Floor is >=-1 and <=2 &&
            x>=0 && z>=0 && x<=area.Width && z<=area.Depth;
        switch(verb)
        {
            case "mark":
                if(!ValidPoint(r.X,r.Z) || r.Life is <0 or >2 || r.Category is <0 or >7 || a.Marks.Count>=256 ||
                    r.Life==1 && !active.Any(q=>Raid(w,q)))return "Проверьте точку и срок отметки. Рейдовая доступна во время вылазки.";
                a.Marks.Add(new(a.Next++,p.Id,r.Zone,r.X,r.Z,r.Floor,r.Category,r.Life,r.Title,w.ShiftTicks));
                break;
            case "unmark":
                if(a.Marks.RemoveAll(m=>m.Author==p.Id && m.Id==r.Id)==0)return no;
                break;
            case "route":
                if(r.Kind is not ("line" or "area" or "route") || string.IsNullOrWhiteSpace(r.Title) || b.Routes.Count>=64 ||
                    r.Points is not {Length:>=2 and <=128} points || r.Kind=="area" && points.Length<3 ||
                    points.Any(pt=>pt==null || !ValidPoint(pt.X,pt.Z)))return "Проверьте название и точки маршрута.";
                b.Routes.Add(new(b.Next++,r.Title,r.Zone,r.Floor,r.Kind,points));
                break;
            case "unroute":
                if(b.Routes.RemoveAll(x=>x.Id==r.Id)==0)return no;
                break;
            case "readMap":case "ask":
                if(verb=="ask" && p.Zone is not (0 or Yard17.HomeId))return "Обратитесь к дежурному на базе.";
                if(verb=="readMap" && !(Raid(w,p)?p.Grid?.Items??[]:p.Stash.Concat(p.Prepared)).SelectMany(UI05Storage.Tree).Any(i=>i.Key=="plant_notebook" && i.Owner==0))
                    return "Нужен найденный журнал обходов с картой.";
                var area=w.Maps.Values.OrderBy(m=>m.Region).FirstOrDefault(m=>m.Region>0 && (r.Zone==0?
                    m.Id==p.Zone || !Raid(w,p) && w.Routes.Contains(m.Region):
                    m.Id==r.Zone && (m.Id==p.Zone || w.Routes.Contains(m.Region) ||
                        b.Places.Any(site=>site.Zone==m.Id && site.Kind=="survey"))));
                if(area==null)return "Сначала откройте район.";
                Learn(w,p,area,verb=="ask"?"Собеседник":"Карта");
                ReportSource(w,p,area,verb);
                break;
            case "leave":Leave(w,p);break;
            case "exclude":
                if(other==null || !Member(other))return no;
                if(!a.Exclusions.TryGetValue(other.Id,out var votes))a.Exclusions[other.Id]=votes=[];
                votes.Add(p.Id);
                if(active.All(q=>q==other || votes.Contains(q.Id)))Leave(w,other);
                break;
            case "invite":
                if(other==null || Member(other))return no;
                other.Atlas06.InvitedBy=p.Id;
                break;
            case "return":
                if(Member(p) || !active.Any(q=>q.Id==b.InvitedBy))return no;
                b.Left=false;b.InvitedBy=0;a.Exclusions.Clear();
                if(w.Locker!=null)w.Locker.Revision++;
                break;
            case "vote":
                if(r.Id is <1 or >2 || r.Choice is <0 or >2)return no;
                if(a.Results.TryGetValue(r.Id,out int result))return r.Choice==result?null:no;
                if(r.Id!=a.Results.Count+1)return no;
                if(r.Choice==0)a.Votes.Remove(p.Id);else a.Votes[p.Id]=r.Choice;
                if(r.Choice!=0 && active.All(q=>w.Online.Contains(q.Id) && a.Votes.GetValueOrDefault(q.Id)==r.Choice))
                {
                    a.Results.Add(r.Id,r.Choice);
                    a.Voters.Add(r.Id,active.Select(q=>q.Id).ToArray());
                    a.Votes.Clear();
                    foreach(var q in active)Record(w,q,"history",r.Id==1?"Архив завода":"Дневник смены",
                        "Хранитель · "+Factions.All[r.Id==1?r.Choice==1?0:2:r.Choice==1?1:3].Title,"Единогласное решение","Принято");
                }
                break;
            default:
                if(Journal(w,p,other,verb,r) is {} error)return error;
                break;
        }
        w.Changed=true;
        return null;
    }
}

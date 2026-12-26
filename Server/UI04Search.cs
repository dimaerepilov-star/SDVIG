namespace Sdvig;

public partial class Player
{
    internal bool SectionSearch;
    internal Cache? Inspecting;
    internal string Section="";
    internal int SearchVersion,TransferTicks;
    internal readonly Queue<int> Collecting=new();
    internal readonly List<SearchWinner> Taken=[];
    internal string SearchSound="";
    internal int SoundId;
}

internal record SearchWinner(int Item,string Name,int Cell,string Section,double Until);

public sealed partial class Cache
{
    public bool LidOpen {get;set;}
    public Dictionary<string,SearchWork>? SearchProgress {get;set;}
}

public sealed class SearchWork
{
    public int Item {get;set;}
    public int Elapsed {get;set;}
    public int Ticks {get;set;}
    public double Fraction {get;set;}
}

public static partial class Salvage
{
    static readonly string[] PackSections=["worn","pockets","rig","pack"];
    static readonly string[] SimpleSections=["main"];
    static string[] Sections(Cache bin)=>bin.Kind=="pack"?PackSections:SimpleSections;
    static string SectionFor(Cache bin,Find item)
    {
        if(bin.Kind!="pack")return "main";
        if(item.Assembly || item.Type.Cut!=0 || item.Type.PackWidth>0 || item.Key=="vest")return "worn";
        if(item.Key is "bandage" or "aid" or "pass" or "pouch")return "pockets";
        return item.Key=="radio" || GameCatalog.Ammo(item.Key)?"rig":"pack";
    }
    static string SectionTitle(string key)=>key switch
    {
        "worn"=>"Снаряжение","pockets"=>"Карманы","rig"=>"Разгрузка","pack"=>"Рюкзак",_=>"Содержимое"
    };
    public static void CloseSearch(Player p)
    {
        p.SearchBox=0;
        p.Inspecting=null;
        p.Section="";
        p.Collecting.Clear();
        p.Taken.Clear();
        p.SearchVersion++;
    }

    static void Reveal(Cache bin,Find item)
    {
        bin.Items.Remove(item);
        bin.Items.Insert(bin.Discovered++,item);
    }

    static string? Inspect(World world,Player p,Cache bin,string command)
    {
        var map=world.Maps[p.Zone];
        if(command is "stop" or "all" or "lid")
        {
            if(p.Inspecting!=bin)return "Открой объект обыска.";
            if(command=="lid")
            {
                bin.LidOpen=!bin.LidOpen;
                SearchNoise(world,map,bin,null);
                foreach(var who in world.Players.Values.Where(q=>q.Inspecting==bin))
                {
                    if(!bin.LidOpen)who.Collecting.Clear();
                    who.SearchVersion++;
                }
                return null;
            }
            if(command=="all" && !bin.LidOpen)return "Крышка закрыта.";
            p.Collecting.Clear();
            if(command=="all")
                foreach(var item in bin.Items.Take(bin.Visible).Where(i=>CanCollect(p,i)))
                    p.Collecting.Enqueue(item.Id);
            p.TransferTicks=0;
            p.SearchVersion++;
            return null;
        }
        if(command is not ("" or "open") && (!Sections(bin).Contains(command) || command=="worn"))
            return "Выбери доступную секцию.";
        if(p.Inspecting!=bin)CloseSearch(p);
        p.SectionSearch=true;
        p.Inspecting=bin;
        p.AutoSearch=false;
        if(!bin.LidOpen){bin.LidOpen=true;SearchNoise(world,map,bin,null);}
        if(bin.Kind=="pack")
            foreach(var item in bin.Items.Skip(bin.Visible).Where(i=>SectionFor(bin,i)=="worn").ToArray())
                Reveal(bin,item);
        p.Section=command is "" or "open"?(bin.Kind=="pack"?"":"main"):command;
        p.SearchBox=p.Section!="" && bin.Hidden>0?bin.Id:0;
        p.SearchVersion++;
        return null;
    }

    static bool CanCollect(Player p,Find item)=> (item.Owner==0 || item.Owner==p.Id) &&
        (item.RewardOwner==0 || item.RewardOwner==p.Id) && !(item.Key=="parcel" && p.Parcel);

    // Keep an emptied source on screen only for the short recipient indication.
    internal static Cache? SearchTarget(Player p,Sector map)
    {
        if(p.Inspecting is {Items.Count:0} bin && p.Taken.Any(t=>t.Until>map.Time) &&
            map.Caches?.Contains(bin)==true && Outing.Near(p,map,bin.X,bin.Y,bin.Z,2.45))return bin;
        return Nearby(p,map);
    }

    static void StepSections(World world,Sector map,IEnumerable<Player> players)
    {
        List<Player>? active=null;
        foreach(var p in players)
        {
            if(p.Inspecting is not {} bin)continue;
            if(p.Zone!=map.Id || p.Down || p.Action is {Verb:not "inventory"} || SearchTarget(p,map)!=bin)
            {
                CloseSearch(p);
                continue;
            }
            if(p.Taken.RemoveAll(t=>t.Until<=map.Time)>0)p.SearchVersion++;
            if(bin.LidOpen && p.Action==null)(active??=[]).Add(p);
        }
        if(active==null)return;
        foreach(var group in active.GroupBy(p=>p.Inspecting!))
        {
            var bin=group.Key;
            if(bin.LastSearch==map.Time)continue;
            bin.LastSearch=map.Time;
            foreach(var team in group.Where(p=>p.Section!="").GroupBy(p=>p.Section))
            {
                var next=bin.Items.Skip(bin.Visible).Where(i=>SectionFor(bin,i)==team.Key)
                    .OrderByDescending(i=>i.Width*i.Height).FirstOrDefault();
                if(next==null)
                {
                    foreach(var p in team)p.SearchBox=0;
                    continue;
                }
                foreach(var p in team)p.SearchBox=bin.Id;
                var progress=bin.SearchProgress??=[];
                if(!progress.TryGetValue(team.Key,out var work) || work.Item!=next.Id)
                    progress[team.Key]=work=new(){Item=next.Id};
                int factor=team.Key switch {"pockets"=>2,"rig"=>3,"pack"=>4,_=>bin.Kind=="cabinet"?4:2};
                work.Ticks=factor*team.Min(p=>p.Career.SearchTicks);
                // Changing the inspector changes future speed, never completed work.
                work.Fraction+=1d/work.Ticks;
                work.Elapsed=(int)Math.Floor(work.Fraction*work.Ticks+1e-9);
                if(work.Elapsed>=work.Ticks)
                {
                    Reveal(bin,next);
                    progress.Remove(team.Key);
                    if(bin.Hidden==0)
                    {
                        world.Locker?.Orders.Record(world,"search",1,team.First().Name);
                        foreach(var p in group.Where(q=>q.Section!=""))
                        {
                            world.Locker?.Early.Inspect(p,map,bin);
                            Career.Record(world,p,"search",shared:false);
                        }
                    }
                }
                foreach(var p in group)p.SearchVersion++;
            }
            foreach(var p in group)
            {
                if(!p.Collecting.TryPeek(out int id))continue;
                var item=bin.Items.Take(bin.Visible).FirstOrDefault(i=>i.Id==id);
                if(item!=null && CanCollect(p,item))
                {
                    if(++p.TransferTicks<3+item.Width*item.Height*2)continue;
                    var cmd=new Command("loot",p.Zone,p.BagRevision,"take",Stock:new(id,Box:bin.Id,Ver:bin.Revision));
                    if(Apply(world,p,cmd) is {} error)
                    {
                        p.Collecting.Clear();
                        world.Notices.Add(new(p.Id,error));
                    }
                    else world.CommitAfterTick=true;
                }
                p.Collecting.TryDequeue(out _);
                p.TransferTicks=0;
                p.SearchVersion++;
            }
        }
    }

    static void AnnounceTake(World w,Sector map,Player player,Cache bin,Find item,int cell)
    {
        if(bin.SearchProgress==null && !player.SectionSearch)return;
        string section=SectionFor(bin,item);
        foreach(var p in w.Players.Values.Where(q=>q.Inspecting==bin && q.Zone==map.Id))
        {
            // A late joiner need not have seen the earlier takes. Resolve the
            // item's ordinal against the cells still occupied on this screen.
            int position=cell;
            foreach(var prior in p.Taken.Where(t=>t.Section==section && t.Until>map.Time).OrderBy(t=>t.Cell))
                if(prior.Cell<=position)position++;
            p.Taken.Add(new(item.Id,player.Name,position,section,map.Time+1));
            p.SearchVersion++;
        }
        SearchNoise(w,map,bin,item);
    }

    static void SearchNoise(World w,Sector map,Cache bin,Find? item)
    {
        bool metal=bin.Kind is "cabinet" or "safe" || item?.Key is "metal" or "bolts" || item?.Assembly==true;
        double radius=metal?9:bin.Kind=="pack"?4:6;
        string sound=item!=null?(metal?"Звон металла":"Шорох вещей"):
            (bin.LidOpen?"Открытие · ":"Закрытие · ")+(metal?"металл":bin.Kind=="pack"?"ткань":"дерево");
        bool Heard(double x,double y,double z)
        {
            double d=Physics.Distance(x,z,bin.X,bin.Z);
            return d<=radius && Math.Abs(y-bin.Y)<3 &&
                (d<=radius*.45 || Physics.Wall(map,x,y,z,bin.X-x,bin.Y+.5-y,bin.Z-z,1)>=.999);
        }
        foreach(var p in w.Players.Values.Where(p=>p.Zone==map.Id && w.Online.Contains(p.Id) && Heard(p.X,p.Y+Physics.Eye,p.Z)))
        {
            p.SearchSound=sound;
            p.SoundId++;
            p.SearchVersion++;
        }
        foreach(var t in map.Targets)
        {
            if(t.Hp<=0 || t.Condition?.Unconscious==true || t.Rival is not {Focus:0,Surrendered:false,Memory:<=0} r ||
                !Heard(t.X,t.Y,t.Z))continue;
            r.LastX=Math.Round(bin.X/3)*3;
            r.LastZ=Math.Round(bin.Z/3)*3;
            r.Memory=2.3;
            r.Remember(map,t,"steps",0,new(r.LastX,r.LastZ),.4,2.3);
        }
    }

    public static object SearchView(World world,Player p,Cache? bin)
    {
        bool open=bin!=null && p.Inspecting==bin;
        return new {
            open,lid=open && bin!.LidOpen,taking=open && p.Collecting.Count>0,active=open?p.Section:"",
            sound=p.SearchSound,soundId=p.SoundId,
            sections=(open?Sections(bin!):[]).Select(key=>{
                var work=bin!.SearchProgress?.GetValueOrDefault(key);
                return new {key,title=SectionTitle(key),elapsed=work?.Elapsed??0,ticks=work?.Ticks??0,
                    hidden=bin.Items.Skip(bin.Visible).Count(i=>SectionFor(bin,i)==key),
                    items=bin.Items.Take(bin.Visible).Where(i=>SectionFor(bin,i)==key && bin.LidOpen).Select(i=>i.Id)};
            }),
            winners=p.Taken.Select(t=>new {t.Item,t.Name,t.Cell,t.Section})
        };
    }
}

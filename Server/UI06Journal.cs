using System.Globalization;

namespace Sdvig;

public static partial class UI06Atlas
{
    internal static AtlasEntry Record(World w,Player p,string kind,string title,string text,string source,string status,
        int zone=0,string detail="",string link="",string faction="")
    {
        var b=p.Atlas06;
        var entry=new AtlasEntry(b.Next++,kind,title,text,detail,source,status,faction,zone,w.ShiftTicks,link);
        b.Entries.Add(entry);
        return entry;
    }
    internal static void Trip(World w,Player p,Sector m,bool died,bool extract)
    {
        string region=Routes.Get(m.Region).Name;
        var e=Record(w,p,"history","Вылазка · "+region,died?"Гибель. Несданный груз не засчитан.":
            extract?"Эвакуация. Доставленный груз учтён.":"Возврат без эвакуации. Груз не засчитан.",
            "Личный опыт",extract?"Завершено":"Провалено",m.Id);
        Record(w,p,"news",e.Title,e.Text,e.Source,"Свидетельство",m.Id,link:"entry:"+e.Id);
    }

    static void ReportSource(World w,Player p,Sector area,string verb)
    {
        bool map=verb=="readMap";
        string source=map?"Карта":"Дежурный";
        if(!map && !p.Atlas06.Entries.Any(e=>e.Kind=="dossier" && e.Title=="Дежурный"))
            Record(w,p,"dossier","Дежурный","КПП · база","Встреча","На посту",Yard17.HomeId,"Дежурный смены · знает переходы и выходы.");
        string title="Переходы · "+Routes.Get(area.Region).Name;
        string text=string.Join(", ",Routes.Crossings(area).Select(c=>c.Name));
        Evidence(w,p,title,text,source,area.Id,false);
        // The duty officer reports the marked exit. An old inspection log can
        // disagree. Only visiting the sign settles which version is correct.
        if(area.Exits.FirstOrDefault() is {} exit)
            Evidence(w,p,"Указатель · "+Routes.Get(area.Region).Name,map?"Запасной проход":exit.Name,source,area.Id,false);
    }

    // Only observed facts and reports enter the journal. Keep the old versions and
    // link backwards so the history never depends on mutable world state.
    public static void Evidence(World w,Player p,string title,string text,string source,int zone,bool witness)
    {
        var prior=p.Atlas06.Entries.Where(e=>e.Kind=="news" && e.Title==title && e.Zone==zone).ToArray();
        if(prior.Any(e=>e.Source==source && e.Text==text && (!witness || e.Status=="Свидетельство")))return;
        string status=witness?"Свидетельство":prior.Any(e=>e.Text!=text)?"Противоречие":
            prior.Any(e=>e.Source!=source && e.Text==text)?"Подтверждено":"Слух";
        if(witness)
            foreach(var e in prior.Where(e=>e.Text!=text && e.Status is "Слух" or "Противоречие"))
                Record(w,p,"news",title,e.Text,source,"Опровергнуто",zone,"Проверено лично · "+text,"entry:"+e.Id);
        Record(w,p,"news",title,text,source,status,zone,link:prior.Length==0?"":"entry:"+prior[^1].Id);
    }

    static void Observe(World w,Player p)
    {
        if(!Raid(w,p) || p.Watching!=0)return;
        var map=w.Maps[p.Zone];
        if(map.Exits.FirstOrDefault() is {} exit && Physics.Distance(p.X,p.Z,exit.X,exit.Z)<4)
            Evidence(w,p,"Указатель · "+Routes.Get(map.Region).Name,exit.Name,"Личное наблюдение",map.Id,true);
        if(map.Air is {} air && Physics.Distance(p.X,p.Z,air.Site.X,air.Site.Z)<25 &&
            !p.Atlas06.Entries.Any(e=>e.Kind=="news" && e.Zone==map.Id && e.Title=="Сброс груза № "+air.Manifest))
            Record(w,p,"news","Сброс груза № "+air.Manifest,"Обнаружена поставка · "+Routes.Get(map.Region).Name,
                "Личное наблюдение","Свидетельство",map.Id);
        foreach(var t in map.Targets.Where(t=>t.Rival!=null && Physics.Distance(t.X,t.Z,p.X,p.Z)<14))
        {
            double eye=p.Feet+p.EyeHeight;
            if(Physics.Wall(map,p.X,eye,p.Z,t.X-p.X,t.Y-eye,t.Z-p.Z,1)<.999)continue;
            var rival=t.Rival!;
            string title="Патруль "+rival.Team+" · "+t.Id;
            string state=t.Hp<=0?"Погиб":rival.Surrendered?"Сдался":"Замечен";
            var last=p.Atlas06.Entries.LastOrDefault(e=>e.Kind=="dossier" && e.Zone==map.Id && e.Title==title);
            if(last?.Status==state)continue;
            var entry=Record(w,p,"dossier",title,Routes.Get(map.Region).Name+" · "+state,"Встреча",state,map.Id,
                "Патрульный · "+(t.Chief??"позывной неизвестен"),last==null?"":"entry:"+last.Id,"Патруль "+rival.Team);
            Record(w,p,"news","Действия патруля · "+title,entry.Text,"Личное наблюдение","Свидетельство",map.Id,link:"entry:"+entry.Id);
        }
    }

    static IEnumerable<AtlasEntry> Entries(World w,Player p)
    {
        Observe(w,p);
        var b=p.Atlas06;
        foreach(var e in b.Entries)yield return e;
        foreach(var j in w.Jobs??[])
        {
            if(!Member(p) || !p.Accepted.Contains(j.Id))continue;
            int Count(IEnumerable<Find> stock)=>stock.SelectMany(UI05Storage.Tree).Where(t=>DistrictJobs.Eligible(t,j)).Sum(t=>t.Qty);
            int carried=Count(p.Grid?.Items??p.Prepared);
            bool stale=Raid(w,p);
            if(!stale && w.Locker is {} l)
            {
                int available=UI05Storage.Allowed(l,p,2)?l.Items.Concat(l.Data05.Common).Where(i=>!UI05Storage.Locked(l,i))
                    .SelectMany(UI05Storage.Tree).Where(i=>DistrictJobs.Eligible(i,j))
                    .Sum(i=>Math.Max(0,i.Qty-l.Data05.Reserved.GetValueOrDefault(i.Id))):0;
                b.Stock[j.Id]=new(j.Goal,j.Required,j.Count,carried,Count(p.Stash),available,false);
            }
            var item=b.Stock.GetValueOrDefault(j.Id)??new(j.Goal,j.Required,j.Count,carried,0,0,true);
            int zone=w.Maps.Values.FirstOrDefault(m=>m.Region==j.Region)?.Id??0;
            yield return new(-j.Id,"task",Goods.ByKey[j.Goal].Name+" · "+Routes.Get(j.Region).Name,
                $"Вынести через выход · {j.Count}/{j.Required}","Только исправные находки из указанного района. Принесённые и выданные вещи не засчитываются. Награда · "+Rubles.Gain(j.Reward),
                "Диспетчер","Активно","База",zone,0,Type:"Общий контракт",Items:[item with {Carried=carried,Given=j.Count,Stale=stale}]);
        }
        if(w.Locker?.Dispatch is {Accepted:true} && Member(p))
            yield return new(int.MinValue+16,"order","Вывоз груза","Доставить ценный груз через выход.",
                "Шанс сброса · "+AirContract.OrderChance+"% · "+Rubles.Gain(Outing.ParcelValue),"Комендант","Активно","Охрана предприятия",0,0,Type:"Заказ");
        if(p.DriverJob is >0 and <=8)
            yield return new(int.MinValue+17,"task","Поручение водителя","Эвакуироваться из района · "+Routes.Get(p.DriverJob).Name,
                "Откроется маршрут для группы.","Водитель","Активно","База",w.Maps.Values.FirstOrDefault(m=>m.Region==p.DriverJob)?.Id??0,0,Type:"Личное поручение");
        if(p.Relations is not {} book)yield break;
        for(int i=0;i<book.Seats.Length;i++)
        {
            var seat=book.Seats[i];
            var union=Factions.All[i];
            if(!seat.Active && seat.Stage==0 && seat.Score==0 && !book.Bought.Keys.Any(k=>k.StartsWith(i+".")))continue;
            int dossier=int.MinValue+2*i;
            yield return new(dossier,"dossier",union.Title,union.Name+" · база",union.Interest+" · Репутация "+seat.Score+
                " · Выполнено "+seat.Stage+" · Покупок за смену "+book.Bought.Where(k=>k.Key.StartsWith(i+".")).Sum(k=>k.Value),
                "Личный контакт","Знакомство",union.Name,Yard17.HomeId,0);
            if(!seat.Active)continue;
            var objective=Factions.Current(i,seat);
            yield return new(dossier+1,"task",union.Title,objective.Label+" · "+seat.Done+"/"+objective.Target,
                union.Interest+" · Награда "+Rubles.Gain(Factions.Reward(seat)),union.Title,
                seat.Done==objective.Target?"К сдаче":"Активно",union.Name,0,0,"entry:"+dossier,Type:"Личное поручение");
        }
    }

    static bool ValidLink(World w,Player p,string link)
    {
        if(link=="")return true;
        var parts=link.Split(':');
        if(parts.Length<2 || !int.TryParse(parts[1],out int id))return false;
        return parts[0] switch
        {
            "entry"=>parts.Length==2 && Entries(w,p).Any(e=>e.Id==id),
            "item"=>parts.Length==2 && p.Stash.Concat(p.Prepared).Concat(p.Grid?.Items??[]).SelectMany(UI05Storage.Tree).Any(i=>i.Id==id),
            "place"=>parts.Length==4 && w.Maps.TryGetValue(id,out var m) &&
                double.TryParse(parts[2],CultureInfo.InvariantCulture,out double x) && x>=0 && x<=m.Width &&
                double.TryParse(parts[3],CultureInfo.InvariantCulture,out double z) && z>=0 && z<=m.Depth,
            _=>false
        };
    }

    static string? Journal(World w,Player p,Player? q,string verb,AtlasRequest r)
    {
        const string no="Запись или выбранное поле недоступны.";
        var b=p.Atlas06;
        if(verb=="cancel"){b.Preview=null;return null;}
        if(verb=="remove")
        {
            if(b.Entries.RemoveAll(e=>e.Kind=="note" && e.Id==r.Id)==0)return no;
            b.Preview=null;
            return null;
        }
        if(verb=="note")
        {
            if(string.IsNullOrWhiteSpace(r.Text) || !ValidLink(w,p,r.Link))return no;
            int index=b.Entries.FindIndex(e=>e.Kind=="note" && e.Id==r.Id);
            if(index<0 && r.Id!=0)return no;
            var note=new AtlasEntry(index<0?b.Next++:r.Id,"note",r.Title,r.Text,"","Личная запись","","",0,w.ShiftTicks,r.Link,r.Pinned);
            if(index<0)b.Entries.Add(note);else b.Entries[index]=note;
            b.Preview=null;
            return null;
        }
        if(verb is not ("preview" or "share") || q==null || !Group(p,q) ||
            Entries(w,p).FirstOrDefault(e=>e.Id==r.Id) is not {} entry)return no;
        string value=r.Field switch {"title"=>entry.Title,"text"=>entry.Text,"detail"=>entry.Detail,"source"=>entry.Source,_=>""};
        if(string.IsNullOrWhiteSpace(value))return no;
        var selection=(r.Id,q.Id,r.Field,value);
        if(verb=="preview"){b.Preview=selection;return null;}
        if(b.Preview!=selection || r.Preview!=value)return "Повторите предпросмотр перед отправкой.";
        Record(w,q,"news","Передано · "+p.Name,value,p.Name,"Слух");
        b.Preview=null;
        return null;
    }
}

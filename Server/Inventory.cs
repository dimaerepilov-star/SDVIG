namespace Sdvig;

// The pack configured at base and the contents collected on a particular trip
// are independent. The team samples use a separate pocket and never block a quest.
public static class Inventory
{
    static bool Close(Player p,Sector m,Drop d,double radius)=>
        Outing.Near(p,m,d.X,d.Y,d.Z,radius);

    static int AddMaterials(World w,Player p,int amount)
    {
        int added=Math.Min(amount,p.RoomForCargo);
        if(added<=0)return 0;
        if(p.Grid!=null)added=p.Grid.Add(w.Locker!,"metal",added);
        p.Cargo+=added;
        p.BagRevision++;
        return added;
    }

    public static void Collect(World w,Sector m,Player p)
    {
        if(m.Id<=0||p.Down)return;
        double reach=p.Kit.Pickup*.01+p.Progress.Rank("magnet")*.3;
        for(int i=m.Drops.Count-1;i>=0;i--)
        {
            var d=m.Drops[i];
            if(d.Manual||d.Kind!="material"||!Close(p,m,d,reach))continue;
            if(d.Sample.Length>0&&!w.Research.Contains(d.Sample))
            {
                if(p.Sample.Length!=0)continue;
                p.Sample=d.Sample; p.BagRevision++;
                var name=Workshop.Catalog.First(item=>item.Key==d.Sample).Name;
                w.Notices.Add(new(p.Id,$"Комплект «{name}» в отдельном кармане.","ok"));
            }
            else
            {
                int amount=d.Sample.Length==0?d.Value:5;
                int taken=AddMaterials(w,p,amount);
                if(taken>0)w.Notices.Add(new(p.Id,$"Металлолом +{taken}  ·  В рюкзаке {p.Cargo}","ok"));
                if(taken<amount)
                {
                    if(taken>0)m.Drops[i]=d with {Value=amount-taken,Sample=""};
                    if(m.Time-p.LastFullHint>6)
                    {
                        w.Notices.Add(new(p.Id,"Рюкзак заполнен. Tab — разобрать груз."));
                        p.LastFullHint=m.Time;
                    }
                    continue;
                }
            }
            m.Drops.RemoveAt(i);
        }
    }

    static bool AidFits(Player p,Drop d)=>p.Grid is {} bag?bag.Remaining("aid",d.Issued)>0:p.Used<p.Slots;
    public static Drop? Nearest(Sector m,Player p)=>m.Drops
        .Where(d=>(d.Manual||d.Kind!="material")&&Close(p,m,d,2.1))
        .OrderByDescending(d=>d.Kind switch{
            "aid"=>AidFits(p,d), "parcel"=>p.ParcelFits, _=>p.RoomForCargo>0})
        .ThenBy(d=>Physics.Square(d.X-p.X)+Physics.Square(d.Z-p.Z)).FirstOrDefault();

    public static string Describe(Drop d)=>d.Kind switch{
        "aid"=>"Подобрать аптечку", "parcel"=>"Забрать посылку", _=>$"Взять металлолом ×{d.Value}"};

    public static string? Take(World w,Sector m,Player p,int id)
    {
        int i=m.Drops.FindIndex(d=>d.Id==id);
        if(i<0||!Close(p,m,m.Drops[i],2.1))return "Находка уже недоступна.";
        var d=m.Drops[i];
        if(!d.Manual&&d.Kind=="material")return "Подойдите к кейсу.";
        const string full="В рюкзаке нет места. Откройте его по Tab.";
        string label;
        if(d.Kind=="aid")
        {
            if(!AidFits(p,d))return full;
            if(p.Grid!=null && p.Grid.Insert(w.Locker!.Create("aid") with {Issued=d.Issued})!=1)return full;
            p.Kits++;p.BagRevision++;
            label="Аптечка в рюкзаке · H для использования";
        }
        else if(d.Kind=="parcel")
        {
            if(!p.ParcelFits)return p.Grid==null?"Для груза нужны две ячейки.":"Нужен свободный квадрат 2 × 2.";
            p.Grid?.Add(w.Locker!,"parcel",1);
            p.Parcel=true;p.BagRevision++;
            label="Посылка снова у вас.";
        }
        else
        {
            int amount=AddMaterials(w,p,d.Value);
            if(amount==0)return full;
            if(amount<d.Value)
            {
                m.Drops[i]=d with {Value=d.Value-amount};
                w.Notices.Add(new(p.Id,$"Металлолом +{amount} · Остаток на земле","ok"));
                return null;
            }
            label=$"Металлолом +{amount}";
        }
        m.Drops.RemoveAt(i);
        w.Notices.Add(new(p.Id,label,"ok"));
        return null;
    }

    public static string? Put(World w,Sector m,Player p,Command cmd)
    {
        if(p.BagRevision!=cmd.Rev)return "Содержимое уже изменилось.";
        if(p.Down||p.Action!=null)return "Сначала завершите действие.";
        if(m.Outing==null && m.Region==0)return "В старом секторе разгрузка недоступна.";
        if(m.District!.Stairs.Any(s=>s.Contains(p.X,p.Z)))return "Сойдите с лестницы.";
        if(m.Drops.Count(d=>d.Manual)>=48)return "Сначала соберите оставленные вещи.";
        string key=cmd.Text=="material"?"metal":cmd.Text;
        int selected=cmd.Stock?.Item??0;
        if(selected!=0 && p.Grid?.Contains(key,selected,key=="metal"?cmd.Tile:1)!=true)
            return "Проверьте предмет и количество в выбранной ячейке.";
        if(w.Rules!=null && key=="aid" && p.Grid?.Items.LastOrDefault(a=>a.Owner==0 && a.Key=="aid" && (selected==0 || selected==a.Id))?.Issued==true)
            return "Стартовые вещи нельзя оставлять на земле.";
        int amount=1;
        switch(cmd.Text)
        {
            case "aid" when p.Kits>0: p.Kits--;break;
            case "material" when p.Cargo>0:
                amount=Math.Min(8,p.Cargo);
                if(cmd.Tile<1||cmd.Tile>amount)return "Проверьте количество.";
                amount=cmd.Tile;
                p.Cargo-=amount;break;
            case "parcel" when p.Parcel:p.Parcel=false;break;
            default:return "Такого предмета нет.";
        }
        bool issued=key=="aid" && p.Grid?.Items.Last(a=>a.Owner==0 && a.Key=="aid" && (selected==0 || selected==a.Id)).Issued==true;
        p.Grid?.Consume(key,amount,selected);
        p.BagRevision++;
        int dropId=m.Outing!=null?m.Outing.NextDrop++:m.Drops.Select(d=>d.Id).DefaultIfEmpty(3999).Max()+1;
        m.Drops.Add(new(dropId,p.X,p.Z,amount,Y:p.Y,Kind:cmd.Text,Manual:true,Issued:issued));
        w.Notices.Add(new(p.Id,"Оставлено на земле. Подобрать можно по F."));
        return null;
    }
}

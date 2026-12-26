namespace Sdvig;

public static partial class Salvage
{
    // At base the negative ids are just a preview. The server issues real, single-trip
    // medical supplies only once, on departure. Preparing a bag never mints inventory.
    public static Backpack Preview(World w,Player p,bool paidLoadout=false)=>
        Pack(w,p,w.Locker!.Projects.Contains("clinic")?2:1,p.StandbyLoan || !paidLoadout && p.Trophy==null,null);

    static Backpack Pack(World w,Player p,int kits,bool loan,Locker? vault)
    {
        var b=new Backpack{Width=p.PackWidth,Reserves=p.Reserves,Items=vault!=null && w.Rules?.KeepGear==true
            ?p.Prepared.Select(i=>i with {Brought=true}).ToList():[..p.Prepared]};
        if(b.Issue(vault,"aid",kits,-1)<kits && vault!=null)
            w.Notices.Add(new(p.Id,"Для аптечки не осталось места."));
        if(w.Rules!=null)
        {
            b.Issue(vault,"bandage",1,-3);
            if(loan && FieldSupply.Issue(b,vault)<FieldSupply.StartingStock && vault!=null)
                w.Notices.Add(new(p.Id,"Для части стартового запаса не хватило места в рюкзаке."));
        }
        return b;
    }

    static string? Resize(World w,Player p,int width)
    {
        if(w.Rules!=null)return "Вместимость зависит от надетого рюкзака.";
        if(width is <4 or >6)return "Нет такого размера.";
        var next=new Backpack{Width=width};
        foreach(var item in p.Prepared.OrderByDescending(a=>a.Width*a.Height))
            if(next.Insert(item)!=item.Qty)return "Сначала разгрузи рюкзак.";
        if(next.Remaining("aid",issued:true)<(w.Locker!.Projects.Contains("clinic")?2:1))
            return "Освободи место под аптечки.";
        p.Prepared=next.Items;
        p.PackWidth=width;
        return null;
    }

    static string? Prepare(World w,Player p,List<Find> source,Find item,Transfer destination)
    {
        if(item.Key is "metal" or "parcel" || item.Issued || item.Owner!=0)return Missing;
        var next=Preview(w,p);
        if(next.Insert(item,destination)!=item.Qty)return Full;
        source.Remove(item);
        p.Prepared=next.Items.Where(a=>!a.Issued).ToList();
        return null;
    }

    static string? Unpack(World w,Player p,Transfer a,List<Find> dest,bool move)
    {
        var item=p.Prepared.Find(i=>i.Id==a.Item);
        if(item==null)return Missing;
        if(!move)
        {
            if(w.Rules!=null)
            {
                if(!BaseStorage.TryDeposit(w.Locker!,p,item,a.Box==0))return "Предмет не подходит или нет места.";
            }
            else Locker.Deposit(dest,item);
            p.Prepared.Remove(item);
            return null;
        }
        var moved=item with {Col=a.Col,Row=a.Row,Turned=a.Flip};
        if(!Preview(w,p).Fits(moved,item.Id))return Full;
        p.Prepared[p.Prepared.IndexOf(item)]=moved;
        return null;
    }
}

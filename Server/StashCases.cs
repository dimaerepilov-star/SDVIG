namespace Sdvig;

public static class StashCases
{
    public record Pattern(Stock Shell,int Width,int Height);
    public static readonly Pattern[] Patterns=[
        new(new("case_med","Медицинский кейс",2,2),4,4),
        new(new("case_ammo","Кейс боеприпасов",2,2),4,4),
        new(new("case_value","Кейс ценностей",2,2),4,4),
        new(new("case_mod","Кейс модулей",3,2),6,4),
        new(new("case_tools","Кейс материалов и инструментов",3,3),6,6)
    ];
    public static Pattern? For(string key)=>Array.Find(Patterns,p=>p.Shell.Key==key);
    public static Pattern? Reward(int faction,int stage)
    {
        if(faction==0 && stage==3)return Patterns[3];
        if(stage!=4 && !Hard(stage))return null;
        return Patterns[faction switch {0=>stage>=6 && (stage-6)%4==0?3:4,1=>1,2=>2,_=>0}];
    }
    public static bool Hard(int stage)=>stage>=6 && stage%2==0;
    static bool Accepts(string key,Find item)
    {
        if(item.Owner!=0 || item.Issued || item.Contents!=null || For(item.Key)!=null)return false;
        bool value=item.Type.Area=="office";
        return key switch {
            "case_med"=>item.Key is "bandage" or "aid" or "splint" or "defib",
            "case_ammo"=>GameCatalog.Ammo(item.Key),
            "case_value"=>value,
            "case_mod"=>item.Type.Slot>0 && !GameCatalog.Ammo(item.Key),
            "case_tools"=>!value && !Goods.Personal(item) && item.Key!="parcel",
            _=>false
        };
    }
    public static string? Grant(World w,Player p,Pattern pattern)
    {
        var shelf=w.Locker!;
        var shell=new Find(shelf.Next,pattern.Shell.Key){Contents=[]};
        if(!BaseStorage.TryDeposit(shelf,p,shell,false))return "Освободите место в схроне для наградного кейса.";
        shelf.Next++;
        p.BagRevision++;
        return null;
    }
    public static string? Move(World w,Player p,Transfer a,bool take)
    {
        if(w.Rules==null || p.Zone!=0 || a.Box!=-1 || p.Stash.Find(i=>i.Id==a.Other) is not {Contents:{} contents} shell ||
            For(shell.Key) is not {} pattern)return "Личный кейс недоступен.";
        var source=take?contents:p.Stash;
        if(source.Find(i=>i.Id==a.Item) is not {} item || !Accepts(shell.Key,item))return "Предмет не подходит для кейса.";
        if(take)
        {
            if(!BaseStorage.TryDeposit(w.Locker!,p,item,false))return "Недостаточно места в схроне.";
        }
        else
        {
            var grid=new Backpack{Width=pattern.Width,StorageRows=pattern.Height,Items=[..contents]};
            if(grid.Insert(item.Loose())!=item.Qty)return "Недостаточно места в кейсе.";
            contents.Clear();
            contents.AddRange(grid.Items);
        }
        source.Remove(item);
        w.Changed=true;
        return null;
    }
    public static void Validate(World w,Find item,Action<Find> validateItem)
    {
        var pattern=For(item.Key);
        if(pattern==null && item.Contents==null)return;
        var owner=w.Players.Values.FirstOrDefault(p=>p.Stash.Any(i=>ReferenceEquals(i,item)));
        if(pattern==null || item.Contents==null || w.Rules==null || owner==null ||
            item.Row<0 || item.Col<0 || item.Col>10-item.Width ||
            item.Row>10+2*w.Locker!.StashLevels.GetValueOrDefault(owner.Id)-item.Height ||
            owner.Stash.Any(i=>i.Id!=item.Id && i.Contents!=null && i.Col<item.Col+item.Width &&
                item.Col<i.Col+i.Width && i.Row<item.Row+item.Height && item.Row<i.Row+i.Height))
            throw new InvalidDataException("Кейс вне личного схрона.");
        var grid=new Backpack{Width=pattern.Width,StorageRows=pattern.Height};
        foreach(var entry in item.Contents)
        {
            validateItem(entry);
            if(!Accepts(item.Key,entry) || !grid.Fits(entry))throw new InvalidDataException("Повреждено содержимое кейса.");
            grid.Items.Add(entry);
        }
    }
}

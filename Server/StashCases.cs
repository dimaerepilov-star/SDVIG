namespace Sdvig;

public static class StashCases
{
    public record Pattern(Stock Shell,int Width,int Height);
    public static readonly Pattern[] Patterns=[
        new(new("case_med","Медицинский кейс",2,2),4,4),
        new(new("case_ammo","Кейс боеприпасов",2,2),4,4),
        new(new("case_value","Кейс ценностей",2,2),4,4),
        new(new("case_mod","Кейс модулей",3,2),6,4),
        new(new("case_tools","Кейс материалов и инструментов",3,3),6,6),
        new(new("case_weapon","Оружейный кейс",5,3),10,6),
        new(new("case_mag","Кейс магазинов",2,3),5,5),
        new(new("case_docs","Кейс документов",2,2),5,4),
        new(new("case_keys","Кейс ключей",2,2),6,6)
    ];
    public static Pattern? For(string key)=>Array.Find(Patterns,p=>p.Shell.Key==key);
    public static Pattern? Reward(int faction,int stage)
    {
        if(stage==2 || Hard(stage) && stage%4==0)return Patterns[5+faction];
        if(faction==0 && stage==3)return Patterns[3];
        if(stage!=4 && !Hard(stage))return null;
        return Patterns[faction switch {0=>stage>=6 && (stage-6)%8==0?3:4,1=>1,2=>2,_=>0}];
    }
    public static bool Hard(int stage)=>stage>=6 && stage%2==0;
    public static bool Accepts(string key,Find item)
    {
        if(item.Owner!=0 || item.Issued || item.Contents!=null || For(item.Key)!=null)return false;
        bool value=item.Type.Area=="office";
        return key switch {
            "case_med"=>item.Key is "bandage" or "aid" or "splint" or "defib",
            "case_ammo"=>GameCatalog.Ammo(item.Key),
            "case_value"=>value && item.Key is not ("plant_keys" or "plant_notebook"),
            "case_mod"=>item.Type.Slot>0 && item.Type.Slot!=4 && !GameCatalog.Ammo(item.Key),
            "case_tools"=>UI05Storage.Material(item),
            "case_weapon"=>item.Assembly,
            "case_mag"=>item.Type.Slot==4,
            "case_docs"=>item.Key=="plant_notebook",
            "case_keys"=>item.Key=="plant_keys",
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
        if(!take && !source.Any(i=>i.Id==a.Item))
            source=p.Stash.FirstOrDefault(i=>For(i.Key)!=null && i.Id!=shell.Id &&
                i.Contents?.Any(c=>c.Id==a.Item)==true)?.Contents??source;
        if(source.Find(i=>i.Id==a.Item) is not {} item || !take && !Accepts(shell.Key,item))return "Предмет не подходит для кейса.";
        if(take)
        {
            if(!BaseStorage.TryDeposit(w.Locker!,p,item,false,preserveId:true))return "Недостаточно места в схроне.";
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
            // Legacy cases accepted all office items, magazines and non-personal supplies.
            bool legacy=item.Key switch {
                "case_value"=>entry.Type.Area=="office","case_mod"=>entry.Type.Slot==4,
                "case_tools"=>!Goods.Personal(entry) && entry.Type.Area!="office" && entry.Key!="parcel",_=>false};
            if(!(Accepts(item.Key,entry) || legacy) || !grid.Fits(entry))throw new InvalidDataException("Повреждено содержимое кейса.");
            grid.Items.Add(entry);
        }
    }
}

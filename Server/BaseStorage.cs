namespace Sdvig;

public static class BaseStorage
{
    static readonly int[] WarehouseRows=[10,20,35,50];

    internal static IEnumerable<Find> Layout(IEnumerable<Find> items,int rows)
    {
        var grid=new Backpack {Width=10,StorageRows=rows};
        foreach(var shell in items.Where(i=>i.Contents!=null))grid.Items.Add(shell);
        foreach(var item in items)
        {
            if(item.Contents!=null){yield return item;continue;}
            var placed=grid.Locate(item);
            if(placed!=null)grid.Items.Add(placed);
            yield return placed??(item with {Row=-1,Col=-1});
        }
    }

    public static bool TryDeposit(Locker locker,Player player,Find item,bool shared,bool preserveId=false)
    {
        if(shared && Goods.Personal(item))return false;
        if(item.RewardOwner!=0 && (shared || item.RewardOwner!=player.Id))return false;
        var target=shared?locker.Items:player.Stash;
        var grid=new Backpack {Width=10,StorageRows=shared?WarehouseRows[locker.WarehouseLevel]:10+2*locker.StashLevels.GetValueOrDefault(player.Id)};
        // Older lists have no usable coordinates. Repack a copy before committing.
        foreach(var existing in Layout(target,grid.StorageRows.Value))
        {
            if(existing.Row<0)return false;
            grid.Items.Add(existing);
        }
        var incoming=item.Loose() with {Origin=0};
        if(preserveId)
        {
            if(incoming.Qty<1 || incoming.Qty>incoming.Type.Cap || grid.Items.Any(i=>i.Id==incoming.Id) ||
                grid.Locate(incoming) is not {} placed)return false;
            grid.Items.Add(placed);
        }
        else if(grid.Insert(incoming)!=incoming.Qty)return false;
        target.Clear();
        target.AddRange(grid.Items);
        return true;
    }

    public static string? Apply(World world,Player player,Command command)
    {
        if(player.Zone!=0 || world.Rules==null || world.Locker is not {} locker)return "Доступно на базе.";
        if(command.Type=="claimReturn")
        {
            if(!locker.Returns.TryGetValue(player.Id,out var waiting) || waiting.Find(i=>i.Id==command.Id) is not {} item)
                return "Вещь уже забрана.";
            if(!TryDeposit(locker,player,item,false))return "Освободите место в личном схроне.";
            waiting.Remove(item);
        }
        else
        {
            bool shared=command.Type=="expandWarehouse";
            int next=1+(shared?locker.WarehouseLevel:locker.StashLevels.GetValueOrDefault(player.Id));
            if(command.Id!=next || next>(shared?3:10))return "Ступень недоступна.";
            int price=shared?160000<<(next-1):100000*next;
            int metal=!shared && next>=3?next:0;
            if((shared?world.Balance:player.Wallet)<price || locker.Total("metal")<metal)return "Недостаточно денег или металла.";
            locker.Spend("metal",metal);
            if(shared){world.Balance-=price;locker.WarehouseLevel=next;}
            else {player.Wallet-=price;locker.StashLevels[player.Id]=next;}
        }
        world.Changed=true;
        locker.Revision++;
        player.BagRevision++;
        return null;
    }
}

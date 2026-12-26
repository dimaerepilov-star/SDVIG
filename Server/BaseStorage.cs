namespace Sdvig;

public static class BaseStorage
{
    internal static IEnumerable<Find> Layout(IEnumerable<Find> items,int rows)
    {
        var grid=new Backpack {Width=10,StorageRows=rows};
        foreach(var shell in items.Where(i=>StashCases.For(i.Key)!=null))grid.Items.Add(shell);
        foreach(var existing in items.Where(i=>StashCases.For(i.Key)==null))
            if(grid.Fits(existing))grid.Items.Add(existing);
        foreach(var item in items)
        {
            if(grid.Items.Any(i=>i.Id==item.Id)){yield return item;continue;}
            var placed=grid.Locate(item);
            if(placed!=null)grid.Items.Add(placed);
            yield return placed??(item with {Row=-1,Col=-1});
        }
    }

    internal static List<ReservedArea> PersonalAreas(Locker locker,Player player)=>
        (locker.Data05.Areas.GetValueOrDefault(player.Id)??[]).OrderByDescending(a=>a.Priority)
            .Select(a=>new ReservedArea(a.Col,a.Row,a.Width,a.Height,a.Category)).ToList();

    public static bool TryDeposit(Locker locker,Player player,Find item,bool shared,bool preserveId=false,bool distribute=false)
    {
        if(item.Qty<1 || item.Qty>item.Type.Cap)return false;
        if(shared && !UI05Storage.Material(item))return false;
        if(item.RewardOwner!=0 && (shared || item.RewardOwner!=player.Id))return false;
        var target=shared?locker.Items:player.Stash;
        var grid=new Backpack {Width=10,StorageRows=shared?UI05Storage.Rows(locker):10+2*locker.StashLevels.GetValueOrDefault(player.Id)};
        // Older lists have no usable coordinates. Repack a copy before committing.
        foreach(var existing in Layout(target,grid.StorageRows.Value))
        {
            if(existing.Row<0)return false;
            grid.Items.Add(existing);
        }
        var incoming=item.Loose() with {Origin=0};
        var d=locker.Data05;
        if(!shared)
        {
            grid.Reserves=PersonalAreas(locker,player);
            if(!preserveId && (distribute || d.Automatic.Contains(player.Id)) && !UI05Storage.Locked(locker,item) &&
                !player.Pinned.Contains(item.Id) && StashCases.For(item.Key)==null)
            {
                var priority=d.Priority.GetValueOrDefault(player.Id)??[];
                var cases=grid.Items.Where(i=>i.Contents!=null && StashCases.Accepts(i.Key,item) && !d.Locks.Contains(i.Id))
                    .OrderBy(i=>priority.Contains(i.Id)?priority.IndexOf(i.Id):int.MaxValue).ToArray();
                // Change only copies until all units fit. Nested stacks precede empty case cells.
                incoming=Stack(grid.Items,incoming,d);
                foreach(var shell in cases)
                {
                    if(incoming.Qty==0)break;
                    var contents=shell.Contents!.ToList();
                    var rest=Stack(contents,incoming,d);
                    if(rest.Qty==incoming.Qty)continue;
                    grid.Items[grid.Items.IndexOf(shell)]=shell with {Contents=contents};
                    incoming=rest;
                }
                foreach(var original in cases)
                {
                    if(incoming.Qty==0)break;
                    var shell=grid.Items.First(i=>i.Id==original.Id);
                    var pattern=StashCases.For(shell.Key)!;
                    var inside=new Backpack{Width=pattern.Width,StorageRows=pattern.Height,Items=[..shell.Contents!]};
                    if(inside.Locate(incoming) is not {} position)continue;
                    inside.Items.Add(position);
                    grid.Items[grid.Items.IndexOf(shell)]=shell with {Contents=inside.Items};
                    incoming=incoming with {Qty=0};
                }
            }
        }
        if(incoming.Qty>0 && (preserveId || !shared))
        {
            if(incoming.Qty>incoming.Type.Cap || grid.Items.Any(i=>i.Id==incoming.Id))return false;
            if(!preserveId && !d.Locks.Contains(incoming.Id))incoming=Stack(grid.Items,incoming,d);
            if(incoming.Qty>0)
            {
                if(Place(grid,incoming) is not {} placed)return false;
                grid.Items.Add(placed);
            }
        }
        else if(incoming.Qty>0 && grid.Insert(incoming)!=incoming.Qty)return false;
        if(!FitsOutputs(locker,player,grid,shared))return false;
        target.Clear();
        target.AddRange(grid.Items);
        return true;
    }

    static Find Stack(List<Find> items,Find incoming,UI05Storage data)
    {
        for(int i=0;i<items.Count && incoming.Qty>0 && incoming.Type.Cap>1;i++)
        {
            var other=items[i];
            if(!other.StacksWith(incoming) || data.Locks.Contains(other.Id))continue;
            int n=Math.Min(other.Type.Cap-other.Qty,incoming.Qty);
            if(n<=0)continue;
            items[i]=other with {Qty=other.Qty+n};
            incoming=incoming with {Qty=incoming.Qty-n};
        }
        return incoming;
    }

    static Find? Place(Backpack grid,Find item)
    {
        foreach(var area in grid.Reserves.Where(r=>r.Matches(item)))
            foreach(bool turned in new[]{false,true})
            {
                var candidate=item with {Turned=turned};
                for(int y=area.Row;y<=area.Row+area.Height-candidate.Height;y++)
                for(int x=area.Col;x<=area.Col+area.Width-candidate.Width;x++)
                {
                    var at=candidate with {Col=x,Row=y};
                    if(grid.Fits(at))return at;
                }
            }
        return grid.Locate(item);
    }

    internal static bool FitsOutputs(Locker locker,Player p,Backpack grid,bool shared)=>
        PreviewOutputs(locker,p,grid,shared)!=null;

    internal static Backpack? PreviewOutputs(Locker locker,Player p,Backpack grid,bool shared)
    {
        var copy=new Backpack{Width=10,StorageRows=grid.Height,Items=[..grid.Items],Reserves=grid.Reserves};
        int id=-100;
        foreach(var output in locker.Data05.Outputs.Values.Where(o=>o.Shared==shared && (shared || o.Owner==p.Id)))
            for(int i=0;i<output.Qty;i++)
                if(copy.Insert(new Find(id--,output.Key){CraftQuality=output.Quality})!=1)return null;
        return copy;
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
            locker.Data05.Sources.Remove(item.Id);
        }
        else
        {
            bool shared=command.Type=="expandWarehouse";
            int next=1+(shared?locker.WarehouseLevel:locker.StashLevels.GetValueOrDefault(player.Id));
            if(command.Id!=next || next>(shared?3:10))return "Ступень недоступна.";
            int price=shared?160000<<(next-1):100000*next;
            int metal=!shared && next>=3?next:0;
            if(metal>0 && !UI05Storage.Allowed(locker,player,4))return "Нет права производства.";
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

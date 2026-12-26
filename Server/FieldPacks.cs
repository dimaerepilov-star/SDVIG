namespace Sdvig;

// A free non-transferable daypack fills the slot when personal gear is removed.
// Saves that predate physical packs keep both the exact grid and its contents.
public static class FieldPacks
{
    public const int Basic=4;
    public static readonly Stock[] List=[
        new("bag16","Рабочий",2,2,Grams:CarryLoad.Pack(4),Shape:"ruck",Tint:"8E8265",PackWidth:4),
        new("bag20","Путник",2,2,Value:6,Grams:CarryLoad.Pack(5),Shape:"ruck",Tint:"718873",PackWidth:5),
        new("bag30","Экспедиция",2,3,Value:16,Grams:CarryLoad.Pack(6),Shape:"ruck",Tint:"708896",PackWidth:6)
    ];
    public static void Restore(World w)
    {
        if(w.Rules==null || w.Version>=16 || w.Locker==null)return;
        foreach(var p in w.Players.Values)
        {
            if(p.PackWidth is <4 or >6 || p.BagItem!=null)throw new InvalidDataException("Неверный размер рюкзака.");
            if(p.PackWidth!=Basic)p.BagItem=w.Locker.Create(List[p.PackWidth-4].Key) with {Source="Перенос"};
        }
    }

    // Do not collapse split stacks or rotate items unless the old grid no longer fits.
    static List<Find>? Layout(int width,List<Find> items)
    {
        var next=new Backpack{Width=width,Items=items};
        if(items.All(i=>next.Fits(i,i.Id)))return items;
        int height=next.Height;
        if(next.Used>width*height)return null;

        // The only shrinking grids are 4x4 and 5x4. First-fit can reject three
        // 2x3 items in 5x4 even though rotating the last two makes them fit.
        // Try the largest first. The occupied area determines the index, so
        // equivalent arrangements share one failed-state entry.
        var order=items.OrderByDescending(i=>i.Width*i.Height).ToArray();
        var failed=new HashSet<uint>();
        bool Place(int index,uint used)
        {
            if(index==order.Length)return true;
            if(!failed.Add(used))return false;
            var item=order[index];
            for(int turn=0;turn<(item.Width==item.Height?1:2);turn++)
            {
                int w=turn==0?item.Width:item.Height,h=turn==0?item.Height:item.Width;
                if(w>width || h>height)continue;
                uint shape=0;
                for(int row=0;row<h;row++)shape|=((1u<<w)-1)<<(row*width);
                for(int y=0;y<=height-h;y++)
                for(int x=0;x<=width-w;x++)
                {
                    uint bits=shape<<(y*width+x);
                    if((used&bits)!=0 || !Place(index+1,used|bits))continue;
                    order[index]=item with {Col=x,Row=y,Turned=turn==0?item.Turned:!item.Turned};
                    return true;
                }
            }
            return false;
        }
        return Place(0,0)?[..order]:null;
    }
    public static string? Change(Player p,List<Find> shelf,Find? incoming)
    {
        int width=incoming?.Type.PackWidth??Basic;
        if(p.Grid!=null || width is <4 or >6 || incoming==null && p.BagItem==null ||
           incoming!=null && (incoming.Contents is {Count:>0} || incoming.Issued || incoming.Owner!=0 || !shelf.Contains(incoming)))
            return "Выбери рюкзак в хранилище.";
        var next=Layout(width,p.Prepared);
        if(next==null)return "Вещи не помещаются. Сначала разгрузи рюкзак.";
        if(incoming!=null)shelf.Remove(incoming);
        // Swapping from the team's stock never hands a personal item to the group.
        // An explicit removal can still return it to the selected shelf.
        if(p.BagItem!=null)Locker.Deposit(incoming==null?shelf:p.Stash,p.BagItem);
        p.Prepared=next;
        p.BagItem=incoming;p.PackWidth=width;
        return null;
    }

    public static void Lose(Player p,List<Find> lost)
    {
        if(p.BagItem==null)return;
        lost.Add(p.BagItem);
        p.BagItem=null;p.PackWidth=Basic;
        // A protected item may have occupied a cell outside the new grid.
        p.Prepared=Layout(Basic,p.Prepared)??throw new InvalidDataException("Не удалось вернуть вещь из гермочехла.");
    }
}

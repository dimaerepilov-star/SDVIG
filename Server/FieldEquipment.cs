namespace Sdvig;

public static partial class Salvage
{
    static bool BodyArmor(Find item)=>item.Key=="vest" || item.Type.Cut is >=1 and <=3;
    static bool Wearable(Find item)=>item.Assembly || BodyArmor(item) || item.Type.Cut>=4;
    // Found gear stays a find when moved between bag and slots. Brought is
    // insurance for a bag item, so it cannot identify where equipment came from.
    internal static Find FromField(Find item)=>item.Owner==0 && !item.Issued && Wearable(item)
        ?item with {FieldFind=true}:item;
    static bool ReadySlot(int slot)=>slot is 1 or 2;
    static Find? InSlot(Player p,int slot)=>slot==p.ActiveSlot?
        (p.Zone>0 && p.Trophy!=null?p.Trophy with {Loaded=p.Ammo}:p.Trophy):p.Standby;

    // There is always a non-transferable baseline, never a third inventory item.
    // Save its state as well so switching away cannot refill it.
    static void Hold(Player p,Find? gear)
    {
        if(p.Zone>0 && p.Trophy==null)p.LoanRounds=p.Ammo;
        p.Trophy=gear;
        p.Gear=gear?.Parts??LoadoutDraft.Free();
        p.PersonalKit=gear==null?null:LoadoutDraft.Free();
        p.Stats=Armory.Describe(p.Gear,true);
        if(p.Zone<=0)return;
        p.Energy=Simulation.Cost*Math.Clamp(gear?.Loaded??p.LoanRounds,0,p.MaxAmmo);
        p.Reload=0;
        p.Tap=false;
        p.Cooldown=Math.Max(.22,p.Cooldown);
    }

    static string? SelectSlot(Player p,int slot)
    {
        if(!ReadySlot(slot) || p.ActiveSlot==slot)return "Этот слот уже выбран.";
        if(p.Standby==null && !p.StandbyLoan)return "Слот пуст.";
        var held=InSlot(p,p.ActiveSlot);
        Hold(p,p.Standby);
        p.Standby=held;p.StandbyLoan=held==null;
        p.ActiveSlot=slot;
        return null;
    }

    static void SetSlot(Player p,int slot,Find? next)
    {
        if(slot!=p.ActiveSlot)
        {
            p.Standby=next;p.StandbyLoan=false;
            return;
        }
        if(next==null && (p.Standby!=null || p.StandbyLoan))
        {
            next=p.Standby;p.Standby=null;p.StandbyLoan=false;
            p.ActiveSlot=3-slot;
        }
        Hold(p,next);
    }

    static string? RackSlot(World w,Player p,List<Find> stash,Find? item,int slot)
    {
        if(slot==-1)slot=p.ActiveSlot;
        if(!ReadySlot(slot))return Missing;
        if(item!=null && Armory.Validate(item.Parts!,w.Research) is {} issue)return issue;
        var old=InSlot(p,slot);
        if(item==null && old==null)return Missing;
        if(item!=null)stash.Remove(item);
        if(old!=null)Locker.Deposit(stash,old);
        SetSlot(p,slot,item);
        return null;
    }

    static string? FieldWear(World w,Player p,Cache? bin,Find? inside,Find? outside,string verb,Transfer a)
    {
        var bag=p.Grid!;
        if(verb=="switchSlot")return SelectSlot(p,a.Slot);
        Find? next=null;
        if(verb=="wear")
        {
            next=inside??outside;
            if(next==null)return Missing;
            if(next.Owner!=0 || next.Issued)return Sealed;
            if(next.Id==bag.Secured)return "Сначала вынь вещь из чехла.";
            if(next.Assembly)
            {
                if(next.Parts==null)return Missing;
                if(Armory.Validate(next.Parts,w.Research) is {} issue)return issue;
            }
            else if(!Wearable(next))return "Это снаряжение меняется на базе.";
        }

        bool tool=verb=="returnGear" || next?.Assembly==true;
        bool head=verb=="returnHelmet" || next?.Type.Cut>=4;
        int slot=a.Slot==-1?p.ActiveSlot:a.Slot;
        if(tool && !ReadySlot(slot))return Missing;
        var old=tool?InSlot(p,slot):head?p.Helmet:p.VestItem;
        if(old==null && next==null)return Missing;

        // Test the final shape before touching either inventory. An item in the
        // bag releases its cells first; a searched container does not.
        Find? packed=null;
        if(old!=null)
        {
            var trial=new Backpack{Width=bag.Width,Items=bag.Items.Where(i=>i!=inside).ToList()};
            var put=old.Loose() with {Brought=w.Rules!.KeepGear && !old.FieldFind,FieldFind=old.FieldFind};
            packed=trial.Locate(put);
            if(packed==null)return "Освободи место в рюкзаке для снятой вещи.";
        }
        if(next!=null)
        {
            if(inside!=null)bag.Items.Remove(inside);
            else
            {
                bin!.Items.Remove(next);
                if(bin.Discovered>0)bin.Discovered--;
                bin.Revision++;
            }
            next=next.Loose() with {FieldFind=outside!=null || next.FieldFind};
        }
        if(packed!=null)bag.Items.Add(packed);
        if(tool)SetSlot(p,slot,next);
        else if(head)p.Helmet=next;
        else {p.VestItem=next;p.Shield=p.MaxShield;}
        return null;
    }
}

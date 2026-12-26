namespace Sdvig;

// The caller validates the actor's current state and reach. Both controllers
// commit under the world lock. A command mutates one source revision at most.
public static class ActorActions
{
    public const double WalkSpeed=4.2;
    public static double Stride(double pace,double throttle=1,bool sprint=false)=>
        pace*(sprint?1.55:1)*Math.Clamp(throttle,0,1)*Simulation.Step;
    public static double LegMobility(int left,int right)=>Math.Min(left,right) switch {0=>.56,<55=>.82,_=>1};

    public static bool Use(Backpack bag,string key,int id)
    {
        if(id<=0 || !bag.Contains(key,id))return false;
        bag.Consume(key,id:id);
        return true;
    }

    public enum Pickup { Taken, Missing, Unsearched, DuplicateParcel, Full }

    public static bool DropOne(Backpack bag,Cache destination,int id)
    {
        var item=bag.Items.Find(i=>i.Id==id);
        if(item==null || item.Owner!=0 || item.Issued || bag.Secured==id || item.Key=="parcel" ||
           destination.Kind is "lost" or "airdrop" or "loose" || destination.Items.Count>=48 ||
           destination.Items.Any(i=>i.Id==id))return false;
        bag.Items.Remove(item);
        destination.Items.Insert(destination.Visible,item.Loose());
        if(destination.Kind!="left")destination.Discovered++;
        destination.Revision++;
        return true;
    }

    public static Pickup Take(Backpack bag,Cache source,int revision,int? itemId,bool hasParcel,bool campaign,Transfer? destination=null)
    {
        if(source.Revision!=revision)return Pickup.Missing;
        if(!itemId.HasValue && source.Hidden>0)return Pickup.Unsearched;
        bool found=false,moved=false;
        for(int i=0;i<source.Visible && i<source.Items.Count;i++)
        {
            var next=source.Items[i];
            if(itemId.HasValue && next.Id!=itemId.Value)continue;
            found=true;
            if(next.Key=="parcel" && (hasParcel || bag.Total("parcel")!=0))
            {
                if(itemId.HasValue)return Pickup.DuplicateParcel;
                continue;
            }
            int qty=bag.Insert(campaign?Salvage.FromField(next):next,destination);
            if(qty==0)continue;
            moved=true;
            if(qty==next.Qty)
            {
                if(source.Discovered>0)source.Discovered--;
                source.Items.RemoveAt(i--);
            }
            else source.Items[i]=next with {Qty=next.Qty-qty};
            if(itemId.HasValue)break;
        }
        if(!moved)return !found && itemId.HasValue?Pickup.Missing:Pickup.Full;
        source.Revision++;
        return Pickup.Taken;
    }
}

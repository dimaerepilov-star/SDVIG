namespace Sdvig;

// Preserve the identity of a loose piece while it is inside another inventory item.
// Factory-fitted entries receive their first number only when they become separate items.
public record StoredPart(int Id,string Key,int Integrity,int Ceiling);
public static class Components
{
    public static bool Dedicated(int slot)=>slot is 1 or 2 or 4;
    // Legacy loose parts have no stamp until their first installation.
    public static bool Matches(Part[] design,Find part)=>
        (part.Platform==null || part.Platform==design[0].Kind) &&
        (part.Type.Slot!=4 || FieldSupply.Fits(design,part));

    public static bool ValidStamp(string key,string model)=>
        CampaignRules.Catalog.TryGetValue(model,out var platform) && platform.Slot==0 &&
        CampaignRules.Catalog.TryGetValue(key,out var module) && Dedicated(module.Slot) &&
        (module.Fits==null || module.Fits.Contains(model));

    public static Find FinishTrip(Locker locker,Find item,bool failed)
    {
        if(!item.Assembly)return item;
        int trip=item.Trips+1;
        int loss=failed?4:1;
        int condition=Math.Max(1,item.Integrity-loss);
        var records=new List<StoredPart>();
        foreach(var part in item.Parts!)
        {
            if(part.Id is 0 or 8)continue;
            var old=item.Stored?.FirstOrDefault(i=>i.Key==part.Kind)??
                new StoredPart(locker.Next++,part.Kind,item.Integrity,item.Ceiling);
            int fade=(trip+part.Id)%3==0?loss+1:loss-1;
            records.Add(old with {Integrity=Math.Max(0,old.Integrity-fade)});
        }
        return item with {Trips=trip,Integrity=Math.Min(item.Integrity,condition),Stored=records.ToArray()};
    }

    public static int ServiceCost(Find item)
    {
        int charge=(item.Ceiling-item.Integrity)*(item.Assembly?1200:240);
        if(item.Stored!=null)foreach(var part in item.Stored)charge+=(part.Ceiling-part.Integrity)*80;
        return charge>0?(charge+999)/1000*1000:0;
    }

    public static StoredPart[]? Capture(IEnumerable<Find> items)
    {
        var data=new List<StoredPart>();
        foreach(var i in items)
        {
            data.Add(new(i.Id,i.Key,i.Integrity,i.Ceiling));
            if(i.Stored!=null)data.AddRange(i.Stored);
        }
        return data.Count==0?null:data.ToArray();
    }
    public static StoredPart[]? Update(Find item,Part[] remove,IEnumerable<Find>? add=null)
    {
        var data=(item.Stored??[]).Where(k=>!remove.Any(p=>p.Kind==k.Key)).ToList();
        if(add!=null && Capture(add) is {} incoming)data.AddRange(incoming);
        return data.Count==0?null:data.ToArray();
    }
    public static Find Separate(Find item,Part[] group,int next)
    {
        var key=group[0].Kind;
        var previous=item.Stored?.FirstOrDefault(e=>e.Key==key);
        var children=item.Stored?.Where(k=>group.Skip(1).Any(p=>p.Kind==k.Key)).ToArray();
        return new Find(previous?.Id??next,key,Parts:group.Length==1?null:group,
            Loaded:group[0].Id==4?item.Loaded:-1,Integrity:previous?.Integrity??item.Integrity,
            Ceiling:previous?.Ceiling??item.Ceiling,Brought:item.Brought,Stored:children?.Length>0?children:null)
            {Platform=Dedicated(group[0].Id)?item.Key:null,
             Special=group[0].Id==4?item.Special:0,Feed=group[0].Id==4 && item.Loaded>0?GameCatalog.Family(item.Parts!):null};
    }
    public static void Store(Locker ledger,List<Find> stash,Find item,Part[] group)
    {
        var loose=Separate(item,group,ledger.Next);
        if(loose.Id==ledger.Next)ledger.Next++;
        Locker.Deposit(stash,loose);
    }
}

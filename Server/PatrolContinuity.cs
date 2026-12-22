using System.Text.Json.Serialization;

namespace Sdvig;

// The roster belongs to the first home patrol, not to the disposable district loot.
public sealed partial class Patrol
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PatrolHistory? History {get;set;}
    [JsonIgnore] bool? observed;

    internal void Track(Sector map,bool visible)
    {
        if(map.Region!=1 || Id!=1 || observed==visible)return;
        History??=new();
        foreach(var t in map.Targets)
            if(t.Rival is {Team:1} r && r.PersistentId==Guid.Empty)r.PersistentId=Guid.NewGuid();
        observed=visible;
        Record(map,visible?"observed":"background");
    }

    internal void Record(Sector map,string kind,int actor=0,PatrolTransfer? transfer=null)
    {
        if(History==null)return;
        var members=map.Targets.Where(t=>t.Rival?.Team==Id).Select(t=>{
            var r=t.Rival!;
            return new PatrolMemberState(r.PersistentId,t.Id,t.Hp,t.X,t.Z,r.Suspect,r.Heard,r.ReportUntil,
                r.Memory,r.Focus,r.Morale,r.Surrendered,t.HeldWeapon?.Id,r.Account?.Pack?.Id,r.Account?.Rubles,
                r.Ammo,r.Special,t.HeldWeapon?.Integrity,r.Supplies?.Items.Select(i=>new PatrolStack(i.Id,i.Key,i.Qty)).ToArray());
        }).ToArray();
        var run=Errand;
        if(run!=null && run.RunId==Guid.Empty)run.RunId=Guid.NewGuid();
        var entry=new PatrolEvent(++History.Sequence,map.Generation,map.Time,kind,actor,run?.RunId,
            run?.Carrier,run?.Box,run?.Item,run?.Bag.Items.FirstOrDefault()?.Qty,members,transfer);
        if(History.Events.Count>=64)History.Events.RemoveAt(0);
        History.Events.Add(entry);
        map.PatrolTrace?.Event(map,"continuity",actor,new {History.GroupId,entry});
    }

    internal static void RestoreHome(Sector prior,Sector fresh)
    {
        if(prior.Region!=1 || prior.Patrols is not {Count:>0} || fresh.Patrols is not {Count:>0})return;
        var team=prior.Patrols[0];
        // RegionLayout uses the same seed. Only replace the generated placeholders
        // after stocking so the surviving actors never receive another outfit.
        foreach(var member in prior.Targets.Where(t=>t.Rival?.Team==team.Id))
        {
            int index=fresh.Targets.FindIndex(t=>t.Id==member.Id && t.Rival?.Team==team.Id);
            if(index<0)throw new InvalidDataException("Missing home patrol slot");
            member.Rival!.SurrenderCache=0;
            // Speech sequence numbers belong to a scene generation. Retain the
            // benefactor and history, but do not replay a gesture in the new scene.
            member.Rival.Event=0;
            member.Rival.Reaction="";
            member.Rival.Gesture=0;
            fresh.Targets[index]=member;
        }
        fresh.Patrols[0]=team;
        fresh.Time=prior.Time;
        team.observed=null;
        team.Record(fresh,"refresh");
    }
}

public sealed class PatrolHistory
{
    public Guid GroupId {get;set;}=Guid.NewGuid();
    public long Sequence {get;set;}
    public List<PatrolEvent> Events {get;set;}=[];
}

public sealed record PatrolEvent(long Sequence,int Generation,double Time,string Kind,int Actor,Guid? RunId,
    int? Carrier,int? Box,int? Item,int? Quantity,PatrolMemberState[] Members,PatrolTransfer? Transfer=null);

public sealed record PatrolTransfer(int Item,int? Previous,int Price,int Remaining);
public sealed record PatrolStack(int Id,string Key,int Qty);

public sealed record PatrolMemberState(Guid Id,int Target,int Hp,double X,double Z,int Suspect,int Heard,
    double ReportUntil,double Memory,int Focus,double Morale,bool Surrendered,int? Weapon,int? Pack,int? Rubles,
    int Loaded,int Special,int? Integrity,PatrolStack[]? Supplies);

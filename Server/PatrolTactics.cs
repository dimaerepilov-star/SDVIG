using System.Text.Json.Serialization;

namespace Sdvig;

public sealed partial class Rival
{
    public int RadioChannel {get;set;}
    public int? HelpFrom {get;set;}
    public string HelpReply {get;set;}="";
    public Waypoint HelpPoint {get;set;}
    public double HelpUntil {get;set;}
    public double NextCall {get;set;}
    public Dictionary<int,PatrolEvidence> Contacts {get;set;}=[];
    [JsonIgnore] public int Enemies=>Contacts.Count;
    public Dictionary<Guid,int> SharedRuns {get;set;}=[];
    [JsonInclude] internal int uncertainContact;
    [JsonInclude] public double ClarifyAt {get;private set;}
    [JsonIgnore] public int EstimatedEnemies=>ClarifyAt>0 && Enemies>1?Enemies-1:Enemies;
    [JsonIgnore] public string Intent {get;private set;}="independent";
    [JsonIgnore] public string Role {get;private set;}="independent";
    [JsonIgnore] public string OrderReply {get;private set;}="independent";
    [JsonIgnore] public string PlanReason {get;private set;}="";
    [JsonIgnore] public string ReturnReason {get;private set;}="";
    [JsonIgnore] public double ReservedUntil {get;private set;}
    double delayUntil,blockedUntil;
    int? orderedBy;
    Waypoint planThreat;
    [JsonInclude] internal bool interruptedMission;
    [JsonInclude] internal double retryMissionAt;

    bool RadioReady=>RadioChannel>0 && Supplies?.Items.Any(i=>i.Key=="radio" && i.Id>0 &&
        i.Owner==0 && i.Qty==1 && i.Integrity>0)==true;

    public static string Link(Sector map,Target sender,Target receiver,double volume=22)
    {
        double dx=receiver.X-sender.X,dy=receiver.Y-sender.Y,dz=receiver.Z-sender.Z;
        double d=dx*dx+dy*dy+dz*dz;
        if(volume>0 && d<=volume*volume && Physics.Wall(map,sender.X,sender.Y,sender.Z,dx,dy,dz,1)>=.999)return "voice";
        if(d<=125*125 && sender.Rival is {} a && receiver.Rival is {} b && a.Team==b.Team &&
            a.RadioChannel==b.RadioChannel && a.RadioReady && b.RadioReady)return "radio";
        return "";
    }

    public void RequestHelp(Sector map,Target self)
    {
        if(self.Rival!=this || !map.Targets.Contains(self) || Team<=0 || self.Hp<=0 ||
            self.Condition?.Unconscious==true || Surrendered || NextCall>map.Time)return;
        NextCall=map.Time+6;
        Say(map,"help");
        foreach(var mate in map.Targets)
        {
            if(mate==self || mate.Hp<=0 || mate.Condition?.Unconscious==true ||
                mate.Rival is not {Surrendered:false} peer || peer.Team!=Team || peer.HelpUntil>map.Time)continue;
            var channel=Link(map,self,mate);
            if(channel=="")continue;
            var bond=peer.Bonds.GetValueOrDefault(PersistentId);
            var duty=map.Patrols?[Team-1].Errand?.Carrier==mate.Id?.3:0;
            var willingness=peer.Morale+peer.Traits.Empathy+bond*.5+peer.Traits.Attachment*.3-
                peer.Stress*.6-peer.Traits.Selfishness-duty-(peer.Focus!=0?.55:0);
            if(peer.Startle>map.Time || peer.Calm>map.Time || peer.WeaponLost)continue;
            peer.HelpFrom=self.Id;
            peer.HelpPoint=Waypoint.At(self);
            peer.HelpUntil=map.Time+5;
            peer.HelpReply=willingness>=.42?"assist":"refuse";
            peer.Say(map,peer.HelpReply);
            map.PatrolTrace?.Event(map,"help",mate.Id,new {source=self.Id,channel,peer.HelpReply,peer.HelpUntil,
                willingness,report=Evidence?.Until>map.Time?Evidence:null});
        }
    }

    void TrackContact(PatrolEvidence report,double? relayedAt=null)
    {
        if(report.Subject<=0 || report.Kind!="sight")return;
        if(relayedAt==null && report.Subject==uncertainContact)ClarifyAt=0;
        if(Contacts.TryGetValue(report.Subject,out var old) && old.Observed>=report.Observed)return;
        if(relayedAt.HasValue && Experience<.25 && old==null && Contacts.Count>0)
        {uncertainContact=report.Subject;ClarifyAt=relayedAt.Value+.6;}
        Contacts[report.Subject]=report;
    }

    void ClearOrder(Target actor,string reason)
    {
        CancelFlank(actor);
        orderedBy=null;
        Intent=Role=OrderReply="independent";
        PlanReason=reason;
        ReservedUntil=0;
        coverRoute=false;
    }

    bool SlotFree(Sector map,Target actor,Waypoint point)
    {
        foreach(var other in map.Targets)
        {
            if(other==actor || other.Hp<=0 || other.Rival is not {} mind)continue;
            if(Waypoint.At(other).Distance(point)<.8 || mind.ReservedUntil>map.Time &&
                !mind.Surrendered && other.Condition?.Unconscious!=true && mind.Goal.Distance(point)<1.5)return false;
        }
        return true;
    }

    static bool Ready(Sector map,Target member)=>member.Hp>=member.MaxHp*.5 &&
        member.Condition?.Unconscious!=true && member.Rival is {Surrendered:false,WeaponLost:false} r &&
        r.Ammo!=0 && r.Morale>=.42 && r.FreezeUntil<=map.Time && r.Startle<=map.Time && r.Calm<=map.Time && r.Reload<=0 &&
        r.AidTarget==null && r.blockedUntil<=map.Time;

    int PlanSlots(Sector map,Patrol team,Target leader,int opponent,out Target[] volunteers,out bool willing)
    {
        var command=leader.Rival!;
        var options=map.Targets.Where(t=>t!=leader && t.Rival?.Team==Team && Ready(map,t) &&
            (t.Rival.Focus==opponent || t.Rival.Contacts.ContainsKey(opponent)) &&
            Link(map,leader,t)!="").OrderByDescending(t=>t.Rival!.Experience+t.Rival.Traits.Courage+
                t.Rival.Traits.Risk+t.Rival.TrustIn(leader)+t.Hp/(double)t.MaxHp-
                (team.Errand?.Carrier==t.Id?1:0)).ThenBy(t=>t.Id).ToArray();
        int enemies=Math.Max(1,command.EstimatedEnemies);
        willing=command.Traits.Risk+command.Traits.Courage+command.Morale>=1.35;
        volunteers=options.Where(t=>t.Rival!.TrustIn(leader)>=.4 &&
            t.Rival.Traits.Risk+t.Rival.Traits.Courage+t.Rival.Morale>=1.35).ToArray();
        return willing?Math.Clamp(volunteers.Length+1-enemies,0,2):0;
    }

    // An actor may freeze after its commander has already acted this tick.
    // Revoke only orders that can no longer be filled by the remaining volunteers.
    void NotifyFreeze(Sector map,Target actor,Patrol team)
    {
        if(team.Commander is not int commander)return;
        var leader=map.Targets.Find(t=>t.Id==commander);
        if(leader==null || actor!=leader && Link(map,actor,leader)=="")return;
        int slots=actor==leader?0:PlanSlots(map,team,leader,leader.Rival!.Focus,out _,out _);
        foreach(var member in map.Targets)
        {
            if(member==actor || member.Rival is not {} mind || mind.Team!=Team ||
                mind.orderedBy!=commander || Link(map,leader,member)=="")continue;
            if(actor==leader || slots<2 && mind.Role=="right" || slots==0 && mind.Role=="left")
                mind.ClearOrder(member,"frozenSupport");
            else
            {
                mind.Intent=slots==2?"encircle":slots==1?"flank":"hold";
                mind.PlanReason="frozenSupport";
            }
        }
    }

    int Together(Target leader)=>SharedRuns.GetValueOrDefault(leader.Rival!.PersistentId);

    double TrustIn(Target leader)=>Traits.Trust+.15*(Traits.Discipline-.5)+
        .3*Bonds.GetValueOrDefault(leader.Rival!.PersistentId)+Math.Min(.18,.03*Together(leader));

    // Every order needs a live channel to the commander. Only confirmed observations
    // and currently reachable volunteers contribute to the strength estimate.
    bool Maneuver(Sector map,Target actor,Patrol team,Target? leader,Player contact,IEnumerable<Player> players)
    {
        interruptedMission=true;
        ReturnReason="";
        if(leader==null || !Ready(map,leader) || !Ready(map,actor) ||
            leader!=actor && (leader.Rival!.Focus!=contact.Id || Link(map,leader,actor)==""))
        {
            ClearOrder(actor,leader==null?"noCommand":!Ready(map,actor)?"unready":"supportLost");
            return false;
        }
        var command=leader.Rival!;
        var target=new Waypoint(contact.X,contact.Z);
        double range=Waypoint.At(leader).Distance(target);
        if(range<4 || command.Losses.Count>=2 && command.Morale<.55)
        {ClearOrder(actor,range<4?"close":"disband");return false;}
        int slots=PlanSlots(map,team,leader,contact.Id,out var volunteers,out bool willing);
        Intent=slots==2?"encircle":slots==1?"flank":"hold";
        int index=Array.IndexOf(volunteers,actor);
        double trust=TrustIn(leader);
        string reply=actor==leader?"accept":trust<.2?"refuse":trust<.4?"object":
            index<0?"refuse":"accept";
        string role=index>=0 && index<slots?(index==0?"left":"right"):"hold";
        bool revised=orderedBy!=leader.Id || Role!=role || planThreat.Distance(target)>1.5;
        if(revised)
        {
            CancelFlank(actor);
            delayUntil=map.Time+Math.Max(0,.25-Experience-.04*Together(leader))*2;
            orderedBy=leader.Id;
            planThreat=target;
            if(reply!="accept")Say(map,reply);
        }
        Role=role;
        OrderReply=role!="hold" && map.Time<delayUntil?"delay":reply;
        PlanReason=reply!="accept"?"disagreement":!willing?"risk":slots==0?"strength":
            revised?"reassigned":"continue";
        if(role=="hold" || OrderReply=="delay")return false;
        double dx=(target.X-leader.X)/range,dz=(target.Z-leader.Z)/range;
        int side=role=="left"?-1:1;
        var goal=target.Offset(side*5*dz-2*dx,-side*5*dx-2*dz);
        if(!SlotFree(map,actor,goal) || !Reachable(map,actor,goal,out _))
        {
            blockedUntil=map.Time+2;
            ClearOrder(actor,"routeBlocked");
            return false;
        }
        Goal=goal;Flanking=true;coverRoute=false;ReservedUntil=map.Time+.5;
        if(Waypoint.At(actor).Distance(goal)<=.35){PlanReason="arrived";return false;}
        double yaw=Yaw;
        if(!Walk(map,actor,players,goal,2.38,.35))
        {
            blockedUntil=map.Time+.8;
            ClearOrder(actor,"yield");
            return false;
        }
        Yaw=yaw;
        Face(contact.X-actor.X,contact.Z-actor.Z);
        Mode="shift";Wind=0;
        return true;
    }

    bool ReviewReturn(Sector map,Target actor,Patrol team)
    {
        if(!interruptedMission)return true;
        if(Memory>0 || Focus>0)return false;
        if(map.Time<retryMissionAt)return false;
        interruptedMission=false;
        Way=-1;ForgetPath();
        ClearOrder(actor,"contactLost");
        var job=team.Errand;
        var goal=job?.Destination??team.Stops[team.Index];
        ReturnReason=job!=null && !job.Returning && map.Caches?.Any(c=>c.Id==job.Box && c.Items.Any(i=>i.Id==job.Item))!=true?
            "missing":!Ready(map,actor)?"unready":!map.Paths.ForStance(Stance).PlanFromFloor(Waypoint.At(actor),Floor(actor),goal,[])?
            "blocked":"resume";
        map.PatrolTrace?.Event(map,"returnReview",actor.Id,new {ReturnReason,team.Commander,goal,item=job?.Item,
            ready=map.Targets.Count(t=>t.Rival?.Team==Team && Ready(map,t))});
        if(ReturnReason=="resume"){retryMissionAt=0;return true;}
        interruptedMission=true;
        retryMissionAt=map.Time+1;
        return false;
    }
}


using System.Text.Json.Serialization;

namespace Sdvig;

public sealed record PatrolEvidence(string Kind,int Source,double Observed,double Confidence,double Until,
    int Subject,double X,double Z);

public sealed partial class Rival
{
    public PatrolDecision Decision {get;set;}=new();
    public double? Preference {get;set;}
    [JsonInclude] public PatrolEvidence? Evidence {get;private set;}
    [JsonInclude] internal string SignalReason {get;set;}="";
    [JsonIgnore] public Action<PatrolDecisionTrace>? DecisionLog {get;set;}

    public double ConfidenceAt(double time)=>Evidence is {} e && e.Until>e.Observed
        ? e.Confidence*Math.Clamp((e.Until-time)/(e.Until-e.Observed),0,1):0;

    internal void Remember(Sector map,Target actor,string kind,int subject,Waypoint point,double confidence,double duration)
    {
        if(Heard!=0 || Evidence?.Kind!=kind || Evidence.Subject!=subject)SignalReason=kind;
        Evidence=new(kind,actor.Id,map.Time,confidence,map.Time+duration,subject,point.X,point.Z);
        TrackContact(Evidence);
        Heard=0;
        ReportUntil=kind=="gunshot"?Evidence.Until:0;
        Hesitate=0;
    }

    void Decide(World world,Sector map,Target actor,Patrol team,IEnumerable<Player> players,Player? contact,
        bool startled,Action<bool> tactic)
    {
        var patient=AidCandidate(map,actor,out string denied);
        bool urgent=startled || contact!=null;
        if(urgent){denied="danger";patient=null;}
        var goal=team.Errand is {} run ? (run.Returning?"return:":"fetch:")+run.Item : team.Task;
        double mission=team.Errand!=null?68:team.Task switch {"post"=>54,"supply"=>59,_=>45};
        double confidence=ConfidenceAt(map.Time);
        double danger=urgent?95:38+26*confidence;
        double aid=49+10*Morale-.1*(actor.MaxHp-actor.Hp);
        double bias=(Place==1?-.25:(Mood-1)*.25)+.2*(Traits.Aggression+Traits.Risk-Traits.Preservation-.5)
            +.15*(Traits.Selfishness-Traits.Empathy)+.1*(.5-Traits.Attachment);
        if(patient?.Rival is {} ally)bias-=.35*(Bonds.GetValueOrDefault(ally.PersistentId,.4)-.4);
        bool trace=map.PatrolTrace!=null || DecisionLog!=null;
        var state=trace?FormattableString.Invariant($"hp={actor.Hp}/{actor.MaxHp} morale={Morale:R} ammo={Ammo} reload={Reload:R} mode={Mode} stress={Stress:R} composure={Composure:R} experience={Experience:R} trauma={Trauma:R} resolve={Resolve:R} emotion={EmotionSignal} source={EmotionSource} traits={Traits}"):"";
        var evidence=trace && Evidence is {} e
            ? FormattableString.Invariant($"{e.Kind} source={e.Source} heard={Heard} observed={e.Observed:R} until={e.Until:R} confidence={confidence:R} subject={e.Subject} x={e.X:R} z={e.Z:R}")
            : "";
        var input=new PatrolInput(actor.Id.ToString(),map.Time,goal,state,evidence,SignalReason,
            mission,danger,aid,Preference??bias,contact?.Id.ToString()??Evidence?.Subject.ToString()??"0",
            patient?.Id.ToString()??"",urgent || Memory>0?"":"noThreat",denied,urgent?"directThreat":"");
        SignalReason="";
        void Release(string choice,string reason)
        {
            if(choice=="aid")StopAid(map,reason);
            if(choice=="danger"){CancelFlank(actor);coverRoute=false;ReservedUntil=0;}
            if(choice=="mission" && Assignment(map,actor) is {} helper)
            {helper.AidGuard=null;helper.AidPost=null;}
        }
        PatrolStep Execute(string choice,string target)
        {
            if(choice=="aid")
            {
                if(patient==null || target!=patient.Id.ToString() || !AidMate(world,map,actor,players,patient))
                    return new("aidUnavailable","failure");
                return AidTarget.HasValue?new(Mode,"running"):new("treated","success");
            }
            int before=Shots;
            tactic(choice=="danger");
            return new(Shots>before?"shot":Mode,"running");
        }
        void Log(PatrolDecisionTrace entry)
        {
            map.PatrolTrace?.Event(map,"decision",actor.Id,entry);
            map.PatrolTrace?.Event(map,"tactics",actor.Id,new {Enemies,EstimatedEnemies,ClarifyAt,Intent,Role,OrderReply,PlanReason,ReturnReason,
                team.Commander,Goal,ReservedUntil,actor.X,actor.Z,Mode,HelpFrom,HelpReply,CarryTarget,
                contacts=Contacts.Values,route=path.Skip(cursor).Take(4).ToArray(),Stance,Shots});
            DecisionLog?.Invoke(entry);
        }
        Decision.Tick(input,Release,Execute,trace?Log:null);
    }
}

namespace Sdvig;

// Only facts available to this actor. Empty Denied means the branch is legal.
public sealed record PatrolInput(string Actor,double Time,string Goal,string State,string Evidence,string Signal,
    double Mission,double Danger,double Aid,double Preference,string DangerTarget,string AidTarget,
    string DangerDenied,string AidDenied,string MissionDenied="");

public readonly record struct PatrolOption(string Action,string Target,string Denied,double Base,double Preference,double Inertia)
{
    public double Score=>Base+Preference+Inertia;
}

public readonly record struct PatrolStep(string Node,string Result);
public sealed record PatrolDecisionTrace(PatrolInput Input,string Reason,PatrolOption[] Options,
    string Previous,string Exit,string Choice,string Target,double Started,double NextReview,string Node,string Result);

public sealed class PatrolDecision
{
    public double Period {get;set;}=.5;
    public double NextReview {get;set;}
    public double Started {get;set;}
    public string Choice {get;set;}="";
    public string Target {get;set;}="";
    public string Node {get;set;}="";
    public string Result {get;set;}="";

    public void Cancel(string reason,Action<string,string> release)
    {
        if(Result!="running")return;
        release(Choice,reason);
        Result="interrupted";
        Node=reason;
    }

    public string Tick(PatrolInput input,Action<string,string> release,Func<string,string,PatrolStep> execute,
        Action<PatrolDecisionTrace>? log=null)
    {
        var previous=Choice;
        bool running=Result=="running";
        bool Current(PatrolOption option)=>running && option.Action==Choice && option.Target==Target;
        var bias=12*Math.Clamp(input.Preference,-1,1);
        PatrolOption Option(string action,string target,string denied,double score,double preference)
        {
            var option=new PatrolOption(action,target,denied,score,preference,0);
            return denied=="" && Current(option)?option with {Inertia=5}:option;
        }
        var mission=Option("mission",input.Goal,input.MissionDenied,input.Mission,0);
        var danger=Option("danger",input.DangerTarget,input.DangerDenied,input.Danger,bias);
        var aid=Option("aid",input.AidTarget,input.AidDenied,input.Aid,-bias);
        var active=Choice switch {"mission"=>mission,"danger"=>danger,"aid"=>aid,_=>default};
        bool invalid=running && (!Current(active) || active.Denied!="");
        var reason=Choice==""?"initial":!running?"completed":invalid?"invalid":input.Signal!=""?"signal":
            input.Time>=NextReview?"periodic":"continue";
        string exit="";
        if(reason!="continue")
        {
            // Stable tie order: incumbent first, then mission, danger, aid.
            PatrolOption? best=null;
            void Consider(PatrolOption candidate)
            {
                if(candidate.Denied!="")return;
                if(best is not {} old || candidate.Score>old.Score ||
                    candidate.Score==old.Score && Current(candidate))best=candidate;
            }
            Consider(mission);
            Consider(danger);
            Consider(aid);
            NextReview=input.Time+Period;
            if(best is not {} winner || !Current(winner))
            {
                if(running)
                {
                    bool threatened=input.Signal is "nearMiss" or "hurt" or "sight" ||
                        previous=="aid" && input.AidDenied=="allyUnderThreat";
                    exit=invalid && !threatened?"failure":"interrupted";
                    release(previous,exit);
                }
                Choice=best?.Action??"";
                Target=best?.Target??"";
                Started=input.Time;
            }
        }

        // Guarded selector. The selected sequence advances one world step even
        // between reviews. A terminal step never falls through to another effect.
        var step=Choice switch
        {
            "mission" when mission.Denied=="" && Target==mission.Target=>execute("mission",Target),
            "danger" when danger.Denied=="" && Target==danger.Target=>execute("danger",Target),
            "aid" when aid.Denied=="" && Target==aid.Target=>execute("aid",Target),
            _=>new PatrolStep("unavailable","failure")
        };
        Node=step.Node;
        Result=step.Result;
        if(Choice!="" && Result!="running")release(Choice,Result);
        log?.Invoke(new(input,reason,[mission,danger,aid],previous,exit,Choice,Target,Started,NextReview,Node,Result));
        return Choice;
    }
}

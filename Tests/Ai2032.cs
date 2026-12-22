using Sdvig;
using System.Numerics;
using System.Reflection;
using System.Text.Json;

internal static partial class Ai2032
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new InvalidDataException(reason);
    }

    static void Log(object data)=>Console.WriteLine(JsonSerializer.Serialize(data));

    public static void Run(string[] selected)
    {
        Dictionary<string,Action> cases=new(){
            ["2806"]=Traits,["2807"]=Pressure,["2808"]=Loss,["2804"]=History,
            ["2902"]=Contact,["2903"]=Cover,["2904"]=Help,["2905"]=Reports,
            ["2914"]=Maneuver,["2915"]=Replan,["2916"]=Orders,["2917"]=Resume,
            ["3008"]=Aid,["3009"]=Weapons,["3010"]=Background};
        if(selected.Except(cases.Keys).Any())throw new ArgumentException("Unknown AC");
        List<string> failed=[];
        foreach(var (id,test) in cases)
        {
            if(selected.Length>0 && !selected.Contains(id))continue;
            Console.WriteLine($"BEGIN AC-{id} at 30 Hz");
            try {test();Console.WriteLine($"PASS AC-{id}");}
            catch(Exception ex){failed.Add(id);Console.WriteLine($"FAIL AC-{id} {ex}");}
        }
        if(failed.Count>0)throw new InvalidDataException(string.Join(",",failed));
    }

    sealed class Scene
    {
        public readonly World W=World.New();
        public readonly Sector M;
        public readonly Player P;
        public Target A=>M.Targets[0];
        public Target B=>M.Targets[1];
        public Target C=>M.Targets[2];
        public Rival R=>B.Rival!;
        public Patrol Team=>M.Patrols![0];
        public int Tick;
        public Scene(int count=3)
        {
            W.Locker=new();W.Rules=new(2);
            M=W.Maps[2]=new Sector{Id=2,Seed=8867,Time=2,Width=54,Depth=54,Required=1,
                StartX=42,StartZ=42,Targets=[],
                Patrols=[new Patrol{Id=1,Task="supply",Count=count,Until=300,Stops=[new(16,16),new(16,10)]}]};
            for(int i=0;i<count;i++)
            {
                var t=Target.At(i+1,"drone",16+(i==0?0:i%2==1?-2:2),16,100);
                M.Targets.Add(t);
                var r=t.Rival!;
                r.Team=1;r.Place=i;r.Traits=new();r.Experience=r.Composure=.5;r.PsychSeed=123456789;
                r.PersistentId=new Guid(i+1,0,0,new byte[8]);
            }
            P=W.Connect("observer");W.Enter(P,M);P.X=42;P.Z=42;P.Arriving=false;
        }
        public void Step(int n=1,Target? actor=null,Player[]? players=null)
        {
            for(int i=0;i<n;i++)
            {
                M.Time+=Simulation.Step;Tick++;
                if(actor!=null)actor.Rival!.Update(W,M,actor,players??[P]);
                else foreach(var t in M.Targets)t.Rival!.Update(W,M,t,players??[P]);
            }
        }
        public void Trace(string label)
        {
            Log(new {label,Tick,M.Time,M.Seed,Team.Commander,Team.Laps,player=new {P.Id,P.X,P.Z},
                members=M.Targets.Select(t=>{
                    var r=t.Rival!;
                    return new {t.Id,r.PersistentId,t.X,t.Z,t.Hp,r.Mode,r.Focus,r.Evidence,r.Morale,r.Stress,
                        r.Preference,r.Composure,r.Experience,r.Traits,r.Resolve,r.PsychSeed,r.Trauma,r.EmotionSource,r.EmotionSignal,
                        r.Intent,r.Role,r.PlanReason,r.OrderReply,r.Goal,r.Flanking,r.ReservedUntil,r.Enemies,r.EstimatedEnemies,r.ClarifyAt,r.SharedRuns,r.Startle,r.FreezeUntil,r.Stance,
                        r.Reaction,r.Event,r.HelpFrom,r.HelpReply,r.HelpPoint,r.RadioChannel,radio=r.Supplies?.Total("radio"),
                        r.AidTarget,r.AidProgress,r.CarryTarget,r.Decision.Choice,r.Decision.Result,r.Decision.Target,
                        r.ReturnReason,r.Ammo,weapon=t.HeldWeapon?.Id,aid=r.Supplies?.Total("aid")};
                })});
        }
        public void Miss()
        {
            var start=new Vector3((float)B.X+.8f,(float)B.Y,(float)B.Z-2);
            typeof(Simulation).GetMethod("PatrolMiss",BindingFlags.Static|BindingFlags.NonPublic)!
                .Invoke(null,[M,start,start+new Vector3(0,0,4),null]);
        }
        public void Threat(double distance=10)
        {
            P.X=16;P.Z=16+distance;
            foreach(var t in M.Targets)
            {
                var r=t.Rival!;
                r.Focus=r.Suspect=P.Id;r.Memory=3.7;r.LastX=P.X;r.LastZ=P.Z;
                r.Traits=new(Risk:1,Courage:1,Trust:1);r.Experience=.9;r.Ammo=5;
            }
        }
    }
}




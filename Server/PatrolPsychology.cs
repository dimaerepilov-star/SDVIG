using System.Text.Json.Serialization;
using static Sdvig.Simulation;

namespace Sdvig;

public sealed record PatrolTraits(double Aggression=.5,double Courage=.5,double Preservation=.5,
    double Risk=.5,double Trust=.5,double Selfishness=.5,double Attachment=.5,
    double Discipline=.5,double Empathy=.5);

public sealed partial class Rival
{
    PatrolTraits? traits;
    public PatrolTraits Traits {get=>traits??=new();set=>traits=value;}
    public double Stress {get;set;}
    public double Composure {get;set;}=.5;
    public double Experience {get;set;}=.5;
    public double Trauma {get;set;}
    public Dictionary<Guid,double> Bonds {get;set;}=[];
    public HashSet<Guid> Losses {get;set;}=[];
    public uint PsychSeed {get;set;}
    public double FreezeUntil {get;set;}
    public double PanicUntil {get;set;}
    public bool WeaponLost {get;set;}
    public string EmotionSignal {get;set;}="";
    public int EmotionSource {get;set;}
    public double EmotionAt {get;set;}=-10;
    public int Encounters {get;set;}
    public double PressureUntil {get;set;}

    // Trust and attachment temper self-interest. Nerve offsets pressure only in part.
    [JsonIgnore] public double Resolve=>Morale-.35*Stress-.14*Trauma+
        .14*(Traits.Courage-.5)+.18*(Traits.Risk-.5)+.14*(Traits.Trust-.5)+
        .14*(Traits.Attachment-.5)*(1.5-Traits.Selfishness)-.12*(Traits.Preservation-.5)+
        .1*(Traits.Aggression-.5)+.12*(Composure-.5)+.08*(Experience-.5)+
        .08*(Traits.Discipline-.5)+.06*(Traits.Empathy-Traits.Selfishness);

    internal void InitializeMind(Sector map,Target actor)
    {
        if(PsychSeed==0)PsychSeed=unchecked((uint)(map.Seed*397+actor.Id*7919))|1u;
        if(traits!=null)return;
        var random=new Random(unchecked((int)PsychSeed));
        double Trait()=>.25+.5*random.NextDouble();
        Traits=new(Trait(),Trait(),Trait(),Trait(),Trait(),Trait(),Trait(),Trait(),Trait());
        Experience=Math.Clamp(.18+.08*actor.Origin+.2*random.NextDouble(),0,1);
        Composure=.25+.3*Experience+.25*Traits.Discipline;
    }

    internal double ReactionDelay(double duration)=>duration+.12*Stress+.08*(1-Experience)+.06*(1-Composure);

    void WitnessInjury(Sector map,Target actor,Target injured)
    {
        if(!SeesMate(map,actor,injured))return;
        double concern=Traits.Empathy*(.5+Bonds.GetValueOrDefault(injured.Rival!.PersistentId,.4));
        Stress=Math.Min(1,Stress+.04*Traits.Preservation+.05*concern);
        Emotion(map,actor,injured.Id,"injury");
    }

    static bool SeesMate(Sector map,Target observer,Target mate)
    {
        double x=mate.X-observer.X,z=mate.Z-observer.Z,d=x*x+z*z;
        double yaw=observer.Rival!.Yaw;
        return d<=18*18 && (d<2.8*2.8 || x*Math.Sin(yaw)+z*Math.Cos(yaw)>.37*Math.Sqrt(d)) &&
            Physics.Wall(map,observer.X,observer.Y,observer.Z,x,mate.Y-observer.Y,z,1)>=.999;
    }

    void Emotion(Sector map,Target actor,int source,string signal)
    {
        EmotionAt=map.Time;EmotionSource=source;EmotionSignal=signal;
        if(SignalReason is not ("hurt" or "nearMiss" or "gunshot" or "sight"))SignalReason=signal;
        Decision.NextReview=map.Time;EvaluateAt=0;
        map.PatrolTrace?.Event(map,"emotion",actor.Id,new {source,signal,Stress,Morale,Composure,Resolve,Trauma});
    }

    void LearnLoss(Sector map,Target actor,Target fallen,Target witness,string channel)
    {
        var id=fallen.Rival!.PersistentId;
        if(id==Guid.Empty || !Losses.Add(id))return;
        double grief=.09+.46*Bonds.GetValueOrDefault(id,.4)*(.5+Traits.Attachment);
        Morale=Math.Max(.05,Morale-grief);
        Stress=Math.Min(1,Stress+grief*(.65+.35*Traits.Empathy));
        Composure=Math.Max(0,Composure-grief*.21);
        Emotion(map,actor,witness.Id,"loss:"+channel);
        map.PatrolTrace?.Event(map,"loss",actor.Id,new {id,fallen.Id,source=witness.Id,channel,grief});
    }

    void WitnessLoss(Sector map,Target actor,Target fallen)
    {
        if(fallen.Rival!.PersistentId==Guid.Empty)fallen.Rival.PersistentId=Guid.NewGuid();
        if(Losses.Contains(fallen.Rival.PersistentId) || !SeesMate(map,actor,fallen))return;
        LearnLoss(map,actor,fallen,actor,"sight");
        foreach(var mate in map.Targets)
        {
            if(mate==actor || mate.Hp<=0 || mate.Condition?.Unconscious==true ||
                mate.Rival is not {Surrendered:false} listener || listener.Team!=Team)continue;
            var channel=Link(map,actor,mate);
            if(channel!="")listener.LearnLoss(map,mate,fallen,actor,channel);
        }
    }

    void UpdatePsychology(Sector map,Target actor)
    {
        InitializeMind(map,actor);
        bool pressure=!Surrendered && (Focus!=0 || Startle>map.Time || Memory>0);
        if(pressure)
        {
            if(PressureUntil<=map.Time)
            {
                Encounters++;
                Experience=Math.Min(1,Experience+.004);
            }
            PressureUntil=map.Time+8;
        }
        Stress=Math.Clamp(Stress+Step*(pressure?.027*(1.4-Composure):-.045*(1-.5*Trauma)),0,1);
        if(!pressure)
        {
            Trauma=Math.Max(0,Trauma-Step*.0008);
            Morale=Math.Min(1,Morale+Step*.009*(1-.5*Trauma));
            double baseline=.29+.38*Experience+.24*Traits.Discipline-.15*Trauma;
            Composure+=Math.Clamp(baseline-Composure,-Step*.01,Step*.01);
        }
        if(Surrendered)return;
        foreach(var mate in map.Targets)
        {
            if(mate==actor || mate.Rival is not {} other || other.Team!=Team)continue;
            if(mate.Hp<=0){WitnessLoss(map,actor,mate);continue;}
            if(mate.Condition?.Unconscious==true || other.Surrendered || map.Time<EmotionAt+2 || Startle>map.Time ||
                !SeesMate(map,actor,mate))continue;
            bool panic=other.Mode is "retreat" or "freeze";
            if(!panic && (other.Morale<.8 || other.Stress>=.3 || Stress<.05))continue;
            double influence=(.5+Traits.Empathy)*(.5+Bonds.GetValueOrDefault(other.PersistentId,.4));
            Stress=Math.Clamp(Stress+(panic?.09:-.045)*influence,0,1);
            Morale=Math.Clamp(Morale+(panic?-.04:.03)*influence,.05,1);
            Emotion(map,actor,mate.Id,panic?"panic":"support");
        }
    }

    double Draw()
    {
        uint x=PsychSeed;
        x^=x<<13;x^=x>>17;x^=x<<5;
        PsychSeed=x;
        return x/4294967296d;
    }

    bool Panic(World world,Sector map,Target actor)
    {
        if(!WeaponLost && Stress>=.8 && map.Time>=PanicUntil && (Focus!=0 || Memory>0))
        {
            PanicUntil=map.Time+6;
            double freeze=Draw(),drop=Draw(),lasting=Draw();
            double chance=.04+.7*Stress*(1-.58*Experience)*(1-.55*Composure);
            if(lasting<.12)Trauma=Math.Min(1,Trauma+.28);
            if(drop<.015 && actor.HeldWeapon is {} held && Salvage.Disarm(world,map,actor) is >0 and var cache)
            {
                WeaponLost=true;Reload=0;world.Changed=true;
                map.PatrolTrace?.Event(map,"weaponLost",actor.Id,new {held.Id,cache});
            }
            if(freeze<chance)FreezeUntil=map.Time+.45+.8*(1-Composure);
            else if(Resolve<.45){Calm=map.Time+3.4;Recover=map.Time+10;}
            map.PatrolTrace?.Event(map,"panic",actor.Id,new {freeze,drop,lasting,chance,Stress,Resolve,
                FreezeUntil,Calm,WeaponLost,Trauma,PsychSeed});
        }
        if(map.Time>=FreezeUntil && !WeaponLost)return false;
        Wind=0;Follow=0;Mode=WeaponLost?"unarmed":"freeze";
        CancelFlank(actor);ForgetPath();
        return true;
    }
}

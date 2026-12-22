using Sdvig;

internal static partial class Ai2032
{
    static void Traits()
    {
        var properties=typeof(PatrolTraits).GetProperties();
        Check(properties.Length is >=8 and <=12,"trait count");
        foreach(var property in properties)
        {
            (double resolve,string mode,double x,double z) Trial(double value)
            {
                var s=new Scene();var r=s.R;
                s.A.Rival!.Morale=.6;
                r.Morale=.4;r.Stress=.45;r.Memory=3.6;
                property.SetValue(r.Traits,value);
                s.Step(1,s.B);
                Log(new {property.Name,value,r.Resolve,r.Mode,s.B.X,s.B.Z,r.Morale,r.Stress});
                return (r.Resolve,r.Mode,s.B.X,s.B.Z);
            }
            var low=Trial(0);var high=Trial(1);
            Check(low.resolve!=high.resolve && low==Trial(0) && high==Trial(1),property.Name);
            if(property.Name is "Risk" or "Attachment" or "Trust")
                Check(low.mode=="retreat" && high.mode!="retreat" && (low.x,low.z)!=(high.x,high.z),"no boundary action "+property.Name);
        }
    }

    static uint Seed(int i)=>unchecked((uint)i*2654435761u);
    static uint[] Sequence(uint seed)
    {
        uint Next(){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return seed;}
        return [Next(),Next(),Next()];
    }

    static Scene PanicTrial(int i,double experience)
    {
        var s=new Scene(2);
        s.A.Rival!.Morale=.6;
        var r=s.R;r.PsychSeed=Seed(i);r.Stress=.95;r.Morale=.6;r.Memory=3.6;r.Experience=experience;
        s.Step(1,s.B);
        var draws=Sequence(Seed(i));
        Log(new {i,seed=Seed(i),draws,experience,r.PsychSeed,r.FreezeUntil,r.Mode,r.WeaponLost,r.Trauma,r.Resolve,r.Stress,
            step=s.Tick,actor=s.B.Id,weapon=s.B.HeldWeapon?.Id});
        Check(r.PsychSeed==draws[^1],"draw sequence");
        return s;
    }

    static void Pressure()
    {
        double Resolve(double morale=.6,double stress=.45,double experience=.5,double composure=.5)
        {
            var s=new Scene(2);var r=s.R;s.A.Rival!.Morale=.6;
            r.Memory=3.6;r.Morale=morale;r.Stress=stress;r.Experience=experience;r.Composure=composure;
            s.Step(1,s.B);s.Trace("pressure");return r.Resolve;
        }
        double mid=Resolve();
        Check(Resolve(morale:.4)<mid && Resolve(stress:.6)<mid && Resolve(experience:.9)>mid &&
            Resolve(composure:.8)>mid,"independent influences");
        var s=new Scene(2);s.A.Rival!.Morale=.6;
        s.Step(1,s.B);double calm=s.R.Stress;
        NpcBody.Strike(s.M,s.B,10,3,false);s.R.React(s.M,s.B,s.P,10);
        double shock=s.R.Stress;s.Trace("shock");
        s.Step(30,s.B);double sustained=s.R.Stress;s.Trace("sustained");
        Check(shock>calm && sustained>shock,"pressure response");
        s.Step(180,s.B);double rest=s.R.Stress;s.Step(1,s.B);s.Trace("rest");
        Check(s.R.Stress<rest && s.R.Stress>0 && rest-s.R.Stress<.01,"gradual recovery");
        int novice=0,veteran=0,retreat=0;
        for(int i=1;i<=256;i++)
        {
            var a=PanicTrial(i,0);var b=PanicTrial(i,1);
            if(a.R.Mode=="freeze")novice++;
            if(b.R.Mode=="freeze")veteran++;
            if(a.R.Mode=="retreat")retreat++;
        }
        Log(new {novice,veteran,retreat,n=256});
        Check(novice>veteran && veteran>0 && retreat>0,"panic distribution");
    }

    static void Loss()
    {
        HiddenCommander();
        (double stress,double morale,string mode,string signal) Trial(double bond,bool wall,bool death)
        {
            var s=new Scene();var r=s.R;
            s.A.X=40;s.C.X=16;
            r.Bonds[s.C.Rival!.PersistentId]=bond;
            if(wall)s.M.Blocks.Add(new Block(15,16,.3,5,4));
            if(death){NpcBody.Strike(s.M,s.C,500,0,false);s.C.Rival.React(s.M,s.C,s.P,500);}
            s.Step(1,s.B);s.Trace($"loss-{bond}-{wall}-{death}");
            Check(r.Losses.Count==(death && !wall?1:0),"unobserved grief");
            if(death && !wall)Check(r.EmotionSignal=="loss:sight" && r.EmotionSource==s.B.Id,"source");
            return (r.Stress,r.Morale,r.Mode,r.EmotionSignal);
        }
        Check(Trial(1,true,true)==Trial(1,true,false),"hidden death");
        Check(Trial(1,false,true).stress>Trial(0,false,true).stress,"bond");
        var relay=new Scene();relay.C.X=15;relay.C.Z=18;
        relay.M.Blocks.Add(new(15,16,.3,1,4));
        NpcBody.Strike(relay.M,relay.A,500,0,false);relay.A.Rival!.React(relay.M,relay.A,relay.P,500);
        relay.Trace("relayed death");
        Check(relay.R.EmotionSignal=="loss:voice" && relay.R.EmotionSource==relay.C.Id &&
            relay.R.Losses.Contains(relay.A.Rival.PersistentId),"death report");
        double Signal(bool panic)
        {
            var s=new Scene(2);s.R.Stress=.5;
            if(panic)
            {
                s.A.Rival!.Morale=.15;s.A.Rival.Memory=3;
                s.Step(1,s.A);Check(s.A.Rival.Mode=="retreat","no visible panic");
            }
            s.Step(1,s.B);s.Trace("signal");
            Check(s.R.EmotionSignal==(panic?"panic":"support") && s.R.EmotionSource==s.A.Id,"emotion");
            return s.R.Stress;
        }
        Check(Signal(true)>.5 && Signal(false)<.5,"signals");
    }

    static void Contact()
    {
        double Trial(int area,double experience=.5,double stress=0)
        {
            var s=new Scene();var r=s.R;
            r.Experience=experience;r.Stress=stress;
            NpcBody.Strike(s.M,s.A,12,3,false);
            s.Step(6,s.B);s.Trace("before");
            Check(r.AidTarget==s.A.Id,"missing original task");
            if(area==-2){s.P.X=s.B.X;s.P.Z=s.B.Z+2;s.Step(24,s.B);}
            else
            {
                if(area==-1)s.Miss();
                else {NpcBody.Strike(s.M,s.B,10,area,false);r.React(s.M,s.B,s.P,10);}
                Check(r.Focus==0 && r.Suspect==0 && r.Startle>s.M.Time,"instant identification");
                s.Step(1,s.B);
            }
            s.Trace("contact");
            Check(r.AidTarget==null && (area==-2?r.Focus==s.P.Id:r.Mode=="flinch"),"interruption");
            return r.Startle-s.M.Time;
        }
        Trial(-2);Trial(-1);
        double body=Trial(1);
        Check(Trial(3)!=body && Trial(1,.9)!=body && Trial(1,.5,.65)!=body,"response timing");
        double Witness(double empathy,double preservation)
        {
            var s=new Scene();s.A.Rival!.Traits=new(Empathy:empathy,Preservation:preservation);
            NpcBody.Strike(s.M,s.B,10,3,false);s.R.React(s.M,s.B,s.P,10);
            s.Trace("witness");
            Check(s.A.Rival.EmotionSource==s.B.Id && s.A.Rival.EmotionSignal=="injury" &&
                s.A.Rival.Focus==0 && s.A.Rival.Suspect==0,"witness knowledge");
            return s.A.Rival.Stress;
        }
        double neutral=Witness(.5,.5);
        Check(Witness(1,.5)>neutral && Witness(.5,1)>neutral,"witness motives");
    }
}


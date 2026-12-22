using Sdvig;
using System.Numerics;
using System.Reflection;
using System.Text.Json;

internal static class Ai2031
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new InvalidDataException(reason);
    }

    static void Log(object data)=>Console.WriteLine(JsonSerializer.Serialize(data));

    public static void Run(string[] selected)
    {
        if(selected.Except(new[]{"2805","2901","2909","2910","2911","2912","2913","3003","3004","3007"}).Any())
            throw new ArgumentException("Unknown acceptance criterion");
        void Test(string id,Action action)
        {
            if(selected.Length>0 && !selected.Contains(id))return;
            Console.WriteLine($"BEGIN AC-{id} at 30 Hz");
            action();
            Console.WriteLine($"PASS AC-{id}");
        }
        Test("2805",()=>Contact(18));
        Test("2901",()=>Check(Contact(18)==Contact(23),"hidden movement affected decision"));
        Test("2909",Preference);
        Test("2910",Inertia);
        Test("2911",Treatment);
        Test("2912",Reports);
        Test("2913",Repeat);
        Test("3003",Tempo);
        Test("3004",Reserve);
        Test("3007",()=>Npc203.Run("artifacts/Forge2031/T/old203"));
    }

    // Fixed inputs, no shots or random draws in the decision trials.
    sealed class Scene
    {
        public readonly World World=Sdvig.World.New();
        public readonly Sector Map;
        public readonly Target Patient=Target.At(1,"drone",9,9,100);
        public readonly Target Medic=Target.At(2,"drone",10,9,100);
        public readonly Target Other=Target.At(3,"drone",9,10,100);
        public Rival Mind=>Medic.Rival!;
        public readonly List<PatrolDecisionTrace> Events=[];
        public Patrol Team=>Map.Patrols![0];
        public readonly Player Player;
        public Scene(bool trace=true,string task="supply",double profile=0,double morale=1)
        {
            World.Locker=new();World.Rules=new(2);
            Map=World.Maps[2]=new Sector{Id=2,Seed=8867,Time=2,Width=54,Depth=54,Required=1,
                StartX=42,StartZ=42,Targets=[Patient,Medic,Other],
                Patrols=[new Patrol{Id=1,Task=task,Count=3,Until=300,Stops=[new(9,9),new(9,14)]}]};
            for(int i=0;i<3;i++){var r=Map.Targets[i].Rival!;r.Team=1;r.Place=i;}
            Player=World.Connect("observer");World.Enter(Player,Map);
            Player.X=42;Player.Z=42;Player.Arriving=false;
            Mind.Preference=profile;Mind.Morale=morale;
            if(trace)Mind.DecisionLog=e=>{
                Events.Add(e);
                Log(new {step=Math.Round(e.Input.Time*30),e});
            };
            Log(new {Map.Seed,Map.Time,Medic.Id,Medic.X,Medic.Z,task,profile,morale,trace});
        }
        public void Wound()=>NpcBody.Strike(Map,Patient,20,3,false);
        public void Step(int count=1,bool campaign=false)
        {
            for(int i=0;i<count;i++)
                if(campaign)Simulation.Tick(World);
                else{Map.Time+=Simulation.Step;Mind.Update(World,Map,Medic,[Player]);}
        }
        public void Miss()
        {
            var start=new Vector3((float)Medic.X+.8f,(float)Medic.Y,(float)Medic.Z-2);
            typeof(Simulation).GetMethod("PatrolMiss",BindingFlags.Static|BindingFlags.NonPublic)!
                .Invoke(null,[Map,start,start+new Vector3(0,0,4),null]);
        }
    }

    static string Contact(double hiddenX)
    {
        var s=new Scene();
        var r=s.Mind;
        var p=s.Player;
        var wall=new Block(10,12,25,.5,4);
        s.Map.Blocks.Add(wall);
        p.X=hiddenX;p.Z=15;
        s.Step(3);
        var before=JsonSerializer.Serialize(s.Events);
        Check(r.Focus==0 && r.Evidence==null && r.Decision.Choice=="mission","hidden before signal");
        s.Miss();s.Step();
        Check(r.Mode=="flinch" && r.Focus==0 && r.Suspect==0 && r.Evidence is {Subject:0,Kind:"nearMiss"} miss &&
            miss.X==s.Medic.X && miss.Z==s.Medic.Z && s.Events[^1].Input.Signal=="nearMiss" &&
            s.Events[^1].Reason!="continue" && r.Decision.Choice=="danger","anonymous miss");
        s.Map.Blocks.Remove(wall);p.X=10;p.Z=11;
        for(int i=0;i<60 && r.Focus==0;i++)s.Step();
        Check(r.Focus==p.Id && r.Evidence is {Kind:"sight"} seen && seen.Subject==p.Id,"sight");
        var known=r.Evidence;
        double high=r.ConfidenceAt(s.Map.Time);
        s.Map.Blocks.Add(wall);p.Z=15;s.Step();p.X=hiddenX;s.Step(12);
        Check(r.Focus==0 && r.Evidence==known && r.LastX==10 && r.LastZ==11 &&
            r.ConfidenceAt(s.Map.Time)>0 && r.ConfidenceAt(s.Map.Time)<high,"hidden tracking");
        Log(new {hiddenX,known,high,after=r.ConfidenceAt(s.Map.Time)});
        return before+JsonSerializer.Serialize(s.Events);
    }

    static void Preference()
    {
        string Trial(string task,double profile,double morale)
        {
            var s=new Scene(true,task,profile,morale);
            s.Wound();s.Step();
            var e=s.Events.Single();
            var aid=e.Options.Single(o=>o.Action=="aid");
            var mission=e.Options.Single(o=>o.Action=="mission");
            Check(e.Options.Count(o=>o.Denied=="")==2 && e.Options.Single(o=>o.Action=="danger").Denied=="noThreat" &&
                aid.Base==49+10*Math.Min(1,morale+Simulation.Step*.009) && aid.Preference==-12*profile && mission.Base==(task=="supply"?59:54) &&
                e.Choice==(aid.Score>mission.Score?"aid":"mission"),"scores, tie or veto");
            Check(e.Choice=="aid"?s.Mind.Mode=="assist" && s.Mind.AidProgress>0:
                s.Mind.AidTarget==null && s.Mind.Mode==s.Team.BreakMode,"branch did not start");
            return e.Choice;
        }
        Check(Trial("supply",-1,1)=="aid" && Trial("supply",1,1)=="mission" &&
            Trial("supply",0,1)=="mission" && Trial("post",0,1)=="aid" &&
            Trial("post",0,.46)=="mission","factor isolation");
    }

    static void Inertia()
    {
        var s=new Scene(true,"post",0,.6);
        s.Wound();s.Step();
        var r=s.Mind;
        r.Decision.Period=.5;
        var start=r.Decision.Started;
        foreach(double morale in new[]{.46,.6,.46})
        {
            r.Morale=morale;
            double progress=r.AidProgress;
            do{s.Step();}while(s.Events[^1].Reason=="continue" && s.Map.Time<5);
            var entry=s.Events[^1];
            Check(entry.Reason=="periodic" && entry.Choice=="aid" && entry.Started==start &&
                entry.Options.Single(o=>o.Action=="aid").Inertia==5 && r.AidProgress>progress,"inertia");
        }
        r.Preference=1;
        do{s.Step();}while(s.Events[^1].Reason=="continue" && s.Map.Time<5);
        Check(s.Events[^1] is {Reason:"periodic",Choice:"mission",Exit:"interrupted"} &&
            r.AidTarget==null && r.Supplies!.Total("aid")==1,"switch");
        Invalid();
    }

    static void Invalid()
    {
        var s=new Scene(profile:-1);
        s.Wound();s.Step(5);
        var deadline=s.Mind.Decision.NextReview;
        s.Patient.X+=12;s.Step();
        Check(s.Events[^1] is {Reason:"invalid",Exit:"failure"} && s.Map.Time<deadline &&
            s.Mind.AidProgress==0 && s.Mind.AidTarget==null && s.Mind.Supplies!.Total("aid")==1,"late failure");
    }

    static void HeardShotDuringAid()
    {
        var s=new Scene(task:"round");
        s.Wound();
        var p=s.Player;var r=s.Mind;
        p.X=26;p.Z=9;
        s.Step(3,true);
        int hp=s.Patient.Hp,ammo=p.Ammo,shots=p.Shots;
        void Snapshot()=>Log(new {s.Map.Time,p.Id,p.Ammo,p.Shots,s.Patient.Hp,r.AidTarget,r.AidGuard,r.AidProgress,
            kits=r.Supplies!.Total("aid")});
        Snapshot();
        Check(r.AidTarget==s.Patient.Id && r.AidProgress>0 && r.Supplies!.Total("aid")==1 &&
            s.Events[^1] is {Choice:"aid",Node:"assist",Result:"running"},"gunshot precondition");
        // Fire away from the group so only the sound can interrupt the medic.
        p.Input(new(Fire:true,Yaw:Math.PI/2,Zone:s.Map.Id,Seq:1));
        s.Step(1,true);
        Snapshot();
        Check(p.Ammo==ammo-1 && p.Shots==shots+1 && r.AidTarget==null && r.AidGuard==null &&
            r.AidPost==null && r.AidProgress==0 && r.Supplies!.Total("aid")==1 && s.Patient.Hp==hp,
            "gunshot failed to release aid or changed supplies");
        Check(s.Events[^1] is {Input.Signal:"gunshot",Previous:"aid",Exit:"interrupted",Choice:"danger"},
            "gunshot expected interrupted, observed "+s.Events[^1].Exit);
    }

    static void Treatment()
    {
        Invalid();
        HeardShotDuringAid();
        var s=new Scene(profile:-1);
        s.Wound();int hp=s.Patient.Hp;
        s.Step(14);
        Check(s.Mind.AidProgress>.4 && s.Events[^1] is {Reason:"continue",Node:"assist"},"continuation");
        s.Miss();s.Step();
        Check(s.Events[^1] is {Exit:"interrupted",Choice:"danger"} && s.Mind.AidTarget==null &&
            s.Mind.AidGuard==null && s.Mind.AidProgress==0 && s.Patient.Hp==hp,"interrupt");
        var other=s.Other.Rival!;
        other.Preference=-1;other.Supplies=new Backpack();other.Supplies.Add(s.World.Locker!,"aid",1);
        var history=new List<PatrolDecisionTrace>();
        other.DecisionLog=e=>{history.Add(e);if(e.Reason!="continue" || e.Result!="running")Log(e);};
        for(int i=0;i<175;i++)
        {
            s.Map.Time+=Simulation.Step;
            other.Update(s.World,s.Map,s.Other,[]);
            s.Mind.Update(s.World,s.Map,s.Medic,[]);
        }
        Check(history.Count(e=>e is {Choice:"aid",Node:"treated",Result:"success"})==1 &&
            other.Supplies.Total("aid")==0 && s.Mind.Supplies!.Total("aid")==1 &&
            s.Patient.Hp==hp+17 && s.Patient.Condition!.TreatedHit==1 &&
            other.AidTarget==null && s.Mind.AidTarget==null,"reassignment or duplicate");
        Log(new {hp,after=s.Patient.Hp,other=s.Other.Id,items=other.Supplies.Total("aid")});
    }

    static void Reports()
    {
        var s=new Scene(task:"round");
        var sender=s.Mind;var recipient=s.Patient.Rival!;var far=s.Other.Rival!;
        s.Patient.X=25;s.Other.X=38;
        sender.React(s.Map,s.Medic,s.Player,5);
        var report=sender.Evidence!;
        Log(new {report,s.Map.Time,listener=s.Patient.Id,far=s.Other.Id});
        Check(report is {Subject:0,Kind:"hurt"} && report.Source==s.Medic.Id && report.X==s.Medic.X &&
            report.Z==s.Medic.Z && report.Confidence>0 && report.Observed==s.Map.Time && report.Until>s.Map.Time &&
            recipient.Evidence==report && far.Evidence==null && far.Heard==0,"delivery");
        far.Update(s.World,s.Map,s.Other,[]);
        Check(far.Decision.Choice=="mission","out of range use");
        s.Map.Time+=.6;
        recipient.ShareEvidence(s.Map,s.Patient);
        Check(far.Evidence==report && far.ReportUntil==report.Until,"relay changed provenance");
        s.Patient.X=6;s.Medic.X=7;
        var entries=new List<PatrolDecisionTrace>();
        far.DecisionLog=e=>{entries.Add(e);if(e.Reason!="continue")Log(e);};
        far.Preference=1;
        for(int i=0;i<125;i++){s.Map.Time+=Simulation.Step;far.Update(s.World,s.Map,s.Other,[]);}
        Check(entries.Any(e=>e.Choice=="danger" && e.Input.Evidence.Contains("source=2")) &&
            far.Evidence==null && far.ReportUntil==0 && far.Memory==0 && far.Heard==0 && far.Decision.Choice=="mission",
            "stale report");
        recipient.ShareEvidence(s.Map,s.Patient);
        Check(far.Evidence==null,"expired relay");
        s.Player.X=s.Other.X+1;s.Player.Z=s.Other.Z;
        for(int i=0;i<60 && far.Focus==0;i++){s.Map.Time+=Simulation.Step;far.Update(s.World,s.Map,s.Other,[s.Player]);}
        Check(far.Focus==s.Player.Id && far.Evidence is {Kind:"sight"} fresh &&
            fresh.Source==s.Other.Id && fresh.Observed>report.Until && far.Decision.Choice=="danger","fresh observation");
    }

    static void Repeat()
    {
        string Trial(bool trace,bool campaign,double profile,bool interrupt)
        {
            var s=new Scene(trace,profile:profile);
            s.Wound();
            var events=new List<string>();
            for(int i=0;i<96;i++)
            {
                if(interrupt && i==9)s.Miss();
                s.Step(campaign:campaign);
                var r=s.Mind;
                events.Add(JsonSerializer.Serialize(new {i,r.Decision.Choice,r.Decision.Node,r.Decision.Result,r.Mode,
                    r.AidTarget,r.AidProgress,s.Medic.X,s.Medic.Z,s.Patient.Hp,items=r.Supplies!.Total("aid")}));
                if(trace)
                {
                    var e=s.Events[^1];
                    Check(e.Input.Actor=="2" && e.Input.Time==s.Map.Time && e.Input.State.Length>0 &&
                        e.Input.Goal=="supply" && e.Input.Preference==profile && e.Options.Length==3 &&
                        e.Choice==r.Decision.Choice && e.Node==r.Decision.Node && e.Result==r.Decision.Result &&
                        (e.Node==r.Mode || e.Node=="treated" && s.Patient.Condition!.TreatedHit==1),"trace vs effects");
                }
            }
            var frame=Messages.Frame(s.World,s.Map);
            using var json=JsonDocument.Parse(frame);
            foreach(var actor in json.RootElement.GetProperty("targets").EnumerateArray())
                foreach(var field in actor.GetProperty("rival").EnumerateObject())
                    Check(field.Name is "persistentId" or "gear" or "mode" or "surrendered" or "surrenderCache" or "shots" or
                        "ammo" or "team" or "place" or "reaction" or "gesture" or "sequence" or "reload" or "pitch" or
                        "depth" or "yaw" or "phase" or "speed" or "follow" or "retired","unexpected protocol field "+field.Name);
            if(trace)Log(new {profile,interrupt,campaign,choices=s.Events.GroupBy(e=>e.Choice).ToDictionary(g=>g.Key,g=>g.Count()),
                switches=s.Events.Count(e=>e.Previous!="" && e.Choice!=e.Previous),cancels=s.Events.Count(e=>e.Exit!="")});
            Log(new {profile,interrupt,campaign,trace,steps=events.Count,last=events[^1]});
            return string.Join('\n',events);
        }
        foreach(var (profile,interrupt) in new[]{(-1d,false),(1d,false),(-1d,true)})
        {
            var campaign=Trial(true,true,profile,interrupt);
            Check(campaign==Trial(false,true,profile,interrupt),"diagnostics changed gameplay");
            Check(campaign==Trial(true,false,profile,interrupt),"lab differs from campaign");
        }
    }

    record Shot(int Step,string Kind,string Weapon,int Loaded,int Stock);
    static void Tempo()
    {
        foreach(string weapon in new[]{"ks-m","rubezh"})
        {
            (List<Shot> events,int reviews) Trial(double period)
            {
                var s=new Scene(false);
                var m=s.Map;var w=s.World;
                // Enter equips the district roster and caches its stats. Create the parity actor with the intended weapon.
                var t=Target.At(2,"drone",10,9,100);var npc=t.Rival!;npc.Team=1;
                m.Targets=[t];s.Team.Count=1;npc.Place=0;
                w.Locker=null;w.Rules=null;
                var p=s.Player;
                var dummy=w.Connect("dummy");w.Enter(dummy,m);
                dummy.X=t.X;dummy.Z=t.Z+2;dummy.Arriving=false;dummy.Shield=100000;
                p.Gear=Armory.Starter();p.Gear[0]=p.Gear[0] with {Kind=weapon};
                t.Outfit=p.Gear.ToArray();p.Stats=t.Appearance(m);
                p.Body=new Body();p.Grid=new Backpack();p.Energy=0;
                Check(!p.Stats.Model.Shotgun && p.Display[0].Kind==weapon,$"fixture {p.Stats.Model.Shotgun} {p.Display[0].Kind} expected {weapon}");
                npc.Ammo=0;npc.Supplies=new Backpack();npc.Decision.Period=period;
                for(int i=0;i<70;i++)Simulation.Tick(w);
                Check(npc.Focus==dummy.Id && npc.Wind>0,"acquisition");
                npc.Ammo=2;p.Energy=2*Simulation.Cost;
                npc.Supplies.Items.Add(new Find(101,p.Stats.Family,3));
                p.Grid.Items.Add(new Find(102,p.Stats.Family,3));
                int tick=0,reviews=0;
                var a=new List<Shot>();var b=new List<Shot>();
                npc.DecisionLog=e=>{if(e.Reason=="periodic")reviews++;};
                w.WeaponEvent+=(actor,kind,gun,mag,reserve)=>(actor=="npc"?b:a).Add(new(tick,kind,gun,mag,reserve));
                for(tick=0;tick<200;tick++)
                {
                    bool ready=p.Reload<=Simulation.Step && p.Cooldown<=Simulation.Step+1e-9;
                    p.Input(new(Fire:weapon!="rubezh" || ready,Yaw:Math.PI,Zone:m.Id));
                    Simulation.Tick(w);
                }
                Log(new {weapon,period,reviews,player=p.Id,npc=t.Id,a,b});
                Check(a.SequenceEqual(b) && a.Count==7 && a[0].Step==0 && a.Count(e=>e.Kind=="shot")==5 &&
                    a[2] is {Kind:"reloadStart",Stock:3} && a[3] is {Kind:"reloadEnd",Loaded:3,Stock:0} &&
                    a[^1].Loaded==0 && npc.Shots==5,"tempo");
                return (a,reviews);
            }
            var fast=Trial(.1);var slow=Trial(.7);
            Check(fast.events.SequenceEqual(slow.events) && fast.reviews>slow.reviews && slow.reviews>0,"frequency");
        }
    }

    static void Reserve()
    {
        var (w,m,p)=DeliveryChecks.Region(1,8874);
        DistrictJobs.Migrate(w);Simulation.Tick(w);
        var t=m.Targets.Single(t=>t.Id==1);
        var r=t.Rival!;var family=GameCatalog.Family(t.Outfit!);
        r.Supplies!.Items.RemoveAll(i=>GameCatalog.Ammo(i.Key));
        r.Supplies.Add(w.Locker!,family,3);
        r.Ammo=r.Special=0;r.Account!.Rubles=0;
        t.HeldWeapon=t.HeldWeapon! with {Loaded=0,Special=0};
        var id=r.PersistentId;
        using var save=new CampaignChecks.TestWorld();
        void Read()
        {
            w=save.File.Read();m=w.Maps[m.Id];t=m.Targets.Single(a=>a.Rival?.PersistentId==id);
            r=t.Rival!;p=w.Connect("a",true);
        }
        void Step()
        {
            p.X=t.X-1;p.Z=t.Z;p.Y=t.Y-Physics.Eye;p.Arriving=false;p.Shield=100000;
            m.Time+=Simulation.Step;r.Update(w,m,t,[p]);
        }
        Log(new {m.Seed,id,t.Id,m.Time,r.Ammo,stock=r.Supplies.Total(family)});
        Step();Check(r.Reload>0 && r.Ammo==0 && r.Supplies.Total(family)==3,"partial");
        save.File.Write(w,false);
        t.Hp=20;r.Morale=.1;r.Memory=2;
        Step();
        Check(r.Surrendered && r.Reload==0 && r.Ammo==0 && r.Supplies.Total(family)==3,"cancel created ammunition");
        Log(new {m.Time,r.Surrendered,r.Reload,r.Ammo,stock=r.Supplies.Total(family)});
        Read();
        Check(r.Reload>0 && r.Supplies!.Total(family)==3 && r.Ammo==0,"reload persistence");
        w.WeaponEvent+=(actor,kind,gun,mag,stock)=>Log(new {m.Time,actor,kind,gun,mag,stock});
        for(int i=0;i<220;i++)Step();
        Check(r.Shots==3 && r.Ammo==0 && r.Supplies!.Total(family)==0 && t.HeldWeapon!.Loaded==0,"exhaustion");
        save.File.Write(w);Read();
        for(int i=0;i<100;i++)Step();
        Check(r.Focus==p.Id && r.Shots==3 && r.Ammo==0 && r.Reload==0 && r.Supplies!.Total(family)==0 && t.HeldWeapon!.Loaded==0,"replenished after load");
        Log(new {m.Time,id,r.Shots,r.Ammo,r.Reload,stock=r.Supplies!.Total(family)});
        r.Supplies.Add(w.Locker!,family,1);
        for(int i=0;i<120 && r.Shots==3;i++)Step();
        Check(r.Shots==4 && r.Ammo==0 && r.Supplies.Total(family)==0,"did not resume on resupply");
        Log(new {m.Time,id,r.Shots,r.Ammo,r.Reload,stock=r.Supplies.Total(family)});
    }
}

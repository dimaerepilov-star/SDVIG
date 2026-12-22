using Sdvig;
using System.Text.Json;

internal static partial class Ai2032
{
    static void History()
    {
        var (w,m,p)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);Simulation.Tick(w);
        var members=m.Targets.Where(t=>t.Rival?.Team==1).ToArray();
        var prior=m.Targets.First(t=>t.Rival is {Team:>1});var priorId=prior.Rival!.PersistentId;
        prior.Rival.Stress=.95;prior.Rival.Memory=3.6;
        prior.Rival.PsychSeed=Enumerable.Range(1,256).Select(Seed).First(seed=>Sequence(seed)[2]<.12*4294967296 &&
            Sequence(seed)[1]>.015*4294967296);
        prior.Rival.Update(w,m,prior,[]);
        Check(prior.Rival.Trauma>0,"missing prior history");
        NpcBody.Strike(m,prior,500,0,false);Salvage.Retire(w,m,prior);
        var a=members[0];var b=members[1];var r=a.Rival!;
        var id=r.PersistentId;var dead=b.Rival!.PersistentId;
        Check(id!=Guid.Empty && id!=dead,"no identity");
        b.X=a.X+1;b.Z=a.Z;b.Y=a.Y;
        r.Bonds[dead]=1;
        NpcBody.Strike(m,b,500,0,false);b.Rival.React(m,b,p,500);Salvage.Retire(w,m,b);
        Check(r.Losses.Contains(dead),"no loss");
        void Step(int n=1){for(int i=0;i<n;i++){m.Time+=Simulation.Step;r.Update(w,m,a,[p]);}}
        p.Arriving=true;
        r.Memory=3.6;r.Stress=.96;r.PsychSeed=Enumerable.Range(1,256).Select(Seed)
            .First(seed=>Sequence(seed)[2]<.12*4294967296 && Sequence(seed)[1]>.015*4294967296);
        Log(new {id,dead,r.PsychSeed,draws=Sequence(r.PsychSeed),m.Time});
        Step();Check(r.Trauma>0,"no lasting trauma");
        void Approach(){p.X=a.X;p.Z=a.Z+.3;p.Y=a.Y-Physics.Eye;p.Arriving=false;}
        Approach();a.Hp=a.MaxHp/3;r.Morale=.1;r.Memory=2;
        Step(2);p.X+=8;Step();
        Check(r.SparedBy==p.Id,"no mercy");
        double trauma=r.Trauma;
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();p=w.Connect("a",true);
        w.Return(p,false,true);m=w.Maps[m.Id];
        a=m.Targets.Single(t=>t.Rival?.PersistentId==id);r=a.Rival!;
        Log(new {m.Generation,id,dead,r.SparedBy,r.Trauma,r.Losses,roster=m.Targets.Where(t=>t.Rival?.Team==1)
            .Select(t=>new {t.Id,t.Hp,t.Rival!.PersistentId,t.Rival.Trauma,t.Rival.SparedBy})});
        Check(m.Generation>0 && r.Losses.Contains(dead) && r.SparedBy==p.Id && r.Trauma==trauma,"memory after refresh");
        Check(!m.Targets.Any(t=>t.Rival?.PersistentId==dead && t.Hp>0),"resurrection");
        var replacement=m.Targets.Single(t=>t.Id==prior.Id).Rival!;
        Log(new {prior.Id,priorId,priorTrauma=prior.Rival.Trauma,replacement.PersistentId,replacement.Trauma,replacement.SparedBy,replacement.Losses});
        Check(priorId!=Guid.Empty && replacement.PersistentId!=Guid.Empty && replacement.PersistentId!=priorId &&
            replacement.SparedBy==0 && replacement.Trauma==0 && replacement.Losses.Count==0,"inherited history");
        w.Enter(p,m);Approach();Step(30);
        Log(new {m.Time,r.Trauma,r.Reaction,r.GreetedBenefactor,r.SparedBy});
        Check(r.GreetedBenefactor && r.Trauma>0 && r.Trauma<trauma,"recognition and slow recovery");
        PatrolMercyChecks.Run();
    }

    static void Weapons()
    {
        foreach(double morale in new[]{1,.25,.1})
        {
            var s=new Scene(2);s.Threat(8);s.R.Traits=new();s.A.Rival!.Morale=.6;
            s.B.Hp=30;s.R.Morale=morale;s.R.Stress=.3;
            s.Step(1,s.B);s.Trace("motivation");
            Check(morale==1?s.R.Wind>0:morale==.25?s.R.Mode=="retreat":s.R.Surrendered && s.R.Reaction=="surrender","motivation");
        }
        int losses=0,first=0;
        for(int i=1;i<=256;i++)
        {
            var calm=new Scene(2);calm.R.PsychSeed=Seed(i);calm.Step(1,calm.B);
            Log(new {i,calm.R.PsychSeed,calm.R.WeaponLost,calm.R.Stress,weapon=calm.B.HeldWeapon?.Id});
            Check(!calm.R.WeaponLost && calm.B.HeldWeapon!=null && calm.R.PsychSeed==Seed(i),"calm drop");
            var s=PanicTrial(i,.5);
            if(!s.R.WeaponLost)continue;
            losses++;if(first==0)first=i;
            Check(s.B.HeldWeapon==null && s.M.Caches!.Single().Items.Count==1,"drop");
        }
        Log(new {losses,first,n=256});Check(losses is >0 and <128,"rare drop");
        var (w,m,p)=DeliveryChecks.Region(1);DistrictJobs.Migrate(w);Simulation.Tick(w);
        var t=m.Targets.First(t=>t.Rival is {Team:1} && t.HeldWeapon!=null);
        var weapon=t.HeldWeapon!;var r=t.Rival!;
        r.Stress=.95;r.Memory=3;r.PsychSeed=Seed(first);r.EmotionAt=m.Time;
        r.Update(w,m,t,[]);
        Check(r.WeaponLost && t.HeldWeapon==null,"stress drop in region");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();m=w.Maps[m.Id];t=m.Targets.Single(x=>x.Id==t.Id);
        var c=m.Caches!.Single(c=>c.Items.Any(i=>i.Id==weapon.Id));var dropped=c.Items.Single();
        var bag=w.Players.Values.Single(x=>x.Id==p.Id).Grid!;
        Log(new {weapon,dropped,t.Id,t.Rival!.WeaponLost});
        Check(dropped.Integrity==weapon.Integrity && dropped.Loaded==weapon.Loaded && dropped.Special==weapon.Special,"item state");
        int rev=c.Revision;
        Check(ActorActions.Take(bag,c,rev,weapon.Id,false,true)==ActorActions.Pickup.Taken &&
            ActorActions.Take(bag,c,rev,weapon.Id,false,true)==ActorActions.Pickup.Missing,"single pickup");
        t.Rival.Update(w,m,t,[]);Salvage.CheckWorld(w);
        save.File.Write(w,true);w=save.File.Read();
        Check(w.Maps[m.Id].Targets.Single(x=>x.Id==t.Id).HeldWeapon==null &&
            w.Players.Values.Single(x=>x.Id==p.Id).Grid!.Items.Count(x=>x.Id==weapon.Id)==1,"free replacement");
        PatrolDecisionChecks.Run();
    }

    static void Background()
    {
        ExpireWhileUnavailable();
        string path=Environment.GetEnvironmentVariable("SDVIG_2031_COPY")??"artifacts/Forge2032/old2031.json";
        using var save=new CampaignChecks.TestWorld();
        File.Copy(path+".sqlite",save.SavePath+".sqlite");
        var w=save.File.Read();var p=w.Connect("a",true);
        var m=w.Maps.Values.Single(x=>x.Region==1);int district=m.Id;
        var team=m.Patrols![0];
        Target[] Members()=>m.Targets.Where(t=>t.Rival?.Team==1).ToArray();
        string State()=>JsonSerializer.Serialize(Members().Select(t=>new {t.Id,t.Hp,t.HeldWeapon,t.Rival!.PersistentId,
            t.Rival.Traits,t.Rival.Stress,t.Rival.Trauma,t.Rival.Losses,t.Rival.Bonds,t.Rival.Supplies,t.Rival.Account,
            t.Rival.Ammo,t.Rival.Memory,t.Rival.Evidence,t.Rival.Heard,t.Rival.ReportUntil,t.Rival.AidTarget}));
        var ids=Members().Select(t=>t.Rival!.PersistentId).ToArray();
        Check(!ids.Contains(Guid.Empty) && ids.Distinct().Count()==ids.Length,"old roster");
        var a=Members()[0];p.X=a.X-1;p.Z=a.Z;p.Y=a.Y-Physics.Eye;p.Arriving=false;
        for(int i=0;i<60 && a.Rival!.Focus==0;i++)a.Rival.Update(w,m,a,[p]);
        Check(a.Rival!.Focus==p.Id,"direct contact");
        NpcBody.Strike(m,a,6,3,false);a.Rival.React(m,a,p,6);
        w.Return(p,false,true);Simulation.Tick(w);m=w.Maps[district];team=m.Patrols![0];
        Check(team.Errand is {Background:true} && Members().Any(t=>t.Rival!.ReportUntil>m.Time),"background report");
        var before=State();double time=m.Time;
        Log(new {w.WorldId,m.Time,team.History!.GroupId,before});
        save.File.Write(w,true);w=save.File.Read();m=w.Maps[district];team=m.Patrols![0];
        for(int i=0;i<300;i++)Simulation.Tick(w);
        Check(m.Time==time && before==State(),"empty pause");
        p=w.Connect("a",true);
        for(int i=0;i<600;i++)Simulation.Tick(w);
        Check(m.Time>time && Members().All(t=>t.Rival!.ReportUntil==0 && t.Rival.Heard==0),"expiry");
        long sequence=team.History!.Sequence;
        w.Enter(p,m);Simulation.Tick(w);
        Log(new {m.Time,ids,current=Members().Select(t=>t.Rival!.PersistentId),events=team.History!.Events.TakeLast(8).Select(e=>e.Kind)});
        Check(ids.SequenceEqual(Members().Select(t=>t.Rival!.PersistentId)) &&
            team.History.Events.Any(e=>e.Sequence>sequence && e.Kind=="observed"),"return");
        Salvage.CheckWorld(w);Log(new {m.Time,after=State()});
        string returned=State();
        save.File.Write(w,true);w=save.File.Read();m=w.Maps[district];
        Check(returned==State() && Members().All(t=>t.Rival!.ReportUntil==0 && t.Rival.Heard==0 &&
            t.Rival.ReservedUntil==0 && t.Rival.AidTarget==null),"stale state after return and reload");
        Salvage.CheckWorld(w);
        var log=Environment.GetEnvironmentVariable("SDVIG_2031_LOG");
        if(string.IsNullOrWhiteSpace(log)){Ai2031.Run([]);return;}
        var lines=File.ReadAllLines(log);
        Log(new {log,sha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(log)))});
        foreach(string id in new[]{"2805","2901","2909","2910","2911","2912","2913","3003","3004","3007"})
            Check(lines.Any(line=>line.Trim()=="PASS AC-"+id),"2031 AC-"+id);
    }
}



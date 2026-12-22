using Sdvig;
using System.Text.Json;

internal static partial class Ai2032
{
    static void LateWitnesses()
    {
        List<string> failures=[];
        foreach(bool wall in new[]{true,false})
        foreach(string timing in new[]{"hidden","early","late"})
        {
            var s=new Scene(4);s.P.Arriving=true;
            var c=s.C;var d=s.M.Targets[3];var leader=s.A.Rival!.PersistentId;
            s.B.X=17;c.X=wall?14:47;d.X=wall?14:48;d.Z=17;
            if(wall)s.M.Blocks.Add(new(15,16,.25,6,4));
            foreach(var t in s.M.Targets)
            {
                var r=t.Rival!;r.Experience=.9;r.PsychSeed=1;r.Traits=new(Attachment:.25);r.Ammo=5;
            }
            void Reveal()
            {
                if(wall)s.M.Blocks.Clear();
                else c.X=d.X=15;
            }
            void Kill(Target t){NpcBody.Strike(s.M,t,500,0,false);t.Rival!.React(s.M,t,s.P,500);}
            void Observe()=>Log(new {wall,timing,s.Tick,s.M.Time,s.Team.Commander,s.Team.ElectionAt,
                link=Rival.Link(s.M,c,d),survivors=new[]{c,d}.Select(t=>new {t.Id,t.X,t.Z,t.Hp,t.Rival!.Losses,
                    t.Rival.Mode,t.Rival.Morale,t.Rival.PlanReason,t.Rival.Focus,t.Rival.Role,t.Rival.Intent})});
            s.Step();Observe();
            Check(s.Team.Commander==s.A.Id && Rival.Link(s.M,s.A,s.B)=="voice" &&
                Rival.Link(s.M,s.B,c)=="" && Rival.Link(s.M,s.B,d)=="","initial witness separation");
            Kill(s.A);if(timing=="early")Reveal();s.Step();Observe();
            Check(s.R.Losses.Contains(leader) && s.Team.Commander==null && s.Team.ElectionAt>s.M.Time,"first witness");
            if(timing!="early")Check(new[]{c,d}.All(t=>t.Rival!.Losses.Count==0 &&
                t.Rival.Mode=="wait" && t.Rival.PlanReason==""),"premature alert");
            Kill(s.B);if(timing=="late")Reveal();
            for(int tick=1;tick<=600;tick++)
            {
                s.Step();
                if(tick is 1 or 60 or 600)Observe();
                if(tick==60 && timing!="hidden" && (s.Team.Commander!=c.Id || s.Team.ElectionAt!=0))
                    failures.Add($"wall={wall} {timing} election");
            }
            if(timing=="hidden")
            {
                Check(new[]{c,d}.All(t=>t.Rival!.Losses.Count==0 && t.Rival.Mode=="wait" &&
                    t.Rival.PlanReason=="" && t.Rival.Morale==1),"unseen deaths changed survivors");
                continue;
            }
            Check(c.Rival!.Losses.Contains(leader) && d.Rival!.Losses.Contains(leader) &&
                Rival.Link(s.M,c,d)=="voice","no observation after reveal");
            var start=Waypoint.At(d);
            s.P.Arriving=false;s.P.X=15;s.P.Z=26;c.Rival.Yaw=d.Rival!.Yaw=0;
            for(int i=1;i<=60;i++){s.Step();if(i is 1 or 30 or 60)Observe();}
            if(s.Team.Commander!=c.Id || c.Rival.Focus!=s.P.Id || d.Rival.Focus!=s.P.Id ||
                c.Rival.Role!="hold" || d.Rival.Role!="left" || d.X>=start.X || d.Z<=start.Z)
                failures.Add($"wall={wall} {timing} contact");
        }
        Check(failures.Count==0,"late succession "+string.Join(", ",failures));
    }

    static (World w,Sector m,Player p,Target a,Target b) ReviewWorld(CampaignChecks.TestWorld save)
    {
        string path=Environment.GetEnvironmentVariable("SDVIG_2031_COPY")??"artifacts/Forge2032/old2031.json";
        File.Copy(path+".sqlite",save.SavePath+".sqlite");
        var w=save.File.Read();var m=w.Maps.Values.Single(x=>x.Region==1);
        var p=w.Connect("a",true);if(p.Zone!=m.Id)w.Enter(p,m);
        p.Arriving=true;
        return (w,m,p,m.Targets.Single(t=>t.Rival is {Team:1,Place:0}),m.Targets.Single(t=>t.Rival is {Team:1,Place:1}));
    }

    static void HiddenCommander()
    {
        List<string> control=[];
        int divergence=0;
        foreach(bool kill in new[]{false,true})
        {
            using var save=new CampaignChecks.TestWorld();
            var (w,m,p,a,b)=ReviewWorld(save);var team=m.Patrols![0];var r=b.Rival!;
            a.X=40;a.Z=40;
            Check(Rival.Link(m,a,b)=="","unexpected link");
            if(kill){NpcBody.Strike(m,a,500,0,false);a.Rival!.React(m,a,p,500);Salvage.Retire(w,m,a);}
            for(int tick=1;tick<=52;tick++)
            {
                Simulation.Tick(w);
                var frame=new {tick,m.Time,b.X,b.Z,r.Mode,r.PlanReason,r.Role,r.Heard,r.Stress,r.Morale,
                    r.EmotionSignal,r.Losses,team.Commander,team.ElectionAt,link=Rival.Link(m,a,b)};
                if(tick is 1 or 2 or 50 or 52)Log(new {kill,frame});
                string value=JsonSerializer.Serialize(frame);
                if(!kill)control.Add(value);
                else if(value!=control[tick-1] && divergence==0)divergence=tick;
            }
            if(!kill)continue;
            Check(r.Losses.Count==0 && r.Heard==0 && Rival.Link(m,a,b)=="","signal before observation");
            // Move the surviving observer to the fallen commander, within close visual range.
            b.X=a.X+1;b.Z=a.Z;b.Y=a.Y;
            for(int i=0;i<55;i++)
            {
                Simulation.Tick(w);
                if(i is 0 or 1 or 54)Log(new {step=53+i,m.Time,r.Losses,r.EmotionSignal,r.EmotionSource,team.Commander,team.ElectionAt});
            }
            Check(divergence==0,"hidden commander changed behavior at tick "+divergence);
            Check(r.Losses.Contains(a.Rival!.PersistentId) && r.EmotionSignal=="loss:sight" &&
                team.Commander==b.Id,"no election after seeing commander");
        }
    }

    static void FrozenOrders()
    {
        List<string> failures=[];
        foreach(int pressure in new[]{-1,0,1})
        {
            var s=new Scene();s.Threat();
            foreach(var t in s.M.Targets)t.Rival!.PsychSeed=1;
            if(pressure>=0)s.M.Targets[pressure].Rival!.Stress=.99;
            var affected=pressure<0?null:s.M.Targets[pressure];
            var initial=affected==null?default:Waypoint.At(affected);
            bool resumed=false;
            for(int step=1;step<=55;step++)
            {
                s.Step();
                var leader=s.A.Rival!;var wing=s.C.Rival!;
                if(step is 1 or 6 or 26 or 28 or 55)s.Trace("freeze-"+pressure);
                if(pressure<0)
                {
                    if(step==6)Check(s.R.Flanking && wing.Flanking && s.B.X<14 && s.C.X>18,"control did not encircle");
                    continue;
                }
                var mind=affected!.Rival!;
                if(step==1)Check(mind.Mode=="freeze" && mind.FreezeUntil>s.M.Time && !mind.WeaponLost,"no panic");
                if(mind.FreezeUntil>s.M.Time)
                {
                    bool issued=pressure==0
                        ? s.R.Flanking || wing.Flanking || s.R.Intent is "encircle" or "flank" || wing.Intent is "encircle" or "flank"
                        : leader.Intent=="encircle" || wing.Intent=="encircle" || mind.Flanking;
                    if(issued || Waypoint.At(affected)!=initial)failures.Add($"{pressure}@{step}");
                }
                else if(mind.Mode!="freeze" && leader.Intent=="encircle" && (s.R.Flanking || wing.Flanking))resumed=true;
            }
            if(pressure>=0 && !resumed)failures.Add($"no recovery {pressure}");
        }
        Check(failures.Count==0,"unavailable participants "+string.Join(",",failures));
    }

    static void ExpireWhileUnavailable()
    {
        List<string> failures=[];
        foreach(string branch in new[]{"control","surrender","unarmed","unconscious","dead"})
        {
            using var save=new CampaignChecks.TestWorld();
            var (w,m,p,a,b)=ReviewWorld(save);var r=b.Rival!;
            if(branch=="surrender"){b.Hp=30;r.Morale=.1;}
            if(branch=="unarmed"){r.Stress=.99;r.PsychSeed=Seed(62);}
            NpcBody.Strike(m,a,6,3,false);a.Rival!.React(m,a,p,6);
            Check(r.Heard!=0 && r.Evidence!=null && r.HelpFrom==a.Id,"missing signal "+branch);
            if(branch=="unconscious")
            {
                NpcBody.Strike(m,b,25,3,false);NpcBody.Strike(m,b,25,4,false);
                Check(b.Condition!.Unconscious,"no unconscious state");
                b.Condition.Clock=6;
            }
            if(branch=="dead"){NpcBody.Strike(m,b,500,0,false);Salvage.Retire(w,m,b);}
            string Snapshot()=>JsonSerializer.Serialize(new {branch,m.Time,r.Mode,r.Surrendered,r.WeaponLost,r.Evidence,
                r.Heard,r.ReportUntil,r.HelpFrom,r.HelpReply,r.HelpUntil,r.Contacts,r.Memory,b.Hp});
            Log(new {before=Snapshot()});
            Simulation.Tick(w);

            var paused=Snapshot();w.Online.Remove(p.Id);
            for(int i=0;i<240;i++)Simulation.Tick(w);
            Check(paused==Snapshot(),"empty pause "+branch);w.Online.Add(p.Id);
            bool Expired()=>r.Evidence==null && r.Heard==0 && r.ReportUntil==0 && r.HelpFrom==null &&
                r.HelpUntil==0 && r.HelpReply=="" && r.Contacts.Count==0;
            for(int tick=2;tick<=240;tick++)
            {
                Simulation.Tick(w);
                if(tick==30 && branch=="surrender")Check(r.Surrendered,"no surrender");
                if(tick==30 && branch=="unarmed")Check(r.WeaponLost,"no weapon loss");
                if(tick!=160 && tick!=240)continue;
                Log(new {tick,state=Snapshot()});
                if(!Expired())failures.Add($"{branch}@{tick}");
            }
            save.File.Write(w,true);w=save.File.Read();m=w.Maps[m.Id];b=m.Targets.Single(t=>t.Id==b.Id);r=b.Rival!;
            Log(new {reload=Snapshot()});
            if(!Expired())failures.Add(branch+" reload");
        }
        Check(failures.Count==0,"stale signals "+string.Join(",",failures));
    }
}


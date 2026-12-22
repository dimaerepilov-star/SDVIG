using static Sdvig.Simulation;

namespace Sdvig;

public sealed partial class Rival
{
    // One observer's short-lived cue, never a link to a player's current transform.
    public bool Surrendered {get;set;}
    public int MercyWitness {get;set;}
    public int SparedBy {get;set;}
    public bool GreetedBenefactor {get;set;}

    void AwaitMercy(Sector map,Target target,IEnumerable<Player> players)
    {
        Mode=SparedBy==0?"surrender":"spared";
        Gesture=Math.Max(0,Gesture-Step);
        if(SparedBy!=0)
        {
            var friend=players.FirstOrDefault(p=>p.Id==SparedBy && p.Zone==map.Id);
            if(friend==null || Physics.Distance(friend.X,friend.Z,target.X,target.Z)>=7)
            {
                GreetedBenefactor=false;
                return;
            }
            if(friend.Down || friend.Arriving || GreetedBenefactor && Gesture<=0 ||
                Physics.Distance(friend.X,friend.Z,target.X,target.Z)>3 ||
                Physics.Wall(map,target.X,target.Y,target.Z,friend.X-target.X,
                    friend.Feet+friend.EyeHeight-target.Y,friend.Z-target.Z,1)<.999)return;
            Face(friend.X-target.X,friend.Z-target.Z);
            if(!GreetedBenefactor)
            {
                Stress=Math.Max(0,Stress-.06);
                Morale=Math.Min(1,Morale+.04);
                Emotion(map,target,friend.Id,"benefactor");
                int previous=Event;
                Say(map,"greet");
                GreetedBenefactor=Event!=previous;
            }
            return;
        }
        foreach(var player in players)
        {
            if(player.Zone!=map.Id || player.Down || player.Arriving)continue;
            double distance=Physics.Distance(player.X,player.Z,target.X,target.Z);
            if(MercyWitness==0 && distance<=3 &&
                Physics.Wall(map,target.X,target.Y,target.Z,player.X-target.X,
                    player.Feet+player.EyeHeight-target.Y,player.Z-target.Z,1)>=.999)
                MercyWitness=player.Id;
            if(player.Id==MercyWitness && distance>=7)
            {
                SparedBy=player.Id;Mode="spared";Say(map,"spared");
                return;
            }
        }
    }

    public double ReportUntil {get;set;}
    public int Suspect {get;set;}
    [System.Text.Json.Serialization.JsonInclude] internal int trackedCandidate;
    public int Recent {get;set;}
    public string Reaction {get;set;}="";
    public int Event {get;set;}
    public double At {get;set;}
    public double Morale {get;set;}=1;
    public double EvaluateAt {get;set;}
    public bool Flanking {get;set;}
    public Waypoint Goal {get;set;}
    public int Level {get;set;}

    internal bool AtEase(Sector m)=>!Surrendered && Focus==0 && Memory<=0 && Notice<=0 && Follow<=0 && Reload<=0 &&
        m.Time>=TrustUntil && m.Time>=Startle && m.Time>=Calm && m.Time>=Hesitate;

    internal void Say(Sector map,string line,double duration=1.18)
    {
        // Ordinary conversation must never silence a fresh reaction.
        bool chatter=Reaction is "greet" or "reply" or "rest" or "check" or "round" or "supply";
        if(line is not ("surrender" or "spared") && map.Time<At+1.9 && Event>0 && !chatter)return;
        Reaction=line;At=map.Time;Event++;Gesture=duration;
    }
    internal void Signal(Sector m,Target t,int suspect,Waypoint observed,bool sighting,bool gunshot=false)
    {
        if(!gunshot && !sighting && Focus==0)Remember(m,t,"hurt",0,observed,.65,3.6);
        if(m.Time<Called)return;
        Called=m.Time+7+.31*(t.Id%4);
        Say(m,gunshot || sighting?"alarm":"hurt");
        if(!gunshot && Evidence==null)
            Remember(m,t,"sight",suspect,observed,1,3.7);
        ShareEvidence(m,t);
    }

    // Recipient-local blackboard. A relay forwards the original immutable observation.
    public void ShareEvidence(Sector m,Target sender)
    {
        if(sender.Rival!=this || !m.Targets.Contains(sender) || sender.Hp<=0 || Surrendered ||
            sender.Condition?.Unconscious==true || Evidence is not {} report || report.Until<=m.Time)return;
        foreach(var other in m.Targets)
        {
            if(other==sender || other.Id==report.Source || other.Hp<=0 || other.Condition?.Unconscious==true ||
                other.Rival is not {Team:>0,Surrendered:false} listener)continue;
            string channel=Link(m,sender,other,listener.Team==Team?22:14);
            if(channel=="")continue;
            if(listener.Team==Team)listener.TrackContact(report,m.Time);
            if(listener.Focus!=0 ||
                listener.Evidence is {} prior && prior.Until>m.Time && (prior.Observed>=report.Observed ||
                    listener.Heard==0 && prior.Kind=="sight"))continue;
            // Other patrols can hear a nearby shout, not the team's identified target.
            if(listener.Team!=Team && Heard!=0)continue;
            var delivered=listener.Team==Team || report.Subject==0 ? report :
                report with {Kind="alarm",Subject=0,X=sender.X,Z=sender.Z,Confidence=.5};
            listener.Heard=sender.Id+1;
            listener.Evidence=delivered;
            listener.SignalReason="report";
            listener.ReportUntil=report.Until;
            listener.Suspect=delivered.Subject;
            listener.LastX=delivered.X;listener.LastZ=delivered.Z;
            listener.Hesitate=Math.Min(report.Until,m.Time+.28+(other.Id%4)*.13);
            listener.Memory=report.Until-m.Time;
            listener.Notice=.31;
            listener.TrustUntil=report.Until;
            if(listener.Team==1 && m.Patrols is {Count:>0})m.Patrols[0].Record(m,"report",other.Id);
            m.PatrolTrace?.Event(m,"report",other.Id,new {source=sender.Id,channel,listener.Focus,listener.Suspect,
                listener.LastX,listener.LastZ,listener.ReportUntil,report=delivered});
        }
    }

    Player? Observe(Sector m,Target t,IEnumerable<Player> players)
    {
        Player? candidate=null;
        double best=double.MaxValue;
        int seen=0;
        foreach(var p in players)
        {
            if(p.Zone!=m.Id || p.Down || p.Arriving)continue;
            double dx=p.X-t.X,dz=p.Z-t.Z;
            double dist=dx*dx+dz*dz;
            double radius=14+Level*1.35;
            if(dist>radius*radius)continue;
            bool walking=p.Keys.Forward!=0 || p.Keys.Right!=0;
            double audible=!walking?0:p.Sprint?10:p.Stance==0?4.7:1.55;
            bool facing=dist<2.8*2.8 || dx*Math.Sin(Yaw)+dz*Math.Cos(Yaw)>.37*Math.Sqrt(dist);
            if(!facing && dist>audible*audible)continue;
            if(Physics.Wall(m,t.X,t.Y,t.Z,dx,p.Feet+p.EyeHeight*.8064516129-t.Y,dz,1)<.999)continue;
            if(!facing)
            {
                if(Memory<.32 && Focus==0)
                {
                    LastX=Math.Round(p.X/3)*3;LastZ=Math.Round(p.Z/3)*3;
                    Memory=2.3;TrustUntil=m.Time+5;Remember(m,t,"steps",0,new(LastX,LastZ),.4,2.3);
                    Say(m,"listen",.6);
                }
                continue;
            }
            seen++;
            if(Focus!=0 && Notice>=1)TrackContact(new("sight",t.Id,m.Time,1,m.Time+3.7,p.Id,p.X,p.Z));
            double score=dist*(Focus==p.Id?.3:1);
            if(score<best){best=score;candidate=p;}
        }
        Witnesses=seen;
        if(candidate==null)
        {
            Notice=Math.Max(0,Notice-Step*.63);
            if(Focus>0 && Memory>0){Recent=Focus;SignalReason="lost";TrustUntil=m.Time+8.5;Say(m,"lost");}
            return null;
        }
        if(trackedCandidate!=candidate.Id && Suspect!=candidate.Id)
        {
            trackedCandidate=candidate.Id;Suspect=0;
            Notice=0;
        }
        if(Focus!=candidate.Id && Notice<1)
        {
            Notice=Math.Min(1,Notice+Step*(1.12+.128*Level)*(candidate.Stance==0?1:.71)*(best<16?1.66:1));
            LastX=candidate.X;LastZ=candidate.Z;
            Memory=2.4;
            if(Notice<1){Remember(m,t,"movement",0,new(LastX,LastZ),Notice,2.4);return null;}
        }
        Suspect=trackedCandidate=candidate.Id;
        Remember(m,t,"sight",candidate.Id,new(candidate.X,candidate.Z),1,3.7);
        if(Focus!=candidate.Id)
        {
            Heard=0;
            Signal(m,t,candidate.Id,new(candidate.X,candidate.Z),true);
        }
        TrustUntil=m.Time+9;
        m.Patrols![Team-1].BusyUntil=m.Time+4;
        return candidate;
    }

    public void React(Sector m,Target t,Player p,int amount)
    {
        if(t.Hp<=0)
        {
            foreach(var mate in m.Targets)
                if(mate!=t && mate.Hp>0 && mate.Condition?.Unconscious!=true &&
                    mate.Rival is {Surrendered:false} a && a.Team==Team)
                    a.WitnessLoss(m,mate,t);
            return;
        }
        SignalReason="hurt";
        Stress=Math.Min(1,Stress+(Focus==0?.23:.14)+.002*amount);
        Composure=Math.Max(0,Composure-.1*(1-.5*Experience));
        Morale=Math.Max(.05,Morale-.18-.001*amount);
        double impairment=t.Condition?.TreatableZone() switch {0=>.16,3 or 4=>.1,5 or 6=>.06,_=>0};
        Startle=Math.Max(Startle,m.Time+ReactionDelay(.14)+impairment);
        foreach(var mate in m.Targets)
            if(mate!=t && mate.Hp>0 && mate.Condition?.Unconscious!=true &&
                mate.Rival is {Surrendered:false} a && a.Team==Team)
                a.WitnessInjury(m,mate,t);
        if(Focus==0)
        {
            Memory=3.6;
            // The disturbance belongs to this part of the level, not to an unseen source.
            LastX=t.X;LastZ=t.Z;TrustUntil=m.Time+8;
        }
        Signal(m,t,Focus,new(LastX,LastZ),false);
        RequestHelp(m,t);
    }

    internal void ExpireReport(Sector m,Target t,Patrol team)
    {
        if(HelpUntil>0 && m.Time>=HelpUntil){HelpUntil=0;HelpFrom=null;HelpReply="";HelpPoint=default;}
        if(m.Time>=ClarifyAt)ClarifyAt=0;
        if(Contacts.Count>0)
            foreach(var pair in Contacts)
                if(pair.Value.Until<=m.Time)Contacts.Remove(pair.Key);
        if(!Contacts.ContainsKey(uncertainContact))ClarifyAt=0;
        if(Evidence is {} known && m.Time>=known.Until)
        {
            Evidence=null;SignalReason="expired";
            if(Focus==0){Memory=0;Suspect=0;Notice=0;}
        }
        if(ReportUntil>0 && m.Time>=ReportUntil)
        {
            bool indirect=Heard>0 || Suspect==0;
            ReportUntil=0;Heard=0;Hesitate=0;
            if(indirect && Focus==0){Suspect=0;Memory=0;Notice=0;}
            team.Record(m,"expired",t.Id);
        }
    }

    bool Pause(World w,Sector m,Target t,Patrol team,IEnumerable<Player> players)
    {
        Gesture=Math.Max(0,Gesture-Step);
        Level=Math.Clamp((t.Origin+1)/2+(w.Rules?.Difficulty??1),0,6);
        Mood=(int)((uint)(t.Id*71+m.Seed)%3);
        if(Heard>0 && Hesitate>0)
        {
            Hesitate=0;Face(LastX-t.X,LastZ-t.Z);
            Say(m,"heard");
            ShareEvidence(m,t);
        }
        if(t.Chief==null && Morale<.22 && Resolve<.27 && (WeaponLost || t.Hp<t.MaxHp*.5) && (Focus!=0 || Memory>0))
        {
            int? held=t.HeldWeapon?.Id;
            if(!WeaponLost)SurrenderCache=Salvage.Disarm(w,m,t);
            Surrendered=true;
            Mode="surrender";Focus=0;Memory=0;Wind=0;Follow=0;Reload=0;
            if(held is int id)team.Record(m,"surrender",t.Id,new(id,null,0,0));
            ForgetPath();
            CancelFlank(t);
            Say(m,"surrender");
            if(m.PatrolTrace is {} trace)
            {
                var drop=m.Caches?.Find(c=>c.Id==SurrenderCache);
                trace.Event(m,"surrender",t.Id,new {Team,t.Hp,Morale,SurrenderCache,
                    held,weapon=drop?.Items.FirstOrDefault()?.Id,Event});
            }
            w.Changed=true;
            return true;
        }
        if(WeaponLost)
        {
            Mode="retreat";Wind=0;Follow=0;Focus=0;Memory=Math.Max(0,Memory-Step);
            Walk(m,t,players,team.Stops[(team.Index+team.Stops.Length-1)%team.Stops.Length],2.96,.6);
            return true;
        }
        if(Panic(w,m,t))return true;
        if(Resolve<.24 && t.Chief==null && m.Time>=Recover && (Focus!=0 || Memory>0))
        {
            Recover=m.Time+10;
            Calm=m.Time+3.4;
            Focus=0;Memory=0;Wind=0;
            Say(m,"back");
        }
        if(m.Time<Calm)
        {
            Mode="retreat";
            Walk(m,t,players,team.Stops[(team.Index+team.Stops.Length-1)%team.Stops.Length],2.96,.6);
            return true;
        }
        return false;
    }

    internal void CancelFlank(Target t)
    {
        if(!Flanking)return;
        Flanking=false;Goal=Waypoint.At(t);EvaluateAt=0;ReservedUntil=0;
        ForgetPath();
        if(Mode=="shift")Mode="watch";
    }

    [System.Text.Json.Serialization.JsonInclude] internal bool heardVacancy;

    Target? Command(Sector map,Patrol team,Target observer)
    {
        if(team.Commander==null && team.ElectionAt==0)
            team.Commander=map.Targets.Find(t=>t.Rival?.Team==team.Id && t.Rival.Place==0)?.Id;
        if(team.Commander is int id)
        {
            var leader=map.Targets.Find(t=>t.Id==id && t.Rival?.Team==team.Id);
            if(leader is {Hp:>0,Rival.Surrendered:false,Rival.WeaponLost:false} && leader.Condition?.Unconscious!=true)
                return observer==leader || Link(map,leader,observer)!=""?leader:null;
            // A missing commander can only be reported by a witness, a recipient of
            // that report, or someone expecting the next response on a live channel.
            if(leader==null || observer==leader || FreezeUntil>map.Time ||
                !Losses.Contains(leader.Rival!.PersistentId) && !SeesMate(map,observer,leader) &&
                !(orderedBy==id && Link(map,leader,observer)!=""))return null;
            if(leader.Rival.PersistentId==Guid.Empty)leader.Rival.PersistentId=Guid.NewGuid();
            team.VacatedLeader=leader.Rival.PersistentId;
            team.Commander=null;
            team.ElectionAt=map.Time+1.5;
            foreach(var member in map.Targets)
                if(member.Rival is {} r && r.Team==team.Id && member.Hp>0 &&
                    member.Condition?.Unconscious!=true && !r.Surrendered &&
                    (member==observer || r.Losses.Contains(leader.Rival.PersistentId) || Link(map,observer,member)!=""))
                {
                    r.heardVacancy=true;
                    r.ClearOrder(member,"leaderLost");r.Way=-1;
                }
        }
        // The first witness can die before isolated members receive the news.
        // Match the actual predecessor, including after a reload or a change of command.
        if(!heardVacancy && team.VacatedLeader is Guid prior && FreezeUntil<=map.Time)
        {
            var former=map.Targets.Find(t=>t.Rival?.Team==team.Id && t.Rival.PersistentId==prior);
            bool seesLoss=former!=null && former!=observer && SeesMate(map,observer,former) &&
                (former.Hp<=0 || former.Condition?.Unconscious==true || former.Rival!.Surrendered || former.Rival.WeaponLost);
            if(Losses.Contains(prior) || seesLoss || map.Targets.Exists(t=>t.Hp>0 &&
                t.Condition?.Unconscious!=true && t.Rival is {heardVacancy:true,Surrendered:false} peer &&
                peer.Team==team.Id && peer.FreezeUntil<=map.Time && Link(map,t,observer)!=""))
            {
                heardVacancy=true;
                ClearOrder(observer,"leaderLost");Way=-1;
                map.PatrolTrace?.Event(map,"vacancy",observer.Id,new {prior,team.ElectionAt});
            }
        }
        if(map.Time<team.ElectionAt || team.ElectionAt>0 && !heardVacancy)return null;
        Target? next=null;
        double best=double.NegativeInfinity;
        foreach(var member in map.Targets)
        {
            if(member.Rival is not {} r || r.Team!=team.Id || member.Hp<=0 || r.Surrendered ||
                member.Condition?.Unconscious==true || r.WeaponLost || r.Calm>map.Time || r.FreezeUntil>map.Time ||
                r.Morale<.42 || member!=observer && Link(map,observer,member)=="")continue;
            double score=(member.Chief==null?0:4)+member.Origin*.4+r.Level*.2+r.Morale+
                (2-r.Place)*.2+r.Mood*.08+r.Experience+r.Traits.Discipline*.4+r.Traits.Courage*.3;
            foreach(var listener in map.Targets)
                if(listener.Hp>0 && listener.Condition?.Unconscious!=true &&
                    listener.Rival is {Surrendered:false} peer && peer.Team==team.Id &&
                    listener!=member && Link(map,member,listener)!="")
                    score+=peer.Bonds.GetValueOrDefault(r.PersistentId)*.5+(peer.Heard==member.Id+1 && peer.ReportUntil>map.Time?.2:0);
            if(next==null || score>best || score==best && member.Id<next.Id){next=member;best=score;}
        }
        team.Commander=next?.Id;
        if(next!=null)team.VacatedLeader=null;
        if(next!=null)
            foreach(var member in map.Targets)
                if(member.Rival is {} mind && mind.Team==team.Id)mind.heardVacancy=false;
        team.ElectionAt=next==null?map.Time+2:0;
        map.PatrolTrace?.Event(map,"election",next?.Id??-1,new {team.Id,team.Commander,score=next==null?0:best});
        return next;
    }

    bool SupportsFlank(Sector m,Target t,Target? leader,int opponent)
    {
        if(leader==null || leader==t || opponent==0 || Morale<.42 || Startle>m.Time || Calm>m.Time ||
            Surrendered || t.Hp<=0 || t.Condition?.Unconscious==true)return false;
        var ally=leader.Rival!;
        return ally.Focus==opponent && ally.FreezeUntil<=m.Time && FreezeUntil<=m.Time && ally.Startle<=m.Time && ally.Calm<=m.Time && ally.Reload<=0 &&
            Link(m,leader,t)!="";
    }

    // Keep only the last confirmed sighting. Sound and group reports never
    // supply a player's current transform or refresh this observation.
    readonly record struct CoverObservation(int Id,Waypoint Point,double Eye,double Until);
    CoverObservation? coverThreat;
    bool coverRoute;

    static bool Shielded(Sector map,Waypoint at,double feet,CoverObservation threat)
    {
        double dx=threat.Point.X-at.X,dz=threat.Point.Z-at.Z;
        bool Blocked(double y)=>Physics.Wall(map,at.X,y,at.Z,dx,threat.Eye-y,dz,1)<.999;
        // Patrol projectile hit regions use standing body heights.
        return Blocked(feet+1.05) && Blocked(feet+Physics.Eye);
    }

    bool Reachable(Sector map,Target actor,Waypoint point,out double floor)=>
        map.Paths.ForStance(Stance).SurfaceLine(Waypoint.At(actor),actor.Y-Physics.Eye,point,out floor);

    void SelectPosition(Sector m,Target t,CoverObservation threat,bool coverOnly=false)
    {
        Flanking=false;
        EvaluateAt=m.Time+1.26+.1*(t.Id%4);
        var here=Waypoint.At(t);
        var guess=threat.Point;
        double best=double.MaxValue;
        Goal=here;ReservedUntil=0;
        coverRoute=false;
        ForgetPath();
        for(int i=0;i<16;i++)
        {
            double angle=Math.Tau*(i%8)*.125+Place*.21;
            double length=i<8?2.16:4.7;
            var q=here.Offset(Math.Cos(angle)*length,Math.Sin(angle)*length);
            if(!SlotFree(m,t,q) || !Reachable(m,t,q,out var floor))continue;
            bool covered=Shielded(m,q,floor,threat);
            if(!covered && (coverRoute || coverOnly))continue;
            double score=Math.Abs(q.Distance(guess)-(Mood==1?7:9));
            foreach(var other in m.Targets)
                if(other!=t && other.Hp>0 && other.Rival is {} mate && mate.Team==Team &&
                    mate.Goal.Distance(q)<1.9)score+=12;
            if(covered && !coverRoute || score<best)
            {best=score;Goal=q;coverRoute=covered;}
        }
    }

    bool AtCover(Sector m,Target t,CoverObservation threat)=>
        Shielded(m,Waypoint.At(t),t.Y-Physics.Eye,threat);

    bool CoverGoalValid(Sector m,Target t,CoverObservation threat)=>
        SlotFree(m,t,Goal) && Reachable(m,t,Goal,out var floor) && Shielded(m,Goal,floor,threat);

    void Respond(Sector m,Target t,IEnumerable<Player> players,Player p)
    {
        if(Follow>0)return;
        var threat=new CoverObservation(p.Id,new(LastX,LastZ),p.Feet+p.EyeHeight,m.Time+Memory);
        bool changed=coverThreat?.Id!=p.Id;
        coverThreat=threat;
        if(Flanking)return;
        if(AtCover(m,t,threat)){Goal=Waypoint.At(t);ReservedUntil=m.Time+.5;coverRoute=true;Mode="cover";return;}
        if(changed || EvaluateAt<=m.Time ||
            (coverRoute ? !CoverGoalValid(m,t,threat) : !Reachable(m,t,Goal,out _)))
            SelectPosition(m,t,threat);
        if(coverRoute)ReservedUntil=m.Time+.5;
        if(Walk(m,t,players,Goal,2.38,coverRoute ? .025 : .49))
        {
            Mode="shift";
            if(AtCover(m,t,threat)){Goal=Waypoint.At(t);ReservedUntil=m.Time+.5;coverRoute=true;Mode="cover";}
        }
    }

    bool ContinueCover(Sector m,Target t,IEnumerable<Player> players)
    {
        if(!coverRoute || coverThreat is not {} threat || Memory<=0 || m.Time>=threat.Until)
        {coverRoute=false;ReservedUntil=0;return false;}
        if(!AtCover(m,t,threat))
        {
            if(EvaluateAt<=m.Time || !CoverGoalValid(m,t,threat))
                SelectPosition(m,t,threat,coverOnly:true);
            if(!coverRoute || !Walk(m,t,players,Goal,2.38,.025))
            {coverRoute=false;ReservedUntil=0;return false;}
        }
        Memory=Math.Max(0,Memory-Step);
        ReservedUntil=m.Time+.5;
        Mode=AtCover(m,t,threat)?"cover":"shift";
        return true;
    }
}

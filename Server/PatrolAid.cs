using System.Text.Json.Serialization;

namespace Sdvig;

public sealed partial class Rival
{
    // Persist an in-flight procedure with its item ID. Recheck all preconditions before resuming.
    [JsonInclude] public int? CarryTarget {get;private set;}
    [JsonInclude] public int? AidTarget {get;private set;}
    [JsonInclude] public double AidProgress {get;private set;}
    [JsonInclude] public int? AidGuard {get;private set;}
    [JsonInclude] public Waypoint? AidPost {get;private set;}
    [JsonInclude] internal double postYaw,nextPostSearch;
    [JsonInclude] internal int aidItem;
    [JsonInclude] internal double aidWaitUntil;

    static Rival? Assignment(Sector map,Target guard)=>
        map.Targets.Find(t=>t.Rival?.AidGuard==guard.Id)?.Rival;

    bool UsablePost(Sector map,Target self,Target patient,IEnumerable<Player> players,Waypoint post,double yaw)
    {
        var distance=post.Distance(Waypoint.At(patient));
        if(distance<1.65 || distance>6 || !Available(map,self,players,post,out _,out _) ||
            !map.Paths.ForStance(Stance).SurfaceLine(Waypoint.At(self),Floor(self),post,out var floor))return false;
        if(Physics.Wall(map,post.X,floor+Physics.Eye,post.Z,patient.X-post.X,
            patient.Y-floor-Physics.Eye,patient.Z-post.Z,1)<.999)return false;
        return Physics.Wall(map,post.X,floor+1.05,post.Z,Math.Sin(yaw),0,Math.Cos(yaw),2.1)<2.09;
    }

    Waypoint? FindPost(Sector map,Target self,Target patient,IEnumerable<Player> players,double yaw)
    {
        var here=Waypoint.At(self);
        if(UsablePost(map,self,patient,players,here,yaw))return here;
        for(int ring=1;ring<=4;ring++)
        for(int i=0;i<12;i++)
        {
            double angle=yaw+i*Math.Tau/12;
            var candidate=here.Offset(ring*Math.Sin(angle),ring*Math.Cos(angle));
            if(UsablePost(map,self,patient,players,candidate,yaw))return candidate;
        }
        return null;
    }

    bool CoverAid(Sector map,Target self,Rival? assigned,IEnumerable<Player> players)
    {
        if(AidTarget.HasValue || Morale<.45 || Ammo<=0 || !AtEase(map) ||
            self.Condition?.TreatableZone()>=0)return false;
        foreach(var medic in map.Targets)
        {
            if(medic.Rival is not {} helper || helper.Team!=Team || helper==this || assigned!=null && assigned!=helper ||
                helper.AidTarget is not int id || id==self.Id || helper.AidGuard.HasValue && helper.AidGuard!=self.Id)continue;
            var patient=map.Targets.Find(t=>t.Id==id && t.Hp>0);
            if(patient==null || Waypoint.At(self).Distance(Waypoint.At(patient))>10 ||
                Math.Abs(patient.Y-self.Y)>1.4 || Physics.Wall(map,self.X,self.Y,self.Z,
                    patient.X-self.X,patient.Y-self.Y,patient.Z-self.Z,1)<.999)continue;
            if(map.Targets.Exists(t=>t.Rival?.AidTarget==self.Id))return false;
            if(assigned==null || helper.AidPost==null && map.Time>=helper.nextPostSearch ||
                helper.AidPost is {} old && !UsablePost(map,self,patient,players,old,helper.postYaw))
            {
                helper.nextPostSearch=map.Time+.6;
                helper.postYaw=Math.Atan2(self.X-patient.X,self.Z-patient.Z);
                helper.AidPost=FindPost(map,self,patient,players,helper.postYaw);
            }
            if(helper.AidPost is {} post && Waypoint.At(self).Distance(post)>.18)
            {
                if(!Walk(map,self,players,post,2.38,.18)){helper.AidPost=null;return false;}
                helper.AidGuard=self.Id;Mode="shift";
                return true;
            }
            if(helper.AidPost==null && Waypoint.At(self).Distance(Waypoint.At(patient))>6)return false;
            helper.AidGuard=self.Id;
            Face(self.X-patient.X,self.Z-patient.Z);
            Mode="cover";
            return true;
        }
        return false;
    }

    void TraceAid(Sector map,string kind,string reason,int? affected=null)
    {
        if(AidTarget is not int patient || map.PatrolTrace is not {} trace)return;
        var medic=map.Targets.Find(t=>t.Rival==this);
        if(medic!=null)trace.Event(map,kind,medic.Id,new {Team,patient,AidGuard,AidPost,AidProgress,
            item=aidItem,reason,affected});
    }

    void StopAid(Sector map,string reason,int? affected=null)
    {
        TraceAid(map,"aidEnd",reason,affected);
        CarryTarget=null;AidTarget=null;AidGuard=null;AidPost=null;AidProgress=0;aidItem=0;
        if(Mode is "assist" or "aidApproach" or "carry" or "selfAid")Mode="watch";
    }

    internal static void InterruptAid(Sector map,Target threatened,string reason)
    {
        threatened.Rival?.StopAid(map,reason,threatened.Id);
        foreach(var mate in map.Targets)
            if(mate.Rival is {} helper && (helper.AidTarget==threatened.Id || helper.AidGuard==threatened.Id))
                helper.StopAid(map,reason,threatened.Id);
    }

    static bool QuietForAid(Rival r,Sector map)=>r.Focus==0 && r.Notice<=0 &&
        (r.Startle==0 || map.Time>=r.Startle+1) && map.Time>=r.Calm && !r.Surrendered;

    Target? AidCandidate(Sector map,Target self,out string denial)
    {
        denial="";
        if(map.Time<aidWaitUntil || !QuietForAid(this,map) || !AtEase(map) || Morale<.45 || Supplies==null)
        {
            // A fresh cue interrupts the team procedure even before identification.
            // Missing equipment, low morale and a lost patient remain ordinary failures.
            bool threat=Evidence is {} cue && cue.Until>map.Time &&
                SignalReason is "gunshot" or "steps" or "movement" or "report";
            denial=threat?"allyUnderThreat":"medicUnavailable";
            return null;
        }
        foreach(var mate in map.Targets)
        {
            if(mate.Hp<=0 || mate.Rival is not {} ally || ally.Team!=Team || ally.Surrendered ||
                ally.Focus==0 && (ally.Notice<=0 || ally.Heard!=0) && ally.Startle<=map.Time || Waypoint.At(self).Distance(Waypoint.At(mate))>8)continue;
            if(Physics.Wall(map,self.X,self.Y,self.Z,mate.X-self.X,mate.Y-self.Y,mate.Z-self.Z,1)>=.999)
            {denial="allyUnderThreat";return null;}
        }
        Target? patient=null;
        double nearest=double.MaxValue;
        foreach(var mate in map.Targets)
        {
            if(mate!=self && mate.Rival?.AidTarget!=null || Assignment(map,mate)!=null || mate.Hp<=0 || mate.Rival is not {} r || r.Team!=Team ||
                HelpFrom==mate.Id && HelpReply=="refuse" && HelpUntil>map.Time ||
                mate.Condition is not {} injury || (!injury.Unconscious && (!QuietForAid(r,map) ||
                    injury.TreatableZone()<0 || Supplies.Total("aid")==0)) ||
                injury.Unconscious && (Stance!=0 || Lift>0 || Vertical!=0 || Reload>0) ||
                AidTarget.HasValue && AidTarget!=mate.Id)continue;
            double distance=Waypoint.At(self).Distance(Waypoint.At(mate));
            double priority=distance+(mate==self && self.Hp>self.MaxHp*.7?8:0);
            if(distance>=8 || priority>=nearest || Math.Abs(self.Y-mate.Y)>1.4 ||
                Physics.Wall(map,self.X,self.Y,self.Z,mate.X-self.X,mate.Y-self.Y,mate.Z-self.Z,1)<.999 ||
                map.Targets.Any(t=>t!=self && t.Rival?.AidTarget==mate.Id))continue;
            nearest=priority;patient=mate;
        }
        if(patient==null)denial="patientUnavailable";
        else if(patient.Condition?.Unconscious==true)return patient;
        else if(CarryTarget.HasValue){denial="awake";return null;}
        else if(AidTarget.HasValue && !Supplies.Contains("aid",aidItem) ||
            !Supplies.Items.Any(i=>i.Key=="aid" && i.Owner==0 && i.Id>0 && i.Qty>0))
        {denial="itemUnavailable";return null;}
        return patient;
    }

    bool AidMate(World world,Sector map,Target self,IEnumerable<Player> players,Target patient)
    {
        double nearest=Waypoint.At(self).Distance(Waypoint.At(patient));
        if(patient.Condition?.Unconscious==true)
        {
            AidTarget=patient.Id;
            if(nearest>1.55)
            {
                if(!Walk(map,self,players,Waypoint.At(patient),2.16,1.3)){StopAid(map,"approachBlocked");return false;}
                Mode="aidApproach";return true;
            }
            var team=map.Patrols![Team-1];
            var stop=team.Stops[(team.Index+team.Stops.Length-1)%team.Stops.Length];
            if(CarryTarget==null){CarryTarget=patient.Id;TraceAid(map,"carryStart","unconscious");}
            Mode="carry";
            if(Waypoint.At(self).Distance(stop)>.6 && !Walk(map,self,players,stop,ActorActions.WalkSpeed*.68,.6))
            {StopAid(map,"carryBlocked");return false;}
            patient.X=self.X;patient.Y=self.Y;patient.Z=self.Z;
            world.Changed=true;
            return true;
        }
        if(AidTarget==null)
        {
            var kit=Supplies!.Items.FirstOrDefault(i=>i.Key=="aid" && i.Owner==0 && i.Id>0 && i.Qty>0);
            if(kit==null)return false;
            aidItem=kit.Id;AidTarget=patient.Id;
            TraceAid(map,"aidStart","assigned");
        }
        if(!Supplies!.Contains("aid",aidItem)){StopAid(map,"itemUnavailable");return false;}
        if(nearest>1.55)
        {
            AidProgress=0;
            if(!Walk(map,self,players,Waypoint.At(patient),2.16,1.3)){StopAid(map,"approachBlocked");return false;}
            Mode="aidApproach";return true;
        }
        if(patient!=self)Face(patient.X-self.X,patient.Z-self.Z);
        Mode=patient==self?"selfAid":"assist";
        AidProgress+=Simulation.Step;
        if(AidProgress<2.6)return true;
        var body=patient.Condition!;
        int zone=body.TreatableZone();
        if(zone>=0 && ActorActions.Use(Supplies,"aid",aidItem))
        {
            int gain=Math.Min(34,100-body.Zones[zone]);
            body.Zones[zone]+=gain;
            patient.Hp=Math.Min(patient.MaxHp,patient.Hp+(gain+1)/2);
            if(body.Zones[zone]>=70)body.Serious=Math.Max(0,body.Serious-1);
            body.TreatedHit=body.Hits;
            world.Changed=true;
            StopAid(map,"completed");
            return true;
        }
        StopAid(map,"treatmentUnavailable");return false;
    }
}

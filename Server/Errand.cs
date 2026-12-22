namespace Sdvig;

// Group knowledge is a dated observation. A change to a distant cache does
// not update the observation until somebody sees it again.
public sealed class GroupBoard
{
    public sealed record Report(int Source,int Box,int Revision,Waypoint Location,int Expires);
    Report? report;

    public void Observe(int source,Cache box,int until) =>
        report=new(source,box.Id,box.Revision,new(box.X,box.Z),until);

    public Report? Read(int tick)=>report is { } r && tick<r.Expires?r:null;
}

public enum ErrandGoal { Wait, Collect, Return }
public readonly record struct Choice(int Tick,int Actor,int? Source,double Stress,double Composure,double Morale,
    double Collect,double Return,ErrandGoal Previous,ErrandGoal Goal,string Reason);

public sealed partial class Rival
{
    // First non-combat behaviour tree. Only selected by the isolated district
    // scenario until persistent residents have their own inventory in campaign.
    public sealed class Errand
    {
        public ErrandGoal Goal {get;private set;}
        public bool Finished {get;private set;}
        public bool Collected {get;private set;}
        public int? BlockedRevision {get;private set;}
        int blockedBox;
        public Action<Choice>? Changed {get;init;}

        public void Step(int tick,Sector scene,Target actor,IEnumerable<Player> players,GroupBoard group,
            Backpack bag,Waypoint home,double stress,double composure)
        {
            if(Finished)return;
            var mind=actor.Rival ?? throw new InvalidOperationException("Missing NPC");
            var report=group.Read(tick);
            double pressure=Math.Clamp(stress,0,1)*(1-.5*Math.Clamp(composure,0,1));
            bool known=report!=null && (report.Box!=blockedBox || report.Revision!=BlockedRevision);
            double collect=known && !Collected ? (1-pressure)*mind.Morale+(Goal==ErrandGoal.Collect ? .05 : 0) : 0;
            double back=Collected?2:pressure;
            var next=back>.15 && back>=collect ? ErrandGoal.Return :
                collect>.15 ? ErrandGoal.Collect : ErrandGoal.Wait;
            if(Goal!=next)
            {
                string reason=Collected?"cargo":next==ErrandGoal.Return?"stress":
                    report==null?"expired":!known?"stale_or_full":next==ErrandGoal.Wait?"low_morale":"report";
                Changed?.Invoke(new(tick,actor.Id,report?.Source,stress,composure,mind.Morale,
                    collect,back,Goal,next,reason));
                Goal=next;
                mind.path.Clear();
                mind.cursor=0;
                mind.routeAfter=0;
            }

            // Selector: wait, return home, or approach, recheck and collect.
            if(Goal==ErrandGoal.Wait){mind.Speed=0;return;}
            var destination=Goal==ErrandGoal.Return?home:report!.Location;
            if(Waypoint.At(actor).Distance(destination)>.35)
            {
                mind.Walk(scene,actor,players,destination,2,.35);
                return;
            }
            mind.Speed=0;
            if(Goal==ErrandGoal.Return){Finished=true;return;}
            var box=scene.Caches?.Find(c=>c.Id==report!.Box);
            if(box!=null && Waypoint.At(actor).Distance(new(box.X,box.Z))<=.35 &&
                scene.Paths.ForStance(mind.Stance).SurfaceLine(Waypoint.At(actor),actor.Y-Physics.Eye,new(box.X,box.Z),out var floor) && Math.Abs(floor-box.Y)<.32 &&
                ActorActions.Take(bag,box,report!.Revision,null,false,true)==ActorActions.Pickup.Taken)
                Collected=true;
            else
            {
                blockedBox=report!.Box;
                BlockedRevision=report.Revision;
            }
        }
    }
}

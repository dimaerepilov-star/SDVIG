namespace Sdvig;

public sealed partial class Patrol
{
    // Shots counts rays, so use a change only once per player and simulation step.
    readonly Dictionary<int,int> observedShots=[];
    internal void HearPlayerShots(Sector map,IEnumerable<Player> players)
    {
        foreach(var p in players)
        {
            bool known=observedShots.TryGetValue(p.Id,out int before);
            observedShots[p.Id]=p.Shots;
            if(p.Zone!=map.Id || p.Arriving || p.Shots==0)continue;
            // On first observation (including reload), only a newly started firing cycle
            // is evidence. Entering a district also resets the player's shot counter.
            bool fresh=p.Cooldown>p.Stats.Delay/1000d-Simulation.Step+1e-9;
            if(map.Flights.Any(f=>f.Owner==p && f.Started==map.Time) ||
                fresh && (!known || before!=p.Shots))
                Gunshot(map,p.X,p.Feet+p.EyeHeight,p.Z,null);
        }
    }

    internal static void Gunshot(Sector map,double x,double y,double z,Target? shooter)
    {
        Target? caller=null;
        double closest=double.MaxValue;
        foreach(var t in map.Targets)
        {
            if(t==shooter || t.Hp<=0 || t.Condition?.Unconscious==true ||
                t.Rival is not {Team:>0,Surrendered:false,Focus:0} r ||
                r.Notice>0 || r.Memory>0 || r.ReportUntil>map.Time)continue;
            double dx=x-t.X,dy=y-t.Y,dz=z-t.Z;
            double distance=dx*dx+dy*dy+dz*dz;
            if(distance>24*24)continue;
            bool muffled=Physics.Wall(map,t.X,t.Y,t.Z,dx,dy,dz,1)<.999;
            if(muffled && distance>11*11)continue;
            // Direction is relative to this listener. Hearing supplies neither range
            // nor a player identity, even when several listeners hear the same shot.
            double bearing=Math.Round(Math.Atan2(dx,dz)/(Math.PI/4))*(Math.PI/4);
            r.LastX=Math.Clamp(t.X+4*Math.Sin(bearing),.4,map.Width-.4);
            r.LastZ=Math.Clamp(t.Z+4*Math.Cos(bearing),.4,map.Depth-.4);
            r.Heard=0;r.Suspect=0;r.Memory=3.6;r.ReportUntil=map.Time+3.6;
            r.Remember(map,t,"gunshot",0,new(r.LastX,r.LastZ),.6,3.6);
            r.TrustUntil=map.Time+4;r.Hesitate=map.Time+.25;
            if(distance<closest && r.Called<=map.Time){closest=distance;caller=t;}
        }
        if(caller?.Rival is {} speaker)
            speaker.Signal(map,caller,0,new(speaker.LastX,speaker.LastZ),false,true);
    }
}

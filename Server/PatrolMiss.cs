using System.Numerics;

namespace Sdvig;

public static partial class Simulation
{
    static void PatrolMiss(Sector map,Vector3 start,Vector3 end,Target? hit=null)
    {
        Vector3 segment=end-start;
        float length=segment.LengthSquared();
        if(length<.0001f)return;
        foreach(var t in map.Targets)
        {
            if(t==hit || t.Hp<=0 || t.Rival is not {Team:>0} r || r.Startle>map.Time || r.Surrendered)continue;
            var center=new Vector3((float)t.X,(float)t.Y,(float)t.Z);
            float along=Vector3.Dot(center-start,segment)/length;
            if(along<=0 || along>=1)continue;
            var point=start+segment*along;
            var gap=center-point;
            if(gap.LengthSquared()>1.44f || Physics.Wall(map,point.X,point.Y,point.Z,gap.X,gap.Y,gap.Z,1)<.999)continue;
            Rival.InterruptAid(map,t,"nearMiss");
            r.Stress=Math.Min(1,r.Stress+(r.Focus==0?.16:.09));
            r.Startle=map.Time+r.ReactionDelay(.25);
            r.Morale=Math.Max(.05,r.Morale-.08);
            r.SignalReason="nearMiss";
            if(r.Focus==0 && r.Memory<=0)r.Remember(map,t,"nearMiss",0,Waypoint.At(t),.9,.32);
            r.Wind=0;
            r.EvaluateAt=0;
        }
    }
}

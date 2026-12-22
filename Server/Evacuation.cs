namespace Sdvig;

public record Evacuation(int Id,double X,double Z,string Name)
{
    public double Y=>0;
    public double Radius=>2;

    internal static Evacuation[] Plan(Sector m)
    {
        if(m.Id<=0 || m.District==null)return [];
        if(m.Settlement is {} settlement)
        {
            var north=settlement.Points.Single(p=>p.Id=="north");
            var east=settlement.Points.Single(p=>p.Id=="east");
            return [new(1,north.X,north.Z,"Северный выход"),new(4,east.X,east.Z,"Восточный выход")];
        }
        // Region generation reserves the trail network for walking, including
        // underground passages. Pick opposite northern branches away from gates.
        Evacuation Point(int id,double side,string name)
        {
            if(m.Region==0)return new(id,id==1?39:105,21,name);
            var node=m.District.Trails.Where(l=>l.Kind!="rail").SelectMany(l=>l.Nodes)
                .Where(n=>n.X>30 && n.X<m.Width-30 && n.Z>30 && n.Z<m.Depth/2)
                .MinBy(n=>Physics.Distance(n.X,n.Z,m.Width*side,m.Depth*.2))!;
            return new(id,node.X,node.Z,name);
        }
        return [Point(1,.2,"Северо-западный выход"),Point(4,.8,"Северо-восточный выход")];
    }

    public static Evacuation? At(Sector m,Player p)
    {
        foreach(var e in m.Exits)
            if(Math.Abs(p.Y-e.Y)<=.45 && Physics.Distance(p.X,p.Z,e.X,e.Z)<=e.Radius)return e;
        return null;
    }
}

namespace Sdvig;

public record Lane(string Kind,int Width,Vertex[] Nodes)
{
    // Distance between a point and the nearest edge of the road.
    public double Clearance(double x,double z)
    {
        double min=double.MaxValue;
        for(int i=1;i<Nodes.Length;i++)
        {
            var a=Nodes[i-1];var b=Nodes[i];
            double dx=b.X-a.X,dz=b.Z-a.Z;
            double f=Math.Clamp(((x-a.X)*dx+(z-a.Z)*dz)/Math.Max(1,dx*dx+dz*dz),0,1);
            min=Math.Min(min,Physics.Square(x-a.X-dx*f)+Physics.Square(z-a.Z-dz*f));
        }
        return Math.Sqrt(min)-Width*.5;
    }
}

public static class RegionTrails
{
    // A hand-shaped trunk and distinct spurs per site. The road approaches perpendicular
    // to the border so a party arriving from the other side always has a clear place to stand.
    public static Lane[] Plan(Destination r)
    {
        var lanes=new List<Lane>();
        void Road(string type,int width,params int[] pts)
        {
            var points=new List<Vertex>();
            for(int i=0;i<pts.Length;i+=2)
                points.Add(new((int)Math.Round(r.Width*pts[i]/100d),(int)Math.Round(r.Depth*pts[i+1]/100d)));
            lanes.Add(new(type,width,points.ToArray()));
        }
        switch(r.Id)
        {
            case 1:
                Road("road",9,50,100,50,86,47,78,40,70,38,61,42,55,50,50,57,38,57,31,51,24,49,17,50,10,50,0);
                Road("road",7,50,50,63,50,72,56,80,56,88,50,100,50);
                Road("dirt",4,47,78,36,82,20,81,12,74,14,61,26,54,38,61);
                Road("dirt",4,42,55,33,45,19,43,16,30,27,17,41,20,51,24);
                Road("dirt",5,57,31,69,26,81,29,87,38,88,50);
                Road("dirt",4,50,86,60,78,76,80,80,69,80,56);
                break;
            case 2:
                Road("road",9,50,100,50,81,44,74,44,58,50,50,50,0);
                Road("road",9,0,50,19,50,30,42,50,42,67,54,86,50,100,50);
                Road("road",6,19,50,19,21,72,21,72,53);
                Road("dirt",5,19,50,15,67,19,80,50,81,80,78,86,50);
                Road("rail",5,4,36,90,36,96,31);
                break;
            case 3:
                Road("road",8,50,100,50,90,58,76,57,69,50,50,47,37,35,27,43,14,50,8,50,0);
                Road("road",7,50,50,64,47,72,51,86,50,100,50);
                Road("dirt",4,57,69,42,71,26,78,15,72,16,57,28,51,50,50);
                Road("road",6,16,57,11,45,19,29,35,27,47,20,68,22,81,35,86,50);
                Road("dirt",4,58,76,69,83,85,78,86,50);
                Road("dirt",4,28,51,28,34,35,27);
                break;
            case 4:
                Road("road",10,50,100,50,90,54,82,54,69,50,50,46,26,50,10,50,0);
                Road("road",9,0,50,10,50,16,56,43,56,50,50,59,43,83,43,91,50,100,50);
                Road("road",6,16,56,16,26,46,26,75,18,83,43);
                Road("road",6,16,56,16,76,38,82,54,82,80,80,83,43);
                Road("rail",5,4,67,63,67,92,76);
                break;
            case 5:
                Road("road",8,50,100,50,89,44,78,44,58,50,50,50,30,46,20,50,10,50,0);
                Road("road",7,0,50,14,50,25,57,44,58,68,58,84,50,100,50);
                Road("rail",5,1,39,68,39,84,44,98,44);
                Road("rail",5,1,35,68,35,85,41,98,41);
                Road("rail",5,1,30,28,35,80,35);
                Road("road",6,14,50,14,17,46,20,76,14,84,50);
                Road("dirt",5,14,50,18,82,44,78,65,84,79,79,84,50);
                break;
            case 6:
                Road("dirt",7,50,100,50,90,42,82,39,71,47,64,54,51,64,47,75,53,88,50,100,50);
                Road("dirt",5,0,50,8,50,18,40,29,42,36,52,47,64);
                Road("track",3,18,40,15,24,25,15,40,21,51,18,64,28,64,47);
                Road("track",3,47,64,58,72,63,84,76,78,82,66,75,53);
                Road("track",3,39,71,21,78,11,66,8,50);
                break;
            case 7:
                Road("road",9,50,100,50,80,44,68,44,56,50,50,57,43,57,26,50,12,50,0);
                Road("road",8,0,50,13,50,24,43,57,43,79,42,88,49,85,65,76,74,50,80);
                Road("road",5,13,50,19,23,37,15,57,26,79,26,79,42);
                Road("dirt",4,13,50,21,72,32,82,50,80);
                break;
            case 8:
                return Collector.Plan();
        }
        return lanes.ToArray();
    }
}

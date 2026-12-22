namespace Sdvig;

public static class Physics
{
    public const double Radius = .36, Eye = 1.55;
    public static double Square(double x) => x * x;
    public static double Distance(double x, double z, double tx, double tz) => Math.Sqrt(Square(x - tx) + Square(z - tz));
    // Test the footprint at a particular elevation. The same X/Z can be occupied
    // simultaneously by players in the tunnel, on the ground and on the roof.
    static bool Free(Sector map, double x, double y, double z, double height=1.79,double margin=0)
    {
        // The rock outside the passages is not a valid destination for
        // actors, caches or pathfinding, even when no wall is nearby.
        if(map.Region==8 && map.District is {Trails:[{Kind:"tunnel"},..]} site &&
            (x<0 || z<0 || x>=map.Width || z>=map.Depth || !site.TunnelFloor(map)[(int)x,(int)z]))return false;
        foreach (var b in map.District?.Nearby(map.Blocks,x,z) ?? map.Blocks)
        {
            double u=x-b.X, v=z-b.Z;
            if (b.Angle!=0)
            {
                if (Math.Abs(u)+Math.Abs(v)>b.W+b.D+2) continue;
                var (sin,cos)=Math.SinCos(b.Angle);
                (u,v)=(u*cos+v*sin,v*cos-u*sin);
            }
            if (Math.Abs(u)>=b.W*.5+Radius+margin || Math.Abs(v)>=b.D*.5+Radius+margin) continue;
            // At the depot's external landing the front edge of the roof is already
            // under the player's toes while their centre is still one step below it.
            if (b.Prop=="depot" && y>=District.Roof-.28)continue;
            if (map.Goal == "yard" && (b.Prop == "stop" || b.Prop == "deck" && y >= b.Y + b.H - .32)) continue;
            if (b.Y+b.H>y+.001 && b.Y<y+height) return false;
        }
        return true;
    }

    // Ground-only paths used for initial placements and flat navigation stay off stairwells.
    public static bool Clear(Sector map, double x, double z,double height=1.79)
    {
        if (map.District is not {} site) return Free(map,x,0,z,height);
        foreach (var s in site.Stairs)
            if ((s.From==0 || s.To==0) && s.Contains(x,z,Radius)) return false;
        return Free(map,x,site.Height(x,z),z,height);
    }

    internal static bool WalkPoint(Sector map,double x,double z,double padding,out double floor,double height=1.79)
    {
        floor=map.District?.Height(x,z)??0;
        if(map.District is {} site)foreach(var s in site.Stairs)
            if((s.From==0 || s.To==0) && s.Contains(x,z,Radius+padding))return false;
        return Free(map,x,floor,z,height,padding);
    }

    public static bool Stand(Sector map,double x,double z,double previous,out double y)=>
        Ground(map,x,z,previous,out y) && Free(map,x,y,z);

    static bool Ground(Sector map,double x,double z,double previous,out double y)
    {
        y=0;
        if (map.District is not {} site) return true;
        if (x<Radius || x>map.Width-Radius || z<Radius || z>map.Depth-Radius) return false;
        const double step=.32;
        foreach (var s in site.Stairs)
        {
            if (!s.Contains(x,z) || previous<Math.Min(s.From,s.To)-step || previous>Math.Max(s.From,s.To)+step) continue;
            y=s.Surface(x,z);
            return Math.Abs(y-previous)<=step;
        }
        y=site.Height(x,z);
        double diff=Math.Abs(y-previous);
        if (diff>step)
        {
            foreach (var d in site.Decks)
                if (Math.Abs(d.Y-previous)<=step && d.Contains(x,z)) { y=d.Y;break; }
            if (Math.Abs(District.Roof-previous)<=step && map.RoomAt(x,z)<=10)y=District.Roof;
        }
        return Math.Abs(y-previous)<=step;
    }

    // Preserve the floor anchor used for stairs and saves. Only low solid props may
    // become a temporary support. A door, barrier or raised floor is never a step.
    public static bool Footing(Sector map,double x,double z,double previous,double feet,double height,
        out double y,out double perch)
    {
        perch=0;
        if(!Ground(map,x,z,previous,out y))return false;
        if(!Free(map,x,y,z,height))
        {
            if(feet<.001)return false;
            foreach(var b in map.District?.Nearby(map.Blocks,x,z) ?? map.Blocks)
            {
                if(b.Gate!=0 || b.Line!=0 || b.Prop is "deck" or "rail" or "stop" or "depot")continue;
                double rise=b.Y+b.H-y;
                if(rise<=perch || rise>Math.Min(.79,feet+.001) || b.Y>y+.24)continue;
                var (s,c)=Math.SinCos(b.Angle);
                if(Math.Abs((x-b.X)*c+(z-b.Z)*s)<b.W*.5+Radius &&
                    Math.Abs((z-b.Z)*c-(x-b.X)*s)<b.D*.5+Radius)perch=rise;
            }
            if(perch<=0 || !Free(map,x,y+perch,z,height))return false;
        }
        return RoomAbove(map,x,y,z,Math.Max(feet,perch),height);
    }
    public static bool RoomAbove(Sector map,double x,double floor,double z,double feet,double height)
    {
        if(feet<.0001)return Free(map,x,floor,z,height);
        double top=floor+feet+height;
        if(map.District is {} site)
        {
            if(map.Goal!="yard" && floor<5 && top>5 && map.RoomAt(x,z)<=10)return false;
            foreach(var deck in site.Decks)
                if(deck.Y-.2>floor && deck.Y-.2<top && deck.Contains(x,z))return false;
        }
        return Free(map,x,floor+feet,z,height);
    }

    static double Surfaces(Sector map,District site,double x,double y,double z,double dx,double dy,double dz,double max)
    {
        // The underside of the factory roof is lower than the walkable upper face.
        if (Math.Abs(dy)>1e-8)
        {
            double roof=((dy<0?District.Roof:5)-y)/dy;
            if (roof>=0 && roof<max && map.RoomAt(x+dx*roof,z+dz*roof)<=10)max=roof;
            double ground=-y/dy;
            if (ground>=0 && ground<max)
            {
                bool hole=false;
                foreach(var s in site.Stairs)
                    if ((s.From<0||s.To<0)&&s.Contains(x+dx*ground,z+dz*ground)) {hole=true;break;}
                if(!hole)max=ground;
            }
            foreach (var deck in site.Decks)
            {
                double dist=(deck.Y-(dy>0?.21:0)-y)/dy;
                if(dist>=0 && dist<max && deck.Contains(x+dx*dist,z+dz*dist))max=dist;
            }
        }
        foreach(var s in site.Stairs)
        {
            double a=s.Surface(x,z),slope=s.Surface(x+dx,z+dz)-a;
            if (Math.Abs(dy-slope)<1e-8)continue;
            double t=(a-y)/(dy-slope);
            if(t>=0 && t<max && s.Contains(x+t*dx,z+t*dz))max=t;
        }
        // Only sample the portion of a sight line that passes through an upland's bounds.
        foreach(var h in site.Hills)
        {
            double from=0,to=max;
            if (!Slab(x,dx,h.X-h.Rx,h.X+h.Rx,ref from,ref to) ||
                !Slab(z,dz,h.Z-h.Rz,h.Z+h.Rz,ref from,ref to) ||
                !Slab(y,dy,0,h.Rise,ref from,ref to)) continue;
            int n=(int)Math.Ceiling((to-from)*Math.Max(Math.Abs(dx),Math.Abs(dz))*3)+1;
            for(int j=0;j<=n;j++)
            {
                double t=from+(to-from)*j/n;
                if(y+t*dy>site.Height(x+t*dx,z+t*dz))continue;
                double left=from+(to-from)*Math.Max(0,j-1)/n,right=t;
                for(int k=0;k<8;k++)
                {
                    double mid=(left+right)*.5;
                    if(y+mid*dy>site.Height(x+mid*dx,z+mid*dz))left=mid;else right=mid;
                }
                max=right;break;
            }
        }
        return max;
    }

    // Test the ray in each block's local coordinates, including grazing and parallel rays.
    static bool Slab(double start, double dir, double min, double max, ref double near, ref double far)
    {
        if (Math.Abs(dir) < 1e-8) return start >= min && start <= max;
        double a = (min - start) / dir, b = (max - start) / dir;
        near = Math.Max(near, Math.Min(a, b));
        far = Math.Min(far, Math.Max(a, b));
        return near <= far;
    }

    public static double Wall(Sector map, double x, double y, double z, double dx, double dy, double dz, double max)
    {
        if (map.District is {} site)max=Surfaces(map,site,x,y,z,dx,dy,dz,max);
        else
        {
            if (dy < 0) max = Math.Min(max, -y / dy);
            if (dy > 0 && (map.Bays.Count==0 || map.RoomAt(x+dx*(5-y)/dy,z+dz*(5-y)/dy)<=10))
                max = Math.Min(max, (5 - y) / dy);
        }
        foreach (var b in map.Blocks)
        {
            double near = 0, far = max;
            double u=x-b.X, v=z-b.Z, du=dx, dv=dz;
            if (b.Angle!=0)
            {
                var (sin,cos)=Math.SinCos(b.Angle);
                (u,v)=(u*cos+v*sin,v*cos-u*sin);
                (du,dv)=(dx*cos+dz*sin,dz*cos-dx*sin);
            }
            if (Slab(u, du, -b.W/2, b.W/2, ref near, ref far)
                && Slab(v, dv, -b.D/2, b.D/2, ref near, ref far)
                && Slab(y, dy, b.Y, b.Y+b.H, ref near, ref far))
                max = near;
        }
        return max;
    }

    public static double Sphere(double dx, double dy, double dz, double x, double y, double z, double radius)
    {
        double dot = dx * x + dy * y + dz * z;
        double disc = dot * dot - (x * x + y * y + z * z - radius * radius);
        if (disc < 0 || dot + Math.Sqrt(disc) < 0) return double.PositiveInfinity;
        return Math.Max(0, dot - Math.Sqrt(disc));
    }
}

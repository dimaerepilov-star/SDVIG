namespace Sdvig;

// A route can span several districts. Keep information about occupied areas
// across reconnects; a teammate may still be searching a body or coming back.
internal static class RaidSites
{
    // All districts form one continuous raid. A player in another district can
    // cross back even if nobody in their own route history visited this one.
    internal static bool Occupied(World w,Sector map,Player? except=null) =>
        w.Players.Values.Any(q=>q!=except && (q.Zone==map.Id ||
            map.Region!=0 && w.Rules!=null && w.Maps.TryGetValue(q.Zone,out var current) && current.Region!=0));

    // ShiftTicks stops on an empty server. Presence never grants input or a simulation turn.
    internal static bool Present(World w,Player p)=>w.Online.Contains(p.Id) || p.PresentUntil>w.ShiftTicks;

    // Search in increasing Euclidean distance on a local grid. Keep the saved
    // elevation on stairs and low props, without calling Enter or refilling gear.
    static readonly (double X,double Z)[] NearbyPoints=(
        from x in Enumerable.Range(-20,41)
        from z in Enumerable.Range(-20,41)
        let distance=x*x+z*z
        where distance<=400
        orderby distance
        select (x*Physics.Radius/2,z*Physics.Radius/2)).ToArray();

    internal static void Resume(World w,Player p,Sector map)
    {
        var savedExit=Evacuation.At(map,p);
        bool Place(double x,double z,double previous,double support)
        {
            if(x<Physics.Radius || z<Physics.Radius || x>map.Width-Physics.Radius || z>map.Depth-Physics.Radius ||
                !Physics.Footing(map,x,z,previous,support,p.BodyHeight,out double y,out double perch))return false;
            // Never introduce a new evacuation on reconnect. Two saved poses
            // already at the same exit may overlap. Separate them locally and
            // require an explicit extraction until the player leaves the circle.
            bool moved=x!=p.X || z!=p.Z;
            var exit=map.Exits.FirstOrDefault(e=>Math.Abs(y-e.Y)<=.45 && Physics.Distance(x,z,e.X,e.Z)<=e.Radius);
            if(moved && exit!=null && exit!=savedExit)return false;
            bool Overlaps(double a,double h,double b)=>Math.Abs(h-y-perch)<p.BodyHeight &&
                Physics.Distance(a,b,x,z)<2*Physics.Radius;
            if(w.Players.Values.Any(q=>q!=p && q.Zone==map.Id && Present(w,q) && Overlaps(q.X,q.Feet,q.Z)) ||
                map.Targets.Any(t=>t.Hp>0 && t.Rival!=null && Overlaps(t.X,t.Y,t.Z)))return false;
            p.ConfirmExit=exit!=null && (moved || p.ConfirmExit);
            p.X=x;p.Y=y;p.Z=z;p.Perch=perch;
            return true;
        }
        foreach(var (dx,dz) in NearbyPoints)
            if((dx==0 && dz==0 || Physics.Wall(map,p.X,p.Feet+Physics.Eye,p.Z,dx,0,dz,1)>=1) &&
                Place(p.X+dx,p.Z+dz,p.Y,p.Perch))return;
        var (entryX,entryZ)=(map.StartX,map.StartZ);
        if(p.EntryFrom!=0 && Routes.Crossings(map).FirstOrDefault(g=>g.Id==p.EntryFrom) is {} gate)
        {
            entryX=gate.X+(gate.Side==1?-4.5:gate.Side==3?4.5:0);
            entryZ=gate.Z+(gate.Side==0?4.5:gate.Side==2?-4.5:0);
        }
        foreach(var (dx,dz) in NearbyPoints)
        {
            var x=entryX+dx;var z=entryZ+dz;
            if(Place(x,z,map.District?.Height(x,z)??0,0))return;
        }
        // A blocked crossing can still use the district's normal spawn.
        (p.X,p.Z)=Arrival(w,p,map,map.StartX,map.StartZ,World.RaidArrivalOffsets);
        p.Y=map.District?.Height(p.X,p.Z)??0;p.Perch=0;
    }

    internal static (double X,double Z) Arrival(World w,Player p,Sector map,double x,double z,
        IEnumerable<(double X,double Z)> offsets,double spacing=.94)
    {
        (double X,double Z)? fallback=null;
        foreach(var (dx,dz) in offsets)
        {
            double a=x+dx,b=z+dz;
            if(map.Id>0 && !Physics.Clear(map,a,b))continue;
            bool Nearby(Player q)=>q!=p && q.Zone==map.Id && Physics.Distance(q.X,q.Z,a,b)<spacing;
            if(w.Players.Values.Any(q=>Present(w,q) && Nearby(q)))continue;
            if(map.Id<=0 || !w.Players.Values.Any(Nearby))return (a,b);
            fallback??=(a,b);
        }
        return fallback??(x,z);
    }

    internal static void Finish(World w,Player p,int last,bool extracted)
    {
        var previous=p.PreviousAreas;
        p.PreviousAreas=null;
        if(!w.Maps.TryGetValue(last,out var site) || site.Complete)return;
        if(site.Region!=0)
        {
            // Only an actual return triggers this check. Disconnecting the last
            // client freezes the raid. Offline positions survive a later refresh.
            if(OnlineInDistrict(w))
            {
                site.RefreshPending=true;
                if(previous!=null)foreach(int id in previous)w.Maps[id].RefreshPending=true;
                return;
            }
            UI05Storage.Close(w);
            // Older saves can have populated districts without any route history.
            foreach(var absent in w.Players.Values)
            {
                absent.RaidDeath=false;
                if(!w.Online.Contains(absent.Id) && w.Maps.TryGetValue(absent.Zone,out var current) && current.Region!=0)
                {
                    absent.PreviousAreas=null;
                    absent.PresentUntil=0;
                }
            }
            foreach(var area in w.Maps.Values.Where(m=>m.Region!=0 && m.Caches!=null).ToArray())
                Refresh(w,area);
            return;
        }
        if(!extracted)site.RefreshPending=true;
        if(site.RefreshPending && !Occupied(w,site))Refresh(w,site);
    }

    static bool OnlineInDistrict(World w)=>w.Players.Values.Any(q=>w.Online.Contains(q.Id) &&
        w.Maps.TryGetValue(q.Zone,out var active) && active.Region!=0);

    internal static void FinishBackground(World world,Sector map)
    {
        if(map.Patrols?.FirstOrDefault() is not {Errand:null,Outfitter.RefreshAfterRun:true})return;
        if(!OnlineInDistrict(world))Refresh(world,map);
    }

    static void Refresh(World w,Sector old)
    {
        if(old.Patrols?.FirstOrDefault() is {Errand:not null,Outfitter:{} outfitter})
        {
            // The final player has left. The supplier now owns the deferred
            // refresh, so there is no longer a pending player departure.
            old.RefreshPending=false;
            outfitter.RefreshAfterRun=true;
            return;
        }
        if(old.Patrols?.FirstOrDefault()?.Outfitter is {} store)store.RefreshAfterRun=false;
        int id=old.Id;
        var fresh=old.Settlement!=null?w.SettlementTrial!.Build(id):
            old.Region==0?Sector.Generate(id,old.Goal,old.Seed):
            RegionLayout.Build(id,Routes.Get(old.Region),old.Seed,w.Rules!.Difficulty);
        fresh.Generation=old.Generation+1;
        Salvage.PrepareSite(fresh,false);
        Patrol.Start(w,fresh);
        Salvage.Visit(w.Locker!,fresh,w.Rules);
        if(w.Rules!=null)Patrol.RestoreHome(old,fresh);
        w.Maps[id]=fresh;
        w.LineUpdates.Remove(id);
    }
}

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

    // Disconnected raiders resume at the same coordinates. Prefer an empty
    // spot, but don't let offline players block every entrance indefinitely.
    internal static (double X,double Z) Arrival(World w,Player p,Sector map,double x,double z,
        IEnumerable<(double X,double Z)> offsets,double spacing=.94)
    {
        (double X,double Z)? fallback=null;
        foreach(var (dx,dz) in offsets)
        {
            double a=x+dx,b=z+dz;
            if(map.Id>0 && !Physics.Clear(map,a,b))continue;
            bool Nearby(Player q)=>q!=p && q.Zone==map.Id && Physics.Distance(q.X,q.Z,a,b)<spacing;
            if(w.Players.Values.Any(q=>w.Online.Contains(q.Id) && Nearby(q)))continue;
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
            if(Occupied(w,site))
            {
                site.RefreshPending=true;
                if(previous!=null)foreach(int id in previous)w.Maps[id].RefreshPending=true;
                return;
            }
            // Older saves can have populated districts without any route history.
            foreach(var area in w.Maps.Values.Where(m=>m.Region!=0 && m.Caches!=null).ToArray())
                Refresh(w,area);
            return;
        }
        if(!extracted)site.RefreshPending=true;
        if(site.RefreshPending && !Occupied(w,site))Refresh(w,site);
    }

    static void Refresh(World w,Sector old)
    {
        int id=old.Id;
        var fresh=old.Region==0?Sector.Generate(id,old.Goal,old.Seed):
            RegionLayout.Build(id,Routes.Get(old.Region),old.Seed,w.Rules!.Difficulty);
        fresh.Generation=old.Generation+1;
        Salvage.PrepareSite(fresh,false);
        Patrol.Start(w,fresh);
        Salvage.Visit(w.Locker!,fresh,w.Rules);
        w.Maps[id]=fresh;
        w.LineUpdates.Remove(id);
    }
}

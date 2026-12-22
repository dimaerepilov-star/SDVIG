using Sdvig;

internal static class RaidResetChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    static World Reload(World w)
    {
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        return save.File.Read();
    }

    static void Reject(World w,string reason)
    {
        try{Reload(w);}
        catch(InvalidDataException){return;}
        throw new Exception("accepted inconsistent raid: "+reason);
    }

    public static void Run()
    {
        // A landed crate and a lost bag must survive while the other player
        // is in a neighbouring district, even when nobody occupies the first.
        var (w,m,a)=DeliveryChecks.Region(1,AirDropChecks.Seed(true,true),1);
        a.Arriving=false;a.TripTime=25;
        for(int i=0;i<30*75 && m.Air?.Box is null or 0;i++)Simulation.Tick(w);
        Check(m.Air is {Box:>0},"test cargo did not land");
        int first=m.Id,crate=m.Air!.Box;
        a.X=m.StartX;a.Z=m.StartZ;
        w.Disconnect(a);
        var b=w.Connect("b",true);w.Enter(b,m);
        a=w.Connect("a",true);
        Check(a.Zone==first && Physics.Distance(a.X,a.Z,b.X,b.Z)>.9 && Physics.Clear(m,b.X,b.Z),
            "arrival overlaps a reconnecting teammate or a wall");
        var gate=Routes.Crossings(m.Region).First();
        b.X=gate.X;b.Z=gate.Z;
        Check(Routes.Cross(w,b,m,gate.Id)==null,"cannot cross district boundary");
        int second=b.Zone;
        b.PreviousAreas!.Add(3);
        Reject(w,"mission included in district route");
        b.PreviousAreas.Remove(3);
        b.PreviousAreas.Add(w.NextMap);
        Reject(w,"nonexistent district");
        b.PreviousAreas.Remove(w.NextMap);
        b.PreviousAreas.Add(second);
        Check(Reload(w).Players["b"].PreviousAreas!.Contains(second),"valid round trip rejected");
        b.PreviousAreas.Remove(second);
        Check(a.Grid!.Add(w.Locker!,"lamp",1)==1,"test item does not fit");
        a.Grid.Sync(a);
        w.Return(a,false,true);
        Check(m.RefreshPending && m.Caches!.Any(c=>c.Kind=="lost" && c.Items.Any(i=>i.Key=="lamp")),"lost bag vanished before teammate returned");
        var old=m.Caches!.SelectMany(c=>c.Items).Select(i=>i.Id).ToHashSet();
        w.Disconnect(b);
        w.Disconnect(a);
        var clock=w.ShiftTicks;
        var time=w.Maps[second].Time;
        for(int i=0;i<90;i++)Simulation.Tick(w);
        Check(w.Online.Count==0 && w.ShiftTicks==clock && w.Maps[second].Time==time &&
            w.Maps[first].Generation==0,"empty server advanced raid");
        w=Reload(w);b=w.Connect("b",true);m=w.Maps[first];
        Check(b.Zone==second && b.PreviousAreas?.SetEquals([first])==true && m.RefreshPending &&
            m.Air?.Box==crate && old.SetEquals(m.Caches!.SelectMany(c=>c.Items).Select(i=>i.Id)),"previous district lost on reconnect");
        var seat=b.Relations!.Seats[2];seat.Stage=3;seat.Active=true;
        var exit=w.Maps[second].Exits.Single(e=>e.Id==4);
        b.X=exit.X;b.Z=exit.Z;b.Y=exit.Y;b.Arriving=false;
        for(int i=0;i<90;i++)FieldActions.Step(w,w.Maps[second],b);
        Check(b.Zone==0 && b.PreviousAreas==null && b.LastTrip?.Outcome=="delivered","partner did not extract");
        Check(seat.Done==1,"secondary regional exit did not count for the faction");
        w=Reload(w);m=w.Maps[first];
        Check(m.Generation==1 && !m.RefreshPending && m.Air==null && m.Caches!.All(c=>
            c.Kind is not ("airdrop" or "lost" or "left" or "pack") && c.Items.All(i=>!old.Contains(i.Id))),"old site contents returned");
        Check(w.Maps[second].Generation==1,"successful district retained old raid");
        m.RefreshPending=true;
        Reject(w,"unoccupied pending district");
        m.RefreshPending=false;m.Generation=-1;
        Reject(w,"negative generation");
        m.Generation=1;w.Players["b"].PreviousAreas=[first];
        Reject(w,"route retained at base");
        w.Players["b"].PreviousAreas=null;
        var remote=RegionLayout.Build(w.NextMap++,Routes.Get(8),8818,1);
        w.Maps.Add(remote.Id,remote);
        a=w.Connect("a",true);w.Enter(a,remote);
        Check(Reload(w).Players["a"].PreviousAreas==null,"missing optional history rejected");
        a.PreviousAreas=[first];
        Reject(w,"disconnected district included in route");
        a.PreviousAreas=null;
        w.Return(a,true);
        Check(w.Maps[remote.Id].Generation==1 && w.Maps[first].Generation==2 &&
            w.Maps[second].Generation==2,"solo success left old districts populated");
        ReturningParticipant();
    }

    static void ReturningParticipant()
    {
        var (w,m,a)=DeliveryChecks.Region(1,2000,1);
        var b=w.Connect("remaining",true);
        w.Enter(b,m);
        w.Disconnect(a);
        Check(w.Maps[m.Id].Generation==0,"disconnect alone reset raid");
        w.Return(b,true);
        w=Reload(w);
        a=w.Connect("a",true);
        Check(a.Zone==m.Id && w.Maps[m.Id].Generation==1,"returning player kept the old generation");
        Check(Physics.Clear(w.Maps[m.Id],a.X,a.Z),"return inside wall");
    }
}

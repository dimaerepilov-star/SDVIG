using Sdvig;
using System.Text.Json;

internal static class HubChecks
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

    public static void Run()
    {
        foreach(int seed in new[]{Yard17.East,Yard17.West})
        {
            var w=World.New();w.Rules=new();Yard17.Attach(w,seed);
            var p=w.Connect("a",true);var q=w.Connect("b",true);
            var map=w.Maps[w.YardId];
            Check(w.Home!.Order==null && map.Blocks.All(b=>b.Prop is not ("dispatch" or "conveyor")),"obsolete hub machines");
            using var state=JsonDocument.Parse(Messages.State(w,p));
            using var frame=JsonDocument.Parse(Messages.Frame(w,map));
            var s=state.RootElement;var f=frame.RootElement;
            Check(s.GetProperty("order").ValueKind==JsonValueKind.Null && s.GetProperty("duty").ValueKind==JsonValueKind.Null &&
                f.GetProperty("attendant").ValueKind==JsonValueKind.Null && f.GetProperty("yard").GetProperty("points").GetArrayLength()==0 &&
                f.GetProperty("players").GetArrayLength()==2 && f.GetProperty("players")[0].GetProperty("station").GetInt32()==0,"hub packet");
            Check(Commands.Apply(w,p,new("wave"))==null && p.Wave>0,"coop gesture");
            foreach(string type in new[]{"lineTurn","lineStart","newOrder","inspect","nextRound","foreman","duty"})
                Check(Commands.Apply(w,p,new(type,1,1,Line:1,Tile:1))!=null,"retired action "+type);
            w.ShiftTicks=ShiftDuty.Span*ShiftCycle.Frequency-1;
            double position=w.Duty.Position;
            Simulation.Tick(w);
            Check(w.ShiftTicks==ShiftDuty.Span*ShiftCycle.Frequency && w.Duty.Position==position && ShiftDuty.Ticket(w)==null,"retired timer");
            var job=ShiftDuty.Current(w);
            w.Locker!.Store(w.Locker.Create(job.Key,job.Qty));
            q.X=map.StartX+(seed==Yard17.West?-2.78:2.78);q.Z=map.StartZ-position;
            Check(Commands.Apply(w,q,new("duty",ShiftDuty.Number(w)))!=null && w.Locker.Total(job.Key)==job.Qty &&
                w.Locker.DutyPaid==0,"legacy checkpoint payout");
            var station=YardStation.At(1,seed==Yard17.West);
            q.X=map.StartX+station.X;q.Z=map.StartZ-station.Z+1.5;
            Check(Yard17.Station(map,q)==1 && Yard17.Station(map,q,true)==-1,"old line prompt");
            var point=Yard17.Route(seed).Points[0];
            q.X=point.X;q.Z=point.Z;
            Check(Commands.Apply(w,q,new("inspect",1,1))!=null && w.Home.Owners.All(i=>i==0),"inspection at reachable point");
            var desk=HubStop.At(HubStop.Private,seed==Yard17.West);
            q.X=map.StartX+desk.X;q.Z=map.StartZ-desk.Z;
            Check(Commands.Apply(w,q,new("desk",desk.Id))==null && q.Zone==0,"personal storage");
            Check(Commands.Apply(w,p,new("base"))==null && p.Zone==0,"base entrance");
            var orders=w.Locker!.Orders;
            orders.Chapter=2;orders.Step=1;
            var copy=Reload(w);
            using var hello=JsonDocument.Parse(Messages.Hello("test",copy.WorldId,campaign:true,modern:true));
            using var atBase=JsonDocument.Parse(Messages.State(w,p));
            Check(hello.RootElement.GetProperty("assignments").ValueKind==JsonValueKind.Null &&
                atBase.RootElement.GetProperty("orders").ValueKind==JsonValueKind.Null,"retired orders transmitted");
            copy.Locker!.Orders.Record(copy,"search",1,"a");
            Check(copy.Locker.Orders.Step==1 && ShiftOrders.Book[2].Steps[1].Event=="duty","archived order advanced");
            orders.Step=3;
            var cash=w.Balance;
            Check(Commands.Apply(w,p,new("orders",2,Text:"claim"))!=null && w.Balance==cash,"retired order payout");
            DistrictJobs.Migrate(w);
            Check(w.Jobs?.Length==3 && !w.Maps.Values.Any(m=>m.Goal=="sorting"),"retired sector still present");
            Check(Commands.Apply(w,p,new("deploy",3))!=null && Commands.Apply(w,p,new("turn",3,Line:1,Tile:1))!=null,
                "retired actions available");
            // Previous releases saved the full yard and an active order in modern slots.
            w=World.New();Yard17.Attach(w,seed);w.Rules=new();
            var legacy=w.Home!.Order!;
            var first=legacy.lines[0];
            var hint=ConveyorGrid.Hint(first.inlet,first.cells);
            p=w.Connect("a",true);
            Check(Commands.Apply(w,p,new("lineTurn",legacy.number,Line:1,Tile:hint.Tile))!=null &&
                first.revisions[hint.Tile]==0 && p.Outfit!.JoinedOrder==0,"legacy order reactivated");
            w=Reload(w);
            Check(w.Maps[w.YardId].Blocks.All(b=>b.Prop is not ("dispatch" or "conveyor")) && Yard17.Valid(w,seed),"old slot layout");
        }
    }
}

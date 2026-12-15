using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void DutyBoard()
    {
        foreach(int seed in new[]{17002,17005})
        {
            using var temp=new CampaignChecks.TestWorld();
            var w=temp.File.Read();
            Yard17.Attach(w,seed);
            var a=w.Connect("a",true);var b=w.Connect("b",true);
            var yard=w.Maps[Yard17.HomeId];
            var store=w.Locker!;
            for(int i=0;i<18*30;i++)
            {
                Simulation.Tick(w);
                var npc=JsonSerializer.SerializeToElement(w.Duty.Pose(yard));
                double x=yard.StartX+npc.GetProperty("x").GetDouble(),z=yard.StartZ-npc.GetProperty("z").GetDouble();
                Expect(Physics.Stand(yard,x,z,0,out _),"duty route crosses wall "+seed);
            }
            No(w,a,new("duty",1));
            store.Orders.Chapter=2;
            Ok(w,a,new("base"));Ok(w,a,Job(2));
            var map=w.Maps[3];
            Ok(w,a,new("deploy",map.Id));
            var ids=new List<int>();
            foreach(string k in new[]{"airFilter","powerCell","seal"})
            {
                var place=map.Caches!.Single(b=>b.Kind=="loose" && b.Items.Any(item=>item.Key==k));
                a.X=place.X;a.Z=place.Z;a.Y=place.Y;
                var find=place.Items.Single();
                ids.Add(find.Id);
                Ok(w,a,Act(w,a,"take",find.Id));
                Expect(a.Grid!.Total(k)==find.Qty && place.Items.Count==0,k+" into bag");
            }
            w.Return(a,true);
            Expect(store.Orders.Step==1 && store.Total("seal")==2,"air filter from runner");
            Ok(w,a,new("home"));
            var position=JsonSerializer.SerializeToElement(w.Duty.Pose(yard));
            b.X=a.X=yard.StartX+position.GetProperty("x").GetDouble()-.65;
            b.Z=a.Z=yard.StartZ-position.GetProperty("z").GetDouble();
            Simulation.Tick(w);
            var waiting=JsonSerializer.SerializeToElement(w.Duty.Pose(yard));
            Expect(!waiting.GetProperty("moving").GetBoolean() && waiting.GetProperty("wave").GetBoolean(),"greets at gate");
            long before=w.Balance;
            Ok(w,b,new("duty",1));No(w,a,new("duty",1));
            Expect(w.Balance==before+8*Rubles.Unit && store.Total("powerCell")==0 && store.Orders.Step==2,"shared payment");
            w.Disconnect(a);w.Disconnect(b);temp.File.Write(w);
            w=temp.File.Read();Yard17.Attach(w,seed);
            a=w.Connect("a",true);b=w.Connect("b",true);
            store=w.Locker!;
            Expect(w.Maps[3].Caches!.All(c=>c.Items.All(f=>!ids.Contains(f.Id))),"no duplicate cargo");
            No(w,b,new("duty",1));
            foreach(int n in new[]{2,3})
            {
                w.ShiftTicks=(n-1)*ShiftDuty.Span*ShiftCycle.Frequency-1;
                Simulation.Tick(w);
                No(w,a,new("duty",n-1));
                Ok(w,a,new("duty",n));No(w,b,new("duty",n));
            }
            Expect(w.Balance==before+22*Rubles.Unit && store.Total("airFilter")==0 && store.Total("seal")==0,"rewards and cost");
            var orders=store.Orders;
            orders.Record(w,"gate",1,a.Name);
            a.X=b.X=w.Maps[Yard17.HomeId].StartX;
            a.Z=b.Z=w.Maps[Yard17.HomeId].StartZ;
            Ok(w,a,new("base"));Ok(w,b,new("base"));
            Ok(w,a,Job(2,true));Ok(w,b,Job(3));
            orders.Record(w,"relay",1,a.Name);
            orders.Record(w,"search",2,b.Name);
            orders.Record(w,"search",1,a.Name);
            orders.Record(w,"sorting",1,b.Name);
            Ok(w,a,Job(3,true));No(w,b,Job(3,true));No(w,b,Job(4));
            Expect(w.Balance==before+62*Rubles.Unit && orders.Chapter==ShiftOrders.Book.Length && orders.Valid(),"last chapter once");
        }
    }
}

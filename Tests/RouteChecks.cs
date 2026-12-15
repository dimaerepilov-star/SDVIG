using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void Terrain()
    {
        var found=new HashSet<string>();
        var vault=new Locker();
        int max=0,containers=0;
        var areas=new HashSet<int>{1};
        for(int i=0;i<Routes.All.Length;i++)
            foreach(int route in areas.ToArray())
                foreach(var c in Routes.Crossings(route))areas.Add(c.Id);
        Expect(areas.Count==8,"disconnected route graph");
        foreach(var d in Routes.All)
        for(int seed=12010;seed<=12016;seed++)
        {
            var m=RegionLayout.Build(5,d,seed);
            Expect(RegionLayout.Valid(m,d),"invalid area "+d.Id);
            var p=new Player{Id=1,Zone=m.Id,Grid=new Backpack()};
            Salvage.Enter(new World{Locker=vault},m,p);
            int bytes=Messages.Scene(m,p).Length;
            max=Math.Max(bytes,max);
            Expect(bytes<950_000,"scene overflow "+bytes);
            Expect(m.Caches!.Count>=15 && m.Targets.Count>=4,"empty area");
            foreach(var c in m.Caches)
            {
                p.X=c.X;p.Z=c.Z+1.25;p.Y=0;
                Expect(Physics.Clear(m,p.X,p.Z) && Salvage.Nearby(p,m)==c,$"unreachable cache {d.Name} {c.Id} {p.X} {p.Z}");
                foreach(var item in c.Items)if(item.Key.StartsWith("plant_"))found.Add(item.Key);
                containers++;
            }
            foreach(var gate in Routes.Crossings(d.Id))
            {
                Expect(Routes.Crossings(gate.Id).Any(x=>x.Id==d.Id),"one-way gate");
            }
            // Sample each metre of every curved placement, including the boundary ramps.
            foreach(var lane in m.District!.Trails)
            for(int i=1;i<lane.Nodes.Length;i++)
            {
                var a=lane.Nodes[i-1];var b=lane.Nodes[i];
                int steps=(int)Math.Ceiling(Physics.Distance(a.X,a.Z,b.X,b.Z));
                for(int step=1;step<steps;step++)
                {
                    double t=step/(double)steps;
                    double x=a.X+(b.X-a.X)*t,z=a.Z+(b.Z-a.Z)*t;
                    Expect(Physics.Stand(m,x,z,0,out _),$"blocked road {d.Id} {x} {z}");
                }
            }
            foreach(var b in m.District!.Buildings)
            {
                double x=(b.X1+b.X2)/2;
                for(int z=b.Z1-1;z<=b.Z2+1;z++)
                    Expect(Physics.Stand(m,x,z,0,out _),$"blocked aisle {b.Kind} {x} {z}");
            }
        }
        Expect(found.Count==PlantGoods.List.Length,"unreachable goods "+string.Join(",",PlantGoods.List.Where(t=>!found.Contains(t.Key)).Select(t=>t.Key)));
        Console.WriteLine($"      56 layouts, {containers} cabinets, {found.Count} industrial finds, largest scene {max} bytes");
    }

    public static void Travel()
    {
        var w=TestShift();
        var a=w.Connect("a",true);var b=w.Connect("b",true);
        void Send(Player p,Command cmd,bool ok=true)
        {
            var result=Commands.Apply(w,p,cmd);
            Expect((result==null)==ok,$"route {cmd.Type} {cmd.Id} {result}");
        }
        void Cross(Player p,int id)
        {
            var old=w.Maps[p.Zone];
            var dest=Routes.Crossings(old.Region).Single(c=>c.Id==id);
            p.X=dest.X;p.Z=dest.Z;p.Y=0;
            var prompt=FieldActions.Prompt(w,old,p);
            Expect(prompt?.Verb=="cross" && prompt.Id==id,"missing transition");
            Send(p,new("interact",p.Zone,Text:"cross",Tile:id));
            Expect(w.Maps[p.Zone].Region==id && Routes.Nearby(p,w.Maps[p.Zone])==null,"wrong arrival");
        }
        void Extract(Player p)
        {
            var m=w.Maps[p.Zone];
            p.X=m.StartX;p.Z=m.StartZ;p.Y=0;p.Arriving=true;
            Send(p,new("extract",m.Id));
            for(int i=0;i<91;i++)Simulation.Tick(w);
            Expect(p.Zone==0 && p.LastTrip?.Sector==m.Id,"free extraction");
        }
        Send(a,new("travel",2),false);
        Send(a,new("driver",2));Send(a,new("travel",1));Send(b,new("travel",1));
        var origin=w.Maps[a.Zone];
        Expect(a.Zone==b.Zone && a.Grid!=null && b.Grid!=null,"separate starts");
        Send(a,new("deploy",a.Zone),false);
        Send(a,new("interact",a.Zone,Text:"cross",Tile:2),false);
        var box=origin.Caches![0];var trinket=box.Items[0];
        box.Items.RemoveAt(0);box.Revision++;
        var grid=a.Grid!;
        Expect(grid.Insert(trinket)>0 && grid.Add(w.Locker!,"parcel",1)==1,"carry");
        grid.Sync(a);
        a.TripTime=99;a.Health=54;a.Shield=4;a.Rescues=1;a.Energy=20;
        var snapshot=JsonSerializer.Serialize(grid);
        int stateBytes=Messages.State(w,b).Length;
        Cross(a,2);
        Expect(a.Grid==grid && JsonSerializer.Serialize(a.Grid)==snapshot && a.TripTime==99 && a.Health==54 && a.Shield==4 &&
            a.Rescues==1 && a.Energy==20 && a.Parcel && a.LastTrip==null && a.Wallet==0 && b.Zone==origin.Id,"reset on transfer");
        Send(a,new("interact",origin.Id,Text:"cross",Tile:2),false);
        var destination=w.Maps[a.Zone];
        int total=destination.Caches!.Count;
        Cross(a,1);
        Expect(w.Maps[a.Zone]==origin && !box.Items.Contains(trinket),"refilled cache");
        Extract(a);
        Expect(!w.Routes.Contains(2) && a.DriverJob==2 && a.Wallet==Outing.ParcelValue,"wrong exit unlocked route");
        Send(a,new("travel",1));Cross(a,2);
        w.Disconnect(a);w.Disconnect(b);
        var temp=Directory.CreateTempSubdirectory("sdvig-travel-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"test.json"));
            file.Write(w);w=file.Read();Yard17.Attach(w,Yard17.East);
            a=w.Connect("a",true);b=w.Connect("b",true);
            Expect(a.Zone==destination.Id && b.Zone==origin.Id && a.DriverJob==2 &&
                w.Maps[a.Zone].Caches!.Count==total && !w.Routes.Contains(2),"rejoin moved a player");
            Extract(a);
            Expect(w.Routes.Contains(2) && a.DriverJob==0,"route grant missing");
            Extract(b);
            Send(b,new("travel",2),false);
            b.Wallet=8000;Send(b,new("travel",2));Send(b,new("travel",2),false);
            Expect(b.Wallet==0 && b.Zone==destination.Id,"duplicate payment");
            var career=a.Career.Contacts[1];career.Trust=1;Routes.CheckTrust(w,a);
            Expect(w.Routes.Contains(3) && !w.Routes.Contains(6),"trust bypass");
            career.Trust=0;file.Write(w);w=file.Read();
            Expect(w.Routes.Contains(3) && w.Routes.Contains(2),"routes lost");
            var snapshotB=Messages.State(w,w.Players["b"]);
            using var scene=JsonDocument.Parse(snapshotB);
            Expect(snapshotB.Length<stateBytes+10000 && scene.RootElement.GetProperty("missions").GetArrayLength()==3,
                $"all regions broadcast {snapshotB.Length} vs {stateBytes}");
        }
        finally{temp.Delete(true);}
    }
}

using Sdvig;

internal static partial class LootChecks
{
    public static void HubAccess()
    {
        foreach(int seed in new[]{Yard17.East,Yard17.West})
        {
            bool west=seed==Yard17.West;
            var w=World.New();Yard17.Attach(w,seed);
            var p=w.Connect("walker",true);
            var q=w.Connect("partner",true);
            var map=w.Maps[Yard17.HomeId];
            string? Open(int id)=>Commands.Apply(w,p,new("desk",id));
            for(int id=1;id<HubStop.Power;id++)
            {
                var place=HubStop.At(id,west);
                p.X=map.StartX;p.Z=map.StartZ;
                Expect(Open(id)!=null && p.Zone==map.Id,"remote hub access "+id);
                var turn=place.Yaw*Math.PI/180;
                var x=map.StartX+place.X+Math.Sin(turn)*1.48;
                var z=map.StartZ-place.Z-Math.Cos(turn)*1.48;
                Expect(Physics.Stand(map,x,z,0,out double ground) && Math.Abs(ground)<.01,$"blocked stop {id} / {seed}");
                p.X=x;p.Z=z;
                Expect(Open(1+id%HubStop.Count)!=null,"wrong hub desk");
                string? error=Open(id);
                Expect(error==null,$"desk unavailable {id} / {seed}: {error}");
                if(id==HubStop.Range)
                {
                    Expect(p.Zone==-1,"range missing");
                    w.Return(p,false,false);
                }
                else Expect(p.Zone==0 && p.HubDesk==id && q.Zone==map.Id,"separate desks");
                Expect(Commands.Apply(w,p,new("home"))==null && p.Zone==map.Id && p.HubDesk==0,"exit desk");
                if(id!=HubStop.Range)Expect(Math.Abs(p.X-x)+Math.Abs(p.Z-z)<.001,"lost place on exit");
            }
            var panel=HubStop.At(HubStop.Power,west);
            p.X=map.StartX+panel.X;p.Z=map.StartZ-panel.Z+1.48;
            Expect(Open(panel.Id)!=null && p.Zone==map.Id,"legacy yard power access");
            for(int id=1;id<HubStop.Power;id++)
            {
                var existing=HubStop.At(id,west);
                Expect(Physics.Distance(panel.X,panel.Z,existing.X,existing.Z)>5,"overlapping power desk "+id);
            }
            w=World.New();w.Rules=new();Yard17.Attach(w,seed);
            p=w.Connect("walker",true);q=w.Connect("partner",true);map=w.Maps[Yard17.HomeId];
            Expect(Open(panel.Id)!=null && p.Zone==map.Id,"remote power desk");
            // Walkable approach through the workshop gate. The map and its collisions are unchanged.
            for(int step=0;step<=20;step++)
            {
                p.X=map.StartX+panel.X;p.Z=map.StartZ-panel.Z+1.48+(20-step)*.2;
                Expect(Physics.Stand(map,p.X,p.Z,0,out var floor) && Math.Abs(floor)<.01,"power approach "+seed);
            }
            double px=p.X,pz=p.Z;
            Expect(HubStop.Near(west,p.X-map.StartX,0,map.StartZ-p.Z)==panel.Id &&
                Open(HubStop.Workshop)!=null && p.Zone==map.Id,"power proximity "+seed);
            p.Atlas06.Left=true;
            Expect(Open(panel.Id)!=null && p.Zone==map.Id,"nonmember power desk");
            p.Atlas06.Left=false;
            Expect(Open(panel.Id)==null && p.HubDesk==panel.Id && p.Zone==0 && q.Zone==map.Id,"power desk "+seed);
            Expect(Commands.Apply(w,p,new("home"))==null && p.Zone==map.Id && p.HubDesk==0 &&
                Math.Abs(p.X-px)+Math.Abs(p.Z-pz)<.001,"power desk return "+seed);
            Console.WriteLine($"AC-1907 prepared gate approach yard={seed} desk={panel.Id} x={px} z={pz} legacy/remote/nonmember denied");
        }
    }
}

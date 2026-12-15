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
            for(int id=1;id<=HubStop.Count;id++)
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
        }
    }
}

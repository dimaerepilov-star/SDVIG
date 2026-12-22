using Sdvig;

internal static class LoadedJumpChecks
{
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new Exception(reason);
    }
    public static void Run()
    {
        var world=World.New();
        var scene=world.Maps[2];
        var p=world.Connect("carrier");
        world.Enter(p,scene);
        p.PackWidth=4;p.Pack=[];p.Grid=new();
        p.VestItem=new Find(501,"coat11");
        var target=Target.At(9000,"drone",p.X,p.Z,100);
        target.Cut=1;target.Outfit=p.Gear.ToArray();
        var npc=target.Rival!;
        npc.Wait=1000;npc.Supplies=new Backpack();
        var delivery=new SupplyRun{Carrier=target.Id};
        scene.Patrols=[new Patrol{Errand=delivery}];
        p.Grid.Items.Add(new Find(600,"ammo",6));
        npc.Supplies.Items.Add(new Find(601,"ammo",6));
        double basePeak=0,baseDelay=0;
        foreach(int stacks in new[]{0,3,6,0})
        {
            delivery.Bag.Items.Clear();
            p.Grid.Items.RemoveAll(i=>i.Key=="metal");
            for(int i=0;i<stacks;i++)
            {
                var cargo=new Find(610+i,"metal",8,Col:i%4,Row:i/4+1);
                delivery.Bag.Items.Add(cargo);
                p.Grid.Items.Add(cargo);
            }
            var load=CarryLoad.Of(p);
            Check(load==CarryLoad.Of(target,scene),"different mass for equivalent gear and cargo");
            Check(stacks switch {0=>load.Total<=load.Limit,3=>load.Total>load.Limit && load.Total<2*load.Limit,
                _=>load.Total>=2*load.Limit},"fixture missed its load band");
            bool blocked=stacks==6;
            Check((Locomotion.Request(world,p,new("jump",2))!=null)==blocked &&
                npc.TryJump(scene,target)!=blocked,"takeoff eligibility");
            if(blocked){Check(p.Vertical==0 && npc.Vertical==0,"overload impulse");continue;}
            double peak=0,delay=0;
            for(int tick=0;tick<45;tick++)
            {
                Locomotion.Tick(p,scene,p.X,p.Z);
                npc.Update(world,scene,target,[]);
                Check(Math.Abs(p.Lift-npc.Lift)<1e-8 && p.Vertical==npc.Vertical &&
                    p.Landing==npc.Landing,"trajectory or landing mismatch");
                peak=Math.Max(peak,p.Lift);delay=Math.Max(delay,p.Landing);
            }
            Console.WriteLine($"Jump: {load.Total} / {load.Limit} g, apex {peak:F3} m, landing {delay:F3} s");
            if(basePeak==0){basePeak=peak;baseDelay=delay;}
            if(stacks==0)Check(peak==basePeak && delay==baseDelay,"unloading failed to restore jump");
            else Check(peak>0 && peak<basePeak && delay>baseDelay,"load had no effect");
        }
    }
}

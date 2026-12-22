using Sdvig;

public static class PatrolMercyChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    public static void Run()
    {
        var (world,map,player)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(world);
        var target=map.Targets.First(t=>t.Rival is {Team:1});
        int district=map.Id,id=target.Id,benefactor=player.Id;
        var rival=target.Rival!;
        void Step(params Player[] observers)
        {
            map.Time+=Simulation.Step;
            rival.Update(world,map,target,observers);
        }
        void Approach(Player p)
        {
            p.X=target.X;p.Y=target.Y-Physics.Eye;p.Z=target.Z+.3;
            p.Arriving=false;
        }
        Approach(player);
        target.Hp=target.MaxHp/3;rival.Morale=.1;rival.Memory=2;
        Step(player);
        Step(player);
        player.X+=8;
        Step(player);
        Check(rival.Surrendered && rival.SparedBy==benefactor,"Mercy did not identify the player");

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        world=save.File.Read();
        player=world.Connect("a",true);
        world.Return(player,false,true);
        map=world.Maps[district];
        Check(map.Generation>0,"District did not refresh");
        target=map.Targets.Single(t=>t.Id==id);rival=target.Rival!;
        Check(rival.SparedBy==benefactor && rival.Surrendered && rival.Mode=="spared" &&
            rival.Ammo==0 && target.HeldWeapon==null,"Lost identity or disarmament");

        var other=world.Connect("other",true);
        world.Enter(other,map);
        Approach(other);
        Step(other);
        Check(rival.Event==0,"Recognized a different player");
        world.Enter(player,map);
        Approach(player);
        Step(other,player);
        Check(rival.GreetedBenefactor && rival.Reaction=="greet" && rival.Event==1,"Missing recognition");
        save.File.Write(world,true);
        world=save.File.Read();map=world.Maps[district];
        target=map.Targets.Single(t=>t.Id==id);rival=target.Rival!;
        player=world.Connect("a",true);Approach(player);
        for(int i=0;i<100;i++)Step(player);
        Check(rival.Event==1 && rival.Gesture==0,"Greeting replayed after reload");
        player.X+=8;Step(player);
        Approach(player);Step(player);
        Check(rival.Event==2 && rival.Reaction=="greet" && rival.Focus==0 && rival.Shots==0,"Later encounter");
    }
}

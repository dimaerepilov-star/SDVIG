using Sdvig;
using System.Numerics;
using System.Reflection;
using System.Text.Json;

public static class PatrolDecisionChecks
{
    static void Check(bool value,string message)
    {
        if(!value)throw new Exception(message);
    }

    static (World world,Sector map,Target leader,Target wing,Player player) Scene()
    {
        var world=World.New();
        world.Locker=new();
        var leader=Target.At(1,"drone",9,9,100);
        var wing=Target.At(2,"drone",12,9,100);
        leader.Rival!.Team=wing.Rival!.Team=1;
        wing.Rival.Place=1;
        var map=new Sector {Id=3,Time=1,Targets=[leader,wing],Patrols=[
            new Patrol {Id=1,Count=2,Stops=[new(9,9),new(9,14)]}]};
        var player=new Player {Id=7,Zone=3,X=12,Z=22};
        return (world,map,leader,wing,player);
    }

    static void Surrender()
    {
        var (world,map,target,_,player)=Scene();
        var rival=target.Rival!;
        rival.Update(world,map,target,[]);
        int id=target.HeldWeapon!.Id;
        rival.Ammo=3;rival.Special=1;target.Hp=30;rival.Morale=.1;rival.Memory=2;
        rival.Update(world,map,target,[]);
        var cache=map.Caches!.Single();
        var weapon=cache.Items.Single();
        Check(rival.Surrendered && target.HeldWeapon==null && rival.Ammo==0 &&
            cache.Visible==1 && weapon.Id==id && weapon.Loaded==3 && weapon.Special==1,"Surrender transfer");
        player.X=target.X+1;player.Z=target.Z;
        rival.Update(world,map,target,[player]);
        player.X+=9;
        rival.Update(world,map,target,[player]);
        Check(target.Hp>0 && rival.Shots==0 && rival.SparedBy==player.Id && rival.Mode=="spared","Mercy");
        target=JsonSerializer.Deserialize<Target>(JsonSerializer.Serialize(target))!;
        Check(target.Rival!.SparedBy==player.Id,"Mercy memory");
        var bag=new Backpack();
        Check(ActorActions.Take(bag,cache,cache.Revision,id,false,false)==ActorActions.Pickup.Taken,"Pickup");
        target.Hp=0;
        Salvage.Retire(world,map,target);
        Salvage.Retire(world,map,target);
        Check(!map.Caches!.SelectMany(c=>c.Items).Any(i=>i.Assembly) && bag.Items.Single().Id==id,"Duplicate weapon");
    }

    static void SurrenderSave()
    {
        var (world,map,player)=DeliveryChecks.Region(3);
        DistrictJobs.Migrate(world);
        world.Routes.Add(3);
        var target=map.Targets.First(t=>t.Rival is {Team:>0} && t.Chief==null);
        var rival=target.Rival!;
        rival.Update(world,map,target,[]);
        int id=target.HeldWeapon!.Id;
        target.Hp=target.MaxHp/3;
        rival.Memory=2;rival.Morale=.1;rival.Ammo=3;rival.Special=1;
        rival.Update(world,map,target,[]);
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        var restored=save.File.Read();
        var district=restored.Maps[map.Id];
        var actor=district.Targets.Single(t=>t.Id==target.Id);
        var cache=district.Caches!.Single(c=>c.Items.Any(i=>i.Id==id));
        Check(actor.Hp>0 && actor.Rival!.Surrendered && actor.HeldWeapon==null &&
            cache.Kind=="left" && cache.Visible==1 && cache.Items.Single() is {Loaded:3,Special:1},"Ground weapon after load");
        var bag=restored.Players.Values.Single(p=>p.Id==player.Id).Grid!;
        Check(ActorActions.Take(bag,cache,cache.Revision,id,false,true)==ActorActions.Pickup.Taken,"Pickup after load");
        Salvage.CheckWorld(restored);
        cache.Items.Add(bag.Items.Single(i=>i.Id==id).Loose());
        bool rejected=false;
        try { Salvage.CheckWorld(restored); }
        catch(InvalidDataException){rejected=true;}
        Check(rejected,"Duplicate in backpack and cache accepted");
        cache.Items.Clear();
        actor.Hp=0;
        Salvage.Retire(restored,district,actor);
        Salvage.Retire(restored,district,actor);
        save.File.Write(restored,true);
        var final=save.File.Read();
        Check(final.Players.Values.Single(p=>p.Id==player.Id).Grid!.Items.Count(i=>i.Id==id)==1 &&
            !final.Maps[district.Id].Caches!.SelectMany(c=>c.Items).Any(i=>i.Id==id),"Pickup ownership after death and reload");
    }

    static void Reports()
    {
        var (world,map,leader,wing,player)=Scene();
        leader.Rival!.Focus=player.Id;
        leader.Rival.React(map,leader,player,8);
        var listener=wing.Rival!;
        Check(listener.Heard!=0 && listener.Suspect==player.Id,"Missing local report");
        map.Time=listener.ReportUntil+.01;
        listener.Update(world,map,wing,[]);
        Check(listener.Heard==0 && listener.Suspect==0 && listener.Memory==0,"Stale report");
    }

    static void NearMiss()
    {
        var (_,map,target,_,_)=Scene();
        var rival=target.Rival!;
        var start=new Vector3(8,1.55f,4);
        var method=typeof(Simulation).GetMethod("PatrolMiss",BindingFlags.Static|BindingFlags.NonPublic)!;
        method.Invoke(null,[map,start,new Vector3(8,1.55f,7),null]);
        Check(rival.Morale==1,"Reacted beyond impact");
        method.Invoke(null,[map,start,new Vector3(8,1.55f,13),null]);
        Check(target.Hp==100 && rival.Startle>map.Time && rival.Morale<1,"Missing near miss");
    }

    static void Maneuver()
    {
        var (world,map,leader,wing,player)=Scene();
        var rival=wing.Rival!;
        leader.Rival!.Focus=rival.Focus=player.Id;
        rival.Suspect=player.Id;
        rival.Update(world,map,wing,[player]);
        Check(rival.Flanking,"Missing flank");
        leader.Hp=0;
        rival.Update(world,map,wing,[player]);
        Check(!rival.Flanking,"Flank survived loss of support");
        map.Time+=2;
        rival.Update(world,map,wing,[player]);
        var old=rival.Goal;
        map.Blocks.Add(new Block(old.X,old.Z,.8,.8,3));
        rival.Update(world,map,wing,[player]);
        Check(old!=rival.Goal && map.Paths.Free(rival.Goal),"Blocked cover retained");
    }

    public static void Run()
    {
        Surrender();
        SurrenderSave();
        Reports();
        NearMiss();
        Maneuver();
    }
}

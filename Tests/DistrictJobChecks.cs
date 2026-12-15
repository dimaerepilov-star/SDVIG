using Sdvig;

internal static class DistrictJobChecks
{
    static void Check(bool ok,string issue)
    {
        if(!ok)throw new Exception("District jobs: "+issue);
    }

    public static void Run()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
        var a=w.Connect("a");var b=w.Connect("b");
        var old=w.Maps.Values.Single(m=>m.Goal=="sorting");
        old.Lines[0].Running=true;
        a.Accepted.Add(old.Id);
        DistrictJobs.Migrate(w);
        Check(w.Jobs!.Select(j=>j.Goal).Order().SequenceEqual(["bolts","cloth","wire"]),"unexpected board");
        var job=w.Jobs!.Single(j=>j.Goal=="cloth");
        Check(job.Id==old.Id && job.Count==1 && a.Accepted.Contains(job.Id),"lost legacy progress");
        Check(Commands.Apply(w,b,new("accept",job.Id))==null &&
            Commands.Apply(w,b,new("accept",job.Id))==null && b.Accepted.Count(id=>id==job.Id)==1,"repeat acceptance");
        Check(Commands.Apply(w,b,new("deploy",job.Id))!=null && b.Zone==0,"legacy deployment allowed");

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();
        a=w.Connect("a");b=w.Connect("b");
        job=w.Jobs!.Single(j=>j.Goal=="cloth");
        Check(job.Id==old.Id && job.Count==1 && a.Accepted.Contains(job.Id) && b.Accepted.Contains(job.Id),
            "reload changed the active job");

        var map=RegionLayout.Build(w.NextMap++,Routes.Get(job.Region),8866+job.Region, w.Rules!.Difficulty);
        w.Maps.Add(map.Id,map);
        w.Enter(a,map);
        var bag=a.Grid!;
        Check(map.Caches!.SelectMany(box=>box.Items).Any(item=>item.Origin==job.Region && item.Key==job.Goal),
            "district supplies were not marked");
        Find Sample()=>w.Locker!.Create(job.Goal) with {Origin=job.Region};
        Locker.Deposit(b.Stash,Sample());
        Check(b.Stash.Single(i=>i.Key==job.Goal).Origin==0,"a returned item can be delivered twice");
        var invalid=new[]{Sample() with {Origin=job.Region%8+1},Sample() with {Brought=true},
            Sample() with {Issued=true},Sample() with {Owner=b.Id}};
        bag.Items.AddRange(invalid);
        DistrictJobs.Evacuated(w,a,job.Region);
        Check(w.Jobs!.Single(j=>j.Id==old.Id).Count==1,"counted unrelated or ineligible goods");
        foreach(var item in invalid)bag.Items.Remove(item);

        int need=job.Required-job.Count;
        Check(need>0 && bag.Add(w.Locker!,job.Goal,need)==need,"cargo did not fit");
        for(int i=0;i<bag.Items.Count;i++)
            if(bag.Items[i].Key==job.Goal)bag.Items[i]=bag.Items[i] with {Origin=job.Region};
        bag.Sync(a);
        var before=new[]{a,b}.Select(p=>(Player:p,p.Wallet,p.Progress.Points,p.Progress.Wins,p.Relations!.Supply)).ToArray();
        foreach(var member in before)member.Player.Career.Spent["bolts"]=1;
        var exit=map.Exits[0];
        a.X=exit.X;a.Z=exit.Z;a.Y=exit.Y;a.Arriving=false;
        for(int i=0;i<100 && a.Zone==map.Id;i++)FieldActions.Step(w,map,a);
        Check(a.Zone==0 && a.LastTrip?.Outcome=="delivered","automatic exit failed");
        foreach(var (player,wallet,points,wins,supply) in before)
            Check(!player.Accepted.Contains(old.Id) && player.Progress.Points==points+1 && player.Progress.Wins==wins+1 &&
                player.Wallet>wallet && player.Relations!.Supply==supply+1 && player.Career.Spent.Count==0,
                "missing shared reward or restock");
        Check(before.Sum(m=>m.Player.Wallet-m.Wallet)==job.Reward,"incorrect total payment");
        Check(a.Prepared.All(t=>t.Origin==0),"marked goods returned to base");
        Check(!w.Jobs!.Any(j=>j.Id==old.Id) && Commands.Apply(w,b,new("accept",old.Id))!=null,"stale job accepted");
    }
}

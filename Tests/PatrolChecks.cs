using Sdvig;
using System.Diagnostics;

internal static class PatrolChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    public static void Groups()
    {
        int members=0,traffic=0,chiefs=0,onTask=0,stuck=0;
        var watch=Stopwatch.StartNew();
        foreach(int route in Enumerable.Range(1,8).Concat([17003,17027,17035]))
        {
            var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
            var map=route<9?RegionLayout.Build(w.NextMap++,Routes.Get(route),8866+route,2):Sector.Generate(2,"drone",route);
            w.Maps[map.Id]=map;
            var p=w.Connect("a",true);w.Enter(p,map);
            var team=map.Patrols!;
            Check(team.Count>0 && team.All(g=>g.Count>=2 && g.Stops.Length>=2),"incomplete group "+route);
            var chief=map.Targets.SingleOrDefault(t=>t.Chief!=null);
            if(chief!=null)
            {
                chiefs++;
                Check(chief.MaxHp>100 && map.Targets.Any(t=>t.Rival?.Team==chief.Rival?.Team && t.Origin>route && t.MaxHp==100),"visiting team");
            }
            Check(map.Targets.Where(t=>t.Chief==null).All(t=>t.MaxHp==100),"base health");
            int count=map.Targets.Count;
            members+=count;
            var far=new double[count];
            var prior=map.Targets.Select(Waypoint.At).ToArray();
            int budget=map.Reserve;
            map.ArrivalTime=32;
            for(int frame=0;frame<3600;frame++)
            {
                Simulation.Tick(w);
                for(int j=0;j<count;j++)
                {
                    var t=map.Targets[j];
                    var here=Waypoint.At(t);
                    var distance=here.Distance(prior[j]);
                    if(distance>.11 || !map.Paths.Free(here))throw new Exception($"invalid step {route} {j} {here} on {frame}");
                    prior[j]=here;
                    far[j]=Math.Max(far[j],here.Distance(Waypoint.Home(t)));
                    if(frame%5!=0)continue;
                    for(int k=0;k<j;k++)
                        if(here.Distance(prior[k])<.733)throw new Exception($"overlap {route} {j} {k} on {frame}");
                }
                if(frame==1570)
                {
                    var q=w.Connect("b",true);w.Enter(q,map);
                    Check(map.Targets.Count(t=>t.Chief!=null)==(chief==null?0:1),"copied team");
                    w.Disconnect(q);
                }
            }
            for(int j=0;j<count;j++)
            {
                if(far[j]>10)traffic++;
                if(far[j]<3){stuck++;Console.WriteLine($"      stalled {route} / {j} at {prior[j]}");}
            }
            onTask+=team.Count(g=>g.Laps>0);
            Check(Patrol.Valid(map) && map.Targets.Count==count+budget*2 && map.Reserve==0,"arrival count "+route);
            using var save=new CampaignChecks.TestWorld();
            save.File.Write(w,false);
            var restored=save.File.Read();
            var copy=restored.Maps[map.Id];
            Check(copy.Targets.Select(Waypoint.At).SequenceEqual(map.Targets.Select(Waypoint.At)) &&
                copy.Patrols!.Select(g=>g.Index).SequenceEqual(team.Select(g=>g.Index)),"patrol reset on reload");
        }
        Console.WriteLine($"      {traffic}/{members} walked >10m, {onTask} loops, {chiefs} bosses, {stuck} stalled; {watch.Elapsed.TotalSeconds:F2}s");
        Check(chiefs==3 && traffic>=members*.92 && stuck==0,"patrol progress");
    }

    public static void Prizes()
    {
        int packs=0,clothes=0;
        foreach(var (route,title) in new[]{(2,"Дозор"),(4,"Отливка"),(5,"Последний рейс")})
        {
            using var save=new CampaignChecks.TestWorld();
            var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();
            var map=RegionLayout.Build(w.NextMap++,Routes.Get(route),8821+route,2);
            w.Maps[map.Id]=map;
            w.Enter(w.Connect("a",true),map);
            var boss=map.Targets.Single(t=>t.Chief!=null);
            Check(boss.PackSize==6 && boss.Cut==3 && boss.Hat==4 && boss.Outfit!=null,"missing leader gear");
            int before=map.Caches!.Count;
            foreach(var t in map.Targets.Where(t=>t.Rival!=null))
            {
                t.Hp=0;
                Salvage.Retire(w,map,t);
                Salvage.Retire(w,map,t);
                Check(t.Settled && map.Caches.Count==++before,"duplicate reward");
                foreach(var item in map.Caches[^1].Items)
                {
                    if(item.Type.PackWidth>0)
                    {
                        Check(t.PackSize==item.Type.PackWidth && item.Integrity<100,"pack mismatch");
                        packs++;
                    }
                    if(item.Type.Cut!=0)
                    {
                        Check(t.Grade==item.Type.Grade && (item.Type.Cut==t.Cut || item.Type.Cut==t.Hat),"outfit mismatch");
                        clothes++;
                    }
                    if(item.Parts!=null)Check(item.Parts.SequenceEqual(t.Outfit!),"item mismatch");
                }
            }
            Find Get(Sector area)=>area.Caches!.SelectMany(b=>b.Items).Single(i=>i.Title==title);
            var prize=Get(map);
            Check(prize.Source==boss.Chief && prize.Parts!.SequenceEqual(boss.Outfit!),"prize mismatch");
            save.File.Write(w,false);
            var restored=save.File.Read();
            var copy=restored.Maps[map.Id];
            var leader=copy.Targets.Single(t=>t.Chief!=null);
            Salvage.Retire(restored,copy,leader);
            Check(leader.Settled && Get(copy).Id==prize.Id && copy.Caches!.Count==before,"prize after reload");
        }
        Check(packs>0 && clothes>0,"no equipment in sample");
        Console.WriteLine($"3 unique prizes, {packs} backpacks, {clothes} clothing items match their owners");
    }

    public static void Awareness()=>Awareness(null);

    public static void Awareness(Action<string>? trace)
    {
        var world=World.New();Yard17.Attach(world,Yard17.East);world.Rules=new();
        var visitor=world.Connect("observer",true);
        var second=world.Connect("base",true);
        var scene=new Sector{Id=8,Width=120,Depth=120,Goal="region",Region=1,Patrols=[],Seed=2000};
        world.Maps.Add(scene.Id,scene);
        Target Actor(int id,double x,double z,double yaw,int team)
        {
            var a=Target.At(id,"drone",x,z,100);
            a.Rival!.Team=team;a.Rival.Yaw=yaw;
            a.Timer=300;
            scene.Targets.Add(a);
            if(scene.Patrols!.Count<team)
                scene.Patrols.Add(new Patrol{Id=team,Stops=[new(x,z),new(x-4,z)],Count=1,Until=300});
            return a;
        }
        var guard=Actor(1,30,30,0,1);
        var near=Actor(2,39,30,Math.PI/2,2);
        var far=Actor(3,60,30,Math.PI,3);
        var separated=Actor(4,22,30,Math.PI,4);
        scene.Blocks.Add(new(26,30,.4,18,3));
        Player[] players=[visitor,second];
        var previous=new Dictionary<int,string>();
        void Tick(int frames)
        {
            for(int i=0;i<frames;i++)
            {
                scene.Time+=Simulation.Step;
                foreach(var t in scene.Targets)t.Rival!.Update(world,scene,t,players);
                if(trace==null)continue;
                foreach(var t in scene.Targets)
                {
                    var r=t.Rival!;
                    string observation=r.Focus!=0?"contact":r.Memory<=0?"none":r.Heard!=0?"message":"memory";
                    string state=observation+"/"+r.Mode;
                    if(previous.GetValueOrDefault(t.Id)==state)continue;
                    string reason=r.Mode switch
                    {
                        "listen"=>"message_received",
                        "search" when r.Memory<=0=>"memory_expired",
                        "search" when r.Recent!=0=>"contact_lost",
                        "search" when r.Heard!=0=>"shared_observation",
                        "search"=>"unconfirmed_observation",
                        "shift" or "cover" when r.Focus!=0=>"confirmed_contact",
                        "wait" or "rest"=>"scheduled_stop",
                        _=>"other"
                    };
                    trace(FormattableString.Invariant($"{scene.Time:F3},{t.Id},{observation},{r.Notice:F2},{r.Morale:F2},{r.Mode},{previous.GetValueOrDefault(t.Id,"initial")},{reason}"));
                    previous[t.Id]=state;
                }
            }
        }
        visitor.Zone=scene.Id;visitor.Arriving=false;
        visitor.X=30;visitor.Z=19;
        Tick(45);
        Check(scene.Targets.All(t=>t.Rival!.Focus==0),"unseen visitor");
        visitor.Z=39;
        Tick(8);
        Check(guard.Rival!.Notice>0 && guard.Rival.Focus==0,"no hesitation");
        Tick(26);
        Check(guard.Rival.Focus==visitor.Id && guard.Rival.Witnesses==1,"yard player counted");
        Check(near.Rival!.Heard!=0 && separated.Rival!.Heard==0 && far.Rival!.Heard==0,"non-local alarm");
        var summary=near.Rival.LastX;
        visitor.X=31;
        Tick(1);
        Check(near.Rival.LastX==summary,"live target appeared in message");
        visitor.X=100;visitor.Z=100;
        Tick(3);
        Check(guard.Rival.Focus==0 && guard.Rival.Mode=="search" && guard.Rival.LastX==31,"lost memory");
        Tick(230);
        Check(guard.Rival.Focus==0 && guard.Rival.Memory==0 && far.Rival!.Heard==0,"permanent memory or echo");
        Tick(45);
        Check(guard.Rival.Mode is "wait" or "rest","did not calm");
    }

    public static void WalkGraph()
    {
        int outward=0,back=0;
        var watch=Stopwatch.StartNew();
        var path=new List<Waypoint>();
        for(int i=0;i<100;i++)
        {
            var m=Sector.Generate(5,"drone",17000+i);
            void Walk(Waypoint from,Waypoint end)
            {
                Check(m.Paths.Plan(from,end,path,12500),$"no route, {m.Seed}, {from} -> {end}");
                foreach(var node in path)
                {
                    int count=(int)(from.Distance(node)*18)+1;
                    for(int step=1;step<=count;step++)
                    {
                        double x=from.X+(node.X-from.X)*step/count,z=from.Z+(node.Z-from.Z)*step/count;
                        if(!Physics.Clear(m,x,z))throw new Exception($"corner cut {m.Seed} {from} -> {node}, {x:F2} {z:F2}");
                    }
                    from=node;
                }
                Check(from.Distance(end)<.005,"wrong endpoint");
            }
            var start=new Waypoint(m.StartX,m.StartZ);
            foreach(var bay in m.Bays.Take(10))
            {
                var point=new Waypoint(bay.X,bay.Z);
                Walk(start,point);outward++;
                Walk(point,start);back++;
            }
            if(i<59){Walk(Waypoint.Home(m.Targets[^1]),start);back++;}
        }
        Check(outward==1000 && back==1059,"route coverage");
        Console.WriteLine($"      {outward} shop entries, {back} returns on 100 layouts in {watch.Elapsed.TotalSeconds:F2}s");
    }
}

using Sdvig;
using System.Text.Json;

public static class OutingChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    static void Ticks(World w,int n)
    {
        for(int i=0;i<n;i++)Simulation.Tick(w);
    }

    static void Do(World w,Player p,Command cmd)
    {
        if(Commands.Apply(w,p,cmd) is string error)throw new Exception($"{cmd.Type} failed: {error}");
    }

    static Command Interact(World w,Player p,string verb)
    {
        var prompt=FieldActions.Prompt(w,w.Maps[p.Zone],p);
        Check(prompt?.Verb==verb,$"Expected {verb} prompt, received {prompt?.Verb}");
        return new("interact",p.Zone,Text:verb,Tile:prompt!.Id);
    }

    static (World w,Sector m,Player a,Player b) Pair()
    {
        var w=World.New();
        var a=w.Connect("a");var b=w.Connect("b");var m=w.Maps[3];
        w.Enter(a,m);w.Enter(b,m);
        a.Arriving=b.Arriving=false;
        return (w,m,a,b);
    }

    public static void Aid()
    {
        var (w,m,a,b)=Pair();
        a.Shield=10;
        FieldActions.Impact(w,m,a,40);
        Check(a.Shield==0&&a.Health==70&&!a.Down,"Health overflow");
        Do(w,a,new("heal",3));Ticks(w,32);
        FieldActions.Impact(w,m,a,30);
        Check(a.Action==null&&a.Kits==1&&a.Health==40,"Interrupted kit spent");
        Do(w,a,new("heal",3));Ticks(w,47);
        Check(a.Kits==1&&a.Health==40,"Early healing");
        Ticks(w,1);
        Check(a.Kits==0&&a.Health==85,"Heal amount");
        FieldActions.Impact(w,m,a,200);
        Check(a.Down&&a.Health==0&&Commands.Apply(w,a,new("heal",3))!=null,"Kit required");
        var pos=(a.X,a.Z);
        a.Input(new(Forward:1,Fire:true,Zone:3));
        Ticks(w,1);
        Check((a.X,a.Z)==pos&&a.Shots==0,"Downed player moved");
        Do(w,b,Interact(w,b,"help"));Ticks(w,10);
        b.X+=4;Ticks(w,1);
        Check(b.Action==null&&a.Down,"Help continued out of reach");
        b.X-=4;
        Do(w,b,Interact(w,b,"help"));Ticks(w,71);
        Check(a.Down,"Instant rescue");
        Ticks(w,1);
        Check(!a.Down&&a.Health==45&&b.Rescues==1&&b.Kits==1,"Rescue failed or spent teammate kit");
        FieldActions.Impact(w,m,b,300);
        Do(w,b,new("heal",3));Ticks(w,89);
        Check(b.Down&&b.Kits==1,"Self rescue too soon");
        Ticks(w,1);
        Check(!b.Down&&b.Kits==0&&b.Health==45,"Self rescue");
        FieldActions.Impact(w,m,b,300);
        Do(w,b,new("extract",3));
        Check(b.Zone==0&&b.LastTrip?.Outcome=="down","Emergency evacuation");
    }

    public static void InventoryAndSharing()
    {
        var (w,m,a,b)=Pair();
        m.Drops.Clear();
        m.Drops.Add(new(400,a.X,a.Z,45));
        Inventory.Collect(w,m,a);
        Check(a.Cargo==40&&a.Used==a.Slots&&m.Drops.Single().Value==5,"Partial pickup");
        m.Drops.Add(new(401,a.X,a.Z,0,"arc"));
        Inventory.Collect(w,m,a);
        Check(a.Sample=="arc"&&a.Used==6&&m.Drops.Count==1,"Quest pocket blocked");
        var drop=new Command("drop",3,a.BagRevision,"material",Tile:7);
        Do(w,a,drop);
        Check(Commands.Apply(w,a,drop)!=null&&a.Cargo==33,"Duplicate drop");
        var item=m.Drops.Single(d=>d.Manual);
        Check(item.Value==7&&item.Kind=="material","Wrong quantity");
        m.Drops.RemoveAll(d=>!d.Manual);
        Inventory.Collect(w,m,a);
        Check(a.Cargo==33,"Automatically reclaimed manual drop");
        b.X=a.X;b.Z=a.Z;
        b.Y=District.Roof;
        Check(FieldActions.Prompt(w,m,b)==null,"Loot through floor");
        b.Y=0;
        var take=Interact(w,b,"take");
        Do(w,b,take);
        Check(Commands.Apply(w,a,take)!=null&&b.Cargo==7&&a.Cargo==33,"Transfer duplicated");
        Do(w,a,new("drop",3,a.BagRevision,"aid"));
        Do(w,b,Interact(w,b,"take"));
        Check(a.Kits==0&&b.Kits==2,"Aid transfer");
        a.Kit=a.Kit with {Haul=2};
        Check(a.Slots==7&&a.RoomForCargo==23,"Extra bag slot");
        a.X=18;a.Z=50;a.Y=-2;
        Check(Commands.Apply(w,a,new("drop",3,a.BagRevision,"material",Tile:1))!=null,"Dropped on stairwell");
    }

    public static void Delivery()
    {
        var (w,m,a,b)=Pair();
        var op=m.Outing!;
        op.Clock=Outing.Wait+1;
        op.Stops[0]=new(a.X,0,a.Z,"Склад");
        var claim=Interact(w,a,"claim");
        Do(w,a,claim);Do(w,b,Interact(w,b,"claim"));
        Ticks(w,36);
        Check(op.Claimed&&a.Parcel&&!b.Parcel&&b.Action==null&&a.Used==3,"Shipment conflict");
        Check(Commands.Apply(w,b,claim)!=null,"Stale claim");
        Do(w,a,new("drop",3,a.BagRevision,"parcel"));
        Do(w,b,Interact(w,b,"take"));
        Check(!a.Parcel&&b.Parcel,"Parcel transfer");
        a.X=b.X=op.Exit.X;a.Z=b.Z=op.Exit.Z;
        Check(Commands.Apply(w,b,new("extract",3))!=null,"Exit still locked");
        a.X=op.Panel.X;a.Y=op.Panel.Y;a.Z=op.Panel.Z;
        Do(w,a,Interact(w,a,"panel"));Ticks(w,54);
        Check(op.Unlocked&&Outing.ExitAt(b,m)==2,"Panel did not unlock for team");
        Do(w,b,new("extract",3));Ticks(w,22);
        b.X+=3;Ticks(w,1);
        Check(b.Action==null,"Exit did not cancel on movement");
        b.X-=3;
        Do(w,b,new("extract",3));
        FieldActions.Impact(w,m,b,1);
        Check(b.Action==null,"Exit did not cancel on armor hit");
        Do(w,b,new("extract",3));Do(w,b,new("extract",3));
        Check(b.Action==null,"Exit cannot be cancelled");
        b.Cargo=3;
        Expedition.Extract(w,b);
        Check(w.Balance==17*Rubles.Unit&&b.Delivered==17*Rubles.Unit&&b.LastTrip is {Parcel:Outing.ParcelValue,Cargo:3,Outcome:"delivered"} &&
            b.LastTrip.Exit==op.Exit.Name && a.Zone==m.Id,"Alternative extraction");
        Check(Commands.Apply(w,b,new("extract",3))!=null&&w.Balance==17*Rubles.Unit,"Duplicate award");
    }

    public static void Timetable()
    {
        var (w,m,a,b)=Pair();
        var op=m.Outing!;
        a.Arriving=b.Arriving=true;
        Ticks(w,340);
        Check(op.Clock==0,"Clock ran before first input");
        b.Input(new(Forward:.1,Zone:3));
        Ticks(w,303);
        Check(op.Available&&op.Cycle==0,"Missing first stop");
        op.Clock=Outing.Wait+Outing.Window-.4;
        op.Stops[0]=new(a.X,0,a.Z,"Склад");
        Do(w,a,Interact(w,a,"claim"));Ticks(w,15);
        Check(!a.Parcel&&!op.Available&&!op.Claimed&&a.Action==null,"Claiming after departure");
        Ticks(w,1351);
        Check(op.Available&&op.Cycle==1&&op.Stop==op.Stops[1],"Next stop");
        w.Disconnect(a);w.Disconnect(b);
        var time=op.Clock;Ticks(w,50);
        Check(op.Clock==time,"Empty sector advanced");
    }

    public static void Restart()
    {
        var path=Path.Combine(Path.GetTempPath(),$"sdvig-06-{Guid.NewGuid():N}.json");
        try
        {
            var (w,m,a,b)=Pair();
            var op=m.Outing!;
            op.Clock=65;op.Unlocked=true;
            a.Health=58;a.Cargo=12;
            Do(w,a,new("drop",3,a.BagRevision,"material",Tile:4));
            Do(w,a,new("heal",3));
            FieldActions.Impact(w,m,b,300);
            Ticks(w,7);
            var file=new WorldFile(path);
            file.Write(w);
            var restored=file.Read();
            var active=restored.Maps[m.Id];var p=restored.Connect("a");var q=restored.Connect("b");
            Check(p.Health==58&&p.Cargo==8&&p.Kits==1&&p.Action==null,"Consumed kit or lost contents on restart");
            Check(q.Down&&q.DownTime==b.DownTime&&active.Outing!.Unlocked&&active.Outing.Clock==op.Clock,"Lost rescue/event interval");
            Check(active.Drops.Count(d=>d.Kind=="aid")==4&&active.Drops.Single(d=>d.Manual).Value==4,"Lost manual drop or duplicated kits");
            Do(restored,p,Interact(restored,p,"help"));Ticks(restored,72);
            Check(!q.Down&&p.Rescues==1,"Rescue failed after restart");
        }
        finally{File.Delete(path);}
    }

    public static void Rivals()
    {
        foreach(string key in new[]{"ks-m","ks-k","ks-d","rubezh"})
        {
            var w=World.New();var a=w.Connect("a");var b=w.Connect("b");
            var m=w.Maps[2];
            a.Gear[0]=a.Gear[0] with {Kind=key};
            a.Gear[8]=a.Gear[8] with {Kind="pine"};
            a.Stats=Armory.Describe(a.Gear);
            w.Enter(a,m);
            var t=Target.At(0,"drone",a.X,a.Z-5,100);m.Targets=[t];
            var r=t.Rival!;
            r.Wait=30;t.Timer=.1;
            Ticks(w,18);
            Check(r.Mode=="patrol"&&r.Shots==0,"Arrival protection");
            a.Arriving=false;
            Ticks(w,17);
            Check(r.Mode=="signal"&&r.Charge>0&&r.Shots==0&&r.Focus==a.Id,"Missing warning");
            w.Enter(b,m);
            Check(m.RivalGear.SequenceEqual(a.Gear)&&m.RivalStats==a.Stats,"Late join changed loadout");
            using var scene=JsonDocument.Parse(Messages.Scene(m,b));
            Check(scene.RootElement.GetProperty("rivals").GetProperty("gear")[0].GetProperty("kind").GetString()==key,"Wrong model");
            var shield=a.Shield;
            Ticks(w,11);
            Check(r.Shots==1&&r.Ammo==a.Stats.Magazine-1&&r.Follow>0&&a.Shield<shield&&m.Bolts.Count==0,"Missed initial volley "+key);
            // Give both controllers the same partial magazine and trigger from this tick.
            r.Ammo=2;r.Cooldown=0;
            string family=a.Stats.Family.Length==0?"ammo":a.Stats.Family;
            b.Gear=a.Gear.ToArray();
            b.Stats=a.Stats with {Family=family};
            b.Body=new Body();b.Grid=new Backpack();
            b.Grid.Items.Add(new Find(987,family,3));
            r.Supplies!.Items.Clear();
            r.Supplies.Items.Add(new Find(988,family,3));
            b.Energy=2*Simulation.Cost;b.Cooldown=0;
            int initial=r.Shots;
            bool single=key=="rubezh";
            for(int tick=0;tick<240;tick++)
            {
                a.Shield=a.MaxShield;b.Idle=0;
                b.Keys=b.Keys with {Fire=true,Yaw=Math.PI};
                b.Tap=single;
                Ticks(w,1);
                Check(b.Ammo==r.Ammo && b.Reload==r.Reload && b.Grid.Total(family)==r.Supplies.Total(family),
                    "Weapon cycle diverged "+key+" tick "+tick);
            }
            Check(r.Shots==initial+5 && b.Ammo==0 && b.Grid.Total(family)==0,"Exhausted magazine and reserve");
            b.Stop();b.Arriving=true;
            var changed=m.RivalGear.ToArray();
            changed[8]=Armory.Starter()[8];
            m.EquipRivals(changed);
            r.Supplies.Items.Add(new Find(989,family,2));
            r.Supplies.Secured=989;
            for(int tick=0;tick<120;tick++)
            {
                Ticks(w,1);
                Check(r.Ammo==0 && r.Reload==0 && r.Shots==initial+5,"Empty NPC rearmed from protected stock or equipment change");
            }
            r.Supplies.Secured=0;
            for(int tick=0;tick<180;tick++){a.Shield=a.MaxShield;Ticks(w,1);}
            Check(r.Ammo==0 && r.Reload==0 && r.Shots==initial+7 && r.Supplies.Total(family)==0,
                "Partial resupply did not yield exactly two more shots");
            int finalShots=r.Shots;
            a.Stop();
            a.Arriving=true;
            Ticks(w,10);
            Check(r.Focus==0,"No search after lost contact");
            Ticks(w,175);
            Check(r.Mode=="patrol"&&r.Speed>=0,"No home patrol");
            t.Hp=0;Ticks(w,48);
            Check(r.Mode=="out"&&r.Retired==1.5&&r.Shots==finalShots,"Retired opponent fired");
        }
    }

    public static void Occlusion()
    {
        var w=World.New();
        var m=w.Maps[2]=new Sector{Id=2,Width=24,Depth=24,StartX=12,StartZ=16,Required=1};
        var a=w.Connect("a");w.Enter(a,m);
        var t=Target.At(0,"drone",12,9,65);m.Targets=[t];t.Timer=0;
        var r=t.Rival!;r.Wait=50;
        a.Arriving=false;
        m.Blocks.Add(new(12,13,9,.5,3));
        Ticks(w,120);
        Check(r.Shots==0&&r.Mode=="patrol","Target seen through wall");
        m.Blocks.Clear();Ticks(w,15);
        Check(r.Mode=="signal","No contact after opening");
        m.Blocks.Add(new(12,13,9,.5,3));Ticks(w,90);
        Check(r.Shots==0&&r.Charge==0&&r.Mode=="search"&&t.Z<12.5,"Lost sight, crossed barrier or fired through wall");
        FieldActions.Impact(w,m,a,500);
        var b=w.Connect("b");w.Enter(b,m);b.X=12;b.Z=14;
        m.Blocks.Add(new(12,15,4,.2,3));
        Check(FieldActions.Prompt(w,m,b)==null,"Rescue through wall");
        m.Blocks.Clear();
        Check(FieldActions.Prompt(w,m,b)?.Verb=="help","No rescue prompt in range");
    }
}

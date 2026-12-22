using Sdvig;

internal static partial class LootChecks
{
    static (World world,Player a,Player b,Sector sector) InjuredCrew()
    {
        var world=TestShift();
        world.Rules=new();
        var a=world.Connect("a",true);var b=world.Connect("b",true);
        Ok(world,a,new("travel",1));Ok(world,b,new("travel",1));
        var sector=world.Maps[a.Zone];
        b.X=a.X+1.6;b.Z=a.Z;
        return (world,a,b,sector);
    }
    public static void RescueExit()
    {
        Expect(Body.RecoverySeconds(85,2)==15 && Body.RecoverySeconds(1,5)==40,"trauma limits");
        foreach(bool carry in new[]{true,false})
        foreach(bool cancel in new[]{true,false})
        {
            var (w,m,p)=DeliveryChecks.Region(1);
            var q=w.Connect("companion",true);
            w.Enter(q,m);
            p.Arriving=q.Arriving=false;
            var exit=m.Exits.First();
            p.X=exit.X;p.Z=exit.Z+1.5;
            q.X=p.X;q.Z=p.Z+1.07;
            Body.Strike(w,q,22,4);Body.Strike(w,q,23,6);
            Expect(Outing.ExitAt(q,m,true)==0 && q.Down,"patient must trail the circle");
            Ok(w,p,new("drag",p.Zone,Text:carry?"carry":""));
            Expect(p.CarryingPartner==carry,"carry selection");
            if(carry)Expect(Commands.Apply(w,p,new("jump",p.Zone))!=null,"jump with a passenger");
            for(int i=0;i<100 && p.Zone>0;i++)
            {
                if(cancel && i==35)p.Z=exit.Z+3;
                FieldActions.Step(w,m,p);
                FieldActions.Step(w,m,q);
                if(i==1)Expect((q.Z==p.Z)==carry,"passenger position");
            }
            if(cancel)Expect(p.Zone==m.Id && q.Zone==m.Id && p.Action==null,"cancelled joint exit");
            else Expect(p.Zone==0 && q.Zone==0 && p.LastTrip?.Outcome=="delivered" &&
                q.LastTrip?.Outcome=="delivered" && q.LastTrip.Exit==exit.Name && !q.Down &&
                p.Dragging==0,"rescue exit must deliver both players");
        }
    }

    public static void AidStates()
    {
        var (world,a,b,sector)=InjuredCrew();
        var c=world.Connect("c",true);Ok(world,c,new("travel",1));
        c.X=a.X-1.6;c.Z=a.Z;
        var body=a.Body!;var vault=world.Locker!;
        void Step(int ticks)
        {
            for(int i=0;i<ticks;i++)
            foreach(var p in new[]{a,b,c})if(p.Zone>0)FieldActions.Step(world,world.Maps[p.Zone],p);
        }
        void Help(Player person,string verb)=>Ok(world,person,new("interact",person.Zone,Text:verb,Tile:a.Id));
        Body.Strike(world,a,21,5);
        Expect(!a.Down && body.Zones[5]==58 && body.Zones[6]==100,"first trauma should be local");
        Body.Strike(world,a,25,4);
        Expect(body.State==Body.Unconscious && a.Down,"repeat trauma");
        int ticks=(int)Math.Ceiling(body.Clock/Simulation.Step);
        Expect(ticks>=450 && ticks<=1200,"recovery outside 15–40 seconds");
        Step(ticks-1);
        Expect(a.Down,"woke too soon");
        Step(2);
        Expect(!a.Down && body.Zones[4]==50 && a.Health==54,"stable recovery changed wounds");
        Body.Strike(world,a,20,6);Body.Strike(world,a,13,2,true);
        Expect(!a.Down && body.Bleeding==3,"bleeding state");
        Step(52);
        Expect(a.Down && body.State==Body.Unconscious,"bleed did not affect alertness");
        Ok(world,b,new("drag",b.Zone));
        Step(8);
        Expect(a.X>sector.StartX+.1 && b.Dragging==a.Id,"drag did not move partner");
        Ok(world,b,new("drag",b.Zone));
        Help(b,"stabilize");Ok(world,b,new("cancel",b.Zone));
        Expect(b.Grid!.Total("bandage")==1,"cancelled treatment consumed supply");
        Help(b,"stabilize");Help(c,"stabilize");Step(54);
        Expect(body.State==Body.Unconscious && body.Bleeding==0 && b.Grid.Total("bandage")+c.Grid!.Total("bandage")==1,"competing aid");
        Step(25);
        Expect(!a.Down && b.Rescues+c.Rescues==1,"assisted recovery");
        Body.Strike(world,a,35,3);
        Expect(body.State==Body.Fallen && Commands.Apply(world,b,new("interact",b.Zone,Text:"revive",Tile:a.Id))!=null,"missing defib");
        Step(30*125);
        Expect(body.State==Body.Fallen && a.Zone==sector.Id && a.Down,"hard cooperative timeout");
        foreach(var p in new[]{a,b,c}){p.Grid!.Add(vault,"defib",1);p.Grid.Sync(p);}
        Expect(Commands.Apply(world,a,new("heal",a.Zone,Text:"defib"))!=null,"self revive");
        Help(b,"revive");Help(c,"revive");Step(120);
        Expect(!a.Down && body.Revived && b.Grid.Total("defib")+c.Grid!.Total("defib")==1 && body.Zones[3]==30,"one defib per revival");
        Body.Strike(world,a,35,2);
        Expect(body.State==Body.Final && a.Health==0,"repeat revival");
        Step(44);
        Expect(a.Zone==0 && !a.Down && body.Report![3]==30 && body.Zones[3]==46 && a.Health>=55,"free recovery and report");
        int fee=body.Fee;
        Expect(fee>0 && Commands.Apply(world,a,Private(world,a,"clinic",0))!=null,"clinic should require funds");
        a.Wallet=fee;
        Ok(world,a,Private(world,a,"clinic",0));
        Expect(a.Health==100 && !body.Hurt && a.Wallet==0 && body.Report![3]==30,"clinic healing");
        Ok(world,a,new("travel",1));
        Body.Strike(world,a,50,0);
        Expect(body.State==Body.Final && b.Grid.Total("defib")+c.Grid!.Total("defib")==1,"terminal trauma");
        Step(46);
        Expect(a.Zone==0 && body.LastState==Body.Final && body.Report![0]==0,"black screen return");
        Salvage.CheckWorld(world);
    }

    public static void FieldTreatment()
    {
        var (world,a,b,sector)=InjuredCrew();var vault=world.Locker!;
        var body=a.Body!;
        Body.Strike(world,a,50,4);
        Expect(body.Hands && Commands.Apply(world,a,new("heal",a.Zone,Tile:4,Text:"aid"))!=null,"disabled limb bypassed");
        a.Grid!.Add(vault,"splint",1);a.Grid.Sync(a);
        Ok(world,a,new("heal",a.Zone,Text:"splint",Tile:4));
        for(int i=0;i<120;i++)FieldActions.Step(world,sector,a);
        Expect(!body.Hands && body.Zones[4]==55 && a.Grid.Total("splint")==0,"specific supply");
        Body.Strike(world,a,6,6,true);
        Ok(world,a,new("heal",a.Zone));
        for(int i=0;i<120;i++)FieldActions.Step(world,sector,a);
        Expect(body.Bleeding==0 && a.Grid.Total("bandage")==0 && body.Zones[4]==55 && a.Kits==1,"auto selection");
        var gate=Routes.Crossings(1).First();
        a.X=gate.X;a.Z=gate.Z;
        Body.Strike(world,a,4,1,true);
        var prior=body.Zones.ToArray();
        Ok(world,a,new("interact",a.Zone,Text:"cross",Tile:gate.Id));
        Expect(a.Zone!=sector.Id && body.Zones.SequenceEqual(prior) && body.Bleeding==2,"route reset injuries");
        world.Disconnect(a);world.Connect("a",true);
        Expect(a.Body==body && body.Bleeding==2,"reconnect reset injuries");
        Body.Strike(world,a,23,3);
        for(int i=0;i<30*55;i++)FieldActions.Step(world,world.Maps[a.Zone],a);
        Expect(body.State==Body.Fallen && a.Down && a.Health==0,"bleeding can cause death");
        Salvage.CheckWorld(world);
        body.Zones[1]=-1;
        try{Salvage.CheckWorld(world);throw new Exception("invalid body accepted");}
        catch(InvalidDataException){}
    }
    public static void Clothing()
    {
        var (w,p,friend,map)=InjuredCrew();var l=w.Locker!;
        Expect(Goods.List.Count(i=>i.Cut is >=1 and <=3)==15 && Goods.List.Count(i=>i.Cut>=4)==10,"catalogue");
        var def=Goods.ByKey["defib"];
        Expect(def.W*def.H==4 && def.Grams==3200,"defib weight and footprint");
        var b=p.Grid!;
        Expect(b.Items.Count(i=>i.Issued)==4 && b.Items.All(i=>Goods.Worth(i)==0),"initial stock");
        var issue=b.Items.First(i=>i.Key=="ammo");
        Expect(b.Add(l,"ammo",5)==5 && b.Items.Count(i=>i.Key=="ammo")==3,"issued stack merged");
        b.Sync(p);
        Expect(Commands.Apply(w,p,Act(w,p,"leave",issue.Id))!=null,"loan transfer");
        w.Return(p,true);
        Expect(p.Prepared.Count==1 && p.Prepared[0].Qty==5 && !p.Prepared[0].Issued,"loan accumulated");
        var vest=l.Create("coat33");var hat=l.Create("helm34");
        p.Stash.AddRange([vest,hat]);
        Ok(w,p,Private(w,p,"wear",vest.Id));Ok(w,p,Private(w,p,"wear",hat.Id));
        Expect(p.Stash.Count==0 && p.Helmet?.Id==hat.Id && p.VestItem?.Id==vest.Id,"equipped");
        Ok(w,p,new("travel",1));
        Expect(Wardrobe.Absorb(p,1,18)<18 && Wardrobe.Absorb(p,0,20)<20 && Wardrobe.Absorb(p,5,10)==10,"coverage");
        int now=p.VestItem!.Integrity;
        Expect(now<100 && p.Helmet!.Integrity<100 && Wardrobe.Pace(p)<1,"wear or speed");
        var gate=Routes.Crossings(1).Last();
        p.X=gate.X;p.Z=gate.Z;
        Ok(w,p,new("interact",p.Zone,Text:"cross",Tile:gate.Id));
        Expect(p.VestItem.Integrity==now,"crossing restored gear");
        w.Return(p,true);
        Ok(w,p,Private(w,p,"returnVest",0));Ok(w,p,Private(w,p,"returnHelmet",0));
        var worn=p.Stash.Single(i=>i.Id==vest.Id);
        p.Wallet=Wardrobe.Fee(worn);
        var order=Private(w,p,"restore",vest.Id);Ok(w,p,order);
        Expect(p.Wallet==0 && p.Stash.Single(i=>i.Id==vest.Id).Integrity>now && Commands.Apply(w,p,order)!=null,"service");
        Salvage.CheckWorld(w);
    }
}

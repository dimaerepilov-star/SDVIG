using System.Text.Json;
using Sdvig;

internal static partial class LootChecks
{
    public static void Coop05(string root,int port,string mode)
    {
        if(Directory.Exists(root) || port is <21000 or >48000 || mode is not ("ui08" or "ui08other" or "ui07" or "ui07make" or "ui07orders" or "ui07clinic" or "ui07search" or "base" or "trade" or "storage" or "labels" or "raid" or "watch" or "medic" or
            "map" or "mapraid" or "commsraid" or "commswall" or "commsfar" or "commslink" or "commsdead" or "commsnorelay"))
            throw new ArgumentException("Fresh UI05 directory, port and mode required");
        bool grid=mode=="ui08";
        if(grid)mode="ui07";
        var w=TestShift();
        w.Rules=new();
        DistrictJobs.Migrate(w);
        var l=w.Locker!;
        var team=new List<Player>();
        var ids=new List<int>();
        foreach(string name in new[]{"Север","Миша","Маяк","Лена"})
        {
            int index=team.Count+1;
            string key=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
            var dir=Directory.CreateDirectory(Path.Combine(root,index.ToString(),"CampaignProof","Profiles"));
            File.WriteAllText(Path.Combine(dir.FullName,$"127.0.0.1-{port}-{w.WorldId:N}-{index}.txt"),key);
            var p=w.Connect(key,true);
            p.Name=name;
            Ok(w,p,new("base"));
            var item=l.Create(index%2==1?"bandage":"splint");
            if(mode is not ("storage" or "labels"))p.Stash.Add(item);
            ids.Add(item.Id);
            team.Add(p);
            if(index<=2 && (mode.StartsWith("comms") || mode is "map" or "mapraid"))
            {
                p.Radio06=2;p.Charge06=mode=="commsdead" && index==2?0:100;
                if(mode=="commsnorelay" && index==2){w.Routes.Add(3);l.Garage.Level=1;p.Wallet=12000;}
                if(mode is "map" or "mapraid" && DistrictJobs.Accept(w,p,w.Jobs![0].Id) is {} problem)
                    throw new InvalidOperationException(problem);
                if(mode=="map")p.Stash.Add(l.Create("plant_notebook"));
            }
            if(index<=3 && mode is "raid" or "medic" or "watch" or "mapraid" or "commsraid" or "commswall" or "commsfar" ||
                index==2 && mode=="commsdead" || index==3 && mode=="map")
            {
                Ok(w,p,new("travel",1));
                p.Z-=7;
                if(mode is not ("commsdead" or "map"))
                {
                    p.X=team[0].X+(index-1)*(mode=="commswall"?2:mode=="commsfar"?6:.84);
                    p.Z=team[0].Z;
                    p.Y=team[0].Y;
                }
                if(mode.StartsWith("comms"))p.Yaw=-Math.PI/4;
                if(mode=="commswall" && index==2)w.Maps[p.Zone].Blocks.Add(new(p.X-1,p.Z,.15,3,3));
                p.Arriving=false;
                p.Grid!.Add(l,"lamp",1);
                if(mode=="mapraid")p.Grid.Add(l,"plant_notebook",1);
                p.Grid.Sync(p);
            }
        }
        var a=team[0];
        if(mode is "map" or "mapraid")
        {
            w.Routes.Add(8);
            var collector=RegionLayout.Build(w.NextMap++,Routes.Get(8),18109,2);
            w.Maps.Add(collector.Id,collector);
            if(mode=="mapraid")
            {
                int history=a.Atlas06.Next++;
                a.Atlas06.Entries.Add(new(history,"history","Событие 806","Открыт проход","","Личный опыт","Завершено","",a.Zone,w.ShiftTicks));
                a.Atlas06.Entries.Add(new(a.Atlas06.Next++,"news","Новость 806","Открыт проход","","Личный опыт","Свидетельство","",a.Zone,w.ShiftTicks,"entry:"+history));
            }
        }
        if(mode=="watch"){Body.Strike(w,a,100,0);w.Return(a,false,true);}
        if(mode=="medic"){a.Body!.State=Body.Unconscious;a.Body.Bleeding=0;a.Body.Clock=90;a.Health=70;a.DownTime=1;}
        if(mode=="labels")
        {
            foreach(var pattern in StashCases.Patterns)
                if(!BaseStorage.TryDeposit(l,a,l.Create(pattern.Shell.Key) with {Contents=[]},false))
                    throw new InvalidOperationException(pattern.Shell.Key);
        }
        if(mode is "ui07" or "ui07make" or "ui07clinic" or "ui07orders")Seed07(w,team);
        if(mode=="ui07")foreach(var member in team)member.Relations!.Bought["0.wire"]=2;
        if(mode is "ui07" or "ui07orders")foreach(var member in team)Approach07(w,member,grid?HubStop.Power:HubStop.Vendor);
        if(mode=="ui07clinic")foreach(var member in team)Approach07(w,member,HubStop.Clinic);
        if(mode=="ui07make")
        {
            foreach(var member in team)Desk07(w,member,HubStop.Workshop);
            l.Store(l.Create("cloth",5));l.Store(l.Create("tape",3));
        }
        if(mode=="ui07orders")
        {
            var states=new[]{EarlyBase.Accepted,EarlyBase.Waiting,EarlyBase.Transit,EarlyBase.Ready,EarlyBase.Lost,EarlyBase.Closed};
            var keys=new[]{"wire","bolts","coat12","bag20","helm25","bag30"};
            for(int i=0;i<states.Length;i++)
            {
                var order=new EarlyBase.Order(l.Early.NextOrder++,a.Id,i<2?0:2,keys[i],100000,25000,i<2?1:6)
                {
                    Code=(i<2?"0.":"2.")+keys[i],Qty=i==1?3:1,Status=states[i],
                    Reason=i switch{1=>"Ожидается товар фракции",2=>"Груз отправлен",3=>"Груз прибыл",4=>"Маршрут прерван",5=>"Аванс возвращён",_=>""},
                    Cargo=i is 2 or 3 or 4?l.Create(keys[i]):null
                };
                l.Early.Orders.Add(order);
                if(i!=5)a.Wallet-=order.Advance;
            }
        }
        if(mode=="ui07search")
        {
            Ok(w,a,Cmd07(new("need","search-lamp",Key:"lampUnit",Qty:1,Purpose:"Светильник")));
            SearchSeed07(w,a,team[1]);
        }
        if(mode=="storage")UI05StorageTests.Seed(w);
        if(grid)w.Balance=3000000;
        if(mode=="ui08other"){w.Balance=w.UpgradeCost;Ok(w,team[0],new("upgrade"));}
        File.WriteAllText(Path.Combine(root,"fixture.json"),JsonSerializer.Serialize(new {
            world=w.WorldId.ToString("N"),zone=team[1].Zone,items=ids,money=team.Sum(p=>p.Wallet),mode
        }));
        foreach(var p in team)w.Disconnect(p);
        var file=new WorldFile(Path.Combine(root,"world.json"));
        file.Write(w,false);
        file.Read(w.WorldId);
    }
}

public static class UI05CoopTests
{
    static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException(label);
        Console.WriteLine("PASS UI05 "+label);
    }
    static JsonElement View(World w,Player p)=>JsonSerializer.SerializeToElement(UI05Coop.View(w,p),JsonSerializerOptions.Web);
    static string? Do(World w,Player p,Player q,string action,int money=0,string? items=null,int? rev=null)=>
        Commands.Apply(w,p,new("coop",q.Id,rev??p.ExchangeRevision,action,Line:money,Network:items));
    static void Trade()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();DistrictJobs.Migrate(w);
        var l=w.Locker!;
        var a=w.Connect("a",true);var b=w.Connect("b",true);
        foreach(var p in new[]{a,b})Check(Commands.Apply(w,p,new("base"))==null,"base");
        var left=l.Create("bandage") with {Origin=1};
        var right=l.Create("splint");
        a.Stash.Add(left);b.Stash.Add(right);
        long cash=w.Balance,wa=a.Wallet,wb=b.Wallet;
        Check(Do(w,a,b,"start")==null && Do(w,a,b,"offer",125,left.Id.ToString())==null &&
            Do(w,b,a,"accept")==null,"one consent");
        int stale=a.ExchangeRevision;
        Check(Do(w,b,a,"offer",25,right.Id.ToString())==null,"counteroffer");
        var view=View(w,a).GetProperty("trade");
        Check(!view.GetProperty("accepted").GetBoolean() && !view.GetProperty("otherAccepted").GetBoolean() &&
            view.GetProperty("mass").GetInt32()==CarryLoad.Weigh(right) && view.GetProperty("free").GetInt32()==98 &&
            Do(w,a,b,"accept",rev:stale)!=null,"revision and forecast");
        Check(Do(w,a,b,"cancel")==null && a.Wallet==wa && b.Wallet==wb && a.Stash.Contains(left),"cancel no charges");
        var reward=l.Create("aid") with {RewardOwner=a.Id};
        var quest=l.Create("bag20") with {Contents=[l.Create("parcel")]};
        a.Stash.AddRange([reward,quest]);
        Check(Do(w,a,b,"start")==null && Do(w,a,b,"offer",0,reward.Id.ToString())!=null &&
            Do(w,a,b,"offer",0,quest.Id.ToString())!=null,"personal and nested quest denied");
        a.Stash.Remove(reward);a.Stash.Remove(quest);
        var filler=Enumerable.Range(0,98).Select(_=>l.Create("lamp")).ToArray();
        b.Stash.AddRange(filler);
        Check(Do(w,a,b,"offer",125,left.Id.ToString())!=null && View(w,b).GetProperty("trade").ValueKind==JsonValueKind.Null &&
            a.Stash.Contains(left) && b.Stash.Contains(right) && b.Wallet==wb,"full stash cancels");
        b.Stash.RemoveRange(1,98);
        Check(Do(w,a,b,"start")==null && Do(w,a,b,"offer",125,left.Id.ToString())==null && Do(w,a,b,"accept")==null,"pending before break");
        w.Disconnect(b);b=w.Connect("b",true);
        Check(Do(w,b,a,"accept")!=null && a.Wallet==wa && b.Wallet==wb && a.Stash.Contains(left),"early break cancels");
        Check(Do(w,a,b,"start")==null && Do(w,a,b,"offer",125,left.Id.ToString())==null &&
            Do(w,b,a,"offer",25,right.Id.ToString())==null && Do(w,a,b,"accept")==null && Do(w,b,a,"accept")==null,"atomic exchange");
        var receipt=a.LastExchange;
        Check(receipt.Length>0 && receipt==b.LastExchange && a.Wallet==wa-100 && b.Wallet==wb+100 && w.Balance==cash &&
            a.Stash.Single().Id==right.Id && b.Stash.Single().Id==left.Id && b.Stash.Single().Origin==1,"conservation and origin");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);w=save.File.Read();a=w.Connect("a",true);b=w.Connect("b",true);
        Check(Do(w,b,a,"accept")!=null && a.LastExchange==receipt && b.LastExchange==receipt &&
            a.Wallet==wa-100 && b.Wallet==wb+100 && w.Balance==cash && a.Stash.Single().Id==right.Id &&
            b.Stash.Single().Id==left.Id,"reload without duplicate");
        var prepared=w.Locker!.Create("bandage");
        a.Prepared.Add(prepared);
        Check(Do(w,b,a,"request")==null && Do(w,a,b,"allow")==null && Do(w,b,a,"pack")==null &&
            View(w,b).GetProperty("pack").EnumerateArray().Single().GetInt32()==prepared.Id &&
            Do(w,a,b,"deny")==null && View(w,b).GetProperty("pack").GetArrayLength()==0,"base pack excludes stash and revokes permission");
        Check(Do(w,a,b,"start")==null && Do(w,a,b,"offer",0,prepared.Id.ToString())==null &&
            Do(w,a,b,"accept")==null && Do(w,b,a,"accept")==null && a.Prepared.Count==0 &&
            b.Stash.Count(i=>i.Id==prepared.Id)==1,"prepared item changes ownership once");
    }
    static void Group()
    {
        var (w,m,a)=DeliveryChecks.Region(1);
        DistrictJobs.Migrate(w);
        var b=w.Connect("b",true);var c=w.Connect("c",true);var d=w.Connect("d",true);
        w.Enter(b,m);w.Enter(c,m);
        b.X=a.X+.85;b.Z=a.Z;b.Y=a.Y;
        var roster=View(w,a).GetProperty("members").EnumerateArray().ToArray();
        Check(roster.Length==4 && roster.All(q=>!q.TryGetProperty("x",out _)) && d.Zone!=a.Zone,"four members district privacy");
        Check(Do(w,a,d,"start")!=null && Do(w,a,b,"pack")!=null && Do(w,a,b,"request")==null &&
            Do(w,b,a,"deny")==null && Do(w,a,b,"pack")!=null,"remote deal and denied pack");
        Check(Do(w,a,b,"request")==null && Do(w,b,a,"allow")==null && Do(w,a,b,"pack")==null &&
            View(w,a).GetProperty("pack").GetArrayLength()>0,"authorized pack");
        b.X+=8;
        Check(Do(w,a,b,"pack")!=null && View(w,a).GetProperty("pack").GetArrayLength()==0,"distance revokes access");
        b.X=a.X+.85;b.Body!.State=Body.Unconscious;b.DownTime=1;b.Body.Clock=40;
        Check(Do(w,a,b,"pack")==null,"unconscious pack");
        Check(a.Career.Rank(2)==0 && FieldCare.Assist(a,b,"assist")==null,"rank zero assist");
        a.Action=null;b.Body.Bleeding=4;
        Check(FieldCare.Assist(a,b,"stabilize")==null,"rank zero stabilization");
        a.Action=null;b.Body.Bleeding=0;b.Body.State=Body.Fallen;
        Check(a.Grid!.Add(w.Locker!,"defib",1)==1 && FieldCare.Assist(a,b,"revive")==null,"rank zero defibrillator");
        a.Action=null;b.Body.State=Body.Unconscious;
        Check(Commands.Apply(w,a,new("drag",m.Id,Text:"carry"))==null && a.CarryingPartner,"carry command");
        FieldCare.EvacuatePartner(w,m,a);w.Return(a,true);
        Check(a.Zone==0 && b.Zone==0 && a.LastTrip!=null && b.LastTrip!=null && a.Rescues==1,"evacuation with carried partner");
        w.Enter(a,m);w.Enter(b,m);
        Body.Strike(w,a,100,0);w.Return(a,false,true);
        Check(a.RaidDeath && Do(w,a,b,"watch")==null && a.Watching==b.Id && Do(w,a,c,"watch")==null &&
            a.Watching==c.Id && Commands.Apply(w,a,new("input",Input:new(Forward:1)))!=null &&
            Commands.Apply(w,a,new("loot",Text:"openBag"))!=null && Do(w,a,c,"pack")!=null,"switch watch and reject control and inventory");
        using var frame=JsonDocument.Parse(UI05Coop.Spectate(w,c));
        Check(!frame.RootElement.TryGetProperty("players",out _) && !frame.RootElement.TryGetProperty("caches",out _) &&
            frame.RootElement.GetProperty("id").GetInt32()==c.Id,"restricted observer packet");
        Check(Do(w,a,c,"leaveWatch")==null && a.Watching==0 && Commands.Apply(w,a,new("travel",1))!=null,"back to base still excluded");
        w.Disconnect(a);a=w.Connect("a",true);
        Check(a.RaidDeath && Commands.Apply(w,a,new("travel",1))!=null,"death lock after reconnect");
    }
    static void Hub()
    {
        var (w,m,a)=DeliveryChecks.Region(1);
        var b=w.Connect("b",true);
        var box=m.Caches!.First(s=>s.Items.Any(i=>i.Key=="lamp" || i.Key=="wire"));
        var item=box.Items.First(i=>i.Key=="lamp" || i.Key=="wire");
        Check(a.Grid!.Insert(item)==item.Qty,"unique fixture loot");
        box.Items.Remove(item);a.Grid.Sync(a);
        w.Disconnect(a);
        for(int i=0;i<3601;i++)Simulation.Tick(w);
        Check(a.PresentUntil<w.ShiftTicks && a.Zone==m.Id && a.LastTrip==null && w.Maps[m.Id]==m,"hub keeps raid live beyond 120 seconds");
        w.Enter(b,m);
        Check(!m.Caches!.SelectMany(s=>s.Items).Any(i=>i.Id==item.Id) && a.Grid.Items.Count(i=>i.Id==item.Id)==1,"same district retains removal");
        w.Return(b,true);a=w.Connect("a",true);
        Check(w.Maps[a.Zone].Generation==m.Generation+1 && a.Grid!.Items.Count(i=>i.Id==item.Id)==1 &&
            !w.Maps[a.Zone].Caches!.SelectMany(s=>s.Items).Any(i=>i.Id==item.Id),"fresh district unique item");
    }
    static void InterruptedExit()
    {
        var (w,m,a)=DeliveryChecks.Region(3);
        var b=w.Connect("b",true);w.Enter(b,m);
        var exit=m.Exits[0];
        a.X=b.X=exit.X;a.Z=b.Z=exit.Z;a.Y=b.Y=0;
        a.Arriving=false;
        w.Disconnect(a);w.Connect("a",true);
        Check(Evacuation.At(m,a)==exit && Physics.Distance(a.X,a.Z,b.X,b.Z)>=2*Physics.Radius,
            "separate overlapping returns inside original exit");
        FieldActions.Step(w,m,a);
        Check(a.Action==null && Commands.Apply(w,a,new("extract",m.Id))==null && a.Action?.Verb=="exit",
            "recovery does not trigger automatic evacuation, explicit command works");
    }
    static void PrivacyAndSpace()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");var l=w.Locker!;
        var defib=l.Create("defib");a.Prepared.Add(defib);
        bool Hidden(JsonElement j)=>j.GetProperty("key").GetString()=="unknown" && !j.GetProperty("known").GetBoolean() &&
            j.GetProperty("name").GetString()!=defib.Type.Name;
        Check(Do(w,b,a,"request")==null && Do(w,a,b,"allow")==null && Do(w,b,a,"pack")==null &&
            Hidden(View(w,b).GetProperty("packItems")[0]),"unknown item masked in authorized backpack");
        Check(Do(w,a,b,"start")==null && Do(w,a,b,"offer",0,defib.Id.ToString())==null &&
            Hidden(View(w,a).GetProperty("trade").GetProperty("mineItems")[0]) &&
            Hidden(View(w,b).GetProperty("trade").GetProperty("theirItems")[0]),"unknown item masked in both trade views");
        b.Studied.Add(defib.Key);
        Check(View(w,b).GetProperty("trade").GetProperty("theirItems")[0].GetProperty("key").GetString()==defib.Key &&
            Hidden(View(w,a).GetProperty("trade").GetProperty("mineItems")[0]),"identification is per viewer");
        Do(w,a,b,"cancel");
        var lamp=l.Create("lamp");a.Stash.Add(lamp);
        var area=new Transfer(Other:9,Col:0,Row:0,Quantity:10,Code:"locked");
        Check(Commands.Apply(w,b,new("storageArea",Rev:b.BagRevision,Text:"reserve",Stock:area))==null &&
            Do(w,a,b,"start")==null && Do(w,a,b,"offer",0,lamp.Id.ToString())==null &&
            View(w,b).GetProperty("trade").GetProperty("free").GetInt32()==9 &&
            View(w,a).GetProperty("trade").GetProperty("otherFree").GetInt32()==9,"reserved 90 of 100 cells on both forecasts");
        Check(Do(w,b,a,"accept")==null && Do(w,a,b,"accept")==null && b.Stash.Single().Row==9,"deposit matches preview");
        int fit=0;
        while(fit<100 && BaseStorage.TryDeposit(l,b,l.Create("lamp"),false,true))fit++;
        Check(fit==9,"nine more independent IDs fit");
    }
    static void Lens()
    {
        var w=World.New();
        var map=new Sector{Id=50,Region=1,Width=100,Depth=100};
        w.Maps.Add(map.Id,map);
        var q=new Player{Id=3,Zone=map.Id,X=50,Z=60};
        const double rad=Math.PI/180;
        foreach(int angle in new[]{0,15,35,45,180})
            map.Targets.Add(new Target{Id=1+angle,Hp=100,X=q.X+30*Math.Sin(angle*rad),Z=q.Z-30*Math.Cos(angle*rad),Y=q.Feet+q.EyeHeight-1});
        int[] Seen(double fov,double aspect=16d/9,double yaw=0,double pitch=0)
        {
            q.Input(new Controls(Zone:map.Id){Camera=true,VerticalFov=fov,Aspect=aspect,ViewYaw=yaw,ViewPitch=pitch});
            using var packet=JsonDocument.Parse(UI05Coop.Spectate(w,q));
            return packet.RootElement.GetProperty("targets").EnumerateArray().Select(t=>t.GetProperty("id").GetInt32()).ToArray();
        }
        double Vertical(double degrees)=>2*Math.Atan(Math.Tan(degrees*.5*rad)*9/16)/rad;
        Check(Seen(Vertical(60)).SequenceEqual([1,16]) && Seen(Vertical(100)).SequenceEqual([1,16,36,46]),"observer horizontal FOV 60/100 at 16:9");
        Check(Seen(10).SequenceEqual([1]) && Seen(10,yaw:45*rad).SequenceEqual([46]) && Seen(10,pitch:20*rad).Length==0,
            "aim lens and camera orientation restrict observer frustum");
        Check(Seen(Vertical(60),32d/9).SequenceEqual([1,16,36,46]) &&
            Seen(170).Length==0 && Seen(70,10).Length==0 && Seen(50,yaw:Math.PI).Length==0,
            "wide aspect and invalid camera fail closed");
    }
    public static void Run(){Trade();Group();Hub();InterruptedExit();PrivacyAndSpace();Lens();UI05CoopWire.Run().GetAwaiter().GetResult();}
}

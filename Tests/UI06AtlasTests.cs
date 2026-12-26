using System.Text.Json;
using Sdvig;

public static class UI06AtlasTests
{
    static JsonElement View(World w,Player p)=>JsonSerializer.SerializeToElement(UI06Atlas.View(w,p),JsonSerializerOptions.Web);
    static string? Do(World w,Player p,string verb,AtlasRequest? r=null)=>Commands.Apply(w,p,new("atlas",Text:verb,Atlas:r));
    static void Check(bool ok,string text)
    {
        if(!ok)throw new InvalidOperationException(text);
        Console.WriteLine("PASS UI06 atlas · "+text);
    }
    static World Fresh()
    {
        var w=World.New();Yard17.Attach(w,Yard17.East);w.Rules=new();DistrictJobs.Migrate(w);
        foreach(string key in new[]{"a","b","c"})
        {
            var p=w.Connect(key,true);
            if(Commands.Apply(w,p,new("base")) is {} error)throw new InvalidOperationException(error);
        }
        return w;
    }
    static void Map()
    {
        var w=Fresh();var a=w.Players["a"];var b=w.Players["b"];var c=w.Players["c"];
        var d=w.Connect("outside",true);
        Check(Do(w,d,"leave")==null,"voluntary departure");
        foreach(var p in new[]{a,b})Check(Commands.Apply(w,p,new("travel",1))==null,"real district entry");
        int zone=a.Zone;
        JsonElement[] Pos()=>View(w,a).GetProperty("positions").EnumerateArray().ToArray();
        Check(Pos().Length==0 && !JsonDocument.Parse(Messages.Telemetry(w)).RootElement.GetProperty("active")[0].TryGetProperty("x",out _),"no navigator or crew leak");
        a.Radio06=b.Radio06=2;b.Receive06=false;
        Check(Pos().Length==1 && Pos()[0].GetProperty("id").GetInt32()==a.Id,"no point before first signal");
        w.ShiftTicks=90;b.Receive06=true;
        JsonElement Peer()=>Pos().Single(x=>x.GetProperty("id").GetInt32()==b.Id);
        double x=Peer().GetProperty("x").GetDouble();
        b.Receive06=false;b.X+=5;w.ShiftTicks+=30;
        Check(!Peer().GetProperty("live").GetBoolean() && Peer().GetProperty("tick").GetInt64()==90 &&
            Peer().GetProperty("x").GetDouble()==x,"frozen partner coordinate and timestamp");
        var gate=Routes.Crossings(1).First(g=>g.Id==2);
        b.X=gate.X;b.Z=gate.Z;b.Y=0;
        Check(Routes.Cross(w,b,w.Maps[zone],2)==null && b.Zone!=zone && Peer().GetProperty("zone").GetInt32()==zone,"lost signal across district");
        for(int i=0;i<3;i++)Check(Do(w,a,"mark",new(Zone:zone,X:12,Z:9,Life:i,Title:"точка"))==null,"mark "+i);
        int Marks(Player p)=>View(w,p).GetProperty("marks").GetArrayLength();
        Check(Marks(b)==3 && Marks(c)==3 && Marks(d)==0 && c.Atlas06.Places.Count==0 && b.Atlas06.Places.All(e=>e.Zone!=zone),"other district, hub, outsider, no survey transfer");
        b.Receive06=true;
        Check(Peer().GetProperty("live").GetBoolean() && Peer().GetProperty("zone").GetInt32()==b.Zone,"restored relay");
        w.Disconnect(b);Check(!Peer().GetProperty("live").GetBoolean(),"disconnect");
        w.Connect("b",true);Check(Peer().GetProperty("live").GetBoolean(),"reconnect");
        Check(Do(w,a,"readMap")!=null && Do(w,c,"ask")==null,"no map without inventory and NPC report at base");
        a.Grid!.Add(w.Locker!,"plant_notebook",1);
        Check(Do(w,a,"readMap")==null && a.Atlas06.Places.Any(e=>e.Source=="Карта") && a.Atlas06.Places.Any(e=>e.Source=="Исследование") &&
            c.Atlas06.Places.Any(e=>e.Source=="Собеседник") && a.Atlas06.Places.All(e=>e.Kind is not ("cabinet" or "chest")),"three knowledge sources, no auto containers");
        c.Stash.Add(w.Locker!.Create("plant_notebook"));
        Check(Do(w,c,"readMap")==null && c.Atlas06.Entries.Any(e=>e.Status=="Подтверждено") &&
            c.Atlas06.Entries.Any(e=>e.Status=="Противоречие"),"independent sources and conflicting sign");
        Check(Commands.Apply(w,c,new("travel",1))==null,"visit reported area");
        var area=w.Maps[c.Zone];var exit=area.Exits.First();c.X=exit.X;c.Z=exit.Z;
        View(w,c);
        Check(c.Atlas06.Entries.Any(e=>e.Status=="Опровергнуто") && c.Atlas06.Entries.Any(e=>e.Status=="Свидетельство"),"first-hand evidence refutes old report");
        var patrol=new Target{Id=9001,Kind="rival",X=c.X,Y=c.Feet+c.EyeHeight,Z=c.Z,Hp=100,Rival=new Rival{Team=1}};
        area.Targets.Add(patrol);
        area.Air=new SupplyDrop{Site=new(c.X,c.Z),Manifest=9001};
        View(w,c);patrol.Hp=0;View(w,c);
        Check(c.Atlas06.Entries.Any(e=>e.Title=="Сброс груза № 9001") &&
            c.Atlas06.Entries.Any(e=>e.Kind=="dossier" && e.Status=="Погиб" && e.Link!="") &&
            c.Atlas06.Entries.Any(e=>e.Title.StartsWith("Действия патруля")),"prepared air event and faction observation, dossier history");
        area.Air=null;area.Targets.Remove(patrol);w.Return(c,false);
        Check(c.Atlas06.Entries.Any(e=>e.Kind=="history" && e.Status=="Провалено"),"failed outing consequence");
        Check(Do(w,a,"route",new(Zone:zone,Title:"Тропа",Kind:"route",Points:[new(0,0),new(3,4)]))==null && b.Atlas06.Routes.Count==0,"personal named route");
        w.ShiftTicks+=1800;Check(Marks(c)==2,"tactical expiry");
        w.Return(a,false);Check(Marks(c)==2,"author returned before group");
        w.Return(b,false);Check(Marks(c)==1 && Do(w,a,"unmark",new(Id:w.Atlas06.Marks.Single().Id))==null && Marks(c)==0,"last return and permanent removal");
    }
    static void Journal()
    {
        var w=Fresh();var a=w.Players["a"];var b=w.Players["b"];var l=w.Locker!;
        var j=w.Jobs![0];DistrictJobs.Accept(w,a,j.Id);DistrictJobs.Accept(w,b,j.Id);
        a.Relations!.Seats[0].Active=true;b.Relations!.Seats[2].Active=true;
        a.Stash.Add(l.Create(j.Goal) with {Origin=j.Region});
        a.Stash.Add(l.Create(j.Goal) with {Origin=j.Region,Integrity=0});
        a.Stash.Add(l.Create(j.Goal) with {Origin=j.Region+1});
        l.Items.Add(l.Create(j.Goal) with {Origin=j.Region});
        JsonElement Item(Player p)=>View(w,p).GetProperty("entries").EnumerateArray().First(e=>e.GetProperty("id").GetInt32()==-j.Id).GetProperty("items")[0];
        Check(Item(a).GetProperty("stash").GetInt32()==1 && Item(a).GetProperty("common").GetInt32()==1 && Item(a).GetProperty("given").GetInt32()==0,"origin, condition and not submitted");
        var nested=l.Create(j.Goal) with {Origin=j.Region};
        Check(StashCases.Accepts("case_tools",nested),"valid materials case");
        a.Stash.Add(l.Create("case_tools") with {Contents=[nested]});
        Check(Item(a).GetProperty("stash").GetInt32()==2 && Item(a).GetProperty("given").GetInt32()==0,"case contents counted separately from submission");
        l.Data05.Rights[a.Id]=0;Check(Item(a).GetProperty("common").GetInt32()==0,"restricted warehouse");
        Check(Commands.Apply(w,a,new("travel",1))==null,"enter with stock snapshot");
        var cargo=l.Create(j.Goal) with {Origin=j.Region};
        a.Grid!.Items.Add(cargo);
        a.Grid.Items.Add(l.Create(j.Goal) with {Origin=j.Region+1});
        a.Grid.Items.Add(l.Create(j.Goal) with {Origin=j.Region,Integrity=0});
        Check(Item(a).GetProperty("stale").GetBoolean() && Item(a).GetProperty("carried").GetInt32()==1,"stale remote stock, actual carried");

        int visited=a.Zone;
        var before=Item(a);
        l.Items.Add(l.Create(j.Goal) with {Origin=j.Region});
        Check(Item(a).GetProperty("common").GetInt32()==0,"remote state not silently refreshed");
        l.Data05.Rights[a.Id]=15;
        w.Return(a,true);
        Check(j.Count==1 && (j.Required==1 || Item(b).GetProperty("given").GetInt32()==1),"shared submission");
        Check(before.GetProperty("given").GetInt32()==0 && a.Grid==null && a.Prepared.Count(i=>i.Id==cargo.Id)==1 &&
            (j.Required==1?a.Atlas06.Entries.Any(e=>e.Kind=="history" && e.Status=="Завершено"):
                Item(a).GetProperty("given").GetInt32()==1 && Item(a).GetProperty("carried").GetInt32()==0 &&
                Item(a).GetProperty("stash").GetInt32()==2 && Item(a).GetProperty("common").GetInt32()==2 && !Item(a).GetProperty("stale").GetBoolean()),
            "actual evacuation reconciles item identity, submitted, carried and refreshed stores");
        Check(Do(w,a,"note",new(Title:"тайный заголовок",Text:"передать",Link:$"place:{visited}:3:4",Pinned:true))==null && w.Atlas06.Marks.Count==0,"private location note");
        int id=a.Atlas06.Entries.Single(e=>e.Kind=="note").Id;
        var request=new AtlasRequest(Id:id,Peer:b.Id,Field:"text");
        Check(Do(w,b,"preview",request with {Peer=a.Id})!=null && Do(w,b,"preview",new(Id:int.MinValue+1,Peer:a.Id,Field:"text"))!=null,"foreign record and private assignment denied");
        Check(Do(w,a,"preview",request)==null && Do(w,a,"cancel")==null && Do(w,a,"share",request with {Preview="передать"})!=null,"cancel blocks delivery");
        Check(Do(w,a,"preview",request)==null && Do(w,a,"share",request with {Preview="другое"})!=null &&
            Do(w,a,"share",request with {Preview="передать"})==null,"exact preview only");
        Check(Do(w,a,"note",new(Id:id,Text:"изменено"))==null && Do(w,a,"remove",new(Id:id))==null &&
            b.Atlas06.Entries.Single(e=>e.Text=="передать").Link=="" && !View(w,b).ToString().Contains("тайный заголовок"),"immutable excerpt and private edit/delete");
        foreach(var r in new[]{("A","1",false),("A","2",false),("B","3",false),("A","4",true)})
            UI06Atlas.Evidence(w,a,"Переход",r.Item1,r.Item2,a.Zone,r.Item3);
        Check(a.Atlas06.Entries.Where(e=>e.Title=="Переход").Select(e=>e.Status).Distinct().Count()==5,"five evidence statuses and versions");
    }
    static void Votes()
    {
        var w=Fresh();var a=w.Players["a"];var b=w.Players["b"];var c=w.Players["c"];
        var locker=w.Locker!;
        locker.Projects.Add("clinic");
        c.Wallet-=173;
        c.Stash.Add(locker.Create("bandage"));
        c.Career.Totals[0]=8;c.Relations!.Seats[0].Score=31;
        Check(c.Progress.Spend("motion"),"trained profile");
        string Assets(Player who)=>JsonSerializer.Serialize(new {who.Wallet,who.Gear,who.Prepared,who.Stash,who.Carriers,
            who.ReceivedClothes,who.Progress,who.Career.Totals,who.Relations!.Seats});
        Check(Commands.Apply(w,b,new("driver",3))==null,"AC-1706 first personal driver assignment");
        // A route is known at creation, but the district exists only after a trip.
        Check(Commands.Apply(w,b,new("travel",1))==null,"AC-1706 open district for report");
        int zone=b.Zone;
        var original=Assets(c);int nextItem=locker.Next;
        Check(c.Carriers.Count==3 && c.ReceivedClothes && c.Career.Rank(0)==2 && c.Progress.Rank("speed")==1,"issued kit and trained skills before departure");
        var yes=new AtlasRequest(Id:1,Choice:1);
        w.Disconnect(c);w.ShiftTicks+=300000;
        Check(Do(w,a,"vote",yes)==null && Do(w,b,"vote",yes)==null && w.Atlas06.Results.Count==0 && UI06Atlas.Member(c),"absence has no timeout");
        Check(Do(w,a,"exclude",new(Peer:c.Id))==null && UI06Atlas.Member(c) && Do(w,b,"exclude",new(Peer:c.Id))==null && !UI06Atlas.Member(c),"unanimous exclusion");
        Check(Do(w,b,"vote",yes with {Choice=2})==null && w.Atlas06.Results.Count==0 &&
            Do(w,b,"vote",yes with {Choice=0})==null,"dissent and withdrawal");
        const string privateA="Сверить опись с дирекцией",privateB="Спросить Вольных об архиве",meeting="Встреча у проходной";
        Check(Commands.Apply(w,a,new("driver",2))==null &&
            a.DriverJob==2 && b.DriverJob==3,"AC-1706 different personal driver assignments");
        Check(Do(w,a,"ask",new(Zone:zone))==null,"AC-1706 duty officer report at base");
        Check(Do(w,a,"note",new(Text:privateA))==null && Do(w,b,"note",new(Text:privateB))==null,"AC-1706 private notes");
        Check(Do(w,a,"mark",new(Zone:zone,X:2,Z:2,Life:2,Title:meeting))==null,"AC-1706 common mark");
        static bool Entry(JsonElement view,string key,string text)=>view.GetProperty("entries").EnumerateArray()
            .Any(e=>e.GetProperty(key).GetString()==text);
        void CheckViews(World world,Player left,Player right,bool decided)
        {
            var first=View(world,left);var second=View(world,right);
            string Job(int id)=>"Эвакуироваться из района · "+Routes.Get(id).Name;
            Check(Entry(first,"text",Job(2)) && !Entry(first,"text",Job(3)) &&
                Entry(second,"text",Job(3)) && !Entry(second,"text",Job(2)),"AC-1706 private driver assignments");
            Check(Entry(first,"text",privateA) && !Entry(first,"text",privateB) &&
                Entry(second,"text",privateB) && !Entry(second,"text",privateA) &&
                Entry(first,"title","Дежурный") && !Entry(second,"title","Дежурный"),"AC-1706 notes and duty report remain private");
            foreach(var view in new[]{first,second})
            {
                var mark=view.GetProperty("marks").EnumerateArray().Single(m=>m.GetProperty("title").GetString()==meeting);
                Check(mark.GetProperty("author").GetInt32()==left.Id && mark.GetProperty("zone").GetInt32()==zone &&
                    mark.GetProperty("x").GetDouble()==2 && mark.GetProperty("z").GetDouble()==2,"AC-1706 shared marker visible");
                var ballot=view.GetProperty("decisions")[0];
                int Choice(int id)=>ballot.GetProperty("votes").EnumerateArray().Single(v=>v.GetProperty("id").GetInt32()==id).GetProperty("choice").GetInt32();
                Check(ballot.GetProperty("result").GetInt32()==(decided?1:0) && Choice(left.Id)==1 &&
                    Choice(right.Id)==(decided?1:0),"AC-1706 personal actions never cast another vote");
            }
            string[] History(JsonElement view)=>view.GetProperty("entries").EnumerateArray()
                .Where(e=>e.GetProperty("kind").GetString()=="history" && e.GetProperty("title").GetString()=="Архив завода")
                .Select(e=>e.GetProperty("text").GetString()!).ToArray();
            var history=History(first);
            Check(history.Length==(decided?1:0) && history.SequenceEqual(History(second)) &&
                (!decided || history[0]=="Хранитель · "+Factions.All[0].Title),"AC-1706 same archive outcome only after unanimity");
        }
        CheckViews(w,a,b,false);
        Check(Do(w,b,"vote",yes)==null && Do(w,b,"vote",yes)==null && a.Atlas06.Entries.Count(e=>e.Kind=="history")==1,
            "dissent, other activities, change and replay");
        CheckViews(w,a,b,true);
        w.Connect("c",true);
        Check(Do(w,c,"return")!=null && Do(w,a,"invite",new(Peer:c.Id))==null && Do(w,c,"return")==null && Assets(c)==original && locker.Next==nextItem && locker.Projects.Contains("clinic"),"new invite restores exact stash, wallet, skills, standing and kit without reissue, project retained");
        Check(View(w,c).GetProperty("decisions")[0].GetProperty("votes").GetArrayLength()==2,"prior decision retains actual voters");
        var next=yes with {Id=2};
        Check(Do(w,a,"vote",next)==null && Do(w,b,"vote",next)==null && w.Atlas06.Results.Count==1 && Do(w,c,"vote",next)==null && w.Atlas06.Results.Count==2,"return restores third vote");
        Check(Do(w,a,"note",new(Text:"отрывок",Title:"скрыто",Link:$"place:{Yard17.HomeId}:2:2"))==null,"persistent note");
        var excerpt=new AtlasRequest(Id:a.Atlas06.Entries.Last().Id,Peer:b.Id,Field:"text",Preview:"отрывок");
        Check(Do(w,a,"preview",excerpt)==null && Do(w,a,"share",excerpt)==null && Do(w,a,"note",new(Id:excerpt.Id,Text:"изменение"))==null,"send and private revision");
        var folder=Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"atlas-world-"+Guid.NewGuid().ToString("N")));
        var file=new WorldFile(Path.Combine(folder.FullName,"world.json"));
        file.Write(w,false);
        var saved=file.Read(w.WorldId);var hero=saved.Connect("a",true);
        var reader=saved.Connect("b",true);
        var returning=saved.Connect("c",true);
        Check(Assets(returning)==original && saved.Locker!.Next==nextItem && saved.Locker.Projects.Contains("clinic"),"SQLite retains all profile assets and shared project");
        Check(reader.Atlas06.Entries.Single(e=>e.Text=="отрывок").Link=="" && reader.Atlas06.Entries.All(e=>e.Text!="изменение" && e.Title!="скрыто"),"SQLite excerpt survives without private fields");
        Check(Do(saved,hero,"vote",yes)==null && saved.Atlas06.Results.Count==2 && hero.Atlas06.Entries.Count(e=>e.Kind=="history")==2,"SQLite load and replay");
        CheckViews(saved,hero,reader,true);
    }
    static void Membership(bool voluntary)
    {
        var w=Fresh();var a=w.Players["a"];var b=w.Players["b"];var c=w.Players["c"];
        var l=w.Locker!;var material=l.Create("wire");l.Items.Add(material);
        l.Data05.Reserved[material.Id]=1;
        a.Stash.Add(l.Create("bandage"));
        var member=new AtlasRequest(Peer:a.Id);
        string? Trade(Player from,Player to,string verb="start")=>Commands.Apply(w,from,new("coop",to.Id,Text:verb));
        string? Rights(Player from,Player to,int bits)=>Commands.Apply(w,from,new("storageRights",Id:to.Id,Line:bits,Rev:from.BagRevision));
        JsonElement Coop(Player who)=>JsonSerializer.SerializeToElement(UI05Coop.View(w,who),JsonSerializerOptions.Web);
        JsonElement Storage(Player who)=>JsonSerializer.SerializeToElement(UI05Storage.View(w,who),JsonSerializerOptions.Web);
        Check(Trade(a,b)==null && Coop(b).GetProperty("trade").ValueKind==JsonValueKind.Object,"active owner starts exchange");
        if(voluntary)Check(Do(w,a,"leave")==null,"owner voluntary departure");
        else Check(Do(w,b,"exclude",member)==null && UI06Atlas.Member(a) && Do(w,c,"exclude",member)==null,"owner excluded by two");
        void Blocked(string stage)
        {
            Check(!UI06Atlas.Member(a) && Rights(a,b,0)!=null && UI05Storage.Allowed(l,b,2) && !UI05Storage.Allowed(l,a,2) &&
                Rights(b,a,0)!=null && Trade(a,b)!=null && Trade(b,a)!=null && Trade(a,b,"request")!=null &&
                Coop(b).GetProperty("trade").ValueKind==JsonValueKind.Null && !Storage(a).GetProperty("admin").GetBoolean(),stage+" rights and bilateral trade blocked");
            Check(Commands.Apply(w,a,new("storageReserve",Id:material.Id,Line:0,Rev:a.BagRevision))!=null && l.Data05.Reserved[material.Id]==1 &&
                Commands.Apply(w,a,new("loot",Rev:a.BagRevision,Text:"fund",Stock:new(Ver:l.Revision,Quantity:1)))!=null &&
                Commands.Apply(w,a,new("accept",w.Jobs![0].Id))!=null && a.Accepted.Count==0,stage+" reserve, treasury and shared contract blocked");
            var snapshot=JsonDocument.Parse(Salvage.Snapshot(w,a,null)).RootElement;
            Check(snapshot.GetProperty("items").GetArrayLength()==0 && snapshot.GetProperty("personal").GetArrayLength()==1 &&
                Storage(a).GetProperty("members").GetArrayLength()==0 && Storage(b).GetProperty("members").GetArrayLength()==2 &&
                Coop(b).GetProperty("members").GetArrayLength()==2 && JsonDocument.Parse(Messages.State(w,a)).RootElement.GetProperty("team").GetArrayLength()==1,
                stage+" no shared inventory or team via snapshots, personal stash retained");
        }
        Blocked("departure");
        Check(Rights(b,c,1)==null && !UI05Storage.Allowed(l,c,2) && Rights(b,c,15)==null,"remaining members can administer warehouse");
        void Reconnect()
        {
            w.Disconnect(a);a=w.Connect("a",true);
            if(Commands.Apply(w,a,new("base")) is {} error)throw new InvalidOperationException(error);
        }
        Reconnect();Blocked("reconnect");
        Check(Do(w,a,"return")!=null && Do(w,b,"invite",member)==null,"invitation needed");
        Reconnect();Blocked("invited before acceptance");
        Check(Do(w,a,"return")==null && UI06Atlas.Member(a) && UI05Storage.Allowed(l,a,2) && Rights(a,b,15)==null &&
            Rights(b,c,1)!=null && Trade(a,b)==null && Coop(b).GetProperty("trade").ValueKind==JsonValueKind.Object,
            "accepted invite restores active administrator and exchange");
        Reconnect();
        Check(UI06Atlas.Member(a) && Rights(a,b,15)==null && Trade(b,a)==null && Storage(a).GetProperty("members").GetArrayLength()==3,
            "returned owner stays active after reconnect");
    }
    static void Levels()
    {
        var w=Fresh();var a=w.Players["a"];var b=w.Players["b"];var c=w.Players["c"];
        Sector Area(int region)
        {
            var m=RegionLayout.Build(w.NextMap++,Routes.Get(region),18109,2);
            w.Maps.Add(m.Id,m);
            return m;
        }
        var collector=Area(8);var hill=Area(1);
        JsonElement SectorView(Player who,Sector m)=>View(w,who).GetProperty("sectors").EnumerateArray().Single(s=>s.GetProperty("id").GetInt32()==m.Id);
        int Tunnels(Player who)=>SectorView(who,collector).GetProperty("district").GetProperty("trails").GetArrayLength();
        int Level(Player who)=>View(w,who).GetProperty("positions").EnumerateArray().Single(e=>e.GetProperty("id").GetInt32()==who.Id).GetProperty("floor").GetInt32();
        bool Plan(Player who,Sector m,int floor)=>who.Atlas06.Places.Any(e=>e.Zone==m.Id && e.Kind=="plan" && e.Floor==floor && e.Source=="Карта");
        w.Enter(a,hill);a.Radio06=2;
        a.X=451;a.Z=483;a.Y=hill.District!.Height(a.X,a.Z);
        Check(a.Y>5 && Level(a)==0 && a.Atlas06.Places.Any(e=>e.Kind=="survey" && e.Zone==hill.Id && e.Floor==0 && e.X==456 && e.Z==488) &&
            a.Atlas06.Places.All(e=>e.Floor==0),$"terrain seed 18109 x=451 z=483 y={a.Y:F3} remains ground");
        Check(Do(w,a,"mark",new(Zone:hill.Id,X:456,Z:488,Life:2,Title:"Холм"))==null &&
            View(w,b).GetProperty("marks")[0].GetProperty("floor").GetInt32()==0,"hill mark in hub");
        a.Grid!.Add(w.Locker!,"plant_notebook",1);
        Check(Do(w,a,"readMap")==null && Plan(a,hill,0) && !Plan(a,hill,1) && hill.District.Decks.Count==0,
            "single-storey plan without invented deck");
        var mapped=SectorView(a,hill);
        Check(mapped.GetProperty("district").GetProperty("buildings").GetArrayLength()==hill.District.Buildings.Count &&
            mapped.GetProperty("blocks").GetArrayLength()>0 && !mapped.ToString().Contains("cabinet") &&
            SectorView(b,hill).GetProperty("district").GetProperty("buildings").GetArrayLength()==0,"building footprint private and no cabinet");
        Check(Do(w,a,"readMap",new(Zone:collector.Id))!=null && Tunnels(a)==0,"unknown remote zone denied");
        w.Enter(c,collector);c.Radio06=2;
        Check(Level(c)==-1 && !Plan(c,collector,-1) && Tunnels(c)==0 && collector.District!.Trails.Length==16 &&
            c.Atlas06.Places.Any(e=>e.Zone==collector.Id && e.Kind=="survey" && e.Floor==-1),"collector entry private survey without network");
        Check(Do(w,c,"mark",new(Zone:collector.Id,Floor:-1,X:288,Z:480,Life:2,Title:"Шахта"))==null,"mark on physical underground level");
        foreach(var who in new[]{b,a})
            Check(View(w,who).GetProperty("marks").EnumerateArray().Any(e=>e.GetProperty("floor").GetInt32()==-1 && e.GetProperty("title").GetString()=="Шахта") &&
                Tunnels(who)==0 && who.Atlas06.Places.All(e=>e.Zone!=collector.Id),"mark without plan at zone "+who.Zone);
        w.Routes.Add(8);
        Check(Do(w,a,"readMap",new(Zone:collector.Id))==null && Plan(a,collector,-1) && Tunnels(a)==16 && Tunnels(b)==0 && Tunnels(c)==0,
            "remote plan reveals all sixteen galleries to reader only");
        b.Stash.Add(w.Locker!.Create("plant_notebook"));
        Check(Do(w,b,"readMap")==null && Plan(b,hill,0) && Tunnels(b)==0,"default base plan follows district order");
        c.Grid!.Add(w.Locker!,"plant_notebook",1);
        Check(Do(w,c,"readMap")==null && Plan(c,collector,-1) && Tunnels(c)==16 &&
            SectorView(c,collector).GetProperty("district").GetProperty("buildings").GetArrayLength()==collector.District!.Buildings.Count,
            "local collector plan reveals galleries and chambers");
        w.Return(c,false);w.Return(a,false);
        Check(Tunnels(c)==16 && Tunnels(a)==16 && Tunnels(b)==0,"personal plans retained on return to base");
        var folder=Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"atlas-levels-"+Guid.NewGuid().ToString("N")));
        var file=new WorldFile(Path.Combine(folder.FullName,"world.json"));
        file.Write(w,false);
        w=file.Read(w.WorldId);a=w.Connect("a",true);b=w.Connect("b",true);c=w.Connect("c",true);
        Check(Tunnels(c)==16 && Tunnels(a)==16 && Tunnels(b)==0 && Plan(a,hill,0),"personal plans retained after SQLite restart");
    }
    public static void Run(){Map();Journal();Votes();Membership(false);Membership(true);Levels();}
}

using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void UI04Legacy(string copy)
    {
        Expect(File.Exists(copy) && File.Exists(copy+".sqlite"),"missing fixture pair");
        var file=new WorldFile(copy);
        var w=file.Read();
        Salvage.CheckWorld(w);
        static string Summary(World world)=>JsonSerializer.Serialize(new {
            world.WorldId,world.ShiftTicks,world.Balance,world.Locker!.Next,
            players=world.Players.Values.OrderBy(p=>p.Id).Select(p=>new {
                p.Id,p.Zone,p.Wallet,p.BagRevision,
                bag=p.Grid?.Items.Select(i=>new{i.Id,i.Qty}),
                stash=p.Stash.Select(i=>new{i.Id,i.Qty}),
                p.Quick,studied=p.Studied.Count,carriers=p.Carriers.Count
            }),
            locker=world.Locker.Items.Select(i=>new{i.Id,i.Qty}),
            boxes=world.Maps.Values.OrderBy(m=>m.Id).SelectMany(m=>(m.Caches??[]).Select(b=>new {
                zone=m.Id,b.Id,b.Discovered,b.LidOpen,items=b.Items.Select(i=>new{i.Id,i.Qty})
            }))
        });
        Expect(w.Players.Count>0 && w.Players.Values.All(p=>p.Quick.Length==8 && p.Quick.All(i=>i==0)),"legacy quick slots");
        var before=Summary(w);
        var output=new WorldFile(copy+".roundtrip");
        output.Write(w,false);
        var reopened=output.Read(w.WorldId);
        Salvage.CheckWorld(reopened);
        Expect(Summary(reopened)==before,"legacy roundtrip changed inventory");
        Console.WriteLine(before);
        Console.WriteLine("PASS UI03 copied world, UI04 defaults and roundtrip");
    }

    static void UI04Placement()
    {
        var (world,actor,_,map,cache)=Begin();
        Ok(world,actor,new("search",map.Id,Text:"open",Tile:cache.Id));
        CheckDrop(world,actor,cache.Items,"take");
        var home=World.New();
        Yard17.Attach(home,Yard17.East);
        var member=home.Connect("placement",true);
        Ok(home,member,new("base"));
        var shelf=home.Locker!;
        shelf.Items.Add(shelf.Create("wire"));
        shelf.Items.Add(shelf.Create("lamp"));
        CheckDrop(home,member,shelf.Items,"prepare");

        static void CheckDrop(World w,Player p,List<Find> source,string verb)
        {
            Backpack Bag()=>p.Grid??Salvage.Preview(w,p);
            var wire=source.First(i=>i.Key=="wire");
            var lamp=source.First(i=>i.Key=="lamp");
            var occupied=Bag().Items.First();
            int last=Bag().Width-1;
            Command Drop(int col,int row,bool rotate=false)=>Act(w,p,verb,wire.Id,col:col,row:row,flip:rotate);
            No(w,p,Drop(occupied.Col,occupied.Row));
            No(w,p,Drop(-1,1));
            No(w,p,Drop(-2,-2));
            No(w,p,Drop(last,1));
            No(w,p,Drop(last,1,true) with {Rev=p.BagRevision+1});
            Ok(w,p,Drop(last,1,true));
            var placed=Bag().Items.Single(i=>i.Id==wire.Id);
            Expect(placed.Col==last && placed.Row==1 && placed.Turned && source.All(i=>i.Id!=wire.Id),verb+" rotated drop");
            Ok(w,p,Act(w,p,verb,lamp.Id));
            Expect(Bag().Items.Count(i=>i.Id==lamp.Id)==1 && source.All(i=>i.Id!=lamp.Id),verb+" automatic");
            Console.WriteLine($"PASS {verb} occupied, malformed, out-of-bounds, stale, rotated ({last},1), automatic, wire={wire.Id}, lamp={lamp.Id}");
        }
    }

    static void UI04WinnerCells()
    {
        var (w,a,b,map,box)=Begin();
        var locker=w.Locker!;
        box.Kind="pack";
        var wire=locker.Create("wire");
        var metal=locker.Create("metal");
        var lamp=locker.Create("lamp");
        var tape=locker.Create("tape");
        box.Items=[locker.Create("vest"),wire,locker.Create("radio"),metal,lamp,tape];
        box.Discovered=box.Items.Count;
        foreach(var p in new[]{a,b})Ok(w,p,new("search",map.Id,Text:"open",Tile:box.Id));
        void CheckCells(params (int item,int cell)[] expected)
        {
            foreach(var p in new[]{a,b})
            {
                var search=JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,p,box)).GetProperty("search");
                var actual=search.GetProperty("winners").EnumerateArray()
                    .Where(x=>x.GetProperty("section").GetString()=="pack")
                    .Select(x=>(x.GetProperty("item").GetInt32(),x.GetProperty("cell").GetInt32())).ToArray();
                Expect(actual.SequenceEqual(expected),"recipient overlapped a section cell");
                Console.WriteLine($"winner cells t={map.Time:F2} viewer={p.Id} {search.GetProperty("winners")}");
            }
        }
        Ok(w,a,Act(w,a,"take",lamp.Id));
        CheckCells((lamp.Id,2));
        Look(w,map,12,a,b);
        Ok(w,b,Act(w,b,"take",wire.Id));
        Ok(w,a,Act(w,a,"take",tape.Id));
        CheckCells((lamp.Id,2),(wire.Id,0),(tape.Id,3));
        Look(w,map,20,a,b);
        CheckCells((wire.Id,0),(tape.Id,3));
        Ok(w,b,Act(w,b,"take",metal.Id));
        CheckCells((wire.Id,0),(tape.Id,3),(metal.Id,1));
        Look(w,map,31,a,b);
        CheckCells();
    }

    public static void UI04Search()
    {
        UI04WinnerCells();
        UI04Placement();
        Discovery();
        var (w,a,b,m,box)=Begin(searched:false);
        var vault=w.Locker!;
        box.Kind="pack";
        Find vest=vault.Create("vest"),aid=vault.Create("aid"),wire=vault.Create("wire"),
            lamp=vault.Create("lamp"),radio=vault.Create("radio"),bandage=vault.Create("bandage");
        box.Items=[aid,lamp,radio,wire,bandage,vest];
        Command Search(string section)=>new("search",m.Id,Text:section,Tile:section=="close"?0:box.Id);
        JsonElement View(Player p)=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,p,box));
        JsonElement SearchData(Player p)=>View(p).GetProperty("search");
        void Step(int ticks)=>Look(w,m,ticks,a,b);
        void Log(string stage)=>Console.WriteLine(JsonSerializer.Serialize(new{stage,m.Time,box.Visible,box.Hidden,
            a=a.Grid!.Items.Select(i=>i.Id),b=b.Grid!.Items.Select(i=>i.Id),cache=box.Items.Select(i=>i.Id),
            first=SearchData(a),second=SearchData(b)}));
        Ok(w,a,Search("open"));
        Ok(w,b,Search("open"));
        Expect(box.LidOpen && box.Visible==1 && box.Items[0]==vest,"external gear");
        Expect(View(a).GetProperty("items").GetArrayLength()==1,"undiscovered items leaked");
        No(w,b,Act(w,b,"take",lamp.Id));
        Log("public");
        b.Career.Totals[0]=16;
        Ok(w,a,Search("pockets"));
        Ok(w,b,Search("pack"));
        Step(8);
        var progress=box.SearchProgress!;
        Expect(progress["pockets"].Elapsed==8 && progress["pack"].Elapsed==8,"parallel sections");
        Log("parallel");
        Ok(w,a,Search("pack"));
        Step(3);
        Expect(progress["pack"].Elapsed==11 && progress["pack"].Ticks==36,"fastest only");
        Log("shared");
        Ok(w,b,Search("close"));
        Step(2);
        Expect(progress["pack"].Elapsed==16 && progress["pack"].Ticks==48,"recalculate after close");
        Step(32);
        Expect(box.Visible==2 && box.Items[1]==wire,"large item first");
        Expect(View(b).GetProperty("items").GetArrayLength()==0,"closed observer");
        Log("continued");
        Ok(w,b,Search("pack"));
        var winner=Act(w,a,"take",wire.Id);
        var loser=Act(w,b,"take",wire.Id);
        No(w,b,loser with {Rev=loser.Rev+1});
        Ok(w,a,winner);
        No(w,b,loser);
        No(w,a,winner);
        Expect(a.Grid!.Items.Count(i=>i.Id==wire.Id)==1 && !b.Grid!.Items.Any(i=>i.Id==wire.Id) &&
            !box.Items.Any(i=>i.Id==wire.Id),"single owner");
        Expect(SearchData(b).GetProperty("winners")[0].GetProperty("name").GetString()==a.Name,"winner");
        Log("race");
        Ok(w,b,Search("lid"));
        Expect(!box.LidOpen && SearchData(a).GetProperty("soundId").GetInt32()>1,"lid event");
        Step(40);
        Expect(box.Visible==1,"closed lid");
        Ok(w,b,Search("lid"));
        Ok(w,a,Search("pockets"));
        Ok(w,b,Search("rig"));
        Step(60);
        Expect(box.Visible==4 && box.Hidden==1,"opened sections");
        Ok(w,a,Search("all"));
        Step(17);
        Ok(w,a,Search("stop"));
        var remaining=box.Items.Select(i=>i.Id).ToArray();
        Step(30);
        Expect(a.Grid.Items.Any(i=>i.Id==vest.Id) && remaining.SequenceEqual(box.Items.Select(i=>i.Id)),"cancel preserves rest");
        Log("cancel");
        Ok(w,a,Act(w,a,"leave",wire.Id));
        Expect(box.Hidden==2 && !box.Items.Take(box.Visible).Contains(wire),"changed item requires search");
        Ok(w,a,Search("pack"));
        Step(48);
        Expect(box.Items.Take(box.Visible).Any(i=>i.Id==wire.Id),"changed item rediscovered");
        var bag=b.Grid!;
        while(bag.Used<bag.Width*bag.Height-1)Expect(bag.Insert(vault.Create("lamp"))==1,"fill bag");
        bag.Sync(b);
        var before=box.Items.ToArray();
        Ok(w,b,Search("all"));
        Step(20);
        Expect(!SearchData(b).GetProperty("taking").GetBoolean() && before.Skip(1).SequenceEqual(box.Items) &&
            bag.Items.Count(i=>i.Id==before[0].Id)==1,"full bag source and completed transfer");
        Log("full");
        a.Y+=8;
        Step(1);
        Expect(!SearchData(a).GetProperty("open").GetBoolean() && View(a).GetProperty("items").GetArrayLength()==0,"range");
        Salvage.CheckWorld(w);
        Console.WriteLine("PASS UI04Search server and legacy Discovery");
    }
}

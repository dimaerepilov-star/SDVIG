using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task PrivateTradeQuotes()
    {
        string? Type(JsonElement p)=>p.GetProperty("type").GetString();
        int Int(JsonElement p,string key)=>p.GetProperty(key).GetInt32();
        int? Bid(JsonElement p,int id)=>p.GetProperty("factions").GetProperty("contacts").EnumerateArray()
            .SelectMany(c=>c.GetProperty("bids").EnumerateArray()).Where(b=>Int(b,"id")==id)
            .Select(b=>(int?)Int(b,"price")).SingleOrDefault();
        bool InStash(JsonElement p,int id)=>p.GetProperty("personal").EnumerateArray().Any(i=>Int(i,"id")==id);
        bool BaseStock(JsonElement p)=>Type(p)=="stock" && Int(p,"zone")==0;
        static void Check(bool ok,string error){if(!ok)throw new Exception(error);}

        var world=World.New();world.Rules=new();Yard17.Attach(world,Yard17.East);DistrictJobs.Migrate(world);
        var owner=world.Connect("owner");var partner=world.Connect("partner");
        var shelf=world.Locker!;
        while(shelf.Next<4)shelf.Store(shelf.Create("lamp"));
        var calculator=shelf.Create("plant_calculator");
        Check(calculator.Id==4,"unexpected calculator fixture ID");
        owner.Prepared.Add(calculator);
        var keys=shelf.Create("plant_keys");partner.Stash.Add(keys);

        using var save=new CampaignChecks.TestWorld();
        save.File.Write(world,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        using var server=Start(port,save.SavePath,Path.Combine(AppContext.BaseDirectory,"Sdvig.exe"),false,"--campaign","--room-loopback");
        try
        {
            using var a=await new Peer().Join(port,"owner",true,true);
            Check(a.Token=="owner","owner profile mismatch");
            await a.Send(new {type="base"});
            var ownStock=await a.Next(BaseStock);
            Check(ownStock.GetProperty("bag").EnumerateArray().Any(i=>Int(i,"id")==calculator.Id) && !InStash(ownStock,calculator.Id),
                "calculator should start in owner's backpack");

            using var b=await new Peer().Join(port,"partner",true,true);
            Check(b.Token=="partner","partner profile mismatch");
            await b.Send(new {type="base"});
            var partnerState=await b.State(s=>Int(s.GetProperty("me"),"zone")==0);
            var partnerStock=await b.Next(BaseStock);
            Check(Bid(partnerState,keys.Id).HasValue && Bid(partnerState,calculator.Id)==null &&
                InStash(partnerStock,keys.Id) && !InStash(partnerStock,calculator.Id),"initial profiles were not isolated");

            // Both clients have entered the base. A pong drains old state before the private mutation.
            await a.Send(new {type="ping",id=201});
            bool ownerBase=false;
            await a.Next(s=>{
                if(Type(s)=="state" && Int(s.GetProperty("me"),"zone")==0)
                {
                    Check(Bid(s,calculator.Id)==null && Bid(s,keys.Id)==null,"owner quotes leaked or appeared before unload");
                    ownerBase=true;
                }
                return Type(s)=="pong" && Int(s,"id")==201;
            });
            Check(ownerBase,"owner base state was not observed before unload");
            await b.Send(new {type="ping",id=202});
            await b.Next(s=>Type(s)=="pong" && Int(s,"id")==202);

            await a.Send(new {type="loot",text="unloadAll",rev=Int(ownStock,"rev"),stock=new {box=-1}});
            int? quote=null;
            var updated=await a.Next(s=>{
                if(Type(s)=="state")
                {
                    Check(Bid(s,keys.Id)==null,"partner quote leaked to owner");
                    var office=s.GetProperty("factions").GetProperty("contacts")[2];
                    foreach(var bid in office.GetProperty("bids").EnumerateArray())
                        if(Int(bid,"id")==calculator.Id)quote=Int(bid,"price");
                }
                return BaseStock(s) && InStash(s,calculator.Id);
            });
            Check(quote==24000,$"private stock updated before the calculator bid: {quote?.ToString()??"missing"}");
            Check(!updated.GetProperty("bag").EnumerateArray().Any(i=>Int(i,"id")==calculator.Id),"calculator duplicated by unload");

            await b.Send(new {type="ping",id=203});
            await b.Next(s=>{
                Check(Type(s) is not ("state" or "stock"),"owner-only unload caused a partner state or stock update");
                return Type(s)=="pong" && Int(s,"id")==203;
            });
            await b.Send(new {type="loot",text="supply",rev=Int(partnerStock,"rev"),stock=new {box=-1,slot=2,item=calculator.Id,quantity=24000}});
            await b.Next(s=>Type(s)=="notice" && s.GetProperty("tone").GetString()=="bad");
            var rejected=await b.State(s=>Int(s.GetProperty("me"),"zone")==0);
            Check(Bid(rejected,calculator.Id)==null && Bid(rejected,keys.Id).HasValue && Int(rejected.GetProperty("me"),"wallet")==150000,
                "guessed item ID exposed a bid or settled another profile's sale");

            await a.Send(new {type="loot",text="supply",rev=Int(updated,"rev"),stock=new {box=-1,slot=2,item=calculator.Id,quantity=quote}});
            var sold=await a.State(s=>Int(s.GetProperty("me"),"wallet")==174000);
            Check(Bid(sold,calculator.Id)==null && Bid(sold,keys.Id)==null,"sold calculator remained on the owner's board");
            Console.WriteLine("PASS Q202: calculator #4 at merchant 2 for 24000 before the stock update, isolated partner, owner wallet 174000");
        }
        finally{await Stop(server,save.SavePath);}
    }
}

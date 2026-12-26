using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void GarageProgression()
    {
        var w=TestShift();
        w.Rules=new();
        DistrictJobs.Migrate(w);
        var a=w.Connect("mechanic",true);
        var b=w.Connect("driver",true);
        var shelf=w.Locker!;
        var garage=shelf.Garage;
        w.Balance=440000;a.Wallet=b.Wallet=200000;
        void Contribute(Player who,string key,int qty)=>Ok(w,who,new("garageFund",garage.Level+1,garage.Revision,
            Stock:new(Code:key,Quantity:qty)));
        Command Finish()=>new("garageFinish",garage.Level+1,garage.Revision);
        void Stock(string key,int qty)
        {
            for(int i=0;i<qty;i++)shelf.Store(shelf.Create(key));
        }
        void Walk(Player who,int id)
        {
            var map=w.Maps[who.Zone];
            var crossing=Routes.Crossings(map.Region).Single(c=>c.Id==id);
            who.X=crossing.X;who.Z=crossing.Z;who.Y=0;
            Ok(w,who,new("interact",map.Id,Text:"cross",Tile:id));
        }
        void Ride(Player who,int id)
        {
            long before=who.Wallet;
            Ok(w,who,new("travel",id));
            Expect(w.Maps[who.Zone].Region==id && who.Wallet==before-Routes.Get(id).Price,"fare or destination");
            w.Return(who,true);
        }
        a.Relations!.Seats[Factions.Shop(2)].Score=Factions.Threshold(2);
        Routes.CheckTrust(w,a);
        long wallet=b.Wallet;int zone=b.Zone;
        No(w,b,new("travel",2));
        Expect(b.Zone==zone && b.Wallet==wallet && w.Balance==440000,"locked route charged player");
        No(w,b,new("garageFund",1,garage.Revision,Stock:new(Code:"rubles",Quantity:40001)));
        No(w,b,new("garageFund",1,garage.Revision,Stock:new(Code:"bolts",Quantity:1)));
        Expect(garage.Revision==0 && garage.Paid==0 && garage.Materials.Count==0,"rejected contribution changed project");
        Ok(w,b,new("driver",4));Ok(w,b,new("travel",1));
        Walk(b,2);Walk(b,4);
        No(w,b,new("garageFund",1,garage.Revision,Stock:new(Code:"rubles",Quantity:1)));
        w.Return(b,true);
        Expect(w.Routes.Contains(4) && b.DriverJob==0,"early driver credit");
        Stock("bolts",4);Stock("wire",1);Stock("fuse",1);
        Contribute(a,"rubles",17000);Contribute(b,"bolts",3);
        Ok(w,b,new("garageCancel",1,garage.Revision));
        Expect(w.Balance==440000 && shelf.Total("bolts")==4 && garage.Paid==0,"refund");
        Contribute(b,"rubles",17000);Contribute(a,"rubles",23000);
        Contribute(a,"bolts",4);Contribute(b,"wire",1);
        No(w,a,Finish());
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();
        a=w.Connect("mechanic",true);b=w.Connect("driver",true);
        shelf=w.Locker!;garage=shelf.Garage;
        Expect(garage.Level==0 && garage.Paid==40000 && garage.Materials["wire"]==1 &&
            w.Balance==400000 && w.Routes.IsSupersetOf([1,2,4]),"restart lost reservation or credit");
        No(w,b,Finish());
        var lastPart=new Command("garageFund",1,garage.Revision,Stock:new(Code:"fuse",Quantity:1));
        Ok(w,b,lastPart);No(w,a,lastPart);
        var complete=Finish();
        No(w,a,complete);Build07(w,a,"garage");No(w,b,complete);
        Ride(b,2);No(w,a,new("travel",4));
        for(int level=2;level<=3;level++)
        {
            var inputs=level==2?new[]{("bolts",8),("wire",3),("fasteners",2)}:
                new[]{("bearing",2),("relayUnit",1),("fasteners",4)};
            foreach(var (key,count) in inputs){Stock(key,count);Contribute(b,key,count);}
            Contribute(a,"rubles",level==2?120000:280000);
            Build07(w,b,"garage");
            if(level==2)
            {
                Ride(a,4);
                Ok(w,a,new("driver",8));Ok(w,a,new("travel",1));
                Walk(a,2);Walk(a,5);Walk(a,8);
                w.Return(a,true);No(w,b,new("travel",8));
            }
        }
        Ride(b,8);Ride(b,2);No(w,b,new("travel",7));
        Expect(w.Balance==0 && garage.Level==3,"total project cost");
        using var board=JsonDocument.Parse(Messages.State(w,b));
        var routes=board.RootElement.GetProperty("routes");
        Expect(routes[0].GetProperty("garage").GetProperty("spaces").GetInt32()==6 &&
            routes[7].GetProperty("open").GetBoolean() && !routes[6].GetProperty("open").GetBoolean(),"route board");
    }
}

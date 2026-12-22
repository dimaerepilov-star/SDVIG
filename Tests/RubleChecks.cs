using Sdvig;
using System.Text.Json.Nodes;

internal static partial class LootChecks
{
    static World TestShift()
    {
        var world=World.New();
        Yard17.Attach(world,Yard17.East);
        return world;
    }

    public static void CurrencyVersions()
    {
        var folder=Directory.CreateTempSubdirectory("sdvig-migrate-currency-");
        try
        {
            foreach(int version in new[]{11,12})
            {
                var old=TestShift();
                var player=old.Connect("returning");
                player.LastTrip=new(3,"sorting","delivered","КПП",3,1,0,0,0,"",0,16,true);
                player.Accepted.Add(3);old.Locker!.Store(old.Locker.Create("bolts",5));
                var path=Path.Combine(folder.FullName,"source"+version+".json");
                var file=new WorldFile(path);
                file.Write(old,false);
                MarkLegacySnapshot(path);
                var json=JsonNode.Parse(File.ReadAllText(path))!;
                int unit=version==11?1:100;
                json["version"]=version;
                if(version==11)json.AsObject().Remove("balance");
                json[version==11?"alloy":"balance"]=350_000*unit;
                json["players"]!["returning"]!["delivered"]=22*unit;
                json["players"]!["returning"]!["lastTrip"]!["parcel"]=14*unit;
                foreach(var (_,map) in json["maps"]!.AsObject())
                    map!["reward"]=map["reward"]!.GetValue<int>()/Rubles.Unit*unit;
                var source=json.ToJsonString();
                File.WriteAllText(path,source);
                for(int load=0;load<2;load++)
                {
                    var w=file.Read();var p=w.Players["returning"];
                    Expect(w.Balance==2_800_000_000L && p.Wallet==0 && p.Delivered==176_000 && p.LastTrip?.Parcel==112_000 &&
                        w.Maps[3].Reward==96_000 && p.Accepted.SequenceEqual([3]) && w.Locker!.Total("bolts")==5,"currency migration "+version);
                    Expect(File.ReadAllText(path+".v"+version+".bak")==source,"missing original file "+version);
                    file.Write(w);
                    Expect(!JsonNode.Parse(File.ReadAllText(path))!.AsObject().ContainsKey("alloy"),"double denomination");
                }
                json["balance"]=1;json["alloy"]=100;
                var ambiguous=json.ToJsonString();
                // Exercise a new legacy import. A migrated slot must ignore external JSON edits.
                path+=".ambiguous";
                file=new WorldFile(path);
                File.WriteAllText(path,ambiguous);
                try{file.Read();throw new Exception("ambiguous migration accepted");}catch(InvalidDataException){}
                Expect(File.ReadAllText(path)==ambiguous,"mixed currency overwritten");
            }
        }
        finally{folder.Delete(true);}
    }

    public static void CrewPay()
    {
        foreach(int size in new[]{1,2,3,4})
        {
            var w=TestShift();
            var people=Enumerable.Range(1,size).Select(i=>w.Connect("crew"+i)).ToArray();
            var spectator=w.Connect("absent");
            var m=w.Maps[3];var runner=people[0];
            foreach(var p in people.Append(spectator))Ok(w,p,new("accept",m.Id));
            Ok(w,runner,new("deploy",3));
            foreach(var p in people)m.Contributors.Add(p.Id);
            if(size>1)w.Disconnect(people[^1]);
            foreach(var l in m.Lines)l.Running=true;
            w.Finish(m);w.Finish(m);
            long Sum()=>people.Sum(p=>p.Wallet);
            Expect(Sum()==72_000 && m.ExitBonus.Values.Sum()==24_000 && w.Balance==0 &&
                spectator.Wallet==0 && spectator.Progress.Wins==1,"contract and personal credit");
            w.Return(runner,true);
            Sdvig.Economy.SettleExit(w,runner,m);
            Expect(Sum()==96_000 && people.Max(p=>p.Wallet)-people.Min(p=>p.Wallet)<=1 &&
                m.ExitBonus.Count==0 && spectator.Wallet==0,"split after exit "+size);
        }
        {
            var w=TestShift();var p=w.Connect("solo");var m=w.Maps[3];
            Ok(w,p,new("deploy",3));m.Contributors.Add(p.Id);
            foreach(var l in m.Lines)l.Running=true;
            w.Finish(m);w.Return(p,false,true);
            Expect(p.Wallet==72_000 && w.Balance==0 && !w.Maps.ContainsKey(m.Id),"forfeited exit bonus");
        }
    }

    public static void MoneyFlow()
    {
        var w=TestShift();var a=w.Connect("alice");var b=w.Connect("boris");var shelf=w.Locker!;
        a.Wallet=160_000;
        var offer=Order(shelf,"pass",true);
        No(w,b,offer);Ok(w,a,offer);No(w,a,offer);
        Expect(a.Wallet==136_000 && a.Stash.Single().Key=="pass" && shelf.Total("pass")==0,"buyer pays and owns");
        var pass=a.Stash.Single();
        var sale=Private(w,a,"recycle",pass.Id) with {Stock=new Transfer(Item:pass.Id,Box:-1,Quantity:1)};
        Ok(w,a,sale);No(w,a,sale);
        Expect(a.Wallet==144_000 && w.Balance==0 && b.Wallet==0,"private sale");
        var contribution=Act(w,a,"fund",quantity:40_000);
        Ok(w,a,contribution);No(w,a,contribution);
        No(w,b,Act(w,b,"fund",quantity:-1));No(w,a,Act(w,a,"fund",quantity:105_000));
        Expect(w.Balance==40_000 && a.Wallet==104_000,"single contribution");
        var stock=shelf.Create("lampUnit");shelf.Store(stock);
        var shared=Act(w,a,"recycle",stock.Id,quantity:1);
        Ok(w,a,shared);No(w,b,shared);
        Expect(w.Balance==120_000 && a.Wallet==104_000 && b.Wallet==0,"sale to base");
        Expect(Production.Offers.Single(l=>l.Code=="pouch").Price==72_000 &&
            Production.Offers.Single(l=>l.Code=="aid").Price==40_000 && w.UpgradeCost==120_000,"catalog scale");
    }
}

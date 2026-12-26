using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void Pair04(string root,int port,bool home=false,bool medical=false)
    {
        if(Directory.Exists(root) || port is <21000 or >48000)throw new IOException("Fresh pair directory required");
        var w=TestShift();
        w.Rules=new();
        DistrictJobs.Migrate(w);
        var locker=w.Locker!;
        Player Guest(int index,string name)
        {
            string key=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(20));
            var dir=Directory.CreateDirectory(Path.Combine(root,index.ToString(),"CampaignProof","Profiles"));
            File.WriteAllText(Path.Combine(dir.FullName,$"127.0.0.1-{port}-{w.WorldId:N}-{index}.txt"),key);
            var p=w.Connect(key,true);
            p.Name=name;
            Ok(w,p,new("base"));
            foreach(var part in new[]{"face","eyes","ears","hands","legs","feet","keys","wrist"})
                if(!p.Carriers.Any(f=>f.Key==part))p.Carriers.Add(locker.Create(part));
            p.Helmet=locker.Create("helm24");
            p.VestItem=locker.Create("coat23") with {Integrity=64};
            p.Pouch=locker.Create("pouch");
            p.BagItem=locker.Create("bag30");p.PackWidth=6;
            for(int hand=1;hand<=2;hand++)
            {
                var gun=locker.Create("ks-m",parts:Armory.Starter(),loaded:7);
                p.Stash.Add(gun);
                var equip=Private(w,p,"wear",gun.Id);
                Ok(w,p,equip with {Stock=equip.Stock! with {Slot=hand}});
            }
            if(!home)Ok(w,p,new("travel",1));
            int n=0;
            foreach(var kind in new[]{"jacket","belt","rig"})
            {
                var contents=new List<Find>();
                for(int col=0;col<(kind=="rig"?2:3);col++)
                {
                    var item=locker.Create(n%2==0?"bandage":"aid") with {Col=col};
                    p.Quick[n++]=item.Id;
                    contents.Add(item);
                }
                int at=p.Carriers.FindIndex(i=>i.Key==kind);
                p.Carriers[at]=p.Carriers[at] with {Contents=contents};
            }
            return p;
        }
        var a=Guest(1,"Север");
        var b=Guest(2,"Миша");
        if(home)
        {
            foreach(var kind in new[]{"relayUnit","lamp","wire","defib","bandage","coat23"})locker.Store(locker.Create(kind));
            File.WriteAllText(Path.Combine(root,"fixture.json"),JsonSerializer.Serialize(new {world=w.WorldId.ToString("N"),box=0,target=0}));
            w.Disconnect(b);w.Disconnect(a);
            var homeFile=new WorldFile(Path.Combine(root,"world.json"));
            homeFile.Write(w,false);homeFile.Read(w.WorldId);
            return;
        }
        a.Body!.Zones[3]=30;
        if(medical)
        {
            a.Body.State=Body.Unconscious;a.Body.Bleeding=4;a.Body.Clock=45;a.Health=70;a.DownTime=1;
            b.Career.Totals[2]=6;
        }
        a.Z-=7;b.X=a.X+.55;b.Z=a.Z-.6;
        var caches=w.Maps[a.Zone].Caches!;
        var box=new Cache{Id=caches.Count+1,Kind="pack",Title="Полевой рюкзак разведчика",X=a.X+.25,Y=a.Y,Z=a.Z-.35};
        foreach(var key in new[]{"vest","bandage","aid","ammo2","radio","wire","metal","lamp"})
            box.Items.Add(locker.Create(key));
        caches.Add(box);
        File.WriteAllText(Path.Combine(root,"fixture.json"),JsonSerializer.Serialize(new {
            world=w.WorldId.ToString("N"),box=box.Id,target=box.Items.Single(i=>i.Key=="lamp").Id,
            ids=box.Items.Select(i=>i.Id),money=a.Wallet+b.Wallet,zone=a.Zone
        }));
        w.Disconnect(b);w.Disconnect(a);
        var file=new WorldFile(Path.Combine(root,"world.json"));
        file.Write(w,false);
        file.Read(w.WorldId);
    }

    public static void Audit04(string root)
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"fixture.json")));
        var f=doc.RootElement;
        var w=new WorldFile(Path.Combine(root,"world.json")).Read(Guid.Parse(f.GetProperty("world").GetString()!));
        var box=w.Maps[f.GetProperty("zone").GetInt32()].Caches!.Single(c=>c.Id==f.GetProperty("box").GetInt32());
        var players=w.Players.Values.Where(p=>p.Name is "Север" or "Миша").ToArray();
        var ids=f.GetProperty("ids").EnumerateArray().Select(i=>i.GetInt32()).ToArray();
        int target=f.GetProperty("target").GetInt32();
        var ownership=ids.Select(id=>new {id,source=box.Items.Count(i=>i.Id==id),
            owners=players.SelectMany(p=>p.Grid!.Items.Where(i=>i.Id==id).Select(_=>p.Id)).ToArray()}).ToArray();
        var receipts=w.Operations.Values.Where(r=>r.ItemId==target).ToArray();
        Console.WriteLine(JsonSerializer.Serialize(new {ownership,money=players.Sum(p=>p.Wallet),receipts}));
        Expect(players.Length==2 && players.Sum(p=>p.Wallet)==f.GetProperty("money").GetInt64(),"pair wallets");
        Expect(ownership.All(i=>i.source+i.owners.Length==1),"missing or duplicate fixture item");
        Expect(ownership.Single(i=>i.id==target).owners.Single()==receipts.Single().PlayerId,"winner receipt mismatch");
    }
}

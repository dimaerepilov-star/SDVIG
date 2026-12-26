using Sdvig;
using EdgeRequest = Sdvig.EarlyBase.Request;

internal static partial class LootChecks
{
    static void Edges07()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("a");var b=w.Connect("b");Seed07(w,[a,b]);
        var l=w.Locker!;
        void Commit(Player p,EdgeRequest r)
        {
            Ok(w,p,Cmd07(r));
            var q=l.Early.Last[p.Id];
            Ok(w,p,Cmd07(r with {Token=q.Token}));
            Expect(l.Early.Last[p.Id].Done,"edge commit "+r.Op);
            Console.WriteLine($"op={r.Op} player={p.Id} tick={w.ShiftTicks} wallet={p.Wallet} cash={w.Balance} sharedFree={q.SharedFree}");
        }
        void Lamps(int n)
        {
            for(int i=0;i<n;i++)Expect(BaseStorage.TryDeposit(l,b,l.Create("lamp"),true),"fill common "+i);
        }
        Desk07(w,a,HubStop.Garage);Desk07(w,b,HubStop.Garage);
        var bolts=a.Stash.Single(i=>i.Key=="bolts");
        var wire=l.Items.First(i=>i.Key=="wire");
        Commit(a,new("fund","all-but-fuse",Key:"garage",Wallet:15000,Cash:25000,
            Lines:[new("input",bolts.Id,4),new("input",wire.Id,1,true)]));
        using(var save=new CampaignChecks.TestWorld())
        {
            save.File.Write(w,false);w=save.File.Read();l=w.Locker!;
            a=w.Connect("a");b=w.Connect("b");
        }
        Desk07(w,a,HubStop.Garage);Desk07(w,b,HubStop.Garage);
        No(w,b,Cmd07(new("build","missing-fuse",Key:"garage",Id:l.Garage.Revision)));
        var fuse=b.Stash.Single(i=>i.Key=="fuse");
        Commit(b,new("fund","last-fuse",Key:"garage",Id:l.Garage.Revision,Lines:[new("input",fuse.Id)]));
        int rev=l.Garage.Revision;
        Ok(w,a,Cmd07(new("build","first-builder",Key:"garage",Id:rev)));
        No(w,b,Cmd07(new("build","other-builder",Key:"garage",Id:rev)));
        w.ShiftTicks+=120;l.Early.Advance(w);
        Expect(l.Garage.Level==1 && a.Wallet==485000 && w.Balance==475000,"AC513 final fuse");
        Console.WriteLine($"AC-513 fuse={fuse.Id} level={l.Garage.Level} tick={w.ShiftTicks}");

        Desk07(w,a,HubStop.Vendor);
        l.Items.Clear();a.Stash.Clear();
        Lamps(96);
        var parts=new[]{"bolts","bolts","fuse","fuse"}.Select(k=>l.Create(k)).ToArray();
        l.Items.AddRange(parts);
        Expect(!BaseStorage.TryDeposit(l,b,l.Create("lamp"),true),"warehouse not full");
        Commit(a,new("cart","full-exchange",Shop:2,Lines:[new("trade.swap-wire"),
            ..parts.Select(i=>new EarlyBase.Line("input",i.Id,1,true))]));
        var wires=l.Items.Where(i=>i.Key=="wire").ToArray();
        Expect(wires.Length==2 && wires[0].Id!=wires[1].Id && l.Items.Sum(i=>i.Width*i.Height)==100,"AC1405 reuse four cells");
        Console.WriteLine($"AC-1405 full=100 wires={wires[0].Id},{wires[1].Id}");

        Desk07(w,a,HubStop.Workshop);
        l.Items.Clear();Lamps(99);
        var materials=new[]{l.Create("lamp"),l.Create("wire"),l.Create("bolts",2)};
        a.Stash.AddRange(materials);
        var make=new EdgeRequest("make","reserve-two",Key:"lampUnit",Lines:[..materials.Select(i=>new EarlyBase.Line(i.Key,i.Id,i.Qty))]);
        No(w,a,Cmd07(make));
        Expect(a.Making==null && a.Stash.Count==3,"AC527 missing cell consumed inputs");
        l.Items.RemoveAt(98);
        Commit(a,make);
        Expect(!BaseStorage.TryDeposit(l,b,l.Create("lamp"),true),"AC527 peer occupied shared reserve");
        w.ShiftTicks=a.Making!.Due;Production.Advance(w);
        Expect(l.Total("lampUnit")==1 && l.Data05.Common.Count==0 && !l.Data05.Outputs.ContainsKey(a.Id),"AC527 shared delivery");
        Console.WriteLine($"AC-527 shared output={l.Items.Single(i=>i.Key=="lampUnit").Id} tick={w.ShiftTicks}");
    }
}

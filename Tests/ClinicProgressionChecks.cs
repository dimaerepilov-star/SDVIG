using Sdvig;

internal static partial class LootChecks
{
    public static void ClinicProgression()
    {
        var w=TestShift();w.Rules=new();DistrictJobs.Migrate(w);
        var a=w.Connect("medic");var b=w.Connect("patient");var shelf=w.Locker!;
        Command Request(string verb,int level=0,string code="",int qty=0)=>new("loot",0,b.BagRevision,verb,
            Stock:new(Box:0,Other:level,Code:code,Quantity:qty,Ver:shelf.Revision));
        w.Balance=544000;
        b.Body=new();b.Body.Zones[5]=20;b.Health=60;
        var kit=shelf.Create("aid");b.Stash.Add(kit);
        var self=new Command("loot",0,b.BagRevision,"clinicSelf",Stock:new(Box:-1,Slot:5,Item:kit.Id));
        No(w,a,self with {Rev=a.BagRevision});Ok(w,b,self);No(w,b,self);
        Expect(b.Body.Zones[5]==54 && !b.Stash.Any(i=>i.Id==kit.Id),"personal treatment");
        No(w,b,Request("clinicTreat"));No(w,b,Request("make",code:"aid",qty:1));
        var first=Request("clinicFund",1,"rubles",1000);
        Ok(w,a,first);No(w,b,first);No(w,b,Request("make",code:"clinic",qty:1));
        shelf.Store(shelf.Create("tape"));Ok(w,a,Request("clinicFund",1,"tape",1));
        int left=shelf.Total("tape");Ok(w,b,Request("clinicCancel",1));
        Expect(w.Balance==544000 && shelf.Total("tape")==left+1,"refund");
        for(int level=1;level<=3;level++)
        {
            int price=new[]{64000,160000,320000}[level-1];
            Ok(w,a,Request("clinicFund",level,"rubles",price));
            No(w,b,Request("clinicFinish",level));
            int factor=1<<(level-1);
            foreach(var part in new[]{new Ingredient("fasteners",factor),new Ingredient("cloth",2*factor),new Ingredient("tape",factor)})
            {
                for(int n=0;n<part.Qty;n++)shelf.Store(shelf.Create(part.Key));
                Ok(w,a,Request("clinicFund",level,part.Key,part.Qty));
            }
            if(level==2)
            {
                using var save=new CampaignChecks.TestWorld();
                save.File.Write(w,false);w=save.File.Read();
                a=w.Connect("medic");b=w.Connect("patient");shelf=w.Locker!;
            }
            No(w,b,Request("clinicFinish",level));Build07(w,b,"clinic");
            if(level==2)
            {
                shelf.Store(shelf.Create("cloth",2));shelf.Store(shelf.Create("tape"));
                Ok(w,b,Request("make",code:"aid",qty:1));
                w.ShiftTicks=b.Making!.Due;Production.Advance(w);
                Expect(b.Stash.Any(i=>i.Key=="aid") && b.Making==null,"medicine delivery");
                No(w,b,Request("clinicTreat"));
            }
        }
        shelf.Store(shelf.Create("cloth",2));shelf.Store(shelf.Create("tape"));
        int cloth=shelf.Total("cloth");int tape=shelf.Total("tape");
        Ok(w,b,Request("clinicTreat"));No(w,b,Request("clinicTreat"));
        Expect(w.Balance==0 && b.Health==100 && !b.Body!.Hurt && shelf.Total("cloth")==cloth-2 &&
            shelf.Total("tape")==tape-1 && shelf.Garage.Level==0,"full treatment and project independence");
    }
}

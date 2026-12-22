using Sdvig;

internal static partial class LootChecks
{
    public static void SpecializedCases()
    {
        var w=TestShift();
        w.Rules=new();
        var owner=w.Connect("case-owner");
        var partner=w.Connect("case-partner");
        DistrictJobs.Migrate(w);
        var locker=w.Locker!;
        Command Action(Player p,string verb,int item,int other=0,int shop=-1)=>
            new("loot",Rev:p.BagRevision,Text:verb,Stock:new(Item:item,Box:-1,Other:other,Slot:shop,Ver:locker.Revision));
        foreach(var (shop,stage,key,inside,ex,ey,ix,iy) in new[]{
            (0,3,"case_mod","horizon",3,2,6,4),(0,4,"case_tools","wire",3,3,6,6),
            (1,4,"case_ammo","ammo",2,2,4,4),(2,4,"case_value","plant_disk",2,2,4,4),
            (3,4,"case_med","aid",2,2,4,4)})
        {
            var seat=owner.Relations!.Seats[shop];
            seat.Stage=stage;
            Ok(w,owner,Action(owner,"join",0,stage,shop));
            var job=Factions.Current(shop,seat);
            Factions.Record(w,owner,job.Event,job.Target);
            var claim=Action(owner,"collect",0,stage,shop);
            Ok(w,owner,claim);
            No(w,owner,Action(owner,"collect",0,stage,shop));
            var shell=owner.Stash.Single(i=>i.Key==key);
            var pattern=StashCases.For(key)!;
            Expect((shell.Type.W,shell.Type.H,pattern.Width,pattern.Height)==(ex,ey,ix,iy),"case dimensions");
            No(w,owner,Action(owner,"transfer",shell.Id));
            No(w,owner,Action(owner,"prepare",shell.Id));
            var item=locker.Create(inside);
            owner.Stash.Add(item);
            No(w,partner,Action(partner,"casePut",item.Id,shell.Id));
            Ok(w,owner,Action(owner,"casePut",item.Id,shell.Id));
            No(w,owner,Action(owner,"casePut",item.Id,shell.Id));
            No(w,owner,Action(owner,"transfer",shell.Id));
            No(w,owner,Action(owner,"prepare",shell.Id));
            No(w,partner,Action(partner,"caseTake",item.Id,shell.Id));
            Ok(w,owner,Action(owner,"caseTake",item.Id,shell.Id));
            Ok(w,owner,Action(owner,"casePut",item.Id,shell.Id));
            Expect(!Production.Recipes.Any(r=>r.Key==key) && !Production.Offers.Any(r=>r.Key==key) &&
                !Factions.Lots.Any(r=>r.Key==key),"case in commerce");
        }
        var med=owner.Stash.Single(i=>i.Key=="case_med");
        for(int i=0;i<16;i++)
        {
            var stack=locker.Create("aid",3);
            owner.Stash.Add(stack);
            if(i<15)Ok(w,owner,Action(owner,"casePut",stack.Id,med.Id));
            else
            {
                No(w,owner,Action(owner,"casePut",stack.Id,med.Id));
                Expect(owner.Stash.Contains(stack) && med.Contents!.Sum(x=>x.Qty)==46,"partial stack mutation");
            }
        }
        var wrong=locker.Create("wire");
        owner.Stash.Add(wrong);
        No(w,owner,Action(owner,"casePut",wrong.Id,med.Id));
        Expect(owner.Stash.Contains(wrong),"wrong item lost");
        var medical=owner.Relations!.Seats[3];
        medical.Stage=6;
        Ok(w,owner,Action(owner,"join",0,6,3));
        Factions.Record(w,owner,"contract",2);
        No(w,owner,Action(owner,"collect",0,6,3));
        Factions.Record(w,owner,"contract");
        Ok(w,owner,Action(owner,"collect",0,6,3));
        Expect(owner.Stash.Count(i=>i.Key=="case_med")==2,"repeat reward");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var loaded=save.File.Read().Players["case-owner"];
        foreach(var shell in owner.Stash.Where(i=>i.Contents!=null))
        {
            var copy=loaded.Stash.Single(i=>i.Id==shell.Id);
            Expect((copy.Col,copy.Row,copy.Turned)==(shell.Col,shell.Row,shell.Turned) &&
                copy.Contents!.SequenceEqual(shell.Contents!),"case round trip");
        }
    }
}

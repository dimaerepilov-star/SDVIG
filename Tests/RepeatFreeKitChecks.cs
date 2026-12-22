using System.Text.Json;
using Sdvig;

internal static partial class LootChecks
{
    public static void ProspectorUnlock()
    {
        foreach(bool extract in new[]{true,false})
        {
            var world=TestShift();world.Rules=new();DistrictJobs.Migrate(world);
            var p=world.Connect("prospector-check",true);p.Wallet=0;
            Expect(!p.ProspectorAvailable,"fresh player qualified for prospector");
            Ok(world,p,new("travel",1));
            Expect(!p.ProspectorAvailable,"prospector unlocked before raid completion");
            world.Disconnect(p);p=world.Connect("prospector-check",true);
            Expect(p.Zone>0 && !p.ProspectorAvailable,"disconnect completed a raid");
            world.Return(p,extract,!extract);
            Expect(p.ProspectorAvailable,"finished raid did not unlock prospector");
            world.Disconnect(p);using var save=new CampaignChecks.TestWorld();save.File.Write(world,false);
            var restored=save.File.Read().Connect("prospector-check",true);
            Expect(restored.ProspectorAvailable,"prospector unlock lost across restart");
        }
    }

    public static void RepeatFreeKit()
    {
        var world=TestShift();world.Rules=new();DistrictJobs.Migrate(world);
        var p=world.Connect("broke",true);p.Wallet=0;
        var seen=new HashSet<int>();
        foreach(bool extract in new[]{true,false,true})
        {
            Ok(world,p,new("travel",1));
            Expect(p.Wallet==0 && p.Zone>0 && p.Trophy==null && LoadoutDraft.Issued(p.Gear) && p.Ammo==p.MaxAmmo,"free departure");
            Expect(Wardrobe.Protection(p)==LoadoutDraft.LoanIntegrity && p.VestItem==null,"issued protection");
            using var state=JsonDocument.Parse(Messages.State(world,p));
            var weapon=state.RootElement.GetProperty("me").GetProperty("gear")[0];
            Expect(weapon.TryGetProperty("wear",out var wear) && wear.GetInt32() is >50 and <100,"issued kit is factory new");
            var items=p.Grid!.Items;
            Expect(p.Kits==1 && p.Grid.Total("bandage")==1 && p.Grid.Total("ammo")==FieldSupply.StartingStock &&
                items.All(i=>i.Issued && Goods.Worth(i)==0 && seen.Add(i.Id)),"duplicate or saleable issue");
            var aid=items.Single(i=>i.Key=="aid");
            No(world,p,new("drop",p.Zone,p.BagRevision,"aid",Stock:new(Item:aid.Id)));
            world.Return(p,extract,!extract);
            Expect(p.Wallet==0 && p.Prepared.Count==0 && p.Stash.Count==0 && p.Trophy==null,"issued loot survived settlement");
            No(world,p,new("loot",0,p.BagRevision,"supply",Stock:new(Item:aid.Id,Box:-1,Slot:Factions.Buyer(aid.Type))));
            No(world,p,new("loot",0,p.BagRevision,"returnGear",Stock:new(Box:-1,Slot:p.ActiveSlot)));
            world.Disconnect(p);
            using var save=new CampaignChecks.TestWorld();save.File.Write(world,false);
            world=save.File.Read();p=world.Connect("broke",true);
        }
    }
}

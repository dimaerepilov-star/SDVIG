using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    public static void SlotRules()
    {
        var temp=Directory.CreateTempSubdirectory("sdvig-settings-");
        try
        {
            var path=Path.Combine(temp.FullName,"world.json");
            var file=new WorldFile(path);var world=TestShift();
            var unique=Guid.NewGuid().ToString("N");
            ExpeditionRules.CheckSlot(world,path,unique,null,"2",true);
            file.Write(world,false);
            var original=File.ReadAllBytes(path);
            void Reject(string? create,string? load)
            {
                try{ExpeditionRules.CheckSlot(world,path,create,load,"0",false);throw new Exception("wrong slot admitted");}
                catch(InvalidDataException){}
                Expect(File.ReadAllBytes(path).SequenceEqual(original),"slot overwritten");
            }
            Reject(unique,null);Reject(null,Guid.NewGuid().ToString("N"));Reject(null,"../unsafe");
            ExpeditionRules.CheckSlot(world,path,null,unique,"0",false);
            world=file.Read();
            var rules=world.Rules!;
            Expect(rules.KeepGear && rules.Difficulty==2,"settings reset");
            Expect(rules.Integrity(80)==20 && Enumerable.Range(0,10000).Count(i=>rules.Roll(16,i))==400 &&
                Enumerable.Range(0,10000).Count(i=>new ExpeditionRules().Roll(16,i))==1600,"quarter rule");
            var p=world.Connect("a");var q=world.Connect("b");var vault=world.Locker!;
            p.Prepared.Add(vault.Create("tape") with {Col=3,Row=1});
            p.VestItem=vault.Create("vest") with {Integrity=80};
            p.Pouch=vault.Create("pouch");
            int vest=p.VestItem.Id;
            var map=RegionLayout.Build(world.NextMap++,Routes.Get(2),76002,rules.Difficulty);
            world.Maps.Add(map.Id,map);
            world.Enter(p,map);
            p.Grid!.Add(vault,"tape",1);p.Grid.Sync(p);
            Expect(p.Grid.Items.Count(i=>i.Key=="tape")==2,"mixed provenance");
            world.Return(p,false,true);
            map=world.Maps[map.Id];
            Expect(map.Generation==1 && map.Targets.All(t=>t.Hp>0),"failed outing did not replenish");
            Expect(p.VestItem?.Id==vest && p.Pouch!=null && p.Prepared.Count==1 && p.Prepared[0].Qty==1 &&
                p.Prepared[0].Col==3 && !p.Prepared[0].Brought,"no loss duplicated loot or cleared the kit");
            Expect(map.Caches!.All(b=>b.Kind!="lost") && p.LastTrip!.LostItems!.Single(i=>i.Key=="tape").Qty==1,"lost and saved mixed");
            world.Enter(p,map);
            world.Enter(q,map); // Keep the raid active while checking persisted loot.
            var t=map.Targets.First(t=>t.Rival!=null);
            for(int i=0;i<100;i++)
            {
                var rival=Target.At(1000+i,"drone",t.X,t.Z,100);
                Salvage.Retire(world,map,rival);
            }
            var prizes=map.Caches!.Where(c=>c.Kind=="pack").SelectMany(c=>c.Items).Where(i=>i.Assembly || i.Key=="vest").ToArray();
            Expect(prizes.Length>1 && prizes.All(i=>i.Integrity is >=4 and <=21),"wrong trophy wear");
            p.Grid!.Add(vault,"cloth",1);p.Grid.Sync(p);
            var place=p.Grid.Items.Single(i=>i.Key=="cloth");
            world.Return(p,true);
            Expect(p.Prepared.Any(i=>i==place) && p.Prepared.Count==2 && vault.Total("cloth")==0,"automatic deposit");
            var request=new Command("loot",Rev:p.BagRevision,Text:"unloadAll",Stock:new(Box:-1));
            Ok(world,p,request);No(world,p,request);
            Expect(p.Stash.Count==2 && q.Stash.Count==0 && p.Prepared.Count==0,"private unload");
            file.Write(world);world=file.Read();p=world.Players["a"];
            Expect(p.VestItem?.Integrity==80 && world.Rules?.KeepGear==true,"reapplied penalty on load");
            Expect(world.Maps[map.Id].Caches!.Where(c=>c.Kind=="pack").SelectMany(c=>c.Items)
                .Where(i=>i.Assembly || i.Key=="vest").Select(i=>i.Integrity).SequenceEqual(prizes.Select(i=>i.Integrity)),"loot rerolled");
        }
        finally{temp.Delete(true);}
    }
}

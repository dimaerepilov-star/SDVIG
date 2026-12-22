using Sdvig;

internal static class BaseStorageChecks
{
    public static void Run()
    {
        var world=new World {Rules=new(),Locker=new(),Balance=1120000};
        var owner=new Player {Id=1,Wallet=5500000};
        var partner=new Player {Id=2};
        var locker=world.Locker;
        void Require(bool ok){if(!ok)throw new Exception("Base storage regression");}
        for(int step=1;step<=10;step++)
        {
            if(step>=3)
            {
                long before=owner.Wallet;
                Require(BaseStorage.Apply(world,owner,new("expandStash",step))!=null && owner.Wallet==before);
                for(int n=0;n<step;n++)locker.Store(locker.Create("metal"));
            }
            Require(BaseStorage.Apply(world,owner,new("expandStash",step))==null);
            Require(BaseStorage.Apply(world,owner,new("expandStash",step))!=null);
        }
        Require(owner.Wallet==0 && !locker.StashLevels.ContainsKey(partner.Id));
        for(int step=1;step<=3;step++)Require(BaseStorage.Apply(world,owner,new("expandWarehouse",step))==null);
        Require(world.Balance==0 && locker.WarehouseLevel==3);
        for(int i=0;i<100;i++)partner.Stash.Add(locker.Create("metal",8));
        var item=locker.Create("metal",8);
        locker.Returns[partner.Id]=[item];
        Require(BaseStorage.Apply(world,owner,new("claimReturn",item.Id))!=null);
        Require(BaseStorage.Apply(world,partner,new("claimReturn",item.Id))!=null && locker.Returns[partner.Id].Count==1);
        partner.Stash.RemoveAt(0);
        Require(BaseStorage.Apply(world,partner,new("claimReturn",item.Id))==null);
        Require(partner.Stash.Count==100 && partner.Stash.Select(i=>(i.Row,i.Col)).Distinct().Count()==100);
        Require(BaseStorage.Apply(world,partner,new("claimReturn",item.Id))!=null);
    }
}

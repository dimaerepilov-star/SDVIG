using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    static void Look(World w,Sector m,int ticks,params Player[] players)
    {
        for(int i=0;i<ticks;i++)
        {
            m.Time+=Simulation.Step;
            Salvage.SearchStep(w,m,players);
        }
    }
    static void InspectAll(World w,Player p,Sector m,Cache box)
    {
        Ok(w,p,new("search",m.Id,Tile:box.Id));
        Look(w,m,Salvage.TicksPerFind*box.Hidden+1,p);
        Expect(box.Hidden==0 && p.SearchBox==0,"unfinished search");
    }
    public static void Discovery()
    {
        var (w,a,b,m,box)=Begin(searched:false);
        var open=new Command("search",m.Id,Tile:box.Id);
        var close=open with {Tile=0};
        var first=box.Items.First();
        int n=box.Items.Count;
        JsonElement View(Player who)=>JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,who,box));
        Expect(View(a).GetProperty("items").GetArrayLength()==0 && View(b).GetProperty("hidden").GetInt32()==n,"revealed early");
        No(w,a,open with {Tile=box.Id+1});
        No(w,a,open with {Id=0});
        No(w,a,Act(w,a,"take",first.Id));
        No(w,a,Act(w,a,"takeAll"));
        Look(w,m,30,a,b);
        Expect(box.Visible==0,"searched without opening");
        Ok(w,a,open);
        Ok(w,b,open);
        Look(w,m,Salvage.TicksPerFind-1,a,b);
        Expect(box.Visible==0 && View(b).GetProperty("searching").GetBoolean(),"double speed");
        Look(w,m,1,a,b);
        Expect(box.Visible==1 && View(a).GetProperty("items")[0].GetProperty("id").GetInt32()==first.Id &&
            View(b).GetProperty("items").GetArrayLength()==1,"not shared");
        Ok(w,a,close);
        Ok(w,b,close);
        Look(w,m,30,a,b);
        Expect(box.Visible==1,"did not pause");
        var old=Act(w,b,"take",first.Id);
        Ok(w,a,Act(w,a,"take",first.Id));
        No(w,b,old);
        Expect(box.Hidden==n-1 && box.Visible==0,"taking disclosed next");
        No(w,a,Act(w,a,"takeAll"));
        Ok(w,a,Act(w,a,"leave",first.Id));
        Expect(box.Hidden==n-1 && box.Visible==1 && box.Items[0].Id==first.Id,"deposited item hidden");
        Ok(w,a,open);
        a.Y+=8;
        Look(w,m,30,a,b);
        a.Y-=8;
        Expect(a.SearchBox==0 && box.Visible==1,"continued through floor");
        Ok(w,b,open);
        w.Disconnect(b);b=w.Connect("team-b",true);
        Look(w,m,30,a,b);
        Expect(b.SearchBox==0 && box.Visible==1,"restarted on reconnect");
        InspectAll(w,b,m,box);
        Ok(w,a,Act(w,a,"takeAll"));
        Expect(box.Visible==0 && box.Hidden==0 && a.Grid!.Total("lamp")==1,"inconsistent after take all");
    }

    public static void Weight()
    {
        var (w,a,_,m,box)=Begin();
        var bag=a.Grid!;
        Expect(CarryLoad.Capacity(4)==14000 && CarryLoad.Capacity(5)==18000 && CarryLoad.Capacity(6)==23000,"pack limits");
        var start=CarryLoad.Of(a);
        double speed=a.Speed;
        Expect(start.Worn==start.Gear+start.Backpack && start.Vest==0 && start.Pouch==0 &&
            start.Gear>0 && start.Backpack>=950 && start.Packed==450*a.Kits && start.Penalty==0,"initial weight");
        bag.Add(w.Locker!,"metal",24);
        bag.Sync(a);
        var load=CarryLoad.Of(a);
        Expect(load.Total==start.Total+24*620 && load.Penalty is >0 and <35 &&
            Math.Abs(a.Speed/speed-(1-load.Penalty*.01))<1e-8,"gradual penalty");
        var info=JsonSerializer.Deserialize<JsonElement>(Salvage.Snapshot(w,a,box));
        Expect(info.GetProperty("load").GetProperty("total").GetInt32()==load.Total &&
            info.GetProperty("bag").EnumerateArray().Sum(x=>x.GetProperty("grams").GetInt32())==load.Packed,"load on wire");
        var metal=bag.Items.First(i=>i.Key=="metal");
        Ok(w,a,Act(w,a,"split",metal.Id,col:3,row:3,quantity:4));
        Expect(CarryLoad.Of(a)==load,"split changed weight");
        Ok(w,a,Act(w,a,"leave",metal.Id));
        Expect(CarryLoad.Of(a).Total==load.Total-4*620 && a.Cargo==20,"deposit weight");
        Ok(w,a,Act(w,a,"take",metal.Id));
        bag.Add(w.Locker!,"metal",48);bag.Sync(a);
        Expect(CarryLoad.Of(a).Penalty==35 && Math.Abs(a.Speed/speed-.65)<1e-8,"cap");
        bag.Consume("metal",a.Cargo);bag.Sync(a);
        Expect(CarryLoad.Of(a)==start && a.Speed==speed,"recovery");
        bag.Add(w.Locker!,"parcel",1);bag.Sync(a);
        No(w,a,Act(w,a,"leave",bag.Items.Single(i=>i.Key=="parcel").Id));
        w.Return(a,false);
        Expect(CarryLoad.Of(a).Packed==0 && a.Speed==speed,"burden after return");
    }
}

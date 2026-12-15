using Sdvig;
using System.Text.Json;

internal static partial class LootChecks
{
    static Command Duty(int trader,int level=0,bool handIn=false)=>new("errand",trader,level,handIn?"complete":"accept");
    static Command Job(int chapter,bool pay=false)=>new("orders",chapter,Text:pay?"claim":"begin");
    static JsonElement Profile(World w,Player p)=>JsonSerializer.Deserialize<JsonElement>(Messages.State(w,p));

    public static void PersonalStock()
    {
        var (w,a,b,m)=AtBase();
        var shelf=w.Locker!;
        var outsider=w.Connect("elsewhere");
        a.Wallet=b.Wallet=outsider.Wallet=100*Rubles.Unit;
        var lot=Production.Offers.Single(l=>l.Code=="pass");
        Expect(Production.Offers.Select(l=>l.Code).Distinct().Count()==Production.Offers.Length,"ambiguous trade codes");
        for(int i=0;i<lot.Limit;i++)Ok(w,a,Order(shelf,lot.Code,true));
        No(w,a,Order(shelf,lot.Code,true));
        Ok(w,b,Order(shelf,lot.Code,true));
        Ok(w,outsider,Order(shelf,lot.Code,true));
        int pos=Array.IndexOf(Production.Offers,lot);
        Expect(Profile(w,a).GetProperty("suppliesLeft")[pos].GetInt32()==0 &&
            Profile(w,b).GetProperty("suppliesLeft")[pos].GetInt32()==lot.Limit-1,"individual allowance leaked");
        Ok(w,b,new("accept",m.Id));
        Ok(w,a,new("accept",m.Id));
        w.Disconnect(a);
        var stale=Order(shelf,lot.Code,true);
        foreach(var l in m.Lines)l.Running=true;
        w.Finish(m);
        Expect(a.Career.Left(lot)==lot.Limit && b.Career.Left(lot)==lot.Limit &&
            outsider.Career.Left(lot)==lot.Limit-1,"restock wrong participants");
        No(w,b,stale);
        Ok(w,b,Order(shelf,lot.Code,true));
        w.Finish(m);
        Expect(b.Career.Left(lot)==lot.Limit-1 && w.Players.Values.SelectMany(p=>p.Stash).Where(i=>i.Key=="pass").Sum(i=>i.Qty)==lot.Limit+3 && shelf.Total("pass")==0,"duplicate contract reset");
        var reset=w.Connect("owner");
        Expect(reset.Career.Left(lot)==lot.Limit,"offline restock missing");
    }

    public static void Barter()
    {
        var (w,a,b,m)=AtBase();
        var shelf=w.Locker!;
        No(w,a,Order(shelf,"swap-vest",true));
        No(w,b,Order(shelf,"lampUnit",true));
        No(w,b,Order(shelf,"swap-unknown",true));
        shelf.Store(shelf.Create("bolts",2));
        No(w,a,Order(shelf,"swap-tape",true));
        a.Stash.Add(shelf.Create("nails",6));
        No(w,a,Order(shelf,"swap-tape",true));
        shelf.Store(shelf.Create("nails",8));
        var request=Order(shelf,"swap-tape",true);
        Ok(w,a,request);
        No(w,b,request);
        Expect(shelf.Total("bolts")==0 && shelf.Total("nails")==3 && shelf.Total("tape")==1 &&
            w.Balance==0 && a.Stash.Single().Qty==6 && b.Career.Spent.Count==0,"barter spent wrong currency");
        shelf.Projects.Add("shelves");
        foreach(var contact in b.Career.Contacts)contact.Trust=2;
        foreach(var lot in Production.Offers)
        {
            int Count()=>lot.Needs==null?b.Stash.Where(i=>i.Key==lot.Key).Sum(i=>i.Qty):shelf.Total(lot.Key);
            int before=Count();
            if(lot.Needs!=null)
            {
                Expect(Production.Price(lot,shelf)==0 && lot.Needs.Select(n=>n.Key).Distinct().Count()==lot.Needs.Length,"double barter fee");
                foreach(var n in lot.Needs)shelf.Store(shelf.Create(n.Key,n.Qty));
                Expect(lot.Needs.Sum(n=>Goods.Worth(new(1,n.Key,n.Qty)))>=Goods.Worth(new(1,lot.Key,lot.Qty)),"barter creates sale value");
            }
            else Expect(Production.Price(lot,shelf)>Goods.Worth(new(1,lot.Key,lot.Qty)),"guaranteed resale profit");
            b.Wallet=50*Rubles.Unit;
            Ok(w,b,Order(shelf,lot.Code,true));
            Expect(Count()==before+lot.Qty && b.Wallet==50*Rubles.Unit-Production.Price(lot,shelf) && b.Career.Left(lot)==lot.Limit-1,"trade mismatch "+lot.Code);
        }
        Ok(w,a,new("deploy",m.Id));
        No(w,a,Order(shelf,"swap-tape",true));
        No(w,a,Duty(0));No(w,a,Job(0));
    }

    public static void PersonalJobs()
    {
        var (w,a,b,m)=AtBase();
        var s=w.Locker!;
        void Supply(string key,int q=1)=>s.Store(s.Create(key,q));
        No(w,a,Duty(-1));No(w,a,Duty(3));No(w,a,Duty(0,1));
        foreach(int t in new[]{0,1,2}){Ok(w,a,Duty(t));No(w,a,Duty(t));No(w,a,Duty(t,0,true));}
        Supply("lamp");Supply("lamp");Supply("wire");Supply("wire");Supply("bolts",4);
        Craft(w,b,Order(s,"lampUnit"));
        Expect(a.Career.Contacts[2].Done==0,"teammate awarded personal job");
        Craft(w,a,Order(s,"lampUnit"));
        Ok(w,a,Duty(2,0,true));No(w,a,Duty(2,0,true));
        Ok(w,a,Duty(2,1));
        Expect(!Profile(w,b).GetProperty("contacts")[2].GetProperty("active").GetBoolean(),"teammate saw private jobs");
        Ok(w,a,new("deploy",m.Id));
        InspectAll(w,a,m,Salvage.Nearby(a,m)!);
        var next=m.Caches!.First(c=>c.Hidden>0 && c.Kind=="case" && c.Risk>0);
        a.X=next.X;a.Y=next.Y;a.Z=next.Z;
        InspectAll(w,a,m,next);
        a.Grid!.Add(s,"metal",5);a.Grid.Sync(a);
        m.Outing!.Unlocked=true;
        a.X=m.Outing.Exit.X;a.Y=m.Outing.Exit.Y;a.Z=m.Outing.Exit.Z;
        Ok(w,a,new("extract",m.Id));
        for(int n=0;n<91;n++)FieldActions.Step(w,m,a);
        Ok(w,a,Duty(2,1,true));No(w,a,Duty(2,2));
        for(int i=0;i<2;i++){Ok(w,a,Duty(i,0,true));Ok(w,a,Duty(i,1));}
        Supply("nails",10);Supply("bolts",3);Supply("tape");
        Craft(w,a,Order(s,"fasteners"));
        Ok(w,a,Duty(0,1,true));
        Supply("pouch");Ok(w,a,Act(w,a,"wear",s.Items.Single(i=>i.Key=="pouch").Id));
        Ok(w,a,Act(w,a,"prepare",s.Items.Single(i=>i.Key=="fasteners").Id));
        Ok(w,a,new("deploy",m.Id));
        Ok(w,a,Act(w,a,"secure",a.Grid!.Items.Single(i=>i.Key=="fasteners").Id));
        w.Return(a,true);
        Ok(w,a,Duty(1,1,true));
        Expect(a.Career.Contacts.All(c=>c.Trust==2 && !c.Active) && b.Career.Contacts.All(c=>c.Trust==0),"contact completion");
    }

    public static void PracticeAndOrders()
    {
        var (w,a,b,m)=AtBase();
        var shelf=w.Locker!;
        No(w,a,Job(1));Ok(w,a,Job(0));No(w,b,Job(0));No(w,b,Job(0,true));
        var order=shelf.Orders;
        Ok(w,a,new("deploy",m.Id));Ok(w,b,new("deploy",m.Id));
        b.X=a.X;b.Z=a.Z;
        var box=Salvage.Nearby(a,m)!;
        Ok(w,a,new("search",m.Id,Tile:box.Id));Ok(w,b,new("search",m.Id,Tile:box.Id));
        int ticks=Salvage.TicksPerFind*box.Hidden;
        Look(w,m,ticks-1,a,b);
        Expect(order.Done==0 && a.Career.Totals[0]==0,"premature credit");
        Look(w,m,3,a,b);
        Expect(order.Done==1 && order.Step==0 && a.Career.Totals[0]==1 && b.Career.Totals[0]==1,"one find two people");
        InspectAll(w,a,m,box);
        Expect(order.Done==1 && a.Career.Totals[0]==1,"credit on reopening");
        var supply=m.Caches!.Where(c=>c.Kind=="case" && c.Hidden>0).Take(3).ToArray();
        foreach(var c in supply.Take(2))
        {
            a.X=c.X;a.Y=c.Y;a.Z=c.Z;
            InspectAll(w,a,m,c);
        }
        Expect(order.Step==1 && order.Done==0 && a.Career.SearchTicks==11 && b.Career.SearchTicks==12,"search rank");
        var final=supply[2];
        a.X=final.X;a.Y=final.Y;a.Z=final.Z;
        Ok(w,a,new("search",m.Id,Tile:final.Id));Look(w,m,10,a);
        Expect(final.Visible==0,"experience instant search");
        Look(w,m,1,a);
        Expect(final.Visible==1,"search speed not applied");
        Ok(w,a,new("search",m.Id,Tile:0));
        var joint=m.Caches!.First(c=>c.Hidden>0 && c.Kind=="case" && c.Id!=final.Id);
        b.X=a.X=joint.X;b.Y=a.Y=joint.Y;b.Z=a.Z=joint.Z;
        Ok(w,b,new("search",m.Id,Tile:joint.Id));Ok(w,a,new("search",m.Id,Tile:joint.Id));
        Look(w,m,10,b,a);Expect(joint.Visible==0,"double speed on shared cache");
        Look(w,m,1,b,a);Expect(joint.Visible==1,"slower first arrival blocked experienced partner");
        Ok(w,a,new("search",m.Id,Tile:0));Ok(w,b,new("search",m.Id,Tile:0));
        var effects=Profile(w,a).GetProperty("effects");
        Expect(Math.Abs(effects.GetProperty("search").GetDouble()-11.0/30)<.0001,"UI practice preview");
        a.Grid!.Add(shelf,"aid",2);a.Grid.Add(shelf,"metal",12);a.Grid.Sync(a);
        for(int i=0;i<3;i++)
        {
            a.Health=25;Ok(w,a,new("heal",m.Id));
            Expect(Math.Abs(a.Action!.Duration-(i<2?1.6:1.4))<.001,"aid duration");
            if(i==2){Ok(w,a,new("cancel",m.Id));break;}
            for(int j=0;j<49;j++)FieldActions.Step(w,m,a);
        }
        Expect(a.Career.Totals[2]==2,"cancellation counted");
        w.Return(a,true);
        Expect(a.Career.Totals[1]==12 && CarryLoad.Of(a).Limit==18500 && CarryLoad.Of(b).Limit==18000,"personal weight allowance");
        b.Grid!.Add(shelf,"metal",15);b.Grid.Sync(b);w.Return(b,false,true);
        Expect(b.Career.Totals[1]==0,"lost freight counted");
        effects=Profile(w,a).GetProperty("effects");
        Expect(effects.GetProperty("capacityBonus").GetInt32()==500 && Math.Abs(effects.GetProperty("heal").GetDouble()-1.4)<.001,
            "reported carrying and heal effects");
        shelf.Store(shelf.Create("lamp"));shelf.Store(shelf.Create("wire"));shelf.Store(shelf.Create("bolts",2));
        Craft(w,b,Order(shelf,"lampUnit"));
        Expect(order.Step==2 && order.Last==b.Name,"shared production");
        foreach(var line in m.Lines)line.Running=true;
        w.Finish(m);w.Finish(m);
        long before=w.Balance;
        Ok(w,a,Job(0,true));No(w,b,Job(0,true));
        Expect(order.Chapter==1 && order.Step==-1 && w.Balance==before+12*Rubles.Unit,"double or premature payout");
        Ok(w,b,Job(1));
        var run=w.Maps.Values.Single(x=>x.Goal=="sorting" && !x.Complete);
        Ok(w,a,new("deploy",run.Id));
        a.Grid!.Add(shelf,"metal",8);a.Grid.Sync(a);w.Return(a,true);
        Expect(order.Step==1,"haul not shared");
        Ok(w,b,new("deploy",run.Id));
        b.Grid!.Add(shelf,"parcel",1);b.Grid.Sync(b);w.Return(b,true);
        Expect(order.Step==2,"shipment not shared");
        shelf.Projects.Add("lift");
        Ok(w,a,new("deploy",run.Id));
        a.X=Outing.Lift.X;a.Z=Outing.Lift.Z;a.Y=Outing.Lift.Y;
        Ok(w,a,new("extract",run.Id));
        for(int j=0;j<46;j++)FieldActions.Step(w,run,a);
        before=w.Balance;
        Ok(w,b,Job(1,true));No(w,a,Job(1,true));No(w,a,Job(3));
        Expect(w.Balance==before+18*Rubles.Unit && order.Chapter==2,"second payout");
        Ok(w,a,Job(2));No(w,b,Job(2));No(w,b,Job(2,true));
        Expect(order.Step==0 && order.Chapter==2,"third order available once");
    }

    public static void CareerSave()
    {
        var (w,a,b,m)=AtBase();
        a.Wallet=30*Rubles.Unit;
        Ok(w,a,Duty(1));Ok(w,b,Job(0));Ok(w,a,Order(w.Locker!,"pass",true));
        Ok(w,a,new("deploy",m.Id));InspectAll(w,a,m,Salvage.Nearby(a,m)!);
        var temp=Directory.CreateTempSubdirectory("sdvig-career-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"save.json"));file.Write(w);
            var after=file.Read();Yard17.Attach(after,Yard17.East);
            var owner=after.Connect("owner");
            Expect(owner.Career.Contacts[1] is {Active:true,Done:1} && owner.Career.Spent["pass"]==1 &&
                owner.Career.Totals[0]==1 && after.Locker!.Orders is {Step:0,Done:1} && after.Players["carrier"].Career.Spent.Count==0,"career not restored");
            void Corrupt(Action<World> mutate)
            {
                file.Write(w);var bad=file.Read();mutate(bad);file.Write(bad);
                try{file.Read();throw new Exception("bad career accepted");}catch(InvalidDataException){}
            }
            Corrupt(s=>s.Players["owner"].Career.Spent["pass"]=99);
            Corrupt(s=>s.Players["owner"].Career.Spent["fake"]=1);
            Corrupt(s=>s.Players["owner"].Career.Contacts[0].Trust=5);
            Corrupt(s=>s.Players["owner"].Career.Totals[2]=-1);
            Corrupt(s=>s.Locker!.Orders.Step=10);
        }
        finally{temp.Delete(true);}
    }
}

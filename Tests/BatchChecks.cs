using Sdvig;

internal static partial class LootChecks
{
    static void Craft(World w,Player p,Command cmd)
    {
        Ok(w,p,cmd);
        if(p.Making is not {} work)throw new Exception("missing batch");
        for(int i=0;i<151 && p.Making!=null;i++)Simulation.Tick(w);
        Expect(p.Making==null && w.ShiftTicks==work.Due,"batch timing");
        Salvage.CheckWorld(w);
    }

    public static void Batches()
    {
        var w=TestShift();
        var a=w.Connect("a");var b=w.Connect("b");
        var store=w.Locker!;
        Command Make(int n)=>new("loot",Text:"make",Stock:new(Ver:store.Revision,Quantity:n,Code:"pouch"));
        store.Store(store.Create("cloth",5));store.Store(store.Create("tape",3));store.Store(store.Create("tape",2));
        No(w,a,Make(-1));No(w,a,Make(int.MaxValue));No(w,a,Make(6));
        var request=Make(4);
        Ok(w,a,request);No(w,b,request);
        No(w,a,Make(1));Ok(w,b,Make(1));
        Expect(store.Total("cloth")==0 && store.Total("tape")==0 && store.Total("pouch")==0,"lost or pre-paid outputs");
        Expect(a.Making?.Due==90 && b.Making?.Due==90,"batch duration depends on size");
        w.Disconnect(a);
        for(int i=0;i<45;i++)Simulation.Tick(w);
        var temp=Directory.CreateTempSubdirectory("sdvig-production-");
        try
        {
            var file=new WorldFile(Path.Combine(temp.FullName,"test.json"));
            file.Write(w);w=file.Read();b=w.Connect("b");store=w.Locker!;
            for(int i=0;i<44;i++)Simulation.Tick(w);
            Expect(store.Total("pouch")==0,"finished too soon");
            Simulation.Tick(w);
            Expect(store.Total("pouch")==5 && w.Players.Values.All(p=>p.Making==null),"offline completion");
            file.Write(w);w=file.Read();a=w.Connect("a");
            for(int i=0;i<121;i++)Simulation.Tick(w);
            Expect(w.Locker!.Total("pouch")==5,"duplicated after rejoin");
            a.Making=new Batch("pouch",500,w.ShiftTicks+1);file.Write(w);
            try{file.Read();throw new Exception("invalid job restored");}catch(InvalidDataException){}
        }
        finally{temp.Delete(true);}
    }
}

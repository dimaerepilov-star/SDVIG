using Sdvig;
using System.Text.Json;

internal static class CampaignChecks
{
    static void Check(bool value,string why) { if (!value) throw new Exception(why); }

    // Export display coordinates from the authoritative game catalog, without a world or profile.
    public static void Art(string output)
    {
        var combinations=from a in Armory.Items.Where(v=>v.Slot==0)
            from b in Armory.Items.Where(v=>v.Slot==1)
            from c in Armory.Items.Where(v=>v.Slot==2)
            from d in Armory.Items.Where(v=>v.Slot==5).Select(v=>v.Key).Append("")
            let keys=new[]{a.Key,b.Key,c.Key,"standard",d,"sand"}.Where(s=>s!="").ToArray()
            select new {id=string.Join("/",a.Key,b.Key,c.Key,d),model=Armory.Describe(Armory.FromKeys(keys)).Model};
        var manifest=new {items=Armory.Items, modules=Workshop.Catalog, combinations};
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllBytes(output,Messages.Pack(manifest));
    }

    public static void RoundTrip()
    {
        foreach(int seed in new[]{17002,17005})
        {
            using var test=new TestWorld();
            var file=test.File;
            var w=file.Read();
            var browser=w.Connect("web");
            var accepted=w.Maps.Values.Single(m=>m.Goal=="sorting");
            Commands.Apply(w,browser,new("accept",accepted.Id));
            w.Disconnect(browser);
            file.Write(w);
            w=file.Read();
            Yard17.Attach(w,seed);
            browser=w.Connect("web");
            var a=w.Connect("a",true);
            var b=w.Connect("b",true);
            var home=w.Maps[Yard17.HomeId];
            Check(browser.Zone==0 && browser.Accepted.Contains(accepted.Id) && a.Zone==home.Id && b.Zone==home.Id,"arrival");
            Check(a.Vest!=b.Vest && Yard17.Station(home,a)==0,"arrival landmark");
            Check(Commands.Apply(w,b,new("base"))==null && b.Zone==0,"base door");
            Check(Commands.Apply(w,b,new("deploy",accepted.Id))==null,"deploy");
            Simulation.Tick(w);
            using var frame=JsonDocument.Parse(Messages.Frame(w,home));
            Check(frame.RootElement.GetProperty("players").GetArrayLength()==1,"other zones leaked into yard");
            Check(Commands.Apply(w,b,new("home"))!=null && b.Zone==accepted.Id,"no exit bypass");
            Check(Commands.Apply(w,a,new("accept",accepted.Id))!=null,"contract outside base");
            var order=w.Home!.Order!;
            for(int id=1;id<=3;id++)
            {
                var line=order.lines[id-1];
                for(int j=0;!line.Ready && j<60;j++)
                {
                    var hint=ConveyorGrid.Hint(line.inlet,line.cells);
                    Check(Commands.Apply(w,a,new("lineTurn",1,line.revisions[hint.Tile],Line:id,Tile:hint.Tile))==null,"turn");
                }
                var s=YardStation.At(id,seed==Yard17.West);
                a.X=home.StartX+s.X+(s.Sideways?1.3*(seed==Yard17.West?-1:1):0);
                a.Z=home.StartZ-s.Z+(s.Sideways?0:1.3);
                Check(Commands.Apply(w,a,new("base"))!=null,"remote base");
                Check(Commands.Apply(w,a,new("lineStart",1,Line:id))==null,"start");
                a.X=home.StartX; a.Z=home.StartZ;
            }
            Check(w.Balance==0 && a.Wallet==12*Rubles.Unit && b.Wallet==0 && a.Outfit!.Credits==1 && b.Outfit!.Credits==1,"reward credited once");
            Check(Commands.Apply(w,a,new("newOrder",1))==null && b.Outfit!.JoinedOrder==1,"new shift on site only");
            w.Balance+=15*Rubles.Unit;
            Check(Commands.Apply(w,browser,new("upgrade"))==null && w.Balance==0 && w.BaseLevel==1,"shared materials");
            Check(Commands.Apply(w,a,new("base"))==null && Commands.Apply(w,a,new("range"))==null && a.Zone==-1,"range");
            Check(Commands.Apply(w,a,new("return"))==null && Commands.Apply(w,a,new("home"))==null,"return");
            file.Write(w);
            w=file.Read();
            var joined=w.Connect("b",true);
            var host=w.Connect("a",true);
            Check(joined.Zone==accepted.Id && joined.Id==b.Id && host.Zone==home.Id && host.Id==a.Id,"identity after restart");
            Check(w.Home!.Order!.number==2 && w.BaseLevel==1 && host.Outfit!.Credits==1,"world restored");
            w.Maps[17]=Sector.Generate(17,"sorting",18802);
            Check(!w.InYard(17),"real contract 17 must remain a contract");
        }
    }

    internal sealed class TestWorld : IDisposable
    {
        readonly DirectoryInfo folder=Directory.CreateTempSubdirectory("sdvig-unity-");
        public string SavePath => Path.Combine(folder.FullName,"test.json");
        public WorldFile File => new(SavePath);
        public void Dispose()=>folder.Delete(true);
    }
}

using Sdvig;
using System.Diagnostics;
using System.Text.Json;

static partial class Online
{
    // An actual pre-beta slot with a 30-cell bag, left inside a sector.
    static async Task NamedUpgrade(string previous,int port)
    {
        using var temp=new CampaignChecks.TestWorld();
        string path=temp.SavePath,copy=path+".copy",token;
        string id=Guid.NewGuid().ToString("N");
        static Task<JsonElement> Pack(Peer who,int width,int zone)=>who.Next(p=>
            p.GetProperty("type").GetString()=="stock" && p.GetProperty("zone").GetInt32()==zone &&
            p.GetProperty("width").GetInt32()==width);
        int lamp;
        using(var old=Start(port,path,previous,false,"--campaign","--home-layout","17002","--create-slot",id,"--difficulty","2","--keep-gear"))
        {
            try
            {
                using(var a=await new Peer().Join(port,"",true))
                {
                    token=a.Token;
                    await a.Send(new{type="base"});
                    var bag=await Pack(a,5,0);
                    await a.Send(new{type="loot",id=0,rev=bag.GetProperty("rev").GetInt32(),text="width",
                        stock=new{box=-1,quantity=6,ver=bag.GetProperty("ver").GetInt32()}});
                    await Pack(a,6,0);
                    await a.Send(new{type="deploy",id=3});
                    var at=await a.Next(packet=>packet.GetProperty("type").GetString()=="stock" &&
                        packet.GetProperty("zone").GetInt32()==3 && packet.GetProperty("width").GetInt32()==6 &&
                        packet.GetProperty("items").EnumerateArray().Any(i=>i.GetProperty("key").GetString()=="lamp"));
                    lamp=at.GetProperty("items").EnumerateArray().Single(i=>i.GetProperty("key").GetString()=="lamp").GetProperty("id").GetInt32();
                    await a.Send(new{type="loot",id=3,rev=at.GetProperty("rev").GetInt32(),text="take",
                        stock=new{item=lamp,box=at.GetProperty("box").GetInt32(),ver=at.GetProperty("ver").GetInt32()}});
                    await a.Next(p=>p.GetProperty("type").GetString()=="stock" &&
                        p.GetProperty("bag").EnumerateArray().Any(i=>i.GetProperty("id").GetInt32()==lamp));
                }
                await Task.Delay(1400);
            }
            finally{await Stop(old,path);}
        }
        var original=File.ReadAllBytes(path);
        File.Copy(path,copy);
        var file=new WorldFile(copy);
        var w=file.Read();
        var p=w.Players[token];
        if(!original.SequenceEqual(File.ReadAllBytes(copy+".v13.bak")) || w.WorldId.ToString("N")!=id ||
            w.Rules is not {Difficulty:2,KeepGear:true} || p.Grid?.Width!=6 || p.BagItem?.Key!="bag30" ||
            p.Grid.Items.Count(i=>i.Id==lamp)!=1 || p.Trophy==null)
            throw new Exception("lost gear or changed world during alpha upgrade");
        file.Write(w);
        using var current=Start(port,copy,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,
            "--campaign","--home-layout","17002","--resume-slot",id);
        try
        {
            using var resumed=await new Peer().Join(port,token,true,true);
            var resumedPack=await Pack(resumed,6,3);
            if(resumed.Token!=token || resumedPack.GetProperty("ruck").GetProperty("id").GetInt32()!=p.BagItem.Id ||
                resumedPack.GetProperty("tool").GetProperty("id").GetInt32()!=p.Trophy.Id ||
                !resumedPack.GetProperty("bag").EnumerateArray().Any(i=>i.GetProperty("id").GetInt32()==lamp))
                throw new Exception("lost or duplicated identity on reload");
            Console.WriteLine("PASS  Released 1.1 named world to beta, original backup, 30 cells, item, profile, difficulty and reuse");
        }
        finally{await Stop(current,copy);}
    }

    // Create a save with one delivery and one unfinished outing using a previous release.
    static async Task InventoryUpgrade(string previous,int port,string release="0.7")
    {
        bool copyFile=release!="0.7";
        var temp=Directory.CreateTempSubdirectory("sdvig-inventory-");
        try
        {
            string server=Environment.GetEnvironmentVariable("SDVIG_CURRENT")??Path.Combine(AppContext.BaseDirectory,"Sdvig.exe");
            foreach(string home in new[]{"17002","17005"})
            {
                string path=Path.Combine(temp.FullName,home+".json"),copy=path+".copy";
                string token;
                int lamp,wire;
                async Task<JsonElement> Stock(Peer who,int zone,Func<JsonElement,bool> predicate)=>
                    await who.Next(p=>p.GetProperty("type").GetString()=="stock" && p.GetProperty("zone").GetInt32()==zone && predicate(p));
                static bool Owns(JsonElement p,string where,int id)=>p.GetProperty(where).EnumerateArray().Any(a=>a.GetProperty("id").GetInt32()==id);
                async Task<int> Pick(Peer who,string kind)
                {
                    await who.Send(new{type="deploy",id=3});
                    var at=await Stock(who,3,p=>p.GetProperty("box").GetInt32()!=0 &&
                        p.GetProperty("items").EnumerateArray().Any(i=>i.GetProperty("key").GetString()==kind));
                    int id=at.GetProperty("items").EnumerateArray().Single(i=>i.GetProperty("key").GetString()==kind).GetProperty("id").GetInt32();
                    await who.Send(new{type="loot",id=3,rev=at.GetProperty("rev").GetInt32(),text="take",
                        stock=new{item=id,box=at.GetProperty("box").GetInt32(),ver=at.GetProperty("ver").GetInt32()}});
                    await Stock(who,3,p=>Owns(p,"bag",id));
                    return id;
                }
                using(var old=Start(port,path,previous,false,"--campaign","--home-layout",home))
                {
                    try
                    {
                        using(var member=await new Peer().Join(port,"",true))
                        {
                            token=member.Token;
                            await member.Send(new{type="base"});
                            await Stock(member,0,_=>true);
                            lamp=await Pick(member,"lamp");
                            await member.Send(new{type="extract",id=3});
                            await Stock(member,0,p=>Owns(p,"items",lamp));
                            wire=await Pick(member,"wire");
                        }
                        await Task.Delay(1300);
                    }
                    finally{await Stop(old,path);}
                }
                var original=File.ReadAllBytes(path);
                if(copyFile)File.Copy(path,copy);
                else await Import();
                async Task Import()
                {
                    var info=new ProcessStartInfo(server)
                    {
                        UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
                        ArgumentList={"--campaign","--home-layout",home,"--import-world",path,"--world",copy}
                    };
                    for(int i=0;i<2;i++)
                    {
                        using var command=Process.Start(info)!;
                        await command.WaitForExitAsync();
                        if(command.ExitCode!=i)throw new Exception("0.7 import or overwrite guard failed: "+await command.StandardError.ReadToEndAsync());
                    }
                }
                var migrated=new WorldFile(copy).Read();
                var backup=copy+(release switch {"1.0"=>".v11.bak","0.9.1"=>".v10.bak","0.9"=>".v9.bak",_=>".v8.bak"});
                if(migrated.Version!=World.CurrentVersion || copyFile && !File.ReadAllBytes(backup).SequenceEqual(original) || migrated.Locker!.Items.Single().Id!=lamp ||
                    migrated.Players.Values.Single().Grid!.Items.All(i=>i.Id!=wire) || migrated.Maps[3].Caches!.Any(c=>c.Kind=="cabinet")!=copyFile ||
                    !migrated.Maps[2].Blocks.Any(b=>b.Prop=="cabinet"))throw new Exception("stock or level mismatch");
                var oldBox=Salvage.Nearby(migrated.Players.Values.Single(),migrated.Maps[3])!;
                if(oldBox.Items.Count!=3 || release is not ("0.8.2" or "0.9" or "0.9.1" or "1.0") && oldBox.Discovered!=0)throw new Exception("bad initial visibility");
                using(var current=Start(port,copy,server,false,"--campaign","--home-layout",home))
                {
                    try
                    {
                        using var member=await new Peer().Join(port,token,true,search:true);
                        var pack=await Stock(member,3,p=>Owns(p,"bag",wire));
                        int box=pack.GetProperty("box").GetInt32();
                        if(box<=0 || pack.GetProperty("hidden").GetInt32()!=oldBox.Hidden || pack.GetProperty("items").GetArrayLength()!=oldBox.Visible ||
                            pack.GetProperty("load").GetProperty("packed").GetInt32()<1250)throw new Exception("missing weight or cache on old save");
                        if(oldBox.Hidden>0)
                        {
                            await member.Send(new{type="search",id=3,tile=box});
                            pack=await Stock(member,3,p=>p.GetProperty("hidden").GetInt32()==0);
                        }
                        if(pack.GetProperty("items").GetArrayLength()!=3)throw new Exception("search after upgrade");
                        if(member.Token!=token || Owns(pack,"items",lamp) || Owns(pack,"items",wire))throw new Exception("restored duplicate");
                        await member.Send(new{type="extract",id=3});
                        await Stock(member,0,p=>Owns(p,"items",lamp) && Owns(p,"items",wire) && p.GetProperty("items").GetArrayLength()==2);
                    }
                    finally{await Stop(current,copy);}
                }
                if(!original.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("original was modified");
                Console.WriteLine($"PASS  Released {release} to {Sdvig.Yard.ShiftAddress.Version}: yard {home}, resumed search, shelf and no duplicate loot");
            }
        }
        finally{temp.Delete(true);}
    }

    // Use real release executables and disposable worlds, including the 0.6 browser mode.
    static async Task CampaignUpgrade(string previous,int port)
    {
        string server=Environment.GetEnvironmentVariable("SDVIG_CURRENT")??Path.Combine(AppContext.BaseDirectory,"Sdvig.exe");
        var temp=Directory.CreateTempSubdirectory("sdvig-import-");
        try
        {
            foreach(int seed in new[]{Yard17.East,Yard17.West,0})
            {
                bool yard=seed!=0;
                string home=(yard?seed:Yard17.East).ToString();
                string path=Path.Combine(temp.FullName,seed+".json");
                string copy=Path.Combine(temp.FullName,seed+"-copy.json");
                string token;
                string name="Смена "+seed;
                using(var old=Start(port,path,previous,yard,yard?["--yard-layout",home]:[]))
                {
                    try
                    {
                        using(var member=await new Peer().Join(port))
                        {
                            token=member.Token;
                            await member.Send(new{type="rename",text=name});
                            await member.State(s=>s.GetProperty("me").GetProperty("name").GetString()==name);
                            if(!yard)
                            {
                                await member.Send(new{type="deploy",id=3});
                                await member.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==3);
                            }
                        }
                        await Task.Delay(1300);
                    }
                    finally{await Stop(old,path);}
                }
                var original=File.ReadAllBytes(path);
                var info=new ProcessStartInfo(server)
                {
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
                    ArgumentList={"--campaign","--home-layout",home,"--import-world",path,"--world",copy}
                };
                for(int i=0;i<2;i++)
                {
                    using var command=Process.Start(info)!;
                    await command.WaitForExitAsync();
                    if(command.ExitCode!=i)throw new Exception("0.6 import or overwrite guard failed: "+await command.StandardError.ReadToEndAsync());
                }
                using(var current=Start(port,copy,server,false,"--campaign","--home-layout",home))
                {
                    try
                    {
                        using var member=await new Peer().Join(port,token,true);
                        var state=await member.State(_=>true);
                        var me=state.GetProperty("me");
                        if(member.Token!=token || me.GetProperty("name").GetString()!=name ||
                            me.GetProperty("zone").GetInt32()!=(yard?Yard17.HomeId:3))
                            throw new Exception("profile not restored");
                        if(yard)
                        {
                            await member.Send(new{type="base"});
                            await member.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0 && s.GetProperty("missions").GetArrayLength()==3);
                        }
                        var stock=await member.Next(s=>s.GetProperty("type").GetString()=="stock");
                        if(!yard && stock.GetProperty("bag").GetArrayLength()==0)throw new Exception("missing imported inventory");
                    }
                    finally{await Stop(current,copy);}
                }
                if(!original.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("original was modified");
                Console.WriteLine("PASS  Released 0.6 to 1.0-alpha: "+(yard?"yard "+home:"browser outing")+", profile and save");
            }
        }
        finally{temp.Delete(true);}
    }
}

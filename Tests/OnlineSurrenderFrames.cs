using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task SurrenderFrames()
    {
        var (world,map,first)=DeliveryChecks.Region(3);
        var second=world.Connect("observer",true);
        world.Enter(second,map);
        var targets=map.Targets.Where(t=>t.Rival is {Team:>0} && t.Chief==null).Take(2).ToArray();
        foreach(var t in targets)
        {
            t.Hp=t.MaxHp/3;
            t.Rival!.Memory=2;
            t.Rival.Morale=.1;
        }
        // Preview a new surrender alongside an NPC previously spared by the first player.
        targets[1].Rival!.Surrendered=true;
        targets[1].Rival!.SparedBy=first.Id;
        targets[1].Rival!.Ammo=0;
        DistrictJobs.Migrate(world);
        world.Routes.Add(3);
        var path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-mercy-").FullName,"world.json");
        new WorldFile(path).Write(world,false);
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var server=Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign","--room-loopback");
        try
        {
            using var a=await new Peer().Join(port,"a",true,true);
            await a.Send(new{type="input",input=new{forward=.1}});
            using var b=await new Peer().Join(port,"observer",true,true,compact:true);
            foreach(var peer in new[]{a,b})
            {
                var frame=await peer.Next(f=>f.GetProperty("type").GetString()=="frame" &&
                    f.GetProperty("id").GetInt32()==map.Id && f.GetProperty("players").GetArrayLength()==2 &&
                    f.GetProperty("targets").EnumerateArray().Any(x=>x.GetProperty("id").GetInt32()==targets[1].Id &&
                        x.GetProperty("rival").GetProperty("mode").GetString()=="spared"));
                for(int i=0;i<targets.Length;i++)
                {
                    var t=frame.GetProperty("targets").EnumerateArray().Single(x=>x.GetProperty("id").GetInt32()==targets[i].Id);
                    var pose=t.GetProperty("rival");
                    if(!pose.GetProperty("surrendered").GetBoolean() ||
                        pose.GetProperty("mode").GetString()!=(i==0?"surrender":"spared") ||
                        t.GetProperty("charge").GetDouble()!=0 || pose.GetProperty("shots").GetInt32()!=0)
                        throw new Exception("Unexpected disarmed pose on "+peer.Token);
                }
            }
        }
        finally {await Stop(server,path);}
    }
}

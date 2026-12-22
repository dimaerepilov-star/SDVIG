using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Sdvig;

static partial class Online
{
    public static async Task NetworkStatistics(string artifact)
    {
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        string path=Path.Combine(Directory.CreateTempSubdirectory("sdvig-net-").FullName,"world.json");
        using var host=Start(port,path,Environment.GetEnvironmentVariable("SDVIG_CURRENT"),false,"--campaign","--room-loopback");
        static async Task<(JsonElement traffic,double ms,int bytes)> Probe(Peer peer,int id,int online)
        {
            var ping=new{type="ping",id,text="network"};
            var timer=Stopwatch.StartNew();
            await peer.Send(ping);
            var pong=await peer.Next(p=>p.GetProperty("type").GetString()=="pong");
            timer.Stop();
            if(pong.GetProperty("id").GetInt32()!=id || pong.GetProperty("online").GetInt32()!=online)
                throw new Exception("Unexpected heartbeat or roster");
            return (pong.GetProperty("traffic"),timer.Elapsed.TotalMilliseconds,Messages.Pack(ping).Length);
        }
        var phases=new List<object>();
        async Task<long> Sample(Peer peer,string label,int start,bool combat=false)
        {
            static async Task<int[]> Shots(Peer peer)
            {
                var frame=await peer.Next(p=>p.GetProperty("type").GetString()=="frame" &&
                    p.GetProperty("id").GetInt32()==2 && p.GetProperty("players").GetArrayLength()==2);
                if(!frame.GetProperty("targets").EnumerateArray().Any(t=>t.GetProperty("hp").GetDouble()>0))
                    throw new Exception("Sector has no live targets");
                return frame.GetProperty("players").EnumerateArray().OrderBy(p=>p.GetProperty("id").GetInt32())
                    .Select(p=>p.GetProperty("shots").GetInt32()).ToArray();
            }
            int[] before=combat?await Shots(peer):[];
            var first=await Probe(peer,start,2);
            var window=Stopwatch.StartNew();
            var last=first;
            var rtt=new List<double>();
            int bytes=0;
            for(int i=1;i<=24;i++){
                if(combat){
                    var control=new{type="input",input=new{zone=2,seq=i,fire=i%2==1}};
                    await peer.Send(control);
                    bytes+=Messages.Pack(control).Length;
                }
                await Task.Delay(100);
                last=await Probe(peer,start+i,2);
                rtt.Add(last.ms);
                bytes+=last.bytes;
            }
            window.Stop();
            long Delta(string k)=>last.traffic.GetProperty(k).GetInt64()-first.traffic.GetProperty(k).GetInt64();
            int expected=combat?48:24;
            var after=combat?await Shots(peer):[];
            if(combat && !after.Zip(before).All(pair=>pair.First>pair.Second))throw new Exception("Missing server-confirmed shots");
            if(Delta("receivedMessages")!=expected || Delta("receivedBytes")!=bytes || Delta("sentMessages")<24 || Delta("sentBytes")<=0)
                throw new Exception("Traffic counters disagree with transmitted probes");
            var sorted=rtt.Order().ToArray();
            lock(phases)phases.Add(new{label,seconds=window.Elapsed.TotalSeconds,initial=first.traffic,final=last.traffic,
                shotsBefore=before,shotsAfter=after,inboundBytes=bytes,inboundMessages=expected,outboundBytes=Delta("sentBytes"),outboundMessages=Delta("sentMessages"),
                rttMedianMs=(sorted[11]+sorted[12])/2,rttP95Ms=sorted[22],rttMs=rtt});
            return first.traffic.GetProperty("receivedMessages").GetInt64();
        }
        try
        {
            using var owner=await new Peer().Join(port,"",true,true);
            string token;
            int profile;
            using(var guest=await new Peer().Join(port,"",true,true)){
                token=guest.Token;
                profile=(await guest.State(_=>true)).GetProperty("me").GetProperty("id").GetInt32();
                await Task.WhenAll(Sample(owner,"owner-before",0),Sample(guest,"guest-before",100));
            }
            // Observe removal before reusing the profile.
            bool alone=false;
            for(int i=0;i<40 && !alone;i++){
                await owner.Send(new{type="ping",id=200+i});
                var pong=await owner.Next(p=>p.GetProperty("type").GetString()=="pong");
                alone=pong.GetProperty("online").GetInt32()==1;
                if(!alone)await Task.Delay(50);
            }
            if(!alone)throw new Exception("Guest did not disconnect");
            using var back=await new Peer().Join(port,token,true,true);
            if(back.Token!=token || (await back.State(_=>true)).GetProperty("me").GetProperty("id").GetInt32()!=profile)
                throw new Exception("Reconnect changed profile");
            var counts=await Task.WhenAll(Sample(owner,"owner-after",300),Sample(back,"guest-after",400));
            if(counts[0]<26 || counts[1]!=1)throw new Exception("Unexpected connection counter lifetime");
            foreach(var peer in new[]{owner,back}){
                await peer.Send(new{type="base"});
                await peer.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==0);
                await peer.Send(new{type="deploy",id=2});
                await peer.State(s=>s.GetProperty("me").GetProperty("zone").GetInt32()==2);
            }
            await Task.WhenAll(Sample(owner,"owner-combat",500,true),Sample(back,"guest-combat",600,true));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(artifact))!);
            await File.WriteAllTextAsync(artifact,JsonSerializer.Serialize(new{utc=DateTimeOffset.UtcNow,
                transport="loopback WebSocket, JSON payload bytes, hub and existing campaign sector 2",samplesPerWindow=24,phases},new JsonSerializerOptions{WriteIndented=true}));
        }
        finally{await Stop(host,path);}
    }
}

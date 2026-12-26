using System.Text.Json;
using Sdvig;

public static class UI06CommsTests
{
    public static void Run()
    {
        void Check(bool ok,string title)
        {
            if(!ok)throw new InvalidOperationException(title);
            Console.WriteLine("PASS UI06 "+title);
        }
        var w=new World{Rules=new()};
        var a=new Player{Id=1,Name="А",Zone=1,X=2,Z=2,Radio06=2};
        var b=new Player{Id=2,Name="Б",Zone=1,X=4,Z=2,Yaw=-Math.PI/2,Radio06=2};
        var c=new Player{Id=3,Name="В",Zone=2,Radio06=2};
        c.Atlas06.Left=true;
        w.Players["a"]=a;w.Players["b"]=b;w.Players["c"]=c;
        w.Online.UnionWith([1,2,3]);
        var map=w.Maps[1]=new Sector{Id=1,Region=1};
        w.Maps[2]=new Sector{Id=2,Region=2};
        var npc=Target.At(1,"drone",13,2,100);
        map.Targets.Add(npc);
        var results=new Dictionary<int,JsonElement>();
        string? Send(Command cmd)
        {
            results.Clear();
            // Use the same clock as the server limiter. Windows timers may wake
            // before Environment.TickCount64 advances by the requested interval.
            long until=Environment.TickCount64+(cmd.Type=="voice06"?16:110);
            while(Environment.TickCount64<until)Thread.Sleep(4);
            return UI06Comms.Route(w,a,cmd,(q,data)=>results[q.Id]=JsonSerializer.Deserialize<JsonElement>(data));
        }
        bool To(int id)=>results.ContainsKey(id);
        var raw=new byte[1280];raw[1]=45;
        var voice=new Command("voice06",Text:Convert.ToBase64String(raw),Line:0);
        var radio=voice with {Take=true};
        Check(Send(voice)==null && To(2) && !To(3) && results[2].GetProperty("pan").GetDouble()<.001 &&
            npc.Rival!.Memory==0,"whisper range, NPC outside");
        b.Yaw=0;
        double previous=0;
        for(int i=0;i<3;i++)
        {
            Send(voice with {Line=i});
            double gain=results[2].GetProperty("gain").GetDouble();
            Check(gain>previous && results[2].GetProperty("pan").GetDouble()<-.99,"left, increasing gain "+i);
            previous=gain;
        }
        Check(npc.Rival!.Memory>0 && npc.Rival.LastX==2,"NPC heard position");
        a.X=6;Send(voice with {Line=2});
        Check(npc.Rival.LastX==6 && results[2].GetProperty("pan").GetDouble()>.99,"moving source and NPC cue");
        a.X=2;b.Yaw=-Math.PI/2;
        Send(new("quick06",4));Check(To(2),"visible gesture");
        map.Blocks.Add(new(3,2,.2,4,3));
        Send(new("quick06",4));Check(!To(2),"hidden gesture");
        Send(voice with {Line=2});
        Check(To(2) && results[2].GetProperty("wall").GetBoolean() && results[2].GetProperty("gain").GetDouble()<previous*.3,"obstruction");
        map.Blocks.Clear();
        b.X=50;Send(voice with {Line=2});Check(!To(2),"out of range");
        b.X=4;
        Send(new("chat06",0,Text:"местный"));Check(To(2) && !To(3),"local chat");
        b.Zone=2;Send(new("chat06",1,Text:"группа"));Check(To(2) && !To(3),"group chat");
        Send(new("chat06",2,Text:"сервер"));Check(To(2) && To(3),"server chat");
        Send(radio);Check(To(2) && !To(3),"radio relay and membership");
        foreach(var field in new[]{"channel","frequency","network","receive","charge","model","relay","offline"})
        {
            switch(field)
            {
                case "channel":b.Channel06++;break;
                case "frequency":b.Frequency06++;break;
                case "network":b.Network06++;break;
                case "receive":b.Receive06=false;break;
                case "charge":b.Charge06=0;break;
                case "model":b.Radio06=1;break;
                case "relay":w.Maps[2].Region=3;break;
                case "offline":w.Online.Remove(2);break;
            }
            Send(radio);Check(!To(2),"deny "+field);
            b.Channel06=1;b.Frequency06=433000;b.Network06=1;b.Receive06=true;b.Charge06=100;b.Radio06=2;
            w.Maps[2].Region=2;w.Online.Add(2);
            Check(!To(2),"no replay "+field);
        }
        Check(Send(new("tune06",2,434000,Line:4,Gate:0,Take:true))!=null,"no field equipment swap");
        a.Zone=0;
        Check(Send(new("tune06",2,434000,Line:4,Gate:0,Take:true))==null && !UI06Comms.Equipped(a) &&
              Send(radio)!=null && !To(2),"slot removed");
        var loaded=JsonSerializer.Deserialize<Player>(JsonSerializer.Serialize(a))!;
        Check(loaded.Radio06==0 && loaded.Channel06==2 && loaded.Frequency06==434000 && loaded.Network06==4 &&
              b.Channel06==1,"independent persisted tuning");
        Check(Send(voice with {Text=Convert.ToBase64String(new byte[1280])})!=null && !To(2),"silent packet denied");
        Check(Send(voice with {Text="?"})!=null,"malformed PCM denied");
    }
}

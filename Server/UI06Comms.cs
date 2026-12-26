using System.Text.Json.Serialization;

namespace Sdvig;

public partial class Player
{
    // One dedicated wearable slot. A stored unit retains its battery when removed.
    public int Radio06 {get;set;}
    public double Charge06 {get;set;}=100;
    public int Channel06 {get;set;}=1;
    public int Frequency06 {get;set;}=433000;
    public int Network06 {get;set;}=1;
    public bool Receive06 {get;set;}=true;
    [JsonIgnore] internal long VoiceUntil06,TextUntil06;
}

public static class UI06Comms
{
    public static bool Equipped(Player p)=>p.Radio06 is 1 or 2;
    static bool Relay(World w,Player p)=>p.Zone is 0 or Yard17.HomeId ||
        w.Maps.TryGetValue(p.Zone,out var map) && map.Region is 1 or 2;
    public static int Signal(World w,Player p)=>!Equipped(p) || p.Charge06<=0?0:Relay(w,p)?100:45;
    public static bool Linked(World w,Player p,Player q)=>UI06Atlas.Group(p,q) &&
        p.Receive06 && q.Receive06 && Signal(w,p)>0 && Signal(w,q)>0 &&
        p.Channel06==q.Channel06 && p.Frequency06==q.Frequency06 && p.Network06==q.Network06 &&
        (p.Zone==q.Zone?Physics.Distance(p.X,p.Z,q.X,q.Z)<=Math.Min(p.Radio06,q.Radio06)*125:
            p.Radio06==2 && q.Radio06==2 && Relay(w,p) && Relay(w,q));

    public static byte[] Status(World w,Player p)=>Messages.Pack(new {type="radio06",model=p.Radio06,
        charge=p.Charge06,channel=p.Channel06,frequency=p.Frequency06,network=p.Network06,
        receive=p.Receive06,signal=Signal(w,p),relay=Relay(w,p)});

    static double Range(int level)=>level==0?5:level==1?17:42;
    static bool Blocked(World w,Player p,double x,double y,double z)=>w.Maps.TryGetValue(p.Zone,out var m) &&
        Physics.Wall(m,p.X,p.Feet+p.EyeHeight,p.Z,x-p.X,y-p.Feet-p.EyeHeight,z-p.Z,1)<.999;
    static void Alert(World w,Player p,int level)
    {
        if(!w.Maps.TryGetValue(p.Zone,out var map))return;
        foreach(var t in map.Targets)
        {
            if(t.Hp<=0 || t.Condition?.Unconscious==true || t.Rival is not {Focus:0,Surrendered:false} r)continue;
            double d=Physics.Distance(t.X,t.Z,p.X,p.Z);
            if(Math.Sqrt(d*d+Math.Pow(t.Y-p.Feet-p.EyeHeight,2))>=Range(level)*(Blocked(w,p,t.X,t.Y,t.Z)?.35:1))continue;
            r.LastX=Math.Round(p.X/2)*2;
            r.LastZ=Math.Round(p.Z/2)*2;
            r.Memory=Math.Max(r.Memory,2+level);
            r.Remember(map,t,"steps",0,new(r.LastX,r.LastZ),.3+.2*level,2+level);
        }
    }

    public static string? Route(World w,Player p,Command c,Action<Player,byte[]> send)
    {
        if(w.Rules==null || !w.Online.Contains(p.Id) || p.Watching!=0 || p.NeedsCharacter || p.Down)
            return "Связь недоступна";
        if(c.Type=="tune06")
        {
            if(c.Id is <1 or >16 || c.Rev is <400000 or >480000 || c.Line is <1 or >99 ||
                c.Gate is <0 or >2 || c.Gate!=p.Radio06 && p.Zone is not (0 or Yard17.HomeId))
                return "Проверьте рацию и настройку";
            if(c.Modern && p.Zone is 0 or Yard17.HomeId)p.Charge06=100;
            p.Radio06=c.Gate;p.Channel06=c.Id;p.Frequency06=c.Rev;p.Network06=c.Line;p.Receive06=c.Take;
            w.Changed=true;
            send(p,Status(w,p));
            return null;
        }
        bool audio=c.Type=="voice06",quick=c.Type=="quick06",radio=(audio || quick) && c.Take;
        bool gesture=quick && c.Id>=4;
        string text=c.Text?.Trim()??"";
        if(c.Line is <0 or >2 || radio && (gesture || Signal(w,p)==0 || !p.Receive06 || !UI06Atlas.Member(p)))
            return "Передача недоступна";
        long now=Environment.TickCount64;
        if(audio)
        {
            // 40 ms of mono signed 16 bit PCM at 16 kHz. No audio is kept in the world.
            Span<byte> bytes=stackalloc byte[1280];
            if(text.Length!=1708 || !Convert.TryFromBase64String(text,bytes,out int n) || n!=bytes.Length ||
                !bytes.ContainsAnyExcept((byte)0))return "Неверный фрагмент речи";
            if(now<p.VoiceUntil06)return null;
            p.VoiceUntil06=now+15;
        }
        else
        {
            if(quick)
            {
                string[] actions=["Держать позицию","Вперёд","Нужна помощь","Подойди","Стоп · жест","За мной · жест"];
                if(c.Id<0 || c.Id>=actions.Length)return "Неизвестная команда";
                text=actions[c.Id];
            }
            else if(c.Type!="chat06" || c.Id is <0 or >2 || text.Length is 0 or >240 ||
                text.Any(char.IsControl) || c.Id==1 && !UI06Atlas.Member(p))return "Проверьте сообщение";
            if(now<p.TextUntil06)return "Слишком часто";
            p.TextUntil06=now+100;
        }
        if((audio || quick) && !gesture && !radio)Alert(w,p,c.Line);
        if(radio)p.Charge06=Math.Max(0,p.Charge06-.004);
        foreach(var q in w.Players.Values)
        {
            if(!w.Online.Contains(q.Id) || q.Watching!=0 || q.NeedsCharacter)continue;
            double dx=p.X-q.X,dz=p.Z-q.Z,dy=p.Feet+p.EyeHeight-q.Feet-q.EyeHeight;
            double distance=Math.Sqrt(dx*dx+dy*dy+dz*dz);
            bool same=p.Zone==q.Zone;
            double pan=0,gain=1,height=0;
            bool wall=false;
            if(q!=p)
            {
                if(radio){if(!Linked(w,p,q))continue;}
                else if(audio || quick)
                {
                    if(!same || distance>=(gesture?25:Range(c.Line)))continue;
                    wall=Blocked(w,p,q.X,q.Feet+q.EyeHeight,q.Z);
                    if(gesture && (wall || distance>.1 && dx*Math.Sin(q.Yaw)-dz*Math.Cos(q.Yaw)<distance*.33))continue;
                    if(!gesture)
                    {
                        if(wall && distance>=Range(c.Line)*.35)continue;
                        gain=(.35+.32*c.Line)*(1-distance/Range(c.Line))*(wall?.28:1);
                        pan=(dx*Math.Cos(q.Yaw)+dz*Math.Sin(q.Yaw))/Math.Max(.01,distance);
                        height=dy/Math.Max(.01,distance);
                    }
                }
                else if(c.Id==0 && (!same || distance>25) || c.Id==1 && !UI06Atlas.Group(p,q))continue;
            }
            send(q,Messages.Pack(new {type="comms06",id=p.Id,p.Name,audio,radio,gesture,quick,
                channel=quick?radio?1:0:c.Id,level=c.Line,pan,gain,height,wall,
                distance=audio && !radio && q!=p?Math.Round(distance):0,
                text=audio && q==p?"":text,self=p==q}));
        }
        return null;
    }
}

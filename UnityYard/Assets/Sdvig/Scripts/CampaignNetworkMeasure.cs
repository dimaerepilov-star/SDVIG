using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Sdvig.Yard
{
    // Call on the main thread from the regular campaign socket owner. Does not read input or change gameplay.
    internal sealed class CampaignNetworkMeasure : IDisposable
    {
        internal const int Queries=600;

        [Serializable]
        public sealed class Settings
        {
            public string runId, pass, worldId, serverSession, protocol;
            public int client, actor;
            public long epochQpc, frequency;
        }

        [Serializable]
        public sealed class Pong
        {
            public string measureRun, measureSession, worldId;
            public int id, actor, online;
            public long serverQpc;
        }

        readonly Settings settings;
        readonly StreamWriter network;
        readonly string directory, request;
        readonly Func<long> clock;
        readonly long end;
        readonly long[] sent=new long[Queries+1];
        int next=1;
        bool closed;
        internal double SecondsToStart=>(settings.epochQpc-clock())/(double)settings.frequency;

        public CampaignNetworkMeasure(Settings settings,string directory,string version)
            :this(settings,directory,version,Clock,Frequency()) { }

        internal CampaignNetworkMeasure(Settings settings,string directory,string version,Func<long> clock,long frequency)
        {
            if(settings==null || settings.client<1 || settings.client>2 || settings.actor<1 ||
                settings.frequency<=0 || settings.frequency!=frequency || settings.epochQpc<=0 ||
                !Id(settings.runId) || !Id(settings.worldId) || !Id(settings.serverSession) ||
                !Label(settings.pass) || !Label(settings.protocol) || !Label(version))
                throw new ArgumentException("Invalid campaign measurement settings.");
            this.settings=settings;
            this.directory=directory;
            this.clock=clock;
            end=checked(settings.epochQpc+Queries*frequency);
            request="{\"type\":\"ping\",\"text\":\"campaign-measure:"+settings.runId+"\",\"id\":";
            Directory.CreateDirectory(directory);
            using(var meta=Create("client-measure.csv"))
            {
                meta.WriteLine("schema,runId,pass,worldId,serverSession,protocol,client,actor,epochQpc,frequency,clientBuild,version");
                meta.WriteLine(FormattableString.Invariant($"1,{settings.runId},{settings.pass},{settings.worldId},{settings.serverSession},{settings.protocol},{settings.client},{settings.actor},{settings.epochQpc},{frequency},{typeof(CampaignNetworkMeasure).Module.ModuleVersionId:D},{version}"));
            }
            network=Create("network.csv");
            network.WriteLine("kind,id,dueQpc,qpc,actor,online,serverQpc");
        }

        static bool Id(string value)=>Guid.TryParseExact(value,"D",out var id) && id!=Guid.Empty;
        static bool Label(string value)=>value!=null && Regex.IsMatch(value,@"\A[A-Za-z0-9._+-]{1,80}\z");
        StreamWriter Create(string name)=>new StreamWriter(new FileStream(Path.Combine(directory,name),FileMode.CreateNew,FileAccess.Write,FileShare.Read));

        [DllImport("kernel32.dll")]
        static extern bool QueryPerformanceCounter(out long ticks);
        [DllImport("kernel32.dll")]
        static extern bool QueryPerformanceFrequency(out long ticksPerSecond);

        static long Clock()=>QueryPerformanceCounter(out long now)?now:throw new InvalidOperationException("Windows QPC is unavailable.");
        static long Frequency()=>QueryPerformanceFrequency(out long frequency)?frequency:throw new InvalidOperationException("Windows QPC is unavailable.");
        long Due(int id)=>settings.epochQpc+(id-1)*settings.frequency;

        public void Tick(int actor,bool connected,Action<string> send)
        {
            if(closed)return;
            long now=clock();
            while(next<=Queries && now>=Due(next))
            {
                int id=next++;
                long due=Due(id);
                if(!connected || actor!=settings.actor || now>=due+settings.frequency)
                {
                    Row("missed",id,now,0,0);
                    continue;
                }
                sent[id]=now;
                send(request+id.ToString(CultureInfo.InvariantCulture)+"}");
                Row("sent",id,now,0,0);
                if(id%15==0)network.Flush();
            }
            if(now<end+settings.frequency)return;
            Dispose();
            using var marker=Create("measure.complete");
            marker.WriteLine(now.ToString(CultureInfo.InvariantCulture));
        }

        public void Receive(Pong reply)
        {
            if(closed || reply==null || reply.id<1 || reply.id>Queries || sent[reply.id]==0 ||
                !SameId(reply.measureRun,settings.runId) || !SameId(reply.measureSession,settings.serverSession) ||
                !SameId(reply.worldId,settings.worldId) || reply.actor!=settings.actor)return;
            Row("received",reply.id,clock(),reply.online,reply.serverQpc);
        }

        static bool SameId(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        void Row(string kind,int id,long now,int online,long serverQpc)=>network.WriteLine(FormattableString.Invariant(
            $"{kind},{id},{Due(id)},{now},{settings.actor},{online},{serverQpc}"));

        public void Dispose()
        {
            if(closed)return;
            closed=true;
            network.Dispose();
        }
    }
}

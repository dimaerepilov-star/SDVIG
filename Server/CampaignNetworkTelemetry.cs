using System.Diagnostics;
using Sdvig.Yard;

namespace Sdvig;

// Opt-in diagnostics for the regular campaign transport. Never records credentials or player names.
internal sealed class CampaignNetworkTelemetry : IDisposable
{
    internal const string Prefix="campaign-measure:";
    readonly StreamWriter probes;
    readonly Guid worldId;
    readonly Guid sessionId=Guid.NewGuid();
    public string TickPath {get;}

    CampaignNetworkTelemetry(string directory,Guid worldId)
    {
        this.worldId=worldId;
        TickPath=Path.Combine(directory,"server-ticks.csv");
        using(var metadata=new FileStream(Path.Combine(directory,"server-measure.json"),FileMode.CreateNew))
        {
            metadata.Write(Messages.Pack(new {
                schema=1,sessionId,worldId,protocol=ShiftAddress.Protocol,
                serverBuild=typeof(Session).Module.ModuleVersionId,
                version=typeof(Session).Assembly.GetName().Version?.ToString(),frequency=Stopwatch.Frequency
            }));
        }
        probes=new StreamWriter(new FileStream(Path.Combine(directory,"server-probes.csv"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
        probes.WriteLine("runId,actor,id,qpc,online,"+RaidColumns);
        Console.WriteLine($"CampaignMeasure server session={sessionId:D} world={worldId:D} build={typeof(Session).Module.ModuleVersionId:D}");
    }

    public static CampaignNetworkTelemetry? Open(World world)
    {
        string? directory=Environment.GetEnvironmentVariable("SDVIG_CAMPAIGN_MEASURE_DIR");
        return world.Rules==null || world.Home==null || string.IsNullOrWhiteSpace(directory)
            ?null:new CampaignNetworkTelemetry(directory,world.WorldId);
    }

    public const string RaidColumns="actorA,actorB,zone,region,generation";

    // Called under the session lock, for both ticks and probes. Offline actors
    // retained by the reconnect grace period do not count as participants.
    public static string Raid(World world)
    {
        if(world.Online.Count!=2)return "0,0,0,0,-1";
        var players=world.Players.Values.Where(p=>world.Online.Contains(p.Id)).OrderBy(p=>p.Id).ToArray();
        if(players.Length!=2 || players[0].Zone!=players[1].Zone ||
            !world.Maps.TryGetValue(players[0].Zone,out var map) || map.Region<=0)return "0,0,0,0,-1";
        return FormattableString.Invariant($"{players[0].Id},{players[1].Id},{map.Id},{map.Region},{map.Generation}");
    }

    public byte[]? Reply(string text,int id,int actor,int online,World world)
    {
        if(id is <1 or >600 || !text.StartsWith(Prefix,StringComparison.Ordinal) ||
            !Guid.TryParseExact(text.AsSpan(Prefix.Length),"D",out var runId) || runId==Guid.Empty)return null;
        long qpc=Stopwatch.GetTimestamp();
        probes.WriteLine(FormattableString.Invariant($"{runId:D},{actor},{id},{qpc},{online},{Raid(world)}"));
        if(id%15==0)probes.Flush();
        return Messages.Pack(new {type="pong",id,online,measureRun=runId,measureSession=sessionId,worldId,actor,serverQpc=qpc});
    }

    public void Dispose()=>probes.Dispose();
}

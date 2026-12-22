using System;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        CampaignNetworkMeasure campaignMeasure;
        string campaignMeasureDirectory;
        bool campaignMeasureStarted;
        int measuredActor;
        int sampleFrames;
        double sampleStart;
        float slowestFrame;

        void SampleFrames()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if(sampleStart==0){sampleStart=now;return;}
            sampleFrames++;
            slowestFrame=Math.Max(slowestFrame,Time.unscaledDeltaTime);
            double elapsed=now-sampleStart;
            if(elapsed<1)return;
            var bytes=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            Debug.Log(FormattableString.Invariant($"[Performance204] t={now:F3} zone={game?.state?.me?.zone} fps={sampleFrames/elapsed:F2} meanMs={1000*elapsed/sampleFrames:F3} maxMs={1000*slowestFrame:F3} unityAllocatedBytes={bytes}"));
            sampleFrames=0;
            slowestFrame=0;
            sampleStart=now;
        }

        bool StartCampaignMeasure(string[] args)
        {
            int index=Array.IndexOf(args,"--campaign-measure-settings");
            if(index<0)return true;
            try
            {
                if(index+1>=args.Length)throw new ArgumentException("Measurement settings path required.");
                string path=Path.GetFullPath(args[index+1]);
                var settings=JsonUtility.FromJson<CampaignNetworkMeasure.Settings>(File.ReadAllText(path));
                campaignMeasureDirectory=Path.GetDirectoryName(path);
                campaignMeasure=new CampaignNetworkMeasure(settings,campaignMeasureDirectory,Application.version);
                Debug.Log($"CampaignMeasure client run={settings.runId} session={settings.serverSession} world={settings.worldId} actor={settings.actor} build={typeof(CampaignNetworkMeasure).Module.ModuleVersionId:D}");
                return true;
            }
            catch(Exception ex) when(ex is IOException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
            {
                Debug.LogError("[CampaignMeasure] invalid settings: "+ex.GetType().Name);
                Application.Quit(1);
                return false;
            }
        }

        bool ReceiveCampaignMeasure(string type,string data)
        {
            if(campaignMeasure==null || type!="pong")return false;
            var pong=JsonUtility.FromJson<CampaignNetworkMeasure.Pong>(data);
            if(string.IsNullOrEmpty(pong?.measureRun))return false;
            campaignMeasure.Receive(pong);
            return true;
        }

        void SendCampaignProbe(string packet)
        {
            socket.Send(packet);
            campaignMeasureStarted=true;
        }
    }
}

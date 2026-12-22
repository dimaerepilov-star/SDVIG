#if UNITY_EDITOR || SDVIG_LAB
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace Sdvig.Yard
{
    // This component exists only in the standalone laboratory scene.
    public sealed class StreetBaseline : MonoBehaviour
    {
        static int pass;
        static double reloadStarted;
        const int Width=1920,Height=1080;

        void Fail(string error)
        {
            Debug.LogError("[Lab] "+error);
            Application.Quit(1);
        }

        IEnumerator Start()
        {
            Application.runInBackground=true;
            string folder=Path.Combine(Directory.GetParent(Application.dataPath).FullName,SettlementLab.Name);
            Directory.CreateDirectory(folder);
            string log=Path.Combine(folder,"fullhd.txt");
            if(pass==0)
            {
                if(Screen.width!=Width || Screen.height!=Height)
                    Screen.SetResolution(Width,Height,FullScreenMode.Windowed);
                for(int i=0;i<120 && (Screen.width!=Width || Screen.height!=Height);i++)yield return null;
                if(Screen.width!=Width || Screen.height!=Height){Fail("Expected 1920x1080");yield break;}
                try
                {
                    string packet=Path.Combine(folder,"simulation.json");
                    if(File.Exists(packet))Replay(folder,packet);
                    else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-requireSimulation")>=0)
                        throw new FileNotFoundException(packet);
                    File.WriteAllText(Path.Combine(folder,"points.csv"),SettlementLab.Manifest(SettlementLab.Create()));
                }
                catch(Exception ex){Fail(ex.ToString());yield break;}
            }
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            if(pass==0)File.WriteAllText(log,$"StreetStudy / 2.0.0 lab / Unity {Application.unityVersion} / {Application.version}\n"+
                $"{SystemInfo.operatingSystem} / {SystemInfo.processorType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.systemMemorySize} MB\n"+
                $"{Screen.width}x{Screen.height} / {QualitySettings.names[QualitySettings.GetQualityLevel()]} / daylight, dry / NPC 0 / 8s per pass\n");
            else File.AppendAllText(log,FormattableString.Invariant($"reload_ms={(Time.realtimeSinceStartupAsDouble-reloadStarted)*1000:F2}\n"));
            for(int i=0;i<60;i++)yield return null;
            pass++;
            var samples=new List<float>(2048);
            {
                double start=Time.realtimeSinceStartupAsDouble,previous=start;
                float elapsed=0,peak=0;
                int background=0;
                while(elapsed<8)
                {
                    Pose(elapsed/8);
                    yield return null;
                    if(Screen.width!=Width || Screen.height!=Height){Fail("Resolution changed");yield break;}
                    double now=Time.realtimeSinceStartupAsDouble;
                    elapsed=(float)(now-start);
                    samples.Add((float)((now-previous)*1000));
                    previous=now;
                    if(!Application.isFocused)background++;
                    peak=Mathf.Max(peak,Profiler.GetTotalAllocatedMemoryLong()/1048576f);
                }
                samples.Sort();
                File.AppendAllText(log,FormattableString.Invariant(
                    $"pass {pass} frames={samples.Count} fps={samples.Count/elapsed:F1} mean_ms={elapsed*1000/samples.Count:F2} p95_ms={samples[(samples.Count-1)*95/100]:F2} unity_alloc_peak_MiB={peak:F1} max_ms={samples[samples.Count-1]:F2} background_frames={background} seconds={elapsed:F3}\n"));
            }
            if(pass==1)
            {
                reloadStarted=Time.realtimeSinceStartupAsDouble;
                yield return SceneManager.LoadSceneAsync(0,LoadSceneMode.Single);
                yield break;
            }
            Pose(.35f);
            yield return new WaitForEndOfFrame();
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            if(shot.width!=Width || shot.height!=Height){Fail("Invalid screenshot size");yield break;}
            File.WriteAllBytes(Path.Combine(folder,"fullhd.png"),shot.EncodeToPNG());
            Destroy(shot);
            Application.Quit();
        }
        // Verify server positions in Unity coordinates before measuring the render loop.
        static void Replay(string folder,string packet)
        {
            var run=JsonUtility.FromJson<SettlementLab.Run>(File.ReadAllText(packet));
            SettlementLab.ValidateRun(run);
            int count=DistrictGrid.Count(SettlementLab.Size);
            using var output=new StreamWriter(Path.Combine(folder,"unity-replay.csv"));
            output.WriteLine("tick,x,y,z,cell,intent");
            foreach(var s in run.samples)
            {
                var p=new Vector3(s.x,0,-s.z);
                int cell=DistrictGrid.Index(p.x,count)+count*DistrictGrid.Index(-p.z,count);
                output.WriteLine(FormattableString.Invariant($"{s.tick},{p.x:R},0,{p.z:R},{cell},{s.intent}"));
            }
        }
        void Pose(float t)
        {
            transform.SetPositionAndRotation(new Vector3(-4.2f+t*9.15f,1.65f,.35f+4.9f*t),
                Quaternion.Euler(-5-2*t,15+31*Mathf.SmoothStep(0,1,t),0));
        }
    }
}
#endif

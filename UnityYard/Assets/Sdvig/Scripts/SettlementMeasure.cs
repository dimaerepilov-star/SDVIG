#if UNITY_EDITOR || SDVIG_LAB
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace Sdvig.Yard
{
    // Opt-in measurement uses the real client socket and the normal gameplay input path.
    public sealed class SettlementMeasure : MonoBehaviour
    {
        const int Queries = 600;
        readonly long[] sent = new long[Queries + 1];
        long epoch, frequency, previousFrame;
        int nextId = 1, frame;
        bool configured, ready, finished, northbound, night, dayDone, nightDone;
        string sample;
        string output;
        Camera view;
        SettlementAtmosphere weather;
        StreamWriter network, frames, route;
        Process process;
        Vector2 start, turn;
        Vector2 feet;

        [DllImport("kernel32.dll")]
        static extern bool QueryPerformanceCounter(out long ticks);
        [DllImport("kernel32.dll")]
        static extern bool QueryPerformanceFrequency(out long ticksPerSecond);

        static long Clock()
        {
            if (!QueryPerformanceCounter(out long now)) throw new InvalidOperationException("Windows QPC is unavailable.");
            return now;
        }

        public void Configure(string directory, long startTicks, Camera camera)
        {
            output = directory;
            epoch = startTicks;
            // Unity's Stopwatch has a process-local origin. Launcher and server use system QPC.
            if (!QueryPerformanceFrequency(out frequency) || Math.Abs(Clock() - epoch) > 60 * frequency)
                throw new InvalidOperationException("Invalid Windows QPC measurement epoch.");
            view = camera;
            weather = FindFirstObjectByType<SettlementAtmosphere>();
            if (!weather) throw new InvalidOperationException("Measurement requires the Settlement atmosphere.");
            Directory.CreateDirectory(output);
            network = NewFile("network.csv", "kind,id,scheduledQpc,qpc,online,workingSetBytes,privateBytes,unityAllocatedBytes");
            frames = NewFile("frames.csv", "phase,frame,qpc,frameTicks,x,z");
            route = NewFile("route.csv", "event,phase,qpc,x,z,night,rain,outputWidth,outputHeight,renderWidth,renderHeight");
            process = Process.GetCurrentProcess();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            OnDemandRendering.renderFrameInterval = 1;
            ScalableBufferManager.ResizeBuffers(1,1);
            view.allowDynamicResolution = false;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = 1;
            configured = true;
        }

        StreamWriter NewFile(string name, string header)
        {
            var file = new StreamWriter(new FileStream(Path.Combine(output, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read));
            file.WriteLine(header);
            return file;
        }

        public void Tick(int self, int peers, Vector2 current, Action<int> send)
        {
            if (finished || self == 0 || !configured) return;
            long now = Clock();
            feet = current;
            if (!ready && peers == 1)
            {
                ready = true;
                bool first = self == 1;
                start = first ? new Vector2(120, 222) : new Vector2(119, 226);
                turn = start - Vector2.up * 47;
                float scale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp ? urp.renderScale : 1;
                File.WriteAllLines(Path.Combine(output, "settings.txt"), new[] {
                    $"self={self}", $"epochQpc={epoch}", $"frequency={frequency}", $"queries={Queries}",
                    $"engine={Application.unityVersion}", $"version={Application.version}", $"cpu={SystemInfo.processorType}",
                    $"logicalCPUs={SystemInfo.processorCount}", $"ramMiB={SystemInfo.systemMemorySize}",
                    $"gpu={SystemInfo.graphicsDeviceName}", $"graphics={SystemInfo.graphicsDeviceType}", $"vramMiB={SystemInfo.graphicsMemorySize}",
                    $"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}",
                    FormattableString.Invariant($"renderScale={scale:R}"), $"dynamicResolution={view.allowDynamicResolution}",
                    $"vSync={QualitySettings.vSyncCount}", $"targetFrameRate={Application.targetFrameRate}",
                    $"renderFrameInterval={OnDemandRendering.renderFrameInterval}",
                    FormattableString.Invariant($"verticalFov={view.fieldOfView:F6}"),
                    $"output={Screen.width}x{Screen.height}", $"render={view.scaledPixelWidth}x{view.scaledPixelHeight}"
                });
                RecordRoute("ready", "");
            }
            if (!ready) return;

            double elapsed = (now - epoch) / (double)frequency;
            while (nextId <= Queries && now >= Deadline(nextId))
            {
                int id = nextId++;
                long due = Deadline(id);
                if (now >= due + frequency || peers != 1)
                {
                    network.WriteLine(FormattableString.Invariant($"missed,{id},{due},{now},{peers + 1},,,"));
                    continue;
                }
                sent[id] = Clock();
                send(id);
                process.Refresh();
                network.WriteLine(FormattableString.Invariant(
                    $"sent,{id},{due},{sent[id]},{peers + 1},{process.WorkingSet64},{process.PrivateMemorySize64},{Profiler.GetTotalAllocatedMemoryLong()}"));
                if (id % 15 == 0) Flush();
            }
            if (!night && elapsed >= 280)
            {
                night = weather.night = weather.rain = true;
                RecordRoute("weather", "night-rain");
            }
            if (elapsed < Queries + .5) return;
            if (sample != null) RecordRoute("incomplete", sample);
            RecordRoute("finished", "");
            Flush();
            finished = true;
            File.WriteAllLines(Path.Combine(output, "measure.complete"), new[] {
                $"lastId={nextId - 1}", $"qpc={now}", $"day={dayDone}", $"nightRain={nightDone}"
            });
            Debug.Log($"Settlement measurement finished self={self} day={dayDone} nightRain={nightDone}");
        }

        long Deadline(int id) => epoch + (id - 1) * frequency;

        public void Pong(int id, int online)
        {
            if (!ready || finished || id < 1 || id > Queries || sent[id] == 0) return;
            network.WriteLine(FormattableString.Invariant($"received,{id},{Deadline(id)},{Clock()},{online},,,"));
        }

        public void Walk(Vector2 current, ref Vector3 input, ref float yaw)
        {
            feet = current;
            input = Vector3.zero;
            if (!ready || finished) return;
            double elapsed = (Clock() - epoch) / (double)frequency;
            var target = northbound ? turn : start;
            Vector2 delta = target - current;
            if (delta.magnitude <= .13f && elapsed >= 0)
            {
                if (northbound)
                {
                    if (sample != null) RecordRoute("turn", sample);
                }
                else
                {
                    if (sample != null)
                    {
                        RecordRoute("end", sample);
                        ScreenCapture.CaptureScreenshot(Path.Combine(output, sample + ".png"));
                        if (sample == "day") dayDone = true;
                        else nightDone = true;
                        sample = null;
                    }
                    string phase = !night && !dayDone ? "day" : night && !nightDone && elapsed >= 300 ? "night-rain" : null;
                    if (phase != null)
                    {
                        sample = phase;
                        previousFrame = 0;
                        RecordRoute("start", sample);
                    }
                }
                northbound = !northbound;
                delta = (northbound ? turn : start) - current;
            }
            yaw = northbound ? 0 : 180;
            if (delta.magnitude > .12f)
                input = Quaternion.Euler(0, -yaw, 0) * Vector3.ClampMagnitude(new Vector3(delta.x, 0, -delta.y) * 3, 1);
        }

        void LateUpdate()
        {
            if (sample == null || finished) return;
            long now = Clock();
            if (previousFrame != 0)
                frames.WriteLine(FormattableString.Invariant($"{sample},{++frame},{now},{now - previousFrame},{feet.x:R},{feet.y:R}"));
            previousFrame = now;
        }

        void RecordRoute(string name, string phase)
        {
            route.WriteLine(FormattableString.Invariant(
                $"{name},{phase},{Clock()},{feet.x:R},{feet.y:R},{weather.night},{weather.rain},{Screen.width},{Screen.height},{view.scaledPixelWidth},{view.scaledPixelHeight}"));
            route.Flush();
        }

        void Flush()
        {
            network.Flush();
            frames.Flush();
            route.Flush();
        }

        void OnDestroy()
        {
            network?.Dispose();
            frames?.Dispose();
            route?.Dispose();
            process?.Dispose();
        }
    }
}
#endif

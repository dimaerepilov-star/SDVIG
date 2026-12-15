using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardProof
    {
        [Serializable] sealed class Viewpoint
        {
            public string name="";
            public float x=0, y=0, z=0, heading=0, pitch=0;
        }
        [Serializable] sealed class Route
        {
            public int width=0, height=0, warmup=0, seconds=0, passes=0;
            public float verticalFov=0, cycle=0, distance=0, eye=0, pitch=0;
            public Viewpoint[] views=Array.Empty<Viewpoint>();
        }

        // Test-only camera. The comparison uses the real scenery with no actors or overlays.
        IEnumerator CompareRoutes(string path,bool measure)
        {
            var route=JsonUtility.FromJson<Route>(File.ReadAllText(path));
            Check(Screen.width==route.width && Screen.height==route.height && route.views.Length>0,
                $"comparison {Screen.width}x{Screen.height}");
            if (errors!=0) yield break;
            walk.Filming=true;
            walk.worker.gameObject.SetActive(false);
            var cam=walk.view;
            cam.fieldOfView=route.verticalFov*Mathf.Rad2Deg;
            Application.targetFrameRate=120;

            void Drive(double elapsed)
            {
                float z=(float)(route.distance*.5*(1-Math.Cos(2*Math.PI*elapsed/route.cycle)));
                cam.transform.SetPositionAndRotation(new Vector3(0,route.eye,z),Quaternion.Euler(route.pitch,0,0));
            }
            Drive(0);
            yield return new WaitForEndOfFrame();
            long first=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Debug.Log($"[Yard17] first {first} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType}");
            if (measure)
            {
                var clock=System.Diagnostics.Stopwatch.StartNew();
                var timings=new List<double>(route.seconds*150);
                var runs=new List<double[]>(route.passes);
                while(clock.Elapsed.TotalSeconds<route.warmup)
                {
                    Drive(clock.Elapsed.TotalSeconds);
                    yield return null;
                }
                long started=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                for(int pass=0;pass<route.passes;pass++)
                {
                    timings.Clear();
                    clock.Restart();
                    double elapsed=0;
                    while(elapsed<route.seconds)
                    {
                        Drive(elapsed);
                        yield return null;
                        double previous=elapsed;
                        elapsed=clock.Elapsed.TotalSeconds;
                        timings.Add((elapsed-previous)*1000);
                    }
                    runs.Add(timings.ToArray());
                }
                long ended=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                Debug.Log($"[Yard17] interval {started} {ended}");
                foreach(var run in runs)
                {
                    double duration=0;
                    foreach(double ms in run) duration+=ms;
                    Array.Sort(run);
                    double Q(double p) => run[(int)Math.Ceiling(p*run.Length)-1];
                    Debug.Log("[Yard17] "+FormattableString.Invariant(
                        $"timing {run.Length} {duration:F2} {1000*run.Length/duration:F2} {Q(.5):F3} {Q(.95):F3} {Q(.99):F3}"));
                }
            }
            foreach(int seed in new[]{17002,17005})
            {
                walk.SelectLayout(seed);
                int side=seed==17002?1:-1;
                foreach(var p in route.views)
                {
                    cam.transform.SetPositionAndRotation(new Vector3(side*p.x,p.y,p.z),
                        Quaternion.Euler(p.pitch,side*p.heading,0));
                    yield return Shot($"unity-{seed}-{p.name}",8);
                }
            }
            Debug.Log("[Yard17] comparison complete");
        }
    }
}

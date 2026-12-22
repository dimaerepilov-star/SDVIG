#if SDVIG_LAB
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed class SettlementCapture : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Array.Exists(Environment.GetCommandLineArgs(), a => a == "-settlementProof")) return;
            Application.runInBackground = true;
            var listener=FindFirstObjectByType<AudioListener>();
            if (!listener) { Application.Quit(1); return; }
            listener.gameObject.AddComponent<SettlementCapture>();
        }

        float[] samples;
        volatile int written;
        volatile bool recording;
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!recording) return;
            int offset=written;
            for(int i=0;i<data.Length && offset<samples.Length;i+=channels)
            {
                samples[offset++]=data[i];
                samples[offset++]=data[channels>1 ? i+1 : i];
            }
            written=offset;
        }

        void WriteWave(int rate)
        {
            recording=false;
            int count=written;
            using var w=new BinaryWriter(File.Create(Path.Combine(folder,"Replay.wav")));
            w.Write(0x46464952); w.Write(36+count*2); w.Write(0x45564157);
            w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)2);
            w.Write(rate); w.Write(rate*4); w.Write((short)4); w.Write((short)16);
            w.Write(0x61746164); w.Write(count*2);
            for(int i=0;i<count;i++) w.Write((short)Math.Round(Math.Max(-1f,Math.Min(1f,samples[i]))*32767));
        }

        string folder;
        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
        }

        IEnumerator Sample(string name)
        {
            yield return new WaitForSecondsRealtime(1);
            var frames = new List<float>(2000);
            var start = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - start < 4)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
            }
            double seconds = Time.realtimeSinceStartupAsDouble - start;
            frames.Sort();
            Debug.Log(FormattableString.Invariant($"Settlement {name} {Screen.width}x{Screen.height} frames={frames.Count} fps={frames.Count / seconds:F1} p95ms={frames[(int)(frames.Count*.95)]:F2}"));
        }

        IEnumerator Start()
        {
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Proof"));
            Directory.CreateDirectory(folder);
            yield return null;
            var sky = FindFirstObjectByType<SettlementAtmosphere>();
            var replay = FindFirstObjectByType<SettlementReplay>();
            var walker = FindFirstObjectByType<SettlementWalk>();
            walker.enabled = false;
            void View(Vector3 position, Vector3 target)
            {
                walker.transform.position = position;
                sky.view.transform.LookAt(target);
            }
            if(Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-pmxFilm"))
            {
                Time.captureFramerate=30;
                replay.showAmmo=false;
                string path=Directory.CreateDirectory(Path.Combine(folder,"PMX")).FullName;
                for(int frame=0;frame<390;frame++)
                {
                    if(frame==0)replay.playerWeapon.gameObject.SetActive(false);
                    if(frame<90)
                        View(Vector3.Lerp(new Vector3(83.62f,-.21f,-128.54f),new Vector3(84.17f,-.37f,-127.6f),frame/90f),new Vector3(85,1.28f,-127.28f));
                    if(frame==65)replay.aiming=true;
                    if(frame==90)View(new Vector3(83.92f,-.15f,-127.42f),new Vector3(85,1.46f,-127.30f));
                    if(frame==142)View(new Vector3(85.85f,-.25f,-127.78f),new Vector3(85,1.42f,-127.35f));
                    if(frame==191 || frame==298)
                        if(!replay.StartReplay()){Application.Quit(1);yield break;}
                    if(frame==280)
                    {
                        View(new Vector3(85,.06f,-132), new Vector3(85,1.52f,-125));
                        replay.playerWeapon.gameObject.SetActive(true);
                    }
                    if(frame==368)replay.aiming=false;
                    yield return new WaitForEndOfFrame();
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(path,frame.ToString("D4")+".jpg"),image.EncodeToJPG(94));
                    Destroy(image);
                }
                Application.Quit(replay.IsComplete?0:1);
                yield break;
            }
            View(new Vector3(122, .06f, -139),new Vector3(126,1.4f,-112));
            yield return Sample("day");
            yield return Shot("Street");
            replay.aiming=true;
            yield return new WaitForSecondsRealtime(.55f);
            yield return Shot("Sight");
            replay.aiming=false;
            View(new Vector3(85,.06f,-132), new Vector3(86.7f,1.3f,-125));
            yield return new WaitForSecondsRealtime(.5f);
            int rate=AudioSettings.outputSampleRate;
            samples=new float[rate*8];
            recording=true;
            if (!replay.StartReplay()) { Application.Quit(1); yield break; }
            yield return new WaitForSecondsRealtime(.45f);
            yield return Shot("Replay");
            yield return new WaitForSecondsRealtime(2.5f);
            WriteWave(rate);
            Debug.Log($"Settlement replay complete={replay.IsComplete} played={replay.PlayedEventCount}");
            replay.playerWeapon.gameObject.SetActive(false);
            replay.showAmmo=false;
            View(new Vector3(83.75f,.06f,-128.85f),new Vector3(85,1,-127));
            yield return null;
            yield return Shot("Fieldman");
            View(new Vector3(84.33f,-.50f,-127.38f),new Vector3(85,1.2f,-127.25f));
            yield return null;
            yield return Shot("Grip");
            replay.aiming=true;
            yield return new WaitForSecondsRealtime(.55f);
            View(new Vector3(83.84f,-.22f,-127.40f),new Vector3(85,1.41f,-127.28f));
            yield return null;
            yield return Shot("Aim");
            View(new Vector3(85.81f,-.26f,-127.65f),new Vector3(85,1.42f,-127.32f));
            yield return null;
            yield return Shot("Support");
            replay.aiming=false;
            View(new Vector3(83.75f,.06f,-128.85f),new Vector3(85,1,-127));
            replay.crouched=true;
            yield return new WaitForSecondsRealtime(.8f);
            yield return Shot("Crouch");
            replay.crouched=false;
            replay.playerWeapon.gameObject.SetActive(true);
            sky.rain = sky.night = true;
            View(new Vector3(122,.06f,-139),new Vector3(126,1.4f,-112));
            yield return new WaitForSecondsRealtime(5.5f);
            yield return Sample("rain-night");
            yield return Shot("Rain");
            foreach(var p in SettlementLab.Create())
            {
                if(p.kind!="door") continue;
                if(sky.RoofHeight(p.x,-p.z+8)<4 || sky.RoofHeight(p.x,-p.z-2)>0)
                {
                    Debug.LogError("Rain shelter mismatch at "+p.id);
                    Application.Quit(1);
                    yield break;
                }
            }
            Debug.Log("PASS Settlement rain inside and outside entrances");
            View(new Vector3(81,.06f,-118),new Vector3(81,1.45f,-128));
            yield return new WaitForSecondsRealtime(.6f);
            yield return Shot("Shelter");
            Application.Quit(replay.IsComplete && replay.PlayedEventCount > 0 ? 0 : 1);
        }
    }
}
#endif


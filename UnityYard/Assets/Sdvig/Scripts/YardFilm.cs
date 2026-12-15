using System.Collections;
using System.IO;
using System.Text;
using Unity.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    // Optional -yardProof -yardFilm run. Record actual game frames, including the animated rig,
    // character controller, camera collisions, case hinge and variant changes.
    public sealed partial class YardProof
    {
        // Capture only Unity's stereo mix, on the same frame clock as the video.
        internal sealed class FilmAudio : System.IDisposable
        {
            readonly BinaryWriter wav;
            readonly int rate=AudioSettings.outputSampleRate;

            public FilmAudio(string output)
            {
                if (AudioSettings.speakerMode!=AudioSpeakerMode.Stereo || !AudioRenderer.Start()) return;
                wav=new BinaryWriter(File.Create(Path.Combine(output,"game.wav")));
                wav.Write(new byte[44]);
            }

            public float Peak { get; private set; }
            public void Record()
            {
                if (wav==null) return;
                int count=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                if (count==0) return;
                using var buffer=new NativeArray<float>(count,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                if (!AudioRenderer.Render(buffer)) throw new IOException("Game audio capture failed");
                for (int i=0;i<count;i++)
                {
                    float sample=buffer[i];
                    Peak=Mathf.Max(Peak,Mathf.Abs(sample));
                    wav.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample,-1,1)*32767f));
                }
            }

            public void Dispose()
            {
                if (wav==null) { Debug.LogWarning("[Yard17] stereo capture unavailable"); return; }
                AudioRenderer.Stop();
                int bytes=(int)wav.BaseStream.Length-44;
                wav.Seek(0,SeekOrigin.Begin);
                wav.Write(Encoding.ASCII.GetBytes("RIFF"));
                wav.Write(bytes+36);
                wav.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                wav.Write(16); wav.Write((short)1); wav.Write((short)2);
                wav.Write(rate); wav.Write(rate*4); wav.Write((short)4); wav.Write((short)16);
                wav.Write(Encoding.ASCII.GetBytes("data"));
                wav.Write(bytes);
                wav.Dispose();
                Debug.Log($"[Yard17] game audio {rate} Hz / {bytes/4} frames");
            }
        }

        internal static void CaptureFrame(FilmAudio audio,string output,int f)
        {
            audio.Record();
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output,$"{f:D4}.jpg"),texture.EncodeToJPG(95));
            Destroy(texture);
        }

        IEnumerator Film()
        {
            const int fps=30;
            bool west=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-yardWestFilm")>=0;
            int frames=west?750:600;
            int side=west?-1:1;
            if (west) walk.ChangeLayout();
            string log=Application.consoleLogPath;
            string output=Path.Combine(Path.GetDirectoryName(log),"Film_"+Path.GetFileNameWithoutExtension(log));
            Directory.CreateDirectory(output);
            walk.Filming=true;
            Time.captureFramerate=fps;
            Application.targetFrameRate=-1;
            var actor=walk.worker;
            var box=walk.supply;
            var end=new WaitForEndOfFrame();
            var observer=new Vector3(side,.04f,3.38f);
            var towardBox=new Vector3(-3.46f*side,0,17.33f);
            var towardGate=new Vector3(.04f,0,19f);
            walk.Place(observer,5.3f*side,9f);
            for (int i=0;i<15;i++) yield return null;
            float Ease(int frame,int start,int stop) =>
                Mathf.SmoothStep(0,1,(frame-start)/(float)(stop-start));

            using var audio=new FilmAudio(output);
            for (int f=0;f<frames;f++)
            {
                var move=Vector3.zero;
                bool run=false;
                float angle=0,pitch=0;
                if (f<80)
                {
                    if (f==9) Check(walk.TryGreet(),"film greeting");
                    if (f==39) walk.ChangeWorker();
                    observer.z=Mathf.Lerp(3.38f,3.69f,Ease(f,0,79));
                    angle=side*Mathf.Lerp(5.3f,6f,Ease(f,0,79));
                    pitch=Mathf.Lerp(10.2f,12.5f,Ease(f,0,79));
                }
                else if (f<(west?318:311))
                {
                    if (f==80) walk.SwitchView();
                    angle=side*Mathf.Lerp(-13,-23,Ease(f,80,150));
                    pitch=Mathf.Lerp(9,24,Ease(f,142,188));
                    if (f<185)
                    {
                        move=towardBox-actor.transform.position;
                        run=f>=109;
                    }
                    if (f==176) walk.Examine=true;
                    if (f==196)
                    {
                        Check(box.Near(actor.transform.position) && box.Inspecting && !box.Open,"film reaches supply box");
                        box.UseSolo();
                    }
                    if (f==240)
                    {
                        Check(box.Inspecting && box.Open,"film close-up");
                        walk.ChangeArt();
                    }
                    if (f==276) walk.ChangeArt();
                    if (f==288) box.UseSolo();
                    if (f==(west?311:303)) walk.Examine=false;
                }
                else if (west)
                {
                    if (f==326) walk.SwitchEyes();
                    Vector3 target;
                    if (f<365) target=new Vector3(0,0,14.74f);
                    else if (f<483) target=new Vector3(-16,0,14.74f);
                    else if (f<570) target=new Vector3(-16,0,27.06f);
                    else if (f<596) target=new Vector3(-17,0,30.3f);
                    else if (f<648) target=new Vector3(-17,0,35.05f);
                    else target=new Vector3(-21.92f,0,35.05f);

                    if (f>=333) move=target-actor.transform.position;
                    run=f<665;
                    angle=23-139*Ease(f,318,359)+26*Ease(f,359,392)+90*Ease(f,433,480)
                        -11*Ease(f,542,573)+11*Ease(f,575,609)-91*Ease(f,606,658);
                    pitch=24-22*Ease(f,318,348)-12*Ease(f,428,473)+10*Ease(f,493,535)
                        -4*Ease(f,562,590)+10*Ease(f,634,697)+9*Ease(f,706,749);
                    if (f==482) Check(Vector3.Distance(actor.transform.position,target)<.13f,"film to warehouse");
                    if (f==647) Check(Vector3.Distance(actor.transform.position,target)<.13f,"film through receiving door");
                }
                else if (f<365)
                {
                    move=towardGate-actor.transform.position;
                    run=f>=318;
                    angle=Mathf.Lerp(-23,0,Ease(f,311,347));
                    pitch=Mathf.Lerp(24,5,Ease(f,311,350));
                }
                else
                {
                    if (f==365)
                    {
                        Check(!box.Open && !box.Inspecting && Vector3.Distance(towardGate,actor.transform.position)<.2f,
                            "film reaches gate");
                        walk.SwitchEyes();
                    }
                    pitch=Mathf.Lerp(-5,2,Ease(f,423,452));
                    if (f==383 || f==410) walk.ChangeArt();
                    if (f>=427 && f<552)
                    {
                        move=new Vector3(.04f,0,34f)-actor.transform.position;
                        run=f>=452;
                    }
                    angle=Mathf.Lerp(0,52,Ease(f,525,599));
                    pitch-=6*Ease(f,526,599);
                }

                move.y=0;
                float distance=move.magnitude;
                move=distance<.018f?Vector3.zero:move.normalized*Mathf.Min(1,distance*fps/(run?4.7f:1.75f));
                walk.Tick(move,run,1f/fps);
                walk.Place(observer,angle,pitch);
                yield return end;
                CaptureFrame(audio,output,f);
                yield return null;
            }
            Check(actor.IsForeman && walk.Eyes && walk.worksGate.enabled && actor.transform.position.z>33.8f &&
                (!west || (walk.West && !box.Open && !box.Inspecting && actor.transform.position.x< -21.8f)),
                "film through entrance with new character and original movement");
            Debug.Log($"[Yard17] film {frames} frames / {fps} fps / {Screen.width}x{Screen.height} / failures {errors}");
        }
    }
}

using System.Collections;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardProof
    {
        IEnumerator ShiftFilm()
        {
            const int fps=30;
            const float dt=1f/fps;
            walk.Filming=true;
            Time.captureFramerate=fps;
            Application.targetFrameRate=-1;
            var console=GetComponent<YardCoop>();
            var worker=walk.worker;
            string log=Application.consoleLogPath;
            string output=Path.Combine(Path.GetDirectoryName(log),"Film_"+Path.GetFileNameWithoutExtension(log));
            Directory.CreateDirectory(output);
            var end=new WaitForEndOfFrame();
            var observer=new Vector3(-.69f,.035f,-1.69f);
            float yaw=-20, elevation=4;
            walk.Place(observer,yaw,elevation);
            for(int i=0;i<14;i++) yield return null;
            int frame=0;
            using var audio=new FilmAudio(output);

            // Every captured step goes through the actual camera, controller and order rules.
            IEnumerator Record(int frames,float facing,float pitch,Vector3? destination=null)
            {
                float first=yaw,from=elevation;
                for(int i=1;i<=frames;i++)
                {
                    float t=Mathf.SmoothStep(0,1,(float)i/frames);
                    yaw=first+Mathf.DeltaAngle(first,facing)*t;
                    elevation=Mathf.Lerp(from,pitch,t);
                    if(walk.Following)
                    {
                        Vector3 move=destination.HasValue?destination.Value-worker.transform.position:Vector3.zero;
                        move.y=0;
                        walk.Tick(Vector3.ClampMagnitude(move*(fps/4.7f),1),true,dt);
                    }
                    walk.Place(observer,yaw,elevation);
                    yield return end;
                    CaptureFrame(audio,output,frame++);
                    yield return null;
                }
            }

            IEnumerator Travel(float x,float z,float facing,float pitch)
            {
                var target=new Vector3(x,0,z);
                int n=Mathf.CeilToInt(Vector2.Distance(new Vector2(x,z),
                    new Vector2(worker.transform.position.x,worker.transform.position.z))*fps/4.7f)+3;
                yield return Record(n,facing,pitch,target);
                var remaining=worker.transform.position-target;
                remaining.y=0;
                Check(remaining.magnitude<.11f,"film walk "+x+" / "+z+" frame "+frame);
            }

            IEnumerator Setup(int id)
            {
                var line=walk.Job.lines[id-1];
                console.OpenDispatch();
                Check(id==console.SelectedLine,"film station selected "+id);
                yield return Record(22,yaw,elevation);
                console.ToggleGuide();
                for(int i=0;i<48 && !line.Ready;i++)
                {
                    int tile=ConveyorGrid.Hint(line.inlet,line.cells).Tile;
                    if(tile<0)break;
                    yield return Record(i==0?16:9,yaw,elevation);
                    console.Activate(tile);
                }
                Check(line.Ready,"film solved "+id+" at "+frame);
            }

            IEnumerator StartBelt(int id)
            {
                Check(console.Station==id,"film in range "+id);
                if(id==1) console.OpenDispatch();
                else yield return Setup(id);
                yield return Record(30,yaw,elevation);
                console.Activate();
                yield return Record(id==3?66:23,yaw,elevation);
                Check(walk.Job.Count==id,"film started "+id+" at "+frame);
                console.CloseDispatch();
            }

            yield return Record(68,-36,6);
            yield return Setup(1);
            yield return Record(38,yaw,elevation);
            console.CloseDispatch();
            yield return Record(24,-7,7);
            walk.SwitchView();
            yield return Travel(0,21.04f,-36,12);
            yield return Travel(-5.96f,20.44f,-39,18);
            yield return Record(23,-5,12);
            yield return StartBelt(1);
            walk.SwitchEyes();
            yield return Record(48,6,9);
            walk.SwitchEyes();
            yield return Travel(0,21.04f,97,13);
            yield return Travel(0,14.74f,124,11);
            yield return Travel(16,14.74f,59,9);
            yield return Travel(16,24.75f,-34,12);
            yield return Travel(13.71f,24.75f,-73,14);
            walk.SwitchEyes();
            yield return Record(31,-76,12);
            yield return StartBelt(2);
            yield return Record(53,-82,9);
            walk.SwitchEyes();
            yield return Travel(16,24.75f,-176,14);
            yield return Travel(16,14.74f,-138,15);
            yield return Travel(0,14.74f,-45,10);
            yield return Travel(0,28.5f,1,5);
            yield return Travel(0,38.16f,0,13);
            walk.SwitchEyes();
            yield return Record(26,0,10);
            yield return StartBelt(3);
            yield return Record(52,0,8);
            Check(walk.Job.Complete && walk.Job.number==1,"film finished assignment");
            Debug.Log($"[Yard17] film {frame} frames / {fps} fps / {Screen.width}x{Screen.height} / failures {errors}");
        }
    }
}

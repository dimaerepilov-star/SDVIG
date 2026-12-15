using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        internal Event proofClick;
        internal Vector2 proofPosition;
    }

    public sealed partial class YardProof
    {
        // Send a down/up pair in window pixels, exercising GUI.Button and the normal scale/offset.
        IEnumerator ClickAt(YardCoop console, float x,float y)
        {
            float scale=Mathf.Min(Screen.width/1112f,Screen.height/714f,1.8f);
            var position=new Vector2(Screen.width/2f+(x-536)*scale,Screen.height/2f+(y-336)*scale);
            foreach(var kind in new[]{EventType.MouseDown,EventType.MouseUp})
            {
                console.proofPosition=position;
                console.proofClick=new Event{type=kind,button=0,clickCount=1};
                for(int i=0;i<6 && console.proofClick!=null;i++) yield return null;
                if(console.proofClick!=null){console.proofClick=null;Check(false,"GUI input timeout");yield break;}
            }
        }

        static bool Solve(YardCoop console, YardLine line)
        {
            for (int step=0;!line.Ready && step<48;step++)
            {
                int tile=ConveyorGrid.Hint(line.inlet,line.cells).Tile;
                if(tile<0) return false;
                console.Activate(tile);
            }
            return line.Ready;
        }

        IEnumerator OrderCheck()
        {
            walk.OrderTest=true;
            var console=GetComponent<YardCoop>();
            Application.targetFrameRate=60;
            for(int j=0;j<14;j++) yield return null;
            foreach(int seed in new[]{17002,17005})
            {
                if(walk.Seed!=seed) walk.ChangeLayout();
                float side=walk.West?-1:1;
                walk.Place(new Vector3(0,.035f,0),0,3);
                Check(console.Station==0,seed+" open at checkpoint");
                yield return Shot(seed+"-assignment");
                console.OpenDispatch();
                Check(console.ShowingBoard && console.SelectedLine==1,"console opened");
                yield return Shot(seed+"-console");
                yield return ClickAt(console,277,125);
                Check(console.SelectedLine==2,"mouse picks second line");
                yield return ClickAt(console,105,125);
                Check(console.SelectedLine==1,"mouse returns to first line");
                yield return ClickAt(console,441,562);
                if(!walk.West) yield return Shot(seed+"-guide");
                var order=walk.Job;
                int tile=ConveyorGrid.Hint(order.lines[0].inlet,order.lines[0].cells).Tile;
                yield return ClickAt(console,147+tile%4*86,219+tile/4*86);
                Check(order.lines[0].revisions[tile]==1,"mouse rotates highlighted section");
                Check(Solve(console,order.lines[0]),"tuned at checkpoint");
                console.Activate();
                Check(!order.lines[0].Running,"remote start refused");
                console.SelectLine(3);
                Check(Solve(console,order.lines[2]),"pre-tuned workshop");
                yield return ClickAt(console,970,38);
                Check(!console.ShowingBoard,"mouse returns to game");
                walk.Place(new Vector3(0,.035f,9.5f),0,3);
                Check(console.Station==-1 && !console.ShowingBoard,"leave desk freely");
                console.OpenDispatch();
                Check(!Solve(console,order.lines[1]),"map away from desk is read only");
                if(!walk.West) yield return Shot(seed+"-map");
                console.CloseDispatch();
                for(int id=1;id<=3;id++)
                {
                    var s=YardStation.At(id,walk.West);
                    var p=new Vector3(s.X+(s.Sideways?2.45f*side:0),.035f,s.Z-(s.Sideways?0:2.44f));
                    walk.Place(p,s.Sideways?-90*side:0,12);
                    Check(console.Station==id,seed+" station "+id+" in reach");
                    console.OpenDispatch();
                    Check(console.SelectedLine==id,"select local panel "+id);
                    var line=order.lines[id-1];
                    if(id==2) Check(Solve(console,line),"local solve at warehouse");
                    if(id==1 && !walk.West) yield return Shot(seed+"-ready");
                    yield return ClickAt(console,272,567);
                    Check(line.Running && order.Count==id,"start "+id+" with mouse");
                    if(id==3) yield return Shot(seed+"-complete");
                    console.CloseDispatch();
                    yield return null;
                    // A coroutine resumed after a screenshot can still be ahead of the next LateUpdate.
                    yield return new WaitForEndOfFrame();
                    var machine=(walk.West?walk.west:walk.east).stations[id];
                    Check(machine.rollers.isPlaying && machine.rollers.spatialBlend==1 && !machine.rollers.mute,
                        "spatial roller sound "+id);
                    var package=machine.package;
                    Vector3 from=package.position;
                    for(int j=0;j<12;j++) yield return null;
                    Check(package.gameObject.activeInHierarchy && Vector3.Distance(from,package.position)>.025f &&
                        machine.lens.sharedMaterial==machine.running,"live parcel and beacon "+id);
                    walk.Place(p+(s.Sideways?new Vector3(.84f*side,0,-1):new Vector3(.46f,0,-1)),s.Sideways?-73*side:-7,10);
                    yield return Shot(seed+"-line"+id);
                }
                walk.Place(Vector3.up*.03f,0,6);
                console.OpenDispatch();
                yield return ClickAt(console,272,567);
                Check(walk.Job.number==2 && !walk.Job.Complete && walk.Job.Count==0,"next shift");
                console.CloseDispatch();
                yield return null;
                Check(!(walk.West?walk.west:walk.east).stations[1].package.gameObject.activeInHierarchy,"parcel reset");
                yield return new WaitForEndOfFrame();
                var machineAfter=(walk.West?walk.west:walk.east).stations[1];
                Check(!machineAfter.rollers.isPlaying && machineAfter.lens.sharedMaterial==machineAfter.idle && !machineAfter.package.gameObject.activeSelf,"reset rendered");
            }
        }

        IEnumerator StationCheck()
        {
            walk.Filming=true;
            Application.targetFrameRate=60;
            for(int j=0;j<14;j++) yield return null;
            foreach(int seed in new[]{17002,17005})
            {
                if(walk.Seed!=seed) walk.ChangeLayout();
                float side=walk.West?-1:1;
                walk.Place(new Vector3(-1.09f*side,.035f,-1.62f),-31*side,6);
                yield return Shot(seed+"-desk");
                walk.Place(new Vector3(-5.65f*side,.035f,19.92f),-5*side,10);
                yield return Shot(seed+"-yard");
                walk.Place(new Vector3(14.79f*side,.035f,24.34f),-73*side,10);
                yield return Shot(seed+"-warehouse");
                walk.Place(new Vector3(.26f,.035f,36.86f),-4,9);
                yield return Shot(seed+"-shop");
            }
        }
    }
}

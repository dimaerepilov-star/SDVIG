using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class CampaignSettings
    {
        static void CheckVideo(bool value,string label)
        {
            if(!value)throw new InvalidOperationException("AC-2417 "+label);
        }
        static Video Simulated(int width=1280,int height=720,uint hz=60,FullScreenMode mode=FullScreenMode.ExclusiveFullScreen)
            =>new Video(width,height,new RefreshRate{numerator=hz,denominator=1},mode);

        internal static string DisplayProof(string directory)
        {
            var actual=CurrentVideo();
            string folder=Path.Combine(directory,"DisplayProof-"+Guid.NewGuid().ToString("N"));
            var initial=Simulated();
            var combined=Simulated(1920,1080,120,FullScreenMode.Windowed);
            var variants=new[]{initial,Simulated(1920,1080),Simulated(hz:120),Simulated(mode:FullScreenMode.Windowed),combined};
            var device=initial;
            bool fail=false;
            DisplaySession Start()=>new DisplaySession(folder,variants,()=>device,v=>{
                device=v;
                if(fail && v.Equals(combined))throw new IOException("simulated failure");
            });
            var session=Start();
            foreach(var next in variants.Skip(1))
            {
                session.Begin(next,20);
                CheckVideo(!session.Expired(34.999) && session.Pending && device.Equals(next),"before deadline "+next);
                CheckVideo(session.Expired(35) && !session.Pending && device.Equals(initial),"deadline "+next);
            }
            session.Begin(combined,40);
            session.Rollback();
            CheckVideo(device.Equals(initial),"cancel");
            session.Begin(combined,60);
            session=Start();
            CheckVideo(device.Equals(initial) && !session.Pending,"restart before confirmation");
            fail=true;
            try {session.Begin(combined,80);throw new InvalidOperationException("accepted failed mode");}
            catch(IOException){}
            fail=false;
            CheckVideo(device.Equals(initial) && !session.Pending,"error rollback");
            try {session.Begin(Simulated(1,1),90);throw new InvalidOperationException("accepted unavailable mode");}
            catch(InvalidDataException){}
            CheckVideo(device.Equals(initial) && !session.Pending,"unavailable");
            session.Begin(combined,100);
            session.Confirm(114.999);
            device=initial;
            session=Start();
            CheckVideo(device.Equals(combined),"restart after confirmation");
            string transfer=Path.Combine(folder,"transfer.json");
            session.Export(transfer);
            session.Begin(initial,120);
            session.Confirm(121);
            var imported=session.Read(transfer);
            CheckVideo(device.Equals(initial) && imported.Equals(combined),"preview before import");
            session.Begin(imported,140);
            CheckVideo(session.Expired(155) && device.Equals(initial),"import timeout");
            session.Begin(imported,160);
            session.Confirm(161);
            var backup=JsonUtility.FromJson<DisplayFile>(File.ReadAllText(Path.Combine(folder,"display.json.bak")));
            CheckVideo(backup.video.Equals(initial) && device.Equals(combined),"backup and import confirmation");
            session.Begin(initial,170);
            device=Simulated(hz:120);
            try {session.Confirm(171);throw new IOException("mismatched mode accepted");}
            catch(InvalidOperationException){}
            CheckVideo(device.Equals(combined) && !session.Pending,"device mismatch");
            CheckVideo(CurrentVideo().Equals(actual),"real screen changed");
            return $"[UI02] AC-2417 PASS simulated display t=20/34.999/35 size,frequency,mode,combination; cancel,error,mismatch,unsupported,restart,import,backup; files={folder}; Unity read-only={actual} mode={actual.mode} rate={actual.numerator}/{actual.denominator} reportedModes={Screen.resolutions.Length}";
        }

        internal static IEnumerator DisplayTimerProof(string directory)
        {
            var initial=Simulated();
            var device=initial;
            var target=Simulated(1920,1080,120,FullScreenMode.Windowed);
            var session=new DisplaySession(Path.Combine(directory,"DisplayClock-"+Guid.NewGuid().ToString("N")),
                new[]{initial,target},()=>device,v=>device=v);
            float speed=Time.timeScale;
            try
            {
                Time.timeScale=0;
                var panel=new CampaignSettings{display=session};
                panel.PreviewDisplay(target,null);
                var start=session.Deadline-15;
                var previous=start;

                while(true)
                {
                    yield return null;
                    var now=Time.realtimeSinceStartupAsDouble;
                    panel.TickDisplay();
                    if(!session.Pending)
                    {
                        CheckVideo(previous<session.Deadline && now>=session.Deadline && device.Equals(initial) && panel.Modal==null,"first real update");
                        Debug.Log($"[UI02] AC-2417 PASS simulated device real clock paused={Time.timeScale} start={start:F6} previous={previous:F6} deadline={session.Deadline:F6} rollback={now:F6}");
                        break;
                    }
                    CheckVideo(device.Equals(target) && now<session.Deadline,"early rollback");
                    previous=now;
                }
            }
            finally {Time.timeScale=speed;}
        }
    }
}

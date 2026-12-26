using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed class YardAtmosphere : IDisposable
    {
        readonly YardWalk walk;
        readonly Transform root;
        readonly Material originalSky,sky;
        readonly Light sun;
        readonly Color oldColor,oldFog,oldGround,oldEquator,oldZenith;
        readonly Quaternion oldTurn;
        readonly float oldIntensity,oldShadow,oldReflection,oldDensity;
        readonly YardRain rain;
        readonly AudioClip shower,fan;
        readonly AudioSource drops,vent,gutter;
        readonly Light[] lamps=new Light[5];
        double offset,clock,calendarOffset,calendarRate=1;
        bool started;
        float shelter;
        public ShiftCycle Cycle {get;private set;}
        internal bool Synced=>started;
        internal float EnvironmentVolume=>vent.volume;
        internal double Seconds=>clock;
        internal bool Covered { get; private set; }
        internal double? Preview {get;set;}

        public YardAtmosphere(YardWalk walk)
        {
            this.walk=walk;
            root=CampaignLibrary.Root(null,"Погода и свет");
            sun=RenderSettings.sun;
            oldTurn=sun.transform.rotation;
            oldColor=sun.color;oldIntensity=sun.intensity;oldShadow=sun.shadowStrength;
            oldGround=RenderSettings.ambientGroundColor;
            oldEquator=RenderSettings.ambientEquatorColor;
            oldZenith=RenderSettings.ambientSkyColor;
            oldReflection=RenderSettings.reflectionIntensity;
            oldDensity=RenderSettings.fogDensity;
            oldFog=RenderSettings.fogColor;
            originalSky=RenderSettings.skybox;
            RenderSettings.skybox=sky=new Material(originalSky);
            rain=new YardRain(root);
            shower=Loop("Дождь по крыше",true);
            fan=Loop("Вентилятор вытяжки",false);
            drops=Source(shower,false,0,0);
            gutter=Source(shower,true,1.6f,14);
            gutter.time=3.1f;
            vent=Source(fan,true,3.7f,27);
            for(int i=0;i<lamps.Length;i++)
            {
                var lamp=CampaignLibrary.Root(root,"Уличный свет").gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.shadows=LightShadows.None;
                lamp.color=i%3==1?new Color(.62f,.85f,1):new Color(1,.684f,.342f);
                lamp.range=13;
                lamp.enabled=false;
                lamps[i]=lamp;
            }
        }
        AudioSource Source(AudioClip clip,bool spatial,float near,float far)
        {
            var a=CampaignLibrary.Root(root,clip.name).gameObject.AddComponent<AudioSource>();
            a.volume=0;a.clip=clip;a.loop=true;a.dopplerLevel=0;
            a.spatialBlend=spatial?1:0;
            if(spatial){a.minDistance=near;a.maxDistance=far;a.rolloffMode=AudioRolloffMode.Linear;}
            a.Play();
            return a;
        }
        // Quiet filtered noise with occasional short water taps. All tones complete a
        // whole number of periods so the industrial bed has no audible loop seam.
        static AudioClip Loop(string name,bool shower)
        {
            const int hz=22050,n=hz*8;
            var data=new float[n];
            var rng=new System.Random(shower?456:471);
            float low=0,mid=0,bass=0;
            for(int i=0;i<n;i++)
            {
                float v=(float)(rng.NextDouble()*2-1);
                low+=(v-low)*.064f;mid+=(v-mid)*.43f;bass+=(low-bass)*.012f;
                float t=(float)(2*Math.PI*i/hz);
                data[i]=shower?((low-bass)*.84f+mid*.23f)*(.84f+.12f*Mathf.Sin(.375f*t)):
                    .11f*Mathf.Sin(46*t)+.084f*Mathf.Sin(92*t+.31f*Mathf.Sin(t*.375f))+
                    .047f*Mathf.Sin(139*t)+low*.19f;
            }
            if(shower)
                for(int i=0;i<270;i++)
                {
                    int start=rng.Next(n);
                    float tone=.19f+(float)rng.NextDouble()*.52f;
                    for(int j=0;j<260;j++)
                        data[(start+j)%n]+=.154f*Mathf.Sin(tone*j*(1+j*.0006f))*Mathf.Exp(-j*.022f);
                }
            for(int i=0;i<220;i++)
            {
                float a=i/220f;
                data[i]*=a;data[n-1-i]*=a;
            }
            var clip=AudioClip.Create(name,n,1,hz,false);
            clip.SetData(data,0);
            return clip;
        }
        public void Synchronize(long ticks,int latency,double calendarMinutes=0,int dayMinutes=0)
        {
            double seconds=ticks/(double)ShiftCycle.Frequency+Math.Min(500,latency)*.0005;
            offset=seconds-Time.realtimeSinceStartupAsDouble;
            // Keep contract timers on the original real-time tick scale.
            calendarRate=dayMinutes>0?ShiftCycle.DayLength/(60d*dayMinutes):1;
            calendarOffset=dayMinutes>0?calendarMinutes-ticks/(double)ShiftCycle.Frequency*calendarRate:0;
            if(!started || Math.Abs(clock-seconds)>.7)clock=seconds;
            started=true;
        }
        static readonly Color NightSky=new Color(.33f,.435f,.59f),Storm=new Color(.41f,.50f,.54f);
        void Sky(ShiftCycle c)
        {
            float day=c.Sun,cloud=c.Cloud,rain=c.Rain,sunset=c.Twilight*(1-cloud);
            sun.transform.rotation=Quaternion.Euler(0,(c.Hour-14.5f)*12,0)*oldTurn;
            sun.color=Color.Lerp(Color.Lerp(new Color(.52f,.68f,1),oldColor,day),new Color(1,.51f,.24f),sunset);
            sun.color=Color.Lerp(sun.color,new Color(.80f,.89f,.98f),cloud*.8f);
            sun.intensity=Mathf.Lerp(.34f,oldIntensity,day)*(1-.69f*cloud);
            sun.shadowStrength=Mathf.Lerp(.32f,oldShadow,day)*(1-.79f*cloud);
            sky.SetFloat("_Exposure",Mathf.Lerp(.024f,.88f,day)*(1-cloud*.56f));
            sky.SetColor("_Tint",Color.Lerp(Color.Lerp(new Color(.27f,.39f,.57f),Color.gray,day),new Color(.93f,.478f,.26f),sunset));
            RenderSettings.ambientSkyColor=Color.Lerp(NightSky,oldZenith,day)*(1-.16f*cloud);
            RenderSettings.ambientEquatorColor=Color.Lerp(new Color(.24f,.296f,.353f),oldEquator,day)*(1-.13f*cloud);
            RenderSettings.ambientGroundColor=Color.Lerp(new Color(.175f,.185f,.194f),oldGround,day);
            RenderSettings.reflectionIntensity=Mathf.Lerp(.095f,oldReflection,day)+.12f*rain;
            RenderSettings.fogColor=Color.Lerp(Color.Lerp(new Color(.088f,.146f,.227f),oldFog,day),Storm,cloud);
            RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,new Color(.88f,.48f,.265f),sunset*.59f);
            RenderSettings.fogDensity=oldDensity+.007f*cloud+.005f*rain+.003f*(1-day)+.003f*sunset;
        }

        Sector tunnelSite;
        readonly List<SectorView.TunnelBay> fixtures=new List<SectorView.TunnelBay>();
        readonly float[] distances=new float[5];
        readonly int[] nearest=new int[5];
        void GalleryLights(Sector site,Vector3 eye)
        {
            if(tunnelSite!=site)
            {
                tunnelSite=site;
                fixtures.Clear();
                fixtures.AddRange(SectorView.TunnelBays(site));
                foreach(var room in site.district.buildings)
                    foreach(float side in new[]{-1f,1f})
                        fixtures.Add(new SectorView.TunnelBay{
                            center=SectorGeometry.P((room.x1+room.x2)*.5f+side*(room.x2-room.x1)*.32f,0,(room.z1+room.z2)*.5f),
                            amber=room.kind=="pumpHall"});
            }
            // Reuse the five street lights. Keep only the nearest fixtures lit
            // and taper off at the edge, so turns do not move a pool of light.
            for(int i=0;i<lamps.Length;i++)distances[i]=20*20;
            for(int i=0;i<fixtures.Count;i++)
            {
                float sq=(fixtures[i].center-eye).sqrMagnitude;
                int k=lamps.Length-1;
                if(sq>=distances[k])continue;
                while(k>0 && distances[k-1]>sq)
                {
                    nearest[k]=nearest[k-1];distances[k]=distances[k-1];k--;
                }
                distances[k]=sq;nearest[k]=i;
            }
            for(int i=0;i<lamps.Length;i++)
            {
                var lamp=lamps[i];
                lamp.enabled=distances[i]<400;
                if(!lamp.enabled)continue;
                var bay=fixtures[nearest[i]];
                lamp.transform.position=bay.center+Vector3.up*3.93f;
                lamp.range=10.6f;
                lamp.color=bay.amber?new Color(1,.659f,.327f):new Color(.84f,.935f,1);
                lamp.intensity=(bay.amber?25:32)*Mathf.Clamp01((400-distances[i])/178);
            }
        }

        public void Render(Sector site,bool indoors)
        {
            if(started)
            {
                double target=Time.realtimeSinceStartupAsDouble+offset;
                double dt=Time.unscaledDeltaTime;
                clock+=dt+Math.Max(-dt*.12,Math.Min(dt*.12,target-clock-dt));
            }
            Cycle=new ShiftCycle(Preview??(calendarOffset+clock*calendarRate));
            bool hide=indoors || site?.id<0;
            Sky(hide?new ShiftCycle(0):Cycle);
            bool underground=site?.region==8;
            bool gallery=SectorView.IsTunnel(site);
            if(!gallery && tunnelSite!=null)
            {
                tunnelSite=null;fixtures.Clear();
                for(int i=0;i<lamps.Length;i++)
                {
                    lamps[i].range=13;
                    lamps[i].color=i%3==1?new Color(.62f,.85f,1):new Color(1,.684f,.342f);
                }
            }
            if(underground)
            {
                sun.intensity=.24f;
                RenderSettings.fogColor=new Color(.065f,.108f,.127f);
                RenderSettings.fogDensity=.018f;
                RenderSettings.ambientSkyColor=new Color(.48f,.56f,.61f);
                RenderSettings.ambientEquatorColor=new Color(.28f,.365f,.39f);
                RenderSettings.ambientGroundColor=new Color(.186f,.21f,.212f);
                RenderSettings.reflectionIntensity=.17f;
                if(gallery)
                {
                    sky.SetFloat("_Exposure",0);
                    sun.intensity=0;
                    RenderSettings.fogColor=new Color(.159f,.207f,.224f);
                    RenderSettings.fogDensity=.023f;
                    RenderSettings.ambientSkyColor=new Color(.57f,.62f,.65f);
                    RenderSettings.ambientEquatorColor=new Color(.39f,.455f,.487f);
                    RenderSettings.ambientGroundColor=new Color(.27f,.285f,.277f);
                }
            }
            if(root.gameObject.activeSelf==hide)root.gameObject.SetActive(!hide);
            if(hide)return;
            var eye=walk.view.transform;
            var p=eye.position;
            rain.SetPlan(site,walk.West);
            Covered=underground || p.y<rain.Shelter(p.x,p.z);
            shelter=Mathf.MoveTowards(shelter,Covered?1:0,Time.unscaledDeltaTime*2.1f);
            rain.Draw(eye,underground?0:Cycle.Rain,Cycle.Sun);

            float side=walk.West?-1:1;
            Vector3 Yard(float x,float y,float z)=>new Vector3(x*side,y,z);
            bool field=site!=null;
            void Lamp(int i,Vector3 pos)
            {
                Light source=lamps[i];
                float intensity=(1-Cycle.Sun*.97f+Cycle.Cloud*.26f)*(i==4?23f:33f);
                source.transform.position=pos;
                source.intensity=intensity;
                bool near=intensity>1 && (p-pos).sqrMagnitude<2304;
                if(source.enabled!=near)source.enabled=near;
            }
            if(gallery)GalleryLights(site,p);
            else if(underground)
            {
                float y=Mathf.Round((p.z+site.startZ)/7)*7-site.startZ;
                for(int i=0;i<lamps.Length;i++)
                {
                    var light=lamps[i];
                    var spot=new Vector3(site.startX,5.8f,y+(i-2)*7);
                    light.transform.position=spot;
                    light.intensity=55;
                    light.enabled=Vector3.SqrMagnitude(spot-p)<520;
                }
            }
            else if(site?.settlement!=null)
            {
                foreach(var lamp in lamps)lamp.enabled=false;
            }
            else if(!field)
            {
                Lamp(0,Yard(-2.45f,3.65f,.5f));Lamp(1,Yard(5.7f,4.5f,14.4f));
                Lamp(2,Yard(0,5.2f,29));Lamp(3,Yard(14,3.7f,20.1f));Lamp(4,Yard(-13,4.55f,22));
            }
            else
            {
                Lamp(0,new Vector3(site.startX,3.6f,-site.startZ));
                Lamp(1,new Vector3(74,4,-76.5f));Lamp(2,new Vector3(33,4,-56));
                Lamp(3,new Vector3(110,4,-53));Lamp(4,new Vector3(71,4,-19));
            }
            float gain=walk.Muted?0:walk.Mix.Environment;
            vent.transform.position=field?new Vector3(71,3.8f,-75.6f):Yard(-4.3f,3.6f,29.9f);
            gutter.transform.position=field?new Vector3(38,2.3f,-74.7f):Yard(3.9f,2.45f,30.1f);
            vent.volume=.072f*gain;
            drops.volume=underground?0:Cycle.Rain*gain*Mathf.Lerp(.124f,.035f,shelter);
            gutter.volume=underground?0:Cycle.Rain*gain*.13f;
        }
        public void Dispose()
        {
            if(sun)
            {
                sun.transform.rotation=oldTurn;sun.color=oldColor;sun.intensity=oldIntensity;sun.shadowStrength=oldShadow;
                RenderSettings.skybox=originalSky;
                RenderSettings.ambientSkyColor=oldZenith;
                RenderSettings.ambientEquatorColor=oldEquator;
                RenderSettings.ambientGroundColor=oldGround;
                RenderSettings.reflectionIntensity=oldReflection;
                RenderSettings.fogDensity=oldDensity;
                RenderSettings.fogColor=oldFog;
            }
            rain.Dispose();
            if(root){root.gameObject.SetActive(false);Object.Destroy(root.gameObject);}
            Object.Destroy(sky);Object.Destroy(shower);Object.Destroy(fan);
        }
    }
}

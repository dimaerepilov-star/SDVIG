using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    // The campaign model shares a single direction with the view and the next player input.
    internal sealed class RangeResponse
    {
        static readonly float[] Side={-.51f,.37f,.66f,.18f,-.76f,.41f,-.17f};
        readonly Transform glint;
        readonly Mesh shimmer;
        // A small faceted flare. The silhouette is asymmetric even when seen head on.
        static Mesh FlashMesh()
        {
            const int n=16;
            var vertices=new Vector3[n+2];
            var faces=new int[n*6];
            vertices[n]=new Vector3(-.08f,0,0);
            vertices[n+1]=new Vector3(1.03f,0,0);
            for(int i=0;i<n;i++)
            {
                float a=i*(2*Mathf.PI/n);
                float r=i%2==0?.18f:.52f+.23f*Mathf.Sin(i*7.1f);
                vertices[i]=new Vector3(.06f+r*.31f,Mathf.Sin(a)*r,Mathf.Cos(a)*r);
                int next=(i+1)%n;
                faces[i*6]=n;faces[i*6+1]=i;faces[i*6+2]=next;
                faces[i*6+3]=n+1;faces[i*6+4]=next;faces[i*6+5]=i;
            }
            var mesh=new Mesh{name="Вспышка",vertices=vertices,triangles=faces};
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
        public void Dispose(){if(voice)Object.Destroy(voice);if(reflections)Object.Destroy(reflections);Object.Destroy(shimmer);}
        readonly Light lamp;
        readonly AudioSource voice;
        readonly YardMix mix;

        readonly Camera overlay;
        readonly AudioClip initial;
        readonly AudioClip[] following=new AudioClip[3];
        readonly float vertical,horizontal;
        readonly int sequence,rays;
        readonly bool repeatFullMotion;
        readonly ModelAudio bank;
        bool FullMotion=>Opening || repeatFullMotion;
        readonly YardCoop room;
        readonly AudioSource reflections;
        float onset=-100,lockUntil,lastPhase,slide,twist;
        int index,anticipated;
        bool pressing;
        Vector2 step,bias;
        public Vector2 Sight {get;private set;}=new Vector2(.5f,.5f);
        public Vector2 Projected {get;private set;}=new Vector2(.5f,.5f);
        public float Rise=>-step.y;
        public bool Opening {get;private set;}
        public int Pulses {get;private set;}

        public RangeResponse(Transform glint,Camera overlay,YardMix mix,string key,Specs stats,YardCoop room)
        {
            this.glint=glint;this.mix=mix;this.overlay=overlay;
            this.room=room;
            repeatFullMotion=key is "ks-d" or "promyslovik";
            rays=Mathf.Max(1,stats.rays);
            vertical=stats.vertical>0?stats.vertical*.01f:1f;
            horizontal=stats.horizontal>0?stats.horizontal*.01f:1f;
            sequence=key switch {"ks-m"=>0,"ks-k"=>1,"shift"=>2,"victoria"=>3,"compact"=>4,
                "forsa"=>5,"granit"=>6,"rubezh"=>7,"ks-d"=>8,_=>9};
            bank=ModelAudio.For(key);
            if(bank==null)
            {
                string path=key=="ks-m"?"Range/":"Range/"+key+"-";
                initial=Resources.Load<AudioClip>(path+"First");
                following[0]=Resources.Load<AudioClip>(path+"Next");
                following[1]=Resources.Load<AudioClip>(path+"Next2");
                following[2]=Resources.Load<AudioClip>(path+"Next3");
            }
            glint.GetComponent<MeshFilter>().sharedMesh=shimmer=FlashMesh();
            glint.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var parent=glint.parent;
            // The hand overlay is hidden during a full-screen view. Its sound must still play.
            voice=overlay.transform.parent.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.spatialBlend=0;
            reflections=voice.gameObject.AddComponent<AudioSource>();
            reflections.playOnAwake=false;
            reflections.spatialBlend=0;
            reflections.pitch=.79f;
            var point=CampaignLibrary.Root(parent,"Отсвет");
            point.localPosition=glint.localPosition;
            lamp=point.gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;
            lamp.range=3.1f;
            lamp.shadows=LightShadows.None;
            lamp.color=new Color(1,.64f,.35f);
            lamp.enabled=false;
        }

        // Called after sending the initial input. The frame that starts the action
        // still uses the exact cursor position that the player saw on the click.
        public void Input(bool active,Actor actor,float delay,bool silent)
        {
            if(active && !pressing && actor!=null && actor.ammo>0 && actor.reload<=0 && Time.unscaledTime>=lockUntil)
            {
                anticipated=actor.shots+rays;
                Pulse(delay,silent);
            }
            pressing=active;
        }
        public void Confirm(int shots,float delay,bool silent)
        {
            if(shots!=anticipated || Time.unscaledTime>lockUntil+.22f)Pulse(delay,silent);
            anticipated=0;
        }
        void Pulse(float delay,bool silent)
        {
            float now=Time.unscaledTime;
            Opening=now-onset>.64f;
            if(Opening)index=0;
            onset=now;
            lockUntil=now+delay*.001f;
            float side=Side[(index++*(sequence/Side.Length+1)+sequence)%Side.Length];
            if(sequence>=Side.Length)side=-side;
            // Authored animation steps in game view space, independent of the display refresh rate.
            // Carry forward any part of a previous animation missed in an unusually long frame.
            step=step*(1-lastPhase)+new Vector2(.51f*side*horizontal,(FullMotion?-3.12f:-1.16f-.21f*Mathf.Abs(side))*vertical);
            lastPhase=0;
            glint.localRotation=Quaternion.Euler(31*Pulses,0,0);
            Pulses++;
            if(bank!=null)
            {
                if(!silent && mix.Effects>0)bank.Play(voice,Opening,Pulses-1,room.Surface,mix.Effects);
                return;
            }
            AudioClip sound=Opening?initial:following[(Pulses-1)%following.Length];
            if(!silent && mix.Effects>0 && sound)
            {
                voice.pitch=1+side*.029f;
                // Short accents can overlap. Leave headroom for their tails.
                float gain=(Opening?.74f:.49f)*mix.Effects;
                voice.PlayOneShot(sound,gain);
                if(room.Indoors)
                {
                    reflections.clip=sound;
                    reflections.volume=gain*.18f;
                    reflections.PlayDelayed(.047f);
                }
            }
        }
        public bool AudioReady=>bank!=null || initial && following[0] && following[1] && following[2];
        public void Mute(bool silent)=>reflections.mute=voice.mute=silent;

        // Only player input can take out a retained offset. Ending a burst, closing a
        // menu or waiting must leave both the scene direction and the dot untouched.
        public void Look(float horizontal,float vertical)
        {
            static float Adjust(float amount,float delta)=>amount*delta<0?
                Mathf.MoveTowards(amount,0,Mathf.Abs(delta)*.68f):amount;
            bias=new Vector2(Adjust(bias.x,horizontal),Adjust(bias.y,vertical));
        }

        public Quaternion Animate(ref float yaw,ref float tilt,float raised)
        {
            float age=Time.unscaledTime-onset;
            float t=Mathf.Clamp01((age-.016f)/(FullMotion?.133f:.112f));
            float phase=1-(1-t)*(1-t)*(1-t);
            Vector2 delta=step*(phase-lastPhase);
            lastPhase=phase;
            float next=Mathf.Clamp(tilt+delta.y,-75,75);
            delta.y=next-tilt;
            yaw+=delta.x;tilt=next;
            bias.x=Mathf.Clamp(bias.x+delta.x*.51f,-2.6f,2.6f);
            bias.y=Mathf.Clamp(bias.y+delta.y*.50f,-4.7f,4.7f);
            // The hands absorb the transient travel. There is no spring on the angle.
            float pulse=Mathf.Clamp01((age-.012f)/.224f);
            float press=pulse<1?Mathf.Sin(pulse*Mathf.PI)*Mathf.Exp(-pulse*2.2f):0;
            slide=press*(FullMotion?.156f:.093f);
            twist=press*step.x*3.8f;
            bool visible=age<.055f && raised<.68f;
            if(glint.gameObject.activeSelf!=visible)glint.gameObject.SetActive(visible);
            if(visible)glint.localScale=new Vector3(.74f,.57f,.55f)*Mathf.Clamp(1-age*11,.3f,1f);
            lamp.enabled=age<.074f;
            if(lamp.enabled)lamp.intensity=4.1f*Mathf.Clamp01(1-age/.074f);
            return Quaternion.Euler(tilt-bias.y,yaw-bias.x,twist*mix.CameraMotion*.01f);
        }

        public void Project(Camera scene,float yaw,float tilt)
        {
            Vector3 point=scene.transform.position+Quaternion.Euler(tilt,yaw,0)*Vector3.forward;
            Projected=Sight=scene.WorldToViewportPoint(point);
        }

        // The world and the hand overlay have different fields of view. Match a point
        // on the model in both projections while preserving a shoulder-centred arc.
        public void Pose(Transform model,float plane,float markerHeight,float raised)
        {
            Vector3 shoulder=new Vector3(.159f,-.164f,-.157f);
            Vector3 ray=overlay.transform.InverseTransformDirection(overlay.ViewportPointToRay(Projected).direction);
            Vector3 arm=new Vector3(0,0,plane)-shoulder;
            float along=Vector3.Dot(shoulder,ray);
            float d=along+Mathf.Sqrt(Mathf.Max(0,along*along+arm.sqrMagnitude-shoulder.sqrMagnitude));
            var arc=Quaternion.FromToRotation(arm,ray*d-shoulder);
            var roll=Quaternion.AngleAxis(twist,ray);
            model.localPosition=roll*(shoulder+arc*(model.localPosition-shoulder))-ray*slide;
            model.localRotation=roll*arc*model.localRotation;
            if(raised>.999f)
                Sight=overlay.WorldToViewportPoint(model.TransformPoint(Vector3.up*markerHeight));
        }
    }
}

using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal enum FloorSound { Concrete, Metal, Earth, Grass }

    // One listener per running client. Mix preferences belong to that PC, never to the shared world.
    internal sealed class YardMix
    {
        internal enum Bus { Master, Steps, Environment, Effects }
        const string Pref="sdvig.audio.";
        readonly bool isolated;
        readonly int[] values={100,100,100,100};
        internal enum MaterialSound { Fabric, Tools, Glass, Packed, Paper, Case, Open }
        const int Crawling=(int)FloorSound.Grass+1;
        const int HandlingKinds=(int)MaterialSound.Open+1;
        readonly AudioClip[][] floors=new AudioClip[Crawling+1][];
        readonly AudioClip[][] objects=new AudioClip[HandlingKinds][];
        readonly int[] plays=new int[HandlingKinds];
        // Alternating feet, with a different take for each successive pair.
        static readonly int[] stride={0,3,6,1,4,7,2,5,6,3,4,1,2,7,0,5};
        internal int Transfers { get; private set; }
        internal MaterialSound LastTransfer { get; private set; }

        static AudioClip[] Bank(string name,int count)
        {
            var clips=Resources.LoadAll<AudioClip>("Foley/"+name);
            Array.Sort(clips,(a,b)=>string.CompareOrdinal(a.name,b.name));
            if(clips.Length!=count)throw new InvalidOperationException("Foley/"+name+" expected "+count+" clips");
            return clips;
        }
        public int this[Bus bus]=>values[(int)bus];
        public float Effects=>this[Bus.Effects]*.01f;
        public float Steps=>this[Bus.Steps]*.01f*YardFootsteps.Gain;
        public float Environment=>this[Bus.Environment]*.01f;
        public bool Silent {get; private set;}
        public int CameraMotion {get;private set;}=65;
        public void SetMotion(int value)
        {
            CameraMotion=Mathf.Clamp(value,0,100);
            if(!isolated)PlayerPrefs.SetInt("sdvig.cameraMotion",CameraMotion);
        }

        public YardMix()
        {
            isolated=Application.isEditor || Array.Exists(System.Environment.GetCommandLineArgs(),
                k=>k=="-campaignTest" || k.StartsWith("-yard",StringComparison.Ordinal) && k.EndsWith("Proof",StringComparison.Ordinal));
            foreach(FloorSound floor in Enum.GetValues(typeof(FloorSound)))floors[(int)floor]=Bank(floor.ToString(),8);
            floors[Crawling]=Bank("Crawl",8);
            foreach(MaterialSound kind in Enum.GetValues(typeof(MaterialSound)))objects[(int)kind]=Bank(kind.ToString(),4);
            if(!isolated)
            {
                foreach(Bus bus in Enum.GetValues(typeof(Bus)))
                    values[(int)bus]=Mathf.Clamp(PlayerPrefs.GetInt(Pref+bus,100),0,100);
                Silent=PlayerPrefs.GetInt(Pref+"mute",0)==1;
                CameraMotion=Mathf.Clamp(PlayerPrefs.GetInt("sdvig.cameraMotion",65),0,100);
            }
            Apply();
        }
        float focus=1;
        public void Perception(float amount)
        {
            if(focus==amount)return;
            focus=amount;
            Listener();
        }
        void Listener()=>AudioListener.volume=Silent?0f:this[Bus.Master]*.01f*focus;
        void Apply()
        {
            Listener();
            foreach(var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(!source.clip)continue;
                switch(source.clip.name)
                {
                    case "room":source.volume=.85f*Environment;break;
                    case "rollers":source.volume=.8f*Environment;break;
                    case "latch":source.volume=Effects;break;
                }
            }
        }
        public void Set(Bus bus,int value)
        {
            value=Mathf.Clamp(value,0,100);
            if(this[bus]==value)return;
            values[(int)bus]=value;
            if(!isolated)PlayerPrefs.SetInt(Pref+bus,value);
            if(bus==Bus.Master)Listener();
            if(bus==Bus.Environment || bus==Bus.Effects)Apply();
        }
        public void Mute(bool on)
        {
            Silent=on;
            Listener();
            if(!isolated)PlayerPrefs.SetInt(Pref+"mute",on?1:0);
        }
        public void Save(){if(!isolated)PlayerPrefs.Save();}

        public void Footstep(AudioSource source,FloorSound kind,int index,float gain,bool crawl=false)
        {
            if(Silent || Steps<=0 || !source)return;
            var bank=floors[crawl?Crawling:(int)kind];
            source.PlayOneShot(bank[stride[index&15]],Steps*gain);
        }

        internal static MaterialSound Handling(StockKind type)
        {
            if(type==null || type.packWidth>0 || type.cut!=0 || type.slot==0)return MaterialSound.Packed;
            if(type.slot>0)return MaterialSound.Tools;
            return type.key switch {
                "cloth" or "aid" or "pouch" or "bandage" or "seal" or "plant_rope" => MaterialSound.Fabric,
                "lamp" or "lampUnit" or "fuse" or "plant_glass" => MaterialSound.Glass,
                "metal" or "bolts" or "nails" or "fasteners" or "bearing" or "ammo" or "ammo2" or "ammo3" or "plant_coil" => MaterialSound.Tools,
                "pass" or "papers" => MaterialSound.Paper,
                "parcel" or "defib" or "vest" => MaterialSound.Packed,
                _ => type.shape switch {
                    "tools" or "key" or "nut" or "clamp" or "chain" or "lock" or "valve" or "pipe" => MaterialSound.Tools,
                    "book" => MaterialSound.Paper,
                    "gloves" or "apron" or "band" or "roll" or "ring" => MaterialSound.Fabric,
                    "jar" or "gauge" => MaterialSound.Glass,
                    "motor" or "wheel" or "can" => MaterialSound.Packed,
                    _ => MaterialSound.Case
                }
            };
        }

        internal void Handle(AudioSource source,MaterialSound kind)
        {
            if(Silent || Effects<=0 || !source || source.mute)return;
            int i=(int)kind;
            if(kind!=MaterialSound.Open){LastTransfer=kind;Transfers++;}
            source.PlayOneShot(objects[i][plays[i]++ & 3],Effects*(kind==MaterialSound.Open?.65f:.78f));
        }

        internal void Touchdown(AudioSource source)
        {
            if(Silent || Effects<=0 || !source || source.mute)return;
            source.pitch=.72f;
            source.PlayOneShot(objects[(int)MaterialSound.Packed][2],Effects*.92f);
            source.PlayOneShot(objects[(int)MaterialSound.Case][1],Effects*.48f);
        }

        // Match the paved rectangles, raised steel steps and mirrored loading dock in yard.py.
        internal static FloorSound Yard(Vector3 point,bool west)
        {
            float x=west?-point.x:point.x,z=point.z;
            if(x>=5.2f && x<=8.5f && z>=33.85f && z<=40.5f && point.y>.05f)return FloorSound.Metal;
            bool approach=Mathf.Abs(x)<=4.2f && z<=15.5f;
            bool square=x>=-28.5f && x<=30.5f && z>=15.5f && z<=27.5f;
            bool shop=x>=-4.13f && x<=9.18f && z>=27.5f && z<=31 ||
                x>=-8 && x<=9 && z>=31 && z<=43;
            bool depot=x>=9 && x<=23 && z>=22 && z<=31.5f ||
                west && x>=9 && x<=27 && z>=27.4f && z<=44;
            if(approach||square||shop||depot)return FloorSound.Concrete;
            return Mathf.Abs(x)<6 || Mathf.Abs(z-21.5f)<7.5f ? FloorSound.Earth : FloorSound.Grass;
        }
        internal static bool Paved(Sector map,int x,int z)=>
            (x>=38&&x<106&&z>=20&&z<76)||(z>=76&&z<96&&Mathf.Abs(x-map.startX)<9);

        internal static FloorSound Field(Sector map,Vector3 position)
        {
            var d=map?.district;
            if(d?.buildings==null || d.buildings.Length==0)return FloorSound.Concrete;
            float x=position.x,z=-position.z,y=position.y;
            foreach(var step in d.stairs)
                if(step.Contains(x,z) && y>=Mathf.Min(step.from,step.to)-.16f && y<=Mathf.Max(step.from,step.to)+.16f)
                    return FloorSound.Metal;
            foreach(var deck in d.decks)
                if(deck.Contains(x,z) && Mathf.Abs(y-deck.y)<.26f)
                    return deck.kind=="bridge"?FloorSound.Metal:FloorSound.Concrete;
            if(y<-.2f || map.region==0 && Paved(map,Mathf.FloorToInt(x),Mathf.FloorToInt(z)))return FloorSound.Concrete;
            foreach(var b in d.buildings)if(b.Contains(x,z))return FloorSound.Concrete;
            if(map.region>0)foreach(var lane in d.trails)
                for(int i=1;i<lane.nodes.Length;i++)
                {
                    var a=lane.nodes[i-1].Pos;
                    var delta=lane.nodes[i].Pos-a;
                    var v=new Vector3(x,0,-z)-a;
                    float t=Mathf.Clamp01(Vector3.Dot(v,delta)/Mathf.Max(1,delta.sqrMagnitude));
                    if((v-delta*t).sqrMagnitude<=lane.width*lane.width*.25f)
                        return lane.kind=="dirt" || lane.kind=="track"?FloorSound.Earth:lane.kind=="rail"?FloorSound.Metal:FloorSound.Concrete;
                }
            foreach(var r in d.roads)
                if(r.Contains(x,z))return FloorSound.Concrete;
            foreach(var r in d.roads)
                if(x>=r.x1-1.4f && x<=r.x2+1.4f && z>=r.z1-1.4f && z<=r.z2+1.4f)return FloorSound.Earth;
            return y>.18f?FloorSound.Earth:FloorSound.Grass;
        }
    }
}

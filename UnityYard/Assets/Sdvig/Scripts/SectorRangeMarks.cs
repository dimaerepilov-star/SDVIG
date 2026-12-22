using UnityEngine;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    // The range is shared. Every client plays the same short, bounded effect on receipt
    // of a confirmed endpoint. No line is drawn across the scene.
    internal sealed partial class SectorView
    {
        sealed class Fleck
        {
            public Transform node;
            public Vector3 from,to;
            public float time,duration;
            public bool red,metal;
        }
        Fleck[] flecks;
        int cursor;
        Material red;
        readonly System.Collections.Generic.List<(Mark mark,float due)> arrivals=new System.Collections.Generic.List<(Mark,float)>();
        AudioSource ring;
        AudioClip board;
        readonly System.Collections.Generic.Dictionary<int,float> contactTime=new System.Collections.Generic.Dictionary<int,float>();
        readonly (int id,Vector3 offset)[] attached=new (int,Vector3)[64];
        public int PlateCount {get;private set;}
        public int ContactSounds {get;private set;}
        void RockPlate(int id,Transform plate)
        {
            if(!contactTime.TryGetValue(id,out float time))return;
            float age=Time.unscaledTime-time;
            if(age>.55f)return;
            float angle=Mathf.Sin(age*27)*Mathf.Exp(-age*9.5f);
            plate.localRotation*=Quaternion.Euler(-9.5f*angle,angle*(id%2==0?11f:-11f),angle*2f);
        }
        public int RedMarks {get;private set;}
        public int EndMarks {get;private set;}

        Fleck AcquireFleck(bool trace,bool bright)
        {
            flecks??=new Fleck[32];
            int n=cursor++%flecks.Length;
            var piece=flecks[n];
            if(piece==null)
            {
                var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(part.GetComponent<Collider>());
                part.transform.SetParent(root,false);
                part.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                piece=flecks[n]=new Fleck{node=part.transform};
            }
            if(trace && !red)
            {
                red=new Material(art.Mat("ReadyLamp")){name="Последние пять"};
                red.SetColor("_BaseColor",new Color(1,.09f,.033f));
                red.SetColor("_EmissionColor",new Color(4,.087f,.027f));
            }
            piece.node.gameObject.SetActive(true);
            piece.node.GetComponent<Renderer>().sharedMaterial=trace?red:art.Mat(bright?"ReadyLamp":"LightSteel");
            piece.time=Time.unscaledTime;
            piece.red=trace;
            piece.metal=bright;
            return piece;
        }

        void TraceFleck(Mark mark)
        {
            var end=P(mark.tx,mark.ty,mark.tz);
            var delta=end-mark.Pos;
            if(delta.sqrMagnitude<=1)return;
            var spark=AcquireFleck(true,true);
            spark.from=mark.Pos;
            spark.to=end;
            spark.duration=Mathf.Max(.045f,delta.magnitude/135f);
            spark.node.rotation=Quaternion.LookRotation(delta);
            RedMarks++;
        }

        bool PreviewMark(State state,Frame frame,Mark mark)
        {
            if(site.id!=-1 || !state.manual)return false;
            Member owner=null;
            foreach(var m in state.team)if(m.id==mark.owner){owner=m;break;}
            if(owner?.gear==null || owner.gear.Length==0 || owner.gear[0].kind!="ks-m")return false;
            var end=P(mark.tx,mark.ty,mark.tz);
            Vector3 difference=end-mark.Pos;
            bool trace=false;
            foreach(var p in frame.players)if(p.id==mark.owner){trace=p.ammo<5;break;}
            float duration=Mathf.Clamp(difference.magnitude*.0075f,.06f,.154f);
            if(trace)TraceFleck(mark);
            arrivals.Add((mark,Time.unscaledTime+duration));
            return true;
        }

        void Contact(Mark mark)
        {
            var end=P(mark.tx,mark.ty,mark.tz);
            var difference=end-mark.Pos;
            if(!mark.silent && !walk.Muted && walk.Mix.Effects>0)
            {
                if(!ring)
                {
                    ring=root.gameObject.AddComponent<AudioSource>();
                    ring.playOnAwake=false;
                    board=Resources.Load<AudioClip>("Range/Board");
                }
                ring.panStereo=Mathf.Clamp(walk.view.transform.InverseTransformPoint(end).x*.07f,-.6f,.6f);
                ring.pitch=mark.hit?1f+.026f*Mathf.Sin(EndMarks*2.1f):.75f;
                ring.PlayOneShot(mark.hit?board:art.Sound("burst"),walk.Mix.Effects*(mark.hit?.09f:.06f));
                ContactSounds++;
            }
            EndMarks++;
            int spot=nextImpact;
            Impact(mark,true);
            if(mark.hit)
            {
                float nearest=2.5f;
                int found=-1;
                foreach(var pair in targets)
                {
                    float distance=(pair.Value.position+Vector3.up*1.27f-end).sqrMagnitude;
                    if(distance>=nearest)continue;
                    nearest=distance;
                    found=pair.Key;
                }
                if(found>=0)
                {
                    PlateCount++;
                    var plate=targets[found];
                    var local=plate.InverseTransformPoint(end);
                    local.z=-.20f;
                    attached[spot]=(found+1,local);
                    contactTime[found]=Time.unscaledTime;
                }
            }
            var back=-difference.normalized;
            for(int i=0;i<6;i++)
            {
                var fleck=AcquireFleck(false,mark.hit && i%3!=0);
                float angle=(i*2.39996f+EndMarks*1.57f);
                fleck.from=end+back*.018f;
                fleck.to=back*(.75f+i*.23f)+new Vector3(Mathf.Cos(angle)*1.68f,1.67f+Mathf.Sin(angle)*1.55f,.18f);
                fleck.duration=.13f+i*.035f;
                fleck.node.rotation=Quaternion.LookRotation(fleck.to);
            }
        }
        void AnimateFlecks()
        {
            for(int i=arrivals.Count-1;i>=0;i--)
            {
                if(Time.unscaledTime<arrivals[i].due)continue;
                Contact(arrivals[i].mark);
                arrivals.RemoveAt(i);
            }
            for(int i=0;i<impacts.Count;i++)
            {
                var tag=attached[i];
                if(tag.id>0 && impacts[i].gameObject.activeSelf && targets.TryGetValue(tag.id-1,out var plate))
                {
                    impacts[i].position=plate.TransformPoint(tag.offset);
                    impacts[i].rotation=plate.rotation;
                }
            }
            if(flecks==null)return;
            foreach(var f in flecks)
            {
                if(f==null || !f.node.gameObject.activeSelf)continue;
                float age=Time.unscaledTime-f.time;
                float t=age/f.duration;
                if(t>=1){f.node.gameObject.SetActive(false);continue;}
                if(f.red)
                {
                    f.node.position=Vector3.Lerp(f.from,f.to,.07f+.93f*t);
                    f.node.localScale=new Vector3(.025f,.025f,.127f)*Mathf.Clamp01(5*(1-t));
                }
                else
                {
                    f.node.position=f.from+age*f.to-Vector3.up*(age*age*5.2f);
                    f.node.localScale=new Vector3(.023f,.021f,f.metal?.105f:.027f)*(1-t*t);
                }
            }
        }
    }

    internal sealed partial class Campaign
    {
        internal int RedMarks=>view.RedMarks;
        internal int EndMarks=>view.EndMarks;
        internal int PlateCount=>view.PlateCount;
        internal int ContactSounds=>view.ContactSounds;
    }
}

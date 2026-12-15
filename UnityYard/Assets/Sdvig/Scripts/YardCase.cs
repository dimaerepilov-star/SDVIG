using UnityEngine;

namespace Sdvig.Yard
{
    // One world position and a common hinge, tray and contents behind either exterior.
    public sealed class YardCase : MonoBehaviour
    {
        public int id;
        public Transform cover;
        public Renderer metal;
        public GameObject basket, wire;
        public GameObject[] bulbs, bolts;
        public AudioClip latch;
        public Transform reach, contact;
        public SkinnedMeshRenderer glove, cuff;
        public AnimationClip reachClip;
        public bool Reaching => reach.gameObject.activeSelf;
        public Vector3 Rim => cover.TransformPoint(localRim);
        public float Progress => progress;
        public bool Open { get; private set; }
        public int Lamps { get; private set; }
        public int Bolts { get; private set; }
        public bool Inspecting => zoom>.01f;
        public bool Animating => Open ? progress<1 : progress>0;
        public string Prompt => Animating ? (Open?"Открываем ящик 17":"Закрываем ящик 17") :
            Open?"E   Закрыть ящик":"E   Открыть ящик 17";
        public string InspectionPrompt => Open && !Animating?CloseupHint:Prompt;
        public bool Metal => metal.enabled;
        public Vector3 Label => transform.position+Vector3.up*.89f;
        public string Contents { get; private set; }
        public string CloseupHint { get; private set; }
        Quaternion closed;
        Vector3 localRim;
        float progress, zoom;
        bool soloOpen, mine, automatic;

        void Awake()
        {
            closed=cover.localRotation;
            localRim=cover.InverseTransformPoint(transform.TransformPoint(new Vector3(-.247f,.258f,.127f)));
            Sync(false,2,4,true);
        }

        public void SetMetal(bool on)
        {
            metal.enabled=on;
            basket.SetActive(!on);
        }

        public bool Near(Vector3 position)
        {
            var delta=transform.position-position;
            if (Mathf.Abs(delta.y)>.65f) return false;
            delta.y=0;
            return delta.sqrMagnitude<=1.65f*1.65f &&
                !Physics.Linecast(position+Vector3.up*1.35f,transform.position+Vector3.up*.71f,1);
        }

        public void NetworkMode(bool active)
        {
            CancelInspection();
            Sync(!active && soloOpen,2,4,true);
        }

        public void CancelInspection()
        {
            zoom=0;
            mine=automatic=false;
            reach.gameObject.SetActive(false);
        }

        public void UseSolo()
        {
            if(Animating)return;
            soloOpen=!soloOpen;
            Sync(soloOpen,2,4,false,true);
        }

        public void Sync(bool open,int lamps,int count,bool instant,bool local=false,bool empty=false)
        {
            if(empty)lamps=count=0;
            if (lamps!=Lamps || count!=Bolts)
            {
                Lamps=lamps;
                Bolts=count;
                for (int i=0;i<bulbs.Length;i++) bulbs[i].SetActive(i<Lamps);
                for (int i=0;i<bolts.Length;i++) bolts[i].SetActive(i<Bolts);
                if(wire)wire.SetActive(!empty);
                Contents=empty?"Вещи переданы на стеллаж базы":"Лампы  × "+Lamps+"     Провод  × 1     Болты  × "+Bolts;
                CloseupHint=Contents+"    /    E  Закрыть";
            }
            if (open==Open && !instant) return;
            Open=open;
            mine=!instant && local;
            // Snapshots and other people's interactions must not pull our camera in.
            automatic=mine || (!instant && !open && automatic);
            if (!instant && latch) GetComponent<AudioSource>().PlayOneShot(latch,.68f);
            if (instant)
            {
                progress=Open?1:0;
                UpdateCover();
            }
        }

        void Update()
        {
            float end=Open?1:0;
            if (progress==end) return;
            // Frame the handle before the first gesture of the reach clip.
            if(automatic && mine && zoom<1)return;
            progress=Mathf.MoveTowards(progress,end,Time.deltaTime/.72f);
            UpdateCover();
        }

        void UpdateCover()
        {
            float lift=Mathf.InverseLerp(.20f,.80f,progress);
            cover.localRotation=Quaternion.AngleAxis(-104f*Mathf.SmoothStep(0,1,lift),Vector3.right)*closed;
        }

        void ReachForLid(bool coat)
        {
            bool show=mine && zoom>.91f && progress>0 && progress<1;
            if (Reaching!=show) reach.gameObject.SetActive(show);
            if (!show) return;
            cuff.enabled=coat;
            // The imported touch socket sits on a skinned fingertip. Play the same clip
            // backwards to close. Approach and release happen while the hinge is stationary.
            reachClip.SampleAnimation(reach.gameObject,progress*reachClip.length);
            float away=1f-Mathf.SmoothStep(0,1,Mathf.Min(progress,1-progress)/.20f);
            Vector3 offset=transform.TransformVector(new Vector3(-.65f,-.18f,.31f))*away;
            reach.position+=Rim+offset-contact.position;
        }

        public bool Inspect(Camera view,bool nearby,bool preview,bool coat)
        {
            if(!nearby || !Open && progress==0)automatic=mine=false;
            bool close=nearby && (automatic || preview);
            zoom=Mathf.MoveTowards(zoom,close?1:0,Time.unscaledDeltaTime*4.5f);
            ReachForLid(coat);
            if (!Inspecting) return false;
            var eye=transform.TransformPoint(new Vector3(.052f,.938f,.728f));
            var center=transform.TransformPoint(new Vector3(.105f,.3f,-.015f));
            float blend=Mathf.SmoothStep(0,1,zoom);
            var tr=view.transform;
            tr.SetPositionAndRotation(Vector3.Lerp(tr.position,eye,blend),
                Quaternion.Slerp(tr.rotation,Quaternion.LookRotation(center-eye),blend));
            return true;
        }
    }
}

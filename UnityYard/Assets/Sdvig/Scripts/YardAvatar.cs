using UnityEngine;

namespace Sdvig.Yard
{
    // All clients show the same imported rig. The server alone resolves floors and obstacles.
    internal sealed partial class YardAvatar
    {
        readonly YardWorker worker;
        readonly Texture2D uniform;
        readonly AudioSource sound;
        readonly Sole[] soles=new Sole[4];
        readonly Vector3 bodyRest;
        struct Sole
        {
            public Transform anchor;
            public Vector3 point;
            public Sole(Transform joint,Vector3 position){anchor=joint;point=joint.InverseTransformPoint(position);}
            public float Floor=>anchor.TransformPoint(point).y;
        }
        Vector3 target;
        float heading,transition,landing,phaseStart,phaseTime;
        int stance;
        bool airborne;
        public int Stance=>stance;
        public bool Airborne=>airborne;
        public float Eye {get;private set;}=1.63f;
        public float LowPose {get;private set;}
        public string GloveMotion=>Motion=="wave" || Motion=="run" || Motion=="walk"?Motion:
            Motion=="sneak" || Motion=="crawl"?"walk":"idle";
        internal Transform Root => worker.transform;
        internal Animator Rig => worker.body;
        public Vector3 Position => worker.transform.position;
        public float Bearing => heading;
        public int Id { get; }
        public int Uniform { get; }
        public string Area { get; set; }
        public string Motion => fallen?"fallen":worker.Motion;
        internal float Cycles=>worker.Cycles;
        bool fallen;
        public bool Seen { get; set; }
        public bool Jacket => worker.jacket.enabled;
        public bool Backpack => worker.backpack.enabled;
        internal bool Armored => worker.overvest.enabled;
        internal bool Pouch => worker.dryCase.enabled;
        public bool IsForeman => worker.IsForeman;
        public bool Visible
        {
            get=>worker.Visible;
            set
            {
                if(value==worker.Visible)return;
                worker.Visible=value;
                foreach(var layer in worn.Values)layer.shadowCastingMode=worker.skin.shadowCastingMode;
                foreach(var layer in layers04.Values)layer.shadowCastingMode=worker.skin.shadowCastingMode;
            }
        }

        public YardAvatar(GameObject prefab, int id, int vest, Vector3 start, float angle, bool muted)
        {
            Id = id;
            Uniform = vest;
            target = start;
            heading = angle;
            var root = Object.Instantiate(prefab,start,Quaternion.Euler(0,angle,0));
            root.name = "Смена " + id;
            worker = root.GetComponent<YardWorker>();
            bodyRest=worker.body.transform.localPosition;
            // Bind heel and toe contacts before the animator first samples the skeleton.
            var bones=worker.skin.bones;
            for(int i=0;i<2;i++)
            {
                string prefix=i==0?"Left":"Right";
                Transform Bone(string suffix)=>System.Array.Find(bones,b=>b && b.name.EndsWith(prefix+suffix,System.StringComparison.Ordinal));
                var heel=Bone("Foot");var toe=Bone("ToeBase");
                var axis=Vector3.ProjectOnPlane(toe.position-heel.position,Vector3.up).normalized;
                Vector3 Ground(Vector3 p)=>new Vector3(p.x,start.y,p.z);
                soles[i*2]=new Sole(heel,Ground(heel.position-axis*.071f));
                soles[i*2+1]=new Sole(toe,Ground(toe.position+axis*.076f));
            }
            worker.Motor.enabled = false;
            root.GetComponent<YardFootsteps>().Networked = true;
            sound = root.GetComponent<AudioSource>();
            Mute(muted);
            var skin = worker.skin;
            if (vest!=1)
            {
                var materials = skin.sharedMaterials;
                int index = System.Array.FindIndex(materials,m=>m.name=="Workwear");
                var source = index>=0 ? materials[index].GetTexture("_BaseMap") as Texture2D : null;
                if (source && source.isReadable)
                {
                    uniform = Object.Instantiate(source);
                    var colors = uniform.GetPixels32();
                    for (int i=0; i<colors.Length; i++)
                    {
                        var c = colors[i];
                        // Only the three high-visibility fabric swatches. Keep face and reflective strips.
                        if (c.g>c.r && c.r>145 && c.b<70)
                        {
                            Color32 shade = Vest(vest)*(c.g/232f);
                            shade.a = c.a;
                            colors[i] = shade;
                        }
                    }
                    uniform.SetPixels32(colors);
                    uniform.Apply(false,true);
                    var props = new MaterialPropertyBlock();
                    props.SetTexture("_BaseMap",uniform);
                    skin.SetPropertyBlock(props,index);
                    int other=System.Array.FindIndex(worker.foreman.sharedMaterials,m=>m.name=="Workwear");
                    if (other>=0) worker.foreman.SetPropertyBlock(props,other);
                }
            }
        }

        public static Color Vest(int vest)
        {
            switch (vest-1)
            {
                case 1: return new Color(1f,.42f,.09f);
                case 2: return new Color(.22f,.72f,.98f);
                case 3: return new Color(.18f,.89f,.63f);
                default: return new Color(.87f,.91f,.23f);
            }
        }

        public void Mute(bool on) => sound.mute = on;

        // All six changes share the same 30 fps path. Frame 9 is the crouch
        // between standing (0) and prone (30). Reverse at the sampled pose.
        const float Crouched=9f/30f;
        static float Phase(int pose)=>pose==2?1f:pose==1?Crouched:0f;
        void ChangeStance(int posture,float now)
        {
            float start=Mathf.MoveTowards(phaseStart,Phase(stance),now-phaseTime);
            float end=Phase(posture);
            phaseStart=start;
            phaseTime=now;
            transition=now+Mathf.Abs(end-start);
            landing=0;
            if(start==end)
                worker.Play(posture==2?"prone":posture==1?"crouch":"idle");
            else if(posture==2)
            {
                if(start<Crouched)worker.Play("liefull",start);
                else worker.Play("lie",start-Crouched);
            }
            else if(posture==0)
            {
                if(start>Crouched)worker.Play("risefull",1f-start);
                else worker.Play("stand",Crouched-start);
            }
            else if(start<Crouched)worker.Play("lower",start);
            else worker.Play("rise",1f-start);
        }

        public void Sync(Vector3 position, float angle, bool moving, bool running, bool waving, bool jacket, bool backpack, bool foreman, bool armored=false, bool pouch=false,int posture=0,bool air=false,bool lifeless=false)
        {
            Seen = true;
            worker.Equip(jacket,backpack,armored,pouch);
            worker.SetForeman(foreman);
            if(lifeless)
            {
                target=position;
                Root.position=position;
                if(!fallen)
                {
                    fallen=true;
                    heading=angle;
                    Root.rotation=Quaternion.Euler(0,angle,0);
                    stance=2;airborne=false;LowPose=phaseStart=1;Eye=.18f;
                    transition=landing=0;
                    LayOut();
                }
                return;
            }
            if(fallen)
            {
                fallen=false;
                Rig.transform.localPosition=bodyRest;
                Rig.enabled=true;
                Rig.Play("Base Layer.prone",0,0);
                Rig.Update(0);
            }
            Vector3 delta = position - target;
            delta.y = 0;
            bool walking = moving && delta.sqrMagnitude > .000001f;
            heading = walking ? Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg : angle;
            target = position;
            float now=Time.unscaledTime;
            if(air)
            {
                transition=landing=0;
                phaseStart=Phase(posture);
                phaseTime=now;
                worker.Play("jump");
            }
            else if(stance!=posture)ChangeStance(posture,now);
            else if(airborne)
            {
                landing=now+.19f;
                worker.Play("land");
            }
            else if(now>=transition && now>=landing)
            {
                string motion=posture==2?(walking?"crawl":"prone"):posture==1?(walking?"sneak":"crouch"):
                    waving?"wave":!walking?"idle":running || worker.Running?"run":"walk";
                worker.Play(motion);
            }
            stance=posture;
            airborne=air;
        }

        public void Render(float dt)
        {
            if(fallen)return;
            float phase=Mathf.MoveTowards(phaseStart,Phase(stance),Time.unscaledTime-phaseTime);
            LowPose=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Crouched,1,phase));
            float height=Mathf.SmoothStep(1.63f,1.13f,phase/Crouched)-.69f*LowPose;
            if(Time.unscaledTime<landing)height-=.086f;
            Eye=Mathf.Lerp(Eye,height,1-Mathf.Exp(-26*dt));
            var tr = worker.transform;
            var before=tr.position;
            tr.position = Vector3.SqrMagnitude(Position-target)>4 ? target :
                Vector3.Lerp(Position,target,1f-Mathf.Exp(-26f*dt));
            worker.MatchTravel(tr.position-before,dt);
            tr.rotation = Quaternion.RotateTowards(tr.rotation,Quaternion.Euler(0,heading,0),dt*530f);
            // Even two clips with planted feet can intersect the floor during a blend.
            // Compensate only for contact error in the visual rig, never on the network root.
            var body=worker.body.transform;
            float correction=0;
            if(stance!=0 || Time.unscaledTime<transition+.16f)
            {
                float lowest=Mathf.Min(Mathf.Min(soles[0].Floor,soles[1].Floor),Mathf.Min(soles[2].Floor,soles[3].Floor));
                float previous=body.localPosition.y-bodyRest.y;
                correction=Mathf.Clamp(previous+tr.position.y+.001f-lowest,0,.045f);
            }
            body.localPosition=bodyRest+Vector3.up*correction;
        }

        // Start from a neutral frame so a fall during a gesture or sprint gives the same
        // silhouette on every client. Only the visual skeleton moves relative to the loot.
        void LayOut()
        {
            Rig.transform.localPosition=bodyRest;
            Rig.Play("Base Layer.idle",0,0);
            Rig.Update(0);
            Rig.enabled=false;
            var bones=Rig.GetComponentsInChildren<Transform>();
            Transform Bone(string suffix)=>System.Array.Find(bones,b=>b.name.EndsWith(suffix,System.StringComparison.Ordinal));
            var hips=Bone("Hips");
            int side=(Id&1)==0?1:-1;
            bool wide=(Id&2)!=0;
            hips.position=Position+Vector3.up*.16f;
            hips.rotation=Quaternion.AngleAxis(90,Root.right)*hips.rotation;
            var head=Bone("Head");
            head.rotation=Quaternion.AngleAxis(68*side,Root.forward)*head.rotation;
            void Direct(Transform joint,Transform end,float x,float y,float z)
            {
                var axis=Root.TransformDirection(new Vector3(x,y,z));
                joint.rotation=Quaternion.FromToRotation(end.position-joint.position,axis)*joint.rotation;
            }
            foreach(string prefix in new[]{"Left","Right"})
            {
                Transform Find(string part)=>Bone(prefix+part);
                var arm=Find("Arm");var elbow=Find("ForeArm");var hand=Find("Hand");
                var hip=Find("UpLeg");var knee=Find("Leg");var foot=Find("Foot");
                float s=Mathf.Sign(Vector3.Dot(arm.position-hips.position,Root.right));
                bool open=s==side;
                Direct(arm,elbow,s*(open?.94f:.46f),-.22f,open?(wide?.18f:-.28f):-.93f);
                Direct(elbow,hand,s*(open?.38f:wide?.7f:.24f),-.09f,open?.91f:-.96f);
                Direct(hip,knee,s*(open?.11f:wide?.83f:.56f),-.11f,-1);
                Direct(knee,foot,s*(open?.18f:-.31f),-.05f,-1);
                Direct(foot,Find("ToeBase"),s*.72f,-.21f,-.82f);
            }
            // Fit once, including helmets and clothing. BakeMesh returns renderer-local
            // vertices; actual mesh contact matters more than the ankle pivot here.
            var mesh=new Mesh();
            var vertices=new System.Collections.Generic.List<Vector3>();
            float bottom=float.PositiveInfinity;
            foreach(var layer in Root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(!layer.enabled)continue;
                layer.BakeMesh(mesh);
                mesh.GetVertices(vertices);
                var matrix=layer.transform.localToWorldMatrix;
                foreach(var vertex in vertices)bottom=Mathf.Min(bottom,matrix.MultiplyPoint3x4(vertex).y);
            }
            Object.Destroy(mesh);
            if(float.IsFinite(bottom))hips.position+=Vector3.up*(Position.y+.002f-bottom);
        }

        public void Release()
        {
            // On scene unload Unity may already have destroyed this root before the network rig.
            if (worker) Object.Destroy(worker.gameObject);
            if (uniform) Object.Destroy(uniform);
        }
    }
}

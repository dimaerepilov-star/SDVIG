using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{

    internal sealed partial class SectorView
    {
        readonly Dictionary<int,Visitor> actors=new Dictionary<int,Visitor>();
        readonly List<int> removed=new List<int>();
        readonly Dictionary<int,(Transform root,int display)> containers=new Dictionary<int,(Transform,int)>();
        readonly List<Transform> impacts=new List<Transform>();
        readonly List<Transform> particles=new List<Transform>();
        readonly List<float> life=new List<float>();
        int nextImpact;
        bool supplied;

        static void DestroyNow(Transform t)
        {
            if(!t)return;
            t.gameObject.SetActive(false);
            Object.Destroy(t.gameObject);
        }
        public void Mute(bool muted)
        {
            if(voice)voice.mute=muted;
            if(ring)ring.mute=muted;
            if(landingSound)landingSound.mute=muted;
            if(sail)sail.mute=muted;
            foreach(var m in machines.Values)m.rollers.mute=muted;
            foreach(var v in actors.Values)
            {
                v.avatar.Mute(muted);
                if(v.emitter)v.emitter.mute=muted || v.disarmed;
            }
        }

        // The actual imported character, jacket and bag use the same animator as the entrance.
        internal bool Visible203(Camera camera,Target target,string phase,float time)
        {
            if(!actors.TryGetValue(-1-target.id,out var v) || !v.active || !v.avatar.Root.gameObject.activeInHierarchy)return false;
            var root=v.avatar.Root;
            var chest=root.position+Vector3.up*1.1f;
            var screen=camera.WorldToViewportPoint(chest);
            var planes=GeometryUtility.CalculateFrustumPlanes(camera);
            int models=root.GetComponentsInChildren<Renderer>().Count(r=>r.enabled && r.isVisible &&
                GeometryUtility.TestPlanesAABB(planes,r.bounds));
            var distance=Vector3.Distance(camera.transform.position,chest);
            bool clear=!Physics.Linecast(camera.transform.position,Vector3.Lerp(camera.transform.position,chest,.96f));
            Debug.Log(FormattableString.Invariant($"[Visible203] phase={phase} time={time:R} guid={target.rival.persistentId} target={target.id} hp={target.hp} x={target.x:R} z={target.z:R} rootX={root.position.x:R} rootZ={-root.position.z:R} u={screen.x:R} v={screen.y:R} metres={distance:R} renderers={models} clear={clear}"));
            return models>0 && clear && screen.z>0 && screen.x>.05f && screen.x<.95f && screen.y>.05f && screen.y<.95f;
        }

        sealed class Visitor
        {
            public YardAvatar avatar;
            public Transform equipment;
            public Part[] gear;
            public ArmPose arms;
            public ReloadMotion motion;
            public ModelAudio bank;
            public AudioSource emitter;
            public int shots,events;
            public float lastSound=-100;
            public float remaining,duration;
            public bool active,empty;
            public bool resting,gesturing,disarmed,spared;
            Transform[] upper,elbow,hand;

            public void UnarmedPose()
            {
                if(upper==null)
                {
                    var bones=avatar.Rig.GetComponentsInChildren<Transform>(true);
                    Transform Bone(string suffix)=>Array.Find(bones,b=>b.name.EndsWith(suffix,StringComparison.Ordinal));
                    upper=new[]{Bone("LeftArm"),Bone("RightArm")};
                    elbow=new[]{Bone("LeftForeArm"),Bone("RightForeArm")};
                    hand=new[]{Bone("LeftHand"),Bone("RightHand")};
                }
                for(int i=0;i<2;i++)
                {
                    if(!upper[i] || !elbow[i] || !hand[i])continue;
                    float side=i==0?-1:1;
                    var shoulderDirection=spared?new Vector3(side*.25f,-1,.1f):new Vector3(side,.35f,.08f);
                    var elbowDirection=spared?new Vector3(side*.04f,-1,.27f):new Vector3(side*.16f,1,.18f);
                    Aim(upper[i],elbow[i],shoulderDirection);
                    Aim(elbow[i],hand[i],elbowDirection);
                }
                void Aim(Transform joint,Transform child,Vector3 direction)
                {
                    joint.rotation=Quaternion.FromToRotation(child.position-joint.position,
                        avatar.Root.TransformDirection(direction))*joint.rotation;
                }
            }
            public float signal,downAt;
            public Work work;
            public Handling handling;
            public void Dispose(){avatar.Release();}
        }
        internal ReloadMotion VisitorMotion(int id)=>actors.TryGetValue(id,out var v)?v.motion:null;

        void VisitorAt(int id,Vector3 p,float yaw,bool moving,bool down,bool outOfPlay,Outfit suit,Part[] kit,bool muted,bool armored=false,bool pouch=false,Work work=null,int stance=0,bool air=false,CampaignData.Pose behavior=null,bool chief=false,int cut=0,int helmet=0,int pack=0,float reload=0,float duration=0,bool empty=true,int shots=0,Garment04[] clothes=null)
        {
            bool rival=id<0;
            if(!actors.TryGetValue(id,out var v))
            {
                var a=new YardAvatar(walk.GetComponent<YardCoop>().prefab,Mathf.Abs(id),rival?chief?4:2:3+(id&1),p,yaw,muted);
                a.Root.SetParent(root,true);
                a.Root.GetComponent<YardFootsteps>().Sector=site;
                actors.Add(id,v=new Visitor {avatar=a,arms=new ArmPose(a.Rig)});
            }
            if(v.gear!=kit && !Campaign.Same(v.gear,kit))
            {
                if(v.equipment){v.equipment.gameObject.SetActive(false);Object.Destroy(v.equipment.gameObject);}
                var t=art.Rig(CampaignLibrary.Keys(kit),v.avatar.Root);
                t.localPosition=new Vector3(.11f,1.145f,.33f);
                t.localRotation=Quaternion.Euler(10,-90,0);
                t.localScale=Vector3.one*.123f;
                v.gear=kit;v.equipment=t;
                v.bank=ModelAudio.For(kit[0].kind);
                if(v.bank!=null && !v.emitter)
                {
                    v.emitter=v.avatar.Root.gameObject.AddComponent<AudioSource>();
                    v.emitter.playOnAwake=false;
                    v.emitter.spatialBlend=1;
                    v.emitter.dopplerLevel=0;
                    v.emitter.minDistance=3;
                    v.emitter.maxDistance=45;
                    v.emitter.volume=.38f;
                }
                v.motion=new ReloadMotion(t,v.bank!=null?v.emitter:null,walk.Mix,v.bank);
                v.shots=shots;
                v.lastSound=-100;
            }
            v.disarmed=behavior!=null && (behavior.surrendered || behavior.mode is "surrender" or "spared");
            v.spared=behavior?.mode=="spared";
            if(v.emitter)
            {
                v.emitter.mute=muted || v.disarmed;
                if(v.disarmed && v.emitter.isPlaying)v.emitter.Stop();
            }
            // A snapshot can report multiple endpoints of one event. Never replay
            // a visitor's history when they first enter view or change models.
            if(v.bank!=null && shots>v.shots && !v.disarmed && !down && !muted)
            {
                v.bank.Play(v.emitter,Time.unscaledTime-v.lastSound>.64f,v.events++,YardMix.Field(site,p),walk.Mix.Effects);
                v.lastSound=Time.unscaledTime;
            }
            v.shots=shots;
            v.active=true;
            v.remaining=down || duration<=0?0:reload;
            v.duration=duration;
            v.empty=empty;
            v.work=work;
            v.avatar.Dress(cut,helmet,pack);
            if(!down)v.downAt=0;
            else if(v.downAt==0)v.downAt=Time.unscaledTime;
            v.resting=outOfPlay || down && (rival || !siteModern || Time.unscaledTime-v.downAt>=Campaign.LeadSeconds);
            v.gesturing=behavior!=null && behavior.gesture>.08f && !down &&
                (behavior.reaction is "greet" or "reply" || behavior.place==0 && behavior.reaction is "alarm" or "back" or "round");
            bool running=behavior!=null && behavior.speed>2.56f;
            if(behavior!=null)
            {
                if(behavior.mode is "cover" or "rest" or "flinch")stance=1;
            }
            if(work?.verb is "assist" or "stabilize" or "revive")stance=1;
            v.avatar.Sync(p,yaw,moving&&!down,running,false,rival || suit==null || suit.jacket,
                rival?cut>0?pack>0:chief || behavior?.place==1:pack>0 || suit==null || suit.backpack,rival?(chief || (-id)%2==0):suit!=null && suit.foreman,armored,pouch,
                v.resting?2:stance,!v.resting && air,outOfPlay);
            v.avatar.Clothes04(clothes);
            if((v.resting || v.disarmed) && v.equipment.gameObject.activeSelf)v.equipment.gameObject.SetActive(false);
        }

        void StockInView(Point[] sites)
        {
            foreach(var d in sites)
            {
                if(d.kind=="airdrop" || !InView(d))continue;
                if(containers.TryGetValue(d.id,out var existing))
                {
                    if(existing.display==d.display)
                    {
                        // An emptied cache may be reused between two server snapshots.
                        if((d.kind=="lost" || d.kind=="left") && existing.root.position!=d.Pos)existing.root.position=d.Pos;
                        continue;
                    }
                    DestroyNow(existing.root);
                }
                bool settlementCabinet=settlement && d.kind=="cabinet" &&
                    (new Vector2(d.x,d.z)-settlement.CabinetAt).sqrMagnitude<1;
                var obj=CampaignLibrary.Root(settlementCabinet?settlement.Interior:root,"Находка "+d.id);
                obj.position=d.Pos;
                void Place(GameObject model,Vector3 position,Vector3 size,float turn=0)
                {
                    if(!model)return;
                    var item=Object.Instantiate(model,root).transform;
                    item.gameObject.SetActive(true);
                    item.SetPositionAndRotation(obj.TransformPoint(position),obj.rotation*Turn(turn));
                    FitProp(item,size.x,size.y,size.z);
                    item.SetParent(obj,true);
                }
                var supply=walk.supply;
                if(d.kind=="loose")
                {
                    if(d.name is "powerCell" or "airFilter" or "seal")ServicePart(obj,d.name);
                    else if(d.name=="bolts")
                    {
                        for(int j=0;j<5;j++)Place(supply.bolts[0],new Vector3((j%2-.5f)*.2f,.025f,.102f*(j-2)),new Vector3(.26f,.073f,.074f),j*.55f);
                    }
                    else if(d.name=="wire")Place(supply.wire,Vector3.up*.015f,new Vector3(.6f,.19f,.6f),d.id);
                    else Place(supply.bulbs[0],Vector3.up*.025f,new Vector3(.22f,.22f,.38f),.91f);
                }
                else if(d.kind=="cabinet")
                {
                    // Anchor at the interaction point just outside the cabinet face.
                    if((d.display&1)!=0)Place(supply.wire,new Vector3(.26f,.577f,.4f),new Vector3(.41f,.177f,.406f));
                    if((d.display&2)!=0)Place(supply.bulbs[0],new Vector3(.287f,1.421f,.36f),new Vector3(.166f,.166f,.241f),.5f);
                    if((d.display&4)!=0)Place(supply.bolts[0],new Vector3(.264f,1f,.4f),new Vector3(.308f,.095f,.094f));
                    if((d.display&8)!=0)Place(art.Prop("Crate"),new Vector3(.26f,.156f,.414f),new Vector3(.444f,.313f,.43f));
                }
                else if(d.kind=="case")
                {
                    obj.localRotation=Turn(d.id*.671f);
                    Place(art.Prop("Crate"),Vector3.zero,new Vector3(.86f,.58f,.54f));
                    if((d.display&1)!=0)Place(supply.wire,new Vector3(-.14f,.43f,0),new Vector3(.38f,.135f,.39f));
                    if((d.display&2)!=0)Place(supply.bulbs[0],new Vector3(.181f,.425f,-.062f),new Vector3(.15f,.145f,.234f));
                    if((d.display&4)!=0)Place(supply.bolts[0],new Vector3(.158f,.453f,.123f),new Vector3(.23f,.067f,.077f));
                }
                else
                {
                    var pack=art.Piece("core",obj);
                    pack.localPosition=Vector3.up*.19f;
                    pack.localRotation=Turn(d.id*.671f);
                    pack.localScale=Vector3.one*.26f;
                    if(d.kind=="lost")
                    {
                        var tag=Glow("RunLamp",.085f);
                        tag.SetParent(obj,false);
                        tag.localPosition=Vector3.up*.55f;
                    }
                }
                containers[d.id]=(obj,d.display);
            }
            removed.Clear();
            foreach(var entry in containers)if(!Array.Exists(sites,v=>v.id==entry.Key && InView(v)))removed.Add(entry.Key);
            foreach(int id in removed){DestroyNow(containers[id].root);containers.Remove(id);}
        }

        internal bool ContainerVisible(int id)=>containers.TryGetValue(id,out var entry) && entry.root.gameObject.activeInHierarchy;

        bool siteModern;
        float receivedAt;
        public void FrameUpdate(State state,Frame f,bool muted)
        {
            receivedAt=Time.unscaledTime;
            siteModern=state.manual;
            if(supplyLights)
            {
                bool lit=state.projects!=null && Array.IndexOf(state.projects,"lights")>=0;
                if(lit!=supplyLights.activeSelf)supplyLights.SetActive(lit);
            }
            if(site.region!=0)observer=Array.Find(f.players,p=>p.id==state.me.id)?.Pos??observer;
            foreach(var v in actors.Values)v.active=false;
            foreach(var p in f.players)
            {
                if(p.id==state.me.id || !InView(p))continue;
                var member=Array.Find(state.team,t=>t.id==p.id);
                if(member?.gear?.Length>0)VisitorAt(p.id,p.Pos,p.yaw*Mathf.Rad2Deg,p.moving,p.down>0,p.body?.state is 2 or 3,member.outfit,member.gear,muted,member.armored,member.pouch,p.action,p.stance,p.air,cut:member.cut,helmet:member.helmet,pack:member.packWidth,reload:p.reload,duration:member.reloadTime,empty:p.ammo==0,shots:p.shots,clothes:member.clothes);
            }
            foreach(var target in f.targets)
            {
                if(!InView(target))continue;
                if(target.kind=="drone")
                {
                    var pose=target.rival;
                    if(pose!=null && site.rivals?.gear?.Length>0)
                    {
                        var uniform=site.uniforms?.FirstOrDefault(v=>v.id==target.id)??state.visitors?.FirstOrDefault(v=>v.id==target.id);
                        var kit=uniform?.gear??site.rivals.gear;
                        VisitorAt(-1-target.id,target.Pos-Vector3.up*1.55f,180-pose.yaw*Mathf.Rad2Deg,pose.speed>.05f,target.down || target.hp<=0,target.hp<=0,null,kit,muted,
                            armored:uniform?.cut>0 || !string.IsNullOrEmpty(target.chief),behavior:pose,chief:!string.IsNullOrEmpty(target.chief),
                            cut:uniform?.cut??0,helmet:uniform?.helmet??0,pack:uniform?.packWidth??0,
                            reload:pose.reload,duration:uniform?.reloadTime??site.rivals.reloadTime,shots:pose.shots);
                    }
                    continue;
                }
                int live=target.hp>0?1:0;
                if(!targetState.TryGetValue(target.id,out int old) || old!=live)
                {
                    if(targets.TryGetValue(target.id,out var prior))DestroyNow(prior);
                    var obj=targets[target.id]=art.Piece("target"+live,root);
                    obj.localScale=target.kind=="plate"?Vector3.one*.82f:Vector3.one;
                    targetState[target.id]=live;
                }
                targets[target.id].position=target.Pos-Vector3.up*(target.kind=="plate"?1.27f:1.55f);
            }
            removed.Clear();
            foreach(var pair in actors)if(!pair.Value.active)removed.Add(pair.Key);
            foreach(var id in removed){actors[id].Dispose();actors.Remove(id);}

            StockInView(f.caches??Array.Empty<Point>());
            foreach(var d in f.drops)
            {
                if(packages.ContainsKey(d.id))continue;
                var obj=art.Piece(!string.IsNullOrEmpty(d.sample)?"sample":d.kind=="aid"?"aid":d.kind=="parcel"?"parcel":"material",root);
                obj.SetPositionAndRotation(d.Pos,Turn(d.id*.837f));
                packages.Add(d.id,obj);
            }
            removed.Clear();
            foreach(var pair in packages)if(!Array.Exists(f.drops,d=>d.id==pair.Key))removed.Add(pair.Key);
            foreach(var id in removed){DestroyNow(packages[id]);packages.Remove(id);}
            foreach(var id in f.openGates)
                if(shutters.TryGetValue(id,out var shutter) && shutter.activeSelf)shutter.SetActive(false);
            foreach(var line in f.lines)
            {
                if(!indicators.TryGetValue(line.id,out var display))continue;
                display.tunedBy=line.ready?1:0;
                display.startedBy=line.running?1:0;
            }
            if(f.outing?.panel!=null && f.outing.panel.name!=null)Supplies(f.outing);
            FlightUpdate(f.air);
            if(f.beams!=null)foreach(var b in f.beams)
            {
                if(b.red){TraceFleck(b);continue;}
                if(b.final && site.id<0){Contact(b);continue;}
                if((site.id<0 || b.hit) && !PreviewMark(state,f,b))Impact(b);
            }
            for(int i=0;i<f.bolts.Length;i++)
            {
                if(i==particles.Count)particles.Add(Glow("Amber",.08f));
                var obj=particles[i];obj.gameObject.SetActive(true);obj.position=f.bolts[i].Pos;
            }
            for(int i=f.bolts.Length;i<particles.Count;i++)particles[i].gameObject.SetActive(false);
        }

        public void Animate(float time)
        {
            if(voice && voice.isPlaying)voice.volume=.83f*walk.Mix.Effects;
            if(flight!=null)AnimateDrop();
            foreach(var entry in machines)entry.Value.Display(indicators[entry.Key],time+entry.Key*1.17f);
            foreach(var v in actors.Values)
            {
                v.avatar.Render(Time.unscaledDeltaTime);
                if(v.disarmed)
                {
                    v.handling=default;
                    if(!v.resting)v.UnarmedPose();
                    continue;
                }
                v.motion.Advance(v.remaining,v.duration,Time.unscaledTime-receivedAt,walk.Muted,v.empty);
                if(v.resting){v.handling=default;continue;}
                v.handling.Advance(v.work,Time.unscaledDeltaTime);
                float reach=v.handling.weight,low=v.avatar.LowPose;
                float height=Mathf.Lerp(v.avatar.Eye-.485f,.287f,low);
                var hold=new Vector3(.11f+.085f*reach,Mathf.Max(.17f,height-.36f*reach),.33f+.49f*low);
                v.motion.Observe(hold,low);
                if(v.equipment.gameObject.activeSelf!=(reach<.91f))v.equipment.gameObject.SetActive(reach<.91f);
                // Preserve the imported hand contacts as the weight shifts to the forearms.
                v.signal=Mathf.MoveTowards(v.signal,v.gesturing?1:0,Time.unscaledDeltaTime*4.4f);
                v.arms.Hold(v.equipment,v.handling,false,1-low,height-1.145f,v.signal,v.motion);
            }
            foreach(var target in targets)
            {
                var obj=target.Value;
                var dir=walk.view.transform.position-obj.position;dir.y=0;
                if(dir.sqrMagnitude>.01f)obj.rotation=Quaternion.LookRotation(-dir);
                if(site.id==-1)RockPlate(target.Key,obj);
            }
            AnimateFlecks();
            for(int i=0;i<impacts.Count;i++)if(impacts[i].gameObject.activeSelf&&life[i]<Time.unscaledTime)
                impacts[i].gameObject.SetActive(false);
        }
        Transform Glow(string name,float size)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name=name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root,false);
            go.transform.localScale=Vector3.one*size;
            go.GetComponent<Renderer>().sharedMaterial=art.Mat(name);
            return go.transform;
        }
        void Impact(Mark b,bool sample=false)
        {
            if(impacts.Count<64){impacts.Add(Glow("Amber",.067f));life.Add(0);}
            attached[nextImpact]=default;
            var obj=impacts[nextImpact];
            obj.gameObject.SetActive(true);
            obj.position=P(b.tx,b.ty,b.tz)+(b.Pos-P(b.tx,b.ty,b.tz)).normalized*.031f;
            obj.GetComponent<Renderer>().sharedMaterial=art.Mat(sample?"Slate":b.hit?"RunLamp":"ReadyLamp");
            if(sample)
            {
                var normal=b.Pos-obj.position;
                obj.localScale=new Vector3(.104f,.104f,.031f);
                if(normal.sqrMagnitude>.0001f)obj.rotation=Quaternion.LookRotation(normal);
            }
            else obj.localScale=Vector3.one*.067f;
            life[nextImpact]=Time.unscaledTime+(site.id<0?4:.24f);
            nextImpact=(nextImpact+1)%64;
        }
        Transform liftLight;
        void FreightLift(Vector3 floor)
        {
            var facing=Quaternion.Euler(0,90,0);
            // The recessed door is on the existing tunnel wall. Keep the floor and passage clear.
            var wall=floor+Vector3.right*3.8f;
            void Part(string material,float depth,float high,float side,float w,float h,float d)
                =>g.Box(material,wall+new Vector3(-depth,high,side),d,h,w);
            Part("Iron",0,1.42f,0,3.73f,2.84f,.12f);
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                Part("Steel",.08f,1.29f,.78f*sign,1.53f,2.56f,.055f);
                for(int j=0;j<9;j++)Part("Iron",.119f,.15f+.28f*j,.78f*sign,1.46f,.032f,.043f);
                Part("Oxide",.145f,1.35f,1.69f*sign,.19f,2.72f,.145f);
                for(int j=0;j<6;j++)Part("Tape",.223f,.11f+.229f*j,1.69f*sign,.182f,.115f,.02f);
                Part("Ink",.16f,1.29f,.12f*sign,.079f,2.57f,.077f);
            }
            Part("Iron",.18f,2.72f,0,3.89f,.22f,.28f);
            Part("Worklight",.35f,2.72f,0,2.11f,.09f,.061f);
            Part("Blue",.29f,1.25f,-1.68f,.38f,.5f,.16f);
            Part("Ink",.38f,1.15f,-1.68f,.28f,.055f,.025f);
            g.Sign("ГРУЗОВОЙ  ЛИФТ",wall+new Vector3(-.18f,3.14f,0),3.14f,.52f,facing,"Blue");
            Exit(floor+Vector3.up*.033f,"Tape");
            for(int side=-1;side<=1;side+=2)
                for(int j=0;j<5;j++)Part("Tape",.67f+.232f*j,.02f,.91f*side,.33f,.024f,.128f);
            g.Flush("Грузовой подъёмник");
            liftLight=Glow("ReadyLamp",.126f);
            liftLight.position=wall+new Vector3(-.39f,1.36f,-1.68f);
        }
        void Supplies(Outing o)
        {
            if(!supplied)
            {
                supplied=true;
                var p=o.panel.Pos;
                g.Box("Iron",p+Vector3.up*.59f,.157f,1.18f,.18f);
                g.Box("Blue",p+Vector3.up*1.23f,.61f,.69f,.34f);
                g.Box("Sill",p+Vector3.up*1.21f,.51f,.55f,.36f);
                g.Box("Ink",p+Vector3.up*1.32f,.42f,.117f,.37f);
                for(int i=0;i<2;i++)g.Sign("ВЫХОД",p+Vector3.up*1.865f,1.32f,.39f,Quaternion.Euler(0,i*180,0),"Blue");
                g.Flush("Пульт эвакуации");
                panelLight=Glow("ReadyLamp",.16f);panelLight.position=p+Vector3.up*1.63f;
                Exit(o.exit.Pos+Vector3.up*.024f,"RunLamp");
                exitLight=g.Flush("Запасные ворота").transform;
                if(o.lift?.name!=null)FreightLift(o.lift.Pos);
                if(!o.airService)urgent=art.Piece("express",root);
            }
            if(liftLight)liftLight.GetComponent<Renderer>().sharedMaterial=art.Mat(o.freeLift?"RunLamp":"ReadyLamp");
            panelLight.GetComponent<Renderer>().sharedMaterial=art.Mat(o.unlocked?"RunLamp":"ReadyLamp");
            exitLight.gameObject.SetActive(o.unlocked);
            if(!urgent)return;
            urgent.gameObject.SetActive(o.available);
            if(o.available)urgent.position=o.stop.Pos;
        }
    }

    // Pose the existing skinned sleeves and gloves after the imported walk cycle.
    // Work and its outcome come from the server. Only the transition and glove motion are local.
    internal struct Handling
    {
        public float weight,tap;
        public bool medic,collect;
        float clock;
        public void Advance(Work action,float dt)
        {
            bool active=action!=null && action.left>0 && action.verb!="exit";
            weight=Mathf.MoveTowards(weight,active?1:0,Mathf.Max(0,dt)*5.2f);
            if(!active){if(weight<=0)this=default;return;}
            medic=action.verb is "heal" or "help" or "assist" or "stabilize" or "revive" or "treat";
            collect=action.verb=="claim";
            clock=Mathf.Max(clock+dt,action.duration-action.left);
            float t=Mathf.Clamp01(clock/Mathf.Max(.01f,action.duration));
            tap=.5f-.5f*Mathf.Cos(t*Mathf.PI*(collect?2:medic?4:6));
        }

        public Vector3 Reach(int hand,bool firstPerson)
        {
            float height=firstPerson?0:1.38f;
            float side=hand==0?-1:1;
            if(medic)
                return new Vector3(hand==0?-.134f:.152f-.07f*tap,height+(hand==0?-.145f:-.047f-.046f*tap),.428f);
            if(collect)
                return new Vector3(side*(.215f-.068f*tap),height-.19f+.091f*tap,.407f+.091f*tap);
            return hand==0?new Vector3(-.234f,height-.248f,.309f):
                new Vector3(.118f-.025f*tap,height-.102f+.032f*tap,.413f+.09f*tap);
        }
    }

    internal sealed class ArmPose
    {
        readonly Transform[] upper=new Transform[2],fore=new Transform[2],palm=new Transform[2];
        public ArmPose(Animator rig) : this(rig.transform) {}
        public ArmPose(Transform rig)
        {
            var bones=rig.GetComponentsInChildren<Transform>(true);
            for(int i=0;i<2;i++)
            {
                string prefix=i==0?"Left":"Right";
                Transform Find(string name)=>Array.Find(bones,t=>t.name.EndsWith(prefix+name,StringComparison.Ordinal));
                upper[i]=Find("Arm");fore[i]=Find("ForeArm");palm[i]=Find("Hand");
            }
        }
        public void Hold(Transform model,Handling handling=default,bool firstPerson=false,float blend=1,float drop=0,float signal=0,ReloadMotion reloading=null,Vector3? support=null,Vector3? grip=null,float aim=0)
        {
            if(blend<=0)return;
            bool shift=reloading!=null?reloading.IsShift:model.name=="shift" && model.Find("shift-slide");
            for(int i=0;i<2;i++)
            {
                var a=upper[i];var b=fore[i];var c=palm[i];
                if(!a || !b || !c)continue;
                var target=model.TransformPoint(shift?
                    (i==0?new Vector3(-.71f,-.788f,.736f):new Vector3(-1.149f,-.726f,.058f)):
                    model.name=="shift"?
                    (i==0?new Vector3(-.36f,-.73f,-.33f):new Vector3(-.66f,-.615f,.152f)):
                    (i==0?new Vector3(1.11f,-.4f,-.13f):new Vector3(-.69f,-.51f,.065f)));
                var anchor=i==0?support:grip;
                if(anchor.HasValue)target=model.TransformPoint(anchor.Value);
                if(reloading!=null && reloading.Weight>0 && (i==0 || !anchor.HasValue))
                    target=i==0?reloading.LeftWrist(target):reloading.RightWrist(target);
                if(i==1 && signal>0)
                    target=Vector3.Lerp(target,model.parent.TransformPoint(new Vector3(.26f,1.43f+drop,.12f)),Mathf.SmoothStep(0,1,signal));
                if(handling.weight>0)
                    target=Vector3.Lerp(target,model.parent.TransformPoint(handling.Reach(i,firstPerson)+Vector3.up*drop),Mathf.SmoothStep(0,1,handling.weight));
                var v=target-a.position;
                float l=Vector3.Distance(a.position,b.position),r=Vector3.Distance(b.position,c.position);
                float d=Mathf.Clamp(v.magnitude,.01f,Mathf.Max(.01f,l+r-.0001f));
                float len=Mathf.Clamp((d*d+l*l-r*r)/(2*d),0,l);
                var bend=i==0?new Vector3(-.71f,-1,-.38f):new Vector3(.64f+aim,-1+.78f*aim,-.38f);
                var pole=Vector3.ProjectOnPlane(model.parent.TransformDirection(bend),v).normalized;
                var elbow=a.position+v.normalized*len+pole*Mathf.Sqrt(Mathf.Max(0,l*l-len*len));
                var upperRest=a.localRotation;
                var foreRest=b.localRotation;
                a.rotation=Quaternion.FromToRotation(b.position-a.position,elbow-a.position)*a.rotation;
                b.rotation=Quaternion.FromToRotation(c.position-b.position,target-b.position)*b.rotation;
                if(shift && i==1)
                {
                    // The imported hand pivot is at the cuff. Keep the glove orientation
                    // model-relative while the elbow solver follows the moving target.
                    float strength=blend*(1-handling.weight)*(1-signal);
                    c.rotation=Quaternion.Slerp(c.rotation,model.rotation*Quaternion.Euler(-23,-8,8),strength);
                    if(reloading!=null)reloading.GripError=Vector3.Distance(target,c.position);
                }
                if(i==0 && reloading!=null && reloading.Weight>0)
                    reloading.ReachError=Vector3.Distance(target,c.position);
                if(blend<1)
                {
                    a.localRotation=Quaternion.Slerp(upperRest,a.localRotation,blend);
                    b.localRotation=Quaternion.Slerp(foreRest,b.localRotation,blend);
                }
            }
        }
    }
}

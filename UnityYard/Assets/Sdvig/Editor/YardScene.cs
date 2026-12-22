using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using Object = UnityEngine.Object;

namespace Sdvig.Yard.Editor
{
    // One-time authoring tool. The checked-in scene and prefabs are editable without running this.
    public static partial class YardScene
    {
        const string Base = "Assets/Sdvig/";
        const string Art = Base+"Art/";
        const string Models = Art+"Models/";
        const string Surfaces = Art+"Surfaces/";
        public const string ScenePath = Base+"Scenes/Yard17.unity";
        const string Prefabs = Base+"Prefabs/";
        const string Materials = Base+"Materials/";

#pragma warning disable 0649
        [Serializable] class Surface
        {
            public string key, tint, texture;
            public float rough, metal, glow;
        }
        [Serializable] class Position
        {
            public float x, y, z;
            public Vector3 Point => new Vector3(x,y,z);
        }
        [Serializable] class Prop : Position { public int id; public string model; public float scale, yaw; }
        [Serializable] class BoundsDef : Position { public float width, depth, height, tilt, yaw; }
        [Serializable] class Lamp : Position { public float power,reach; public string color; }
        [Serializable] class Layout
        {
            public Surface[] materials;
            public Prop[] props;
            public BoundsDef[] collisions;
            public Lamp[] lamps;
        }
#pragma warning restore 0649

        static T Need<T>(string path) where T : Object
        {
            var item=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!item) throw new InvalidOperationException("Missing "+path);
            return item;
        }

        static Color Paint(string code)
        {
            if(!ColorUtility.TryParseHtmlString("#"+code,out var col)) throw new FormatException(code);
            return col;
        }

        static Material GetMaterial(string key,string shaderName)
        {
            string path=Materials+key+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat)return mat;
            var shader=Shader.Find(shaderName);
            if(!shader)throw new InvalidOperationException("Missing shader "+shaderName);
            mat=new Material(shader){name=key};
            AssetDatabase.CreateAsset(mat,path);
            return mat;
        }

        static Material Lit(string key, string texture, Color tint, float roughness, float metal=0, float glow=0, bool twoSided=false)
        {
            var mat=GetMaterial(key,"Universal Render Pipeline/Lit");
            mat.enableInstancing=true;
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",metal);
            mat.SetFloat("_Smoothness",1-roughness);
            bool grass=texture=="grass_bermuda_01";
            if (grass || texture=="sparse_grass")
            {
                // Dry soil and cutout foliage must not sparkle in the low sun.
                mat.SetFloat("_SpecularHighlights",0);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.SetFloat("_EnvironmentReflections",0);
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            mat.SetFloat("_Cull",twoSided||grass?0:2);
            if(grass)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_AlphaClip",1);
                mat.SetFloat("_Cutoff",.45f);
                mat.SetOverrideTag("RenderType","TransparentCutout");
                mat.renderQueue=(int)RenderQueue.AlphaTest;
            }
            if(!string.IsNullOrEmpty(texture))
            {
                var file=Surfaces+texture;
                mat.SetTexture("_BaseMap",Need<Texture2D>(file+(texture=="Workwear"||texture=="Foreman"||texture=="TruckColor"||grass?".png":".jpg")));
                var n=AssetDatabase.LoadAssetAtPath<Texture2D>(file+"_n.jpg");
                if(n)
                {
                    mat.SetTexture("_BumpMap",n);
                    mat.SetFloat("_BumpScale",.62f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            if(glow>0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",tint*glow);
                mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Dictionary<string,Material> Library(Layout map)
        {
            var library=map.materials.ToDictionary(p=>p.key,p=>Lit(p.key,p.texture,Paint(p.tint),p.rough,p.metal,p.glow));
            library.Add("pm_palette",Lit("Workwear","Workwear",Color.white,.81f));
            library.Add("ReadyLamp",Lit("ReadyLamp",null,Paint("ffd469"),.38f,0,1.35f));
            library.Add("RunLamp",Lit("RunLamp",null,Paint("59df94"),.32f,0,1.45f));
            library.Add("ForemanCloth",Lit("ForemanCloth","Foreman",Color.white,.81f));
            void Fabric(string name,string tint,float rough=.86f,float metal=0f) =>
                library.Add(name,Lit(name,null,Paint(tint),rough,metal));
            Fabric("KitCanvas","495958");
            Fabric("KitRubber","222e30");
            Fabric("KitFold","687b76");
            Fabric("KitOrange","d7652e");
            Fabric("KitLens","3a5d67",.23f,.28f);
            Fabric("BagWebbing","303938");
            Fabric("BagCanvas","616954");
            Fabric("BagHardware","a4a79b",.48f,.6f);
            Fabric("BagTape","f6b339",.56f);
            Fabric("JacketCloth","435957");
            Fabric("JacketTrim","293635");
            Fabric("JacketTape","b7c7c1",.53f);
            Fabric("GloveLeather","bd7d3c",.7f);
            Fabric("GloveGrip","303837");
            Fabric("GloveSeam","e8b464");
            library.Add("colormap",Lit("Autopark","TruckColor",Paint("e5e9e9"),.51f,.18f));
            library.Add("plastic_crate_02",Lit("Crate","plastic_crate_02",Color.white,.73f));
            library.Add("barrel_03",Lit("Drum","barrel_03",Color.white,.59f,.27f));
            library.Add("tree_small_02_branches",Lit("Branches","tree_small_02_branch",Color.white,.85f,0,0,true));
            library.Add("tree_small_02_trunk",Lit("BarkScan","tree_small_02",Color.white,.89f,0,0,true));
            library.Add("tree_small_02_leaves",Lit("Leaf","tree_small_02_leaves",Paint("c5dc96"),.9f,0,0,true));
            return library;
        }

        static GameObject Import(string name,Transform parent,Dictionary<string,Material> library)
        {
            var src=Need<GameObject>(Models+name+".fbx");
            var child=(GameObject)PrefabUtility.InstantiatePrefab(src,parent);
            child.name=name;
            foreach(var r in child.GetComponentsInChildren<Renderer>(true))
            {
                var array=r.sharedMaterials;
                for(int i=0;i<array.Length;i++)
                {
                    string key=array[i] ? array[i].name : "(missing)";
                    if(!library.TryGetValue(key,out var target))
                        throw new InvalidOperationException("Unknown material "+name+" / "+r.name+" / "+key);
                    array[i]=target;
                }
                r.sharedMaterials=array;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            return child;
        }

        static GameObject SavePrefab(GameObject model, string name)
        {
            var saved=PrefabUtility.SaveAsPrefabAsset(model,Prefabs+name+".prefab");
            if(!saved)throw new InvalidOperationException("Unable to save "+name);
            Object.DestroyImmediate(model);
            return saved;
        }

        static GameObject MakeProp(string name,Dictionary<string,Material> library)
        {
            var root=new GameObject(name);
            var view=Import(name,root.transform,library);
            if(name=="Tree")
            {
                var distant=Import("TreeFar",root.transform,library);
                var lod=root.AddComponent<LODGroup>();
                lod.SetLODs(new[]{
                    new LOD(.245f,view.GetComponentsInChildren<Renderer>()),
                    new LOD(.014f,distant.GetComponentsInChildren<Renderer>())});
                lod.RecalculateBounds();
            }
            return SavePrefab(root,name);
        }

        static Transform Group(string name, Transform parent=null)
        {
            var group=new GameObject(name).transform;
            group.SetParent(parent,false);
            return group;
        }

        static YardCase ServiceBox(Transform anchor,int id,GameObject basket,Dictionary<string,Material> library,YardWorker actor)
        {
            var supply=anchor.gameObject.AddComponent<YardCase>();
            supply.id=id;
            supply.basket=basket;
            var model=Import("ServiceCase",anchor,library);
            var items=model.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>r.name);
            supply.cover=items["Cover"].transform;
            supply.metal=items["Chest"];
            supply.wire=items["WireCoil"].gameObject;
            supply.bulbs=Enumerable.Range(1,2).Select(i=>items["Bulb"+i].gameObject).ToArray();
            supply.bolts=Enumerable.Range(1,4).Select(i=>items["Bolt"+i].gameObject).ToArray();
            supply.SetMetal(true);
            var arm=Import("Grip",anchor,library);
            supply.reach=arm.transform;
            supply.reach.localRotation=Quaternion.Euler(0,180,0)*actor.body.transform.localRotation;
            supply.reach.localScale=Vector3.one/anchor.localScale.x;
            supply.contact=arm.GetComponentsInChildren<Transform>().Single(t=>t.name=="CaseTouch");
            supply.glove=arm.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name=="Gloves");
            supply.cuff=arm.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name=="Sleeves");
            supply.reachClip=AssetDatabase.LoadAllAssetsAtPath(Models+"Grip.fbx").OfType<AnimationClip>().Single(c=>c.name=="reach");
            if (arm.TryGetComponent<Animator>(out var anim))
            {
                anim.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
            }
            arm.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(arm.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(arm);
            var latch=anchor.gameObject.AddComponent<AudioSource>();
            latch.playOnAwake=false;
            latch.spatialBlend=1;
            latch.rolloffMode=AudioRolloffMode.Linear;
            latch.maxDistance=10f;
            latch.clip=supply.latch=Need<AudioClip>(Art+"Audio/latch.wav");
            PrefabUtility.RecordPrefabInstancePropertyModifications(basket);
            return supply;
        }

        static YardWalk.Section BuildEnvironment(Layout map,Dictionary<string,Material> library,YardWalk walk,
            Dictionary<string,GameObject> prefabs,bool west)
        {
            string suffix=west?"17005":"";
            var root=Group(west?"17005   •   Склад слева":"17002   •   Склад справа");
            var section=new YardWalk.Section{root=root.gameObject};
            var yard=Group("17   •   Сборочный цех",root);
            var architecture=Import("Yard"+suffix,yard,library);
            var meshes=architecture.GetComponentsInChildren<MeshRenderer>();
            var gate=meshes.Single(r=>r.name=="Gate_17");
            var bounds=meshes.Single(r=>r.name=="South_Arrival").bounds;
            Debug.Log("[Yard17] gate "+gate.bounds.center+" apron "+bounds.size);
            if(Mathf.Abs(bounds.size.x-170f)>.1f)
                throw new InvalidOperationException("Incorrect FBX scale");
            if(gate.bounds.center.z<0)yard.rotation=Quaternion.Euler(0,180,0);
            if(meshes.Single(r=>r.name==(west?"West_Depot":"East_Depot")).bounds.center.x*(west?-1:1)<0)
                throw new InvalidOperationException("Mirrored factory");
            section.original=gate;
            section.works=Import("GateWorks"+suffix,yard,library).GetComponentInChildren<MeshRenderer>();
            gate.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
            var scenery=Group("Оборудование и двор",root);
            var landscape=Group("Деревья",root);
            foreach(var p in map.props)
            {
                var parent=p.model=="Tree"?landscape:scenery;
                if (p.id==17)
                {
                    section.boxPosition=p.Point;
                    section.boxRotation=Quaternion.Euler(0,180-p.yaw,0);
                    if (west) continue;
                }
                var anchor=p.id==17?Group("Ящик 17"):parent;
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[p.model],anchor);
                var tr=p.id==17?anchor:instance.transform;
                tr.SetPositionAndRotation(p.Point,Quaternion.Euler(0,180-p.yaw,0));
                tr.localScale=Vector3.one*p.scale;
                if (p.id==17) walk.supply=ServiceBox(tr,p.id,instance,library,walk.worker);
                else PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
            }
            var plant=Group("Сортировочная",root);
            section.stations=new YardWalk.Equipment[4];
            for(int id=0;id<=3;id++)
            {
                var s=YardStation.At(id,west);
                var item=Group(id==0?"Пульт КПП":"Линия "+id.ToString("00"),plant);
                item.position=new Vector3(s.X,0,s.Z);
                var block=item.gameObject.AddComponent<BoxCollider>();
                block.size=new Vector3(s.Width,s.Height,s.Depth);
                block.center=Vector3.up*(s.Height*.5f);
                var baseFrame=Group("Оборудование",item);
                baseFrame.localRotation=Quaternion.Euler(0,s.Sideways?(west?-90:90):180,0);
                var model=Import(id==0?"Dispatch17":"Line17",baseFrame,library);
                var machine=section.stations[id]=new YardWalk.Equipment{anchor=baseFrame};
                if(id==0) continue;
                var rollers=machine.rollers=baseFrame.gameObject.AddComponent<AudioSource>();
                rollers.playOnAwake=false;
                rollers.spatialBlend=1;
                rollers.rolloffMode=AudioRolloffMode.Linear;
                rollers.minDistance=2;
                rollers.maxDistance=11;
                rollers.volume=.8f;
                rollers.clip=Need<AudioClip>(Art+"Audio/rollers.wav");
                var parts=model.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>r.name);
                for(int n=1;n<=3;n++)
                {
                    var number=parts["Number0"+n];
                    number.enabled=n==id;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(number);
                }
                machine.lens=parts["Beacon"];
                machine.package=parts["Package"].transform;
                machine.package.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(machine.package.gameObject);
                machine.idle=library["Red"];
                machine.ready=library["ReadyLamp"];
                machine.running=library["RunLamp"];
                machine.lens.sharedMaterial=machine.idle;
                PrefabUtility.RecordPrefabInstancePropertyModifications(machine.lens);
            }
            var boxes=Group("Границы и поверхности",root);
            foreach(var c in map.collisions)
            {
                var item=Group(c.tilt!=0?"Лестница":"Преграда "+boxes.childCount,boxes);
                item.SetPositionAndRotation(c.Point, Quaternion.Euler(c.tilt,-c.yaw,0));
                item.gameObject.AddComponent<BoxCollider>().size=new Vector3(c.width,c.height,c.depth);
            }
            var lights=Group("Освещение помещений",root);
            foreach (var l in map.lamps)
            {
                var lamp=Group("Цех "+lights.childCount,lights).gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.range=l.reach;
                lamp.intensity=l.power*2.14f;
                lamp.color=Paint(l.color);
                lamp.transform.position=l.Point;
            }
            if (section.boxPosition==Vector3.zero) throw new InvalidOperationException("Missing case anchor");
            root.gameObject.SetActive(!west);
            return section;
        }

        static AnimatorController Motion(string model)
        {
            string path=Prefabs+(model=="Worker"?"Workwear":model)+".controller";
            var ac=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(!ac)ac=AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm=ac.layers[0].stateMachine;
            var clips=AssetDatabase.LoadAllAssetsAtPath(Models+model+".fbx")
                .OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
            var keys=new List<string>{"idle","walk","run","wave","carry"};
            if(model=="Worker")
            {
                clips=clips.Concat(AssetDatabase.LoadAllAssetsAtPath(Models+"Locomotion.fbx")
                    .OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__"))).ToArray();
                // A skeleton-only FBX can lose the Armature node. Reject an apparent
                // success if a movement clip would bind to the root instead of the hips.
                string[] Tracks(string name)=>AnimationUtility.GetCurveBindings(clips.Single(c=>c.name==name))
                    .Where(b=>b.type==typeof(Transform) && b.path.EndsWith("Hips",StringComparison.Ordinal)).Select(b=>b.path).Distinct().ToArray();
                var idle=Tracks("idle");
                if(idle.Length==0 || !idle.SequenceEqual(Tracks("prone")) || !idle.SequenceEqual(Tracks("jump")))
                    throw new InvalidOperationException("Locomotion hips binding differs from the worker: "+string.Join(",",idle)+" / "+string.Join(",",Tracks("prone")));
                keys.AddRange(new[]{"jump","land","crouch","sneak","prone","crawl","lie","rise","lower","stand","liefull","risefull"});
            }
            Debug.Log("[Yard17] FBX clips "+string.Join(", ",clips.Select(c=>c.name)));
            int i=0;
            foreach(var key in keys)
            {
                var clip=clips.Single(c=>c.name==key);
                var s=sm.states.Select(cs=>cs.state).FirstOrDefault(s=>s.name==key);
                if(!s)s=sm.AddState(key,new Vector3(350,25+65*i,0));
                s.motion=clip;
                s.writeDefaultValues=true;
                if(i==0)sm.defaultState=s;
                EditorUtility.SetDirty(s);
                i++;
            }
            EditorUtility.SetDirty(sm);
            EditorUtility.SetDirty(ac);
            return ac;
        }

        static CharacterController Capsule(GameObject root)
        {
            var c=root.AddComponent<CharacterController>();
            c.height=1.79f;
            c.center=Vector3.up*.90f;
            c.radius=.304f;
            c.skinWidth=.036f;
            c.stepOffset=.29f;
            c.minMoveDistance=0;
            c.slopeLimit=49;
            var feet=root.AddComponent<AudioSource>();
            feet.playOnAwake=false;
            feet.spatialBlend=.94f;
            feet.rolloffMode=AudioRolloffMode.Linear;
            feet.minDistance=3.6f;
            feet.maxDistance=16;
            feet.dopplerLevel=0;
            feet.clip=Need<AudioClip>(Art+"Audio/step.wav");
            root.AddComponent<YardFootsteps>();
            return c;
        }

        static SkinnedMeshRenderer BindSkin(YardWorker worker,GameObject imported,string part,string name)
        {
            var mesh=imported.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name==part);
            var bones=worker.skin.bones.Where(t=>t).ToDictionary(t=>t.name);
            var copy=Group(name,worker.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
            copy.transform.SetPositionAndRotation(worker.skin.transform.position,worker.skin.transform.rotation);
            copy.transform.localScale=worker.skin.transform.lossyScale;
            copy.sharedMesh=mesh.sharedMesh;
            copy.sharedMaterials=mesh.sharedMaterials;
            copy.bones=mesh.bones.Select(b=>bones[b.name]).ToArray();
            copy.rootBone=worker.skin.rootBone;
            copy.localBounds=worker.skin.localBounds;
            copy.updateWhenOffscreen=true;
            copy.enabled=false;
            return copy;
        }

        static YardWorker Crew(Dictionary<string,Material> library)
        {
            var root=new GameObject("Рабочий");
            root.layer=2;
            Capsule(root);
            var worker=root.AddComponent<YardWorker>();
            var body=Import("Worker",root.transform,library);
            var rig=body.GetComponent<Animator>();
            if(!rig)rig=body.AddComponent<Animator>();
            rig.runtimeAnimatorController=Motion("Worker");
            rig.applyRootMotion=false;
            rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            worker.body=rig;
            var skins=body.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var renderer in skins)
            {
                renderer.updateWhenOffscreen=true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            var skin=worker.skin=skins.Single(s=>s.name=="Workwear");
            worker.jacket=skins.Single(s=>s.name=="Jacket");
            worker.backpack=skins.Single(s=>s.name=="Backpack");
            var ankle=skin.bones.First(b=>b.name.EndsWith("LeftFoot"));
            var toe=skin.bones.First(b=>b.name.EndsWith("LeftToeBase"));
            Vector3 axis=Vector3.ProjectOnPlane(toe.position-ankle.position,Vector3.up);
            Debug.Log("[Yard17] worker rest "+skin.bounds+" toe "+axis.ToString("F4")+" bones "+skin.bones.Length);
            if(axis.sqrMagnitude>.0001f)body.transform.rotation=Quaternion.FromToRotation(axis.normalized,Vector3.forward)*body.transform.rotation;
            var foreman=Import("Foreman",null,library);
            worker.foreman=BindSkin(worker,foreman,"Workwear","Мастер участка");
            Object.DestroyImmediate(foreman);
            var fieldKit=Import("FieldKit",null,library);
            worker.overvest=BindSkin(worker,fieldKit,"Overvest","Жилет");
            worker.dryCase=BindSkin(worker,fieldKit,"DryCase","Гермочехол");
            worker.visor=BindSkin(worker,fieldKit,"Visor","Очки и наушники");
            worker.visor.enabled=true;
            Object.DestroyImmediate(fieldKit);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            PrefabUtility.RecordPrefabInstancePropertyModifications(body.transform);
            var npc=(GameObject)PrefabUtility.InstantiatePrefab(SavePrefab(root,"Worker"));
            npc.transform.SetPositionAndRotation(new Vector3(1.29f,.015f,6.45f),Quaternion.Euler(0,191,0));
            var actor=npc.GetComponent<YardWorker>();
            actor.route=new[]{new Vector3(2.45f,0,13), new Vector3(1.7f,0,23.5f),
                new Vector3(-1.65f,0,24),new Vector3(-1.9f,0,14.4f),new Vector3(1.29f,0,6.45f)};
            PrefabUtility.RecordPrefabInstancePropertyModifications(npc.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
            return actor;
        }

        static void LightScene()
        {
            var sky=GetMaterial("Clouds","Skybox/Cubemap");
            var environment=Need<Cubemap>(Surfaces+"Kloofendal.hdr");
            sky.SetTexture("_Tex",environment);
            sky.SetFloat("_Exposure",.88f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox=sky;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Paint("b2c7d7");
            RenderSettings.ambientEquatorColor=Paint("8b9292");
            RenderSettings.ambientGroundColor=Paint("777365");
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=environment;
            RenderSettings.reflectionIntensity=.36f;
            RenderSettings.fog=true;
            RenderSettings.fogColor=Paint("b9c9cc");
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.0053f;
            var lighting=Group("Свет");
            var sun=Group("Дневной свет",lighting).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.LookRotation(new Vector3(.79f,-1.035f,.73f));
            sun.color=Paint("ffe8ca");
            sun.intensity=2.58f;
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.91f;
            sun.shadowBias=.04f;
            sun.shadowNormalBias=.25f;
            RenderSettings.sun=sun;
            var hum=Group("Гул цеха").gameObject.AddComponent<AudioSource>();
            hum.transform.position=new Vector3(1f,3.8f,36f);
            hum.playOnAwake=true;
            hum.loop=true;
            hum.volume=.85f;
            hum.spatialBlend=1;
            hum.dopplerLevel=0;
            hum.minDistance=9;
            hum.maxDistance=49;
            hum.rolloffMode=AudioRolloffMode.Linear;
            hum.clip=Need<AudioClip>(Art+"Audio/room.wav");
            var v=Group("Тон и свет",lighting).gameObject.AddComponent<Volume>();
            v.isGlobal=true;
            v.sharedProfile=Need<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
        }

        static YardHands HandCamera(Camera main,YardWorker actor,Dictionary<string,Material> library)
        {
            int layer=LayerMask.NameToLayer("Hands");
            if(layer<0)throw new InvalidOperationException("Missing Hands layer");
            main.cullingMask &= ~(1<<layer);
            var root=new GameObject("Руки рабочего");
            root.transform.SetParent(main.transform,false);
            var overlay=root.AddComponent<Camera>();
            overlay.cullingMask=1<<layer;
            overlay.nearClipPlane=.025f;
            overlay.farClipPlane=2.3f;
            overlay.fieldOfView=54f;
            overlay.clearFlags=CameraClearFlags.Depth;
            var layerData=overlay.GetUniversalAdditionalCameraData();
            layerData.renderType=CameraRenderType.Overlay;
            if(!layerData.clearDepth)throw new InvalidOperationException("Hands must clear world depth");
            main.GetUniversalAdditionalCameraData().cameraStack.Add(overlay);
            var hands=root.AddComponent<YardHands>();
            var model=Import("Hands",root.transform,library);
            model.transform.localRotation=actor.body.transform.localRotation;
            model.transform.localPosition=Vector3.down*1.51f;
            var rig=model.GetComponent<Animator>();
            if(!rig)rig=model.AddComponent<Animator>();
            hands.rig=rig;
            rig.runtimeAnimatorController=Motion("Hands");
            rig.applyRootMotion=false;
            rig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.gameObject.layer=layer;
                renderer.updateWhenOffscreen=true;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                if(renderer.name=="Sleeves")hands.sleeves=renderer;
                if(renderer.name=="Gloves")hands.gloves=renderer;
            }
            root.SetActive(false);
            return hands;
        }

        static YardWalk CameraRig(YardWorker actor,Dictionary<string,Material> library)
        {
            var eye=Group("Обзор двора");
            eye.gameObject.tag="MainCamera";
            var cam=eye.gameObject.AddComponent<Camera>();
            eye.gameObject.AddComponent<AudioListener>();
            cam.nearClipPlane=.045f;
            cam.farClipPlane=210f;
            cam.fieldOfView=46f;
            cam.allowHDR=true;
            cam.clearFlags=CameraClearFlags.Skybox;
            var data=cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=AntialiasingQuality.High;
            eye.SetPositionAndRotation(new Vector3(0,1.655f,0), Quaternion.Euler(-3.87f,0,0));
            var root=new GameObject("Наблюдатель");
            root.layer=2;
            root.transform.position=Vector3.up*.025f;
            Capsule(root);
            var controller=root.AddComponent<YardWalk>();
            controller.view=cam;
            controller.worker=actor;
            controller.hands=HandCamera(cam,actor,library);
            controller.lettering=Need<Font>(Art+"RussoOne-Regular.ttf");
            var coop=root.AddComponent<YardCoop>();
            coop.prefab=Need<GameObject>(Prefabs+"Worker.prefab");
            BindCampaign(coop,library);
            return controller;
        }

        [MenuItem("Sdvig/Rebuild Yard 17 from source art")]
        public static void Assemble()
        {
            if(!Application.isBatchMode && !EditorUtility.DisplayDialog("Двор 17",
                "Пересобрать сцену и материалы из исходной модели? Ручные правки сцены и префабов будут заменены.","Пересобрать","Отмена"))return;
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var map=JsonUtility.FromJson<Layout>(Need<TextAsset>(Art+"Layout.json").text);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var library=Library(map);
            var actor=Crew(library);
            var alternative=JsonUtility.FromJson<Layout>(Need<TextAsset>(Art+"Layout17005.json").text);
            var prefabs=map.props.Concat(alternative.props).Select(p=>p.model).Distinct().ToDictionary(n=>n,n=>MakeProp(n,library));
            var walk=CameraRig(actor,library);
            walk.east=BuildEnvironment(map,library,walk,prefabs,false);
            walk.west=BuildEnvironment(alternative,library,walk,prefabs,true);
            LightScene();
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException(ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            var platform=UnityEditor.Build.NamedBuildTarget.Standalone;
            var icons=PlayerSettings.GetIconSizes(platform,IconKind.Application);
            var logo=Need<Texture2D>(Art+"Sdvig.png");
            PlayerSettings.SetIcons(platform,icons.Select(_=>logo).ToArray(),IconKind.Application);
            AssetDatabase.SaveAssets();
            Check();
        }

        [MenuItem("Sdvig/Validate Yard 17")]
        public static void Check()
        {
            if(EditorSceneManager.GetActiveScene().path!=ScenePath)
            {
                if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            var renderers=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(renderers.Any(r=>r.sharedMaterials.Any(m=>!m || m.shader.name!="Universal Render Pipeline/Lit")))
                throw new InvalidOperationException("Unmapped or missing material");
            var worker=Object.FindFirstObjectByType<YardWorker>();
            if(!worker||!worker.body||worker.body.runtimeAnimatorController.animationClips.Length<4)
                throw new InvalidOperationException("Worker is missing clips");
            var cam=Object.FindFirstObjectByType<YardWalk>();
            if(!cam || !cam.view || cam.worker!=worker)throw new InvalidOperationException("Camera binding");
            if(!worker.skin||!worker.backpack||!worker.jacket||!worker.overvest||!worker.dryCase||!worker.visor || !cam.hands||!cam.hands.sleeves||!cam.hands.gloves||
                !cam.hands.rig || cam.hands.rig.runtimeAnimatorController.animationClips.Length<4 ||
                !cam.view.GetUniversalAdditionalCameraData().cameraStack.Contains(cam.hands.GetComponent<Camera>()))
                throw new InvalidOperationException("Outfit or hand camera binding");
            if(!cam.TryGetComponent<YardCoop>(out var coop) || !coop.prefab)throw new InvalidOperationException("Network worker binding");
            if (coop.campaignArt==null || !coop.campaignArt.models || coop.campaignArt.effects.Length!=24 ||
                coop.campaignArt.effects.Any(sound=>!sound) || coop.campaignArt.materials.Any(m=>!m) ||
                coop.campaignArt.props.Length<5 || coop.campaignArt.props.Any(p=>!p))
                throw new InvalidOperationException("Missing campaign art");
            coop.campaignArt.ValidateGeometry();
            foreach(var section in new[]{cam.east,cam.west})
                if(section.stations==null || section.stations.Length!=4 || section.stations.Any(m=>!m.anchor) ||
                    section.stations.Skip(1).Any(m=>!m.rollers || !m.rollers.clip || !m.lens || !m.package || m.package.gameObject.activeSelf || !m.running))
                    throw new InvalidOperationException("Missing sorting machines");
            if(!worker.foreman || !cam.supply || !cam.worksGate || !cam.originalGate ||
                !cam.east.root || !cam.west.root || !cam.west.original || !cam.west.works ||
                cam.west.root.activeSelf || !cam.east.root.activeSelf || cam.west.boxPosition.x<=0 || cam.east.boxPosition.x>=0 ||
                worker.foreman.sharedMesh==worker.skin.sharedMesh || !worker.foreman.bones.All(b=>b && b.IsChildOf(worker.body.transform)) ||
                worker.skin.enabled==worker.foreman.enabled || cam.worksGate.enabled==cam.originalGate.enabled ||
                cam.supply.metal.enabled==cam.supply.basket.activeSelf ||
                cam.supply.bolts.Length!=4 || cam.supply.bulbs.Length!=2 || !cam.supply.cover ||
                !cam.supply.contact || !cam.supply.glove || !cam.supply.cuff || !cam.supply.reachClip || cam.supply.Reaching)
                throw new InvalidOperationException("Missing replacement art or invalid binding");
            if (Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Count(a=>a.clip)!=7)
                throw new InvalidOperationException("Missing yard ambience, rollers or footstep audio");
            Physics.SyncTransforms();
            if(Physics.Raycast(new Vector3(0,1.55f,0),Vector3.forward,35,1))
                throw new InvalidOperationException("Gate is blocked");
            if(!Physics.Raycast(new Vector3(-7,1.55f,16),Vector3.forward,10,1))
                throw new InvalidOperationException("West facade collider");
            Debug.Log("[Yard17] PASS scene / renderers "+renderers.Length+" / colliders "+Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length);
        }

        public static void Windows()
        {
            Check();
            string outDir=Environment.GetEnvironmentVariable("SDVIG_YARD_OUT");
            if(string.IsNullOrEmpty(outDir))outDir=Path.GetFullPath("Builds/Windows");
            Directory.CreateDirectory(outDir);
            var report=SettlementCampaignBuild.Build(new BuildPlayerOptions{
                target=BuildTarget.StandaloneWindows64,
                scenes=new[]{ScenePath},
                locationPathName=Path.Combine(outDir,"SdvigYard.exe"),
                options=BuildOptions.StrictMode
            });
            Debug.Log("[Yard17] "+report.summary.result+" / bytes "+report.summary.totalSize+" / errors "+report.summary.totalErrors);
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Windows build failed");
        }

        public static void AssembleAndBuild()
        {
            Assemble();
            Windows();
        }
    }
}

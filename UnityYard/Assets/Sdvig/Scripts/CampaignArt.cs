using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    [Serializable] public sealed class CampaignArt
    {
        public Material[] materials;
        public GameObject[] props;
        public AudioClip[] effects;
        public TextAsset models;
        public Shader worldType;
#if UNITY_EDITOR
        public void ValidateGeometry()=>CampaignLibrary.ValidateGeometry(models);
#endif
    }

    // Geometry, palette and poses are baked from the project's own artwork by export_campaign.mjs.
    // Only materialized assets are cached. Actor instances share their meshes.
    internal sealed class CampaignLibrary : IDisposable
    {
#pragma warning disable 0649
        [Serializable] class Batch { public string key; public float[] data; }
        [Serializable] class Group { public string key; public Batch[] batches; }
        [Serializable] class Selection { public int[] indices; }
        [Serializable] class Table { public Selection[] deps; public int[] palette; public Batch[] shapes; public Group[] groups; }
#pragma warning restore 0649
        readonly Dictionary<string,Group> catalog=new Dictionary<string,Group>();
        readonly Dictionary<string,float[]> shapes=new Dictionary<string,float[]>();
        readonly Dictionary<string,Mesh> prepared=new Dictionary<string,Mesh>();
        readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        readonly Dictionary<string,GameObject> props=new Dictionary<string,GameObject>();
        readonly Dictionary<string,AudioClip> sounds=new Dictionary<string,AudioClip>();
        readonly Material painted,lettering;
        readonly Dictionary<string,Material> enamels=new Dictionary<string,Material>();
        Font atlas;
        readonly Texture2D palette;
        readonly Selection[] dependencies;
        public Material Mat(string name)=>materials[name];
        public GameObject Prop(string name)=>props[name];
        public AudioClip Sound(string name)=>sounds.TryGetValue(name,out var clip)?clip:null;
        public CampaignLibrary(CampaignArt art)
        {
            lettering=new Material(art.worldType){name="Вывески"};
            foreach(var m in art.materials)materials[m.name]=m;
            foreach(var p in art.props)props[p.name]=p;
            foreach(var clip in art.effects)sounds[clip.name]=clip;
            var data=JsonUtility.FromJson<Table>(art.models.text);
            foreach(var part in data.groups)catalog.Add(part.key,part);
            foreach(var shape in data.shapes)shapes.Add(shape.key,shape.data);
            dependencies=data.deps;
            palette=new Texture2D(data.palette.Length,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var colors=Array.ConvertAll(data.palette,n=>new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255));
            palette.SetPixels32(colors);
            palette.Apply(false,true);
            painted=new Material(Mat("BagWebbing")){name="Палитра мастерской"};
            painted.SetColor("_BaseColor",Color.white);
            painted.SetTexture("_BaseMap",palette);
            painted.SetFloat("_Smoothness",.36f);
            painted.SetFloat("_Metallic",.13f);
        }
        void RefreshAtlas(Font font)
        {
            if(font==atlas)lettering.mainTexture=font.material.mainTexture;
        }
        public Material Lettering(Font font)
        {
            if(!atlas)
            {
                atlas=font;
                Font.textureRebuilt+=RefreshAtlas;
                font.RequestCharactersInTexture("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ0123456789 ·№–-",72);
            }
            RefreshAtlas(font);
            return lettering;
        }
        public static Transform Root(Transform parent,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        static (List<Vector3> vertices,List<Vector3> normals,List<Vector2> uv,List<int> indices)
            BuildGeometry(Group part,Dictionary<string,float[]> shapes,int paletteWidth)
        {
            var vertices=new List<Vector3>();
            var normals=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            foreach(var batch in part.batches)
            {
                var shape=shapes[batch.key];
                float[] d=batch.data;
                for(int j=0;j<d.Length;j+=17)
                {
                    var m=new Matrix4x4();
                    for(int a=0;a<16;a++)m[a]=d[j+a];
                    // Server Z points south. Include that reflection in both the
                    // normal transform and winding, even for mirrored instances.
                    m.SetRow(2,-m.GetRow(2));
                    bool reverse=m.determinant<0;
                    var n=m.inverse.transpose;
                    var coord=new Vector2((d[j+16]+.5f)/paletteWidth,.5f);
                    int first=vertices.Count;
                    for(int i=0;i<shape.Length;i+=6)
                    {
                        var p=m.MultiplyPoint3x4(new Vector3(shape[i],shape[i+1],shape[i+2]));
                        var v=n.MultiplyVector(new Vector3(shape[i+3],shape[i+4],shape[i+5])).normalized;
                        vertices.Add(p);
                        normals.Add(v);
                        uv.Add(coord);
                    }
                    for(int i=first;i<vertices.Count;i+=3)
                    {
                        indices.Add(i);
                        indices.Add(i+(reverse?2:1));
                        indices.Add(i+(reverse?1:2));
                    }
                }
            }
            return (vertices,normals,uv,indices);
        }

#if UNITY_EDITOR
        // Check the actual buffers sent to Unity, including every instance transform.
        internal static void ValidateGeometry(TextAsset source)
        {
            var data=JsonUtility.FromJson<Table>(source.text);
            var primitives=new Dictionary<string,float[]>();
            foreach(var shape in data.shapes)primitives.Add(shape.key,shape.data);
            int total=0;
            foreach(var part in data.groups)
            {
                var g=BuildGeometry(part,primitives,data.palette.Length);
                int start=total;
                for(int i=0;i<g.indices.Count;i+=3)
                {
                    int a=g.indices[i],b=g.indices[i+1],c=g.indices[i+2];
                    var face=Vector3.Cross(g.vertices[b]-g.vertices[a],g.vertices[c]-g.vertices[a]);
                    if(face.sqrMagnitude==0)continue; // Poles on the lathed primitives.
                    var normal=g.normals[a]+g.normals[b]+g.normals[c];
                    if(!(Vector3.Dot(face,normal)>0))
                        throw new InvalidOperationException($"Inverted face in {part.key}, triangle {i/3}");
                    total++;
                }
                if(total==start)throw new InvalidOperationException("Empty mesh "+part.key);
            }
            Debug.Log($"[Yard17] PASS winding / {data.groups.Length} groups / {total} faces");
        }
#endif

        Mesh Bake(string key)
        {
            if(prepared.TryGetValue(key,out var existing))return existing;
            var (vertices,normals,uv,indices)=BuildGeometry(catalog[key],shapes,palette.width);
            var mesh=new Mesh { name=key, indexFormat=vertices.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            prepared.Add(key,mesh);
            return mesh;
        }
        public Transform Piece(string key,Transform parent,int layer=0)
        {
            var t=Root(parent,key);
            t.gameObject.layer=layer;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Bake(key);
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=painted;
            if(layer!=0)r.shadowCastingMode=ShadowCastingMode.Off;
            return t;
        }
        // The nine catalogue slots retain their network identities. The last
        // entry is a visual overlay only and never participates in module lookup.
        const int WearIndex=9;
        internal static int WearStage(int wear)=>wear<=0?0:wear<35?1:wear<70?2:3;
        public static string[] Keys(Part[] parts)
        {
            var keys=new string[WearIndex+1];
            foreach(var p in parts)
            {
                if(p==null || p.id<0 || p.id>=WearIndex)continue;
                keys[p.id]=p.kind;
                if(p.id==0 && p.wear>0)keys[WearIndex]="wear/"+p.kind+"/"+WearStage(p.wear);
            }
            return keys;
        }
        Material Enamel(string key)
        {
            if(string.IsNullOrEmpty(key))return painted;
            if(enamels.TryGetValue(key,out var existing))return existing;
            Color32 tint=key switch
            {
                "foundry"=>new Color32(255,111,58,255),
                "watch"=>new Color32(88,207,222,255),
                "dispatch"=>new Color32(255,198,79,255),
                "drum"=>new Color32(244,119,100,255),
                "lightkit"=>new Color32(120,226,180,255),
                "heavykit"=>new Color32(147,171,255,255),
                _=>new Color32(255,255,255,255)
            };
            if(tint.r==255 && tint.g==255 && tint.b==255)return painted;
            var enamel=new Material(painted){name="Эмаль · "+key};
            enamel.SetColor("_BaseColor",tint);
            enamels.Add(key,enamel);
            return enamel;
        }
        public Transform Rig(string[] keys,Transform parent,int layer=0)
        {
            string style=keys[0];
            string family=style switch
            {
                "victoria"=>"ks-k",
                "compact" or "forsa"=>"ks-k",
                "granit" or "rubezh"=>"ks-m",
                "promyslovik"=>"ks-d",
                _=>style
            };
            string variant=keys[4] switch
            {
                "drum"=>"double","lightkit"=>"slim","heavykit"=>"standard",_=>keys[4]
            };
            bool special=keys[8] is "foundry" or "watch" or "dispatch";
            string Resolve(int slot)=>slot switch
            {
                0=>family,4=>variant,8 when special=>"frost",_=>keys[slot]
            };
            var root=family=="shift"?Piece("shift",parent,layer):Root(parent,style=="victoria"?"shift":"Комплект");
            var wearParent=root;
            if(style=="shift")
            {
                wearParent=Piece("shift-slide",root,layer);
                Piece("4/shift",root,layer);
            }
            void Decorate(string key,string enamel,float x=0,float y=0,float scale=1)
            {
                if(!catalog.ContainsKey(key))return;
                var part=Piece(key,root,layer);
                part.localPosition=new Vector3(x,y,0);
                part.localScale=Vector3.one*scale;
                if(enamel!=null)part.GetComponent<MeshRenderer>().sharedMaterial=Enamel(enamel);
            }
            string finish=special?keys[8]:null;
            bool custom=family!=style;
            bool small=style=="victoria";
            string coat=Resolve(8)??"coal";
            if(custom)
            {
                string fit=keys[1]=="swift"?"swift":"fort";
                Decorate("shell/"+style+"/"+(small?"":fit+"/")+coat,finish);
                if(small && fit=="swift")Decorate("1/victoria/swift",finish);
                if(keys[2]=="loop")Decorate("2/"+style+"/loop",finish);
                if(!small && string.IsNullOrEmpty(keys[5]))Decorate("trim/"+style,null,fit=="swift"?-.81f:0);
                if(!string.IsNullOrEmpty(keys[4]))
                    Decorate("4/"+style+"/"+keys[4]+"/"+coat,finish);
            }
            if(style!="shift")
            {
                for(int i=0;i<dependencies.Length;i++)
                {
                    if(string.IsNullOrEmpty(keys[i]))continue;
                    if(custom && (i is 0 or 1 or 2 or 4))continue;
                    var k=i+"/"+string.Join("/",Array.ConvertAll<int,string>(dependencies[i].indices,Resolve));
                    if(small)
                    {
                        if(i==3 || i==7)Decorate(k,finish,.09f,.024f,.44f);
                        if(i==5)Decorate(k,finish,keys[1]=="swift"?.341f:-.081f,0,.52f);
                        if(i==6)Decorate(k,finish,.048f,-.103f,.46f);
                        continue;
                    }
                    if(custom && (i==5 || i==6))
                    {
                        float dx=style switch {"granit"=>-.20f,"rubezh"=>1.07f,"promyslovik"=>.49f,_=>0};
                        Decorate(k,finish,i==5?dx:.44f*dx,style=="promyslovik" && i==6?.15f:0);
                        continue;
                    }
                    Decorate(k,i==4 && variant!=keys[4]?keys[4]:finish);
                }
            }
            if(keys.Length>WearIndex && keys[WearIndex]!=null && catalog.ContainsKey(keys[WearIndex]))
                Piece(keys[WearIndex],wearParent,layer);
            return root;
        }
        public void Dispose()
        {
            foreach(var m in prepared.Values)Object.Destroy(m);
            prepared.Clear();
            Font.textureRebuilt-=RefreshAtlas;
            foreach(var m in enamels.Values)Object.Destroy(m);
            enamels.Clear();
            Object.Destroy(lettering);
            Object.Destroy(painted);
            Object.Destroy(palette);
        }
    }
}

using System;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace Sdvig.Yard
{

    // One coordinate conversion for the level, actors, doors and signs. Server Z points south.
    internal sealed class SectorGeometry
    {
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector3> normals=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly Dictionary<string,List<int>> faces=new Dictionary<string,List<int>>();
        readonly CampaignLibrary art;
        readonly Transform root;
        readonly List<Mesh> meshes;
        readonly Font font;

        public SectorGeometry(CampaignLibrary art,Transform root,List<Mesh> meshes,Font font)
        {this.art=art;this.root=root;this.meshes=meshes;this.font=font;}

        public static Vector3 P(float x,float y,float z)=>new Vector3(x,y,-z);
        public static Quaternion Turn(float radians)=>Quaternion.Euler(0,radians*Mathf.Rad2Deg,0);

        List<int> Triangles(string key)
        {
            if(!faces.TryGetValue(key,out var ids))faces.Add(key,ids=new List<int>());
            return ids;
        }
        public void Triangle(string key,Vector3 a,Vector3 b,Vector3 c,bool below=false)
        {
            Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
            var ids=Triangles(key);
            void V(Vector3 p){ids.Add(vertices.Count); vertices.Add(p); normals.Add(normal);uv.Add(new Vector2(p.x,p.z)/3f);}
            if((normal.y<0)!=below){normal=-normal; V(c);V(b);V(a);}
            else {V(a);V(b);V(c);}
        }
        void Face(List<int> ids,Vector3 center,Vector3 u,Vector3 v,Vector3 normal,float w,float h)
        {
            int a=vertices.Count;
            vertices.Add(center-u-v);vertices.Add(center+u-v);vertices.Add(center+u+v);vertices.Add(center-u+v);
            for(int i=0;i<4;i++)normals.Add(normal);
            uv.Add(Vector2.zero);uv.Add(new Vector2(w,0));uv.Add(new Vector2(w,h));uv.Add(new Vector2(0,h));
            ids.Add(a);ids.Add(a+1);ids.Add(a+2);ids.Add(a);ids.Add(a+2);ids.Add(a+3);
        }
        public void Box(string key,Vector3 p,float w,float h,float d,Quaternion rotation=default)
        {
            if(w<=.001f||h<=.001f||d<=.001f)return;
            if(rotation.Equals(default(Quaternion)))rotation=Quaternion.identity;
            var x=rotation*Vector3.right;
            var y=rotation*Vector3.up;
            var z=rotation*Vector3.forward;
            var i=x*(w*.5f);var j=y*(h*.5f);var k=z*(d*.5f);
            var f=Triangles(key);
            float tile=key=="Brick" || key=="ShadowBrick"?2.25f:key=="Apron" || key=="Verge"?4.5f:3f;
            w/=tile;h/=tile;d/=tile;
            Face(f,p+k,i,j,z,w,h);Face(f,p-k,-i,j,-z,w,h);
            Face(f,p+i,-k,j,x,d,h);Face(f,p-i,k,j,-x,d,h);
            Face(f,p+j,i,-k,y,w,d);Face(f,p-j,i,k,-y,w,d);
        }
        public void Box(string key,float x,float y,float z,float w,float h,float d) => Box(key,P(x,y,z),w,h,d);
        public void Column(string key,Vector3 foot,float height,float from,float to,int sides=16,bool bottom=false)
        {
            Vector3 top=foot+Vector3.up*height;
            for(int i=0;i<sides;i++)
            {
                float a=i*2*Mathf.PI/sides,b=(i+1)*2*Mathf.PI/sides;
                var u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var v=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                // A flared wall faces down. Terrain triangles default to facing up.
                Triangle(key,foot+u*from,top+u*to,top+v*to,to>from);
                Triangle(key,foot+u*from,top+v*to,foot+v*from,to>from);
                if(bottom)Triangle(key,foot,foot+u*from,foot+v*from,true);
                Triangle(key,top,top+v*to,top+u*to);
            }
        }
        public void Rail(string key,Vector3 a,Vector3 b,float size)
        {
            Box(key,(a+b)/2,size,size,(a-b).magnitude,Quaternion.LookRotation(b-a));
        }
        public void Sign(string text,Vector3 p,float w,float h,Quaternion rot,string color="Green",bool board=true)
        {
            if(board)
            {
                Box("Iron",p,w+.11f,h+.1f,.09f,rot);
                Box(color,p+rot*Vector3.back*.053f,w,h,.035f,rot);
            }
            var go=CampaignLibrary.Root(root,text);
            go.position=p+rot*Vector3.back*.09f;
            go.rotation=rot;
            var tm=go.gameObject.AddComponent<TextMesh>();
            tm.font=font;
            tm.anchor=TextAnchor.MiddleCenter;
            tm.alignment=TextAlignment.Center;
            tm.fontSize=72;
            tm.characterSize=Mathf.Min(h*.122f,w*1.17f/Mathf.Max(1,text.Length*7.2f));
            tm.text=text;
            tm.color=new Color(1,.95f,.796f);
            var r=go.GetComponent<MeshRenderer>();
            r.sharedMaterial=art.Lettering(font);
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
        }
        public GameObject Flush(string name)
        {
            if(vertices.Count==0)return null;
            var mesh=new Mesh{name=name,indexFormat=vertices.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
            mesh.subMeshCount=faces.Count;
            var mats=new Material[faces.Count];
            int sub=0;
            foreach(var f in faces)
            {
                mats[sub]=art.Mat(f.Key);
                mesh.SetTriangles(f.Value,sub++,false);
            }
            mesh.RecalculateBounds();mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            var go=CampaignLibrary.Root(root,name).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials=mats;
            vertices.Clear();normals.Clear();uv.Clear();faces.Clear();
            return go;
        }
    }
}

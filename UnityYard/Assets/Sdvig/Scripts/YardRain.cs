using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    // A single dynamic mesh in world coordinates. The same floor plan as the roof builder
    // clips each streak, so rain is still visible through a doorway while standing indoors.
    internal sealed class YardRain : IDisposable
    {
        const int Count=1550;
        readonly Vector3[] vertices=new Vector3[Count*4];
        readonly Vector2[] origins=new Vector2[Count];
        readonly int[] indices=new int[Count*6];
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer renderer;
        readonly Bounds[] exactShelters;
        Sector plan;
        float[,] heights;
        bool west;
        static bool Inside(Point[] poly,float x,float z)
        {
            bool inside=false;
            for(int i=0,j=poly.Length-1;i<poly.Length;j=i++)
            {
                var a=poly[i];var b=poly[j];
                if((a.z>z)!=(b.z>z) && x<a.x+(b.x-a.x)*(z-a.z)/(b.z-a.z))inside=!inside;
            }
            return inside;
        }
        public void SetPlan(Sector site,bool isWest)
        {
            west=isWest;
            if(plan==site)return;
            plan=site;
            heights=null;
            if(site==null || site.id<0)return;
            int w=Mathf.CeilToInt(site.width*2),h=Mathf.CeilToInt(site.depth*2);
            heights=new float[Mathf.Min(1024,w),Mathf.Min(1024,h)];
            void Roof(float l,float r,float front,float rear,float y,Point[] outline=null)
            {
                int top=Mathf.Min(heights.GetLength(0),Mathf.CeilToInt(r*2));
                int end=Mathf.Min(heights.GetLength(1),Mathf.CeilToInt(rear*2));
                for(int i=Mathf.Max(0,(int)(l*2));i<top;i++)
                    for(int j=Mathf.Max(0,(int)(front*2));j<end;j++)
                        if(outline==null || Inside(outline,i*.5f+.25f,j*.5f+.25f))
                            heights[i,j]=Mathf.Max(y,heights[i,j]);
            }
            foreach(var bay in site.bays)
            {
                if(bay.id>10 || bay.points==null || bay.points.Length<3)continue;
                float l=w,r=0,front=h,rear=0;
                foreach(var point in bay.points)
                {
                    l=Mathf.Min(l,point.x);r=Mathf.Max(r,point.x);
                    front=Mathf.Min(front,point.z);rear=Mathf.Max(rear,point.z);
                }
                Roof(l,r,front,rear,5.21f,bay.points);
            }
            if(site.district?.buildings!=null)
                foreach(var b in site.district.buildings)Roof(b.x1,b.x2,b.z1,b.z2,b.height);
        }
        internal float Shelter(float x,float z)
        {
            if(plan==null)
            {
                if(west)x=-x;
                if(z>=30.6f && z<43.65f && x>=-8.7f && x<9.45f)return 6.1f;
                if(west && z>=27.4f && z<44 && x>=9 && x<27)return 5.1f;
                return 0;
            }
            if(plan.id<0)return 25;
            int i=Mathf.FloorToInt(x*2),j=Mathf.FloorToInt(-z*2);
            float height = i<0 || j<0 || i>=heights.GetLength(0) || j>=heights.GetLength(1) ? 0 : heights[i,j];
            // Thin roofs in the Settlement lab can end partway through a grid cell.
            var shelters=plan.settlementShelters??exactShelters;
            if (shelters != null)
                foreach (var roof in shelters)
                {
                    var min = roof.min;
                    var max = roof.max;
                    if (x >= min.x && x <= max.x && z >= min.z && z <= max.z)
                        height = Mathf.Max(height, max.y);
                }
            return height;
        }

        public YardRain(Transform root, Bounds[] exactShelters = null)
        {
            this.exactShelters = exactShelters;
            var rain=CampaignLibrary.Root(root,"Дождь");
            renderer=rain.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material=new Material(Resources.Load<Shader>("Drizzle"));
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            mesh=new Mesh{name="Струи дождя"};
            mesh.MarkDynamic();
            var coords=new Vector2[vertices.Length];
            var rng=new System.Random(17);
            for(int i=0;i<Count;i++)
            {
                origins[i]=new Vector2((float)rng.NextDouble(),(float)rng.NextDouble());
                int v=4*i,t=6*i;
                coords[v]=Vector2.zero;coords[v+1]=Vector2.right;coords[v+2]=Vector2.one;coords[v+3]=Vector2.up;
                indices[t]=v;indices[t+1]=v+1;indices[t+2]=v+2;
                indices[t+3]=v;indices[t+4]=v+2;indices[t+5]=v+3;
            }
            mesh.vertices=vertices;mesh.uv=coords;mesh.triangles=indices;
            rain.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer.enabled=false;
        }
        public void Draw(Transform camera,float rain,float daylight)
        {
            bool show=rain>.014f;
            if(renderer.enabled!=show)renderer.enabled=show;
            if(!show)return;
            var eye=camera.position;
            var right=camera.right;
            float stamp=Time.time;
            float wind=1.2f+.44f*Mathf.Sin(stamp*.61f);
            var slant=new Vector3(-wind*.012f,.155f,.006f);
            int index=0;
            for(int i=0;i<Count;i++)
            {
                var p=origins[i];
                float x=Mathf.Repeat(p.x*22+stamp*1.15f-eye.x+11,22)-11+eye.x;
                float z=Mathf.Repeat(p.y*22-stamp*.3f-eye.z+11,22)-11+eye.z;
                float y=Mathf.Repeat(p.y*117+p.x*37-stamp*(10+p.x*5)-eye.y+5,10)-5+eye.y;
                if(y<0 || y<Shelter(x,z)+.035f)continue;
                var v=new Vector3(x,y,z);
                float depth=(v-eye).sqrMagnitude;
                if(depth<1.25f || depth>120)continue;
                var half=right*(.004f+.00115f*Mathf.Sqrt(depth));
                var streak=slant*(1+p.x*.75f);
                vertices[index++]=v-half;vertices[index++]=v+half;
                vertices[index++]=v+half+streak;vertices[index++]=v-half+streak;
            }
            material.SetColor("_Tint",new Color(.67f,.79f,.86f,(.21f+daylight*.19f)*rain));
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0,index/4*6,0,false);
            mesh.bounds=new Bounds(eye,new Vector3(24,13,24));
        }
        public void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(mesh);
        }
    }
}

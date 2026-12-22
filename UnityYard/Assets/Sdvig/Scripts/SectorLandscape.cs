using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{

    internal sealed partial class SectorView : IDisposable
    {
        readonly Transform root;
        readonly Sector site;
        readonly CampaignLibrary art;
        readonly YardWalk walk;
        readonly SectorGeometry g;
        internal readonly CampaignSettlement settlement;
        readonly YardCoop host;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly Dictionary<int,GameObject> shutters=new Dictionary<int,GameObject>();
        readonly Dictionary<int,YardWalk.Equipment> machines=new Dictionary<int,YardWalk.Equipment>();
        readonly Dictionary<int,YardLine> indicators=new Dictionary<int,YardLine>();
        readonly Dictionary<int,Transform> packages=new Dictionary<int,Transform>();
        readonly Dictionary<int,Transform> targets=new Dictionary<int,Transform>();
        readonly Dictionary<int,int> targetState=new Dictionary<int,int>();
        Transform exitLight,urgent,panelLight;
        public SectorView(CampaignLibrary library,YardWalk walk,Sector map)
        {
            this.walk=walk;site=map;art=library;
            root=CampaignLibrary.Root(null,map.goal+" № "+map.id);
            g=new SectorGeometry(art,root,meshes,walk.lettering);
            if(map.settlement!=null)
            {
                host=walk.GetComponent<YardCoop>();
                if(!host.settlementTemplate)
                {
                    Object.Destroy(root.gameObject);
                    throw new ArgumentException("В сборке отсутствует раскладка рабочего посёлка.");
                }
                try { settlement=host.settlementTemplate.Spawn(map,root); }
                catch(ArgumentException)
                {
                    Object.Destroy(root.gameObject);
                    throw;
                }
                var cabinet=settlement.CabinetAt;
                Prop(new Block {x=cabinet.x,z=cabinet.y,w=1.22f,d=.64f,h=2,prop="cabinet"});
                g.Flush("Шкаф в подъезде").transform.SetParent(settlement.Interior,true);
                ExtractionPosts();
                foreach(var gate in site.crossings)BorderPost(gate);
                g.Flush("Съезды и эвакуация");
            }
            else if(map.region>0)BuildRegion();
            else if(map.id<0)Range();
            else
            {
                Land();
                foreach(var bay in map.bays)if(bay.id<=10 && bay.points!=null && bay.points.Length>=3)FactoryRoof(bay);
                g.Flush("Кровля и перекрытия");
                foreach(var group in map.blocks.GroupBy(b=>(Mathf.FloorToInt(b.x/27),Mathf.FloorToInt(b.z/25))))
                {
                    foreach(var b in group)Prop(b);
                    g.Flush("Промзона "+group.Key);
                }
                foreach(var gate in map.passages)Entrance(gate);
                Signs();
                g.Flush("Указатели и проёмы");
                SupplyLights();
            }
        }
        public void Dispose()
        {
            foreach(var actor in actors.Values)actor.Dispose();
            actors.Clear();
            DisposeCells();
            if(red)Object.Destroy(red);
            if(root){root.gameObject.SetActive(false);Object.Destroy(root.gameObject);}
            foreach(var mesh in meshes)Object.Destroy(mesh);
        }

        static float Ground(District district,int x,int z)
        {
            foreach(var hill in district.hills)
            {
                float a=(x-hill.x)/hill.rx,b=(z-hill.z)/hill.rz,t=1-a*a-b*b;
                if(t>0)return t*t*hill.rise;
            }
            return 0;
        }

        void Land()
        {
            var d=site.district;
            bool expanded=d?.buildings!=null && d.buildings.Length!=0;
            if(!expanded)
            {
                g.Box("Apron",site.width*.5f,-.16f,site.depth*.5f,site.width+18,.3f,site.depth+18);
                g.Flush("Двор");
                return;
            }
            var grid=new Vector3[(int)site.width+1,(int)site.depth+1];
            for(int x=0;x<=site.width;x++)
            for(int z=0;z<=site.depth;z++)grid[x,z]=P(x,Ground(d,x,z)-.03f,z);
            for(int x=0;x<site.width;x++)
            for(int z=0;z<site.depth;z++)
            {
                if(d.buildings[0].Contains(x,z)||d.buildings[1].Contains(x,z)||d.buildings[2].Contains(x,z))continue;
                bool apron=YardMix.Paved(site,x,z);
                string mat=apron?"Apron":"Verge";
                g.Triangle(mat,grid[x,z],grid[x+1,z],grid[x,z+1]);
                g.Triangle(mat,grid[x+1,z+1],grid[x,z+1],grid[x+1,z]);
            }
            g.Box("Verge",72,-5.2f,60,370,.24f,370);
            g.Flush("Рельеф");
            Perimeter();
            void Slab(RectXZ b,float y,string key,float h)
                =>g.Box(key,(b.x1+b.x2)*.5f,y-h*.5f,(b.z1+b.z2)*.5f,b.x2-b.x1,h,b.z2-b.z1);
            foreach(var b in d.roads)
            {
                Slab(b,-.014f,"Apron",.09f);
                if(b.x2-b.x1>6)for(float x=b.x1+1.55f;x<b.x2-1;x+=4.5f)
                    g.Box("Tape",x,-.002f,(b.z1+b.z2)*.5f,2.2f,.012f,.095f);
                if(b.z2-b.z1>6)for(float z=b.z1+1.55f;z<b.z2-1;z+=4.5f)
                    g.Box("Tape",(b.x1+b.x2)*.5f,-.002f,z,.095f,.012f,2.2f);
            }
            foreach(var b in d.decks)
            {
                Slab(b,b.y,b.kind=="bridge"?"Slate":b.kind=="terrace"?"Footing":"Floor",.21f);
                if(b.kind=="tunnel")Slab(b,-.067f,"Sill",.25f);
                if(b.kind!="bridge")continue;
                for(float x=b.x1+1.2f;x<b.x2;x+=2.5f)
                {
                    g.Box("Iron",x,b.y-.32f,(b.z1+b.z2)/2,.24f,.27f,b.z2-b.z1+.22f);
                    g.Box("Stripe",x,b.y+.011f,(b.z1+b.z2)/2,1.24f,.018f,.11f);
                }
            }
            foreach(var b in d.stairs)Stair(b);
            // The underground service galleries meet actual holes in the floor slabs.
            for(int i=0;i<3;i++)
            {
                var b=d.buildings[i];
                var s=d.stairs[i];
                var start=s.from<0?new Vector2(s.x1,s.z1):new Vector2(s.x2,s.z2);
                float x=s.alongX?start.x:(s.x1+s.x2)*.5f;
                float z=s.alongX?(s.z1+s.z2)*.5f:start.y;
                g.Box("Floor",x,-4.11f,z,s.alongX?.05f:s.x2-s.x1,.22f,s.alongX?s.z2-s.z1:.05f);
                for(float xx=b.x1+4;xx<b.x2;xx+=7)
                for(float zz=b.z1+4;zz<b.z2;zz+=8)
                {
                    if(i==0 && d.stairs[3].Contains(xx,zz))continue;
                    Lamp(P(xx,i==2?3.93f:4.54f,zz));
                }
            }
            ServiceRooms();
            for(float x=26;x<122;x+=8)TunnelLight(P(x,-.58f,50),false);
            for(float z=21;z<46;z+=8)TunnelLight(P(72,-.58f,z),true);
            g.Flush("Дороги, мосты и лестницы");
        }
        void Lamp(Vector3 center)
        {
            g.Box("Iron",center,2.22f,.14f,.46f);
            g.Box("Worklight",center-Vector3.up*.083f,2.12f,.049f,.38f);
        }
        void TunnelLight(Vector3 center,bool cross)
        {
            Lamp(center);
            var bulb=CampaignLibrary.Root(root,"Свет галереи");
            bulb.position=center-Vector3.up*.29f;
            var light=bulb.gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=7f;
            light.intensity=8;
            light.color=cross?new Color(1,.79f,.54f):new Color(.82f,.92f,1);
            float width=cross?8:.22f,depth=cross?.22f:8;
            g.Box("Iron",center+Vector3.up*.2f,width,.19f,depth);
            for(int i=-1;i<=1;i+=2)
            {
                var p=center+new Vector3(cross?i*3.83f:0,-1.45f,cross?0:i*3.83f);
                g.Box("Steel",p,.23f,3.9f,.23f);
                g.Box("Stripe",p-Vector3.up,.27f,.63f,.27f);
                g.Box("Oxide",p+Vector3.up*1.21f,cross?.3f:8,.2f,cross?8:.3f);
            }
        }
        void Stair(RectXZ b)
        {
            int n=Mathf.CeilToInt(Mathf.Abs(b.to-b.from)/.172f);
            float x=(b.x1+b.x2)/2,z=(b.z1+b.z2)/2,dx=b.x2-b.x1,dz=b.z2-b.z1;
            float w=b.alongX?dx/n:dx,d=b.alongX?dz:dz/n;
            for(int i=0;i<n;i++)
            {
                float t=(i+.5f)/n,y=Mathf.Lerp(b.from,b.to,t);
                var p=P(b.alongX?b.x1+dx*t:x,y,b.alongX?z:b.z1+dz*t);
                g.Box("Slate",p-Vector3.up*.113f,w,.226f,d);
                g.Box(i%5==0?"Stripe":"LightSteel",p+Vector3.up*.009f,w-.024f,.021f,d-.024f);
            }
            foreach(int side in new[]{-1,1})
            {
                Vector3 a=P(b.alongX?b.x1:x+side*dx/2,b.from,b.alongX?z+side*dz/2:b.z1);
                Vector3 c=P(b.alongX?b.x2:x+side*dx/2,b.to,b.alongX?z+side*dz/2:b.z2);
                for(int i=0;i<=6;i++)g.Box("Iron",Vector3.Lerp(a,c,i/6f)+Vector3.up*.44f,.069f,1.04f,.069f);
                g.Rail("Stripe",a+Vector3.up*.97f,c+Vector3.up*.97f,.087f);
                g.Rail("Iron",a+Vector3.up*.53f,c+Vector3.up*.53f,.045f);
                g.Rail("Steel",a,c,.16f);
            }
        }

        // Split each convex or re-entrant bay at its own corners. Diagonal eaves follow the server footprint.
        void FactoryRoof(Bay bay)
        {
            var poly=bay.points;
            var zCuts=poly.Select(p=>p.z).Distinct().OrderBy(z=>z).ToArray();
            for(int j=1;j<zCuts.Length;j++)
            {
                float near=zCuts[j-1],far=zCuts[j],mid=(near+far)/2;
                var edges=new List<Vector2>();
                for(int i=0;i<poly.Length;i++)
                {
                    var a=poly[i];var b=poly[(i+1)%poly.Length];
                    if((a.z>mid)==(b.z>mid))continue;
                    float At(float z)=>Mathf.Lerp(a.x,b.x,(z-a.z)/(b.z-a.z));
                    edges.Add(new Vector2(At(near),At(far)));
                }
                edges.Sort((a,b)=>(a.x+a.y).CompareTo(b.x+b.y));
                for(int k=0;k+1<edges.Count;k+=2)
                {
                    var l=edges[k];var r=edges[k+1];
                    Vector3 a=P(l.x,5.21f,near),b=P(r.x,5.21f,near),c=P(r.y,5.21f,far),e=P(l.y,5.21f,far);
                    g.Triangle("Footing",a,b,c);g.Triangle("Footing",a,c,e);
                    g.Triangle("Sill",a-Vector3.up*.21f,c-Vector3.up*.21f,b-Vector3.up*.21f,true);
                    g.Triangle("Sill",a-Vector3.up*.21f,e-Vector3.up*.21f,c-Vector3.up*.21f,true);
                    for(float z=near+1;z<far;z+=4.5f)
                    {
                        float t=(z-near)/(far-near),xmin=Mathf.Lerp(l.x,l.y,t),xmax=Mathf.Lerp(r.x,r.y,t);
                        if(xmax-xmin<1)continue;
                        g.Box("Iron",(xmax+xmin)/2,4.8f,z,xmax-xmin,.31f,.19f);
                        g.Box("Steel",(xmax+xmin)/2,4.62f,z,xmax-xmin,.062f,.38f);
                        if(xmax-xmin>3)Lamp(P((xmin+xmax)/2,4.5f,z));
                        if(xmax-xmin>=6 && z+.8f<far)
                        {
                            float t2=(z+.8f-near)/(far-near);
                            ServiceBeam(Mathf.Max(xmin,Mathf.Lerp(l.x,l.y,t2)),Mathf.Min(xmax,Mathf.Lerp(r.x,r.y,t2)),z+.55f,bay.id);
                        }
                    }
                }
            }
        }
    }
}

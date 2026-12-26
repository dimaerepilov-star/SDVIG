using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {

        static readonly string[] Floors={"Подвал","Территория","Крыши","Терраса"};
        Texture2D plan;
        int planId,planLevel,planSeed;
        int follow;
        void ClearMap(){if(plan)Object.Destroy(plan);plan=null;}
        void NextLevel()
        {
            var m=window==Window.Map?AtlasSector:Current;
            if(m==null)return;
            follow=0;
            for(int i=0;i<4;i++){level=level==2?-1:level+1;if(AtlasLevelAvailable(m,level))break;}
            Sound("ui");
        }
        static int Floor(Point p,Sector m)
        {
            if(m.region==8)return -1;
            var d=m.district;
            if(d?.buildings==null || Mathf.Abs(p.y)<.02f)return 0;
            float height=p.y;
            foreach(var hill in d.hills??Array.Empty<Hill>())
            {
                if(Mathf.Abs(p.x-hill.x)>hill.rx || Mathf.Abs(p.z-hill.z)>hill.rz)continue;
                float Node(float x,float z)
                {
                    float dx=(x-hill.x)/hill.rx,dz=(z-hill.z)/hill.rz;
                    float t=Mathf.Max(0,1-dx*dx-dz*dz);
                    return t*t*hill.rise;
                }
                // Match District.Height, including the diagonal of each metre cell.
                float x=Mathf.Floor(p.x),z=Mathf.Floor(p.z),u=p.x-x,v=p.z-z;
                float ground=u+v<=1?Node(x,z)*(1-u-v)+Node(x+1,z)*u+Node(x,z+1)*v:
                    Node(x+1,z+1)*(u+v-1)+Node(x+1,z)*(1-v)+Node(x,z+1)*(1-u);
                if(ground>0){height-=ground;break;}
            }
            return height< -1?-1:height>=8?2:height>=3?1:0;
        }
        void BakePlan(Sector m)
        {
            ClearMap();
            planId=m.id;planLevel=level;planSeed=m.seed;
            bool underground=m.region==8 && level==-1;
            int k=m.region==0?6:underground?2:1;
            int w=Mathf.RoundToInt(m.width*k),h=Mathf.RoundToInt(m.depth*k);
            plan=new Texture2D(w,h,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var data=new Color32[w*h];
            Color32 bg=C("B8B49B"),road=C("DDCEAA"),land=C("9BA28A"),contour=C("838E74"),floor=C("ADA48A"),wall=C("555849"),secondary=C("77715F"),iron=C("606055");
            if(underground)
            {
                bg=C("C4C2AB");floor=C("496C60");road=C("718379");iron=C("344C48");
            }
            Array.Fill(data,bg);
            void Dot(int x,int z,Color32 tint)
            {
                if(x>=0 && x<w && z>=0 && z<h)data[x+(h-1-z)*w]=tint;
            }
            void Patch(float x1,float z1,float x2,float z2,Color32 tint)
            {
                int x0=Mathf.Max(0,Mathf.FloorToInt(x1*k)),z0=Mathf.Max(0,Mathf.FloorToInt(z1*k));
                int xe=Mathf.Min(w,Mathf.CeilToInt(x2*k)),ze=Mathf.Min(h,Mathf.CeilToInt(z2*k));
                for(int j=z0;j<ze;j++)for(int i=x0;i<xe;i++)Dot(i,j,tint);
            }
            void PaintRect(RectXZ b,Color32 tint)=>Patch(b.x1,b.z1,b.x2,b.z2,tint);
            var d=m.district;
            if(d?.hills!=null && level==0 && m.region!=8)
            {
                foreach(var hill in d.hills)
                {
                    for(int z=0;z<2*k*hill.rz;z++)for(int x=0;x<2*k*hill.rx;x++)
                    {
                        float dx=x/(hill.rx*k)-1,dz=z/(hill.rz*k)-1,t=dx*dx+dz*dz;
                        if(t>1)continue;
                        Dot((int)(k*(hill.x-hill.rx))+x,(int)(k*(hill.z-hill.rz))+z,t%0.17f<.03f?contour:land);
                    }
                }
                foreach(var b in d.roads)PaintRect(b,road);
                if(m.region==0 && m.startX>0)Patch(m.startX-3,m.startZ-21,m.startX+3,m.startZ+3,road);
            }
            void Trails(bool publicRoads)
            {
                if(m.region==0 || d?.trails==null || level!=(m.region==8?-1:0))return;
                foreach(var lane in d.trails)
                {
                    if(publicRoads!=(m.region!=8 && lane.kind=="road"))continue;
                    Color32 tint=lane.kind=="rail"?secondary:lane.kind is "road" or "pipe" or "tunnel"?floor:road;
                    float radius=lane.width*.5f;
                    for(int i=1;i<lane.nodes.Length;i++)
                    {
                        Vector3 a=lane.nodes[i-1].Pos,b=lane.nodes[i].Pos;
                        if(underground)
                        {
                            Patch(Mathf.Min(a.x,b.x)-radius,-Mathf.Max(a.z,b.z)-radius,
                                Mathf.Max(a.x,b.x)+radius,-Mathf.Min(a.z,b.z)+radius,tint);
                            continue;
                        }
                        int steps=Mathf.CeilToInt((b-a).magnitude);
                        for(int j=0;j<=steps;j++)
                        {
                            var v=Vector3.Lerp(a,b,j/(float)Math.Max(1,steps));
                            Patch(v.x-radius,-v.z-radius,v.x+radius,-v.z+radius,tint);
                        }
                    }
                }
            }
            Trails(true);
            var geography=(Color32[])data.Clone();
            Trails(false);
            if(level==(m.region==8?-1:0) && d?.buildings!=null)foreach(var b in d.buildings)PaintRect(b,floor);
            if(m.region!=8 && (level==0||level==1))
            {
                foreach(var bay in m.bays)
                {
                    var poly=bay.points;if(poly==null||poly.Length<3)continue;
                    var cuts=new List<float>();
                    for(int z=(int)poly.Min(p=>p.z)*k;z<(int)poly.Max(p=>p.z)*k;z++)
                    {
                        float t=(z+.5f)/k;cuts.Clear();
                        for(int i=0;i<poly.Length;i++)
                        {
                            var a=poly[i];var b=poly[(i+1)%poly.Length];
                            if((a.z>t)!=(b.z>t))cuts.Add(Mathf.Lerp(a.x,b.x,(t-a.z)/(b.z-a.z)));
                        }
                        cuts.Sort();
                        for(int i=1;i<cuts.Count;i+=2)for(int x=(int)(cuts[i-1]*k);x<cuts[i]*k;x++)Dot(x,z,floor);
                    }
                }
            }
            if(m.region!=8 && d?.decks!=null)
            {
                foreach(var b in d.decks)
                {
                    int l=b.y<0?-1:b.y>8?2:b.y>2?1:0;
                    if(l==level && b.kind!="cover")PaintRect(b,b.kind=="bridge"?secondary:floor);
                }
                foreach(var b in d.stairs)
                {
                    bool on=level<0?Mathf.Min(b.from,b.to)<0:level==2?Mathf.Max(b.from,b.to)>8:
                        level==0?Mathf.Min(b.from,b.to)<.1f:Mathf.Max(b.from,b.to)>4;
                    if(!on)continue;
                    PaintRect(b,iron);
                    for(float u=b.alongX?b.x1:b.z1;u<(b.alongX?b.x2:b.z2);u+=.87f)
                        if(b.alongX)Patch(u,b.z1,u+.38f,b.z2,Warm);else Patch(b.x1,u,b.x2,u+.38f,Warm);
                }
            }
            foreach(var b in m.blocks)
            {
                if(b.line!=0 || b.gate!=0 || b.crate || b.prop is "cabinet" or "case" or "lintel" or "stringer" or "tunnelWall")continue;
                if(Floor(b,m)!=level)continue;
                bool structure=b.prop=="outer"||b.prop=="facade"||b.prop=="wall"||b.prop=="loft"||b.prop=="tunnel"||b.prop=="dispatch"||b.prop=="depot"||b.prop=="pump";
                Color32 c=structure?wall:b.prop=="tree"?contour:b.prop=="rail"||b.prop=="parapet"?secondary:iron;
                float a=Mathf.Max(b.w/2,.176f),v=Mathf.Max(b.d/2,.176f);
                if(Mathf.Abs(b.angle)<.0001f)Patch(b.x-a,b.z-v,b.x+a,b.z+v,c);
                else
                {
                    float sin=Mathf.Sin(b.angle),cos=Mathf.Cos(b.angle);
                    for(float u=-a;u<a;u+=.106f)for(float t=-v;t<v;t+=.106f)
                        Dot((int)((b.x+u*cos-t*sin)*k),(int)((b.z+u*sin+t*cos)*k),c);
                }
            }
            // The detailed drawing is visible only in personally surveyed cells.
            if(!atlas.places.Any(p=>p.zone==m.id && p.floor==level && p.kind=="plan"))
            {
                var known=new bool[w*h];
                foreach(var site in atlas.places.Where(p=>p.zone==m.id && p.floor==level && p.kind=="survey"))
                {
                    int cx=(int)(site.x*k),cz=(int)(site.z*k),r=8*k;
                    for(int j=Math.Max(0,cz-r);j<Math.Min(h,cz+r);j++)
                    for(int i=Math.Max(0,cx-r);i<Math.Min(w,cx+r);i++)
                        known[i+(h-1-j)*w]=true;
                }
                for(int i=0;i<data.Length;i++)if(!known[i])data[i]=geography[i];
            }
            plan.SetPixels32(data);plan.Apply(true,true);
        }

        internal bool fieldOrders;
    }
}

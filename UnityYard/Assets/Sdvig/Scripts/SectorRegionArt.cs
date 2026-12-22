using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        internal static string BuildingName(string kind)=>kind switch
        {
            "garage"=>"Гараж","cottage"=>"Жилой дом","post"=>"Пост","yard"=>"Погрузочная",
            "store"=>"Склад","depotHall"=>"Ангар","clinic"=>"Медпункт","shop"=>"Магазин",
            "mill"=>"Прокатный цех","power"=>"Подстанция","station"=>"Вокзал","cabin"=>"Кордон",
            "sawmill"=>"Лесопилка","office"=>"Управление","vault"=>"Камера","pumpHall"=>"Насосная",
            _=>"Павильон"
        };
        static string Exterior(string kind)=>kind switch
        {
            "clinic" or "office" or "station"=>"Cream","store" or "garage"=>"Sage",
            "depotHall" or "yard"=>"Blue","cabin" or "sawmill"=>"Board",
            "vault" or "pumpHall"=>"Footing",_=>"Brick"
        };
        void MainRoads()
        {
            float cx=site.width*.5f,cz=site.depth*.5f;
            int nr=0;
            foreach(var lane in site.district.trails)
            {
                bool dirt=lane.kind=="dirt" || lane.kind=="track",rail=lane.kind=="rail";
                float y=(dirt?-.032f:rail?-.019f:-.014f)+nr++*.0015f;
                float half=lane.width*.5f;
                string material=dirt?"Footing":rail || site.region==8?"Slate":"Apron";
                Vector3 Node(int index)=>P(lane.nodes[index].x,y,lane.nodes[index].z);
                Vector3 Normal(int index)
                {
                    var forward=(Node(index)-Node(index-1)).normalized;
                    return Vector3.Cross(Vector3.up,forward);
                }
                Vector3 Miter(int index)
                {
                    if(index==0)return Normal(1);
                    if(index==lane.nodes.Length-1)return Normal(index);
                    var a=Normal(index);var b=Normal(index+1);
                    var normal=(a+b).normalized;
                    return normal/Mathf.Max(.55f,Vector3.Dot(a,normal));
                }
                for(int n=1;n<lane.nodes.Length;n++)
                {
                    var p=Node(n-1);var q=Node(n);
                    var delta=q-p;var dir=delta.normalized;float length=delta.magnitude;
                    var a=Miter(n-1);var b=Miter(n);var side=Normal(n);
                    var rot=Quaternion.LookRotation(dir);
                    void Strip(string color,float low,float high,float up)
                    {
                        var v=p+Vector3.up*up;var z=q+Vector3.up*up;
                        g.Triangle(color,v+a*low,z+b*low,v+a*high);
                        g.Triangle(color,v+a*high,z+b*low,z+b*high);
                    }
                    Strip(material,-half,half,0);
                    if(rail)
                    {
                        for(float t=.5f;t<length;t+=.97f)
                            g.Box("Board",p+dir*t+Vector3.up*.034f,2.52f,.06f,.22f,rot);
                        foreach(float k in new[]{-1f,1f})g.Rail("Steel",p+a*k*.82f+Vector3.up*.09f,q+b*k*.82f+Vector3.up*.09f,.112f);
                        continue;
                    }
                    if(site.region==8)
                    {
                        Strip("Stripe",-half+.31f,-half+.45f,.019f);
                        Strip("Stripe",half-.45f,half-.31f,.019f);
                        for(float t=1;t<length;t+=7)
                            g.Box("Worklight",p+dir*t+Vector3.up*10.34f,.66f,.11f,3.8f,rot);
                        foreach(float k in new[]{-1f,1f})g.Rail("Steel",p+a*2*k+Vector3.up*8.6f,q+b*2*k+Vector3.up*8.6f,.63f);
                        continue;
                    }
                    if(dirt)
                    {
                        Strip("Verge",-.48f,.48f,.004f);
                        continue;
                    }
                    if(lane.width>=8)
                    {
                        Strip("Stripe",-half+.28f,-half+.39f,.014f);
                        Strip("Stripe",half-.39f,half-.28f,.014f);
                        for(float t=2.8f;t<length-1;t+=6.5f)
                            g.Box("Tape",p+dir*t+Vector3.up*.016f,.123f,.009f,2.29f,rot);
                    }
                    for(float t=12;t<length-4;t+=34)
                    {
                        float k=n%2==0?1:-1;
                        // Leave the view to tower 17 clear from the southern gate.
                        if(site.region==1 && nr==1 && n==1 && Mathf.Abs(p.z+dir.z*t+site.startZ)<20)k=1;
                        var pos=p+dir*t+side*(half+.64f)*k;
                        g.Column("Iron",pos,6.1f,.112f,.064f,7);
                        g.Rail("Steel",pos+Vector3.up*5.97f,pos+rot*new Vector3(-k*1.52f,6.6f,0),.089f);
                        g.Box("Slate",pos+rot*new Vector3(-k*1.52f,6.6f,0),.92f,.124f,.39f,rot);
                        g.Box("Worklight",pos+rot*new Vector3(-k*1.52f,6.52f,0),.76f,.043f,.35f,rot);
                        g.Box("LightSteel",pos+Vector3.up*.49f,.31f,1.08f,.31f,rot);
                    }
                }
            }
            float z0=site.startZ;
            g.Box("Apron",cx-7,-.112f,z0-5,6,.2f,9);
            g.Box("Apron",cx+7,-.112f,z0-10,6,.2f,11);
            g.Column("Steel",P(cx-4,0,z0),2.8f,.061f,.061f);
            g.Sign(site.AutoExit?"КПП   /   ВЪЕЗД":"КПП   /   ВЫХОД",P(cx-4,2.51f,z0),4.3f,.93f,Turn(Mathf.PI),site.AutoExit?"Blue":"Green");
            g.Sign(site.AutoExit?"ПОСТ   17":"ЭВАКУАЦИЯ",P(cx-4,2.51f,z0+.18f),4.3f,.93f,Quaternion.identity,site.AutoExit?"Blue":"Green");
            if(site.region!=8 && site.region!=6 && site.region!=5)
            {
                g.Box("Apron",cx-9,-.112f,z0-3,13,.2f,16);
                if(site.region==1 || site.region==4)for(int i=0;i<5;i++)g.Box("Tape",cx+7,.008f,z0-15+i*3,5,.008f,.1f);
                g.Box("Iron",cx-7.7f,3.8f,z0-6.65f,7.3f,.33f,4.23f);
                g.Box("Oxide",cx-7.7f,3.88f,z0-4.45f,7.36f,.51f,.21f);
                g.Sign("ПОСТ   17",P(cx-7.7f,3.91f,z0-4.26f),3.93f,.73f,Quaternion.identity,"Oxide");
                foreach(float x in new[]{cx-4.6f,cx-10.7f})
                {
                    g.Box("Steel",x,1.88f,z0-6.65f,.181f,3.76f,.18f);
                    for(int i=0;i<4;i++)g.Box(i%2==0?"Stripe":"Iron",x,.24f+i*.29f,z0-6.65f,.217f,.29f,.22f);
                }
                g.Box("Worklight",cx-7.7f,3.599f,z0-5.67f,3.09f,.09f,.17f);
            }
            g.Flush("Проезжая часть");
        }

        void BorderPost(Crossing c)
        {
            var rot=Turn(Mathf.PI*.5f*c.side);
            var p=c.Pos;
            Vector3 At(float x,float y,float z)=>p+rot*new Vector3(x,y,z);
            foreach(float side in new[]{-1,1})
            {
                g.Box("Steel",At(3.9f*side,2.33f,0),.23f,4.66f,.23f,rot);
                g.Box("Footing",At(3.9f*side,.29f,0),.53f,.58f,.57f,rot);
                for(int i=1;i<=5;i++)g.Box(i%2==1?"Stripe":"Iron",At(3.9f*side,.39f+i*.29f,0),.25f,.289f,.25f,rot);
            }
            g.Box("Slate",At(0,4.58f,0),8.06f,.21f,.31f,rot);
            g.Sign(c.name.ToUpperInvariant(),At(0,4.13f,-.21f),6.37f,1.17f,rot,"Blue");
            for(int i=0;i<3;i++)foreach(float side in new[]{-1,1})
                g.Rail("Stripe",At(.85f*side,.012f,-4+i*1.24f),At(0,.012f,-3.3f+i*1.24f),.088f);
        }

        void Edges()
        {
            for(int side=0;side<4;side++)
            {
                float len=side%2==0?site.width:site.depth;
                var rot=Turn(Mathf.PI*side*.5f);
                var center=P(site.width*.5f,0,site.depth*.5f);
                Vector3 At(float x,float y,float z)=>center+rot*new Vector3(x,y,(side%2==0?site.depth:site.width)*.5f+z);
                bool hasGate=Array.Exists(site.crossings,a=>a.side==side);
                var rng=new System.Random(unchecked(site.seed+side*91));
                for(float x=4-len/2;x<len/2;x+=8)
                {
                    if(hasGate && Mathf.Abs(x)<8 && site.region!=8)continue;
                    float top=site.region==8?11:site.region is 3 or 6?1.35f:2.55f;
                    if(site.region is 3 or 6)
                    {
                        for(int i=1;i<=3;i++)g.Box("Board",At(x,i*.38f,.25f),7.99f,.21f,.14f,rot);
                    }
                    else
                    {
                        g.Box("Footing",At(x,top/2,.25f),7.96f,top,.49f,rot);
                        g.Box("Sill",At(x,top+.036f,.23f),7.95f,.094f,.63f,rot);
                    }
                    g.Box("Iron",At(x-4,top/2,.27f),.19f,top+.47f,.56f,rot);
                    if(site.region==8)continue;
                    if(rng.Next(3)==0)continue;
                    float space=rng.Next(5,35);
                    var tree=UnityEngine.Object.Instantiate(art.Prop("Tree"),root).transform;
                    tree.SetPositionAndRotation(At(x,-.48f,space),Turn(x*.67f));
                    tree.localScale=Vector3.one*(1.9f+(float)rng.NextDouble()*1.47f);
                    if(site.region is 2 or 4 or 5 or 7 && rng.Next(5)==0)
                    {
                        float h=rng.Next(10,27);
                        g.Box("ShadowBrick",At(x,h*.5f,43),26,h,25,rot);
                        g.Box("Iron",At(x,h,43),27,.6f,26,rot);
                    }
                }
                if(hasGate)
                {
                    g.Box("Apron",At(0,-.105f,49),9.2f,.17f,98,rot);
                    for(int t=2;t<84;t+=7)g.Box("Tape",At(0,-.006f,t),.14f,.011f,2.4f,rot);
                    foreach(float k in new[]{-1f,1f})
                    {
                        g.Box("Footing",At(6*k,.4f,5),.41f,.84f,14,rot);
                        g.Box("Stripe",At(6*k,.86f,5),.49f,.09f,14,rot);
                        g.Box("Steel",At(4.5f*k,3,-.87f),.31f,6,.31f,rot);
                        g.Box("Worklight",At(4.5f*k,5.55f,-1.07f),.19f,.65f,.14f,rot);
                    }
                    g.Box("Iron",At(0,5.9f,-.87f),9.6f,.24f,.41f,rot);
                    var crossing=Array.Find(site.crossings,c=>c.side==side);
                    g.Sign(crossing.name.ToUpperInvariant(),At(0,5.21f,-1.19f),8.7f,1.29f,rot,"Blue");
                    g.Sign("ПЕРЕХОД",At(3.76f,2.2f,-1.49f),2.77f,.66f,rot,"Green");
                }
                g.Flush("Граница "+side);
            }
        }

        void Premises(SectorGeometry mesh,RectXZ b)
        {
            float x=(b.x1+b.x2)*.5f,z=(b.z1+b.z2)*.5f,w=b.x2-b.x1,d=b.z2-b.z1,h=b.height;
            string wall=Exterior(b.kind);
            bool house=b.kind=="cottage" || b.kind=="cabin";
            string stripe=house?"Olive":b.kind=="clinic"?"Green":b.kind=="office"?"Blue":"Oxide";
            mesh.Box("Floor",x,-.085f,z,w+.75f,.15f,d+.75f);
            mesh.Box("Apron",x,-.067f,b.z2+3.45f,6,.121f,6.65f);
            mesh.Box("Slate",x,h+.01f,z,w+.91f,.19f,d+.91f);
            if(house)
            {
                float slope=19;
                foreach(float side in new[]{-1f,1f})
                    mesh.Box("Iron",P(x+w*.25f*side,h+.72f,z),w*.565f,.18f,d+1.23f,Quaternion.Euler(0,0,-slope*side));
                mesh.Box("Brick",x-3,h+1.1f,z-3,.93f,2.38f,.76f);
            }
            else
            {
                mesh.Box("Steel",x-w*.24f,h+.47f,z,2.9f,.89f,1.56f);
                for(int i=1;i<5;i++)mesh.Box("Iron",x-w*.24f,h+.15f+i*.14f,z+.79f,2.7f,.045f,.046f);
            }
            foreach(int side in new[]{-1,1})
            {
                float edgeX=x+w*.5f*side,edgeZ=z+d*.5f*side;
                mesh.Box(wall,edgeX,h*.5f,z,.36f,h,d);
                mesh.Box("Footing",edgeX,.33f,z,.47f,.66f,d+.15f);
                mesh.Box(stripe,edgeX,h-.51f,z,.48f,.44f,d+.23f);
                for(float a=b.z1+2.35f;a<=b.z2-1.6f;a+=4)
                {
                    float xx=edgeX+.198f*side;
                    mesh.Box("Steel",xx,h*.5f,a-1.93f,.14f,h,.17f);
                    for(float v=2.28f;v<=h-1.1f;v+=3.14f)
                    {
                        mesh.Box("Sill",xx,v,a,.07f,1.63f,2.64f);
                        mesh.Box("Slate",xx+.04f*side,v,a,.06f,1.47f,2.47f);
                        mesh.Box("Night",xx+.07f*side,v-.14f,a,.05f,1.04f,2.41f);
                        mesh.Box("LightSteel",xx+.096f*side,v,a,.041f,1.49f,.11f);
                        mesh.Box("Sill",xx+.12f*side,v-.85f,a,.28f,.092f,2.79f);
                    }
                }
                float wing=w*.5f-1.8f;
                foreach(int dir in new[]{-1,1})
                {
                    float mid=x+dir*(1.8f+wing*.5f);
                    mesh.Box(wall,mid,h*.5f,edgeZ,wing,h,.36f);
                    mesh.Box("Footing",mid,.34f,edgeZ,wing,.68f,.47f);
                    mesh.Box("Slate",x+dir*1.93f,1.5f,edgeZ,.26f,3.01f,.52f);
                    mesh.Box(stripe,mid,h-.51f,edgeZ,wing,.44f,.49f);
                    for(int i=1;i<=5;i++)
                        mesh.Box(i%2==1?"Stripe":"Iron",x+dir*1.93f,.12f+.249f*i,edgeZ+.276f*side,.25f,.245f,.043f);
                    for(float u=4.4f;u<w*.5f-1.48f;u+=4.3f)
                    for(float v=2.19f;v<=h-1.04f;v+=3.16f)
                    {
                        mesh.Box("Sill",x+dir*u,v,edgeZ+.203f*side,2.87f,1.7f,.102f);
                        mesh.Box("Slate",x+dir*u,v,edgeZ+.265f*side,2.64f,1.54f,.047f);
                        mesh.Box("Night",x+dir*u,v-.15f,edgeZ+.297f*side,2.6f,1.01f,.03f);
                        mesh.Box("Steel",x+dir*u,v,edgeZ+.32f*side,.14f,1.6f,.054f);
                    }
                }
                mesh.Box(wall,x,(h+2.85f)*.5f,edgeZ,3.61f,h-2.85f,.36f);
                mesh.Box("Iron",x,2.95f,edgeZ+.42f*side,4.45f,.13f,1.34f);
                mesh.Box("Worklight",x,2.862f,edgeZ+.61f*side,1.28f,.055f,.19f);
                if(side>0)mesh.Sign(BuildingName(b.kind).ToUpperInvariant(),P(x,3.51f,edgeZ+.35f),
                    6.35f,.86f,Quaternion.identity,stripe);
            }
            for(float q=b.z1+3;q<b.z2;q+=5)
            {
                mesh.Box("Iron",x,h-.43f,q,w-.28f,.27f,.26f);
                mesh.Box("Worklight",x,h-.62f,q,2.48f,.13f,.61f);
                mesh.Box("Tape",x-1.61f,.002f,q,.083f,.01f,2.3f);
                mesh.Box("Tape",x+1.61f,.002f,q,.083f,.01f,2.3f);
            }
            if(site.region!=8 && (b.kind=="power" || b.kind=="mill" || b.kind=="pumpHall"))
            {
                for(int i=0;i<2;i++)
                {
                    float chimney=x+w*.24f+i*2.7f;
                    for(int j=0;j<7;j++)
                        mesh.Column(j%2==0?"Oxide":"Cream",P(chimney,h+3*j,z-3),3.01f,1.12f-.07f*j,1.05f-.07f*j,12);
                    mesh.Column("Iron",P(chimney,h+21,z-3),.68f,.71f,.76f,12);
                }
            }
        }

        void Vegetation(SectorGeometry mesh,Cell cell)
        {
            if(site.region==8 || cell.width<3 || cell.depth<3)return;
            var random=new System.Random(unchecked(site.seed+cell.x*5729+cell.z*991));
            for(int i=0;i<(site.region==6?124:69);i++)
            {
                int x=cell.x+random.Next(1,cell.width-1),z=cell.z+random.Next(1,cell.depth-1);
                bool covered=false;
                foreach(var lane in site.district.trails)
                {
                    if(covered)break;
                    for(int n=1;n<lane.nodes.Length;n++)
                    {
                        var v=P(x,0,z)-lane.nodes[n-1].Pos;
                        var s=lane.nodes[n].Pos-lane.nodes[n-1].Pos;
                        if((v-s*Mathf.Clamp01(Vector3.Dot(v,s)/s.sqrMagnitude)).sqrMagnitude<lane.width*lane.width*.3f)
                        {covered=true;break;}
                    }
                }
                if(covered)continue;
                foreach(var b in site.district.buildings)
                    if(b.Contains(x,z)){covered=true;break;}
                if(covered)continue;
                float y=Rise(cell,x,z);
                int stalks=random.Next(2,7);
                for(int j=0;j<stalks;j++)
                {
                    float a=(float)random.NextDouble()*6.28f;
                    float h=.075f+(float)random.NextDouble()*.22f;
                    mesh.Box(j%3==0?"Pine":"Olive",P(x+Mathf.Cos(a)*.32f,y+h*.32f,z+Mathf.Sin(a)*.32f),
                        h*.52f,h,.021f,Quaternion.Euler(j*6,a*57,12-j*6));
                }
            }
        }
    }
}

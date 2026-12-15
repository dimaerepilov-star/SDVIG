using UnityEngine;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        // Solids (including the bases of overhead structures) are part of the
        // server layout. Each detailed mesh is owned by the cell that loaded it.
        bool Landmark(SectorGeometry mesh,Block b)
        {
            float x=b.x,z=b.z,h=b.h;
            Vector3 At(float dx,float y,float dz)=>b.Pos+new Vector3(dx,y,-dz);
            void Box(string m,float dx,float y,float dz,float w,float high,float d)=>mesh.Box(m,At(dx,y,dz),w,high,d);
            void Label(string copy,float dx,float y,float dz,float w,float high,string m)=>mesh.Sign(copy,At(dx,y,dz),w,high,Quaternion.identity,m);
            void Band(float y,float size,string mat)=>Box(mat,0,y,0,b.w+.05f,size,b.d+.05f);
            void Frame(string key,float center,float w,float high,float dz,float r)
            {
                mesh.Rail(key,At(center-w,high,dz),At(center+w,high,dz),r);
                mesh.Rail(key,At(center-w,high+1.15f,dz),At(center+w,high+1.15f,dz),r);
                for(int i=0;i<16;i++)
                {
                    float start=center-w+2*w*i/16;
                    mesh.Rail(key,At(start,high+(i%2)*1.15f,dz),At(start+w/8,high+(1-i%2)*1.15f,dz),r*.62f);
                }
            }
            switch(b.prop)
            {
                case "waterTower":
                    mesh.Column("Footing",At(0,-.15f,0),1.65f,2.45f,2.4f);
                    mesh.Column("Brick",At(0,1.43f,0),10.3f,2.14f,1.95f);
                    mesh.Column("Steel",At(0,11.44f,0),.31f,2.14f,2.14f,bottom:true);
                    mesh.Column("Iron",At(0,11.66f,0),1.12f,2.04f,3.36f,bottom:true);
                    for(int i=0;i<12;i++)
                    {
                        var radial=Turn(i*Mathf.PI/6)*Vector3.forward;
                        mesh.Rail("Steel",At(0,11.52f,0)+radial*2,At(0,12.72f,0)+radial*3.34f,.15f);
                    }
                    mesh.Column("Steel",At(0,12.61f,0),.2f,3.44f,3.44f,bottom:true);
                    mesh.Column("Blue",At(0,12.68f,0),3.82f,3.36f,3.36f);
                    mesh.Column("Slate",At(0,16.46f,0),1.1f,3.76f,.25f,bottom:true);
                    for(int j=0;j<3;j++)mesh.Column("Cream",At(0,12.83f+1.71f*j,0),.17f,3.39f,3.39f);
                    for(int k=0;k<6;k++)Box("Night",0,2.8f+k*1.34f,2.12f-.024f*k,.81f,.82f,.08f);
                    Label("17",0,14.58f,3.41f,2.72f,1.67f,"Blue");
                    break;
                case "freight":
                    for(int i=0;i<(h>4?2:1);i++)
                    {
                        float y=i*2.65f;
                        string tint=((int)(x+z+i)%3) switch {0=>"Blue",1=>"Oxide",_=>"Green"};
                        Box(tint,0,y+1.325f,0,7,2.61f,2.65f);
                        for(int k=0;k<27;k++)Box(tint,-3.25f+k*.25f,y+1.31f,1.346f,.095f,2.45f,.068f);
                        foreach(int a in new[]{-1,1})
                        {
                            Box("Iron",0,y+1.325f+a*1.26f,0,7.04f,.124f,2.81f);
                            Box("Iron",a*3.49f,y+1.31f,1.332f,.091f,2.59f,.12f);
                            for(int j=-1;j<=1;j++)Box("Steel",a*3.528f,y+1.34f,j*.881f,.073f,2.4f,.072f);
                        }
                        Box("Stripe",2.79f,y+2.15f,1.395f,.8f,.31f,.035f);
                        if(i==0 && tint=="Blue")Label("СДВИГ",-.77f,y+1.39f,1.41f,3.53f,.94f,tint);
                        else Label("РС  "+(int)(x*3+z*5+i*27),-2.25f,y+1.94f,1.41f,1.74f,.4f,tint);
                    }
                    break;
                case "hoist":
                    Box("Oxide",0,h*.5f,0,b.w,h,b.d);
                    for(int j=0;j<7;j++)Band(.22f+j*.42f,.42f,(j&1)==0?"Stripe":"Iron");
                    if(x<site.startX)
                    {
                        Box("Oxide",7.1f,9.5f,0,22,1.63f,3.3f);
                        Frame("Iron",7.1f,10.6f,9,1.78f,.144f);
                        Box("Stripe",11.4f,8.1f,1.11f,2.19f,1.42f,2.11f);
                        Box("Night",11.4f,8.26f,2.19f,1.97f,.89f,.1f);
                        for(int j=0;j<2;j++)Box("Charcoal",4+j*.76f,7.28f,0,.071f,3.4f,.08f);
                        Box("Stripe",4.35f,5.45f,0,2.53f,.48f,1.2f);
                        Label("ПОГРУЗКА    02",7.1f,9.57f,1.94f,8.14f,1.56f,"Oxide");
                    }
                    break;
                case "shelter":
                    Box("Blue",0,1.62f,0,b.w,3.19f,b.d);
                    Box("Iron",0,3.36f,0,4.19f,.21f,7.29f);
                    Box("Sill",-1.71f,1.57f,0,.07f,2.45f,6.41f);
                    for(int i=0;i<4;i++)Box("Night",-1.758f,1.67f,-2.3f+i*1.54f,.064f,2.02f,1.39f);
                    Label("ПОСЁЛОК",0,2.81f,3.46f,3.16f,.69f,"Blue");
                    Box("Cream",0,1.52f,3.413f,1.48f,1.59f,.09f);
                    for(int j=0;j<6;j++)Box("Slate",0,2.13f-j*.179f,3.475f,1.24f,.062f,.018f);
                    break;
                case "pipePier":
                    Box("Footing",0,3.25f,0,b.w,6.5f,b.d);
                    for(int i=0;i<6;i++)Band(.19f+i*.38f,.38f,(i&1)==0?"Iron":"Stripe");
                    if(x<site.startX)
                    {
                        Box("Iron",7.9f,6.48f,0,17.47f,.53f,3.6f);
                        Frame("Steel",7.9f,8.55f,6.48f,1.74f,.18f);
                        for(int j=0;j<3;j++)
                        {
                            float a=6.92f+j*.75f;
                            Box(j==1?"Oxide":"Steel",1,a,-.51f+j*.51f,35.5f,.69f,.69f);
                        }
                        for(int j=0;j<5;j++)Box("Worklight",1.65f+j*3.11f,6.183f,.6f,1.37f,.094f,.46f);
                        Label("ЗАВОД    №17",7.9f,7.54f,1.94f,8.92f,2.04f,"Oxide");
                    }
                    break;
                case "silo":
                    mesh.Column("Iron",b.Pos,.96f,3.5f,3.5f);
                    mesh.Column("LightSteel",At(0,.9f,0),11.42f,3.33f,3.33f);
                    for(int j=0;j<6;j++)mesh.Column(j==4?"Oxide":"Steel",At(0,1.02f+j*2.21f,0),j==4?1.23f:.101f,3.37f,3.37f);
                    mesh.Column("Steel",At(0,12.3f,0),1.38f,3.5f,.83f);
                    for(int j=0;j<19;j++)Box("Iron",1.71f,1+j*.6f,2.95f,.83f,.092f,.095f);
                    break;
                case "carriage":
                    Box("Slate",0,.12f,0,5.4f,.25f,b.d+18);
                    for(int j=0;j<53;j++)
                        Box("Board",0,.29f,-25+j*.969f,3.82f,.13f,.22f);
                    for(int j=0;j<2;j++)
                    {
                        float center=(j-.5f)*17;
                        Box("Iron",0,.92f,center,3.14f,.49f,16.1f);
                        for(int jx=0;jx<4;jx++)
                        {
                            float axis=center+(jx<2?-6.8f:4.94f)+(jx%2)*1.9f;
                            for(int k=0;k<4;k++)
                                mesh.Box("Charcoal",At(0,.83f,axis),3.19f,.72f,.72f,Quaternion.Euler(k*22.5f,0,0));
                            Box("Steel",0,.83f,axis,3.29f,.29f,.29f);
                        }
                        Box("Green",0,2.79f,center,3.91f,3.31f,16.34f);
                        Box("Iron",0,4.45f,center,3.95f,.31f,16.42f);
                        Box("Steel",0,4.66f,center,3.24f,.181f,16.25f);
                        for(int s=-1;s<=1;s+=2)
                        {
                            Box("Steel",1.18f*s,.413f,0,.13f,.174f,52);
                            Box("Stripe",s*1.96f,2.26f,center,.021f,.209f,16.31f);
                            Box("Cream",s*1.96f,4.07f,center,.021f,.09f,16.31f);
                            Box("Night",s*.64f,2.9f,center+8.21f,.65f,1.31f,.07f);
                            Box("Oxide",s*1.51f,1.83f,center+8.21f,.44f,.32f,.07f);
                            for(int i=-3;i<=3;i++)
                            {
                                Box("Cream",1.974f*s,3.23f,center+i*1.85f,.064f,1.29f,1.36f);
                                Box("Night",2.019f*s,3.23f,center+i*1.85f,.043f,1.17f,1.23f);
                                Box("LightSteel",2.061f*s,3.48f,center+i*1.85f,.034f,.058f,1.225f);
                            }
                        }
                        Label("ДЕПО",0,3.92f,center+8.27f,2.18f,.43f,"Green");
                    }
                    break;
                case "platform":
                    Box("Steel",0,2.23f,0,.44f,4.48f,.44f);
                    for(int j=0;j<5;j++)Band(.25f+.4f*j,.4f,j%2==1?"Iron":"Stripe");
                    Box("Slate",0,4.61f,0,6.43f,.24f,8.05f);
                    Box("Blue",-3.22f,4.58f,0,.128f,.49f,8.044f);
                    for(int a=-1;a<=1;a+=2)
                    {
                        mesh.Rail("Iron",At(0,2.89f,0),At(a*2.78f,4.52f,0),.18f);
                        Box("Worklight",a*1.46f,4.31f,0,.32f,.13f,3.7f);
                    }
                    if(z>site.startZ-10)Label("ПУТЬ   1",0,3.91f,4.14f,4.76f,1.11f,"Blue");
                    break;
                case "railSignal":
                    mesh.Column("Steel",b.Pos,h,.192f,.13f);
                    Box("Night",0,4.89f,0,1.16f,2.94f,.7f);
                    for(int k=0;k<3;k++)Box(k==1?"ReadyLamp":"Slate",0,5.79f-k*.87f,.36f,.64f,.64f,.111f);
                    Label("17",0,2.54f,0,.93f,.85f,"Blue");
                    break;
                case "logs":
                    for(int i=0;i<4;i++)for(int j=0;j<6-i;j++)
                    {
                        float u=(j-(5-i)*.5f)*.69f,y=.34f+i*.549f;
                        var pos=At(u,y,-b.d*.5f);
                        // Rotated octagonal timber, with lighter visible cut faces.
                        for(int k=0;k<2;k++)
                        {
                            var q=Quaternion.Euler(0,0,k*45f);
                            mesh.Box("Board",At(u,y,0),.478f,.478f,b.d,q);
                            mesh.Box("Cream",pos+Vector3.forward*(b.d+.018f),.427f,.427f,.048f,q);
                        }
                    }
                    break;
                case "fir":
                    mesh.Column("Board",b.Pos,h*.89f,.26f,.063f,7);
                    for(int j=0;j<5;j++)
                    {
                        float r=h*(.198f-j*.023f);
                        var pos=At(0,h*(.186f+j*.14f),0);
                        mesh.Column("Green",pos,h*.307f,r,.038f,9);
                        if(j<3 && h>8)for(int a=0;a<6;a++)
                        {
                            float angle=a*1.0472f+x+j*1.3f;
                            Vector3 side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                            var foot=pos+side*(.59f*r)+Vector3.down*(r*(.17f+.09f*Mathf.Cos(a*x+z)));
                            mesh.Column("Green",foot,r*(.63f+.25f*Mathf.Sin(z+a)),.424f*r,.02f,5);
                        }
                        mesh.Column("Green",pos-Vector3.up*.42f,.43f,.19f,r,8);
                    }
                    break;
                case "monument":
                    Box("Footing",0,.28f,0,b.w,.54f,b.d);
                    Box("Slate",0,1.08f,0,3,1.3f,3);
                    for(int i=0;i<3;i++)
                        mesh.Box("Oxide",At(i*.72f-.69f,2.91f,.38f),.48f,3.27f,.48f,Quaternion.Euler(0,0,-19));
                    Label("1958",0,1.14f,1.6f,2.56f,.86f,"Iron");
                    break;
                case "planter":
                    Box("Footing",0,.35f,0,b.w,.7f,b.d);
                    Box("Verge",0,.71f,0,b.w-.23f,.04f,b.d-.35f);
                    for(int j=0;j<10;j++)mesh.Column("Olive",At(0,.73f,j-4.5f),.38f,.65f,.41f,7);
                    break;
                case "bracePier":
                    Box("Footing",0,5.5f,0,b.w,11,b.d);
                    Band(.65f,1.28f,"Slate");Band(2.3f,.34f,"Stripe");
                    if(x<site.startX)
                    {
                        Box("Iron",7.3f,7.55f,0,15.76f,1.23f,1.61f);
                        for(int a=0;a<2;a++)
                        {
                            float u=a*14.6f;
                            mesh.Rail("Steel",At(u,4.02f,0),At(u+(a==0?3.25f:-3.25f),7.21f,0),.79f);
                            Box("Worklight",u,4.45f,.84f,.41f,1.2f,.111f);
                        }
                        Box("Worklight",7.3f,6.9f,0,2.66f,.13f,.38f);
                        if(Mathf.Abs(z-site.startZ+17)<1)Label("КОЛЛЕКТОР   08",7.3f,7.4f,.93f,7.16f,1.51f,"Blue");
                    }
                    break;
                case "servicePipe":
                    for(int k=0;k<3;k++)
                    {
                        float y=1+k*1.64f;
                        for(int i=0;i<2;i++)mesh.Box(k==0?"Oxide":"Steel",At(0,y,0),1.05f,1.05f,b.d,Quaternion.Euler(0,0,i*45f));
                        for(int j=0;j<7;j++)Box("Iron",0,y,j*7-21,1.39f,1.39f,.28f);
                    }
                    break;
                default:return false;
            }
            return true;
        }
    }
}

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
        string Paint => site.goal=="sorting"?"Green":site.goal=="relay"?"Blue":"Oxide";

        void Prop(Block b,SectorGeometry geometry=null,Transform owner=null)
        {
            var g=geometry??this.g;
            var root=owner??this.root;
            if(b.gate!=0)return;
            if(b.line>0){InstallLine(b);return;}
            float w=Mathf.Max(b.w,b.d),d=Mathf.Min(b.w,b.d),h=b.h;
            Quaternion rot=Turn(b.angle+(b.w<b.d?Mathf.PI*.5f:0));
            Vector3 p=b.Pos;
            Vector3 At(float x,float y,float z)=>p+rot*new Vector3(x,y,z);
            void Box(string key,float x,float y,float z,float a,float v,float c)=>g.Box(key,At(x,y,z),a,v,c,rot);
            if(w>100 && !b.crate && string.IsNullOrEmpty(b.prop)){Fence(p,rot,w,h,d);return;}
            if(b.crate)
            {
                int count=b.w*b.d>2.2f?2:1;
                for(int i=0;i<count;i++)
                {
                    var c=Object.Instantiate(art.Prop("Crate"),root).transform;
                    c.SetPositionAndRotation(At((i-(count-1)*.5f)*w*.467f,0,0),rot);
                    FitProp(c,w/count*.96f,h,d*.95f);
                }
                return;
            }
            switch(b.prop)
            {
                case "cabinet":
                    // The left door stays closed. The right bay is open, including after the last pickup.
                    Box("Sill",0,.032f,0,1.19f,.065f,.73f);
                    Box("Night",0,.076f,0,1.02f,.07f,.50f);
                    Box("Iron",0,1.956f,-.163f,1.22f,.056f,.947f);
                    Box("Slate",0,1.987f,-.163f,1.244f,.031f,.957f);
                    Box("Steel",0,1.918f,-.628f,1.21f,.066f,.034f);
                    Box("Iron",0,1.906f,-.417f,.894f,.067f,.165f);
                    Box("LightSteel",0,1.879f,-.417f,.826f,.032f,.13f);
                    foreach(float side in new[]{-.51f,.51f})
                    {
                        g.Rail("Iron",At(side,1.61f,-.257f),At(side,1.945f,-.586f),.041f);
                        Box("Stripe",side*.999f,.084f,-.253f,.063f,.065f,.023f);
                    }
                    Box("Iron",0,1,.24f,1.08f,1.82f,.06f);
                    Box("Steel",0,1.89f,0,1.08f,.068f,.56f);
                    Box("Steel",0,.125f,0,1.08f,.055f,.56f);
                    for(int i=-1;i<=1;i++)Box("Steel",.52f*i,1,0,.042f,1.74f,.54f);
                    for(int i=1;i<=3;i++)
                    {
                        Box("Steel",.26f,.13f+.422f*i,0,.481f,.042f,.52f);
                        Box("Stripe",.26f,.13f+.422f*i,-.268f,.445f,.032f,.012f);
                    }
                    Box("Iron",-.26f,1,-.245f,.485f,1.74f,.06f);
                    Box("Blue",-.26f,1,-.275f,.454f,1.684f,.03f);
                    for(int i=0;i<5;i++)
                    {
                        Box("Night",-.26f,.28f+i*.052f,-.292f,.34f,.023f,.015f);
                        Box("Night",-.26f,1.52f+i*.052f,-.292f,.34f,.023f,.015f);
                    }
                    Box("Iron",-.098f,1,-.304f,.077f,.243f,.036f);
                    Box("Stripe",-.098f,1,-.334f,.036f,.19f,.04f);
                    for(int i=0;i<2;i++)Box("Steel",-.5f,.42f+i*1.14f,-.291f,.052f,.13f,.043f);
                    break;
                case "rock": case "marker":
                    var landmark=art.Piece(b.prop,root);
                    landmark.SetPositionAndRotation(p,b.prop=="rock"?Turn(b.x):rot);
                    break;
                case "tree":
                    var tree=Object.Instantiate(art.Prop("Tree"),root).transform;
                    tree.SetPositionAndRotation(p+Vector3.down*.105f,Turn(b.x+b.z*4.3f));
                    tree.localScale=Vector3.one*(h/4.5f);
                    break;
                case "truck": case "van":
                    var truck=Object.Instantiate(art.Prop(b.prop=="truck"?"Truck":"Van"),root).transform;
                    truck.SetPositionAndRotation(p,rot);
                    FitProp(truck,w,h,d,true);
                    break;
                case "container": case "tower": case "bench": case "screen": case "tank": case "rack":
                    var model=art.Piece(b.prop,root);
                    model.SetPositionAndRotation(p,rot);
                    FitProp(model,w,h,d);
                    break;
                case "rail":
                    for(float i=.08f;i<w;i+=1.85f)Box("Iron",i-w/2,h/2,0,.08f,h,.08f);
                    Box("Stripe",0,h,0,w,.09f,.093f);
                    Box("Steel",0,h*.5f,0,w,.061f,.061f);
                    Box("Iron",0,.055f,0,w,.125f,.135f);
                    break;
                case "parapet":
                    Box("ShadowBrick",0,h/2,0,w,h,d);
                    Box("Steel",0,h,0,w+.05f,.113f,d+.13f);
                    break;
                case "stringer":break;
                case "return":case "tunnel": case "lintel":
                    Box("Footing",0,h/2,0,w,h,d);
                    if(h>2)
                    {
                        Box("Oxide",0,1.48f,0,w,.19f,d+.025f);
                        Box("Slate",0,.38f,0,w,.72f,d+.017f);
                    }
                    break;
                case "skylight":case "vent":
                    Box("Sill",0,.12f,0,w+.22f,.24f,d+.24f);
                    Box("Steel",0,h*.5f,0,w,h,d);
                    Box("Iron",0,h,0,w+.2f,.12f,d+.16f);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Box(b.prop=="vent"?"Night":"Glass",0,h*.6f,side*(d/2+.02f),w-.25f,h*.64f,.055f);
                        for(float x=.34f;x<w-.13f;x+=.49f)Box("LightSteel",x-w/2,h*.6f,side*(d/2+.067f),.065f,h*.68f,.095f);
                    }
                    break;
                case "stack":
                    Stack(p,h,1f);
                    break;
                case "guide":
                    g.Box("Iron",p+Vector3.up*1.7f,.13f,3.45f,.14f);
                    g.Sign("ДИСПЕТЧЕРСКАЯ",p+Vector3.up*3.04f,4.19f,.64f,Quaternion.identity,"Oxide");
                    g.Sign("ДЕПО",p+Vector3.up*2.32f,4.19f,.61f,Quaternion.identity,"Blue");
                    break;
                case "wall": case "facade": case "dispatch": case "depot": case "pump":case "loft":
                    bool inside=b.prop=="wall";
                    string stone=inside?"Lime":b.prop=="depot"?"Sage":b.prop=="loft"?"Sill":"Brick";
                    Box(stone,0,h*.5f,0,w,h,d);
                    Box(inside?Paint:"Footing",0,.51f,0,w+.014f,1.02f,d+.066f);
                    Box(inside?"Stripe":"Sill",0,1.07f,0,w+.021f,.076f,d+.084f);
                    Box("Iron",0,h-.035f,0,w+.064f,.21f,d+.19f);
                    int n=Mathf.Max(1,Mathf.RoundToInt(w/3.6f));
                    float cell=w/n;
                    for(int i=0;i<n;i++)
                    {
                        float x=cell*(i+.5f)-w/2;
                        Box("Sill",x-cell/2+.12f,h*.5f,0,.195f,h,d+.195f);
                        if(inside || cell<2 || h<3.7f)continue;
                        float cy=h*.665f,ww=cell*.68f,wh=h*.365f;
                        for(int side=-1;side<=1;side+=2)
                        {
                            Box("Iron",x,cy,side*(d*.5f+.025f),ww+.12f,wh+.12f,.074f);
                            Box(i%4==1?"Glass":"Window",x,cy,side*(d*.5f+.072f),ww,wh,.04f);
                            for(int t=-1;t<=1;t++)Box("Steel",x+t*ww*.25f,cy,side*(d*.5f+.105f),.036f,wh,.04f);
                            Box("Steel",x,cy,side*(d*.5f+.105f),ww,.044f,.04f);
                            Box("Sill",x,cy-wh/2,side*(d*.5f+.145f),ww+.29f,.11f,.315f);
                        }
                    }
                    break;
                default:
                    Box("Slate",0,h/2,0,w,h,d);
                    Box("Stripe",0,h*.77f,0,w+.03f,.118f,d+.03f);
                    break;
            }
        }

        // Fit imported props in local axes. Orientation and occlusion remain server-owned.
        internal static void FitProp(Transform t,float w,float h,float d,bool turn=false)
        {
            var saved=t.localRotation;
            t.localRotation=Quaternion.identity;
            var renderers=t.GetComponentsInChildren<Renderer>();
            if(renderers.Length==0){t.localRotation=saved;return;}
            var bounds=renderers[0].bounds;
            foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            if(turn && bounds.size.z>bounds.size.x){saved*=Quaternion.Euler(0,90,0);(w,d)=(d,w);}
            Vector3 ratio=new Vector3(w/Mathf.Max(.02f,bounds.size.x),h/Mathf.Max(.02f,bounds.size.y),d/Mathf.Max(.02f,bounds.size.z));
            var correction=bounds.center-t.position;correction.y=bounds.min.y-t.position.y;
            t.localScale=Vector3.Scale(t.localScale,ratio);
            t.localRotation=saved;
            t.position-=saved*Vector3.Scale(correction,ratio);
        }

        void Entrance(Opening gate)
        {
            var p=gate.Pos;
            var q=Quaternion.Euler(0,gate.vertical?90:0,0);
            float w=gate.span;
            var block=site.blocks.FirstOrDefault(b=>b.gate==gate.id && gate.id!=0);
            void Slot(string key,float x,float y,float z,float a,float h,float d)=>
                g.Box(key,p+q*new Vector3(x,y,z),a,h,d,q);
            if(block!=null)
            {
                g.Flush("Рамы");
                Slot("Charcoal",0,2.02f,0,w,4.04f,0.22f);
                for(float y=.13f;y<4;y+=.218f)Slot("Slate",0,y,0,w-.09f,.178f,.257f);
                for(int i=-1;i<=1;i+=2)Slot("Stripe",0,1.35f,.145f*i,w,.21f,.042f);
                shutters[gate.id]=g.Flush("Ворота "+gate.id);
            }
            for(int k=-1;k<=1;k+=2)
            {
                Slot("Iron",k*(w/2+.08f),2.2f,0,.27f,4.4f,.73f);
                for(int i=0;i<5;i++)Slot("Stripe",k*(w/2+.08f),.32f+i*.38f,0,.29f,.211f,.75f);
            }
            Slot("Iron",0,4.28f,0,w+.54f,.39f,.82f);
            Slot("Sill",0,4.83f,0,w+.18f,.7f,.48f);
            Slot("Stripe",0,.015f,0,w,.023f,.14f);
            bool entry=gate.a>10 || gate.b>10;
            bool central=entry && Mathf.Abs(p.x-site.startX)<.2f && gate.b==13;
            for(int s=-1;s<=1;s+=2)
            {
                var face=q*Quaternion.Euler(0,s<0?0:180,0);
                int room=s<0?gate.a:gate.b;
                string name=room>10?"ДВОР":"ЦЕХ  "+room.ToString("00");
                if(central && s<0)name="ЗАВОД   17";
                else if(gate.release>0 && gate.release!=(s<0?gate.b:gate.a))name="ИЗ ЦЕХА "+gate.release.ToString("00");
                g.Sign(name,p+q*new Vector3(0,4.38f,s*.48f),Mathf.Max(2.1f,w-.27f),.74f,face,gate.release>0?"Oxide":Paint);
            }
        }
        GameObject supplyLights;
        void SupplyLights()
        {
            var cabinets=site.blocks.Where(b=>b.prop=="cabinet").ToArray();
            if(cabinets.Length==0)return;
            foreach(var b in cabinets)
                g.Box("Worklight",b.Pos+new Vector3(0,1.861f,-.417f),.808f,.028f,.124f);
            supplyLights=g.Flush("Освещение участка");
            foreach(var b in cabinets)
            {
                var socket=CampaignLibrary.Root(supplyLights.transform,"Подсветка шкафа");
                socket.position=b.Pos+new Vector3(0,1.69f,-.565f);
                var bulb=socket.gameObject.AddComponent<Light>();
                bulb.type=LightType.Point;
                bulb.color=new Color(1,.856f,.63f);
                bulb.intensity=2.2f;
                bulb.range=3.45f;
                bulb.shadows=LightShadows.None;
            }
            supplyLights.SetActive(false);
        }

        void Signs()
        {
            if(site.district?.buildings?.Length>0)
            {
                g.Sign("ДИСПЕТЧЕРСКАЯ",P(22,3.92f,60.33f),8.28f,1.09f,Quaternion.identity,"Oxide");
                g.Sign("ДЕПО",P(126,3.93f,58.31f),5.32f,1.23f,Quaternion.identity,"Blue");
                g.Sign("НАСОСНАЯ",P(72,3.17f,18.32f),6.83f,1.23f,Quaternion.identity,"Green");
                foreach(var side in new[]{-1,1})g.Sign("НАСОСНАЯ",P(72+8.24f*side,3.77f,6),3.9f,.85f,Quaternion.Euler(0,-side*90,0),"Green");
            }
            float x=site.startX,z=site.startZ;
            for(float off=3.4f;off<17;off+=3.1f)g.Box("Tape",x,.017f,z-off,.137f,.018f,1.45f);
            ExtractionPosts();
        }
        void Range()
        {
            g.Box("Floor",8,-.11f,13,16,.22f,26);
            g.Box("Slate",8,5.13f,13,16,.28f,26);
            foreach(var b in site.blocks)
            {
                g.Box("ShadowBrick",b.Pos+Vector3.up*2.5f,b.w,5,b.d);
                g.Box("Oxide",b.Pos+Vector3.up*.53f,b.w+.076f,1.06f,b.d+.076f);
            }
            for(int z=1;z<=25;z+=4)
            {
                g.Box("Iron",8,4.78f,z,16,.22f,.27f);
                for(int x=3;x<16;x+=5)Lamp(P(x,4.58f,z));
                foreach(int side in new[]{0,16})g.Box("Steel",side,2.36f,z,.31f,4.72f,.31f);
            }
            for(int i=0;i<6;i++)g.Box("Tape",.5f+i*3,.014f,11,.071f,.02f,20);
            g.Box("Stripe",8,.012f,20.7f,16,.018f,.25f);
            g.Sign("ПОЛИГОН  17",P(8,3.83f,.06f),7.3f,1.3f,Quaternion.identity,"Green");
            g.Flush("Полигон");
        }
        void InstallLine(Block b)
        {
            var source=walk.east.stations[b.line];
            var anchor=Object.Instantiate(source.anchor,root);
            anchor.SetPositionAndRotation(b.Pos,Quaternion.Euler(0,180,0));
            anchor.localScale=new Vector3(.62f,.98f,1);
            anchor.gameObject.SetActive(true);
            var parts=anchor.GetComponentsInChildren<MeshRenderer>(true);
            var lamp=parts.First(r=>r.name=="Beacon");
            var parcel=parts.First(r=>r.name=="Package").transform;
            machines[b.line]=new YardWalk.Equipment {anchor=anchor,rollers=anchor.GetComponent<AudioSource>(),package=parcel,
                lens=lamp,idle=source.idle,ready=source.ready,running=source.running};
            indicators[b.line]=new YardLine();
        }
        void ExtractionPosts()
        {
            if(!site.AutoExit){Exit(P(site.startX,.029f,site.startZ),"RunLamp");return;}
            foreach(var e in site.exits)
            {
                var p=e.Pos;
                var facing=p-P(site.startX,p.y,site.startZ);
                var turn=Quaternion.LookRotation(facing);
                float radius=e.radius;
                Exit(p+Vector3.up*.045f,"RunLamp",radius);
                // Keep the approach and the centre of the marked circle unobstructed.
                Vector3 At(float dx,float y,float dz)=>p+turn*new Vector3(dx,y,dz);
                foreach(float side in new[]{-1f,1f})
                {
                    float x=side*1.52f;
                    var foot=At(x,-.18f,radius*.78f);
                    g.Column("Footing",foot,.53f,.26f,.21f);
                    g.Column("Steel",foot,3.71f,.094f,.094f);
                    for(int j=0;j<4;j++)g.Column(j%2==0?"Cream":"Green",foot+Vector3.up*(.56f+j*.23f),.23f,.112f,.112f);
                    g.Column("Iron",foot+Vector3.up*3.67f,.15f,.19f,.19f);
                    g.Column("RunLamp",foot+Vector3.up*3.82f,.29f,.146f,.118f);
                }
                var board=At(0,3,radius*.78f);
                g.Box("Iron",board,3.64f,.95f,.22f,turn);
                foreach(int side in new[]{0,1})
                {
                    var face=turn*Quaternion.Euler(0,180*side,0);
                    g.Sign("ЭВАКУАЦИЯ",board+face*Vector3.back*.13f,3.44f,.79f,face,"Green");
                }
                g.Box("RunLamp",board+Vector3.up*.51f,3.48f,.075f,.24f,turn);
            }
        }
        void Exit(Vector3 p,string mat,float radius=1.98f)
        {
            const int n=34;
            for(int i=0;i<n;i++)
            {
                float angle=i*2*Mathf.PI/n;
                var r=Turn(angle);
                g.Box(mat,p+r*Vector3.forward*radius,.164f*radius,.027f,.105f,r);
            }
        }
    }
}

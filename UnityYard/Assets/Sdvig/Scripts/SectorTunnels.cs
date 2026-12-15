using System.Collections.Generic;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        internal static bool IsTunnel(Sector m)=>m?.region==8 && m.district?.trails?.Length>0 &&
            m.district.trails[0].kind=="tunnel";

        internal struct TunnelBay
        {
            public Vector3 center,forward;
            public float width;
            public bool amber;
        }

        // Both the streamed ceiling fixtures and the small pool of live lights
        // use the same positions, including after a turn or a room transition.
        internal static IEnumerable<TunnelBay> TunnelBays(Sector m)
        {
            foreach(var path in m.district.trails)
            for(int i=1;i<path.nodes.Length;i++)
            {
                var a=path.nodes[i-1].Pos;
                var delta=path.nodes[i].Pos-a;
                if(delta.sqrMagnitude<1)continue;
                int count=Mathf.Max(1,Mathf.RoundToInt(delta.magnitude/7));
                for(int j=0;j<count;j++)
                    yield return new TunnelBay{center=a+delta*((j+.5f)/count),forward=delta.normalized,
                        width=path.width,amber=path.kind=="service" || (i+j)%5==0};
            }
        }

        void TunnelShell()
        {
            // Continuous slabs seal all bends and irregular junctions. Detail
            // meshes and wall runs belong to cells and unload independently.
            g.Box("Floor",site.width*.5f,-.15f,site.depth*.5f,site.width+4,.3f,site.depth+4);
            g.Box("Footing",site.width*.5f,5.16f,site.depth*.5f,site.width+4,.32f,site.depth+4);
            g.Flush("Пол и перекрытие коллектора");
            void Portal(Vector3 p,Quaternion rotation,string title,bool exit)
            {
                string lens=exit?"RunLamp":"Worklight";
                var board=p+Vector3.up*3.18f;
                foreach(float side in new[]{-1f,1f})
                    g.Box("Steel",board+rotation*new Vector3(side*1.17f,.91f,0),.077f,1.87f,.095f,rotation);
                g.Box("Iron",board,3.04f,.81f,.23f,rotation);
                g.Box(lens,board+Vector3.up*.434f,2.94f,.065f,.24f,rotation);
                for(int j=0;j<2;j++)
                {
                    var face=rotation*Quaternion.Euler(0,180*j,0);
                    g.Sign(title,board+face*Vector3.back*.132f,2.91f,.673f,face,exit?"Green":"Blue");
                }
            }
            if(site.AutoExit)foreach(var e in site.exits)
            {
                Exit(e.Pos+Vector3.up*.045f,"RunLamp",e.radius);
                Portal(e.Pos,Quaternion.LookRotation(e.Pos-P(site.startX,e.y,site.startZ)),"ЭВАКУАЦИЯ",true);
            }
            foreach(var c in site.crossings)
                Portal(c.Pos,Turn(c.side*Mathf.PI*.5f),c.name.ToUpperInvariant(),false);
            Portal(P(site.startX,0,site.startZ-9),Quaternion.identity,"КОЛЛЕКТОР   08",false);
            g.Flush("Подземные переходы");
        }

        void TunnelCell(Cell cell,SectorGeometry mesh)
        {
            foreach(var b in cell.blocks)
            {
                if(b.prop=="tunnelWall")TunnelWall(mesh,b);
                else
                {
                    Prop(b,mesh,cell.detail);
                    if(b.prop=="rack")
                        foreach(var room in site.district.buildings)
                            if(room.kind=="pumpHall" && room.Contains(b.x,b.z))
                            {
                                PumpManifold(mesh,b,(room.x1+room.x2)*.5f);
                                break;
                            }
                }
            }
            foreach(var span in cell.spans)
            {
                var rotation=Quaternion.LookRotation(span.forward);
                Vector3 At(float x,float y,float z)=>span.center+rotation*new Vector3(x,y,z);
                void Box(string key,float x,float y,float z,float w,float h,float d)
                    =>mesh.Box(key,At(x,y,z),w,h,d,rotation);
                Box("Steel",0,4.87f,0,span.width+.08f,.28f,.22f);
                Box("Iron",0,4.72f,0,span.width+.1f,.062f,.37f);
                Box("Iron",0,4.57f,0,1.97f,.26f,.58f);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(span.amber?"ReadyLamp":"Worklight",0,4.42f,k*.122f,1.78f,.062f,.154f);
                    Box("Steel",k*.92f,4.413f,0,.1f,.102f,.55f);
                }
                // Shallow joints, not traffic paint.
                Box("Slate",0,.001f,0,span.width-.14f,.003f,.025f);
            }
            foreach(var room in cell.buildings)TunnelChamber(mesh,room);
            mesh.Flush("Коллектор · галереи");
        }

        static void PumpManifold(SectorGeometry mesh,Block rack,float roomX)
        {
            // All fittings stay inside the rack footprint, facing the aisle.
            float inward=Mathf.Sign(roomX-rack.x);
            Vector3 At(float x,float y,float z)=>rack.Pos+new Vector3(x*inward,rack.h+y,z);
            mesh.Box("Iron",At(0,.02f,0),1.08f,.12f,4.76f);
            mesh.Rail("Oxide",At(-.12f,1.28f,-2.14f),At(-.12f,1.28f,2.14f),.34f);
            for(int j=-1;j<=1;j++)
            {
                float z=j*1.58f;
                mesh.Column("Steel",At(-.12f,.06f,z),1.24f,.21f,.21f,12);
                mesh.Column("Blue",At(-.12f,.31f,z),.58f,.37f,.37f,12,true);
                mesh.Column("Iron",At(-.12f,.88f,z),.1f,.4f,.4f,12,true);
                mesh.Box("Steel",At(.26f,.61f,z),.51f,.12f,.12f);
                Vector3 Rim(int i)=>At(.49f,.61f+.34f*Mathf.Cos(i*Mathf.PI/5),z+.34f*Mathf.Sin(i*Mathf.PI/5));
                for(int i=0;i<10;i++)mesh.Rail("Oxide",Rim(i),Rim(i+1),.067f);
                for(int i=0;i<5;i++)mesh.Rail("Stripe",At(.49f,.61f,z),Rim(2*i),.044f);
            }
        }

        static void TunnelWall(SectorGeometry mesh,Block wall)
        {
            float length=Mathf.Max(wall.w,wall.d),half=Mathf.Min(wall.w,wall.d)*.5f;
            var turn=wall.w>=wall.d?Quaternion.identity:Quaternion.Euler(0,90,0);
            mesh.Box("ShadowBrick",wall.Pos+Vector3.up*(wall.h*.5f),wall.w,wall.h,wall.d);
            // North wall of the first bend in Collector.Plan.
            if(wall.z==456 && Mathf.Abs(wall.x-288)<wall.w*.5f)
            {
                var board=P(288,2.08f,wall.z+half+.15f);
                mesh.Box("Iron",board,2.16f,.92f,.1f);
                mesh.Box("Blue",board+Vector3.back*.061f,2.06f,.82f,.04f);
                var tip=board+new Vector3(.77f,0,-.106f);
                mesh.Box("Stripe",tip+Vector3.left*.8f,1.6f,.13f,.069f);
                for(int i=-1;i<=1;i+=2)
                    mesh.Rail("Stripe",tip,tip+new Vector3(-.41f,i*.29f,0),.122f);
            }
            int bays=Mathf.Max(1,Mathf.RoundToInt(length/4.7f));
            for(int face=0;face<2;face++)
            {
                var rot=face==0?turn:turn*Quaternion.Euler(0,180,0);
                Vector3 At(float x,float y,float z)=>wall.Pos+rot*new Vector3(x,y,z+half);
                void Strip(string key,float y,float z,float height,float depth)
                    =>mesh.Box(key,At(0,y,z),length,height,depth,rot);
                Strip("Footing",.72f,.009f,1.44f,.045f);
                Strip("Blue",1.24f,.033f,.41f,.024f);
                Strip("Cream",1.48f,.026f,.047f,.027f);
                Strip("Slate",.145f,.035f,.29f,.117f);
                if(length<.82f)continue;
                // The sloped haunch and its lower lip meet the slab at 5 m.
                mesh.Box("Footing",At(0,4.56f,.44f),length,.27f,1.53f,rot*Quaternion.Euler(-45,0,0));
                Strip("Steel",3.988f,.084f,.13f,.24f);
                // Recessed drain with a narrow steel curb and inspection grates.
                Strip("Iron",.003f,.232f,.009f,.31f);
                Strip("Steel",.007f,.398f,.017f,.04f);
                bool main=face==0;
                // A large return pipe on one side, paired conduits on the other.
                void Tube(string key,float height,float radius,float left,float right)
                {
                    Vector3 Ring(float x,int k)
                    {
                        float a=k*Mathf.PI*.25f;
                        return At(x,height+radius*Mathf.Cos(a),.288f+radius*Mathf.Sin(a));
                    }
                    for(int i=0;i<8;i++)
                    {
                        var a=Ring(left,i);var b=Ring(left,i+1);
                        var c=Ring(right,i+1);var d=Ring(right,i);
                        bool below=i>=2 && i<6;
                        mesh.Triangle(key,a,b,c,below);
                        mesh.Triangle(key,a,c,d,below);
                        mesh.Triangle("Iron",At(left,height,.288f),b,a);
                        mesh.Triangle("Iron",At(right,height,.288f),d,c);
                    }
                }
                void Pipe(string key,float height,float radius)
                {
                    float end=length*.5f;
                    Tube(key,height,radius,-end+.06f,end-.06f);
                    string metal=main?"Steel":"LightSteel";
                    Tube(metal,height,radius+.046f,-end+.009f,-end+.145f);
                    Tube(metal,height,radius+.046f,end-.145f,end-.009f);
                }
                if(main)Pipe("Oxide",3.39f,.227f);
                else {Pipe("Steel",3.49f,.142f);Pipe("Blue",3.12f,.098f);}
                Strip("Iron",2.72f,.113f,.095f,.257f);
                Strip("Charcoal",2.83f,.149f,.107f,.12f);
                for(int i=0;i<bays;i++)
                {
                    float x=length*((i+.5f)/bays-.5f);
                    void Part(string key,float y,float z,float w,float h,float d)
                        =>mesh.Box(key,At(x,y,z),w,h,d,rot);
                    Part("Footing",2.01f,.019f,.265f,4.04f,.186f);
                    Part("Steel",.274f,.07f,.315f,.548f,.147f);
                    Part("Stripe",1.27f,.119f,.27f,.176f,.023f);
                    Part("Iron",3.09f,.304f,.114f,1.04f,.051f);
                    Part("Steel",2.95f,.265f,.136f,.09f,.557f);
                    Part("Steel",3.701f,.265f,.136f,.09f,.557f);
                    Part("Steel",3.34f,.522f,.096f,.7f,.071f);
                    Part("Night",.009f,.225f,.71f,.012f,.28f);
                    for(int j=-2;j<=2;j++)
                        mesh.Box("Steel",At(x+j*.129f,.015f,.227f),.048f,.018f,.277f,rot);
                }
            }
        }

        static void TunnelChamber(SectorGeometry mesh,RectXZ room)
        {
            bool pump=room.kind=="pumpHall";
            float x=(room.x1+room.x2)*.5f,z=(room.z1+room.z2)*.5f;
            float w=room.x2-room.x1,d=room.z2-room.z1;
            string color=pump?"Oxide":"Blue";
            // Hung services leave all the floor space to the server's props.
            foreach(float side in new[]{-1f,1f})
            {
                float xx=x+side*w*.32f;
                mesh.Box("Iron",xx,4.75f,z,.29f,.51f,d);
                mesh.Box(color,xx,4.49f,z,.53f,.12f,d);
                for(int j=-1;j<=1;j++)
                {
                    float zz=z+d*j*.29f;
                    mesh.Box("Steel",xx,4.32f,zz,.82f,.24f,1.92f);
                    mesh.Box("Worklight",xx,4.17f,zz,.65f,.083f,1.78f);
                }
                var facing=side<0?Quaternion.Euler(0,180,0):Quaternion.identity;
                float edge=z+side*(d*.5f-1);
                mesh.Box("Iron",x,4.57f,edge,.15f,.87f,.16f);
                mesh.Sign(pump?"НАСОСНАЯ":"КАМЕРА   08",P(x,3.87f,edge),3.12f,.68f,facing,color);
            }
            mesh.Box(color,x,4.18f,z,w*.68f,.41f,.37f);
            mesh.Box("Iron",x,3.95f,z,w*.69f,.09f,.59f);
            mesh.Column("Steel",P(x,3.51f,z),.4f,.55f,.55f,12,true);
            mesh.Column(pump?"ReadyLamp":"RunLamp",P(x,3.39f,z),.14f,.39f,.39f,12,true);
        }
    }
}

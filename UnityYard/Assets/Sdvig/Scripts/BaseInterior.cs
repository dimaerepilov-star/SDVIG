using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Sdvig.Yard
{
    // Build one off-stage view with the same materials, props and lettering as the actual yard.
    internal sealed class BaseInterior : System.IDisposable
    {
        const int Layer=28;
        readonly CampaignLibrary art;
        readonly YardCase supply;
        readonly Transform root;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly SectorGeometry g;
        readonly Camera camera;

        public BaseInterior(CampaignLibrary art,YardWalk walk,RenderTexture output,int room,int level,
            bool lights,bool shelves,bool clinic,bool lift)
        {
            this.art=art;
            supply=walk.supply;
            root=CampaignLibrary.Root(null,"База смены");
            g=new SectorGeometry(art,root,meshes,walk.lettering);
            Building(room,lights);
            if(room==0)Workshop(level,lights);
            else if(room==1)Storage(shelves,lift);
            else Medical(clinic);
            g.Flush("Интерьер");
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer=Layer;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.receiveShadows=false;
            }
            camera=CampaignLibrary.Root(root,"Обзор").gameObject.AddComponent<Camera>();
            camera.targetTexture=output;
            camera.cullingMask=1<<Layer;
            camera.fieldOfView=38;
            camera.nearClipPlane=.06f;
            camera.farClipPlane=18;
            camera.allowHDR=false;
            camera.useOcclusionCulling=false;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.18f,.24f,.27f);
            camera.transform.position=new Vector3(room==1?-1.42f:1.55f,1.77f,-3.3f);
            camera.transform.LookAt(new Vector3(0,1.32f,1.25f));
            root.position=new Vector3(428,96,-431);
        }
        public void Dispose()
        {
            camera.enabled=false;
            camera.targetTexture=null;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
            foreach(var mesh in meshes)Object.Destroy(mesh);
        }
        void Box(string mat,float x,float y,float z,float w,float h,float d)=>g.Box(mat,new Vector3(x,y,z),w,h,d);
        void Post(string mat,float x,float y,float z,float h,float r)=>g.Column(mat,new Vector3(x,y,z),h,r,r);
        void Sign(string label,float x,float y,float z,float w,float h,string mat="Green")=>
            g.Sign(label,new Vector3(x,y,z),w,h,Quaternion.identity,mat);
        void Place(GameObject prefab,float x,float y,float z,float w,float h,float d,float yaw=0)
        {
            var t=Object.Instantiate(prefab,root).transform;
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));
            SectorView.FitProp(t,w,h,d);
        }
        void Lamp(Vector3 p,Color color,float power,float radius)
        {
            var node=CampaignLibrary.Root(root,"Свет");
            node.position=p;
            var l=node.gameObject.AddComponent<Light>();
            l.type=LightType.Point;
            l.cullingMask=1<<Layer;
            l.intensity=power;
            l.range=radius;
            l.color=color;
        }
        void Building(int room,bool on)
        {
            Box("Floor",0,-.08f,-.5f,7.2f,.16f,7);
            Box("Brick",0,1.65f,2.4f,7.2f,3.3f,.2f);
            Box("Iron",0,3.36f,-.5f,7.2f,.14f,7);
            string wall=room==2?"Sage":"Green";
            Box(wall,0,.59f,2.28f,7,.99f,.09f);
            Box("Cream",0,1.1f,2.23f,7,.055f,.05f);
            Box("Iron",0,.075f,2.2f,7,.15f,.12f);
            foreach(int side in new[]{-1,1})
            {
                Box("ShadowBrick",3.57f*side,1.65f,-.55f,.15f,3.3f,6);
                Box(wall,3.47f*side,.56f,-.55f,.08f,1.12f,6);
                Box("Iron",3.35f*side,1.65f,2.1f,.21f,3.3f,.23f);
                Box("Cream",3.46f*side,1.1f,-.55f,.06f,.055f,6);
                Box("Iron",side*1.22f,3.1f,-.3f,.14f,.22f,6);
                Box("Amber",side*2.35f,.004f,-1.23f,.053f,.008f,3.7f);
            }
            for(int i=0;i<2;i++)
            {
                float y=2.84f+i*.145f;
                g.Rail(i==0?"Oxide":"Steel",new Vector3(-3.55f,y,2.08f),new Vector3(3.55f,y,2.08f),.09f);
                for(int j=-3;j<=3;j++)Box("Iron",j,y,2.08f,.068f,.145f,.15f);
            }
            float sideW=room==1?1:-1;
            float x=3.41f*sideW;
            Box("Iron",x,1.94f,.66f,.11f,1.55f,2.74f);
            for(int j=0;j<4;j++)for(int k=0;k<2;k++)
                Box(k==1?"Frost":"Window",x-sideW*.06f,1.59f+.69f*k,-.295f+.64f*j,.03f,.63f,.58f);
            Box("LightSteel",x-sideW*.09f,1.16f,.66f,.27f,.084f,2.76f);
            Lamp(new Vector3(x*.81f,2,.61f),new Color(.72f,.87f,1),4.5f,5.4f);
            Box("Iron",0,2.84f,.65f,2.16f,.096f,.37f);
            for(int i=-1;i<=1;i+=2)
            {
                Post("Steel",i*.9f,2.85f,.65f,.4f,.014f);
                Box(on?"Worklight":"LightSteel",0,2.761f,.65f+i*.09f,2.04f,.068f,.062f);
            }
            if(on)Lamp(new Vector3(0,2.51f,.69f),new Color(1,.87f,.68f),3.1f,4.55f);
        }
        void Cabinet(float x,float z,int drawers,string mat)
        {
            Box("Iron",x,.481f,z,.83f,.886f,.68f);
            for(int j=0;j<drawers;j++)
            {
                float h=.8f/drawers,y=.087f+h*(j+.5f);
                Box(mat,x,y,z-.352f,.766f,h-.019f,.044f);
                Box("BagHardware",x,y+h*.17f,z-.39f,.39f,.033f,.056f);
                Box("Cream",x+.289f,y,z-.379f,.09f,.037f,.013f);
            }
        }
        void Case(float x,float y,float z,float w,float h,float d,string mat)
        {
            Box(mat,x,y+h*.5f,z,w,h,d);
            Box("Iron",x,y+.76f*h,z,w+.015f,.029f,d+.01f);
            Box("BagHardware",x,y+.66f*h,z-.5f*d,.09f,.07f,.04f);
            Box("Cream",x-.23f*w,y+.36f*h,z-.506f*d,.13f,.043f,.014f);
        }
        void Workshop(int level,bool lights)
        {
            Sign("МАСТЕРСКАЯ  ·  17",-.14f,2.4f,2.15f,2.69f,.44f);
            Box("Steel",-.14f,1.56f,2.16f,2.77f,1.02f,.06f);
            Box("Board",-.14f,1.56f,2.11f,2.69f,.96f,.051f);
            // Stock cards and a plan on the tool board.
            for(int i=0;i<3;i++)
            {
                float x=-1.24f+.35f*i;
                Box("Cream",x,1.681f-i*.058f,2.053f,.302f,.408f,.024f);
                Box("Amber",x,1.854f-i*.058f,2.033f,.105f,.052f,.02f);
                for(int j=0;j<4;j++)Box("Steel",x,1.74f-i*.058f-j*.058f,2.034f,.19f,.016f,.01f);
            }
            Box("Blue",.33f,1.66f,2.052f,.94f,.585f,.033f);
            for(int j=0;j<5;j++)Box("LightSteel",.31f,1.46f+.093f*j,2.022f,.73f,.008f,.013f);
            Box("Cream",.128f,1.65f,2.014f,.01f,.411f,.01f);
            Box("Cream",.512f,1.65f,2.014f,.01f,.411f,.01f);
            Box("Steel",-.14f,.446f,1.7f,3.54f,.11f,.62f);
            foreach(int s in new[]{-1,1})
            {
                Box("Green",s*1.72f-.14f,.46f,1.74f,.098f,.92f,.798f);
                Box("Iron",s*1.72f-.14f,.095f,1.74f,.154f,.19f,.821f);
            }
            Box("Pine",-.14f,.947f,1.72f,3.7f,.099f,.93f);
            Box("Iron",-.14f,.864f,1.282f,3.71f,.077f,.075f);
            Place(supply.wire,-1.23f,1,1.69f,.65f,.208f,.65f,26);
            Place(supply.bulbs[0],.069f,1,1.54f,.184f,.182f,.269f,-53);
            for(int i=0;i<4;i++)Place(supply.bolts[0],-.57f+i*.102f,1,1.554f,.067f,.054f,.196f,i*16);
            Case(.96f,1,1.766f,.781f,.318f,.495f,"Red");
            if(level<3)Place(art.Prop("Drum"),-2.59f,.008f,1.54f,.66f,.951f,.66f);
            Place(art.Prop("Crate"),-2.46f,.005f,.63f,.83f,.634f,.62f,-12);
            Post("Iron",-.28f,.005f,.426f,.624f,.048f);
            Post("Steel",-.28f,.005f,.426f,.065f,.26f);
            Post("Olive",-.28f,.614f,.426f,.094f,.26f);
            if(level>0)Cabinet(-1.3f,1.689f,4,"Green");
            if(level>1)Cabinet(1.09f,1.694f,3,"Green");
            if(level>2)Rack(-2.635f,1.754f,1.16f,4,true);
            if(level>3)Rack(2.373f,1.754f,1.21f,4,true);
            if(level>4)for(int i=0;i<5;i++)Case(-.994f+.413f*i,1.04f,1.978f,.37f,.186f,.203f,i%2==0?"Amber":"Green");
            Box("Iron",1.229f,1.522f,1.882f,.047f,1.068f,.054f);
            Box("Iron",.937f,2.046f,1.873f,.617f,.047f,.05f);
            Post("Green",.633f,1.878f,1.873f,.18f,.128f);
            Post(lights?"ReadyLamp":"LightSteel",.633f,1.831f,1.873f,.054f,.086f);
            if(lights)Lamp(new Vector3(.6f,1.61f,1.47f),new Color(1,.77f,.51f),.58f,2.7f);
        }

        void Rack(float x,float z,float width,int rows,bool stocked)
        {
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Box("Steel",x+i*width*.5f,1.13f,z+j*.351f,.074f,2.26f,.081f);
            for(int i=0;i<=rows;i++)
            {
                float top=.09f+.529f*i;
                Box("Iron",x,top,z,width,.061f,.723f);
                Box("Amber",x,top,z-.361f,width,.042f,.025f);
                if(!stocked || i==rows)continue;
                int count=width>1.3f?3:1;
                for(int j=0;j<count;j++)
                {
                    float p=x+width*.29f*(j-count/2);
                    if((i+j)%3==0)Place(art.Prop("Crate"),p,top+.033f,z,.552f,.361f,.506f);
                    else if((i+j)%3==1)Case(p,top+.044f,z,.538f,.32f,.48f,i%2==0?"Rust":"Olive");
                    else Place(supply.wire,p,top+.039f,z,.543f,.224f,.54f);
                }
            }
        }

        void Storage(bool shelves,bool lift)
        {
            Sign("СКЛАД",.918f,2.502f,2.12f,1.67f,.382f);
            Sign("ПОДЪЁМНИК", -1.636f,2.502f,2.12f,1.82f,.382f,"Slate");
            Box("Iron",-1.62f,1.152f,2.154f,1.966f,2.31f,.17f);
            for(int j=0;j<16;j++)Box(j%2==0?"Steel":"Slate",-1.62f,.116f+j*.136f,2.042f,1.75f,.126f,.12f);
            for(int j=0;j<11;j++)Box(j%2==0?"Amber":"Ink",-2.43f+j*.16f,.184f,1.96f,.159f,.137f,.088f);
            Box("Steel",-.388f,1.298f,2.082f,.307f,.603f,.331f);
            Box("Iron",-.388f,1.298f,1.915f,.247f,.511f,.026f);
            Box(lift?"RunLamp":"Red",-.388f,1.426f,1.887f,.149f,.107f,.029f);
            Box("Amber",-.388f,1.196f,1.87f,.095f,.095f,.071f);
            if(lift)
            {
                Box("Green",-.372f,1.96f,2.034f,.414f,.436f,.351f);
                for(int j=0;j<4;j++)Box("Ink",-.373f,1.884f+j*.047f,1.851f,.267f,.017f,.029f);
                Post("Steel",-.373f,1.58f,2.05f,.29f,.061f);
                Lamp(new Vector3(-.44f,1.45f,1.634f),new Color(.43f,1,.6f),.48f,1.3f);
            }
            if(shelves)Rack(1.349f,1.788f,2.37f,4,true);
            else
            {
                Place(art.Prop("Drum"),1.835f,0,1.672f,.724f,.99f,.724f);
                Place(art.Prop("Crate"),.736f,0,1.692f,.856f,.646f,.641f);
                Place(supply.wire,.763f,.491f,1.697f,.527f,.184f,.527f);
            }
            Place(art.Prop("Crate"),2.412f,0,.549f,.756f,.614f,.634f,-21);
            Place(art.Prop("Drum"),-2.925f,0,.061f,.71f,.93f,.71f);
            Box("Amber",-1.62f,.006f,.77f,1.94f,.01f,.057f);
        }
        void Medical(bool clinic)
        {
            Sign("МЕДПУНКТ",0,2.426f,2.14f,1.88f,.422f);
            Cabinet(1.151f,1.769f,3,"Sage");
            Box("Cream",1.148f,.951f,1.748f,.927f,.09f,.762f);
            Box("Sage",-1.642f,1.142f,1.788f,1.023f,2.241f,.676f);
            for(int j=0;j<2;j++)
            {
                float x=-1.882f+.49f*j;
                Box("LightSteel",x,1.143f,1.427f,.461f,2.18f,.058f);
                Box("Iron",x+.16f,1.181f,1.36f,.045f,.221f,.094f);
                for(int k=0;k<4;k++)Box("Iron",x,1.811f+.061f*k,1.389f,.298f,.024f,.02f);
            }
            if(!clinic)
            {
                Place(art.Prop("Crate"),.212f,.006f,1.682f,.861f,.608f,.593f);
                Case(-.329f,.005f,.856f,.722f,.32f,.512f,"Olive");
                return;
            }
            Box("Cream",.021f,1.656f,2.043f,1.163f,.946f,.342f);
            Box("Green",.021f,1.671f,1.857f,.992f,.821f,.044f);
            Box("Cream",.021f,1.671f,1.813f,.58f,.185f,.046f);
            Box("Cream",.021f,1.671f,1.809f,.185f,.578f,.046f);
            for(int i=0;i<5;i++)
            {
                float x=.849f+.142f*i;
                Post(i%2==1?"Oxide":"Cream",x,1,1.689f,.219f,.056f);
                Post("Steel",x,1.219f,1.689f,.053f,.036f);
                Post("Sage",x,1.053f,1.689f,.092f,.057f);
            }
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Post("Iron",-.188f+i*.948f,0,.814f+j*.347f,.628f,.034f);
            Box("Steel",-.188f,.616f,.816f,2.23f,.077f,.904f);
            Box("Sage",-.188f,.754f,.816f,2.15f,.214f,.873f);
            Box("Cream",-.864f,.956f,.816f,.573f,.194f,.785f);
            Box("Olive",.341f,.864f,.816f,.958f,.096f,.899f);
            Post("Steel",-1.518f,0,.747f,2.11f,.026f);
            Post("Steel",-1.518f,0,.747f,.085f,.215f);
            Box("Steel",-1.363f,2.097f,.746f,.336f,.045f,.049f);
            Box("Frost",-1.199f,1.892f,.746f,.182f,.364f,.098f);
            Lamp(new Vector3(-.2f,2.138f,1.29f),new Color(.75f,.91f,1),1.16f,3.8f);
        }
    }
}

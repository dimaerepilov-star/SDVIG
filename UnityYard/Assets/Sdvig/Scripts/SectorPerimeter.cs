using System;
using UnityEngine;
using static Sdvig.Yard.SectorGeometry;
namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        void Fence(Vector3 center,Quaternion rot,float w,float h,float depth)
        {
            void Part(string key,float x,float y,float width,float height,float d)=>
                g.Box(key,center+rot*new Vector3(x,y,0),width,height,d,rot);
            Part("Sill",0,h*.5f,w,h,depth);
            Part("Footing",0,.48f,w,.96f,depth+.07f);
            Part("Sage",0,1.14f,w,.32f,depth+.08f);
            Part("Iron",0,h,w,.12f,depth+.14f);
            int count=Mathf.RoundToInt(w/4.5f);
            for(int i=0;i<count;i++)
            {
                float x=(i+.5f)*w/count-w*.5f;
                Part("Footing",x-w/count*.5f,h*.5f,.28f,h+.24f,depth+.22f);
                Part("ShadowBrick",x,h-.35f,w/count-.24f,.38f,depth+.045f);
                if(i%4==0)
                {
                    Part("Steel",x-w/count*.5f,h+.51f,.11f,1.14f,.13f);
                    Part("Iron",x-w/count*.5f,h+1.07f,.88f,.28f,.61f);
                    Part("Worklight",x-w/count*.5f,h+.98f,.79f,.083f,.64f);
                }
            }
        }

        void Stack(Vector3 p,float height,float scale)
        {
            float step=height/9;
            for(int i=0;i<9;i++)
            {
                float r=(1.19f-i*.048f)*scale;
                var basePoint=p+Vector3.up*(i*step);
                g.Column(i%2==0?"Red":"Lime",basePoint,step,r,r-.048f*scale);
                g.Column("Iron",basePoint,.09f,r+.053f,r+.053f);
            }
            g.Column("Charcoal",p+Vector3.up*height,.16f,.82f*scale,.82f*scale);
        }

        // All distant scenery stays outside the server's fence. Each side culls separately.
        void Perimeter()
        {
            var rng=new System.Random(site.seed);
            var center=P(site.width*.5f,0,site.depth*.5f);
            for(int side=0;side<4;side++)
            {
                var turn=Quaternion.Euler(0,side*90,0);
                float span=side%2==0?site.width:site.depth;
                float edge=(side%2==0?site.depth:site.width)/2;
                Vector3 At(float x,float y,float z)=>center+turn*new Vector3(x,y,z+edge);
                void Part(string key,float x,float y,float z,float w,float h,float d)=>
                    g.Box(key,At(x,y,z),w,h,d,turn);
                Part("Verge",0,-1.15f,44,span+78,1.7f,88);
                for(int i=0;i<3;i++)
                {
                    float x=(i-1)*span*.34f+rng.Next(-5,6);
                    float z=rng.Next(22,39),w=rng.Next(25,41),h=rng.Next(8,15);
                    string wall=(side+i)%3==0?"Brick":i==1?"Sage":"Sill";
                    Part(wall,x,h*.5f-1,z,w,h+2,15);
                    Part("Iron",x,h,z,w+.65f,.52f,15.68f);
                    Part("Slate",x,h+1.1f,z,w*.73f,2.4f,6);
                    Part("Glass",x,h+1.2f,z-3,w*.73f,1.48f,.13f);
                    Part("Steel",x,h+2.42f,z,w*.76f,.27f,6.45f);
                    for(float a=x-w/2+2;a<x+w/2-1;a+=4)
                    {
                        Part("Window",a,h-2.6f,z-7.52f,3.38f,2.73f,.11f);
                        Part("Iron",a,h-2.6f,z-7.62f,.13f,2.82f,.12f);
                        Part("Steel",a,h-2.3f,z-7.63f,3.46f,.11f,.15f);
                    }
                    if(i==side%3 && side!=2)
                    {
                        Stack(At(x+7,-1,z+11),h+17,1.9f);
                        Stack(At(x+14,-1,z+11),h+13,1.8f);
                    }
                }
                if(side%2==1)
                {
                    for(int i=0;i<3;i++)
                    {
                        var basePoint=At(i*9-19,-1,11);
                        g.Column(i==1?"Sage":"LightSteel",basePoint,13,3.68f,3.68f);
                        g.Column("Slate",basePoint+Vector3.up*13,1.5f,3.77f,.67f);
                        g.Column("Oxide",basePoint+Vector3.up*11,.76f,3.72f,3.72f);
                    }
                    Part("Steel",-10,14.58f,11,24,.34f,1.35f);
                }
                for(int k=0;k<7;k++)
                {
                    float x=(k-3)*span/6+rng.Next(-6,7);
                    float z=side%2==1 && x>-25 && x<6?5:rng.Next(4,14);
                    var tree=UnityEngine.Object.Instantiate(art.Prop("Tree"),root).transform;
                    tree.SetPositionAndRotation(At(x,-.75f,z),Turn(x*.67f));
                    tree.localScale=Vector3.one*(1.9f+(float)rng.NextDouble()*1.47f);
                }
                g.Flush("Промзона за оградой "+side);
            }
        }
    }
}

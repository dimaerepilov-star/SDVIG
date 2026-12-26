using UnityEngine;
using System.Collections.Generic;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        // Front-facing patient. Left and right refer to the character, including when inspecting a teammate.
        static readonly string[] BodyParts={"Голова","Грудь","Живот","Левая рука","Правая рука","Левая нога","Правая нога"};
        static readonly Vector2[] ZoneCenters={new(110,36),new(110,106),new(110,171),
            new(184,158),new(36,158),new(140,310),new(80,310)};
        Texture2D[] anatomy;
        void ClearBodyArt()
        {
            if(anatomy==null)return;
            foreach(var mask in anatomy)if(mask)UnityEngine.Object.Destroy(mask);
            anatomy=null;
        }
        static Texture2D Mask(bool mirror,params int[] pts)
        {
            const int w=440,h=860;
            var img=new Texture2D(w,h,TextureFormat.RGBA32,false)
                {name="Condition",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(255,255,255,0);
            var hits=new List<int>(8);
            for(int y=0;y<h;y++)
            {
                hits.Clear();float scan=(y+.5f)*.5f;
                for(int i=0,prev=pts.Length-2;i<pts.Length;prev=i,i+=2)
                {
                    if((pts[i+1]>scan)==(pts[prev+1]>scan))continue;
                    float t=(scan-pts[i+1])/(pts[prev+1]-pts[i+1]);
                    hits.Add(Mathf.Clamp(Mathf.RoundToInt(2*Mathf.Lerp(pts[i],pts[prev],t)),0,w));
                }
                hits.Sort();
                for(int k=0;k+1<hits.Count;k+=2)
                for(int x=hits[k];x<hits[k+1];x++)pixels[(h-y-1)*w+(mirror?w-1-x:x)].a=255;
            }
            img.SetPixels32(pixels);img.Apply(false,true);
            return img;
        }
        void BuildAnatomy()
        {
            int[] arm={165,80,175,84,180,92,185,118,184,129,189,147,193,154,197,174,
                202,193,207,206,213,218,212,237,204,245,199,244,198,231,195,222,193,233,
                189,231,188,216,190,207,174,176,168,155,161,142,154,117,157,94};
            int[] leg={113,218,131,207,153,206,159,230,159,259,155,280,156,306,160,321,161,337,
                154,372,153,394,158,403,171,416,169,422,143,422,133,418,134,392,126,356,124,333,
                125,310,121,290,115,254};
            anatomy=new[]{
                Mask(false,90,13,98,6,110,4,122,6,130,13,132,27,130,36,133,36,131,47,127,49,
                    123,56,115,64,105,64,97,56,93,49,89,47,87,36,90,36,88,27),
                Mask(false,96,60,104,68,116,68,124,60,128,70,153,76,161,79,154,93,150,117,
                    147,136,135,137,110,131,85,137,73,136,70,117,66,93,59,79,67,76,92,70),
                Mask(false,74,140,85,141,110,135,135,141,146,140,145,163,151,185,153,201,
                    130,203,110,214,90,203,67,201,69,185,75,163),
                Mask(false,arm),Mask(true,arm),Mask(false,leg),Mask(true,leg)
            };
        }
        readonly float[] shownZones=new float[7];
        void Diagram(float x,float y,float zoom,int[] zones)
        {
            if(Event.current.type!=EventType.Repaint || zones?.Length!=7)return;
            if(anatomy==null)BuildAnatomy();
            var rect=new Rect(x,y,220*zoom,430*zoom);
            var outline=InField?EntryPalette.Text:Paper;
            var selected=InField?EntryPalette.Accent:Amber;
            var pointer=InField?EntryPalette.Background:Ink;
            for(int i=0;i<7;i++)
            {
                shownZones[i]=Mathf.MoveTowards(shownZones[i],zones[i],270*Time.unscaledDeltaTime);
                var center=new Vector2(x,y)+ZoneCenters[i]*zoom;
                if(zones[i]<=0 || chosenZone==i)
                {
                    GUI.color=zones[i]==0?outline:selected;
                    for(int j=0;j<4;j++)
                    {
                        var r=rect;
                        r.position+=new Vector2(j==0?-2:j==1?2:0,j==2?-2:j==3?2:0);
                        GUI.DrawTexture(r,anatomy[i]);
                    }
                }
                var tone=zones[i]==0?Color.black:HealthTint(shownZones[i]);
                GUI.color=InField || i==chosenZone?tone:Color.Lerp(tone,Dark,.16f);
                GUI.DrawTexture(rect,anatomy[i]);GUI.color=Color.white;
                if(zones[i]==0)Line(center+new Vector2(-13,15),center+new Vector2(13,-15),3,outline);
                if(chosenZone==i)
                {
                    Line(center+Vector2.left*6,center+Vector2.right*6,2,zones[i]==0?outline:pointer);
                    Line(center+Vector2.up*6,center+Vector2.down*6,2,zones[i]==0?outline:pointer);
                }
            }
        }
    }
}

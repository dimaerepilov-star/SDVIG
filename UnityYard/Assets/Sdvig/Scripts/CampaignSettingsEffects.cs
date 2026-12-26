using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class CampaignSettings
    {
        static Texture2D pointer,grain;
        static int appliedCursor;
        Texture2D blurred;

        internal void CursorScale(int percent)
        {
            if(appliedCursor==percent && pointer)return;
            int size=Mathf.RoundToInt(24*percent*.01f);
            var next=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=x*24f/size,v=y*24f/size;
                bool arrow=u<=v*.84f && v<=17-u*.32f;
                bool tail=v>=10 && v<=21 && u>=v*.4f-2 && u<=v*.4f+3;
                bool inside=arrow && u>1 && u<v*.84f-1 && v<16-u*.32f ||
                    tail && v<20 && u>v*.4f-1 && u<v*.4f+2;
                next.SetPixel(x,size-1-y,inside?Color.white:arrow || tail?Color.black:Color.clear);
            }
            next.Apply();
            Cursor.SetCursor(next,Vector2.zero,CursorMode.Auto);
            if(pointer)Object.Destroy(pointer);
            pointer=next;
            appliedCursor=percent;
        }

        void ClearBlur()
        {
            if(blurred)Object.Destroy(blurred);
            blurred=null;
        }

        void Backdrop(Rect area)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(Draft.blur && Draft.transparency)
            {
                // Sample the covered region once. A reduced mip stays legible under the dark overlay.
                int w=Mathf.FloorToInt(area.width),h=Mathf.FloorToInt(area.height);
                if(!blurred || blurred.width!=w/8 || blurred.height!=h/8)
                {
                    ClearBlur();
                    var source=new Texture2D(w,h,TextureFormat.RGBA32,true);
                    try
                    {
                        source.ReadPixels(new Rect(Mathf.Floor(area.x),0,w,h),0,0);
                        source.Apply();
                        blurred=new Texture2D(w/8,h/8,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
                        blurred.SetPixels32(source.GetPixels32(3));
                        blurred.Apply(false,true);
                    }
                    finally { Object.Destroy(source); }
                }
                GUI.DrawTexture(area,blurred);
            }
            else ClearBlur();
            Color tint=background;
            if(Draft.transparency)tint.a=.94f;
            Paint(area,tint);
            if(!Draft.noise)return;
            if(!grain)
            {
                grain=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Repeat,hideFlags=HideFlags.HideAndDontSave};
                var random=new System.Random(77);
                for(int i=0;i<4096;i++)grain.SetPixel(i%64,i/64,new Color(1,1,1,(float)random.NextDouble()*.023f));
                grain.Apply(false,true);
            }
            GUI.DrawTextureWithTexCoords(area,grain,new Rect(0,0,area.width/64,area.height/64));
        }
    }
}

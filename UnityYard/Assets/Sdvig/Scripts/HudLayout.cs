using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal static class HudLayout
    {
        static readonly string[] ids={"health","body","ammo","stance","slots","items","tasks","interaction","exit","aid","names","dot"};
        static readonly string[] labels={"Здоровье","Травмы","Боезапас","Стойка","Быстрый доступ","Находки","Задания","Действие","Эвакуация","Помощь","Имена","Точка"};
        [Serializable] internal sealed class Element
        {
            public float x=-1,y=-1,alpha=1,scale=1;
            public bool hidden,always;
        }
        [Serializable] internal sealed class Layout
        {
            public Element[] elements=Array.ConvertAll(ids,_=>new Element());
            public int scale=100;
        }
        [Serializable] internal sealed class Data
        {
            public int version=1,active;
            public string category="hud";
            public Layout[] layouts={new Layout(),new Layout(),new Layout()};
            internal Data Clone()=>JsonUtility.FromJson<Data>(JsonUtility.ToJson(this));
            internal bool Valid()=>category=="hud" && version==1 && active>=0 && active<3 && layouts?.Length==3 &&
                Array.TrueForAll(layouts,l=>l!=null && l.scale>=60 && l.scale<=180 && l.elements?.Length==ids.Length &&
                    Array.TrueForAll(l.elements,e=>e!=null && e.alpha>=.2f && e.alpha<=1 && e.scale>=.6f && e.scale<=1.8f &&
                        (e.x==-1 && e.y==-1 || e.x>=0 && e.x<=1 && e.y>=0 && e.y<=1)));
        }

        static readonly Data defaults=new Data();
        static Data live=defaults,work,pending;
        static YardControls.Profile draft;
        static string file,notice;
        static int selected,drag=-1;
        static Vector2 offset;
        static bool central,liveCentral;
        static GUIStyle style;
        static Vector2 pointer;
        static float sampleUntil;
        static bool hiddenSample;
        internal static bool Editing=>work!=null;
        internal static void StartSample()=>sampleUntil=Time.unscaledTime+3;
        internal static void HideSample(bool hidden)=>hiddenSample=hidden;
        internal static bool SampleSlotsVisible=>Editing && !hiddenSample && Time.unscaledTime<sampleUntil;
        internal static void Use(YardControls.Profile p)
        {
            liveCentral=p.central;
            if(p.hud!=live)live=p.hud?.Valid()==true?p.hud:defaults;
        }
        static bool Optional(string id)=>id=="health" || id=="ammo" || id=="stance" || id=="items" || id=="names" || id=="dot";
        static Element Item(string id)
        {
            int i=Array.IndexOf(ids,id);
            return i<0?defaults.layouts[0].elements[0]:live.layouts[live.active].elements[i];
        }
        internal static bool Visible(string id)=>!Optional(id) || !Item(id).hidden;
        internal static bool Always(string id)=>(id=="ammo" || id=="stance") && Item(id).always;
        internal static float Opacity(string id)=>Item(id).alpha;
        internal static Rect Place(string id,Rect initial,float width,float height)
        {
            int i=Array.IndexOf(ids,id);
            if(i<0)return initial;
            float extra=liveCentral?0:Mathf.Max(0,height*Screen.width/Screen.height-width)/2;
            initial.x+=extra;
            var placed=Position(live.layouts[live.active],i,initial,width+2*extra,height);
            placed.x-=extra;
            return placed;
        }
        static readonly List<Rect> previewOccupied=new List<Rect>(12);
        static readonly int[] order={8,9,2,3,4,0,1,5,6,7,10,11};

        // Candidate edges keep the nearest available placement without moving earlier alerts.
        internal static Rect Avoid(Rect r,List<Rect> occupied,float w,float h)
        {
            float margin=liveCentral?0:Mathf.Max(0,h*Screen.width/Screen.height-w)*.5f;
            return Fit(r,occupied,-margin,w+margin,h);
        }
        static Rect Fit(Rect r,List<Rect> occupied,float left,float right,float height)
        {
            r.width=Mathf.Min(r.width,right-left);
            r.height=Mathf.Min(r.height,height);
            r.x=Mathf.Clamp(r.x,left,right-r.width);
            r.y=Mathf.Clamp(r.y,0,height-r.height);
            var best=r;
            float distance=float.PositiveInfinity;
            void Try(float x,float y)
            {
                if(x<left || x+r.width>right || y<0 || y+r.height>height)return;
                float cost=(x-r.x)*(x-r.x)+(y-r.y)*(y-r.y);
                if(cost>=distance)return;
                var candidate=new Rect(x,y,r.width,r.height);
                foreach(var other in occupied)if(candidate.Overlaps(other))return;
                best=candidate;distance=cost;
            }
            Try(r.x,r.y);
            if(distance>0)
            {
                foreach(var a in occupied)
                {
                    Try(r.x,a.yMax+8);Try(r.x,a.yMin-8-r.height);
                    Try(a.xMax+8,r.y);Try(a.xMin-8-r.width,r.y);
                }
                if(float.IsPositiveInfinity(distance))
                    foreach(var a in occupied)
                        foreach(var b in occupied)
                        {
                            Try(a.xMax+8,b.yMax+8);Try(a.xMax+8,b.yMin-8-r.height);
                            Try(a.xMin-8-r.width,b.yMax+8);Try(a.xMin-8-r.width,b.yMin-8-r.height);
                        }
            }
            occupied.Add(best);
            return best;
        }
        static Rect Position(Layout layout,int i,Rect r,float w,float h)
        {
            var e=layout.elements[i];
            float size=Mathf.Clamp(layout.scale*.01f*e.scale,.6f,1.8f);
            float rw=Mathf.Min(w,r.width*size),rh=Mathf.Min(h,r.height*size);
            float x=e.x<0?r.center.x-rw/2:e.x*(w-rw);
            float y=e.y<0?r.center.y-rh/2:e.y*(h-rh);
            return new Rect(Mathf.Clamp(x,0,w-rw),Mathf.Clamp(y,0,h-rh),rw,rh);
        }
        internal static void Open(YardControls controls,YardControls.Profile profile)
        {
            draft=profile;
            hiddenSample=false;sampleUntil=float.PositiveInfinity;
            central=draft.central;
            work=(draft.hud?.Valid()==true?draft.hud:defaults).Clone();
            selected=0;drag=-1;pending=null;notice="";
            file=string.IsNullOrEmpty(controls.Folder)?null:Path.Combine(controls.Folder,"hud.json");
        }
        internal static void Close(bool apply)
        {
            if(apply){draft.hud=work;draft.central=central;}
            work=pending=null;draft=null;drag=-1;
        }
        static void Fill(Rect r,Color color)
        {
            Color old=GUI.color;GUI.color=color;
            GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
        }
        static void Label(Rect r,string value,Color color,int size=16)
        {
            style??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,padding=new RectOffset(8,4,0,0)};
            style.fontSize=size;style.normal.textColor=Glyph(color);
            GUI.Label(r,value,style);
        }
        static bool Button(Rect r,string value,bool on=false)
        {
            var ev=Event.current;
            bool hover=r.Contains(pointer);
            Fill(r,on?Accent:hover?Line:Panel);
            Label(r,value,on?Background:Text);
            if(ev.type!=EventType.MouseDown || ev.button!=0 || !hover)return false;
            ev.Use();return true;
        }
        internal static bool Pending=>pending!=null;
        internal static void Transfer(bool export)
        {
            try
            {
                if(file==null)throw new IOException();
                if(export)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                    File.WriteAllText(tmp,JsonUtility.ToJson(work,true));
                    if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
                    notice="Сохранено в hud.json";pending=null;return;
                }
                var info=new FileInfo(file);
                if(!info.Exists || info.Length>65536)throw new IOException();
                var data=JsonUtility.FromJson<Data>(File.ReadAllText(file));
                if(data?.Valid()!=true){notice="Несовместимый файл HUD";pending=null;return;}
                pending=data;
                int changes=0;
                for(int i=0;i<3;i++)if(JsonUtility.ToJson(work.layouts[i])!=JsonUtility.ToJson(data.layouts[i]))changes++;
                notice="Изменятся схемы: "+changes+" из 3. Активная: "+(work.active+1)+" → "+(data.active+1);
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {notice="Проверьте файл hud.json";pending=null;}
        }
        internal static void AcceptTransfer()
        {
            if(pending==null)return;
            work=pending;pending=null;notice="Схемы загружены";
        }

        static readonly Rect[] samples={
            new Rect(32,762,232,8),new Rect(32,540,100,196),new Rect(1090,710,318,66),
            new Rect(32,448,180,36),new Rect(472,92,496,50),new Rect(1090,594,318,108),
            new Rect(32,244,350,120),new Rect(480,454,480,42),new Rect(470,22,500,48),
            new Rect(32,492,300,38),new Rect(565,337,310,32),new Rect(718,403,4,4)};
        static readonly string[] example={"","Травма","12  /  72","Сидя","","Бинт    × 2","Найти припасы   1 / 3","F    Открыть","Эвакуация     0:08","Перевязка","Напарник",""};
        static void Sample(int i,Rect r,Element e)
        {
            Color c=GUI.color;
            var baseColor=Panel;baseColor.a=e.hidden ? .2f : e.alpha;
            if(i!=0 && i!=11 && i!=4)Fill(r,baseColor);
            Color tint=Text;tint.a=baseColor.a;
            Color Fade(Color value){value.a=baseColor.a;return value;}
            if(i==0 || i==11)Fill(r,i==0?Fade(new Color32(89,217,138,255)):tint);
            else if(i==4)
            {
                float step=r.width/8;
                for(int slot=0;slot<8;slot++)
                {
                    var cell=new Rect(r.x+slot*step,r.y,step-2,r.height);
                    Fill(cell,baseColor);
                    int size=Mathf.Clamp((int)(r.height*.52f),9,22);
                    style.alignment=TextAnchor.MiddleCenter;
                    Label(cell,(slot+1).ToString(),tint,size);
                    style.alignment=TextAnchor.MiddleLeft;
                }
            }
            else if(i==1)
            {
                Rect Box(float x,float y,float w,float h)=>new Rect(r.x+r.width*x,r.y+r.height*y,r.width*w,r.height*h);
                Color healthy=Fade(new Color32(89,217,138,255));
                Fill(Box(.39f,.04f,.22f,.13f),healthy);
                Fill(Box(.3f,.19f,.4f,.2f),Fade(new Color32(243,214,83,255)));
                Fill(Box(.3f,.41f,.4f,.13f),Fade(new Color32(255,153,67,255)));
                Fill(Box(.13f,.19f,.14f,.38f),Fade(new Color32(239,83,83,255)));
                Fill(Box(.73f,.19f,.14f,.38f),healthy);
                Fill(Box(.3f,.56f,.18f,.41f),healthy);Fill(Box(.52f,.56f,.18f,.41f),healthy);
            }
            else Label(r,example[i],tint,Mathf.Clamp((int)(r.height*.45f),11,22));
            if(i==selected || i==8 || i==9)Fill(new Rect(r.x,i==selected?r.y-3:r.y,r.width*(i==selected?1:.6f),2),Accent);
            GUI.color=c;
        }
        static void Canvas(Rect canvas,Layout layout)
        {
            Fill(canvas,Panel);
            float ratio=central?Mathf.Min(16f/9,Screen.width/(float)Screen.height):Screen.width/(float)Screen.height;
            float w=Mathf.Min(canvas.width,canvas.height*ratio),h=w/ratio;
            var view=new Rect(canvas.center.x-w/2,canvas.center.y-h/2,w,h);
            Fill(view,Line);
            Fill(new Rect(view.center.x,view.y,1,h),Secondary);
            Fill(new Rect(view.x,view.center.y,w,1),Secondary);
            var ev=Event.current;
            previewOccupied.Clear();
            if(hiddenSample)return;
            foreach(int i in order)
            {
                if(i==4 && !SampleSlotsVisible)continue;
                var e=layout.elements[i];
                float worldWidth=Mathf.Max(1440,810*ratio);
                var sample=samples[i];sample.x+=(worldWidth-1440)/2;
                var b=Position(layout,i,sample,worldWidth,810);
                if(i!=11)b=Fit(b,previewOccupied,0,worldWidth,810);
                var r=new Rect(view.x+b.x*w/worldWidth,view.y+b.y*h/810,b.width*w/worldWidth,b.height*h/810);
                Sample(i,r,e);
                if(ev.type==EventType.MouseDown && ev.button==0 && r.Contains(pointer))
                {
                    selected=drag=i;offset=pointer-r.position;ev.Use();
                }
                if(drag==i && ev.type==EventType.MouseDrag)
                {
                    var p=pointer-offset-view.position;
                    e.x=Snap(p.x,w-r.width);e.y=Snap(p.y,h-r.height);ev.Use();
                }
            }
            if(ev.rawType==EventType.MouseUp)drag=-1;
        }
        static float Snap(float v,float extent)
        {
            if(extent<=0 || v<8)return 0;
            if(v>extent-8)return 1;
            return Mathf.Abs(v-extent/2)<8 ? .5f:v/extent;
        }
        static int Slider(int y,string name,int n,int min,int max)
        {
            Label(new Rect(1090,y,310,28),name+"    "+n+" %",Text);
            return Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(1098,y+32,290,20),n,min,max));
        }
        internal static void Draw()
        {
            Matrix4x4 old=GUI.matrix;
            float s=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            pointer=(Event.current.mousePosition-new Vector2((Screen.width-1440*s)/2,(Screen.height-810*s)/2))/s;
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1440*s)/2,(Screen.height-810*s)/2,0),Quaternion.identity,new Vector3(s,s,1));
            try
            {
                if(Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Escape)
                {Event.current.Use();Close(false);return;}
                Fill(new Rect(-Screen.width/s,-Screen.height/s,3*Screen.width/s,3*Screen.height/s),Background);
                Label(new Rect(28,20,440,48),"Редактор HUD",Text,30);
                for(int i=0;i<3;i++)
                    if(Button(new Rect(642+i*142,25,132,38),"Схема "+(i+1),work.active==i))work.active=i;
                Layout layout=work.layouts[work.active];
                Canvas(new Rect(32,90,1024,576),layout);
                Label(new Rect(32,674,590,38),"Предпросмотр   /   Перетащите элемент к направляющей",Secondary);
                if(Button(new Rect(632,674,208,36),"Показать 8 ячеек на 3 с"))StartSample();
                if(Button(new Rect(848,674,208,36),hiddenSample?"Вернуть образец":"Скрыть образец"))HideSample(!hiddenSample);
                for(int i=0;i<ids.Length;i++)
                    if(Button(new Rect(1090+i%2*157,90+i/2*40,151,35),labels[i],i==selected))selected=i;
                var e=layout.elements[selected];
                layout.scale=Slider(338,"Весь HUD",layout.scale,60,180);
                e.scale=Slider(394,"Элемент",Mathf.RoundToInt(100*e.scale),60,180)/100f;
                e.alpha=Slider(450,"Непрозрачность",Mathf.RoundToInt(100*e.alpha),20,100)/100f;
                if(Optional(ids[selected]) && Button(new Rect(1090,510,308,34),e.hidden?"Скрыт":e.always?"Постоянно":"По ситуации"))
                {
                    if(e.hidden)e.hidden=false;
                    else if((selected==2 || selected==3) && !e.always)e.always=true;
                    else {e.hidden=true;e.always=false;}
                }
                if(Button(new Rect(1090,550,308,34),central?"В центре 16:9":"На всю ширину"))central=!central;
                if(Button(new Rect(1090,590,308,34),"Вернуть элемент"))layout.elements[selected]=new Element();
                if(Button(new Rect(1090,630,308,34),"Сбросить схему"))work.layouts[work.active]=new Layout();
                Label(new Rect(32,712,820,30),notice,Accent);
                if(pending==null)
                {
                    if(Button(new Rect(32,750,186,40),"Экспорт HUD"))Transfer(true);
                    if(Button(new Rect(228,750,186,40),"Импорт HUD"))Transfer(false);
                }
                else
                {
                    if(Button(new Rect(32,750,186,40),"Заменить HUD"))AcceptTransfer();
                    if(Button(new Rect(228,750,186,40),"Не заменять")){pending=null;notice="";}
                }
                if(Button(new Rect(1090,750,140,40),"Отмена"))Close(false);
                if(Button(new Rect(1240,750,158,40),"В настройки",true))Close(true);
            }
            finally{GUI.matrix=old;}
        }
    }
}







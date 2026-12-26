using System;
using UnityEngine;

namespace Sdvig.Yard
{
    internal static class EntryPalette
    {
        internal static readonly Color Background=new Color32(20,22,24,255),Panel=new Color32(34,37,40,255),
            Text=new Color32(229,229,226,255),Secondary=new Color32(146,152,155,255),
            Accent=new Color32(214,165,85,255),Line=new Color32(60,65,69,255);

        // In the linear player IMGUI converts GUIStyle text colours on the way
        // to the backbuffer. Texture tints already use the requested RGB bytes.
        internal static Color Glyph(Color color)=>QualitySettings.activeColorSpace==ColorSpace.Linear?color.gamma:color;

        internal static Color Shade(float opacity)
        {
            var color=Background;
            color.a=opacity;
            return color;
        }
    }

    internal sealed partial class CampaignSettings
    {
        static readonly Color background=EntryPalette.Background,panel=EntryPalette.Panel,
            ink=EntryPalette.Text,mutedInk=EntryPalette.Secondary,accent=EntryPalette.Accent,line=EntryPalette.Line;
        GUIStyle textStyle,fieldStyle;
        bool dismissFocus;
        float gap,row,bodyWidth,top,contentHeight,navHeight,scale;
        Vector2 origin,screenPointer;
        Rect clip;
        int matches;

        static void Paint(Rect rect,Color color)
        {
            var previous=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=previous;
        }

        float Height(string value,float width)=>Mathf.Max(row,
            Mathf.Ceil(textStyle.CalcHeight(new GUIContent(value),Mathf.Max(1,width-gap*2)))+gap);

        void Text(Rect rect,string value,Color color,bool center=false)
        {
            textStyle.normal.textColor=EntryPalette.Glyph(color);
            textStyle.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            rect.xMin+=gap;
            rect.xMax-=gap;
            GUI.Label(rect,value,textStyle);
        }

        void Mark(string id,Rect rect)
        {
            rect.position+=origin;
            if(!clip.Overlaps(rect))return;
            Bounds[id]=Rect.MinMaxRect(Mathf.Max(clip.xMin,rect.xMin),Mathf.Max(clip.yMin,rect.yMin),
                Mathf.Min(clip.xMax,rect.xMax),Mathf.Min(clip.yMax,rect.yMax));
        }

        bool Button(string id,Rect rect,string value,bool highlight=false)
        {
            Mark(id,rect);
            bool hover=clip.Contains(screenPointer) && rect.Contains(screenPointer-origin);
            Paint(rect,highlight?accent:hover?line:panel);
            if(hover)Paint(new Rect(rect.x,rect.yMax-2,rect.width,2),accent);
            Text(rect,value,highlight?background:ink,true);
            return clicked==id;
        }

        string pressed,clicked;
        void Pointer(Event e)
        {
            clicked=null;
            if(e.button!=0 || e.type!=EventType.MouseDown && e.type!=EventType.MouseUp)return;
            string target=null;
            foreach(var pair in Bounds)
                if(pair.Key!="search" && pair.Key!="name" && pair.Key!="file" && !pair.Key.StartsWith("mouse:",StringComparison.Ordinal) && pair.Value.Contains(e.mousePosition))
                {target=pair.Key;break;}
            // Resolve against the last painted viewport before IMGUI transforms scroll coordinates.
            if(e.type==EventType.MouseDown)
            {
                pressed=target;
                if(target==null)return;
                GUIUtility.keyboardControl=0;
            }
            else
            {
                if(pressed==null)return;
                if(pressed==target)clicked=target;
                pressed=null;
            }
            e.Use();
        }
        string Field(string id,Rect rect,string value,int limit)
        {
            Mark(id,rect);
            Paint(rect,panel);
            // Scroll-view MouseDown can arrive in screen coordinates. Use the same
            // clipped hit rectangle as our buttons without consuming native caret events.
            bool focusNumber=Event.current.rawType==EventType.MouseDown && Event.current.button==0 &&
                id.StartsWith("mouse:",StringComparison.Ordinal) && Bounds.TryGetValue(id,out var hit) && hit.Contains(screenPointer);
            GUI.SetNextControlName(id);
            string next=GUI.TextField(rect,value,limit,fieldStyle);
            if(focusNumber && GUI.GetNameOfFocusedControl()!=id)GUI.FocusControl(id);
            Paint(new Rect(rect.x,rect.yMax-2,rect.width,2),GUI.GetNameOfFocusedControl()==id?accent:line);
            return next;
        }

        void Begin(Rect viewport,ref Vector2 position,float fullHeight)
        {
            clip=viewport;
            bodyWidth=viewport.width;
            position=CampaignScroll05.Begin(viewport,position,new Rect(0,0,bodyWidth,Mathf.Max(viewport.height,fullHeight)));
            origin=viewport.position-position;
            top=0;
        }

        void End(Rect screen,ref Vector2 position)
        {
            CampaignScroll05.End(ref position);
            origin=Vector2.zero;
            clip=screen;
        }

        internal void Draw()
        {
            if(!Active)return;
            if(HudLayout.Editing){HudLayout.Draw();return;}
            screenPointer=Event.current.mousePosition;
            Pointer(Event.current);
            var oldMatrix=GUI.matrix;
            if(oldMatrix!=Matrix4x4.identity)GUI.matrix=Matrix4x4.identity;
            try
            {
                if(dismissFocus)
                {
                    GUI.FocusControl(null);
                    GUIUtility.hotControl=0;
                    dismissFocus=false;
                }

                Bounds.Clear();
                origin=Vector2.zero;
                float basis=Mathf.Min(Screen.height/720f,Screen.width/1280f);
                scale=basis*Draft.ui*.01f;
                gap=Mathf.Max(3,Mathf.Round(7*scale));
                int font=Mathf.Max(10,Mathf.RoundToInt(16*basis*Draft.text*.01f));
                textStyle??=new GUIStyle(GUI.skin.label){font=walk.lettering,wordWrap=true,richText=false,
                    padding=new RectOffset(),clipping=TextClipping.Clip};
                fieldStyle??=new GUIStyle(textStyle){wordWrap=false,alignment=TextAnchor.MiddleLeft,
                    padding=new RectOffset(8,8,0,0),normal={textColor=EntryPalette.Glyph(ink)},focused={textColor=EntryPalette.Glyph(ink)}};
                fieldStyle.fontSize=textStyle.fontSize=font;
                row=Mathf.Ceil(Mathf.Max((Draft.density==0?32:40)*scale,textStyle.lineHeight+gap*2));
                float w=Draft.central?Mathf.Min(Screen.width,Screen.height*16f/9):Screen.width;
                Rect screen=new Rect((Screen.width-w)/2,0,w,Screen.height);
                clip=screen;
                CursorScale(Draft.cursor);
                Backdrop(screen);
                if(Modal!=null){Dialog(screen);return;}
                float left=screen.x+gap*2,nav=Mathf.Max(222*scale,w*.21f);
                float x=left+nav+gap*2,right=screen.xMax-gap*2,width=right-x;
                float header=gap*2,footer=screen.height-row-gap*2;
                Text(new Rect(left,header,nav,row),"НАСТРОЙКИ",accent);
                float clear=Mathf.Max(row,Height("×",row));
                Search=Field("search",new Rect(x,header,width-clear-gap,row),query,100);
                SearchFocused=GUI.GetNameOfFocusedControl()=="search";
                if(query.Length==0 && !SearchFocused)
                    Text(new Rect(x,header,width-clear-gap,row),"Поиск по названию или клавише",mutedInk);
                if(Button("clear",new Rect(right-clear,header,clear,row),"×")){Search="";dismissFocus=true;}
                float start=header+row+gap*2;
                float bottom=footer-gap*2;
                Begin(new Rect(left,start,nav,bottom-start),ref navScroll,navHeight);
                for(int i=0;i<tabs.Length;i++)
                {
                    bool selected=i==tab && query.Length==0;
                    string title=(selected?"›  ":"")+tabs[i];
                    float h=Height(title,bodyWidth);
                    if(Button("tab:"+i,new Rect(0,top,bodyWidth,h),title,selected))
                    {
                        tab=i;Search="";scroll=Vector2.zero;dismissFocus=true;message="";
                    }
                    top+=h+gap;
                }
                navHeight=top;
                End(screen,ref navScroll);
                Paint(new Rect(x-gap,start,1,bottom-start),line);
                Begin(new Rect(x,start,width,bottom-start),ref scroll,contentHeight);
                matches=0;
                Content();
                if(matches==0)Note(query.Length>0?"Нет совпадений. Измените запрос.":
                    tab==9?"Нажмите + рядом с параметром, чтобы добавить его в избранное.":
                    "Недоступно в текущей версии кампании.");
                contentHeight=top+gap;
                End(screen,ref scroll);
                float action=Mathf.Max(166*scale,font*6.3f);
                if(Button("apply",new Rect(right-action,footer,action,row),"Применить",true))Try(Apply);
                if(Button("cancel",new Rect(right-2*action-gap,footer,action,row),"Отменить"))Cancel(false);
                if(Button("close",new Rect(left,footer,nav,row),"Закрыть"))Cancel(true);
                if(Active)
                {
                    string status=message.Length>0?message:dirty?"Предпросмотр":"Профиль · "+Draft.name;
                    Rect area=new Rect(x,footer,width-2*action-gap*2,row);
                    if(Height(status,area.width)>row)
                    {
                        if(Button("details",area,message.Length>0?"Подробнее":"Профиль"))Ask("details",status,null);
                    }
                    else Text(area,status,mutedInk);
                }
                float progress=Transition;
                Paint(new Rect(screen.x,0,screen.width*progress,Mathf.Max(2,scale*2)),accent);
            }
            finally { GUI.matrix=oldMatrix; }
        }

        void Dialog(Rect screen)
        {
            float w=Mathf.Min(screen.width-gap*4,Mathf.Max(700*scale,screen.width*.56f));
            float x=screen.center.x-w/2;
            float h=Mathf.Min(screen.height-gap*8,Height(dialog,w)+row+gap*4);
            float y=screen.center.y-h/2;
            Begin(new Rect(x,y,w,h-row-gap),ref modalScroll,Height(dialog,w));
            Text(new Rect(0,0,bodyWidth,Height(dialog,bodyWidth)),dialog,ink);
            End(screen,ref modalScroll);
            y+=h-row;
            if(Modal=="capture")return;
            if(Button("dismiss",new Rect(x,y,w*.48f,row),confirm==null?"Назад":"Отмена")){Dismiss();return;}
            if(confirm!=null && Button("confirm",new Rect(x+w*.52f,y,w*.48f,row),
                Modal=="conflict"?"Заменить":"Применить",true))
            {
                var action=confirm;
                Dismiss(true);
                Try(action);
            }
        }

        void Note(string value,bool heading=false)
        {
            float h=Height(value,bodyWidth);
            Text(new Rect(0,top,bodyWidth,h),value,heading?accent:mutedInk);
            top+=h+gap;
        }

        void Star(string id,float h)
        {
            matches++;
            bool chosen=Array.IndexOf(Draft.favorites,id)>=0;
            if(Button("favorite:"+id,new Rect(0,top,row,h),chosen?"✓":"+ ",chosen))Favorite(id);
        }

        void Option(int section,string id,string title,string value,Action change,string description="")
        {
            if(!Matches(section,id,title,description))return;
            float w=bodyWidth*.38f;
            float h=Mathf.Max(Height(value,w),Height(title,bodyWidth-row-w-gap*2));
            Star(id,h);
            Text(new Rect(row+gap,top,bodyWidth-row-w-gap*2,h),title,ink);
            if(Button(id,new Rect(bodyWidth-w,top,w,h),value)){change();dirty=true;}
            top+=h+gap;
            if(description!="" && Draft.density!=0)Note(description);
        }

        void Number(int section,string id,string title,int value,int min,int max,int step,Action<int> set,string suffix=" %")
        {
            if(!Matches(section,id,title))return;
            float amount=Mathf.Max(94*scale,textStyle.fontSize*4.6f);
            float w=bodyWidth-3*row-amount-gap*4;
            float h=Height(title,w);
            Star(id,h);
            Text(new Rect(row+gap,top,w,h),title,ink);
            float x=bodyWidth-row*2-amount-gap*2;
            bool less=Button(id+":minus",new Rect(x,top,row,h),"−");
            Text(new Rect(x+row+gap,top,amount,h),value+suffix,accent,true);
            bool more=Button(id+":plus",new Rect(bodyWidth-row,top,row,h),"+");
            if(less || more){set(Mathf.Clamp(value+(less?-step:step),min,max));dirty=true;}
            top+=h+gap;
            if(Draft.density==2)Note("Диапазон от "+min+" до "+max+suffix);
        }
    }
}

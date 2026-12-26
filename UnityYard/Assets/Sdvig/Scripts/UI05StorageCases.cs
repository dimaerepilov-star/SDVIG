using System;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        Case05 caseDrag05;
        Vector2 startMouse05;
        Rect startRect05;
        bool resize05;
        Rect DefaultCase05(int n)=>new Rect(65+n%4*136,106+n%4*53,420,390);
        internal void OpenCase05(int id)
        {
            Load05();var f=Find04(id);if(!IsCase05(f))return;
            if(tab05!=0)Tab05(0);
            var list=prefs05.windows;
            var c=list.Find(a=>a.id==id);
            if(c!=null)list.Remove(c);
            else c=new Case05{id=id,rect=DefaultCase05(list.Count),title=Name04(f),mark=Store05.marks?.FirstOrDefault(a=>a.id==id)?.mark??""};
            c.folded=false;list.Add(c);Save05();
        }
        bool OverCase05()=>tab05==0 && (caseDrag05!=null || prefs05?.windows.Any(a=>a.Visible.Contains(mouse))==true);
        internal void CaseInput05()
        {
            if(tab05!=0 || prefs05==null)return;
            var list=prefs05.windows;
            var e=Event.current;
            var c=list.LastOrDefault(a=>a.Visible.Contains(mouse));
            if(e.type==EventType.MouseDown && c!=null && !cards04.Any(a=>a.rect.Contains(mouse)))
            {
                list.Remove(c);list.Add(c);
                var r=c.Visible;
                resize05=!c.folded && mouse.x>=r.xMax-26 && mouse.y>=r.yMax-26;
                if(!c.pinned && (resize05 || mouse.y<r.y+38 && mouse.x<r.xMax-126))
                {caseDrag05=c;startMouse05=mouse;startRect05=c.rect;e.Use();return;}
                foreach(var f in Find04(c.id)?.content04??Array.Empty<Find>())
                    if(Cells04.TryGetValue(f.id,out var cell) && cell.Contains(mouse)){PressItem04(f,mouse);break;}
            }
            if(caseDrag05==null || e.type!=EventType.MouseDrag && e.type!=EventType.MouseUp)return;
            var rect=startRect05;
            if(resize05)rect.size+=mouse-startMouse05;
            else rect.position+=mouse-startMouse05;
            rect.width=Mathf.Clamp(rect.width,375,770);rect.height=Mathf.Clamp(rect.height,267,610);
            void Snap(float x,float y){if(Math.Abs(x-rect.x)<14)rect.x=x;if(Math.Abs(y-rect.y)<14)rect.y=y;}
            Snap(4,34);Snap(1436-rect.width,687-rect.height);
            foreach(var other in list.Where(a=>a!=caseDrag05)){Snap(other.Visible.xMax,other.Visible.yMax);Snap(other.Visible.x-rect.width,other.Visible.y-rect.height);}
            rect.x=Mathf.Clamp(rect.x,4,1436-rect.width);rect.y=Mathf.Clamp(rect.y,34,687-rect.height);
            caseDrag05.rect=rect;
            if(e.type==EventType.MouseUp){caseDrag05=null;Save05();}
            e.Use();
        }
        void CaseWindows05(bool interactive)
        {
            if(tab05!=0 || prefs05==null)return;
            var list=prefs05.windows;
            list.RemoveAll(c=>!IsCase05(Find04(c.id)));
            var top=list.LastOrDefault(c=>c.Visible.Contains(mouse));
            bool enabled=GUI.enabled;
            foreach(var c in list.ToArray())
            {
                GUI.enabled=enabled && interactive && (top==c || top==null || Event.current.type==EventType.KeyDown && c==list.Last());
                var f=Find04(c.id);var r=c.Visible;float x=r.x,y=r.y,w=r.width;
                var (cols,rows)=f.key switch {"case_mod"=>(6,4),"case_tools" or "case_keys"=>(6,6),"case_weapon"=>(10,6),"case_mag"=>(5,5),"case_docs"=>(5,4),_=>(4,4)};
                var items=f.content04??Array.Empty<Find>();
                Fill(x-2,y-2,w+4,r.height+4,c==list.Last()?P.Accent:P.Line);Fill(x,y,w,r.height,P.Background);
                var header=new Rect(x,y,w,38);
                var count=new Rect(r.xMax-187,y,59,38);
                var title=new Rect(x+6,y,w-196,38);
                if(GUI.enabled && title.Contains(mouse))hover04=f.id;
                CaseTitle05(f,"window",header,title,default,new Rect(r.xMax-124,y,124,38),count,P.Accent);
                T04(count.x,y,count.width,38,items.Sum(a=>a.width*a.height)+"/"+cols*rows,14,P.Secondary,Right);
                if(B04(r.xMax-124,y+2,38,33,"◆",c.pinned)){c.pinned=!c.pinned;Save05();}
                if(B04(r.xMax-82,y+2,38,33,c.folded?"+":"−")){c.folded=!c.folded;Save05();}
                if(B04(r.xMax-40,y+2,38,33,"×")){list.Remove(c);Save05();continue;}
                if(c.folded)continue;
                c.title=Edit(x+6,y+42,w-211,33,"ui05-name"+c.id,c.title,24);
                c.mark=Edit(x+w-201,y+42,104,33,"ui05-mark"+c.id,c.mark,12);
                if(host.CampaignTesting && focusTop05 && c==list.Last() && Event.current.type==EventType.Repaint)
                {GUI.FocusControl("ui05-name"+c.id);focusTop05=false;}
                if(B04(x+w-93,y+42,88,33,"Записать"))SendStorage05("storageCase",c.id,c.title,transfer:new Transfer{code=c.mark});
                var view=new Rect(x+6,y+81,w-12,r.height-133);
                float cell=Mathf.Min(57,view.width/cols);
                c.scroll=CampaignScroll05.Begin(view,c.scroll,new Rect(0,0,view.width,rows*cell));
                var original=mouse;clip04=view;packLocalOffset=view.position-c.scroll;mouse-=packLocalOffset;
                for(int j=0;j<rows;j++)for(int i=0;i<cols;i++)Fill(i*cell,j*cell,cell-2,cell-2,C("292D30"));
                int carried05=Drag04;
                if(carried05!=0)Drag04=0; // A case receives drops, not the stack under the pointer.
                foreach(var item in items)Item04(item,new Rect(cell*item.col,cell*item.row,item.width*cell-2,item.height*cell-2));
                Drag04=carried05;
                mouse=original;clip04=default;packLocalOffset=Vector2.zero;CampaignScroll05.End(ref c.scroll);
                if(GUI.enabled && view.Contains(mouse) && Event.current.type==EventType.MouseUp && Drag04!=0)
                {Exchange("casePut",Drag04,c.id,fromBox:-1);Drag04=pressed04=0;Event.current.Use();}
                float bottom=r.yMax-44;
                if(B04(x+5,bottom,122,37,"Приоритет",Store05.priority?.FirstOrDefault()==c.id))SendStorage05("storagePriority",c.id);
                if(B04(x+131,bottom,99,37,"Извлечь",false,items.Any(a=>a.id==chosen)))Exchange("caseTake",chosen,c.id,fromBox:-1);
                T04(x+236,bottom,w-262,37,"≈ "+Rubles.Format(items.Sum(Value05)),14,P.Secondary);
                T04(r.xMax-24,r.yMax-24,23,22,"◢",17,P.Accent);
            }
            GUI.enabled=enabled;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        void ZoomGrid04(Rect viewport,bool external,ref Vector2 scroll)
        {
            var e=Event.current;
            if(!GUI.enabled || !viewport.Contains(mouse) || e.type!=EventType.ScrollWheel || !e.control)return;
            int old=Scale04(external),next=Mathf.Clamp(old-Mathf.RoundToInt(e.delta.y*3),70,150);
            var anchor=mouse-viewport.position;
            scroll=(scroll+anchor)*((float)next/old)-anchor;
            Grid04(next,external);e.Use();
        }
        void Personal04(Rect viewport)
        {
            ZoomGrid04(viewport,false,ref personalScroll04);
            var p=Bindings.Current;
            float cell=Mathf.Min(53*Scale04(false)*.01f,viewport.width/Mathf.Max(4,stock.width));
            int[] slots={4,6,10,11,15,14,8};
            string[] names={"Карманы · Верхняя одежда","Разгрузка","Пояс","Рюкзак","Защищённый контейнер","Ключница","Карманы · Брюки"};
            var order=new[]{0,6,1,2,3,4,5}.OrderByDescending(i=>(p.pinned04&(1<<i))!=0).ToArray();
            float Height(int i)=>i==3?stock.height*cell:(i<3 || i==6) && stock.slots[slots[i]].item>0?cell*2:0;
            float h=order.Sum(i=>42+((p.folded04&(1<<i))==0?Height(i):0));
            float w=viewport.width;
            personalEnd05=Mathf.Max(0,h+6-viewport.height);
            personalScroll04=CampaignScroll05.Begin(viewport,personalScroll04,new Rect(0,0,w,h+6));
            Vector2 original=mouse;
            bool enabled=GUI.enabled;GUI.enabled=enabled && (viewport.Contains(original) || Event.current.type==EventType.Repaint);
            clip04=viewport;
            packLocalOffset=viewport.position-personalScroll04;
            mouse=original-packLocalOffset;
            float y=0;
            foreach(int i in order)
            {
                int bit=1<<i;
                bool folded=(p.folded04&bit)!=0,pinned=(p.pinned04&bit)!=0;
                var shell=Find04(stock.slots[slots[i]].item);
                var items=i==3?(sort04 && stock.sorted?.Length>0?stock.sorted:stock.bag):shell?.content04??Array.Empty<Find>();
                if(B04(0,y,w-47,35,(folded?"+   ":"−   ")+names[i]+"     "+(i==4 && stock.secured>0?Name04(InBag(stock.secured)):i!=3 && shell==null?"—":items.Length.ToString())))
                {var draft=Bindings.Draft();draft.folded04^=bit;Bindings.Apply(draft);}
                if(B04(w-43,y,42,35,"◆",pinned))
                {var draft=Bindings.Draft();draft.pinned04^=bit;Bindings.Apply(draft);}
                y+=38;
                if(!folded && Height(i)>0)
                {
                    int columns=i==3?stock.width:4;
                    var rect=new Rect(0,y,columns*cell,Height(i));
                    for(int row=0;row<(i==3?stock.height:2);row++)for(int col=0;col<columns;col++)
                    {
                        var r=new Rect(col*cell,y+row*cell,cell-2,cell-2);
                        Fill(r.x,r.y,r.width,r.height,Drag04!=0 && r.Contains(mouse)?P.Accent:Drag04!=0?P.Line:C("292D30"));
                        if(i!=3)continue;
                        var reserve=stock.reserves?.FirstOrDefault(a=>col>=a.col && col<a.col+a.width && row>=a.row && row<a.row+a.height);
                        if(reserve!=null)
                        {
                            string mark=reserve.category switch {"locked"=>"◆","medical"=>"+","ammo"=>"БК","equipment"=>"Э","materials"=>"М",_=>"·"};
                            T04(r.x,r.y,r.width,r.height,mark,18,P.Secondary,Mid);
                        }
                        if(GUI.enabled && Event.current.type==EventType.MouseDown && Event.current.button==1 && r.Contains(mouse) &&
                            !items.Any(a=>col>=a.col && col<a.col+a.width && row>=a.row && row<a.row+a.height))
                        {
                            reserveX04=col;reserveY04=row;reserveW04=reserveH04=1;reserve04=true;Event.current.Use();
                        }
                    }
                    foreach(var f in items)
                    {
                        var r=new Rect(f.col*cell+1,y+f.row*cell+1,Mathf.Max(1,f.width)*cell-4,Mathf.Max(1,f.height)*cell-4);
                        Item04(f,r);
                    }
                    var e=Event.current;
                    if(GUI.enabled && rect.Contains(mouse) && e.type==EventType.MouseUp && Drag04>0)
                    {
                        int col=(int)(mouse.x/cell),row=(int)((mouse.y-y)/cell);
                        if(i==3)DropToBag04(Drag04,col,row,flip04);
                        else if(shell!=null)Loot04("nest",Drag04,shell.id,col:col,row:row,flip:flip04);
                        Drag04=pressed04=0;e.Use();
                    }
                    y+=Height(i);
                }
                y+=4;
            }
            CampaignScroll05.End(ref personalScroll04);mouse=original;GUI.enabled=enabled;packLocalOffset=Vector2.zero;clip04=default;
        }
        internal void DropToBag04(int id,int col,int row,bool flip)
        {
            var source=Find04(id);
            if(source==null)return;
            if(!FitsAt04(source,col,row,flip)){SpaceHint04(source,col,row,flip);return;}
            if(AtSource(id)!=null)Loot04(zone==0?"prepare":"take",id,col:col,row:row,flip:flip);
            else if(InBag(id)!=null)Loot04(zone==0?"arrange":"move",id,col:col,row:row,flip:flip);
            else
            {
                if(source.Sealed || source.issued){Note04("Передача этой вещи ограничена");return;}
                var owner=index04.Values.FirstOrDefault(x=>x.children?.Any(a=>a.id==id)==true);
                if(owner==null){Note04("Сначала снимите снаряжение");return;}
                Loot04("unnest",id,owner.id,col:col,row:row,flip:flip);
            }
        }
        void External04(float x,float w)
        {
            if(zone==0 && stock.storage!=null){StoragePanel05(x,w);return;}
            var s=stock.search;
            bool home=zone==0;
            T04(x+6,32,w-12,44,home?"ХРАНИЛИЩЕ":string.IsNullOrEmpty(stock.title)?"ОБЫСК":stock.title,22);
            if(home)
            {
                if(B04(x,81,w/2-2,38,"Общий склад",!privateShelf))SelectShelf(false);
                if(B04(x+w/2+2,81,w/2-2,38,"Личный схрон",privateShelf))SelectShelf(true);
            }
            else
            {
                if(B04(x,81,w*.55f-3,38,s?.taking==true?"Остановить перенос":"Забрать всё",s?.taking==true,s?.open==true))
                    Search04(s.taking?"stop":"all");
                if(B04(x+w*.55f,81,w*.45f,38,s?.lid==true?"Закрыть крышку":"Открыть крышку",false,s?.open==true))Search04("lid");
                if(s?.open!=true || !s.lid){T04(x,141,w,45,s?.open==true?"Крышка закрыта":"Ожидание доступа…",17,P.Secondary,Mid);return;}
            }
            var sections=home?new[]{new SearchSection04{key="base",title=privateShelf?"Личное":"Общее",items=SourceItems.Select(f=>f.id).ToArray()}}:
                s.sections??Array.Empty<SearchSection04>();
            var viewport=new Rect(x,130,w,553);
            ZoomGrid04(viewport,true,ref externalScroll04);
            float cell=73*Scale04(true)*.01f;
            int columns=Mathf.Max(1,(int)(w/cell));
            float width=w;
            var winners=home?Array.Empty<Winner04>():s.winners??Array.Empty<Winner04>();
            int Count(SearchSection04 section)
            {
                int count=(section.items?.Length??0)+section.hidden,last=0;
                foreach(var winner in winners)
                    if(winner.section==section.key){count++;last=Mathf.Max(last,winner.cell+1);}
                return Mathf.Max(1,Mathf.Max(count,last));
            }
            float Height(SearchSection04 section)=>46+Mathf.Ceil(Count(section)/(float)columns)*cell+8;
            externalScroll04=CampaignScroll05.Begin(viewport,externalScroll04,new Rect(0,0,width,sections.Sum(Height)));
            var original=mouse;
            bool enabled=GUI.enabled;GUI.enabled=enabled && (viewport.Contains(original) || Event.current.type==EventType.Repaint);
            clip04=viewport;packLocalOffset=viewport.position-externalScroll04;mouse=original-packLocalOffset;
            float y=0;
            foreach(var section in sections)
            {
                bool active=!home && s.active==section.key;
                if(B04(0,y,width,35,section.title+(section.hidden>0?"   ·   Не проверено":"   ·   Проверено"),active,!home && section.hidden>0))
                    Search04(section.key);
                if(section.ticks>0)Fill(0,y+35,width*Mathf.Clamp01((float)section.elapsed/section.ticks),3,P.Accent);
                float origin=y+43;
                int n=0;
                Rect Cell(int pos)=>new Rect(pos%columns*cell,origin+pos/columns*cell,cell-3,cell-3);
                Rect NextCell()
                {
                    while(winners.Any(a=>a.section==section.key && a.cell==n))n++;
                    return Cell(n++);
                }
                foreach(int id in section.items??Array.Empty<int>())
                {
                    var r=NextCell();
                    var item=Find04(id);if(item!=null)Item04(item,r);
                }
                if(section.hidden>0)
                {
                    for(int i=0;i<section.hidden;i++)
                    {
                        var r=NextCell();
                        Fill(r.x,r.y,r.width,r.height,P.Panel);
                        for(float k=5;k<r.height;k+=7)Fill(r.x+3,r.y+k,r.width-6,1,P.Line);
                    }
                }
                else if(n==0 && !winners.Any(a=>a.section==section.key))T04(8,origin,width-16,38,"Пусто",16,P.Secondary);
                foreach(var winner in winners.Where(a=>a.section==section.key))
                {
                    var r=Cell(winner.cell);
                    Fill(r.x,r.y,r.width,r.height,P.Line);T04(r.x+2,r.y,r.width-4,r.height,winner.name,15,P.Accent,Mid);
                }
                y+=Height(section);
            }
            CampaignScroll05.End(ref externalScroll04);mouse=original;GUI.enabled=enabled;packLocalOffset=Vector2.zero;clip04=default;
            if(enabled && viewport.Contains(mouse) && Drag04>0 && Event.current.type==EventType.MouseUp)
            {var f=Find04(Drag04);if(f!=null)Transfer04(f);Drag04=pressed04=0;Event.current.Use();}
        }
    }
}

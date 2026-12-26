using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using P=Sdvig.Yard.EntryPalette;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static readonly string[] categories={"Опасность","Противник","Добыча","Встреча","Транспорт","Вход / выход","Своя метка","Интересное"};
        static readonly string[] lives={"Тактическая","Рейдовая","Постоянная"};
        static readonly string[] layers={"Задания","Переходы","Объекты","Отметки","Маршруты","Навигация","Сетка"};
        static readonly string[] shapes={"","Метка","Линия","Область","Маршрут"};
        static readonly string[] shapeIds={"","","line","area","route"};
        static readonly string[] atlasSymbols={"!","×","+","О","Т",">","*","?"};
        static readonly Color[] tints={C("963E2D"),C("882F36"),C("32664B"),C("344E71"),C("654524"),C("295D61"),C("63435D"),C("453C2C")};
        internal int atlasTool,markCategory,markLife,targetRoute,targetPoint,selectedRoute;
        internal string atlasTitle="";
        internal readonly List<AtlasPoint> drawing=new();
        internal Vector2 markPoint,atlasCursor;
        Vector2 pan,toolsScroll;
        int linkedPlace;
        Vector2 linkedPosition;
        bool centerLinkedPlace;
        int radialChoice=-1,drawSector,knowledgeCount;
        bool atlasHover,dragMap,planFromScene;
        internal static float AtlasLength(IList<AtlasPoint> points,bool closed=false)
        {
            float sum=0;
            for(int i=1;i<points.Count;i++)sum+=Vector2.Distance(points[i-1].Value,points[i].Value);
            if(closed && points.Count>2)sum+=Vector2.Distance(points[0].Value,points[points.Count-1].Value);
            return sum;
        }
        internal void SendMark(int category,int life,string title)
        {
            if(AtlasSector==null)return;
            AtlasSend("mark",new AtlasAction{zone=AtlasSector.id,x=markPoint.x,z=markPoint.y,
                category=category,life=life,title=string.IsNullOrWhiteSpace(title)?categories[category]:title,floor=level});
            atlasTool=0;atlasTitle="";
        }
        void MapPanel(Sector m,float x,float y,float w,float h,bool field)
        {
            Fill(x,y,w,h,P.Panel);
            if(!GUI.enabled && window==Window.Map)return;
            if(atlas==null || m.width<=0 || m.depth<=0){AtlasText(x+18,y+12,w-36,42,"Нет сведений о районе");return;}
            bool interactive=window==Window.Map && GUI.enabled;
            if(drawSector!=m.id && GUI.enabled){drawSector=m.id;pan=Vector2.zero;atlasZoom=1;follow=0;}
            var tracked=AtlasPositions(m).FirstOrDefault(p=>p.id==follow && p.live);
            if(tracked==null)follow=0;
            else if(HasPlan(m,tracked.floor))level=tracked.floor;
            if(!AtlasLevelAvailable(m,level))level=0;
            for(int i=0;i<4;i++)
                if(AtlasButton(x+8+i*(w-16)/4,y+4,(w-16)/4-2,36,(m.region==8 && i==0?"Коллектор":Floors[i])+(!HasPlan(m,i-1) && AtlasLevelAvailable(m,i-1)?" • метки":""),level==i-1,AtlasLevelAvailable(m,i-1)))
                {level=i-1;follow=0;CloseAtlasEditor();}
            var box=new Rect(x+8,y+46,w-16,h-86);
            var e=Event.current;
            var localPointer=interactive && host.CampaignTesting && !atlasInjected && proofHover.HasValue?proofHover.Value:e.mousePosition;
            var pointer=localPointer-box.position;
            float baseScale=Mathf.Min(box.width/m.width,box.height/m.depth);
            var dims=new Vector2(m.width,m.depth);
            var half=box.size*.5f;
            float scale=baseScale*atlasZoom;
            if(interactive && box.Contains(e.mousePosition) && AtlasEvent==EventType.ScrollWheel && !e.shift)
            {
                float old=atlasZoom;
                atlasZoom=Mathf.Clamp(old*Mathf.Exp(-e.delta.y*.12f),1,24);
                pan=pointer-half-(pointer-half-pan)*atlasZoom/old;scale=baseScale*atlasZoom;
                follow=0;e.Use();
            }
            if(interactive && centerLinkedPlace && linkedPlace==m.id)
            {
                atlasZoom=4;scale=baseScale*atlasZoom;pan=(dims*.5f-linkedPosition)*scale;centerLinkedPlace=false;
            }
            if(tracked!=null)pan=(dims*.5f-tracked.Value)*scale;
            var limit=Vector2.Max(Vector2.zero,dims*scale*.5f-half);
            pan=Vector2.Max(-limit,Vector2.Min(limit,pan));
            var origin=half-dims*scale*.5f+pan;
            if(interactive)
            {
                atlasCursor=(pointer-origin)/scale;
                atlasHover=box.Contains(localPointer) && new Rect(Vector2.zero,dims).Contains(atlasCursor);
                if(atlasHover && AtlasEvent==EventType.MouseDown && markStart<0)
                {
                    GUI.FocusControl(null);
                    if(e.button==1)
                    {
                        markPoint=atlasCursor;atlasTool=1;atlasTitle="";markLife=defaultLife[markCategory];
                        toolsScroll=Vector2.zero;drawing.Clear();
                    }
                    else if(e.button==0 && atlasTool>=2 && drawing.Count<128)
                        drawing.Add(new AtlasPoint{x=atlasCursor.x,z=atlasCursor.y});
                    else dragMap=true;
                    e.Use();
                }
                if(dragMap && AtlasEvent==EventType.MouseDrag){follow=0;pan+=e.delta;e.Use();}
                if(e.rawType==EventType.MouseUp)dragMap=false;
            }
            if(e.type==EventType.Repaint)
            {
                GUI.BeginGroup(box);
                var sheet=new Rect(origin,dims*scale);
                Fill(sheet.x,sheet.y,sheet.width,sheet.height,C("B8B49B"));
                bool geometry=HasPlan(m,level) && (m.region!=8 || level==-1);
                if(geometry && m.blocks!=null && m.bays!=null && m.width*m.depth<=4000000)
                {
                    int known=atlas.places.Count(p=>p.zone==m.id);
                    if(!plan || planId!=m.id || planLevel!=level || planSeed!=m.seed || planFromScene!=field || knowledgeCount!=known)
                    {BakePlan(m);knowledgeCount=known;planFromScene=field;}
                    GUI.DrawTexture(sheet,plan);
                }
                Vector2 At(Vector2 v)=>origin+v*scale;
                if(Layer(6))
                {
                    float step=Mathf.Pow(2,Mathf.Ceil(Mathf.Log(80/scale,2)));
                    var grid=new Color(.18f,.22f,.2f,.34f);
                    for(int i=0;i*step<m.width;i++)
                    {
                        float a=origin.x+i*step*scale;
                        if(a<0 || a>box.width)continue;
                        Fill(a,origin.y,1,sheet.height,grid);
                        AtlasText(a+4,Mathf.Max(0,origin.y),48,20,((char)('А'+i%32)).ToString()+(i/32+1),12,P.Background);
                    }
                    for(int i=0;i*step<m.depth;i++)
                    {
                        float b=origin.y+i*step*scale;
                        if(b<0 || b>box.height)continue;
                        Fill(origin.x,b,sheet.width,1,grid);
                        AtlasText(Mathf.Max(0,origin.x)+3,b+20,36,19,(i+1).ToString(),12,P.Background);
                    }
                }
                if(geometry && Layer(0) && m.lines!=null && m.bays!=null)
                {
                    CollectSearchAreas(m,level,field);
                    foreach(var a in searchAreas)
                    {
                        var pt=At(a.bounds.position);var size=a.bounds.size*scale;
                        Fill(pt.x,pt.y,size.x,size.y,new Color(.8f,.55f,.15f,.34f));
                        AtlasText(pt.x,pt.y,Mathf.Max(80,size.x),24,a.title,14,P.Background);
                    }
                }
                // Use a paper keyline behind captions wherever a dark passage or the
                // edge of the printed sheet could swallow the text.
                void MapCaption(Rect r,string value,Color color,TextAnchor anchor=Left)
                {
                    Fill(r.x-2,r.y+1,r.width+4,r.height-2,new Color(.87f,.85f,.74f,.91f*color.a));
                    AtlasText(r.x,r.y,r.width,r.height,value,14,color,anchor);
                }
                foreach(var p in atlas.places.Where(p=>p.zone==m.id && p.floor==level && Layer(p.kind is "exit" or "crossing"?1:2)))
                {
                    var v=At(p.Value);
                    if(p.kind=="survey"){Fill(v.x-3,v.y-3,6,6,tints[2]);continue;}
                    Fill(v.x-5,v.y-5,10,10,tints[5]);
                    if((atlasZoom>1.3f || p.kind=="exit") && new Rect(Vector2.zero,box.size).Contains(v))
                    {
                        float width=Mathf.Clamp((p.title?.Length??0)*10+8,58,185);
                        bool flip=v.x+width+12>box.width;
                        MapCaption(new Rect(flip?v.x-11-width:v.x+11,Mathf.Clamp(v.y-12,0,box.height-24),width,24),
                            p.title,P.Background,flip?Right:Left);
                    }
                }
                // Keep strokes and labels in the same clipped coordinates, even inside
                // a translated and scaled parent window. Merge adjacent equal scanlines.
                void Segment(Vector2 a,Vector2 b)
                {
                    bool vertical=Mathf.Abs(b.y-a.y)>Mathf.Abs(b.x-a.x);
                    if(vertical){a=new Vector2(a.y,a.x);b=new Vector2(b.y,b.x);}
                    if(a.x>b.x)(a,b)=(b,a);
                    if(b.x-a.x<.01f)return;
                    int first=Mathf.Max(0,Mathf.RoundToInt(a.x));
                    int last=Mathf.Min(Mathf.CeilToInt(vertical?box.height:box.width),Mathf.RoundToInt(b.x));
                    if(last<first)return;
                    float slope=(b.y-a.y)/(b.x-a.x);
                    int start=first,row=Mathf.RoundToInt(a.y+(first-a.x)*slope);
                    for(int i=first+1;i<=last+1;i++)
                    {
                        int next=Mathf.RoundToInt(a.y+(i-a.x)*slope);
                        if(i<=last && next==row)continue;
                        if(row>=-1 && row<=(vertical?box.width:box.height)+1)
                        {
                            if(vertical)Fill(row-1,start,3,i-start,tints[3]);
                            else Fill(start,row-1,i-start,3,tints[3]);
                        }
                        start=i;row=next;
                    }
                }
                void Path(IList<AtlasPoint> points,bool closed,int id)
                {
                    for(int i=1;i<points.Count;i++)Segment(At(points[i-1].Value),At(points[i].Value));
                    if(closed && points.Count>2)Segment(At(points[points.Count-1].Value),At(points[0].Value));
                    for(int i=0;i<points.Count;i++)
                    {
                        var a=At(points[i].Value);
                        bool target=id>0 && id==targetRoute && i==targetPoint && atlas.nav;
                        Fill(a.x-8,a.y-8,16,16,target?P.Accent:P.Background);
                        AtlasText(a.x-8,a.y-8,16,16,(i+1).ToString(),12,P.Text,Mid);
                    }
                }
                if(Layer(4))foreach(var r in atlas.routes.Where(r=>r.zone==m.id && r.floor==level))Path(r.points,r.kind=="area",r.id);
                if(interactive && atlasTool>=2)Path(drawing,atlasTool==3,0);
                if(interactive && linkedPlace==m.id && level==0)
                {
                    var v=At(linkedPosition);
                    Fill(v.x-12,v.y-1,24,2,tints[6]);Fill(v.x-1,v.y-12,2,24,tints[6]);
                    AtlasText(v.x+14,v.y-14,142,28,"Личная заметка",14,tints[6]);
                }
                if(Layer(3))foreach(var p in atlas.marks.Where(p=>p.zone==m.id && p.floor==level))
                {
                    var v=At(p.Value);var c=tints[p.category];
                    if(p.life==0)c.a=Mathf.Clamp01((1800-(atlas.tick-p.tick))/1800f);
                    var style=textStyle.fontStyle;textStyle.fontStyle=FontStyle.BoldAndItalic;
                    AtlasText(v.x-12,v.y-16,24,32,atlasSymbols[p.category],24,c,Mid);
                    if(new Rect(Vector2.zero,box.size).Contains(v))
                    {
                        string caption=atlasZoom>1.25f?p.title+" · "+AtlasName(p.author):AtlasName(p.author);
                        float width=Mathf.Clamp(caption.Length*10+8,48,202);
                        bool flip=v.x+width+15>box.width;
                        MapCaption(new Rect(flip?v.x-14-width:v.x+14,Mathf.Clamp(v.y-12,0,box.height-24),width,24),caption,c,flip?Right:Left);
                    }
                    textStyle.fontStyle=style;
                }
                var labels=new List<Rect>();
                var visible=AtlasPositions(m).Where(p=>p.floor==level && new Rect(Vector2.zero,box.size).Contains(At(p.Value)))
                    .OrderBy(p=>p.id==state.me.id).ToArray();
                foreach(var p in visible)
                {
                    var v=At(p.Value);
                    labels.Add(new Rect(v.x-8,v.y-8,16,16));
                }
                foreach(var p in visible)
                {
                    bool self=p.id==state.me.id;
                    var v=At(p.Value);var c=self?P.Accent:Aqua;
                    if(!p.live)c.a=.48f;
                    // Retain the exact coordinates. A smaller centre leaves the other
                    // participant's marker visible when both occupy the same cell.
                    int radius=self?4:7;
                    Fill(v.x-radius,v.y-radius,radius*2,radius*2,c);
                    string caption=AtlasName(p.id)+(p.live?"":"  "+Clock((int)(p.tick/30)));
                    float width=Mathf.Clamp(caption.Length*10+12,42,196);
                    for(int attempt=0;attempt<18;attempt++)
                    {
                        bool leftSide=self==(attempt%2==0);
                        int row=attempt/2;
                        float shift=(row%2==0?1:-1)*((row+1)/2)*23;
                        var r=new Rect(leftSide?v.x-12-width:v.x+12,Mathf.Clamp(v.y-11+shift,0,box.height-22),width,22);
                        if(r.xMin<0 || r.xMax>box.width || labels.Any(other=>r.Overlaps(other)))continue;
                        labels.Add(r);
                        MapCaption(r,caption,new Color(.07f,.09f,.1f,c.a),leftSide?Right:Left);
                        break;
                    }
                }
                if(interactive && markStart>=0 && Time.unscaledTime-markStart>=Bindings.Current.hold)
                {
                    var center=At(markPoint);
                    center=new Vector2(Mathf.Clamp(center.x,170,box.width-170),Mathf.Clamp(center.y,136,box.height-136));
                    radialChoice=-1;
                    for(int i=0;i<8;i++)
                    {
                        float angle=i*Mathf.PI/4;
                        var pos=center+new Vector2(114*Mathf.Cos(angle),105*Mathf.Sin(angle));
                        var r=new Rect(pos.x-54,pos.y-18,108,36);
                        if(r.Contains(pointer))radialChoice=i;
                        Fill(r.x,r.y,r.width,r.height,i==radialChoice?P.Accent:P.Background);
                        AtlasText(r.x,r.y,r.width,r.height,categories[i],14,i==radialChoice?P.Background:P.Text,Mid);
                    }
                }
                GUI.EndGroup();
            }
            float unit=Mathf.Pow(2,Mathf.Floor(Mathf.Log(95/scale,2)));
            Fill(x+16,y+h-14,unit*scale,2,P.Text);
            AtlasText(x+16,y+h-36,100,22,unit.ToString("0.##")+" м",13);
            AtlasText(x+119,y+h-36,w-135,29,interactive?"С ↑   В →   Ю ↓   З ←       ПКМ • метка      "+Bindings.Hint("atlasMark")+" • удержать      "+atlasZoom.ToString("0.0")+"×":"С ↑   В →   Ю ↓   З ←",14,P.Secondary,Right);
        }

        internal void SelectAtlasTarget(AtlasAction route,int index)
        {
            if(atlas?.nav!=true || route.kind!="route" || index<0 || index>=route.points.Length)return;
            targetRoute=targetRoute==route.id && targetPoint==index?0:route.id;targetPoint=index;
        }
        void AtlasBearing()
        {
            if(targetRoute==0 || atlas?.nav!=true || !Layer(5))return;
            var route=atlas.routes.FirstOrDefault(r=>r.id==targetRoute && r.zone==zone);
            var position=AtlasPositions(map).FirstOrDefault(p=>p.id==state.me.id && p.live);
            if(position==null || route==null || targetPoint>=route.points.Length)return;
            var delta=route.points[targetPoint].Value-position.Value;
            float bearing=Mathf.Repeat(Mathf.Atan2(delta.x,-delta.y)*Mathf.Rad2Deg,360);
            HudBanner(96,route.title+"   /   "+(targetPoint+1)+"   •   "+delta.magnitude.ToString("0")+" м   •   "+bearing.ToString("000")+"°",P.Accent);
        }
        internal void SaveAtlasRoute()
        {
            AtlasSend("route",new AtlasAction{zone=AtlasSector.id,floor=level,kind=shapeIds[atlasTool],
                title=atlasTitle,points=drawing.ToArray()});
            drawing.Clear();atlasTool=0;atlasTitle="";
        }
        void AtlasTools(Sector m)
        {
            var zones=atlas.sectors.Select(s=>s.id).Concat(new[]{m.id}).Distinct().ToArray();
            int idx=Array.IndexOf(zones,m.id);
            if(AtlasButton(947,124,362,36,Status(m.id)+"   •   Сменить район  ›",false,zones.Length>1))
            {atlasZone=zones[(idx+1)%zones.Length];level=0;CloseAtlasEditor();toolsScroll=Vector2.zero;return;}
            var routes=atlas.routes.Where(r=>r.zone==m.id && r.floor==level).ToArray();
            var route=routes.FirstOrDefault(r=>r.id==selectedRoute);
            var marks=atlas.marks.Where(r=>r.zone==m.id).ToArray();
            var places=atlas.places.Where(r=>r.zone==m.id && r.floor==level && r.kind!="survey").ToArray();
            var positions=AtlasPositions(m).ToArray();
            float height=530+40*(positions.Length+routes.Length+marks.Length+places.Length+(route?.points.Length??0)+drawing.Count);
            toolsScroll=AtlasBegin(new Rect(947,168,370,584),toolsScroll,new Rect(0,0,364,height));
            float y=0;
            if(atlasTool==1)
            {
                AtlasText(0,y,358,30,"ОТМЕТКА   /   "+markPoint.x.ToString("0")+" • "+markPoint.y.ToString("0"),15,P.Accent);y+=34;
                for(int i=0;i<8;i++)
                    if(AtlasButton(i%2*182,y+i/2*38,178,34,categories[i],markCategory==i))
                    {markCategory=i;markLife=defaultLife[i];}
                y+=154;
                atlasTitle=Edit(0,y,360,36,"atlas-title",atlasTitle,80);y+=44;
                for(int i=0;i<3;i++)if(AtlasButton(i*121,y,117,36,lives[i],markLife==i))markLife=i;
                y+=42;
                if(AtlasButton(0,y,360,34,"По умолчанию для «"+categories[markCategory]+"»",defaultLife[markCategory]==markLife))
                {defaultLife[markCategory]=markLife;SaveAtlasSettings();}
                y+=42;
                if(AtlasButton(0,y,177,38,"Всем в группе",true))SendMark(markCategory,markLife,atlasTitle);
                if(AtlasButton(182,y,178,38,"Личная заметка"))
                {BeginNote(null);noteLink=FormattableString.Invariant($"place:{m.id}:{markPoint.x:0.##}:{markPoint.y:0.##}");fieldOrders=true;atlasTool=0;}
                y+=46;
            }
            else if(atlasTool>=2)
            {
                AtlasText(0,0,360,34,shapes[atlasTool]+"   /   "+AtlasLength(drawing,atlasTool==3).ToString("0.0")+" м",18,P.Accent);
                AtlasText(0,38,360,30,"ЛКМ • точка     Средняя кнопка • сдвиг",14,P.Secondary);
                atlasTitle=Edit(0,75,360,38,"atlas-route",atlasTitle,80);
                if(AtlasButton(0,122,175,38,"Отменить точку",false,drawing.Count>0))drawing.RemoveAt(drawing.Count-1);
                if(AtlasButton(181,122,179,38,"Сохранить",true,!string.IsNullOrWhiteSpace(atlasTitle) && drawing.Count>=(atlasTool==3?3:2)))SaveAtlasRoute();
                y=168;
                for(int i=1;i<drawing.Count;i++,y+=40)
                    AtlasText(0,y,356,38,i+" → "+(i+1)+"     "+Vector2.Distance(drawing[i-1].Value,drawing[i].Value).ToString("0.0")+" м");
            }
            if(atlasTool!=0)
            {
                if(AtlasButton(0,y,360,36,"Отмена"))CloseAtlasEditor();
            }
            else
            {
                for(int i=0;i<7;i++)
                    if(AtlasButton(i%2*182,i/2*38,178,34,layers[i],Layer(i)))
                    {atlasLayers^=1<<i;SaveAtlasSettings();if(i==5)follow=0;}
                if(AtlasButton(182,114,178,34,"Сбросить вид")){atlasZoom=1;pan=Vector2.zero;follow=0;}
                y=160;
                for(int i=2;i<=4;i++)if(AtlasButton((i-2)*121,y,117,36,shapes[i]))
                {atlasTool=i;atlasTitle="";drawing.Clear();toolsScroll=Vector2.zero;}
                y+=44;
                if(AtlasButton(0,y,177,36,"Читать карту"))AtlasSend("readMap",new AtlasAction{zone=m.id});
                if(AtlasButton(182,y,178,36,"Спросить на базе"))AtlasSend("ask");
                y+=44;
                AtlasText(0,y,360,34,atlas.nav?"Навигатор подключён":"Нет точной позиции • нужен навигатор",15,P.Secondary);y+=38;
                foreach(var pos in positions)
                {
                    if(AtlasButton(0,y,360,36,AtlasName(pos.id)+"    /    "+AtlasTime(pos),follow==pos.id,pos.live && HasPlan(m,pos.floor)))
                    {follow=follow==pos.id?0:pos.id;if(follow!=0)atlasZoom=Mathf.Max(2,atlasZoom);}
                    y+=40;
                }
                if(Layer(3))foreach(var mark in marks)
                {
                    bool mine=mark.author==state.me.id;
                    if(AtlasButton(0,y,mine?293:360,36,atlasSymbols[mark.category]+"   "+(m.region==8 && mark.floor==-1?"Коллектор":Floors[mark.floor+1])+"   "+mark.title+"  /  "+AtlasName(mark.author)+"  •  "+lives[mark.life]))
                    {level=mark.floor;follow=0;atlasZoom=4;pan=(new Vector2(m.width,m.depth)*.5f-mark.Value)*Mathf.Min(789/m.width,544/m.depth)*atlasZoom;}
                    if(mine && AtlasButton(298,y,62,36,"Снять"))AtlasSend("unmark",new AtlasAction{id=mark.id});
                    y+=40;
                }
                if(Layer(4))foreach(var r in routes)
                {
                    if(AtlasButton(0,y,292,36,r.title+"  /  "+AtlasLength(r.points,r.kind=="area").ToString("0.0")+" м",r==route))
                        selectedRoute=r==route?0:r.id;
                    if(AtlasButton(298,y,62,36,"Снять"))AtlasSend("unroute",new AtlasAction{id=r.id});
                    y+=40;
                    if(r!=route)continue;
                    for(int i=0;i<r.points.Length;i++)
                    {
                        bool on=targetRoute==r.id && targetPoint==i;
                        string length=i==0?"Старт":Vector2.Distance(r.points[i-1].Value,r.points[i].Value).ToString("0.0")+" м";
                        if(AtlasButton(14,y,346,36,(i+1)+"    "+length+"     "+(on?"Снять цель":"Выбрать цель"),on,atlas.nav && r.kind=="route"))
                            SelectAtlasTarget(r,i);
                        y+=40;
                    }
                }
                foreach(var site in places.Where(p=>Layer(p.kind is "exit" or "crossing"?1:2)))
                {AtlasText(0,y,358,35,site.title+"   /   "+site.source,15,P.Secondary);y+=40;}
            }
            AtlasEnd(ref toolsScroll);
        }
    }
}

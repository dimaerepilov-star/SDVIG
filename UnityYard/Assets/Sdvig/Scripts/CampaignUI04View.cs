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
        static readonly string[] labels04={"Голова","Лицо","Глаза","Уши","Верхняя одежда","Бронежилет","Разгрузка","Руки","Ноги","Ступни","Пояс","Спина","Основное оружие","Дополнительное оружие","Ключница","Защищённый контейнер","Запястье"};
        void T04(float x,float y,float w,float h,string label,int size=16,Color? tint=null,TextAnchor anchor=Left)
            =>Text(x,y,w,h,label,size,P.Glyph(tint??P.Text),anchor);
        bool B04(float x,float y,float w,float h,string label,bool active=false,bool enabled=true)
        {
            var r=new Rect(x,y,w,h);
            Fill(x,y,w,h,active?P.Accent:r.Contains(mouse) && enabled?P.Line:P.Panel);
            T04(x+5,y,w-10,h,label,15,active?P.Background:enabled?P.Text:P.Secondary,Mid);
            return enabled && GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        bool Durable04(Find f)=>f?.known==true && f.ceiling>0 && goods.TryGetValue(f.key,out var k) &&
            (k.cut>0 || k.packWidth>0 || f.parts?.Length>0 || k.key is "jacket" or "belt" or "rig" or "hands" or "feet" or "legs" or "eyes" or "face" or "hood" or "ears" or "wrist");
        void Inventory04(bool injected)
        {
            var e=Event.current;
            if(host.CampaignTesting && proofHover is Vector2 pin && !injected)mouse=pin;
            // As in the UI-01 grid, private-desktop IMGUI can mask a synthetic
            // pointer as Ignore. Preserve its raw event, using the same hit tests.
            var pointerType=injected && host.CampaignTesting && e.type==EventType.Ignore?e.rawType:e.type;
            if(injected)Debug.Log($"[UI04] pointer {e.type}/{e.rawType} at {mouse} cells={Cells04.Count} enabled={GUI.enabled}");
            bool overlay=options04 || reserve04 || subject04!=0 || menu04!=0 || split04!=0 || drop04!=0 || bag04!=0 || compare04 || nested04!=0;
            bool enabled=GUI.enabled;
            bool cases05=Layout04=="base" && stock.storage!=null;
            if(cases05 && !overlay)CaseInput05();
            GUI.enabled=enabled && !overlay && !(cases05 && OverCase05()) && !cards04.Any(c=>c.rect.Contains(mouse));
            // Capture the pointer on the last rendered, clipped cell before a nested
            // scroll view can consume the drag or translate its coordinates.
            if(GUI.enabled && pointerType==EventType.MouseDown)
            {
                foreach(var hit in Cells04)
                {
                    if(!hit.Value.Contains(mouse))continue;
                    var item=Find04(hit.Key);
                    if(item!=null)PressItem04(item,mouse);
                    break;
                }
            }
            if(enabled && !overlay && pressed04!=0 && pointerType==EventType.MouseDrag && Vector2.Distance(held04,mouse)>4)
            {Drag04=pressed04;e.Use();}
            if(GUI.enabled && pointerType==EventType.MouseUp && (Drag04!=0 || e.button==1))
            {
                for(int i=0;i<Quick04.Length;i++)if(Quick04[i].Contains(mouse))
                {
                    Loot04("bind",e.button==1?0:Drag04,slot:i);
                    Drag04=pressed04=0;e.Use();break;
                }
            }
            if(e.type==EventType.Repaint){Cells04.Clear();CaseLabels05.Clear();}
            packLocalOffset=Vector2.zero;
            int previous=hover04;hover04=0;
            float a=Layout04=="base"?432:Layout04=="search"?504:576;
            float b=Layout04=="own"?504:432;
            float x=a+b;
            Fill(0,30,1440,750,P.Background);
            Fill(0,31,a-4,46,P.Panel);
            T04(16,31,a-144,46,"СНАРЯЖЕНИЕ",22);
            if(B04(a-128,37,115,34,"↺  Ракурс")){portraitAngle=139;zoom04=1;framedAngle=float.NaN;}
            var model=new Rect(a*.27f,104,a*.46f,355);
            if(PortraitActive)GUI.DrawTexture(model,portrait,ScaleMode.ScaleToFit,false);
            if(GUI.enabled && model.Contains(mouse))
            {
                if(e.type==EventType.ScrollWheel){zoom04=Mathf.Clamp(zoom04-e.delta.y*.06f,.7f,2);framedAngle=float.NaN;e.Use();}
                if(e.type==EventType.MouseDown && e.button==0){turning=true;pressAngle=mouse.x+portraitAngle;e.Use();}
            }
            if(turning && (e.type==EventType.MouseDrag || e.type==EventType.MouseUp))
            {portraitAngle=pressAngle-mouse.x;turning=e.type!=EventType.MouseUp;e.Use();}
            for(int i=0;i<17;i++)
            {
                bool wide=i>=12 && i<=15;
                int j=i==16?12:i;
                var r=Gear04[i]=wide?new Rect(10+(i%2)*(a-16)/2,507+(i-12)/2*62,(a-24)/2,57):
                    new Rect(j<7?10:a*.73f,88+(j<7?j:j-7)*59,a*.27f-14,54);
                var f=Find04(stock.slots[i].item);
                Fill(r.x,r.y,r.width,r.height,P.Panel);
                T04(r.x+6,r.y+2,r.width-12,22,labels04[i],14,P.Secondary);
                T04(r.x+6,r.y+22,r.width-12,27,(wide && i-11==ActiveHand?"●  ":"")+(i==15 && stock.pouch>0 && f==null?"Гермочехол":Name04(f)),15,f==null && stock.slots[i].item==0?P.Secondary:P.Text);
                if(Durable04(f))Fill(r.x,r.yMax-3,r.width*Mathf.Clamp01((float)f.integrity/f.ceiling),3,P.Accent);
                if(f!=null)Hit04(f,r);
                if(GUI.enabled && r.Contains(mouse) && e.type==EventType.MouseUp && Drag04!=0)
                {var source=Find04(Drag04);if(source!=null)Wear04(source);Drag04=pressed04=0;e.Use();}
            }
            var load=stock.load;
            int total=load?.total??0,limit=load?.limit??0;
            var drag=Find04(Drag04);
            int next=total+(drag==null?0:AtSource(drag.id)!=null?drag.grams:mouse.x>=x && Layout04!="own"?-drag.grams:0);
            T04(13,634,a-28,27,"Нагрузка    "+Mass(total)+"  /  "+Mass(limit)+(next!=total?"   →   "+Mass(next):""),17,next>limit?Salmon:P.Text);
            int penalty=limit<=0 || next<=limit?0:Mathf.Clamp((next-limit)*60/limit,1,35);
            T04(13,661,a-28,25,"Подвижность   "+(100-(load?.penalty??0))+" %"+(next!=total?"   →   "+(100-penalty)+" %":"")+(next>limit?"    Перегрузка":""),15,P.Secondary);
            Fill(a,31,b-4,46,P.Panel);
            T04(a+14,31,b-275,46,"МОИ ВЕЩИ",21);
            if(B04(a+b-266,37,90,34,"Правила"))OpenOptions04();
            if(B04(a+b-172,37,158,34,sort04?"Применить":"Уплотнить",sort04))
            {Loot04(sort04?"sortApply":"sortPreview",code:Bindings.Current.sort04);sort04=!sort04;}
            Personal04(new Rect(a+8,85,b-20,599));
            if(Layout04=="own")Summary04(x+12,1416-x);
            else External04(x+8,1424-x);
            for(int i=0;i<8;i++)
            {
                var r=Quick04[i]=new Rect(232+i*122,701,118,65);
                var f=Find04(QuickId04(i));
                bool hot=r.Contains(mouse) && GUI.enabled;
                Fill(r.x,r.y,r.width,r.height,hot?P.Line:P.Panel);
                T04(r.x+8,r.y+2,r.width-16,25,Bindings.Hint("use"+(i+1)),15,P.Accent);
                T04(r.x+8,r.y+26,r.width-16,32,Name04(f),15,f==null?P.Secondary:P.Text);
            }
            if(B04(12,708,205,49,Layout04=="own"?(zone==0?"Открыть склад":"Обыскать"):"Только мои вещи",false,Layout04!="own" || zone==0 || stock.box>0))
            {if(zone==0)Own04=!Own04;else Search04(Own04?"open":"close");}
            T04(1224,702,204,62,sort04?"Esc   Отменить прогноз":Bindings.Hint("quickMove")+"   Перенос",14,P.Secondary,Mid);
            GUI.enabled=enabled;
            if(cases05)CaseWindows05(!overlay && !cards04.Any(c=>c.rect.Contains(mouse)));
            if(e.type==EventType.MouseUp){Drag04=pressed04=0;}
            if(previous!=hover04 || Vector2.Distance(pointer04,mouse)>.5f){pointer04=mouse;hoverSince04=Time.unscaledTime;}
            if(Drag04!=0)
            {
                var f=Find04(Drag04);
                Fill(mouse.x+12,mouse.y+12,188,43,P.Line);
                T04(mouse.x+18,mouse.y+12,176,43,Name04(f)+(flip04?"   ↻":""),16);
            }
            else if(!overlay && hover04!=0 && Time.unscaledTime-hoverSince04>=.25f)
            {
                var target=Find04(hover04);
                if(cases05 && IsCase05(target))CaseTooltip05(target);
                else Tooltip04(target);
            }
            Windows04();
            if(Time.unscaledTime<whyUntil04)
            {Fill(370,642,700,44,P.Line);T04(380,642,680,44,why04,17,P.Accent,Mid);}
        }
        Rect clip04;
        void PressItem04(Find f,Vector2 point)
        {
            var e=Event.current;
            chosen=f.id;
            if(e.button==1){menu04=f.id;menuPos04=point;}
            else if(e.clickCount>=2)Card04(f.id);
            else if(e.shift && f.qty>1)Split04(f);
            else if(!e.control && !e.alt){pressed04=f.id;held04=point;flip04=f.turned;}
            e.Use();
        }
        void Hit04(Find f,Rect r)
        {
            var cell=new Rect(r.position+packLocalOffset,r.size);
            if(clip04.width>0)
            {
                cell=Rect.MinMaxRect(Mathf.Max(cell.x,clip04.x),Mathf.Max(cell.y,clip04.y),
                    Mathf.Min(cell.xMax,clip04.xMax),Mathf.Min(cell.yMax,clip04.yMax));
                if(cell.width<=0 || cell.height<=0)return;
            }
            if(Event.current.type==EventType.Repaint)
            {
                Cells04[f.id]=cell;
                if(ClipPack(new Rect(cell.position-packLocalOffset,cell.size),out var visible))PackItems[f.id]=visible;
            }
            if(!GUI.enabled || !r.Contains(mouse))return;
            hover04=f.id;
            var e=Event.current;
            if(e.type==EventType.MouseUp && Drag04!=0 && Drag04!=f.id)
            {
                var source=Find04(Drag04);
                if(source!=null)
                {
                    if(zone==0 && IsCase05(f))Exchange("casePut",source.id,f.id,fromBox:-1);else if(f.id==stock.pouch)Loot04("secure",source.id);
                    else if(f.id==stock.ruck?.id)Transfer04(source);
                    else Loot04(source.key==f.key && f.known?"merge":"nest",source.id,f.id);
                }
                Drag04=pressed04=0;e.Use();
            }
        }
        void Unknown04(Find f,Rect r)
        {
            string visual=f.appearance switch {1=>"relayUnit",2=>"powerCell",3=>"lampUnit",4=>"airFilter",_=>null};
            if(visual!=null && goods.TryGetValue(visual,out var model))
                GUI.DrawTexture(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),Symbol(model,f.turned),ScaleMode.ScaleToFit,true);
            else if(!string.IsNullOrEmpty(f.shape))
            {
                var outline=new StockKind{key="unknown/"+f.shape+"/"+f.tint,shape=f.shape,tint=string.IsNullOrEmpty(f.tint)?"92989B":f.tint};
                GUI.DrawTexture(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),Symbol(outline,f.turned),ScaleMode.ScaleToFit,true);
            }
            T04(r.x+3,r.y+1,r.width-6,23,"?",18,P.Accent,Right);
        }
        internal sealed class CaseLabel05
        {
            internal int id,font;
            internal string view,title,rendered;
            internal Rect bounds,label,icon,badges,footer;
            internal Vector2 measured;
            internal bool complete;
        }
        internal readonly List<CaseLabel05> CaseLabels05=new List<CaseLabel05>();
        GUIStyle caseStyle05;
        GUIStyle CaseStyle05(int size,Color color)
        {
            caseStyle05??=new GUIStyle(textStyle){wordWrap=false,alignment=Mid,richText=false,padding=new RectOffset()};
            caseStyle05.fontSize=Mathf.Max(14,Mathf.RoundToInt(size*(windowScale>0?basis*Bindings.Current.text*.01f/windowScale:1f)));
            caseStyle05.normal.textColor=P.Glyph(color);
            return caseStyle05;
        }
        // Measure explicit line breaks with the same font used by the player. Split an
        // unbroken name only if even one whole word cannot occupy the available row.
        static string WrapCase05(GUIStyle style,string text,Rect area,out Vector2 measured,out bool complete)
        {
            var content=new GUIContent();
            Vector2 Size(string value){content.text=value;return style.CalcSize(content);}
            string result="",rest=text.Trim();
            while(rest.Length>0)
            {
                int n=rest.Length;
                while(n>0 && Size(rest.Substring(0,n)).x>area.width)n--;
                if(n==0)break;
                if(n<rest.Length && rest[n]!=' ')
                {
                    int space=rest.LastIndexOf(' ',n-1);
                    if(space>0)n=space;
                    else
                    {
                        int end=rest.IndexOf(' ');
                        if(end<0)end=rest.Length;
                        // Avoid stranding a single letter on a line of its own.
                        int half=(end+1)/2;
                        if(half<n && Size(rest.Substring(half,end-half)).x<=area.width)n=half;
                    }
                }
                string next=(result.Length>0?result+"\n":"")+rest.Substring(0,n).TrimEnd();
                if(Size(next).y>area.height)break;
                result=next;rest=rest.Substring(n).TrimStart();
            }
            complete=rest.Length==0;
            if(!complete)
            {
                while(result.Length>0 && Size(result+"…").x>area.width)result=result.Substring(0,result.Length-1);
                result=result.TrimEnd()+"…";
            }
            measured=Size(result);
            return result;
        }
        void CaseTitle05(Find f,string view,Rect bounds,Rect label,Rect icon,Rect badges,Rect footer,Color color,int size=14)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var style=CaseStyle05(size,color);
            string title=Name04(f);
            string rendered=WrapCase05(style,title,label,out var measured,out bool complete);
            GUI.Label(label,rendered,style);
            if(!host.CampaignTesting)return;
            Rect ScreenRect(Rect local)=>local.width<=0?default:new Rect(local.position+packLocalOffset,local.size);
            CaseLabels05.Add(new CaseLabel05{id=f.id,font=style.fontSize,view=view,title=title,rendered=rendered,measured=measured,
                complete=complete,bounds=ScreenRect(bounds),label=ScreenRect(label),icon=ScreenRect(icon),badges=ScreenRect(badges),footer=ScreenRect(footer)});
        }
        void CaseTooltip05(Find f)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(host.CampaignTesting && proofHover.HasValue && proofTooltip04<0)proofTooltip04=Time.unscaledTime-hoverSince04;
            var style=CaseStyle05(18,P.Text);
            const float width=435;
            WrapCase05(style,Name04(f),new Rect(0,0,width-24,500),out var size,out _);
            float height=size.y+56;
            float x=mouse.x+width+18<1436?mouse.x+18:mouse.x-width-14;
            float y=Mathf.Clamp(mouse.y+17,36,768-height);
            var bounds=new Rect(x,y,width,height);
            Fill(x,y,width,height,P.Line);Fill(x+2,y+2,width-4,height-4,P.Background);
            var footer=new Rect(x+12,y+size.y+15,width-24,32);
            CaseTitle05(f,"tooltip",bounds,new Rect(x+12,y+8,width-24,size.y+2),default,default,footer,P.Text,18);
            var mark=Store05.marks?.FirstOrDefault(a=>a.id==f.id)?.mark;
            T04(footer.x,footer.y,footer.width,footer.height,(string.IsNullOrEmpty(mark)?"":mark+"   ·   ")+"Внутри "+(f.children?.Length??0)+"   ·   "+Mass(f.grams),15,P.Accent,Mid);
        }
        void Item04(Find f,Rect r)
        {
            bool known=f.known && goods.TryGetValue(f.key,out _);
            bool quest=known && QuestItem(f);
            Fill(r.x,r.y,r.width,r.height,quest?C("244568"):chosen==f.id?P.Line:P.Panel);
            if(zone==0 && stock.storage!=null && IsCase05(f))
            {
                if(chosen==f.id)Fill(r.x,r.y,r.width,2,P.Accent);
                Hit04(f,r);
                return;
            }
            if(known)
            {
                float size=Mathf.Min(r.width-6,r.height-6,40);
                GUI.DrawTexture(new Rect(r.x+3,r.y+3,size,size),Symbol(goods[f.key],f.turned),ScaleMode.ScaleToFit,true);
            }
            else Unknown04(f,r);
            if(known && Needed07(f.key))T04(r.x+3,r.y+2,18,18,"+",15,P.Accent);
            if(r.width>=90)T04(r.x+46,r.y,r.width-52,r.height,Name04(f),15);
            if(stock.secured==f.id)T04(r.x+3,r.y,r.width-5,20,"Чехол",13,P.Accent);
            if(f.qty>1)T04(r.x+2,r.yMax-23,r.width-6,22,"×"+f.qty,14,P.Text,Right);
            if(stock.pinned?.Contains(f.id)==true)T04(r.x+2,r.y,r.width-5,19,"◆",13,P.Accent,Right);
            var held=Find04(Drag04!=0?Drag04:hover04);
            bool match=known && held?.known==true && (Linked(held.links,f) || Linked(f.links,held));
            if(match || chosen==f.id)Fill(r.x,r.y,r.width,3,match?Mint:P.Accent);
            if(Durable04(f))Fill(r.x,r.yMax-3,r.width*Mathf.Clamp01((float)f.integrity/f.ceiling),3,P.Accent);
            Hit04(f,r);
        }
    }
}

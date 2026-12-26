using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        float hudAlpha=1;
        readonly List<Rect> hudOccupied=new(16);
        Rect hudExit,hudCritical,hudAmmo,hudStance,hudSlots;
        int hudHandFont;
        static Color HudTint(Color c,float alpha){c.a*=alpha;return c;}
        void HudFill(Rect r,Color color)=>Fill(r.x,r.y,r.width,r.height,HudTint(color,hudAlpha));
        // Text and hint percentages are independent of the canvas zoom. Fit the actual glyphs
        // inside the resolved box, including a long weapon title or a multi-key binding.
        int HudText(Rect r,string value,int size,Color color,TextAnchor anchor=Mid,bool hint=false)
        {
            if(string.IsNullOrEmpty(value) || r.width<=0 || r.height<=0)return 0;
            int desired=Mathf.Max(1,Mathf.RoundToInt(size*(hint?Bindings.Current.hints:Bindings.Current.text)/100f));
            var content=new GUIContent(value);
            textStyle.wordWrap=false;
            textStyle.alignment=anchor;
            textStyle.normal.textColor=P.Glyph(HudTint(color,hudAlpha));
            int low=1,high=desired;
            textStyle.fontSize=desired;
            var extent=textStyle.CalcSize(content);
            if(extent.x>r.width || extent.y>r.height)
            {
                while(low<high)
                {
                    int mid=(low+high+1)/2;
                    textStyle.fontSize=mid;
                    extent=textStyle.CalcSize(content);
                    if(extent.x<=r.width && extent.y<=r.height)low=mid;
                    else high=mid-1;
                }
                textStyle.fontSize=low;
            }
            if(hitLabels03!=null)hitLabels03.Add(value);
            GUI.Label(r,content,textStyle);
            return textStyle.fontSize;
        }
        void HudBanner(float y,string text,Color color)
        {
            if(Event.current.type!=EventType.Repaint || string.IsNullOrEmpty(text))return;
            textStyle.fontSize=Mathf.RoundToInt(17*Bindings.Current.hints/100f);
            textStyle.wordWrap=false;
            var size=textStyle.CalcSize(new GUIContent(text));
            float w=Mathf.Clamp(size.x+38,170,960);
            var r=HudLayout.Avoid(new Rect(720-w/2,y,w,Mathf.Max(42,size.y+6)),hudOccupied,1440,810);
            HudFill(r,P.Background);
            HudText(r,text,17,color,hint:true);
        }
        Rect HudPlace(string id,float x,float y,float width,float height)
        {
            var r=HudLayout.Place(id,new Rect(x,y,width,height),1440,810);
            hudAlpha=HudLayout.Opacity(id);
            return HudLayout.Avoid(r,hudOccupied,1440,810);
        }
        void FieldHud()
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(host.CampaignTesting && progressFixture06!=null){PaintProgress06();return;}
            if(host.CampaignTesting && eventsProbe03!=0){DrawEventsProbe03();return;}
            DrawFieldHud03();
        }

        void DrawFieldHud03()
        {
            float now=Time.unscaledTime;
            hitLabels03?.Clear();
            hudOccupied.Clear();
            hudExit=hudCritical=hudAmmo=hudStance=hudSlots=default;
            hudHandFont=0;
            if(hudRadial)hudOccupied.Add(new Rect(632,317,176,176));
            else if(raise>.76f)hudOccupied.Add(new Rect(710,395,20,20));
            interactionPrompt=null;
            if(now<hitUntil)
            {
                var tint=HudTint(Critical,(hitUntil-now)*1.47f);
                Fill(-left,-top,1440+2*left,8,tint);
                Fill(-left,802+top,1440+2*left,8,tint);
            }
            if(Busy && player.action.verb=="exit")
            {
                var r=hudExit=HudPlace("exit",470,22,500,48);
                hudAlpha=Mathf.Max(.8f,hudAlpha);
                var exit=map.exits?.FirstOrDefault(e=>e.id==player.exit);
                string name=player.exit==3?"Подъёмник":exit?.name;
                if(string.IsNullOrEmpty(name))name=map.outing?.exit?.name??"Эвакуация";
                HudFill(r,P.Background);
                HudText(new Rect(r.x+14,r.y,r.width-120,r.height-4),name,19,P.Text,Left);
                HudText(new Rect(r.xMax-100,r.y,85,r.height-4),player.action.left.ToString("0.0")+" с",19,P.Accent,Right);
                HudFill(new Rect(r.x,r.yMax-4,r.width,4),P.Panel);
                HudFill(new Rect(r.x,r.yMax-4,r.width*Mathf.Clamp01(1-player.action.left/Mathf.Max(.01f,player.action.duration)),4),P.Accent);
            }
            if(zone>0 && (player.health<18 || HasBody && (player.body.bleeding>0 || player.body.zones.Contains(0))))
            {
                var r=hudCritical=HudPlace("aid",32,492,300,38);
                hudAlpha=Mathf.Max(.85f,hudAlpha);
                HudFill(r,P.Background);
                HudFill(new Rect(r.x+10,r.center.y-2,16,4),Critical);
                HudFill(new Rect(r.x+16,r.center.y-8,4,16),Critical);
                string warning=HasBody && player.body.bleeding>0?"Кровотечение":player.health<18?"Критическое состояние":
                    BodyParts[Array.IndexOf(player.body.zones,0)]+" · утрата функции";
                HudText(new Rect(r.x+34,r.y,r.width-42,r.height),warning,17,P.Text,Left);
            }
            if(HudLayout.Visible("ammo") && (now<hudAmmoUntil || HudLayout.Always("ammo")))
            {
                var r=hudAmmo=HudPlace("ammo",1090,710,318,66);
                float header=now<hudWeaponUntil && state.me.gear?.Length>0 ? .4f : .33f;
                var count=new Rect(r.x,r.y+r.height*header,r.width,r.height*(1-header));
                string rounds=player.ammo+"  /  "+(zone>0 && HasBody?player.reserve.ToString():"∞");
                var shadow=count;shadow.position+=new Vector2(1,2);
                HudText(shadow,rounds,31,P.Background,Right);
                HudText(count,rounds,31,P.Text,Right);
                if(now<hudWeaponUntil && state.me.gear?.Length>0)
                {
                    var weapon=new Rect(r.x,r.y,r.width,r.height*.4f);
                    string name=ItemName(state.me.gear[0].kind);
                    if(goods.TryGetValue(state.me.stats.family??"",out var feed))name+="   /   "+feed.name;
                    name+=state.me.gear[0].kind=="rubezh"?"   /   Одиночный":"   /   Автоматический";
                    HudFill(weapon,P.Background);HudText(weapon,name,16,P.Text);
                }
            }
            if(zone>0 && player.health<100 && HudLayout.Visible("health"))
            {
                var r=HudPlace("health",32,762,232,8);
                HudFill(r,P.Background);
                r.width*=Mathf.Clamp01(player.health*.01f);
                HudFill(r,HealthTint(player.health));
            }
            if(HasBody && now<hudBodyUntil && HudLayout.Visible("body"))
                HudBody(HudPlace("body",32,540,100,196),player.body.zones);
            if(HudLayout.Visible("stance") && (now<hudStanceUntil || HudLayout.Always("stance")))
            {
                var r=hudStance=HudPlace("stance",32,448,180,36);
                HudFill(r,P.Panel);
                HudText(r,player.stance==2?"Лёжа":player.stance==1?"Сидя":"Стоя",17,P.Text);
            }
            if(now<hudSlotsUntil && HudLayout.Visible("slots") && HasBody && stock!=null)
            {
                var r=hudSlots=HudPlace("slots",472,92,496,50);
                if(Modern04)HudQuick04(r);
                else for(int i=1;i<=2;i++)
                {
                    var cell=new Rect(r.x+(i-1)*r.width*.5f,r.y,r.width*.5f-3,r.height);
                    bool active=i==ActiveHand;
                    var item=active?stock.tool:stock.standby;
                    string title=!active && !SecondReady?"Пусто":!string.IsNullOrEmpty(item?.title)?item.title:
                        ItemName(item?.key??(active?state.me.gear[0].kind:"shift"));
                    HudFill(cell,P.Panel);
                    if(active)HudFill(new Rect(cell.x,cell.yMax-3,cell.width,3),P.Accent);
                    string key=Bindings.Hint("hand"+i);
                    string prefix="Оружие   "+key;
                    var inner=new Rect(cell.x+5,cell.y+2,cell.width-10,cell.height-6);
                    textStyle.fontSize=Mathf.RoundToInt(17*Bindings.Current.text/100f);
                    textStyle.wordWrap=false;
                    string caption=prefix+"    "+title;
                    var extent=textStyle.CalcSize(new GUIContent(caption));
                    if(extent.x>inner.width && inner.height>=extent.y*1.5f)caption=prefix+"\n"+title;
                    int font=HudText(inner,caption,17,active?P.Accent:P.Text);
                    if(i==1)hudHandFont=font;
                }
            }
            if(hudItems.Count>0 && hudItems[0].until>now && HudLayout.Visible("items"))
            {
                var r=HudPlace("items",1090,594,318,108);
                float h=r.height/3;
                int row=0;
                foreach(var item in hudItems)
                {
                    if(item.until<=now)continue;
                    var line=new Rect(r.x,r.yMax-(++row)*h,r.width,h-2);
                    HudFill(line,P.Background);
                    float d=Mathf.Min(12,h*.4f);
                    HudFill(new Rect(line.x+10,line.center.y-d/2,d,d),P.Accent);
                    HudFill(new Rect(line.x+12,line.center.y-d/2+2,d-4,d-4),P.Panel);
                    HudText(new Rect(line.x+29,line.y,line.width-92,line.height),goods[item.key].name,16,P.Text,Left);
                    HudText(new Rect(line.xMax-62,line.y,52,line.height),"× "+item.count,16,P.Accent,Right);
                }
            }
            if(now<hudTasksUntil && HudLayout.Visible("tasks") && hudPins.Count>0)
            {
                var r=HudPlace("tasks",32,244,350,120);
                float h=r.height/4;
                int row=0;
                foreach(var task in HudObjectives(frame))
                {
                    if(!hudPins.Contains(task.id))continue;
                    var line=new Rect(r.x,r.y+row++*h,r.width,h);
                    HudFill(line,P.Panel);
                    HudText(line,task.title+"    "+task.done+" / "+task.target,16,P.Text);
                    if(row==3)break;
                }
                if(row>0)
                {
                    var link=new Rect(r.x,r.y+row*h,r.width,h);
                    HudFill(link,P.Background);HudText(link,Bindings.Hint("orders")+"    Журнал",15,P.Accent);
                }
            }
            hudAlpha=1;
            AtlasBearing();
            if(zone<0 && now<hudHitUntil)HudBanner(332,"Попадание",P.Accent);
            if(raise<.76f && !Busy)HudContext(now);
            else if(Busy && player.action.verb!="exit")
                HudBanner(652,Verb(player.action.verb)+"    "+player.action.left.ToString("0.0")+" с    "+KeyLabel(KeyCode.X)+"  Отмена",P.Text);
            else if(Busy && !map.AutoExit)HudBanner(652,KeyLabel(KeyCode.X)+"  Отмена",P.Text);
            hudAlpha=1;
            DrawPatrolCaption();
        }

        void HudBody(Rect area,int[] zones)
        {
            if(anatomy==null)BuildAnatomy();
            for(int i=0;i<7;i++)
            {
                if(zones[i]<=0)
                {
                    GUI.color=HudTint(P.Text,hudAlpha);
                    for(int j=0;j<4;j++)
                    {
                        var r=area;
                        r.position+=new Vector2(j==0?-1.5f:j==1?1.5f:0,j==2?-1.5f:j==3?1.5f:0);
                        GUI.DrawTexture(r,anatomy[i]);
                    }
                }
                GUI.color=HudTint(zones[i]<=0?Color.black:HealthTint(zones[i]),hudAlpha);
                GUI.DrawTexture(area,anatomy[i]);GUI.color=Color.white;
                if(zones[i]>0)continue;
                var center=area.position+Vector2.Scale(ZoneCenters[i],new Vector2(area.width/220,area.height/430));
                Line(center+new Vector2(-7,8),center+new Vector2(7,-8),2,HudTint(P.Text,hudAlpha));
            }
        }
    }
}


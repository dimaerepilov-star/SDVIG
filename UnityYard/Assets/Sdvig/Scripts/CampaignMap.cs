using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {

        static readonly string[] Floors={"Подвал","Территория","Крыши","Терраса"};
        Texture2D plan;
        int planId,planLevel,planSeed;
        readonly Rect[] usedLabels=new Rect[64];
        int labelCount,follow,bagIndex,bagSector;
        void ClearMap(){if(plan)Object.Destroy(plan);plan=null;}
        void NextLevel(){follow=0;level=level==2?-1:level+1;Sound("ui");}
        static int Floor(Point p,Sector m)
        {
            var d=m.district;
            if(d?.buildings==null || Mathf.Abs(p.y)<.02f)return 0;
            if(p.y<0)return -1;
            foreach(var hill in d.hills)
            {
                float x=(p.x-hill.x)/hill.rx,z=(p.z-hill.z)/hill.rz;
                if(x*x+z*z<1)return 0;
            }
            return p.y>7.2f?2:p.y>2.6f?1:0;
        }
        static int Room(Point p,Sector m)
        {
            foreach(var b in m.bays)
            {
                if(b.points==null || b.points.Length<3)continue;
                bool inside=false;
                for(int i=0,j=b.points.Length-1;i<b.points.Length;j=i++)
                {
                    var a=b.points[i];var c=b.points[j];
                    if((a.z>p.z)!=(c.z>p.z) && p.x<(c.x-a.x)*(p.z-a.z)/(c.z-a.z)+a.x)inside=!inside;
                }
                if(inside)return b.id;
            }
            return 0;
        }
        static string Location(Point p,Sector m)
        {
            if(m.region>0)
            {
                foreach(var building in m.district.buildings)if(building.Contains(p.x,p.z))return SectorView.BuildingName(building.kind);
                if(SectorView.IsTunnel(m) && Mathf.Abs(p.x-m.startX)<6 && p.z>=m.startZ-19)return "Южный вход";
                return p.y>1.5f?"Склон":p.x<m.width*.5f?(p.z<m.depth*.5f?"Северо-запад":"Юго-запад"):
                    (p.z<m.depth*.5f?"Северо-восток":"Юго-восток");
            }
            int n=Floor(p,m);
            if(n<0)return "Подвал";
            if(n==2)return "Терраса";
            if(m.district?.buildings!=null)
            {
                foreach(var b in m.district.buildings)
                    if(b.Contains(p.x,p.z))return b.kind=="dispatch"?(n==1?"Второй этаж":"Диспетчерская"):b.kind=="depot"?(n==1?"Крыша депо":"Депо"):"Насосная";
                if(p.y>1.5f && n==0)
                {
                    if(p.z>100)return "Южный склон";
                    if(p.z<30)return p.x<72?"Северо-запад":"Северо-восток";
                    return p.x<72?"Западный холм":"Восточный холм";
                }
                if(n==1 && m.district.decks.Any(b=>b.kind=="bridge" && b.Contains(p.x,p.z)))return "Мост";
            }
            if(n==1)return "Крыша";
            int room=Room(p,m);
            return room==0?"Двор":"Цех "+room.ToString("00");
        }

        void BakePlan(Sector m)
        {
            ClearMap();
            planId=m.id;planLevel=level;planSeed=m.seed;
            bool underground=SectorView.IsTunnel(m);
            int k=m.region==0?6:underground?2:1;
            int w=Mathf.RoundToInt(m.width*k),h=Mathf.RoundToInt(m.depth*k);
            plan=new Texture2D(w,h,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var data=new Color32[w*h];
            Color32 bg=C("1C2723"),road=C("384640"),land=C("344332"),contour=C("465644"),floor=C("48554E"),wall=C("B4B9A7"),secondary=C("68796E"),iron=C("28322D");
            if(underground)
            {
                bg=C("111D1D");floor=C("91AB9C");road=C("607D75");iron=C("344C48");
            }
            Array.Fill(data,bg);
            void Dot(int x,int z,Color32 tint)
            {
                if(x>=0 && x<w && z>=0 && z<h)data[x+(h-1-z)*w]=tint;
            }
            void Patch(float x1,float z1,float x2,float z2,Color32 tint)
            {
                int x0=Mathf.Max(0,Mathf.FloorToInt(x1*k)),z0=Mathf.Max(0,Mathf.FloorToInt(z1*k));
                int xe=Mathf.Min(w,Mathf.CeilToInt(x2*k)),ze=Mathf.Min(h,Mathf.CeilToInt(z2*k));
                for(int j=z0;j<ze;j++)for(int i=x0;i<xe;i++)Dot(i,j,tint);
            }
            void PaintRect(RectXZ b,Color32 tint)=>Patch(b.x1,b.z1,b.x2,b.z2,tint);
            var d=m.district;
            if(d?.hills!=null && level==0)
            {
                foreach(var hill in d.hills)
                {
                    for(int z=0;z<2*k*hill.rz;z++)for(int x=0;x<2*k*hill.rx;x++)
                    {
                        float dx=x/(hill.rx*k)-1,dz=z/(hill.rz*k)-1,t=dx*dx+dz*dz;
                        if(t>1)continue;
                        Dot((int)(k*(hill.x-hill.rx))+x,(int)(k*(hill.z-hill.rz))+z,t%0.17f<.03f?contour:land);
                    }
                }
                foreach(var b in d.roads)PaintRect(b,road);
                if(m.region>0)foreach(var lane in d.trails)
                {
                    Color32 tint=lane.kind=="rail"?secondary:lane.kind is "road" or "pipe" or "tunnel"?floor:road;
                    float radius=lane.width*.5f;
                    for(int i=1;i<lane.nodes.Length;i++)
                    {
                        Vector3 a=lane.nodes[i-1].Pos,b=lane.nodes[i].Pos;
                        if(underground)
                        {
                            Patch(Mathf.Min(a.x,b.x)-radius,-Mathf.Max(a.z,b.z)-radius,
                                Mathf.Max(a.x,b.x)+radius,-Mathf.Min(a.z,b.z)+radius,tint);
                            continue;
                        }
                        int steps=Mathf.CeilToInt((b-a).magnitude);
                        for(int j=0;j<=steps;j++)
                        {
                            var v=Vector3.Lerp(a,b,j/(float)Math.Max(1,steps));
                            Patch(v.x-radius,-v.z-radius,v.x+radius,-v.z+radius,tint);
                        }
                    }
                }
                if(m.region>0)foreach(var b in d.buildings)PaintRect(b,floor);
                else Patch(m.startX-3,m.startZ-21,m.startX+3,m.startZ+3,road);
            }
            if(level==0||level==1)
            {
                foreach(var bay in m.bays)
                {
                    var poly=bay.points;if(poly==null||poly.Length<3)continue;
                    var cuts=new List<float>();
                    for(int z=(int)poly.Min(p=>p.z)*k;z<(int)poly.Max(p=>p.z)*k;z++)
                    {
                        float t=(z+.5f)/k;cuts.Clear();
                        for(int i=0;i<poly.Length;i++)
                        {
                            var a=poly[i];var b=poly[(i+1)%poly.Length];
                            if((a.z>t)!=(b.z>t))cuts.Add(Mathf.Lerp(a.x,b.x,(t-a.z)/(b.z-a.z)));
                        }
                        cuts.Sort();
                        for(int i=1;i<cuts.Count;i+=2)for(int x=(int)(cuts[i-1]*k);x<cuts[i]*k;x++)Dot(x,z,floor);
                    }
                }
            }
            if(d?.decks!=null)
            {
                foreach(var b in d.decks)
                {
                    int l=b.y<0?-1:b.y>8?2:b.y>2?1:0;
                    if(l==level && b.kind!="cover")PaintRect(b,b.kind=="bridge"?secondary:floor);
                }
                foreach(var b in d.stairs)
                {
                    bool on=level<0?Mathf.Min(b.from,b.to)<0:level==2?Mathf.Max(b.from,b.to)>8:
                        level==0?Mathf.Min(b.from,b.to)<.1f:Mathf.Max(b.from,b.to)>4;
                    if(!on)continue;
                    PaintRect(b,iron);
                    for(float u=b.alongX?b.x1:b.z1;u<(b.alongX?b.x2:b.z2);u+=.87f)
                        if(b.alongX)Patch(u,b.z1,u+.38f,b.z2,Warm);else Patch(b.x1,u,b.x2,u+.38f,Warm);
                }
            }
            foreach(var b in m.blocks)
            {
                if(b.line!=0 || b.gate!=0 || b.crate || b.prop is "cabinet" or "case" or "lintel" or "stringer" or "tunnelWall")continue;
                if(Floor(b,m)!=level)continue;
                bool structure=b.prop=="outer"||b.prop=="facade"||b.prop=="wall"||b.prop=="loft"||b.prop=="tunnel"||b.prop=="dispatch"||b.prop=="depot"||b.prop=="pump";
                Color32 c=structure?wall:b.prop=="tree"?contour:b.prop=="rail"||b.prop=="parapet"?secondary:iron;
                float a=Mathf.Max(b.w/2,.176f),v=Mathf.Max(b.d/2,.176f);
                if(Mathf.Abs(b.angle)<.0001f)Patch(b.x-a,b.z-v,b.x+a,b.z+v,c);
                else
                {
                    float sin=Mathf.Sin(b.angle),cos=Mathf.Cos(b.angle);
                    for(float u=-a;u<a;u+=.106f)for(float t=-v;t<v;t+=.106f)
                        Dot((int)((b.x+u*cos-t*sin)*k),(int)((b.z+u*sin+t*cos)*k),c);
                }
            }
            plan.SetPixels32(data);plan.Apply(true,true);
        }

        void FloorButtons(float x,float y,float w)
        {
            float size=w/4;
            for(int i=0;i<4;i++)if(Tab(x+i*size,y,size,40,Floors[i],level==i-1,15)){follow=0;level=i-1;}
        }
        readonly List<Point> mapBags=new List<Point>();
        bool BagButtons(Sector m,bool field,float x,float y,float width,float height)
        {
            int count=mapBags.Count;
            if(count==0)return false;
            var selected=mapBags[bagIndex];
            float reserved=count>1?79:0;
            string label=selected.name+"   /   "+Floors[Floor(selected,m)+1]+(field?"":"     ·     Показать");
            if(Press(x,y,width-reserved,height,label,false,true,field?14:15))
            {level=Floor(selected,m);follow=0;}
            if(count>1 && Press(x+width-74,y,74,height,(bagIndex+1)+"/"+count+"  ›",false,true,15))
            {
                bagIndex=(bagIndex+1)%count;
                level=Floor(mapBags[bagIndex],m);
                follow=0;
            }
            return true;
        }
        void MapPanel(Sector m,float x,float y,float w,float h,bool field)
        {
            Fill(x,y,w,h,Dark);
            if(follow>0)
            {
                Point member=field?(Point)frame.players.FirstOrDefault(a=>a.id==follow):active.FirstOrDefault(a=>a.id==follow && a.zone==m.id);
                if(member==null)follow=0;else level=Floor(member,m);
            }
            mapBags.Clear();
            if(field)
            {
                foreach(var site in frame.caches??Array.Empty<Point>())
                    if(site.kind=="lost")mapBags.Add(site);
            }
            else if(!state.manual && m.lost!=null)mapBags.AddRange(m.lost);
            if(m.id!=bagSector || bagIndex>=mapBags.Count)bagIndex=0;
            bagSector=m.id;
            if(m.region==0)FloorButtons(x+13,y+6,w-26);
            else Text(x+16,y+5,w-32,40,"Север     /     "+m.width+" × "+m.depth+" м",16,Hint,Mid);
            PlanView(m,new Rect(x+14,y+56,w-28,h-94),field);
            if(!field && BagButtons(m,false,x+14,y+h-37,w-28,34))return;
            string hint=searchAreas.Count>0?"Пунктир — зона поиска       "+(m.region>0?"Зелёный — эвакуация":"Q   Сменить уровень"):m.region>0?"Синий — переход     /     Зелёный — эвакуация     /     M   Закрыть":level<0 && m.outing?.lift?.name!=null?
                "Подъёмник    /    "+(m.outing.freeLift?"Открыт для смены":LiftPass?"За поездку спишется 1 пропуск":"Нужен разовый пропуск"):
                field?"Q   Сменить уровень          M   Закрыть карту":"Q   Сменить уровень        Оранжевые полосы — лестницы";
            Text(x+17,y+h-36,w-34,31,hint,14,Hint,Mid);
        }
        void PlanView(Sector m,Rect box,bool field)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(!plan || m.id!=planId || planLevel!=level || planSeed!=m.seed)BakePlan(m);
            float scale=Mathf.Min(box.width/m.width,box.height/m.depth);
            float x=box.center.x-m.width*scale/2,y=box.center.y-m.depth*scale/2;
            GUI.DrawTexture(new Rect(x,y,m.width*scale,m.depth*scale),plan);
            labelCount=0;
            Vector2 At(float a,float b)=>new Vector2(x+a*scale,y+b*scale);
            if(field && Floor(player,m)==level)
            {
                var here=At(player.x,player.z);
                usedLabels[labelCount++]=new Rect(here.x-23,here.y-23,46,46);
            }
            // Reserve navigation symbols before laying out captions. Nearby
            // labels can shift without obscuring an exit, gate or teammate.
            void Reserve(Point point,float radius)
            {
                if(point==null || labelCount>=usedLabels.Length || Floor(point,m)!=level)return;
                var pos=At(point.x,point.z);
                usedLabels[labelCount++]=new Rect(pos.x-radius,pos.y-radius,radius*2,radius*2);
            }
            if(m.AutoExit)foreach(var e in m.exits)Reserve(e,Mathf.Max(10,e.radius*scale+3));
            if(m.outing?.unlocked==true)Reserve(m.outing.exit,12);
            if(m.outing?.lift?.name!=null)Reserve(m.outing.lift,12);
            if(m.region>0)foreach(var c in m.crossings)Reserve(c,9);
            if(field)foreach(var a in frame.players)if(a.id!=player.id)Reserve(a,9);
            foreach(var b in mapBags)Reserve(b,9);
            if(level==0)foreach(var b in m.blocks)
                if(b.gate>0 && (!field || !frame.openGates.Contains(b.gate)))Reserve(b,8);
            CollectSearchAreas(m,level,field);
            foreach(var area in searchAreas)
            {
                var r=area.bounds;
                var pos=At(r.x,r.y);
                float w=r.width*scale,h=r.height*scale;
                var tint=area.tint;
                tint.a=.18f;
                Fill(pos.x,pos.y,w,h,tint);
                tint.a=.92f;
                for(float i=0;i<w;i+=10)
                {
                    Fill(pos.x+i,pos.y,Mathf.Min(6,w-i),2,tint);
                    Fill(pos.x+i,pos.y+h-2,Mathf.Min(6,w-i),2,tint);
                }
                for(float i=0;i<h;i+=10)
                {
                    Fill(pos.x,pos.y+i,2,Mathf.Min(6,h-i),tint);
                    Fill(pos.x+w-2,pos.y+i,2,Mathf.Min(6,h-i),tint);
                }
            }
            void Pin(float a,float b,Color tint,string caption="",bool name=false,bool areaLabel=false)
            {
                var pos=At(a,b);
                float px=pos.x,py=pos.y;
                if(!areaLabel){Fill(px-6,py-6,12,12,Dark);Fill(px-4,py-4,8,8,tint);}
                if(string.IsNullOrEmpty(caption))return;
                float size=Mathf.Max(31,caption.Length*8.4f+15);
                Rect r=new Rect(Mathf.Clamp(px-size*.5f,box.x,box.xMax-size),py-31,size,22);
                // Leave space for the player arrow when several bags sit near an exit.
                for(int i=0;i<12;i++)
                {
                    // Prefer a short vertical offset, then try either side.
                    int step=i/2;
                    float side=i%2==0?-1:1;
                    r.x=Mathf.Clamp(px-size*.5f,box.x,box.xMax-size);
                    r.y=py-11+side*((name?38:24)+step*25);
                    if(step==1 || step==3)
                    {
                        float margin=name?29:16;
                        r.x=side<0?px-margin-size:px+margin;
                        r.y=py-11+(step==3?26:0);
                    }
                    bool hits=r.x<box.x || r.xMax>box.xMax || r.y<box.y || r.yMax>box.yMax;
                    for(int j=0;!hits && j<labelCount;j++)hits=usedLabels[j].Overlaps(r);
                    if(!hits)break;
                    if(i==11)return;
                }
                if(labelCount<usedLabels.Length)usedLabels[labelCount++]=new Rect(r.x-3,r.y-3,r.width+6,r.height+6);
                Fill(r.x,r.y,r.width,r.height,name?tint:Glass);
                Text(r.x+3,r.y,r.width-6,r.height,caption,14,name?Dark:tint,Mid);
            }
            foreach(var area in searchAreas)
            {
                var r=area.bounds;
                Pin(r.center.x,r.center.y+24/scale,area.tint,area.title,areaLabel:true);
            }
            void ExitZone(Point p,string label,float radius=2)
            {
                if(Floor(p,m)!=level)return;
                var center=At(p.x,p.z);
                float size=Mathf.Max(7,radius*scale);
                Vector2 Edge(int k)=>center+size*new Vector2(Mathf.Cos(k*Mathf.PI/10),Mathf.Sin(k*Mathf.PI/10));
                for(int j=0;j<20;j++)
                {
                    Line(Edge(j),Edge(j+1),2.7f,Mint);
                }
                Pin(p.x,p.z,Mint,label,true,true);
            }
            if(m.AutoExit)foreach(var e in m.exits)ExitZone(e,e.name switch
            {
                "Северо-западный выход"=>"Выход · СЗ","Северо-восточный выход"=>"Выход · СВ",_=>e.name
            },e.radius);
            void AtPoint(Point p,string caption,Color color)
            {if(p!=null && Floor(p,m)==level)Pin(p.x,p.z,color,caption);}
            for(int i=0;i<mapBags.Count;i++)
            {
                var bag=mapBags[i];
                if(Floor(bag,m)!=level)continue;
                string label=(mapBags.Count>1?(i+1)+" · ":"")+(bag.name??"Сумка смены");
                Pin(bag.x,bag.z,Mint,label,i==bagIndex);
            }
            if(level==0)
            {
                if(!m.AutoExit)Pin(m.startX,m.startZ,Mint,"Выход");
                foreach(var b in m.blocks)if(b.gate>0 && (!field||!frame.openGates.Contains(b.gate)))
                    Pin(b.x,b.z,Salmon,"");
                if(m.region>0)
                    foreach(var c in m.crossings)Pin(c.x,c.z,Job?.id==c.id?Amber:Aqua,c.name,true);
                else if(m.district?.buildings!=null)
                {
                    Pin(19,54,Hint,"Диспетчерская",areaLabel:true);
                    Pin(124,39,Hint,"Депо",areaLabel:true);
                    Pin(72,9,Hint,"Насосная",areaLabel:true);
                }
            }
            if(m.outing?.panel?.name!=null)
            {
                var o=m.outing;
                if(o.unlocked)ExitZone(o.exit,o.exit.name);
                if(o.lift?.name!=null)
                {
                    if(o.freeLift)ExitZone(o.lift,"Подъёмник");
                    else AtPoint(o.lift,"Лифт · пропуск",Amber);
                }
            }
            // People and their headings must stay legible above nearby pickups and exits.
            if(field)
            {
                foreach(var person in frame.players)if(Floor(person,m)==level)
                {
                    bool self=person.id==player.id;
                    var member=state.team.FirstOrDefault(a=>a.id==person.id);
                    var pos=At(person.x,person.z);
                    if(self)Line(pos,pos+new Vector2(Mathf.Sin(yaw*Mathf.Deg2Rad),-Mathf.Cos(yaw*Mathf.Deg2Rad))*21,4,Amber);
                    Pin(person.x,person.z,person.down>0?Salmon:self?Amber:Aqua,self?"Вы":member?.name??"Смена",true);
                }
            }
            else foreach(var a in active)if(a.zone==m.id && Floor(a,m)==level)
                Pin(a.x,a.z,a.down?Salmon:Amber,state.team.FirstOrDefault(t=>t.id==a.id)?.name??"Смена",true);
        }
        internal bool fieldOrders;
        void ExpeditionGoal()
        {
            if(state.manual && map.region>0)
            {
                Text(136,139,533,42,"Контракты районов",23,Paper);
                int row=0;
                foreach(var m in state.missions)
                {
                    if(!Accepted(m.id))continue;
                    var district=MissionRoute(m);
                    if(district==null || !goods.TryGetValue(m.goal,out var item))continue;
                    float y=199+row++*80;
                    Fill(137,y,533,1,Rule);
                    Text(138,y+5,365,35,district.name+"   /   "+item.name,17,district.id==map.region?Amber:Paper);
                    Text(506,y+5,163,35,m.count+" / "+m.required,16,Mint,Right);
                    int carried=0;
                    if(stock?.zone==zone && stock.bag!=null)
                        foreach(var a in stock.bag)
                            if(!a.Sealed && !a.brought && a.origin==m.region && a.key==m.goal)carried+=a.qty;
                    Text(138,y+40,530,30,"В рюкзаке из этого района   "+carried,15,carried>0?Mint:Hint);
                }
                if(row==0)Para(138,215,524,92,"Нет принятых контрактов. На базе открой «Контракты» и выбери район.",18,Hint);
                else Para(138,448,525,64,"Прогресс обновится после эвакуации. Выйти можно из любого района.",16,Hint);
                Fill(137,522,533,1,Rule);
                var driver=Job;
                if(driver!=null)Text(138,532,531,60,"Водитель   /   Эвакуируйся из района «"+driver.name+"».",17,Amber,Left,true);
                if(player.parcel)Text(138,596,526,38,"Посылка у тебя. Доставь её через выход.",16,Paper);
                if(map.AutoExit)Text(138,645,531,35,"Для эвакуации оставайся в зелёном круге.",16,Mint);
                return;
            }
            Text(136,139,446,42,"Цель вылазки",23,Paper);
            bool region=map.region>0;
            var route=Job;
            string title=region?(route==null?"Свободная вылазка":"Задание водителя"):FieldName;
            Text(137,212,523,42,title,22,Amber);
            string goal=region?(route==null?"Собери находки и вернись на базу.":route.id==map.region?
                "Эвакуируйся из этого района.":"Доберись до района «"+route.name+"» и эвакуируйся оттуда."):
                frame.complete?"Контракт выполнен.":map.goal=="sorting"?"Запусти линии в цехе.":
                map.goal=="relay"?"Закрой синие мишени на стойках в цехах.":"Выполни задачу в зоне патруля.";
            Para(138,277,525,83,goal,19);
            if(!region)PairText(138,363,521,"Прогресс",frame.count+" / "+map.required,Mint,18);
            else if(route!=null && route.id!=map.region)
                Text(138,363,521,40,"F у указателя — переход в соседний район",16,Hint);
            Fill(137,424,533,1,Rule);
            if(player.parcel)Text(138,443,526,42,"Посылка у тебя. Доставь её через выход.",17,Amber);
            if(map.AutoExit)Para(138,506,516,94,"Зелёный круг на карте — выход. Войди в него и оставайся внутри до конца отсчёта.",17,Hint);
        }
        void SharedAssignment()
        {
            var order=state.orders;var book=catalog.assignments;
            bool cleared=order.chapter>=book.Length;
            bool assigned=!cleared && order.step>=0;
            Text(136,139,446,42,"Общий заказ",23,Paper);
            if(!assigned)
            {
                Para(138,221,512,136,cleared?"Все заказы смены выполнены.":
                    "На базе открой «Задания» и возьми заказ «"+book[order.chapter].name+"» для всей смены.",19);
            }
            else
            {
                var job=book[order.chapter];
                Text(137,212,505,42,job.name,22,Amber);
                for(int i=0;i<job.steps.Length;i++)
                {
                    var s=job.steps[i];float y=285+i*95;
                    bool active=i==order.step,done=i<order.step;
                    Fill(137,y,533,1,Rule);
                    Text(138,y+9,369,75,s.label,18,done?Mint:active?Paper:Hint,Left,true);
                    Text(509,y+9,161,75,done?"Выполнено":active?order.done+" / "+s.target:"—",16,done?Mint:active?Amber:Hint,Right);
                }
                string note=order.step==job.steps.Length?"Заберите награду на базе":"Награда смене";
                Text(137,592,530,48,note+"   "+Rubles.Gain(job.reward),17,Mint);
            }
            if(state.duty is {serial:>0} request)
            {
                string text=request.paid?"КПП   /   Следующая заявка через "+host.Deadline(request):
                    $"КПП   /   {request.name} ×{request.qty}     Склад {request.have}     {host.Deadline(request)}";
                Text(137,642,553,36,text,16,request.paid?Hint:Amber);
            }
        }
        void FieldAssignments()
        {
            if(state.manual || state.orders==null || catalog.assignments==null || state.orders.chapter<0)ExpeditionGoal();
            else SharedAssignment();
            Text(763,139,519,42,"Личные поручения",23,Paper);
            Fill(716,146,1,538,Rule);
            int row=0;
            void TaskRow(string title,int done,int target)
            {
                float y=199+row++*69;
                Fill(763,y,525,1,Rule);
                Text(763,y+4,399,59,title,16,Paper,Left,true);
                Text(1166,y+4,122,59,done>=target?"Можно сдать":done+" / "+target,16,done>=target?Mint:Amber,Right);
            }
            if(state.factionJobs!=null)foreach(var task in state.factionJobs)
                if(task.active)TaskRow(string.IsNullOrEmpty(task.issuer)?task.label:task.issuer+"   /   "+task.label,task.done,task.target);
            if(state.contacts!=null && catalog.merchants!=null)for(int i=0;i<catalog.merchants.Length && i<state.contacts.Length;i++)
            {
                var shop=catalog.merchants[i];var c=state.contacts[i];
                if(!c.active || c.trust>=shop.jobs.Length)continue;
                var task=shop.jobs[c.trust];
                TaskRow(shop.name+"   /   "+task.label,c.done,task.target);
            }
            if(row==0)Para(763,221,520,112,state.manual?"Активных поручений нет. На базе выбери фракцию и открой вкладку «Поручение».":"Активных поручений нет. Возьми задание у торговца на базе.",18,Hint);
            Text(137,689,1149,62,map.region>0?"M   Закрыть":"Q   Этаж карты           M   Закрыть",16,Hint,Mid);
        }

        void FieldMap()
        {
            Sheet(98,33,1244,744,FieldName+"    /    № "+map.id);
            if(Tab(730,42,182,61,"Карта",!fieldOrders))fieldOrders=false;
            if(Tab(917,42,187,61,"Задания",fieldOrders))fieldOrders=true;
            if(fieldOrders){FieldAssignments();return;}
            MapPanel(map,122,124,805,630,true);
            Text(956,135,343,37,Location(player,map),24,Amber);
            Text(956,184,182,31,map.region>0?"Вылазка":"Задача    "+frame.count+" / "+map.required,18,Paper);
            Text(1138,184,156,31,RiskLabel,15,RiskTint,Right);
            int at=0;
            foreach(var m in frame.players)
            {
                var a=state.team.FirstOrDefault(t=>t.id==m.id);
                if(a==null)continue;
                float y=237+at++*40;
                if(Tab(951,y,346,39,(a.id==player.id?"Вы":a.name)+"    /    "+Location(m,map),follow==a.id,15))
                    follow=follow==a.id?0:a.id;
            }
            Fill(956,410,336,1,Rule);
            var op=map.outing;
            if(map.region>0)TransitList();
            else if(op?.panel?.name!=null)
            {
                Text(956,418,336,28,op.unlocked?"Запасной выход открыт":"Пульт запасного выхода",17,Mint);
                Text(956,448,336,28,op.unlocked?op.exit.name:"Ищи в выделенной области",16,Paper);
                if(op.lift?.name!=null)
                {
                    string cost=op.freeLift?"Открыт для смены":LiftPass?"Пропуск с собой":"Нужен разовый пропуск";
                    if(Tab(952,486,347,39,"Подъёмник    /    Подвал",level==-1,16)){level=-1;follow=0;}
                    Text(956,527,336,29,cost,15,op.freeLift || LiftPass?Mint:Amber);
                }
                if(!op.airService)
                {
                    Text(956,569,336,29,op.claimed?"Груз забрали":op.available?"Груз    "+Clock(op.seconds):"До груза    "+Clock(op.seconds),17,Amber);
                    if(!op.claimed)Text(956,598,336,27,op.available?"Зона поиска на карте":"Место появится на карте",16,Paper);
                }
            }
            if(BagButtons(map,true,952,650,347,45))
                Text(956,702,336,34,state.manual?"Забери сумку до конца этого рейда.":"Вынеси вещи через любой выход.",15,Mint);
            else if(map.AutoExit)Para(956,657,334,81,map.region>0?"Зелёный круг — эвакуация. Оставайся внутри до конца отсчёта. Для перехода в другой район нажми F у указателя.":"Зайди в зелёный круг и дождись эвакуации. Если выйдешь из круга, отсчёт прервётся.",15);
            else if(map.region>0)Para(956,667,334,65,"Подойди к указателю и нажми F. Рюкзак останется при тебе.",15);
            else Para(956,644,334,100,"Пунктиром отмечены зоны поиска. Оранжевые полосы показывают лестницы.",15);
        }
    }
}

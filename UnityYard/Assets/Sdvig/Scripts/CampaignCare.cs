using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        int chosenZone,patient,medicine04,trauma04,history04;
        Actor Patient=>patient==0 || frame?.players==null?null:Array.Find(frame.players,p=>p.id==patient);
        int[] CurrentZones=>Patient?.body?.zones??BodyNow?.zones;

        void BeginCare()
        {
            historyOpen04=false;
            history04=injury08=0;
            historyScroll04=Vector2.zero;
            medicine04=trauma04=0;
            patient=player?.prompt?.verb is "assist" or "stabilize" or "revive"?player.prompt.id:0;
            PickZone();
        }
        void PickZone()
        {
            int[] zones=CurrentZones;
            if(zones?.Length!=7)return;
            chosenZone=0;
            for(int i=0;i<7;i++)
            {
                if(zones[i]<zones[chosenZone])chosenZone=i;
                shownZones[i]=zones[i];
            }
            int bleeding=(Patient?.body??BodyNow)?.bleeding??0;
            if(bleeding>0)chosenZone=bleeding-1;
        }
        string ZoneText(int i,int mark,bool bleeding)
        {
            if(bleeding)return "Кровотечение";
            if(mark==0)return i>=3?"Нет функции":"Критическое";
            if(i>=5 && mark<55)return "Хромота";
            if(i>=3 && i<5 && mark<45)return "Хват ослаблен";
            if(mark>=96 && mark<100)return "Лёгкая травма";
            return ConditionName(mark);
        }
        int Supplies(string key)
        {
            int count=0;
            if(stock?.bag!=null)foreach(var item in stock.bag)if(!item.Sealed && item.key==key)count+=item.qty;
            if(stock?.carriers!=null)foreach(var carrier in stock.carriers)
                if(carrier.content04!=null)foreach(var item in carrier.content04)
                    if(!item.Sealed && item.key==key)count+=item.qty;
            return count;
        }
        // A server-selected supply may be in a pocket or have a redacted key.
        // Match both actor and action before using a report from another snapshot.
        Patient04 AidReport04(Work prompt)
        {
            var report=stock?.partner;
            return prompt!=null && report?.id==prompt.id && report.action==prompt.verb?report:null;
        }
        bool ServerAid04(Work prompt)=>Modern04 && prompt?.verb is "assist" or "stabilize" or "revive";
        void StartAid04(Work prompt)
        {
            if(!ServerAid04(prompt)){Action(false);return;}
            var report=AidReport04(prompt);
            if(report?.canHelp==true)Loot04("helpPartner",report.supplyId,report.id,code:report.action);
        }
        bool HudHasAid(Work prompt)=>ServerAid04(prompt)?AidReport04(prompt)?.canHelp==true:prompt.verb switch
        {
            "stabilize"=>Supplies("bandage")>0 || Supplies("aid")>0,
            "revive"=>Supplies("defib")>0 && Array.Find(frame.players,p=>p.id==prompt.id)?.body?.revived==false,
            _=>true
        };
        string HudAidTime(Work prompt)
        {
            if(ServerAid04(prompt))
            {
                var report=AidReport04(prompt);
                if(report==null)return "Уточняем доступность помощи…";
                if(!report.canHelp)return string.IsNullOrEmpty(report.reason)?"Помощь недоступна":report.reason;
                return "Первая помощь   ·   "+report.duration.ToString("0.00")+" с";
            }
            if(!HudHasAid(prompt))return prompt.verb=="revive"?"Нужен дефибриллятор.":"Нужен бинт или аптечка.";
            if(catalog.practice?.Length<3 || state.totals?.Length<3 || catalog.practice==null || state.totals==null)return "";
            int rank=PracticeRank(2);
            float seconds=(prompt.verb=="revive"?3.8f:1.55f)-.2f*rank;
            return "Первая помощь   ·   Навык "+rank+"   ·   "+seconds.ToString("0.00")+" с";
        }
        void CarePanel()
        {
            if(!HasBody || BodyNow.state!=0){Open(Window.None);return;}
            var visitor=Patient;
            var body=visitor?.body??BodyNow;
            int[] zones=CurrentZones;
            if(zones?.Length!=7 || patient!=0 && visitor==null){Open(Window.None);return;}
            string name=visitor==null?Name:Array.Find(state.team,a=>a.id==patient)?.name;
            // Only the field examination uses the HUD palette. The clinic keeps its own theme.
            bool field=InField;
            Color Paper=field?P.Text:Campaign.Paper,Hint=field?P.Secondary:Campaign.Hint,
                Amber=field?P.Accent:Campaign.Amber,Dark=field?P.Background:Campaign.Dark,
                Rule=field?P.Line:Campaign.Rule,PanelBg=field?P.Panel:Campaign.PanelBg,
                SelectBg=field?P.Line:Campaign.SelectBg,Over=field?P.Line:Campaign.Over,
                Salmon=field?Critical:Campaign.Salmon;
            void Text(float x,float y,float w,float h,string value,int size,Color color,TextAnchor align=Left)
                =>this.Text(x,y,w,h,value,size,field?P.Glyph(color):color,align);
            void Para(float x,float y,float w,float h,string value,int size)
                =>this.Para(x,y,w,h,value,size,field?P.Glyph(Hint):Hint);
            bool Press(float x,float y,float w,float h,string value,bool primary=false,bool available=true)
            {
                if(!field)return this.Press(x,y,w,h,value,primary,available);
                var rect=new Rect(x,y,w,h);
                bool hot=available && rect.Contains(mouse);
                Fill(x,y,w,h,primary && available?(hot?Paper:Amber):hot?Rule:PanelBg);
                Text(x+7,y,w-14,h,value,17,!available?Hint:primary?Dark:Paper,Mid);
                if(!available || !GUI.Button(rect,GUIContent.none,GUIStyle.none))return false;
                Sound("ui",.6f);
                return true;
            }
            if(field)
            {
                Fill(121,49,1198,712,Dark);
                Fill(121,49,1198,78,PanelBg);
                Text(151,51,954,71,"Состояние    /    "+name,30,Paper);
                if(Press(1150,68,142,40,"Закрыть    Esc")){Open(Window.None);return;}
            }
            else Sheet(121,49,1198,712,"Состояние    /    "+name);
            if(InField && Press(916,67,188,42,visitor==null?"Рюкзак    "+Bindings.Hint("pack"):"Моё состояние"))
            {
                if(visitor==null)Open(Window.Pack);
                else {patient=0;PickZone();}
                return;
            }
            if(visitor!=null)
            {
                var prompt=player.prompt;
                bool close=prompt?.id==patient && HudAid(prompt);
                string assessment=close?HudPrimary(prompt):"Подойдите к напарнику для оценки";
                Text(170,186,1050,50,assessment,24,Paper);
                var info=Modern04 && close?AidReport04(prompt):null;
                bool examined=info?.zones?.Length==7;
                if(info!=null)
                {
                    string summary=examined
                        ?info.known?"Осмотр завершён. Состояние зон указано ниже.":
                            Array.Exists(info.zones,z=>z>=0)?"Осмотр завершён. Оценка зон приблизительная.":"Навыка не хватило для оценки зон."
                        :"Для оценки отдельных зон проведите подробный осмотр.";
                    if(info.bleeding)summary="Заметно кровотечение. "+summary;
                    Para(170,261,980,110,summary,18);
                }
                if(close)Text(170,372,1040,52,HudAidTime(prompt),19,Hint);
                if(Modern04 && close)
                {
                    if(B04(682,475,270,56,"Быстрая оценка"))Loot04("assessment",other:patient);
                    if(B04(963,475,287,56,"Подробный осмотр"))Loot04("inspectPartner",other:patient);
                    if(examined)
                    {
                        string ZoneAssessment(int i)
                        {
                            int mark=info.zones[i];
                            string status=mark<0?"неизвестно":!info.known && mark==0?"тяжёлая травма":ConditionName(mark);
                            return BodyParts[i]+" — "+status;
                        }
                        Para(682,551,563,141,string.Join("    ",Array.ConvertAll(new[]{0,1,2,3,4,5,6},ZoneAssessment)),17);
                    }
                }
                if(Press(170,475,480,56,close?HudPrimary(prompt):"Помощь недоступна",true,
                    close && !Busy && HudHasAid(prompt)))
                {
                    StartAid04(prompt);
                    Open(Window.None);
                }
                if(Press(170,550,480,56,player.dragging!=0?"Отпустить":"Перенести",false,
                    close && !Busy && prompt.verb is "assist" or "stabilize"))
                {Command("drag",zone);Open(Window.None);}
                return;
            }
            int blood=body.bleeding;
            if(Modern04 && InField){CareItems04(zones,blood);return;}
            Fill(153,154,335,572,Dark);
            string general=player!=null?BodyStatus(body,player.health):state.me.fee>0?"Есть травмы":"В норме";
            Text(165,171,311,31,general,21,blood>0 || body.state>0?Salmon:Paper,Mid);
            Diagram(201,224,1.08f,zones);
            Text(510,158,330,43,"Зоны тела",20,Paper);
            for(int i=0;i<7;i++)
            {
                float y=215+70*i;
                var r=new Rect(509,y,339,65);
                Fill(r.x,y,r.width,r.height,i==chosenZone?SelectBg:r.Contains(mouse)?Over:PanelBg);
                if(i==chosenZone)Fill(509,y,4,65,Amber);
                Color tint=zones[i]==0?Paper:HealthTint(shownZones[i]);
                Fill(531,y+23,18,18,tint);
                if(zones[i]==0)
                {
                    Fill(533,y+25,14,14,Color.black);
                    Line(new Vector2(531,y+41),new Vector2(549,y+23),2,Paper);
                }
                Text(565,y,128,65,BodyParts[i],17,Paper);
                Text(681,y,149,65,ZoneText(i,zones[i],blood==i+1),15,blood==i+1?Salmon:tint,Right);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){chosenZone=i;medicine04=trauma04=0;Sound("ui",.4f);}
            }
            Fill(878,154,1,572,Rule);
            int k=chosenZone;
            if(!InField && stock?.treatmentHistory!=null)
            {
                if(historyOpen04){CareHistory08(k);return;}
                if(B04(1101,158,181,43,"История лечения"))historyOpen04=true;
            }
            Text(907,158,190,43,BodyParts[k],23,Paper);
            Text(907,215,375,34,ZoneText(k,zones[k],blood==k+1),19,blood==k+1?Salmon:HealthTint(shownZones[k]));
            string symptom=k>=5 && zones[k]<55?"Снижена скорость передвижения.":
                k>=3 && k<=4 && zones[k]<45?"Смена магазина занимает больше времени.":
                zones[k]==100?"Повреждений нет.":"Есть травма. Другие зоны восстанавливаются отдельно.";
            Para(907,264,369,82,blood==k+1?"Состояние постепенно ухудшается.":symptom,17);
            if(!InField)
            {
                Text(907,358,370,36,"Медпункт",20,Paper);
                Para(907,407,370,103,state.me.fee>0?"Первая помощь бесплатна. Оставшиеся травмы можно убрать сразу за деньги из кошелька.":"Дополнительное восстановление не требуется.",17);
                PairText(907,544,369,"В кошельке",Rubles.Format(state.me.wallet),Amber);
                bool pay=state.me.fee>0 && state.me.wallet>=state.me.fee && !ItemPending;
                if(Press(907,609,375,56,state.me.fee==0?"Травм нет":"Восстановить    "+Rubles.Format(state.me.fee),true,pay))
                    Exchange("clinic",0,fromBox:-1);
                if(state.me.fee>state.me.wallet)Text(907,679,371,32,"Недостаточно денег",16,Salmon);
                return;
            }

            Text(907,350,375,36,"В рюкзаке",19,Paper);
            void Supply(string key,int row,bool possible,string desc)
            {
                int count=Supplies(key);
                float y=399+87*row;
                if(Press(907,y,374,43,goods[key].name+"    ×"+count,possible && count>0,possible && count>0 && !Busy))
                {
                    Command("heal",zone,key,tile:k);
                    Open(Window.None);
                }
                Text(907,y+43,374,34,desc,15,Hint);
            }
            Supply("bandage",0,blood==k+1,"Останавливает кровотечение");
            Supply("splint",1,k>=3 && zones[k]<45,"Восстанавливает травмированную конечность");
            Supply("aid",2,(zones[k]<100 || blood==k+1) && (k<3 || zones[k]>0),"Помощь выбранной зоне");
            Text(907,671,375,45,body.revived?"Возврат уже использован":"Дефибриллятор    ×"+Supplies("defib")+"     /    Для напарника",15,body.revived?Salmon:Hint);
        }
    }
}

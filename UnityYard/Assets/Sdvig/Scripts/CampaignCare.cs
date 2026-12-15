using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        int chosenZone,patient;
        Actor Patient=>patient==0 || frame?.players==null?null:Array.Find(frame.players,p=>p.id==patient);
        int[] CurrentZones=>Patient?.body?.zones??BodyNow?.zones;

        void BeginCare()
        {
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
            return count;
        }
        void CarePanel()
        {
            if(!HasBody || BodyNow.state!=0){Open(Window.None);return;}
            var visitor=Patient;
            var body=visitor?.body??BodyNow;
            int[] zones=CurrentZones;
            if(zones?.Length!=7 || patient!=0 && visitor==null){Open(Window.None);return;}
            string name=visitor==null?Name:Array.Find(state.team,a=>a.id==patient)?.name;
            Sheet(121,49,1198,712,"Состояние    /    "+name);
            if(InField && Press(916,67,188,42,visitor==null?"Рюкзак    Tab":"Моё состояние"))
            {
                if(visitor==null)Open(Window.Pack);
                else {patient=0;PickZone();}
                return;
            }
            int blood=body.bleeding;
            Fill(153,154,335,572,Dark);
            string general=visitor!=null?
                BodyStatus(body,visitor.health):player!=null?BodyStatus(body,player.health):state.me.fee>0?"Есть травмы":"В норме";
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
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){chosenZone=i;Sound("ui",.4f);}
            }
            Fill(878,154,1,572,Rule);
            int k=chosenZone;
            Text(907,158,375,43,BodyParts[k],23,Paper);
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
            if(visitor!=null)
            {
                bool close=player.prompt?.id==patient && player.prompt.verb is "assist" or "stabilize" or "revive";
                bool ready=close && !Busy && (player.prompt.verb switch
                {
                    "revive"=>!body.revived && Supplies("defib")>0,
                    "stabilize"=>Supplies("bandage")>0 || Supplies("aid")>0,
                    _=>true
                });
                Para(907,355,374,130,body.state==3?"Напарник погиб.":body.state==0?"Напарник в сознании.":
                    body.state==2?"Для возвращения нужен дефибриллятор. Повторно вернуть одного и того же игрока в этой вылазке нельзя.":
                    blood>0?"Нужен бинт или аптечка. Если состояние стабилизируется, напарник очнётся сам.":"Напарник стабилен. Ты можешь ускорить пробуждение.",17);
                if(Press(907,536,374,53,close?player.prompt.label:"Помощь недоступна",true,ready))
                {Action(false);Open(Window.None);}
                if(Press(907,604,374,53,player.dragging!=0?"Отпустить":"Перенести",false,close && body.state==1))
                {Command("drag",zone);Open(Window.None);}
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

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
        Vector2 careScroll04,historyScroll04;
        int heldMedicine04;
        bool historyOpen04;
        int injury08;
        static readonly string[] filters08={"Все события","Выбранная зона","Травмы","Лечение","Восстановление","Кровотечение"};
        void CareHistory08(int area)
        {
            const float x=895,w=389;
            if(AtlasButton(x,155,w,42,"Вернуться к состоянию")){historyOpen04=false;return;}
            if(AtlasButton(x,205,w,42,injury08>0?"Травма №"+injury08+"    /    Сбросить":filters08[history04]+"    ›"))
            {
                history04=injury08>0?0:(history04+1)%filters08.Length;
                injury08=0;historyScroll04=Vector2.zero;
            }
            var log=(stock.treatmentHistory??Array.Empty<CareEntry04>()).Reverse().Where(t=>
                injury08>0?t.injury==injury08 || t.kind!="strike" && t.related?.Contains(injury08)==true:history04 switch
                {
                    1=>t.area==area,
                    2=>t.kind=="strike",
                    3=>t.kind is "treat" or "stabilize" or "assist" or "revive" || string.IsNullOrEmpty(t.kind) && t.item>0,
                    4=>t.kind is "restore" or "back" || t.after>t.before,
                    5=>t.bleeding || t.supply=="bandage",
                    _=>true
                }).ToArray();
            if(log.Length==0){T04(x,263,w,42,"Нет событий",17,P.Secondary);return;}
            historyScroll04=CampaignScroll05.Begin(new Rect(x,257,w,464),historyScroll04,new Rect(0,0,w,log.Length*108));
            for(int i=0;i<log.Length;i++)
            {
                var t=log[i];
                var clock=new ShiftCycle(t.minutes);
                string when=t.timed?"День "+(clock.Day+1)+"   "+clock.TimeLabel:"Время неизвестно";
                string kind=t.kind switch
                {
                    "strike"=>"Травма","stabilize"=>"Стабилизация","restore"=>"Восстановление",
                    "revive"=>"Реанимация","assist"=>"Помощь","back"=>"Возвращение",_=>"Лечение"
                };
                string zoneName=t.area>=0 && t.area<7?BodyParts[t.area]:"";
                float y=i*108;
                Fill(0,y,w,103,P.Panel);
                T04(9,y+2,239,31,when,15,P.Secondary);
                if(t.injury>0 && GUI.Button(new Rect(249,y+2,135,31),GUIContent.none,GUIStyle.none))
                {injury08=t.injury;historyScroll04=Vector2.zero;}
                if(t.injury>0)T04(249,y+2,135,31,"Травма №"+t.injury+" ›",14,P.Accent,Mid);
                T04(9,y+35,w-15,31,kind+"    "+zoneName+(t.bleeding?" • Кровотечение":""),15);
                string supply=t.item>0?"№"+t.item+"    "+(t.supply!=null && goods.TryGetValue(t.supply,out var f)?f.name:"Средство")+"    ":"";
                T04(9,y+67,w-15,31,supply+(t.before==t.after?"":t.before+" → "+t.after),15,P.Secondary);
            }
            CampaignScroll05.End(ref historyScroll04);
        }
        internal void CareItems04(int[] zones,int blood)
        {
            var e=Event.current;
            int k=chosenZone;
            bool bleeding=blood==k+1;
            if(!bleeding)trauma04=0;
            Treatment04 Plan(Find f)=>stock.treatments?.FirstOrDefault(t=>t.item==f.id && t.area==k);
            bool Fits(Find f)=>Plan(f) is Treatment04 plan && (trauma04==1?plan.stopsBleeding:zones[k]<100 && f.key!="bandage");
            var supplies=stock.bag.Concat((stock.carriers??Array.Empty<Find>()).SelectMany(f=>f.content04??Array.Empty<Find>()))
                .Where(f=>f.known && !f.Sealed && f.key is "bandage" or "aid" or "splint" or "defib").OrderByDescending(Fits).ToArray();
            T04(145,144,370,42,"МЕДИКАМЕНТЫ   /   "+supplies.Length,20);
            var view=new Rect(145,197,362,496);
            careScroll04=CampaignScroll05.Begin(view,careScroll04,new Rect(0,0,view.width,supplies.Length*70));
            var beforeMouse=mouse;mouse=e.mousePosition;
            for(int i=0;i<supplies.Length;i++)
            {
                var f=supplies[i];
                float y=i*70;
                var r=new Rect(0,y,view.width,65);
                var carrier=stock.carriers?.FirstOrDefault(c=>c.content04?.Any(a=>a.id==f.id)==true);
                Fill(0,y,view.width,65,medicine04==f.id?P.Line:P.Panel);
                if(Fits(f))Fill(0,y,4,65,P.Accent);
                T04(14,y+3,308,29,Name04(f)+"    №"+f.id+"    ×"+f.qty,17,Fits(f)?P.Text:P.Secondary);
                T04(14,y+32,308,28,(carrier==null?"Рюкзак":Name04(carrier))+"   ·   "+(Fits(f)?"Подходит":f.key=="defib"?"Для напарника":"Другая травма"),14,P.Secondary);
                if(view.Contains(beforeMouse) && r.Contains(mouse) && e.type==EventType.MouseDown && e.button==0)
                {heldMedicine04=medicine04=f.id;e.Use();}
            }
            CampaignScroll05.End(ref careScroll04);mouse=beforeMouse;
            if(supplies.Length==0)T04(145,211,355,50,"Средств нет",18,P.Secondary);
            T04(519,144,335,42,"СОСТОЯНИЕ",20,P.Text,Mid);
            var origin=new Vector2(561,199);
            const float size=1.14f;
            Diagram(origin.x,origin.y,size,zones);
            var bodyRect=new Rect(origin.x,origin.y,220*size,430*size);
            if(bodyRect.Contains(mouse) && (e.type==EventType.MouseDown || heldMedicine04!=0 && e.type==EventType.MouseUp))
            {
                int next=Enumerable.Range(0,7).OrderBy(i=>Vector2.SqrMagnitude(origin+ZoneCenters[i]*size-mouse)).First();
                chosenZone=next;trauma04=blood==next+1?1:0;medicine04=heldMedicine04;heldMedicine04=0;e.Use();
            }
            if(e.type==EventType.MouseUp)heldMedicine04=0;
            T04(520,693,335,38,blood>0?"Кровотечение":zones.Any(z=>z<100)?"Есть повреждения":BodyStatus(BodyNow,player.health),16,P.Secondary,Mid);
            if(historyOpen04){CareHistory08(k);return;}
            T04(868,144,416,42,BodyParts[k],23);
            if(B04(868,197,416,40,bleeding?"Кровотечение   ·   Срочно":"Кровотечения нет",trauma04==1,bleeding))trauma04=1;
            if(B04(868,243,416,40,ZoneText(k,zones[k],false),trauma04==0,zones[k]<100))trauma04=0;
            string symptom=trauma04==1?"Состояние ухудшается до остановки кровотечения.":zones[k]==0?"Функция утрачена.":
                k>=5 && zones[k]<55?"Снижена скорость ходьбы.":k>=3 && k<=4 && zones[k]<45?"Смена магазина замедлена.":
                zones[k]==100?"Повреждений нет.":"Требуется лечение зоны.";
            Para(868,299,416,72,symptom,17,P.Glyph(P.Text));
            var selected=supplies.FirstOrDefault(f=>f.id==medicine04);
            if(selected!=null && Fits(selected))
            {
                var preview=Plan(selected);
                float duration=preview.duration;
                int after=preview.after;
                T04(868,377,416,32,Name04(selected)+"   ×1    ·    Останется "+(selected.qty-1),17,P.Accent);
                T04(868,411,416,32,"После лечения   "+ZoneText(k,after,bleeding && !preview.stopsBleeding),16);
                T04(868,445,416,32,duration.ToString("0.0")+" с    ·    Можно идти, бег прервёт лечение",15,P.Secondary);
                if(B04(868,489,245,46,"Применить",true,!Busy))
                {Command("heal",zone,selected.key,rev:stock.rev,tile:k,item:selected.id);medicine04=0;}
                if(B04(1120,489,164,46,"Отмена"))medicine04=0;
            }
            else T04(868,391,416,54,selected!=null?"Средство не подходит":supplies.Any(Fits)?"Выберите средство слева":"Нет подходящего средства",17,P.Secondary);
            if(stock.treatmentHistory!=null && AtlasButton(868,563,416,39,"История лечения"))historyOpen04=true;
        }
    }
}

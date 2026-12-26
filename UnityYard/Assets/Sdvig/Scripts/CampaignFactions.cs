using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        bool confirmJournal;
        int confirmedTie,confirmedPaper;
        internal int merchant;
        int counter,selection;
        void SetMerchant(int index,int tab=0)
        {
            merchant=index;counter=tab;selection=0;confirmJournal=false;
        }
        void FactionDesk()
        {
            var office=state.factions;
            var seats=office.contacts;
            Text(52,174,202,37,"Фракции",21,Paper);
            Text(224,175,158,36,"Репутация",15,Hint,Right);
            for(int i=0;i<seats.Length;i++)
            {
                var s=seats[i];
                float y=225+i*92;
                if(DeskRow(new Rect(52,y,330,86),i==merchant))SetMerchant(i);
                bool ready=s.active && s.done==s.target;
                Color trust=s.score<0?Salmon:s.score>0?Mint:Hint;
                Text(71,y+6,204,33,s.title,20,Paper);
                Text(248,y+6,114,33,(s.score>0?"+":"")+s.score,19,trust,Right);
                Text(72,y+37,290,27,ready?"Поручение выполнено":s.name,15,ready?Mint:Hint);
                Fill(72,y+70,290,4,Rule);
                Fill(217+Mathf.Min(0,s.score)*1.45f,y+70,Mathf.Abs(s.score)*1.45f,4,trust);
                Fill(216,y+68,2,8,Paper);
            }
            if(Press(52,607,330,45,"Общий склад",false,true,16)){Open(Window.Pack);SelectShelf(false);}
            if(Press(52,663,330,45,merchant==3?"Медпункт    "+Bindings.Hint("care"):"Личный тайник",false,true,16))
            {
                if(merchant==3)Open(Window.Care);
                else{Open(Window.Pack);SelectShelf(true);}
            }
            var side=seats[merchant];
            if(Tab(407,167,162,48,"Купить",counter==0))SetMerchant(merchant,0);
            if(Tab(569,167,162,48,"Продать",counter==1))SetMerchant(merchant,1);
            if(Tab(731,167,190,48,"Поручение",counter==2))SetMerchant(merchant,2);
            if(merchant==0 || merchant==2)
            {
                if(Tab(921,167,176,48,"Журнал",counter==3))SetMerchant(merchant,3);
            }
            if(merchant==1 && office.airOrder is {ordered:>0} &&
                Tab(921,167,176,48,"Эйрдроп",counter==3))SetMerchant(merchant,3);
            Text(1124,170,260,45,Rubles.Format(state.me.wallet),21,Amber,Right);
            if(counter==2){FactionTask(side);return;}
            if(counter==3 && merchant==1){SupplyOrder(office.airOrder);return;}
            if(counter==3){Papers(side,office);return;}
            bool selling=counter==1;
            var lots=selling?side.bids:side.offers;
            bool none=lots==null || lots.Length==0;
            if(none)
            {
                Text(415,267,810,52,"Нет подходящих вещей в тайнике",23,Paper);
                Para(416,344,740,92,"Этого торговца интересуют находки из этих мест — "+side.interest.ToLowerInvariant()+". После эвакуации перенеси их из рюкзака в личный тайник.",18);
                if(Press(416,467,318,50,"Открыть тайник",true)){Open(Window.Pack);SelectShelf(true);}
                return;
            }
            selection=Mathf.Clamp(selection,0,lots.Length-1);
            int count=merchant==1 && !selling?5:6;
            int page=selection/count,pages=(lots.Length+count-1)/count;
            for(int j=0;j<count && j+page*count<lots.Length;j++)
            {
                int index=j+page*count;
                var lot=lots[index];var def=goods[lot.key];float y=232+j*66;
                if(DeskRow(new Rect(408,y,516,62),index==selection))selection=index;
                Icon(447,y+31,52,def);
                Text(488,y+4,261,29,(def.packWidth>0?"Рюкзак · ":"")+def.name+(lot.qty>1?"  ×"+lot.qty:""),17,!selling && !lot.open?Hint:Paper);
                Text(488,y+31,248,26,selling?(lot.extra>0?"Повышенный спрос":"Базовая цена"):
                    !lot.open?side.score<-60?"Торговля закрыта":lot.rank==0?"Недоступно":"Репутация "+lot.rank+"   /   Этап "+(lot.rank/20):
                    lot.left>0?"В наличии    "+lot.left:"Партия закончилась",14,selling && lot.extra>0?Mint:Hint);
                bool barter=!selling && lot.needs?.Length>0;
                Text(762,y,144,62,barter?"Обмен":(selling?"+":"")+Rubles.Format(lot.price),16,selling || barter?Mint:Amber,Right);
            }
            if(pages>1)
            {
                if(Press(408,653,69,49,"<",false,page>0))selection=(page-1)*count;
                bool delivery=!selling && lots[page*count].code?.StartsWith("delivery.")==true;
                int grade=goods[lots[page*count].key].grade;
                Text(482,653,361,49,delivery?"Поставка из рейда":merchant==1 && !selling && grade>0?"Класс защиты   "+grade:"Страница   "+(page+1)+" / "+pages,18,Hint,Mid);
                if(Press(853,653,71,49,">",false,page<pages-1))selection=(page+1)*count;
            }
            else Para(409,646,507,66,selling?"Надбавка действует на первые три единицы за поставку.":"Партия личная. Чтобы пополнить её, заверши принятый контракт.",16);
            FactionDeal(side,lots[selection],selling);
        }

        void FactionDeal(Side side,TradeLot lot,bool selling)
        {
            var def=goods[lot.key];
            Fill(946,232,441,478,PanelBg);
            Fill(965,252,108,106,Dark);
            Icon(1019,305,100,def);
            Text(1096,255,265,45,def.name,21,Paper);
            Text(1096,304,261,36,(def.packWidth>0?PackCells(def.packWidth)+" ячеек":def.w+" × "+def.h)+"   /   "+(def.grams>0?Mass(def.grams*lot.qty):"×"+lot.qty),16,Hint);
            PairText(967,383,393,"Отношение",side.level,side.score<0?Salmon:Mint);
            if(!selling && lot.needs?.Length>0)
            {
                Text(967,423,393,32,"Отдать с общего склада",16,Hint);
                bool enough=true;
                for(int i=0;i<lot.needs.Length;i++)
                {
                    var n=lot.needs[i];
                    int have=Units(n.key);
                    if(have<n.qty)enough=false;
                    PairText(967,460+36*i,393,goods[n.key].name,have+" / "+n.qty,have>=n.qty?Mint:Salmon,16);
                }
                Para(968,543,386,76,"На общий склад поступит "+def.name+" ×"+lot.qty+". Деньги не списываются.",16);
                string blocked=side.score<-60?"Торговля закрыта":!lot.open?"Нужна репутация "+lot.rank:
                    lot.left<=0?"Нет в наличии":!enough?"Не хватает вещей на складе":null;
                blocked=Access07("obtain")??blocked;
                if(Press(966,633,398,55,blocked??"Обменять",true,blocked==null && !ItemPending))
                    Exchange("obtain",lot.id,slot:merchant,code:lot.code,quantity:0,fromBox:-1);
                return;
            }
            PairText(967,425,393,selling?"Повышенный спрос":"Партия",selling?"Ещё "+side.demand+" шт.":
                lot.quality<100?"Состояние "+lot.quality+"%":lot.qty+" шт.",Hint);
            PairText(967,467,393,selling?"Надбавка":"Стоимость",selling?Rubles.Gain(lot.extra):Rubles.Format(lot.price),Amber);
            string reason=side.score<-60?"Торговля закрыта":selling?null:
                !lot.open?side.score<-20?"Недостаточно доверия":"Заверши поручения":
                lot.left<=0?"Нет в наличии":state.me.wallet<lot.price?"Недостаточно денег":null;
            string note=side.score<-60?"Открой «Поручение» и выполни задание. Торговля возобновится при репутации −60.":
                selling?side.interest+". Деньги поступят в кошелёк.":
                !lot.open?"Требуется репутация "+lot.rank+" и выполненных поручений "+(lot.rank/20)+".":
                lot.quality<100?"Подержанная вещь. Состояние снижено, предел восстановления ограничен.":
                def.key.StartsWith("ammo",StringComparison.Ordinal)?def.hint+" В тайник поступит "+lot.qty+" шт.":
                def.packWidth>0?PackDescription(def.packWidth):
                def.cut>0?"Класс "+def.grade+"   /   "+(def.cut==1?"Лёгкий, быстрее в пути":def.cut==2?"Средний, без штрафа":def.cut==3?"Тяжёлый, движение медленнее":def.cut==4?"Шлем":"Лёгкий шлем"):
                lot.key=="defib"?"Возврат напарника один раз за вылазку. Занимает четыре ячейки.":"Покупка сразу попадёт в твой личный тайник.";
            Para(968,522,386,88,note,16);
            reason=Access07(selling?"supply":"obtain")??reason;
            if(Press(966,633,398,55,reason??(selling?"Продать за ":"Купить за ")+Rubles.Format(lot.price),true,reason==null && !ItemPending))
                Exchange(selling?"supply":"obtain",lot.id,slot:merchant,code:lot.code,quantity:lot.price,fromBox:-1);
        }
        void SupplyOrder(AirOrder job)
        {
            Fill(408,232,979,478,PanelBg);
            Text(438,260,850,42,"Комендант    /    Снабжение с воздуха",23,Paper);
            Para(440,330,876,98,"Доставь посылку из эйрдропа на базу. Оставь в рюкзаке квадрат 2 × 2. Остальные припасы можешь забрать себе.",21,Paper);
            Text(440,429,910,38,"Шанс сброса в рейде     "+job.normal+"%     /     с заказом     "+job.ordered+"%",20,Amber);
            Para(440,473,886,72,"Заказ действует на всю смену до доставки. Если сброса не будет, можно попробовать в следующем рейде.",17);
            Text(440,548,904,40,Rubles.Gain(job.value)+"    за доставку при эвакуации",20,Mint);
            if(Press(440,615,386,57,job.accepted?"Заказ принят":"Взять заказ",true,!job.accepted && !ItemPending))
                Exchange("airOrder",0,other:job.serial,slot:1,fromBox:-1);
        }
        void FactionTask(Side side)
        {
            Fill(408,232,979,478,PanelBg);
            Text(438,260,483,42,side.title+"    /    "+(side.stage<5?"Поручение "+(side.stage+1):"Контракт доверия"),23,Paper);
            Para(440,324,462,103,side.label,20,Paper);
            if(side.active)
            {
                Meter(440,449,305,side.done,side.target,Mint);
                Text(750,427,146,45,side.done+" из "+side.target,20,Paper,Right);
            }
            Text(440,486,464,44,Rubles.Gain(side.reward)+"    /    Репутация "+side.score+" → "+Mathf.Min(100,side.score+20),19,Mint);
            Para(440,540,448,60,side.score<-60?"Торговля откроется при репутации −60. Поручения доступны уже сейчас.":"Награду и репутацию получишь только ты.",16);
            bool ready=side.active && side.done>=side.target;
            string label=!side.active?"Взять поручение":ready?"Получить награду":"Поручение в работе";
            if(Press(440,615,386,57,label,true,(ready || !side.active) && !ItemPending))
                Exchange(ready?"collect":"join",0,other:side.stage,slot:merchant,fromBox:-1);
            if(side.ties?.Length!=4)return;
            Fill(924,267,1,405,Rule);
            Text(954,260,393,42,"Отношения между фракциями",20,Paper);
            Text(954,310,394,32,side.name,17,Hint);
            int row=0;
            for(int i=0;i<4;i++)
            {
                if(i==merchant)continue;
                int score=side.ties[i];
                PairText(954,364+row++*44,394,state.factions.contacts[i].name,(score>0?"+":"")+score,
                    score<0?Salmon:score>0?Mint:Hint,16);
            }
            Para(954,510,388,154,"Контракты, проекты и поставки улучшают отношения. Чем они лучше, тем дешевле новые поставки между этими фракциями. Цены уже доставленных партий сохраняются.",16);
        }
        void Papers(Side side,Relations office)
        {
            Fill(408,232,979,478,PanelBg);
            Icon(488,324,105,goods["plant_notebook"]);
            Text(569,270,754,58,"Журнал обходов",25,Paper);
            Text(570,329,734,32,"За записи спорят Дирекция и Вольные",18,Hint);
            var rival=office.contacts[2-merchant];
            bool preview=side.ties?.Length==4 && side.paperReward>0;
            int tie=preview?side.ties[2-merchant]:0;
            if(confirmedTie!=tie || confirmedPaper!=office.papers)confirmJournal=false;
            PairText(442,390,588,side.name,side.score+" → "+(preview?side.score+side.paperGain:Mathf.Min(100,side.score+25)),Mint,19);
            PairText(442,436,588,rival.name,rival.score+" → "+(preview?rival.score-side.paperLoss:Mathf.Max(-100,rival.score-15)),Salmon,19);
            if(preview)PairText(442,482,588,"Отношения между фракциями",tie+" → "+(tie+side.paperChange),Salmon,19);
            PairText(442,528,588,"В кошелёк",Rubles.Gain(preview?side.paperReward:88000),Amber,19);
            if(Press(443,612,394,55,confirmJournal?"Подтвердить передачу":"Передать  /  "+side.title,true,office.papers>0 && !ItemPending))
            {
                if(confirmJournal){Exchange("papers",office.papers,other:side.stage,slot:merchant,fromBox:-1);confirmJournal=false;}
                else {confirmJournal=true;confirmedTie=tie;confirmedPaper=office.papers;}
            }
            Para(868,613,468,72,office.papers==0?"Ищи журнал в диспетчерской. Нужен экземпляр в тайнике. Приём возобновляется после контракта.":
                "Журнал уйдёт из тайника. Новые поставки между сторонами могут подорожать. Репутация напарников сохранится.",16);
        }
    }
}

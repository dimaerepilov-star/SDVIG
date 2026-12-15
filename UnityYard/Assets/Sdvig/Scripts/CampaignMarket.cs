using System;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        bool Barter(Offer o)=>o.needs!=null && o.needs.Length>0;
        int Price(Offer o)=>Barter(o)?0:o.price-(Project("shelves")?Rubles.ShelfDiscount:0);

        void TradeDesk()
        {
            if(state.manual || catalog.offers==null || catalog.offers.Length==0)return;
            var batch=Array.Find(catalog.offers,o=>o.code==buying)??catalog.offers[0];
            int shop=batch.trader;
            Text(52,176,213,34,"Торговцы",21,Paper);
            Text(249,178,132,31,"Репутация",15,Hint,Right);
            for(int i=0;i<catalog.merchants.Length;i++)
            {
                var m=catalog.merchants[i];var c=state.contacts[i];
                float y=221+77*i;
                if(DeskRow(new Rect(52,y,330,73),shop==i))
                {
                    batch=Array.Find(catalog.offers,o=>o.trader==i);
                    buying=batch.code;
                }
                bool report=c.active && c.done==m.jobs[c.trust].target;
                Text(73,y+7,230,31,m.name,19,Paper);
                Text(73,y+36,212,27,m.role,15,shop==i?Amber:Hint);
                Text(250,y+8,110,27,report?"Сдать":c.trust+" / "+m.jobs.Length,15,report?Mint:Hint,Right);
                for(int j=0;j<m.jobs.Length;j++)
                    Fill(292+36*j,y+47,32,5,j<c.trust?Mint:Rule);
            }
            shop=batch.trader;
            Errand(shop);
            Text(405,176,253,34,"Твои партии",21,Paper);
            Text(671,177,82,32,"Остаток",15,Hint,Right);
            Text(762,177,130,32,"Условия",15,Hint,Right);
            int k=0;
            for(int i=0;i<catalog.offers.Length;i++)
            {
                var lot=catalog.offers[i];
                if(lot.trader!=shop)continue;
                var kind=goods[lot.key];int left=state.suppliesLeft[i];
                float y=221+k++*61;
                bool locked=state.contacts[shop].trust<lot.trust;
                if(DeskRow(new Rect(405,y,505,57),lot.code==batch.code))
                {buying=lot.code;batch=lot;}
                Icon(439,y+29,46,kind);
                Text(475,y,198,57,kind.name+(lot.qty>1?" ×"+lot.qty:""),17,locked?Hint:Paper);
                Text(675,y,78,57,left+" / "+lot.limit,16,left==0?Salmon:Hint,Right);
                string condition=locked?"Репутация "+lot.trust:Barter(lot)?"Бартер":Rubles.Format(Price(lot));
                Text(763,y,129,57,condition,16,locked?Hint:Barter(lot)?Mint:Amber,Right);
            }
            Fill(407,662,501,1,Rule);
            Para(407,676,501,55,"Запас у каждого свой. Он пополнится, когда смена выполнит принятый тобой контракт.",16);
            Deal(batch,state.suppliesLeft[Array.IndexOf(catalog.offers,batch)]);
        }

        void Errand(int shop)
        {
            var m=catalog.merchants[shop];var c=state.contacts[shop];
            Fill(52,468,330,248,PanelBg);
            Text(73,482,228,35,"Личное поручение",18,Paper);
            if(c.trust>=m.jobs.Length)
            {
                Text(73,529,286,34,"Все поручения сданы",18,Mint);
                Para(73,576,286,92,"Открыты все предложения. Пополняй запас, выполняя контракты.",16);
                return;
            }
            var job=m.jobs[c.trust];
            bool ready=c.active && c.done==job.target;
            Text(293,482,67,35,c.done+" / "+job.target,16,ready?Mint:Hint,Right);
            Meter(73,526,287,c.done,job.target,ready?Mint:Amber,5);
            Para(73,545,287,55,job.label,16,Paper);
            var unlock=Array.Find(catalog.offers,o=>o.trader==shop && o.trust==c.trust+1);
            if(unlock!=null)Text(73,601,287,29,"Откроется   /   "+goods[unlock.key].name,15,Amber);
            if(Press(73,648,287,48,ready?"Сдать поручение":c.active?"В работе":"Взять поручение",ready,!c.active || ready,16))
                Command("errand",shop,c.active?"complete":"accept",c.trust);
        }

        void Deal(Offer lot,int left)
        {
            var product=goods[lot.key];
            var contact=state.contacts[lot.trader];
            bool swap=Barter(lot);
            int price=Price(lot);
            bool enough=swap?lot.needs.All(n=>Units(n.key)>=n.qty):state.me.wallet>=price;
            Fill(932,178,457,538,PanelBg);
            Icon(1010,255,116,product);
            Text(1080,204,283,45,product.name+"  ×"+lot.qty,23,Paper);
            Text(1081,251,280,29,swap?"На общем складе   "+Units(lot.key):"В тайнике   "+stock.personal.Where(i=>i.key==lot.key).Sum(i=>i.qty),16,Hint);
            string hint=lot.key=="pass" && Project("lift")?"Привод установлен. Подъёмник доступен всей смене без пропуска.":Source(lot.key);
            Para(956,320,409,65,hint,16,Paper);
            Fill(956,391,409,1,Rule);
            if(swap)
            {
                Text(956,400,409,26,"Отдать со склада",15,Hint);
                for(int i=0;i<lot.needs.Length;i++)
                {
                    var n=lot.needs[i];int have=Units(n.key);
                    Icon(974,447+34*i,33,goods[n.key]);
                    PairText(1003,434+34*i,361,goods[n.key].name,have+" / "+n.qty,have>=n.qty?Mint:Salmon,16);
                }
            }
            else
            {
                PairText(956,411,408,"Личный кошелёк",Rubles.Format(state.me.wallet),enough?Amber:Salmon);
                PairText(956,453,408,"Стеллаж снабжения",Project("shelves")?"−"+Rubles.Format(Rubles.ShelfDiscount):"Без скидки",Project("shelves")?Mint:Hint);
            }
            string reason=lot.trust>contact.trust?"Нужна репутация "+lot.trust:left<=0?"Запас исчерпан":
                !enough?(swap?"Не хватает вещей на складе":"Не хватает денег"):null;
            bool available=reason==null && !ItemPending;
            string action=swap?"Обменять   ×"+lot.qty:"В тайник   ×"+lot.qty+"     /     "+Rubles.Format(price);
            if(reason!=null)
            {
                Fill(956,512,408,55,Ink);
                Text(970,512,380,55,reason,17,lot.trust>contact.trust?Amber:Hint,Mid);
            }
            else if(Press(956,512,408,55,action,true,available,18))
            {recycle=0;Exchange("buy",0,code:lot.code);}
            var pile=(swap?stock.items:stock.personal).FirstOrDefault(x=>x.key==lot.key);
            string sale=pile==null?"Нечего продать":recycle==pile.id?"Подтвердить продажу ×"+pile.qty+"   /   +"+Rubles.Format(Value(product,pile.qty)):
                "Продать   ×"+pile.qty+"     /     +"+Rubles.Format(Value(product,pile.qty));
            if(Press(956,578,408,48,sale,false,pile!=null && !ItemPending,16))
            {
                if(recycle==pile.id)Exchange("recycle",pile.id,quantity:pile.qty,fromBox:swap?0:-1);
                else recycle=pile.id;
            }
            if(Press(956,643,408,45,swap?"Открыть общий склад":"Открыть личный тайник",false,true,16))
            {Open(Window.Pack);SelectShelf(!swap);}
        }
    }
}

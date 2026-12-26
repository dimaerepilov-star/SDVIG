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

        internal enum Depot { Overview, Craft, Projects, Trade, Orders }
        internal Depot depot;
        int batchQty=1;
        float batchDue;
        bool BatchPaused08=>state.full08?.paused==true;
        float BatchLeft08=>Mathf.Max(0,BatchPaused08?state.making.left:batchDue-Time.unscaledTime);
        string making="pouch",building="lights",buying="bolts";

        bool HasOrder=>!string.IsNullOrEmpty(state?.orderList?.key);
        int Wanted(string key)=>HasOrder?state.orderList.needs?.FirstOrDefault(n=>n.key==key)?.qty??0:0;
        int Carrying(string key)
        {
            int amount=0;
            if(stock?.bag!=null)foreach(var a in stock.bag)if(!a.Sealed && a.key==key)amount+=a.qty;
            return amount;
        }
        void ShoppingHud()
        {
            if(player.down>0 || stock==null)return;
            if(!HasOrder){OrderHud(157);return;}
            var order=state.orderList;
            var parts=order.needs??Array.Empty<Ingredient>();
            int rows=parts.Length+(order.missingCost>0?1:0);
            float h=61+Mathf.Max(1,rows)*34;
            Fill(23,157,351,h,Glass);
            Text(42,163,311,39,"Смене   /   "+order.name,17,Amber);
            Fill(43,202,310,1,Rule);
            int i=0;
            foreach(var need in parts)
            {
                float y=207+i++*34;
                int have=Carrying(need.key);
                bool enough=have>=need.qty;
                Icon(58,y+16,33,goods[need.key]);
                Text(85,y,184,32,goods[need.key].name,15,enough?Mint:Paper);
                Text(269,y,83,32,have+" / "+need.qty,15,enough?Mint:Hint,Right);
            }
            if(order.missingCost>0)
            {
                Text(43,208+34*i,224,31,"Не хватает в кассе",15,Hint);
                Text(218,208+34*i,134,31,Rubles.Format(order.missingCost),15,Amber,Right);
            }
            if(rows==0)Text(43,208,302,31,"Всё на складе",16,Mint);
            OrderHud(167+h);
        }
        bool Project(string key)=>state.projects!=null && Array.IndexOf(state.projects,key)>=0;
        int Units(string key)
        {
            if(stock?.items==null || stock.zone!=0)return 0;
            int units=0;
            foreach(var item in stock.items)if(item.key==key)units+=item.qty;
            return units;
        }
        static int Value(StockKind type,int count)=>Rubles.Sale(type.key,type.value,count);
        string Source(string key)=>key switch
        {
            "powerCell"=>state.manual?"Проверь ящики в диспетчерской и технических помещениях.":"Ищи справа от входа на участок или в ящике диспетчера. Нужен для заявки КПП.",
            "airFilter"=>state.manual?"Ищи фильтр в контейнерах у компрессоров.":"Ищи справа от входа на участок или в ящике механика. Нужен для заявки КПП.",
            "seal"=>state.manual?"Ищи уплотнения в складских ящиках.":"Ищи справа от входа на участок или в ящиках со склада. Дежурный принимает по два.",
            "pass"=>"Возьми пропуск в рюкзак. Он откроет грузовой подъёмник в подвале на одну поездку.",
            "aid"=>"Дополнительная аптечка для вылазки. Положи её в рюкзак на экране подготовки.",
            "cloth"=>"Ищи в шкафу смены в диспетчерской и в ящиках со склада.",
            "tape"=>"Ищи в ящиках мастерской и у сортировочных линий.",
            "bolts"=>state.manual?"Ищи в мастерской и депо.":"Ищи у входа на участок, в мастерской и в шкафу депо.",
            "nails"=>state.manual?"Ищи в мастерской и транспортных ящиках.":"Ищи в мастерской, транспортных ящиках и у входа на участок.",
            "wire"=>"Ищи в технических шкафах, у компрессоров и в тоннеле.",
            "lamp"=>"Ищи в технических шкафах, диспетчерской и насосной.",
            "fuse"=>"Ищи в технических шкафах и ящиках у компрессоров.",
            "vest"=>"Возьми бронежилет с общего склада перед выходом на участок.",
            "fasteners"=>"Нужен для стеллажа, медпункта и привода подъёмника.",
            "lampUnit"=>"Пригодится для освещения участка. Покупка не засчитывается как изготовление.",
            "pouch"=>"В гермочехле одну находку можно сохранить даже при аварийном возврате.",
            _=>""
        };
        void OpenSupply(Depot tab,string key=null)
        {
            if(page!=Page.Base || window!=Window.None)Go(Page.Base);
            depot=tab;recycle=0;
            tab07=tab switch {Depot.Trade=>"trade",Depot.Craft=>"make",Depot.Projects=>"projects",_=>"overview"};
            if(tab==Depot.Trade && state.early?.projects==null)SetMerchant(0);
            if(key==null)return;
            if(tab==Depot.Trade && !state.manual)buying=key;
            else if(tab==Depot.Craft)making=key;
            else if(tab==Depot.Projects)building=key;
        }
        void FindShelf(string key)
        {
            Open(Window.Pack);
            SelectShelf(false);
            int i=Array.FindIndex(stock.items,t=>t.key==key);
            if(i<0)return;
            stashPage=i/BatchSize;ChooseFind(stock.items[i].id);
        }
        bool DeskRow(Rect rect,bool selected)
        {
            bool over=rect.Contains(mouse);
            Fill(rect.x,rect.y,rect.width,rect.height,selected?SelectBg:over?Over:PanelBg);
            if(selected)Fill(rect.x,rect.y,4,rect.height,Amber);
            if(!GUI.Button(rect,GUIContent.none,GUIStyle.none))return false;
            Sound("ui",.5f);recycle=0;return true;
        }
        string RecipeImage(Recipe recipe)=>recipe.key switch
        {
            "lights"=>"lampUnit","clinic"=>"aid","shelves"=>"fasteners","lift"=>"bearing",_=>recipe.key
        };
        bool Ready(Recipe r)=>state.balance>=r.cost && r.needs.All(i=>Units(i.key)>=i.qty);

        void MakeDesk()
        {
            bool projects=depot==Depot.Projects;
            string selected=projects?building:making;
            Text(52,177,500,40,projects?"Проекты смены":"Изготовить на базе",23,Paper);
            int row=0;
            foreach(var r in catalog.recipes)
            {
                if(r.project!=projects)continue;
                float y=231+(projects?92:123)*row++;
                float mid=projects?43:57;
                bool chosen=r.key==selected;
                if(DeskRow(new Rect(52,y,467,projects?86:114),chosen))
                {
                    if(projects)building=r.key;else{making=r.key;batchQty=1;}
                }
                Icon(112,y+mid,projects?76:91,goods[RecipeImage(r)]);
                Text(177,y+mid-42,322,37,r.name,21,chosen?Amber:Paper);
                bool done=Project(r.key),ok=Ready(r);
                bool active=!projects && state.making?.key==r.key;
                string status=active?"В работе  × "+state.making.qty:done?"Действует":ok?projects?"Можно улучшить":"Можно изготовить":"Нужны ресурсы";
                Text(178,y+mid+3,188,30,status,15,ok||done?Mint:Hint);
                if(!projects)Text(353,y+60,144,30,"Склад    "+Units(r.key),15,Paper,Right);
                else if(!done)Text(360,y+mid+3,137,30,Rubles.Format(r.cost),16,Amber,Right);
            }
            var spec=Array.Find(catalog.recipes,r=>r.key==selected);
            int max=projects?1:Mathf.Min(30,spec.needs.Min(p=>Units(p.key)/p.qty));
            bool reserved=!projects && state.making?.key==spec.key;
            int quantity=reserved?state.making.qty:projects?1:Mathf.Clamp(batchQty,1,Mathf.Max(1,max));
            bool built=Project(selected);
            bool tracking=HasOrder && state.orderList.key==selected;
            string label=tracking?"Снять заявку":HasOrder?"Сменить заявку":"Запросить для вылазки";
            if(!built && Press(52,607,467,48,label,false,!ItemPending,16))Exchange("track",0,code:selected);
            Text(54,663,466,30,HasOrder?"Заявка смены    /    "+state.orderList.name:
                "Список нужных вещей увидят все игроки в секторе.",15,HasOrder?Amber:Hint);
            Fill(548,184,842,503,PanelBg);
            Icon(630,263,118,goods[RecipeImage(spec)]);
            Text(713,202,449,47,spec.name,26,Paper);
            string price=projects?built?"Построено":Rubles.Format(spec.cost):"Оценка    "+Rubles.Format(goods[spec.key].value);
            Text(1148,207,211,38,price,17,built?Mint:Amber,Right);
            Para(714,251,624,projects?78:50,spec.effect,projects?17:15,Hint);
            if(reserved)
                Text(714,299,640,36,"В производстве    × "+quantity,18,Amber);
            else if(!projects)
            {
                if(Press(714,299,45,36,"−",false,quantity>1))batchQty=quantity-1;
                Text(761,299,75,36,"× "+quantity,18,Paper,Mid);
                if(Press(838,299,45,36,"+",false,quantity<max))batchQty=quantity+1;
                if(Press(893,299,90,36,"Макс.",false,max>quantity,15))batchQty=max;
                Text(994,299,360,36,"Вся партия за "+spec.seconds+" с",16,Amber,Right);
            }
            Fill(578,342,782,1,Rule);
            Text(580,352,348,34,reserved?"Списано на партию":built?"Израсходовано":"Со склада смены",16,Hint);
            Text(1048,352,305,34,built||reserved?"Количество":"Есть  /  нужно",16,Hint,Right);
            row=0;
            foreach(var part in spec.needs)
            {
                float y=388+63*row++;
                int have=Units(part.key);
                bool missing=!reserved && !built && have<part.qty*quantity;
                Icon(610,y+30,52,goods[part.key]);
                Text(656,y,273,58,goods[part.key].name,18,Paper);
                if(missing)
                {
                    bool product=catalog.recipes.Any(r=>!r.project && r.key==part.key);
                    bool rare=part.key=="bearing" || part.key=="relayUnit";
                    if(rare)Text(929,y,226,58,part.key=="bearing"?"Подвал · ящик":"Крыша · ящик",16,Amber,Right);
                    else if(Press(952,y+9,203,40,product?"К производству":"К торговцу",false,true,15))
                        OpenSupply(product?Depot.Craft:Depot.Trade,part.key);
                }
                Text(1171,y,181,58,built||reserved?"× "+(part.qty*quantity):have+"  /  "+(part.qty*quantity),19,missing?Salmon:built||reserved?Paper:Mint,Right);
            }
            Fill(578,582,782,1,Rule);
            if(!projects && state.making is {qty:>0} running)
            {
                var job=Array.Find(catalog.recipes,r=>r.key==running.key);
                float left=BatchLeft08;
                Text(580,598,620,43,(BatchPaused08?"Пауза  /  нет питания":"В работе")+"    /    "+job.name+"  × "+running.qty,19,Paper);
                Text(1189,598,168,43,Mathf.CeilToInt(left)+" с",18,Amber,Right);
                Meter(581,651,774,job.seconds-left,job.seconds,Mint,7);
                return;
            }
            bool ready=!built && Ready(spec);
            if(!projects && Units(spec.key)>0)
            {
                if(Press(581,605,275,54,"Найти на складе"))FindShelf(spec.key);
            }
            else Text(580,605,329,54,built?"Действует для всей смены":!ready && state.balance<spec.cost?
                "Не хватает "+Rubles.Format(spec.cost-state.balance):ready?"Всё в наличии":"Не хватает деталей",17,ready||built?Mint:Hint);
            string make=built?"Проект завершён":projects?"Улучшить за "+Rubles.Format(spec.cost):"Изготовить  × "+quantity;
            string access=Access07("make");
            if(Press(949,604,409,55,access??make,true,access==null && ready&&!ItemPending,19)){Exchange("make",0,code:spec.key,quantity:quantity);batchQty=1;}
        }

    }
}

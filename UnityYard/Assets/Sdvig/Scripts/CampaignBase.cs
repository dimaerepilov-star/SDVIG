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

        void Go(Page next)
        {
            if(page!=next)
            {
                windowOffset=Vector2.zero;
                CloseWorkshop();
                page=next;
                level=0;
                if(page==Page.Rack || page==Page.Bag)ShowTable();
            }
            Open(Window.None);
        }
        void BaseInput()
        {
            if(page==Page.Rack || page==Page.Bag)WorkshopInput();
            else if(!state.manual && page==Page.Board && host.KeyDown(KeyCode.Q))NextLevel();
            if(host.KeyDown(KeyCode.G))Command("home");
            if(host.KeyDown(KeyCode.J))Go(Page.Garage);
        }
        void Navigation()
        {
            if(page==Page.Base && state.manual && state.early?.projects!=null && tab07 is not ("factions" or "facilities"))
            {Navigation07();return;}
            Fill(-left,-top,1440+left*2,76+top,Dark);
            for(int i=0;i<3;i++)Line(new Vector2(28+i*13,50),new Vector2(45+i*13,25),6,Amber);
            Text(84,0,150,74,"СДВИГ",27,Paper);
            void Nav(float x,float w,string title,Page target)
            { if(Tab(x,0,w,76,title,page==target))Go(target); }
            if(state.manual)
            {
                Nav(217,183,"Контракты",Page.Board);
                Nav(400,206,"Мастерская",Page.Rack);
                Nav(606,192,"Развитие  "+state.me.progress.points,Page.Skills);
                Nav(798,137,"База  "+state.baseLevel,Page.Base);
            }
            else
            {
                Nav(217,153,"Контракты",Page.Board);
                Nav(370,156,"Мастерская",Page.Rack);
                Nav(526,130,"Рюкзак",Page.Bag);
                Nav(656,160,"Развитие  "+state.me.progress.points,Page.Skills);
                Nav(816,119,"База  "+state.baseLevel,Page.Base);
            }
            if(Tab(935,0,85,76,"Склад",window==Window.Pack,16))Open(Window.Pack);
            if(Tab(1020,0,100,76,"Полигон",false,16))Command("range");
            if(Press(1129,16,48,43,KeyLabel(KeyCode.F1)))Open(Window.Help);
            if(Press(1190,16,220,43,Name))Open(Window.Profile);
            Fill(-left,746,1440+2*left,64+top,Dark);
            if(Press(28,757,181,42,Bindings.Hint("home")+"    В хаб"))Command("home");
            if(Press(221,757,137,42,Bindings.Hint("garage")+"    Гараж",page==Page.Garage,true,16))Go(Page.Garage);
            for(int i=0;i<state.team.Length;i++)
            {
                var person=state.team[i];float x=371+i*198;
                Fill(x,775,8,8,person.zone>0?Amber:Mint);
                Text(x+16,749,176,29,person.name,15,Paper);
                Text(x+16,775,177,23,PlaceName(person.zone),13,Hint);
            }
            Text(1159,749,250,27,"Кошелёк   "+Rubles.Format(state.me.wallet),16,Amber,Right);
            Text(1159,775,250,25,"Касса   "+Rubles.Format(state.balance),14,Hint,Right);
        }

        void DistrictBoard()
        {
            Text(33,96,523,54,"Контракты районов",31,Paper);
            if(Press(1002,102,190,43,"Фракции",false,true,16))OpenSupply(Depot.Trade);
            if(Press(1204,102,204,43,"Подготовка    "+Bindings.Hint("pack"),false,true,16))Open(Window.Pack);
            Text(35,151,1364,36,"Найди вещи в указанном районе и эвакуируйся через любой выход. Можно перейти в другой район. Находки останутся у тебя.",17,Hint);
            int column=0;
            foreach(var m in state.missions)
            {
                var route=MissionRoute(m);
                if(route==null || !goods.TryGetValue(m.goal,out var item))continue;
                float x=32+464*column++;
                bool accepted=Accepted(m.id);
                Fill(x,205,448,453,PanelBg);
                Fill(x,205,448,4,accepted?Mint:Rule);
                Text(x+22,223,269,46,route.name,24,Paper);
                Text(x+289,223,136,46,route.open?"Путь открыт":"Пешком",16,route.open?Mint:Hint,Right);
                Fill(x+22,284,84,84,Dark);
                Icon(x+64,326,76,item);
                Text(x+125,282,301,40,item.name,21,Paper);
                PairText(x+125,320,298,"Доставлено",m.count+" / "+m.required,Amber,16);
                Meter(x+126,361,297,m.count,m.required,Mint,5);
                PairText(x+23,388,401,"Награда на всех",Rubles.Format(m.reward),Amber,18);
                PairText(x+23,429,401,"Приняли",m.members.ToString(),Paper,17);
                Fill(x+23,478,401,1,Rule);
                if(state.settlementBriefing is {job:>0} brief && brief.job==m.id)
                {
                    Text(x+23,484,401,27,brief.title,17,Amber);
                    Para(x+23,514,401,69,brief.text,15,Paper);
                }
                else
                {
                    string team=TeamIn(route);
                    Text(x+23,487,401,30,"В районе",15,Hint);
                    if(m.participated)Text(x+137,487,287,30,"Твой вклад учтён",15,Mint,Right);
                    Text(x+23,518,401,54,team.Length==0?"Никого":team,16,team.Length==0?Hint:Paper,Left,true);
                }
                if(Press(x+22,589,189,48,accepted?"Принят":"Принять",!accepted,!accepted,17))
                {
                    Select(m.id);
                    Command("accept",m.id);
                }
                if(Press(x+222,589,203,48,"В гараж",accepted,true,17))
                {
                    Select(m.id);
                    routePick=m.region;
                    Go(Page.Garage);
                }
            }
            if(state.me.districtRewards?.FirstOrDefault(r=>r.options?.Length>0) is {} reward)
            {
                Text(35,671,409,53,"Личная награда за контракт №"+reward.id,18,Amber);
                int i=0;
                foreach(var choice in reward.options)
                    if(goods.TryGetValue(choice.key,out var def) &&
                        Press(451+230*i++,675,216,51,def.name+" ×"+choice.qty,true,true,16))
                        Command("claimDistrictReward",reward.id,choice.key);
                return;
            }
            var payments=state.me.offlinePayments;
            if(payments!=null && payments.Length>0)
            {
                Text(35,666,1368,29,"Последние выплаты за время отсутствия",16,Hint);
                for(int i=0;i<Math.Min(3,payments.Length);i++)
                    PairText(35+i*464,696,430,"Контракт №"+payments[i].contract,"+"+Rubles.Format(payments[i].amount),Mint,17);
            }
            else Para(35,675,1368,62,"Учитываются только находки из рейда. Награду делят все, кто принял контракт, включая напарников на базе. Каждый получает очко навыков и пополнение товаров у торговцев.",17);
        }
        void Board()
        {
            if(state.manual){DistrictBoard();return;}
            var m=Current;if(m==null)return;
            Text(33,100,192,47,"Контракты",31,Paper);
            if(Press(233,104,117,43,"Задания",false,true,16))OpenSupply(Depot.Orders);
            var missions=state.missions.OrderBy(a=>a.goal=="sorting"?0:a.goal=="relay"?1:2).ToArray();
            for(int i=0;i<missions.Length;i++)
            {
                var t=missions[i];
                float y=164+124*i;
                var rect=new Rect(29,y,321,116);
                bool selected=t.id==Choice,accepted=Accepted(t.id);
                Fill(29,y,321,116,selected?SelectBg:rect.Contains(mouse)?PanelBg:Ink);
                Text(46,y+10,280,35,Title(t.goal),21,selected?Amber:Paper);
                Text(46,y+45,165,29,"№ "+t.id+"     "+t.count+" / "+t.required,16,Hint);
                bool lost=t.lost?.Length>0;
                Text(180,y+45,148,29,lost?"Сумки   "+t.lost.Length:accepted?"Принят":"Доступен",16,lost?Amber:accepted?Mint:Hint,Right);
                Meter(46,y+89,280,t.count,t.required,selected?Amber:Mint,4);
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none)){Select(t.id);Sound("ui");}
            }
            Fill(29,549,321,1,Rule);
            int inSector=AtlasPositions(m).Count();
            Text(44,565,281,32,"В секторе   "+inSector,18,Paper);
            if(inSector==0)Text(44,603,287,36,"Можно помочь с базы",16,Hint);
            if(inSector<=2 && stock?.load is Carry load &&
                Press(29,678,321,43,"Подготовка    /    "+Mass(load.total),false,true,16))Open(Window.Pack);
            int k=0;
            foreach(var p in AtlasPositions(m))
            {
                var member=state.team.FirstOrDefault(a=>a.id==p.id);
                if(member==null)continue;
                float y=601+33*k++;
                var focusRow=new Rect(32,y,312,30);
                if(follow==p.id || focusRow.Contains(mouse))Fill(32,y,312,30,SelectBg);
                if(GUI.Button(focusRow,GUIContent.none,GUIStyle.none)){follow=follow==p.id?0:p.id;Sound("ui");}
                Text(44,y,163,28,member.name,15,Paper);
                Text(206,y,125,28,AtlasTime(p),14,p.live?Mint:Hint,Right);
            }
            MapPanel(m,371,102,650,620,false);
            Fill(1045,104,365,617,PanelBg);
            float x=1071;
            Text(x,121,313,44,Title(m.goal),25,Paper);
            Text(x,166,313,28,"Сектор "+m.id+"     /     Участок "+m.seed,15,Hint);
            string goal=m.goal=="sorting"?(state.manual?"В цехе найди три линии и запусти их на месте.":"Настрой три линии здесь или на месте. Для запуска подойди к каждой линии в секторе."):
                m.goal=="relay"?"Закрой синие мишени на стойках в цехах. В секторе есть патрули.":"Выполни задачу в зоне патруля. Соперники носят оранжевую форму.";
            Para(x,213,314,94,goal,17,Paper);
            Fill(x,312,312,1,Rule);
            PairText(x,330,312,"Награда",Rubles.Format(m.reward),Amber);
            PairText(x,366,312,"Очко за контракт","+1",Mint);
            PairText(x,402,312,"Приняли",m.members.ToString());
            if(m.goal=="sorting" && !state.manual)
            {
                float gap=104;
                for(int i=0;i<3;i++)
                {
                    var t=m.lines[i];var tint=t.running?Mint:t.ready?Amber:Hint;
                    Text(x+i*gap,443,102,27,"Линия 0"+t.id,15,Paper);
                    Text(x+i*gap,470,105,23,t.running?"Работает":t.ready?"Готова":"Собрать",14,tint);
                }
            }
            else
            {
                Para(x,448,314,65,m.goal=="sorting"?"Найди зелёный круг на карте и дождись эвакуации.":"Комплект за доставку — "+(m.goal=="relay"?"сумка":"накладки")+(state.manual?". Для эвакуации войди в зелёный круг.":". Для вывоза вернись к выходу."),16);
            }
            if(m.goal=="sorting" && !state.manual && Press(x,519,313,44,"Пульт сортировочной",false,true,16))
                OpenLines(Mathf.Max(1,Array.FindIndex(m.lines,l=>!l.running)+1));
            if(Press(x,574,152,46,Accepted(m.id)?"Принят":"Принять",false,!Accepted(m.id),16))Command("accept",m.id);
            if(Press(x+162,574,151,46,m.supported?"Доставлено":"Резерв",false,Accepted(m.id) && !m.supported && inSector>0,16))Command("support",m.id);
            if(Press(x,635,313,58,"Выйти в сектор",true,true,20))Command("deploy",m.id);
        }
        void Skills()
        {
            var p=state.me.progress;
            Text(52,100,746,62,"Развитие персонажа",34,Paper);
            if(Tab(540,99,212,56,"Очки навыков",!practicePage))practicePage=false;
            if(Tab(756,99,185,56,"Практика",practicePage))practicePage=true;
            Text(958,110,426,44,"Свободно очков    "+p.points,21,Amber,Right);
            if(practicePage){PracticeDesk();return;}
            Text(54,171,785,33,"До третьего уровня навыки каждой группы растут вместе.",17,Hint);
            int Rank(string key)=>Array.Find(state.me.ranks,r=>r.key==key)?.level??0;
            for(int i=0;i<catalog.branches.Length;i++)
            {
                var b=catalog.branches[i];
                float y=224+i*157;
                Fill(53,y,805,1,Rule);
                bool joint=b.skills.All(s=>Rank(s.key)<catalog.common);
                Text(55,y+17,230,42,b.name,21,Paper);
                if(joint && Press(56,y+70,207,45,"Повысить оба",false,p.points>0,16))Command("skill",text:b.key);
                for(int k=0;k<b.skills.Length;k++)
                {
                    var skill=b.skills[k];int r=Rank(skill.key);
                    float topY=y+12+k*66;
                    Text(304,topY,258,26,skill.name,18,Paper);
                    Text(304,topY+25,261,24,skill.effect,15,Hint);
                    for(int j=0;j<catalog.levels;j++)Fill(570+31*j,topY+15,25,15,j<r?Amber:Rule);
                    if(!joint && Press(753,topY+2,81,43,r<catalog.levels?"+1":"Макс.",false,p.points>0 && r<catalog.levels))Command("skill",text:skill.key);
                }
            }
            Fill(888,209,502,489,PanelBg);
            Text(918,224,424,38,"Особенность",24,Paper);
            Text(918,273,416,28,"Завершено контрактов    "+p.wins,16,Hint);
            for(int i=0;i<catalog.perks.Length;i++)
            {
                var a=catalog.perks[i];float y=326+i*119;
                bool chosen=a.key==p.perk;
                Text(918,y,248,33,a.name,20,chosen?Mint:Paper);
                if(Press(1161,y,193,35,chosen?"Выбрано":p.wins>=a.wins?"Выбрать":"Контракты   "+a.wins,false,!chosen && p.wins>=a.wins,15))Command("perk",text:a.key);
                Para(918,y+46,440,57,a.effect,16);
            }
        }
        bool FacilityNotice08=>!InField && page==Page.Base && state?.manual==true &&
            tab07=="facilities" && depot==Depot.Overview && window==Window.None && HasNotice;

        void Headquarters()
        {
            if(state.manual && state.early?.projects!=null && tab07 is not ("factions" or "facilities")){Desk07();return;}
            Text(52,98,182,56,"База смены",30,Paper);
            if(Tab(251,99,135,56,"Обзор",depot==Depot.Overview))OpenSupply(Depot.Overview);
            if(state.manual)
            {
                if(Tab(390,99,145,56,"Гараж",false))Go(Page.Garage);
            }
            else if(Tab(390,99,145,56,"Задания",depot==Depot.Orders))OpenSupply(Depot.Orders);
            if(Tab(539,99,211,56,"Производство",depot==Depot.Craft))OpenSupply(Depot.Craft);
            string improvements=PowerAvailable08?"Проекты базы":"Улучшения   "+(state.projects?.Length??0)+" / "+catalog.recipes.Count(r=>r.project);
            if(Tab(754,99,246,56,improvements,depot==Depot.Projects))OpenSupply(Depot.Projects);
            if(Tab(1004,99,141,56,"Торговцы",depot==Depot.Trade))OpenSupply(Depot.Trade);
            if(Press(1199,105,189,43,Bindings.Hint("pack")+"    Склад",false,true,16))Open(Window.Pack);
            if(depot!=Depot.Overview)
            {
                if(stock?.zone!=0){Banner(375,"Получаем данные склада",Amber);return;}
                if(depot==Depot.Trade && state.manual)
                {
                    if(state.factions?.contacts?.Length==4)FactionDesk();
                    else Banner(375,"Получаем данные фракций",Amber);
                }
                else if(depot==Depot.Trade)TradeDesk();
                else if(depot==Depot.Orders && state.orders!=null)OrderDesk();
                else MakeDesk();
                return;
            }
            Text(54,181,374,42,"Мастерская   /   уровень "+state.baseLevel,24,Amber);
            if(state.manual && state.early?.projects!=null && PowerAvailable08 && Press(430,181,174,42,"Электрощит",false,true,16))Open07("power");
            for(int i=0;i<5;i++)Fill(54+i*112,249,103,12,i<state.baseLevel?Amber:Rule);
            if(FacilityNotice08)Para(54,290,553,89,message,16,messageColor);
            else Para(54,290,553,89,state.manual?"В мастерской можно обслужить бронежилет или шлем из тайника. Каждый уровень мастерской снижает стоимость обслуживания.":"Каждый уровень добавляет 4 единицы к ремонту брони у всей смены. Ремнабор срабатывает после пяти секунд без попаданий.",18,Paper);
            if(state.manual)PairText(54,399,550,"Скидка на обслуживание",4*state.baseLevel+"%");
            else PairText(54,399,550,"Ремонт за один набор",(state.me.kit.repair+4*state.baseLevel).ToString());
            PairText(54,439,550,"Касса базы",Rubles.Format(state.balance),Amber);
            Text(54,480,285,42,"Кошелёк   "+Rubles.Format(state.me.wallet),16,Paper);
            int gift=(int)Math.Min(state.me.wallet,5*Rubles.Unit);
            if(Press(342,479,262,44,"В кассу   "+Rubles.Format(gift),false,gift>0&&!ItemPending,16))
                Exchange("fund",0,quantity:gift);
            if(Press(54,544,550,58,state.baseLevel==5?"Мастерская улучшена полностью":"Улучшить за "+Rubles.Format(state.upgradeCost),
                true,state.baseLevel<5 && state.balance>=state.upgradeCost))Command("upgrade");
            if(Press(54,619,264,50,"Изготовить вещи"))OpenSupply(Depot.Craft);
            if(Press(329,619,275,50,"Итоги вылазки",false,state.me.lastTrip?.sector>0))Open(Window.Report);
            if(state.manual && stock?.zone==0)
            {
                int next=stock.stashLevel+1;
                string material=next>=3?" + металл ×"+next:"";
                if(Press(54,697,550,48,"Схрон 10×"+(10+2*stock.stashLevel)+(next<=10?"   +2 ряда   "+Rubles.Format(next*100000)+material:""),false,next<=10,15))
                    Command("expandStash",next);
                int step=stock.warehouseLevel;
                int[] cells={100,200,350,500};
                if(Press(630,697,485,48,"Склад "+cells[step]+(step<3?" → "+cells[step+1]+"   "+Rubles.Format(160000<<step):""),false,step<3,15))
                    Command("expandWarehouse",step+1);
                if(stock.returns?.Length>0 && Press(1125,697,265,48,"Забрать из выдачи ("+stock.returns.Length+")"))
                    Command("claimReturn",stock.returns[0].id);
            }
            RoomDesk();
        }
        int receiptPage;
        void Report()
        {
            var t=state.me.lastTrip;
            if(t==null||t.sector==0){Open(Window.None);return;}
            bool delivered=t.outcome=="delivered";
            Sheet(139,91,1162,614,delivered?"Возвращение на базу":t.outcome=="down"?"Аварийный возврат":"Вылазка прервана");
            Text(175,190,503,42,(t.goal=="region"?PlaceName(t.sector):Title(t.goal))+"    /    № "+t.sector+"    /    "+Clock(t.seconds),21,Paper);
            if(t.contracts>0)PairText(175,251,489,"Зачтено контрактов",t.contracts.ToString(),Mint);
            else if(t.goal=="region")PairText(175,251,489,"Район",PlaceName(t.sector),Mint);
            else PairText(175,251,489,"Контракт",t.complete?"Выполнен":"Ещё в работе",t.complete?Mint:Hint);
            PairText(175,291,489,"Выход",t.exit==""?"Без эвакуации":t.exit);
            PairText(175,331,489,delivered?"Металлолом на склад":"Спасено лома","+"+(t.cargo+t.bonus+t.saved),Amber);
            PairText(175,371,489,"Посылка",t.parcel>0?Rubles.Gain(t.parcel):t.lostParcel?"Потерян":"Нет",t.lostParcel?Salmon:Paper);
            PairText(175,411,489,"Спасено напарников",t.rescues.ToString());
            if(t.contracts>0 && string.IsNullOrEmpty(t.sample))
                PairText(175,451,489,"Ваша доля",Rubles.Gain(t.contractPay),Mint);
            else PairText(175,451,489,"Комплект",string.IsNullOrEmpty(t.sample)?"Нет":delivered?Sample(t.sample):"Потерян");
            if(!delivered)PairText(175,491,489,"Потеряно лома",t.lost.ToString(),t.lost>0?Salmon:Hint);
            Fill(175,530,489,1,Rule);
            PairText(175,545,489,"В кошельке",Rubles.Format(state.me.wallet),Amber,19);
            Fill(702,193,1,379,Rule);
            var kept=t.kept??Array.Empty<Ingredient>();var lost=t.lostItems??Array.Empty<Ingredient>();
            var returned=t.returned??Array.Empty<Ingredient>();
            int count=kept.Length+lost.Length+returned.Length;
            int pages=Mathf.Max(1,(count+4)/5);
            receiptPage=Mathf.Clamp(receiptPage,0,pages-1);
            Text(739,190,377,42,delivered?"Доставленные вещи":"Снаряжение и находки",21,Paper);
            if(pages>1)
            {
                if(Press(1097,191,42,39,"<",false,receiptPage>0))receiptPage--;
                Text(1143,192,71,38,(receiptPage+1)+" / "+pages,16,Paper,Mid);
                if(Press(1216,191,42,39,">",false,receiptPage+1<pages))receiptPage++;
            }
            if(count==0)Para(741,268,495,116,delivered && state.me.broughtBack>0?"С прошлого рейса на складе стопок   "+state.me.broughtBack:delivered?"В рюкзаке не было трофеев. Металлолом и посылка учтены отдельно.":
                "В рюкзаке не было трофеев. Прогресс контракта сохранился у смены.",17);
            for(int j=0;j<5 && receiptPage*5+j<count;j++)
            {
                int i=receiptPage*5+j;
                bool saved=i<kept.Length;
                bool sent=i>=kept.Length+lost.Length;
                var entry=saved?kept[i]:sent?returned[i-kept.Length-lost.Length]:lost[i-kept.Length];
                bool personal=t.personal?.Any(a=>a.key==entry.key)==true;
                if(!goods.TryGetValue(entry.key,out var def))continue;
                float y=242+j*60;
                Fill(738,y,522,1,Rule);
                Icon(772,y+30,52,def);
                Text(817,y,230,59,def.name,17,Paper);
                Text(1043,y,60,59,"×"+entry.qty,16,Paper,Right);
                string result=sent?"Владельцу":!delivered?saved?state.keepGear?"Сохранено":"В чехле":"Потеряно":state.manual?"В рюкзаке":personal?"В тайник":"На склад";
                Text(1109,y,148,59,result,15,saved||sent?Mint:Salmon,Right);
            }
            if(!delivered && count!=0)
            {
                string summary=lost.Length>0 && state.manual?
                    (state.team.Any(a=>a.zone==t.sector)?"Напарник может вынести сумку до конца рейда.":"После провала на карте ничего не остаётся."):
                    lost.Length>0 && state.missions.Any(m=>m.id==t.sector)?"Вещи можно забрать в секторе и вынести через выход.":
                    kept.Length>0?state.keepGear?"Свои вещи возвращены.":"Чехол израсходован.":"Рейд завершён.";
                Text(739,543,525,33,summary,15,Hint);
            }
            if(Press(175,606,HasBody?286:563,56,"К контрактам",true))Go(Page.Board);
            if(HasBody && Press(473,606,265,56,"Состояние    "+Bindings.Hint("care")))Open(Window.Care);
            if(Press(751,606,240,56,"Снаряжение",false,true,17))Open(Window.Pack);
            if(Press(1001,606,263,56,"Производство",false,true,17))OpenSupply(Depot.Craft);
        }
    }
}

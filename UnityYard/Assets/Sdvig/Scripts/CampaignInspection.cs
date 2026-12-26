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

        string LiftPassHint=>state.manual && Project("lift")?"Привод установлен. Войди в круг подъёмника в подвале. Пропуск не нужен.":
            "У подъёмника в подвале нажми "+Bindings.Hint("extract")+". Пропуск спишется только после поездки.";
        void Details(bool home)
        {
            var item=Selected;
            if(item==null && stock.hidden==0 && stock.load is Carry load)
            {
                Text(987,123,388,46,"Вес снаряжения",22,Paper);
                Fill(987,172,388,1,Rule);
                PairText(987,193,386,SecondReady?"Оружие в двух слотах":ItemName(state.me.gear[0].kind),Mass(load.gear));
                PairText(987,238,386,"Рюкзак с модулями",Mass(load.backpack));
                PairText(987,283,386,"Защита",load.vest==0?"Нет":Mass(load.vest));
                PairText(987,328,386,"Гермочехол",load.pouch==0?"Нет":Mass(load.pouch));
                Fill(987,372,388,1,Rule);
                PairText(987,392,386,"На себе",Mass(load.worn),Amber);
                Para(987,467,382,126,"Нажми на слот под персонажем, чтобы осмотреть снаряжение. Тяни модель мышью, чтобы повернуть её.",16);
                Para(987,611,382,119,"Если превысить лимит, ходьба и бег замедлятся максимум на 35%. Разгрузи рюкзак, чтобы вернуть скорость.",16);
                return;
            }
            Text(987,123,item?.grams>0?277:388,46,item==null?"Осмотр":!string.IsNullOrEmpty(item.title)?"«"+item.title+"»":goods[item.key].name,22,Paper);
            if(item?.grams>0)Text(1265,123,110,46,Mass(item.grams),17,Hint,Right);
            Fill(987,172,388,1,Rule);
            if(item==null)
            {
                Para(987,203,366,128,home?"Выбери вещь на стеллаже, чтобы увидеть её свойства.":stock.hidden>0?"Как только предмет найден, его можно забрать. Закрой рюкзак, чтобы приостановить обыск.":"Нажми на вещь в рюкзаке или выбери находку слева.",17);
                return;
            }
            var type=goods[item.key];
            bool outside=AtSource(item.id)!=null;
            bool build=type.slot==0;
            Fill(987,182,388,85,PanelBg);Icon(1037,224,80,type);
            string size=item.turned?type.h+" × "+type.w:type.w+" × "+type.h;
            string quality=item.integrity<100?"   /   "+item.integrity+" %":"";
            Text(1092,190,264,31,size+"   /   "+item.qty+" шт."+quality,17,Paper);
            string sub=!string.IsNullOrEmpty(item.title)?item.source+"    ·    "+type.name:item.loaded>=0?"Остаток   "+item.loaded:type.slot>=0?catalog.slots[type.slot].name:
                type.cap>1?"В стопке до "+type.cap:type.key=="vest"?"Броня   +20":"1 предмет";
            if(!string.IsNullOrEmpty(item.platform))sub=ItemName(item.platform)+(item.loaded>=0?"    ·    "+item.loaded:"");
            if(!home && outside && stock.load!=null && item.grams>0 && item.loaded<0)
            {
                int after=stock.load.total+item.grams;
                bool heavy=after>stock.load.limit;
                string prefix=item.qty>1?"Со стопкой   ":"С предметом   ";
                Text(1092,222,264,32,prefix+Mass(after)+(heavy?"   /   Перегруз":""),15,heavy?Salmon:Hint);
            }
            else if(home && outside && item.price>0)Text(1092,222,264,32,(privateShelf?"В кошелёк   ":"В кассу   ")+Rubles.Gain(item.price),15,Amber);
            else Text(1092,222,264,32,sub,15,Hint);
            if(item.Sealed)
            {
                if(outside && Press(987,278,388,44,"Взять для возврата",true))Exchange("take",item.id);
                if(!outside && Press(987,278,388,44,"Оставить в секторе"))Exchange("leave",item.id);
                Text(987,352,388,42,"Владелец   /   "+item.returnTo,18,Mint);
                Para(987,410,380,142,"Вынеси вещь через любой выход. Она попадёт в личный тайник владельца, даже если он выйдет из игры.",17);
                Para(987,569,380,125,"В пути вещь занимает место и добавляет вес. Разбирать и использовать её нельзя.",16,Hint);
                return;
            }
            if(home && !outside)
            {
                if(item.issued)
                {
                    Text(987,286,388,38,"Выдача на одну вылазку",18,Mint);
                    Para(987,343,375,138,state.manual?"Неиспользованная выдача вернётся на базу. Чтобы сохранить находки, эвакуируйся.":"Вес учтён в рюкзаке. При возвращении остаток уйдёт обратно на базу. Личные вещи и находки останутся у тебя.",17);
                }
                else
                {
                    if(Press(987,278,216,44,privateShelf?"Убрать в тайник":"Убрать на склад",true,true,16))Exchange("unpack",item.id);
                    if(Press(1212,278,163,44,Bindings.Hint("rotate")+"   Повернуть",false,type.w!=type.h,16))RotateFind();
                    Text(987,350,377,38,"В рюкзаке на вылазку",19,Mint);
                    Para(987,406,377,143,item.key=="pass"?LiftPassHint:
                        "Можно перетащить предмет в свободные ячейки. Чтобы вернуть его в выбранное хранилище, наведи курсор и нажми "+Bindings.Hint("quickMove")+".",16);
                    Para(987,584,377,130,state.manual?"После гибели твою сумку может вынести только напарник до конца текущего рейда.":"Если погибнешь, напарник сможет найти сумку на карте и вернуть вещи через любой выход.",16,Hint);
                }
                return;
            }
            bool chooseSlot=HasBody && build;
            bool wearHere=HasBody && !home && (build || type.key=="vest" || type.cut>0);
            if(chooseSlot)
            {
                for(int n=1;n<=2;n++)
                    if(Press(987+(n-1)*100,278,94,44,"В слот "+n,ActiveHand==n,stock.secured!=item.id,15))
                        Exchange("wear",item.id,slot:n,fromBox:!home && !outside?0:-2);
            }
            if(home)
            {
                bool equip=WearAtBase(type);
                if(!chooseSlot && Press(987,278,127,44,equip?"Надеть":"В рюкзак",true,type.key!="pouch" || stock.pouch==0,15))
                    Exchange(equip?"wear":"prepare",item.id);
                if(Press(chooseSlot?1187:1122,278,chooseSlot?86:117,44,privateShelf?"На склад":"В тайник",false,true,chooseSlot?14:15))Exchange("transfer",item.id);
                int value=item.price;
                if(Press(chooseSlot?1279:1247,278,chooseSlot?96:128,44,recycle==item.id?(chooseSlot?"Точно?":"Подтвердить"):"Продать",false,value>0,14))
                {
                    if(recycle==item.id)Exchange("recycle",item.id,quantity:item.qty);
                    else recycle=item.id;
                }
            }
            else if(outside)
            {
                if(wearHere && !build && Press(987,278,187,44,"Надеть",true))Exchange("wear",item.id);
                if(Press(wearHere?1187:987,278,wearHere?188:388,44,"Забрать в рюкзак",!wearHere,true,16))Exchange("take",item.id);
            }
            else
            {
                if(HasBody && type.key is "aid" or "bandage" or "splint")
                {
                    if(Press(987,278,187,44,"Выбрать зону",true))Open(Window.Care);
                }
                else if(type.key=="aid")
                {
                    if(Press(987,278,187,44,"Применить",true,player.health<100))
                    {Command("heal",zone,rev:stock.rev,item:item.id);Open(Window.None);}
                }
                else if(wearHere)
                {
                    if(!build && Press(987,278,187,44,"Надеть",true,stock.secured!=item.id))Exchange("wear",item.id,fromBox:0);
                }
                else if(Press(987,278,187,44,Bindings.Hint("rotate")+"    Повернуть",false,type.w!=type.h))RotateFind();
                string drop=confirmDrop && item.key=="parcel"?"Подтвердить":
                    stock.deposit && item.key!="parcel" && item.key!="metal" && item.key!="aid"?
                    "Переложить":"Выложить";
                if(Press(1187,278,188,44,drop,false,stock.secured!=item.id && (!item.issued || !HasBody),16))
                {
                    if(item.key=="parcel" && !confirmDrop)confirmDrop=true;
                    else if(item.key=="aid" || item.key=="metal" || item.key=="parcel")Command("drop",zone,item.key=="metal"?"material":item.key,stock.rev,item.key=="metal"?split:1,item:item.id);
                    else Exchange("leave",item.id);
                }
            }
            bool cover=!item.issued && !home && !outside && type.w*type.h<=2 && item.key!="metal" && item.key!="aid" && item.key!="parcel" && stock.pouch!=0;
            if(cover)
            {
                bool secured=stock.secured==item.id;
                if(Press(987,596,388,48,secured?"Вынуть из чехла":stock.secured==0?"Положить в чехол":"Заменить вещь в чехле",!secured))
                    Exchange("secure",item.id);
                Para(989,658,382,82,secured?"При гибели ты сохранишь эту стопку. Чехол израсходуется.":
                    "Чехол спасает одну находку при аварии. Она по-прежнему занимает место в рюкзаке.",15,secured?Mint:Hint);
            }
            if(type.packWidth>0){PackDetails(type,false);return;}
            if(type.cut!=0){ClothingDetails(type,item,home && outside && privateShelf);return;}
            if(build || item.parts?.Length>1)
            {
                if(home && build)
                {
                    if(Tab(987,339,83,41,"Слоты",detailPage==0,14))SetDetail(0);
                    if(Tab(1072,339,107,41,"Установка",detailPage==1,14))SetDetail(1);
                    if(Tab(1181,339,96,41,"Чертежи",detailPage==2,14))SetDetail(2);
                    if(Tab(1279,339,96,41,"Паспорт",detailPage==3,14))
                    {
                        SetDetail(3);itemTitle=item.title??"";
                    }
                }
                else Text(987,335,388,42,home?"Состав комплекта":"Снятие модулей",18,Hint);
                if(detailPage==0)Slots(item,home,cover);
                else if(detailPage==1)Options(item);
                else if(detailPage==3 && home)ItemCard(item);
                else Templates(item);
                return;
            }
            float y=349;
            if(!home && !outside && item.qty>1 && stock.secured!=item.id)
            {
                split=Mathf.Clamp(split,1,item.qty);
                if(Press(987,y,44,42,"−",false,split>1))split--;
                Text(1037,y,69,42,split.ToString(),18,Paper,Mid);
                if(Press(1112,y,44,42,"+",false,split<item.qty))split++;
                if(Press(1167,y,208,42,fragment>0?"Отмена":"Разделить",false,split<item.qty))
                {fragment=fragment!=0?0:split;hoverFlip=false;}
                y+=61;
            }
            string description=item.key switch
            {
                "metal"=>"После эвакуации поступит на склад. Сохрани для производства или продай.",
                "parcel"=>"Доставь груз через любой выход. Занимает квадрат из четырёх ячеек.",
                "aid" when HasBody=>"Восстанавливает одну зону тела. Чтобы выбрать зону, открой состояние по "+Bindings.Hint("care")+".",
                "bandage"=>"Для остановки кровотечения. При помощи напарнику бинт расходуется первым.",
                "splint"=>"Нужна для восстановления тяжело повреждённой руки или ноги.",
                "defib"=>"Возвращает одного напарника в строй. Повторный возврат этого игрока за ту же вылазку невозможен.",
                "aid"=>item.issued?"Выдана на одну вылазку. Вернёт 45 здоровья или поможет встать.":"Восстанавливает 45 здоровья. Можно взять ещё одну в рюкзак перед выходом.",
                "pass" when state.manual=>LiftPassHint,
                "pass"=>"Открывает грузовой подъёмник в подвале на одну поездку. При отмене остаётся у тебя.",
                "bearing"=>"Редкая деталь из ящика ремонтника в подвале. Нужна для привода подъёмника.",
                "relayUnit"=>"Редкая деталь из ящика на крыше завода. Нужна для привода подъёмника.",
                "pouch"=>"Возьми чехол на вылазку. В рюкзаке выбери одну вещь до двух ячеек и положи в чехол.",
                "lampUnit"=>"Светильник нужен для проекта «Освещение участка».",
                "fasteners"=>"Набор нужен для стеллажа снабжения, медпункта и привода подъёмника.",
                "vest"=>HasBody?"Жилет можно надеть сразу. Снятая броня займёт место в рюкзаке.":"Жилет занимает шесть ячеек. На базе его можно надеть в отдельный слот защиты.",
                string key when state.manual && key.StartsWith("ammo",StringComparison.Ordinal)=>type.hint+(item.issued?" Стартовый запас расходуется первым.":" После выдачи сначала расходуются БП. Вещи в чехле защищены."),
                "ammo"=>"Запасы снабжения. Передай напарнику или продай на базе.",
                _=>type.slot>=0?catalog.variants.First(v=>v.key==type.key).hint:
                    !string.IsNullOrEmpty(type.hint)?type.hint+"  /  "+Mass(type.grams)+" за штуку. Можно передать на склад или продать.":Source(item.key)
            };
            Para(988,y,373,140,description,17,Hint);
            if(type.slot>=0 && !cover)Para(988,y+144,373,96,"В хранилище выбери подходящую сборку и открой «Установка».",16,Paper);
            if(home && outside && privateShelf && type.slot>0 && item.service>0 &&
                Press(987,y+246,388,43,"Обслужить   "+Rubles.Format(item.service),false,state.me.wallet>=item.service,15))
                Exchange("restore",item.id);
            if(type.slot<0 && type.value>0)
            {
                PairText(987,y+103,382,"Оценка стопки",item.issued?"Выдача":Rubles.Gain(item.price),Amber,16);
                int row=0;
                foreach(var spec in catalog.recipes)
                {
                    if(!spec.needs.Any(i=>i.key==item.key))continue;
                    float line=y+150+row++*51;
                    if(!home)
                    {
                        if(line+40<(cover?591:738))Text(987,line,385,40,"Для  ·  "+spec.name,16,Hint);
                    }
                    else if(Press(987,line,388,43,(spec.project?"Улучшить":"Собрать")+"    /    "+spec.name,false,true,15))
                        OpenSupply(spec.project?Depot.Projects:Depot.Craft,spec.key);
                }
            }
        }
        string itemTitle;
        bool typingTitle;
        void SetDetail(int mode){detailPage=mode;detailList=0;typingTitle=false;}
        void ItemCard(Find item)
        {
            Text(987,389,388,29,"№ "+item.id.ToString("D6")+"     /     Вылазок   "+item.trips,16,Paper);
            Text(987,419,388,27,string.IsNullOrEmpty(item.source)?ItemName(item.key):item.source,15,Hint);
            if(privateShelf)
            {
                itemTitle=Edit(987,454,259,39,"item-title",itemTitle,24);
                typingTitle=GUI.GetNameOfFocusedControl()=="item-title";
                if(Press(1253,454,122,39,"Сохранить",false,(itemTitle??"").Trim()!=(item.title??""),14))
                {
                    Exchange("title",item.id,code:itemTitle);
                    unfocus=true;typingTitle=false;
                }
            }
            else Text(987,451,388,42,"Изменить имя можно в личном тайнике",15,Hint);
            var candidate=item.profile;
            var current=state.me.stats;
            if(candidate!=null && current!=null)
            {
                Text(987,506,388,28,"Предмет    /    Сейчас в руках",15,Hint);
                PairText(987,539,385,"Вместимость",candidate.magazine+"   /   "+current.magazine,Paper,15);
                PairText(987,574,385,"Подъём",candidate.vertical+" %   /   "+current.vertical+" %",Paper,15);
                PairText(987,609,385,"Увод вбок",candidate.horizontal+" %   /   "+current.horizontal+" %",Paper,15);
                if(goods.TryGetValue(candidate.family??"",out var feed))
                    Text(987,645,388,31,feed.name+"    ·    "+item.loaded+" шт.    ·    БП "+item.special,15,Amber);
            }
            else Text(987,533,388,42,"Для сравнения нужна полная сборка",15,Hint);
            if(privateShelf && item.service>0)
            {
                if(Press(987,689,388,43,"Обслужить   "+Rubles.Format(item.service),false,state.me.wallet>=item.service,15))
                    Exchange("restore",item.id);
            }
            else Text(987,689,388,43,"Состояние   "+item.integrity+" %     /     Предел   "+item.ceiling+" %",15,Paper);
        }
        void Slots(Find item,bool home,bool cover)
        {
            int row=0;
            foreach(var part in item.parts??Array.Empty<Part>())
            {
                if(part.id==0)continue;
                float y=390+row++*42;
                bool can=item.id!=stock.secured && (part.id==3 || part.id==4 || part.id==5 || home) && part.id!=8 && part.kind!=item.key;
                Fill(987,y+39,388,1,Rule);
                Text(987,y,124,38,catalog.slots[part.id].name,14,Hint);
                var detail=item.stored?.FirstOrDefault(t=>t.key==part.kind);
                int integrity=detail?.integrity??item.integrity;
                string condition=integrity<100 && part.id!=8?"  "+integrity+"%":"";
                Text(1118,y,144,38,ModuleName(item.key,part.kind,part.id)+condition,condition==""?14:12,Paper);
                if(can)
                {
                    if(Press(1272,y+2,102,34,"Снять",false,true,14))Exchange("detach",item.id,slot:part.id);
                }
                else Text(1266,y,107,38,item.id==stock.secured?"В чехле":part.id==8?"Цвет":part.id==7 && !home?"Вместе":"Верстак",14,Muted,Right);
            }
            if(!home && row<8 && !cover)Text(987,702,385,35,"Снятые детали займут место в рюкзаке.",14,Hint);
        }
        void PageDetails(int count)
        {
            int pages=Mathf.Max(1,(count+5)/6);detailList=Mathf.Clamp(detailList,0,pages-1);
            if(pages<=1)return;
            if(Press(987,684,106,42,"Назад",false,detailList>0,14))detailList--;
            Text(1094,684,173,42,(detailList+1)+" / "+pages,15,Hint,Mid);
            if(Press(1267,684,108,42,"Дальше",false,detailList+1<pages,14))detailList++;
        }
        void Options(Find body)
        {
            var options=SourceItems.Where(p=>goods[p.key].slot>0).ToArray();
            PageDetails(options.Length);
            if(options.Length==0)Para(987,412,377,154,"Здесь нет свободных модулей. Сложи детали и сборку в одно хранилище.");
            for(int j=0;j<6 && detailList*6+j<options.Length;j++)
            {
                var o=options[detailList*6+j];var kind=goods[o.key];float y=389+47*j;
                Text(987,y,125,45,catalog.slots[kind.slot].name,14,Hint);
                Text(1118,y,138,45,ModuleName(o.platform,o.key,kind.slot),14,Paper);
                if(Press(1261,y+5,113,35,"Поставить",false,Linked(body.links,o),13))Exchange("install",body.id,o.id);
            }
        }
        void Templates(Find body)
        {
            var plans=state.library.Where(p=>p.parts[0].kind==body.key).ToArray();
            PageDetails(plans.Length);
            if(plans.Length==0)Para(987,412,379,148,"В мастерской сохрани чертёж этой платформы. Для сборки трофея потребуются детали со стеллажа.");
            for(int j=0;j<6 && detailList*6+j<plans.Length;j++)
            {
                var p=plans[detailList*6+j];float y=389+47*j;
                Text(987,y,258,45,p.title,16,Paper);
                if(Press(1252,y+5,122,35,"Собрать",false,true,14))Exchange("plan",body.id,p.id);
            }
        }
    }
}

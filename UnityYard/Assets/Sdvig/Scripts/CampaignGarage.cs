using System;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        int routePick=1;
        internal bool garageProject;
        void GarageUpgrade(GarageProject project)
        {
            int next=project.level+1;
            Text(562,139,760,36,"ОБЩИЙ ПРОЕКТ     /     ГАРАЖ     "+project.level+" ИЗ 3",17,Amber);
            Text(561,185,782,56,next==1?"Восстановление гаража":next>3?"Гараж полностью улучшен":"Уровень "+next,32,Paper);
            if(next>3)
            {
                Text(562,264,770,42,"Мест для машин   "+project.spaces+"   ·   Все направления обслуживаются",19,Mint);
                return;
            }
            var names=state.routes.Where(r=>r.requiredGarage==next).Select(r=>r.name);
            Text(562,246,798,39,"Направления   "+string.Join("   /   ",names),17,Hint);
            void Row(int index,string key,string title,int paid,int required,long available)
            {
                float y=300+index*63;
                bool money=key=="rubles";
                int amount=(int)Math.Min(available,required-paid);
                Fill(562,y,800,1,Rule);
                Text(562,y,270,61,title,18,Paper);
                Text(830,y,298,61,money?Rubles.Format(paid)+" / "+Rubles.Format(required):paid+" / "+required+"     На складе "+available,16,paid==required?Mint:Hint);
                string label=paid==required?"Внесено":amount<1?"Нет в наличии":"Внести "+(money?Rubles.Format(amount):amount.ToString());
                if(Press(1132,y+9,230,43,label,false,amount>0,16))
                    net.Send(JsonUtility.ToJson(new Request{type="garageFund",id=next,rev=project.revision,
                        stock=new Transfer{code=key,quantity=amount}}));
            }
            Row(0,"rubles","Общая касса",project.paid,project.price,state.balance);
            int line=1;
            foreach(var part in project.parts)
                Row(line++,part.key,goods[part.key].name,part.paid,part.qty,Units(part.key));
            bool ready=project.paid==project.price && project.parts.All(a=>a.paid==a.qty);
            Text(562,554,798,40,"При отмене взносы вернутся в общую кассу и на склад.",16,Hint);
            if(Press(562,607,324,52,"Вернуть взносы",false,project.paid>0 || project.parts.Any(a=>a.paid>0),17))
                Command("garageCancel",next,rev:project.revision);
            if(Press(979,607,382,52,next==1?"Восстановить":"Завершить улучшение",true,ready,18))
                Command("garageFinish",next,rev:project.revision);
        }
        string PlaceName(int id)=>id>0?state.routes?.FirstOrDefault(r=>r.zone==id)?.name??Status(id):Status(id);
        string FieldName=>map?.region>0?PlaceName(map.id):Title(map?.goal);
        Route Job=>state.routes?.FirstOrDefault(r=>r.job);
        Route MissionRoute(Sector m)=>state.routes?.FirstOrDefault(r=>r.id==m.region);
        string TeamIn(Route route)=>route.zone>0?string.Join(", ",state.team.Where(t=>t.zone==route.zone).Select(t=>t.name)):"";
        Sector DistrictGoal(int region,string key=null)
        {
            if(state.manual && region>0)foreach(var m in state.missions)
                if(m.region==region && (key==null || key==m.goal) && Accepted(m.id))return m;
            return null;
        }
        static readonly string[] details={
            "За постом охраны идут частные дома и гаражи. Держись главной дороги до развилки.",
            "Разгрузочные дворы и длинные ангары. В шкафах встречаются детали погрузчиков.",
            "В посёлке сохранились магазин, медпункт и жилые дома. За огородами начинается лес.",
            "Прокатные цеха и подстанции. Высокие трубы хорошо видны с подъездных дорог.",
            "Железнодорожный узел. Ищи станционные здания и грузовые площадки вдоль путей.",
            "Дальние кордоны и лесопилки за холмами. По просекам можно выйти к посёлку.",
            "Административные корпуса и служебные помещения. Внутри можно найти технику.",
            "Подземные насосные и камеры обслуживания. Иди вдоль труб к главному проходу."
        };
        void Garage()
        {
            if(state.routes==null || state.routes.Length==0)return;
            var dest=state.routes.FirstOrDefault(r=>r.id==routePick)??state.routes[0];
            Text(37,99,373,53,"Гараж",32,Paper);
            var project=state.routes[0].garage;
            if(project!=null && Press(244,103,248,45,garageProject?"К направлениям":"Улучшения   "+project.level+" / 3",garageProject,true,17))
                garageProject=!garageProject;
            Fill(38,161,455,1,Rule);
            int i=0;
            foreach(var r in state.routes)
            {
                float y=170+i++*68;
                var area=new Rect(38,y,456,63);
                bool selected=!garageProject && r.id==dest.id;
                Fill(area.x,y,456,63,selected?SelectBg:area.Contains(mouse)?PanelBg:Ink);
                if(selected)Fill(38,y,4,63,Amber);
                Text(57,y,49,63,r.id.ToString("00"),16,selected?Amber:Muted);
                Text(104,y,211,63,r.name,20,selected?Paper:Hint);
                Text(312,y,162,63,r.open?r.price==0?"Пешком":Rubles.Format(r.price):r.credited?"Гараж "+r.requiredGarage:r.job?"Задание":"Закрыто",
                    16,r.open?Mint:r.job?Amber:Muted,Right);
                if(GUI.Button(area,GUIContent.none,GUIStyle.none)){garageProject=false;routePick=r.id;Sound("ui");}
            }
            Fill(525,110,877,590,PanelBg);
            if(garageProject && project!=null)
            {
                if(state.manual && state.early?.projects!=null){garageProject=false;project07="garage";Open07("projects");}
                else GarageUpgrade(project);
                return;
            }
            Text(561,140,397,32,"НАПРАВЛЕНИЕ    /    "+dest.id.ToString("00"),16,Amber);
            Text(1077,144,281,34,dest.width+" × "+dest.depth+" м",19,Hint,Right);
            Text(560,179,766,61,dest.name,38,Paper);
            var goal=DistrictGoal(dest.id);
            if(goal==null)Para(563,253,778,72,details[dest.id-1],19);
            else
            {
                Text(563,249,778,35,"Контракт   /   "+goods[goal.goal].name+"     ·     Доставлено "+goal.count+" / "+goal.required,18,Amber);
                Text(563,285,778,35,"Найди здесь. Вынести можно через выход любого района.",17,Paper);
            }
            Fill(561,337,802,1,Rule);
            Text(562,354,215,34,"Пешие переходы",17,Hint);
            Text(755,354,606,34,string.Join("    /    ",dest.links.Where(n=>n>0).Select(n=>state.routes.First(r=>r.id==n).name)),18,Paper,Right);
            string team=TeamIn(dest);
            Text(562,397,215,34,"В районе",17,Hint);
            Text(755,397,606,34,team.Length==0?"Никого":team,18,team.Length>0?Mint:Muted,Right);
            Fill(561,452,802,1,Rule);
            if(dest.open)
            {
                Text(562,471,785,38,dest.price==0?"Бесплатный выход через КПП":"Маршрут открыт для всей смены",22,Mint);
                Para(563,522,740,52,"Вернуться на базу можно бесплатно из любого района. При пешем переходе между районами вылазка продолжается.",17);
                bool affordable=state.me.wallet>=dest.price;
                Text(562,604,374,60,affordable?"В кошельке   "+Rubles.Format(state.me.wallet):"Не хватает   "+Rubles.Format(dest.price-state.me.wallet),18,affordable?Hint:Amber);
                if(Press(977,601,382,62,dest.price>0?"Поехать за "+Rubles.Format(dest.price):"Выйти пешком",true,affordable,20))
                    Command("travel",dest.id);
            }
            else if(dest.credited && project!=null)
            {
                Text(562,471,763,36,"Направление зачтено",21,Mint);
                Text(562,522,763,38,"Для поездки нужен гараж уровня "+dest.requiredGarage+". Сейчас уровень "+project.level+".",18,Hint);
                if(Press(977,601,382,62,"Улучшить гараж",true,true,19))garageProject=true;
            }
            else
            {
                Text(562,471,763,36,dest.job?"Поручение принято":"Поручение водителя",21,dest.job?Amber:Paper);
                Para(563,512,767,68,"Дойди до района «"+dest.name+"» и эвакуируйся именно оттуда. Второй способ открыть маршрут — заслужить доверие торговца.",17);
                Text(562,594,414,32,dest.shop+"    /    "+dest.rank+" из "+dest.trust,18,Hint);
                if(!dest.job && Job!=null)Text(562,628,414,33,"Текущее поручение · "+Job.name,15,Amber);
                if(Press(977,601,382,62,dest.job?"Снять поручение":Job==null?"Взять поручение":"Сменить поручение",!dest.job,true,19))
                    Command("driver",dest.id,rev:Job?.id??0);
            }
        }

        void TravelProgress()
        {
            Fill(-left,-top,1440+2*left,810+2*top,EntryPalette.Background);
            YardCoop.DistrictArt(new Rect(126,65,1184,196),zone);
            Text(124,290,1115,35,"ВЫЛАЗКА    /    ПЕРЕХОД     ·     "+host.LoadingWorld,18,EntryPalette.Glyph(EntryPalette.Accent));
            Text(122,337,1151,73,PlaceName(zone),44,EntryPalette.Glyph(EntryPalette.Text));
            int region=map?.region??state.routes?.FirstOrDefault(r=>r.zone==zone)?.id??0;
            Text(126,406,1184,32,region>0 && region<=details.Length?details[region-1]:"Дорога от базы к месту задания.",17,EntryPalette.Glyph(EntryPalette.Secondary));
            float progress=view?.Progress??0;
            Fill(126,449,1184,5,EntryPalette.Panel);
            Fill(126,449,1184*Mathf.Clamp01(progress),5,EntryPalette.Accent);
            Text(126,464,917,43,view==null?"Связь с сервером":"Загрузка окружения",18,EntryPalette.Glyph(EntryPalette.Secondary));
            Text(1125,464,184,43,Mathf.FloorToInt(progress*100)+" %",18,EntryPalette.Glyph(EntryPalette.Text),Right);
        }

        void RegionObjective()
        {
            bool target=Job?.id==map.region;
            var goal=DistrictGoal(map.region);
            if(goal!=null && !target)
            {
                Text(42,72,306,27,"Контракт    /    "+goods[goal.goal].name,17,Amber);
                int held=0;
                if(stock?.zone==map.id && stock.bag!=null)
                    foreach(var item in stock.bag)
                        if(item.key==goal.goal && item.origin==goal.region && !item.brought && !item.issued && !item.Sealed)
                            held+=item.qty;
                string hint=held==0?Bindings.Hint("orders")+"   Задания":goal.count+held>=goal.required?"К выходу":"С собой "+held;
                Text(42,103,309,27,"Доставлено   "+goal.count+" / "+goal.required+"      "+hint,16,held>0?Mint:Paper);
                return;
            }
            Text(42,72,306,27,target?"Задание водителя":"Свободная вылазка",17,target?Amber:Hint);
            Text(42,103,309,27,target?"Вернись через выход этого района":Job!=null?"Цель · "+Job.name:Bindings.Hint("map")+"    Переходы и эвакуация",16,target?Mint:Paper);
        }

        void TransitList()
        {
            Text(956,419,336,37,"Пешие переходы",18,Paper);
            int i=0;
            foreach(var route in map.crossings)
            {
                float distance=Vector3.Distance(player.Pos,route.Pos);
                float y=461+i++*38;
                Text(956,y,199,32,route.name,16,Job?.id==route.id?Amber:Hint);
                Text(1155,y,137,32,Mathf.RoundToInt(distance)+" м",16,Paper,Right);
            }
            if(map.AutoExit)
            {
                var nearest=map.exits.OrderBy(e=>(player.Pos-e.Pos).sqrMagnitude).First();
                Text(956,614,222,34,nearest.name,16,Mint);
                Text(1171,614,122,34,Mathf.RoundToInt(Vector3.Distance(player.Pos,nearest.Pos))+" м",16,Mint,Right);
                return;
            }
            Text(956,614,239,34,"Бесплатный выход",16,Mint);
            Text(1171,614,122,34,Mathf.RoundToInt(Vector3.Distance(player.Pos,SectorGeometry.P(map.startX,0,map.startZ)))+" м",16,Mint,Right);
        }
    }
}

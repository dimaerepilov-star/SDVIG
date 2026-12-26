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

        void Workshop()
        {
            Fill(-left,76,327+left,670,Ink);
            Fill(1113,76,327+left,670,Ink);
            Fill(327,76,786,65,Glass);
            bool paid=Rack && state.manual;
            Text(352,86,482,43,PlatformPreview?"Примерка    /    "+ItemName(preview.key):
                Rack?(paid?"Мой черновик    /    ":"Общая сборка    /    ")+ItemName(state.rack[0].kind):"Общий стол снаряжения",20,Paper);
            if(Press(836,88,114,41,"Отмена",false,undoAt==Revision && undo!=null,15))Undo();
            if(Press(962,88,129,41,"Исходный вид",false,true,14))DefaultAngle();
            if(Rack)Assembly();else Accessories();
            if(Press(26,671,272,48,"Чертежи     "+state.library.Length+" / 12"))
            { planName="";deleteId=0;Open(Window.Plans); }
            bool equipped=Same(Parts,Rack?state.me.gear:state.me.pack,false);
            if(!Rack)Text(1141,477,266,44,"Личный комплект",17,Hint);
            var quote=state.quotes?.personal;
            bool priced=quote!=null && quote.revision==Revision && pending==null;
            string action=equipped?"Уже у вас":paid?(priced?"К оплате   "+Rubles.Format(quote.cost):"Получаем цену…"):
                Rack?"Взять сборку":"Взять рюкзак";
            if(PlatformPreview)action="Сначала установи основу";
            if(Press(1140,530,270,48,action,false,!PlatformPreview && !equipped && (!paid || priced),17))
            {
                if(paid){useCommon=false;Open(Window.Quote);}
                else Command("equip",rev:Revision,modern:Rack);
            }
            if(Press(1140,593,270,48,paid?"Открыть надетую сборку":"Вернуть личный на стол",false,!equipped && (!paid || state.me.gear[0].kind!="shift"),15))
                Command("reset",rev:Revision,modern:Rack);
            if(Press(1140,670,270,50,"Испытать на полигоне",true,!PlatformPreview,16))
                Command("range",rev:Revision,modern:Rack,take:true);
        }

        string ModuleName(string model,string key,int id)
        {
            if(string.IsNullOrEmpty(key))return "Пусто";
            if(id!=1 && id!=2 && id!=4)return ItemName(key);
            string series=model switch {
                "victoria"=>"ВК","compact"=>"КП","forsa"=>"ФР","ks-k"=>"КК","ks-m"=>"КМ",
                "granit"=>"ГР","rubezh"=>"РБ","ks-d"=>"ШТ","promyslovik"=>"ПР",_=>null};
            string label=key=="double"?"XL":ItemName(key);
            return series==null?label:series+" · "+label;
        }
        void Assembly()
        {
            Text(27,96,260,45,"Мастерская",26,Paper);
            var keys=PlatformPreview?WorkshopKeys():CampaignLibrary.Keys(state.rack);
            for(int i=0;i<catalog.slots.Length;i++)
            {
                var m=catalog.slots[i];float y=151+i*55;
                var r=new Rect(20,y,288,53);
                if(m.id==slot || r.Contains(mouse))Fill(20,y,288,53,slot==m.id?SelectBg:PanelBg);
                Text(32,y,145,53,m.name,15,slot==m.id?Amber:Hint);
                Text(161,y,134,53,ModuleName(keys[0],keys[m.id],m.id),m.id is 1 or 2 or 4?14:15,Paper,Right);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){slot=m.id;FitPreview(null);Sound("ui");}
            }
            Text(1140,96,276,45,"Характеристики",23,Paper);
            var s=state.rackStats;
            var t=preview?.preview?.Length>0?preview.stats:s;
            void Stat(int row,string title,float before,float after,string suffix="",bool reverse=false)
            {
                float y=145+row*42;
                bool differs=Mathf.Abs(before-after)>.001f;
                var tint=differs?(after>before^reverse?Mint:Salmon):Paper;
                PairText(1141,y,264,title,after.ToString("0.##")+suffix,tint,16);
                if(differs)Text(1141,y+23,265,18,"Было   "+before.ToString("0.##")+suffix,13,Hint,Right);
                else Fill(1140,y+36,266,1,Rule);
            }
            Stat(0,"Игровой урон",s.volleyDamage,t.volleyDamage);
            Stat(1,"Вместимость",s.magazine,t.magazine);
            Stat(2,"Темп",Mathf.Round(60000f/s.delay),Mathf.Round(60000f/t.delay)," / мин");
            Stat(3,"Смена",s.reloadTime,t.reloadTime," с",true);
            Stat(4,"Прицеливание",s.readyMs,t.readyMs," мс",true);
            Stat(5,"Поле зрения",s.fieldOfView,t.fieldOfView,"°");
            Stat(6,"Подъём",s.vertical,t.vertical," %",true);
            Stat(7,"Увод вбок",s.horizontal,t.horizontal," %",true);
            if(t.family!=null && goods.TryGetValue(t.family,out var family))
                Text(1141,481,266,38,family.name,17,Amber);
            Text(344,506,747,33,"Мышь    Повернуть              Колесо    Масштаб",14,Hint,Mid);
            Fill(327,548,786,198,Dark);
            var fits=state.fittings.Where(f=>f.slot==slot).ToArray();
            bool rows=fits.Length>5;
            int columns=rows?(fits.Length+1)/2:fits.Length;
            float w=738f/Mathf.Max(1,columns);
            for(int i=0;i<fits.Length;i++)
            {
                var f=fits[i];
                bool installed=(slot==0?state.rack[0].kind:keys[slot]??"")==f.key,chosen=preview==null?installed:preview.key==f.key;
                float x=351+w*(i%columns),y=552+44*(i/columns);
                string label=ModuleName(keys[0],f.key,slot);
                if(slot==4 && f.stats!=null)label+="  "+f.stats.magazine;
                if(rows && installed)label="•  "+label;
                if(Tab(x,y,w-5,rows?40:48,label,chosen,rows || slot==4?14:16))FitPreview(installed?null:f);
                if(!rows)Text(x,606,w-5,25,installed?"Установлено":!string.IsNullOrEmpty(f.reason)?"Недоступно":chosen?"Примерка":"",13,installed?Mint:Hint,Mid);
            }
            string key=preview?.key??keys[slot];
            string copy=preview?.reason;
            if(string.IsNullOrEmpty(copy))
            {
                var selected=Array.Find(catalog.variants,v=>v.key==key);
                copy=selected?.hint??"Дополнительный модуль можно оставить на складе.";
                if(slot is 1 or 2 or 4)copy="Для «"+ItemName(keys[0])+"». "+copy;
                if(PlatformPreview)copy="При смене платформы в черновике останется только штатный набор. Надетая сборка сохранится.";
                else if(preview?.preview?.Length>0)
                {
                    var removed=state.rack.Where(p=>p.id!=slot && !preview.preview.Contains(p.kind)).Select(p=>ItemName(p.kind)).ToArray();
                    if(removed.Length>0)copy+=" Снимутся "+string.Join(", ",removed)+".";
                }
            }
            Para(351,653,495,81,copy,16,!string.IsNullOrEmpty(preview?.reason)?Salmon:Hint);
            if(Press(857,655,229,54,string.IsNullOrEmpty(preview?.key) && preview!=null?"Снять":"Установить",true,
                preview?.preview?.Length>0 && pending==null))ConfirmFit();
        }

        static string Brief(string key)=>key switch
        {
            "spark"=>"Ремнаборы  +1","echo"=>"Сохранить  1 ед.",
            "flux"=>"Скорость  +2 %","cell"=>"Автоподбор  +10 см",
            "tide"=>"За ремонт  +4","shell"=>"Броня  +8",
            "arc"=>"За доставку  +2","stasis"=>"Броня  +16",_=>""
        };
        void Accessories()
        {
            Text(27,96,180,45,"Снаряжение",25,Paper);
            Text(204,96,92,45,state.bench.Length+" / "+catalog.limit,18,Hint,Right);
            for(int i=0;i<catalog.modules.Length;i++)
            {
                var m=catalog.modules[i];float y=151+i*61;
                bool locked=m.source!="" && !state.research.Contains(m.key);
                bool unique=state.bench.Any(p=>p.kind==m.key) && m.source!="";
                Text(30,y,217,27,m.name,17,locked?Muted:Paper);
                var area=new Rect(30,y,216,57);
                Text(30,y+26,209,25,locked?m.source:Brief(m.key),14,Hint);
                if(area.Contains(mouse))Banner(493,locked?"Контракт    "+m.source:m.hint,Amber);
                if(Press(250,y+6,47,40,"+",false,!locked&&!unique&&state.bench.Length<catalog.limit && pending==null,22))AddPart(m.key);
            }
            var s=state.specs;
            Text(1140,96,262,45,"Рюкзак",25,Paper);
            PairText(1141,160,264,"Броня","+"+s.armor,Paper,16);
            PairText(1141,202,264,"Ремнаборы",s.repairs.ToString(),Paper,16);
            PairText(1141,244,264,"За ремонт",(s.repair+state.baseLevel*4).ToString(),Paper,16);
            PairText(1141,286,264,"Скорость","+"+s.mobility+" %",Paper,16);
            PairText(1141,328,264,"Автоподбор",s.pickup+" см",Paper,16);
            PairText(1141,370,264,"Под защитой",s.saved.ToString(),Paper,16);
            PairText(1141,412,264,"За доставку","+"+s.haul,Paper,16);
            var parts=draft??state.bench;
            if(links)
            {
                var linked=new HashSet<int>{0};
                while(linked.Count<parts.Length)
                {
                    float closest=float.MaxValue;
                    Part from=null,to=null;
                    foreach(var a in parts)foreach(var b in parts)
                    {
                        if(!linked.Contains(a.id)||linked.Contains(b.id))continue;
                        float d=Vector3.Distance(Position(a),Position(b));
                        if(d<closest){from=a;to=b;closest=d;}
                    }
                    if(to==null)break;
                    Line(Project(pieces[from.id].position),Project(pieces[to.id].position),3,closest>catalog.reach?Salmon:Amber);
                    linked.Add(to.id);
                }
                foreach(var b in state.bonds)
                    if(pieces.ContainsKey(b.first)&&pieces.ContainsKey(b.second))
                    Line(Project(pieces[b.first].position),Project(pieces[b.second].position),5,Mint);
            }
            if(pieces.TryGetValue(selectedPart,out var item))
            {
                var pos=Project(item.position);
                var name=ItemName(parts.First(a=>a.id==selectedPart).kind);
                Fill(pos.x-63,pos.y+41,126,29,Glass);
                Text(pos.x-59,pos.y+41,118,29,name,14,invalid==null?Amber:Salmon,Mid);
            }
            if(remote!=null && Time.unscaledTime<remoteUntil)
            {
                var point=Project(display.TransformPoint(Position(remote)));
                Fill(point.x-65,point.y-15,130,30,Glass);
                Text(point.x-60,point.y-15,120,30,otherName,14,Aqua,Mid);
            }
            Text(355,526,728,33,invalid??Bindings.Hint("grab")+"  Перетащить   /   "+Bindings.Hint("orbit")+"  Повернуть   /   "+Bindings.Hint("zoomIn")+" и "+Bindings.Hint("zoomOut")+"  Масштаб",15,invalid==null?Hint:Salmon,Mid);
            Fill(327,576,786,170,Dark);
            if(Press(348,595,138,42,"Связи",links,true,16))links=!links;
            if(Press(496,595,112,42,"Ось   "+new[]{"Z","X","Y"}[axis],false,true,16))axis=(axis+1)%3;
            if(Press(618,595,83,42,"−15°",false,selectedPart>0))Adjust(-15);
            if(Press(709,595,83,42,"+15°",false,selectedPart>0))Adjust(15);
            if(Press(802,595,80,42,"− Z",false,selectedPart>0))Adjust(0,-.15f);
            if(Press(890,595,80,42,"+ Z",false,selectedPart>0))Adjust(0,.15f);
            if(Press(980,595,114,42,"Убрать",false,selectedPart>0,16))RemovePart();
            for(int i=0;i<catalog.pairs.Length;i++)
            {
                var pair=catalog.pairs[i];float x=350+i*250;
                bool linked=state.bonds.Any(b=>b.rule==i);
                Text(x,658,237,25,ItemName(pair.first)+" + "+ItemName(pair.second),14,linked?Mint:Hint);
                Text(x,688,237,22,pair.effect,14,linked?Mint:Muted);
            }
        }

        void Plans()
        {
            Sheet(236,44,968,706,Rack?"Чертежи мастерской":"Чертежи рюкзака");
            planName=Edit(270,151,522,48,"plan",planName,24);
            if(planName=="" && GUI.GetNameOfFocusedControl()!="plan")Text(284,153,395,42,"Название чертежа",17,Muted);
            if(Press(811,151,358,48,"Сохранить общую сборку",true,!string.IsNullOrWhiteSpace(planName)&&state.library.Length<12))
            {Command("save",text:planName,rev:Revision,modern:Rack);planName="";}
            int row=0;
            foreach(var p in state.library)
            {
                if((p.parts[0].kind!="core")!=Rack)continue;
                float y=214+row++*41;
                Text(271,y,322,38,p.title,17,Paper);Text(601,y,215,38,p.author,15,Hint);
                if(Press(826,y,158,36,"На стол",false,true,15)){Command("load",p.id,rev:Revision,modern:Rack);Open(Window.None);}
                if(Press(998,y,171,36,p.id==deleteId?"Подтвердить":"Удалить",false,true,15))
                {
                    if(deleteId==p.id){Command("removePlan",p.id);deleteId=0;}else deleteId=p.id;
                }
            }
            if(row==0)Text(270,247,856,58,"Здесь появятся сохранённые сборки смены.",18,Hint,Mid);
        }
    }
}

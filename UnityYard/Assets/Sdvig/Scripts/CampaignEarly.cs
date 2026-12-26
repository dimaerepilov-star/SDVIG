using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using P=Sdvig.Yard.EntryPalette;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal string tab07="overview",search07="",qty07="1";
        internal bool folded07,barter07;
        internal float width07=436;
        internal readonly List<EarlyLine> cart07=new(),inputs07=new();
        internal EarlyRequest request07;
        internal bool Inject07 {set=>atlasInjected=value && host.CampaignTesting;}
        internal Vector2 left07,right07,center07;
        Vector2 bottom07,detail07;
        string wallet07="0",cash07="0",purpose07="Вручную",item07="",project07="garage";
        internal string offer07="";
        internal int profile07;
        int priority07=1,category07;
        internal bool compare07;
        bool shared07,scheme07,quick07;
        readonly HashSet<string> foldedParts07=new();
        EarlyQuote previous07;
        EarlyLine drag07,hover07;
        string finished07;
        static readonly string[] tabs07={"trade","orders","make","needs","projects","factions"};
        static readonly string[] titles07={"Торговля","Мои заказы","Производство","Поиск и закупки","Проекты","Фракции"};
        static readonly string[] profiles07={"Минимальная стоимость","Максимальное качество","Только имеющиеся материалы","Распространённые компоненты","Пользовательский"};
        static readonly string[] codes07={"cheap","quality","stock","common","custom"};
        bool Typing07=>FocusedEntry?.StartsWith("ui07-")==true && page==Page.Base && window==Window.None;
        bool Needed07(string key)=>state?.early?.needs?.Any(n=>n.key==key && n.missing>0)==true;
        string Name07(string key)=>key!=null && goods.TryGetValue(key,out var d)?d.name:key??"—";
        static int Number07(string s)=>int.TryParse(s,out var n)?Math.Max(0,n):0;
        int Amount07=>Math.Max(1,Number07(qty07));
        EarlyQuote Quote07=>request07!=null && state.early?.quote?.op==request07.op?state.early.quote:null;
        bool Input07()
        {
            if(Typing07){if(host.KeyDown(KeyCode.Escape) || host.KeyDown(KeyCode.Return))unfocus=true;return true;}
            if(page!=Page.Base || window!=Window.None || state?.early?.projects==null)return false;
            if(tab07=="power" && host.KeyDown(KeyCode.Escape)){Open07("overview");return true;}
            if(tab07=="trade" && hover07!=null && Bindings.Down("quickMove")){Add07(hover07);quick07=Input.GetMouseButton(0);return true;}
            if((compare07 || drag07!=null || scheme07) && host.KeyDown(KeyCode.Escape))
            {compare07=scheme07=false;drag07=null;return true;}
            return false;
        }
        internal void Open07(string tab)
        {
            if(tab=="journal"){Open(Window.Map);fieldOrders=true;journalTab=5;return;}
            if(tab07!=tab)Changed07();
            if(page!=Page.Base || window!=Window.None)Go(Page.Base);
            depot=tab switch {"make"=>Depot.Craft,"projects"=>Depot.Projects,"trade" or "factions"=>Depot.Trade,_=>Depot.Overview};
            tab07=tab;left07=right07=center07=detail07=bottom07=Vector2.zero;
            compare07=scheme07=false;drag07=hover07=null;unfocus=true;
            if(tab=="factions")SetMerchant(merchant,2);
        }
        // Planning stays available from the base. The server verifies both desk and position again on commit.
        string Access07(string action)
        {
            if(state?.manual!=true || state.early?.projects==null)return null;
            if(action=="make" && (state.me.hubDesk!=HubStop.Workshop || !state.early.workshop))
                return "Подойдите к верстаку в мастерской";
            if(action is "cart" or "order" or "collect" or "refund" or "retry" or "search" or "supply" or "obtain")
                if(state.me.hubDesk!=HubStop.Vendor || !state.early.vendor)return "Подойдите к снабженцу";
            return null;
        }
        internal void Send07(EarlyRequest request,bool confirm=false)
        {
            if(stock==null)return;
            if(Access07(request.action) is string reason){Say(reason);return;}
            if(string.IsNullOrEmpty(request.op))request.op=Guid.NewGuid().ToString("N");
            if(confirm)
            {
                if(state.early?.quote?.op!=request.op || string.IsNullOrEmpty(state.early.quote.token))return;
                request.token=state.early.quote.token;
            }
            request07=request;
            net.Send(JsonUtility.ToJson(new Request{type="loot",id=zone,text="early",rev=stock.rev,
                stock=new Transfer{ver=stock.ver,box=stock.box,code=JsonUtility.ToJson(request)}}));
        }
        void Changed07()
        {
            if(request07?.action=="make" && Quote07 is {done:false} q)previous07=q;
            request07=null;
        }
        bool DeskVisible07=>!InField && page==Page.Base && state?.manual==true &&
            state.early?.projects!=null && tab07 is not ("factions" or "facilities");
        void Navigation07()
        {
            Fill(-left,-top,1440+2*left,76+top,P.Panel);
            AtlasText(40,0,155,76,"СДВИГ",25,P.Accent);
            for(int i=0;i<sectionKeys.Length;i++)
                if(AtlasButton(210+i*202,12,198,52,sectionNames[i]+"   "+KeyLabel(sectionKeys[i])))SelectSection(sectionKeys[i]);
            if(AtlasButton(1224,12,174,52,Name))Open(Window.Profile);
            Fill(-left,746,1440+2*left,64+top,P.Panel);
            if(AtlasButton(40,753,206,46,Bindings.Hint("home")+"    В хаб"))Command("home");
            if(AtlasButton(251,753,201,46,"Контракты"))Go(Page.Board);
            if(AtlasButton(458,753,193,46,"Мастерская"))Go(Page.Rack);
            if(AtlasButton(657,753,203,46,"Полигон"))Command("range");
            AtlasText(880,753,518,46,"Esc    Назад      /      "+KeyLabel(KeyCode.F1)+"    Управление",15,P.Secondary,Right);
        }
        void Desk07()
        {
            Fill(0,76,1440,670,P.Background);
            // Feedback shares the heading slot, so it scales and scrolls with the desk.
            if(window==Window.None && HasNotice)
                AtlasText(40,80,376,79,message,15,messageColor==Salmon?Salmon:P.Accent,Left,true);
            else AtlasText(40,92,370,52,"УЧАСТОК 17   /   "+(tab07=="overview"?"СВОДКА":tab07=="power"?"ЭНЕРГИЯ":"СНАБЖЕНИЕ"),23,P.Text);
            if(AtlasButton(430,98,165,40,"Сводка",tab07=="overview"))Open07("overview");
            if(AtlasButton(602,98,164,40,"Схема участка",scheme07)){Open07("projects");scheme07=true;}
            if(AtlasButton(773,98,157,40,"Склад"))Open(Window.Pack);
            AtlasText(938,98,462,40,"Касса "+Rubles.Format(state.balance)+"   /   У вас "+Rubles.Format(state.me.wallet),17,P.Accent,Right);
            for(int i=0;i<tabs07.Length;i++)
                if(AtlasButton(40+170*i,165,164,38,titles07[i],tab07==tabs07[i]))Open07(tabs07[i]);
            if(AtlasButton(1060,165,164,38,"Гараж"))Go(Page.Garage);
            if(AtlasButton(1230,165,168,38,"Журнал"))Open07("journal");
            if(stock?.zone!=0){AtlasText(45,235,880,50,"Синхронизация хранилищ…");return;}
            if(Quote07 is {done:true} q && finished07!=q.op)
            {
                finished07=q.op;
                if(request07.action=="cart")cart07.Clear();
                inputs07.RemoveAll(a=>a.code==(request07.action=="cart"?"input":request07.action));
                if(request07.action=="fund")cash07=wallet07="0";
            }
            switch(tab07)
            {
                case "trade":Trade07();break;
                case "orders":Orders07(false);break;
                case "needs":Needs07();break;
                case "make":Make07();break;
                case "power" when PowerAvailable08:Power08();break;
                default:Projects07();break;
            }
            FocusProbe07();
        }
        void Quantity07(float x,float y,float w)
        {
            AtlasText(x,y,82,36,"Количество",14,P.Secondary);
            string next=Edit(x+87,y,w-87,36,"ui07-qty",qty07,6);
            if(next!=qty07){qty07=new string(next.Where(char.IsDigit).ToArray());Changed07();}
        }
        void Add07(EarlyLine line)
        {
            var old=cart07.Find(l=>l.code==line.code && l.id==line.id && l.shared==line.shared);
            if(old==null){line.qty=Amount07;cart07.Add(line);}
            else old.qty=Math.Min(999999,old.qty+Amount07);
            Changed07();
        }
        void Need07(string key,int qty,string purpose,bool shared,int priority=1)
            =>Send07(new EarlyRequest{action="need",key=key,qty=qty,purpose=purpose,shared=shared,priority=priority});
        void Orders07(bool journal)
        {
            float x=journal?125:40,w=journal?1186:1358,y=journal?180:215;
            AtlasText(x,y,w-280,40,"ЛИЧНЫЕ ЗАКАЗЫ   /   "+(state.early.orders?.Length??0),18,P.Accent);
            string access=Access07("collect");
            if(!journal && AtlasButton(1065,210,310,40,"Открыть в журнале"))Open07("journal");
            if(!journal && access!=null)AtlasText(x+390,y,w-760,40,access,15,P.Secondary);
            y+=48;
            var orders=state.early.orders??Array.Empty<EarlyOrder>();
            bottom07=AtlasBegin(new Rect(x,y,w,710-y),bottom07,new Rect(0,0,w,orders.Length*116));
            int i=0;
            foreach(var o in orders)
            {
                float t=116*i++;
                Fill(0,t,w,110,P.Panel);
                AtlasText(12,t+3,w*.5f,32,"№ "+o.id+"   /   "+Name07(o.key)+"   /   "+o.status,18,P.Accent);
                AtlasText(12,t+36,w-30,31,"Цена "+Rubles.Format(o.price)+"     Аванс "+Rubles.Format(o.advance)+"     Зачёт "+Rubles.Format(o.credit)+"     Осталось "+Rubles.Format(o.due));
                string source=string.IsNullOrEmpty(o.source)?"":o.source+"    /    ";
                AtlasText(12,t+69,w-30,32,source+o.reason,15,o.refundOnly?P.Accent:P.Secondary);
                if(journal)continue;
                void Act(string action,string title,int index)
                {
                    if(AtlasButton(w-175*(index+1),t+3,168,32,title,false,access==null))Send07(new EarlyRequest{action=action,id=o.id,shop=o.shop});
                }
                if(o.refundOnly){Act("refund","Вернуть аванс",1);continue;}
                if(o.status=="Поставка сорвана" && !o.searching)
                {
                    if(o.canRetry)Act("retry","Повторить",0);
                    Act("refund","Вернуть аванс",1);
                    if(o.canSearch)Act("search","Поиск груза",2);
                }
                if(o.status=="Готов к получению")Act("collect","Получить",0);
            }
            AtlasEnd(ref bottom07);
            if(orders.Length==0)AtlasText(x,y,w,55,"Личных заказов пока нет",17,P.Secondary);
            if(!journal && access==null && Quote07 is {done:false} issue)AtlasText(x+390,y-48,w-760,40,issue.error,15,P.Accent);
        }
        void Trade07()
        {
            var contacts=state.factions?.contacts;
            if(contacts==null || contacts.Length==0){AtlasText(45,235,800,45,"Синхронизация цен…");return;}
            merchant=Mathf.Clamp(merchant,0,contacts.Length-1);
            for(int i=0;i<contacts.Length;i++)
                if(AtlasButton(40+i*210,210,204,38,contacts[i].title,i==merchant) && i!=merchant)
                {
                    SetMerchant(i);cart07.Clear();inputs07.RemoveAll(a=>a.code=="input");offer07="";Changed07();
                    right07=center07=left07=Vector2.zero;
                }
            var side=contacts[merchant];
            Observe07(side);
            if(AtlasButton(1250,210,148,38,folded07?"О торговце":"Свернуть"))folded07=!folded07;
            if(!folded07)
            {
                Fill(886,210,38,38,P.Line);
                AtlasText(886,210,38,38,side.name?.FirstOrDefault().ToString(),19,P.Accent,Mid);
                AtlasText(931,209,309,20,side.name+"   /   "+side.level+"   "+side.score,15);
                AtlasText(931,228,309,20,side.interest,13,P.Secondary);
            }
            float l=720-width07/2,r=720+width07/2;
            Quantity07(40,258,208);
            if(AtlasButton(256,258,l-264,36,"Очистить",false,cart07.Count>0 || inputs07.Any(a=>a.code=="input"))){cart07.Clear();inputs07.RemoveAll(a=>a.code=="input");Changed07();}
            if(AtlasButton(578,257,64,36,"−",false,width07>356))width07-=40;
            AtlasText(642,257,116,36,"Корзина",17,P.Accent,Mid);
            if(AtlasButton(758,257,64,36,"+",false,width07<556))width07+=40;
            if(AtlasButton(r+8,258,154,36,barter07?"Все товары":"Бартер",barter07)){barter07=!barter07;right07=Vector2.zero;}
            if(AtlasButton(r+170,258,1398-r-170,36,compare07?"Ассортимент":"Сравнить цены",compare07))compare07=!compare07;
            var offers=side.offers??Array.Empty<TradeLot>();
            var bids=side.bids??Array.Empty<TradeLot>();
            var selected=offers.FirstOrDefault(o=>o.code==offer07 && (!barter07 || o.needs?.Length>0))??offers.FirstOrDefault(o=>!barter07 || o.needs?.Length>0);
            AtlasText(40,295,l-48,31,"Личный схрон   /   "+Bindings.Hint("quickMove")+"  Быстрый перенос",15,P.Secondary);
            AtlasText(r+8,295,1390-r,31,"Предложение   /   «…» условия и заказ",15,P.Secondary);
            if(Event.current.type==EventType.Repaint)hover07=null;
            void Lots(TradeLot[] lots,bool sell,float x,float w,ref Vector2 scroll)
            {
                var view=new Rect(x,327,w,323);
                int columns=sell?2:1;
                float cell=w/columns;
                scroll=AtlasBegin(view,scroll,new Rect(0,0,w,((lots.Length+columns-1)/columns)*54));
                int index=0;
                foreach(var a in lots)
                {
                    float y=54*(index/columns),column=(index%columns)*cell;
                    index++;
                    var line=new EarlyLine{code=sell?"":a.code,id=sell?a.id:0,qty=1,price=a.price,left=a.left};
                    var area=new Rect(column,y,cell-52,50);
                    bool hot=GUI.enabled && view.Contains(mouse) && area.Contains(mouse-atlasOffset);
                    Fill(column,y,cell-52,50,hot?P.Line:P.Panel);
                    if(goods.TryGetValue(a.key,out var icon))Icon(column+23,y+25,39,icon);
                    AtlasText(column+46,y,cell-104,26,(Needed07(a.key)?"+   ":"")+Name07(a.key)+"  ×"+a.qty,15);
                    AtlasText(column+46,y+24,cell-104,24,sell?"Выкуп   "+Rubles.Format(a.price):
                        (a.needs?.Length>0?"Обмен":Rubles.Format(a.price))+"   /   "+(!a.open?"Закрыто":a.left>0?"Доступно "+a.left:a.orderable?"Под заказ":"Нет поставки"),14,P.Accent);
                    if(AtlasButton(column+cell-49,y,46,50,"…",false,!sell || offers.Any(b=>b.key==a.key)))
                    {offer07=sell?offers.FirstOrDefault(b=>b.key==a.key)?.code:a.code;compare07=true;detail07=Vector2.zero;}
                    if(!hot)continue;
                    hover07=line;
                    if(AtlasEvent==EventType.MouseDown && Event.current.button==0)
                    {
                        GUI.FocusControl(null);drag07=quick07?null:line;quick07=false;Event.current.Use();
                    }
                    else if(AtlasEvent==EventType.MouseUp && drag07!=null && drag07.code==line.code && drag07.id==line.id)
                    {Add07(line);drag07=null;Event.current.Use();}
                }
                AtlasEnd(ref scroll);
                if(lots.Length==0)AtlasText(x,335,w,55,sell?"Нет вещей для выкупа":"Нет предложений",16,P.Secondary);
            }
            Lots(bids,true,40,l-48,ref left07);
            if(compare07 && selected!=null)Compare07(selected,r+8,1390-r);
            else Lots(barter07?offers.Where(a=>a.needs?.Length>0).ToArray():offers,false,r+8,1390-r,ref right07);
            if(drag07!=null && AtlasEvent==EventType.MouseUp)
            {
                if(new Rect(l,297,width07,356).Contains(mouse))Add07(drag07);
                drag07=null;
            }
            if(drag07!=null)AtlasText(mouse.x+12,mouse.y,120,28,"+ "+Amount07,18,P.Accent);
            var q=Quote07;
            center07=AtlasBegin(new Rect(l,299,width07,208),center07,new Rect(0,0,width07,cart07.Count*54));
            foreach(var a in cart07.ToArray())
            {
                float y=cart07.IndexOf(a)*54;
                var lot=a.id>0?bids.FirstOrDefault(b=>b.id==a.id):offers.FirstOrDefault(b=>b.code==a.code);
                bool changed=lot==null || a.price!=lot.price || a.left!=lot.left || (a.id==0 && (!lot.open || lot.left<a.qty));
                Fill(0,y,width07,50,changed?P.Line:P.Panel);
                AtlasText(7,y,width07-161,25,(changed?"!   ":"")+(a.id>0?"− ":"+ ")+Name07(lot?.key??a.code),15,changed?P.Accent:P.Text);
                string delta=lot==null?"Недоступно":a.price!=lot.price?Rubles.Format(a.price)+" → "+Rubles.Format(lot.price):
                    Rubles.Format(lot.price)+(changed?"   /   доступно "+(lot.open?lot.left:0):"");
                AtlasText(7,y+24,width07-161,24,delta+"   × "+a.qty,14,P.Accent);
                if(AtlasButton(width07-151,y,45,50,"−",false,a.qty>1)){a.qty--;Changed07();}
                if(AtlasButton(width07-101,y,45,50,"+")){a.qty++;Changed07();}
                if(AtlasButton(width07-51,y,50,50,"×")){cart07.Remove(a);if(lot?.needs?.Length>0)inputs07.RemoveAll(b=>b.code=="input");Changed07();}
            }
            AtlasEnd(ref center07);
            if(cart07.Count==0 && q==null)AtlasText(l,340,width07,60,"Перетащите вещь сюда или нажмите на неё",16,P.Secondary,Mid);
            var order=request07?.action=="order" && q!=null && !q.done;
            Summary07(l,512,width07,order?request07:new EarlyRequest{action="cart",shop=merchant,
                lines=cart07.Concat(inputs07.Where(i=>i.code=="input")).ToArray()},order || cart07.Count>0);
            if(order && AtlasButton(42,670,l-52,43,"Отменить заказ до оплаты"))Changed07();
            if(!order && cart07.Any(a=>offers.Any(b=>b.code==a.code && b.needs?.Length>0)) &&
                AtlasButton(42,670,l-52,43,"Подобрать для обмена   /   выбрано "+inputs07.Where(a=>a.code=="input").Sum(a=>a.qty)))AutoCart07();
        }
        void Summary07(float x,float y,float w,EarlyRequest draft,bool enabled)
        {
            var q=request07?.action==draft.action?Quote07:null;
            bool confirm=q!=null && !q.done && !string.IsNullOrEmpty(q.token);
            if(q!=null)
            {
                string breakdown=draft.action switch {
                    "fund"=>"Кошелёк   "+Rubles.Format(request07.wallet)+"     Касса   "+Rubles.Format(request07.cash),
                    "make"=>"Стоимость партии   "+Rubles.Format(catalog.recipes.FirstOrDefault(a=>a.key==draft.key)?.cost??0),
                    "order"=>"Аванс   "+Rubles.Format(q.buy)+"     Остаток   "+Rubles.Format((q.lines?.FirstOrDefault()?.price??0)-q.buy),
                    _=>"Покупка   "+Rubles.Format(q.buy)+"      Продажа   "+Rubles.Format(q.sell)};
                AtlasText(x,y,w,26,breakdown,15);
                string netAmount=draft.action is "cart" or "order"?(q.buy>=q.sell?"К оплате   ":"К получению   ")+Rubles.Format(Math.Abs(q.buy-q.sell))+"    •    ":"";
                AtlasText(x,y+26,w,27,netAmount+"Кошелёк "+Rubles.Format(q.wallet),16,P.Accent);
                AtlasText(x,y+53,w,25,"Свободно   /   схрон "+q.personalFree+"     склад "+q.sharedFree+"     касса "+Rubles.Format(q.cash),14,P.Secondary);
                if(draft.action=="make" && q.qty>0)AtlasText(x,y+78,w,24,"Партия ×"+q.qty+"   /   качество "+q.quality+(q.quality<40?" • брак":"")+"    /   износ "+q.wear,15,P.Accent);
                string feedback=q.done?"Выполнено":q.error;
                if(string.IsNullOrEmpty(feedback) && q.lines!=null && draft.action is "make" or "fund")
                    feedback="Материалы   /   схрон "+q.lines.Where(a=>!a.shared).Sum(a=>a.qty)+"   •   склад "+q.lines.Where(a=>a.shared).Sum(a=>a.qty);
                AtlasText(x,y+103,w,50,feedback,14,P.Accent,Left,true);
            }
            string access=Access07(draft.action);
            enabled&=access==null;
            string title=confirm?(draft.action=="make"?"Подтвердить ×"+q.qty:draft.action=="order"?"Внести аванс":"Подтвердить итог"):"Рассчитать";
            if(AtlasButton(x,672,w,50,access??title,enabled,enabled))
            {
                if(confirm)Send07(request07,true);
                else Send07(draft);
            }
        }
        readonly Dictionary<string,List<(DateTime at,int price)>> prices07=new();
        void Observe07(Side side)
        {
            foreach(var a in side.offers??Array.Empty<TradeLot>())
            {
                if(string.IsNullOrEmpty(a.code))continue;
                if(!prices07.TryGetValue(a.code,out var history))prices07[a.code]=history=new();
                if(history.Count==0 || history[^1].price!=a.price || (DateTime.Now-history[^1].at).TotalMinutes>=5)
                {
                    history.Add((DateTime.Now,a.price));
                    if(history.Count>20)history.RemoveAt(0);
                }
            }
        }
        void Compare07(TradeLot lot,float x,float w)
        {
            var needs=lot.needs??Array.Empty<Ingredient>();
            var candidates=Materials07(needs.Select(n=>n.key),8).ToArray();
            detail07=AtlasBegin(new Rect(x,327,w,323),detail07,new Rect(0,0,w,395+(lot.left<=0?46:0)+needs.Length*45+candidates.Length*40));
            AtlasText(0,0,w,28,Name07(lot.key)+"  ×"+lot.qty+"   /   "+Rubles.Format(lot.price),17,P.Accent);
            AtlasText(0,30,w,25,"Запас "+(lot.stock<0?"личный":lot.stock.ToString())+"    •    Лимит "+lot.limit+"    •    Требуется репутация "+lot.rank,14);
            string blocked=!lot.open?"Недостаточно репутации":lot.left>0?null:!lot.orderable?"Заказ недоступен":Access07("order");
            if(AtlasButton(0,59,w,36,blocked??(lot.left>0?"В корзину":"Заказать   /   аванс 25%"),false,blocked==null))
            {
                if(lot.left>0)Add07(new EarlyLine{code=lot.code,price=lot.price,left=lot.left});
                else Send07(new EarlyRequest{action="order",shop=merchant,key=lot.code});
            }
            var side=state.factions.contacts[merchant];
            AtlasText(0,98,w,24,"Спрос "+side.demand+"   /   репутация "+side.score+"   /   бюджет "+Rubles.Format(side.budget),14,P.Secondary);
            float y=126;
            if(lot.left<=0)
            {
                string reason=lot.orderable?"Источник   /   "+lot.orderSource:lot.orderReason;
                if(!string.IsNullOrEmpty(reason))
                {
                    AtlasText(0,y,w,42,reason,14,P.Accent,Left,true);
                    y+=46;
                }
            }
            foreach(var n in needs)
            {
                int count=candidates.Where(c=>c.item.key==n.key).Sum(c=>c.count);
                AtlasText(0,y,w-108,40,Name07(n.key)+"   "+count+" / "+n.qty*Amount07,15);
                if(AtlasButton(w-106,y,106,38,"В поиск",false,count<n.qty*Amount07))
                    Need07(n.key,n.qty*Amount07,"Обмен • "+Name07(lot.key),shared07);
                y+=45;
            }
            if(needs.Length>0)
            {
                if(AtlasButton(0,y,w,34,"Подобрать для всей корзины"))AutoCart07();
                y+=40;
                foreach(var c in candidates){Material07(c,w,y,"input");y+=40;}
            }
            AtlasText(0,y,w,29,"ЦЕНЫ   /   продажа и выкуп",15,P.Accent);y+=30;
            foreach(var s in state.factions.contacts)
            {
                var a=s.offers?.FirstOrDefault(t=>t.key==lot.key);
                var b=s.bids?.FirstOrDefault(t=>t.key==lot.key);
                if(a==null && b==null)continue;
                bool stale=a!=null && s!=state.factions.contacts[merchant];
                string price=a==null?"—":!stale?Rubles.Format(a.price):
                    prices07.TryGetValue(a.code,out var seen)?Rubles.Format(seen[^1].price)+" * "+seen[^1].at.ToString("dd.MM HH:mm"):"нет данных";
                AtlasText(0,y,w,25,s.title+"    "+price+"  /  "+(b==null || stale?"—":Rubles.Format(b.price)),14);
                y+=26;
            }
            if(prices07.TryGetValue(lot.code,out var h))
            {
                string last=h.Count>1?"    /    ранее "+Rubles.Format(h[^2].price):"";
                AtlasText(0,y,w,23,"* Прошлый визит   /   "+h[^1].at.ToString("dd.MM HH:mm")+last,13,P.Secondary);
                y+=27;
                int max=Math.Max(1,h.Max(t=>t.price));
                for(int i=0;i<h.Count;i++)
                {
                    float height=40f*h[i].price/max;
                    Fill(i*w/h.Count,y+44-height,Math.Min(24,w/h.Count-1),height,P.Accent);
                }
            }
            AtlasEnd(ref detail07);
        }
        IEnumerable<(Find item,bool shared,int count)> Materials07(IEnumerable<string> keys,int permission)
        {
            foreach(bool shared in new[]{false,true})
            {
                if(shared && stock.storage!=null && (stock.storage.rights&permission)==0 && !stock.storage.admin)continue;
                foreach(var f in (shared?stock.items:stock.personal)??Array.Empty<Find>())
                {
                    if(!keys.Contains(f.key) || f.issued || f.Sealed || stock.storage?.locked?.Contains(f.id)==true || stock.pinned?.Contains(f.id)==true)continue;
                    int count=f.qty-(stock.storage?.reserved?.FirstOrDefault(r=>r.id==f.id)?.qty??0);
                    if(count>0)yield return (f,shared,count);
                }
            }
        }
        // Only a live preview for this recipe describes the proposed debit.
        EarlyQuote MakePreview07=>request07?.action=="make" && request07.key==making &&
            Quote07 is {done:false,qty:>0,lines:{Length:>0}} q && !string.IsNullOrEmpty(q.token)?q:null;
        internal int DisplayedBatch07=>MakePreview07?.qty??Amount07;
        internal int DisplayedQty07(int id,bool shared)
        {
            if(MakePreview07 is {} q)return q.lines.Where(a=>a.id==id && a.shared==shared).Sum(a=>a.qty);
            return profile07==4?inputs07.FirstOrDefault(a=>a.code=="make" && a.id==id && a.shared==shared)?.qty??0:0;
        }
        void Material07((Find item,bool shared,int count) c,float w,float y,string code)
        {
            bool Matches(EarlyLine a)=>a.id==c.item.id && a.shared==c.shared && a.code==code;
            int amount=code=="make"?DisplayedQty07(c.item.id,c.shared):inputs07.FirstOrDefault(Matches)?.qty??0;
            string label=(c.shared?"Склад":"Схрон")+"  #"+c.item.id+"  "+Name07(c.item.key)+"   "+amount+" / "+c.count;
            AtlasText(0,y,w-88,36,label,14,amount>0?P.Accent:P.Text);
            bool less=AtlasButton(w-85,y,40,36,"−",false,amount>0);
            bool more=AtlasButton(w-42,y,42,36,"+",false,amount<c.count);
            if(!less && !more)return;
            if(code=="make")
            {
                // Editing an automatic selection starts with the quantities shown, not the previous manual draft.
                if(MakePreview07 is {} preview)
                {
                    inputs07.RemoveAll(a=>a.code=="make");
                    foreach(var line in preview.lines)
                        inputs07.Add(new EarlyLine{code="make",id=line.id,shared=line.shared,qty=line.qty});
                    qty07=preview.qty.ToString();
                }
                profile07=4;
            }
            inputs07.RemoveAll(Matches);
            amount+=more?1:-1;
            if(amount>0)inputs07.Add(new EarlyLine{code=code,id=c.item.id,shared=c.shared,qty=amount});
            Changed07();
        }
        void AutoCart07()
        {
            inputs07.RemoveAll(a=>a.code=="input");
            var needs=cart07.Where(a=>a.id==0).SelectMany(a=>
                (state.factions.contacts[merchant].offers.FirstOrDefault(b=>b.code==a.code)?.needs??Array.Empty<Ingredient>())
                .Select(n=>(n.key,qty:n.qty*a.qty)));
            foreach(var group in needs.GroupBy(n=>n.key))
            {
                int left=group.Sum(n=>n.qty);
                foreach(var c in Materials07(new[]{group.Key},8))
                {
                    int take=Math.Min(left,c.count-cart07.Where(l=>l.id==c.item.id).Sum(l=>l.qty));
                    if(take<=0)continue;
                    inputs07.Add(new EarlyLine{code="input",id=c.item.id,shared=c.shared,qty=take});
                    left-=take;
                    if(left==0)break;
                }
            }
            Changed07();
        }
        void Needs07()
        {
            if(AtlasButton(40,217,169,38,"Личный",!shared07))shared07=false;
            if(AtlasButton(215,217,169,38,"Общий",shared07))shared07=true;
            Quantity07(410,217,206);
            purpose07=Edit(630,217,280,36,"ui07-purpose",purpose07,76);
            AtlasText(918,217,158,36,"Приоритет   "+priority07);
            if(AtlasButton(1080,217,44,36,"−",false,priority07>0))priority07--;
            if(AtlasButton(1130,217,44,36,"+",false,priority07<100))priority07++;
            bool canAdd=item07!="" && purpose07.Trim()!="";
            if(AtlasButton(1180,217,218,36,"Добавить",canAdd,canAdd))
                Need07(item07,Amount07,purpose07,shared07,priority07);
            search07=Edit(40,269,342,36,"ui07-search",search07,60);
            var choices=goods.Values.Where(d=>d.name.IndexOf(search07,StringComparison.OrdinalIgnoreCase)>=0).OrderBy(d=>d.name).ToArray();
            left07=AtlasBegin(new Rect(40,310,342,405),left07,new Rect(0,0,342,choices.Length*39));
            for(int i=0;i<choices.Length;i++)if(AtlasButton(0,i*39,342,36,choices[i].name,item07==choices[i].key))item07=choices[i].key;
            AtlasEnd(ref left07);
            AtlasText(410,269,965,36,"Назначение     /     доступно • нужно • не хватает     /     приоритет",16,P.Accent);
            var list=(state.early.needs??Array.Empty<EarlyNeed>()).Where(n=>n.shared==shared07).ToArray();
            right07=AtlasBegin(new Rect(410,310,988,405),right07,new Rect(0,0,988,list.Length*66));
            for(int i=0;i<list.Length;i++)
            {
                var n=list[i];float y=i*66;
                AtlasText(0,y,500,29,Name07(n.key)+"   /   "+n.purpose,16);
                AtlasText(0,y+29,490,28,(n.qty-n.missing)+" из "+n.qty+"    •    дефицит "+n.missing+"    •    приоритет "+n.priority,15,P.Secondary);
                if(AtlasButton(502,y,124,50,"Изменить")){item07=n.key;purpose07=n.purpose;priority07=n.priority;qty07=n.qty.ToString();}
                if(AtlasButton(634,y,114,50,"Выше",false,n.priority<100))Need07(n.key,n.qty,n.purpose,n.shared,n.priority+1);
                if(AtlasButton(754,y,114,50,"Ниже",false,n.priority>0))Need07(n.key,n.qty,n.purpose,n.shared,n.priority-1);
                if(AtlasButton(874,y,110,50,"Убрать"))Need07(n.key,0,n.purpose,n.shared);
            }
            AtlasEnd(ref right07);
        }
        void Make07()
        {
            string next=Edit(40,215,342,36,"ui07-recipe",search07,60);
            if(search07!=next){search07=next;left07=Vector2.zero;}
            var categories=new[]{"Все","Детали","Снаряжение"};
            for(int i=0;i<categories.Length;i++)
                if(AtlasButton(40+115*i,262,111,39,categories[i],category07==i)){category07=i;left07=Vector2.zero;}
            bool Component(Recipe recipe)=>recipe.key is "fasteners" or "lampUnit";
            var recipes=catalog.recipes.Where(a=>!a.project && (category07==0 || Component(a)==(category07==1)) &&
                a.name.IndexOf(search07,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            left07=AtlasBegin(new Rect(40,314,342,400),left07,new Rect(0,0,342,recipes.Length*52));
            for(int i=0;i<recipes.Length;i++)
            {
                var a=recipes[i];
                if(AtlasButton(0,i*52,342,48,a.name,making==a.key))
                {making=a.key;inputs07.RemoveAll(v=>v.code=="make");center07=Vector2.zero;Changed07();}
            }
            AtlasEnd(ref left07);
            var recipe=recipes.FirstOrDefault(a=>a.key==making)??recipes.FirstOrDefault();
            if(recipe==null){AtlasText(402,215,540,42,"Подходящих рецептов нет");return;}
            if(making!=recipe.key){making=recipe.key;Changed07();inputs07.RemoveAll(v=>v.code=="make");}
            Quantity07(1050,215,338);
            AtlasText(404,215,610,40,recipe.name+"    /    "+recipe.seconds+" с    •    "+Rubles.Format(recipe.cost),19,P.Accent);
            if(AtlasButton(404,263,338,38,profiles07[profile07]+"    ›"))
            {
                profile07=(profile07+1)%profiles07.Length;
                inputs07.RemoveAll(a=>a.code=="make");
                Changed07();
            }
            if(AtlasButton(750,263,250,38,shared07?"В общий поиск":"В личный поиск",shared07))shared07=!shared07;
            var needs=recipe.needs??Array.Empty<Ingredient>();
            var candidates=Materials07(needs.Select(a=>a.key),4).ToArray();
            float Height(Ingredient n)=>foldedParts07.Contains(n.key)?52:108+candidates.Count(c=>c.item.key==n.key)*40;
            center07=AtlasBegin(new Rect(404,314,596,400),center07,new Rect(0,0,596,needs.Sum(Height)));
            float y=0;
            foreach(var part in needs)
            {
                int count=candidates.Where(c=>c.item.key==part.key).Sum(c=>c.count);
                int total=part.qty*DisplayedBatch07;
                bool folded=foldedParts07.Contains(part.key);
                if(AtlasButton(0,y,430,45,(folded?"+   ":"−   ")+Name07(part.key)+"    "+count+" / "+total,folded))
                {
                    if(folded)foldedParts07.Remove(part.key);else foldedParts07.Add(part.key);
                }
                if(AtlasButton(437,y,158,45,"В поиск",false,count<total))Need07(part.key,total,"Рецепт • "+recipe.name,shared07);
                y+=52;
                if(folded)continue;
                string source=Source(part.key);
                AtlasText(0,y,592,51,source!=""?source:goods.TryGetValue(part.key,out var def)?def.area:"",14,P.Secondary,Left,true);
                y+=56;
                foreach(var c in candidates.Where(c=>c.item.key==part.key))
                {
                    Material07(c,595,y,"make");
                    y+=40;
                }
            }
            AtlasEnd(ref center07);
            AtlasText(1022,265,366,46,"Инструмент   /   "+state.early.durability+"     •     Брак ниже 40",15,P.Accent);
            AtlasText(1022,312,366,75,recipe.effect,15,P.Text,Left,true);
            if(state.making is {qty:>0} running)
                AtlasText(1022,390,366,58,(BatchPaused08?"Пауза • нет питания\n":"")+Name07(running.key)+" ×"+running.qty+"   /   "+Mathf.CeilToInt(BatchLeft08)+" с",16,P.Accent,Left,true);
            else if(previous07 is {qty:>0} old)
                AtlasText(1022,395,366,60,"Ранее   /   качество "+old.quality+"    износ "+old.wear+"    ×"+old.qty,14,P.Secondary);
            var selected=inputs07.Where(a=>a.code=="make").ToArray();
            if(DisplayedBatch07!=Amount07)
                AtlasText(1022,450,365,45,"Запрошено ×"+Amount07+"    /    доступно ×"+DisplayedBatch07,15,P.Accent);
            else if(profile07==4 && selected.Length==0)AtlasText(1022,450,365,45,"Выберите материалы кнопками +",15,P.Accent);
            Summary07(1022,506,366,new EarlyRequest{action="make",key=making,qty=Amount07,purpose=codes07[profile07],
                lines=profile07==4?selected:Array.Empty<EarlyLine>()},state.making?.qty is not >0 && (profile07!=4 || selected.Length>0));
        }
        bool PowerAvailable08=>state.full08?.rooms is {Length:>0};
        bool diagram08;
        void Power08()
        {
            var grid=state.full08;
            AtlasText(40,212,1030,34,"ЭЛЕКТРОЩИТ    /    Генератор "+grid.level+"    •    Выработка "+grid.capacity.ToString("0.#")+" кВт    •    Нагрузка "+grid.load+" из "+grid.available.ToString("0.#")+" кВт",18,P.Accent);
            string battery=grid.battery?"АКБ "+grid.charge.ToString("0.0")+" кВт·ч"+(grid.load>grid.capacity?"    /    Осталось ≈ "+(grid.charge/(grid.load-grid.capacity)).ToString("0.0")+" ч":""):"Без АКБ";
            string solar=grid.solar?"    •    Панели "+grid.solarKw.ToString("0.0")+" кВт":"";
            AtlasText(40,246,1030,29,battery+solar+"    •    Внешняя сеть "+(grid.grid?"подключена":"отключена")+"    •    Водопровод "+(grid.water?"работает":"отключён"),15,P.Secondary);
            if(AtlasButton(1080,218,317,44,diagram08?"Списком":"Схема подключения"))
            {diagram08=!diagram08;left07=Vector2.zero;}
            string status=state.making is {qty:>0} running?
                (grid.paused?"Пауза • включите мастерскую":"В работе")+"    /    "+Name07(running.key)+" ×"+running.qty+"    /    "+Mathf.CeilToInt(BatchLeft08)+" с":
                "При перегрузке первым отключается последнее подключённое помещение.";
            AtlasText(40,275,1357,32,Quote07?.error is {Length:>0} error?error:status,16,P.Secondary);
            var rooms=grid.rooms;
            left07=AtlasBegin(new Rect(40,310,1357,423),left07,new Rect(0,0,1357,diagram08?(rooms.Length+1)/2*138:rooms.Length*65));
            for(int i=0;i<rooms.Length;i++)
            {
                var room=rooms[i];
                float x=diagram08?i%2*686:0,y=diagram08?i/2*138:i*65;
                float w=diagram08?671:1357;
                Fill(x,y,w,diagram08?130:61,P.Panel);
                Fill(x,y,5,diagram08?130:61,room.on?P.Accent:P.Line);
                AtlasText(x+20,y,diagram08?390:491,61,room.name+"    /    "+room.kw+" кВт",18,P.Text);
                if(diagram08)
                {
                    Fill(677,y,3,138,P.Line);
                    Fill(i%2==0?671:680,y+30,6,3,room.on?P.Accent:P.Line);
                }
                string off=string.IsNullOrEmpty(room.reason)?"Отключено":"Отключено • "+room.reason;
                AtlasText(x+(diagram08?20:520),y+(diagram08?60:0),540,61,room.on?"Подключено    •    Очередь "+room.order:off,16,room.on?P.Accent:P.Secondary,Left,true);
                bool overload=!room.on && grid.load+room.kw>grid.available;
                if(AtlasButton(x+w-267,y+10,250,45,!grid.canSwitch?"Только у щита":room.on?"Отключить":overload?"Включить • перегрузка":"Включить",false,grid.canSwitch))
                    Send07(new EarlyRequest{action="power",key=room.key,shared=!room.on});
            }
            AtlasEnd(ref left07);
        }
        void Projects07()
        {
            var projects=state.early.projects;
            if(tab07 is "overview" or "power" || scheme07)
            {
                AtlasText(40,218,406,44,scheme07?"СХЕМА УЧАСТКА    /    Выберите объект":"СВОДКА    /    Активных заказов "+(state.early.orders?.Count(o=>o.status!="Заказ закрыт")??0),18,P.Accent);
                if(PowerAvailable08 && AtlasButton(454,218,239,44,"Электрощит"))Open07("power");
                if(!scheme07 && AtlasButton(1060,218,337,44,"Открыть схему",true)){Open07("projects");scheme07=true;}
                if(AtlasButton(704,218,344,44,"Мастерская и расширение складов"))Open07("facilities");
                left07=AtlasBegin(new Rect(40,288,1357,445),left07,new Rect(0,0,1357,(projects.Length+2)/3*196));
                for(int i=0;i<projects.Length;i++)
                {
                    var p=projects[i];float x=i%3*455,y=i/3*196;
                    if(scheme07)
                    {
                        if(i%3<2)Fill(x+444,y+88,11,4,P.Accent);
                        if(i+3<projects.Length)Fill(x+220,y+180,4,16,P.Accent);
                    }
                    Fill(x,y,444,180,P.Panel);
                    AtlasText(x+14,y+4,412,39,p.name+"    /    ур. "+p.level,19,P.Text);
                    AtlasText(x+14,y+46,412,32,Progress07(p),17,P.Accent);
                    AtlasText(x+14,y+80,412,30,Rubles.Format(p.paid)+"   /   "+Rubles.Format(p.price),16,P.Secondary);
                    if(AtlasButton(x+12,y+120,418,45,"Карточка проекта")){Open07("projects");SelectProject07(p.key);}
                }
                AtlasEnd(ref left07);
                return;
            }
            var project=projects.FirstOrDefault(a=>a.key==project07)??projects.FirstOrDefault();
            if(project==null){AtlasText(40,230,880,50,"Нет доступных проектов");return;}
            left07=AtlasBegin(new Rect(40,218,302,495),left07,new Rect(0,0,302,projects.Length*80));
            for(int i=0;i<projects.Length;i++)
            {
                var a=projects[i];
                if(AtlasButton(0,80*i,302,42,a.name+"   /   "+a.level,a.key==project.key))SelectProject07(a.key);
                AtlasText(4,80*i+44,295,31,Progress07(a),14,P.Secondary);
            }
            AtlasEnd(ref left07);
            AtlasText(365,214,628,44,project.name+"    /    "+Rubles.Format(project.paid)+" из "+Rubles.Format(project.price),21,P.Accent);
            var parts=project.parts??Array.Empty<GaragePart>();
            var materials=Materials07(parts.Select(a=>a.key),4).ToArray();
            center07=AtlasBegin(new Rect(365,268,625,447),center07,new Rect(0,0,625,parts.Length*56+materials.Length*40));
            float row=0;
            foreach(var part in parts)
            {
                AtlasText(0,row,410,44,Name07(part.key)+"   /   "+part.paid+" из "+part.qty,17);
                if(AtlasButton(416,row,207,44,"В общий поиск",false,part.qty>part.paid))
                    Need07(part.key,part.qty-part.paid,"Проект • "+project.name,true);
                row+=56;
                foreach(var c in materials.Where(c=>c.item.key==part.key)){Material07(c,623,row,"fund");row+=40;}
            }
            AtlasEnd(ref center07);
            void Money(string title,string id,float y,ref string value)
            {
                AtlasText(1010,y,148,38,title,16);
                string edit=Edit(1160,y,233,38,"ui07-"+id,value,9);
                if(value!=edit){value=new string(edit.Where(char.IsDigit).ToArray());Changed07();}
            }
            Money("Из кошелька","wallet",219,ref wallet07);Money("Из кассы","cash",266,ref cash07);
            AtlasText(1010,311,383,36,Progress07(project),17,P.Accent);
            AtlasText(1010,351,383,38,project.near?"Вы у объекта":"Для стройки подойдите к объекту",15,P.Secondary);
            bool canBuild=project.ready && project.near;
            if(AtlasButton(1010,395,383,44,project.seconds>0?"Идут работы":"Начать строительство",canBuild,canBuild))
                Send07(new EarlyRequest{action="build",key=project.key,id=project.revision});
            if(AtlasButton(1010,446,383,43,"Отменить и вернуть взносы",false,project.seconds==0 && (project.paid>0 || parts.Any(a=>a.paid>0))))
                Send07(new EarlyRequest{action="cancel",key=project.key,id=project.revision});
            Summary07(1010,505,383,new EarlyRequest{action="fund",key=project.key,id=project.revision,wallet=Number07(wallet07),
                cash=Number07(cash07),lines=inputs07.Where(a=>a.code=="fund").ToArray()},project.price>0 && !project.ready && project.seconds==0);
        }
        void SelectProject07(string key)
        {
            project07=key;wallet07=cash07="0";inputs07.RemoveAll(a=>a.code=="fund");Changed07();center07=Vector2.zero;
        }
        static string Progress07(EarlyProject p)=>p.seconds>0?"Строительство   /   "+p.seconds+" с":
            p.price==0?"Завершено":p.ready?"Комплект собран":"Сбор средств и материалов";
    }
}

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

        readonly Dictionary<string,StockKind> goods=new Dictionary<string,StockKind>();
        internal Stock stock;
        internal int chosen;
        int stashPage,detailPage,detailList,recycle,carried,fragment,selectedSlot;
        bool hoverFlip;
        internal bool privateShelf;
        Find[] SourceItems=>(privateShelf && zone==0?stock?.personal:stock?.items)??Array.Empty<Find>();
        string request;
        YardMix.MaterialSound? transferSound;
        float requestEnd;
        Vector2 pressPoint;
        int grabCol,grabRow;
        bool ItemPending=>request!=null && Time.unscaledTime<requestEnd;
        Find InBag(int id)=>stock?.bag?.FirstOrDefault(i=>i.id==id);
        Find AtSource(int id)=>SourceItems.FirstOrDefault(i=>i.id==id);
        Find Selected=>InBag(chosen)??AtSource(chosen);
        const int BatchSize=8;
        const float Cell=58;
        float GridX=>788-stock.width*Cell*.5f;
        float GridY=>stock.height==5?272:301;
        internal Vector2 CellCenter(int col,int row)=>new Vector2(GridX-BagInset+(col+.5f)*Cell,GridY+(row+.5f)*Cell);
        void ChooseFind(int id)
        {
            selectedSlot=0;chosen=id;carried=fragment=detailPage=detailList=recycle=0;
            typingTitle=false;
            confirmDrop=false;split=1;
        }
        void ClearSelection(){privateShelf=false;ChooseFind(0);stock=null;stashPage=0;request=null;}
        void BeginSearch()
        {
            if(Modern04 && window==Window.Pack && zone>0 && stock.box>0 && !Own04)
            {
                Search04("open");
                return;
            }
            if(zone>0 && window==Window.Pack && stock?.hidden>0 && !Busy && player?.down<=0)
                Command("search",zone,tile:stock.box);
        }
        void SelectShelf(bool personal)
        {
            privateShelf=personal;
            stashPage=0;
            ChooseFind(SourceItems.FirstOrDefault()?.id??(zone==0 || stock?.hidden>0?0:stock?.bag?.FirstOrDefault()?.id??0));
        }
        void StartInventory()
        {
            Own04=zone>0 && !(stock?.box>0);
            SelectShelf(zone==0 && stock?.personal?.Length>0);
            BeginSearch();
        }
        void ReceiveStock(Stock next)
        {
            if(next==null || next.zone!=zone || next.items==null || next.bag==null)return;
            bool different=stock==null || stock.box!=next.box;
            bool local=stock!=null && stock.rev!=next.rev;
            bool changed=different || local || stock.ver!=next.ver;
            if(next.head?.id==0)next.head=null;
            if(next.chest?.id==0)next.chest=null;
            if(next.tool?.id==0)next.tool=null;
            if(next.standby?.id==0)next.standby=null;
            if(next.ruck?.id==0)next.ruck=null;
            stock=next;
            var list=SourceItems;
            if(different){stashPage=0;BeginSearch();}
            // Discovery packets may arrive during a drag or between a request and its response.
            if(!changed)
            {
                int first=stashPage*BatchSize;
                if(selectedSlot==0 && chosen==0 && list.Length>first)ChooseFind(list[first].id);
                return;
            }
            int current=Array.FindIndex(list,i=>i.id==chosen);
            if(current>=0)stashPage=current/BatchSize;
            else if(InBag(chosen)==null && selectedSlot==0)
            {
                stashPage=Mathf.Min(stashPage,Mathf.Max(0,list.Length-1)/BatchSize);
                ChooseFind(list.Length>0?list[stashPage*BatchSize].id:zone==0 || next.hidden>0?0:next.bag.FirstOrDefault()?.id??0);
            }
            // A remote search or a co-op partner can change the container without
            // moving anything in our own bag. Wait for the owner's revision.
            if(ItemPending && transferSound.HasValue)
            {
                if(local)walk.Mix.Handle(fx,transferSound.Value);
                else if(!different)return;
            }
            if(request=="recycle" || request=="detach" || request=="install" || request=="plan")detailList=0;
            request=null;
            recycle=carried=fragment=0;
            confirmDrop=false;
        }
        static bool WearAtBase(StockKind type)=>type.packWidth>0 || type.cut!=0 || type.key is "vest" or "pouch" || type.slot==0;
        void QuickMove(Find item,bool outside)
        {
            if(!InField)
            {
                if(item.issued){Say("Комплект выдадут перед выходом.");return;}
                if(!outside)Exchange("unpack",item.id);
                else if(WearAtBase(goods[item.key]))
                {
                    if(HasBody && item.key=="pouch" && stock.pouch!=0){Say("Гермочехол уже надет.");return;}
                    Exchange("wear",item.id);
                }
                else Exchange("prepare",item.id);
            }
            else if(outside)Exchange("take",item.id);
            else if(item.issued && HasBody)Say("Выданную вещь нельзя передать.");
            else if(!stock.deposit)Say("Для переноса открой ящик, шкаф или сумку рядом.");
            else if(item.key=="parcel")Say("Чтобы выложить посылку, подтверди действие.");
            else if(item.id==stock.secured)Say("Сначала вынь вещь из чехла.");
            else Exchange("leave",item.id);
        }
        int ActiveHand=>stock?.activeSlot==2?2:1;
        bool SecondReady=>stock?.standby!=null || stock?.standbyLoan==true;
        void SelectHand(int slot)
        {
            if(stock==null || ActiveHand==slot)return;
            if(!SecondReady){Say("Слот "+slot+" пуст.");return;}
            Exchange("switchSlot",0,slot:slot,fromBox:zone==0?-1:0);
        }
        internal void Exchange(string verb,int id,int other=0,int slot=-1,int col=-1,int row=-1,bool flip=false,int quantity=0,string code="",int fromBox=-2)
        {
            if(stock==null || ItemPending)return;
            if((verb is "obtain" or "supply" or "make") && Access07(verb) is string reason){Say(reason);return;}
            var item=InBag(id)??AtSource(id);
            if((verb=="arrange" || verb=="move") && item!=null && item.col==col && item.row==row && item.turned==flip)return;
            transferSound=verb switch {
                "takeAll" or "unloadAll" or "returnPack" or "returnHelmet" or "returnGear" or "returnVest" or "switchSlot" => YardMix.MaterialSound.Packed,
                "secure" or "returnPouch" => YardMix.MaterialSound.Fabric,
                "move" or "arrange" or "take" or "leave" or "prepare" or "unpack" or "transfer" or "split" or "merge" or "wear"
                    when item!=null => YardMix.Handling(goods[item.key]),
                _ => null
            };
            var part=new Transfer{item=id,other=other,ver=stock.ver,box=fromBox!=-2?fromBox:zone==0 && privateShelf && verb!="fund"?-1:stock.box,slot=slot,col=col,row=row,flip=flip,quantity=quantity,code=code};
            net.Send(JsonUtility.ToJson(new Request{type="loot",id=zone,text=verb,rev=stock.rev,stock=part}));
            request=verb;requestEnd=Time.unscaledTime+1.7f;
        }
        bool CanPlace(Find item,int x,int y,bool flip,bool copy=false)
        {
            var d=goods[item.key];
            int w=flip?d.h:d.w,h=flip?d.w:d.h;
            if(x<0 || y<0 || x+w>stock.width || y+h>stock.height)return false;
            foreach(var a in stock.bag)
            {
                if(a.id==item.id && !copy)continue;
                var k=goods[a.key];
                if(a.col<x+w && a.row<y+h && a.col+(a.turned?k.h:k.w)>x && a.row+(a.turned?k.w:k.h)>y)return false;
            }
            return true;
        }
        internal void RotateFind()
        {
            var a=InBag(chosen);
            if(a==null || fragment>0 || goods[a.key].w==goods[a.key].h)return;
            if(carried!=0)
            {
                (grabCol,grabRow)=(grabRow,grabCol);
                hoverFlip=!hoverFlip;
                return;
            }
            if(CanPlace(a,a.col,a.row,!a.turned))Exchange(InField?"move":"arrange",a.id,col:a.col,row:a.row,flip:!a.turned);
            else Say("Здесь нет места. Перетащи предмет и нажми "+Bindings.Hint("rotate")+".",true);
        }
        static string Mass(int grams)
        {
            if(grams<1000)return grams+" г";
            return (grams/1000f).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',')+" кг";
        }
        // The extra column only exists for storage or an actual search.
        internal bool BagOnly=>InField && stock!=null && stock.hidden==0 && stock.items.Length==0;
        internal float BagInset=>BagOnly?157:0;
        internal Rect PackViewport,PackMessageRect,PackHintRect;
        internal readonly List<Rect> PackIcons=new List<Rect>();
        internal readonly Dictionary<int,Rect> PackItems=new Dictionary<int,Rect>();
        internal int PackIconOverflow;
        internal Vector2 PackScroll {get=>windowOffset;set=>windowOffset=value;}
        internal Vector2 PackPoint(Vector2 screen)=>screen/lastWindowScale-windowOrigin;
        internal int PackHit(Vector2 screen)
        {
            if(PackViewport.Contains(screen))
                foreach(var pair in PackItems)if(pair.Value.Contains(screen))return pair.Key;
            return 0;
        }
        Vector2 packLocalOffset;
        bool ClipPack(Rect logical,out Rect visible)
        {
            var screen=new Rect((logical.position+windowOrigin+packLocalOffset)*windowScale,logical.size*windowScale);
            visible=Rect.MinMaxRect(Mathf.Max(screen.xMin,PackViewport.xMin),Mathf.Max(screen.yMin,PackViewport.yMin),
                Mathf.Min(screen.xMax,PackViewport.xMax),Mathf.Min(screen.yMax,PackViewport.yMax));
            return visible.width>0 && visible.height>0;
        }

        void Inventory(bool testCellDown=false)
        {
            packLocalOffset=Vector2.zero;
            bool home=!InField,compact=BagOnly;
            float dx=BagInset;
            Sheet(34+dx,30,1372-2*dx,750,home?"Подготовка":"Снаряжение");
            if(stock==null || stock.zone!=zone || !home && player==null){Banner(385,"Получаем список вещей",Amber);return;}
            if(HasBody && Press(312+dx,51,home?274:163,40,"Состояние    "+Bindings.Hint("care")))Open(Window.Care);
            if(home && !HasBody)Text(319,43,270,55,"При гибели вещи останутся в секторе",15,Hint,Mid,true);
            if(home && Press(601,51,209,40,"Производство",false,true,16))OpenSupply(Depot.Craft);
            if(home && Press(819,51,122,40,"Торговцы",false,true,16))OpenSupply(Depot.Trade);
            if(home || !compact || !string.IsNullOrEmpty(player.sample))
                Text(948-dx,50,232,37,home?Rubles.Format(privateShelf?state.me.wallet:state.balance):"Комплект    "+Sample(player.sample),17,Amber,Right);
            if(!home)
            {
                float x=(HasBody?486:379)+dx;
                string status=HasBody?FieldCondition:ConditionName(player.health);
                var tint=HealthTint(player.health);
                if(!string.IsNullOrEmpty(status))
                    Text(x,45,HasBody?118:213,33,status,HasBody?14:17,HasBody && player.body.bleeding>0?Salmon:tint);
                Meter(x,82,HasBody?118:206,player.health,100,tint,4);
                if(!compact)Text(614,50,338,38,"При аварии    /    "+(state.me.protectedCargo>0?"металл до "+state.me.protectedCargo:"металл теряется"),15,Hint);
            }
            bool before=GUI.enabled;
            var position=mouse;
            bool inside=PackViewport.Contains((mouse+windowOrigin)*windowScale);
            if(!inside)mouse=new Vector2(-10000,-10000);
            if(compact)
            {
                GUI.BeginGroup(new Rect(-dx,0,1440,780));
                packLocalOffset=Vector2.left*dx;
                mouse+=Vector2.right*dx;
                Event.current.mousePosition=mouse;
            }
            GUI.enabled=before && !ItemPending && (home || !Busy && player.down<=0);
            BeginHighlights();
            if(!compact)Contents(home);
            EquipmentColumn(home);
            Cells(home,testCellDown);
            if(selectedSlot==0)Details(home);else EquippedDetails(home);
            if(!compact && home && privateShelf)DrawCaseWindows();
            GUI.enabled=before;
            if(compact)
            {
                GUI.EndGroup();
                packLocalOffset=Vector2.zero;
                Event.current.mousePosition=position;
            }
            mouse=position;
        }
        readonly Dictionary<int,Rect> caseWindows=new Dictionary<int,Rect>();
        void DrawCaseWindows()
        {
            var available=state.me.cases??Array.Empty<StashCase>();
            foreach(int id in caseWindows.Keys.ToArray())
            {
                var shell=Array.Find(available,c=>c.id==id);
                if(shell==null){caseWindows.Remove(id);continue;}
                bool close=false;
                var rect=GUI.Window(-1000-id,caseWindows[id],windowId=>
                {
                    packLocalOffset=caseWindows[id].position;
                    if(GUI.Button(new Rect(209,3,28,21),"×"))close=true;
                    int width=shell.key=="case_tools" || shell.key=="case_mod"?6:4;
                    int height=shell.key=="case_tools"?6:4;
                    for(int row=0;row<height;row++)
                        for(int col=0;col<width;col++)Fill(10+36*col,30+36*row,35,35,PanelBg);
                    foreach(var item in shell.items)
                    {
                        var kind=goods[item.key];
                        var cell=new Rect(10+36*item.col,30+36*item.row,36*(item.turned?kind.h:kind.w)-1,36*(item.turned?kind.w:kind.h)-1);
                        if(GUI.Button(cell,new GUIContent(item.qty.ToString(),kind.name)))Exchange("caseTake",item.id,id,fromBox:-1);
                        Icon(cell.center.x,cell.center.y,Mathf.Min(cell.width,cell.height)*.7f,kind,item.turned);
                    }
                    if(GUI.Button(new Rect(10,36*height+35,220,32),"Положить выбранную вещь"))
                        Exchange("casePut",chosen,id,fromBox:-1);
                    packLocalOffset=Vector2.zero;
                    GUI.DragWindow(new Rect(0,0,205,27));
                },goods[shell.key].name);
                if(close)caseWindows.Remove(id);else caseWindows[id]=rect;
            }
        }
        Vector2 stashScroll;
        void StashGrid()
        {
            const int cell=27;
            int rows=10+2*stock.stashLevel;
            stashScroll=CampaignScroll05.Begin(new Rect(64,182,270,497),stashScroll,new Rect(0,0,270,rows*cell));
            packLocalOffset=new Vector2(64,182)-stashScroll;
            try
            {
                for(int row=0;row<rows;row++)
                    for(int col=0;col<10;col++)Fill(col*cell,row*cell,cell-1,cell-1,PanelBg);
                foreach(var item in stock.personal)
                {
                    var kind=goods[item.key];
                    int x=item.col*cell,y=item.row*cell;
                    int width=(item.turned?kind.h:kind.w)*cell-1,height=(item.turned?kind.w:kind.h)*cell-1;
                    Fill(x,y,width,height,chosen==item.id?SelectBg:Over);
                    Icon(x+width/2,y+height/2,Math.Min(width,height),kind);
                    if(item.qty>1)Text(x,y,width,height,item.qty.ToString(),13,Paper,Right);
                    if(GUI.Button(new Rect(x,y,width,height),GUIContent.none,GUIStyle.none))
                    {
                        ChooseFind(item.id);
                        if(item.key.StartsWith("case_") && !caseWindows.ContainsKey(item.id))
                            caseWindows[item.id]=new Rect(400+25*(caseWindows.Count%8),160+25*(caseWindows.Count%8),242,item.key=="case_tools"?290:220);
                    }
                }
            }
            finally {packLocalOffset=Vector2.zero;CampaignScroll05.End(ref stashScroll);}
            Text(64,689,292,42,"Личный схрон   10 × "+rows,16,Hint);
        }
        void Contents(bool home)
        {
            var list=SourceItems;
            int total=list.Length+stock.hidden;
            int pages=Mathf.Max(1,(total+BatchSize-1)/BatchSize);
            stashPage=Mathf.Clamp(stashPage,0,pages-1);
            if(home)
            {
                if(Tab(64,121,146,51,"Тайник   "+(stock.personal?.Length??0),privateShelf,17) && !privateShelf)SelectShelf(true);
                if(Tab(210,121,146,51,"Склад   "+stock.items.Length,!privateShelf,17) && privateShelf)SelectShelf(false);
                if(privateShelf && state.manual && SourceItems.All(i=>i.row>=0))
                {
                    StashGrid();
                    return;
                }
                list=SourceItems;
                total=list.Length;
                pages=Mathf.Max(1,(total+BatchSize-1)/BatchSize);
            }
            else
            {
                string title=stock.title;
                Text(64,123,stock.hidden>0?214:247,46,title,title.Length>17?16:20,Paper);
                Text(279,123,77,46,stock.hidden>0?list.Length+" / "+total:total.ToString(),17,stock.hidden>0?Amber:Hint,Right);
                Fill(64,172,292,1,Rule);
            }
            if(stock.hidden>0)Meter(64,170,292,list.Length,total,Amber,3);
            int start=BatchSize*stashPage;
            for(int i=0;i<BatchSize && start+i<total;i++)
            {
                float y=182+i*62;
                if(start+i>=list.Length)
                {
                    bool current=stock.searching && start+i==list.Length;
                    Fill(64,y,292,59,PanelBg);
                    Text(64,y,59,59,"?",24,current?Amber:Muted,Mid);
                    Text(123,y,211,59,current?"Идёт обыск…":"Не осмотрено",16,current?Amber:Muted);
                    continue;
                }
                var item=list[start+i];var kind=goods[item.key];
                bool hot=new Rect(64,y,292,59).Contains(mouse);
                bool active=chosen==item.id;
                ItemRow(item,64,y,292,59,active?SelectBg:hot?Over:PanelBg);
                if(active)Fill(64,y,4,59,Amber);
                Icon(94,y+29,49,kind);
                Text(124,y+4,item.qty>1?169:222,25,string.IsNullOrEmpty(item.title)?kind.name:"«"+item.title+"»",16,active?Amber:Paper);
                int wanted=item.Sealed?0:Wanted(item.key);
                string info=kind.packWidth>0?PackCells(kind.packWidth)+" яч.   /   "+kind.w+" × "+kind.h:wanted>0?"Нужно смене   "+wanted:kind.w+" × "+kind.h;
                if(!string.IsNullOrEmpty(item.platform))info=ItemName(item.platform);
                if(item.grams>0)info+="    /    "+Mass(item.grams);
                if(item.Sealed)info="Вернуть  ·  "+item.returnTo;
                Text(124,y+30,223,23,info,14,wanted>0 || item.Sealed?Mint:Hint);
                if(item.qty>1)Text(294,y+4,51,25,"× "+item.qty,16,Paper,Right);
                var e=Event.current;
                if(GUI.enabled && hot && e.type==EventType.MouseDown && e.button==0)
                {
                    ChooseFind(item.id);
                    if(!Bindings.Down("quickMove") && (host.CampaignTesting && e.control || !home && (e.clickCount>1 || e.shift)))QuickMove(item,true);
                    e.Use();
                }
            }
            if(home && total==0)
                Para(64,203,286,148,privateShelf?"Здесь хранится твоё снаряжение. Перенеси вещи со склада или доставь их из сектора.":state.manual?"На общем складе хранятся материалы для проектов. Аптечки есть у Доктора, пропуска — у Барыги.":"Общий склад смены. Здесь хранятся материалы для проектов. Аптечки есть у фельдшера, пропуска у электрика.",16);
            if(pages>1)
            {
                if(Press(64,691,63,43,"Назад",false,stashPage>0,14))ChangeStockPage(-1);
                Text(128,691,63,43,(stashPage+1)+" / "+pages,14,Paper,Mid);
                if(Press(192,691,75,43,"Дальше",false,stashPage+1<pages,14))ChangeStockPage(1);
                if(!home && Press(270,691,86,43,"Всё",false,stock.hidden==0,15))Exchange("takeAll",0);
            }
            else if(!home && stock.box>0)
            {
                if(stock.hidden>0)Text(64,690,292,45,stock.searching?"Осталось осмотреть   "+stock.hidden:"Обыск приостановлен",16,Hint,Mid);
                else if(Press(64,690,292,45,"Забрать всё",false,true,16))Exchange("takeAll",0);
            }
            else if(home)
            {
                Text(64,677,292,29,privateShelf?"Личные вещи видишь только ты":"Общий склад всей смены",15,Paper);
                Text(64,709,292,28,Bindings.Hint("quickMove")+"    Быстрый перенос",14,Hint);
            }
        }
        void ChangeStockPage(int delta)
        {
            stashPage+=delta;
            int at=stashPage*BatchSize;
            ChooseFind(at<SourceItems.Length?SourceItems[at].id:0);
        }

        void WeightLine()
        {
            var load=stock.load;
            if(load==null)return;
            bool heavy=load.penalty>0;
            Text(614,182,156,34,heavy?"Перегруз":"Общий вес",17,heavy?Salmon:Paper);
            Text(747,182,215,34,Mass(load.total)+" / "+Mass(load.limit),17,heavy?Salmon:Paper,Right);
            Meter(614,220,348,load.total,load.limit,heavy?Salmon:Mint,6);
            Text(614,229,348,29,"На себе   "+Mass(load.worn)+"     /     В рюкзаке   "+Mass(load.packed),14,Hint);
        }

        void PreparationActions()
        {
            if(state.manual)
            {
                var type=goods[EquippedKey(5)];
                if(Press(614,618,348,43,type.name+"     /     "+stock.width+" × "+stock.height,selectedSlot==5,true,17))
                {ChooseFind(0);selectedSlot=5;portraitAngle=28;}
                Text(614,661,348,28,"Меняй рюкзак в слоте под персонажем",14,Hint,Mid);
            }
            else for(int i=0;i<3;i++)
            {
                int w=4+i,h=i==2?5:4;float x=614+i*118;
                if(Press(x,618,112,42,w+" × "+h,stock.width==w) && stock.width!=w)Exchange("width",0,quantity:w);
                string kg=catalog.packLimits?.Length==3?Mass(catalog.packLimits[i]+state.effects.capacityBonus):"";
                Text(x,661,112,28,kg+(i==0?"  +3%":i==2?"  −3%":""),14,Hint,Mid);
            }
            if(state.manual && stock.bag.Any(item=>!item.issued))
            {
                if(Press(614,695,170,44,"Всё в тайник",true,!ItemPending,16))Exchange("unloadAll",0,fromBox:-1);
                if(Press(792,695,170,44,"Всё на склад",false,!ItemPending,16))Exchange("unloadAll",0,fromBox:0);
                return;
            }
            if(Press(614,695,137,44,"Контракты",false,true,16))Go(Page.Board);
            if(state.manual)
            {
                if(Press(760,695,202,44,"В гараж",true,true,17))Go(Page.Garage);
                return;
            }
            var m=Current;
            if(Press(760,695,202,44,m==null?"Нет контракта":"В сектор  № "+m.id,true,m!=null,17))Command("deploy",m.id);
        }

        void Cells(bool home,bool testCellDown)
        {
            Text(614,123,214,46,"Рюкзак",21,Paper);
            int used=home?stock.bag.Sum(item=>goods[item.key].w*goods[item.key].h):player.used;
            Text(804,123,158,46,used+" / "+(stock.width*stock.height)+" яч.",18,Amber,Right);
            Fill(614,172,348,1,Rule);
            WeightLine();
            var load=stock.load;
            if(load!=null)
            {
                bool heavy=load.penalty>0;
                Text(614,574,348,37,heavy?"Скорость −"+load.penalty+"%    /    Лишний вес   "+Mass(load.total-load.limit):
                    "До перегруза   "+Mass(load.limit-load.total),16,heavy?Salmon:Hint,Mid);
            }
            if(!home)Fill(614,625,348,1,Rule);
            if(fragment>0 || carried!=0)
            {
                string message=fragment>0?"Выбери свободную ячейку для новой стопки":Bindings.Hint("rotate")+"    Повернуть    /    Отпусти для переноса";
                Text(614,646,348,83,message,16,Amber,Mid,true);
            }
            else if(home)PreparationActions();
            else
            {
                Text(614,641,348,30,Bindings.Hint("quickMove")+"    Быстрый перенос",16,Paper);
                Text(614,675,348,28,"ЛКМ    Перетащить       "+Bindings.Hint("rotate")+"    Повернуть",14,Hint);
                Text(614,707,348,28,Bindings.Hint("pack")+"    Закрыть рюкзак",14,Hint);
            }
            for(int y=0;y<stock.height;y++)for(int x=0;x<stock.width;x++)
                Fill(GridX+Cell*x,GridY+Cell*y,Cell-3,Cell-3,PanelBg);
            int xAt=Mathf.FloorToInt((mouse.x-GridX)/Cell),yAt=Mathf.FloorToInt((mouse.y-GridY)/Cell);
            var ev=Event.current;
            Find under=null;
            foreach(var item in stock.bag)
            {
                var kind=goods[item.key];
                int w=item.turned?kind.h:kind.w,h=item.turned?kind.w:kind.h;
                float x=GridX+item.col*Cell,y=GridY+item.row*Cell,tw=w*Cell-3,th=h*Cell-3;
                var cellRect=new Rect(x,y,tw,th);
                if(ev.type==EventType.Repaint && ClipPack(cellRect,out var visible))PackItems[item.id]=visible;
                bool hot=cellRect.Contains(mouse);
                if(hot)under=item;
                bool active=item.id==chosen;
                var bg=ItemBackground(item,active?SelectBg:hot?Over:C("293833"),out bool match);
                Fill(x,y,tw,th,QuestItem(item) && match?QuestEdge:active?Amber:hot?Hint:Rule);
                Fill(x+2,y+2,tw-4,th-4,bg);
                Icon(x+tw*.5f,y+th*.5f,Mathf.Min(Mathf.Max(tw,th)*.86f,Mathf.Min(tw,th)*1.34f),kind,item.turned);
                if(item.qty>1 || item.loaded>=0)
                {
                    Fill(x+tw-36,y+th-22,36,22,Glass);
                    Text(x+tw-35,y+th-22,35,22,item.loaded>=0?item.loaded.ToString():"×"+item.qty,14,Paper,Mid);
                }
                if(item.id==stock.secured)
                {
                    Fill(x+2,y+2,tw-4,19,Mint);
                    Text(x+2,y+2,tw-4,19,"В чехле",12,Dark,Mid);
                }
                if(item.Sealed)
                {
                    Fill(x+2,y+2,tw-4,16,Mint);
                    Text(x+1,y+1,tw-2,18,"Вернуть",11,Dark,Mid);
                }
                if(home && item.issued)Fill(x+4,y+th-6,tw-8,3,Mint);
                if(w>1 && h>1)Text(x+6,y+(item.Sealed?20:2),tw-12,24,kind.name,14,Paper);
            }
            if(!GUI.enabled)return;
            // A private desktop has no physical pointer over the scroll view. Keep the synthetic
            // command separate from IMGUI delivery. Both paths use the same clipped cell hit.
            bool scripted=testCellDown && ev.type==EventType.Ignore && ev.rawType==EventType.MouseDown;
            if(scripted)Debug.Log($"[UI01] synthetic cell input (IMGUI Ignore) point={mouse} hit={under?.id}");
            if((ev.type==EventType.MouseDown || scripted) && under!=null && fragment==0)
            {
                ChooseFind(under.id);pressPoint=mouse;
                if(ev.button==0 && host.CampaignTesting && ev.control && !Bindings.Down("quickMove"))QuickMove(under,false);
                else if(Bindings.Down("quickMove") || Bindings.Down("rotate")){ev.Use();return;}
                else if(ev.button==0 && !(home && under.issued))
                {
                    carried=chosen;hoverFlip=under.turned;
                    grabCol=xAt-under.col;grabRow=yAt-under.row;
                }
                if(!scripted)ev.Use();
            }
            var move=InBag(carried!=0?carried:fragment>0?chosen:0);
            if(move==null)return;
            bool copy=fragment>0;
            if(!copy){xAt-=grabCol;yAt-=grabRow;}
            bool dragging=copy||Vector2.Distance(pressPoint,mouse)>6;
            bool merge=!home && !copy && !move.Sealed && under!=null && !under.Sealed && under.id!=move.id && under.key==move.key && under.qty<goods[move.key].cap;
            bool ok=merge || CanPlace(move,xAt,yAt,hoverFlip,copy);
            if(dragging && xAt>=0 && xAt<stock.width && yAt>=0 && yAt<stock.height)
            {
                var d=goods[move.key];
                var tint=ok?Mint:Muted;tint.a=.49f;
                Fill(GridX+xAt*Cell,GridY+yAt*Cell,Cell*Mathf.Min(stock.width-xAt,hoverFlip?d.h:d.w)-3,Cell*Mathf.Min(stock.height-yAt,hoverFlip?d.w:d.h)-3,tint);
            }
            if(copy && ev.type==EventType.MouseDown && (ok || ev.button==1))
            {
                if(ok && ev.button==0)Exchange("split",move.id,col:xAt,row:yAt,quantity:fragment);
                fragment=0;ev.Use();
            }
            else if(!copy && ev.type==EventType.MouseUp)
            {
                carried=0;
                if(dragging && merge)Exchange("merge",move.id,under.id);
                else if(dragging && ok)Exchange(InField?"move":"arrange",move.id,col:xAt,row:yAt,flip:hoverFlip);
                else if(dragging)Say("Выбери свободные ячейки.",true);
                ev.Use();
            }
        }
    }
}

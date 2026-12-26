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

        static readonly Color Paper=C("F4F1E6"),Hint=C("BCC8BF"),Muted=C("879B90"),Amber=C("FFDA88"),
            Mint=C("9DE7B7"),Salmon=C("FFA183"),Ink=C("131B18"),Dark=C("0D1513"),PanelBg=C("1E2925"),
            Over=C("35483F"),SelectBg=C("35443B"),Rule=C("405049"),Aqua=C("8BC5D8"),Warm=C("E9A846"),
            Shadow=new Color(.028f,.049f,.041f,.79f),Glass=new Color(.059f,.09f,.079f,.92f);
        const TextAnchor Mid=TextAnchor.MiddleCenter,Right=TextAnchor.MiddleRight,Left=TextAnchor.MiddleLeft;
        GUIStyle textStyle,inputStyle;
        bool unfocus;
        Vector2 mouse;
        internal float ui;
        float left,top;
        static Color C(string hex)=>ColorUtility.TryParseHtmlString("#"+hex,out var c)?c:Color.white;
        static void Fill(float x,float y,float w,float h,Color col)
        {
            if(Event.current.type!=EventType.Repaint)return;
            GUI.color=col;
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void Text(float x,float y,float w,float h,string caption,int size,Color color,TextAnchor align=Left,bool wrap=false)
        {
            if(string.IsNullOrEmpty(caption) || Event.current.type!=EventType.Repaint)return;
            if(windowScale>0)size=Mathf.Max(9,Mathf.RoundToInt(size*basis*Bindings.Current.text*.01f/windowScale));
            textStyle.fontSize=size;
            textStyle.wordWrap=wrap;
            textStyle.normal.textColor=color;
            textStyle.alignment=align;
            if(!wrap)
            {
                var content=new GUIContent(caption);
                float len=textStyle.CalcSize(content).x;
                if(len>w && w>0)textStyle.fontSize=Mathf.Max(11,Mathf.FloorToInt(size*w/len));
            }
            GUI.Label(new Rect(x,y,w,h),caption,textStyle);
        }
        void Para(float x,float y,float w,float h,string text,int size=17,Color? color=null)
            =>Text(x,y,w,h,text,size,color??Hint,TextAnchor.UpperLeft,true);
        bool Press(float x,float y,float w,float h,string caption,bool primary=false,bool available=true,int size=17)
        {
            Rect r=new Rect(x,y,w,h);
            bool hot=available && r.Contains(mouse);
            bool down=hot && Input.GetMouseButton(0);
            Fill(x,y,w,h,!available?PanelBg:primary?(down?Warm:hot?Paper:Amber):(down?Rule:hot?Over:SelectBg));
            Text(x+7,y,w-14,h,caption,size,!available?Muted:primary?Dark:Paper,Mid);
            if(!available || !GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
            if(window!=Window.Pack)Sound("ui",.6f);
            return true;
        }
        bool Tab(float x,float y,float w,float h,string text,bool selected,int size=17)
        {
            Rect r=new Rect(x,y,w,h);
            bool over=r.Contains(mouse);
            if(over || selected)Fill(x,y,w,h,selected?PanelBg:Ink);
            if(selected)Fill(x,y+h-3,w,3,Amber);
            Text(x+5,y,w-10,h-1,text,size,selected?Amber:over?Paper:Hint,Mid);
            if(!GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
            Sound("ui",.58f);return true;
        }
        string Edit(float x,float y,float w,float h,string id,string val,int limit)
        {
            Fill(x,y,w,h,Dark);
            Fill(x,y+h-2,w,2,GUI.GetNameOfFocusedControl()==id?Amber:Rule);
            GUI.SetNextControlName(id);
            return GUI.TextField(new Rect(x,y,w,h),val??"",limit,inputStyle);
        }
        void PairText(float x,float y,float w,string name,string value,Color? tint=null,int size=17)
        {
            Text(x,y,w*.61f,26,name,size,Hint);
            Text(x+w*.57f,y,w*.43f,26,value,size,tint??Paper,Right);
        }
        void Line(Vector2 a,Vector2 b,float size,Color col)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var saved=GUI.matrix;var v=b-a;
            GUI.matrix=saved*Matrix4x4.TRS(a,Quaternion.Euler(0,0,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg),Vector3.one);
            Fill(0,-size*.5f,v.magnitude,size,col);
            GUI.matrix=saved;
        }
        void Meter(float x,float y,float w,float value,float total,Color color,float h=6)
        {
            Fill(x,y,w,h,Rule);
            Fill(x,y,w*Mathf.Clamp01(value/Mathf.Max(1,total)),h,color);
        }
        void Banner(float y,string caption,Color tint)
        {
            if(string.IsNullOrEmpty(caption))return;
            int size=Mathf.RoundToInt(17*Bindings.Current.hints/100f);
            textStyle.fontSize=size;textStyle.wordWrap=false;
            float w=Mathf.Clamp(textStyle.CalcSize(new GUIContent(caption)).x+52,194,1192);
            Fill(720-w*.5f,y,w,43,Glass);
            Text(738-w*.5f,y,w-36,43,caption,size,tint,Mid);
        }

        void InitTextStyle()
        {
            textStyle??=new GUIStyle(GUI.skin.label){font=walk.lettering,clipping=TextClipping.Clip,richText=false,padding=new RectOffset()};
        }

        internal Rect WorkspaceRect {get;private set;}
        internal Vector2 HelpOffset;
        internal float HelpContentHeight,HelpViewportHeight;
        internal int HelpFontSize;
        internal bool HelpOverflow;
        Vector2 windowOffset,windowOrigin;
        internal Vector2 SectionPoint(int i)=>SectionRects[i].center/lastWindowScale-windowOrigin;
        float lastWindowScale=1;
        float basis,windowScale,sectionHeight;
        bool scrollWindow;
        Matrix4x4 FieldGuiMatrix()
        {
            var profile=Bindings.Current;
            HudLayout.Use(profile);
            basis=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            float width=profile.central?Mathf.Min(Screen.width,Screen.height*16f/9):Screen.width;
            WorkspaceRect=new Rect((Screen.width-width)/2,0,width,Screen.height);
            // Keep world-space markers in the camera coordinate system. Zoom only the UI canvas.
            ui=basis;
            left=(Screen.width/ui-1440)/2;top=(Screen.height/ui-810)/2;
            return Matrix4x4.TRS(new Vector3(left*ui,top*ui,0),Quaternion.identity,Vector3.one*ui);
        }

        // Legacy grids have fixed cell and hit-box geometry. Enlarge the whole grid to fit
        // larger type, then compensate fonts when the user requested a smaller independent size.
        void BeginWindow(Window current,bool injectedPage=false)
        {
            var p=Bindings.Current;
            bool linked=current is Window.Pack or Window.Map or Window.Care;
            sectionHeight=linked?MeasureSections():0;
            float scale=basis*Mathf.Max(p.ui,p.text)*.01f;
            float start=current==Window.Pack?30:0;
            float header=current==Window.Pack?PackHeader(scale):0;
            float height=(linked?780:810)-start;
            if(current==Window.Pack && Modern04)
            {
                // Keep the 17 equipment positions and quick bar visible together.
                // Overflow belongs to the individual grids and card panes.
                scale=Mathf.Min(scale,WorkspaceRect.width/1440,(WorkspaceRect.height-sectionHeight-header)/height);
            }
            float w=WorkspaceRect.width/scale,h=(WorkspaceRect.height-sectionHeight-header)/scale;
            var area=new Rect(WorkspaceRect.x/scale+Mathf.Max(0,(w-1440)/2),header/scale+Mathf.Max(0,(h-height)/2),
                Mathf.Min(1440,w),Mathf.Min(height,h));
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            windowScale=lastWindowScale=scale;
            scrollWindow=w<1439.99f || h<height-.01f;
            windowOrigin=area.position-Vector2.up*start;
            if(scrollWindow)
            {
                if(injectedPage && Event.current.rawType==EventType.ScrollWheel)
                {
                    // The proof supplies a content point. The outer pane tests viewport coordinates
                    // before BeginGroup applies the scroll translation and the wide-screen inset.
                    var pointer=area.position+host.proofPosition-(Vector2)Vector2Int.RoundToInt(windowOffset);
                    Debug.Log($"[UI07] outer wheel area={area} before={Event.current.mousePosition} content={host.proofPosition} viewport={pointer} pixel={pointer*scale} enabled={GUI.enabled}");
                    Event.current.mousePosition=pointer;
                }
                windowOffset=CampaignScroll05.Begin(area,windowOffset,new Rect(0,start,1440,height));
                // IMGUI snaps the scroll translation to whole logical pixels.
                windowOrigin-=new Vector2(Mathf.Round(windowOffset.x),Mathf.Round(windowOffset.y));
            }
            else GUI.matrix=Matrix4x4.TRS(windowOrigin*scale,Quaternion.identity,Vector3.one*scale);
            if(current==Window.Pack)
            {
                PackViewport=new Rect(area.position*scale,area.size*scale);
            }
            mouse=Event.current.mousePosition;
        }

        void EndWindow()
        {
            if(scrollWindow)CampaignScroll05.End(ref windowOffset);
            windowScale=0;
            GUI.matrix=Matrix4x4.identity;
            mouse=Event.current.mousePosition;
        }

        public void Draw()
        {
            InitTextStyle();
            inputStyle??=new GUIStyle(GUI.skin.textField){font=walk.lettering,fontSize=18,richText=false,
                alignment=Left,padding=new RectOffset(12,12,1,1),normal={background=null,textColor=Paper},
                hover={background=null,textColor=Paper},focused={background=null,textColor=Paper},active={background=null,textColor=Paper}};
            if(unfocus){GUI.FocusControl(null);unfocus=false;}
            var saved=GUI.matrix;
            GUI.matrix=FieldGuiMatrix();
            if(collection){DrawCollection();GUI.matrix=saved;return;}
            Event layout=null;
            bool testCellDown=host.CampaignTesting && window==Window.Pack && host.proofClick?.type==EventType.MouseDown && Event.current.type==EventType.Layout;
            if(host.CampaignTesting && host.proofClick!=null && Event.current.type==EventType.Layout)
            {
                // Restore Unity's actual layout event. Replacing it with a copy loses that frame's repaint.
                layout=Event.current;
                Event.current=host.proofClick;host.proofClick=null;
                Event.current.mousePosition=host.proofPosition;
            }
            mouse=Event.current.mousePosition;
            var was=window;
            if(eye05!=null && coop05?.watch>0 && was==Window.None)
            {
                // Unity only clears the target camera's viewport. Cover the rest every frame.
                GUI.matrix=Matrix4x4.identity;
                var frame=walk.view.pixelRect;
                var matte=new Color32(20,22,24,255);
                Fill(0,0,Screen.width,Mathf.Ceil(Screen.height-frame.yMax),matte);
                Fill(0,Screen.height-Mathf.Ceil(frame.yMin),Screen.width,Mathf.Ceil(frame.yMin),matte);
                Fill(0,0,Mathf.Ceil(frame.xMin),Screen.height,matte);
                Fill(Mathf.Floor(frame.xMax),0,Screen.width-Mathf.Floor(frame.xMax),Screen.height,matte);
                GUI.matrix=FieldGuiMatrix();
                Fill(350,740,740,36,matte);
                Text(350,740,740,36,"Наблюдение    ·    "+coop05.members.FirstOrDefault(m=>m.id==coop05.watch)?.name+"    /    "+Bindings.Hint("group")+"   Группа",19,Paper,Mid);
                if(layout!=null)Event.current=layout;
                GUI.matrix=saved;
                return;
            }
            bool interact=GUI.enabled;
            GUI.enabled=interact && was==Window.None;
            if(!InField)
            {
                bool table=page==Page.Rack || page==Page.Bag;
                if(!table)Fill(-left,-top,1440+2*left,810+2*top,Ink);
                bool scalePage=!table && was==Window.None;
                if(scalePage)BeginWindow(Window.None,layout!=null && (DeskVisible07 || page==Page.Base && tab07=="facilities"));
                if(scalePage && layout!=null)Event.current.mousePosition=mouse=host.proofPosition;
                switch(page)
                {
                    case Page.Board: Board();break;
                    case Page.Garage: Garage();break;
                    case Page.Skills: Skills();break;
                    case Page.Base: Headquarters();break;
                    default: Workshop();break;
                }
                Navigation();
                if(scalePage){EndWindow();GUI.matrix=FieldGuiMatrix();}
            }
            else if(Loading)TravelProgress();
            else if(player!=null)
            {
                if(raise>.76f && window==Window.None)Sight();
                if(showUI && window==Window.None && (!HasBody || player.down<=0))FieldHud();
                if(dimming>0)DimSight();
            }
            else Banner(383,"Вход в сектор",Amber);
            GUI.enabled=interact;
            if(was!=Window.None)
            {
                Fill(-left,-top,1440+2*left,810+2*top,Shadow);
                if(was!=Window.Help)
                {
                    BeginWindow(was);
                    if(layout!=null)Event.current.mousePosition=mouse=host.proofPosition;
                }

                switch(was)
                {
                    case Window.Lines: Sorting();break;
                    case Window.Map: FieldMap(layout!=null);if(fieldOrders && InField && journalTab==0)HudPinControls();break;
                    case Window.Pack: if(Modern04)Inventory04(layout!=null);else Inventory(testCellDown);break;
                    case Window.Care: CarePanel();break;
                    case Window.Plans: Plans();break;
                    case Window.Quote: DraftQuote();break;
                    case Window.Report: Report();break;
                    case Window.PartnerActions: PartnerActions05();break;
                    case Window.Group: Group05();break;
                    case Window.Radio06: RadioPanel06();break;
                    case Window.Wheel06: WheelPanel06();break;
                    case Window.Profile: Profile();break;
                    case Window.Pause: Pause();break;
                    case Window.Return: ReturnPrompt();break;
                    case Window.Help: Controls(layout!=null);break;
                }
                if(was!=Window.Help)EndWindow();
                if(was==window && (was is Window.Pack or Window.Map or Window.Care))
                {
                    if(layout!=null)Event.current.mousePosition=mouse=(host.proofPosition+windowOrigin)*lastWindowScale;
                    SectionBar();
                }
                GUI.matrix=FieldGuiMatrix();
            }
            if(was==Window.None)CommsHud06();
            if(Event.current.type==EventType.Repaint)FocusedEntry=GUI.GetNameOfFocusedControl()??"";
            if(was!=Window.Pack && HasNotice && !(was==Window.None && (DeskVisible07 || FacilityNotice08)))
            {
                if(was==Window.None && InField)HudBanner(204,message,messageColor==Salmon?Critical:EntryPalette.Text);
                else if(was==Window.None)Banner(713,message,messageColor);
                else
                {
                    // Every dialog keeps the upper 30 units free for transient feedback.
                    textStyle.fontSize=16;
                    float w=Mathf.Clamp(textStyle.CalcSize(new GUIContent(message)).x+38,198,1392);
                    Fill(720-w/2,0,w,29,Dark);
                    Text(731-w/2,0,w-22,29,message,16,messageColor,Mid);
                }
            }
            if(layout!=null)Event.current=layout;
            GUI.matrix=saved;
        }

        bool HasNotice=>Time.unscaledTime<messageUntil && !string.IsNullOrWhiteSpace(message) && (!InField || window!=Window.None || showUI) && dimming<.6f;

        float PackHeader(float scale)
        {
            GUI.matrix=Matrix4x4.identity;
            var p=Bindings.Current;
            string hint=Bindings.Hint("interact")+"   Закрыть";
            int font=Mathf.Max(10,Mathf.RoundToInt(15*basis*p.text*.01f));
            float width=Mathf.Min(WorkspaceRect.width,1440*scale);
            float x=WorkspaceRect.center.x-width*.5f;
            float gap=Mathf.Max(4,6*basis);
            textStyle.fontSize=font;
            textStyle.wordWrap=true;
            float keyWidth=width*.56f-gap*2,noticeWidth=width*.44f-gap*2;
            float height=Mathf.Max(30*scale,Mathf.Ceil(textStyle.CalcHeight(new GUIContent(hint),keyWidth))+gap*2);
            if(HasNotice)height=Mathf.Max(height,Mathf.Ceil(textStyle.CalcHeight(new GUIContent(message),noticeWidth))+gap*2);
            var keys=new Rect(x+gap,0,keyWidth,height);
            var notice=new Rect(x+width*.56f+gap,0,noticeWidth,height);
            Fill(x,0,width,height,Dark);
            Text(keys.x,0,keys.width,height,hint,font,Amber,Left,true);
            if(HasNotice)Text(notice.x,0,notice.width,height,message,font,messageColor,Right,true);
            if(Event.current.type==EventType.Repaint)
            {
                inventoryPrompt=hint;
                PackHintRect=keys;
                PackMessageRect=HasNotice?notice:default;
                PackIcons.Clear();PackItems.Clear();PackIconOverflow=0;
            }
            return height;
        }

        void Sheet(float x,float y,float w,float h,string title)
        {
            Fill(x,y,w,h,Ink);
            Fill(x,y,w,78,PanelBg);
            Text(x+30,y+2,w-244,71,title,30,Paper);
            if(Press(x+w-169,y+19,142,40,"Закрыть    Esc",false,true,15))Open(Window.None);
        }
        void Profile()
        {
            Sheet(404,209,632,392,"Профиль");
            Text(438,312,545,27,"Позывной",18,Hint);
            rename=Edit(438,354,362,48,"name",rename,16);
            if(Press(815,354,185,48,"Применить",true,!string.IsNullOrWhiteSpace(rename)))
            {Command("rename",text:rename);Open(Window.None);}
            PairText(438,434,561,"Выполнено контрактов",state.me.progress.wins.ToString());
            PairText(438,472,561,"Доход от доставок",Rubles.Format(state.me.delivered));
            if(state.manual)PairText(438,510,561,"В кошельке",Rubles.Format(state.me.wallet));
            else PairText(438,510,561,"Заказов на КПП",(state.me.outfit?.credits??0).ToString());
        }
        void Pause()
        {
            int lift=previewMotion!=null?36:0;
            Sheet(407,58-lift,626,694+lift,"Меню смены");
            Text(444,147-lift,551,30,Name+"    /    "+Status(zone),20,Amber);
            Text(444,181-lift,551,27,"Сервер продолжает смену, пока открыто меню.",16,Hint);
            host.DrawMixer(444,227-lift,551,lift>0);
            if(Press(444,486,266,50,"Продолжить",true))Open(Window.None);
            if(Press(726,486,269,50,"Группа   ·   "+Bindings.Hint("group"),false,coop05?.members!=null))Open(Window.Group);
            if(Press(444,549,266,48,"Управление и интерфейс"))host.OpenControls();
            if(Press(726,549,269,48,"Смена и приглашение")){Open(Window.None);host.OpenGameProfile();}
            if(Press(444,611,551,47,InField?(zone>0?"Покинуть сектор без груза":"Выйти с полигона"):state.manual?"В хаб к КПП":"Во двор у КПП"))
            { if(zone>0)Open(Window.Return);else Command(zone<0?"return":"home"); }
            if(Press(444,677,551,47,"Закрыть игру"))Application.Quit();
        }
        public void Mute(bool silent)
        {
            muted=silent;
            if(fx)fx.mute=silent;
            previewMotion?.Mute(silent);
            view?.Mute(silent);
        }
        void ReturnPrompt()
        {
            Sheet(430,258,580,291,"Покинуть сектор");
            Para(465,363,510,63,map?.AutoExit==true?
                "Находки будут потеряны. После провала рейда карта очистится. Чтобы вывезти груз, войди в зелёную зону.":
                "Груз останется в секторе, даже в чехле. Чтобы доставить вещи, нажми "+Bindings.Hint("extract")+" на выходе.");
            if(Press(465,457,242,52,"Остаться",true))Open(Window.None);
            if(Press(720,457,254,52,"Выйти без груза"))Command("return");
        }
        void Controls(bool scripted)
        {
            GUI.matrix=Matrix4x4.identity;
            mouse=Event.current.mousePosition;
            var p=Bindings.Current;
            float scale=basis*p.ui*.01f;
            float gap=Mathf.Max(4,Mathf.Round(9*scale));
            HelpFontSize=Mathf.Max(10,Mathf.RoundToInt(17*basis*p.text*.01f));
            float width=Mathf.Min(WorkspaceRect.width-4*gap,Mathf.Max(920*scale,HelpFontSize*42));
            float height=Mathf.Min(WorkspaceRect.height-4*gap,Mathf.Max(712*scale,HelpFontSize*22));
            float x=WorkspaceRect.center.x-width/2,y=WorkspaceRect.center.y-height/2;
            float header=Mathf.Max(68*scale,HelpFontSize*1.6f+gap*2);
            Fill(x,y,width,height,Ink);
            Fill(x,y,width,header,PanelBg);
            Text(x+gap*2,y,width*.49f,header,"Управление",Mathf.RoundToInt(HelpFontSize*1.2f),Paper);
            float closeWidth=Mathf.Min(width*.42f,Mathf.Max(164*scale,HelpFontSize*9));
            if(Press(x+width-closeWidth-gap,y+gap,closeWidth,header-gap*2,"Закрыть    Esc",false,true,HelpFontSize))
                Open(Window.None);
            string H(string id)=>Bindings.Hint(id);
            string[] a={H("forward")+" "+H("left")+" "+H("back")+" "+H("right")+" · "+H("run"),
                H("jump")+" · "+H("crouch")+" · "+H("prone"),
                "Мышь · "+H("lookLeft")+H("lookRight")+H("lookUp")+H("lookDown"),H("home"),
                state.manual?H("interact"):H("hubAction"),H("station")+" · "+H("garage"),
                H("interact"),H("map")+" · "+H("orders")+" · "+H("level"),H("pack"),H("quickMove"),
                H("care")+" · "+H("drag"),H("heal")+" · "+H("cancel"),H("extract"),
                (state.manual?H("hand1")+" · "+H("hand2")+"   ":"")+H("reload")+" · "+H("aim")+" · "+H("fire"),
                H("menu")+" · "+H("hud"),"Esc"};
            if(Event.current.type==EventType.Repaint)helpPrompt=a[6];
            string[] b={"Ходьба и бег","Прыжок, присед, положение лёжа","Осмотреться","Открыть базу",state.manual?"Обратиться к сотруднику или открыть хранилище":"Открыть пульт двора","Выйти на Окраину или выбрать поездку","Взаимодействие. С "+H("run")+" — сначала ворота и линия",state.manual?"Карта, задания и этаж промзоны":"Карта промзоны и её этажи","Подготовка на базе или рюкзак в секторе","Переложить предмет между рюкзаком и ящиком",state.manual?"Состояние тела или перенос напарника":"Состояние и перенос доступны в новых мирах","Быстрая помощь или отмена действия",state.manual?"Платный лифт или выход с полигона. Эвакуация автоматическая":"Эвакуация у выхода, на полигоне — возврат",state.manual?"Выбор слота, перезарядка, прицеливание и выстрел":"Перезарядка, прицеливание и выстрел в игре","Сеть или скрыть интерфейс вылазки","Закрыть панель или открыть меню"};
            var viewport=new Rect(x+gap,y+header+gap,width-gap*2,height-header-gap*2);
            float contentWidth=viewport.width;
            float keysWidth=contentWidth*.39f-gap*2,bodyWidth=contentWidth*.61f-gap*2;
            textStyle.wordWrap=true;
            textStyle.fontSize=HelpFontSize;
            float Measure(string s,float w)=>Mathf.Ceil(textStyle.CalcHeight(new GUIContent(s),w));
            float[] heights=new float[a.Length];
            HelpContentHeight=0;
            HelpViewportHeight=viewport.height;
            HelpOverflow=false;
            for(int i=0;i<a.Length;i++)
            {
                heights[i]=Mathf.Max(35*scale,Mathf.Max(Measure(a[i],keysWidth),Measure(b[i],bodyWidth))+gap*2);
                HelpContentHeight+=heights[i];
            }
            if(scripted)Event.current.mousePosition=mouse=host.proofPosition;
            HelpOffset=CampaignScroll05.Begin(viewport,HelpOffset,new Rect(0,0,contentWidth,Mathf.Max(HelpContentHeight,viewport.height)));
            float lineY=0;
            for(int i=0;i<a.Length;i++)
            {
                float row=heights[i];
                if(i%2==0)Fill(0,lineY,contentWidth,row,PanelBg);
                Text(gap,lineY,keysWidth,row,a[i],HelpFontSize,Amber,Left,true);
                Text(keysWidth+gap*3,lineY,bodyWidth,row,b[i],HelpFontSize,Paper,Left,true);
                if(Event.current.type==EventType.Repaint)
                    HelpOverflow|=Measure(a[i],keysWidth)>row || Measure(b[i],bodyWidth)>row;
                lineY+=row;
            }
            CampaignScroll05.End(ref HelpOffset);
        }
        void ReleaseUI()
        {
            ClearMap();
            foreach(var icon in symbols.Values)if(icon)Object.Destroy(icon);
            symbols.Clear();
            ReleasePreview();
        }
    }
}

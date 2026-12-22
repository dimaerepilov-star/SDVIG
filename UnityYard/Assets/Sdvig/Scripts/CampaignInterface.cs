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
            textStyle.fontSize=17;textStyle.wordWrap=false;
            float w=Mathf.Clamp(textStyle.CalcSize(new GUIContent(caption)).x+52,194,1192);
            Fill(720-w*.5f,y,w,43,Glass);
            Text(738-w*.5f,y,w-36,43,caption,17,tint,Mid);
        }

        void InitTextStyle()
        {
            textStyle??=new GUIStyle(GUI.skin.label){font=walk.lettering,clipping=TextClipping.Clip,richText=false,padding=new RectOffset()};
        }

        Matrix4x4 FieldGuiMatrix()
        {
            ui=Mathf.Min(Screen.width/1440f,Screen.height/810f);
            left=(Screen.width/ui-1440)/2;top=(Screen.height/ui-810)/2;
            return Matrix4x4.TRS(new Vector3(left*ui,top*ui,0),Quaternion.identity,Vector3.one*ui);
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
            if(host.CampaignTesting && host.proofClick!=null && Event.current.type==EventType.Layout)
            {
                // Restore Unity's actual layout event. Replacing it with a copy loses that frame's repaint.
                layout=Event.current;
                Event.current=host.proofClick;host.proofClick=null;
                Event.current.mousePosition=host.proofPosition;
            }
            mouse=Event.current.mousePosition;
            var was=window;
            bool interact=GUI.enabled;
            GUI.enabled=interact && was==Window.None;
            if(!InField)
            {
                bool table=page==Page.Rack || page==Page.Bag;
                if(!table)Fill(-left,-top,1440+2*left,810+2*top,Ink);
                switch(page)
                {
                    case Page.Board: Board();break;
                    case Page.Garage: Garage();break;
                    case Page.Skills: Skills();break;
                    case Page.Base: Headquarters();break;
                    default: Workshop();break;
                }
                Navigation();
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
                switch(was)
                {
                    case Window.Lines: Sorting();break;
                    case Window.Map: FieldMap();break;
                    case Window.Pack: Inventory();break;
                    case Window.Care: CarePanel();break;
                    case Window.Plans: Plans();break;
                    case Window.Quote: DraftQuote();break;
                    case Window.Report: Report();break;
                    case Window.Profile: Profile();break;
                    case Window.Pause: Pause();break;
                    case Window.Return: ReturnPrompt();break;
                    case Window.Help: Controls();break;
                }
            }
            if(Time.unscaledTime<messageUntil && !string.IsNullOrWhiteSpace(message) && showUI && dimming<.6f)
            {
                if(was==Window.None)Banner(InField?109:713,message,messageColor);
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
            if(Press(444,486,551,50,"Продолжить",true))Open(Window.None);
            if(Press(444,549,266,48,"Управление"))Open(Window.Help);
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
                "Груз останется в секторе, даже в чехле. Чтобы доставить вещи, нажми E на выходе.");
            if(Press(465,457,242,52,"Остаться",true))Open(Window.None);
            if(Press(720,457,254,52,"Выйти без груза"))Command("return");
        }
        void Controls()
        {
            Sheet(260,49,920,712,"Управление");
            string[] a={"WASD · Shift","Пробел · C · Z","Мышь · Стрелки","G на КПП",state.manual?"F в хабе":"E на КПП","Y на КПП · J на базе","F · Shift и F","M · Q","Tab","Ctrl + ЛКМ","I · T","H · X",state.manual?"Зелёный круг":"E в секторе",state.manual?"1 · 2     R · ПКМ · ЛКМ":"R · ПКМ · ЛКМ","F2 · F3","Esc"};
            string[] b={"Ходьба и бег","Прыжок, присед, положение лёжа","Осмотреться","Открыть базу",state.manual?"Обратиться к сотруднику или открыть хранилище":"Открыть пульт двора","Выйти на Окраину или выбрать поездку","Взаимодействие или приоритет ворот и линии",state.manual?"Карта и задания, Q — этаж промзоны":"Карта промзоны и её этажи","Подготовка на базе или рюкзак в секторе","Переложить предмет между рюкзаком и ящиком",state.manual?"Состояние тела или перенос напарника":"Состояние и перенос доступны в новых мирах","Быстрая помощь или отмена действия",state.manual?"Эвакуация автоматически. E — платный лифт или выход с полигона":"Эвакуация у выхода, на полигоне — возврат",state.manual?"Выбор слота, перезарядка, прицеливание и выстрел":"Перезарядка, прицеливание и выстрел в игре","Сеть или скрыть интерфейс вылазки","Закрыть панель или открыть меню"};
            for(int i=0;i<a.Length;i++)
            {
                float y=137+i*37;
                Text(300,y,236,38,a[i],17,Amber);
                Text(548,y,596,38,b[i],17,Paper);
            }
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

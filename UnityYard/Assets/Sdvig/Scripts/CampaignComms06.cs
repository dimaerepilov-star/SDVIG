using System;
using System.Linq;
using UnityEngine;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static readonly string[] channels06={"Рядом","Группа","Сервер"};
        static readonly string[] levels06={"Шёпот","Разговор","Крик"};
        static readonly string[] actions06={"Держать позицию","Вперёд","Нужна помощь","Подойди","Стоп","За мной"};
        internal bool ChatTyping06;
        internal string chatText06="";
        internal int chatChannel06,historyOffset06,quickCount06;
        bool PassiveComms06=>!InField || showUI;
        internal bool ChatVisible06=>ChatTyping06 || PassiveComms06 && Time.unscaledTime-lastMessage06<5;
        internal bool SpeakerVisible06=>PassiveComms06 && Bindings.Current.indicator06 && Time.unscaledTime-lastSpeech06<.3f;
        float wheelStart06=-1;
        bool routeRadio06;
        void ClearComms06()
        {
            history06.Clear();chatText06=speaker06="";ChatTyping06=false;
            chatChannel06=historyOffset06=0;lastMessage06=lastSpeech06=-100;
            wheelStart06=-1;routeRadio06=false;radio06=null;
            localOut06=radioOut06=null;lastPacket06=null;encoded06=null;
        }
        internal void Tune06(int model=-1,int channel=-1,int frequency=-1,int network=-1,bool? receive=null,bool charge=false)
        {
            var r=radio06;
            if(r==null)return;
            Command("tune06",channel<0?r.channel:channel,rev:frequency<0?r.frequency:frequency,
                gate:model<0?r.model:model,line:network<0?r.network:network,take:receive??r.receive,modern:charge);
        }
        void Quick06(int index)
        {
            quickCount06++;
            Command("quick06",index,line:Bindings.Current.level06,take:routeRadio06 && index<4);
        }
        bool CommsInput06()
        {
            bool escape=(ChatTyping06 || window is Window.Radio06 or Window.Wheel06) && host.KeyDown(KeyCode.Escape);
            if(ChatTyping06)
            {
                if(Bindings.Down("nextChat06"))chatChannel06=(chatChannel06+1)%3;
                if(escape || Bindings.Down("chat06"))
                {
                    if(!escape && !string.IsNullOrWhiteSpace(chatText06))Command("chat06",chatChannel06,chatText06);
                    ChatTyping06=false;chatText06="";unfocus=true;walk.Capture(Captures);
                }
                return true;
            }
            if(window is Window.Radio06 or Window.Wheel06)
            {
                if(escape || window==Window.Radio06 && Bindings.Down("tune06"))
                {
                    if(window==Window.Radio06)Bindings.Apply(Bindings.Current);
                    Open(Window.None);
                }
                return true;
            }
            if(window!=Window.None || coop05?.watch>0 || player?.down>0)
            {EndMic06();wheelStart06=-1;return false;}
            if(Bindings.Down("chat06"))
            {
                EndMic06();StopInput();ChatTyping06=true;walk.Capture(false);historyOffset06=0;return true;
            }
            if(Bindings.Down("tune06")){EndMic06();Open(Window.Radio06);return true;}
            if(Bindings.Down("level06"))
            {
                var p=Bindings.Current;p.level06=(p.level06+1)%3;Say(levels06[p.level06],audible:false);
            }
            if(Bindings.Down("channel06") && radio06!=null)
            {Tune06(channel:radio06.channel%16+1);Say("Канал "+(radio06.channel%16+1),audible:false);}
            for(int i=0;i<6;i++)if(Bindings.Down("action06"+i)){Quick06(i);return true;}
            if(Bindings.Down("wheel06"))wheelStart06=Time.unscaledTime;
            if(wheelStart06>=0)
            {
                if(Time.unscaledTime-wheelStart06>=Bindings.Current.hold)
                {wheelStart06=-1;EndMic06();Open(Window.Wheel06);return true;}
                if(!Bindings.Held("wheel06")){wheelStart06=-1;Quick06(Bindings.Current.first06);return true;}
            }
            Capture06();
            return false;
        }
        void CommsHud06()
        {
            var p=Bindings.Current;
            if(SpeakerVisible06)
            {
                Fill(536,90,368,39,P.Panel);
                T04(542,90,356,39,speaker06,17,P.Accent,Mid);
            }
            if(!ChatVisible06)return;
            var lines=history06.Where(m=>(p.visible06 & 1<<m.channel)!=0).Reverse().ToArray();
            if(!ChatTyping06 && lines.Length==0)return;
            int count=ChatTyping06?10:3;
            var panel=new Rect(34,ChatTyping06?314:552,650,ChatTyping06?390:106);
            var e=Event.current;
            if(ChatTyping06 && panel.Contains(e.mousePosition) && e.type==EventType.ScrollWheel)
            {historyOffset06=Mathf.Clamp(historyOffset06+(int)Mathf.Sign(e.delta.y)*-2,0,Math.Max(0,lines.Length-count));e.Use();}
            Fill(panel.x,panel.y,panel.width,panel.height,P.Shade(.95f));
            for(int i=0;i<count && i+historyOffset06<lines.Length;i++)
            {
                var m=lines[i+historyOffset06];
                string prefix=m.gesture?"Жест":m.radio?"Радио":channels06[m.channel];
                T04(48,panel.y+8+29*(count-i-1),622,29,prefix+"  ·  "+m.name+"   "+m.text,16,m.quick?P.Accent:P.Text);
            }
            if(!ChatTyping06)return;
            T04(49,618,620,32,Bindings.Hint("nextChat06")+"   "+channels06[chatChannel06]+"     "+Bindings.Hint("chat06")+"   Отправить     Esc   Закрыть",15,P.Secondary);
            GUI.SetNextControlName("chat06");
            chatText06=GUI.TextField(new Rect(48,653,620,37),chatText06,240);
            GUI.FocusControl("chat06");
        }
        void WheelPanel06()
        {
            string[] category={"Тактика","Взаимодействие","Жест"};
            var p=Bindings.Current;
            for(int j=0;j<6;j++)
            {
                int i=(j+p.first06)%6;
                float a=j*Mathf.PI/3,x=584+Mathf.Sin(a)*352,y=373-Mathf.Cos(a)*231;
                Fill(x,y-28,272,28,P.Background);
                T04(x,y-28,272,28,category[i/2]+"   ·   "+Bindings.Hint("action06"+i),15,P.Secondary,Mid);
                if(B04(x,y,272,54,actions06[i],j==0)){Quick06(i);Open(Window.None);}
            }
            if(B04(580,341,280,44,routeRadio06?"По рации":"Местная речь",routeRadio06))routeRadio06=!routeRadio06;
            if(B04(580,397,280,44,"Закрыть"))Open(Window.None);
        }
        void RadioPanel06()
        {
            var r=radio06;var p=Bindings.Current;
            Fill(170,60,1100,690,P.Background);Fill(170,60,1100,82,P.Panel);
            T04(207,61,670,78,"СВЯЗЬ",28);
            if(B04(1076,82,154,40,"Закрыть")){Bindings.Apply(p);Open(Window.None);return;}
            if(r==null){T04(208,166,800,46,"Ожидание состояния рации");return;}
            string[] slots={"Снять","Р-1 · местная","Р-2 · с ретранслятором"};
            T04(208,157,520,37,"Слот рации   /   снаряжение на базе",18,P.Secondary);
            for(int i=0;i<3;i++)if(B04(208+i*167,202,160,48,slots[i],r.model==i,zone==0))Tune06(model:i);
            T04(208,265,495,40,$"Заряд {r.charge:0.0}%    Сигнал {r.signal}%    "+(r.relay?"Есть сеть":"Без ретранслятора"),16);
            if(B04(208,315,236,42,r.receive?"Приём включён":"Приём отключён",r.receive))Tune06(receive:!r.receive);
            if(B04(456,315,243,42,"Зарядить",false,zone==0 && r.model!=0))Tune06(charge:true);
            void Adjust(int row,string title,Action<int> apply)
            {
                int y=371+row*51;
                T04(208,y,333,42,title);
                if(B04(549,y,69,42,"−"))apply(-1);
                if(B04(630,y,69,42,"+"))apply(1);
            }
            Adjust(0,"Канал   "+r.channel,i=>Tune06(channel:(r.channel+15+i)%16+1));
            Adjust(1,"Частота   "+r.frequency+" кГц",i=>Tune06(frequency:Mathf.Clamp(r.frequency+i*25,400000,480000)));
            Adjust(2,"Групповая сеть   "+r.network,i=>Tune06(network:(r.network+98+i)%99+1));
            Adjust(3,"Приём   "+p.receive06+"%",i=>p.receive06=Mathf.Clamp(p.receive06+i*5,0,100));
            Adjust(4,"Речь   "+levels06[p.level06],i=>p.level06=(p.level06+3+i)%3);
            T04(750,157,480,37,"Чат    /    видимость и уведомления",18,P.Secondary);
            for(int i=0;i<3;i++)
            {
                int mask=1<<i,y=202+i*54;
                T04(750,y,126,46,channels06[i]);
                if(B04(875,y,165,46,(p.visible06&mask)!=0?"Виден":"Скрыт",(p.visible06&mask)!=0))p.visible06^=mask;
                if(B04(1051,y,178,46,(p.alerts06&mask)!=0?"Уведомлять":"Тихо",(p.alerts06&mask)!=0))p.alerts06^=mask;
            }
            T04(750,380,480,38,"Быстрые команды",18,P.Secondary);
            if(B04(750,430,480,44,"Коротко   ·   "+actions06[p.first06]))p.first06=(p.first06+1)%6;
            if(B04(750,487,480,44,routeRadio06?"Команды по рации":"Команды голосом",routeRadio06))routeRadio06=!routeRadio06;
            T04(750,545,490,36,Bindings.Hint("wheel06")+"   Удерживать для кругового меню");
            T04(750,589,490,36,Bindings.Hint("chat06")+"   Чат       "+Bindings.Hint("group")+"   Громкость участника");
            T04(208,658,1010,50,Bindings.Hint("talk06")+"   Говорить       "+Bindings.Hint("radio06")+"   Передавать       "+
                Bindings.Hint("level06")+"   Громкость речи       "+Bindings.Hint("channel06")+"   Канал       "+Bindings.Hint("settings")+"   Устройства",16,P.Accent);
        }
    }
}

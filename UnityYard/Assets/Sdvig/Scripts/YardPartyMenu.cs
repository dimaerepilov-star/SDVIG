using System;
using UnityEngine;

namespace Sdvig.Yard
{
    // The F2 panel is shared by the courtyard, base, sector and both co-op launchers.
    public sealed partial class YardCoop
    {
        const float MenuWidth=892,MenuHeight=552,PaneWidth=570;
        static readonly Color Rail=new Color(.064f,.091f,.081f,.985f);
        static readonly Color Panel=new Color(.11f,.144f,.128f,.985f);
        static readonly Color Subtle=new Color(.737f,.798f,.749f);
        static readonly Color Accent=new Color(1f,.77f,.384f);
        static readonly Color MutedField=new Color(.158f,.21f,.184f);
        static readonly Color Warn=new Color(1f,.705f,.613f);

        void Menu()
        {
            if(clearFocus){GUI.FocusControl(null);clearFocus=false;}
            float x=(width-MenuWidth)*.5f,y=(height-MenuHeight)*.5f;
            Fill(new Rect(0,0,width,height),new Color(.024f,.041f,.035f,.46f));
            Fill(new Rect(x,y,252,MenuHeight),Rail);
            Fill(new Rect(x+252,y,640,MenuHeight),Panel);
            if(Event.current.type==EventType.Repaint)
            {
                var matrix=GUI.matrix;
                for(int i=0;i<3;i++)
                {
                    GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(x+30+12*i,y+53,0),Quaternion.Euler(0,0,33f),Vector3.one);
                    Fill(new Rect(-3,-29,6,29),Accent);
                }
                GUI.matrix=matrix;
            }
            Text(x+81,y+19,145,44,"СДВИГ",28,Paper);
            Text(x+28,y+63,204,26,"ДВОР 17    /    "+Application.version,13,Subtle);
            void Tab(ShiftTab page,string title,int index)
            {
                var r=new Rect(x+15,y+123+58*index,222,52);
                bool on=shiftPage==page;
                bool hover=r.Contains(Event.current.mousePosition);
                if(on || hover)Fill(r,on?Field:MutedField);
                Text(r.x+16,r.y,194,52,title,18,on?Amber:Paper);
                if(on)Fill(new Rect(r.x+194,r.y+23,7,7),Accent);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none))
                {
                    error=null;
                    SelectShift(page);
                }
            }
            Tab(ShiftTab.Session,Playing?"Моя смена":"Создать смену",0);
            Tab(ShiftTab.Visit,"Войти к другу",1);
            Tab(ShiftTab.Sound,"Звук",2);
            if(Playing && socket?.MainGame==true && Ready)
            {
                Text(x+30,y+326,203,26,(latency<0?"Измеряем связь":latency+" мс")+"     "+(measuredFps>0?measuredFps+" FPS":""),16,Subtle);
                if(measuredFps>0)
                {
                    Text(x+30,y+357,210,24,"Вход   "+rxRate.ToString("0.#")+" КБ/с",14,Subtle);
                    Text(x+30,y+382,210,24,"Выход   "+txRate.ToString("0.#")+" КБ/с",14,Subtle);
                }
            }
            if(Button(new Rect(x+24,y+426,204,45),Playing?"Продолжить":"Учебный двор"))Resume();
            if(Button(new Rect(x+24,y+481,204,45),Playing?"Отключиться":"Выйти из игры"))
            {
                if(Playing){Leave();if(usesTitle)ShowTitle();else Open();}
                else Application.Quit();
                return;
            }
            float pane=x+287;
            if(shiftPage==ShiftTab.Sound)
            {
                Text(pane,y+24,PaneWidth,46,"Звук",30,Paper);
                Text(pane,y+85,PaneWidth,29,"Громкость сохраняется на этом компьютере.",16,Subtle);
                DrawMixer(pane,y+147,PaneWidth);
                if(Button(new Rect(pane,y+470,PaneWidth,52),Playing?"Продолжить":"К выбору смены",true))
                { if(Playing)Resume();else SelectShift(ShiftTab.Session); }
                return;
            }
            if(shiftPage==ShiftTab.Visit)VisitMenu(pane,y);
            else if(!Playing)CreateMenu(pane,y);
            else CurrentMenu(pane,y);
        }

        void RoomLines(float x,float y,string value,Color color,int size=16,float h=58)
        {
            label.wordWrap=true;
            Text(x,y,PaneWidth,h,value,size,color,TextAnchor.UpperLeft);
            label.wordWrap=false;
        }

        void ProfileFields(float x,float y)
        {
            Text(x,y,253,26,"Имя в игре",16,Paper);
            string next=Entry(new Rect(x,y+34,267,47),"name",nickname,16);
            if(next!=nickname){nickname=next;error=null;}
            if(nickname.Length==0 && GUI.GetNameOfFocusedControl()!="name")
                Text(x+12,y+34,245,47,"Из профиля",16,Faint);
            Text(x+291,y,279,26,"Профиль на этом ПК",16,Paper);
            for(int i=1;i<=4;i++)
                if(Button(new Rect(x+291+71*(i-1),y+34,66,47),i.ToString(),i==slot))
                {slot=i;error=null;clearFocus=true;}
        }

        void CreateMenu(float x,float y)
        {
            Text(x,y+24,370,46,"Запуск смены",30,Paper);
            Text(x+364,y+28,206,40,"До 4 игроков",16,Subtle,TextAnchor.MiddleRight);
            Text(x,y+88,PaneWidth,28,"Сохранение на этом ПК",17,Faint);
            if(Button(new Rect(x,y+123,278,54),"Восток    17002",!startWest)){startWest=false;error=null;}
            if(Button(new Rect(x+292,y+123,278,54),"Запад    17005",startWest)){startWest=true;error=null;}
            Text(x,y+183,PaneWidth,29,startWest?"Приёмка и склад с боковым выходом.":"Основной двор. Начни здесь, если играешь впервые.",15,Subtle);
            ProfileFields(x,y+243);
            if(error!=null)RoomLines(x,y+362,error,Warn);
            else
            {
                Text(x,y+358,PaneWidth,27,"Из разных домов",18,Amber);
                RoomLines(x,y+394,"Войдите в одну сеть Radmin VPN. После запуска выбери сеть и открой вход для друга.",Faint);
            }
            if(Button(new Rect(x,y+470,PaneWidth,52),"Запустить смену",true))StartShift();
        }

        void VisitMenu(float x,float y)
        {
            Text(x,y+24,PaneWidth,46,"Войти к другу",30,Paper);
            RoomLines(x,y+84,"Подключись к той же сети Radmin VPN или Wi-Fi. Попроси друга скопировать приглашение в меню F2.",Faint);
            Text(x,y+153,PaneWidth,26,"Приглашение",16,Paper);
            var box=new Rect(x,y+188,410,47);
            bool filled=guestInvite.Contains("#");
            if(filled)
            {
                Fill(box,MutedField);
                Text(box.x+14,box.y,300,box.height,"Приглашение добавлено",16,Good);
                if(Button(new Rect(box.xMax-110,box.y,110,47),"Убрать"))
                {guestInvite="";clearFocus=true;error=null;}
            }
            else
            {
                string draft=Entry(box,"invitation",guestInvite,160);
                if(draft!=guestInvite){guestInvite=draft;error=null;}
                if(guestInvite=="" && GUI.GetNameOfFocusedControl()!="invitation")
                    Text(box.x+12,box.y,379,47,"Ссылка из игры или адрес",16,Faint);
            }
            if(Button(new Rect(x+420,y+188,150,47),"Вставить"))PasteInvitation();
            ProfileFields(x,y+263);
            if(error!=null)RoomLines(x,y+370,error,Warn);
            else if(Playing)RoomLines(x,y+370,"При входе ты покинешь текущую смену. Напарники смогут продолжить игру.",Amber);
            else if(previousInvite!="" && guestInvite=="")
            {
                if(Button(new Rect(x,y+375,PaneWidth,45),"Вставить последнее приглашение"))
                {guestInvite=previousInvite;clearFocus=true;}
            }
            else RoomLines(x,y+370,"На разных ПК можно выбрать одинаковый номер. Чтобы продолжить игру, оставь свой прежний профиль.",Subtle);
            bool enter=Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.Return;
            if(Button(new Rect(x,y+470,PaneWidth,52),"Подключиться",true) || enter)
            {
                if(enter)Event.current.Use();
                GUI.FocusControl(null);
                VisitShift();
            }
        }

        void CurrentMenu(float x,float y)
        {
            Text(x,y+24,390,46,Ready?"Состав смены":"Подключение",30,Paper);
            if(!Ready || !socket.MainGame)
            {
                RoomLines(x,y+98,!Ready?"Ждём ответ сервера. Для остановки выбери «Отключиться».":"Сервер учебного двора. Для кампании отключись и выбери «Создать смену».",Faint);
                return;
            }
            Text(x+355,y+25,215,44,"Двор "+socket.Seed+"     "+Math.Max(1,online)+" / 4",17,Subtle,TextAnchor.MiddleRight);
            int mine=InGame?game.state.me.id:state.me.id;
            for(int i=0;i<4;i++)
            {
                var member=i<roster.Length?roster[i]:null;
                bool me=member!=null && member.id==mine;
                float top=y+90+i*39;
                if(i%2==0)Fill(new Rect(x,top,PaneWidth,39),MutedField);
                if(member==null)
                {
                    Text(x+14,top,254,39,"Свободное место",15,Subtle);
                    continue;
                }
                Text(x+14,top,290,39,member.name,17,me?Amber:Paper);
                if(me)Text(x+300,top,60,39,"Ты",15,Amber);
                Text(x+354,top,202,39,CrewPlace(member.zone),15,Faint,TextAnchor.MiddleRight);
            }
            Fill(new Rect(x,y+260,PaneWidth,1),Field);
            if(!saveOk)
            {
                RoomLines(x,y+294,"Сервер не смог сохранить мир. Проверь место на диске и доступ к папке CampaignData.",Warn);
                if(Button(new Rect(x,y+470,PaneWidth,52),"Продолжить"))Resume();
                return;
            }
            if(!socket.Managed)
            {
                Text(x,y+288,PaneWidth,36,access!=""?"Ты в гостях":"Отдельный сервер",21,Amber);
                RoomLines(x,y+339,access!=""?"Чтобы получить общий зачёт, каждый должен принять контракт. Можно остаться на пульте или выйти в сектор вместе.":"Скопируй приглашение из окна сервера. Оставь его открытым до конца смены.",Faint,16,96);
                if(Button(new Rect(x,y+470,PaneWidth,52),"Продолжить",true))Resume();
                return;
            }
            if(Sharing)
            {
                string via=Array.Find(room.routes,r=>r.ip==room.address)?.name??"Выбранная сеть";
                Text(x,y+277,PaneWidth,39,"Вход открыт    /    "+via,21,Good);
                bool confirm=Time.unscaledTime<confirmUntil;
                if(confirm)RoomLines(x,y+338,"Все гости отключатся. Их прогресс сохранится. Для повторного входа понадобится новое приглашение.",Warn);
                else if(copiedUntil>Time.unscaledTime)RoomLines(x,y+338,"Ссылка скопирована. Отправь её другу в личном сообщении. Код действует до закрытия входа.",Good);
                else RoomLines(x,y+338,"Друг запускает Join.cmd и вставляет ссылку. Смена продолжится без тебя, пока на сервере есть игроки.",Faint);
                Text(x,y+419,PaneWidth,27,"F2   Вернуться к приглашению во время игры",15,Subtle);
                if(Button(new Rect(x,y+470,343,52),confirm?"Оставить открытым":waitingRoom?"Подождите…":"Скопировать приглашение",true) && !waitingRoom)
                { if(confirm)confirmUntil=0;else CopyInvitation(); }
                if(Button(new Rect(x+355,y+470,215,52),confirm?"Да, закрыть":"Закрыть вход") && !waitingRoom)
                {
                    if(!confirm)confirmUntil=Time.unscaledTime+6f;
                    else RequestRoom("close");
                }
                return;
            }
            var routes=room?.routes;
            int count=routes?.Length??0;
            Text(x,y+273,324,37,"Сеть для друга",20,Paper);
            if(Button(new Rect(x+423,y+275,147,36),"Обновить") && !waitingRoom)RequestRoom("list");
            if(count>0)
            {
                var net=routes[selectedRoute];
                float w=count>1?406:PaneWidth;
                Fill(new Rect(x,y+325,w,48),MutedField);
                Text(x+13,y+325,w-26,48,net.name,17,Amber);
                if(count>1)
                {
                    Text(x+w-192,y+325,179,48,(selectedRoute+1)+" из "+count,15,Subtle,TextAnchor.MiddleRight);
                    if(Button(new Rect(x+418,y+325,152,48),"Другая сеть") && !waitingRoom)
                    {selectedRoute=(selectedRoute+1)%count;roomNote=null;}
                }
                string help=net.name=="Локальная сеть"?
                    "Для одной домашней сети. Если друг в другом доме, выбери Radmin VPN на обоих ПК.":
                    net.name=="На этом ПК"?"Вход доступен только на этом компьютере.":
                    "Войдите в одну сеть "+net.name+". Открой вход и скопируй приглашение для друга.";
                RoomLines(x,y+392,string.IsNullOrEmpty(roomNote)?help:roomNote,string.IsNullOrEmpty(roomNote)?Faint:Warn);
            }
            else RoomLines(x,y+330,waitingRoom?"Проверяем доступные сети…":roomNote!="" && roomNote!=null?roomNote:
                "Сеть не найдена. Запусти Radmin VPN или подключись к домашней сети. Затем нажми «Обновить».",Faint,16,115);
            if(count==0)
            {
                if(Button(new Rect(x,y+470,PaneWidth,52),"Продолжить одному",true))Resume();
            }
            else if(Button(new Rect(x,y+470,PaneWidth,52),waitingRoom?"Подождите…":"Открыть вход для друга",true) && !waitingRoom)
                RequestRoom("open");
        }
    }
}

using System;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        enum TitlePage { Home, Create, Load, Visit, Character, Feedback }
        TitlePage titlePage;
        bool front,usesTitle,inviteAfterStart;
        WorldSlot draft;
        int listPage;
        Texture2D titleFade;
        static readonly string[] difficultyNames={"Спокойная","Обычная","Тяжёлая"};

        void ShowTitle(string reason=null)
        {
            usesTitle=front=true;
            opened=Time.frameCount;
            titlePage=TitlePage.Home;
            clearFocus=true;
            menu=help=dispatch=false;
            walk.Capture(false);
            walk.ShowServiceCase(false);
            walk.worker.Visible=true;
            walk.worker.TakeControl();
            walk.worker.Restart(walk.West,true);
            walk.worker.transform.rotation=Quaternion.Euler(0,214,0);
            walk.hands.Show(false);
            atmosphere=new YardAtmosphere(walk);
            atmosphere.Synchronize(0,0);
            error=reason;
            settings.SetupDisplay(bindings.Folder,walk.AutomatedInput || Application.isEditor);
            ReadSlots();
            SetTitleScene();
        }
        void HideTitle()
        {
            StopTitleMusic();
            walk.Mix.Save();
            atmosphere?.Dispose();
            atmosphere=null;
            front=false;
            walk.worker.Visible=true;
            walk.worker.Equip(false,false);
            walk.worker.Restart(walk.West,false);
            walk.PositionCamera();
        }
        void TitleView()
        {
            RenderTitleScene();
            atmosphere?.Render(null,false);
        }
        void BackToTitle()
        {
            if(titlePage==TitlePage.Character){titlePage=TitlePage.Create;clearFocus=true;error=null;return;}
            if(titlePage==TitlePage.Create && editRules){editRules=false;titlePage=TitlePage.Load;clearFocus=true;error=null;return;}
            attachReport=false;
            error=null;
            clearFocus=true;
            titlePage=TitlePage.Home;
        }

        void TitleShade(float edge,bool home)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var shade=EntryPalette.Background;
            if(!home)
            {
                Fill(new Rect(0,0,edge,height),shade);
                Fill(new Rect(edge-2,0,2,height),EntryPalette.Line);
                return;
            }
            // One continuous quad. Adjacent narrow IMGUI rects snap to different
            // pixels under fractional scaling and leave seams across the courtyard.
            if(!titleFade)
            {
                const int size=256;
                titleFade=new Texture2D(size,1,TextureFormat.RGBA32,false)
                {
                    name="Затемнение меню",wrapMode=TextureWrapMode.Clamp,
                    filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave
                };
                var ramp=new Color32[size];
                for(int i=0;i<size;i++)ramp[i]=new Color32(255,255,255,(byte)(255-i));
                titleFade.SetPixels32(ramp);
                titleFade.Apply(false,true);
            }
            const float fade=240;
            Color previous=GUI.color;
            GUI.color=shade;
            GUI.DrawTextureWithTexCoords(new Rect(0,0,edge+fade,height),titleFade,new Rect(-edge/fade,0,1+edge/fade,1));
            GUI.color=previous;
        }

        void DrawTitle()
        {
            float x=Mathf.Max(62,(width-1450)*.5f),y=(height-720)*.5f;
            Event layout=null;
            if(campaignTest && proofClick!=null && Event.current.type==EventType.Layout)
            {
                layout=Event.current;
                Event.current=proofClick;
                proofClick=null;
                Event.current.mousePosition=proofPosition+new Vector2(x,y);
            }
            if(clearFocus){GUI.FocusControl(null);clearFocus=false;}
            bool home=titlePage==TitlePage.Home;
            float edge=x+(home?387:titlePage==TitlePage.Load || titlePage==TitlePage.Create?1160:622);
            TitleShade(edge,home);
            if(home)TitleHome(x,y);
            else
            {
                if(Button(new Rect(x,y+47,121,40),"←    Назад"))BackToTitle();
                Text(x+152,y+47,418,40,"СДВИГ     /     ДВОР 17",17,EntryPalette.Secondary,TextAnchor.MiddleRight);
                switch(titlePage)
                {
                    case TitlePage.Character:TitleCharacter(x,y+106);break;
                    case TitlePage.Feedback:FeedbackMenu(x,y);break;
                    case TitlePage.Visit:VisitMenu(x,y+103);break;
                    case TitlePage.Load:TitleLoad(x,y+106);break;
                    case TitlePage.Create:TitleCreate(x,y+106);break;
                }
                if(titlePage!=TitlePage.Visit && error!=null)RoomLines(x,y+647,error,Warn,15,51);
            }
            if(layout!=null)Event.current=layout;
        }

        void TitleHome(float x,float y)
        {
            if(Event.current.type==EventType.Repaint)
            {
                var matrix=GUI.matrix;
                for(int i=0;i<3;i++)
                {
                    GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(x+8+21*i,y+147+(bindings.Current.effects?1.5f*Mathf.Sin(Time.unscaledTime*1.6f+i):0),0),Quaternion.Euler(0,0,30),Vector3.one);
                    Fill(new Rect(-6,-64,12,64),EntryPalette.Accent);
                }
                GUI.matrix=matrix;
            }
            Text(x+102,y+63,317,105,"СДВИГ",72,EntryPalette.Text);
            Text(x+3,y+165,411,32,"Д В О Р    1 7     /     П Р О М З О Н А",14,EntryPalette.Secondary);

            bool saved=worlds.Count>0;
            Vector2 pointer=campaignTest && proofHover.HasValue?new Vector2(x,y)+proofHover.Value:Event.current.mousePosition;
            continueCardVisible=false;
            void Row(int index,string name,bool enabled=true)
            {
                var rect=new Rect(x,y+236+58*index,352,52);
                bool main=index==menuFocus;
                bool hover=enabled && rect.Contains(pointer);
                if(main || hover)Fill(rect,main?EntryPalette.Panel:EntryPalette.Line);
                if(main || hover)Fill(new Rect(rect.x,rect.y+4,3,44),EntryPalette.Accent);
                Text(rect.x+16,rect.y-1,326,52,name,21,!enabled?EntryPalette.Secondary:main?EntryPalette.Accent:EntryPalette.Text);
                if(enabled && GUI.Button(rect,GUIContent.none,GUIStyle.none)){menuFocus=index;ChooseHome(index);}
            }
            Row(0,"Продолжить",saved);
            Row(1,"Новая игра");
            Row(2,"Загрузить игру",saved);
            Row(3,"Подключиться к другу");
            Row(4,"Настройки");
            Row(5,"Выход");
            if(!string.IsNullOrEmpty(error))RoomLines(x+16,y+590,error,Warn,15,57);
            else if(!saved)Text(x+16,y+590,396,28,"Сохранений пока нет. Создай новый мир.",15,EntryPalette.Accent);
            else if(menuFocus==0 || new Rect(x,y+236,352,52).Contains(pointer))
            {
                continueCardVisible=true;
                SlotCard(worlds[0],x+403,y+378,false);
            }
            if(saved && worlds[0].snapshot?.preview!=null)
            {
                var p=worlds[0].snapshot.preview;
                Fill(new Rect(x+403,y+54,488,74),EntryPalette.Panel);
                Text(x+421,y+59,458,28,"Улучшения базы    "+(p.projects?.Length??0)+"      ·      Гараж    "+p.garageLevel,16,EntryPalette.Accent);
                Text(x+421,y+89,458,27,worlds[0].snapshot.NetworkLabel,15,EntryPalette.Secondary);
            }
            Text(x+16,y+649,190,29,"СБОРКА    "+Application.version,13,EntryPalette.Secondary);
            if(Button(new Rect(x+195,y+646,160,35),"Обратная связь"))titlePage=TitlePage.Feedback;
        }

        bool expanded;
        void TitleCreate(float x,float y)
        {
            Text(x,y,570,46,editRules?"Правила мира":"Новая игра",31,EntryPalette.Text);
            Text(x,y+55,272,25,"Название мира",16,EntryPalette.Secondary);
            Text(x+299,y+55,270,25,"Планировка двора",16,EntryPalette.Secondary);
            if(editRules)Text(x,y+88,570,45,draft.title+"     /     "+(draft.west?"Запад":"Восток"),19,EntryPalette.Text);
            else
            {
                draft.title=Entry(new Rect(x,y+88,278,45),"world",draft.title,28);
                if(Button(new Rect(x+299,y+88,128,45),"Восток",!draft.west))draft.west=false;
                if(Button(new Rect(x+436,y+88,134,45),"Запад",draft.west))draft.west=true;
            }
            for(int i=0;i<5;i++)
            {
                var rect=i<3?new Rect(x+194*i,y+162,182,43):new Rect(x+290*(i-3),y+212,280,43);
                if(Button(rect,modes[i],draft.rules.mode==i))draft.rules=Rules.Preset(i);
            }
            var rules=draft.rules;
            Text(x,y+266,570,30,rules.Trophy,18,EntryPalette.Accent);
            RoomLines(x,y+307,rules.Loss,EntryPalette.Secondary,16,65);
            if(!editRules)
            {
                if(Button(new Rect(x,y+389,280,41),"Играть одному",!inviteAfterStart))inviteAfterStart=false;
                if(Button(new Rect(x+290,y+389,280,41),"Позвать друзей",inviteAfterStart))inviteAfterStart=true;
                Text(x,y+437,570,32,"Приглашения можно выдать и отозвать через "+bindings.Hint("menu")+".",15,EntryPalette.Secondary);
            }
            else RoomLines(x,y+388,"Изменения запишутся в историю мира. Для смены правил заверши вылазку.",EntryPalette.Secondary);
            if(Button(new Rect(x,y+482,570,51),editRules?"Изменить и войти":"К персонажу",true))NextCreation();
            x+=606;
            if(Button(new Rect(x,y+3,501,43),expanded?"Свернуть параметры":"Расширенные параметры"))expanded=!expanded;
            Text(x,y+53,500,28,"Параметр                      Выживание             Выбор",15,EntryPalette.Secondary);
            var values=rules.Values;
            for(int i=0;i<values.Length;i++)
            {
                float row=y+83+26*i;
                int normal=i==10?180:100;
                string unit=i==10?"":"%";
                bool storedOnly=i<3 || i>=6 && i!=10;
                Text(x,row,193,25,ruleLabels[i]+(storedOnly?" *":""),15,storedOnly?EntryPalette.Secondary:EntryPalette.Text);
                Text(x+195,row,95,25,normal+unit,15,EntryPalette.Secondary);
                Text(x+350,row,87,25,values[i]+unit,15,values[i]==normal?EntryPalette.Text:EntryPalette.Accent,TextAnchor.MiddleCenter);
                if(!expanded)continue;
                if(Button(new Rect(x+302,row,43,24),"−"))rules.Change(i,values[i]-5);
                if(Button(new Rect(x+443,row,43,24),"+"))rules.Change(i,values[i]+5);
            }
            if(expanded && rules.mode!=3)
            {
                if(Button(new Rect(x,y+452,501,35),rules.keepGear?"Свои вещи сохраняются":"Свои вещи теряются"))
                {rules.mode=4;rules.keepGear=!rules.keepGear;}
            }
            else Text(x,y+452,505,32,rules.keepGear?"Свои вещи сохраняются":"Свои вещи теряются",16,EntryPalette.Accent);
            RoomLines(x,y+494,"* Значение сохраняется. Влияние на мир пока недоступно.",EntryPalette.Secondary,14,48);
        }

        void TitleCharacter(float x,float y)
        {
            Text(x,y,570,46,"Персонаж",31,EntryPalette.Text);
            Text(x,y+69,570,39,draft.title+"    /    "+draft.Mode,20,EntryPalette.Accent);
            ProfileFields(x,y+144);
            RoomLines(x,y+255,"Профиль связывает персонажа с этим миром. Если оставить имя пустым, его назначит сервер.",EntryPalette.Secondary);
            RoomLines(x,y+353,draft.rules.Loss,EntryPalette.Accent,16,84);
            if(Button(new Rect(x,y+482,570,51),"Создать мир",true))PlaySlot(draft,true);
        }

        void SlotCard(WorldSlot item,float x,float y,bool full)
        {
            var s=item.snapshot;
            var h=item.hero;
            Fill(new Rect(x,y,530,full?465:270),EntryPalette.Panel);
            x+=20;y+=13;
            Text(x,y,492,38,item.title,23,EntryPalette.Accent);
            if(item.problem!=null){RoomLines(x,y+57,item.problem,Warn);return;}
            string clock=s==null?"Часы недоступны":"День "+(s.Clock.Day+1)+"    ·    "+s.Clock.TimeLabel+"    ·    "+s.Clock.Weather;
            Text(x,y+46,502,26,clock+"    ·    Сезон недоступен",15,EntryPalette.Text);
            Text(x,y+78,502,26,(h?.name??"Герой неизвестен")+"    ·    Профиль "+item.profile+"    ·    Уровень недоступен",15,EntryPalette.Text);
            Text(x,y+110,502,26,item.Mode+"   ·   База "+(s==null?"—":s.baseLevel.ToString())+
                (full && s!=null?"   ·   "+s.NetworkLabel:""),15,EntryPalette.Text);
            Text(x,y+142,502,26,item.visited==default?"Последний вход неизвестен":"Последний вход    "+item.visited.ToLocalTime().ToString("dd.MM.yyyy   HH:mm"),15,EntryPalette.Secondary);
            Text(x,y+174,502,26,(item.west?"Запад":"Восток")+"    ·    "+(s?.preview==null?"Состав неизвестен":"Группа    "+s.preview.group)+"    ·    Версия "+(s?.version.ToString()??"—"),15,EntryPalette.Secondary);
            Text(x,y+206,502,26,"Сохранено    "+item.saved.ToLocalTime().ToString("dd.MM.yyyy   HH:mm"),15,EntryPalette.Secondary);
            if(!full)return;
            Text(x,y+241,502,26,"Время игры    "+(s==null?"—":TimeSpan.FromSeconds(s.shiftTicks/30d).ToString(@"d\.hh\:mm\:ss"))+"    ·    Гараж "+(s?.preview?.garageLevel.ToString()??"—")+"    ·    Улучшения "+(s?.preview?.projects?.Length.ToString()??"—"),15,EntryPalette.Secondary);
            Text(x,y+274,502,26,item.rules?.Trophy??"Действуют прежние правила",15,EntryPalette.Accent);
            if(item.rules!=null)
            {
                var changes=new System.Collections.Generic.List<string>();
                int[] values=item.rules.Values;
                for(int i=0;i<values.Length;i++)
                    if(values[i]!=(i==10?180:100))changes.Add(ruleLabels[i]+" "+values[i]+(i==10?"":"%"));
                if(item.rules.keepGear)changes.Add("вещи остаются");
                if(item.rules.mode==3)changes.Add("гибель навсегда");
                label.wordWrap=true;
                Text(x,y+307,484,121,changes.Count==0?"Как в «Выживании»":string.Join("   ·   ",changes),14,EntryPalette.Secondary,TextAnchor.UpperLeft);
                label.wordWrap=false;
            }
        }

        void TitleLoad(float x,float y)
        {
            Text(x,y,570,50,"Загрузить игру",31,EntryPalette.Text);
            int pages=(worlds.Count+4)/5;
            for(int n=0;n<5 && listPage*5+n<worlds.Count;n++)
            {
                var item=worlds[listPage*5+n];
                var row=new Rect(x,y+68+82*n,548,74);
                Fill(row,item!=selection && row.Contains(Event.current.mousePosition)?EntryPalette.Line:EntryPalette.Panel);
                if(item==selection)Fill(new Rect(row.x,row.y,3,74),EntryPalette.Accent);
                Text(x+15,row.y+4,340,35,item.title,19,EntryPalette.Text);
                Text(x+350,row.y+4,183,35,item.saved.ToLocalTime().ToString("dd.MM.yyyy   HH:mm"),15,EntryPalette.Secondary,TextAnchor.MiddleRight);
                Text(x+15,row.y+38,525,27,(item.west?"Запад":"Восток")+"     /     "+item.Mode,15,EntryPalette.Accent);
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))selection=item;
            }
            if(pages>1)
            {
                if(listPage>0 && Button(new Rect(x,y+489,155,40),"Предыдущие"))selection=worlds[--listPage*5];
                Text(x+159,y+489,222,40,(listPage+1)+" / "+pages,17,EntryPalette.Text,TextAnchor.MiddleCenter);
                if(listPage+1<pages && Button(new Rect(x+392,y+489,155,40),"Следующие"))selection=worlds[++listPage*5];
            }
            if(selection==null)return;
            x+=584;
            SlotCard(selection,x,y,true);
            if(selection.Named && selection.rules!=null && Button(new Rect(x,y+482,240,51),"Правила мира"))
            {
                draft=JsonUtility.FromJson<WorldSlot>(JsonUtility.ToJson(selection));
                draft.rules=JsonUtility.FromJson<Rules>(JsonUtility.ToJson(selection.rules));
                editRules=true;expanded=true;titlePage=TitlePage.Create;
            }
            if(Button(new Rect(x+250,y+482,280,51),"Войти в мир",true))PlaySlot(selection,false);
        }
    }
}

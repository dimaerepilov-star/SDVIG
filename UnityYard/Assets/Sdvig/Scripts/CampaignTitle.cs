using System;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        enum TitlePage { Home, Create, Load, Visit, Settings, Profile, Feedback }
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
            ReadSlots();
        }
        void HideTitle()
        {
            walk.Mix.Save();
            atmosphere?.Dispose();
            atmosphere=null;
            front=false;
            walk.worker.Restart(walk.West,false);
            walk.PositionCamera();
        }
        void TitleView()
        {
            walk.view.transform.SetPositionAndRotation(new Vector3(.1f,1.31f,3.32f),Quaternion.Euler(6.6f,-1,0));
            atmosphere?.Render(null,false);
        }
        void BackToTitle()
        {
            if(titlePage==TitlePage.Settings || titlePage==TitlePage.Profile)
            {
                walk.Mix.Save();
                if(walk.Mix.ProfileError!=null) { error=walk.Mix.ProfileError;titlePage=TitlePage.Home;return; }
            }
            attachReport=false;
            error=null;
            clearFocus=true;
            titlePage=TitlePage.Home;
        }

        void TitleShade(float edge,bool home)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Fill(new Rect(0,0,width,height),new Color(.024f,.041f,.035f,.09f));
            var shade=new Color(.042f,.064f,.055f,home?.9f:.965f);
            if(!home)
            {
                Fill(new Rect(0,0,edge,height),shade);
                Fill(new Rect(edge-2,0,2,height),MutedField);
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
            float edge=x+(home?387:622);
            TitleShade(edge,home);
            if(home)TitleHome(x,y);
            else
            {
                if(Button(new Rect(x,y+47,121,40),"←    Назад"))BackToTitle();
                Text(x+152,y+47,418,40,"СДВИГ     /     ДВОР 17",17,Subtle,TextAnchor.MiddleRight);
                switch(titlePage)
                {
                    case TitlePage.Visit:VisitMenu(x,y+103);break;
                    case TitlePage.Load:TitleLoad(x,y+106);break;
                    case TitlePage.Create:TitleCreate(x,y+106);break;
                    case TitlePage.Profile:ProfileMenu(x,y);break;
                    case TitlePage.Feedback:FeedbackMenu(x,y);break;
                    case TitlePage.Settings:
                        Text(x,y+120,560,51,"Звук и камера",30,Paper);
                        DrawMixer(x,y+197,PaneWidth,true);
                        if(Button(new Rect(x,y+513,PaneWidth,50),"Сохранить и вернуться",true))BackToTitle();
                        if(Button(new Rect(x,y+575,278,44),"Профиль настроек")) { titlePage=TitlePage.Profile;error=walk.Mix.ProfileError; }
                        if(Button(new Rect(x+292,y+575,278,44),"Обратная связь")) { walk.Mix.Save();titlePage=TitlePage.Feedback;attachReport=false;error=null; }
                        break;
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
                    GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(x+8+21*i,y+147,0),Quaternion.Euler(0,0,30),Vector3.one);
                    Fill(new Rect(-6,-64,12,64),Accent);
                }
                GUI.matrix=matrix;
            }
            Text(x+102,y+63,317,105,"СДВИГ",72,Paper);
            Text(x+3,y+165,411,32,"Д В О Р    1 7     /     П Р О М З О Н А",14,Subtle);
            bool saved=worlds.Count>0;
            void Row(int index,string name,bool enabled,Action action)
            {
                var rect=new Rect(x,y+236+58*index,352,52);
                bool main=index==(saved?0:1);
                bool hover=enabled && rect.Contains(Event.current.mousePosition);
                if(main || hover)Fill(rect,main?hover?Paper:Accent:Field);
                Text(rect.x+16,rect.y-1,312,52,name,21,!enabled?new Color(.66f,.70f,.68f):main?Ink:Paper);
                if(main || hover)Text(rect.x+306,rect.y,30,50,"›",29,main?Ink:Accent,TextAnchor.MiddleCenter);
                if(enabled && GUI.Button(rect,GUIContent.none,GUIStyle.none)){clearFocus=true;error=null;action();}
            }
            Row(0,"Продолжить",saved,()=>PlaySlot(worlds[0],false));
            Row(1,"Новая игра",true,()=>{
                draft=new WorldSlot{title="Смена "+(worlds.Count+1)};
                slot=1;
                nickname="";
                inviteAfterStart=Array.IndexOf(Environment.GetCommandLineArgs(),"-startCoop")>=0;
                titlePage=TitlePage.Create;
            });
            Row(2,"Загрузить игру",saved,()=>{listPage=0;titlePage=TitlePage.Load;});
            Row(3,"Подключиться к другу",true,()=>titlePage=TitlePage.Visit);
            Row(4,"Настройки",true,()=>titlePage=TitlePage.Settings);
            Row(5,"Выход",true,()=>Application.Quit());
            if(!string.IsNullOrEmpty(error))
            {
                label.wordWrap=true;
                Text(x+16,y+580,376,68,error,15,Warn);
                label.wordWrap=false;
            }
            else if(saved)Text(x+16,y+590,396,28,"Последний мир     /     "+worlds[0].title,15,Amber);
            Text(x+16,y+649,374,29,"СБОРКА    "+Application.version,13,Subtle);
        }

        void TitleCreate(float x,float y)
        {
            Text(x,y,570,46,"Новая игра",31,Paper);
            Text(x,y+55,272,25,"Название мира",16,Subtle);
            Text(x+299,y+55,270,25,"Планировка двора",16,Subtle);
            draft.title=Entry(new Rect(x,y+88,278,45),"world",draft.title,28);
            if(Button(new Rect(x+299,y+88,128,45),"Восток",!draft.west))draft.west=false;
            if(Button(new Rect(x+436,y+88,134,45),"Запад",draft.west))draft.west=true;
            Text(x,y+149,570,26,"Сложность",16,Subtle);
            for(int i=0;i<3;i++)
                if(Button(new Rect(x+194*i,y+182,182,43),difficultyNames[i],draft.difficulty==i))draft.difficulty=i;
            Text(x,y+244,570,25,"Снаряжение после гибели",16,Subtle);
            if(Button(new Rect(x,y+277,280,43),"Оставить в рейде",!draft.keepGear))draft.keepGear=false;
            if(Button(new Rect(x+290,y+277,280,43),"Сохранить своё",draft.keepGear))draft.keepGear=true;
            RoomLines(x,y+327,draft.keepGear?
                "Взятые с базы вещи вернутся. Шанс получить трофей и его прочность снижены на 75 %.":
                "Напарник может вынести твои вещи до конца рейда. После провала карта очищается.",Faint,16,56);
            Text(x,y+394,238,38,"В начале смены",16,Subtle);
            if(Button(new Rect(x+191,y+392,160,40),"Играть одному",!inviteAfterStart))inviteAfterStart=false;
            if(Button(new Rect(x+362,y+392,208,40),"Позвать друзей",inviteAfterStart))inviteAfterStart=true;
            Text(x,y+437,570,32,"Вход для друзей можно открыть в любой момент через F2.",15,Subtle);
            if(Button(new Rect(x,y+482,570,51),"Создать мир",true))PlaySlot(draft,true);
        }

        void TitleLoad(float x,float y)
        {
            Text(x,y,570,50,"Загрузить игру",31,Paper);
            int pages=(worlds.Count+4)/5;
            for(int n=0;n<5 && listPage*5+n<worlds.Count;n++)
            {
                var item=worlds[listPage*5+n];
                var row=new Rect(x,y+68+82*n,570,74);
                Fill(row,row.Contains(Event.current.mousePosition)?Field:MutedField);
                Text(x+15,row.y+4,354,35,item.title,19,Paper);
                Text(x+369,row.y+4,183,35,item.saved.ToLocalTime().ToString("dd.MM.yyyy   HH:mm"),15,Subtle,TextAnchor.MiddleRight);
                string info=(item.west?"Запад":"Восток")+"     /     "+(item.Named?
                    difficultyNames[item.difficulty]+"     /     "+(item.keepGear?"Свои вещи сохраняются":"С потерей вещей"):"Прежняя кампания");
                Text(x+15,row.y+38,537,27,info,15,Amber);
                if(GUI.Button(row,GUIContent.none,GUIStyle.none)){PlaySlot(item,false);return;}
            }
            if(pages<2)return;
            if(listPage>0 && Button(new Rect(x,y+489,155,40),"Предыдущие"))listPage--;
            Text(x+159,y+489,252,40,(listPage+1)+" / "+pages,17,Paper,TextAnchor.MiddleCenter);
            if(listPage+1<pages && Button(new Rect(x+415,y+489,155,40),"Следующие"))listPage++;
        }
    }
}

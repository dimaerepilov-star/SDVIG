using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        static readonly Color Ink = new Color(.092f,.125f,.112f,.94f);
        static readonly Color Paper = new Color(1f,.979f,.916f);
        static readonly Color Amber = new Color(1f,.875f,.61f);
        static readonly Color Faint = new Color(.88f,.91f,.875f);
        static readonly Color Field = new Color(.21f,.272f,.24f);
        static readonly Color Good = new Color(.73f,.96f,.80f);
        GUIStyle label, edit;
        int previewStep;
        float ui, width, height;
        readonly Rect[] markers=new Rect[12];
        int markerCount;

        void OnGUI()
        {
            if(isolatedCampaignProof)
            {
                DrawIsolatedPatrolCaption();
                return;
            }
            if(!proofSurface || Event.current.type!=EventType.Repaint){DrawGameUI();return;}
            Debug.Log("[Campaign] offscreen GUI repaint");
            var before=RenderTexture.active;
            RenderTexture.active=proofSurface;
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
                DrawGameUI();
            }
            finally {GL.PopMatrix();RenderTexture.active=before;}
        }

        void DrawIsolatedPatrolCaption()
        {
            if(proofCaptionNpc<=0 || Event.current.type!=EventType.Repaint)return;
            if(game.PaintPatrolProofCaption(proofCaptionNpc,proofCaptionSequence))
                proofCaptionPaintFrame=Time.frameCount;
        }

        void DrawGameUI()
        {
            if (!walk || (!Active && !dispatch && (!walk.ShowOrders || hidden))) return;
            if (InGame && !menu) { game.Draw(); return; }
            label ??= new GUIStyle(GUI.skin.label) { font=walk.lettering,richText=false,
                padding=new RectOffset(),clipping=TextClipping.Clip,wordWrap=false };
            edit ??= new GUIStyle(GUI.skin.textField) { font=walk.lettering,fontSize=17,richText=false,
                alignment=TextAnchor.MiddleLeft,padding=new RectOffset(12,12,4,4),
                normal={ background=null,textColor=Paper },focused={ background=null,textColor=Paper },
                hover={ background=null,textColor=Paper },active={ background=null,textColor=Paper } };
            var saved=GUI.matrix;
            ui=Mathf.Min(Mathf.Clamp(Screen.width/1500f,.84f,1.35f),Screen.width/830f,Screen.height/(help&&!menu?800f:536f));
            if(front)ui=Mathf.Min(Screen.width/1280f,Screen.height/720f,1.8f);
            if (menu) ui=Mathf.Min(Screen.width/1330f,Screen.height/782f,1.8f);
            if (dispatch) ui=Mathf.Min(Screen.width/1112f,Screen.height/714f,1.8f);
            width=Screen.width/ui;
            height=Screen.height/ui;
            GUI.matrix=Matrix4x4.Scale(new Vector3(ui,ui,1f));
            if(pendingReplacement!=null)DrawReplacement();
            else if(front)DrawTitle();
            else if (dispatch && walk.Job!=null) DispatchPanel();
            else if (!Active) SoloShift();
            else if (menu)
            {
                Event layout=null;
                if(campaignTest && proofClick!=null && Event.current.type==EventType.Layout)
                {
                    layout=Event.current;
                    Event.current=proofClick;
                    proofClick=null;
                    Event.current.mousePosition=proofPosition+new Vector2((width-MenuWidth)*.5f,(height-MenuHeight)*.5f);
                }
                Menu();
                if(layout!=null)Event.current=layout;
            }
            else if (Ready) { if (!hidden) Hud(); }
            else if (Playing)
            {
                Rect r=new Rect((width-468)*.5f,height-122,468,84);
                Fill(r,Ink);
                Text(r.x+22,r.y+11,427,30,retries==0?"Подключение":"Восстанавливаем соединение",20,Amber);
                Text(r.x+22,r.y+44,425,24,(retries==0?"Проверяем профиль":"Попытка "+retries)+"      /      F2   Меню",15,Paper);
            }
            GUI.matrix=saved;
        }

        static void Fill(Rect area,Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }

        void Text(float x,float y,float w,float h,string text,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            label.fontSize=size;
            label.normal.textColor=color;
            label.alignment=anchor;
            GUI.Label(new Rect(x,y,w,h),text,label);
        }

        bool Button(Rect r,string text,bool hot=false)
        {
            bool over=r.Contains(Event.current.mousePosition);
            Fill(r,hot?(over?Paper:Amber):(over?new Color(.31f,.38f,.34f):Field));
            Text(r.x,r.y,r.width,r.height,text,16,hot?Ink:Paper,TextAnchor.MiddleCenter);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }

        string Entry(Rect r,string name,string value,int limit)
        {
            Fill(r,Field);
            if (GUI.GetNameOfFocusedControl()==name) Fill(new Rect(r.x,r.yMax-2,r.width,2),Amber);
            GUI.SetNextControlName(name);
            return GUI.TextField(r,value,limit,edit);
        }

        // Shared by the yard menu and the in-sector pause panel.
        internal void DrawMixer(float x,float y,float w,bool motion=false)
        {
            label??=new GUIStyle(GUI.skin.label){font=walk.lettering,richText=false,
                padding=new RectOffset(),clipping=TextClipping.Clip,wordWrap=false};
            var mix=walk.Mix;
            var e=Event.current;
            void Row(YardMix.Bus? bus,string title,int index)
            {
                float top=y+index*47+(bus.HasValue?0:6);
                int value=bus.HasValue?mix[bus.Value]:mix.CameraMotion,next=value;
                float start=x+183,end=x+w-126;
                var area=new Rect(start-6,top,end-start+12,39);
                int id=GUIUtility.GetControlID(FocusType.Keyboard,area);
                bool hover=area.Contains(e.mousePosition);
                if(e.type==EventType.MouseDown && e.button==0 && hover)
                    GUIUtility.keyboardControl=GUIUtility.hotControl=id;
                if(GUIUtility.hotControl==id && (e.type==EventType.MouseDown||e.type==EventType.MouseDrag||e.type==EventType.MouseUp))
                {
                    next=Mathf.RoundToInt(Mathf.InverseLerp(start,end,e.mousePosition.x)*100);
                    if(e.type==EventType.MouseUp)GUIUtility.hotControl=0;
                    e.Use();
                }
                bool focused=GUIUtility.keyboardControl==id;
                if(focused && e.type==EventType.KeyDown && (e.keyCode==KeyCode.LeftArrow||e.keyCode==KeyCode.RightArrow))
                {
                    next+=e.keyCode==KeyCode.RightArrow?5:-5;
                    e.Use();
                }
                bool minus=Button(new Rect(x+126,top,39,39),"−");
                bool plus=Button(new Rect(end+15,top,39,39),"+");
                next+=minus?-5:plus?5:0;
                if(next!=value)
                {
                    if(bus.HasValue)mix.Set(bus.Value,next);else mix.SetMotion(next);
                    if(bus==YardMix.Bus.Master && next>0 && walk.Muted)walk.ToggleSound();
                    value=bus.HasValue?mix[bus.Value]:mix.CameraMotion;
                }
                if((minus || plus) && !walk.Muted)
                    Click(1);
                Text(x,top,124,39,title,bus.HasValue?16:14,Paper);
                float point=Mathf.Lerp(start,end,value*.01f);
                Fill(new Rect(start,top+17,end-start,5),Field);
                Fill(new Rect(start,top+17,point-start,5),walk.Muted && bus.HasValue?Faint:Amber);
                Fill(new Rect(point-5,top+8,10,23),focused||hover?Paper:Amber);
                Text(end+56,top,70,39,value+" %",16,value>0?Paper:Faint,TextAnchor.MiddleRight);
            }
            Row(YardMix.Bus.Master,"Общая",0);
            Row(YardMix.Bus.Steps,"Шаги",1);
            Row(YardMix.Bus.Environment,"Окружение",2);
            Row(YardMix.Bus.Effects,"Эффекты",3);
            if(motion)Row(null,"Тряска камеры",5);
            if(Button(new Rect(x,y+193,w*.49f,40),walk.Muted?"Включить звук":"Выключить звук"))
                walk.ToggleSound();
            if(Button(new Rect(x+w*.51f,y+193,w*.49f,40),"Проверить шаги"))
            {
                if(!walk.Muted)
                {
                    if(!keySound)
                    {
                        keySound=gameObject.AddComponent<AudioSource>();
                        keySound.playOnAwake=false;
                    }
                    keySound.pitch=1;
                    mix.Footstep(keySound,FloorSound.Concrete,previewStep++,.76f);
                }
            }
        }

        static string RemoteArea(int zone)=>zone>0?"Сектор "+zone:zone==0?"База":"Полигон";

        void Hud()
        {
            if (AtCase && walk.supply.Inspecting && !help)
            {
                Banner(walk.supply.InspectionPrompt+(CanUnload?"    /    T  На склад":""),height-62,Amber);
                return;
            }
            int done=ModernHub?0:Done();
            float left=22, top=22;
            if (!ModernHub && OnOrders) OrderHud();
            else if(!ModernHub)
            {
                Fill(new Rect(left,top,313,173),Ink);
                Text(left+17,top+9,212,32,"Двор 17",23,Paper);
                Text(left+125,top+10,73,31,walk.Seed.ToString(),15,Faint);
                Text(left+212,top+10,84,31,done+" / 3",19,done==3?Good:Amber,TextAnchor.MiddleRight);
                Text(left+17,top+42,284,22,done==3?"Обход завершён":"Обход "+round.round,15,done==3?Good:Amber);
                for (int i=0;i<3;i++)
                {
                    var point=round.points[i];
                    float y=top+79+i*26;
                    Fill(new Rect(left+17+i*94,top+69,90,3),i<done?Good:Field);
                    Text(left+17,y,136,25,point.name,15,Paper);
                    string owner=point.by==0?"К осмотру":point.by==self.id?"Вы":point.byName;
                    Text(left+147,y,149,25,owner,owner.Length>14?12:14,point.by==0?Faint:Good,TextAnchor.MiddleRight);
                }
            }
            float right=width-304;
            float rosterHeight=58+state.team.Length*27;
            Fill(new Rect(right,top,282,rosterHeight+(atmosphere==null?0:31)),Ink);
            if(atmosphere!=null)
            {
                Fill(new Rect(right+17,top+rosterHeight-6,248,1),Field);
                Text(right+17,top+rosterHeight-3,126,25,Cycle.TimeLabel,15,Paper);
                Text(right+127,top+rosterHeight-3,138,25,Cycle.Weather,15,Paper,TextAnchor.MiddleRight);
            }
            Text(right+17,top+9,125,30,ModernHub?"Группа":"Смена",18,Paper);
            Text(right+199,top+9,66,30,state.team.Length+" / 4",16,Amber,TextAnchor.MiddleRight);
            int k=0;
            foreach (var member in state.team)
            {
                float y=top+43+k++*27;
                if(member.zone!=LocalYard)
                {
                    Fill(new Rect(right+17,y+7,10,10),Faint);
                    Text(right+37,y,145,24,member.name,member.name.Length>14?12:14,Paper);
                    Text(right+184,y,81,24,RemoteArea(member.zone),13,Faint,TextAnchor.MiddleRight);
                    continue;
                }
                foreach (var actor in crew)
                {
                    if (actor.Id!=member.id) continue;
                    Fill(new Rect(right+17,y+7,10,10),YardAvatar.Vest(actor.Uniform));
                    Text(right+37,y,145,24,member.name,member.name.Length>14?12:14,Paper);
                    Text(right+184,y,81,24,member.id==self.id?"Вы":actor.Area,13,Faint,TextAnchor.MiddleRight);
                }
            }
            markerCount=0;
            if(own.Visible && !firstPerson)
            {
                var helmet=walk.view.WorldToScreenPoint(own.Position+Vector3.up*own.Eye);
                if(helmet.z>.1f)markers[markerCount++]=new Rect(helmet.x/ui-52,height-helmet.y/ui-62,104,121);
            }
            markers[markerCount++]=new Rect(right-12,top,308,rosterHeight+
                (attendant!=null && !help && (attendant.Position-own.Position).sqrMagnitude<144?157:37));
            foreach (var other in crew)
            {
                if (other==own) continue;
                var pos=other.Position+Vector3.up*(other.Eye+.45f);
                if (Physics.Linecast(walk.view.transform.position,pos,1)) continue;
                // Keep a distant name from appearing on the local worker's helmet.
                if (own.Visible)
                {
                    var eye=walk.view.transform.position;
                    var line=(pos-eye).normalized;
                    var head=own.Position+Vector3.up*1.65f;
                    float along=Vector3.Dot(head-eye,line);
                    if (along>0 && along<Vector3.Distance(pos,eye) &&
                        Vector3.SqrMagnitude(eye+line*along-head)<.105f) continue;
                }
                foreach (var member in state.team)
                    if (member.id==other.Id) Marker(pos,member.name,YardAvatar.Vest(other.Uniform));
            }
            if(!ModernHub && !help && state.duty!=null && attendant!=null)DutyHud(right,top+rosterHeight+39);
            DeskMarkers();
            if(ModernHub){HubControls();return;}
            Point near=Nearby();
            if (supplies && walk.ServiceVisible && !AtCase && (walk.supply.Label-own.Position).sqrMagnitude<20f*20f &&
                !Physics.Linecast(walk.view.transform.position,walk.supply.Label,1))
                Marker(walk.supply.Label,"Ящик 17",Paper);
            if (OnOrders) OrderMarkers(own.Position);
            else foreach (var p in round.points)
            {
                if (p.by>0 || p==near) continue;
                var pos=Local(p.x,p.y,p.z);
                int distance=Mathf.RoundToInt(Vector3.Distance(own.Position,pos));
                Marker(pos+Vector3.up*1.1f,p.name+"   "+distance+" м",Amber);
            }
            if (help)
            {
                bool showCase=walk.ServiceVisible;
                Fill(new Rect(22,208,313,LocalYard==Campus?(showCase?515:466):(showCase?436:413)),Ink);
                string[] bindings={"WASD","Shift","Пробел","C / Z","V","F","J","B","N","E","ПКМ","Tab","Q","F3","R","M","H","F2 / Esc"};
                string[] descriptions={"Ходьба","Бег","Прыжок","Присесть / лечь",firstPerson?"Вид от третьего лица":"Вид от первого лица",
                    LocalYard==Campus?"Служба / сдать у КПП":attendant!=null?"Приветствие / сдать у КПП":"Помахать рукой",own.Jacket?"Снять куртку":"Надеть куртку",self?.packWidth>0?"Вместимость рюкзака":own.Backpack?"Снять рюкзак":"Надеть рюкзак",
                    own.IsForeman?"Выбрать рабочего":"Выбрать мастера",walk.ServiceVisible?"Линия, ящик или точка":"Линия или точка","Рассмотреть вещи","Пульт и карта смены","Заказ или обход",
                    walk.ServiceVisible?"Вид ворот и ящика":"Вид ворот","Повторить после обхода",walk.Muted?"Включить звук":"Выключить звук","Скрыть панели","Сетевое меню"};
                int row=219;
                for (int i=0;i<bindings.Length;i++)
                {
                    if(!showCase && bindings[i]=="ПКМ")continue;
                    Text(40,row,76,25,bindings[i],15,Amber);
                    Text(116,row,216,25,descriptions[i],14,Paper);
                    row+=23;
                }
                if(LocalYard==Campus)
                {
                    row+=2;
                    Text(40,row,76,25,"G",15,Amber);
                    Text(116,row,216,25,"У КПП   /   Войти на базу",14,Paper);
                    row+=26;
                    if(showCase)
                    {
                        Text(40,row,76,25,"T",15,Amber);
                        Text(116,row,216,25,"Из ящика 17 на склад",14,Paper);
                        row+=26;
                    }
                    Text(40,row,76,25,"Y",15,Amber);
                    Text(116,row,216,25,"У КПП   /   На Окраину",14,Paper);
                }
            }
            string prompt=walk.Job!=null && Station>=0?StationHint()+"      Tab   Карта      Q   Заказ / обход":
                AtCase?walk.supply.Prompt:
                near!=null?"E     Проверить   /   "+near.name:
                OnOrders?"Tab   Карта и линии       Q   Обход       F1   Клавиши       F2   Сеть":
                done==3?"R     Начать новый обход      Q   Заказ":walk.Job!=null?"Tab   Карта       Q   Заказ       F1   Клавиши       F2   Сеть":
                "V   Камера       F   Помахать       F1   Клавиши       F2   Сеть";
            if (LocalYard==Campus && Station==0) prompt="G   База       Y   На окраину       E   Пульт КПП       Tab   Карта";
            if(NearDuty && state.duty!=null && !state.duty.paid)
                prompt=state.duty.have>=state.duty.qty?"F    Сдать со склада    /    "+state.duty.name+" ×"+state.duty.qty+"    "+Rubles.Gain(state.duty.reward):
                    "Дежурный    /    Доставь на склад    "+state.duty.name+" ×"+state.duty.qty;
            if(NearDesk>0)prompt="F    "+HubStop.At(NearDesk,walk.West).Name;
            Banner(prompt,height-72,near!=null || (walk.Job!=null && Station>=0) || (!OnOrders && done==3)?Amber:Paper);
            if (AtCase && walk.supply.Open) Banner(walk.supply.Contents+(CanUnload?"     T   На склад":""),height-121,Amber);
            else if (!string.IsNullOrEmpty(hint) && Time.unscaledTime<hintUntil) Banner(hint,height-121,Amber);
        }

        void HubControls()
        {
            if(help)
            {
                Fill(new Rect(22,22,308,353),Ink);
                int y=34;
                void Row(string key,string action)
                {
                    Text(39,y,82,26,key,15,Amber);
                    Text(121,y,198,26,action,14,Paper);
                    y+=27;
                }
                Row("WASD","Ходьба");
                Row("Shift","Бег");
                Row("Пробел","Прыжок");
                Row("C / Z","Присесть / лечь");
                Row("V",firstPerson?"Вид от третьего лица":"Вид от первого лица");
                Row("F","Обратиться / помахать");
                Row("G у КПП","Войти на базу");
                Row("Tab","Рюкзак на базе");
                Row("Y у КПП","Выйти на Окраину");
                Row("M",walk.Muted?"Включить звук":"Выключить звук");
                Row("H","Скрыть панели");
                Row("F2 / Esc","Меню");
            }
            int desk=NearDesk;
            string prompt=desk>0?"F    "+HubStop.At(desk,walk.West).Name:
                Station==0?"G    База       Y    На Окраину       F1    Клавиши":
                "F1    Клавиши       Esc    Меню";
            Banner(prompt,height-72,desk>0 || Station==0?Amber:Paper);
            if(!string.IsNullOrEmpty(hint) && Time.unscaledTime<hintUntil)Banner(hint,height-121,Amber);
        }

        void Banner(string text,float y,Color color)
        {
            label.fontSize=16;
            float w=label.CalcSize(new GUIContent(text)).x+40;
            Fill(new Rect((width-w)*.5f,y,w,42),Ink);
            Text((width-w)*.5f,y,w,42,text,16,color,TextAnchor.MiddleCenter);
        }

        void Marker(Vector3 point,string text,Color color)
        {
            var screen=walk.view.WorldToScreenPoint(point);
            if (screen.z<=.3f) return;
            float x=screen.x/ui,y=height-screen.y/ui;
            label.fontSize=14;
            float w=label.CalcSize(new GUIContent(text)).x+24;
            var area=new Rect(x-w*.5f,y-49,w,29);
            for (int i=0;i<markerCount;i++)
                if (markers[i].Overlaps(area)) { area.y=markers[i].y-34; i=-1; }
            if (area.x<12 || area.xMax>width-12 || area.y<15 || area.yMax>height-95 ||
                (area.x<344 && area.y<(ModernHub?(help?387:0):help?700:205)) || (area.xMax>width-314 && area.y<200)) return;
            if(markerCount>=markers.Length)return;
            markers[markerCount++]=area;
            Fill(area,Ink);
            Text(area.x,area.y,area.width,area.height,text,14,color,TextAnchor.MiddleCenter);
            Fill(new Rect(x-1,area.yMax,2,11),color);
            Fill(new Rect(x-3,area.yMax+10,6,6),color);
        }
    }
}

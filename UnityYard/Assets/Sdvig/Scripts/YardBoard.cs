using System;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        static readonly Color Plate=new Color(.14f,.181f,.156f);
        static readonly Color Recess=new Color(.066f,.094f,.084f);
        static readonly Color Rim=new Color(.36f,.425f,.37f);
        static readonly Color Gold=new Color(1f,.739f,.33f);
        readonly Texture2D[] belts=new Texture2D[16];

        void ReleaseConsoleArt()
        {
            foreach(var texture in belts) if(texture) Destroy(texture);
        }

        // All six pieces have the same gauge and roller spacing, including around a bend.
        Texture2D Belt(int mask)
        {
            if(belts[mask]) return belts[mask];
            const int size=192;
            var t=new Texture2D(size,size,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            for(int j=0;j<size;j++)
            for(int i=0;i<size;i++)
            {
                float x=(i+.5f)/size,y=1-(j+.5f)/size,along,across;
                if(mask==5 || mask==10)
                {
                    across=Mathf.Abs((mask==5?x:y)-.5f);
                    along=(mask==5?y:x)*8;
                }
                else
                {
                    float dx=(mask&2)!=0?1-x:x,dy=(mask&4)!=0?1-y:y;
                    across=Mathf.Abs(Mathf.Sqrt(dx*dx+dy*dy)-.5f);
                    along=Mathf.Atan2(dx,dy)*(12f/Mathf.PI);
                }
                if(across>.239f) continue;
                float pattern=along-Mathf.Floor(along);
                float light=across>.226f?.12f:across>.197f?.93f:across>.162f?.18f:
                    pattern<.18f || pattern>.86f?.14f:pattern<.29f?.62f:pattern<.42f?.88f:pattern<.68f?1f:.74f;
                pixels[j*size+i]=new Color(light,light,light,1);
            }
            t.SetPixels32(pixels);
            t.Apply(true,true);
            return belts[mask]=t;
        }

        void DispatchPanel()
        {
            Fill(new Rect(0,0,width,height),new Color(.025f,.042f,.037f,.68f));
            var saved=GUI.matrix;
            GUI.matrix=saved*Matrix4x4.Translate(new Vector3((width-1072)*.5f,(height-672)*.5f,0));
            if(walk.OrderTest && proofClick!=null && Event.current.type==EventType.Layout)
            {
                var layout=new Event(Event.current);
                Event.current=proofClick;
                proofClick=null;
                Event.current.mousePosition=GUI.matrix.inverse.MultiplyPoint3x4(proofPosition);
                try { BoardContents(); }
                finally { Event.current=layout; }
            }
            else BoardContents();
            GUI.matrix=saved;
        }

        void BoardContents()
        {
            Fill(new Rect(0,0,1072,672),Plate);
            Fill(new Rect(0,0,1072,74),Recess);
            var order=walk.Job;
            Text(26,12,298,48,LocalYard==Campus?"Линии двора":"Сортировочная",29,Paper);
            Text(305,16,203,42,"Заказ №"+order.number+"   /   "+order.Count+" из 3",17,order.Complete?Good:Amber);
            if(LocalYard==Campus && Station==0)
            {
                Text(523,16,143,42,"Пульт КПП",17,Faint,TextAnchor.MiddleRight);
                if(Button(new Rect(694,16,181,42),"На базу    G",true))EnterBase();
            }
            else Text(520,16,349,42,Station==0?"Пульт КПП":Station<0?"Карта смены":"Линия 0"+Station+"   /   "+Label(Station),17,Faint,TextAnchor.MiddleRight);
            if(Button(new Rect(890,16,157,42),"Закрыть   Esc")) CloseDispatch();
            Fill(new Rect(552,93,1,553),Field);
            for (int i=1;i<=3;i++)
            {
                var l=order.lines[i-1];
                var r=new Rect(26+(i-1)*169,94,164,58);
                bool active=i==selected;
                Fill(r,active?Amber:r.Contains(Event.current.mousePosition)?Rim:Field);
                Text(r.x+11,r.y+4,149,25,"0"+i+"  "+(i==3?"Цех":Label(i)),17,active?Recess:Paper);
                Text(r.x+11,r.y+29,147,22,Status(l),14,active?Plate:StatusColor(l));
                if (GUI.Button(r,GUIContent.none,GUIStyle.none)) SelectLine(i);
            }
            var line=Line;
            DrawBeltGrid(line);
            DrawShiftPlan();
            Fill(new Rect(26,604,500,1),Field);
            Fill(new Rect(578,604,468,1),Field);
            bool start=Station==selected && line.Ready && !line.Running;
            bool next=Station==0 && order.Complete;
            if (start || next)
            {
                if (Button(new Rect(26,541,500,48),next?"Взять следующий заказ     Enter":"Запустить линию 0"+selected+"     Enter",true)) Activate();
            }
            else if (!line.Ready && CanAdjust)
            {
                Text(26,534,340,29,"Соедини вход с выходом",18,Paper);
                Text(26,563,350,24,guide?"Цифра показывает число поворотов":"Нажимай на секции, чтобы их повернуть",14,Faint);
                if (Button(new Rect(375,542,151,43),guide?"Скрыть    H":"Подсказка   H",guide)) ToggleGuide();
            }
            else
            {
                Text(26,535,500,27,order.Complete?"Заказ выполнен":line.Running?"Линия работает":line.Ready?"Маршрут готов":"Только просмотр",18,line.Running?Good:Amber);
                Text(26,565,500,24,order.Complete?"Следующий заказ можно взять у КПП.":
                    line.Running?"Посылки уже идут. Проверь остальные линии.":
                    line.Ready?"Подойди к линии 0"+selected+" и запусти её на месте.":
                    "Настройка доступна у КПП или у линии 0"+selected+".",15,Faint);
            }
            bool notice=!string.IsNullOrEmpty(hint) && Time.unscaledTime<hintUntil;
            if (notice)
            {
                label.wordWrap=true;
                Text(26,607,500,59,hint,15,Amber);
                label.wordWrap=false;
            }
            else Text(26,616,500,32,order.Complete?"Смена получила "+Rubles.Format(FactoryOrder.Reward):
                "Награда за запуск трёх линий   /   "+Rubles.Format(FactoryOrder.Reward),15,order.Complete?Good:Faint);
            Text(578,616,244,32,"Кошелёк   "+Rubles.Format(Purse),16,Paper);
            Text(822,616,224,32,"Мой зачёт   "+Credits,16,Good,TextAnchor.MiddleRight);
        }

        void DrawBeltGrid(YardLine line)
        {
            const int left=104, top=176, cell=86;
            int[] path=line.Trace().Path;
            var tip=guide && !line.Ready?ConveyorGrid.Hint(line.inlet,line.cells):(-1,0);
            Fill(new Rect(left-4,top-4,cell*4+8,cell*4+8),Recess);
            for (int i=0;i<16;i++)
            {
                int mask=line.cells[i];
                bool reached=Array.IndexOf(path,i)>=0;
                var r=new Rect(left+cell*(i%4),top+cell*(i/4),cell,cell);
                bool enabled=mask!=0 && CanAdjust && !line.Ready;
                bool over=enabled && r.Contains(Event.current.mousePosition) && !walk.Filming;
                bool mark=tip.Item1==i || (i==focusTile && !line.Ready);
                Color baseColor=mask==0?new Color(.15f,.19f,.17f):
                    reached?(line.Ready?new Color(.19f,.35f,.254f):new Color(.37f,.285f,.16f)):Field;
                if(mark) Fill(r,Gold);
                int pad=mark?4:1;
                Fill(new Rect(r.x+pad,r.y+pad,cell-pad*2,cell-pad*2),over?Color.Lerp(baseColor,Paper,.17f):baseColor);
                if(mask==0) continue;
                GUI.color=reached?(line.Ready?Good:Gold):over?Paper:new Color(.785f,.83f,.79f);
                GUI.DrawTexture(r,Belt(mask));
                GUI.color=Color.white;
                if(tip.Item1==i)
                {
                    Fill(new Rect(r.x+cell-24,r.y+1,23,22),Gold);
                    Text(r.x+cell-24,r.y+1,23,22,tip.Item2.ToString(),15,Recess,TextAnchor.MiddleCenter);
                }
                if(enabled && GUI.Button(r,GUIContent.none,GUIStyle.none)) { focusTile=-1; Activate(i); }
            }
            void Port(float x,float y,string name,Color tint)
            {
                Text(x,y-31,68,24,name,16,tint,TextAnchor.MiddleCenter);
                Fill(new Rect(x+19,y+1,29,3),tint);
                for(int i=0;i<7;i++) Fill(new Rect(x+42+i,y-5+i,3,15-i*2),tint);
            }
            Port(23,top+(line.inlet+.5f)*cell,"Вход",line.Ready?Good:Amber);
            Port(461,top+(line.outlet+.5f)*cell,"Выход",line.Ready?Good:Faint);
        }
    }
}

using System;
using UnityEngine;

namespace Sdvig.Yard
{
    // One console for a local shift and a network shift. Station permission always comes from the world.
    public sealed partial class YardCoop
    {
        bool dispatch, inspection, guide;
        int selected=1, focusTile;
        AudioSource keySound;
        internal bool ShowingBoard => dispatch;
        internal int SelectedLine => selected;
        internal int Station
        {
            get
            {
                if (Playing) return self?.station??-1;
                Vector3 p=walk.PlayerPosition;
                return YardStation.Near(walk.West,p.x,p.y,p.z);
            }
        }
        bool CanAdjust => Station==0 || Station==selected;
        bool OnOrders => walk.Job!=null && !inspection;
        YardLine Line => walk.Job.lines[selected-1];
        string Label(int i) => YardStation.At(i,walk.West).Name;
        static string Status(YardLine line) => line.Running?"Работает":line.Ready?"К запуску":"Настроить";
        static Color StatusColor(YardLine line) => line.Running?Good:line.Ready?Amber:Faint;
        int Credits => Playing?state.me.credits:walk.Job.number-1+(walk.Job.Complete?1:0);
        long Purse => Playing?state.me.wallet:(long)Credits*FactoryOrder.Reward;

        internal void SelectLine(int id)
        {
            if (id<1 || id>3) return;
            selected=id;
            guide=false;
            focusTile=-1;
        }

        internal void OpenDispatch()
        {
            if (walk.Job==null) return;
            hidden=help=inspection=false;
            dispatch=true;
            opened=Time.frameCount;
            hint=null;
            int first=Array.FindIndex(walk.Job.lines,l=>!l.Ready)+1;
            SelectLine(Station>0?Station:first>0?first:Mathf.Max(1,Array.FindIndex(walk.Job.lines,l=>!l.Running)+1));
            if (!walk.Reviewing && !proof) walk.Capture(false);
        }

        internal void CloseDispatch()
        {
            dispatch=false;
            opened=Time.frameCount;
            if (!walk.Reviewing && !proof) walk.Capture(true);
        }

        void Click(float pitch)
        {
            if (walk.Muted || !walk.supply.latch) return;
            if (!keySound)
            {
                keySound=gameObject.AddComponent<AudioSource>();
                keySound.playOnAwake=false;
                keySound.spatialBlend=0;
            }
            keySound.pitch=pitch;
            keySound.PlayOneShot(walk.supply.latch,.36f*walk.Mix.Effects);
        }

        internal void Activate(int tile=-1)
        {
            if (!dispatch || !CanAdjust) return;
            var order=walk.Job;
            bool next=order.Complete && Station==0;
            if (tile>=0 && (Line.Ready || tile>=16 || Line.cells[tile]==0)) return;
            if (tile<0 && !next && (!Line.Ready || Line.Running || Station!=selected)) return;
            string action=tile>=0?"lineTurn":next?"newOrder":"lineStart";
            int rev=tile>=0?Line.revisions[tile]:0;
            if (Playing)
            {
                if (!Ready) return;
                socket.Send(JsonUtility.ToJson(new Command {type=action,id=order.number,line=selected,tile=tile,rev=rev}));
            }
            else if (next)
            {
                walk.NextLocalOrder();
                SelectLine(1);
            }
            else
            {
                var error=order.Apply(1,Station,action,order.number,selected,tile,rev);
                if (error!=null) { Tell(error); return; }
            }
            Click(tile>=0?1.64f:.92f);
        }

        internal void ToggleGuide()
        {
            if (!CanAdjust || Line.Ready) return;
            guide=!guide;
            focusTile=-1;
        }

        internal bool DispatchInput()
        {
            if (walk.Job==null) return false;
            if (!dispatch)
            {
                if (!KeyDown(KeyCode.Tab) && !(Station>=0 && KeyDown(KeyCode.E))) return false;
                OpenDispatch();
                return true;
            }
            if (KeyDown(KeyCode.Tab) || KeyDown(KeyCode.Escape) || KeyDown(KeyCode.E))
            {
                CloseDispatch();
                return true;
            }
            if (KeyDown(KeyCode.Alpha1)) SelectLine(1);
            if (KeyDown(KeyCode.Alpha2)) SelectLine(2);
            if (KeyDown(KeyCode.Alpha3)) SelectLine(3);
            if (KeyDown(KeyCode.H)) ToggleGuide();
            if (KeyDown(KeyCode.Return) || KeyDown(KeyCode.KeypadEnter)) Activate();
            if (CanAdjust && !Line.Ready)
            {
                int dx=(KeyDown(KeyCode.RightArrow)?1:0)-(KeyDown(KeyCode.LeftArrow)?1:0);
                int dy=(KeyDown(KeyCode.DownArrow)?1:0)-(KeyDown(KeyCode.UpArrow)?1:0);
                if (dx!=0 || dy!=0)
                {
                    guide=false;
                    focusTile=focusTile<0?Line.inlet*4:(focusTile+dx+4)%4+4*((focusTile/4+dy+4)%4);
                }
                if (KeyDown(KeyCode.Space))
                {
                    int tile=guide?ConveyorGrid.Hint(Line.inlet,Line.cells).Tile:focusTile;
                    if(tile>=0) Activate(tile);
                    else focusTile=Line.inlet*4;
                }
            }
            return true;
        }

        string StationHint()
        {
            if (Station==0) return walk.Job.Complete?HubKey(KeyCode.E)+"    Взять заказ на КПП":HubKey(KeyCode.E)+"    Пульт КПП";
            if (Station>0)
            {
                string what=walk.Job.lines[Station-1].Running?"Проверить":walk.Job.lines[Station-1].Ready?"Запустить":"Настроить";
                return HubKey(KeyCode.E)+"    "+what+" линию 0"+Station;
            }
            return HubKey(KeyCode.Tab)+"    Карта и линии";
        }

        void SoloShift()
        {
            markerCount=0;
            OrderHud();
            OrderMarkers(walk.PlayerPosition);
            if (walk.ShowPrompt)
                Banner(StationHint()+(Station>=0?"      Tab   Карта":"")+"      V   Камера      F1   Клавиши      F2   В сеть",height-72,Station>=0?Amber:Paper);
        }

        void OrderHud()
        {
            var order=walk.Job;
            float x=22, y=22;
            Fill(new Rect(x,y,313,173),Ink);
            Text(x+17,y+9,220,32,LocalYard==Campus?"Линии двора":"Сортировочная",22,Paper);
            Text(x+241,y+10,55,31,order.Count+" / 3",19,order.Complete?Good:Amber,TextAnchor.MiddleRight);
            Text(x+17,y+42,284,22,order.Complete?"Выполнено   /   "+Rubles.Format(FactoryOrder.Reward):"Заказ №"+order.number+"   /   Двор "+walk.Seed,15,order.Complete?Good:Amber);
            for (int i=0;i<3;i++)
            {
                var line=order.lines[i];
                float row=y+79+i*26;
                Fill(new Rect(x+17+i*94,y+69,90,3),line.Running?Good:line.Ready?Amber:Field);
                Text(x+17,row,176,25,"0"+(i+1)+"   "+Label(i+1),15,Paper);
                Text(x+195,row,101,25,Status(line),14,StatusColor(line),TextAnchor.MiddleRight);
            }
        }

        void OrderMarkers(Vector3 position)
        {
            int begin=walk.Job.Complete?0:1, end=begin==0?0:3;
            for (int id=begin;id<=end;id++)
            {
                if (Station==id || id>0 && walk.Job.lines[id-1].Running) continue;
                var s=YardStation.At(id,walk.West);
                var p=new Vector3(s.X,s.Height+.6f,s.Z);
                string target=id==0?"КПП":("0"+id+"  "+s.Name);
                Marker(p,target+"   "+Mathf.RoundToInt(Vector3.Distance(position,p))+" м",
                    id==0 || walk.Job.lines[id-1].Ready?Amber:Paper);
            }
        }
    }
}

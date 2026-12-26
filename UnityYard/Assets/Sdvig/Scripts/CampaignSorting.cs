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

        CampaignData.Line Focused=>Current?.lines?.FirstOrDefault(l=>l.id==selectedLine);
        bool CanTouch=>!InField?!state.manual: player?.nearLine==selectedLine && !Busy && player.down<=0;
        internal void TurnTile(int tile)
        {
            var l=Focused;
            if(!CanTouch || l==null || l.ready || l.running || (uint)tile>=16 || l.panel?.cells?.Length!=16 || l.panel.cells[tile]==0)return;
            Command("turn",Current.id,rev:l.panel.revisions[tile],tile:tile,line:l.id);
            Sound("latch");
        }
        internal void StartLine()
        {
            if(!InField || !CanTouch || Focused==null || !Focused.ready || Focused.running)return;
            Command("startLine",zone,line:selectedLine);
            Sound("gate",.54f);Open(Window.None);
        }
        void Sorting()
        {
            var m=Current;
            if(m?.goal!="sorting" || Focused==null){Open(Window.None);return;}
            var l=Focused;
            Sheet(81,33,1278,745,"Сортировочная     /     Контракт № "+m.id);
            for(int i=0;i<m.lines.Length;i++)
            {
                var v=m.lines[i];
                float x=112+i*177;
                string status=v.running?"Работает":v.ready?"Готова":(v.room>10?"Двор ":"Цех ")+v.room.ToString("00");
                if(Tab(x,125,174,47,"0"+v.id+"    "+status,l.id==v.id,16)){selectedLine=v.id;guide=false;}
            }
            var p=l.panel;
            if(p?.cells?.Length!=16)
            {
                Text(100,249,550,72,"Прими контракт, чтобы открыть схему",19,Hint,Mid);
                return;
            }
            var advice=guide && !l.ready?ConveyorGrid.Hint(p.inlet,p.cells):(-1,0);
            const float startX=182,startY=195,unit=97;
            for(int i=0;i<16;i++)
            {
                float x=startX+i%4*unit,y=startY+(i/4)*unit;
                int dir=p.cells[i];bool picked=advice.Item1==i;
                bool on=Array.IndexOf(p.path,i)>=0;
                var tile=new Rect(x,y,unit,unit);
                bool enabled=!l.ready && CanTouch && dir>0;
                var bg=dir==0?PanelBg:on?l.ready?C("285740"):C("614929"):Over;
                if(picked)Fill(x,y,unit,unit,Amber);
                int pad=picked?4:1;
                Fill(x+pad,y+pad,unit-pad*2,unit-pad*2,enabled && tile.Contains(mouse)?Color.Lerp(bg,Paper,.13f):bg);
                if(dir==0)continue;
                GUI.color=on?l.ready?Mint:Amber:Hint;
                GUI.DrawTexture(tile,host.ConveyorIcon(dir));
                GUI.color=Color.white;
                if(picked)
                {
                    Fill(x+67,y+3,27,24,Amber);
                    Text(x+67,y+3,27,24,advice.Item2.ToString(),16,Dark,Mid);
                }
                if(enabled && GUI.Button(tile,GUIContent.none,GUIStyle.none))TurnTile(i);
            }
            Text(98,startY+p.inlet*unit,74,unit,"Вход",17,Amber,Right);
            Text(579,startY+p.outlet*unit,81,unit,"Выход",17,l.ready?Mint:Hint);
            Text(118,596,537,38,l.running?"Конвейер запущен":l.ready?"Путь собран":!CanTouch?"Просмотр схемы":"Соедини вход с выходом",20,l.ready?Mint:Paper);
            Para(118,643,520,56,l.ready && !InField?"Запуск доступен на месте. Можно отправиться в сектор или дождаться напарника.":
                !CanTouch?(state.manual?"Для настройки подойди к нужной линии.":"Для настройки подойди к этой линии или вернись на базу."):l.ready?"Для запуска нажми "+Bindings.Hint("start")+".":"Нажми на секцию, чтобы повернуть её. Подсказка показывает число поворотов.",16);
            if(Press(118,705,227,47,guide?Bindings.Hint("guide")+"    Без подсказки":Bindings.Hint("guide")+"    Подсказка",false,!l.ready && CanTouch))guide=!guide;
            if(InField)
            {
                if(Press(365,705,267,47,"Запустить линию",true,l.ready && !l.running && CanTouch))StartLine();
            }
            else if(Press(365,705,267,47,"Выйти в сектор",true))Command("deploy",m.id);
            int remoteCount=InField?0:AtlasPositions(m).Count();
            MapPanel(m,674,127,650,remoteCount==0?584:532,InField);
            if(remoteCount>0)
            {
                int i=0;
                foreach(var teammate in AtlasPositions(m))
                {
                    var member=state.team.FirstOrDefault(a=>a.id==teammate.id);
                    float step=650f/remoteCount;
                    if(Tab(674+step*i++,665,step-4,43,(member?.name??"Смена")+"   /   "+AtlasTime(teammate),follow==teammate.id,15))
                        follow=follow==teammate.id?0:teammate.id;
                }
            }
            Text(679,720,638,35,"Линий запущено    "+m.count+" / "+m.required+"       Награда    "+Rubles.Format(m.reward),17,Hint,Mid);
        }
    }
}

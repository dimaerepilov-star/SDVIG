using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        internal bool HudClear(Vector3 eye,Vector3 target,int[] gates)=>
            !VoiceBlocked(eye,target,gates) && !Physics.Linecast(eye,Vector3.Lerp(eye,target,.96f),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    }

    internal sealed partial class Campaign
    {
        bool hudSuppressFire;
        bool HudConsumesInput=>hudRadial || hudSuppressFire;

        void HudNames()
        {
            if(view==null || frame.players==null || state.team==null || zone<=0)return;
            var camera=walk.view;
            var eye=camera.transform.position;
            foreach(var ally in frame.players)
            {
                if(ally.id==player.id || (ally.Pos-player.Pos).sqrMagnitude>900)continue;
                var member=Array.Find(state.team,p=>p.id==ally.id);
                if(member==null)continue;
                var chest=ally.Pos+Vector3.up*(ally.down>0 || ally.stance==2?.4f:ally.stance==1?.94f:1.32f);
                var projected=camera.WorldToScreenPoint(chest);
                if(projected.z<=.1f || Mathf.Abs(projected.x-Screen.width*.5f)>Mathf.Max(18,Screen.height*.035f) ||
                    Mathf.Abs(projected.y-Screen.height*.5f)>Mathf.Max(28,Screen.height*.075f) ||
                    !view.HudClear(eye,chest,frame.openGates))continue;
                var r=HudPlace("names",565,337,310,32);
                if(!HudLayout.Visible("names")){r.x=r.center.x-13;r.width=26;}
                HudFill(r,P.Background);
                HudText(r,HudLayout.Visible("names")?"◇   "+member.name:"◇",16,P.Text);
                break;
            }
        }

        string HudPrimary(Work p)
        {
            if(string.IsNullOrEmpty(p?.verb))return null;
            if(p.verb=="search")
            {
                // A server hint can already contain the loot name. Reveal it only after identification.
                var bin=frame.caches==null?null:Array.Find(frame.caches,b=>b.id==p.id);
                bool identified=bin?.kind=="loose" && stock?.box==p.id && stock.hidden==0 && stock.items?.Length==1;
                if(identified && goods.TryGetValue(stock.items[0].key,out var kind))return "Взять   "+kind.name;
                return bin?.kind=="loose"?"Осмотреть находку":"Обыскать   "+(bin?.kind=="cabinet"?"Шкаф":"Контейнер");
            }
            if(HudAid(p))
                return p.verb=="stabilize"?"Остановить кровотечение":p.verb=="revive"?"Применить дефибриллятор":"Помочь напарнику";
            return string.IsNullOrWhiteSpace(p.label)?Verb(p.verb):p.label;
        }

        void HudContext(float now)
        {
            var p=player.prompt;
            if(hudRadial && HudAid(p))
            {
                HudRadial(p);
                return;
            }
            HudNames();
            string primary=HudPrimary(p);
            string alternate=player.nearGate>0?"Ворота":"Линия "+player.nearLine;
            string prompt=primary==null?null:KeyLabel(KeyCode.F)+"    "+primary;
            if(ServerAid04(p))
            {
                var report=AidReport04(p);
                prompt=report?.canHelp==true?prompt+"    ·    "+report.duration.ToString("0.00")+" с":HudAidTime(p);
            }
            if(HudAlternate && primary==null)prompt=KeyLabel(KeyCode.F)+"    "+alternate;
            if(HudList)
            {
                if(now<hudWheelUntil)
                {
                    prompt=KeyLabel(KeyCode.F)+"    "+(hudWheelChoice==0?primary:alternate);
                    HudBanner(514,"Колесо    "+(hudWheelChoice==0?alternate:primary),P.Secondary);
                }
                else prompt+="    ·    ↕";
            }
            if(zone<0)prompt=KeyLabel(KeyCode.E)+"    На базу";
            else if(player.exit>0 && (!map.AutoExit || player.exit==3 && map.outing?.freeLift==false) && !HudAid(p))
            {
                string exit=player.exit!=3?KeyLabel(KeyCode.E)+"    Эвакуация":
                    LiftPass?KeyLabel(KeyCode.E)+"    Подъёмник   /   1 пропуск":"Нужен пропуск на подъёмник";
                prompt=prompt==null?exit:prompt+"    ·    "+exit;
            }
            if(string.IsNullOrEmpty(prompt))return;
            interactionPrompt=prompt;
            if(HudLayout.Visible("dot") && zone>0 && (primary!=null || HudAlternate))
            {
                var dot=HudPlace("dot",718,403,4,4);
                HudFill(new Rect(dot.x-1,dot.y-1,dot.width+2,dot.height+2),P.Background);
                HudFill(dot,P.Text);
            }
            var r=HudPlace("interaction",480,454,480,42);
            hudAlpha=Mathf.Max(hudAlpha,.75f);
            int size=Mathf.RoundToInt(17*Bindings.Current.hints*.01f);
            textStyle.fontSize=size;
            float w=Mathf.Min(r.width,textStyle.CalcSize(new GUIContent(prompt)).x+38);
            r.x=r.center.x-w*.5f;r.width=w;
            HudFill(r,P.Background);
            HudText(r,prompt,17,P.Text,hint:true);
        }

        void HudRadial(Work p)
        {
            // The server exposes one prioritised medical action. Do not infer the other player's injuries.
            const int segments=36;
            var center=new Vector2(720,405);
            for(int i=0;i<segments;i++)
            {
                float a=i*2*Mathf.PI/segments,b=(i+1)*2*Mathf.PI/segments;
                var start=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*81;
                var end=center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*81;
                Line(start,end,5,i>=segments/2?P.Accent:P.Secondary);
            }
            HudBanner(282,HudHasAid(p)?Bindings.Hint("fire")+"    "+HudPrimary(p):HudPrimary(p),P.Accent);
            if(p.verb!="help")HudBanner(548,HudAidTime(p),P.Text);
            HudBanner(486,Bindings.Hint("cancel")+"    Закрыть",P.Text);
            HudFill(new Rect(703,400,34,10),P.Text);
            HudFill(new Rect(715,388,10,34),P.Text);
        }
    }
}


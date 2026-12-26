using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal const float CloseSeconds=.45f,LeadSeconds=.20f;
        float dimming,blackout,collapseTime,fall,initialEye;
        internal float Fall=>fall;
        internal float Eye=>fieldEye;
        Texture2D gradient;
        Condition BodyNow=>InField?player?.body:state?.me?.body;
        bool HasBody=>state?.manual==true && BodyNow?.zones?.Length==7 && zone>=0;
        internal float Dimming=>dimming;
        static string BodyStatus(Condition body,int health,bool showNormal=true)=>body.state switch {
            1=>"Без сознания",2=>"Нужна помощь",3=>"Погиб",
            _=>body.bleeding>0?"Кровотечение":ConditionName(health,showNormal)
        };

        void ResetPerception()
        {
            if(walk && dimming>0)walk.Mix.Perception(1);
            dimming=blackout=collapseTime=fall=0;
        }
        void DisposeCare()
        {
            if(gradient)UnityEngine.Object.Destroy(gradient);
            ClearBodyArt();
        }
        void Perception(float dt)
        {
            if(!HasBody){ResetPerception();return;}
            int stage=BodyNow.state;
            if(stage>0)
            {
                if(collapseTime<=0)initialEye=fieldEye;
                collapseTime+=dt;
                // Keep the eyes stationary while the first dark edge closes in.
                float u=Mathf.Clamp01((collapseTime-LeadSeconds)/.43f);
                fall=u*u*(2-u);
            }
            else
            {
                collapseTime=0;
                fall=Mathf.MoveTowards(fall,0,dt*1.75f);
            }
            if(stage==3){dimming=blackout=1;}
            else
            {
                dimming=Mathf.MoveTowards(dimming,stage>0?1:0,dt*(stage>0?1/CloseSeconds:.61f));
                blackout=Mathf.MoveTowards(blackout,stage==2?1:0,dt*1.12f);
            }
            if(dimming>0 && !gradient)MakeShade();
            walk.Mix.Perception(Mathf.Lerp(1,.17f,Mathf.SmoothStep(0,1,dimming))*(1-blackout));
        }

        // A single clamped radial mask. Its aperture remains circular on ultrawide displays.
        void MakeShade()
        {
            const int size=384;
            gradient=new Texture2D(size,size,TextureFormat.RGBA32,false)
                {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,name="Field of vision"};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float dx=(x+.5f)*2/size-1,dy=(y+.5f)*2/size-1;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                float t=Mathf.Clamp01((r-.39f)/.49f);
                pixels[y*size+x]=new Color32(0,0,0,(byte)(255*Mathf.SmoothStep(0,1,t)));
            }
            gradient.SetPixels32(pixels);gradient.Apply(false,true);
        }

        void DimSight()
        {
            if(!HasBody || Event.current.type!=EventType.Repaint)return;
            var body=player.body;
            if(body.state==3){Fill(-left,-top,1440+2*left,810+2*top,Color.black);return;}
            float weight=dimming*(2-dimming);
            float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*2.85f);
            float radius=Mathf.Lerp(942,189+11*pulse,weight);
            if(gradient)
            {
                GUI.color=new Color(1,1,1,Mathf.Min(1,weight*2.1f));
                float u=(720+left)/radius,v=(405+top)/radius;
                GUI.DrawTextureWithTexCoords(new Rect(-left,-top,1440+2*left,810+2*top),gradient,
                    new Rect((1-u)*.5f,(1-v)*.5f,u,v));
                GUI.color=Color.white;
            }
            Fill(-left,-top,1440+2*left,810+2*top,new Color(0,0,0,Mathf.Lerp(weight*(.29f+pulse*.08f),1,blackout)));
            if(body.state==0 || !showUI || window!=Window.None || dimming<.62f)return;
            var friend=Array.Find(frame.players,p=>p.action!=null && p.action.id==player.id &&
                p.action.verb is "assist" or "stabilize" or "revive");
            string label=body.state==2?"Нужен дефибриллятор":body.bleeding>0?"Кровотечение":"Состояние стабильно";
            if(friend!=null)
            {
                string name=Array.Find(state.team,p=>p.id==friend.id)?.name??"Напарник";
                label=name+(friend.action.verb=="revive"?" возвращает тебя в строй":friend.action.verb=="stabilize"?
                    " останавливает кровотечение":" помогает очнуться");
            }
            else if(body.state==2)label="Напарник может применить дефибриллятор";
            else if(body.bleeding>0)label+="   /   Нужна помощь напарника";
            else label+="   /   Ты скоро очнёшься";
            var fg=new Color(.94f,.94f,.87f,Mathf.SmoothStep(0,1,(dimming-.62f)/.38f));
            Text(260,608,920,42,body.state==2?"Нет пульса":"Без сознания",25,fg,Mid);
            Text(235,654,970,30,label,17,Color.Lerp(Color.clear,friend!=null?Mint:body.bleeding>0?Salmon:Hint,fg.a),Mid);
            Text(350,738,740,30,Bindings.Hint("extract")+"     Завершить вылазку без эвакуации",15,Color.Lerp(Color.clear,Hint,fg.a),Mid);
        }

        void CareHints()
        {
            if(player.dragging!=0){Banner(510,Bindings.Hint("drag")+"    Отпустить напарника",Amber);return;}
            if(player.prompt?.verb is "assist" or "stabilize" or "revive")
            {
                var member=Array.Find(frame.players,a=>a.id==player.prompt.id);
                if(member?.body?.zones?.Length==7)
                {
                    bool canCarry=member.body.state==1;
                    Banner(515,Bindings.Hint("care")+"    Осмотреть"+(canCarry?"       "+Bindings.Hint("drag")+"    Перенести":""),Paper);
                }
            }
        }
    }
}

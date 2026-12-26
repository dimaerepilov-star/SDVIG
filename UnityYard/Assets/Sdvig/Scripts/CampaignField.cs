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

        static string Verb(string v)=>v=="stabilize"?"Стабилизация":v=="revive"?"Возвращаем напарника":v=="assist"?"Помогаем очнуться":v is "heal" or "treat"?"Перевязка":v=="help"?"Помощь напарнику":v=="exit"?"Эвакуация":v=="panel"?"Открываем выход":"Подбор";
        bool Requested(Point bin)=>!state.manual && bin.kind=="loose" && state.duty is {paid:false,serial:>0} job && bin.name==job.key;
        string FindLabel(Point bin)=>bin.kind switch
        {
            "pack"=>"Снаряжение","left"=>"Вещи","cabinet"=>"Шкаф","lost"=>bin.name??"Сумка смены","airdrop"=>"Эйрдроп",
            "loose"=>goods.TryGetValue(bin.name??"",out var unit)?unit.name:"Находка",_=>"Ящик"
        };
        bool LiftPass=>stock?.bag!=null && Array.Exists(stock.bag,i=>i.key=="pass" && !i.Sealed);
        string RiskLabel=>player.risk==2?"Высокий риск":player.risk==1?"Средний риск":"Низкий риск";
        Color RiskTint=>player.risk==2?Salmon:player.risk==1?Amber:Mint;
        static Color HealthTint(float health)
        {
            float t=Mathf.Clamp01(health*.01f);
            return t<.33f?Color.Lerp(Critical,HurtTint,t/.33f):
                t<.66f?Color.Lerp(HurtTint,FairTint,(t-.33f)/.33f):Color.Lerp(FairTint,Healthy,(t-.66f)/.34f);
        }
        static readonly Color Healthy=C("59D98A"),Critical=C("EF5353"),HurtTint=C("FF9943"),FairTint=C("F3D653");
        static string ConditionName(int health,bool showNormal=true)=>health>=96?(showNormal?"В норме":null):health>=68?"Лёгкая травма":
            health>=38?"Ранение":health>=18?"Тяжёлая травма":"Критическое";
        string FieldCondition=>HasBody?BodyStatus(player.body,player.health,showNormal:false):ConditionName(player.health,showNormal:false);
        string heardCall;
        float heardUntil;
        int heardActor,heardSequence;
        void HearCall(Frame snap,Actor me)
        {
            if(frame==null || frame.id!=snap.id){heardUntil=0;return;}
            if(me.down>0)return;
            foreach(var t in snap.targets)
            {
                var a=t.rival;
                if(a==null || a.sequence<=0 || a.gesture<=.1f || t.hp<=0 ||
                    (t.Pos-me.Pos).sqrMagnitude>16*16)continue;
                if(Time.unscaledTime<heardUntil && a.reaction is not ("surrender" or "spared"))continue;
                var prev=Array.Find(frame.targets,x=>x.id==t.id);
                if(prev?.rival!=null && prev.rival.sequence>=a.sequence)continue;
                string speech=a.reaction switch
                {
                    "alarm"=>"Эй, сюда!", "lost"=>"Куда он делся?", "listen"=>"Слышали?",
                    "hurt"=>"Я задет!", "back"=>"Отходим!", "heard"=>"Уже иду!",
                    "round"=>"Пора идти.", "rest"=>"Минуту передохнём.", "check"=>"Здесь всё в порядке.",
                    "greet"=>"Как смена?", "reply"=>"Всё спокойно.", "supply"=>"Груз на месте.",
                    "surrender"=>"Сдаюсь! Оружие на земле.", "spared"=>"Спасибо, что отпустил.", _=>null
                };
                if(speech==null || !view.HearVoice(t,me,snap.openGates,muted,out bool played))continue;
                heardCall=(string.IsNullOrEmpty(t.chief)?"Патруль":t.chief)+"    /    "+speech;
                heardUntil=Time.unscaledTime+1.71f;
                heardActor=t.id;
                heardSequence=a.sequence;
                if(host.PatrolContactProof)
                    Debug.Log(FormattableString.Invariant($"[G202] line actor={me.id} time={snap.time:F2} id={t.id} sequence={a.sequence} reaction={a.reaction} caption={speech} audioStarted={played}"));
                break;
            }
        }

        bool DrawPatrolCaption()
        {
            if(Event.current.type!=EventType.Repaint || Time.unscaledTime>=heardUntil || player==null || player.down>0 ||
                string.IsNullOrEmpty(heardCall))return false;
            HudBanner(564,heardCall,EntryPalette.Accent);
            return true;
        }

        internal bool PaintPatrolProofCaption(int actor,int sequence)
        {
            if(Event.current.type!=EventType.Repaint || !PatrolCaptionActive(actor,sequence))return false;
            InitTextStyle();
            var old=GUI.matrix;
            try
            {
                GUI.matrix=FieldGuiMatrix();
                return DrawPatrolCaption();
            }
            finally {GUI.matrix=old;}
        }

        internal bool PatrolCaptionActive(int actor,int sequence)=>
            InField && actor==heardActor && sequence==heardSequence && Time.unscaledTime<heardUntil;
        internal float PatrolCaptionTextWidth=>textStyle==null?0:textStyle.CalcSize(new GUIContent(heardCall)).x*ui;

        Vector2 AimOffset
        {
            get
            {
                if(previewMotion==null)return Vector2.zero;
                var mark=previewMotion.Sight;
                return new Vector2((mark.x-.5f)*Screen.width/ui,(.5f-mark.y)*Screen.height/ui);
            }
        }
        Texture2D lens;
        void Sight()
        {
            var matrix=GUI.matrix;
            Vector2 offset=AimOffset;
            if(previewMotion!=null)GUI.matrix=matrix*Matrix4x4.Translate(offset);
            if(look[3]=="horizon")
            {
                if(!lens)
                {
                    const int s=768;
                    var pixels=new Color32[s*s];
                    for(int y=0;y<s;y++)for(int x=0;x<s;x++)
                    {
                        float r=Vector2.Distance(new Vector2(x,y),new Vector2(383.5f,383.5f))/384;
                        pixels[y*s+x]=new Color32(10,15,14,(byte)(r>.962f?255:Mathf.SmoothStep(0,142,Mathf.InverseLerp(.71f,.96f,r))));
                    }
                    lens=new Texture2D(s,s,TextureFormat.RGBA32,false);
                    lens.SetPixels32(pixels);lens.Apply(false,true);
                }
                GUI.DrawTexture(new Rect(336,21,768,768),lens);
                var shade=new Color32(10,15,14,255);
                // The moving mask crosses fractional pixels. Overlap only its opaque border.
                const float bleed=3;
                float marginX=left+Mathf.Abs(offset.x)+bleed,marginY=top+Mathf.Abs(offset.y)+bleed;
                Fill(-marginX,-marginY,336+marginX+bleed,810+2*marginY,shade);
                Fill(1104-bleed,-marginY,336+marginX+bleed,810+2*marginY,shade);
                Fill(336,-marginY,768,21+marginY+bleed,shade);
                Fill(336,789-bleed,768,21+marginY+bleed,shade);
                Fill(353,404,734,2,EntryPalette.Background);Fill(719,38,2,734,EntryPalette.Background);
                for(int i=1;i<=6;i++)foreach(int s in new[]{-1,1})Fill(720+s*i*40,396,2,18,EntryPalette.Background);
            }
            Fill(717,402,6,6,EntryPalette.Background);Fill(718,403,4,4,look[3]==null?EntryPalette.Text:Critical);
            GUI.matrix=matrix;
        }

    }
}

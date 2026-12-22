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
            Banner(564,heardCall,Amber);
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

        void FieldHud()
        {
            bool range=zone<0;
            bool aimed=raise>.83f;
            float time=Time.unscaledTime;
            if(hitUntil>time)
            {
                var tint=new Color(.89f,.27f,.13f,(hitUntil-time)*1.47f);
                Fill(-left,-top,1440+2*left,9,tint); Fill(-left,801+top,1440+2*left,9,tint);
            }
            if(!aimed)
            {
                Fill(23,22,351,range?163:124,Glass);
                Text(42,33,309,34,FieldName,22,Paper);
                if(range)
                {
                    PairText(42,72,310,"Попадания",player.hits+" / "+player.shots,Mint,16);
                    PairText(42,105,310,"Точность",player.shots>0?Mathf.RoundToInt(100f*player.hits/player.shots)+" %":"—",Paper,16);
                    PairText(42,137,310,"Последний результат",player.lastShot?.count>0?player.lastShot.damage.ToString():"—",Amber,16);
                }
                else
                {
                    if(map.region>0)RegionObjective();
                else
                {
                    Text(42,69,222,30,frame.complete?"Контракт выполнен":map.goal=="sorting"?"Линии":map.goal=="relay"?"Закрыто мишеней":"Соперники",17,frame.complete?Mint:Hint);
                        Text(259,69,93,30,frame.count+" / "+map.required,17,Mint,Right);
                        Meter(43,114,310,frame.count,map.required,Mint);
                }
                    labelCount=0;
                    ShoppingHud();
                    fixedLabels=labelCount;
                    var op=map.outing;
                    if(frame.air is {duration:>0} || player.parcel && state.factions?.airOrder is {value:>0})
                    {
                        var air=frame.air;
                        Fill(1095,22,322,94,Glass);
                        Text(1114,31,282,30,player.parcel?"Посылка у вас":air.box==0?"Эйрдроп · в воздухе":"Эйрдроп · на земле",17,Amber);
                        string label=player.parcel?"За доставку    "+Rubles.Gain(state.factions.airOrder.value):
                            air.freight?"Припасы и посылка":"Припасы";
                        Text(1114,68,282,26,label,16,Hint);
                    }
                    else if(op?.panel?.name!=null && !op.airService && (!op.claimed || player.parcel))
                    {
                        Fill(1095,22,322,94,Glass);
                        Text(1114,31,282,30,player.parcel?"Груз у вас":op.available?"Срочный груз":"До появления груза",17,Amber);
                        if(!player.parcel)Text(1341,31,56,30,Clock(op.seconds),16,Paper,Right);
                        Text(1114,68,282,26,player.parcel?"За доставку    "+Rubles.Gain(op.value):op.available?"Зона поиска на карте":"Место появится на карте",16,Hint);
                    }
                    if(player.risk==2)
                    {
                        Fill(534,23,372,34,Glass);
                        Text(545,23,189,34,Location(player,map),16,Paper,Mid);
                        Fill(739,30,1,20,Rule);
                        Text(747,23,149,34,RiskLabel,15,Salmon,Mid);
                    }
                    else
                    {
                        Fill(585,23,270,34,Glass);
                        Text(595,23,250,34,Location(player,map),16,Paper,Mid);
                    }
                    Fill(625,57,190,28,Glass);
                    Text(625,57,190,28,host.Cycle.TimeLabel+"    /    "+(SectorView.IsTunnel(map)?"Под землёй":host.Cycle.Weather),14,Paper,Mid);
                    SearchHud();
                    if(op?.panel?.name!=null)
                    {
                        if(op.unlocked)Marker(op.exit,op.exit.name,Mint,90);
                        if(op.lift?.name!=null)Marker(op.lift,"Подъёмник",op.freeLift || LiftPass?Mint:Amber,42);
                    }
                    if(map.region>0)foreach(var c in map.crossings)
                        Marker(c,"Переход · "+c.name,Job?.id==c.id?Amber:Aqua,90);
                    if(map.AutoExit)
                    {
                        foreach(var e in map.exits)Marker(e,e.name,Mint,map.region>0?145:105);
                    }
                    else if(map.region>0 || frame.complete || player.parcel || player.cargo>0 || stock?.bag?.Any(i=>i.key!="aid")==true || Vector3.Distance(focus,SectorGeometry.P(map.startX,0,map.startZ))<13)
                        Marker(new Point{x=map.startX,z=map.startZ},"Выход",Mint,120);
                    foreach(var a in frame.players)if(a.id!=player.id)
                        Marker(a,(a.down>0?"Помощь   ":"")+(state.team.FirstOrDefault(p=>p.id==a.id)?.name??"Смена"),a.down>0?Salmon:Aqua,180,true);
                    if(frame.caches!=null)foreach(var bin in frame.caches)
                    {
                        if(bin.kind is "airdrop" or "cabinet" or "case")continue;
                        if(SearchItem(bin))continue;
                        Marker(bin,FindLabel(bin),bin.kind=="lost"?Mint:Amber,bin.kind=="lost"?52:Project("lights")?18:9);
                    }
                    foreach(var d in frame.drops)if((d.manual || d.kind=="aid") && string.IsNullOrEmpty(d.sample) && !(d.kind=="material" && HasObjective("scrap")))
                        Marker(d,d.kind=="aid"?"Аптечка":"Находка",d.kind=="aid"?Mint:Paper,7);
                }
                DrawPatrolCaption();
                if(raise<.66f && !Busy && player.down<=0 && player.reload<=0)
                {
                    var cross=AimOffset;
                Fill(716+cross.x,404+cross.y,8,2,Paper);Fill(719+cross.x,401+cross.y,2,8,Paper);
                    if(time<flashUntil+.19f && player.lastShot?.hits>0)
                    {
                        Line(new Vector2(707,392),new Vector2(713,398),2,Mint);
                        Line(new Vector2(733,392),new Vector2(727,398),2,Mint);
                    }
                }
            }
            if(!range)
            {
                var tint=HealthTint(player.health);
                string status=FieldCondition;
                bool bleeding=HasBody && player.body.state==0 && player.body.bleeding>0;
                if(bleeding)status+="  /  "+BodyParts[player.body.bleeding-1];
                FieldText(28,745,288,30,status,18,bleeding?Salmon:tint);
                Fill(27,777,250,8,Shadow);
                Fill(28,778,248*Mathf.Clamp01(player.health*.01f),6,tint);
                if(HasBody)CareHints();
            }
            string total=HasBody && zone>0?(player.ammo+player.reserve).ToString():"∞";
            FieldText(1180,743,232,46,player.ammo+" / "+total,30,Paper,Right);
            if(Busy)
            {
                bool autoExit=map.AutoExit && player.action.verb=="exit" && (player.exit!=3 || map.outing?.freeLift==true);
                string suffix=autoExit?"     Оставайся в круге":"     X   Отмена";
                Banner(699,Verb(player.action.verb)+"     "+player.action.left.ToString("0.0")+" с"+suffix,autoExit?Mint:Amber);
                Meter(573,742,294,player.action.duration-player.action.left,player.action.duration,Mint);
            }
            else if(player.down>0)
            {
                var safe=stock!=null && stock.secured!=0?InBag(stock.secured):null;
                int metal=Mathf.Min(player.cargo,state.me.protectedCargo);
                string covered=safe==null?"":goods[safe.key].name+" ×"+safe.qty;
                if(metal>0)covered+=(covered==""?"":"   /   ")+"Металл ×"+metal;
                if(state.manual)Banner(621,frame.players.Any(a=>a.id!=player.id)?
                    "Напарник может вынести сумку до конца рейда":"После провала рейда карта очистится",Salmon);
                else if(covered!="")Banner(621,"На базу вернётся    "+covered,Mint);
                else if(player.used>player.kits || stock?.wearing>0 || stock?.vest>0 || stock?.pouch>0)
                    Banner(621,state.keepGear?"Вернутся только вещи, взятые с базы":"После гибели вещи останутся в сумке",Salmon);
                Banner(675,"Нужна помощь     "+Mathf.CeilToInt(player.down)+" с",Salmon);
                Banner(729,player.kits>0?"H   Подняться     E   Аварийный возврат":"E   Аварийный возврат",Paper);
            }
            else if(!aimed && (!range || player.reload<=0))
            {
                string prompt=range?"ПКМ   Прицел       E   На базу":null;
                if(!string.IsNullOrEmpty(player.prompt?.verb))prompt="F    "+player.prompt.label;
                if(player.nearGate>0 || player.nearLine>0 && !frame.complete)
                {
                    string command=player.nearGate>0?"Ворота":"Линия 0"+player.nearLine;
                    prompt=prompt!=null?prompt+"     Shift + F   "+command:"F    "+command;
                }
                if(!range && player.exit>0 && (!map.AutoExit || player.exit==3 && map.outing?.freeLift==false) && player.prompt?.verb is not ("stabilize" or "assist" or "revive"))
                {
                    string exit=player.exit!=3?"E    Эвакуация":map.outing.freeLift?"E    Подъёмник":
                        LiftPass?"E    Подъёмник  /  1 пропуск":"Нужен пропуск на подъёмник";
                    prompt=(prompt==null?"":prompt+"     ")+exit;
                }
                if(!range && frame.complete && player.exit==0 && prompt==null)prompt="Контракт выполнен     M   Найти выход";
                if(!string.IsNullOrEmpty(prompt))Banner(730,prompt,Amber);
            }
        }
        void FieldText(float x,float y,float width,float height,string value,int size,Color tint,TextAnchor anchor=Left)
        {
            Text(x+1.5f,y+2,width,height,value,size,Shadow,anchor);
            Text(x,y,width,height,value,size,tint,anchor);
        }

        int fixedLabels;
        void Marker(Point p,string text,Color color,float limit,bool ally=false)
        {
            if(p==null || p.name=="" && p.x==0 && p.z==0)return;
            float dist=Vector3.Distance(p.Pos,player.Pos);
            if(dist>limit || dist<(ally?.8f:2.6f) || !ally && Floor(p,map)!=Floor(player,map))return;
            float markerHeight=ally && p is Actor a
                ?a.down>0 || a.stance==2?.93f:a.stance==1?1.62f:2.07f
                :1.6f;
            var point=walk.view.WorldToScreenPoint(p.Pos+Vector3.up*markerHeight);
            if(point.z<.1f)return;
            float x=point.x/ui-left,y=(Screen.height-point.y)/ui-top;
            if(x<75 || x>1365 || y<144 || y>645)return;
            for(int i=0;i<fixedLabels;i++)if(usedLabels[i].Contains(new Vector2(x,y)))return;
            string value=text+"   "+Mathf.RoundToInt(dist)+" м";
            float w=23+value.Length*8.6f;
            var label=new Rect(Mathf.Clamp(x-w/2,24,1416-w),y-32,w,26);
            for(int offset=0;offset<=3;offset++)
            {
                label.y=y-32-31*offset;
                if(label.y<148)label.y=y+9+31*(offset-1);
                bool free=true;
                for(int i=0;i<labelCount;i++)if(usedLabels[i].Overlaps(label)){free=false;break;}
                if(!free)continue;
                if(labelCount<usedLabels.Length)usedLabels[labelCount++]=label;
                Fill(label.x,label.y,w,26,Glass);
                Text(label.x+5,label.y,w-10,26,value,14,color,Mid);
                break;
            }
            Fill(x-2,y-5,4,7,color);
        }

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
                Fill(353,404,734,2,Ink);Fill(719,38,2,734,Ink);
                for(int i=1;i<=6;i++)foreach(int s in new[]{-1,1})Fill(720+s*i*40,396,2,18,Ink);
            }
            Fill(717,402,6,6,Ink);Fill(718,403,4,4,look[3]==null?Paper:Salmon);
            GUI.matrix=matrix;
        }

    }
}

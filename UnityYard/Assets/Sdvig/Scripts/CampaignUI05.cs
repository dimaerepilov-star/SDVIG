using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using P=Sdvig.Yard.EntryPalette;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    [Serializable] internal class Coop05
    {
        public Mate05[] members;
        public Trade05 trade;
        public string receipt;
        public int watch,requestedBy;
        public int[] pack;
        public SharedItem05[] packItems;
    }
    [Serializable] internal class SharedItem05
    {
        public int id,qty;
        public string name;
        public override string ToString()=>(string.IsNullOrEmpty(name)?"Не изучено":name)+" ×"+qty;
    }
    [Serializable] internal class Mate05
    {
        public string name;
        public int id,zone,remaining,raids,score,rescues,shots,hits;
        public string[] history;
        public bool online,dead,down;
    }
    [Serializable] internal class Trade05
    {
        public int revision,money,otherMoney,partner,mass,free,otherMass,otherFree;
        public int[] mine,theirs;
        public SharedItem05[] mineItems,theirItems;
        public bool accepted,otherAccepted;
    }
    [Serializable] internal class CoopPacket05 {public Coop05 coop;}
    [Serializable] internal class Observer05 {public int id,zone;public float x,y,z,yaw,pitch,verticalFov,aspect;public Point[] targets;}
    [Serializable] internal class Action05
    {
        public string type="coop",text,network,operationId;
        public int id,rev,line;
    }
    internal sealed partial class Campaign
    {
        internal Coop05 coop05;
        internal readonly Dictionary<int,float> speech05=new Dictionary<int,float>();
        readonly HashSet<int> muted05=new HashSet<int>();
        internal float SpeechGain05(int id)=>muted05.Contains(id)?0:speech05.TryGetValue(id,out var gain)?gain:1;
        internal void ToggleSpeech05(int id){if(!muted05.Add(id))muted05.Remove(id);}
        Observer05 eye05;
        Sector observerScene05;
        int member05,groupTab05,offerPage05;
        string rub05="0";
        readonly HashSet<int> offer05=new HashSet<int>();
        internal void Send05(string action,int id,int rev=0,int rubles=0,string items="",string operation=null)
        {
            net.Send(JsonUtility.ToJson(new Action05{text=action,id=id,rev=rev,line=rubles,
                network=items,operationId=operation??Guid.NewGuid().ToString("N")}));
        }
        readonly Dictionary<int,YardAvatar> visible05=new Dictionary<int,YardAvatar>();
        bool alerts05=true;
        internal void ReceiveCoop05(Coop05 next)
        {
            if(next?.members==null)return;
            if(alerts05 && coop05?.members!=null)
                foreach(var m in next.members)
                    if(coop05.members.Any(old=>old.id==m.id && old.online!=m.online))
                    {
                        message=m.name+(m.online?" подключился":" отключился");
                        messageUntil=Time.unscaledTime+3;messageColor=Paper;
                    }
            if(next.trade?.partner!=coop05?.trade?.partner || next.trade?.revision!=coop05?.trade?.revision)
            {
                offer05.Clear();
                if(next.trade?.mine!=null)offer05.UnionWith(next.trade.mine);
                rub05=(next.trade?.money??0).ToString();
                if(next.trade?.partner!=coop05?.trade?.partner)offerPage05=0;
            }
            coop05=next;
        }
        void ResetObserver05()
        {
            foreach(var avatar in visible05.Values)avatar.Release();
            visible05.Clear();
            if(eye05!=null && walk && walk.view)
            {
                walk.view.rect=new Rect(0,0,1,1);
                walk.view.ResetAspect();
            }
            eye05=null;
        }
        internal bool Observing05(int id)=>eye05?.id==id && view!=null && view.Loaded;
        void Watch05(Observer05 eye)
        {
            if(zone!=0 || eye.id<=0)return;
            if(observerScene05?.id==eye.zone && map?.id!=eye.zone)
            {
                ClearField();
                EnterField(observerScene05);
                walk.hands.Show(false);
            }
            eye05=eye;
            var targets=eye.targets??Array.Empty<Point>();
            foreach(int id in visible05.Keys.Where(id=>!targets.Any(t=>t.id==id)).ToArray())
            {visible05[id].Release();visible05.Remove(id);}
            foreach(var t in targets)
            {
                if(t.kind!="drone")continue;
                var pos=t.Pos-Vector3.up*1.55f;
                if(!visible05.TryGetValue(t.id,out var actor))
                    visible05[t.id]=actor=new YardAvatar(host.prefab,t.id,2,pos,0,true);
                actor.Sync(pos,0,(actor.Position-pos).sqrMagnitude>.005f,false,false,true,false,false);
            }
        }
        bool RenderWatch05()
        {
            if(eye05==null || zone!=0)return false;
            if(coop05?.watch==0){ClearField();return false;}
            foreach(var avatar in visible05.Values)avatar.Render(Time.unscaledDeltaTime);
            if(eye05.aspect>0 && eye05.verticalFov>0)
            {
                float ratio=eye05.aspect*Screen.height/Screen.width;
                float w=Mathf.Min(1,ratio),h=Mathf.Min(1,1/ratio);
                walk.view.rect=new Rect((1-w)/2,(1-h)/2,w,h);
                walk.view.aspect=eye05.aspect;
                walk.view.fieldOfView=eye05.verticalFov;
            }
            var pos=new Vector3(eye05.x,eye05.y,-eye05.z);
            view?.Stream(pos);
            walk.view.transform.SetPositionAndRotation(pos,Quaternion.Euler(-eye05.pitch*Mathf.Rad2Deg,eye05.yaw*Mathf.Rad2Deg,0));
            return true;
        }
        bool GroupInput05()
        {
            if(coop05?.members==null)return false;
            if(host.KeyDown(KeyCode.F9) && (window is Window.None or Window.Pause or Window.Group))
            {Open(window==Window.Group?Window.None:Window.Group);return true;}
            if(window==Window.Group)
            {
                if(host.KeyDown(KeyCode.Escape))Open(Window.None);
                return true;
            }
            return coop05.watch>0;
        }
        static string Status05(Mate05 m)=>m.dead?"Погиб":m.down?"Без сознания":!m.online?
            (m.remaining>0?"Нет связи · "+m.remaining+" с":"Вне игры"):m.zone>0?"Район "+m.zone:"База";
        int pendingMate05;
        float started05;
        internal int Pointed05()
        {
            if(frame?.players==null || view==null || player==null || coop05?.members==null)return 0;
            var eye=walk.view.transform;
            float best=.93f;
            int id=0;
            foreach(var mate in frame.players)
            {
                if(mate.id==player.id || (player.Pos-mate.Pos).sqrMagnitude>2.4f*2.4f)continue;
                var point=mate.Pos+Vector3.up*(mate.down>0?.4f:mate.stance==1?.94f:1.32f);
                float dot=Vector3.Dot(eye.forward,(point-eye.position).normalized);
                if(dot<=best || !view.HudClear(eye.position,point,frame.openGates))continue;
                best=dot;id=mate.id;
            }
            return id;
        }
        bool PartnerInput05(bool pressed,float now)
        {
            if(pressed && string.IsNullOrEmpty(player.prompt?.verb) && !HudAlternate)
            {
                pendingMate05=Pointed05();started05=now;
            }
            if(pendingMate05==0)return false;
            if(Pointed05()!=pendingMate05){pendingMate05=0;return true;}
            bool held=Bindings.Held("interact");
            if(held && now-started05<Bindings.Current.hold)return true;
            member05=pendingMate05;groupTab05=0;
            pendingMate05=0;
            Open(held?Window.PartnerActions:Window.Group);
            return true;
        }
        void PartnerActions05()
        {
            var mate=coop05?.members?.FirstOrDefault(m=>m.id==member05 && m.online && m.zone==zone);
            var body=frame?.players?.FirstOrDefault(m=>m.id==member05);
            if(mate==null || body==null || player==null || (body.Pos-player.Pos).sqrMagnitude>5.76f){Open(Window.None);return;}
            string[] labels={"Осмотреть","Обмен и передача","Запросить рюкзак","Проверить доступ","Тащить","Нести"};
            for(int i=0;i<labels.Length;i++)
            {
                float a=i*Mathf.PI/3;
                float x=605+Mathf.Sin(a)*305,y=375-Mathf.Cos(a)*210;
                if(!B04(x,y,230,54,labels[i],i==0,i<4?!mate.down || i==0 || i==3:mate.down))continue;
                Open(i<4?Window.Group:Window.None);
                if(i==1)Send05("start",member05);
                if(i==2)Send05("request",member05);
                if(i==3)Send05("pack",member05);
                if(i>=4)Command("drag",zone,i==5?"carry":"");
                return;
            }
            Text(530,339,380,42,mate.name,24,P.Glyph(P.Text),Mid);
            if(B04(605,409,230,45,"Закрыть"))Open(Window.None);
        }
        void Group05()
        {
            Fill(132,60,1176,690,P.Background);
            Fill(132,60,1176,78,P.Panel);
            T04(170,62,860,71,"ГРУППА",29,P.Text);
            if(B04(1120,87,143,38,"Закрыть"))Open(Window.None);
            string[] tabs={"Состав","Приглашения","Статистика"};
            for(int i=0;i<tabs.Length;i++)if(B04(170+i*238,151,226,43,tabs[i],groupTab05==i))groupTab05=i;
            var members=coop05?.members;
            if(members==null)return;
            if(groupTab05==1)
            {
                Text(170,230,1020,40,"Параметры входа и приглашение доступны в профиле смены.",19,P.Glyph(P.Secondary));
                if(B04(170,295,340,46,"Смена и приглашение",true)){Open(Window.None);host.OpenGameProfile();}
                if(host.CanInvite05)
                {
                    if(B04(170,365,340,46,"Скопировать приглашение"))host.Copy05();
                    if(B04(530,365,340,46,"Отозвать код"))host.Revoke05();
                }
                return;
            }
            int me=state.me.id;
            var deal=coop05.trade;
            var mate=members.FirstOrDefault(m=>m.id==(deal?.partner>0?deal.partner:member05))??members.FirstOrDefault(m=>m.id!=me);
            int y=223;
            foreach(var m in members)
            {
                if(B04(170,y,360,44,m.name+(me==m.id?"   ·   Вы":""),mate==m,me!=m.id && !(deal?.partner>0)))member05=m.id;
                Text(180,y+46,346,28,Status05(m),16,P.Glyph(P.Secondary));
                if(groupTab05==2)Text(585,y,664,60,$"Вылазок {m.raids}    Спасений {m.rescues}    Попаданий {m.hits}/{m.shots}    Очки {m.score}",17,P.Glyph(P.Accent));
                y+=94;
            }
            if(groupTab05==2)
            {
                Text(170,612,1060,36,$"Всего спасений   {members.Sum(m=>m.rescues)}     ·     Очки группы   {members.Sum(m=>m.score)}",18,P.Glyph(P.Text));
                Text(170,657,1060,46,string.Join("   ·   ",mate?.history?.Reverse().Take(3)??Array.Empty<string>()),16,P.Glyph(P.Secondary),Left,true);
                return;
            }
            if(B04(170,610,360,40,alerts05?"Уведомления включены":"Уведомления выключены"))alerts05=!alerts05;
            if(mate==null)return;
            int id=mate.id;
            Text(570,219,680,38,mate.name+"     /     "+Status05(mate),22,P.Glyph(P.Accent));
            if(deal?.partner>0)TradePanel05(deal);
            else
            {
                if(B04(570,280,315,44,"Предложить обмен",true,mate.online))Send05("start",id);
                if(B04(900,280,350,44,"Запросить рюкзак",false,mate.online))Send05("request",id);
                if(B04(570,338,315,44,"Наблюдать",false,mate.online && mate.zone>0)) {Send05("watch",id);Open(Window.None);}
                if(B04(900,338,350,44,"Вернуться на базу",false,coop05.watch>0))Send05("leaveWatch",id);
                if(coop05.requestedBy>0)
                {
                    int from=coop05.requestedBy;
                    Text(570,404,660,30,"Запрос доступа к рюкзаку · "+members.FirstOrDefault(m=>m.id==from)?.name,18,P.Glyph(P.Secondary));
                    if(B04(570,446,315,43,"Разрешить"))Send05("allow",from);
                    if(B04(900,446,350,43,"Отказать"))Send05("deny",from);
                }
                if(B04(570,512,315,44,"Проверить доступ"))Send05("pack",id);
                if(B04(900,512,350,44,muted05.Contains(id)?"Включить речь":"Отключить речь"))ToggleSpeech05(id);
                Text(570,618,270,30,"Громкость речи    "+Mathf.RoundToInt(SpeechGain05(id)*100)+"%",16,P.Glyph(P.Secondary));
                speech05[id]=GUI.HorizontalSlider(new Rect(870,628,380,24),speech05.TryGetValue(id,out var gain)?gain:1,0,1);
                if(coop05.pack?.Length>0)Text(570,565,670,60,"Рюкзак · "+string.Join(", ",(coop05.packItems??Array.Empty<SharedItem05>()).Select(i=>i.ToString())),17,P.Glyph(P.Secondary),Left,true);
            }
            Text(170,658,1090,52,coop05.receipt??message??"",16,P.Glyph(P.Secondary),Left,true);
        }
        internal bool OfferMatches05(Trade05 d)=>rub05==d.money.ToString() && offer05.SetEquals(d.mine??Array.Empty<int>()) &&
            (stock.bag??Array.Empty<Find>()).Concat(stock.personal??Array.Empty<Find>()).Where(i=>offer05.Contains(i.id)).All(i=>!string.IsNullOrWhiteSpace(Name04(i)));
        void TradePanel05(Trade05 d)
        {
            int id=d.partner,r=d.revision;
            string Summary(SharedItem05[] items,int money,int mass,int free,bool ok)=>
                (ok?"✓ ":"")+money+" ₽   ·   "+mass+" г   ·   мест "+free+"   ·   "+string.Join(", ",(items??Array.Empty<SharedItem05>()).Select(i=>i.ToString()));
            Text(570,260,680,35,"Вы     "+Summary(d.mineItems,d.money,d.mass,d.free,d.accepted),16,P.Glyph(P.Secondary));
            Text(570,298,680,35,"Вам   "+Summary(d.theirItems,d.otherMoney,d.otherMass,d.otherFree,d.otherAccepted),16,P.Glyph(P.Secondary));
            var choices=(stock?.bag??Array.Empty<Find>()).Concat(stock?.personal??Array.Empty<Find>()).Where(i=>i.id>0).ToArray();
            offerPage05=Mathf.Clamp(offerPage05,0,Math.Max(0,(choices.Length-1)/6));
            for(int i=0;i<6 && i+6*offerPage05<choices.Length;i++)
            {
                var item=choices[i+6*offerPage05];
                if(B04(570+345*(i%2),342+43*(i/2),334,38,Name04(item)+" ×"+item.qty+" · №"+item.id,offer05.Contains(item.id)))
                    if(!offer05.Add(item.id))offer05.Remove(item.id);
            }
            if(B04(570,480,65,41,"‹",false,offerPage05>0))offerPage05--;
            if(B04(645,480,65,41,"›",false,(offerPage05+1)*6<choices.Length))offerPage05++;
            rub05=Edit(728,480,175,41,"offer05",rub05,9);
            bool valid=int.TryParse(rub05,out int amount) && amount>=0;
            if(B04(916,480,334,41,"Предложить, ₽",true,valid))Send05("offer",id,r,amount,string.Join(",",offer05));
            bool unchanged=valid && amount==d.money && offer05.SetEquals(d.mine??Array.Empty<int>());
            if(!unchanged)T04(570,612,670,30,"Сначала отправьте изменённое предложение",15,P.Accent);
            if(B04(570,557,334,48,"Подтвердить состав",true,!d.accepted && unchanged))Send05("accept",id,r);
            if(B04(916,557,334,48,"Отменить обмен"))Send05("cancel",id,r);
        }
    }
    public sealed partial class YardCoop
    {
        internal bool CanInvite05=>Sharing && !waitingRoom && socket?.Managed==true;
        internal void Copy05()=>CopyInvitation();
        internal void Revoke05()=>RequestRoom("revoke");
        bool loseReply05,replayAck05;
        IEnumerator Recover05()
        {
            yield return Until(()=>Ready && game!=null || InGame,"profile reconnected",30);
            if(testingDone)yield break;
            if(!InGame)CommandToServer("base");
            yield return Until(()=>InGame && game?.state?.me?.zone==0 && game.stock?.personal!=null && game.coop05?.members?.Length==4,"base restored",25);
        }
        IEnumerator CoopProof05()
        {
            yield return Until(()=>InGame && game.coop05?.members?.Length>=2,"group roster",45);
            if(testingDone)yield break;
            var args=Environment.GetCommandLineArgs();
            string mode=args[Array.IndexOf(args,"-mode05")+1];
            var root=Directory.GetParent(campaignFolder).Parent.FullName;
            string Mark(string label)=>Path.Combine(root,label);
            void Signal(string label)=>File.WriteAllText(Mark(label),"ready");
            bool Has(string label)=>File.Exists(Mark(label));
            yield return Until(()=>game.coop05.members.Count(m=>m.online)>=(mode=="base"?4:mode=="watch"?3:2),"simultaneous clients",60);
            if(testingDone)yield break;
            if(mode=="base")
            {
                yield return UI01Key("F9");
                CheckCampaign(game.window==Campaign.Window.Group,"hotkey opens group");
                if(testingDone)yield break;
                yield return UI01Key("Escape");
                game.Open(Campaign.Window.Pause);
                yield return PressAt(850,510);
                CheckCampaign(game.window==Campaign.Window.Group,"pause opens group");
                if(testingDone)yield break;
                int partner=slot==1?2:1;
                yield return PressAt(519,172);
                yield return ShotCampaign("invitations");
                yield return PressAt(760,172);
                yield return ShotCampaign("statistics");
                yield return PressAt(275,172);
                game.speech05[partner]=.4f;
                game.ToggleSpeech05(partner);
                CheckCampaign(game.SpeechGain05(partner)==0,"mute local member");
                game.ToggleSpeech05(partner);
                CheckCampaign(Mathf.Approximately(game.SpeechGain05(partner),.4f),"local speech setting restored");
            }
            else game.Open(Campaign.Window.Group);
            yield return ShotCampaign("group-"+slot);
            Debug.Log("[UI05] "+JsonUtility.ToJson(game.coop05));
            Signal("client"+slot);
            if(mode=="base")
            {
                yield return Until(()=>Enumerable.Range(1,4).All(i=>Has("client"+i)),"four clients on base",40);
                if(slot!=1)yield return Until(()=>game.coop05.members.Count(m=>m.online)<4,"host disconnected",35);
            }
            if(mode=="return")
            {
                yield return Until(()=>Has("client"+(3-slot)),"owner and carrier together");
                if(slot==2)
                {
                    yield return Until(()=>game.coop05.members.Any(m=>m.id==1 && !m.online),"owner offline",25);
                    if(testingDone)yield break;
                    int zone=game.state.me.zone;
                    game.Open(Campaign.Window.None);
                    game.Command("extract",zone);
                    yield return Until(()=>game.state.me.zone==0 && game.stock?.zone==0,"carrier returned alone",25);
                    if(testingDone)yield break;
                    yield return ShotCampaign("returned");
                }
            }
            if(mode=="collect")
            {
                yield return Until(()=>game.stock?.zone==0 && game.stock.storage!=null,"storage after restart",25);
                if(testingDone)yield break;
                int pack=int.Parse(args[Array.IndexOf(args,"-pack05")+1]);
                int free=int.Parse(args[Array.IndexOf(args,"-free05")+1]);
                bool Waiting()=>game.stock.returns?.Any(f=>f.id==pack)==true;
                CheckCampaign(Waiting()==(slot==1),"only owner sees issue");
                game.Open(Campaign.Window.Pack);
                yield return null;
                game.Tab05(2);
                game.shared05=false;
                game.message=null;
                game.SendStorage05("storageClaim",pack);
                yield return Until(()=>game.message?.Contains("Выдача недоступна")==true,"denied foreign or full stash",15);
                if(testingDone)yield break;
                yield return ShotCampaign("issue-"+slot);
                Signal("denied"+slot);
                yield return Until(()=>Has("denied"+(3-slot)),"both refusals",20);
                if(slot==1)
                {
                    CheckCampaign(Waiting(),"issue retained when full");
                    game.SendStorage05("loot",text:"transfer",transfer:new Transfer{box=-1,item=free,ver=game.stock.ver});
                    yield return Until(()=>game.stock.items.Any(f=>f.id==free) && !game.stock.personal.Any(f=>f.id==free),"space released",15);
                    if(testingDone)yield break;
                    game.SendStorage05("storageClaim",pack);
                    yield return Until(()=>!Waiting() && game.stock.personal.Count(f=>f.id==pack)==1,"one owner claim",15);
                    if(testingDone)yield break;
                    game.message=null;
                    game.SendStorage05("storageClaim",pack);
                    yield return Until(()=>game.message?.Contains("Выдача недоступна")==true,"second claim denied");
                    game.Tab05(0);
                    yield return ShotCampaign("collected");
                    Signal("collected");
                }
                else yield return Until(()=>Has("collected"),"owner collected",50);
            }
            if(mode=="interact")
            {
                yield return Until(()=>game.frame?.players?.Length>=2 && game.player!=null && !game.Loading,"two nearby clients",35);
                if(testingDone)yield break;
                if(slot==1)
                {
                    game.Open(Campaign.Window.None);
                    var other=game.frame.players.First(m=>m.id==2);
                    var offset=other.Pos+Vector3.up*1.32f-walk.view.transform.position;
                    var aim=Quaternion.LookRotation(offset).eulerAngles;
                    game.Look(aim.y,Mathf.DeltaAngle(0,aim.x));
                    yield return Until(()=>game.Pointed05()==2,"partner under cursor",8);
                    if(testingDone)yield break;
                    yield return UI01Key("F");
                    CheckCampaign(game.window==Campaign.Window.Group,"short action opens one card");
                    if(testingDone)yield break;
                    game.Open(Campaign.Window.None);
                    ui01Keys=Array.Empty<string>();yield return null;
                    ui01Keys=new[]{"F"};
                    yield return Until(()=>game.window==Campaign.Window.PartnerActions,"hold opens radial only",4);
                    ui01Keys=Array.Empty<string>();yield return null;
                    if(testingDone)yield break;
                    yield return ShotCampaign("partner-actions");
                    yield return PressAt(985,505);
                    yield return Until(()=>Has("allowed"),"permission returned",20);
                    if(testingDone)yield break;
                    game.Send05("pack",2);
                    yield return Until(()=>game.coop05.pack?.Length>0,"authorized view");
                    Signal("read");
                }
                else
                {
                    yield return Until(()=>game.coop05.requestedBy==1,"request from radial",40);
                    if(testingDone)yield break;
                    game.Send05("allow",1);
                    yield return null;
                    Signal("allowed");
                    yield return Until(()=>Has("read"),"partner read",25);
                }
            }
            if(mode=="raid")
            {
                if(slot==1)
                {
                    int oldZone=game.state.me.zone;
                    int[] ids=game.stock.bag.Select(i=>i.id).OrderBy(i=>i).ToArray();
                    CheckCampaign(oldZone>0 && ids.Length>0,"raid and bag before break");
                    Retry();nextTry=Time.unscaledTime+10;
                    yield return ShotCampaign("reconnecting");
                    CheckCampaign(retryZone05==oldZone && retries==1,"last confirmed district and attempt");
                    yield return PressAt(width/2-110,height-82);
                    yield return Until(()=>InGame && game?.state?.me?.zone==oldZone && game.stock?.bag!=null,"manual retry same district",8);
                    if(testingDone)yield break;
                    CheckCampaign(ids.SequenceEqual(game.stock.bag.Select(i=>i.id).OrderBy(i=>i)),"same bag after manual retry");
                    Retry();
                    float start=Time.realtimeSinceStartup;
                    nextTry=Time.unscaledTime+123;
                    yield return Until(()=>InGame && game?.state?.me?.zone==oldZone && game.stock?.bag!=null,"automatic return after expiry",155);
                    if(testingDone)yield break;
                    CheckCampaign(Time.realtimeSinceStartup-start>120 && ids.SequenceEqual(game.stock.bag.Select(i=>i.id).OrderBy(i=>i)),"late return same bag");
                    yield return ShotCampaign("late");
                    Retry();nextTry=Time.unscaledTime+10;
                    yield return null;
                    yield return PressAt(width/2+110,height-82);
                    CheckCampaign(!Playing,"main menu stops retries");
                    Signal("late");
                }
                else
                {
                    yield return Until(()=>game.coop05.members.Any(m=>m.id==1 && !m.online && m.remaining>0),"server confirms presence",30);
                    yield return Until(()=>game.coop05.members.Any(m=>m.id==1 && !m.online && m.remaining==0),"presence ends while district active",150);
                    yield return Until(()=>Has("late"),"other player rejoined",35);
                }
            }
            if(mode=="watch")
            {
                if(slot==1)
                {
                    game.Open(Campaign.Window.None);
                    foreach(int id in new[]{2,3})
                    {
                        game.Send05("watch",id);
                        yield return Until(()=>game?.Observing05(id)==true,"first person "+id,25);
                        yield return ShotCampaign("watch-"+id);
                    }
                    game.Send05("leaveWatch",0);
                    yield return Until(()=>game.coop05.watch==0,"leave observation");
                    Signal("watched");
                }
                else yield return Until(()=>Has("watched"),"observer done",70);
            }
            if(mode=="verify")
            {
                yield return Until(()=>!string.IsNullOrEmpty(game.coop05.receipt),"persisted receipt after server restart");
                if(testingDone)yield break;
                CheckCampaign(game.coop05.receipt==File.ReadAllText(Mark("receipt"+slot)) &&
                    game.state.me.wallet.ToString()==File.ReadAllText(Mark("wallet"+slot)) &&
                    game.stock.personal.Any(f=>f.id.ToString()==File.ReadAllText(Mark("item"+(3-slot)))),"same ID wallet and receipt");
                Signal("verified"+slot);
                yield return Until(()=>Has("verified"+(3-slot)),"both restarted clients");
            }
            if(mode=="drop")
            {
                int other=3-slot;
                string item=args[Array.IndexOf(args,"-item05")+1];
                Signal("connected"+slot);
                File.WriteAllText(Mark("item"+slot),item);
                long initial=game.state.me.wallet;
                if(slot==1)game.Send05("start",other);
                yield return Until(()=>game.coop05.trade?.partner==other,"pending trade");
                if(testingDone)yield break;
                if(slot==1)game.Send05("offer",other,game.coop05.trade.revision,125,item);
                yield return Until(()=>game.coop05.trade?.money+game.coop05.trade?.otherMoney==125,"pending item and money");
                if(testingDone)yield break;
                Signal("pending"+slot);
                yield return Until(()=>Has("pending"+other),"both saw pending trade");
                if(slot==2)
                {
                    Retry();
                    yield return Recover05();
                }
                yield return Until(()=>game?.coop05?.trade?.partner is null or 0,"disconnect cancels");
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==initial && game.stock.personal.Any(f=>f.id.ToString()==item),"early loss preserves ID and money");
                Signal("early"+slot);
                yield return Until(()=>Has("early"+other),"both intact",40);
                game.Open(Campaign.Window.Group);
            }
            if(mode=="trade" || mode=="drop")
            {
                int peer=3-slot;
                Trade05 Deal()=>game.coop05.trade;
                string item=args[Array.IndexOf(args,"-item05")+1];
                if(slot==1)game.Send05("start",peer);
                yield return Until(()=>Deal()?.partner==peer,"trade opened",20);
                if(testingDone)yield break;
                if(slot==1)game.Send05("offer",peer,Deal().revision,125,item);
                else
                {
                    yield return Until(()=>Deal()?.otherMoney==125,"first offer");
                    game.Send05("accept",peer,Deal().revision);
                    yield return Until(()=>Deal()?.accepted==true,"one consent");
                    game.Send05("offer",peer,Deal().revision,25,item);
                }
                yield return Until(()=>Deal()?.money+Deal()?.otherMoney==150,"counter offer",20);
                if(testingDone)yield break;
                CheckCampaign(!Deal().accepted && !Deal().otherAccepted && Deal().free>=0 && Deal().mass>0,"reset and forecast");
                CheckCampaign(game.OfferMatches05(Deal()),"trade draft matches confirmed items and money");
                if(testingDone)yield break;
                yield return ShotCampaign("trade-"+slot);
                Signal("forecast"+slot);
                yield return Until(()=>Has("forecast"+peer),"both forecasts",25);
                if(mode=="drop" && slot==2)
                {
                    yield return Until(()=>Deal()?.otherAccepted==true,"first side accepted",20);
                    if(testingDone)yield break;
                    int rev=Deal().revision;
                    loseReply05=true;
                    game.Send05("accept",peer,rev,operation:"ui05-final-confirm");
                    yield return Until(()=>!loseReply05,"discard confirmed result");
                    if(testingDone)yield break;
                    yield return Recover05();
                    if(testingDone)yield break;
                    game.Send05("accept",peer,rev,operation:"ui05-final-confirm");
                    yield return Until(()=>replayAck05,"same operation answered again");
                }
                else game.Send05("accept",peer,Deal().revision);
                yield return Until(()=>!string.IsNullOrEmpty(game.coop05.receipt),"committed trade",20);
                if(testingDone)yield break;
                if(mode=="drop")
                {
                    yield return Until(()=>game.stock.personal.Any(f=>f.id.ToString()==File.ReadAllText(Mark("item"+peer))),"other ID received");
                    File.WriteAllText(Mark("receipt"+slot),game.coop05.receipt);
                    File.WriteAllText(Mark("wallet"+slot),game.state.me.wallet.ToString());
                    yield return Until(()=>Has("wallet"+peer),"both receipts",50);
                }
                Debug.Log("[UI05] receipt "+game.coop05.receipt);
            }
            if(!testingDone)FinishCampaign();
        }
    }
}

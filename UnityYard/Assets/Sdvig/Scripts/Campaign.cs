using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{

    internal sealed partial class Campaign : IDisposable
    {
        internal static readonly string[] Samples={"shift","victoria","compact","forsa","ks-k","ks-m","granit","rubezh","ks-d","promyslovik"};
        internal enum Page { Board, Rack, Bag, Skills, Base, Garage }
        internal enum Window { None, Lines, Map, Pack, Pause, Plans, Report, Profile, Help, Return, Care, Quote, Group, PartnerActions, Radio06, Wheel06 }
        readonly YardCoop host;
        readonly YardWalk walk;
        readonly YardSocket net;
        readonly Catalog catalog;
        readonly CampaignLibrary art;
        readonly AudioSource fx;

        readonly InputPacket movement=new InputPacket();
        internal State state;
        internal Sector map;
        internal Frame frame;
        internal Actor player;
        internal Partner[] active=Array.Empty<Partner>();
        internal Page page;
        internal Window window;
        internal string message;
        Color messageColor;
        float messageUntil,updated,sendAt,stepAt,hitUntil,flashUntil,raise;
        int footIndex;
        int requested,visited,level,selectedLine=1,split=1;
        bool guide,showUI=true,muted,shotQueued,confirmDrop;
        GameObject yard;
        SectorView view;
        internal ReloadMotion VisitorMotion(int id)=>view?.VisitorMotion(id);
        Transform held,flash,firstAid;
        internal RangeResponse previewMotion;
        internal ReloadMotion reloadPose;
        Handling handling;
        float stride,pace,fieldEye=1.55f,landing;
        YardGait fieldGait;
        Vector3 lastFeet;
        ArmPose arms;
        string[] look;
        float yaw,tilt;
        internal Vector2 CameraAngle=>new Vector2(yaw,tilt);
        Vector3 focus;
        string rename="";
        int zone => state?.me?.zone??0;
        public bool Active => state!=null;
        public bool InField => zone!=0;
        public bool Captures => InField && window==Window.None && !ChatTyping06;
        internal bool Loading=>InField && (player==null || view==null || !view.Loaded);
        internal int VisibleCells=>view?.VisibleCells??0;
        internal int DiscardedCells=>view?.DiscardedCells??0;
        public string Name => state?.me?.name??"";
        public int Choice { get; private set; }
        internal Sector Current => InField ? map : state?.missions?.FirstOrDefault(m=>m.id==Choice);
        internal bool Accepted(int id)=>state!=null && Array.IndexOf(state.me.accepted,id)>=0;
        internal static string Title(string goal) => goal=="sorting"?"Сортировочная":goal=="relay"?"Контрольная смена":goal=="drone"?"Подвижный рубеж":"Полигон";
        internal static string Status(int id)=>id==-17?"Двор 17":id<0?"Полигон":id==0?"База":"Сектор №"+id;
        internal static string Sample(string key)=>key=="arc"?"Сумка":key=="stasis"?"Накладки":"Нет";
        internal static string Clock(int seconds)=>Mathf.Max(0,seconds)/60+":"+(Mathf.Max(0,seconds)%60).ToString("00");

        public Campaign(YardCoop owner,YardWalk yardController,YardSocket socket,CampaignArt resources,string data)
        {
            host=owner;walk=yardController;net=socket;
            catalog=JsonUtility.FromJson<Catalog>(data);

            foreach(var item in catalog.goods??Array.Empty<StockKind>())goods.Add(item.key,item);
            art=new CampaignLibrary(resources);
            fx=walk.view.gameObject.AddComponent<AudioSource>();
            fx.playOnAwake=false;fx.spatialBlend=0;
            Mute(walk.Muted);
        }
        void Sound(string key,float gain=.8f)
        {
            var clip=art.Sound(key);
            if(!muted && clip && fx && walk.Mix.Effects>0)fx.PlayOneShot(clip,gain*walk.Mix.Effects);
        }
        void Say(string text,bool bad=false,bool audible=true)
        {
            message=text;messageColor=bad?Salmon:Mint;
            messageUntil=Time.unscaledTime+4;
            if(audible)Sound(bad?"bad":"ok",.5f);
        }
        internal void Command(string type,int id=0,string text="",int rev=0,int tile=-1,int line=0,
            int gate=0,bool modern=false,Part[] parts=null,bool take=false,Part pointer=null,int item=0)
        {
            net.Send(JsonUtility.ToJson(new Request{type=type,id=id,text=text,rev=rev,tile=tile,line=line,
                gate=gate,modern=modern,parts=parts,take=take,pointer=pointer,stock=item==0?null:new Transfer{item=item}}));
            if(type=="reload")ReloadCommands++;
        }

        public void Receive(string type,string json)
        {
            switch(type)
            {
                case "state":
                    var next=JsonUtility.FromJson<State>(json);
                    if(next?.me==null || next.missions==null)throw new ArgumentException("Missing campaign snapshot");
                    int last=zone;
                    bool first=state==null;
                    bool changeHeld=!first && map!=null && last!=0 && last==next.me.zone && !Same(state.me.gear,next.me.gear);
                    if(!first && request07!=null && (last!=next.me.zone || state.me.hubDesk!=next.me.hubDesk ||
                        state.early?.vendor!=next.early?.vendor || state.early?.workshop!=next.early?.workshop))
                        Changed07();
                    state=next;
                    if(changeHeld){ShowHeld();HudWeapon();}
                    if(state.making!=null)batchDue=Time.unscaledTime+state.making.left;
                    if(first || last!=zone)
                    {
                        window=Window.None;page=Page.Board;depot=Depot.Overview;receiptPage=level=follow=0;message=null;ClearSelection();
                        CloseWorkshop();
                        ClearField();
                        if(zone==0 && last>0 && next.me.lastTrip?.sector==last)window=Window.Report;
                        if(zone==0 && state.me.hubDesk>0)EnterDesk(state.me.hubDesk);
                        if(!host.InMenu)walk.Capture(Captures);
                    }
                    if(!InField)
                    {
                        if(!state.missions.Any(m=>m.id==Choice))
                            Choice=(state.missions.FirstOrDefault(m=>m.goal=="sorting")??state.missions[0]).id;
                        CheckWorkshop();
                    }
                    else if(map!=null)
                    {
                        var mission=state.missions.FirstOrDefault(m=>m.id==zone);
                        if(mission!=null)map.lines=mission.lines;
                        else if(window==Window.Lines)Open(Window.None);
                    }
                    if(requested>0 && requested==Choice && Accepted(requested))
                    {requested=0;OpenLines(1);}
                    break;
                case "scene":
                    var location=JsonUtility.FromJson<Sector>(json);
                    if(zone==0 && location.id>0){observerScene05=location;break;} if(location.id!=zone || zone==0)break;
                    EnterField(location);
                    break;
                case "frame":
                    var snap=JsonUtility.FromJson<Frame>(json);
                    if(snap.id==zone && map!=null)ApplyFrame(snap);
                    break;
                case "lines":
                    var update=JsonUtility.FromJson<LineChange>(json);
                    foreach(var m in state.missions)if(m.id==update.id)m.lines=update.lines;
                    if(map!=null && map.id==update.id)map.lines=update.lines;
                    break;
                case "radio06": radio06=JsonUtility.FromJson<Radio06>(json);break;
                case "comms06": Receive06(JsonUtility.FromJson<Packet06>(json));break;
                case "coop":
                    ReceiveCoop05(JsonUtility.FromJson<CoopPacket05>(json).coop);
                    break;
                case "spectate":
                    Watch05(JsonUtility.FromJson<Observer05>(json));
                    break;
                case "stock":
                    var nextStock=JsonUtility.FromJson<Stock>(json);
                    if(nextStock.coop?.members!=null)ReceiveCoop05(nextStock.coop);
                    HudStock(stock,nextStock);
                    ReceiveStock(nextStock);
                    Sync04();
                    break;
                case "atlas": ReceiveAtlas(json);break;
                case "crew":
                    active=JsonUtility.FromJson<Crew>(json).active??Array.Empty<Partner>();
                    break;
                case "notice":
                    var n=JsonUtility.FromJson<Signal>(json);
                    Say(n.message,n.tone=="bad",n.tone!="quiet");
                    if(n.tone=="bad"){requested=0;request=null;PendingFailed();}
                    break;
                case "preview":
                    var signal=JsonUtility.FromJson<Signal>(json);
                    RemotePart(signal.id,signal.part);
                    break;
            }
        }

        void EnterField(Sector data)
        {
            map=data;
            // JsonUtility can materialize a default object from a JSON null.
            if(map.settlement is {} layout && string.IsNullOrEmpty(layout.layoutHash) &&
                (layout.points==null || layout.points.Length==0))map.settlement=null;
            map.lines=state.missions.FirstOrDefault(m=>m.id==zone)?.lines??Array.Empty<Line>();
            map.blocks??=Array.Empty<Block>();map.bays??=Array.Empty<Bay>();map.passages??=Array.Empty<Opening>();
            yard=walk.West?walk.west.root:walk.east.root;
            yard.SetActive(false);walk.supply.gameObject.SetActive(false);
            yaw=map.yaw*Mathf.Rad2Deg;tilt=-map.pitch*Mathf.Rad2Deg;
            focus=SectorGeometry.P(map.startX,1.55f,map.startZ);
            view=new SectorView(art,walk,map);
            view.Mute(muted);
            arms=new ArmPose(walk.hands.rig);
            firstAid=art.Piece("aid",walk.hands.transform,LayerMask.NameToLayer("Hands"));
            firstAid.localScale=Vector3.one*.268f;
            firstAid.gameObject.SetActive(false);
            ShowHeld();
        }

        void ShowHeld()
        {
            if(held){held.gameObject.SetActive(false);Object.Destroy(held.gameObject);}
            previewMotion?.Dispose();previewMotion=null;
            flashUntil=raise=0;shotQueued=false;
            look=CampaignLibrary.Keys(state.me.gear);
            var layer=LayerMask.NameToLayer("Hands");
            held=art.Rig(look,walk.hands.transform,layer);
            held.localScale=Vector3.one*state.me.stats.model.scale;
            reloadPose=new ReloadMotion(held,fx,walk.Mix,ModelAudio.For(look[0]));
            flash=GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            flash.gameObject.layer=layer;
            Object.Destroy(flash.GetComponent<Collider>());
            flash.SetParent(held,false);
            flash.localScale=new Vector3(.59f,.31f,.29f);
            flash.localPosition=Vector3.right*state.me.stats.model.tip;
            flash.GetComponent<Renderer>().sharedMaterial=art.Mat("ReadyLamp");
            flash.gameObject.SetActive(false);
            if(state.manual || look[0]=="ks-m")
                previewMotion=new RangeResponse(flash,walk.hands.GetComponent<Camera>(),walk.Mix,look[0],state.me.stats,host);
        }
        internal bool Visible203(Target target,string phase)=>view!=null && view.Visible203(walk.view,target,phase,frame.time);
        void ApplyFrame(Frame snap)
        {
            if(snap.reuseCaches)
            {
                if(frame==null || frame.id!=snap.id)throw new ArgumentException("Missing initial sector markers");
                snap.caches=frame.caches;
            }
            var me=Array.Find(snap.players,a=>a.id==state.me.id);
            if(me==null)return;
            host.Confirm203(snap.id,me.ack,me.speed,me.Pos,player?.Pos);
            if(player==null)
            {
                focus=me.Pos+Vector3.up*1.55f;
                lastFeet=me.Pos;
                fieldGait=default;
                walk.Capture(!host.InMenu && window==Window.None);
            }
            else
            {
                if(!me.air && player.air)
                {
                    landing=.22f;
                    stepAt=Time.unscaledTime+.26f;
                    if(!muted)walk.Mix.Footstep(fx,YardMix.Field(map,me.Pos),footIndex++,.48f);
                }
                if(me.health<player.health-(me.body?.bleeding>0?1:0) || me.shield<player.shield-.1f)
                {hitUntil=Time.unscaledTime+.33f;Sound("hit");}
                if(me.down>0 && player.down<=0)Open(Window.None);
                if(me.shots>player.shots)
                {
                    if(previewMotion!=null)previewMotion.Confirm(me.shots,state.me.stats.delay,muted);
                    else
                    {
                        bool first=Time.unscaledTime-flashUntil>.58f;
                        flashUntil=Time.unscaledTime+.061f;
                        var bank=ModelAudio.For(look[0]);
                        if(bank==null)Sound(look[0]=="shift"?"ks-k":look[0]);
                        else if(!muted)bank.Play(fx,first,me.shots,host.Surface,walk.Mix.Effects);
                    }
                }
                if(frame.openGates.Length<snap.openGates.Length)Sound("gate");
                if(me.bagRevision!=player.bagRevision){split=1;confirmDrop=false;}
            }
            if(snap.outing?.panel?.name!=null)map.outing=snap.outing;
            HearCall(snap,me);
            bool resume=Busy && !(me.action?.left>0) && me.down<=0;
            HudFrame(snap,me);
            frame=snap;player=me;
            host.Applied203(snap.id,snap.time,me.ack,me.Pos,player.Pos);
            if(resume)BeginSearch();
            map.count=frame.count;
            foreach(var line in frame.lines)
            {
                var m=Array.Find(map.lines,l=>l.id==line.id);
                if(m!=null){m.running=line.running;m.ready=line.ready;}
            }
            if(frame.complete && window==Window.Lines)Open(Window.None);
            updated=Time.unscaledTime;
            view.FrameUpdate(state,snap,muted);
        }
        void ClearField()
        {
            ResetObserver05();
            HudReset();
            head03=Vector2.zero;
            ResetPerception();
            ReleaseRooms();
            ReleasePortrait();
            if(held){held.gameObject.SetActive(false);Object.Destroy(held.gameObject);}
            if(firstAid){firstAid.gameObject.SetActive(false);Object.Destroy(firstAid.gameObject);}
            previewMotion?.Dispose();previewMotion=null;
            reloadPose=null;
            held=flash=firstAid=null;arms=null;handling=default;stride=pace=landing=0;fieldEye=1.55f;
            view?.Dispose();view=null;
            if(yard)yard.SetActive(true);yard=null;
            if(walk && walk.supply)walk.supply.gameObject.SetActive(walk.ServiceVisible);
            if(walk && walk.view)walk.view.fieldOfView=Bindings.Current.camera.VerticalFov;
            if(walk && walk.hands)walk.hands.Show(false);
            map=null;frame=null;player=null;shotQueued=false;raise=0;flashUntil=hitUntil=0;
            movement.input=new Keys();
        }
        public void ToYard()
        {
            StopVoice06();
            ClearComms06();
            atlas=null;CloseAtlasEditor();
            ClearField();CloseWorkshop();
            page=Page.Board;window=Window.None;state=null;requested=0;
            active=Array.Empty<Partner>();
        }
        public void Dispose()
        {
            ToYard();art.Dispose();
            if(fx)Object.Destroy(fx);
            DisposeCare();
            ReleaseUI();
        }

        internal void Select(int id){Choice=id;level=0;follow=0;}
        internal void Open(Window w)
        {
            HudCancelInput();
            head03=Vector2.zero;
            if(w!=window){windowOffset=Vector2.zero;HelpOffset=Vector2.zero;}
            if(window==Window.Pause && w!=Window.Pause)walk.Mix.Save();
            if(window==Window.Pack && w!=Window.Pack)
            {
                if(zone>0 && (Modern04 || stock?.hidden>0))Command("search",zone,tile:0);
                Close04();
                ReleasePortrait();
            }
            if(w!=Window.Pack)typingTitle=false;
            if(w==Window.Care)BeginCare();
            window=w;confirmDrop=false;shotQueued=false;
            if(w==Window.Pack)StartInventory();
            if(w==Window.Profile)rename=Name;
            if(w==Window.Map){fieldOrders=false;follow=0;level=0;atlasZone=Current?.id??0;}
            else if(w!=Window.Map)CloseAtlasEditor();
            if(!host.InMenu)walk.Capture(Captures);
            if(InField && w!=Window.None)Move(0,0,false,false);
            if(w==Window.Pack)walk.Mix.Handle(fx,YardMix.MaterialSound.Open);
            unfocus=true;
        }
        internal void OpenLines(int id)
        {
            if(state.manual && !InField)return;
            if(!Accepted(Current.id)){requested=Current.id;Command("accept",requested);return;}
            selectedLine=id;guide=false;
            Open(Window.Lines);
        }
        internal void Action(bool secondary)
        {
            if(player==null || player.down>0 || Busy)return;
            var p=player.prompt;
            if(!secondary && p?.verb=="search")
            {
                if(stock?.box==p.id && stock.items.Length==1 && frame.caches?.Any(b=>b.id==p.id && b.kind=="loose")==true)
                    Exchange("take",stock.items[0].id);
                else Open(Window.Pack);
            }
            else if(!secondary && !string.IsNullOrEmpty(p?.verb))Command("interact",zone,p.verb,tile:p.id);
            else if(player.nearGate>0)Command("openGate",zone,gate:player.nearGate);
            else if(player.nearLine>0 && !frame.complete)OpenLines(player.nearLine);
            else if(p?.verb!=null && p.verb.Length>0)Command("interact",zone,p.verb,tile:p.id);
            else Say("Здесь нет доступных действий.");
        }
        internal bool Busy=>player?.action?.left>0;
        internal void Move(float forward,float right,bool run,bool fire)
        {
            if(!InField || map==null)return;
            var axes=movement.input;
            if(window==Window.Pack)
            {
                run=fire=false;
                var slow=Vector2.ClampMagnitude(new Vector2(forward,right),.35f);
                forward=slow.x;right=slow.y;
            }
            run=run && player?.stance==0;
            axes.forward=forward;axes.right=right;axes.run=run;axes.fire=fire;
            axes.yaw=yaw*Mathf.Deg2Rad;axes.pitch=-tilt*Mathf.Deg2Rad;axes.zone=zone;
            var pov=walk.view;
            axes.camera=pov && zone>0;
            if(axes.camera)
            {
                axes.verticalFov=pov.fieldOfView;axes.aspect=pov.aspect;
                var angles=pov.transform.eulerAngles;
                axes.viewYaw=angles.y*Mathf.Deg2Rad;
                axes.viewPitch=-Mathf.DeltaAngle(0,angles.x)*Mathf.Deg2Rad;
            }
            axes.seq=host.motion.Record(zone,forward,right,run,axes.yaw);
            net.Send(JsonUtility.ToJson(movement));
            previewMotion?.Input(fire && !Busy && player?.down<=0,player,state.me.stats.delay,muted);
        }
        internal void Look(float angle,float pitch)
        {
            previewMotion?.Look(Mathf.DeltaAngle(yaw,angle),pitch-tilt);
            yaw=angle;tilt=pitch;
        }
        public void Update(bool paused)
        {
            UpdateRooms();
            if(Loading)return;
            if(paused)
            {
                EndMic06();
                if(!host.CampaignTesting && Time.unscaledTime>=sendAt){Move(0,0,false,false);sendAt=Time.unscaledTime+.15f;}
                return;
            }
            bool Down(KeyCode k)=>host.KeyDown(k);
            if(Input07())return;
            if(AtlasInput())return;
            if(CommsInput06())return;
            if(GroupInput05())return;
            if(window==Window.Care && Modern04 && medicine04!=0 && Down(KeyCode.Escape)){medicine04=heldMedicine04=0;return;}
            if(window==Window.Pack && StorageTyping05){if(Down(KeyCode.Escape))Escape04();return;}
            if(window==Window.Pack && detailPage==3 && typingTitle)
            {
                if(Down(KeyCode.Escape)){unfocus=true;typingTitle=false;}
                return;
            }
            if(window==Window.Pack && Down(KeyCode.Escape))
            {
                if(Modern04 && Escape04())return;
                if(carried!=0 || fragment!=0){carried=fragment=0;return;}
                if(caseWindows.Count>0){caseWindows.Remove(caseWindows.Keys.Last());return;}
                if(confirmDrop || recycle!=0){confirmDrop=false;recycle=0;return;}
                if(!InField && state.me.hubDesk>0)Command("home");else Open(Window.None);
                return;
            }
            if(!InField && state.me.hubDesk>0 && (Down(KeyCode.G) ||
                (window==Window.Pack || window==Window.None) && Down(KeyCode.Escape)))
            {
                Command("home");return;
            }
            if(Down(KeyCode.Escape))
            {
                if(window==Window.Return)Open(Window.Pause);
                else if(window!=Window.None)Open(Window.None);
                else if(!InField && Rack && preview!=null)FitPreview(null);
                else if(!InField && page!=Page.Board)Go(Page.Board);
                else Open(Window.Pause);
                return;
            }
            if(window is Window.Pack or Window.None or Window.Care or Window.Report or Window.Map)
                foreach(var key in sectionKeys)if(Down(key) && SelectSection(key))return;
            if(Down(KeyCode.F1)){Open(window==Window.Help?Window.None:Window.Help);return;}
            if(window==Window.Lines)
            {
                if(Down(KeyCode.H))guide=!guide;
                if(Down(KeyCode.Return))StartLine();
                for(int i=0;i<3;i++)if(Down(KeyCode.Alpha1+i))selectedLine=i+1;
                return;
            }
            if(window==Window.Pack)
            {
                if(Down(KeyCode.F))Open(Window.None);
                else if(Modern04)Input04();
                else if(!ItemPending && (!InField || !Busy && player?.down<=0))
                {
                    if(Bindings.Down("quickMove") && hovered!=null && carried==0 && fragment==0)
                    {
                        ChooseFind(hovered.id);
                        QuickMove(hovered,InBag(hovered.id)==null);
                    }
                    else if(Down(KeyCode.R))
                    {
                        if(carried==0 && hovered!=null && InBag(hovered.id)!=null)ChooseFind(hovered.id);
                        RotateFind();
                    }
                }
                return;
            }
            if(!InField)
            {
                if(window==Window.None)BaseInput();
                return;
            }
            if(player==null)return;
            if(player.down>0 && HasBody)
            {
                if(Captures && Down(KeyCode.E) && player.body.state!=3)Command("extract",zone);
                return;
            }

            if(!Captures)return;
            if(zone>0 && HasBody && !Busy)
            {
                if(Modern04 && Use04())return;
                if(Down(KeyCode.Alpha1))SelectHand(1);
                else if(Down(KeyCode.Alpha2))SelectHand(2);
            }
            if(Down(KeyCode.F3))showUI=!showUI;
            bool run=Bindings.Held(KeyCode.LeftShift);
            if(Down(KeyCode.C))Command("crouch",zone);
            if(Down(KeyCode.Z))Command("prone",zone);
            if(Down(KeyCode.Space))Command("jump",zone);
            if(zone>0){HudInput(Down(KeyCode.F),run);if(!Captures)return;}
            if(HudConsumesInput){shotQueued=false;Move(0,0,false,false);return;}
            if(Down(KeyCode.R))Command("reload",zone);
            if(Down(KeyCode.E) && (zone<0 || map.exits==null || map.exits.Length==0 ||
                player.exit==3 && map.outing?.freeLift==false))Command(zone<0?"return":"extract",zone);
            if(Down(KeyCode.X) && zone>0)Command("cancel",zone);
            if(Down(KeyCode.H) && zone>0)Command("heal",zone);
            if(Down(KeyCode.T) && zone>0 && HasBody)Command("drag",zone,run?"carry":"");
            if(!Captures || host.CampaignTesting && host.ui01Keys==null)return;
            float Axis(KeyCode a,KeyCode b)=>(Bindings.Held(a)?1:0)-(Bindings.Held(b)?1:0);
            Mouse03(host.CampaignTesting?Vector2.zero:Camera03.Read(),Bindings.Held("freeLook"),Aim03,
                new Vector2(Axis(KeyCode.RightArrow,KeyCode.LeftArrow)*93f,Axis(KeyCode.DownArrow,KeyCode.UpArrow)*70)*Time.deltaTime);
            shotQueued|=Bindings.Down(KeyCode.Mouse0);
            if(Time.unscaledTime<sendAt)return;
            sendAt=Mathf.Max(Time.unscaledTime,sendAt+1/30f);
            Move(Axis(KeyCode.W,KeyCode.S),Axis(KeyCode.D,KeyCode.A),run,shotQueued||Bindings.Held(KeyCode.Mouse0));
            shotQueued=false;
        }
        internal bool proofAim;
        public void Render()
        {
            if(window==Window.Pack && stock!=null)RenderPortrait();
            if(RenderWatch05())return;
            if(!InField){PreviewCamera();return;}
            if(player==null || view==null)return;
            view.Stream(player.Pos);
            var cam=walk.view;
            float dt=Mathf.Min(.08f,Time.unscaledDeltaTime);
            Perception(dt);
            handling.Advance(player.action,dt);
            bool zoom=Aim03;
            raise=Mathf.MoveTowards(raise,zoom?1:0,Time.unscaledDeltaTime*1000/Mathf.Max(90,state.me.stats.readyMs));
            float smooth=Mathf.SmoothStep(0,1,raise);
            float fov=state.me.stats.fieldOfView;
            var camera03=Bindings.Current.camera;
            cam.fieldOfView=Mathf.Lerp(camera03.VerticalFov,fov,smooth);
            float eye=player.down>0?.53f:player.stance==2?.44f:player.stance==1?1.13f:1.55f;
            fieldEye=HasBody && player.down>0?Mathf.Lerp(initialEye,.53f,fall):
                Mathf.Lerp(fieldEye,eye,1-Mathf.Exp(-(dimming>0?4.7f:player.stance==2?7:11)*dt));
            landing=Mathf.Max(0,landing-dt);
            var goal=player.Pos+Vector3.up*(fieldEye-.06f*Mathf.Sin(landing*Mathf.PI/.22f));
            fieldGait.Advance(player.Pos-lastFeet,Time.unscaledDeltaTime);
            lastFeet=player.Pos;
            bool walking=player.moving && !player.air && Captures && player.down<=0 && fieldGait.Speed>.12f;
            string gait=player.stance==2?"crawl":player.stance==1?"sneak":fieldGait.Running?"run":"walk";
            float cycles=walking?fieldGait.Cycles(gait):0;
            pace=Mathf.MoveTowards(pace,walking?1:0,dt*7f);
            float previous=stride;
            stride+=Time.unscaledDeltaTime*cycles*2*Mathf.PI;
            if((int)(previous/Mathf.PI)!=(int)(stride/Mathf.PI) && Time.unscaledTime>=stepAt && !muted && walk.Mix.Steps>0)
                walk.Mix.Footstep(fx,YardMix.Field(map,player.Pos),footIndex++,player.stance==2?.13f:player.stance==1?.26f:.41f,player.stance==2);
            stride%=2*Mathf.PI;
            float swing=pace*(1-smooth)*(1-handling.weight);
            if(Captures && player.down<=0)
            {
                goal+=host.CameraLead;
                var offset=Quaternion.Euler(0,yaw,0)*camera03.Bob(stride,swing);
                goal+=offset;
                if(host.optics03)opticsBob03=offset.magnitude;
            }
            focus=Vector3.Lerp(focus,goal,1-Mathf.Exp(-30f*Time.unscaledDeltaTime));
            var cameraRotation=Quaternion.Euler(Mathf.Lerp(tilt,-8f,Mathf.SmoothStep(0,1,fall)),yaw,fall*9.5f);
            if(previewMotion!=null)
            {
                var directionPose=previewMotion.Animate(ref yaw,ref tilt,smooth);
                cameraRotation=Quaternion.Slerp(directionPose,cameraRotation,Mathf.SmoothStep(0,1,fall));
            }
            float roll03=camera03.Roll(stride,swing);
            cameraRotation*=Quaternion.Euler(head03.y,head03.x,roll03);
            if(host.optics03)opticsRoll03=roll03;
            cam.transform.SetPositionAndRotation(focus,cameraRotation);
            if(host.optics03)host.ObserveTalk03();
            host.Camera203(frame.id,frame.time,player.ack,player.Pos,goal,cam.transform.position);
            previewMotion?.Project(cam,yaw,tilt);
            view.Animate(frame.time+Time.unscaledTime-updated);
            bool show=(player.down<=0 || handling.medic && handling.weight>.01f) && window!=Window.Map && !(look[3]=="horizon" && raise>.76f);
            reloadPose.Advance(player.down>0?0:player.reload,state.me.reloadTime,Time.unscaledTime-updated,muted,player.ammo==0);
            walk.hands.Show(show,walking?(gait=="run"?"run":"walk"):"idle",state.me.outfit?.jacket??true,reloadPose.Lean,cycles);
            bool treat=show && handling.medic && handling.weight>.12f;
            if(firstAid.gameObject.activeSelf!=treat)firstAid.gameObject.SetActive(treat);
            if(treat)
            {
                firstAid.localPosition=new Vector3(-.021f,-.153f-.22f*(1-handling.weight),.467f);
                firstAid.localRotation=Quaternion.Euler(-13,8,handling.tap*5-5);
            }
            bool stowed=handling.weight>.91f;
            if(held.gameObject.activeSelf==stowed)held.gameObject.SetActive(!stowed);
            if(!show)return;
            float bob=Mathf.Sin(stride*2)*.009f*swing;
            float kick=Mathf.Clamp01((flashUntil-Time.unscaledTime+.055f)/.115f);
            var pose=state.me.stats.model;
            Vector3 front=new Vector3(pose.side*.79f, -pose.drop*.64f+bob,pose.depth);
            bool compactView=look[0] is "shift" or "victoria";
            if(compactView)front+=new Vector3(-.035f,.048f,.017f);
            if(look[0]=="shift")front+=new Vector3(-.023f,.047f,0);
            float aimY=compactView?.326f:look[3]=="horizon"?.925f:look[3]=="mini"?.848f:look[3]!=null?.939f:.635f;
            if(look[0]=="victoria" && look[3]!=null)aimY=.024f+.44f*(look[3]=="horizon"?.925f:look[3]=="mini"?.848f:.939f);
            var aim=new Vector3(0,-aimY*pose.scale,pose.depth+(look[3]==null?.05f:-.07f));
            var pivot=Vector3.Lerp(front,aim,smooth)+new Vector3(0,0,-kick*.032f);
            var direction=Vector3.forward*Mathf.Max(pose.depth+.18f,player.aimDepth)-front;
            var ang=Quaternion.Slerp(Quaternion.LookRotation(direction),Quaternion.identity,smooth);
            held.localRotation=ang*Quaternion.Euler(-kick*3,-90,0);
            held.localPosition=pivot-held.localRotation*Vector3.right*(pose.tip*pose.scale);
            if(previewMotion==null)flash.gameObject.SetActive(Time.unscaledTime<flashUntil && raise<.7f);
            held.localPosition+=new Vector3(.017f*Mathf.Sin(stride)*swing+.096f*handling.weight,-.32f*handling.weight,0);
            previewMotion?.Pose(held,aim.z-pose.tip*pose.scale,aimY,smooth);
            reloadPose.Apply(swing,bob,walk.hands.ExtraHeight);
            arms.Hold(held,handling,true,reloading:reloadPose);
        }
    }
}

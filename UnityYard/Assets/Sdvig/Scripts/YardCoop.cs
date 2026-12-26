using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    [RequireComponent(typeof(YardWalk))]
    public sealed partial class YardCoop : MonoBehaviour
    {
        public GameObject prefab;
        const int Yard = 17, Campus=-17;
        int LocalYard => socket!=null && socket.MainGame ? Campus : Yard;
        public CampaignArt campaignArt;
        Campaign game;
        YardAtmosphere atmosphere;
        [HideInInspector] public CampaignSettlement settlementTemplate;
        bool isolatedCampaignProof;
        internal bool Indoors=>atmosphere?.Covered==true;
        internal FloorSound Surface=>game?.player==null?FloorSound.Concrete:YardMix.Field(game.map,game.player.Pos);
        internal ShiftCycle Cycle=>atmosphere?.Cycle??new ShiftCycle(0);
        bool homeWest;
        bool InGame => game!=null && game.Active;
        internal bool ShowingSite => InGame && game.InField;
        internal bool ModernHub => LocalYard==Campus && state?.manual==true;
        internal Texture2D ConveyorIcon(int mask) => Belt(mask);
        internal void Detach(){ Leave(); }
        internal void Notify(string text){ Tell(text); }
        internal void OpenGameProfile(){ Open(); }
        internal bool InMenu => menu;

#pragma warning disable 0649 // Filled by JsonUtility from the server.
        [Serializable] class Header { public string type, reason, message, replaceSession; }
        string pendingReplacement;
        [Serializable] class Person { public bool needsCharacter; public int id, zone, credits, joinedOrder; public long wallet; public string name; }
        [Serializable] class Destination { public Person me; }
        [Serializable] class State { public string[] projects; public CampaignData.EarlyProject[] works07; public CampaignData.Ticket duty; public Person me; public Person[] team; public FactoryOrder order; public long balance; public bool manual; }
        [Serializable] class Scene { public int id,seed; public string goal; public float startX, startZ, yaw, pitch; }
        [Serializable] class Player
        {
            public int id, vest, station,ack,stance,cut,helmet,packWidth;
            public float x, y, z, yaw, wave,speed;
            public string area;
            public bool moving, running, jacket, backpack, foreman, armored, pouch, air;
        }
        [Serializable] class Point
        {
            public int id, by;
            public string name, byName;
            public float x, y, z;
        }
        [Serializable] class Supplies
        {
            public int id, lamps, bolts, wire, revision, by;
            public float x, y, z;
            public bool open,emptied;
        }
        [Serializable] class Round { public int round; public Point[] points; public Supplies supply; }
        [Serializable] class Frame { public int id; public float time; public Player[] players; public Round yard; public Watchman attendant; }
#pragma warning restore 0649
        [Serializable] class Command { public string type, text; public int id, rev, line, tile; }
        [Serializable] class Movement
        {
            public string type = "input";
            public Axes input = new Axes();
        }
        [Serializable] class Axes
        {
            public int zone = Yard,seq;
            public bool run;
            public float forward, right, yaw, pitch;
        }

        YardWalk walk;
        YardSocket socket;
        readonly List<YardAvatar> crew = new List<YardAvatar>(4);
        readonly Movement controls = new Movement();
        bool menu, help, firstPerson, connected, accepted, wasInBackground, hidden, outfits, supplies;
        int opened, slot = 1, retries;
        string address = YardSocket.Local, nickname = "", rename, host, access, directory;
        string hint, error, lastWorld;
        float hintUntil, nextTry, deadline, nextInput, heading, tilt;
        State state;
        Scene site;
        Round round;
        Player self;
        YardAvatar own;

        public bool Active => Playing || menu || front;
        internal bool AtTitle => front;
        internal bool MenuChanged => opened==Time.frameCount;
        public bool Playing { get; private set; }
        bool Ready => Playing && connected;

        void Start()
        {
            ModelAudio.Load();
            walk=GetComponent<YardWalk>();
            if (walk.Reviewing) return;
            directory=Path.Combine(Application.persistentDataPath,"YardProfiles");
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-yardServer");
            isolatedCampaignProof=IsIsolatedCampaignProof(args);
            int installTest=Array.IndexOf(args,"-campaignTest");
            if(installTest>=0 && installTest+1<args.Length && args[installTest+1] is "install204" or "patch204")
            {
                if(!Application.isBatchMode || Array.IndexOf(args,"-testPort")<0){Application.Quit(1);return;}
                StartCampaignProof(args);
                ReadSlots();
                bool create=scenario=="install204";
                if(worlds.Count!=(create?0:1)){Application.Quit(1);return;}
                PlaySlot(create?new WorldSlot{title="204"}:worlds[0],create);
                return;
            }
            string remote=null;
            if(isolatedCampaignProof && Application.isBatchMode && Array.IndexOf(args,"-friend204")>=0)
            {
                remote=Environment.GetEnvironmentVariable("SDVIG_GUEST_204");
                if(!string.IsNullOrEmpty(remote) && (!ShiftAddress.Parse(remote,out _,out var key,out _) || key.Length==0))
                {
                    Application.Quit(1);
                    return;
                }
            }
            if(isolatedCampaignProof)
            {
                int world=Array.IndexOf(args,"-foundationWorld");
                if(index<0 || index+1>=args.Length || !args[index+1].StartsWith("127.0.0.1:",StringComparison.Ordinal) ||
                    !int.TryParse(args[index+1].Substring("127.0.0.1:".Length),out int port) || port is <1 or >65535 ||
                    world<0 || world+1>=args.Length || !Guid.TryParseExact(args[world+1],"N",out var id) || id==Guid.Empty)
                {
                    Debug.LogError("[Foundation] a loopback server and explicit world ID are required.");
                    Application.Quit(1);
                    return;
                }
                expectedWorld=id.ToString("N");
            }
            if (index<0 || index+1>=args.Length)
            {
                if(Application.isEditor || Array.IndexOf(args,"-yardOnly")>=0 || Array.IndexOf(args,"-yardProof")>=0)return;
                bool visit=Array.IndexOf(args,"-yardJoin")>=0;
                if(visit || Array.IndexOf(args,"-yardCoop")>=0)
                {
                    StartCampaignProof(args);
                    Open();
                    shiftPage=visit?ShiftTab.Visit:ShiftTab.Session;
                    return;
                }
                int test=Array.IndexOf(args,"-campaignTest");
                if(test<0 && Array.IndexOf(args,"-homeWest")<0 && Array.IndexOf(args,"-quickPlay")<0 ||
                    test>=0 && test+1<args.Length && (args[test+1]=="menu" || args[test+1]=="hub" || args[test+1]=="ui02" || args[test+1]=="ui02-resume" || RootSlotTest(args[test+1]) ||
                    args[test+1]=="room-host" && Array.IndexOf(args,"-startCoop")>=0))
                {
                    StartCampaignProof(args);
                    ShowTitle();
                    return;
                }
                if(!LocalCampaign(args,Array.IndexOf(args,"-homeWest")>=0))return;
            }
            else address=string.IsNullOrEmpty(remote)?args[index+1]:remote;
            if (Array.IndexOf(args,"-yardNetProof")>=0) StartProof();
            if(!StartCampaignMeasure(args))return;
            StartCampaignProof(args);
            Join();
        }

        bool LocalCampaign(string[] args,bool west,WorldSlot next=null,bool create=false)
        {
            var root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            var exe=Path.Combine(root,"Server","Sdvig.exe");
            if(!File.Exists(exe)){error="Распакуй папку игры целиком. Не найден Server/Sdvig.exe.";if(!front)Open();return false;}
            expectedWorld=next?.WorldId;
            if(next!=null && expectedWorld==null)
            {error="Не удалось проверить идентификатор сохранения.";return false;}
            int port=next!=null && next.Named?next.port:west?8828:8827;
            string folder=Path.Combine(root,"CampaignData");
            int probe=Array.IndexOf(args,"-testPort");
            int test=Array.IndexOf(args,"-campaignTest");
            string options="";
            if(probe>=0 && test>=0)
            {
                if(probe+1>=args.Length || !int.TryParse(args[probe+1],out port) || port<21000 || port>48000)return false;
                folder=Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"TestData");
                // The legacy test world starts with a different kit.
                if(test+1<args.Length && (args[test+1] is "shift-film" or "range-audio" or "model-audio") && next==null)
                    options=" --create-slot "+Guid.NewGuid().ToString("N")+" --difficulty 1";
            }
            if(next!=null && next.Named)
            {
                folder=Path.Combine(folder,"Worlds",next.id);
                options=create?" --create-slot "+next.id+" --difficulty "+next.difficulty+(next.keepGear?" --keep-gear":""):
                    " --resume-slot "+next.id;
            }
            if(next?.rules!=null && (create || editRules && titlePage==TitlePage.Create))
                options+=" --rules-file \""+Path.Combine(folder,"rules.json")+"\"";
            address="127.0.0.1:"+port;
            string save=Path.Combine(folder,west?"world-17005.json":"world.json");
            if(next?.Named!=true && !create && options.Length==0)
            {
                if(next==null && File.Exists(save))
                {
                    try
                    {
                        var rootSlot=new WorldSlot{west=west};
                        ReadSnapshot(rootSlot,save);
                        expectedWorld=rootSlot.WorldId;
                    }
                    catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                    {expectedWorld=null;}
                    if(expectedWorld==null)
                    {error="Не удалось проверить идентификатор сохранения.";if(!front)Open();return false;}
                }
                if(expectedWorld!=null)options=" --resume-slot "+expectedWorld;
            }
            var launch=new System.Diagnostics.ProcessStartInfo(exe)
            {
                UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=root,
                WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden,
                Arguments="--campaign --home-layout "+(west?"17005":"17002")+" --port "+port+" --world \""+save+"\" --stop-when-empty"+options+
                    (probe>=0 && test>=0?
                        (Array.IndexOf(args,"-verifyAdapter")>=0?" --room-self-check":" --room-loopback"):"")
            };
            try
            {
                var server=System.Diagnostics.Process.Start(launch);
                if(campaignTest && (scenario=="ui02" || scenario=="ui02-resume" || RootSlotTest(scenario)))testLocalServer=server;
                else server?.Dispose();
                return true;
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                error="Не удалось открыть сервер. Проверь доступ к папке игры.";
                if(!front)Open();
                return false;
            }
        }

        internal string ServerAddress => address;

        internal void LocalLayout(bool west)
        {
            if (address==YardSocket.Local || address==YardSocket.LocalWest)
                address=west?YardSocket.LocalWest:YardSocket.Local;
        }

        public void Open()
        {
            dispatch=false;
            menu=true;
            opened=Time.frameCount;
            walk.Capture(false);
            SelectShift(ShiftTab.Session);
        }

        void Resume()
        {
            walk.Mix.Save();
            menu=false;
            opened=Time.frameCount;
            walk.Capture(!InGame || game.Captures);
        }

        void Join()
        {
            if (!ShiftAddress.Parse(address,out host,out access,out var problem))
            {
                Open();
                shiftPage=ShiftTab.Visit;
                error=problem;
                return;
            }
            if(front)HideTitle();
            ResetRoom();
            error=lastWorld=hint=null;
            rename=nickname.Trim();
            retries=0;
            inspection=hidden=help=firstPerson=menu=false;
            wasInBackground=Application.runInBackground;
            Application.runInBackground=true;
            Playing=true;
            walk.NetworkMode(true);
            Connect();
        }

        void Connect(string replacement=null)
        {
            deadline=Time.unscaledTime+9f;
            socket=new YardSocket(host,access,directory,slot,expectedWorld,replacement);
        }

        void ClearVisitors()
        {
            connected=false;
            state=null;
            site=null;
            round=null;
            self=null;
            own=null;
            foreach (var actor in crew) actor.Release();
            crew.Clear();
            attendant?.Release();attendant=null;
            ClearHub();
        }

        void Drop()
        {
            measuredActor=0;
            motion.Clear();
            atmosphere?.Dispose();
            atmosphere=null;
            game?.Dispose();
            game=null;
            if (walk)
            {
                if (walk.hands) walk.hands.Show(false);
                walk.OnlineOrder=null;
                if (dispatch) CloseDispatch();
            }
            socket?.Dispose();
            socket=null;
            accepted=false;
            ClearVisitors();
        }

        void Leave(string reason=null)
        {
            opening=null;
            newHeroRequired=false;
            pendingReplacement=null;
            bool visitor=!string.IsNullOrEmpty(access);
            Drop();
            ResetRoom();
            error=reason;
            Playing=false;
            firstPerson=help=menu=false;
            Application.runInBackground=wasInBackground;
            walk.NetworkMode(false,capture:reason==null);
            expectedWorld=null;
            if (reason!=null)
            {
                if(usesTitle){ShowTitle(reason);if(visitor)titlePage=TitlePage.Visit;return;}
                Open();
                if(visitor)shiftPage=ShiftTab.Visit;
            }
        }

        void OnDestroy() { StopTitleMusic(); campaignMeasure?.Dispose(); dispatch=false; Drop(); ReleaseConsoleArt(); if(titleFade)Destroy(titleFade); }

        void OnApplicationFocus(bool focused)
        {
            if(!campaignTest)ApplyInputFocus(focused);
        }

        internal void UI01Focus(bool focused)
        {
            if(campaignTest && scenario=="ui01")ApplyInputFocus(focused);
        }

        void ApplyInputFocus(bool focused)
        {
            lostInput=!focused;
            if(lostInput)
            {
                profileBindings?.Cancel();
                if(InGame)game.StopInput();
                if(settings.Active){settings.LostFocus();return;}
            }
            if (!focused && Playing && !proof && !dispatch && (!InGame || game.Captures)) Open();
        }

        public void Mute(bool on)
        {
            attendant?.Mute(on);
            foreach(var worker in hosts)worker?.Mute(on);
            foreach (var actor in crew) actor.Mute(on);
            game?.Mute(on);
        }

        void Tell(string text)
        {
            hint=text;
            hintUntil=Time.unscaledTime+3f;
        }

        void Receive(string data)
        {
            var h=JsonUtility.FromJson<Header>(data);
            if(campaignTest && isolatedCampaignProof && h.type=="operation" && data.Contains("ui05-final-confirm"))
            {
                if(loseReply05)
                {
                    loseReply05=false;
                    Debug.Log("[UI05] discard published reply before game handles it");
                    Retry();
                    return;
                }
                replayAck05=true;
            }
            if(ReceiveCampaignMeasure(h.type,data))return;
            if (accepted && socket.MainGame && ReceiveRoom(h.type,data))return;
            if (accepted && socket.MainGame)
            {
                if (h.type=="state")
                {
                    var arrival=JsonUtility.FromJson<Destination>(data);
                    measuredActor=arrival.me.id;
                    RememberLocal(arrival.me);
                    if(arrival.me.needsCharacter)
                    {
                        if(!newHeroRequired){newHeroName="";walk.Capture(false);clearFocus=true;}
                        rename=null;
                    }
                    else if(newHeroRequired)walk.Capture(!menu && (!InGame || game.Captures));
                    newHeroRequired=arrival.me.needsCharacter;
                    if (arrival.me.zone!=Campus)
                    {
                        if (dispatch) CloseDispatch();
                        if (!InGame)
                        {
                            homeWest=walk.West;
                            walk.hands.Show(false);
                            walk.OnlineOrder=null;
                            ClearVisitors();
                            help=hidden=false;
                        }
                        if(retries>0)Tell("Соединение восстановлено"+(retryPlace05!=null && retryZone05!=arrival.me.zone?" · район изменился":""));
                        connected=true; retries=0;retryPlace05=null;
                        if (!string.IsNullOrEmpty(rename) && rename!=arrival.me.name) CommandToServer("rename",text:rename);
                        rename=null;
                    }
                    else if (InGame)
                    {
                        game.ToYard();
                        walk.SelectLayout(homeWest?17005:17002);
                        connected=false;
                        walk.Capture(!menu);
                    }
                    if (arrival.me.zone!=Campus)
                    {
                        game.Receive(h.type,data);
                        deadline=Time.unscaledTime+8f;
                        return;
                    }
                }
                else if (InGame)
                {
                    deadline=Time.unscaledTime+8f;
                    game.Receive(h.type,data);
                    return;
                }
            }
            switch (h.type)
            {
                case "refused":
                    if(h.reason=="busy" && socket.MainGame && Guid.TryParseExact(h.replaceSession,"N",out _))
                    {
                        socket.Dispose();
                        socket=null;
                        pendingReplacement=h.replaceSession;
                        walk.Capture(false);
                        return;
                    }
                    if (h.reason=="busy" && lastWorld!=null && retries<8)
                    {
                        Retry();
                        return;
                    }
                    Leave(h.reason=="access" || h.reason=="closed" ? "Приглашение устарело. Попроси друга скопировать новое в меню "+bindings.Hint("menu")+"." :
                          h.reason=="version" ? "Нужна та же версия игры, что и у друга." :
                          h.reason=="busy" ? "Профиль занят. Выберите другой номер." : "Все четыре места заняты.");
                    return;
                case "hello":
                    var hello=JsonUtility.FromJson<YardSocket.Welcome>(data);
                    if (lastWorld!=null && lastWorld!=hello.worldId)
                    {
                        Leave("Сервер открыл другой двор. Подключитесь заново.");
                        return;
                    }
                    if (!socket.Accept(hello)) { Leave(YardSocket.WrongWorld); return; }
                    if (socket.MainGame)
                    {
                        game=new Campaign(this,walk,socket,campaignArt,data);
                        atmosphere=new YardAtmosphere(walk);
                    }
                    outfits=hello.outfits || socket.MainGame;
                    supplies=hello.supplies || socket.MainGame;
                    controls.input.zone=LocalYard;
                    accepted=true;
                    lastWorld=hello.worldId;
                    if(socket.MainGame)JoinedRoom();
                    return;
                case "notice": Tell(h.message); return;
                case "state":
                    state=JsonUtility.FromJson<State>(data);
                    if(ModernHub){state.order=null;state.duty=null;}
                    if (!accepted || state.me.zone!=LocalYard || state.team.Length>4 ||
                        (state.order!=null && !state.order.Valid(id=>id>=0)))
                    { Leave(YardSocket.WrongWorld); return; }
                    walk.ShowServiceCase(!ModernHub);
                    if (state.order!=null && walk.OnlineOrder!=null && state.order.number!=walk.OnlineOrder.number)
                    {
                        SelectLine(Station>0?Station:1);
                        Tell("Новый заказ №"+state.order.number);
                    }
                    walk.OnlineOrder=state.order;
                    if (!string.IsNullOrEmpty(rename) && rename!=state.me.name)
                        CommandToServer("rename",text:rename);
                    rename=null;
                    return;
                case "scene":
                    site=JsonUtility.FromJson<Scene>(data);
                    if (site.id!=LocalYard || site.goal!="yard" || (site.seed!=17002 && site.seed!=17005))
                    { Leave(YardSocket.WrongWorld); return; }
                    walk.SelectLayout(site.seed);
                    heading=site.yaw*Mathf.Rad2Deg;
                    tilt=Mathf.Clamp(-site.pitch*Mathf.Rad2Deg,-22f,62f);
                    if (Mathf.Abs(tilt)<.01f) tilt=10f;
                    return;
                case "frame":
                    var snapshot=JsonUtility.FromJson<Frame>(data);
                    if (!accepted || state==null || site==null || snapshot.id!=LocalYard ||
                        snapshot.players.Length>4 || snapshot.yard?.points?.Length!=(ModernHub?0:3))
                    { Leave(YardSocket.WrongWorld); return; }
                    Sync(snapshot);
                    return;
            }
        }

        Vector3 Local(float x,float y,float z) => new Vector3(x-site.startX,y,site.startZ-z);

        void Sync(Frame frame)
        {
            deadline=Time.unscaledTime+4f;
            walk.ServerOffset=frame.time-Time.unscaledTime;
            if(!ModernHub)UpdateWatchman(frame.attendant);
            PrepareHub();
            foreach (var actor in crew) actor.Seen=false;
            own=null;
            foreach (var player in frame.players)
            {
                Vector3 where=Local(player.x,player.y,player.z);
                float angle=player.yaw*Mathf.Rad2Deg;
                YardAvatar actor=null;
                foreach (var candidate in crew) if (candidate.Id==player.id && candidate.Uniform==player.vest) actor=candidate;
                if (actor==null)
                {
                    actor=new YardAvatar(prefab,player.id,player.vest,where,angle,walk.Muted);
                    crew.Add(actor);
                }
                actor.Area=player.area;
                actor.Sync(where,angle,player.moving,player.running,player.wave>0,player.jacket,player.backpack,player.foreman,player.armored,player.pouch,player.stance,player.air);
                actor.Dress(player.cut,player.helmet,player.packWidth);
                if (player.id==state.me.id)
                {
                    if (!ModernHub && self!=null && player.jacket!=self.jacket) Tell(player.jacket?"Куртка надета":"Куртка снята");
                    if (!ModernHub && self!=null && player.backpack!=self.backpack) Tell(player.backpack?"Рюкзак надет":"Рюкзак снят");
                    if (!ModernHub && self!=null && player.foreman!=self.foreman) Tell(player.foreman?"Мастер участка":"Рабочий");
                    own=actor;
                    self=player;
                    motion.Confirm(LocalYard,player.ack,player.speed,where);
                }
            }
            for (int i=crew.Count-1;i>=0;i--)
                if (!crew[i].Seen) { crew[i].Release(); crew.RemoveAt(i); }
            if (own==null) { Leave("Нет данных вашего персонажа."); return; }
            if (!ModernHub && round!=null && round.round!=frame.yard.round) Tell("Начат обход "+frame.yard.round);
            round=frame.yard;
            if (supplies && walk.ServiceVisible)
            {
                var box=round.supply;
                if (box==null || box.id!=walk.supply.id || box.lamps<1 || box.lamps>2 || box.bolts<2 || box.bolts>4 ||
                    box.wire!=1 || Vector3.Distance(walk.supply.transform.position,Local(box.x,box.y,box.z))>.01f)
                { Leave(YardSocket.WrongWorld); return; }
                walk.supply.Sync(box.open,box.lamps,box.bolts,!connected,box.by==self.id,box.emptied);
            }
            if (!connected)
            {
                connected=true;
                if (retries!=0) Tell("Соединение восстановлено");
                retries=0;
                ProofConnected();
            }
        }

        string retryPlace05;
        int retryZone05;
        void Retry()
        {
            if(game?.state?.me is {} me)
            {
                retryZone05=me.zone;
                retryPlace05=me.zone>0?"Район "+me.zone:"База";
            }
            walk.Capture(false);
            Drop();
            room=null;
            waitingRoom=false;
            retries++;
            nextTry=Time.unscaledTime+Mathf.Min(.65f*retries,4f);
        }

        void Poll()
        {
            if (socket==null)
            {
                if (Time.unscaledTime>=nextTry) Connect();
                return;
            }
            try
            {
                while (socket!=null && socket.Read(out var msg)) Receive(msg);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { Leave("Не удалось сохранить профиль на этом компьютере."); }
            catch (Exception ex) when (ex is ArgumentException || ex is NullReferenceException)
            { Debug.LogWarning("[YardNet] Invalid packet "+ex.GetType().Name); Leave(YardSocket.WrongWorld); }
            if (socket==null) return;
            if (socket.Closed && socket.Error!=null)
                Leave(socket.Error==YardSocket.InviteRequired?
                    "Нужно полное приглашение. Меню смены открывается через "+bindings.Hint("menu")+".":socket.Error);
            else if (socket.Closed || Time.unscaledTime>deadline)
            {
                if (lastWorld==null && retries>=2 || retries>=9)
                    Leave(opening!=null && lastWorld==null?"Мир не открыт. Проверь совпадение идентификаторов JSON и SQLite и целостность сохранения.":
                        string.IsNullOrEmpty(access)?"Сервер недоступен. Проверь папку игры и запущенные версии.":
                        "Нет связи. Проверьте общую сеть и попроси друга открыть вход в меню "+bindings.Hint("menu")+".");
                else Retry();
            }
        }

        int Done()
        {
            int n=0;
            foreach (var p in round.points) if (p.by>0) n++;
            return n;
        }

        Point Nearby()
        {
            foreach (var p in round.points)
            {
                if (p.by>0 || Mathf.Abs(p.y-self.y)>.65f) continue;
                float dx=p.x-self.x, dz=p.z-self.z;
                if (dx*dx+dz*dz<=2.2f*2.2f &&
                    !Physics.Linecast(own.Position+Vector3.up*1.1f,Local(p.x,p.y+1.1f,p.z),1))
                    return p;
            }
            return null;
        }

        void CommandToServer(string type,int id=0,string text="",int? revision=null)
        {
            socket.Send(JsonUtility.ToJson(new Command { type=type,id=id,rev=revision??round?.round??0,text=text }));
        }

        void EnterBase()
        {
            if(!Ready || LocalYard!=Campus)return;
            if(Station!=0){Tell("Вернитесь к КПП, чтобы войти на базу.");return;}
            CommandToServer("base");
        }
        bool CanUnload=>LocalYard==Campus && AtCase && !walk.supply.Animating && round?.supply?.open==true && !round.supply.emptied;
        void Unload()=>CommandToServer("unload",round.supply.id,revision:round.supply.revision);
        bool AtCase => supplies && walk.ServiceVisible && own!=null && walk.supply.Near(own.Position);

        void UseCase()
        {
            if (AtCase && !walk.supply.Animating) CommandToServer("supply",round.supply.id,revision:round.supply.revision);
        }

        void ChangeWorker()
        {
            if (!supplies) { Tell("Для смены рабочего нужен сервер 0.4 или новее"); return; }
            CommandToServer("foreman",self.foreman?0:1);
        }

        internal void ToggleHud()
        {
            hidden=!hidden;
            help=false;
        }

        void Update()
        {
            if(pendingReplacement!=null)return;
            if(Active && ReadControls())
            {
                if(Playing){Poll();if(accepted && socket?.MainGame==true)UpdateRoom();}
                return;
            }
            if(isolatedCampaignProof)SampleFrames();
            campaignMeasure?.Tick(measuredActor,accepted && socket?.MainGame==true && !socket.Closed,SendCampaignProbe);
            if(front)
            {
                if(campaignTest)CampaignWatch();
                TitleInput();
                return;
            }
            if (!Active || opened==Time.frameCount) return;
            if ((!walk.AutomatedInput || ui01Keys!=null) && !dispatch && (bindings.Down("menu") || (menu || !InGame) && escape))
            {
                if (menu) Resume(); else {if(InGame)game.StopInput();Open();}
                return;
            }
            if (proof) ProofWatch();
            if (!Playing) return;
            Poll();
            if (accepted && socket?.MainGame==true) UpdateRoom();
            if (campaignTest) CampaignWatch();
            if (!Ready || newHeroRequired) return;
            if (InGame) { game.Update(menu || campaignTest && testKey==KeyCode.None && ui01Keys==null); return; }
            if (!menu && !dispatch && LocalYard==Campus && Station==0 && KeyDown(KeyCode.Y))
            {
                CommandToServer("travel",1);
                return;
            }
            if (!menu && LocalYard==Campus && KeyDown(KeyCode.G))
            {
                EnterBase();
                return;
            }
            if (!menu && !proof && (!campaignTest || testKey!=KeyCode.None || ui01Keys!=null) && (ModernHub || !DispatchInput()))
            {
                if (!ModernHub && walk.Job!=null && KeyDown(KeyCode.Q)) { inspection=!inspection; hidden=false; }
                if (KeyDown(KeyCode.F1)) { hidden=false; help=!help; }
                if (KeyDown(KeyCode.H)) ToggleHud();
                if (KeyDown(KeyCode.M)) walk.ToggleSound();
                firstPerson=true;
                if(!walk.supply.Inspecting)
                {
                    if(KeyDown(KeyCode.C))CommandToServer("crouch",LocalYard);
                    if(KeyDown(KeyCode.Z))CommandToServer("prone",LocalYard);
                    if(KeyDown(KeyCode.Space))CommandToServer("jump",LocalYard);
                }
                if (KeyDown(KeyCode.F))
                {
                    if(NearDesk>0)CommandToServer("desk",NearDesk);
                    else if(!ModernHub && NearDuty && state.duty!=null && !state.duty.paid)CommandToServer("duty",state.duty.serial);
                    else CommandToServer("wave");
                }
                if(!ModernHub)
                {
                    if (KeyDown(KeyCode.J)) ChangeClothes(true);
                    if (KeyDown(KeyCode.B)) ChangeClothes(false);
                    if (KeyDown(KeyCode.N)) ChangeWorker();
                    if (KeyDown(KeyCode.F3)) walk.ChangeArt();
                    if (KeyDown(KeyCode.T) && CanUnload)Unload();
                    if (KeyDown(KeyCode.E))
                    {
                        if (AtCase) UseCase();
                        else if (Nearby() is Point point) { inspection=true; CommandToServer("inspect",point.id); }
                    }
                    if (KeyDown(KeyCode.R) && Done()==3) CommandToServer("nextRound");
                }
                if(walk.AutomatedInput && ui01Keys==null)return;
                if(!walk.AutomatedInput && !walk.supply.Inspecting)
                {
                    bool free=bindings.Held("view");
                    var delta=bindings.Current.camera.Delta(Camera03.Read(),free,false,null);
                    delta.x+=((bindings.Held(KeyCode.RightArrow)?1:0)-(bindings.Held(KeyCode.LeftArrow)?1:0))*Time.deltaTime*93;
                    delta.y+=((bindings.Held(KeyCode.DownArrow)?1:0)-(bindings.Held(KeyCode.UpArrow)?1:0))*Time.deltaTime*70;
                    if(free)hubHead03=Camera03.Head(hubHead03+delta,tilt);
                    else {hubHead03=Vector2.zero;heading+=delta.x;tilt=Mathf.Clamp(tilt+delta.y,-82f,82f);}
                }
            }
            if (Time.unscaledTime<nextInput) return;
            nextInput=Mathf.Max(Time.unscaledTime,nextInput+1f/30f);
            var input=controls.input;
            input.forward=input.right=0;
            input.run=false;
            if (proof) DriveProof(input);
            else if (campaignTest && ui01Keys==null) CampaignMove(input);
            else if ((!walk.AutomatedInput || ui01Keys!=null) && !menu && !dispatch && !MenuChanged)
            {
                input.forward=(bindings.Held(KeyCode.W)?1:0)-(bindings.Held(KeyCode.S)?1:0);
                input.right=(bindings.Held(KeyCode.D)?1:0)-(bindings.Held(KeyCode.A)?1:0);
                input.run=self.stance==0 && (bindings.Held(KeyCode.LeftShift)||bindings.Held(KeyCode.RightShift));
            }
            input.yaw=heading*Mathf.Deg2Rad;
            input.pitch=-tilt*Mathf.Deg2Rad;
            input.seq=motion.Record(input.zone,input.forward,input.right,input.run,input.yaw);
            socket.Send(JsonUtility.ToJson(controls));
        }

        void ChangeClothes(bool coat)
        {
            if (!outfits) { Tell("Для смены одежды нужен сервер 0.3"); return; }
            if (coat) CommandToServer("jacket",self.jacket?0:1);
            else if(self.packWidth>0)Tell("Рюкзак   /   "+(self.packWidth==6?30:self.packWidth*4)+" яч.    На базе нажми "+bindings.Hint("pack"));
            else CommandToServer("bag",self.backpack?0:1);
        }

        void LateUpdate()
        {
            if(front){TitleView();return;}
            if (!Ready) return;
            if (InGame)
            {
                game.Render();
                atmosphere?.Render(game.map,!game.InField);
                return;
            }
            foreach (var actor in crew) actor.Render(Time.unscaledDeltaTime);
            attendant?.Render(Time.unscaledDeltaTime);
            foreach(var worker in hosts)worker?.Render(Time.unscaledDeltaTime);
            firstPerson=true;
            var camera03=bindings.Current.camera;
            walk.view.fieldOfView=camera03.VerticalFov;
            if(menu || dispatch || settings.Active || !bindings.Held("view"))hubHead03=Vector2.zero;
            bool walking03=!own.Airborne && (own.GloveMotion=="walk" || own.GloveMotion=="run");
            float swing03=walking03?1f:0f;
            hubStride03=(hubStride03+Time.unscaledDeltaTime*own.Cycles*2*Mathf.PI)%(2*Mathf.PI);
            var turn=Quaternion.Euler(tilt+hubHead03.y,heading+hubHead03.x,camera03.Roll(hubStride03,swing03));
            var bob03=Quaternion.Euler(0,heading,0)*camera03.Bob(hubStride03,swing03);
            walk.view.transform.SetPositionAndRotation(own.Position+Vector3.up*own.Eye+CameraLead+bob03,turn);
            bool close=walk.supply.Inspect(walk.view,AtCase && !menu && !dispatch,
                walk.AutomatedInput ? examine : bindings.Held(KeyCode.Mouse1),own.Jacket);
            own.Visible=false;
            // A second visitor standing at the same tray can otherwise cover the close-up.
            foreach (var actor in crew)
                if (actor!=own) actor.Visible=!close || (actor.Position-walk.supply.transform.position).sqrMagnitude>4f;
            walk.hands.Show(firstPerson && !close,own.GloveMotion,own.Jacket,cycles:own.Cycles);
            if(orbitProof)StudyMotion();
            atmosphere?.Render(null,false);
        }
    }
}

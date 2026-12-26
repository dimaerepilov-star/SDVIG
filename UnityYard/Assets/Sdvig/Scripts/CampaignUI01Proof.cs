using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        // Only the isolated loopback scenario injects events. Keep the normal IMGUI hit test.
        void DrawUI01Settings()
        {
            if(proofClick==null || Event.current.type!=EventType.Layout){settings.Draw();return;}
            var layout=Event.current;
            try
            {
                Event.current=proofClick;
                proofClick=null;
                Event.current.mousePosition=proofPosition;
                Debug.Log($"[UI01] {Event.current.type} screen={Event.current.mousePosition} hot={GUIUtility.hotControl}");
                bool focusSearch=Event.current.type==EventType.MouseDown && settings.Bounds.TryGetValue("search",out var field) && field.Contains(proofPosition);
                settings.Draw();
                if(focusSearch)GUI.FocusControl("search");
                Debug.Log($"[UI01] {Event.current.type} key={GUIUtility.keyboardControl} search={settings.SearchFocused} modal={settings.Modal}");
            }
            finally{Event.current=layout;}
        }

        IEnumerator UI01Click(string id)
        {
            yield return Until(()=>settings.Bounds.ContainsKey(id),"visible "+id,2);
            if(testingDone)yield break;
            var rect=settings.Bounds[id];
            CheckCampaign(rect.xMin>=0 && rect.xMax<=Screen.width && rect.yMin>=0 && rect.yMax<=Screen.height,
                $"screen {Screen.width}x{Screen.height} {id} {rect}");
            yield return PressAt(rect.center.x,rect.center.y);
        }

        IEnumerator UI01Key(params string[] keys)
        {
            ui01Keys=Array.Empty<string>();
            yield return null;
            ui01Keys=keys;
            yield return null;
            ui01Keys=Array.Empty<string>();
            yield return null;
            ui01Keys=null;
        }

        void UI01Transfer()
        {
            string root=Path.Combine(campaignFolder,"Transfer");
            var profiles=new YardControls(root);
            profiles.Create("Копия",true);
            profiles.Rename("Источник");
            var draft=profiles.Draft();
            YardControls.Bind(draft,"interact",0,"Mouse3");
            YardControls.Bind(draft,"interact",1,"Ctrl+G");
            draft.bindings.Single(x=>x.id=="interact").mode="Double";
            draft.hold=.6f;draft.dbl=.45f;draft.text=167;
            profiles.Apply(draft);
            var file=Path.Combine(root,"test.json");
            profiles.Export(file);
            profiles.Create("Получатель",false);
            var before=JsonUtility.ToJson(profiles.Current);
            var preview=profiles.Preview(file,out string diff);
            CheckCampaign(diff.Contains("Mouse 4") && JsonUtility.ToJson(profiles.Current)==before,
                "Unity JsonUtility preview cancellation");
            var invalid=Path.Combine(root,"incompatible.json");
            File.WriteAllText(invalid,"{\"schema\":999,\"category\":\"controls\"}");
            bool rejected=false;
            try{profiles.Preview(invalid,out _);}catch(InvalidDataException){rejected=true;}
            CheckCampaign(rejected && JsonUtility.ToJson(profiles.Current)==before,"incompatible import unchanged");
            profiles.Apply(preview);
            profiles=new YardControls(root);
            CheckCampaign(profiles.Current.text==100 && profiles.Current.dbl==.45f &&
                profiles.Current.bindings.Single(x=>x.id=="interact").mode=="Double" &&
                profiles.Hint("interact")=="Mouse 4 / Ctrl+G","controls-only import after reload");
            profiles.Restore();
            CheckCampaign(JsonUtility.ToJson(profiles.Current)==before,"restore exact previous profile");
            profiles.Select("Источник");
            CheckCampaign(profiles.Current.text==167 && profiles.Hint("interact")=="Mouse 4 / Ctrl+G","source unchanged");
        }

        IEnumerator UI01Type(string text)
        {
            yield return UI01Click("search");
            if(testingDone)yield break;
            foreach(char ch in text)
            {
                proofClick=new Event{type=EventType.KeyDown,character=ch,keyCode=KeyCode.None};
                for(int i=0;i<10 && proofClick!=null;i++)yield return null;
                if(proofClick!=null){CheckCampaign(false,"text event");yield break;}
            }
            CheckCampaign(settings.SearchFocused && settings.Search==text && !InMenu && !InGame,
                "focused search consumes "+settings.Search);
        }

        string HardwareUI01()=>string.Join("/",Screen.width,Screen.height,Screen.fullScreenMode,
            QualitySettings.GetQualityLevel(),QualitySettings.vSyncCount,QualitySettings.antiAliasing,Application.targetFrameRate);

        IEnumerator UI01Proof()
        {
            string hardware=HardwareUI01();
            var args=Environment.GetCommandLineArgs();
            bool original=args.Contains("-ui01-baseline"), restart=args.Contains("-ui01-restart");
            Debug.Log($"[UI01] Synthetic IMGUI and held keys, loopback {socket.World}, original={original} restart={restart}");
            CheckCampaign(walk.Mix.Silent && walk.Mix.CameraMotion==28 && walk.Mix[YardMix.Bus.Master]==37 &&
                walk.Mix[YardMix.Bus.Steps]==49 && walk.Mix[YardMix.Bus.Environment]==61 && walk.Mix[YardMix.Bus.Effects]==83,
                "legacy audio mute and camera");
            if(testingDone)yield break;
            if(!original && !restart)
            {
                OpenControls();
                float early=settings.Transition;
                settings.Tick(true);
                CheckCampaign(early==0 && !settings.Active,"Esc accepted in first frame of 125ms transition");
                yield return null;
                yield return UI01Key("F10");
                yield return Until(()=>settings.Active,"settings hotkey",2);
                if(testingDone)yield break;
                yield return UI01Type("Взаимодействие");
                if(testingDone)yield break;
                CheckCampaign(settings.Transition==1,"transition completed during input");
                yield return ShotCampaign("search");
                Debug.Log($"[UI01] {Screen.width}x{Screen.height} query={settings.Search} visible={string.Join(",",settings.Bounds.Keys)}");
                yield return UI01Click("bind:interact:0");
                if(testingDone)yield break;
                CheckCampaign(settings.Modal=="capture","primary capture");
                settings.Capture("Mouse3");
                yield return UI01Click("bind:interact:1");
                if(testingDone)yield break;
                CheckCampaign(settings.Modal=="capture","secondary capture");
                settings.Capture("Ctrl+G");
                CheckCampaign(settings.Modal==null,"no unresolved conflict");
                yield return UI01Click("clear");
                yield return UI01Type("Mouse 4");
                if(testingDone)yield break;
                yield return Until(()=>settings.Bounds.ContainsKey("bind:interact:0"),"search by button",2);
                if(testingDone)yield break;
                yield return UI01Click("apply");
                yield return ShotCampaign("controls");
                if(args.Contains("-ui01-layout"))
                {
                    UI01Transfer();
                    var resetDraft=settings.Draft;
                    YardControls.Bind(resetDraft,"reload",0,"F");
                    yield return UI01Click("reset:interact");
                    CheckCampaign(settings.Modal=="conflict","reset conflict requires choice");
                    yield return UI01Click("dismiss");
                    CheckCampaign(resetDraft.bindings.Single(x=>x.id=="reload").primary=="F","cancel reset keeps reload");
                    yield return UI01Click("reset:interact");
                    yield return UI01Click("confirm");
                    CheckCampaign(resetDraft.bindings.Single(x=>x.id=="reload").primary=="","confirmed replacement");
                    yield return UI01Click("cancel");
                    if(testingDone)yield break;
                    yield return UI01Click("bind:interact:0");
                    settings.Tick(true);
                    CheckCampaign(settings.Active && settings.Modal==null && !InMenu,"Esc consumes capture only");
                    yield return UI01Click("bind:interact:0");
                    UI01Focus(false);UI01Focus(true);
                    CheckCampaign(settings.Active && settings.Modal==null && !InMenu,"focus loss cancels capture");
                    yield return UI01Click("favorite:interact");
                    CheckCampaign(settings.Draft.favorites.Contains("interact"),"favorite");
                    yield return UI01Click("bind:interact:1");
                    settings.Capture("Mouse3");
                    CheckCampaign(settings.Modal=="conflict","same command duplicate");
                    yield return UI01Click("dismiss");
                    CheckCampaign(settings.Draft.bindings.Single(x=>x.id=="interact").secondary=="Ctrl+G","conflict cancelled");
                    yield return UI01Click("bind:interact:1");
                    settings.Capture("R");
                    yield return UI01Click("confirm");
                    var changed=settings.Draft.bindings;
                    CheckCampaign(changed.Single(x=>x.id=="reload").primary=="" &&
                        changed.Single(x=>x.id=="rotate").primary=="" && changed.Single(x=>x.id=="rotate").secondary=="Mouse1",
                        "field and pack conflicts resolved, distinct slot preserved");
                    yield return UI01Click("cancel");
                    if(testingDone)yield break;
                    foreach(int edge in new[]{0,1,2})
                    {
                        var p=settings.Draft;
                        p.ui=new[]{75,100,150}[edge];p.text=new[]{80,100,200}[edge];
                        p.cursor=new[]{75,100,200}[edge];p.hints=new[]{75,100,175}[edge];
                        p.central=edge!=0;p.effects=edge==1;p.density=edge;
                        p.transparency=edge!=0;p.blur=p.noise=edge==1;
                        CheckCampaign(p.effects || settings.Transition==1,"no transition wait "+edge);
                        settings.Search="длительность удержания";
                        yield return null;
                        yield return ShotCampaign("scale-"+edge);
                        yield return UI01Click("favorite:hold");
                        yield return UI01Click("apply");
                        CheckCampaign(bindings.Current.text==p.text && bindings.Current.ui==p.ui &&
                            bindings.Current.density==edge && bindings.Current.effects==p.effects,"apply edge "+edge);
                        yield return UI01Click("hold:plus");
                        yield return UI01Click("cancel");
                        if(testingDone)yield break;
                        CheckCampaign(settings.Draft.ui==bindings.Current.ui && settings.Draft.text==bindings.Current.text,"cancel scale "+edge);
                    }
                }
                yield return UI01Click("close");
                CheckCampaign(hardware==HardwareUI01(),"hardware unchanged "+hardware);
                if(testingDone)yield break;
                CheckCampaign(!settings.Active,"closed settings");
            }
            var b=bindings.Current.bindings.Single(x=>x.id=="interact");
            CheckCampaign(original?b.primary=="F":b.primary=="Mouse3" && b.secondary=="Ctrl+G",
                "active interaction "+bindings.Hint("interact"));
            if(testingDone)yield break;
            if(args.Contains("-ui01-layout")){FinishCampaign();yield break;}
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.state?.me?.zone==0,"hub",25);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.J);
            yield return Until(()=>game.page==Campaign.Page.Garage,"garage");
            if(testingDone)yield break;
            var road=game.state.routes.Single(r=>r.id==3);
            long wallet=game.state.me.wallet;
            game.Command("travel",road.id);
            yield return Until(()=>!game.Loading && game.map?.settlement!=null && game.SettlementView &&
                game.player!=null && game.state.me.wallet==wallet-road.price,"paid Settlement raid",35);
            if(testingDone)yield break;
            var entry=game.map.settlement.points.Single(p=>p.id=="entry");
            var flat=game.map.settlement.points.Single(p=>p.id=="flat");
            var box=game.frame.caches.Single(c=>c.kind=="cabinet" && Math.Abs(c.x-flat.x)<1 && Math.Abs(c.z-flat.z)<1);
            Vector2 At(float x,float z)=>new Vector2(x,z);
            yield return FollowTrail(new Trail{points=new[]{At(125,game.player.z),At(125,248.8f),At(119,248.8f),
                At(119,188),At(125,185),At(125,128),At(122,128),At(entry.x+3,entry.z+3),At(entry.x,entry.z+3)}});
            if(testingDone)yield break;
            Debug.Log($"[UI01] doorway nearGate={game.player.nearGate} prompt={game.player.prompt?.verb}; no door opening asserted");
            yield return ShotCampaign("doorway");
            yield return FollowTrail(new Trail{points=new[]{At(box.x-.8f,box.z+1)}});
            yield return Until(()=>game.player.prompt?.verb=="search" && game.player.prompt.id==box.id &&
                game.stock?.box==box.id && game.stock.hidden>0,"server offers unsearched cabinet",12);
            if(testingDone)yield break;
            Debug.Log($"[UI01] box={box.id} hidden={game.stock.hidden} action={bindings.Hint("interact")}");
            yield return ShotCampaign("prompt");
            CheckCampaign(game.interactionPrompt?.Contains(bindings.Hint("interact"))==true,"rendered "+game.interactionPrompt);
            yield return UI01Key("F");
            if(!original)
            {
                CheckCampaign(game.window==Campaign.Window.None && game.stock.hidden>0,"removed F ignored");
                if(restart)yield return UI01Key("LeftControl","G");
                else yield return UI01Key("Mouse3");
            }
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock?.box==box.id &&
                game.stock.hidden==0 && game.stock.items.Length>0,"server revealed cabinet contents",18);
            if(testingDone)yield break;
            Debug.Log($"[UI01] box={box.id} hidden={game.stock.hidden} items={string.Join(",",game.stock.items.Select(i=>i.id))}");
            yield return ShotCampaign("inventory");
            CheckCampaign(game.inventoryPrompt?.Contains(bindings.Hint("interact"))==true,"inventory "+game.inventoryPrompt);
            yield return UI01Key("Tab");
            yield return Until(()=>game.window==Campaign.Window.None,"close inventory");
            if(!original)
            {
                if(restart)yield return UI01Key("Mouse3");
                else yield return UI01Key("LeftControl","G");
                yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.box==box.id,"other binding reopens searchable cabinet");
                yield return UI01Key("Tab");
            }
            yield return UI01Key("F1");
            yield return Until(()=>game.window==Campaign.Window.Help,"help");
            yield return ShotCampaign("help");
            CheckCampaign(game.helpPrompt?.Contains(bindings.Hint("interact"))==true,"help "+game.helpPrompt);
            yield return UI01Key("F1");
            CheckCampaign(game.window==Campaign.Window.None,"repeat closes help");
            var saved=bindings.Draft();
            var probe=bindings.Draft();
            YardControls.Bind(probe,"interact",0,"Mouse5");
            YardControls.Bind(probe,"extract",0,"Alt+Mouse5");
            YardControls.Bind(probe,"heal",0,"Ctrl+Mouse5");
            probe.hold=.88f;
            YardControls.Reset(probe,"interact");
            bindings.Apply(probe);
            CheckCampaign(bindings.Hint("interact")=="F" && bindings.Hint("extract")=="Alt+Mouse 6" &&
                bindings.Hint("heal")=="Ctrl+Mouse 6","reset one action and keep neighbours");
            YardControls.Reset(probe,category:probe.bindings.Single(x=>x.id=="extract").category);
            bindings.Apply(probe);
            CheckCampaign(bindings.Hint("extract")=="E" && bindings.Hint("heal")=="Ctrl+Mouse 6" &&
                bindings.Current.hold==.88f,"reset one category and keep others");
            YardControls.Reset(probe);
            bindings.Apply(probe);
            CheckCampaign(bindings.Hint("heal")=="H" && bindings.Current.hold==.35f,"reset all controls");
            bindings.Apply(saved);
            int reload=game.ReloadCommands;
            yield return UI01Key("R");
            CheckCampaign(game.ReloadCommands==reload+1,"field R sends reload");
            ui01Keys=new[]{"W"};yield return null;
            CheckCampaign(bindings.Held("forward"),"held movement");
            UI01Focus(false);yield return null;
            UI01Focus(true);yield return null;
            CheckCampaign(InMenu && !bindings.Held("forward"),"focus clears held movement");
            Resume();yield return null;
            CheckCampaign(!bindings.Held("forward"),"held input stays blocked on return");
            ui01Keys=Array.Empty<string>();yield return null;ui01Keys=null;
            yield return UI01Key("M");
            CheckCampaign(game.window==Campaign.Window.Map,"direct map");
            yield return UI01Key("K");
            CheckCampaign(game.window==Campaign.Window.Map && game.BindingContext=="orders","direct orders");
            yield return UI01Key("K");
            CheckCampaign(game.window==Campaign.Window.None,"repeat closes orders");
            yield return UI01Key("P");
            CheckCampaign(game.message.Contains("компьютером базы") && game.window==Campaign.Window.None,"skills access reason");
            yield return UI01Key("Escape");
            CheckCampaign(game.window==Campaign.Window.Pause,"pause");
            yield return UI01Key("F10");
            CheckCampaign(settings.Active && game.window==Campaign.Window.Pause,"nested settings");
            settings.Tick(true);
            yield return null;yield return null;
            CheckCampaign(!settings.Active && game.window==Campaign.Window.Pause,"only top layer closed");
            yield return UI01Key("Escape");
            CheckCampaign(game.window==Campaign.Window.None,"escape releases world");
            yield return UI01Key("Tab");
            CheckCampaign(game.window==Campaign.Window.Pack,"direct inventory");
            // Only the rotation probe substitutes a local inventory view. No fabricated item is sent to the server.
            var stock=game.stock;
            var bag=stock.bag;
            var item=bag.FirstOrDefault(x=>game.CanRotate(x.id));
            bool fixture=item==null;
            if(fixture)
            {
                item=new CampaignData.Find{id=900001,key="wire",qty=1,col=0,row=0};
                stock.bag=new[]{item};
            }
            proofPosition=game.CellCenter(item.col,item.row);
            proofClick=new Event{type=EventType.MouseDown,button=0,clickCount=1};
            yield return Until(()=>proofClick==null && game.CarriedId==item.id,"drag start fixture="+fixture,3);
            if(testingDone)yield break;
            bool turned=game.CarriedTurned;
            yield return UI01Key("R");
            CheckCampaign(game.CarriedTurned!=turned && game.ReloadCommands==reload+1,"pack R rotates only");
            yield return UI01Key("Escape");
            CheckCampaign(game.CarriedId==0 && game.window==Campaign.Window.Pack,"Escape ends drag only");
            if(fixture)stock.bag=bag;
            yield return UI01Key("I");
            CheckCampaign(game.window==Campaign.Window.Care,"inventory to health");
            yield return UI01Key("Escape");
            CheckCampaign(game.window==Campaign.Window.None,"escape from health");

            foreach(int edge in new[]{75,150})
            {
                var layout=bindings.Draft();
                layout.ui=edge;layout.text=edge==75?80:200;layout.central=true;
                YardControls.Bind(layout,"interact",1,"Ctrl+Alt+Shift+PageDown");
                bindings.Apply(layout);
                yield return UI01Key("F1");
                yield return ShotCampaign("help-"+edge);
                CheckCampaign(!game.HelpOverflow && game.HelpFontSize>0 && game.HelpViewportHeight>0,
                    $"help scale={edge} font={game.HelpFontSize} content={game.HelpContentHeight} viewport={game.HelpViewportHeight}");
                game.HelpOffset=new Vector2(0,game.HelpContentHeight);
                yield return ShotCampaign("help-bottom-"+edge);
                yield return UI01Key("F1");
                yield return UI01Key("P");
                yield return UI01Key("Tab");
                yield return ShotCampaign("pack-"+edge);
                var view=game.PackViewport;
                var hint=game.PackHintRect;
                var feedback=game.PackMessageRect;
                bool Inside(Rect r)=>r.xMin>=view.xMin-.5f && r.xMax<=view.xMax+.5f &&
                    r.yMin>=view.yMin-.5f && r.yMax<=view.yMax+.5f;
                CheckCampaign(game.PackIconOverflow==0 && game.PackIcons.Count>0 && game.PackIcons.All(Inside) &&
                    view.xMin>=game.WorkspaceRect.xMin-.5f && view.xMax<=game.WorkspaceRect.xMax+.5f,
                    $"clipped icons={game.PackIcons.Count} viewport={view} workspace={game.WorkspaceRect}");
                if(edge==150)
                {
                    CheckCampaign(feedback.width>0 && hint.width>0 && !feedback.Overlaps(hint),
                        $"simultaneous notice={feedback} hint={hint}");
                    if(testingDone)yield break;
                    var liveStock=game.stock;
                    var realBag=liveStock.bag;
                    var rotated=new CampaignData.Find{id=900002,key="wire",qty=1,col=2,row=1,turned=true};
                    liveStock.bag=new[]{rotated};
                    yield return null;
                    yield return null;
                    CheckCampaign(!game.PackItems.ContainsKey(rotated.id),"offscreen fixture excluded");
                    proofPosition=game.CellCenter(rotated.col,rotated.row);
                    proofClick=new Event{type=EventType.MouseDown,button=0,clickCount=1};
                    yield return Until(()=>proofClick==null,"offscreen MouseDown consumed",2);
                    CheckCampaign(game.CarriedId==0 && game.window==Campaign.Window.Pack,"offscreen cell cannot start drag");
                    if(testingDone)yield break;
                    game.PackScroll=new Vector2(510,180);
                    yield return ShotCampaign("pack-rotated-scroll");
                    CheckCampaign(game.PackScroll.x>0 && game.PackScroll.y>0 && game.PackIconOverflow==0 &&
                        game.PackIcons.All(Inside) && game.PackItems.ContainsKey(rotated.id),
                        $"rotated fixture visible after scroll {game.PackScroll}");
                    if(testingDone)yield break;
                    var cell=game.PackItems[rotated.id];
                    CheckCampaign(Inside(cell) && game.PackHit(cell.center)==rotated.id &&
                        game.PackHit(new Vector2(view.xMax+2,cell.center.y))==0,"visible hit and excluded gutter "+cell);
                    proofPosition=game.PackPoint(cell.center);
                    proofClick=new Event{type=EventType.MouseDown,button=0,clickCount=1};
                    yield return Until(()=>proofClick==null && game.CarriedId==rotated.id,"synthetic cell input selects scrolled rotated fixture",3);
                    if(testingDone)yield break;
                    yield return UI01Key("Escape");
                    liveStock.bag=realBag;
                    game.PackScroll=Vector2.zero;
                }
                CheckCampaign(game.SectionRects.All(r=>r.xMin>=-1 && r.yMin>=-1 && r.xMax<=Screen.width+1 &&
                    r.yMax<=Screen.height+1 && r.width>0),"visible sections "+edge);
                yield return UI01Key("Tab");
            }
            bindings.Apply(saved);
            CheckCampaign(hardware==HardwareUI01(),"hardware restored "+hardware);
            if(!testingDone)FinishCampaign();
        }
    }
}

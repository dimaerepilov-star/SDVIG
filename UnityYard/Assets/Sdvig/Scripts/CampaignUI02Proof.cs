using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        static bool RootSlotTest(string value)=>value is "ui02-root-ok" or "ui02-root-mismatch" or "ui02-root-busy";
        IEnumerator RootSlotProof()
        {
            yield return Until(()=>front,"UI02 root title");
            bool ok=scenario=="ui02-root-ok",busy=scenario=="ui02-root-busy";
            CheckCampaign(worlds.Count==2 && worlds.All(w=>!w.Named && w.WorldId!=null && w.problem==null) &&
                worlds[0].WorldId!=worlds[1].WorldId,"UI02 two original root snapshots");
            if(testingDone)yield break;
            string Digest(string file)
            {
                using var sha=System.Security.Cryptography.SHA256.Create();
                using var stream=File.OpenRead(file);
                return Convert.ToBase64String(sha.ComputeHash(stream));
            }
            var ordered=worlds.Select(w=>w.west).ToArray();
            foreach(bool west in ordered)
            {
                var item=worlds.Single(w=>w.west==west);
                string id=item.WorldId,save=Path.Combine(CampaignRoot,item.FileName);
                string json=Digest(save),db=Digest(save+".sqlite");
                int actor=0;
                for(int visit=0;visit<(ok?2:1);visit++)
                {
                    bool useContinue=worlds[0].WorldId==id;
                    if(useContinue)yield return PressAt(125,260);
                    else
                    {
                        yield return PressAt(125,375);
                        yield return PressAt(125,106+68+82+32);
                        CheckCampaign(selection?.WorldId==id,"UI02 root selected by card "+item.Key);
                        if(testingDone)yield break;
                        yield return PressAt(980,610);
                    }
                    if(ok)
                    {
                        yield return Until(()=>Ready && self!=null,"UI02 root admitted "+item.Key,30);
                        if(testingDone)yield break;
                        if(visit==0)actor=self.id;
                        CheckCampaign(Guid.Parse(socket.World).ToString("N")==id && expectedWorld==id && slot==1 &&
                            self.id==actor && socket.Seed==(west?17005:17002),"UI02 root identity, seed and same actor "+item.Key+" visit="+visit);
                        if(testingDone)yield break;
                        Open();yield return PressAt(130,507);
                        yield return Until(()=>front,"UI02 root exit");
                        yield return AwaitSlotShutdown();
                        if(testingDone)yield break;
                        ReadSlots();
                        var saved=worlds[0];
                        CheckCampaign(!saved.Named && saved.WorldId==id && saved.west==west && saved.profile==1 &&
                            saved.hero?.id==actor && saved.difficulty==1 && saved.keepGear && saved.rules==null,
                            "UI02 root retains legacy difficulty and hero "+item.Key);
                    }
                    else
                    {
                        yield return Until(()=>front && !Playing && !string.IsNullOrEmpty(error),"UI02 root refused "+item.Key,30);
                        if(testingDone)yield break;
                        CheckCampaign(busy?error.Contains("другим миром"):error.Contains("идентификатор"),
                            "UI02 root actionable refusal "+item.Key+" "+error);
                        using var child=testLocalServer;
                        testLocalServer=null;
                        yield return Until(()=>child!=null && child.HasExited,"UI02 root mismatched server stopped",20);
                        if(testingDone)yield break;
                        CheckCampaign(child.ExitCode!=0 && Digest(save)==json && Digest(save+".sqlite")==db &&
                            !File.Exists(VisitPath(item)) && !Directory.EnumerateFiles(directory,"*.txt").Any() && worlds.All(w=>w.visited==default),
                            "UI02 root JSON and SQLite unchanged, no visit or profile "+item.Key);
                        yield return ShotCampaign("ui02-root-refusal-"+item.Key);
                    }
                    if(testingDone)yield break;
                }
            }
            CheckCampaign(!Directory.Exists(Path.Combine(CampaignRoot,"Worlds")),"UI02 root saves remain at original paths");
            FinishCampaign();
        }

        System.Diagnostics.Process testLocalServer;
        IEnumerator AwaitSlotShutdown()
        {
            // The isolated tests intentionally share one port. Wait for this exact
            // child to finish its save and release the listener before reusing it.
            using var server=testLocalServer;
            testLocalServer=null;
            yield return Until(()=>server!=null && server.HasExited,"UI02 local server released test port",25);
            if(!testingDone)CheckCampaign(server.ExitCode==0,"UI02 local server exited cleanly");
        }

        IEnumerator UI02Proof()
        {
            yield return Until(()=>front,"UI02 title");
            if(testingDone)yield break;
            bool resume=scenario=="ui02-resume";
            Debug.Log($"[UI02] viewport={Screen.width}x{Screen.height} worlds={worlds.Count} resume={resume}");
            if(resume)
            {
                CheckCampaign(worlds.Count==2 && menuFocus==0 && worlds[0].title=="Смена 1" && worlds[0].profile==2,"UI02 last selected world after restart");
                if(testingDone)yield break;
                var first=worlds[0];
                yield return ShotCampaign("ui02-restart");
                yield return UI01Key("Return");
                yield return Until(()=>Ready && self!=null,"UI02 continue",30);
                CheckCampaign(socket!=null && Guid.Parse(socket.World).ToString("N")==first.id && self?.id==first.hero?.id && slot==2,
                    "UI02 world profile and hero after restart");
                if(testingDone)yield break;
                yield return Shortcut(KeyCode.G);
                yield return Until(()=>InGame && game.state?.routes?.Length>0,"UI02 base before district transfer",20);
                if(testingDone)yield break;
                game.Command("travel",1);
                yield return Until(()=>game.Loading,"UI02 forced loading started",20);
                if(testingDone)yield break;
                yield return new WaitForEndOfFrame();
                var capture=ScreenCapture.CaptureScreenshotAsTexture();
                if(capture)
                {
                    File.WriteAllBytes(Path.Combine(campaignFolder,"ui02-forced.png"),capture.EncodeToPNG());
                    Destroy(capture);
                    Debug.Log("[Campaign] shot ui02-forced");
                }
                yield return Until(()=>game.map?.region==1 && !game.Loading && game.player!=null,"UI02 forced loading complete",35);
                FinishCampaign();yield break;
            }
            CheckCampaign(worlds.Count==0 && menuFocus==1 && !Playing,"UI02 no saves, new game focus");
            if(testingDone)yield break;
            yield return ShotCampaign("ui02-empty");
            for(int level=0;level<3;level++)
            {
                string legacyId=Guid.NewGuid().ToString("N");
                var legacy=new WorldSlot{id=legacyId,difficulty=level};
                string json=Path.Combine(campaignFolder,"legacy-"+level+".json");
                File.WriteAllText(json,"{\"worldId\":\""+legacyId+"\",\"version\":19,\"shiftTicks\":300,\"rules\":{\"difficulty\":"+level+",\"keepGear\":true}}");
                ReadSnapshot(legacy,json);
                CheckCampaign(legacy.problem==null && legacy.rules==null && legacy.difficulty==level && legacy.keepGear &&
                    legacy.hero==null && legacy.snapshot.ClockMinutes==10,"UI02 legacy preview without mode or metadata "+level);
                var mismatch=new WorldSlot{id=Guid.NewGuid().ToString("N")};
                ReadSnapshot(mismatch,json);
                CheckCampaign(mismatch.problem!=null && mismatch.snapshot==null,"UI02 mismatched world preview refused "+level);
            }
            if(testingDone)yield break;
            yield return UI01Key("DownArrow");
            CheckCampaign(menuFocus==3,"UI02 keyboard skips unavailable load");
            yield return UI01Key("UpArrow");
            CheckCampaign(menuFocus==1,"UI02 keyboard returns to new game");
            var mix=walk.Mix;
            int music=mix[YardMix.Bus.Music],ambient=mix[YardMix.Bus.Environment];
            mix.Set(YardMix.Bus.Music,0);
            mix.Set(YardMix.Bus.Environment,100);
            yield return Until(()=>titleMusic.volume==0 && atmosphere.EnvironmentVolume>0,"UI02 ambient independent of music (source levels)");
            mix.Set(YardMix.Bus.Music,100);
            mix.Set(YardMix.Bus.Environment,0);
            yield return Until(()=>titleMusic.volume>0 && atmosphere.EnvironmentVolume==0,"UI02 music independent of ambient (source levels)");
            mix.Set(YardMix.Bus.Music,music);mix.Set(YardMix.Bus.Environment,ambient);
            yield return PressAt(120,490);
            CheckCampaign(settings.Active,"UI02 settings from title");
            if(testingDone)yield break;
            yield return ShotCampaign("ui02-settings");
            settings.Tick(true);
            yield return null;yield return null;
            CheckCampaign(!settings.Active && front,"UI02 close settings");
            Debug.Log(CampaignSettings.DisplayProof(directory));
            yield return CampaignSettings.DisplayTimerProof(directory);
            yield return PressAt(120,430);
            RememberEndpoint("127.0.0.1:22222");
            ChooseHistory();VisitShift();
            CheckCampaign(!Playing && error!=null && error.Contains("истории") && worlds.Count==0,"UI02 endpoint history neither admits nor enables Continue");
            guestInvite="";
            yield return Shortcut(KeyCode.Escape);
            yield return PressAt(120,316);
            CheckCampaign(titlePage==TitlePage.Create && draft.rules.mode==1,"UI02 survival default");
            yield return PressAt(275,614);
            CheckCampaign(titlePage==TitlePage.Character,"UI02 character before creation");
            yield return Shortcut(KeyCode.Escape);
            yield return Shortcut(KeyCode.Escape);
            CheckCampaign(front && titlePage==TitlePage.Home && worlds.Count==0 && !Directory.Exists(Path.Combine(CampaignRoot,"Worlds")),"UI02 cancel leaves no slot");
            var original=bindings.Draft();
            var changed=bindings.Draft();
            changed.bindings.Single(b=>b.id=="start").primary="F8";
            bindings.Apply(changed);
            yield return UI01Key("F8");
            CheckCampaign(titlePage==TitlePage.Create,"UI02 remapped confirm");
            bindings.Apply(original);
            if(testingDone)yield break;
            string firstId=null;
            for(int i=0;i<2;i++)
            {
                if(i==1)yield return PressAt(120,316);
                for(int m=0;m<5;m++)
                {
                    yield return PressAt(m<3?90+194*m:130+290*(m-3),106+(m<3?181:232));
                    CheckCampaign(draft.rules.mode==m && draft.rules.keepGear==(m==0) && draft.rules.hunger==(m==0?80:m==2 || m==3?120:100) &&
                        draft.rules.food==(m==0?120:m==2?80:m==3?60:100),"UI02 mode "+m);
                    if(i==0)yield return ShotCampaign("ui02-mode-"+m);
                }
                if(i==0)yield return PressAt(95,289);
                else
                {
                    yield return PressAt(506,216);
                    yield return PressAt(785,128);
                    yield return PressAt(1071,201);
                    CheckCampaign(draft.rules.hunger==105 && draft.rules.thirst==100 && draft.west,"UI02 custom independent parameter");
                }
                yield return PressAt(275,614);
                string expectedName=i==0?"Янтарь":"Север";
                nickname=expectedName;
                yield return PressAt(390,306);
                CheckCampaign(slot==2,"UI02 profile 2");
                yield return ShotCampaign("ui02-character-"+i);
                yield return PressAt(275,614);
                CheckCampaign(Playing && !front,"UI02 starts local campaign");
                if(testingDone)yield break;
                yield return ShotCampaign("ui02-entry-"+i);
                yield return Until(()=>Ready && self!=null && state?.me?.name==expectedName,"UI02 hero name confirmed",30);
                if(testingDone)yield break;
                string id=Guid.Parse(socket.World).ToString("N");
                if(i==0)firstId=id;
                CheckCampaign(id==draft.id && (i==0 || id!=firstId),"UI02 distinct server identity");
                yield return new WaitForSecondsRealtime(1.2f);
                Open();
                yield return PressAt(130,507);
                yield return Until(()=>front,"UI02 return to title");
                if(i==1)
                {
                    yield return PressAt(120,374);
                    yield return PressAt(700,608);
                    CheckCampaign(editRules && titlePage==TitlePage.Create,"UI02 owner rule editor");
                    yield return PressAt(1071,227);
                    yield return PressAt(275,614);
                    CheckCampaign(!Playing && nickname==expectedName && slot==2 && error?.Contains("ещё открыт")==true,"UI02 live world cannot silently ignore edits");
                    yield return Shortcut(KeyCode.Escape);
                    CheckCampaign(titlePage==TitlePage.Load && !editRules && selection.rules.thirst==100 && selection.id==id,
                        "UI02 cancel rule editor preserves selected world and rules");
                    yield return Shortcut(KeyCode.Escape);
                }
                yield return AwaitSlotShutdown();
                if(testingDone)yield break;
                ReadSlots();SetTitleScene();
                if(worlds.Count>0)
                {
                    var current=worlds[0];
                    Debug.Log($"[UI02] expected={i+1} count={worlds.Count} sameWorld={current.id==id} sameName={current.hero?.name==expectedName} hero={current.hero?.id} mode={current.rules?.mode} profile={current.profile} reason={current.problem}");
                }
                CheckCampaign(worlds.Count==i+1 && worlds[0].id==id && worlds[0].hero?.name==expectedName &&
                    worlds[0].rules?.mode==(i==0?0:4),"UI02 saved name, rules and world "+i);
                if(testingDone)yield break;
                string folder=Path.Combine(CampaignRoot,"Worlds",id);
                var recovered=RecoverSlot(folder,id);
                CheckCampaign(recovered!=null && recovered.profile==2 && recovered.west==(i==1) && recovered.problem==null,
                    "UI02 recover profile by world identity without slot metadata");
                if(testingDone)yield break;
                ReadSnapshot(recovered,Path.Combine(folder,recovered.FileName));
                CheckCampaign(recovered.hero?.name==expectedName && recovered.rules?.mode==worlds[0].rules.mode,"UI02 recovered snapshot matches saved hero and rules");
                long ticks=worlds[0].snapshot.shiftTicks;
                CheckCampaign(menuFocus==0,"UI02 Continue focused after changing world "+i);
                yield return ShotCampaign("ui02-saved-"+i);
                proofHover=new Vector2(700,300);
                yield return UI01Key("DownArrow");
                CheckCampaign(menuFocus==1 && !continueCardVisible && !Playing,"UI02 keyboard moves focus without activation");
                proofHover=new Vector2(125,260);
                yield return ShotCampaign("ui02-hover-"+i);
                CheckCampaign(menuFocus==1 && continueCardVisible && !Playing,"UI02 pointer hover reveals Continue without stealing focus");
                proofHover=null;
                yield return UI01Key("UpArrow");
                CheckCampaign(menuFocus==0 && continueCardVisible,"UI02 keyboard restores Continue card");
                var projected=walk.view.WorldToViewportPoint(walk.worker.transform.position+Vector3.up*1.35f);
                CheckCampaign(walk.worker.Visible && projected.z>0 && projected.x>.55f && projected.x<.97f &&
                    projected.y>.5f && projected.y<.98f,"UI02 hero clear of navigation "+i+" "+projected);
                yield return new WaitForSecondsRealtime(1);
                ReadSlots();
                CheckCampaign(worlds[0].snapshot.shiftTicks==ticks && !Playing,"UI02 empty world clock unchanged "+ticks);
                Debug.Log($"[UI02] slot={i} mode={worlds[0].rules.mode} ticks={ticks} profile={worlds[0].profile} hero={worlds[0].hero.id} base={worlds[0].snapshot.baseLevel}");
            }
            // A failed local launch can leave a newly published world, but no accepted player.
            string failed=Path.Combine(CampaignRoot,"Worlds",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(failed);
            File.WriteAllText(Path.Combine(failed,"slot.pending.json"),"{}");
            File.Copy(Path.Combine(CampaignRoot,"Worlds",worlds[0].id,worlds[0].FileName),Path.Combine(failed,"world.json"));
            var last=worlds[0].id;
            ReadSlots();
            CheckCampaign(worlds.Count==2 && worlds[0].id==last,"UI02 simulated rejected creation not in Continue or load list");
            yield return PressAt(120,374);
            yield return ShotCampaign("ui02-load-second");
            yield return PressAt(700,608);
            yield return PressAt(1071,227);
            CheckCampaign(draft.rules.thirst==105 && selection.rules.thirst==100,"UI02 draft rules isolated before confirmation");
            yield return PressAt(275,614);
            yield return Until(()=>Ready && self!=null && state?.me?.name=="Север","UI02 owner applies rules to second slot",30);
            if(testingDone)yield break;
            Open();yield return PressAt(130,507);
            yield return Until(()=>front,"UI02 owner returns after rule change");
            yield return AwaitSlotShutdown();
            if(testingDone)yield break;
            ReadSlots();
            CheckCampaign(worlds[0].rules?.thirst==105 && worlds[0].rules?.hunger==105 && worlds[1].rules?.thirst==80,"UI02 independent rules persisted");
            yield return PressAt(120,374);
            yield return UI01Key("DownArrow");
            CheckCampaign(selection?.id==firstId && !Playing && worlds[0].id!=firstId,"UI02 preview does not open or reorder");
            yield return ShotCampaign("ui02-load-first");
            CheckCampaign(sceneSlot==selection && atmosphere.Preview==selection.snapshot.ClockMinutes &&
                walk.worker.backpack.enabled==selection.hero.backpack && walk.worker.jacket.enabled==selection.hero.jacket,
                "UI02 selected snapshot clock and equipment");
            yield return UI01Key("Return");
            yield return Until(()=>Ready && self!=null && Guid.Parse(socket.World).ToString("N")==firstId && state?.me?.name=="Янтарь","UI02 load first from second",30);
            if(testingDone)yield break;
            Open();yield return PressAt(130,507);
            yield return Until(()=>front && worlds[0].id==firstId,"UI02 continue points to selected local world");
            yield return AwaitSlotShutdown();
            FinishCampaign();
        }
    }
}

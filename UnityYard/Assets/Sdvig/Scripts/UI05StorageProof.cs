using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal void ResetRowsProof05()=>scroll05=Vector2.zero;
        internal float personalEnd05,storageEnd05;
        internal Vector2 ScrollState05=>new Vector2(personalScroll04.y,scroll05.y);
        internal int SplitValue05=>quantity04;
        internal bool focusProof05,focusTop05;
        internal string CategoryProof05(CampaignData.Find f)=>Group05(f);
        internal string LabelProof05(CampaignData.Find f)=>Name04(f);
        internal int Selected05=>chosen;
        internal void PreviewSplit05(int id)=>Split04(Find04(id));
    }

    public sealed partial class YardCoop
    {
        IEnumerator WheelStorage05(float x,float y,float delta)
        {
            proofPosition=new Vector2(x,y);
            proofClick=new Event{type=EventType.ScrollWheel,delta=new Vector2(0,delta)};
            yield return Until(()=>proofClick==null,"storage wheel dispatched",3);
            yield return null;
        }
        IEnumerator ScrollStorageProof05()
        {
            int own=bindings.Current.ownGrid,stash=bindings.Current.baseGrid;
            game.Grid04(150,false);game.Grid04(150,true);
            yield return null;
            yield return ShotCampaign("scroll-start");
            var start=game.ScrollState05;
            Debug.Log($"[UI05] scroll start {start} max={game.personalEnd05}/{game.storageEnd05}");
            yield return WheelStorage05(626,375,100);
            Debug.Log($"[UI05] own only {game.ScrollState05}");
            CheckCampaign(game.personalEnd05>0 && Mathf.Abs(game.ScrollState05.x-game.personalEnd05)<1 && game.ScrollState05.y==start.y,"own last section reached, storage stationary");
            if(testingDone)yield break;
            yield return WheelStorage05(1160,360,100);
            Debug.Log($"[UI05] scroll end {game.ScrollState05}");
            CheckCampaign(game.storageEnd05>0 && Mathf.Abs(game.ScrollState05.y-game.storageEnd05)<1 &&
                Mathf.Abs(game.ScrollState05.x-game.personalEnd05)<1,"last stash row reachable at 150%");
            if(testingDone)yield break;
            yield return ShotCampaign("scroll-end");
            yield return WheelStorage05(1160,360,-100);
            yield return WheelStorage05(626,375,-100);
            CheckCampaign(game.ScrollState05.sqrMagnitude<1,"both grids return to start");
            game.Grid04(own,false);game.Grid04(stash,true);
            yield return null;
            var target=game.stock.personal.First(f=>game.Cells04.ContainsKey(f.id) && !Campaign.IsCase05(f));
            var cell=game.Cells04[target.id].center;
            yield return PressAt(cell.x,cell.y);
            CheckCampaign(game.Selected05==target.id,"grid hit test after scroll and scale");
            if(testingDone)yield break;
            game.focusProof05=true;
            yield return Until(()=>game.StorageTyping05,"search focus");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>!game.StorageTyping05 && game.window==Campaign.Window.Pack,"escape cancels search only");
            if(testingDone)yield break;
            var stack=game.stock.items.First(a=>a.qty>=4);
            game.PreviewSplit05(stack.id);
            yield return ShotCampaign("amount-slider");
            int before=game.SplitValue05;
            yield return WheelStorage05(660,334,-1);
            CheckCampaign(game.SplitValue05==before+1 && game.ScrollState05.sqrMagnitude<1,"amount regulator changes without background scroll");
            game.Escape04();
        }
        IEnumerator WideStorageProof05(bool resume)
        {
            game.Tab05(0);
            var p=game.prefs05;
            var marker=Path.Combine(campaignFolder,"storage-wide-before.txt");
            string Positions()=>string.Join(" ",game.stock.personal.OrderBy(f=>f.id).Select(f=>$"{f.id}:{f.col},{f.row}/{f.width}x{f.height}"));
            string Inventory()=>string.Join(" ",game.Owned05().OrderBy(a=>a.item.id).Select(a=>
                $"{a.item.id}:{a.parent}:{a.item.key}:{a.item.qty}:{a.item.integrity}:{game.Value05(a.item)}"));
            string State()
            {
                var s=game.stock.storage;
                return string.Join("\n",game.state.me.id.ToString(),game.state.me.wallet.ToString(),Positions(),Inventory(),
                    JsonUtility.ToJson(p),string.Join(",",game.stock.pinned.OrderBy(id=>id)),string.Join(",",s.locked.OrderBy(id=>id)),
                    string.Join(",",s.priority),string.Join(",",s.marks.OrderBy(m=>m.id).Select(m=>m.id+"="+m.mark)),
                    string.Join(",",s.policies.OrderBy(m=>m.id).Select(m=>m.id+"="+m.active)),
                    string.Join(",",s.issues.Where(i=>!i.shared).OrderBy(i=>i.id).Select(i=>i.id+"="+i.date+" "+i.source)));
            }
            var shelf=game.stock.personal;
            int rows=10+game.stock.stashLevel*2;
            var cells=shelf.SelectMany(f=>Enumerable.Range(f.row,f.height).SelectMany(y=>Enumerable.Range(f.col,f.width).Select(x=>(x,y)))).ToArray();
            Debug.Log($"[UI05] wide={Screen.width}x{Screen.height} actor={game.state.me.id} cells={cells.Length} resume={resume}");
            CheckCampaign(cells.Length==rows*10 && cells.Distinct().Count()==cells.Length &&
                cells.All(c=>c.x>=0 && c.x<10 && c.y>=0 && c.y<rows),"full stash, unique legal coordinates");
            if(testingDone)yield break;
            var med=shelf.Single(f=>f.key=="case_med");
            var ammo=shelf.Single(f=>f.key=="case_ammo");
            if(resume)
            {
                string after=State();
                File.WriteAllText(Path.Combine(campaignFolder,"storage-resume-after.txt"),after);
                CheckCampaign(File.Exists(marker) && File.ReadAllText(marker)==after && p.windows.Count==2 && p.windows.Last().id==ammo.id &&
                    p.windows.Last().pinned && p.query.Length>0 && p.preset==p.query && game.stock.storage.marks.Any(a=>a.id==med.id && a.mark=="МЕД"),
                    "fresh process restores personal contents, wallet, policies, case marks, search and window layout");
                if(testingDone)yield break;
                yield return ShotCampaign("resume-overlap");
                CheckCampaign(game.Escape04() && p.windows.Count==1 && p.windows.Single().id==med.id,"close only top case after reconnect");
                if(testingDone)yield break;
                yield return ShotCampaign("resume-bottom");
                FinishCampaign();yield break;
            }
            CheckCampaign(Screen.width*9>=Screen.height*20,"wide format");
            if(testingDone)yield break;
            string before=Positions();
            var roots=shelf.Select(f=>f.id).ToHashSet();
            var index=game.Owned05().Where(a=>roots.Contains(a.item.id) || roots.Contains(a.parent)).ToArray();
            var raw=shelf.Cast<CampaignData.InventoryItem04>().Concat(shelf.SelectMany(f=>f.children??Array.Empty<CampaignData.InventoryItem04>())).ToArray();
            var groups=index.GroupBy(a=>game.CategoryProof05(a.item)).ToArray();
            int total=raw.Sum(f=>f.known?f.storageValue:f.estimate);
            Debug.Log($"[UI05] raw={raw.Length} qty={raw.Sum(f=>f.qty)} total={total} categories="+
                string.Join(" | ",groups.Select(g=>$"{g.Key} x{g.Sum(a=>a.item.qty)} = {g.Sum(a=>game.Value05(a.item))}")));
            CheckCampaign(raw.Select(f=>f.id).Distinct().Count()==raw.Length &&
                raw.Select(f=>f.id).OrderBy(id=>id).SequenceEqual(index.Select(a=>a.item.id).OrderBy(id=>id)) &&
                groups.Length>1 && total>0 && groups.Sum(g=>g.Sum(a=>game.Value05(a.item)))==total &&
                groups.Sum(g=>g.Sum(a=>a.item.qty))==raw.Sum(f=>f.qty),"category quantities and values match unique server snapshot including contents");
            if(testingDone)yield break;
            CheckCampaign(shelf.Any(f=>!f.known) && shelf.Where(f=>!f.known).All(f=>f.key=="unknown" && f.storageValue==0 &&
                !game.Match05(f,"relayUnit") && !game.Match05(f,"строительство") && game.Match05(f,"Не изучено")),"unknown properties excluded from search");
            if(testingDone)yield break;
            p.windows.Clear();p.query="";p.list=false;
            yield return ShotCampaign("wide-full");
            game.Tab05(5);yield return ShotCampaign("wide-values");
            game.Tab05(0);p.list=true;
            var child=index.First(a=>a.parent==med.id);
            p.preset=p.query=game.LabelProof05(child.item);
            var found=game.Owned05().Where(a=>game.Match05(a.item,p.query)).ToArray();
            CheckCampaign(p.windows.Count==0 && found.Any(a=>a.item.id==child.item.id && a.parent==med.id) &&
                found.All(a=>a.item.known),"closed medical case indexed in full stash");
            if(testingDone)yield break;
            yield return ShotCampaign("wide-search");
            game.SelectResult05(child.item,child.parent);
            yield return ShotCampaign("wide-selection");
            CheckCampaign(p.windows.Single().id==med.id && game.Selected05==child.item.id &&
                game.Cells04.TryGetValue(child.item.id,out var hit) && p.windows.Single().rect.Contains(hit.center) && Positions()==before,
                "select result opens correct case and highlights visible child without moving stock");
            if(testingDone)yield break;
            game.SendStorage05("storageCase",med.id,"Первая помощь",transfer:new CampaignData.Transfer{code="МЕД"});
            yield return Until(()=>game.stock.storage.marks.Any(m=>m.id==med.id && m.mark=="МЕД"),"wide persistent server mark");
            if(testingDone)yield break;
            game.SendStorage05("storagePin",med.id);
            yield return Until(()=>game.stock.pinned.Contains(med.id),"wide persistent server pin");
            if(testingDone)yield break;
            game.SendStorage05("storageLock",ammo.id);
            yield return Until(()=>game.stock.storage.locked.Contains(ammo.id),"wide persistent server lock");
            if(testingDone)yield break;
            game.OpenCase05(ammo.id);
            var bottom=p.windows.First();var top=p.windows.Last();
            top.rect=new Rect(144,139,471,397);top.pinned=true;top.title="Длинная подпись для окна";
            string original=bottom.title;
            game.focusTop05=true;
            yield return Until(()=>game.StorageTyping05 && game.FocusedEntry=="ui05-name"+ammo.id,"top overlapping title owns keyboard focus");
            if(testingDone)yield break;
            yield return ShotCampaign("wide-overlap");
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>!game.StorageTyping05,"case title focus cancelled");
            if(testingDone)yield break;
            CheckCampaign(p.windows.Count==2 && top.rect.Overlaps(bottom.rect) && bottom.title==original && game.window==Campaign.Window.Pack &&
                before==Positions(),"one escape leaves both overlapping windows and stock intact");
            if(testingDone)yield break;
            game.Save05();
            File.WriteAllText(marker,State());
            FinishCampaign();
        }
        IEnumerator CaseNamesProof05()
        {
            var p=game.prefs05;
            var cases=game.stock.personal.Where(Campaign.IsCase05).OrderBy(f=>f.id).ToArray();
            CheckCampaign(cases.Length==9 && cases.Select(f=>f.key).Distinct().Count()==9,"nine distinct case types");
            if(testingDone)yield break;
            int med=cases.Single(f=>f.key=="case_med").id;
            const string custom="Щиты и принадлежности №1";
            string Positions()=>string.Join(" ",game.stock.personal.OrderBy(f=>f.id).Select(f=>$"{f.id}:{f.col},{f.row}/{f.width}x{f.height}"));
            string before=Positions();
            foreach(string kind in new[]{"stock","marked","named"})
            {
                bool renamed=kind=="named";
                if(kind=="marked")
                {
                    foreach(var item in cases)
                    {
                        game.SendStorage05("storageCase",item.id,"",transfer:new CampaignData.Transfer{code="МЕД"});
                        yield return Until(()=>game.stock.storage.marks.Any(m=>m.id==item.id && m.mark=="МЕД"),"mark without rename "+item.id);
                        if(testingDone)yield break;
                    }
                    CheckCampaign(game.stock.personal.All(f=>string.IsNullOrEmpty(f.title)),"nine unchanged stock titles with marks");
                    if(testingDone)yield break;
                }
                if(renamed)
                {
                    game.SendStorage05("storageCase",med,custom,transfer:new CampaignData.Transfer{code="МЕД"});
                    yield return Until(()=>game.stock.personal.Any(f=>f.id==med && f.title==custom),"custom case stored");
                    if(testingDone)yield break;
                    game.SendStorage05("storageLock",med);
                    yield return Until(()=>game.stock.storage.locked.Contains(med),"locked marked case");
                    if(testingDone)yield break;
                }
                foreach(int scale in new[]{70,100,150})
                {
                    game.Grid04(scale,true);
                    string prefix=kind+"-"+scale;
                    foreach(string view in new[]{"grid","list","window"})
                    {
                        p.windows.Clear();p.list=view=="list";p.query="";game.proofHover=null;
                        game.ResetRowsProof05();
                        if(view=="window")
                        {
                            int i=0;
                            foreach(var item in cases)
                            {
                                game.OpenCase05(item.id);
                                var c=p.windows.Last();
                                c.rect=new Rect(30+i%3*460,90+i/3*175,420,340);c.folded=true;i++;
                            }
                        }
                        yield return ShotCampaign(prefix+"-"+view);
                        var rows=game.CaseLabels05.Where(a=>a.view==view).ToArray();
                        Debug.Log($"[Names05] {prefix} {view} count={rows.Length}");
                        foreach(var a in rows)
                        {
                            string expected=game.LabelProof05(game.stock.personal.Single(f=>f.id==a.id));
                            bool Fits(Rect r)=>r.width<=0 || r.height<=0 || !r.Overlaps(a.label);
                            bool ok=a.title==expected && a.font>=14 && a.measured.x<=a.label.width+1 && a.measured.y<=a.label.height+1 &&
                                a.bounds.xMin<=a.label.xMin && a.bounds.yMin<=a.label.yMin && a.bounds.xMax>=a.label.xMax && a.bounds.yMax>=a.label.yMax &&
                                Fits(a.icon) && Fits(a.badges) && Fits(a.footer) && !rows.Any(b=>a.id!=b.id && b.bounds.Overlaps(a.label));
                            Debug.Log($"[Names05] {prefix} {view} id={a.id} title={a.title} rendered={a.rendered.Replace("\n","|")} complete={a.complete} font={a.font} bounds={a.bounds} label={a.label} measured={a.measured} valid={ok}");
                            CheckCampaign(ok && (a.complete || renamed && a.id==med && scale==70 && view=="grid"),"case text bounds "+prefix+" "+view+" "+a.id);
                            if(testingDone)yield break;
                        }
                        CheckCampaign(rows.Select(a=>a.id).Distinct().Count()==9,"all case labels "+prefix+" "+view);
                        if(testingDone)yield break;
                        foreach(var a in rows.Where(a=>!a.complete || renamed && a.id==med))
                        {
                            game.proofHover=a.label.center;
                            yield return new WaitForSecondsRealtime(.42f);
                            yield return ShotCampaign(prefix+"-"+view+"-hover-"+a.id);
                            CheckCampaign(game.CaseLabels05.Any(t=>t.view=="tooltip" && t.id==a.id && t.title==a.title && t.complete &&
                                t.measured.x<=t.label.width+1 && t.measured.y<=t.label.height+1),"full case tooltip "+a.title);
                            if(testingDone)yield break;
                            game.proofHover=null;
                        }
                        if(view=="grid" && game.storageEnd05>0)
                        {
                            yield return WheelStorage05(1160,360,100);
                            yield return ShotCampaign(prefix+"-bottom");
                        }
                    }
                }
            }
            CheckCampaign(Positions()==before && game.Match05(game.stock.personal.Single(f=>f.id==med),"принадлежности"),"layout unchanged and custom searchable");
            if(!testingDone)FinishCampaign();
        }
        IEnumerator StorageProof05()
        {
            yield return Until(()=>InGame || Ready && game!=null && Station==0,"storage session",35);
            if(testingDone)yield break;
            if(!InGame)CommandToServer("base");
            yield return Until(()=>InGame && !game.Loading && game.stock?.storage?.members?.Length>0 && game.Modern04,"UI05 base storage",35);
            if(testingDone)yield break;
            bool labels=Environment.GetCommandLineArgs().Any(a=>a is "labels" or "labelswide");
            if(scenario=="ui05-storage" && !labels)
            {
                var old=bindings.Draft();
                var large=bindings.Draft();
                large.ui=150;large.text=200;
                bindings.Apply(large);
                game.Open(Campaign.Window.Help);
                yield return ShotCampaign("help-start");
                yield return WheelStorage05(Screen.width/2,Screen.height/2,500);
                float bottom=game.HelpContentHeight-game.HelpViewportHeight;
                CheckCampaign(bottom>0 && Mathf.Abs(game.HelpOffset.y-bottom)<1,"help last row at 200% text "+game.HelpOffset.y+"/"+bottom);
                if(testingDone)yield break;
                yield return ShotCampaign("help-end");
                yield return WheelStorage05(Screen.width/2,Screen.height/2,-500);
                CheckCampaign(game.HelpOffset.y==0,"help first row");
                var limit=new Vector2(700,300);
                var edge=CampaignScroll05.Scroll(Vector2.zero,limit,new Vector2(0,100),true);
                CheckCampaign(edge==new Vector2(700,0) && CampaignScroll05.Scroll(edge,limit,new Vector2(0,-100),true)==Vector2.zero,"horizontal shift wheel both edges");
                game.Open(Campaign.Window.None);
                var rebind=bindings.Draft();
                YardControls.Bind(rebind,"group",0,"F8");
                bindings.Apply(rebind);
                yield return UI01Key("F8");
                CheckCampaign(game.window==Campaign.Window.Group,"remapped group after scale");
                yield return UI01Key("Escape");
                bindings.Apply(old);
            }
            game.Open(Campaign.Window.Pack);
            yield return Until(()=>game.prefs05!=null,"storage rendered",10);
            if(testingDone)yield break;
            if(labels){yield return CaseNamesProof05();yield break;}
            if(scenario is "ui05-wide" or "ui05-resume")
            {
                yield return WideStorageProof05(scenario=="ui05-resume");
                yield break;
            }
            if(scenario.StartsWith("ui05-claim",StringComparison.Ordinal))
            {
                game.Tab05(2);game.shared05=true;
                var dir=Directory.GetParent(campaignFolder).Parent.FullName;
                CheckCampaign(game.stock.commonReturns?.Length==1,"one shared issue");
                if(testingDone)yield break;
                var id=game.stock.commonReturns.Single().id;
                var key=game.stock.commonReturns.Single().key;
                int total=game.stock.items.Where(f=>f.key==key).Sum(f=>f.qty)+game.stock.commonReturns.Single().qty;
                yield return ShotCampaign("shared-before");
                File.WriteAllText(Path.Combine(dir,"ready"+slot),id.ToString());
                yield return Until(()=>File.Exists(Path.Combine(dir,"go")),"shared claim barrier",60);
                if(testingDone)yield break;
                Debug.Log($"[UI05] claim {DateTime.UtcNow:O} actor={game.state.me.id} id={id} rev={game.stock.rev}");
                game.Claim05(id);
                yield return Until(()=>game.stock.commonReturns?.Length==0 && game.stock.items.Where(f=>f.key==key).Sum(f=>f.qty)==total,"shared issue exactly once",15);
                if(testingDone)yield break;
                game.Tab05(1);game.prefs05.table=true;
                yield return ShotCampaign("shared-after");
                FinishCampaign();yield break;
            }
            game.Tab05(0);
            var p=game.prefs05;
            p.list=false;p.query="";p.windows.Clear();
            string Positions()=>string.Join(" ",game.stock.personal.OrderBy(f=>f.id).Select(f=>$"{f.id}:{f.col},{f.row}/{f.width}x{f.height}"));
            string before=Positions();
            var entries=game.Owned05().ToArray();
            var cases=game.stock.personal.Where(Campaign.IsCase05).ToArray();
            var contents=entries.Where(a=>a.parent>0).ToArray();
            CheckCampaign(cases.Length>=2 && contents.Any(a=>cases.Any(c=>c.id==a.parent)) &&
                contents.Any(a=>!cases.Any(c=>c.id==a.parent)) && entries.Any(a=>a.path=="Надето") &&
                entries.Select(a=>a.item.id).Distinct().Count()==entries.Length,"closed cases, nested bags and gear indexed once");
            if(testingDone)yield break;
            var child=contents.First(a=>cases.Any(c=>c.id==a.parent)).item;
            Debug.Log($"[UI05] coordinates {before} all={entries.Length} inventory="+string.Join(" ",entries.Select(a=>$"{a.item.id}:{a.path}:{a.item.qty}:{game.Value05(a.item)}")));
            yield return ShotCampaign("stash-grid");
            yield return ScrollStorageProof05();
            if(testingDone)yield break;
            p.query=child.width+"x"+child.height;
            CheckCampaign(game.Match05(child,p.query),"known child matches dimensions");
            p.list=true;
            yield return ShotCampaign("search-list");
            p.list=false;
            CheckCampaign(before==Positions(),"filter and view preserve coordinates");
            game.OpenCase05(cases[0].id);game.OpenCase05(cases[1].id);
            var top=p.windows.Last();
            top.title="Длинная подпись для окна";
            yield return ShotCampaign("overlap");
            CheckCampaign(p.windows.Count==2 && p.windows[0].rect.Overlaps(top.rect),"two overlapping case windows");
            game.Save05();
            game.Open(Campaign.Window.None);game.Open(Campaign.Window.Pack);
            yield return Until(()=>game.prefs05?.windows.Count==2,"restored case windows");
            if(testingDone)yield break;
            p=game.prefs05;
            CheckCampaign(p.query==child.width+"x"+child.height && p.windows.Last().rect==top.rect && game.Escape04() && p.windows.Count==1 &&
                game.Escape04() && p.windows.Count==0,"saved filter, layout and topmost cancel");
            if(testingDone)yield break;
            p.query="";
            CheckCampaign(!game.stock.storage.auto,"automatic placement disabled by default");
            int shell=cases[0].id;
            game.SendStorage05("storagePriority",shell);
            yield return Until(()=>game.stock.storage.priority?.FirstOrDefault()==shell,"case priority");
            if(testingDone)yield break;
            game.SendStorage05("storageCase",shell,"Первая помощь",transfer:new CampaignData.Transfer{code="МЕД"});
            yield return Until(()=>game.stock.storage.marks.Any(m=>m.id==shell && m.mark=="МЕД"),"case marking");
            if(testingDone)yield break;
            game.SendStorage05("storagePin",shell);
            yield return Until(()=>game.stock.pinned.Contains(shell),"position pinned");
            if(testingDone)yield break;
            var bagEntry=game.stock.bag.First(a=>a.key=="bolts");
            game.SendStorage05("storageLock",bagEntry.id);
            yield return Until(()=>game.stock.storage.locked.Contains(bagEntry.id),"protection applied");
            if(testingDone)yield break;
            CheckCampaign(!game.UnloadSelection05().Contains(bagEntry.id),"locked item excluded from preview");
            game.Tab05(5);yield return ShotCampaign("rules");
            game.Tab05(6);yield return ShotCampaign("unload");
            var unload=game.UnloadSelection05();
            var medicine=game.stock.bag.Single(f=>f.key=="aid" && f.id>0 && !f.issued);
            int AidInCase()=>game.stock.personal.Single(f=>f.key=="case_med").children.Where(f=>f.key=="aid").Sum(f=>f.qty);
            int priorAid=AidInCase();
            var previews=game.stock.bag.Where(f=>f.id<=0 || f.issued).Select(f=>f.id).OrderBy(id=>id).ToArray();
            Debug.Log($"[UI05] unload selected={string.Join(",",unload)} provisional={string.Join(",",previews)} locked={bagEntry.id} caseAid={priorAid}");
            CheckCampaign(unload.SequenceEqual(new[]{medicine.id}) && previews.Length>0,"only real movable medicine selected, no provisional supplies");
            if(testingDone)yield break;
            game.SendStorage05("storageUnload",text:string.Join(",",unload));
            yield return Until(()=>game.stock.bag.Any(f=>f.id==bagEntry.id && f.qty==bagEntry.qty) &&
                game.stock.storage.locked.Contains(bagEntry.id) && !game.stock.bag.Any(f=>unload.Contains(f.id)) &&
                game.stock.bag.Where(f=>f.id<=0 || f.issued).Select(f=>f.id).OrderBy(id=>id).SequenceEqual(previews) &&
                AidInCase()==priorAid+medicine.qty,"unload merges medicine once, preserves locked remainder and provisional supplies");
            if(testingDone)yield break;
            int common=game.stock.items.First(f=>f.key=="bolts").id;
            game.SendStorage05("storageReserve",common,line:2);
            yield return Until(()=>game.stock.storage.reserved.Any(a=>a.id==common && a.qty==2),"two units reserved");
            if(testingDone)yield break;
            game.Tab05(1);p.table=false;yield return ShotCampaign("common-grid");
            p.table=true;yield return ShotCampaign("common-table");
            game.Tab05(7);yield return ShotCampaign("access");
            game.Tab05(2);game.shared05=false;
            CheckCampaign(game.stock.storage.issues.Any(i=>!i.shared && !string.IsNullOrEmpty(i.source)),"personal source");
            yield return ShotCampaign("personal-issue");
            var quotes=game.stock.storage.policies;
            var fresh=quotes.FirstOrDefault(q=>q.kit && !q.active);
            CheckCampaign(fresh!=null && quotes.Any(q=>q.active && q.price==0),"kit and existing policy");
            if(testingDone)yield break;
            game.Insurance05(fresh.id);
            CheckCampaign(game.Premium05==fresh.price,"single context quote");
            yield return ShotCampaign("insurance-item");
            game.Kit05();
            int cost=game.Premium05;
            long wallet=game.state.me.wallet;
            CheckCampaign(cost==quotes.Where(q=>q.kit && !q.active).Sum(q=>q.price),"kit premium");
            yield return ShotCampaign("insurance-kit");
            game.Pay05();
            yield return Until(()=>game.stock.storage.policies.Any(a=>a.id==fresh.id && a.active) && game.state.me.wallet==wallet-cost,"server policy charged once",12);
            if(testingDone)yield break;
            CheckCampaign(game.Premium05==0,"active kit costs zero");
            game.Tab05(4);yield return ShotCampaign("history");
            FinishCampaign();
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal string focusTarget07;
        internal EarlyLine preparedHover07;
        internal bool SearchNeed07(Find item)=>item.known && goods.ContainsKey(item.key) && Needed07(item.key);
        internal float OrdersOffset07=>bottom07.y;
        internal Vector2 PageOffset07=>windowOffset;
        internal string CurrentProject07=>project07;
        void FocusProbe07()
        {
            if(!host.CampaignTesting || Event.current.type!=EventType.Repaint)return;
            host.DrawSlotProbe08();
            if(preparedHover07!=null)hover07=preparedHover07;
            if(focusTarget07==null)return;
            GUI.FocusControl(focusTarget07);
            focusTarget07=null;
        }
    }

    public sealed partial class YardCoop
    {
        // This driver runs only under -campaignTest ui05-a/b -mode05 ui07*.
        // Screens use IMGUI events. Economic operations below call the normal client sender directly.
        string Path07(string name)=>Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,name);
        Early ProjectState07=>game.state.early;
        EarlyProject Garage07=>ProjectState07.projects.First(p=>p.key=="garage");
        void Record07(string label)
        {
            var state=game.state;
            string Items(Find[] items)=>string.Join(",",items.Select(i=>$"{i.id}:{i.key}x{i.qty}"));
            Debug.Log($"[UI07] {label} slot={slot} tick={game.atlas?.tick} wallet={state.me.wallet} cash={state.balance} desk={state.me.hubDesk} personal={Items(game.stock.personal)} shared={Items(game.stock.items)} early={JsonUtility.ToJson(state.early)}");
        }
        IEnumerator Pair07(string label)
        {
            if(testingDone)yield break;
            File.WriteAllText(Path07(label+slot),"ready");
            yield return Until(()=>File.Exists(Path07(label+(3-slot))),"peer "+label,100);
        }
        IEnumerator SendProbe07(EarlyRequest request,bool preview=false)
        {
            if(testingDone)yield break;
            request.op=Guid.NewGuid().ToString("N");
            Record07("before "+request.action);
            Debug.Log("[UI07] sender "+JsonUtility.ToJson(request));
            game.Send07(request);
            yield return Until(()=>ProjectState07.quote?.op==request.op,"reply "+request.action,15);
            if(testingDone)yield break;
            Record07("reply "+request.action);
            var q=ProjectState07.quote;
            CheckCampaign(string.IsNullOrEmpty(q.error) && (preview?!q.done && !string.IsNullOrEmpty(q.token):q.done),
                request.action+" accepted "+q.error);
        }
        IEnumerator Commit07(EarlyRequest request)
        {
            if(testingDone)yield break;
            string priorToken=ProjectState07.quote.token;
            game.Send07(request,true);
            Debug.Log("[UI07] confirm "+JsonUtility.ToJson(request));
            yield return Until(()=>ProjectState07.quote?.op==request.op && (ProjectState07.quote.done ||
                ProjectState07.quote.token!=priorToken && !string.IsNullOrEmpty(ProjectState07.quote.error)),"confirmed "+request.action,15);
            if(testingDone)yield break;
            Record07("confirmed "+request.action);
            CheckCampaign(ProjectState07.quote.done && string.IsNullOrEmpty(ProjectState07.quote.error),"committed "+request.action);
        }
        EarlyLine[] Inputs07(params (string key,int qty,bool shared)[] parts)
        {
            var lines=new List<EarlyLine>();
            foreach(var part in parts)
            {
                int left=part.qty;
                foreach(var item in (part.shared?game.stock.items:game.stock.personal).Where(i=>i.key==part.key))
                {
                    int take=Math.Min(left,item.qty);
                    lines.Add(new EarlyLine{id=item.id,qty=take,shared=part.shared,code="input"});
                    left-=take;
                    if(left==0)break;
                }
                CheckCampaign(left==0,$"fixture {part.key} shared={part.shared} x{part.qty}");
            }
            return lines.ToArray();
        }
        IEnumerator TypeProbe07(string field,string text)
        {
            Debug.Log("[UI07] programmatic focus + IMGUI text "+field);
            game.focusTarget07=field;
            yield return Until(()=>game.FocusedEntry==field && game.BindingContext=="blocked","focused "+field);
            if(testingDone)yield break;
            foreach(char ch in text)
            {
                proofClick=new Event{type=EventType.KeyDown,character=ch,keyCode=KeyCode.None};
                yield return Until(()=>proofClick==null,"text event "+field);
                if(testingDone)yield break;
            }
            yield return UI01Key("M");
            CheckCampaign(game.window==Campaign.Window.None && game.FocusedEntry==field,"no map action while typing");
            yield return ShotCampaign("03-"+field);
            yield return UI01Key("Escape");
            yield return Until(()=>game.FocusedEntry!=field && game.page==Campaign.Page.Base,"Esc releases field only");
        }
        IEnumerator WorkshopProbe07()
        {
            game.Open07("make");
            game.Inject07=true;
            yield return null;
            yield return TypeProbe07("ui07-recipe","Гермо");
            CheckCampaign(game.search07=="Гермо","recipe search text");
            if(testingDone)yield break;
            yield return PressAt(200,335);
            int pouches=Count07("pouch",true)+Count07("pouch",false);
            int cloth=Count07("cloth",true),tape=Count07("tape",true);
            int singleFree=0;
            foreach(string profile in new[]{"cheap","quality","stock","common","custom"})
            {
                if(profile!="cheap")yield return PressAt(530,285);
                if(profile=="quality")
                {
                    yield return PressAt(600,335);
                    yield return ShotCampaign("04-quality-folded");
                    yield return PressAt(600,335);
                }
                if(profile=="custom")
                {
                    yield return PressAt(975,438);
                    int stacks=game.stock.items.Concat(game.stock.personal).Count(i=>i.key=="cloth");
                    yield return PressAt(975,438+108+40*stacks);
                    CheckCampaign(game.inputs07.Count(a=>a.code=="make")==2,"manual material selection for pouch");
                    if(testingDone)yield break;
                }
                yield return PressAt(1200,690);
                yield return Until(()=>game.request07?.action=="make" && game.request07.purpose==profile &&
                    ProjectState07.quote?.op==game.request07.op && ProjectState07.quote.qty==1,"one pouch preview "+profile);
                if(testingDone)yield break;
                Record07("workshop preview "+profile);
                if(profile=="stock")singleFree=ProjectState07.quote.personalFree;
                yield return ShotCampaign("04-"+profile);
            }
            CheckCampaign(Count07("cloth",true)==cloth && Count07("tape",true)==tape &&
                ProjectState07.durability==3,"profile changes did not consume materials or tool");
            if(testingDone)yield break;
            yield return Pair07("profiles");
            if(slot==1)
            {
                for(int i=0;i<3;i++)yield return PressAt(530,285);
                game.qty07="";
                yield return TypeProbe07("ui07-qty","5");
                if(testingDone)yield break;
                yield return PressAt(1200,690);
                yield return Until(()=>game.request07?.purpose=="stock" && game.request07.qty==5 &&
                    ProjectState07.quote?.op==game.request07.op && ProjectState07.quote.qty==3,"five requested, only three offered");
                if(testingDone)yield break;
                var forecast=ProjectState07.quote;
                Record07("batch before confirmation");
                CheckCampaign(game.qty07=="5" && forecast.personalFree==singleFree-2 &&
                    Count07("cloth",true)==cloth && Count07("tape",true)==tape,"place for three products included before debit");
                if(testingDone)yield break;
                yield return ShotCampaign("08-batch");
                var rows=game.stock.items.Where(i=>i.key=="cloth" || i.key=="tape").ToArray();
                foreach(var row in rows)
                {
                    int expected=forecast.lines.Where(l=>l.id==row.id && l.shared).Sum(l=>l.qty);
                    int shown=game.DisplayedQty07(row.id,true);
                    Debug.Log($"[UI07] 08-batch op={forecast.op} item={row.id} key={row.key} available={row.qty} displayed={shown} quoted={expected} requested={game.qty07} batch={game.DisplayedBatch07}");
                    CheckCampaign(shown==expected,"displayed quantity matches quote for #"+row.id);
                }
                CheckCampaign(game.DisplayedBatch07==forecast.qty && forecast.qty==3 && game.qty07=="5" &&
                    forecast.lines.Length==2 && forecast.lines.All(l=>l.shared && l.qty==3 &&
                        rows.Any(i=>i.key==l.code && i.id==l.id)) && forecast.lines.Select(l=>l.code).Distinct().Count()==2 &&
                    !game.inputs07.Any(i=>i.code=="make"),"automatic reduced batch replaces prior manual selection");
                if(testingDone)yield break;
                yield return PressAt(1200,690);
                yield return Until(()=>ProjectState07.quote?.op==forecast.op && ProjectState07.quote.done,"IMGUI batch confirmation");
                if(testingDone)yield break;
                yield return ShotCampaign("08-making");
                yield return Until(()=>Count07("pouch",true)+Count07("pouch",false)==pouches+3,"three products after manual batch",20);
                if(testingDone)yield break;
                foreach(var row in rows)
                {
                    int charged=forecast.lines.Where(l=>l.id==row.id && l.shared).Sum(l=>l.qty);
                    CheckCampaign(game.stock.items.Where(i=>i.id==row.id).Sum(i=>i.qty)==row.qty-charged,
                        "final debit matches displayed row #"+row.id);
                }
                CheckCampaign(ProjectState07.durability==0,"wear charged only for actual batch");
                yield return ShotCampaign("08-result");
            }
            yield return Until(()=>Count07("cloth",true)==cloth-3 && Count07("tape",true)==tape-3,"both players see one batch cost",35);
        }
        IEnumerator Screens07()
        {
            game.Open07("trade");
            game.Inject07=true;
            yield return null;
            yield return ShotCampaign("01-trade");
            var width=game.width07;
            yield return PressAt(790,273);
            CheckCampaign(game.width07>width,"IMGUI expands basket");
            if(testingDone)yield break;
            yield return PressAt(1330,230);
            CheckCampaign(game.folded07,"IMGUI merchant collapsed");
            yield return ShotCampaign("02-expanded");
            yield return PressAt(610,273);
            CheckCampaign(game.width07==width,"IMGUI restores basket");
            if(testingDone)yield break;
            yield return PressAt(1330,230);
            CheckCampaign(!game.folded07,"IMGUI merchant restored");
            yield return PressAt(550,230);
            yield return Until(()=>game.merchant==2,"merchant with buy and sell offers");
            if(testingDone)yield break;
            yield return WheelStorage05(1100,400,200);
            CheckCampaign(game.right07.y>0 && game.left07.y==0 && game.center07.y==0,"only assortment scrolled");
            yield return ShotCampaign("02-offers-end");
            yield return WheelStorage05(1100,400,-200);
            CheckCampaign(game.right07.y==0,"assortment back to top");
            if(testingDone)yield break;
            yield return DragAt(new Vector2(1080,350),new Vector2(720,440),5);
            yield return Until(()=>game.cart07.Count>0,"IMGUI drags first offer into basket");
            if(testingDone)yield break;
            yield return ShotCampaign("03-drag");
            yield return PressAt(854,320);
            CheckCampaign(game.cart07[0].qty==2,"basket quantity up");
            yield return PressAt(812,320);
            CheckCampaign(game.cart07[0].qty==1,"basket quantity down");
            yield return PressAt(910,320);
            CheckCampaign(game.cart07.Count==0,"remove basket row");
            if(testingDone)yield break;
            yield return PressAt(1080,350);
            yield return PressAt(180,350);
            CheckCampaign(game.cart07.Any(l=>l.id>0) && game.cart07.Any(l=>l.id==0),"click transfer sale and purchase");
            if(testingDone)yield break;
            yield return PressAt(720,697);
            yield return Until(()=>game.request07!=null && ProjectState07.quote?.op==game.request07.op,"IMGUI basket response");
            if(testingDone)yield break;
            Record07("IMGUI mixed preview");
            CheckCampaign(ProjectState07.quote.buy>0 && ProjectState07.quote.sell>0 && !ProjectState07.quote.done,"IMGUI mixed forecast");
            if(testingDone)yield break;
            yield return ShotCampaign("03-mixed");
            yield return PressAt(350,275);
            CheckCampaign(game.cart07.Count==0,"clear all rows");
            yield return PressAt(1250,275);
            yield return ShotCampaign("03-compare");
            yield return PressAt(1250,275);
            yield return PressAt(1020,275);
            CheckCampaign(game.barter07,"barter filter");
            yield return ShotCampaign("03-barter");
            yield return PressAt(1020,275);
            if(testingDone)yield break;
            game.qty07="";
            yield return TypeProbe07("ui07-qty","2");
            CheckCampaign(game.qty07=="2","numeric quantity field");
            if(testingDone)yield break;
            yield return PressAt(1080,350);
            CheckCampaign(game.cart07.Count==1 && game.cart07[0].qty==2,"entered quantity used by transfer");
            yield return PressAt(350,275);
            game.qty07="1";
            if(testingDone)yield break;
            var saved=bindings.Draft();
            var remapped=bindings.Draft();
            YardControls.Bind(remapped,"quickMove",0,"Mouse5",true);
            bindings.Apply(remapped);
            var first=game.state.factions.contacts[2].offers[0];
            Debug.Log("[UI07] prepared hover and remapped quickMove Mouse5");
            game.preparedHover07=new EarlyLine{code=first.code,price=first.price,left=first.left,qty=1};
            yield return UI01Key("Mouse5");
            game.preparedHover07=null;
            bindings.Apply(saved);
            CheckCampaign(game.cart07.Count==1 && game.cart07[0].code==first.code,"remapped quick move under prepared hover");
            if(testingDone)yield break;
            yield return PressAt(350,275);
            foreach(var pair in new[]{(1,"orders"),(2,"make"),(3,"needs"),(4,"projects")})
            {
                yield return PressAt(115+pair.Item1*170,182);
                yield return Until(()=>game.tab07==pair.Item2,"IMGUI tab "+pair.Item2);
                if(testingDone)yield break;
                yield return ShotCampaign("04-"+pair.Item2);
                if(pair.Item2=="make")
                {
                    yield return PressAt(1200,690);
                    CheckCampaign(!ProjectState07.workshop && game.request07?.action!="make","vendor cannot start workshop calculation");
                    if(testingDone)yield break;
                }
                if(pair.Item2=="needs")
                {
                    yield return WheelStorage05(240,430,500);
                    CheckCampaign(game.left07.y>0 && game.right07.y==0,"needs list end independently");
                    yield return ShotCampaign("04-needs-end");
                    yield return WheelStorage05(240,430,-500);
                    CheckCampaign(game.left07.y==0,"needs list start");
                    if(testingDone)yield break;
                }
            }
            yield return PressAt(500,115);
            yield return ShotCampaign("04-overview");
            yield return PressAt(650,115);
            yield return ShotCampaign("04-scheme");
            yield return PressAt(215,430);
            yield return ShotCampaign("04-card");
            var original=bindings.Draft();
            var zoom=bindings.Draft();
            zoom.ui=125;
            bindings.Apply(zoom);
            yield return ShotCampaign("04-zoom");
            IEnumerator ScrollPage(float delta,bool shift)
            {
                // Keep the pointer over the same visible spot after each scroll, outside nested lists.
                proofPosition=new Vector2(385,51)+game.PageOffset07;
                proofClick=new Event{type=EventType.ScrollWheel,delta=new Vector2(0,delta),shift=shift};
                yield return Until(()=>proofClick==null,"zoom wheel dispatched");
                yield return null;
                Debug.Log($"[UI07] zoom shift={shift} delta={delta} offset={game.PageOffset07}");
            }
            yield return ScrollPage(100,false);
            CheckCampaign(game.PageOffset07.y>0,"125% lower edge");
            if(testingDone)yield break;
            yield return ScrollPage(100,true);
            CheckCampaign(slot!=1 || game.PageOffset07.x>0,"125% right edge or full width");
            if(testingDone)yield break;
            yield return ShotCampaign("04-zoom-end");
            yield return ScrollPage(-100,true);
            yield return ScrollPage(-100,false);
            CheckCampaign(game.PageOffset07==Vector2.zero,"125% return to both origins");
            if(testingDone)yield break;
            yield return ShotCampaign("04-zoom-return");
            bindings.Apply(original);
            game.Inject07=false;
        }
        IEnumerator UI07Probe(string mode)
        {
            if(mode=="ui07search")
            {
                yield return Discovery07();
                if(!testingDone)yield return Pair07("search-exit");
                if(!testingDone)FinishCampaign();
                yield break;
            }
            yield return Until(()=>game.state.early?.projects?.Any(p=>p.key=="garage")==true &&
                game.stock?.personal!=null && game.stock.items!=null && game.coop05?.members?.Count(m=>m.online)>=2,
                "UI07 two connected players and server snapshot",55);
            if(testingDone)yield break;
            Debug.Log($"[UI07] mode={mode} slot={slot} screen={Screen.width}x{Screen.height} input=programmatic IMGUI and sender");
            CheckCampaign(Screen.width==(slot==1?1600:2100) && Screen.height==900,"requested player resolution");
            if(testingDone)yield break;
            Record07("entry");
            int desk=mode switch {"ui07clinic"=>HubStop.Clinic,"ui07resume"=>HubStop.Garage,"ui07make"=>HubStop.Workshop,_=>HubStop.Vendor};
            CheckCampaign(game.state.me.hubDesk==desk,"entered correct physical desk "+desk);
            CheckCampaign(ProjectState07.vendor==(desk==HubStop.Vendor) && ProjectState07.workshop==(desk==HubStop.Workshop),
                "server access matches position");
            if(testingDone)yield break;
            if(mode=="ui07clinic")yield return Clinic07();
            else if(mode=="ui07make")yield return WorkshopProbe07();
            else if(mode=="ui07orders")yield return OrdersProbe07();
            else if(mode=="ui07resume")
            {
                yield return Resume07();
            }
            else
            {
                yield return Screens07();
                if(testingDone)yield break;
                yield return Pair07("screens");
                if(mode=="ui07" && !testingDone)yield return Economy07();
            }
            if(testingDone)yield break;
            Record07("exit");
            yield return Pair07(mode+"-exit");
            if(!testingDone)FinishCampaign();
        }
    }
}

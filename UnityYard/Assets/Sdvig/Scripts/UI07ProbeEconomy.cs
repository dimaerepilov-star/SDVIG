using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        int Count07(string key,bool shared)=>(shared?game.stock.items:game.stock.personal).Where(i=>i.key==key).Sum(i=>i.qty);
        IEnumerator YardView07(int desk,int expected,string label)
        {
            yield return Until(()=>Ready && !InGame && self!=null && NearDesk==desk && hubRoot &&
                HubStage07(desk)==expected,"yard "+desk+" stage "+expected,10);
            if(testingDone)yield break;
            var place=HubStop.At(desk,walk.West);
            heading=Mathf.Atan2(place.X-(self.x-site.startX),place.Z-(site.startZ-self.z))*Mathf.Rad2Deg;
            tilt=0;
            yield return ShotCampaign("yard-"+desk+"-"+label);
            Debug.Log($"[UI07] yard slot={slot} desk={desk} stage={HubStage07(desk)} expected={expected} camera={walk.view.transform.position} heading={heading} time={Time.unscaledTime}");
            CheckCampaign(HubStage07(desk)==expected,"stage stable during capture "+label);
        }
        IEnumerator WatchConstruction07(int desk)
        {
            game.Command("home");
            yield return Until(()=>Ready && !InGame && self!=null && NearDesk==desk && hubRoot &&
                HubStage07(desk) is 2 or 3,"live construction at physical site",8);
            if(testingDone)yield break;
            if(HubStage07(desk)==2)yield return YardView07(desk,2,"frame");
            if(testingDone)yield break;
            yield return YardView07(desk,3,"finishing");
            if(testingDone)yield break;
            yield return YardView07(desk,4,"complete");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>InGame && game.state?.me?.hubDesk==desk && game.state.early?.projects!=null &&
                game.stock?.personal!=null && game.stock.items!=null,"re-enter site to audit completion",20);
            if(testingDone)yield break;
            game.Open07("projects");
            game.Inject07=true;
            yield return null;
            if(desk==HubStop.Clinic)yield return PressAt(190,318);
            CheckCampaign(game.CurrentProject07==(desk==HubStop.Clinic?"clinic":"garage"),"final project card");
            game.Inject07=false;
        }
        IEnumerator Discovery07()
        {
            yield return Until(()=>!game.Loading && game.player!=null && game.frame?.players?.Length==2 &&
                game.stock?.box>0 && game.state.early?.needs!=null,"two raiders at prepared search sources",50);
            if(testingDone)yield break;
            bool need=ProjectState07.needs.Any(n=>n.key=="lampUnit" && !n.shared && n.missing>0);
            CheckCampaign(need==(slot==1),"only owner sees private lamp need");
            CheckCampaign(game.stock.items.All(i=>i.key!="lampUnit"),"closed source hides lamp");
            if(testingDone)yield break;
            Debug.Log($"[UI07] prepared search slot={slot} need={need} box={game.stock.box} hidden={game.stock.hidden} visible={game.stock.items.Length}");
            yield return ShotCampaign("01-closed");
            yield return Pair07("closed");
            if(testingDone)yield break;
            if(game.player.prompt?.verb=="search")yield return Shortcut(KeyCode.F);
            else
            {
                Debug.Log("[UI07] no search prompt, opening inventory through Campaign.Open");
                game.Open(Campaign.Window.Pack);
            }
            yield return Until(()=>game.stock.search?.open==true,"open prepared raid source");
            if(testingDone)yield break;
            var search=game.stock.search;
            Debug.Log("[UI07] open "+JsonUtility.ToJson(search));
            if(game.stock.items.All(i=>i.key!="lampUnit"))
            {
                yield return ShotCampaign("02-search");
                if(game.stock.search?.lid==false)game.Search04("lid");
            }
            yield return Until(()=>game.stock.items.Any(i=>i.key=="lampUnit" && i.known),"lamp revealed by live search",25);
            if(testingDone)yield break;
            var lamp=game.stock.items.First(i=>i.key=="lampUnit");
            yield return Until(()=>game.Cells04.ContainsKey(lamp.id),"discovered lamp cell rendered");
            if(testingDone)yield break;
            CheckCampaign(game.SearchNeed07(lamp)==(slot==1),"personal need predicate after discovery");
            Debug.Log($"[UI07] lamp id={lamp.id} cell={game.Cells04[lamp.id]} need={game.SearchNeed07(lamp)} slot={slot} search={JsonUtility.ToJson(game.stock.search)}");
            yield return ShotCampaign("03-revealed");
        }
        IEnumerator ReadOrders07(string prefix)
        {
            game.Open07("orders");
            game.Inject07=true;
            string Snapshot()=>string.Join("|",ProjectState07.orders.Select(o=>JsonUtility.ToJson(o)));
            string initial=Snapshot();
            Debug.Log($"[UI07] {prefix} merchant slot={slot} {initial}");
            yield return ShotCampaign(prefix+"-merchant-top");
            if(slot==1)
            {
                yield return WheelStorage05(500,410,100);
                CheckCampaign(game.OrdersOffset07>0,"merchant order list end");
                if(testingDone)yield break;
                yield return ShotCampaign(prefix+"-merchant-end");
                yield return WheelStorage05(500,410,-100);
            }
            yield return PressAt(1200,230);
            yield return Until(()=>game.window==Campaign.Window.Map && game.journalTab==5 && game.fieldOrders,"journal orders opened");
            if(testingDone)yield break;
            yield return ShotCampaign(prefix+"-journal-top");
            if(slot==1)
            {
                yield return WheelStorage05(500,410,100);
                CheckCampaign(game.OrdersOffset07>0,"journal order list end");
                if(testingDone)yield break;
                yield return ShotCampaign(prefix+"-journal-end");
                yield return WheelStorage05(500,410,-100);
            }
            Debug.Log($"[UI07] {prefix} journal slot={slot} {Snapshot()}");
            CheckCampaign(Snapshot()==initial,"same server order rows in journal and merchant");
            yield return UI01Key("Escape");
            yield return Until(()=>game.window==Campaign.Window.None && game.tab07=="orders","journal returns to merchant");
            game.Inject07=false;
        }
        IEnumerator OrdersProbe07()
        {
            var statuses=new[]{"Заказ принят","Ожидается поставка","В пути","Готов к получению","Поставка сорвана","Заказ закрыт"};
            var orders=ProjectState07.orders;
            CheckCampaign(slot==1?orders.Select(o=>o.status).SequenceEqual(statuses) &&
                orders.All(o=>o.price==100000 && o.advance==25000 && o.due==(o.status=="Заказ закрыт"?0:75000)):
                orders.Length==0,"prepared six order statuses, amounts and peer privacy");
            if(testingDone)yield break;
            yield return ReadOrders07("01-prepared");
            if(testingDone)yield break;
            if(slot==1)
            {
                long initial=game.state.me.wallet;
                game.Inject07=true;
                yield return PressAt(1310,626);
                yield return Until(()=>ProjectState07.orders[3].status=="Заказ закрыт" && game.state.me.wallet==initial-75000,"collect ready order through merchant");
                if(testingDone)yield break;
                yield return WheelStorage05(500,410,100);
                yield return PressAt(1120,742-game.OrdersOffset07);
                yield return Until(()=>ProjectState07.orders[4].status=="Заказ закрыт" && game.state.me.wallet==initial-50000,"refund disrupted order through merchant");
                if(testingDone)yield break;
                yield return ReadOrders07("02-closed");
                if(testingDone)yield break;
            }
        }
        IEnumerator Clinic07()
        {
            EarlyProject Clinic()=>ProjectState07.projects.Single(p=>p.key=="clinic");
            game.Inject07=true;
            game.Open07("trade");
            yield return null;
            yield return PressAt(550,230);
            yield return PressAt(1080,350);
            yield return PressAt(720,697);
            CheckCampaign(game.cart07.Count==1 && game.request07?.action!="cart","clinic permits planning but blocks checkout");
            if(testingDone)yield break;
            yield return ShotCampaign("02-away-from-vendor");
            yield return PressAt(800,182);
            yield return Until(()=>game.tab07=="projects","clinic projects tab from supply counter");
            if(testingDone)yield break;
            yield return PressAt(190,318);
            CheckCampaign(game.CurrentProject07=="clinic" && Clinic().near && Clinic().level==0 && Clinic().price==64000,"unbuilt clinic at physical desk");
            if(testingDone)yield break;
            yield return ShotCampaign("03-clinic");
            long cash=game.state.balance,wallet=game.state.me.wallet;
            int sets=Count07("fasteners",true),cloth=Count07("cloth",true),tape=Count07("tape",true);
            yield return Pair07("clinic-before");
            if(testingDone)yield break;
            if(slot==1)
            {
                var deposit=new EarlyRequest{action="fund",key="clinic",id=Clinic().revision,cash=64000,
                    lines=Inputs07(("fasteners",1,true),("cloth",2,true),("tape",1,true))};
                yield return SendProbe07(deposit,true);
                yield return Commit07(deposit);
            }
            yield return Until(()=>Clinic().ready && Clinic().paid==64000 && game.state.balance==cash-64000,"clinic fully funded by one estimate",15);
            if(testingDone)yield break;
            yield return ShotCampaign("04-funded");
            yield return Pair07("clinic-race");
            if(testingDone)yield break;
            yield return PressAt(1200,417);
            Debug.Log("[UI07] clinic physical button request "+(game.request07==null?"not sent":JsonUtility.ToJson(game.request07)));
            yield return Until(()=>Clinic().seconds>0,"both see clinic construction");
            if(testingDone)yield break;
            Record07("clinic building");
            yield return ShotCampaign("05-building");
            yield return WatchConstruction07(HubStop.Clinic);
            if(testingDone)yield break;
            yield return Until(()=>Clinic().level==1 && Clinic().seconds==0 && Clinic().paid==0,"one completed clinic level",12);
            if(testingDone)yield break;
            CheckCampaign(game.state.balance==cash-64000 && game.state.me.wallet==wallet &&
                Count07("fasteners",true)==sets-1 && Count07("cloth",true)==cloth-2 && Count07("tape",true)==tape-1,
                "clinic single payment and material consumption on both clients");
            yield return ShotCampaign("06-built");
        }
        IEnumerator OfferDetails07(int shop,string code)
        {
            if(game.compare07)yield return PressAt(1250,275);
            yield return PressAt(125+shop*210,230);
            var offers=game.state.factions.contacts[shop].offers;
            int row=Array.FindIndex(offers,a=>a.code==code);
            CheckCampaign(row>=0 && offers[row].left==0 && offers[row].open,"offer exhausted with access "+code);
            if(testingDone)yield break;
            if(row>=6)yield return WheelStorage05(1080,350,row*54/20f);
            float y=352+row*54-game.right07.y;
            CheckCampaign(y>=327 && y<650,"visible offer details button "+code);
            if(testingDone)yield break;
            yield return PressAt(1373,y);
            yield return Until(()=>game.merchant==shop && game.compare07 && game.offer07==code,"merchant details "+code);
            Debug.Log("[UI07] offer "+JsonUtility.ToJson(offers[row]));
        }
        IEnumerator Economy07()
        {
            game.Open07("trade");
            var meter=game.stock.personal.FirstOrDefault(i=>i.key=="plant_meter");
            CheckCampaign(meter!=null,"fixture meter");
            if(testingDone)yield break;
            if(slot==2)
            {
                yield return Pair07("priced");
                var sale=new EarlyRequest{action="cart",shop=2,lines=new[]{new EarlyLine{id=meter.id,qty=1}}};
                yield return SendProbe07(sale,true);
                yield return Commit07(sale);
                yield return Pair07("repriced");
                if(testingDone)yield break;
            }
            if(slot==1)
            {
                long before=game.state.me.wallet;
                game.Inject07=true;
                yield return PressAt(550,230);
                yield return PressAt(1080,350);
                yield return PressAt(180,350);
                CheckCampaign(game.cart07.Count==2 && game.cart07.Any(l=>l.code=="2.tape") && game.cart07.Any(l=>l.id==meter.id),
                    "IMGUI populated mixed basket for repricing");
                if(testingDone)yield break;
                yield return PressAt(720,697);
                yield return Until(()=>game.request07?.action=="cart" && ProjectState07.quote?.op==game.request07.op &&
                    !string.IsNullOrEmpty(ProjectState07.quote.token),"IMGUI mixed basket priced");
                if(testingDone)yield break;
                var trade=game.request07;
                var q=ProjectState07.quote;
                Record07("before peer sale");
                yield return ShotCampaign("05-original");
                CheckCampaign(q.buy>0 && q.sell>0 && before==game.state.me.wallet && q.wallet==before-q.buy+q.sell,"mixed basket forecast without debit");
                yield return Pair07("priced");
                yield return Pair07("repriced");
                if(testingDone)yield break;
                yield return PressAt(720,697);
                yield return Until(()=>ProjectState07.quote?.op==trade.op && ProjectState07.quote.token!=q.token,"fresh quote after peer sale");
                if(testingDone)yield break;
                Record07("stale confirmation");
                CheckCampaign(!ProjectState07.quote.done && !string.IsNullOrEmpty(ProjectState07.quote.error) &&
                    game.state.me.wallet==before && game.stock.personal.Any(i=>i.id==meter.id),"stale consent refused without debit");
                CheckCampaign(q.buy!=ProjectState07.quote.buy && game.cart07.Count==2,"reprice keeps both rows and changes price");
                if(testingDone)yield break;
                q=ProjectState07.quote;
                yield return ShotCampaign("05-repriced");
                yield return PressAt(720,697);
                yield return Until(()=>ProjectState07.quote?.op==trade.op && ProjectState07.quote.done,"IMGUI accepts fresh total once");
                game.Inject07=false;
                if(testingDone)yield break;
                yield return Until(()=>game.state.me.wallet==q.wallet && game.stock.personal.All(i=>i.id!=meter.id),"mixed basket applied once");
                if(testingDone)yield break;
                int wires=Count07("wire",true);
                var swap=new EarlyRequest{action="cart",shop=2,lines=new[]{new EarlyLine{code="trade.swap-wire",qty=1,shared=true}}
                    .Concat(Inputs07(("fuse",2,false),("bolts",2,true))).ToArray()};
                yield return SendProbe07(swap,true);
                yield return Commit07(swap);
                if(testingDone)yield break;
                yield return Until(()=>Count07("wire",true)==wires+2,"two wire units after mixed-source barter");
                if(testingDone)yield break;
                game.Inject07=true;
                before=game.state.me.wallet;
                yield return OfferDetails07(2,"2.pass");
                if(testingDone)yield break;
                var pass=game.state.factions.contacts[2].offers.Single(a=>a.code=="2.pass");
                CheckCampaign(!pass.orderable && !string.IsNullOrWhiteSpace(pass.orderReason),"pass has no source and explains why");
                var prior=game.request07;
                yield return PressAt(1150,405);
                CheckCampaign(game.request07==prior && game.state.me.wallet==before && ProjectState07.orders.Length==0,
                    "unavailable order button cannot initiate payment");
                if(testingDone)yield break;
                yield return ShotCampaign("05-pass-unavailable");
                var unavailable=new EarlyRequest{action="order",shop=2,key="2.pass",qty=1,op=Guid.NewGuid().ToString("N")};
                Debug.Log("[UI07] direct sender checks server refusal "+JsonUtility.ToJson(unavailable));
                game.Send07(unavailable);
                yield return Until(()=>ProjectState07.quote?.op==unavailable.op,"server replies to unsupported order");
                if(testingDone)yield break;
                Record07("unsupported pass");
                CheckCampaign(!ProjectState07.quote.done && string.IsNullOrEmpty(ProjectState07.quote.token) &&
                    ProjectState07.quote.error=="Нет доступного источника поставки." &&
                    game.state.me.wallet==before && ProjectState07.orders.Length==0,"pass refused without advance or obligation");
                if(testingDone)yield break;
                yield return OfferDetails07(0,"0.wire");
                if(testingDone)yield break;
                var wire=game.state.factions.contacts[0].offers.Single(a=>a.code=="0.wire");
                CheckCampaign(wire.orderable && !string.IsNullOrWhiteSpace(wire.orderSource),"wire has an available supply source");
                if(testingDone)yield break;
                yield return PressAt(1150,405);
                yield return Until(()=>game.request07?.key=="0.wire" && ProjectState07.quote?.op==game.request07.op &&
                    !string.IsNullOrEmpty(ProjectState07.quote.token),"IMGUI wire order preview");
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==before && ProjectState07.orders.Length==0,"wire preview does not charge advance");
                yield return ShotCampaign("05-wire-preview");
                string orderOp=game.request07.op;
                yield return PressAt(720,697);
                yield return Until(()=>ProjectState07.quote?.op==orderOp && ProjectState07.quote.done,"IMGUI wire advance confirmed");
                if(testingDone)yield break;
                yield return Until(()=>ProjectState07.orders?.Length==1,"one personal supply order");
                if(testingDone)yield break;
                var o=ProjectState07.orders[0];
                Record07("wire order");
                CheckCampaign(o.key=="wire" && o.shop==0 && !string.IsNullOrWhiteSpace(o.source) &&
                    o.price==wire.price && o.price>0 && o.advance*4==o.price && o.due==o.price-o.advance &&
                    game.state.me.wallet==before-o.advance,"one quarter advance for sourced wire");
                if(testingDone)yield break;
                game.Open07("orders");
                yield return ShotCampaign("05-order");
                game.Inject07=true;
                yield return PressAt(1200,230);
                yield return Until(()=>game.window==Campaign.Window.Map && game.journalTab==5,"open orders in journal");
                if(testingDone)yield break;
                yield return ShotCampaign("06-journal");
                yield return UI01Key("Escape");
                yield return Until(()=>game.window!=Campaign.Window.Map,"escape leaves journal");
                if(testingDone)yield break;
                game.Inject07=false;
                game.Open07("needs");
                yield return SendProbe07(new EarlyRequest{action="need",key="bolts",purpose="Личное 707",qty=80,priority=2});
                yield return SendProbe07(new EarlyRequest{action="need",key="bolts",purpose="Общее 707",qty=90,priority=1,shared=true});
                string[] purposes={"Рецепт • Светильник","Рецепт • Монтажный набор","Обмен • Провод","Проект • Гараж"};
                foreach(string purpose in purposes)
                {
                    if(testingDone)yield break;
                    yield return SendProbe07(new EarlyRequest{action="need",key="bolts",purpose=purpose,qty=3,priority=1});
                }
                if(testingDone)yield break;
                EarlyNeed[] Personal()=>ProjectState07.needs.Where(n=>n.key=="bolts" && !n.shared).ToArray();
                CheckCampaign(Personal().Length==5 && Personal().Sum(n=>n.qty-n.missing)==Count07("bolts",false),
                    "five sender-specified purposes share one personal inventory");
                yield return SendProbe07(new EarlyRequest{action="need",key="bolts",purpose=purposes[0],qty=2,priority=3});
                if(testingDone)yield break;
                CheckCampaign(Personal()[0].purpose==purposes[0] && Personal()[0].missing==0 &&
                    Personal().Sum(n=>n.qty-n.missing)==Count07("bolts",false),"priority change redistributes remaining stock once");
                yield return ShotCampaign("07-needs");
                game.Open07("trade");
                game.Inject07=true;
                yield return PressAt(125,230);
                yield return ShotCampaign("07-needed-offer");
                game.Inject07=false;
                game.Open07("projects");
                var deposit=new EarlyRequest{action="fund",key="garage",id=Garage07.revision,wallet=1000};
                before=game.state.me.wallet;
                yield return SendProbe07(deposit,true);
                yield return Commit07(deposit);
                if(testingDone)yield break;
                yield return Until(()=>Garage07.paid==1000 && !Garage07.ready && game.state.me.wallet==before-1000,"partial deposit cannot build");
                yield return Pair07("partial");
                yield return Until(()=>Garage07.paid==0 && game.state.me.wallet==before,"peer cancellation restores deposit");
                if(testingDone)yield break;
                var fund=new EarlyRequest{action="fund",key="garage",id=Garage07.revision,wallet=15000,cash=25000,
                    lines=Inputs07(("bolts",2,false),("bolts",2,true),("wire",1,true),("fuse",1,true))};
                before=game.state.me.wallet;
                long cash=game.state.balance;
                yield return SendProbe07(fund,true);
                if(testingDone)yield break;
                CheckCampaign(game.state.me.wallet==before && game.state.balance==cash && Garage07.paid==0,"four-source preview without payment");
                yield return Commit07(fund);
                if(testingDone)yield break;
                yield return Until(()=>Garage07.ready && Garage07.paid==40000 && game.state.me.wallet==before-15000 &&
                    game.state.balance==cash-25000,"four sources charged once");
                if(testingDone)yield break;
            }
            else
            {
                yield return Pair07("partial");
                yield return Until(()=>Garage07.paid==1000 && !Garage07.ready,"peer sees incomplete project");
                if(testingDone)yield break;
                yield return SendProbe07(new EarlyRequest{action="cancel",key="garage",id=Garage07.revision});
                if(testingDone)yield break;
                yield return Until(()=>Garage07.ready && Garage07.paid==40000,"peer sees funded project",125);
                if(testingDone)yield break;
            }
            yield return Shared07();
            if(testingDone)yield break;
            File.WriteAllText(Path07("balance"+slot),$"{game.state.me.wallet}/{game.state.balance}/{Garage07.revision}");
            yield return ShotCampaign("09-funded");
        }
        IEnumerator Shared07()
        {
            yield return Until(()=>ProjectState07.needs?.Any(n=>n.purpose=="Общее 707" && n.shared)==true,"shared need visible");
            if(testingDone)yield break;
            CheckCampaign(ProjectState07.needs.Any(n=>n.purpose=="Личное 707" && !n.shared)==(slot==1) &&
                (ProjectState07.orders?.Length??0)==(slot==1?1:0),"personal needs and orders isolated");
        }
        IEnumerator Resume07()
        {
            yield return Shared07();
            if(testingDone)yield break;
            if(slot==1)
            {
                var order=ProjectState07.orders.Single();
                CheckCampaign(order.shop==0 && order.key=="wire" && !string.IsNullOrWhiteSpace(order.source) &&
                    order.advance*4==order.price && order.due==order.price-order.advance,"only sourced wire obligation persisted");
                if(testingDone)yield break;
            }
            if(game.page==Campaign.Page.Garage)
            {
                yield return ShotCampaign("10-garage");
                yield return PressAt(365,125);
                yield return null;
            }
            if(game.page!=Campaign.Page.Base || game.tab07!="projects")
            {
                Debug.Log("[UI07] garage navigation NOT_VERIFIED, open project tab via Campaign.Open07");
                game.Open07("projects");
            }
            else Debug.Log("[UI07] garage navigation opened project tab via IMGUI");
            long wallet=game.state.me.wallet,cash=game.state.balance;
            CheckCampaign(File.ReadAllText(Path07("balance"+slot))==$"{wallet}/{cash}/{Garage07.revision}" &&
                Garage07.ready && Garage07.paid==40000 && Garage07.parts.All(p=>p.qty==p.paid),"funds and materials survive restart");
            CheckCampaign(Garage07.near && Garage07.level==0,"prepared at garage");
            if(testingDone)yield break;
            var build=new EarlyRequest{action="build",key="garage",id=Garage07.revision,op=Guid.NewGuid().ToString("N")};
            yield return ShotCampaign("10-resume");
            yield return Pair07("race");
            if(testingDone)yield break;
            game.Send07(build);
            Debug.Log("[UI07] race "+JsonUtility.ToJson(build));
            yield return Until(()=>Garage07.seconds>0,"both see construction in progress",10);
            if(testingDone)yield break;
            Record07("building");
            yield return ShotCampaign("11-building");
            yield return WatchConstruction07(HubStop.Garage);
            if(testingDone)yield break;
            yield return Until(()=>Garage07.level==1 && Garage07.seconds==0,"one garage level complete",12);
            if(testingDone)yield break;
            CheckCampaign(game.state.me.wallet==wallet && game.state.balance==cash,"no second debit on completion");
            yield return ShotCampaign("12-built");
        }
    }
}

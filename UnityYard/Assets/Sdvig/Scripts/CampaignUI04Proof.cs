using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal void ProofTake04(int id,int revision,int version,string operation)
        {
            var json=JsonUtility.ToJson(new Request{type="loot",id=zone,text="take",rev=revision,
                stock=new Transfer{item=id,box=stock.box,ver=version,col=5,row=4,flip=true}});
            net.Send(json.Substring(0,json.Length-1)+",\"operationId\":\""+operation+"\"}");
            Debug.Log($"[UI04] {DateTime.UtcNow:O} {operation} actor={player.id} item={id} rev={revision} ver={version}");
        }
        internal void Disconnect04()=>net.Dispose();
        internal void PartnerProof04()=>StartAid04(player.prompt);
        internal float proofTooltip04=-1;
        internal void CompareProof04()=>compare04=true;
        internal bool SlowProof04()=>!movement.input.run && !movement.input.fire &&
            Math.Abs(movement.input.forward-.35f)<.001f;
        internal string PointerProof04()=>$"pressed={pressed04} drag={Drag04} hover={hover04} mouse={mouse} operation={Operation04}";
        internal void PreviewCare04(int item){patient=0;chosenZone=3;medicine04=item;trauma04=0;}
        internal bool HistoryShown08=>historyOpen04;
        internal int HistoryFilter08=>history04;
        internal bool OwnCare08=>patient==0;
        internal string CareGeometry08=>$"window={window} modern={Modern04} field={InField} scale={lastWindowScale} origin={windowOrigin} offset={windowOffset} viewport={WorkspaceRect}";
        internal bool Geometry04()
        {
            var cells=Gear04.Concat(Quick04).ToArray();
            return cells.All(r=>r.x>=0 && r.y>=0 && r.width>0 && r.height>0 && r.xMax<=1440 && r.yMax<=810) &&
                cells.Select((r,i)=>!cells.Skip(i+1).Any(s=>r.Overlaps(s))).All(ok=>ok);
        }
    }

    public sealed partial class YardCoop
    {
        IEnumerator MedicalHistory08(int supply)
        {
            if(slot==1)
            {
                yield return Until(()=>game.stock.treatmentHistory?.Count(e=>e.kind=="stabilize" && e.item>0)==1,
                    "one stabilization recorded for patient",12);
                if(testingDone)yield break;
            }
            yield return Pair07("care08-awake");
            if(testingDone)yield break;
            bool PrivateHistory()
            {
                var log=game.stock.treatmentHistory;
                if(log==null)return false;
                return slot==1?log.Count(e=>e.kind=="stabilize" && e.item==supply && e.area==3 && !e.bleeding)==1:
                    !log.Any(e=>e.kind=="stabilize" || e.item==supply);
            }
            if(slot==1)supply=int.Parse(File.ReadAllText(Path07("care08-supply")));
            CheckCampaign(PrivateHistory(),"patient receives matching aid record, medic does not receive patient history");
            if(testingDone)yield break;
            Debug.Log($"[UI08] care slot={slot} supply={supply} own entries={game.stock.treatmentHistory.Length} scripted Care open and IMGUI clicks");
            foreach(var entry in game.stock.treatmentHistory)Debug.Log("[UI08] own care "+JsonUtility.ToJson(entry));
            game.Open(Campaign.Window.Care);
            yield return null;
            if(!game.OwnCare08)yield return PressAt(1000,85);
            CheckCampaign(game.window==Campaign.Window.Care && game.OwnCare08 && !game.HistoryShown08,"own care starts on status");
            if(testingDone)yield break;
            game.Inject07=true;
            yield return ShotCampaign("care08-status");
            Debug.Log("[UI08] care content pointer (1050,581) "+game.CareGeometry08);
            yield return PressAt(1050,581);
            yield return Until(()=>game.HistoryShown08 && game.HistoryFilter08==0,"open own treatment history");
            if(testingDone)yield break;
            yield return ShotCampaign("care08-all");
            foreach(var filter in new[]{"zone","injuries","treatment","recovery","bleeding","all-again"})
            {
                int next=(game.HistoryFilter08+1)%6;
                yield return PressAt(1060,225);
                yield return Until(()=>game.HistoryShown08 && game.HistoryFilter08==next,"care filter "+filter);
                if(testingDone)yield break;
                yield return ShotCampaign("care08-"+filter);
            }
            yield return PressAt(1060,175);
            game.Inject07=false;
            yield return Until(()=>game.window==Campaign.Window.Care && !game.HistoryShown08,"history back to status");
            if(testingDone)yield break;
            CheckCampaign(PrivateHistory(),"filtering did not duplicate or expose treatment");
            if(testingDone)yield break;
            yield return ShotCampaign("care08-return");
            yield return Pair07("care08-end");
        }

        IEnumerator PairProof04()
        {
            var args=Environment.GetCommandLineArgs();
            bool replay=scenario.Contains("rejoin");
            int target=int.Parse(args[Array.IndexOf(args,"-target04")+1]);
            int box=int.Parse(args[Array.IndexOf(args,"-box04")+1]);
            var folder=Directory.GetParent(campaignFolder).Parent.FullName;
            string marker=Path.Combine(folder,"ready"+slot);
            string receipt=Path.Combine(campaignFolder,"take.txt");
            string op="pair04-"+slot;
            if(scenario.Contains("med"))
            {
                yield return Until(()=>InGame && !game.Loading && game.frame?.players?.Length==2 &&
                    game.player?.body!=null && game.stock!=null,"medical pair",30);
                if(testingDone)yield break;
                if(slot==1)
                {
                    yield return Until(()=>game.player.body.bleeding==4,"injured arm with bleeding");
                    yield return ShotCampaign("injured");
                    yield return Until(()=>game.player.body.bleeding==0 && game.player.body.state==0,"patient awake after aid",28);
                    if(testingDone)yield break;
                    yield return ShotCampaign("awake");
                    yield return MedicalHistory08(0);
                }
                else
                {
                    yield return Until(()=>game.player.prompt?.verb=="stabilize" && game.stock.partner?.canHelp==true,
                        "immediate aid available before examination");
                    if(testingDone)yield break;
                    var targetId=game.player.prompt.id;
                    var supply=game.stock.partner.supplyId;
                    int count=game.Find04(supply).qty;
                    game.Open(Campaign.Window.Care);
                    game.Loot04("assessment",other:targetId);
                    yield return new WaitForSecondsRealtime(.5f);
                    CheckCampaign(game.stock.partner.zones?.Length!=7,"assessment withholds diagnosis");
                    yield return ShotCampaign("assessment");
                    game.Loot04("inspectPartner",other:targetId);
                    yield return Until(()=>game.stock.partner?.zones?.Length==7 && game.stock.partner.known &&
                        game.stock.partner.zones[3]==30 && game.player.prompt?.verb=="stabilize","trained inspection");
                    if(testingDone)yield break;
                    yield return ShotCampaign("exam");
                    game.PartnerProof04();
                    yield return Until(()=>(game.Find04(supply)?.qty??0)==count-1,"single partner supply charge");
                    if(testingDone)yield break;
                    Trace("stabilized");
                    File.WriteAllText(Path07("care08-supply"),supply.ToString());
                    yield return MedicalHistory08(supply);
                }
                if(!testingDone)FinishCampaign();yield break;
            }
            if(scenario.Contains("base"))
            {
                yield return Until(()=>Ready && game!=null && !InGame && Station==0,"courtyard",20);
                if(testingDone)yield break;
                CommandToServer("base");
                yield return Until(()=>InGame && !game.Loading && game.stock?.zone==0 && game.stock.slots?.Length==17,"base stock",35);
                if(testingDone)yield break;
                game.Open(Campaign.Window.Pack);
                yield return ShotCampaign("base");
                CheckCampaign(game.Layout04=="base" && game.Geometry04() && game.stock.slots.All(s=>s.item>0),"base layout with 17 equipped slots");
                if(testingDone)yield break;
                var sample=game.stock.items.FirstOrDefault(i=>!i.known);
                CheckCampaign(sample!=null && sample.price==0 && sample.key=="unknown" && sample.estimateMax>sample.estimateMin,
                    "base unknown item redacted with valuation interval");
                if(testingDone)yield break;
                game.Card04(sample.id);
                yield return ShotCampaign("unknown");
                if(slot==1)
                {
                    game.Loot04("study",sample.id);
                    yield return Until(()=>game.Find04(sample.id)?.known==true,"study updates own card");
                    if(testingDone)yield break;
                    File.WriteAllText(Path.Combine(folder,"studied"),sample.id.ToString());
                }
                else
                {
                    yield return Until(()=>File.Exists(Path.Combine(folder,"studied")),"other player studied",20);
                    yield return new WaitForSecondsRealtime(.6f);
                    CheckCampaign(game.Find04(sample.id)?.known==false,"personal knowledge stays private");
                }
                if(testingDone)yield break;
                Trace("study");
                yield return ShotCampaign("study");
                FinishCampaign();yield break;
            }
            CheckCampaign(isolatedCampaignProof && walk.AutomatedInput && !Application.isBatchMode &&
                !args.Contains("-proofRT") && target>0 && box>0,"isolated pair with actual backbuffer");
            yield return Until(()=>InGame && !game.Loading && game.player!=null && game.frame.players.Length==2 &&
                game.stock?.box==box,"pair near fixture",40);
            if(testingDone)yield break;
            bool Own()=>game.stock.bag.Any(i=>i.id==target);
            void Trace(string phase)=>Debug.Log($"[UI04] {DateTime.UtcNow:O} {phase} slot={slot} actor={game.player?.id??slot} item={target} owned={Own()} stock="+JsonUtility.ToJson(game.stock));
            Trace("initial");
            if(replay)
            {
                CheckCampaign(bindings.Current.ownGrid==(slot==1?70:150) &&
                    bindings.Current.bindings.Single(b=>b.id=="use2").primary=="F8","grid and remap survived restart");
                if(testingDone)yield break;
                bool was=File.Exists(receipt);
                CheckCampaign(Own()==was,"reconnected winner matches first run");
                if(was)
                {
                    var pair=File.ReadAllText(receipt).Split(' ');
                    game.ProofTake04(target,int.Parse(pair[0]),int.Parse(pair[1]),op);
                }
                yield return new WaitForSecondsRealtime(2);
                Trace("replayed");
                CheckCampaign(Own()==was,"replayed transfer preserves owner");
                yield return ShotCampaign("rejoin");
                game.Open(Campaign.Window.Pack);
                yield return Until(()=>game.stock.search?.open==true && game.stock.items.Length>=3,"reopen persisted discoveries");
                if(testingDone)yield break;
                var ids=game.stock.items.Select(f=>f.id).ToArray();
                File.WriteAllText(Path.Combine(folder,"seen"+slot),"ok");
                yield return Until(()=>File.Exists(Path.Combine(folder,"seen"+(3-slot))),"both see remaining items",15);
                if(testingDone)yield break;
                if(slot==1)game.Search04("all");
                yield return Until(()=>game.stock.items.All(f=>f.id!=ids[0]),"first mass transfer completed",12);
                if(testingDone)yield break;
                if(slot==1)game.Search04("stop");
                yield return new WaitForSecondsRealtime(1.1f);
                Trace("interrupted");
                CheckCampaign(game.stock.search?.taking==false && game.stock.items.Select(f=>f.id).SequenceEqual(ids.Skip(1)) &&
                    game.stock.bag.Count(f=>f.id==ids[0])==(slot==1?1:0),"interrupted after exactly one, rest unchanged");
                if(testingDone)yield break;
                yield return ShotCampaign("interrupted");
                var pocketItem=game.stock.carriers.Single(c=>c.key=="jacket").children.First().id;
                game.DropToBag04(pocketItem,4,4,false);
                yield return Until(()=>game.stock.bag.Any(f=>f.id==pocketItem && f.col==4 && f.row==4)
                    && !game.stock.quick.Contains(pocketItem),"pocket to chosen bag cell clears binding",5);
                if(testingDone)yield break;
                var start=game.player.Pos;
                var tick=game.frame.time;
                int ammo=game.player.ammo,shots=game.player.shots;
                game.Look(0,0);
                for(int step=0;step<90 && game.stock.box==box;step++)
                {
                    game.Move(1,0,true,true);
                    if(!game.SlowProof04()){CheckCampaign(false,"pack movement clamp");yield break;}
                    yield return new WaitForSecondsRealtime(.06f);
                }
                game.Move(0,0,false,false);
                yield return new WaitForSecondsRealtime(.25f);
                Debug.Log($"[UI04] departure t={tick}->{game.frame.time} pos={start}->{game.player.Pos} ammo={ammo}->{game.player.ammo} shots={shots}->{game.player.shots} box={game.stock.box}");
                CheckCampaign(game.frame.time>tick && Vector3.Distance(start,game.player.Pos)>.5f &&
                    game.player.ammo==ammo && game.player.shots==shots && game.stock.box!=box &&
                    game.stock.items.Length==0 && game.Layout04=="own" && game.window==Campaign.Window.Pack,
                    "walk while open, no fire, loot hidden on departure");
                if(testingDone)yield break;
                yield return ShotCampaign("departure");
                game.Open(Campaign.Window.None);
                yield return ShotCampaign("field");
                FinishCampaign();yield break;
            }
            game.Open(Campaign.Window.Pack);
            yield return Until(()=>game.stock.search?.open==true,"opened common source");
            if(testingDone)yield break;
            CheckCampaign(game.stock.slots?.Length==17 && game.stock.slots.All(s=>s.item>0) && game.stock.quick?.Distinct().Count()==8 &&
                game.stock.quick.All(id=>id>0),"seventeen slots and eight distinct assignments");
            if(testingDone)yield break;
            yield return ShotCampaign("open");
            CheckCampaign(game.Layout04=="search" && game.Geometry04(),"search layout nonoverlapping 17 + 8");
            if(testingDone)yield break;
            Trace("open");
            game.Search04("close");
            yield return Until(()=>game.stock.search?.open==false && game.stock.items.Length==0,"closed hides source");
            if(testingDone)yield break;
            yield return ShotCampaign("own");
            CheckCampaign(game.Layout04=="own" && game.Geometry04(),"personal layout nonoverlapping 17 + 8");
            if(testingDone)yield break;
            var original=game.stock.quick.ToArray();
            for(int i=0;i<8;i++)
            {
                int id=original[i];
                int dest=(i+2)%8;
                var from=game.Cells04[id].center;
                var to=game.Quick04[dest].center;
                foreach(var kind in new[]{EventType.MouseDown,EventType.MouseDrag,EventType.MouseUp})
                {
                    proofPosition=kind==EventType.MouseDown?from:kind==EventType.MouseDrag?(from+to)/2:to;
                    proofClick=new Event{type=kind,button=0,clickCount=1};
                    yield return Until(()=>proofClick==null,"GUI "+kind,2);
                    Debug.Log($"[UI04] {kind} {id} at {proofPosition} "+game.PointerProof04());
                }
                yield return Until(()=>game.stock.quick[dest]==id,"drag binding "+(dest+1),3);
                if(testingDone)yield break;
            }
            CheckCampaign(game.stock.quick.Distinct().Count()==8,"all eight accessible after drag");
            if(testingDone)yield break;
            var jacket=game.stock.carriers.Single(c=>c.key=="jacket");
            game.Loot04("nest",original[0],jacket.id,col:3,row:1);
            yield return Until(()=>game.Find04(original[0])?.col==3 && game.Find04(original[0]).row==1,
                "move inside jacket retains ID and cell");
            if(testingDone)yield break;
            yield return ShotCampaign("pocket");
            game.OpenOptions04();
            yield return ShotCampaign("rules");
            CheckCampaign(game.Escape04(),"close inventory rules");
            if(testingDone)yield break;
            var profile=bindings.Draft();
            YardControls.Bind(profile,"use2",0,"F8");
            bindings.Apply(profile);
            yield return ShotCampaign("remap");
            game.proofHover=game.Cells04[original[0]].center;
            yield return Until(()=>game.proofTooltip04>=0,"tooltip appeared after hover",2);
            if(testingDone)yield break;
            CheckCampaign(game.proofTooltip04>=.25f,"tooltip delay seconds "+game.proofTooltip04);
            yield return ShotCampaign("tooltip");
            for(int i=0;i<8;i++)
            {
                game.proofHover=game.Cells04[original[i]].center;
                yield return UI01Key(bindings.Current.bindings.Single(b=>b.id=="use"+(i+1)).primary);
                yield return Until(()=>game.stock.quick[i]==original[i],"key binding "+(i+1),3);
                if(testingDone)yield break;
            }
            game.proofHover=null;
            yield return ShotCampaign("keybind");
            foreach(int i in new[]{0,2,4})game.Card04(game.stock.quick[i]);
            yield return ShotCampaign("cards");
            game.CompareProof04();
            yield return ShotCampaign("compare");
            CheckCampaign(game.Escape04(),"comparison closes first");
            CheckCampaign(game.Cards04==3 && game.Escape04() && game.Cards04==2 &&
                game.Escape04() && game.Escape04() && game.Cards04==0,"three instance cards close separately");
            if(testingDone)yield break;
            game.Inspect04(game.stock.tool.id);
            yield return ShotCampaign("inspect");
            CheckCampaign(game.Escape04(),"close weapon inspection");
            if(testingDone)yield break;
            game.Grid04(slot==1?70:150,false);
            yield return ShotCampaign("grid");
            var regular=bindings.Draft();
            var extreme=bindings.Draft();
            extreme.ui=slot==1?75:150;
            extreme.text=slot==1?80:200;
            bindings.Apply(extreme);
            yield return ShotCampaign("scale");
            CheckCampaign(game.Geometry04(),"slot geometry at extreme scale");
            bindings.Apply(regular);
            if(slot==1)
            {
                int med=game.stock.quick[1];
                game.Open(Campaign.Window.Care);
                game.PreviewCare04(med);
                yield return ShotCampaign("preview");
                game.PreviewCare04(0);
                yield return ShotCampaign("cancel");
                CheckCampaign(game.stock.quick[1]==med && game.player.body.zones[3]==30,"cancel kept supply and injury");
                if(testingDone)yield break;
                game.Open(Campaign.Window.None);
                yield return UI01Key("F8");
                yield return ShotCampaign("hud-quick");
                yield return Until(()=>game.stock.treatmentHistory?.Count(e=>e.item==med)==1 && game.stock.quick[1]==0,
                    "one charge and one treatment entry",15);
                if(testingDone)yield break;
                Trace("treated");
                game.Open(Campaign.Window.Care);
                yield return ShotCampaign("treated");
                game.Open(Campaign.Window.Pack);
            }
            game.Search04("open");
            yield return Until(()=>game.stock.search?.open==true,"reopen source");
            if(testingDone)yield break;
            game.Command("search",game.stock.zone,slot==1?"pack":"pockets",tile:box);
            yield return Until(()=>game.stock.items.Any(i=>i.id==target),"shared discovery of target",30);
            if(testingDone)yield break;
            yield return ShotCampaign("found");
            Trace("discovered");
            int rev=game.stock.rev,ver=game.stock.ver;
            game.ProofTake04(target,rev,ver+100,"invalid-"+slot);
            yield return new WaitForSecondsRealtime(.6f);
            CheckCampaign(!Own() && game.stock.items.Any(i=>i.id==target),"invalid transfer did not reserve or issue");
            if(testingDone)yield break;
            File.WriteAllText(marker,"ready");
            string gate=Path.Combine(folder,"go");
            yield return Until(()=>File.Exists(gate),"both clients ready",35);
            if(testingDone)yield break;
            game.ProofTake04(target,rev,ver,op);
            yield return Until(()=>Own() || game.stock.items.All(i=>i.id!=target),"race result",12);
            if(testingDone)yield break;
            Trace("result");
            if(Own())
            {
                var placed=game.stock.bag.Single(i=>i.id==target);
                CheckCampaign(placed.col==5 && placed.row==4 && placed.turned,"manual drop uses exact position");
                if(testingDone)yield break;
                File.WriteAllText(receipt,rev+" "+ver);
                game.Disconnect04();
            }
            else
            {
                CheckCampaign(game.stock.search.winners.Any(w=>w.item==target && w.section=="pack" && w.cell==2),
                    "winner retains third position in pack section");
                if(testingDone)yield break;
                yield return ShotCampaign("lost");
            }
            FinishCampaign();
        }
    }
}

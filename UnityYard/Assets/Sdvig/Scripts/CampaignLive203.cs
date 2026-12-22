using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll",EntryPoint="QueryPerformanceCounter")]
        static extern bool Counter203(out long ticks);
        static long Clock203()=>Counter203(out long ticks)?ticks:throw new InvalidOperationException("QPC unavailable");
        readonly bool live203Enabled=Array.IndexOf(Environment.GetCommandLineArgs(),"-live203")>=0;
        internal void Confirm203(int area,int ack,float speed,Vector3 position,Vector3? previous)
        {
            if(!live203Enabled || !isolatedCampaignProof || !previous.HasValue){motion.Confirm(area,ack,speed,position);return;}
            var pending=motion.Pending();
            motion.Confirm(area,ack,speed,position);
            var pendingAfter=motion.Pending();
            var delta=pendingAfter-pending;
            Debug.Log(FormattableString.Invariant($"[Motion203] qpc={Clock203()} zone={area} ack={ack} x={position.x:R} z={position.z:R} dx={delta.x:R} dz={delta.z:R}"));
        }
        internal void Applied203(int zone,float time,int ack,Vector3 server,Vector3 applied)
        {
            if(!live203Enabled || !isolatedCampaignProof)return;
            var pending=motion.Pending();
            Debug.Log(FormattableString.Invariant($"[Applied203] tick={Mathf.RoundToInt(time*30)} time={time:R} zone={zone} ack={ack} sx={server.x:R} sz={server.z:R} px={pending.x:R} pz={pending.z:R} ax={applied.x:R} az={applied.z:R}"));
        }
        internal void Camera203(int zone,float time,int ack,Vector3 player,Vector3 goal,Vector3 camera)
        {
            if(!live203Enabled || !isolatedCampaignProof)return;
            var lead=CameraLead;
            Debug.Log(FormattableString.Invariant($"[Camera203] tick={Mathf.RoundToInt(time*30)} time={time:R} zone={zone} ack={ack} ax={player.x:R} az={player.z:R} lx={lead.x:R} lz={lead.z:R} gx={goal.x:R} gz={goal.z:R} cx={camera.x:R} cz={camera.z:R}"));
        }
        string Inventory203()=>string.Join(",",game.stock.personal.Select(i=>$"{i.id}:{i.qty}").OrderBy(s=>s));
        string Ledger203()=>$"actor={game.state.me.id} world={socket.World} zone={game.state.me.zone} wallet={game.state.me.wallet} wins={game.state.me.progress.wins} stash={Inventory203()}";

        IEnumerator Installed204()
        {
            yield return Hub203();
            if(testingDone)yield break;
            var file=Path.Combine(campaignFolder,"installed-ledger.txt");
            var mix=walk.Mix;
            if(scenario=="install204")
            {
                yield return Until(()=>HubLot()!=null,"204 faction offer");
                if(testingDone)yield break;
                var lot=HubLot();
                long wallet=game.state.me.wallet;
                var before=HubPersonalIds();
                CheckCampaign(lot.open && lot.left>0 && lot.qty>0 && lot.price>0 && wallet>=lot.price,
                    "204 affordable starting offer");
                if(testingDone)yield break;
                game.OpenHubProofTrade();
                yield return Until(()=>game.page==Campaign.Page.Base && game.depot==Campaign.Depot.Trade,"204 faction desk");
                if(testingDone)yield break;
                game.Exchange("obtain",lot.id,slot:0,code:lot.code,quantity:lot.price,fromBox:-1);
                yield return Until(()=>HubStockReady() && game.state.me.wallet==wallet-lot.price &&
                    game.stock.personal.Where(i=>!before.Contains(i.id) && i.key==lot.key).Sum(i=>i.qty)==lot.qty,
                    "204 bought supplies in personal stash");
                if(testingDone)yield break;
                mix.Set(YardMix.Bus.Master,43);
                mix.SetMotion(21);
                mix.Save();
                File.WriteAllText(file,Ledger203());
            }
            else CheckCampaign(File.ReadAllText(file)==Ledger203(),"204 installed ledger after patch");
            if(testingDone)yield break;
            CheckCampaign(game.stock.personal.Any(i=>i.id>0 && i.qty>0) && mix.ProfileError==null &&
                File.Exists(mix.ProfilePath) && mix[YardMix.Bus.Master]==43 && mix.CameraMotion==21,
                "204 nonempty personal stash and applied settings");
            if(testingDone)yield break;
            Debug.Log("[Installed204] "+Ledger203());
            FinishCampaign();
        }

        IEnumerator Hub203()
        {
            yield return Until(()=>accepted && Ready && game!=null && (InGame || Station==0),"203 connected",24);
            if(testingDone)yield break;
            if(!InGame)yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && !game.Loading && game.state?.me?.zone==0 && HubStockReady(),"203 hub stock",18);
        }

        IEnumerator Reload203()
        {
            CheckCampaign(Application.isBatchMode && scenario is "ordinary-a" or "ordinary-b","203 isolated reload");
            if(testingDone)yield break;
            yield return Hub203();
            if(testingDone)yield break;
            var expected=File.ReadAllText(Path.Combine(campaignFolder,"expected203.txt")).Trim();
            CheckCampaign(Ledger203()==expected,"203 same ledger after restart");
            if(testingDone)yield break;
            Debug.Log("[LIVE203] reload "+Ledger203());
            yield return ShotCampaign("05-reload203");
            if(testingDone)yield break;
            var other=Path.Combine(Directory.GetParent(campaignFolder).Parent.FullName,
                scenario=="ordinary-a"?"b":"a","CampaignProof");
            IEnumerator Pair(string name)
            {
                File.WriteAllText(Path.Combine(campaignFolder,name),"ok");
                yield return Until(()=>File.Exists(Path.Combine(other,name)),name,45);
            }
            yield return Pair("203-loaded");
            if(testingDone)yield break;
            bool first=scenario=="ordinary-a";
            IEnumerator Travel(int region,int count)
            {
                var road=game.state.routes.Single(r=>r.id==region);
                long wallet=game.state.me.wallet;
                game.Command("travel",road.id);
                yield return Until(()=>!game.Loading && game.map?.region==region &&
                    game.frame?.players?.Length==count && game.state.me.wallet==wallet-road.price &&
                    (region!=1 || game.frame.targets.Any(t=>t.rival?.team==1 &&
                        Guid.TryParse(t.rival.persistentId,out var id) && id!=Guid.Empty)),"203 district "+region,35);
            }
            IEnumerator Leave()
            {
                game.Command("return",game.map.id);
                yield return Until(()=>!game.Loading && game.state.me.zone==0 && HubStockReady(),"203 back from patrol",24);
            }
            string Roster()=>string.Join(",",game.frame.targets.Where(t=>t.rival?.team==1)
                .Select(t=>t.rival.persistentId).OrderBy(id=>id));
            yield return Travel(1,2);
            if(testingDone)yield break;
            void Equipment(string phase)
            {
                foreach(var t in game.frame.targets.Where(t=>t.rival?.team==1))
                {
                    var g=t.rival.gear;
                    Debug.Log($"[Gear203] phase={phase} guid={t.rival.persistentId} target={t.id} weapon={g?.weapon??0} integrity={g?.integrity??0} pack={g?.pack??0} special={g?.special??0} ammo={t.rival.ammo}");
                }
            }
            IEnumerator Approach(string phase)
            {
                yield return FollowTrail(new Trail {points=new[]{new Vector2(first?256:258,476.5f)}});
                if(testingDone)yield break;
                var pair=game.frame.targets.Where(t=>t.rival?.team==1).ToArray();
                var centre=(pair[0].Pos+pair[1].Pos)*.5f;
                var direction=centre-game.player.Pos;
                game.Look(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,1.8f);
                yield return new WaitForSecondsRealtime(.18f);
                Debug.Log("[Approach203] "+phase);
            }
            yield return Approach("first");
            if(testingDone)yield break;
            Equipment("first");
            string group=Roster();
            Debug.Log($"[LIVE203] first zone={game.map.id} group={group}");
            yield return ShotCampaign("06-first203");
            yield return Pair("203-first");
            if(testingDone)yield break;
            if(!first)
            {
                yield return Leave();
                if(testingDone)yield break;
                yield return Travel(3,1);
            }
            if(testingDone)yield break;
            yield return Until(()=>game.frame?.players?.Length==1 &&
                game.state.team.Any(m=>m.id!=game.state.me.id && m.zone>0 && m.zone!=game.map.id),"203 separated",30);
            if(testingDone)yield break;
            Debug.Log($"[LIVE203] split actor={game.state.me.id} zone={game.map.id} region={game.map.region} visible={game.frame.players.Single().id}");
            yield return ShotCampaign("07-split203");
            yield return Pair("203-split");
            if(testingDone)yield break;
            yield return Leave();
            if(testingDone)yield break;
            yield return Pair("203-background");
            if(testingDone)yield break;
            yield return Until(()=>game.state.log?.Any(s=>s.StartsWith("Патруль вернулся с вылазки"))==true,"203 delivery in campaign log",75);
            if(testingDone)yield break;
            Debug.Log("[Report203] "+game.state.log.First(s=>s.StartsWith("Патруль вернулся с вылазки")));
            yield return Pair("203-reported");
            if(testingDone)yield break;
            yield return Travel(1,2);
            if(testingDone)yield break;
            Equipment("again");
            CheckCampaign(group==Roster(),"203 persistent patrol");
            if(testingDone)yield break;
            Debug.Log($"[LIVE203] again group={Roster()}");
            Debug.Log($"[LIVE203] encounter world={socket.World} actor={game.state.me.id} zone={game.map.id} players={string.Join(",",game.frame.players.Select(a=>a.id).OrderBy(id=>id))}");
            foreach(var t in game.frame.targets.Where(t=>t.rival?.team==1))
                Debug.Log(FormattableString.Invariant($"[LIVE203] patrol id={t.id} hp={t.hp} x={t.x:R} z={t.z:R}"));
            yield return Approach("again");
            if(testingDone)yield break;
            yield return ShotCampaign("08-encounter203");
            if(!testingDone)yield return Pair("203-seen");
            if(!testingDone)FinishCampaign();
        }
        // Called after the ordinary run and the last probe, before FinishCampaign.
        IEnumerator Live203(bool first,int who,int peer,string peerFolder)
        {
            if(!live203Enabled)yield break;
            CheckCampaign(Application.isBatchMode && isolatedCampaignProof && campaignMeasure!=null &&
                File.Exists(Path.Combine(campaignMeasureDirectory,"measure.complete")) &&
                InGame && HubStockReady() && game.state.me.zone==0 && game.state.me.id==who,"203 isolated measured hub");
            if(testingDone)yield break;
            var world=socket.World;
            var original=socket;
            var wallet=game.state.me.wallet;
            var wins=game.state.me.progress.wins;
            var items=Inventory203();
            IEnumerator Sync203(string phase)
            {
                File.WriteAllText(Path.Combine(campaignFolder,phase),phase);
                yield return Until(()=>File.Exists(Path.Combine(peerFolder,phase)),phase,30);
            }
            yield return Sync203("203-window-closed");
            if(testingDone)yield break;
            if(first)
            {
                Debug.Log($"[LIVE203] cut actor={who} world={world} qpc={Clock203()}");
                original.Dispose();
                yield return Until(()=>socket!=original,"203 old socket dropped",8);
                if(!testingDone)yield return Hub203();
                if(testingDone)yield break;
            }
            yield return Sync203("203-connected");
            if(testingDone)yield break;
            yield return Until(()=>InGame && game.state.team.Any(m=>m.id==peer && m.zone==0) &&
                HubStockReady(),"203 team back in hub");
            if(testingDone)yield break;
            CheckCampaign(accepted && !socket.Closed && (first || socket==original) && socket.World==world &&
                game.state.me.id==who && game.state.me.zone==0 && game.state.me.wallet==wallet &&
                game.state.me.progress.wins==wins &&
                items==Inventory203(),
                "203 identity, wallet, wins and stash retained");
            if(testingDone)yield break;
            Debug.Log($"[LIVE203] restored actor={who} peer={peer} world={world} zone=0 wallet={wallet} wins={wins} stash={items}");
            File.WriteAllText(Path.Combine(campaignFolder,"ledger203.txt"),Ledger203());
            yield return ShotCampaign("04-live203-restored");
            if(!testingDone)yield return Sync203("203-shot");
        }
    }
}

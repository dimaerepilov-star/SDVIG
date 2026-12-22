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
        static string PatrolTrial(string name)=>name switch
        {
            "patrol-aid-complete-a" or "patrol-aid-complete-b"=>"aid-complete",
            "patrol-aid-cancel-a" or "patrol-aid-cancel-b"=>"aid-cancel",
            "patrol-cover-a" or "patrol-cover-b"=>"cover",
            "patrol-surrender-a" or "patrol-surrender-b"=>"surrender",
            _=>null
        };

        IEnumerator PatrolTrialTrigger(int actor,Vector3 point,string action)
        {
            PatrolProofLook(point);
            Debug.Log(FormattableString.Invariant($"[L202] input actor={actor} action={action} time={game.frame.time:F4} shots={game.player.shots} hits={game.player.hits}"));
            game.Move(0,0,false,true);
            yield return new WaitForSecondsRealtime(.095f);
            game.Move(0,0,false,false);
        }

        IEnumerator RunPatrolTrial(OrdinaryRun run,Sector map,string trial)
        {
            bool cancel=trial=="aid-cancel", surrender=trial=="surrender", cover=trial=="cover";
            IEnumerator Walk(params Vector2[] steps)=>FollowTrail(new Trail {points=steps});
            Target Npc(int id)=>game.frame?.targets?.FirstOrDefault(t=>t.id==id && t.hp>0 && t.rival is {team:1});

            StartCoroutine(WatchPatrolContact(map.id,run.Actor));
            int x=run.First?(cover?116:surrender?107:106):109, z=run.First?(cover?230:cancel?220:238):246;
            if(cover && !run.First)
            {
                yield return Until(()=>File.Exists(Path.Combine(run.PeerFolder,"cover-first-in-position")),
                    "cover: A in position before B crosses",45);
                if(testingDone)yield break;
            }
            yield return Walk(new Vector2(125,game.player.z),new Vector2(125,248.8f),new Vector2(x,248.8f),new Vector2(x,z));
            if(testingDone)yield break;
            if(cover && run.First)File.WriteAllText(Path.Combine(campaignFolder,"cover-first-in-position"),"ready");
            yield return OrdinaryBarrier(run,"patrol-trial-ready");
            if(testingDone)yield break;
            if(surrender)
            {
                yield return Until(()=>game.frame?.time>=110,"surrender: approach window",135);
                if(testingDone)yield break;
                yield return FollowTrail(new Trail {points=new[]{new Vector2(x,run.First?227:228)}},walkOnly:true);
                if(testingDone)yield break;
                yield return OrdinaryBarrier(run,"surrender-observers-ready");
                if(testingDone)yield break;
            }

            int pulses=0, captured=0;
            float next=cancel?94:100;
            bool interrupt=false, coverShot=false;
            bool ObserverReady(Target target)
            {
                var eye=PatrolProofEye;
                var other=game.frame.players.FirstOrDefault(p=>p.id!=run.Actor && p.down<=0);
                if(other==null || (target.Pos-eye).sqrMagnitude>=15.8f*15.8f || !game.PatrolProofClear(eye,target.Pos))return false;
                var otherEye=other.Pos+Vector3.up*(other.stance==1?1.13f:1.55f);
                return (target.Pos-otherEye).sqrMagnitude<15.8f*15.8f && game.PatrolProofClear(otherEye,target.Pos);
            }
            while(!testingDone && game.map?.id==map.id && game.frame is {time:<160} && game.player is {down:<=0})
            {
                var lead=Npc(1);
                var helper=Npc(2);
                bool assisting=helper?.rival.mode=="assist";
                var focus=assisting || cover?helper:lead;
                if(focus!=null && game.PatrolProofClear(PatrolProofEye,focus.Pos))PatrolProofLook(focus.Pos);
                if(run.First && cancel && assisting && !interrupt && pulses==1 && game.player.ammo>0)
                {
                    var ray=helper.Pos-PatrolProofEye;
                    var point=helper.Pos-Vector3.Cross(Vector3.up,ray).normalized*.92f;
                    if(game.PatrolProofClear(PatrolProofEye,point))
                    {
                        interrupt=true;
                        yield return PatrolTrialTrigger(run.Actor,point,"interrupt");
                        continue;
                    }
                }
                if(run.First && !cover && lead?.rival is {surrendered:false} && pulses<(surrender?4:1) &&
                    game.frame.time>=next && game.player.ammo>0 && (!surrender || pulses>0 || ObserverReady(lead)))
                {
                    var point=lead.Pos-Vector3.up*.43f;
                    var diff=point-PatrolProofEye;
                    float range=surrender?25:cancel?29:28;
                    if(diff.x*diff.x+diff.z*diff.z<=range*range && game.PatrolProofClear(PatrolProofEye,point))
                    {
                        pulses++;
                        next=game.frame.time+.70f;
                        yield return PatrolTrialTrigger(run.Actor,point,"wound");
                        if(surrender && pulses==4 && game.player is {down:<=0})
                        {
                            yield return FollowTrail(new Trail {points=new[]{new Vector2(107,229.9f)}},walkOnly:true);
                            if(testingDone)yield break;
                        }
                        continue;
                    }
                }
                if(cover && !coverShot && helper?.rival.mode=="cover")
                {
                    coverShot=true;
                    PatrolProofLook(helper.Pos);
                    yield return ShotCampaign("01-cover-frame");
                }
                if(lead?.rival is {surrendered:true,gesture:>.1f} pose && lead.rival.reaction=="surrender" && pose.sequence!=captured)
                {
                    var eye=PatrolProofEye;
                    float range=Vector3.Distance(eye,lead.Pos);
                    bool clear=game.PatrolProofClear(eye,lead.Pos);
                    var viewport=walk.view.WorldToViewportPoint(lead.Pos);
                    bool visible=viewport.z>0 && viewport.x is >=0 and <=1 && viewport.y is >=0 and <=1;
                    if(range<16 && clear && visible && game.PatrolProofAvatar(lead.id)=="unarmed")
                    {
                        captured=pose.sequence;
                        Debug.Log(FormattableString.Invariant($"[L202] surrender-view actor={run.Actor} time={game.frame.time:F4} npc={lead.id} sequence={pose.sequence} cache={pose.surrenderCache} distance={range:F2} clear={clear} viewport={visible} avatar=unarmed"));
                        yield return ShotCampaign("01-surrender-in-event",lead.id,pose.sequence);
                    }
                }
                yield return null;
            }
            if(testingDone)yield break;
            if(game.map?.id!=map.id || game.player==null)
            {
                CheckCampaign(false,"patrol trial lost its live player or district");
                yield break;
            }
            Debug.Log($"[L202] result actor={run.Actor} trial={trial} shots={game.player.shots} hits={game.player.hits} inEvent={captured} down={game.player.down>0}");
            yield return ShotCampaign("02-patrol-trial-observation");
        }
    }
}

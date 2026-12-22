using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class SectorView
    {
        internal bool PatrolProofClear(Vector3 from,Vector3 to,int[] open)=>!VoiceBlocked(from,to,open);

        internal string PatrolProofAvatar(int id)
        {
            if(!actors.TryGetValue(-1-id,out var v) || !v.active)return "absent";
            if(v.resting)return "down";
            if(v.disarmed)return v.spared?"spared":"unarmed";
            return $"{v.avatar.Stance}:{v.avatar.Motion}";
        }
    }

    internal sealed partial class Campaign
    {
        internal bool PatrolProofClear(Vector3 from,Vector3 to)=>view.PatrolProofClear(from,to,frame.openGates);
        internal string PatrolProofAvatar(int id)=>view.PatrolProofAvatar(id);
    }

    public sealed partial class YardCoop
    {
        internal bool PatrolContactProof=>scenario is "patrol-a" or "patrol-b" || PatrolTrial(scenario)!=null;

        Vector3 PatrolProofEye=>game.player.Pos+Vector3.up*(game.player.stance==1?1.13f:1.55f);

        void PatrolProofLook(Vector3 point)
        {
            var ray=point-PatrolProofEye;
            game.Look(Mathf.Atan2(ray.x,ray.z)*Mathf.Rad2Deg,
                -Mathf.Atan2(ray.y,new Vector2(ray.x,ray.z).magnitude)*Mathf.Rad2Deg);
        }

        IEnumerator WatchPatrolContact(int map,int actor)
        {
            var previous=new Dictionary<int,string>();
            while(!testingDone && game.map?.id==map)
            {
                var frame=game.frame;
                if(frame?.targets!=null && game.player!=null)
                    foreach(var target in frame.targets)
                    {
                        if(target.rival is not {team:>0} pose)continue;
                        var eye=PatrolProofEye;
                        var p=walk.view.WorldToViewportPoint(target.Pos);
                        bool inView=p.z>0 && p.x is >=0 and <=1 && p.y is >=0 and <=1;
                        bool clear=game.PatrolProofClear(eye,target.Pos);
                        float range=Vector3.Distance(eye,target.Pos);
                        string avatar=game.PatrolProofAvatar(target.id);
                        string state=$"{pose.mode}/{pose.sequence}/{target.hp}/{pose.surrenderCache}/{inView}/{clear}/{range<16}/{avatar}";
                        if(previous.TryGetValue(target.id,out var last) && last==state)continue;
                        previous[target.id]=state;
                        Debug.Log(FormattableString.Invariant($"[G202] pose actor={actor} time={frame.time:F2} id={target.id} team={pose.team} mode={pose.mode} sequence={pose.sequence} reaction={pose.reaction} gesture={pose.gesture:F2} hp={target.hp} ammo={pose.ammo} charge={target.charge:F2} cache={pose.surrenderCache} x={target.x:F2} z={target.z:F2} distance={range:F2} clear={clear} viewport={inView} avatar={avatar}"));
                    }
                yield return null;
            }
        }

        IEnumerator PatrolTrigger(int actor,Vector3 point,string action)
        {
            int shots=game.player.shots,hits=game.player.hits,ammo=game.player.ammo;
            PatrolProofLook(point);
            game.Move(0,0,false,true);
            yield return new WaitForSecondsRealtime(.095f);
            game.Move(0,0,false,false);
            yield return new WaitForSecondsRealtime(.65f);
            if(game.player is not {} player || game.frame is not {} frame)
            {
                Debug.Log($"[G202] trigger actor={actor} action={action} result=frame-unavailable");
                yield break;
            }
            Debug.Log(FormattableString.Invariant($"[G202] trigger actor={actor} action={action} time={frame.time:F2} shots={player.shots-shots} hits={player.hits-hits} ammo={ammo}->{player.ammo}"));
        }

        IEnumerator ContactPatrol(OrdinaryRun run,Sector map)
        {
            IEnumerator Walk(params Vector2[] steps)=>FollowTrail(new Trail {points=steps});
            StartCoroutine(WatchPatrolContact(map.id,run.Actor));
            // Wait by the southern road, where this ordinary patrol delivers its own cargo.
            yield return Walk(new Vector2(125,game.player.z),new Vector2(125,248.8f),
                new Vector2(run.First?106:109,248.8f),new Vector2(run.First?106:109,run.First?238:246));
            if(testingDone)yield break;
            yield return OrdinaryBarrier(run,"patrol-observers-ready");
            if(testingDone)yield break;
            bool fired=false,contact=false,attemptedWound=false,attemptedInterrupt=false;
            float firedAt=0;
            float end=Time.unscaledTime+165;
            while(!testingDone && game.map?.id==map.id && Time.unscaledTime<end && game.player.down<=0)
            {
                var lead=game.frame.targets.Where(t=>t.hp>0 && t.rival is {team:1,surrendered:false} && t.z>220)
                    .OrderBy(t=>(t.Pos-PatrolProofEye).sqrMagnitude).FirstOrDefault();
                if(lead!=null)PatrolProofLook(lead.Pos);
                if(lead!=null && run.First && !fired && game.player.ammo>0)
                {
                    var eye=PatrolProofEye;
                    var ray=lead.Pos-eye;
                    var offset=lead.Pos+Vector3.Cross(Vector3.up,ray).normalized*.95f;
                    if(ray.sqrMagnitude is >289 and <529 && game.PatrolProofClear(eye,offset))
                    {
                        fired=true;
                        firedAt=game.frame.time;
                        Debug.Log(FormattableString.Invariant($"[G202] attempt actor={run.Actor} time={game.frame.time:F2} target={lead.id} hp={lead.hp} distance={ray.magnitude:F2} offset=.95"));
                        yield return PatrolTrigger(run.Actor,offset,"near-miss");
                    }
                }
                if(run.First && fired && game.player.ammo>0 && game.frame.time>firedAt+2)
                {
                    var helper=game.frame.targets.FirstOrDefault(t=>t.hp>0 && t.rival is {team:1,mode:"assist"});
                    if(helper!=null && !attemptedInterrupt)
                    {
                        var ray=helper.Pos-PatrolProofEye;
                        var offset=helper.Pos+Vector3.Cross(Vector3.up,ray).normalized*.95f;
                        if(ray.sqrMagnitude is >9 and <529 && game.PatrolProofClear(PatrolProofEye,offset))
                        {
                            attemptedInterrupt=true;
                            yield return PatrolTrigger(run.Actor,offset,"interrupt-assistance");
                        }
                    }
                    if(lead!=null && !attemptedWound && game.frame.time>firedAt+4)
                    {
                        var point=lead.Pos-Vector3.up*.42f;
                        if((point-PatrolProofEye).sqrMagnitude<529 && game.PatrolProofClear(PatrolProofEye,point))
                        {
                            attemptedWound=true;
                            yield return PatrolTrigger(run.Actor,point,"contact");
                        }
                    }
                }
                if(lead?.rival is {mode:"flinch" or "listen" or "cover" or "aim" or "shoot" or "hunt"})contact=true;
                if(contact && (game.frame.time>142 || game.player.health<60))break;
                yield return null;
            }
            if(testingDone)yield break;
            Debug.Log($"[G202] observed actor={run.Actor} candidateShot={fired} contactPose={contact} attemptedWound={attemptedWound} attemptedInterrupt={attemptedInterrupt} down={game.player.down>0}");
            yield return ShotCampaign("01-patrol-observation");
        }
    }
}

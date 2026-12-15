using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        bool orbitProof;
        YardAvatar gaitActor;
        IEnumerator CadenceProof()
        {
            yield return HomeWalk(.16f,8.3f);
            if(testingDone)yield break;
            hidden=orbitProof=true;
            Time.captureFramerate=30;
            foreach(var test in new[]{("walk",1.75f,0),("run",4.2f,0),("run",6.51f,0),("sneak",1.26f,1),("crawl",.756f,2)})
            {
                var (state,speed,posture)=test;
                var p=own.Position+Vector3.forward*3-Vector3.right*(speed*1.1f);
                gaitActor=new YardAvatar(prefab,6,2,p,90,true);
                var actor=gaitActor;
                void Sync(bool move)=>actor.Sync(p,90,move,speed>6,false,true,false,false,posture:posture);
                Sync(false);
                if(posture>0)yield return new WaitForSecondsRealtime(1.15f);
                float phase=0,start=0;
                for(int frame=0;frame<=48;frame++)
                {
                    // Send 15 Hz positions through the normal visual interpolation.
                    if(frame%2==0){p+=Vector3.right*(speed/15);Sync(true);}
                    actor.Render(1f/30);
                    yield return new WaitForEndOfFrame();
                    if(frame!=18)continue;
                    phase=actor.Rig.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    start=actor.Position.x;
                }
                var clip=actor.Rig.GetCurrentAnimatorStateInfo(0);
                float loops=clip.normalizedTime-phase;
                float distance=actor.Position.x-start;
                float expected=distance/YardGait.Metres(state);
                CheckCampaign(clip.IsName("Base Layer."+state) && Mathf.Abs(loops-expected)<.09f,
                    $"cadence {state} {distance:F3}m, {loops:F3} loops, expected {expected:F3}, clip {YardGait.Duration(actor.Rig,state):F3}s");
                if(testingDone)yield break;
                actor.Rig.speed=0;
                yield return ShotCampaign("173-"+state+"-"+Mathf.RoundToInt(speed*100));
                actor.Release();
                gaitActor=null;
            }
            Time.captureFramerate=0;
            hidden=orbitProof=false;
            FinishCampaign();
        }
        Vector3? fallenFocus;
        IEnumerator FallenProof()
        {
            yield return HomeWalk(.16f,8.3f);
            if(testingDone)yield break;
            var center=own.Position+Vector3.forward*2.15f;
            fallenFocus=center;
            hidden=orbitProof=true;
            var pair=new YardAvatar[2];
            for(int i=0;i<2;i++)
            {
                var p=center+Vector3.right*(i==0?-.92f:.92f);
                var actor=pair[i]=new YardAvatar(prefab,i==0?4:7,2+i,p,0,true);
                actor.Sync(p,0,true,true,false,true,i==0,i==1,lifeless:true);
                actor.Render(.03f);
            }
            yield return ShotCampaign("172-fallen");
            var contact=new Mesh();
            foreach(var actor in pair)
            {
                var head=System.Array.Find(actor.Rig.GetComponentsInChildren<Transform>(),t=>t.name.EndsWith("Head",System.StringComparison.Ordinal));
                CheckCampaign(!actor.Rig.enabled && actor.Motion=="fallen" && head.position.y-actor.Position.y<.35f,"fallen head below prone eye");
                float lowest=float.PositiveInfinity;
                foreach(var layer in actor.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(!layer.enabled)continue;
                    layer.BakeMesh(contact);
                    contact.GetVertices(samples);
                    foreach(var vertex in samples)lowest=Mathf.Min(lowest,layer.transform.TransformPoint(vertex).y-actor.Position.y);
                }
                CheckCampaign(Mathf.Abs(lowest)<.005f,"fallen mesh floor contact "+lowest);
                actor.Sync(actor.Position,0,false,false,false,true,false,false);
            }
            Destroy(contact);
            yield return new WaitForSecondsRealtime(1.16f);
            foreach(var actor in pair)
            {
                actor.Sync(actor.Position,0,false,false,false,true,false,false);
                actor.Render(.2f);
                var head=System.Array.Find(actor.Rig.GetComponentsInChildren<Transform>(),t=>t.name.EndsWith("Head",System.StringComparison.Ordinal));
                CheckCampaign(actor.Rig.enabled && actor.Motion=="idle" && head.position.y-actor.Position.y>1.3f,"revived rig stands");
                actor.Release();
            }
            fallenFocus=null;
            hidden=orbitProof=false;
            FinishCampaign();
        }
        float sideView=-1;
        Mesh footCheck;
        float minSole=1,maxKnee=-1;
        float lastHead,fastestHead;
        int lastLegFrame=-2;
        int legFrames;
        readonly System.Collections.Generic.List<Vector3> samples=new System.Collections.Generic.List<Vector3>();
        void InspectPose()
        {
            if(own.Motion is not ("lie" or "rise" or "liefull" or "risefull" or "lower" or "stand" or "crawl" or "sneak"))return;
            if(!footCheck)footCheck=new Mesh();
            var actor=own.Root.GetComponent<YardWorker>();
            var skin=actor.IsForeman?actor.foreman:actor.skin;
            skin.BakeMesh(footCheck);
            footCheck.GetVertices(samples);
            foreach(var v in samples)minSole=Mathf.Min(minSole,skin.transform.TransformPoint(v).y-own.Position.y);
            var bones=skin.bones;
            float head=System.Array.Find(bones,b=>b && b.name.EndsWith("Head",System.StringComparison.Ordinal)).position.y-own.Position.y;
            if(lastLegFrame==Time.frameCount-1)
                fastestHead=Mathf.Max(fastestHead,Mathf.Abs(head-lastHead)/Mathf.Max(Time.unscaledDeltaTime,1f/60f));
            lastHead=head;
            lastLegFrame=Time.frameCount;
            foreach(string prefix in new[]{"Left","Right"})
            {
                float Y(string n)=>System.Array.Find(bones,b=>b && b.name.EndsWith(prefix+n,System.StringComparison.Ordinal)).position.y;
                maxKnee=Mathf.Max(maxKnee,Y("Leg")-Y("UpLeg"));
            }
            legFrames++;
        }
        void StudyMotion()
        {
            if(gaitActor!=null)
            {
                var anchor=gaitActor.Position+Vector3.up*(gaitActor.Stance==2?.32f:.89f);
                var fromSide=anchor+new Vector3(.65f,.56f,-2.62f);
                walk.view.transform.SetPositionAndRotation(fromSide,Quaternion.LookRotation(anchor-fromSide));
                return;
            }
            if(fallenFocus is Vector3 center)
            {
                var camera=center+new Vector3(0,2.65f,-1.47f);
                walk.view.transform.SetPositionAndRotation(camera,Quaternion.LookRotation(center-camera));
                return;
            }
            InspectPose();
            var focus=own.Position+Vector3.up*.99f;
            focus.y=1.235f;
            var from=focus+new Vector3(sideView*3.68f,.275f,-.88f);
            walk.view.transform.SetPositionAndRotation(from,Quaternion.LookRotation(focus-from));
        }

        // Interrupt both halves of a change, including the direct stand-to-prone clip.
        IEnumerator ReversePoses()
        {
            sideView=1;
            if(!recording)
            {
                yield return Shortcut(KeyCode.N);
                yield return Until(()=>own.IsForeman,"second model");
            }
            yield return new WaitForSecondsRealtime(.41f);
            foreach(var step in new[]{(KeyCode.Z,2,.15f),(KeyCode.Z,0,.37f),(KeyCode.Z,2,.5f),
                (KeyCode.C,1,.17f),(KeyCode.Z,2,.86f),(KeyCode.C,1,.36f),(KeyCode.C,0,1.14f)})
            {
                yield return Shortcut(step.Item1);
                yield return Until(()=>self.stance==step.Item2,"quick stance "+step.Item2);
                if(testingDone)yield break;
                yield return new WaitForSecondsRealtime(step.Item3);
            }
            yield return Until(()=>own.Motion=="idle","reversed transitions settle");
            if(!recording)
            {
                yield return Shortcut(KeyCode.N);
                yield return Until(()=>!own.IsForeman,"return to worker");
            }
        }

        IEnumerator MotionProof()
        {
            yield return HomeWalk(.16f,8.3f);
            if(testingDone)yield break;
            heading=0;tilt=5;hidden=orbitProof=true;
            if(scenario=="moves-film")
            {
                Time.captureFramerate=30;Application.targetFrameRate=30;recording=true;
                StartCoroutine(CaptureCampaign());
            }
            IEnumerator Capture(string name,float delay)
            {
                yield return new WaitForSecondsRealtime(delay);
                if(!recording)yield return ShotCampaign(name);
            }
            float BoneY(string name)=>System.Array.Find(own.Rig.GetComponentsInChildren<Transform>(),
                t=>t.name.EndsWith(name,System.StringComparison.Ordinal)).position.y-own.Position.y;
            bool Height(string key,float low,float high)
            {
                float h=BoneY("Head"),foot=BoneY("LeftFoot");
                CheckCampaign(h>low && h<high && foot>-.045f && foot<(key=="jump"?.91f:.33f),
                    $"{key} bones head={h:0.000} foot={foot:0.000}");
                return !testingDone;
            }
            yield return Capture("160-standing",.58f);
            if(!Height("standing",1.38f,1.66f))yield break;
            yield return Shortcut(KeyCode.Space);
            yield return Until(()=>self.air && self.y>.4f && own.Motion=="jump","jump replicated");
            yield return Capture("161-jump",.036f);
            if(!Height("jump",1.21f,1.62f))yield break;
            yield return Until(()=>!self.air && own.Motion=="land","landed");
            yield return Capture("162-landed",.39f);
            yield return Shortcut(KeyCode.C);
            yield return Until(()=>own.Motion=="crouch" && self.stance==1,"crouch");
            yield return Capture("163-crouch",.64f);
            if(!Height("crouch",.86f,1.29f))yield break;
            campaignForward=1;
            yield return Until(()=>own.Motion=="sneak","low walk");
            yield return Capture("164-sneak",.64f);
            yield return new WaitForSecondsRealtime(.46f);
            campaignForward=0;
            yield return Shortcut(KeyCode.Z);
            yield return Until(()=>own.Motion=="prone" && self.stance==2,"prone");
            yield return Capture("165-prone",.64f);
            if(!Height("prone",.21f,.55f))yield break;
            campaignForward=1;
            yield return Until(()=>own.Motion=="crawl","crawl");
            yield return Capture("166-crawl",.64f);
            yield return new WaitForSecondsRealtime(1.15f);
            campaignForward=0;
            yield return Shortcut(KeyCode.Z);
            yield return Until(()=>own.Motion=="idle" && self.stance==0,"stand again");
            yield return Capture("167-standing",.78f);
            yield return ReversePoses();
            if(footCheck)Destroy(footCheck);
            Debug.Log($"[Campaign] observed {legFrames} frames, lowest vertex {minSole:0.000} m, knee {maxKnee:0.000} m, head speed {fastestHead:0.00} m/s");
            CheckCampaign(legFrames>=25 && minSole>-.004f && maxKnee<.172f && fastestHead<6.2f,
                $"checked {legFrames} transition frames, lowest vertex {minSole:0.000} m, max knee above hip {maxKnee:0.000} m");
            if(testingDone)yield break;
            if(recording)
            {
                recording=false;
                yield return Until(()=>filmClosed,"motion film");
            }
            orbitProof=hidden=false;
            yield return Shortcut(KeyCode.V);
            yield return Shortcut(KeyCode.Z);
            yield return Until(()=>firstPerson && own.Eye<.49f,"yard first person low camera");
            yield return ShotCampaign("168-ground");
            yield return Shortcut(KeyCode.Space);
            yield return Until(()=>!self.air && self.stance==0 && own.Eye>1.55f,"Space rises from prone");
            yield return Shortcut(KeyCode.V);
            yield return HomeWalk(0,0);
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.stock!=null,"base after moving");
            if(testingDone)yield break;
            yield return Contract("sorting");
            if(testingDone)yield break;
            int shots=game.player.shots;
            game.Look(0,0);
            yield return Shortcut(KeyCode.C);
            yield return Until(()=>game.player.stance==1 && walk.view.transform.position.y<1.22f,"low camera in sector");
            yield return ShotCampaign("169-low");
            yield return Shortcut(KeyCode.Z);
            yield return Until(()=>game.player.stance==2 && walk.view.transform.position.y<.51f,"prone camera in sector");
            yield return ShotCampaign("170-prone");
            yield return Shortcut(KeyCode.Z);
            yield return Until(()=>game.player.stance==0 && walk.view.transform.position.y>1.48f,"normal camera in sector");
            yield return Shortcut(KeyCode.Space);
            yield return Until(()=>game.player.air && walk.view.transform.position.y>1.97f,"sector jump");
            yield return ShotCampaign("171-air");
            yield return Until(()=>!game.player.air && game.player.shots==shots,"land without firing");
            FinishCampaign();
        }
    }
}

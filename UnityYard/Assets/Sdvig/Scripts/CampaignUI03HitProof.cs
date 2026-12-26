using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal List<string> hitLabels03;
        internal bool NoRaidFeedback03()
        {
            string rounds=player.ammo+"  /  "+player.reserve;
            return RangeHit03==0 && !(player.lastShot?.count>0) && hitLabels03.All(s=>
                !s.Contains("Попадание") && !s.Contains("◇") &&
                (!s.Any(char.IsDigit) || s==rounds || s==interactionPrompt));
        }
    }

    public sealed partial class YardCoop
    {
        IEnumerator UI03HitProof()
        {
            var args=Environment.GetCommandLineArgs();
            CheckCampaign(!Application.isBatchMode && walk.AutomatedInput && args.Contains("-testPort") &&
                !args.Contains("-yardServer") && !args.Contains("-proofRT") &&
                address.StartsWith("127.0.0.1:",StringComparison.Ordinal) && !string.IsNullOrEmpty(expectedWorld),
                "UI03 hit isolated district, live backbuffer");
            if(testingDone)yield break;
            yield return Until(()=>InGame && game.player!=null && !game.Loading && game.Captures &&
                game.state.manual && game.map.region==1 && game.frame.targets.Any(t=>t.hp>0 && t.rival!=null),
                "UI03 hit standard field with active NPC",30);
            if(testingDone)yield break;
            var target=game.frame.targets.Where(t=>t.hp>0 && t.rival is {team:>0,surrendered:false} &&
                game.PatrolProofClear(PatrolProofEye,t.Pos)).OrderBy(t=>(t.Pos-PatrolProofEye).sqrMagnitude).FirstOrDefault();
            CheckCampaign(target!=null && Vector3.Distance(target.Pos,PatrolProofEye)<20,"UI03 hit direct sight to real patrol");
            if(testingDone)yield break;
            int id=target.id,shots=game.player.shots,hits=game.player.hits,hp=target.hp;
            CampaignData.Target CurrentTarget()=>Array.Find(game.frame.targets,t=>t.id==id);
            game.hitLabels03=new List<string>();
            try
            {
                for(int i=0;i<5;i++)
                {
                    if(CurrentTarget() is not {hp:>0} seen){CheckCampaign(false,"UI03 hit NPC left before capture");yield break;}
                    PatrolProofLook(seen.Pos);
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                CheckCampaign(CurrentTarget()!=null && game.Visible203(CurrentTarget(),"ui03-before-hit") && game.NoRaidFeedback03(),
                    "UI03 hit avatar rendered without NPC marker");
                if(testingDone)yield break;
                void Record(string label)
                {
                    var current=CurrentTarget();
                    CareSave03(ScreenCapture.CaptureScreenshotAsTexture(),label,FormattableString.Invariant(
                        $"[UI03-hit] {label} frame={Time.frameCount} now={Time.unscaledTime:R} server={game.frame.time:R} actor={game.player.id} shots={game.player.shots} hits={game.player.hits} target={id} hp={current?.hp} hitUntil={game.RangeHit03:R} labels=[{string.Join(" | ",game.hitLabels03)}]"));
                }
                Record("hit-01-before");
                float stop=Time.unscaledTime+3;
                bool clean=true;
                while(game.player.hits==hits && Time.unscaledTime<stop && game.player.down<=0 &&
                    CurrentTarget() is {hp:>0} live && game.player.shots<shots+3)
                {
                    PatrolProofLook(live.Pos);
                    game.Move(0,0,false,true);
                    yield return new WaitForEndOfFrame();
                    clean&=game.NoRaidFeedback03();
                }
                game.Move(0,0,false,false);
                if(game.player.hits==hits)
                {
                    yield return Until(()=>game.player.hits>hits,"UI03 hit outstanding flight",1);
                    if(testingDone)yield break;
                    yield return new WaitForEndOfFrame();
                }
                Record("hit-02-confirmed");
                CheckCampaign(game.player.shots>shots && game.player.hits>hits && CurrentTarget()?.hp<hp &&
                    game.hudAmmoUntil>Time.unscaledTime && game.Ammo03.width>0,
                    "UI03 hit server shots, hits and same-target HP loss with ammo HUD");
                if(testingDone)yield break;
                float until=Time.unscaledTime+1.1f;
                int frames=0;
                do
                {
                    clean&=game.NoRaidFeedback03();
                    yield return new WaitForEndOfFrame();
                    frames++;
                }while(Time.unscaledTime<until);
                Record("hit-03-after");
                CheckCampaign(clean && game.NoRaidFeedback03(),"UI03 hit no range timer, hit label, identity diamond or damage numbers across "+frames+" frames");
            }
            finally {game.hitLabels03=null;}
            FinishCampaign();
        }
    }
}

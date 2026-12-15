using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator PatrolProof()
        {
            yield return Contract("drone");
            if(testingDone)yield break;
            var starting=game.frame.targets.Where(t=>t.rival?.team==1).ToArray();
            CheckCampaign(starting.Length>=2 && starting.All(t=>t.hp==100),"patrol group received");
            if(testingDone)yield break;
            game.Look(0,5);
            yield return ShotCampaign("132-patrol");
            var point=game.player.Pos;
            float deadline=Time.unscaledTime+5;
            while((game.player.Pos-point).sqrMagnitude<9.5f*9.5f && Time.unscaledTime<deadline)
            {
                game.Move(1,0,false,false);
                yield return new WaitForSecondsRealtime(.06f);
            }
            game.Move(0,0,false,false);
            CheckCampaign((game.player.Pos-point).sqrMagnitude>6*6,"walk up the approach");
            yield return ShotCampaign("133-yard-team");
            yield return new WaitForSecondsRealtime(1.43f);
            yield return ShotCampaign("134-round");
            yield return Until(()=>starting.Any(b=>game.frame.targets.Any(t=>t.id==b.id && Vector3.Distance(t.Pos,b.Pos)>2)),
                "patrol walked between tasks",13);
            yield return ShotCampaign("135-respond");
            FinishCampaign();
        }
    }
}

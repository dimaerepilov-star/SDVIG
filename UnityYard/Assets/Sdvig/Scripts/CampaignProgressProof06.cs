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
        Objective[] progressFixture06;
        // A rendered fixture replaces local objectives for this repaint only.
        // Network commands and the saved campaign never receive its values.
        void PaintProgress06()
        {
            var original=state.factionJobs;
            try {state.factionJobs=progressFixture06;DrawFieldHud03();}
            finally {state.factionJobs=original;}
        }
        internal bool PrepareProgress06()
        {
            if(!host.CampaignTesting || hudPins.Count!=0 || !Captures)return false;
            progressFixture06=Enumerable.Range(1,4).Select(n=>new Objective{
                active=true,issuer="UI06",label="Проверка "+n,done=0,target=4}).ToArray();
            hitLabels03=new List<string>();
            foreach(var job in progressFixture06)HudTogglePin("faction/UI06/"+job.label,0);
            hudTasksUntil=0;
            var original=atlas;
            int route=targetRoute,point=targetPoint;
            try
            {
                var a=new AtlasAction{id=1001,kind="route",points=new[]{new AtlasPoint(),new AtlasPoint{x=3,z=4},new AtlasPoint{x=6,z=8}}};
                atlas=new AtlasSnapshot{nav=true,routes=new[]{a}};
                SelectAtlasTarget(a,0);SelectAtlasTarget(a,1);
                var b=new AtlasAction{id=1002,kind="route",points=a.points};
                SelectAtlasTarget(b,2);
                bool valid=targetRoute==1002 && targetPoint==2 && AtlasLength(a.points)==10;
                SelectAtlasTarget(b,2);
                return valid && targetRoute==0 && hudPins.Count==3 && !hudPins.Contains("faction/UI06/Проверка 4");
            }
            finally{atlas=original;targetRoute=route;targetPoint=point;}
        }
        internal void ChangeProgress06()
        {
            progressFixture06[0].done=2;
            HudProgress("faction/UI06/Проверка 1",2,Time.unscaledTime);
        }
        internal void EndProgress06()
        {
            progressFixture06=null;hitLabels03=null;
            foreach(string id in hudPins.Where(id=>id.StartsWith("faction/UI06/",StringComparison.Ordinal)).ToArray())
            {hudPins.Remove(id);hudCounts.Remove(id);}
            hudTasksUntil=0;
        }
    }

    public sealed partial class YardCoop
    {
        IEnumerator ProgressProof06()
        {
            yield return Until(()=>game.Captures && game.player!=null && !game.Loading && game.map?.id>0,"UI06 field before prepared HUD probe",20);
            if(testingDone)yield break;
            var original=bindings.Draft();
            try
            {
                CheckCampaign(game.PrepareProgress06(),"UI06 prepared four objectives, three pins and one replaceable target, 3-4-5 route");
                if(testingDone)yield break;
                var draft=bindings.Draft();
                YardControls.Bind(draft,"progress",0,"F6",true);
                bindings.Apply(draft);
                yield return UI01Key("N");
                CheckCampaign(game.hudTasksUntil==0 && bindings.Hint("progress")=="F6","UI06 original progress key inactive, updated hint");
                if(testingDone)yield break;
                for(int pass=0;pass<2;pass++)
                {
                    if(pass==0)yield return UI01Key("F6");
                    else game.ChangeProgress06();
                    string label=pass==0?"request":"change";
                    float end=game.hudTasksUntil;
                    CheckCampaign(end>Time.unscaledTime+4 && end<=Time.unscaledTime+5.001f,"UI06 "+label+" timer started");
                    if(testingDone)yield break;
                    float before=-1;
                    while(!testingDone)
                    {
                        yield return new WaitForEndOfFrame();
                        float now=Time.unscaledTime;
                        int count=game.hitLabels03.Count(s=>s.StartsWith("Проверка ",StringComparison.Ordinal));
                        bool visible=now<end;
                        if(game.hudTasksUntil!=end || count!=(visible?3:0))
                            CheckCampaign(false,"UI06 "+label+" HUD deadline and rendered count "+count);
                        if(testingDone)yield break;
                        if(!visible)
                        {
                            CheckCampaign(before>0 && before<end,"UI06 last visible frame precedes expiry");
                            Debug.Log(FormattableString.Invariant($"[Atlas06] prepared {label} start={end-5:R} lastVisible={before:R} deadline={end:R} firstHidden={now:R} tick={game.atlas.tick}"));
                            CareSave03(ScreenCapture.CaptureScreenshotAsTexture(),"progress-"+label+"-hidden","[Atlas06] "+label+" hidden");
                            break;
                        }
                        if(before<0)CareSave03(ScreenCapture.CaptureScreenshotAsTexture(),"progress-"+label+"-visible","[Atlas06] "+label+" visible");
                        before=now;
                    }
                }
            }
            finally {game.EndProgress06();bindings.Apply(original);}
        }
    }
}

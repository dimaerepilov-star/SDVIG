using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator WeatherProof()
        {
            yield return Until(()=>atmosphere!=null && atmosphere.Synced,"shift clock received");
            if(testingDone)yield break;
            IEnumerator LookAt(double seconds,string shot)
            {
                atmosphere.Preview=seconds;
                yield return new WaitForSecondsRealtime(.32f);
                yield return ShotCampaign(shot);
            }
            yield return LookAt(0,"150-day");
            yield return LookAt(150,"151-rain");
            CheckCampaign(Cycle.Rain>.98f && !atmosphere.Covered,"rain over yard");
            yield return LookAt(270,"152-dusk");
            yield return LookAt(510,"153-night");
            CheckCampaign(Cycle.Sun==0 && Cycle.Hour>22,"night lights");
            yield return HomeWalk(1.25f,14.74f);
            yield return HomeWalk(.25f,29.2f);
            yield return HomeWalk(.25f,34.8f);
            if(testingDone)yield break;
            firstPerson=true;
            heading=177;tilt=6;
            yield return LookAt(150,"154-shelter");
            CheckCampaign(atmosphere.Covered,"no rain below factory roof");
            if(testingDone)yield break;
            firstPerson=false;
            yield return HomeWalk(.25f,29.2f);
            yield return HomeWalk(1.25f,14.74f);
            yield return HomeWalk(0,0);
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>InGame && game.stock!=null,"enter base during storm");
            if(testingDone)yield break;
            yield return Contract("sorting");
            if(testingDone)yield break;
            game.Look(0,4);
            yield return LookAt(150,"155-wet-sector");
            yield return LookAt(510,"156-late-sector");
            yield return LookAt(936,"157-dawn");
            atmosphere.Preview=null;
            yield return Until(()=>Cycle.Hour>=14.5f && Cycle.Hour<16,"clock resumes from host");
            FinishCampaign();
        }
    }
}

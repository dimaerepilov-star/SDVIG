using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator TowerProof()
        {
            game.Command("travel",1);
            yield return Until(()=>game.map?.region==1 && !game.Loading && game.player!=null &&
                game.stock?.zone==game.map.id,"tower district streamed",24);
            if(testingDone)yield break;
            float x=game.map.startX,z=game.map.startZ;
            yield return Observe("tower-gate",x-12,z-37,-11);
            yield return WalkLevel(x,z-31);
            yield return Observe("tower-underside",x-12,z-37,-32);
            yield return WalkLevel(x,z-4);
            yield return WalkLevel(x-6,z-4.25f);
            if(testingDone)yield break;
            game.Look(0,21);
            game.Move(0,0,false,false);
            yield return Until(()=>game.player.prompt?.verb=="search" && game.stock.title=="Шкаф","cabinet search prompt");
            if(testingDone)yield break;
            yield return ShotCampaign("tower-cabinet");
            game.Open(Campaign.Window.Map);
            yield return ShotCampaign("tower-map");
            game.Open(Campaign.Window.None);
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.items.Length>0,"cabinet opens");
            if(!testingDone)FinishCampaign();
        }
    }
}

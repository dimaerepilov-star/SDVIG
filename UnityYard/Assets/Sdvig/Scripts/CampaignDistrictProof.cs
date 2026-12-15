using System;
using UnityEngine;
using System.Collections;
using System.IO;

namespace Sdvig.Yard
{

    public sealed partial class YardCoop
    {
        IEnumerator WalkLevel(float x,float z,float y=0)
        {
            if(testingDone)yield break;
            yield return FollowTrail(new Trail {points=new[]{new Vector2(x,z)}});
            if(!testingDone)CheckCampaign(Mathf.Abs(game.player.y-y)<.3f,"elevation "+x+"/"+z+" at "+game.player.y);
        }
        IEnumerator Observe(string title,float x,float z,float pitch=0)
        {
            if(testingDone)yield break;
            var p=game.player;
            game.Look(Mathf.Atan2(x-p.x,p.z-z)*Mathf.Rad2Deg,pitch);
            game.Move(0,0,false,false);
            yield return ShotCampaign(title);
        }
        IEnumerator DistrictProof()
        {
            var trails=JsonUtility.FromJson<RouteFile>(File.ReadAllText(Path.Combine(campaignFolder,"route.json"))).trails;
            yield return Contract("sorting");
            if(testingDone)yield break;
            const float roof=5.21f,top=9.21f;
            yield return Observe("42-south",game.map.startX+4,120,-6);
            yield return FollowTrail(trails[0]);
            yield return Observe("42-depot",122,50,-7);
            yield return WalkLevel(118,56,roof);
            yield return WalkLevel(118,42,roof);
            yield return Observe("43-bridge",32,42,4);
            yield return WalkLevel(86,42,roof);
            yield return Observe("44-tower",87,10,5);
            yield return WalkLevel(52,42,roof);
            yield return Observe("45-office",23,42,5);
            yield return WalkLevel(30,42,roof);
            yield return Observe("46-loft",15,48,9);
            yield return WalkLevel(30,51,roof);
            yield return WalkLevel(21,51,roof);
            yield return WalkLevel(21,56,roof);
            yield return WalkLevel(31,56,top);
            yield return Observe("47-terrace",88,22,10);
            if(testingDone)yield break;
            game.Open(Campaign.Window.Map);
            yield return ShotCampaign("48-terrace-map");
            game.Open(Campaign.Window.None);
            yield return WalkLevel(21,56,roof);
            yield return WalkLevel(21,51,roof);
            yield return WalkLevel(12,51,roof);
            yield return WalkLevel(12,42,roof);
            yield return Observe("49-stairs",28,42,21);
            yield return WalkLevel(30,42);
            yield return WalkLevel(30,55);
            yield return WalkLevel(22,55);
            yield return Observe("50-inside",13,48,6);
            yield return Observe("50-dispatch-wall",10,48.75f,-3);
            yield return WalkLevel(12,55);
            yield return WalkLevel(12,50);
            yield return Observe("51-descent",26,50,21);
            yield return WalkLevel(29,50,-4);
            yield return Observe("52-basement",80,50);
            yield return WalkLevel(72,50,-4);
            yield return Observe("53-junction",72,16,-2);
            if(testingDone)yield break;
            game.Open(Campaign.Window.Map);
            yield return ShotCampaign("54-tunnel-map");
            game.Open(Campaign.Window.None);
            yield return WalkLevel(72,22,-4);
            yield return Observe("55-pump-stairs",72,6,-13);
            yield return WalkLevel(72,6);
            yield return Observe("56-pump",72,16,-3);
            yield return WalkLevel(72,22,-4);
            yield return WalkLevel(72,50,-4);
            yield return WalkLevel(12,50);
            yield return WalkLevel(12,55);
            yield return WalkLevel(22,55);
            yield return WalkLevel(22,63);
            if(testingDone)yield break;
            yield return FollowTrail(trails[1]);
            CheckCampaign(game.player.y>5,"western hill");
            yield return Observe("57-overlook",65,55,7);
            yield return FollowTrail(trails[2]);
            CheckCampaign(game.player.exit==1,"back on gate");
            game.Command("extract",game.map.id);
            yield return Until(()=>game.window==Campaign.Window.Report,"district returned");
            FinishCampaign();
        }
    }
}

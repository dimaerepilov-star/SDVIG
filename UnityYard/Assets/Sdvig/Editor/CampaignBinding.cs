using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Sdvig.Yard.Editor
{
    public static partial class YardScene
    {
        static void BindCampaign(YardCoop coop, Dictionary<string,Material> library)
        {
            string[] props={"Tree","Truck","Van","Crate","Drum"};
            string[] sounds={"room","step","latch","rollers","ks-m","ks-k","ks-d","cloth","hit","burst","shift","edit","ui","bad","ok","step-concrete-a","step-concrete-b","step-metal-a","step-metal-b",
                "step-earth-a","step-earth-b","step-grass-a","step-grass-b","gate"};
            coop.campaignArt=new CampaignArt
            {
                worldType=Need<Shader>(Art+"WorldType.shader"),
                models=Need<TextAsset>(Art+"Campaign.bytes"),
                props=props.Select(n=>Need<GameObject>(Prefabs+n+".prefab")).ToArray(),
                materials=library.Values.Distinct().ToArray(),
                effects=sounds.Select(k=>Need<AudioClip>(Art+"Audio/"+k+".wav")).ToArray()
            };
            EditorUtility.SetDirty(coop);
        }
    }
}

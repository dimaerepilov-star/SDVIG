using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class YardAvatar
    {
        readonly Dictionary<string,Renderer> layers04=new Dictionary<string,Renderer>();
        Garment04[] dressed04;
        internal void Clothes04(Garment04[] clothes)
        {
            if(clothes==null)return;
            if(ReferenceEquals(dressed04,clothes))return;
            dressed04=clothes;
            foreach(var renderer in layers04.Values)renderer.enabled=false;
            foreach(var garment in clothes)
            {
                void Patch(string bone,Vector3 centre,Vector3 size,Color shade)
                {
                    string key=garment.key+"/"+bone;
                    if(!layers04.TryGetValue(key,out var renderer))
                    {
                        var anchor=Array.Find(worker.skin.bones,b=>b && b.name.EndsWith(bone,StringComparison.Ordinal));
                        if(!anchor)return;
                        var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        piece.name=key;piece.layer=worker.skin.gameObject.layer;
                        var collider=piece.GetComponent<Collider>();collider.enabled=false;UnityEngine.Object.Destroy(collider);
                        piece.transform.position=anchor.position+Root.rotation*centre;
                        piece.transform.rotation=Root.rotation;
                        piece.transform.localScale=size;
                        piece.transform.SetParent(anchor,true);
                        renderer=piece.GetComponent<Renderer>();
                        renderer.sharedMaterial=worker.overvest.sharedMaterial;
                        layers04.Add(key,renderer);
                    }
                    renderer.enabled=true;
                    renderer.shadowCastingMode=worker.skin.shadowCastingMode;
                    var properties=new MaterialPropertyBlock();
                    var worn=Color.Lerp(shade,new Color(.68f,.58f,.39f),1-Mathf.Clamp01(garment.integrity*.01f));
                    worn=Color.Lerp(worn,new Color(.29f,.19f,.09f),Mathf.Clamp01(garment.dirt*.01f));
                    properties.SetColor("_BaseColor",worn*(1-.45f*Mathf.Clamp01(garment.wet*.01f)));
                    properties.SetFloat("_Smoothness",.12f+.007f*garment.wet);
                    renderer.SetPropertyBlock(properties);
                }
                var fabric=new Color(.39f,.48f,.42f);
                var leather=new Color(.42f,.27f,.17f);
                switch(garment.key)
                {
                    case "face":case "hood":Patch("Head",new Vector3(0,.045f,.111f),new Vector3(.186f,.097f,.065f),fabric);break;
                    case "eyes":Patch("Head",new Vector3(0,.124f,.126f),new Vector3(.226f,.042f,.037f),new Color(.25f,.42f,.54f));break;
                    case "wrist":Patch("LeftHand",Vector3.zero,new Vector3(.092f,.06f,.096f),leather);break;
                    case "rig":Patch("Spine2",new Vector3(0,-.055f,.14f),new Vector3(.32f,.11f,.08f),fabric);break;
                    case "jacket":Patch("Spine2",new Vector3(0,.02f,-.11f),new Vector3(.32f,.16f,.053f),fabric);break;
                    case "belt":Patch("Hips",Vector3.zero,new Vector3(.38f,.06f,.28f),leather);break;
                    case "keys":Patch("Hips",new Vector3(.18f,-.07f,.04f),new Vector3(.06f,.115f,.079f),leather);break;
                    case "hands":case "feet":case "legs":
                        foreach(string side in new[]{"Left","Right"})
                        {
                            if(garment.key=="hands")Patch(side+"Hand",Vector3.zero,new Vector3(.096f,.104f,.114f),fabric);
                            if(garment.key=="feet")Patch(side+"Foot",new Vector3(0,-.03f,.043f),new Vector3(.14f,.127f,.23f),leather);
                            if(garment.key=="legs")Patch(side+"UpLeg",new Vector3(0,-.18f,.077f),new Vector3(.133f,.145f,.053f),fabric);
                        }
                        break;
                }
            }
        }
    }
}

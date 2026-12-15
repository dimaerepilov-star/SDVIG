using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class YardAvatar
    {
        static Dictionary<string,SkinnedMeshRenderer> garments;
        readonly Dictionary<string,SkinnedMeshRenderer> worn=new Dictionary<string,SkinnedMeshRenderer>();
        int wearingCut,wearingHat,wearingBag;

        SkinnedMeshRenderer Layer(string name)
        {
            if(worn.TryGetValue(name,out var found))return found;
            if(garments==null)
            {
                var template=Resources.Load<GameObject>("Outerwear");
                if(!template)throw new System.InvalidOperationException("Outerwear.fbx is absent");
                garments=template.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(item=>item.name);
            }
            var source=garments[name];
            var skin=worker.skin;
            var bones=skin.bones.Where(t=>t).ToDictionary(t=>t.name);
            var mesh=new GameObject(name).AddComponent<SkinnedMeshRenderer>();
            mesh.transform.SetParent(skin.transform,false);
            mesh.gameObject.layer=skin.gameObject.layer;
            mesh.sharedMesh=source.sharedMesh;
            mesh.bones=source.bones.Select(b=>bones[b.name]).ToArray();
            mesh.rootBone=skin.rootBone;
            mesh.localBounds=skin.localBounds;
            mesh.shadowCastingMode=skin.shadowCastingMode;
            // Reuse the same URP materials as the fitted backpack, vest and headphones.
            var shaders=new[]{worker.overvest,worker.visor,worker.dryCase,worker.backpack,worker.jacket}
                .SelectMany(r=>r.sharedMaterials).Distinct().ToArray();
            var main=worker.overvest.sharedMaterial;
            mesh.sharedMaterials=source.sharedMaterials.Select(m=>shaders.FirstOrDefault(s=>s.name==m.name)??main).ToArray();
            worn.Add(name,mesh);
            return mesh;
        }
        public void Dress(int cut,int helmet,int bag=0)
        {
            if(wearingCut==cut && wearingHat==helmet && wearingBag==bag)return;
            wearingCut=cut;wearingHat=helmet;wearingBag=bag;
            foreach(var entry in worn.Values)entry.enabled=false;
            if(bag==5)Layer("Hike").enabled=true;
            if(bag==6)Layer("Trek").enabled=true;
            if(cut>=2)Layer("Yoke").enabled=true;
            if(cut==3)Layer("Collar").enabled=true;
            if(helmet==4)Layer("Guard").enabled=true;
            if(helmet==5)Layer("Cap").enabled=true;
        }
    }
}

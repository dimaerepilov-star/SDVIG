using System;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    public sealed class CampaignSettlement : MonoBehaviour
    {
        [SerializeField] string layoutHash;
        [SerializeField] GameObject interior;
        [SerializeField] Light[] lamps;
        [SerializeField] Bounds[] canopies;
        Renderer[] signs;
        internal bool InteriorLoaded=>interior.activeSelf;
        internal bool InteriorLit=>interior.GetComponentInChildren<Light>() is {isActiveAndEnabled:true,intensity:>0};
        internal int StreetLights=>lamps.Count(l=>l.isActiveAndEnabled && l.intensity>0);
        internal Transform Interior=>interior.transform;
        internal Vector2 CabinetAt {get;private set;}

        public void Configure(string hash,GameObject rooms,Light[] streetLights,Bounds[] shelters)
        {
            layoutHash=hash;interior=rooms;lamps=streetLights;canopies=shelters;
        }

        internal CampaignSettlement Spawn(Sector map,Transform parent)
        {
            if(map.region!=3 || map.seed!=2000 || map.width!=250 || map.depth!=250 ||
                !string.Equals(map.settlement.layoutHash,layoutHash,StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Несовместимая раскладка рабочего посёлка.");
            var entrance=map.settlement.points?.SingleOrDefault(p=>p.id=="entry" && p.kind=="door");
            var flat=map.settlement.points?.SingleOrDefault(p=>p.id=="flat" && p.kind=="loot");
            if(entrance==null || flat==null ||
                (interior.transform.position-SectorGeometry.P(entrance.x,0,entrance.z)).sqrMagnitude>.0001f)
                throw new ArgumentException("Проём рабочего посёлка не совпадает с раскладкой.");
            var copy=Instantiate(this,parent,false);
            copy.CabinetAt=new Vector2(flat.x,flat.z);
            copy.interior.SetActive(false);
            copy.signs=copy.GetComponentsInChildren<TextMesh>(true).Where(t=>t.name=="Вывеска")
                .Select(t=>t.GetComponent<Renderer>()).ToArray();
            map.settlementShelters=canopies;
            var collisions=new GameObject("Коллизии рабочего посёлка").transform;
            collisions.SetParent(copy.transform,false);
            foreach(var box in map.blocks)
            {
                var collider=collisions.gameObject.AddComponent<BoxCollider>();
                collider.center=SectorGeometry.P(box.x,box.y+box.h/2,box.z);
                collider.size=new Vector3(box.w,box.h,box.d);
            }
            copy.gameObject.SetActive(true);
            return copy;
        }

        internal void Render(Vector3 feet,Vector3 eye,ShiftCycle cycle)
        {
            var delta=feet-interior.transform.position;
            float radius=InteriorLoaded?46:42;
            bool near=delta.x*delta.x+delta.z*delta.z<=radius*radius;
            if(near!=InteriorLoaded)interior.SetActive(near);
            foreach(var lamp in lamps)
            {
                lamp.intensity=65*Mathf.Clamp01(1-cycle.Sun+cycle.Rain*.25f);
                lamp.enabled=(feet-lamp.transform.position).sqrMagnitude<=48*48;
            }
            foreach(var sign in signs)
            {
                Vector3 at=sign.transform.position;
                sign.enabled=Vector3.Dot(at-eye,sign.transform.forward)>0 &&
                    !Physics.Linecast(eye,at,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            }
        }
    }
}

using System;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
#pragma warning disable 0649
        [Serializable] sealed class Watchman
        {
            public float x,z,yaw;
            public bool moving,wave;
        }
#pragma warning restore 0649
        YardAvatar attendant;
        internal bool NearDuty=>own!=null && attendant!=null &&
            (own.Position-attendant.Position).sqrMagnitude<2.74f*2.74f;
        void UpdateWatchman(Watchman npc)
        {
            if(npc==null)return;
            var at=new Vector3(npc.x,0,npc.z);
            if(attendant==null)
            {
                attendant=new YardAvatar(prefab,0,2,at,npc.yaw,walk.Muted);
                attendant.Root.name="Дежурный КПП";
            }
            attendant.Sync(at,npc.yaw,npc.moving,false,npc.wave,true,false,true,false,true);
        }
        internal string Deadline(CampaignData.Ticket job)
        {
            int remaining=Mathf.Clamp((int)Math.Ceiling(job.serial*180.0-(atmosphere?.Seconds??0)),0,180);
            return (remaining/60).ToString()+":"+(remaining%60).ToString("00");
        }
        void DutyHud(float x,float y)
        {
            var job=state.duty;
            var position=attendant.Position+Vector3.up*2.23f;
            float distance=Vector3.Distance(attendant.Position,own.Position);
            if(distance>17 && !job.paid)return;
            if(distance<16 && !Physics.Linecast(walk.view.transform.position,position,1))
                Marker(position,"Дежурный",job.paid?Good:Amber);
            if(distance>12)return;
            Fill(new Rect(x,y,282,job.paid?70:104),Ink);
            Text(x+17,y+7,189,29,job.paid?"Заявка сдана":"Заявка КПП",17,job.paid?Good:Amber);
            Text(x+207,y+7,58,29,Deadline(job),15,Paper,TextAnchor.MiddleRight);
            if(job.paid)
            {
                Text(x+17,y+34,250,26,"До следующей заявки",15,Paper);
                return;
            }
            Text(x+17,y+36,249,27,job.name+"  ×"+job.qty,16,Paper);
            Text(x+17,y+67,162,25,"Склад    "+job.have+" / "+job.qty,15,job.have>=job.qty?Good:Faint);
            Text(x+164,y+67,101,25,Rubles.Gain(job.reward),15,Good,TextAnchor.MiddleRight);
        }
    }
}

using System;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardWalk
    {
        [Serializable]
        public sealed class Equipment
        {
            public Transform anchor, package;
            public Renderer lens;
            public AudioSource rollers;
            int lastPass=-1;
            public Material idle, ready, running;
            public void Display(YardLine line,float time)
            {
                bool on=line!=null && line.Running;
                if(package.gameObject.activeSelf!=on) package.gameObject.SetActive(on);
                Material tint=on?running:line!=null && line.Ready?ready:idle;
                if(lens.sharedMaterial!=tint) lens.sharedMaterial=tint;
                if (!on)
                {
                    if(lastPass>=0) rollers.Stop();
                    lastPass=-1;
                    return;
                }
                int pass=Mathf.FloorToInt(time*.84f/3.08f);
                if(lastPass!=pass) { rollers.Play(); lastPass=pass; }
                // The carton travels between the two covered ends at a fixed belt speed.
                package.position=anchor.TransformPoint(new Vector3(1.54f-Mathf.Repeat(time*.84f,3.08f),0,0));
            }
        }

        FactoryOrder eastOrder, westOrder;
        internal FactoryOrder OnlineOrder { get; set; }
        internal float ServerOffset { get; set; }
        internal FactoryOrder Job => coop && coop.Playing?OnlineOrder:West?westOrder:eastOrder;

        void StartOrders()
        {
            eastOrder=FactoryOrder.Create(1,new System.Random(17002));
            westOrder=FactoryOrder.Create(1,new System.Random(17005));
        }

        internal void NextLocalOrder()
        {
            if (!Job.Complete || (coop && coop.Playing)) return;
            int number=Job.number+1;
            var order=FactoryOrder.Create(number,new System.Random(unchecked(Seed+number*271)));
            if(West) westOrder=order;
            else eastOrder=order;
            ShowEquipment();
        }

        void ShowEquipment()
        {
            var order=Job;
            // Keep clients on older servers in step with the server's original collision map.
            var stations=Current.stations;
            if(stations[0].anchor.parent.gameObject.activeSelf!=(order!=null))
                foreach(var machine in stations) machine.anchor.parent.gameObject.SetActive(order!=null);
            if(order==null) return;
            float seconds=coop && coop.Playing ? Time.unscaledTime+ServerOffset : Time.time;
            for(int i=1;i<=3;i++)
                stations[i].Display(order.lines[i-1],seconds+i*1.17f);
        }
    }
}

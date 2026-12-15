using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        Transform hubRoot;
        int hubLayout,upgrades;
        readonly List<Mesh> hubMeshes=new List<Mesh>();
        readonly YardAvatar[] hosts=new YardAvatar[HubStop.Count+1];

        int NearDesk=>LocalYard!=Campus || self==null || site==null?0:
            HubStop.Near(walk.West,self.x-site.startX,self.y,site.startZ-self.z);

        void ClearHub()
        {
            for(int i=1;i<hosts.Length;i++)
            {
                hosts[i]?.Release();
                hosts[i]=null;
            }
            if(hubRoot)Destroy(hubRoot.gameObject);
            hubRoot=null;
            foreach(var mesh in hubMeshes)if(mesh)Destroy(mesh);
            hubMeshes.Clear();
        }
        void PrepareHub()
        {
            if(game==null || LocalYard!=Campus || site==null || state==null)return;
            bool Has(string key)=>state.projects!=null && Array.IndexOf(state.projects,key)>=0;
            int mask=(Has("lights")?1:0)+(Has("shelves")?2:0)+(Has("clinic")?4:0)+(Has("lift")?8:0);
            if(hubRoot && upgrades==mask && hubLayout==site.seed)return;
            ClearHub();
            upgrades=mask;hubLayout=site.seed;
            hubRoot=CampaignLibrary.Root(null,"Службы двора");
            var g=new SectorGeometry(game.Library,hubRoot,hubMeshes,walk.lettering);
            for(int i=1;i<=HubStop.Count;i++)
            {
                var place=HubStop.At(i,walk.West);
                var center=new Vector3(place.X,.013f,place.Z);
                if(place.Worker>0)
                {
                    var worker=hosts[i]=new YardAvatar(prefab,-i,place.Worker,center,place.Yaw,walk.Muted);
                    worker.Root.name=place.Name;
                    worker.Sync(center,place.Yaw,false,false,false,i!=HubStop.Clinic,i==HubStop.Garage,
                        i==HubStop.Workshop || i==HubStop.Vendor);
                }
                var rotation=Quaternion.Euler(0,place.Yaw+180,0);
                Vector3 At(float x,float y,float z)=>center+rotation*new Vector3(x,y,z);
                float rise=i==HubStop.Private?1.95f:2.41f;
                float inset=i==HubStop.Private?.102f:i==HubStop.Warehouse?.65f:i==HubStop.Range?.45f:.34f;
                float w=i==HubStop.Private?1.87f:2.24f;
                if(i!=HubStop.Private)
                    foreach(int edge in new[]{-1,1})
                        g.Box("Iron",At(edge*(w*.5f-.09f),rise*.5f,inset+.05f),.055f,rise,.055f,rotation);
                string name=i==HubStop.Garage?"ГАРАЖ":i==HubStop.Clinic?"МЕДПУНКТ":place.Name.ToUpperInvariant();
                g.Sign(name,At(0,rise,inset),w,.45f,rotation,i==HubStop.Clinic?"Oxide":i==HubStop.Garage?"Blue":"Green");
                if(i==HubStop.Private)
                {
                    g.Box("Slate",At(0,.91f,.03f),1.08f,1.58f,.26f,rotation);
                    for(int j=0;j<2;j++)
                    {
                        float x=j*.51f-.255f;
                        g.Box("Steel",At(x,.91f,-.11f),.49f,1.5f,.048f,rotation);
                        g.Box("Tape",At(x,.93f,-.14f),.41f,.065f,.02f,rotation);
                        g.Box("Iron",At(x+.15f,.78f,-.173f),.05f,.17f,.083f,rotation);
                        for(int k=0;k<4;k++)g.Box("Iron",At(x,1.36f+k*.047f,-.14f),.28f,.021f,.02f,rotation);
                    }
                }
                if(i==HubStop.Warehouse && Has("shelves"))
                    for(int level=0;level<3;level++)
                    {
                        g.Box("Steel",At(0,1.03f+level*.38f,.76f),2.13f,.043f,.65f,rotation);
                        if(level<2)for(int j=0;j<3;j++)
                            g.Box("Board",At(-.66f+.65f*j,1.20f+level*.38f,.75f),.57f,.30f,.51f,rotation);
                    }
                if(i==HubStop.Clinic && Has("clinic"))
                {
                    g.Box("Oxide",At(-.82f,.75f,.07f),.46f,1.47f,.46f,rotation);
                    g.Box("Worklight",At(-.82f,1.07f,-.17f),.3f,.09f,.025f,rotation);
                    g.Box("Worklight",At(-.82f,1.07f,-.17f),.09f,.3f,.025f,rotation);
                }
                if(Has("lights"))
                {
                    g.Box("Iron",At(0,rise+.32f,inset-.06f),1.26f,.11f,.41f,rotation);
                    g.Box("Worklight",At(0,rise+.26f,inset-.18f),1.17f,.046f,.16f,rotation);
                    var lamp=CampaignLibrary.Root(hubRoot,"Подсветка").gameObject.AddComponent<Light>();
                    lamp.transform.position=At(0,rise+.03f,inset-.8f);
                    lamp.range=4.8f;lamp.intensity=2.1f;
                    lamp.color=new Color(1,.77f,.54f);
                }
            }
            g.Flush("Таблички и оборудование");
        }

        void DeskMarkers()
        {
            if(!hubRoot || help)return;
            for(int i=1;i<=HubStop.Count;i++)
            {
                var place=HubStop.At(i,walk.West);
                var pos=new Vector3(place.X,2.9f,place.Z);
                float meters=Vector3.Distance(own.Position,pos-Vector3.up*2.9f);
                if(meters>13 || meters<3.6f || Physics.Linecast(walk.view.transform.position,pos,1))continue;
                Marker(pos,place.Name+"    "+Mathf.RoundToInt(meters)+" м",Good);
            }
        }
    }

    internal sealed partial class Campaign
    {
        internal CampaignLibrary Library=>art;
        void EnterDesk(int desk)
        {
            switch(desk)
            {
                case HubStop.Private:
                case HubStop.Warehouse:
                    Open(Window.Pack);
                    SelectShelf(desk==HubStop.Private);
                    break;
                case HubStop.Workshop: OpenSupply(Depot.Craft);break;
                case HubStop.Vendor: OpenSupply(Depot.Trade,state.manual?null:"bolts");break;
                case HubStop.Clinic: OpenSupply(Depot.Trade,state.manual?null:"aid");if(state.manual)SetMerchant(3);break;
                case HubStop.Garage: Go(Page.Garage);break;
            }
        }
    }
}

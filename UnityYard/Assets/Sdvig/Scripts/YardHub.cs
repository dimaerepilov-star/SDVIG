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

        bool HasPanel08=>ModernHub && state.works07!=null;
        int NearDesk
        {
            get
            {
                if(LocalYard!=Campus || self==null || site==null)return 0;
                int desk=HubStop.Near(walk.West,self.x-site.startX,self.y,site.startZ-self.z);
                return desk==HubStop.Power && !HasPanel08?0:desk;
            }
        }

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
        int HubStage07(int desk)
        {
            if(state?.works07==null || desk is not (HubStop.Clinic or HubStop.Garage))return 0;
            string key=desk==HubStop.Clinic?"clinic":"garage";
            foreach(var project in state.works07)
            {
                if(project.key!=key)continue;
                if(project.seconds>0)return project.seconds>2?2:3;
                if(project.ready)return 1;
                return project.level>0?4:0;
            }
            return 0;
        }

        // Visual equipment only. It follows the existing service point in either yard layout.
        static void Construction07(SectorGeometry g,int desk,int stage,Vector3 center,Quaternion rotation)
        {
            if(stage==0)return;
            Vector3 At(float x,float y,float z)=>center+rotation*new Vector3(x,y,z);
            bool clinic=desk==HubStop.Clinic;
            string enamel=clinic?"Oxide":"Blue";
            if(stage<4)
            {
                for(int j=0;j<3;j++)
                    g.Box("Board",At(.86f,.1f+j*.2f,.02f),.58f,.185f,.46f,rotation);
                g.Box("Tape",At(.86f,.45f,-.215f),.58f,.08f,.02f,rotation);
                g.Sign(stage==1?"КОМПЛЕКТ":stage==2?"КАРКАС":"ОТДЕЛКА",At(.85f,1.52f,-.14f),.74f,.25f,rotation,"Oxide");
                if(stage==1)return;
                for(int edge=-1;edge<=1;edge+=2)
                {
                    float x=edge*.88f;
                    g.Box("Steel",At(x,1.13f,-.06f),.085f,2.26f,.085f,rotation);
                    for(int j=0;j<3;j++)
                        g.Box("Tape",At(x,.82f+j*.29f,-.11f),.1f,.14f,.02f,rotation);
                    g.Box("Iron",At(x,1.86f,.1f),.08f,.87f,.08f,rotation*Quaternion.Euler(0,0,edge*35));
                }
                g.Box("Steel",At(0,2.15f,-.06f),1.85f,.105f,.1f,rotation);
                if(stage==2)return;
            }
            g.Box(enamel,At(0,2.12f,.09f),2.22f,.13f,.64f,rotation);
            g.Box("Worklight",At(0,2.045f,-.18f),1.56f,.04f,.08f,rotation);
            g.Box(enamel,At(.84f,1.27f,.15f),.58f,1.3f,.11f,rotation);
            if(stage<4)return;
            if(clinic)
            {
                g.Box("Worklight",At(.84f,1.46f,.08f),.37f,.105f,.03f,rotation);
                g.Box("Worklight",At(.84f,1.46f,.08f),.105f,.37f,.03f,rotation);
            }
            else
            {
                g.Box("Steel",At(.84f,.47f,.02f),.65f,.91f,.52f,rotation);
                for(int j=0;j<4;j++)
                {
                    g.Box("Blue",At(.84f,.15f+j*.2f,-.25f),.59f,.175f,.035f,rotation);
                    g.Box("Iron",At(.84f,.19f+j*.2f,-.28f),.32f,.03f,.025f,rotation);
                    g.Box("Steel",At(.65f+j*.125f,1.5f,.07f),.048f,.31f+j*.063f,.042f,rotation);
                }
            }
        }

        void PrepareHub()
        {
            if(game==null || LocalYard!=Campus || site==null || state==null)return;
            bool Has(string key)=>state.projects!=null && Array.IndexOf(state.projects,key)>=0;
            int mask=(Has("lights")?1:0)+(Has("shelves")?2:0)+(Has("clinic")?4:0)+(Has("lift")?8:0);
            int clinicStage=HubStage07(HubStop.Clinic),garageStage=HubStage07(HubStop.Garage);
            mask|=clinicStage<<4 | garageStage<<7;
            if(HasPanel08)mask|=1<<10;
            if(hubRoot && upgrades==mask && hubLayout==site.seed)return;
            ClearHub();
            upgrades=mask;hubLayout=site.seed;
            hubRoot=CampaignLibrary.Root(null,"Службы двора");
            var g=new SectorGeometry(game.Library,hubRoot,hubMeshes,walk.lettering);
            for(int i=1;i<=HubStop.Count;i++)
            {
                if(i==HubStop.Power && !HasPanel08)continue;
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
                if(i==HubStop.Power)
                {
                    g.Box("Iron",At(0,.15f,.12f),1.2f,.3f,.62f,rotation);
                    g.Box("Steel",At(0,1.12f,.12f),1.1f,1.7f,.5f,rotation);
                    g.Box("Slate",At(0,1.22f,-.15f),.92f,1.13f,.06f,rotation);
                    g.Box("Tape",At(0,1.65f,-.19f),.8f,.08f,.03f,rotation);
                    for(int breaker=0;breaker<6;breaker++)
                    {
                        float x=(breaker%3-1)*.26f,y=1.36f-breaker/3*.38f;
                        g.Box("Steel",At(x,y,-.21f),.18f,.26f,.08f,rotation);
                        g.Box("Iron",At(x,y,-.28f),.12f,.08f,.09f,rotation);
                    }
                    continue;
                }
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
                if(i==HubStop.Clinic || i==HubStop.Garage)
                    Construction07(g,i,i==HubStop.Clinic?clinicStage:garageStage,center,rotation);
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
            if(campaignTest && state.works07!=null)
                Debug.Log($"[UI07] world geometry garage={garageStage} clinic={clinicStage} layout={hubLayout} meshes={hubMeshes.Count}");
        }

        void DeskMarkers()
        {
            if(!hubRoot || help)return;
            for(int i=1;i<=HubStop.Count;i++)
            {
                if(i==HubStop.Power && !HasPanel08)continue;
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
                case HubStop.Power: if(PowerAvailable08)Open07("power");break;
                case HubStop.Vendor: OpenSupply(Depot.Trade,state.manual?null:"bolts");break;
                case HubStop.Clinic: OpenSupply(Depot.Trade,state.manual?null:"aid");if(state.manual)SetMerchant(3);break;
                case HubStop.Garage: Go(Page.Garage);break;
            }
        }
    }
}

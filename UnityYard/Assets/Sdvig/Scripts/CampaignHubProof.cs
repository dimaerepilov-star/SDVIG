using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator HubProof()
        {
            IEnumerator Step(float x,float z)
            {
                if(testingDone)yield break;
                campaignGoal=new Vector2(x,z);
                yield return Until(()=>campaignGoal==null,"walk to "+x+" / "+z,11);
            }
            IEnumerator Visit(int desk,string picture)
            {
                if(testingDone)yield break;
                CheckCampaign(NearDesk==desk,"near "+picture);
                var place=HubStop.At(desk,walk.West);
                var old=new Vector2(self.x,self.z);
                heading=Mathf.Atan2(place.X-(self.x-site.startX),place.Z-(site.startZ-self.z))*Mathf.Rad2Deg;
                tilt=8;
                if(place.Worker>0)heading-=9;
                yield return new WaitForSecondsRealtime(.29f);
                yield return ShotCampaign(picture);
                yield return Shortcut(KeyCode.F);
                yield return Until(()=>InGame && game.state.me.hubDesk==desk,"entered "+picture);
                if(testingDone)yield break;
                bool page=desk switch
                {
                    HubStop.Private=>game.window==Campaign.Window.Pack && game.privateShelf,
                    HubStop.Warehouse=>game.window==Campaign.Window.Pack && !game.privateShelf,
                    HubStop.Workshop=>game.depot==Campaign.Depot.Craft,
                    HubStop.Garage=>game.page==Campaign.Page.Garage,
                    _=>game.depot==Campaign.Depot.Trade
                };
                CheckCampaign(page,"service "+picture);
                yield return ShotCampaign(picture+"-inside");
                yield return Shortcut(KeyCode.Escape);
                yield return Until(()=>Ready && !InGame && self!=null,"walk again");
                if(testingDone)yield break;
                CheckCampaign(Vector2.Distance(old,new Vector2(self.x,self.z))<.25f,"same position");
            }
            yield return Step(-2.39f,-.72f);
            yield return Visit(HubStop.Private,"126-stash");
            yield return Step(-.55f,.15f);
            yield return Step(-.64f,8.52f);
            yield return Step(-8.67f,9.19f);
            yield return Visit(HubStop.Clinic,"127-clinic");
            yield return Step(-4.54f,9.56f);
            yield return Step(-4.5f,15.46f);
            yield return Step(-10.99f,17.13f);
            yield return Visit(HubStop.Garage,"128-driver");
            yield return Step(-9.33f,20.49f);
            yield return Visit(HubStop.Warehouse,"129-storage");
            yield return Step(-5.54f,21.43f);
            yield return Step(-.73f,21.43f);
            yield return Step(5.36f,16.79f);
            yield return Visit(HubStop.Vendor,"130-supplier");
            yield return Step(4.35f,14.31f);
            yield return Step(10.47f,12.85f);
            yield return Step(12.06f,9.73f);
            CheckCampaign(NearDesk==HubStop.Range,"near range");
            yield return Shortcut(KeyCode.F);
            yield return Until(()=>game.map?.id==-1 && game.player!=null,"enter yard range");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>InGame && !game.InField,"return from yard range");
            yield return Shortcut(KeyCode.G);
            yield return Until(()=>Ready && !InGame && self!=null,"at checkpoint again");
            yield return Step(.7f,21.1f);
            yield return Step(.7f,32.46f);
            yield return Step(-5.24f,32.47f);
            yield return Visit(HubStop.Workshop,"131-workshop");
        }
    }
}

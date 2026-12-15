using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        const float CollectionSize=8.3f;
        static readonly string[] Samples={"shift","victoria","compact","forsa","ks-k","ks-m","granit","rubezh","ks-d","promyslovik"};
        Transform collection;
        internal void ShowCollection(bool on)
        {
            if(!host.CampaignTesting)return;
            display.gameObject.SetActive(!on);
            if(!on)
            {
                collection.gameObject.SetActive(false);
                Object.Destroy(collection.gameObject);
                collection=null;
                return;
            }
            collection=CampaignLibrary.Root(showroom,"Сравнение");
            collection.position=origin;
            const float unit=2*CollectionSize/810;
            string[] finishes={"coal","frost","pine","sand","coal","sand","pine","frost","pine","coal"};
            for(int i=0;i<Samples.Length;i++)
            {
                var keys=new[]{Samples[i],"fort","wedge",i==7?"horizon":null,"standard",null,null,null,finishes[i],null};
                var model=art.Rig(keys,collection);
                model.localRotation=Quaternion.Euler(6,-7,0);
                var renderers=model.GetComponentsInChildren<Renderer>();
                var bounds=renderers[0].bounds;
                foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                if(bounds.size.x<1.3f)throw new System.Exception("Missing sample "+Samples[i]);
                model.position+=origin+new Vector3(429+i/5*700-720,405-(136+i%5*147),0)*unit-bounds.center;
            }
            foreach(float x in new[]{-6f,8f})
            foreach(float y in new[]{-3f,6f})
            {
                var t=CampaignLibrary.Root(collection,"Свет");
                t.localPosition=new Vector3(x,y,-4);
                var l=t.gameObject.AddComponent<Light>();
                l.type=LightType.Point;l.range=12;l.intensity=19;l.color=C("E6EEFF");
            }
        }
        void DrawCollection()
        {
            Fill(0,0,1440,60,Ink);
            Text(36,0,135,60,"СДВИГ",25,Amber);
            Text(168,0,460,60,"Мастерская    /    10 моделей",20,Paper);
            Text(905,0,495,60,"Единый масштаб      /      "+ShiftAddress.Version,17,Hint,Right);
            Fill(720,76,1,716,Rule);
            for(int i=0;i<Samples.Length;i++)
            {
                int x=36+i/5*700,y=136+i%5*147;
                if(i%5!=0)Fill(x,y-74,665,1,Rule);
                Text(x,y-23,80,20,(i+1).ToString("00"),15,Warm);
                Text(x,y-2,175,30,i==0?"Смена":ItemName(Samples[i]),i==9?16:18,Paper);
            }
        }
    }

    public sealed partial class YardCoop
    {
        IEnumerator CatalogProof()
        {
            yield return PressAt(441,33);
            yield return Until(()=>game.page==Campaign.Page.Rack && game.state.fittings!=null,"workshop ready");
            if(testingDone)yield break;
            var models=game.state.fittings.Where(o=>o.slot==0).Select(o=>o.key).ToArray();
            CheckCampaign(models.Length==9 && game.state.me.gear[0].kind=="shift","nine drafts and personal starter");
            if(testingDone)yield break;
            var wallet=game.state.me.wallet;
            var original=game.state.rack;
            yield return PressAt(567,571);
            yield return Until(()=>game.PlatformPreview,"preview replacement");
            if(testingDone)yield break;
            yield return ShotCampaign("platform-preview");
            yield return PressAt(973,681);
            yield return Until(()=>game.state.rack.Select(p=>p.kind).SequenceEqual(
                new[]{models[1],"fort","wedge","standard","sand"}),"platform reset");
            if(testingDone)yield break;
            yield return ShotCampaign("platform-reset");
            yield return PressAt(889,110);
            yield return Until(()=>Campaign.Same(original,game.state.rack) && game.state.me.wallet==wallet,"undo platform reset");
            if(testingDone)yield break;
            foreach(string key in models)
            {
                string prefix=key=="ks-m"?"":key+"-";
                CheckCampaign(new[]{"First","Next","Next2","Next3"}.All(n=>
                    Resources.Load<AudioClip>("Range/"+prefix+n)!=null),"audio "+key);
                if(game.state.rack[0].kind!=key)
                {
                    game.Command("fit",0,key,game.state.rackRevision,modern:true);
                    yield return Until(()=>game.state.rack[0].kind==key,"draft "+key);
                }
                if(testingDone)yield break;
                if(key=="granit" || key=="ks-m" || key=="promyslovik")yield return ShotCampaign("catalog-"+key);
                if(key=="rubezh")
                {
                    CheckCampaign(game.state.rackStats.magazine==5,"rubezh standard");
                    yield return PressAt(120,395);
                    yield return ShotCampaign("rubezh-standard");
                    game.Command("fit",4,"double",game.state.rackRevision,modern:true);
                    yield return Until(()=>game.state.rackStats.magazine==10,"rubezh double");
                    if(testingDone)yield break;
                    yield return ShotCampaign("rubezh-double");
                    yield return PressAt(120,171);
                }
            }
            game.Command("fit",0,"ks-m",game.state.rackRevision,modern:true);
            yield return Until(()=>game.state.rack[0].kind=="ks-m" && game.state.rackStats.magazine==30,"30 in workshop");
            if(testingDone)yield break;
            game.ShowCollection(true);
            yield return ShotCampaign("catalog-all");
            game.ShowCollection(false);
            yield return PressAt(1212,688);
            yield return Until(()=>game.map?.id==-1 && game.player?.ammo==30 && !game.Loading,"trial");
            if(testingDone)yield break;
            CheckCampaign(game.previewMotion.AudioReady && game.reloadPose.Ready,"trial sound");
            yield return ShotCampaign("catalog-range");
            float until=Time.unscaledTime+5;
            while(game.player.shots<30 && Time.unscaledTime<until)
            {
                game.Move(0,0,false,true);
                yield return null;
            }
            game.Move(0,0,false,false);
            yield return Until(()=>game.RedMarks==5 && game.EndMarks==30,"thirty contacts and five red markers",3);
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>!game.InField && game.state.me.wallet==wallet &&
                game.state.me.gear[0].kind=="shift","trial preserves balance and gear");
            FinishCampaign();
        }

        IEnumerator GearProof()
        {
            yield return Shortcut(KeyCode.Tab);
            yield return Until(()=>game.PortraitActive && game.stock.width==4 && game.state.me.gear[0].kind=="shift","issued gear");
            if(testingDone)yield break;
            yield return PressAt(465,723);
            yield return ShotCampaign("152-issued");
            yield return PressAt(1090,300);
            yield return Until(()=>game.depot==Campaign.Depot.Trade && game.merchant==2,"pack shop");
            yield return ShotCampaign("153-shop");
            yield return PressAt(1120,662);
            yield return Until(()=>game.stock.personal.Any(i=>i.key=="bag20") && game.state.me.wallet==576000,"bought daypack");
            if(testingDone)yield break;
            yield return Shortcut(KeyCode.Tab);
            yield return PressAt(465,723);
            yield return PressAt(1110,551);
            yield return Until(()=>game.stock.ruck?.key=="bag20" && game.stock.width==5 && game.stock.load.limit==18000,"equipped daypack");
            if(testingDone)yield break;
            yield return ShotCampaign("154-equipped");
            yield return PressAt(1090,300);
            yield return Until(()=>game.stock.ruck?.id>0!=true && game.stock.width==4 && game.stock.personal.Count(t=>t.key=="bag20")==1,"returned pack once");
            yield return PressAt(272,143);
            yield return PressAt(184,211,true);
            yield return Until(()=>game.stock.ruck?.key=="bag30" && game.stock.width*game.stock.height==30 &&
                game.stock.load.limit==23000 && game.stock.items.Length==0,"30 slots, 23 kg");
            if(testingDone)yield break;
            yield return PressAt(465,723);
            yield return ShotCampaign("158-trek");
            yield return PressAt(1090,300);
            yield return Until(()=>game.stock.width==4 && game.stock.items.Count(t=>t.key=="bag30")==1,"shared return");
            yield return Shortcut(KeyCode.Escape);
            yield return PressAt(1063,33);
            yield return Until(()=>game.map?.id==-1 && game.player!=null,"issued test");
            yield return new WaitForSecondsRealtime(.45f);
            yield return ShotCampaign("155-shift");
            game.proofAim=true;
            yield return new WaitForSecondsRealtime(.34f);
            yield return ShotCampaign("156-shift-aim");
            game.proofAim=false;
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>InGame && !game.InField,"back from range");
            yield return PressAt(441,33);
            yield return Until(()=>game.page==Campaign.Page.Rack,"personal workbench");
            var r=game.state.rackRevision;
            game.Command("fit",0,"ks-k",r,modern:true);
            yield return Until(()=>game.state.rackRevision>r && game.state.rack[0].kind=="ks-k","changed draft");
            yield return Until(()=>game.state.quotes?.personal?.revision==game.state.rackRevision,"current personal price");
            if(testingDone)yield break;
            var price=game.state.quotes.personal.cost;
            long wallet=game.state.me.wallet;
            CheckCampaign(price>0,"new draft has a price");
            yield return ShotCampaign("156-workshop-price");
            yield return PressAt(1212,552);
            yield return Until(()=>game.window==Campaign.Window.Quote && game.ActiveQuote?.cost>0,"quote");
            if(testingDone)yield break;
            CheckCampaign(game.state.me.wallet==wallet && game.ActiveQuote.cost==price,"preview without payment");
            yield return PressAt(1034,184);
            yield return Until(()=>game.ActiveQuote==game.state.quotes.shared,"shared quote");
            yield return PressAt(796,184);
            yield return Until(()=>game.ActiveQuote==game.state.quotes.personal && game.state.me.wallet==wallet,"personal quote without payment");
            if(testingDone)yield break;
            yield return ShotCampaign("157-quote");
            long after=game.state.me.wallet-game.ActiveQuote.cost;
            yield return PressAt(887,666);
            yield return Until(()=>game.state.me.wallet==after && game.state.me.gear[0].kind=="ks-k" && game.stock.tool?.key=="ks-k","bought one");
            yield return PressAt(1212,688);
            yield return Until(()=>game.map?.id==-1 && game.player!=null,"test fitted");
            yield return Shortcut(KeyCode.E);
            yield return Until(()=>InGame && !game.InField && game.state.me.wallet==after && game.state.me.gear[0].kind=="ks-k","returned without another charge");
            FinishCampaign();
        }
    }
}

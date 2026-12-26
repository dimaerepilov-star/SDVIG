using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator MapProof06(string mode)
        {
            yield return Until(()=>game.atlas!=null,"initial atlas",30);
            if(testingDone)yield break;
            if(mode=="map")
            {
                yield return UI01Key("K");
                CheckCampaign(game.window==Campaign.Window.Map && game.journalTab==6,"notification opens pending decision directly");
                if(testingDone)yield break;
                yield return ShotCampaign("notification");
                yield return UI01Key("Escape");
            }
            yield return Until(()=>game.coop05?.members?.Count(m=>m.online)>=2,"atlas and two live clients",60);
            if(testingDone)yield break;
            var root=Directory.GetParent(campaignFolder).Parent.FullName;
            string Mark(string label)=>Path.Combine(root,label);
            void Signal(string label)=>File.WriteAllText(Mark(label),"ready");
            bool Has(string label)=>File.Exists(Mark(label));
            const string privateTitle="Личное 806", excerpt="Встреча у проходной", changed="Перенос встречи 807", marker="Сбор 806";
            bool Received()=>game.atlas.entries.Any(e=>e.kind=="news" && e.text==excerpt && string.IsNullOrEmpty(e.link));
            bool Private()=>JsonUtility.ToJson(game.atlas).Contains(privateTitle) || JsonUtility.ToJson(game.atlas).Contains(changed);
            bool Marked()=>game.atlas.marks.Any(m=>m.title==marker && m.author==1);
            int sector=game.atlas.sectors.First(m=>m.region>0).id;
            if(mode=="mapresume")
            {
                CheckCampaign(slot==1?Private():Received() && !Private(),"reload preserves personal note and recipient snapshot");
                CheckCampaign(((game.atlasLayers&8)!=0)==(slot==1),"local filters survive reload");
                Signal("reload"+slot);
                yield return Until(()=>Has("reload"+(3-slot)),"peer reloaded",35);
                if(!testingDone)FinishCampaign();
                yield break;
            }
            if(mode=="mapraid")yield return ProgressProof06();
            if(testingDone)yield break;
            yield return UI01Key("M");
            yield return Until(()=>game.window==Campaign.Window.Map,"M opens map");
            if(testingDone)yield break;
            Debug.Log($"[Atlas06] slot={slot} zone={game.atlasZone} screen={Screen.width}x{Screen.height} layers={game.atlasLayers}");
            yield return ShotCampaign("map");
            yield return UnknownFloorProof06(slot);
            if(testingDone)yield break;
            if(mode=="mapraid")
            {
                Campaign.AtlasPlace Peer()=>game.atlas.positions.FirstOrDefault(p=>p.id==3-slot);
                yield return Until(()=>Peer()?.live==true && game.radio06!=null,"live partner fix");
                if(testingDone)yield break;
                Signal("live"+slot);
                yield return Until(()=>Has("live"+(3-slot)),"both have a fix",35);
                if(slot==1)game.Tune06(receive:false);
                yield return Until(()=>Peer()?.live==false,"last fix after receiver disabled");
                if(testingDone)yield break;
                var stale=Peer();
                long tick=game.atlas.tick;
                yield return Until(()=>game.atlas.tick>=tick+15,"clock advances without a signal");
                var frozen=Peer();
                CheckCampaign(frozen!=null && !frozen.live && frozen.tick==stale.tick && frozen.x==stale.x && frozen.z==stale.z,"last position and original timestamp unchanged");
                Debug.Log($"[Atlas06] stale fix={stale.tick} now={game.atlas.tick} slot={slot}");
                yield return ShotCampaign("last-fix");
                Signal("lost"+slot);
                yield return Until(()=>Has("lost"+(3-slot)),"both lost connection",35);
                if(slot==1)game.Tune06(receive:true);
                yield return Until(()=>Peer()?.live==true && Peer().tick>stale.tick,"fresh fix after restore");
                if(testingDone)yield break;
            }
            if(slot==2)
            {
                yield return PressAt(1200,223);
                CheckCampaign((game.atlasLayers&8)==0,"hide group layer locally");
            }
            else
            {
                CheckCampaign((game.atlasLayers&8)!=0,"author group layer remains visible");
                yield return PressAt(1030,390);
                yield return Until(()=>game.atlas.places.Any(p=>p.source=="Карта"),"read carried plan");
            }
            if(testingDone)yield break;
            float zoom=game.atlasZoom;
            yield return WheelStorage05(500,400,-3);
            yield return Until(()=>game.atlasZoom>zoom,"map wheel zoom");
            if(testingDone)yield break;
            yield return ShotCampaign("zoom");
            if(mode=="mapraid" && slot==1)yield return AtlasToolsProof06();
            if(testingDone)yield break;
            yield return UI01Key("Escape");
            CheckCampaign(game.window!=Campaign.Window.Map,"escape leaves map");
            if(testingDone)yield break;
            yield return UI01Key("K");
            yield return Until(()=>game.window==Campaign.Window.Map,"K opens journal");
            if(testingDone)yield break;
            yield return ShotCampaign("journal");
            foreach(int tab in new[]{0,1,2,3,4,6})
            {
                yield return PressAt(tab==6?1210:205+170*tab,tab==6?70:139);
                CheckCampaign(game.journalTab==tab,"journal tab "+tab);
                if(testingDone)yield break;
                yield return ShotCampaign("tab-"+tab);
            }
            int Vote(int who)=>game.atlas.decisions.First(d=>d.id==1).votes.First(v=>v.id==who).choice;
            yield return PressAt(slot==1?300:650,440);
            yield return Until(()=>Vote(1)==1 && Vote(2)==2,"opposing votes visible",90);
            if(testingDone)yield break;
            Signal("opposed"+slot);
            yield return Until(()=>Has("opposed"+(3-slot)),"both saw disagreement",30);
            if(slot==2)yield return PressAt(300,440);
            yield return Until(()=>Vote(2)==1,"changed vote visible");
            CheckCampaign(game.atlas.decisions.First().result==0,"absent members prevent unanimity");
            if(testingDone)yield break;
            yield return ShotCampaign("pending");
            yield return PressAt(1090,440);
            CheckCampaign(game.window==Campaign.Window.None,"discussion deferred");
            if(testingDone)yield break;
            yield return UI01Key("K");
            yield return Until(()=>game.window==Campaign.Window.Map,"resume journal after defer");
            Signal("journal"+slot);
            yield return Until(()=>Has("journal"+(3-slot)),"peer reached journal",90);
            if(testingDone)yield break;
            if(slot==1)
            {
                game.AtlasSend("note",new Campaign.AtlasAction{title=privateTitle,text=excerpt,link=$"place:{sector}:12:14",pinned=true});
                yield return Until(()=>game.atlas.entries.Any(e=>e.title==privateTitle && e.pinned),"own private note");
                if(testingDone)yield break;
                int id=game.atlas.entries.First(e=>e.title==privateTitle).id;
                var selection=new Campaign.AtlasAction{id=id,peer=2,field="text"};
                game.AtlasSend("preview",selection);
                yield return Until(()=>game.atlas.preview==excerpt,"preview exact field");
                game.AtlasSend("cancel");
                yield return Until(()=>string.IsNullOrEmpty(game.atlas.preview),"preview cancelled");
                if(testingDone)yield break;
                game.AtlasSend("mark",new Campaign.AtlasAction{zone=sector,x=12,z=14,life=2,title=marker});
                yield return Until(()=>Has("before-share"),"recipient verified cancellation",35);
                if(testingDone)yield break;
                game.AtlasSend("preview",selection);
                yield return Until(()=>game.atlas.preview==excerpt,"preview before sending");
                selection.preview=game.atlas.preview;
                game.AtlasSend("share",selection);
                yield return Until(()=>Has("received"),"recipient saw exact excerpt",35);
                if(testingDone)yield break;
                game.AtlasSend("note",new Campaign.AtlasAction{id=id,title=privateTitle,text=changed});
                yield return Until(()=>game.atlas.entries.Any(e=>e.id==id && e.text==changed),"author edited note");
                game.AtlasSend("unmark",new Campaign.AtlasAction{id=game.atlas.marks.First(m=>m.title==marker).id});
                yield return Until(()=>Has("verified"),"recipient still has original excerpt",35);
            }
            else
            {
                yield return Until(Marked,"automatic group marker",35);
                CheckCampaign(!Private() && !Received() && game.atlas.marks.Length==1,"cancelled selection private and link did not create marker");
                if(testingDone)yield break;
                Signal("before-share");
                yield return Until(Received,"received only preview text",35);
                if(testingDone)yield break;
                Signal("received");
                yield return Until(()=>!Marked(),"post-edit marker removal",35);
                CheckCampaign(!Private() && Received(),"later changes private");
                if(testingDone)yield break;
                Signal("verified");
            }
            if(testingDone)yield break;
            Debug.Log($"[Atlas06] exchange complete slot={slot} tick={game.atlas.tick}");
            yield return UI01Key("Escape");
            CheckCampaign(game.window!=Campaign.Window.Map,"escape leaves journal");
            if(!testingDone)FinishCampaign();
        }
    }
}







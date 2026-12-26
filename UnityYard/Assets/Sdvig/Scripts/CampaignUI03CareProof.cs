using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal bool CareRadial03=>hudRadial;
        internal bool CareHud03=>showUI;
        internal bool CareClear03(Vector3 chest)=>view.HudClear(walk.view.transform.position,chest,frame.openGates);
        internal int CareRank03=>PracticeRank(2);
        internal int CarePatientId03=>patient;
        internal bool CareLost03=>hudCritical.width>0 && player.body.zones[3]==0 &&
            player.body.zones[2]==52 && player.body.bleeding==0;
        internal bool CareSeparated03=>hudExit.width>0 && hudCritical.width>0 && hudSlots.width>0 &&
            !hudExit.Overlaps(hudCritical) && !hudExit.Overlaps(hudSlots) && !hudCritical.Overlaps(hudSlots);
    }

    // One actual Unity viewpoint and a second independent local socket per fresh care world.
    public sealed partial class YardCoop
    {
        string CareStamp03(string label)
        {
            var a=game.player;
            var peer=Array.Find(game.frame.players,p=>p.id!=a.id);
            return FormattableString.Invariant($"[UI03-care] {label} frame={Time.frameCount} client={Time.unscaledTime:R} server={game.frame.time:R} actor={a.id} hp={a.health} state={a.body.state} bleed={a.body.bleeding} leg={a.body.zones[5]} kits={a.kits} action={a.action?.verb} left={a.action?.left:R} prompt={a.prompt?.verb} peer={peer?.id} peerDown={peer?.down:R} peerBleed={peer?.body?.bleeding} peerAction={peer?.action?.verb} radial={game.CareRadial03} hud={game.CareHud03} bodyUntil={game.hudBodyUntil:R} slotsUntil={game.hudSlotsUntil:R} ammoUntil={game.hudAmmoUntil:R} stanceUntil={game.hudStanceUntil:R}");
        }
        void CareSave03(Texture2D image,string label,string stamp)
        {
            if(!image){CheckCampaign(false,"UI03 missing frame "+label);return;}
            var png=image.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(campaignFolder,label+".png"),png);
            bool visible=false;
            for(int y=0;y<image.height && !visible;y+=23)
                for(int x=0;x<image.width;x+=23)
                    if(image.GetPixel(x,y).maxColorComponent>.05f){visible=true;break;}
            CheckCampaign(visible,"UI03 nonblack "+label);
            Destroy(image);
            Debug.Log(stamp);
        }
        IEnumerator CareShot03(string label)
        {
            yield return new WaitForEndOfFrame();
            if(testingDone)yield break;
            CareSave03(ScreenCapture.CaptureScreenshotAsTexture(),label,CareStamp03(label));
        }
        IEnumerator CareBoundary03(string label,Func<float> deadline)
        {
            float end=deadline();
            CheckCampaign(end>Time.unscaledTime,"UI03 active timer "+label);
            if(testingDone)yield break;
            while(Time.unscaledTime<end-.3f && !testingDone)yield return null;
            Texture2D before=null;
            string stamp=null;
            try
            {
                while(!testingDone)
                {
                    yield return new WaitForEndOfFrame();
                    CheckCampaign(Mathf.Abs(deadline()-end)<.001f || Time.unscaledTime<end,
                        "UI03 unchanged timer "+label);
                    if(testingDone)yield break;
                    if(Time.unscaledTime>=end)
                    {
                        var after=ScreenCapture.CaptureScreenshotAsTexture();
                        string afterStamp=CareStamp03(label+"-after");
                        CheckCampaign(before && Mathf.Abs(deadline()-end)<.001f,"UI03 boundary bracket "+label);
                        if(testingDone){if(after)Destroy(after);yield break;}
                        CareSave03(before,label+"-before",stamp);before=null;
                        CareSave03(after,label+"-after",afterStamp);
                        yield break;
                    }
                    if(before)Destroy(before);
                    before=ScreenCapture.CaptureScreenshotAsTexture();
                    stamp=CareStamp03(label+"-before");
                }
            }
            finally {if(before)Destroy(before);}
        }
        IEnumerator UI03CareProof()
        {
            bool medic=scenario=="ui03-medic";
            var args=Environment.GetCommandLineArgs();
            CheckCampaign(!Application.isBatchMode && walk.AutomatedInput && args.Contains("-testPort") &&
                !args.Contains("-yardServer") && !args.Contains("-proofRT") &&
                address.StartsWith("127.0.0.1:",StringComparison.Ordinal) && !string.IsNullOrEmpty(expectedWorld) &&
                slot==(medic?2:1),"UI03 isolated care world, actual rendered backbuffer");
            if(testingDone)yield break;
            yield return Until(()=>InGame && game?.player?.body?.zones?.Length==7 && game.stock?.bag!=null,"UI03 care field",25);
            if(testingDone)yield break;
            using(var friend=new YardSocket(address,"",directory,medic?1:2,expectedWorld))
            {
                StartCoroutine(ReceiveHelper(friend));
                yield return Until(()=>!game.Loading && game.frame.players.Length==2 &&
                    game.state.team.Length==2 && !friend.Closed,"UI03 independent socket, two players",20);
                if(testingDone)yield break;
                CheckCampaign(game.state.me.name==(medic?"Миша":"Север"),"UI03 resumed correct profile");
                if(testingDone)yield break;
                var other=game.frame.players.Single(p=>p.id!=game.player.id);
                var delta=other.Pos-game.player.Pos;
                game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,6);
                game.Move(0,0,false,false);
                ui01Keys=Array.Empty<string>();
                yield return null;
                int option=Array.IndexOf(args,"-careCase");
                string variant=option>=0?args[option+1]:"";
                if(variant is "29" or "299" or "30" or "301" or "31" or "wall")yield return CareNames03(variant,other.id);
                else if(variant=="exit")yield return CareExit03();
                else if(variant is "revive" or "nodefib" or "repeat")yield return CareRevive03(other.id,variant);
                else if(medic)yield return CareMedic03(other.id,variant);
                else yield return CarePatient03(friend,other.id);
                if(testingDone)yield break;
                if(variant!="exit" && variant!="repeat")CheckCampaign(!friend.Closed && game.frame.players.Length==2,"UI03 peer remained online");
            }
            ui01Keys=null;
            FinishCampaign();
        }

        IEnumerator CareNames03(string variant,int id)
        {
            float expected=variant=="wall"?6:int.Parse(variant)/(variant.Length==3?10f:1f);
            yield return new WaitForSecondsRealtime(.6f);
            var other=game.frame.players.Single(p=>p.id==id);
            var delta=other.Pos-game.player.Pos;
            var chest=other.Pos+Vector3.up*1.32f;
            game.Look(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,
                Mathf.Atan2(walk.view.transform.position.y-chest.y,delta.magnitude)*Mathf.Rad2Deg);
            game.Move(0,0,false,false);
            yield return new WaitForSecondsRealtime(.4f);
            var aim=walk.view.WorldToScreenPoint(chest);
            bool clear=game.CareClear03(chest);
            CheckCampaign(Mathf.Abs(delta.magnitude-expected)<.01f && clear==(variant!="wall") &&
                aim.z>0 && Mathf.Abs(aim.x-Screen.width*.5f)<Screen.height*.035f &&
                Mathf.Abs(aim.y-Screen.height*.5f)<Screen.height*.075f,
                $"UI03 sight distance={delta.magnitude:R} clear={clear} aim={aim}");
            if(testingDone)yield break;
            foreach(bool hidden in new[]{false,true})
            {
                var hud=bindings.Current.hud;
                hud.layouts[hud.active].elements[10].hidden=hidden;
                yield return null;
                yield return new WaitForEndOfFrame();
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                int ink=0;
                // Count the opaque DEC-083 panel behind the name or neutral marker.
                for(int y=image.height*337/810;y<image.height*369/810;y++)
                    for(int x=image.width*565/1440;x<image.width*875/1440;x++)
                    {
                        Color32 c=image.GetPixel(x,image.height-1-y);
                        if(Math.Abs(c.r-20)<=1 && Math.Abs(c.g-22)<=1 && Math.Abs(c.b-24)<=1)ink++;
                    }
                string label="sight-"+variant+(hidden?"-hidden":"-named");
                CareSave03(image,label,CareStamp03(label));
                bool visible=clear && expected<=30;
                CheckCampaign(visible?(hidden?ink>350 && ink<1800:ink>7000):ink<350,
                    "UI03 rendered "+label+" backgroundPixels="+ink);
                if(testingDone)yield break;
            }
        }

        IEnumerator CareExit03()
        {
            var exit=game.map.exits.Single(e=>e.id==4);
            yield return UI03Walk(exit.Pos,1.1f,false);
            if(testingDone)yield break;
            yield return Until(()=>game.player?.action?.verb=="exit","UI03 injured exit countdown",3);
            if(testingDone)yield break;
            yield return UI01Key("B");
            yield return CareShot03("injured-exit");
            CheckCampaign(game.player.body.bleeding==6 && game.player.action?.verb=="exit" &&
                game.CareSeparated03,"UI03 bleeding, slots and exit separated");
            if(testingDone)yield break;
            yield return Until(()=>game.window==Campaign.Window.Report && game.state.me.zone==0 && game.stock?.zone==0 &&
                game.state.me.lastTrip?.outcome=="delivered" && game.state.me.lastTrip.exit==exit.name,"UI03 injured exit report",16);
            if(!testingDone)yield return ShotCampaign("injured-report");
        }

        IEnumerator CareRevive03(int patient,string variant)
        {
            CampaignData.Actor Target()=>Array.Find(game.frame.players,a=>a.id==patient);
            int Count()=>game.stock.bag.Where(i=>i.key=="defib" && !i.Sealed).Sum(i=>i.qty);
            bool repeat=variant=="repeat",missing=variant=="nodefib";
            CheckCampaign(Target()?.body?.revived==repeat && Count()==(missing?0:1),"UI03 initial revival status and supply "+variant);
            if(testingDone)yield break;
            if(repeat)
            {
                yield return Until(()=>Target()?.body?.state==3,"UI03 previously revived actor reaches final state",16);
                if(testingDone)yield break;
                CheckCampaign(game.player.prompt?.verb!="revive" && Target().body.revived,"UI03 no second revival prompt");
                yield return CareShot03("revive-terminal");
                game.Command("interact",game.map.id,"revive",tile:patient);
                yield return Until(()=>game.message?.Contains("Объект уже недоступен")==true,"UI03 repeat rejected by server",3);
                if(testingDone)yield break;
                yield return Until(()=>Target()==null && game.state.team.Any(m=>m.id==patient && m.zone==0),
                    "UI03 terminal patient returned to hub",12);
                if(!testingDone)CheckCampaign(!game.Busy && Count()==1,"UI03 no second charge or revival");
                yield break;
            }
            yield return Until(()=>Target()?.body?.state==2 && game.player.prompt is {verb:"revive"} &&
                game.player.prompt.id==patient,"UI03 server offers defibrillator",16);
            if(testingDone)yield break;
            yield return CareShot03("revive-prompt");
            yield return UI01Key("I");
            yield return Until(()=>game.window==Campaign.Window.Care && game.CarePatientId03==patient,"UI03 revive assessment",2);
            if(testingDone)yield break;
            yield return CareShot03("revive-assessment");
            yield return UI01Key("Escape");
            yield return Until(()=>game.Captures,"UI03 close revive assessment",2);
            if(testingDone)yield break;
            yield return UI01Key("F");
            if(missing)
            {
                yield return Until(()=>game.message?.Contains("Возвращение недоступно")==true,"UI03 no defib refusal in HUD",2);
                if(testingDone)yield break;
                yield return CareShot03("revive-unavailable");
                game.Command("interact",game.map.id,"revive",tile:patient);
                yield return Until(()=>game.message?.Contains("Нужен дефибриллятор")==true,"UI03 missing defib rejected by server",3);
                if(!testingDone)CheckCampaign(!game.Busy && Count()==0 && Target()?.body?.state==2 &&
                    !Target().body.revived,"UI03 no false revival");
                yield break;
            }
            bool Started()=>game.player.action?.verb=="revive" && game.player.action.id==patient;
            yield return Until(Started,"UI03 defibrillator action",2);
            if(testingDone)yield break;
            CheckCampaign(Mathf.Abs(game.player.action.duration-3.8f)<.001f,"UI03 server revival duration 3.8");
            yield return CareShot03("revive-first");
            yield return UI01Key("X");
            yield return Until(()=>!game.Busy && game.player.prompt?.verb=="revive","UI03 cancel revival",2);
            if(testingDone)yield break;
            CheckCampaign(Count()==1 && Target()?.body?.state==2 && !Target().body.revived,"UI03 cancel preserved defib and patient");
            yield return CareShot03("revive-cancelled");
            yield return UI01Key("F");
            yield return Until(Started,"UI03 restarted defibrillator",2);
            if(testingDone)yield break;
            yield return Until(()=>!game.Busy && Target()?.body?.state==0 && Target().body.revived && Target().down==0 &&
                Target().health==26 && Count()==0,"UI03 revived once with one defibrillator and 26 health",8);
            if(!testingDone)yield return CareShot03("revive-success");
        }

        IEnumerator CareMedic03(int patient,string variant)
        {
            CampaignData.Actor Target()=>Array.Find(game.frame.players,a=>a.id==patient);
            yield return CareShot03("medic-01-peer");
            bool limb=variant is "limb" or "control";
            if(limb)
            {
                CheckCampaign(game.CareLost03,"UI03 lost arm function and second injury without bleeding");
                if(testingDone)yield break;
                yield return UI01Key("I");
                yield return Until(()=>game.window==Campaign.Window.Care && game.CarePatientId03==0,"UI03 own limb examination",2);
                if(testingDone)yield break;
                yield return CareShot03("medic-own-limb");
                yield return UI01Key("Escape");
                yield return Until(()=>game.Captures,"UI03 return after own examination",2);
                if(testingDone)yield break;
            }
            yield return Until(()=>game.player.prompt is {verb:"stabilize"} && game.player.prompt.id==patient &&
                Target()?.down>0,"UI03 server offers stabilisation",22);
            if(testingDone)yield break;
            yield return CareShot03("medic-02-prompt");
            if(variant!="")
            {
                int rank=variant=="empty" || limb?0:int.Parse(variant);
                if(limb)
                {
                    var zones=Target().body.zones;
                    CheckCampaign(zones[4]==(variant=="limb"?0:58) && zones[1]==(variant=="limb"?37:82),
                        $"UI03 hidden peer arm={zones[4]} torso={zones[1]}");
                    if(testingDone)yield break;
                }
                yield return UI01Key("I");
                yield return Until(()=>game.window==Campaign.Window.Care && game.CarePatientId03==patient &&
                    game.CareRank03==rank,"UI03 peer assessment rank "+rank,2);
                if(testingDone)yield break;
                yield return CareShot03("medic-assessment-"+variant);
                yield return UI01Key("Escape");
                yield return Until(()=>game.Captures,"UI03 assessment closed",2);
                if(testingDone)yield break;
                if(variant=="empty")
                {
                    yield return UI01Key("F");
                    yield return Until(()=>game.message?.Contains("Нужен бинт")==true,"UI03 unavailable aid explained",2);
                    if(testingDone)yield break;
                    yield return CareShot03("medic-unavailable");
                    CheckCampaign(!game.Busy && Target()?.body?.bleeding==6 &&
                        !game.stock.bag.Any(i=>i.key is "aid" or "bandage"),"UI03 no treatment without supplies");
                    yield break;
                }
            }
            int Bandages()=>game.stock.bag.Where(i=>i.key=="bandage").Sum(i=>i.qty);
            int kits=game.player.kits,shots=game.player.shots,bandages=Bandages();
            ui01Keys=new[]{"F"};
            yield return Until(()=>game.CareRadial03,"UI03 long press opens menu",2);
            if(testingDone)yield break;
            ui01Keys=Array.Empty<string>();
            yield return null;
            yield return CareShot03("medic-03-radial");
            CheckCampaign(!game.Busy && game.CareRadial03 && Target()?.body?.bleeding==6,"UI03 release did not trigger short action");
            if(testingDone)yield break;
            yield return UI01Key("X");
            yield return Until(()=>!game.CareRadial03 && !game.Busy && game.player.prompt?.verb=="stabilize","UI03 close radial without action");
            if(testingDone)yield break;
            yield return UI01Key("F");
            yield return Until(()=>game.player.action?.verb=="stabilize" && game.player.action.id==patient,"UI03 short press starts assistance",2);
            if(testingDone)yield break;
            yield return CareShot03("medic-04-first-action");
            CheckCampaign(game.player.action!=null && Mathf.Abs(game.player.action.duration-(1.55f-.2f*game.CareRank03))<.001f,
                $"UI03 aid rank={game.CareRank03} duration={game.player.action?.duration:R}");
            if(testingDone)yield break;
            yield return UI01Key("X");
            yield return Until(()=>!game.Busy && game.player.prompt?.verb=="stabilize","UI03 cancelled assistance",2);
            if(testingDone)yield break;
            CheckCampaign(Target()?.body?.bleeding==6 && game.player.kits==kits && Bandages()==bandages,"UI03 cancel kept injury and supply");
            if(testingDone)yield break;
            yield return CareShot03("medic-05-cancel");
            ui01Keys=new[]{"F"};
            yield return Until(()=>game.CareRadial03,"UI03 reopen radial",2);
            if(testingDone)yield break;
            ui01Keys=Array.Empty<string>();yield return null;
            yield return UI01Key("Mouse0");
            yield return Until(()=>game.player.action?.verb=="stabilize","UI03 explicit radial choice",2);
            if(testingDone)yield break;
            yield return CareShot03("medic-06-stabilize");
            yield return Until(()=>!game.Busy && Target()?.down==0 && Target()?.body?.bleeding==0,"UI03 peer woke after treatment",6);
            if(testingDone)yield break;
            Debug.Log($"[UI03-care] kits {kits}->{game.player.kits}, bandages {bandages}->{Bandages()}, shots {shots}->{game.player.shots}, radial={game.CareRadial03}");
            yield return Until(()=>bandages>0?Bandages()==bandages-1 && game.player.kits==kits:game.player.kits==kits-1,"UI03 spend bandage before aid kit",3);
            if(testingDone)yield break;
            CheckCampaign(game.player.shots==shots && !game.CareRadial03,
                "UI03 one supply used without firing");
            if(testingDone)yield break;
            yield return CareShot03("medic-07-recovered");
        }

        IEnumerator CarePatient03(YardSocket friend,int helper)
        {
            yield return Until(()=>game.player.body.bleeding==6 && game.player.down<=0 &&
                game.hudBodyUntil>Time.unscaledTime,"UI03 injury event before blackout",5);
            if(testingDone)yield break;
            yield return CareShot03("patient-01-bleeding");
            yield return UI01Key("F3");
            CheckCampaign(!game.CareHud03,"UI03 disable injury HUD");
            yield return CareShot03("patient-02-hidden");
            yield return UI01Key("F3");
            if(testingDone)yield break;
            yield return Until(()=>game.player.body.state==1 && game.Dimming>.92f,"UI03 unconscious after blood loss",18);
            if(testingDone)yield break;
            yield return CareShot03("patient-03-unconscious");
            friend.Send(JsonUtility.ToJson(new CampaignData.Request{type="interact",id=game.state.me.zone,
                text="stabilize",tile=game.player.id}));
            yield return Until(()=>game.frame.players.Any(a=>a.id==helper && a.action?.verb=="stabilize"),"UI03 second socket starts aid");
            if(testingDone)yield break;
            yield return CareShot03("patient-04-help");
            yield return Until(()=>game.player.down==0 && game.player.body.bleeding==0 && game.Dimming<.02f,
                "UI03 patient woke",7);
            if(testingDone)yield break;
            int kits=game.player.kits;
            CheckCampaign(game.player.body.zones[5]==18 && kits>0,"UI03 remaining injury and treatment available");
            if(testingDone)yield break;
            yield return UI01Key("H");
            yield return Until(()=>game.player.action?.verb=="treat","UI03 self treatment starts",2);
            if(testingDone)yield break;
            yield return CareShot03("patient-05-treat");
            yield return UI01Key("X");
            yield return Until(()=>!game.Busy,"UI03 cancelled self treatment",2);
            if(testingDone)yield break;
            CheckCampaign(game.player.kits==kits && game.player.body.zones[5]==18,"UI03 no healing or consumption after cancel");
            if(testingDone)yield break;
            yield return CareShot03("patient-06-cancel");
            yield return UI01Key("H");
            yield return Until(()=>game.player.kits==kits-1 && game.player.body.zones[5]>18 && !game.Busy,
                "UI03 one treatment confirmed",7);
            if(testingDone)yield break;
            CheckCampaign(game.hudBodyUntil-Time.unscaledTime>4.7f && game.hudBodyUntil-Time.unscaledTime<=5.001f,
                "UI03 five-second injury deadline");
            if(testingDone)yield break;
            yield return CareShot03("patient-07-treated");
            yield return CareBoundary03("patient-08-body",()=>game.hudBodyUntil);
        }
    }
}



using System;
using System.Linq;
using System.IO;
using System.Collections;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator CommsProof06()
        {
            var args=Environment.GetCommandLineArgs();
            string mode=args[Array.IndexOf(args,"-mode05")+1];
            var root=Directory.GetParent(campaignFolder).Parent.FullName;
            bool sender=slot==1;
            int peer=3-slot;
            string Mark(string key,int who)=>Path.Combine(root,mode+"-"+key+"-"+who);
            IEnumerator Sync(string key)
            {
                File.WriteAllText(Mark(key,slot),"ok");
                yield return Until(()=>File.Exists(Mark(key,peer)),"pair "+key,45);
            }
            yield return Until(()=>InGame && game.radio06!=null && game.coop05?.members?.Count(m=>m.online)>=2 &&
                !game.Loading,"two Unity clients and live tuning",60);
            if(testingDone)yield break;
            var prefs=bindings.Current;
            var tone=Enumerable.Range(0,640).Select(i=>.45f*Mathf.Sin(2*Mathf.PI*500*i/16000)).ToArray();
            float Energy(float[] data,int side)=>data==null?0:Mathf.Sqrt(data.Where((v,i)=>i%2==side).Average(v=>v*v));
            float previous=0;
            IEnumerator Stream(string label,bool radio,IEnumerator observe)
            {
                int before=game.received06;
                yield return Sync("stream-"+label);
                if(testingDone)yield break;
                if(sender)
                {
                    if(!radio)game.Command("chat06",0,"Проверка связи "+label);
                    float deadline=Time.unscaledTime+45;
                    int start=game.sent06;
                    while(!File.Exists(Mark("observed-"+label,peer)) && Time.unscaledTime<deadline)
                    {
                        if(!game.Transmit06(tone,!radio,radio))break;
                        yield return new WaitForSecondsRealtime(.04f);
                    }
                    CheckCampaign(File.Exists(Mark("observed-"+label,peer)) && game.sent06-start>=2,
                        "continuous transmission "+label+" packets="+(game.sent06-start));
                }
                else
                {
                    yield return Until(()=>game.received06>=before+2 && game.lastPacket06.radio==radio &&
                        (radio || game.history06.Any(m=>m.text=="Проверка связи "+label)),"live stream "+label);
                    if(!testingDone)yield return observe;
                    File.WriteAllText(Mark("observed-"+label,slot),"ok");
                }
                yield return Sync("stop-"+label);
                yield return new WaitForSecondsRealtime(.45f);
            }
            IEnumerator HudFrame(string label,bool visible,bool typing)
            {
                yield return ShotCampaign(label);
                CheckCampaign(game.CareHud03==visible && game.ChatTyping06==typing &&
                    game.ChatVisible06==(visible || typing) && game.SpeakerVisible06==visible &&
                    Time.unscaledTime-game.lastSpeech06<.3f && Time.unscaledTime-game.lastMessage06<5,
                    "F3 live chat and speaker "+label);
            }
            IEnumerator TravelWithRadio()
            {
                int region=mode=="commslink"?1:3;
                int initial=game.received06;
                CheckCampaign(game.state.me.zone==0 && game.SpeakerVisible06,"radio active at departure");
                game.Command("travel",region);
                yield return Until(()=>game.map?.region==region && game.player!=null && !game.Loading,
                    "listener travels during radio transmission to region "+region,30);
                if(testingDone)yield break;
                yield return new WaitForSecondsRealtime(.5f);
                int arrived=game.received06;
                yield return new WaitForSecondsRealtime(.65f);
                Debug.Log($"[COMMS06] travel region={region} before={initial} arrival={arrived} now={game.received06} relay={game.radio06.relay}");
                CheckCampaign(game.radio06.relay==(region==1) && (region==1?
                    game.received06>arrived && game.SpeakerVisible06 && game.lastPacket06.radio:
                    game.received06==arrived && !game.SpeakerVisible06),"radio route after live travel");
            }
            IEnumerator Frame(string label,bool radio,bool expected,bool threshold=false,bool button=true)
            {
                int before=game.received06;
                var left=game.localOut06;var right=game.radioOut06;
                yield return Sync("start-"+label);
                if(testingDone)yield break;
                if(sender)
                {
                    prefs.threshold06=threshold;
                    prefs.sensitivity06=label=="below"?60:10;
                    string key=radio?"radio06":"talk06";
                    var action=prefs.bindings.First(b=>b.id==key);
                    ui01Keys=button?new[]{action.primary}:Array.Empty<string>();
                    yield return null;
                    var input=label=="silent"?new float[640]:tone;
                    bool sent=game.Transmit06(input,bindings.Held("talk06"),bindings.Held("radio06"));
                    ui01Keys=Array.Empty<string>();yield return null;ui01Keys=null;
                    CheckCampaign(sent==(label!="silent" && label!="below" && label!="released"),"input gate "+label);
                    Debug.Log($"[COMMS06] {label} input={Energy(input,0):F5} sent={sent} count={game.sent06}");
                    if(sent)File.WriteAllText(Mark("pcm-"+label,slot),game.encoded06);
                }
                yield return Sync("sent-"+label);
                if(testingDone)yield break;
                if(!sender)
                {
                    if(expected)yield return Until(()=>game.received06==before+1,"receive "+label,10);
                    else yield return new WaitForSecondsRealtime(.55f);
                    if(testingDone)yield break;
                    CheckCampaign(game.received06==before+(expected?1:0),"packet count "+label);
                    if(expected)
                    {
                        var packet=game.lastPacket06;
                        var output=radio?game.radioOut06:game.localOut06;
                        float l=Energy(output,0),r=Energy(output,1);
                        CheckCampaign(packet.radio==radio && packet.text==File.ReadAllText(Mark("pcm-"+label,peer)) &&
                            (radio?game.localOut06==left:game.radioOut06==right) && l+r>0,"identical PCM and separate output "+label);
                        if(label.StartsWith("level",StringComparison.Ordinal))
                        {CheckCampaign(l+r>previous,"increasing power "+label);previous=l+r;}
                        if(label=="wall")CheckCampaign(packet.wall,"wall attenuation");
                        if(label=="position")CheckCampaign(packet.pan<-.5f && l>r*1.5f,"left-positioned source, stronger left channel");
                        if(label=="mutedGain")CheckCampaign(l+r<.1f,"member and reception attenuation");
                        Debug.Log($"[COMMS06] {label} left={l:F6} right={r:F6} pan={packet.pan:F3} gain={packet.gain:F4} wall={packet.wall} radio={packet.radio} speaker={game.speaker06}");
                        using(var file=new BinaryWriter(File.Create(Mark("output-"+label,slot))))
                            foreach(float sample in output)file.Write(sample);
                    }
                    else CheckCampaign(game.localOut06==left && game.radioOut06==right,"no new output "+label);
                }
                yield return Sync("done-"+label);
                yield return new WaitForSecondsRealtime(.12f);
            }
            if(mode=="comms")
            {
                game.Tune06(model:2);
                yield return Until(()=>game.radio06.model==2,"equip radio");
                yield return UI01Key("F11");
                CheckCampaign(game.window==Campaign.Window.Radio06,"open radio");
                yield return ShotCampaign("radio06");
                yield return UI01Key("Escape");
                // Closing radio commits a clone of the profile. Use the live
                // instance for subsequent changes, as the settings view does.
                prefs=bindings.Current;
                if(sender)
                {
                    yield return UI01Key("Return");
                    CheckCampaign(game.ChatTyping06,"Enter opens chat");
                    yield return UI01Key("Tab");
                    yield return UI01Key("W","M","K","F9");
                    CheckCampaign(game.ChatTyping06 && game.chatChannel06==1 && game.window==Campaign.Window.None,"Tab channel and world blocked");
                    game.chatText06="Точка сбора";
                    yield return UI01Key("Return");
                    CheckCampaign(!game.ChatTyping06,"Enter sends chat");
                }
                yield return Until(()=>game.history06.Any(m=>m.text=="Точка сбора" && m.channel==1),"chat delivery and history");
                yield return ShotCampaign("chat06");
                yield return Sync("chat");
                if(testingDone)yield break;
                for(int ch=0;ch<3;ch++)
                {
                    for(int visible=0;visible<2;visible++)
                    {
                        string text="Канал "+ch+" режим "+visible;
                        int count=game.notices06;
                        float timestamp=game.lastMessage06;
                        if(!sender)
                        {
                            prefs.visible06=visible==1?7:7^(1<<ch);
                            prefs.alerts06=visible==1?7^(1<<ch):7;
                        }
                        yield return Sync("channel-"+ch+visible);
                        yield return new WaitForSecondsRealtime(.18f);
                        if(sender)game.Command("chat06",ch,text);
                        yield return Until(()=>game.history06.Any(m=>m.text==text && m.channel==ch),"history "+text);
                        if(!sender)CheckCampaign((game.lastMessage06>timestamp)==(visible==1) &&
                            game.notices06-count==1-visible,"independent notification "+text);
                        if(testingDone)yield break;
                    }
                }
                prefs.visible06=prefs.alerts06=7;
                yield return new WaitForSecondsRealtime(.2f);
                if(sender)
                {
                    prefs.first06=2;
                    yield return UI01Key("F4");
                    CheckCampaign(game.quickCount06==1,"tap once");
                    ui01Keys=new[]{"F4"};
                    yield return Until(()=>game.window==Campaign.Window.Wheel06,"hold opens menu");
                    ui01Keys=Array.Empty<string>();yield return null;
                    CheckCampaign(game.quickCount06==1,"no duplicate action");
                    yield return ShotCampaign("wheel06");
                    yield return UI01Key("Escape");
                    var draft=bindings.Draft();
                    YardControls.Bind(draft,"action061",0,"Keypad7",true);
                    YardControls.Bind(draft,"talk06",0,"F12",true);
                    YardControls.Bind(draft,"radio06",0,"Keypad8",true);
                    YardControls.Bind(draft,"chat06",0,"Keypad9",true);
                    YardControls.Bind(draft,"nextChat06",0,"Keypad0",true);
                    bindings.Apply(draft);prefs=bindings.Current;
                    yield return UI01Key("Keypad9");
                    yield return UI01Key("Keypad0");
                    CheckCampaign(game.ChatTyping06 && game.chatChannel06==2 && game.history06.Count>=7 &&
                        game.window==Campaign.Window.None,"rebound chat, retained history and channel");
                    yield return UI01Key("Escape");
                    yield return UI01Key("Keypad7");
                    CheckCampaign(game.quickCount06==2,"rebound individual action");
                }
                yield return Until(()=>game.history06.Any(m=>m.text=="Вперёд") && game.history06.Any(m=>m.text=="Нужна помощь"),"quick commands");
                yield return Until(()=>Time.unscaledTime-game.lastMessage06>=4.5f,"pre-hide interval");
                CheckCampaign(game.ChatVisible06,"recent messages visible before deadline");
                float lastVisible=Time.unscaledTime;
                while(game.ChatVisible06 && Time.unscaledTime-game.lastMessage06<6)
                {lastVisible=Time.unscaledTime;yield return null;}
                Debug.Log($"[COMMS06] lastVisible={lastVisible-game.lastMessage06:F4} firstHidden={Time.unscaledTime-game.lastMessage06:F4}");
                CheckCampaign(!game.ChatVisible06 && lastVisible-game.lastMessage06<5 &&
                    Time.unscaledTime-game.lastMessage06<=5+Time.unscaledDeltaTime+.002f,"five second timeout at frame boundary");
                yield return Sync("quick");
                yield return Frame("silent",false,false);
                yield return Frame("below",false,false,true,false);
                yield return Frame("released",false,false,false,false);
                for(int level=0;level<3;level++)
                {
                    prefs.level06=level;
                    yield return Frame("level"+level,false,true,level==1,level!=1);
                }
                yield return Frame("radio",true,true);
                if(!sender){game.speech05[1]=.4f;prefs.receive06=30;}
                yield return Frame("mutedGain",true,true);
                if(!sender){game.speech05[1]=1;prefs.receive06=100;}
                foreach(string change in new[]{"channel","frequency","network","receive","equipment"})
                {
                    if(!sender)
                    {
                        game.Tune06(model:change=="equipment"?0:2,channel:change=="channel"?2:1,
                            frequency:change=="frequency"?433025:433000,network:change=="network"?2:1,receive:change!="receive");
                        yield return Until(()=>game.radio06.model==0 || game.radio06.channel==2 || game.radio06.network==2 ||
                            game.radio06.frequency!=433000 || !game.radio06.receive,"receiver change "+change);
                    }
                    yield return Frame(change,true,false);
                    if(!sender)
                    {
                        game.Tune06(model:2,channel:1,frequency:433000,network:1,receive:true);
                        yield return Until(()=>game.radio06.model==2 && game.radio06.channel==1 && game.radio06.network==1 &&
                            game.radio06.frequency==433000 && game.radio06.receive,"restore "+change);
                    }
                    if(testingDone)yield break;
                }
                yield return Frame("restored",true,true);
                game.Tune06(channel:7,network:3,frequency:434000);
                yield return Until(()=>game.radio06.channel==7 && game.radio06.network==3 && game.radio06.frequency==434000,"save radio settings");
            }
            else if(mode=="commsresume")
            {
                yield return new WaitForSecondsRealtime(.7f);
                CheckCampaign(game.received06==0 && game.localOut06==null && game.radioOut06==null &&
                    game.radio06.channel==7 && game.radio06.network==3 && game.radio06.frequency==434000 &&
                    game.radio06.model==2,"reconnect without stale audio, persisted equipment and tuning");
                yield return Frame("resume",true,true);
            }
            else if(mode=="commslink" || mode=="commsdead" || mode=="commsnorelay")
            {
                if(mode!="commsdead")yield return Stream("travel",true,TravelWithRadio());
                if(testingDone)yield break;
                yield return Frame("otherDistrict",false,false);
                yield return Frame("relay",true,mode=="commslink");
            }
            else
            {
                prefs.level06=mode=="commsfar"?0:2;
                yield return Frame(mode=="commswall"?"wall":"position",false,mode!="commsfar");
                if(sender)yield return UI01Key("Keypad5");
                yield return Sync("gesture");
                yield return new WaitForSecondsRealtime(.8f);
                if(sender)CheckCampaign(game.history06.Count(m=>m.gesture)==1,"one gesture sent by binding");
                else if(mode!="commsfar")CheckCampaign(game.history06.Count(m=>m.gesture)==(mode=="commsraid"?1:0),"line of sight gesture");
                if(mode=="commsraid")
                {
                    yield return Stream("hud-on",false,HudFrame("hud-on",true,false));
                    if(!sender)yield return UI01Key("F3");
                    yield return Stream("hud-off",false,HudFrame("hud-off",false,false));
                    if(!sender)yield return UI01Key("Return");
                    yield return Stream("hud-chat",false,HudFrame("hud-chat",false,true));
                    if(!sender)
                    {
                        yield return UI01Key("Escape");
                        CheckCampaign(!game.ChatVisible06 && !game.CareHud03,"closing chat preserves hidden HUD");
                        yield return UI01Key("F3");
                    }
                    yield return Stream("hud-restored",false,HudFrame("hud-restored",true,false));
                }
            }
            yield return Sync("finish");
            if(!testingDone)FinishCampaign();
        }
    }
}

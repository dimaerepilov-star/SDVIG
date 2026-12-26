using System.IO;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        YardControls profileBindings;
        internal YardControls bindings=>profileBindings??=new YardControls(Path.Combine(campaignTest?directory:walk.Mix.Folder??directory,"Controls"));
        internal string[] ui01Keys;
        bool controlsOverlay, lostInput, escape, previousEscape;
        internal void OpenControls()
        {
            if(settings.Active)return;
            bindings.Cancel();
            if(InGame)game.StopInput();
            else if(Ready && !menu)
            {
                var axes=controls.input;
                axes.forward=axes.right=0;axes.run=false;
                axes.seq=motion.Record(axes.zone,0,0,false,axes.yaw);
                socket.Send(JsonUtility.ToJson(controls));
            }
            walk.Capture(false);
            controlsOverlay=true;
            settings.Open(bindings,walk);
        }

        bool ReadControls()
        {
            // Menus never interrupt socket polling. An overlay owns input until its closing frame has ended.
            if(settings.Active)
            {
                if(campaignTest)CampaignWatch();
                previousEscape=!walk.AutomatedInput && Input.GetKey(KeyCode.Escape);
                if(!lostInput)settings.Tick();else settings.TickDisplay();
                return true;
            }
            if(controlsOverlay)
            {
                previousEscape=!walk.AutomatedInput && Input.GetKey(KeyCode.Escape);
                controlsOverlay=false;
                bindings.Cancel();
                if(ui01Keys!=null)bindings.Feed("blocked",Time.unscaledTime,ui01Keys);
                else if(!walk.AutomatedInput)bindings.Poll("blocked");
                clearFocus=true;
                walk.Capture(!front && !menu && Playing && (!InGame || game.Captures));
                return true;
            }
            bool scripted=campaignTest && (scenario=="ui01" || scenario=="ui02" || scenario=="ui02-resume" || scenario is "ui03-medic" or "ui03-patient" or "ui03-kit" or "ui03-wheel" or "ui04-a" or "ui04-b" or "ui04-rejoin-a" or "ui04-rejoin-b" or "ui05-storage" or "ui05-claim" or "ui05-claim-b" or "ui05-wide" or "ui05-resume" or "ui05-a" or "ui05-b" or "ui05-c" or "ui05-d") && ui01Keys!=null;
            bool blocked=lostInput || walk.AutomatedInput && !scripted;
            string context=blocked?"blocked":dispatch?"dispatch":front || menu?(activeEntry==""?"menu":"blocked"):
                InGame?game.BindingContext:"hub";
            bool back=scripted?System.Array.IndexOf(ui01Keys,"Escape")>=0:!blocked && Input.GetKey(KeyCode.Escape);
            escape=back && !previousEscape;
            previousEscape=back;
            if(scripted)bindings.Feed(context,Time.unscaledTime,ui01Keys);
            else if(!walk.AutomatedInput)bindings.Poll(context);
            if(!blocked && !escape && bindings.Down("settings")){OpenControls();return true;}
            return lostInput;
        }
        internal string hubPrompt;
        string activeEntry="";
        string HubKey(KeyCode key)=>Active?bindings.Hint(key,"hub"):key.ToString();
    }

    internal sealed partial class Campaign
    {
        internal string interactionPrompt, inventoryPrompt, helpPrompt;
        internal int CarriedId=>carried;
        internal bool CarriedTurned=>hoverFlip;
        internal bool CanRotate(int id)=>InBag(id) is Find item && goods.TryGetValue(item.key,out var kind) &&
            kind.w!=kind.h && (InField || !item.issued);
        internal int ReloadCommands {get;private set;}
        internal string FocusedEntry {get;private set;}
        YardControls Bindings=>host.bindings;
        string KeyLabel(KeyCode key,string context="field")=>Bindings.Hint(key,context);
        internal string BindingContext=>ChatTyping06?"chat":Loading || Typing07 || AtlasTyping || StorageTyping05 || window==Window.Group && FocusedEntry=="offer05" || typingTitle || window==Window.Profile || window==Window.Plans || collection?"blocked":
            window switch
            {
                Window.None=>InField?"field":page==Page.Rack?"rack":page==Page.Bag?"bench":"base",
                Window.Map=>fieldOrders?"orders":"map", Window.Pack=>"pack", Window.Care=>"care",
                Window.Report=>"report", Window.Lines=>"lines", _=>"modal"
            };
        internal void StopInput()
        {
            EndMic06();
            HudCancelInput();
            shotQueued=rotating=false;
            carried=fragment=0;
            if(dragging){dragging=false;draft=null;invalid=null;Rebuild();}
            if(Captures)Move(0,0,false,false);
            unfocus=true;
        }
        bool SelectSection(KeyCode key)
        {
            if(InField && (player==null || player.down>0 || zone<0 && key!=KeyCode.I && !(zone==-17 && (key==KeyCode.K || key==KeyCode.M))))
            {Say("Раздел недоступен в текущем состоянии или на полигоне.");return true;}
            switch(key)
            {
                case KeyCode.Tab:Open(window==Window.Pack?Window.None:Window.Pack);break;
                case KeyCode.I:
                    if(!HasBody)Say("В этом мире нет подробного состояния здоровья.");
                    else Open(window==Window.Care?Window.None:Window.Care);
                    break;
                case KeyCode.M:
                case KeyCode.K:

                    bool orders=key==KeyCode.K;
                    if(window==Window.Map && fieldOrders==orders)Open(Window.None);
                    else {Open(Window.Map);fieldOrders=orders;}
                    break;
                case KeyCode.P:
                    if(InField || state.me.hubDesk>0)Say("Развитие доступно за компьютером базы.");
                    else Go(page==Page.Skills && window==Window.None?Page.Board:Page.Skills);
                    break;
                default:return false;
            }
            return true;
        }

        static readonly KeyCode[] sectionKeys={KeyCode.Tab,KeyCode.I,KeyCode.M,KeyCode.K,KeyCode.P};
        static readonly string[] sectionNames={"Снаряжение","Здоровье","Карта","Задания","Навыки"};
        internal readonly Rect[] SectionRects=new Rect[5];
        readonly string[] sectionLabels=new string[5];
        int sectionFont;
        float MeasureSections()
        {
            var p=Bindings.Current;
            sectionFont=Mathf.Max(10,Mathf.RoundToInt(15*basis*p.text*.01f));
            textStyle.fontSize=sectionFont;
            textStyle.wordWrap=true;
            float width=Mathf.Min(WorkspaceRect.width,Mathf.Max(1350*basis*p.ui*.01f,sectionFont*66));
            float cell=width/sectionKeys.Length;
            float h=30*basis*p.ui*.01f;
            for(int i=0;i<sectionKeys.Length;i++)
            {
                string label=sectionNames[i]+"   "+KeyLabel(sectionKeys[i]);
                sectionLabels[i]=label;
                h=Mathf.Max(h,Mathf.Ceil(textStyle.CalcHeight(new GUIContent(label),cell-12))+6);
            }
            for(int i=0;i<sectionKeys.Length;i++)
                SectionRects[i]=new Rect(WorkspaceRect.center.x-width*.5f+i*cell,WorkspaceRect.yMax-h,cell,h);
            return h;
        }

        void SectionBar()
        {
            for(int i=0;i<sectionKeys.Length;i++)
            {
                var r=SectionRects[i];
                bool selected=i==0 && window==Window.Pack || i==1 && window==Window.Care ||
                    window==Window.Map && i==(fieldOrders?3:2);
                Fill(r.x,r.y,r.width,r.height,selected?PanelBg:r.Contains(mouse)?Over:Ink);
                if(selected)Fill(r.x,r.y,r.width,3,Amber);
                Text(r.x+6,r.y,r.width-12,r.height,sectionLabels[i],sectionFont,selected?Amber:Paper,Mid,true);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)){SelectSection(sectionKeys[i]);return;}
            }
        }
    }
}



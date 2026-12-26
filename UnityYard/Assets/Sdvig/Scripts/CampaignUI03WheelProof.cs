using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal float WheelDeadline03=>hudWheelUntil;
        internal void FeedWheel03(float delta)
        {
            if(host.CampaignTesting && Captures && !Busy)HudWheel(delta,Time.unscaledTime);
        }
    }

    public sealed partial class YardCoop
    {
        // This is a legacy sorting contract, not the district campaign. Both context
        // actions and all inventory/line revisions come from the loopback server.
        IEnumerator UI03WheelProof()
        {
            var args=Environment.GetCommandLineArgs();
            CheckCampaign(!Application.isBatchMode && walk.AutomatedInput && args.Contains("-testPort") &&
                !args.Contains("-yardServer") && !args.Contains("-proofRT") &&
                address.StartsWith("127.0.0.1:",StringComparison.Ordinal) && !string.IsNullOrEmpty(expectedWorld),
                "UI03 wheel isolated ordinary contract, real backbuffer");
            if(testingDone)yield break;
            yield return Until(()=>InGame && game.player!=null && !game.Loading && game.Captures &&
                game.map.id==3 && game.map.goal=="sorting" && !game.state.manual &&
                game.player.nearLine>0 && game.player.nearGate==0 && game.player.prompt?.verb=="search" &&
                game.stock?.box==game.player.prompt.id && game.interactionPrompt?.Contains("Обыскать")==true,
                "UI03 wheel existing console plus adjacent container",30);
            if(testingDone)yield break;
            int box=game.player.prompt.id,line=game.player.nearLine;
            bool LinePrompt()=>game.interactionPrompt?.Contains("Линия "+line)==true;
            bool SearchPrompt()=>game.interactionPrompt?.Contains("Обыскать")==true;
            var console=game.map.lines.Single(l=>l.id==line);
            int tile=Array.FindIndex(console.panel.cells,v=>v!=0);
            int revision=console.panel.revisions[tile],old=console.panel.cells[tile];
            Debug.Log($"[UI03-wheel] legacy sector=3 line={line} box={box} tile={tile} rev={revision} old={old} scripted delta");
            yield return EventShot03("wheel-01-search");
            game.FeedWheel03(1);
            yield return Until(LinePrompt,"UI03 wheel +1 selected console",1);
            if(testingDone)yield break;
            yield return EventShot03("wheel-02-list");
            float deadline=game.WheelDeadline03;
            yield return Until(()=>Time.unscaledTime>=deadline && SearchPrompt(),"UI03 wheel timeout restored primary",3);
            if(testingDone)yield break;
            yield return EventShot03("wheel-03-expired");
            yield return UI01Key("F");
            yield return Until(()=>game.window==Campaign.Window.Pack && game.stock.box==box &&
                game.stock.hidden==0 && game.stock.items.Any(i=>i.key=="lamp"),"UI03 wheel primary F completed container search",6);
            if(testingDone)yield break;
            yield return EventShot03("wheel-04-container");
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>game.Captures && SearchPrompt(),"UI03 wheel field after search");
            if(testingDone)yield break;
            game.FeedWheel03(-1);
            yield return Until(LinePrompt,"UI03 wheel -1 selected console",1);
            if(testingDone)yield break;
            yield return UI01Key("F");
            yield return Until(()=>game.window==Campaign.Window.Lines,"UI03 wheel F opened alternate action",3);
            if(testingDone)yield break;
            yield return EventShot03("wheel-05-console");
            yield return PressAt(230+97*(tile%4),243+97*(tile/4));
            yield return Until(()=>game.map.lines.Any(l=>l.id==line && l.panel.revisions[tile]==revision+1 &&
                l.panel.cells[tile]!=old),"UI03 wheel server acknowledged one tile turn",5);
            if(testingDone)yield break;
            yield return EventShot03("wheel-06-rotated");
            var changed=game.map.lines.Single(l=>l.id==line);
            Debug.Log($"[UI03-wheel] line={line} rev={changed.panel.revisions[tile]} cell={changed.panel.cells[tile]} box={box}");
            yield return Shortcut(KeyCode.Escape);
            yield return Until(()=>game.Captures && game.player.prompt?.id==box && SearchPrompt(),"UI03 wheel selection cleared after command");
            if(testingDone)yield break;
            yield return EventShot03("wheel-07-restored");
            FinishCampaign();
        }
    }
}

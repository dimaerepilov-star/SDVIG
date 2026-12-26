using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        IEnumerator Invitation204()
        {
            var args=Environment.GetCommandLineArgs();
            int marker=Array.IndexOf(args,"-invitationDir");
            bool ui02Pair=Array.IndexOf(args,"-ui02Pair")>=0;
            CheckCampaign((Application.isBatchMode || ui02Pair) &&
                walk.AutomatedInput && marker>=0 && marker+1<args.Length,
                "204 isolated invitation client");
            if(testingDone)yield break;
            string root=Path.GetFullPath(args[marker+1]);
            string FileAt(string name)=>Path.Combine(root,name);
            bool Seen(string name)=>File.Exists(FileAt(name));
            void Signal(string name,string value="ok")
            {
                File.WriteAllText(FileAt(name+".writing"),value);
                File.Move(FileAt(name+".writing"),FileAt(name));
            }
            IEnumerator Wait(string name)=>Until(()=>Seen(name),"204 exchange "+name,80);
            if(scenario=="invitation204-host")
            {
                yield return Until(()=>Ready && socket.Managed && host.StartsWith("127.0.0.1:",StringComparison.Ordinal),
                    "204 host manages separate server",30);
                if(testingDone)yield break;
                Open();
                yield return Until(()=>room?.routes?.Length==1 && room.routes[0].ip==ShiftAddress.Local,"204 loopback only");
                if(testingDone)yield break;
                RequestRoom("open");
                yield return Until(()=>Sharing,"204 initial code issued");
                if(testingDone)yield break;
                string revoked=room.invitation;
                RequestRoom("close");
                yield return Until(()=>!Sharing && !waitingRoom,"204 host revokes code");
                if(testingDone)yield break;
                RequestRoom("open");
                yield return Until(()=>Sharing && room.invitation!=revoked,"204 host issues new invitation");
                if(testingDone)yield break;
                Signal("invites.tmp",revoked+"\n"+room.invitation);
                yield return Wait("replacement");
                if(testingDone)yield break;
                yield return Until(()=>roster.Length==2 && online==2,"204 host sees two connected players");
                if(testingDone)yield break;
                string previous=room.invitation;
                if(ui02Pair)yield return PressAt(540,430);else RequestRoom("revoke");
                yield return Until(()=>!Sharing && room?.address==ShiftAddress.Local && !waitingRoom,"204 revoke keeps listener");
                if(testingDone)yield break;
                Signal("revoked-live");
                yield return Wait("old-rejected");
                if(testingDone)yield break;
                if(ui02Pair)yield return PressAt(540,496);else RequestRoom("open");
                yield return Until(()=>Sharing && room.invitation!=previous,"204 renewed invitation during active session");
                if(testingDone)yield break;
                roster=Array.Empty<Person>();
                nextPing=0;
                yield return Until(()=>roster.Length==2 && online==2,"204 partner still online after renewal");
                if(testingDone)yield break;
                Leave();
                Signal("host-left");
                FinishCampaign();
                yield break;
            }

            directory=FileAt("GuestProfiles");
            yield return Wait("invites.tmp");
            if(testingDone)yield break;
            var links=File.ReadAllLines(FileAt("invites.tmp"));
            bool valid=ShiftAddress.Parse(links[1],out var endpoint,out var current,out _);
            bool old=ShiftAddress.Parse(links[0],out _,out var revokedCode,out _);
            CheckCampaign(valid && old && current.Length==32 && current!=revokedCode &&
                endpoint.StartsWith("127.0.0.1:",StringComparison.Ordinal),"204 test invitations scoped to loopback");
            if(testingDone)yield break;
            IEnumerator Enter(string invitation)
            {
                SelectShift(ShiftTab.Visit);
                guestInvite=invitation;
                error=null;
                VisitShift();
                yield return null;
            }
            if(scenario=="invitation204-first")
            {
                yield return Enter(endpoint);
                yield return Until(()=>!Playing && error!=null && error.Contains("действующим кодом"),"204 address alone rejected");
                if(testingDone)yield break;
                string wrong=(current[0]=='A'?"B":"A")+current.Substring(1);
                foreach(var candidate in new[]{wrong,revokedCode})
                {
                    yield return Enter(endpoint+"#"+candidate);
                    yield return Until(()=>!Playing && error!=null && error.Contains("устарело"),
                        candidate==wrong?"204 wrong code rejected":"204 revoked code rejected on current listener");
                    if(testingDone)yield break;
                }
                yield return Enter(links[1]);
                yield return Until(()=>Ready && self!=null,"204 valid invitation admitted",30);
                if(testingDone)yield break;
                int actor=self.id;
                CheckCampaign(!socket.Managed && File.ReadAllText(HistoryFile).Trim()==endpoint,"204 history persists only address");
                if(testingDone)yield break;
                Signal("joined",actor.ToString());
                yield return Wait("cancelled");
                if(testingDone)yield break;
                Open();
                roster=Array.Empty<Person>();
                nextPing=0;
                yield return Until(()=>Ready && self?.id==actor && roster.Length==2 && online==2,
                    "204 first session still live after cancellation");
                if(testingDone)yield break;
                Signal("survived");
                yield return Until(()=>pendingReplacement!=null || !Playing,"204 original transport displaced",30);
                if(testingDone)yield break;
                if(pendingReplacement!=null)ResolveReplacement(false);
                CheckCampaign(!Playing,"204 displaced client cannot silently take back session");
                if(testingDone)yield break;
                Signal("displaced");
                yield return Wait("revoked-live");
                if(testingDone)yield break;
                ChooseHistory();VisitShift();
                CheckCampaign(!Playing && error?.Contains("истории")==true,"204 revoked history cannot continue");
                if(testingDone)yield break;
                yield return Enter(links[1]);
                yield return Until(()=>!Playing && error?.Contains("устарело")==true,"204 live revoked code rejected before busy replacement");
                if(testingDone)yield break;
                Signal("old-rejected");
                FinishCampaign();
                yield break;
            }

            yield return Wait("joined");
            if(testingDone)yield break;
            int first=int.Parse(File.ReadAllText(FileAt("joined")));
            historyDirectory=null;
            ChooseHistory();
            CheckCampaign(guestInvite==endpoint,"204 history selected from separate client");
            if(testingDone)yield break;
            VisitShift();
            CheckCampaign(!Playing && error!=null && error.Contains("истории"),"204 history cannot rejoin without invitation");
            if(testingDone)yield break;
            yield return Enter(links[1]);
            yield return Until(()=>pendingReplacement!=null,"204 busy profile requires confirmation");
            if(testingDone)yield break;
            var cancel=ReplacementButton(0,0,false);
            var confirm=ReplacementButton(0,0,true);
            CheckCampaign(!walk.CaptureRequested && cancel.Contains(new Vector2(130,160)) &&
                confirm.Contains(new Vector2(420,160)) && !cancel.Overlaps(confirm),
                "204 busy releases pointer for both dialog choices");
            if(testingDone)yield break;
            ResolveReplacement(false);
            CheckCampaign(!Playing && pendingReplacement==null && error=="Вход отменён." && menu &&
                !walk.CaptureRequested,"204 dialog cancellation leaves pointer free in menu");
            if(testingDone)yield break;
            Signal("cancelled");
            yield return Wait("survived");
            if(testingDone)yield break;
            yield return Enter(links[1]);
            yield return Until(()=>pendingReplacement!=null,"204 repeat still needs confirmation");
            if(testingDone)yield break;
            CheckCampaign(!walk.CaptureRequested && !menu,"204 repeat dialog keeps cursor free");
            if(testingDone)yield break;
            ResolveReplacement(true);
            CheckCampaign(pendingReplacement==null && walk.CaptureRequested,
                "204 confirmation restores gameplay capture intent");
            if(testingDone)yield break;
            yield return Until(()=>Ready && self?.id==first,"204 explicit replacement keeps actor",30);
            if(testingDone)yield break;
            Open();
            yield return Until(()=>online==2 && roster.Length==2 && Array.FindAll(roster,p=>p.id==first).Length==1,
                "204 one instance of replaced actor");
            if(testingDone)yield break;
            yield return Wait("displaced");
            if(testingDone)yield break;
            Signal("replacement");
            yield return Wait("host-left");
            if(testingDone)yield break;
            roster=Array.Empty<Person>();
            nextPing=0;
            yield return Until(()=>Ready && online==1 && roster.Length==1 && roster[0].id==first,
                "204 partner served after host leaves",24);
            if(testingDone)yield break;
            Leave();
            FinishCampaign();
        }
    }
}

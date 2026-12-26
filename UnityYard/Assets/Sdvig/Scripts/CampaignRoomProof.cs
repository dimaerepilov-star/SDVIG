using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    // Test launchers use a disposable profile and a private copy buffer. No access
    // to the desktop clipboard, and no active invitation in logs or screenshots.
    public sealed partial class YardCoop
    {
        IEnumerator InvitationProof(bool visitor)
        {
            yield return Until(()=>(menu || front) && !Playing,"room launcher");
            var args=Environment.GetCommandLineArgs();
            if(visitor)
            {
                CheckCampaign(shiftPage==ShiftTab.Visit,"join launcher goes to invitation");
                yield return ShotCampaign("04-guest");
                proofInvitation="sdvig://127.0.0.1:8827/#wrong";
                yield return PressAt(796,211);
                CheckCampaign(error!=null && guestInvite=="","invalid invite stays in menu");
                yield return ShotCampaign("05-invalid");
                proofInvitation=Environment.GetEnvironmentVariable("SDVIG_PROOF_GUEST");
                yield return PressAt(796,211);
                CheckCampaign(error==null && guestInvite!="" && guestInvite==proofInvitation,"paste private invite");
                if(testingDone)yield break;
                nickname="Диспетчер";
                yield return ShotCampaign("06-pasted");
                yield return PressAt(580,492);
                yield return Until(()=>Ready && self!=null && !menu,"guest joined",24);
                if(testingDone)yield break;
                CheckCampaign(!socket.Managed,"guest has no host tools");
                Open();
                yield return Until(()=>roster.Length==2 && latency>=0,"guest gets both participants");
                yield return ShotCampaign("07-roster");
                Resume();
            }
            else
            {
                if(front)
                {
                    yield return PressAt(120,316);
                    CheckCampaign(titlePage==TitlePage.Create && inviteAfterStart,"new world invitation defaults");
                    if(testingDone)yield break;
                    yield return ShotCampaign("01-new-world");
                    yield return PressAt(279,106+508);
                    yield return PressAt(279,106+508);
                }
                else
                {
                    CheckCampaign(shiftPage==ShiftTab.Session,"create launcher");
                    if(Array.IndexOf(args,"-homeWest")>=0)yield return PressAt(705,153);
                    yield return ShotCampaign("01-create");
                    nickname="Мастер";
                    yield return PressAt(570,494);
                }
                CheckCampaign(Playing,"create button launches local server");
                if(testingDone)yield break;
                yield return Until(()=>Ready && menu && room!=null && roster.Length==1,"private yard and local room management",24);
                if(testingDone)yield break;
                CheckCampaign(!Sharing && socket.Managed && room.routes.Length>0,"no active invite by default");
                if(Array.IndexOf(args,"-verifyAdapter")>=0)
                    CheckCampaign(room.routes[0].name=="Radmin VPN","Radmin VPN interface identified");
                if(testingDone)yield break;
                yield return ShotCampaign("02-network");
                yield return PressAt(577,494);
                yield return Until(()=>Sharing,"server accepted network selection");
                if(testingDone)yield break;
                yield return PressAt(458,494);
                CheckCampaign(proofInvitation==room.invitation && proofInvitation.Length>30,"copy private invitation");
                yield return ShotCampaign("03-copied");
                var transfer=Path.Combine(campaignFolder,"Invite.tmp");
                File.WriteAllText(transfer,proofInvitation);
                try
                {
                    yield return Until(()=>Array.Exists(roster,p=>p.name=="Диспетчер"),"invited guest online",60);
                }
                finally {File.Delete(transfer);}
                if(testingDone)yield break;
                CheckCampaign(online==2 && roster.Length==2,"two profiles on host");
                yield return ShotCampaign("08-party");
                yield return PressAt(88,264);
                CheckCampaign(shiftPage==ShiftTab.Sound,"open local mixer");
                yield return ShotCampaign("09-mixer");
                yield return PressAt(100,444);
                CheckCampaign(!menu,"return to yard");
            }
            if(Array.IndexOf(args,"-roomOrder")<0)yield return PartnerMovement(visitor);
        }

        IEnumerator PartnerMovement(bool visitor)
        {
            YardAvatar Other()=>crew.Find(a=>a!=own);
            yield return Until(()=>Other()!=null && atmosphere.Synced,"peer and shift clock");
            if(testingDone)yield break;
            if(visitor)
            {
                int n=Array.IndexOf(Environment.GetCommandLineArgs(),"-testDelay");
                if(n>=0)
                {
                    int delay=int.Parse(Environment.GetCommandLineArgs()[n+1]);
                    CheckCampaign(latency>=delay-10,"RTT measured "+latency+" ms");
                }
                yield return HomeWalk(.41f,3.54f);
                heading=walk.West?97:-97;
                yield return Shortcut(KeyCode.C);
                yield return Until(()=>Other()?.Stance==1,"host crouch acknowledged");
                yield return Shortcut(KeyCode.Z);
                yield return Until(()=>Other()?.Stance==2,"host prone acknowledged");
                yield return Shortcut(KeyCode.Z);
                yield return Until(()=>self.stance==0 && own.Motion=="idle","guest stands up");
                yield return Shortcut(KeyCode.Space);
                yield return Until(()=>self.air,"jump sent");
                Debug.Log("[Campaign] CLOCK "+(int)(atmosphere.Seconds*1000)+" "+Cycle.Weather);
                yield return Until(()=>Other()?.Stance==0 && !self.air,"host saw jump");
                yield return HomeWalk(.46f,.11f);
                heading=0;
            }
            else
            {
                yield return Until(()=>Other()?.Motion=="crouch","guest crouched",18);
                yield return Shortcut(KeyCode.V);
                tilt=13;
                yield return ShotCampaign("10-partner-crouch");
                yield return Shortcut(KeyCode.C);
                yield return Until(()=>Other()?.Motion=="prone" && own.Motion=="crouch","guest lying down");
                yield return ShotCampaign("10-partner-prone");
                yield return Shortcut(KeyCode.Z);
                yield return Until(()=>Other()?.Airborne==true,"guest jump received");
                Debug.Log("[Campaign] CLOCK "+(int)(atmosphere.Seconds*1000)+" "+Cycle.Weather);
                yield return Shortcut(KeyCode.Z);
                yield return Until(()=>!Other().Airborne && own.Motion=="idle","together at checkpoint");
                yield return Shortcut(KeyCode.V);
                tilt=10;
            }
        }
    }
}

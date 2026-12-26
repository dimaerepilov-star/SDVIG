using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal float hudStanceUntil,hudAmmoUntil,hudBodyUntil,hudSlotsUntil,hudTasksUntil;
        float hudWeaponUntil,hudHitUntil,hudWheelUntil,hudPressAt;
        int hudTarget,hudWheelTarget,hudWheelChoice;
        string hudVerb;
        bool hudRadial;
        readonly List<(string key,int count,float until)> hudItems=new();
        readonly List<string> hudPins=new();
        readonly Dictionary<string,int> hudCounts=new();

        void HudReset()
        {
            HudCancelInput();hudSuppressFire=false;hudPinPage=0;
            hudStanceUntil=hudAmmoUntil=hudBodyUntil=hudSlotsUntil=hudTasksUntil=0;
            hudWeaponUntil=hudHitUntil=heardUntil=hitUntil=0;
            hudItems.Clear();hudCounts.Clear();hudPins.Clear();
            interactionPrompt=null;
        }

        void HudCancelInput()
        {
            hudVerb=null;hudTarget=0;hudRadial=false;pendingMate05=0;
            hudWheelTarget=hudWheelChoice=0;hudWheelUntil=0;
        }

        void HudWeapon()=>hudWeaponUntil=hudAmmoUntil=Time.unscaledTime+4;

        void HudFrame(Frame snap,Actor me)
        {
            float now=Time.unscaledTime;
            if(player!=null)
            {
                if(me.stance!=player.stance)hudStanceUntil=now+2;
                if(me.shots>player.shots || me.reload>0 && player.reload<=0)hudAmmoUntil=now+4;
                if(zone<0 && me.hits>player.hits)hudHitUntil=now+1;
                if(me.health!=player.health || me.body?.state!=player.body?.state ||
                    me.body?.bleeding!=player.body?.bleeding ||
                    me.body?.zones?.Length==7 && (player.body?.zones==null || !me.body.zones.SequenceEqual(player.body.zones)) ||
                    me.action?.verb is "heal" or "treat" && player.action?.verb!=me.action.verb)
                    hudBodyUntil=now+5;
                if(me.down>0 || me.prompt?.verb!=player.prompt?.verb || me.prompt?.id!=player.prompt?.id)
                {
                    HudCancelInput();
                    interactionPrompt=null;
                }
            }
            if(zone>0 && hudPins.Count>0)
                foreach(var t in HudObjectives(snap))
                {
                    HudProgress(t.id,t.done,now);
                }
        }

        void HudProgress(string id,int done,float now)
        {
            if(!hudPins.Contains(id))return;
            if(hudCounts.TryGetValue(id,out int before) && done!=before)hudTasksUntil=now+5;
            hudCounts[id]=done;
        }

        void HudStock(Stock previous,Stock next)
        {
            if(zone<=0 || next?.zone!=zone || next.items==null || next.bag==null ||
                previous?.zone!=zone || previous.bag==null || previous.rev==next.rev)return;
            if(previous.activeSlot!=next.activeSlot)
            {
                HudWeapon();
                hudSlotsUntil=Time.unscaledTime+3;
            }
            // Compare totals, not item IDs. Splitting or moving a stack isn't a pickup.
            var delta=new Dictionary<string,int>();
            foreach(var item in previous.bag)
                {delta.TryGetValue(item.key,out int count);delta[item.key]=count-item.qty;}
            foreach(var item in next.bag)
                {delta.TryGetValue(item.key,out int count);delta[item.key]=count+item.qty;}
            float now=Time.unscaledTime;
            hudItems.RemoveAll(row=>row.until<=now);
            foreach(var pair in delta)
            {
                if(pair.Value<=0 || !goods.ContainsKey(pair.Key))continue;
                int index=hudItems.FindIndex(row=>row.key==pair.Key);
                int qty=pair.Value;
                if(index>=0){qty+=hudItems[index].count;hudItems.RemoveAt(index);}
                hudItems.Insert(0,(pair.Key,qty,now+3));
                if(hudItems.Count>3)hudItems.RemoveAt(3);
            }
        }

        static bool HudAid(Work prompt)=>prompt?.verb is "assist" or "revive" or "stabilize" or "help";
        bool HudAlternate=>player.nearGate>0 || player.nearLine>0 && !frame.complete;
        bool HudList=>!string.IsNullOrEmpty(player.prompt?.verb) && HudAlternate && !HudAid(player.prompt);

        void HudInput(bool pressed,bool secondary)
        {
            float now=Time.unscaledTime;
            hudSuppressFire=hudSuppressFire && Bindings.Held(KeyCode.Mouse0);
            if(Bindings.Down("checkAmmo"))hudAmmoUntil=now+4;
            if(Bindings.Down("quickSlots"))hudSlotsUntil=now+3;
            if(Bindings.Down("progress"))hudTasksUntil=now+5;
            if(Busy){HudCancelInput();return;}
            var p=player.prompt;
            if(HudAid(p))
            {
                if(pressed && !hudRadial){hudPressAt=now;hudTarget=p.id;hudVerb=p.verb;}
                if(hudVerb==null)return;
                if(hudTarget!=p.id || hudVerb!=p.verb){HudCancelInput();return;}
                if(Bindings.Held(KeyCode.F) && !hudRadial)
                {
                    if(now-hudPressAt>=Bindings.Current.hold)hudRadial=true;
                    return;
                }
                // A long press opens the menu. A second, explicit choice is required.
                if(hudRadial)
                {
                    if(Bindings.Down(KeyCode.X)){HudCancelInput();return;}
                    if(!Bindings.Down(KeyCode.Mouse0))return;
                    hudSuppressFire=true;
                }
                HudCancelInput();
                if(HudHasAid(p))StartAid04(p);
                else {message=HudAidTime(p);messageUntil=now+3;}
                return;
            }
            if(PartnerInput05(pressed,now))return;
            HudWheel(host.CampaignTesting?0:Input.mouseScrollDelta.y,now);
            if(pressed){Action(secondary || HudList && hudWheelChoice==1);HudCancelInput();}
        }

        void HudWheel(float delta,float now)
        {
            var p=player.prompt;
            if(now>=hudWheelUntil || p?.id!=hudWheelTarget)hudWheelChoice=0;
            if(HudList && delta!=0)
            {
                hudWheelChoice=1-hudWheelChoice;hudWheelTarget=p.id;hudWheelUntil=now+2;
            }

        }

        IEnumerable<(string id,string title,int done,int target)> HudObjectives(Frame current)
        {
            if(state.manual && map.region>0)
            {
                foreach(var m in state.missions)
                    if(Accepted(m.id) && MissionRoute(m)!=null && goods.TryGetValue(m.goal,out var item))
                        yield return ("district/"+m.id,item.name,m.count,m.required);
            }
            else if(map.required>0 && map.goal is "sorting" or "relay")
                yield return ("mission/"+zone,FieldName,current.count,map.required);
            if(state.factionJobs!=null)
                foreach(var task in state.factionJobs)
                    if(task.active)yield return ("faction/"+task.issuer+"/"+task.label,task.label,task.done,task.target);
            if(state.contacts==null || catalog.merchants==null)yield break;
            for(int i=0;i<catalog.merchants.Length && i<state.contacts.Length;i++)
            {
                var shop=catalog.merchants[i];var c=state.contacts[i];
                if(!c.active || c.trust<0 || c.trust>=shop.jobs.Length)continue;
                var task=shop.jobs[c.trust];
                yield return ("merchant/"+i+"/"+c.trust,task.label,c.done,task.target);
            }
        }

        void HudTogglePin(string id,int done)
        {
            if(hudPins.Remove(id)){hudCounts.Remove(id);return;}
            if(hudPins.Count>=3)return;
            hudPins.Add(id);hudCounts[id]=done;hudTasksUntil=Time.unscaledTime+5;
        }

        int hudPinPage;
        void HudPinControls()
        {
            var tasks=HudObjectives(frame).ToList();
            hudPins.RemoveAll(id=>!tasks.Any(t=>t.id==id));
            if(tasks.Count==0)return;
            hudPinPage=Mathf.Clamp(hudPinPage,0,tasks.Count-1);
            var task=tasks[hudPinPage];
            bool pinned=hudPins.Contains(task.id);
            if(Press(132,699,38,39,"‹",false,hudPinPage>0))hudPinPage--;
            Text(179,699,345,39,task.title,16,Paper);
            if(Press(528,699,38,39,"›",false,hudPinPage+1<tasks.Count))hudPinPage++;
            if(Press(900,699,389,39,pinned?"Снять с HUD":hudPins.Count>=3?"Закреплено 3 из 3":"Закрепить на HUD   "+hudPins.Count+" / 3",
                pinned,pinned || hudPins.Count<3))
            {
                HudTogglePin(task.id,task.done);
            }
        }
    }
}


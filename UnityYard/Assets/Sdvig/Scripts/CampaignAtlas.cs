using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using P=Sdvig.Yard.EntryPalette;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        [Serializable] internal class AtlasPoint
        {
            public float x,z;
            public Vector2 Value=>new Vector2(x,z);
        }
        [Serializable] internal class AtlasPlace:AtlasPoint
        {
            public int id,author,zone,floor,category,life;
            public string title="",source,kind="";
            public long tick;
            public bool live;
        }
        [Serializable] internal class AtlasAction:AtlasPlace
        {
            public int peer,choice;
            public string field="",link="",preview="",text="";
            public bool pinned;
            public AtlasPoint[] points;
        }
        [Serializable] internal class AtlasItem
        {
            public string key;
            public int needed,given,carried,stash,common;
            public bool stale;
        }
        [Serializable] internal class AtlasEntry
        {
            public int id,zone;
            public string title,kind,text,detail,source,status,faction,type,link;
            public bool pinned;
            public long tick;
            public AtlasItem[] items;
        }
        [Serializable] internal class AtlasMember
        {
            public int id,choice;
            public string name;
            public bool active,online,invited,approved;
        }
        [Serializable] internal class AtlasDecision
        {
            public int id,result;
            public string title,text;
            public string[] options;
            public AtlasMember[] votes;
        }
        [Serializable] internal class AtlasSnapshot
        {
            public long tick;
            public bool nav;
            public AtlasPlace[] positions,places,marks;
            public Sector[] sectors;
            public AtlasAction[] routes;
            public AtlasEntry[] entries;
            public AtlasDecision[] decisions;
            public AtlasMember[] members;
            public string preview;
        }
        [Serializable] class AtlasPacket { public AtlasSnapshot atlas; }
        [Serializable] class AtlasRequest { public string type="atlas",text; public AtlasAction atlas; }
        internal AtlasSnapshot atlas;
        internal int atlasZone,atlasLayers=127,journalTab,journalId;
        internal float atlasZoom=1;
        internal bool AtlasTyping=>window==Window.Map && FocusedEntry?.StartsWith("atlas-")==true;
        internal void AtlasSend(string verb,AtlasAction action=null)
            =>net.Send(JsonUtility.ToJson(new AtlasRequest{text=verb,atlas=action??new AtlasAction()}));
        string AtlasKey=>"atlas06."+Bindings.Folder+"."+Bindings.Current.name+"."+state.me.id+".";
        string atlasProfile;
        readonly int[] defaultLife=new int[8];
        void SaveAtlasSettings()
        {
            var profile=Bindings.Current.Clone();
            profile.atlasLayers=atlasLayers;profile.atlasDefaults=0;
            for(int i=0;i<8;i++)profile.atlasDefaults|=defaultLife[i]<<(2*i);
            try{Bindings.Apply(profile);}
            catch(Exception){Say("Не удалось сохранить настройки карты.",true);}
        }
        void ReceiveAtlas(string json)
        {
            var next=JsonUtility.FromJson<AtlasPacket>(json).atlas;
            if(next==null || state?.me==null)return;
            next.sectors??=Array.Empty<Sector>();
            next.positions??=Array.Empty<AtlasPlace>();next.places??=Array.Empty<AtlasPlace>();
            next.marks??=Array.Empty<AtlasPlace>();next.routes??=Array.Empty<AtlasAction>();
            next.entries??=Array.Empty<AtlasEntry>();next.members??=Array.Empty<AtlasMember>();next.decisions??=Array.Empty<AtlasDecision>();
            if(atlasProfile!=AtlasKey)
            {
                atlasProfile=AtlasKey;
                atlasLayers=Bindings.Current.atlasLayers & 127;
                for(int i=0;i<8;i++)defaultLife[i]=Mathf.Min(2,(Bindings.Current.atlasDefaults>>(2*i)) & 3);
            }
            if(next.decisions.Any(d=>d.result==0 && atlas?.decisions.Any(old=>old.id==d.id)==false) ||
                atlas==null && next.decisions.Any(d=>d.result==0))
            {
                decisionAlert=true;decisionUntil=Time.unscaledTime+4;
                Say(Bindings.Hint("orders")+"   Общее решение • открыть обсуждение");
            }
            atlas=next;
            if(!atlas.nav || !atlas.routes.Any(r=>r.id==targetRoute))targetRoute=0;
            if(follow!=0 && !atlas.positions.Any(p=>p.id==follow && p.live))follow=0;
        }
        Sector AtlasSector=>map?.id==atlasZone?map:state?.missions?.FirstOrDefault(m=>m.id==atlasZone && m.width>0)??atlas?.sectors.FirstOrDefault(m=>m.id==atlasZone)??atlas?.sectors.FirstOrDefault()??Current;
        bool Layer(int bit)=>(atlasLayers & (1<<bit))!=0;
        internal IEnumerable<AtlasPlace> AtlasPositions(Sector m)
            =>atlas==null || !Layer(5) || m==null?Enumerable.Empty<AtlasPlace>():
                atlas.positions.Where(p=>p.zone==m.id && (p.id!=state.me.id || atlas.nav));
        static string AtlasTime(AtlasPlace p)=>p.live?"В сети":"Последняя • "+Clock((int)(p.tick/30));
        string AtlasName(int id)=>id==state.me.id?"Вы":atlas.members.FirstOrDefault(a=>a.id==id)?.name??"Участник";
        bool HasPlan(Sector m,int floor)=>floor==0 || atlas?.places.Any(p=>p.zone==m.id && p.floor==floor && (p.kind=="plan" || p.kind=="survey"))==true;
        bool AtlasLevelAvailable(Sector m,int floor)=>HasPlan(m,floor) ||
            Layer(3) && atlas?.marks.Any(p=>p.zone==m.id && p.floor==floor)==true;
        internal int AtlasFloor=>level;
        internal int AtlasDisplayedZone=>AtlasSector?.id??0;
        internal bool AtlasHasGeometry=>AtlasSector!=null && HasPlan(AtlasSector,level) && (AtlasSector.region!=8 || level==-1);
        void AtlasText(float x,float y,float w,float h,string title,int size=16,Color? color=null,TextAnchor anchor=Left,bool wrap=false)
            =>Text(x,y,w,h,title,size,P.Glyph(color??P.Text),anchor,wrap);
        Rect atlasClip,atlasPressed;
        Vector2 atlasOffset;
        bool atlasInjected;
        EventType AtlasEvent=>atlasInjected && Event.current.type==EventType.Ignore?Event.current.rawType:Event.current.type;
        Vector2 AtlasBegin(Rect view,Vector2 scroll,Rect content)
        {
            scroll=CampaignScroll05.Begin(view,scroll,content);
            atlasClip=view;atlasOffset=view.position-(Vector2)Vector2Int.RoundToInt(scroll);
            Event.current.mousePosition=mouse-atlasOffset;
            return scroll;
        }
        void AtlasEnd(ref Vector2 scroll)
        {
            CampaignScroll05.End(ref scroll);
            atlasClip=default;atlasOffset=Vector2.zero;Event.current.mousePosition=mouse;
        }
        bool AtlasButton(float x,float y,float w,float h,string title,bool selected=false,bool enabled=true)
        {
            var r=new Rect(x,y,w,h);
            bool hot=GUI.enabled && enabled && (atlasClip.width==0 || atlasClip.Contains(mouse)) && r.Contains(mouse-atlasOffset);
            Fill(x,y,w,h,selected?P.Accent:hot?P.Line:P.Panel);
            AtlasText(x+5,y,w-10,h,title,15,selected?P.Background:enabled?P.Text:P.Secondary,Mid);
            if(!hot || Event.current.button!=0 || AtlasEvent is not (EventType.MouseDown or EventType.MouseUp))return false;
            r.position+=atlasOffset;
            bool down=AtlasEvent==EventType.MouseDown;
            if(atlasInjected)Debug.Log($"[Atlas06] button {title} type={Event.current.type}/{Event.current.rawType} pointer={mouse} rect={r} clip={atlasClip}");
            Event.current.Use();
            if(down){atlasPressed=r;GUI.FocusControl(null);return false;}
            if(atlasPressed!=r)return false;
            atlasPressed=default;Sound("ui",.5f);return true;
        }
        bool decisionAlert;
        float decisionUntil;
        float markStart=-1;
        bool AtlasInput()
        {
            if(window==Window.None && decisionAlert && Time.unscaledTime<decisionUntil && !ChatTyping06 && host.KeyDown(KeyCode.K))
            {Open(Window.Map);fieldOrders=true;journalTab=6;decisionAlert=false;return true;}
            if(window!=Window.Map)return false;
            if(AtlasTyping){if(host.KeyDown(KeyCode.Escape))unfocus=true;return true;}
            if((shareAction!=null || noteEditing || atlasTool!=0 || markStart>=0) && host.KeyDown(KeyCode.Escape))
            {CloseAtlasEditor();return true;}
            if(host.KeyDown(KeyCode.Q)){fieldOrders=false;NextLevel();return true;}
            if(fieldOrders)return false;
            if(Bindings.Down("atlasMark") && atlasHover){markStart=Time.unscaledTime;markPoint=atlasCursor;}
            if(markStart>=0 && !Bindings.Held("atlasMark"))
            {
                if(Time.unscaledTime-markStart>=Bindings.Current.hold && radialChoice>=0)
                    SendMark(radialChoice,defaultLife[radialChoice],categories[radialChoice]);
                markStart=-1;radialChoice=-1;
            }
            return false;
        }
        void CloseAtlasEditor()
        {
            if(shareAction!=null && atlas!=null)AtlasSend("cancel");
            shareAction=null;noteEditing=false;atlasTool=0;markStart=-1;drawing.Clear();radialChoice=-1;
            linkedPlace=0;centerLinkedPlace=false;dragMap=false;
        }
        void FieldMap(bool injected)
        {
            atlasInjected=injected && host.CampaignTesting;
            if(AtlasEvent==EventType.MouseDown)atlasPressed=default;
            if(atlasInjected)Debug.Log($"[Atlas06] map {Event.current.type}/{Event.current.rawType} pointer={mouse} enabled={GUI.enabled}");
            Fill(98,33,1244,744,P.Background);
            var m=AtlasSector;
            AtlasText(126,44,574,56,fieldOrders?"ПОЛЕВОЙ ЖУРНАЛ":"КАРТА   /   "+Status(m?.id??0),24);
            if(AtlasButton(730,42,182,61,"Карта",!fieldOrders)){CloseAtlasEditor();fieldOrders=false;}
            if(AtlasButton(917,42,187,61,"Задания",fieldOrders && journalTab!=6))
            {CloseAtlasEditor();fieldOrders=true;if(journalTab==6)journalTab=0;}
            if(AtlasButton(1110,42,204,61,"Решения"+(decisionAlert?"  •":""),fieldOrders && journalTab==6))
            {CloseAtlasEditor();fieldOrders=true;journalTab=6;decisionAlert=false;}
            if(atlas==null){AtlasText(126,136,720,52,"Синхронизация личных сведений…");return;}
            if(fieldOrders){AtlasJournal();return;}
            if(m==null)return;
            MapPanel(m,122,124,805,630,m==map);
            AtlasTools(m);
        }
    }
}

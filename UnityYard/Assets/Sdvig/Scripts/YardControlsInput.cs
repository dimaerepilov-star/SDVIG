using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class YardControls
    {
        sealed class Slot
        {
            internal string id,mode;
            internal string[] keys;
            internal float since,last=float.NegativeInfinity;
            internal bool pending,active,defer;
            internal string Trigger=>keys[keys.Length-1];
        }
        readonly List<Slot> slots=new List<Slot>();
        readonly HashSet<string> previous=new HashSet<string>(),sample=new HashSet<string>(),
            blocked=new HashSet<string>(),down=new HashSet<string>(),held=new HashSet<string>(),toggles=new HashSet<string>();
        string context;

        internal bool Down(KeyCode k)=>Down(Id(k,context));
        internal bool Held(KeyCode k)=>Held(Id(k,context));
        internal bool Down(string id)=>id!=null && down.Contains(id);
        internal bool Held(string id)=>id!=null && held.Contains(id);

        void Enter(string next)
        {
            blocked.UnionWith(previous);
            context=next;
            down.Clear();held.Clear();toggles.Clear();slots.Clear();
            if(next==null || next=="blocked")return;
            foreach(var b in Current.bindings)
            {
                if(Array.IndexOf(byId[b.id].contexts,next)<0)continue;
                Add(b.primary);Add(b.secondary);
                void Add(string chord)
                {
                    if(chord!="")slots.Add(new Slot{id=b.id,mode=b.mode,keys=chord.Split('+')});
                }
            }
            foreach(var s in slots)
                if(s.keys.Length==1 && Rank(s.Trigger)==3 && s.mode=="Press" &&
                    byId[s.id].initial.category!=Move)
                    s.defer=slots.Any(other=>other.keys.Take(other.keys.Length-1).Contains(s.Trigger));
            slots.Sort((a,b)=>b.keys.Length.CompareTo(a.keys.Length));
        }
        internal void Cancel()=>Enter(null);

        static string Scroll()=>Input.mouseScrollDelta.y>0?"WheelUp":Input.mouseScrollDelta.y<0?"WheelDown":null;
        internal static string Capture()
        {
            var chord=new List<string>();
            string trigger=Scroll();
            foreach(var key in keys)
            {
                var name=names[key];
                if(Input.GetKey(key) && !chord.Contains(name))chord.Add(name);
                if(trigger==null && Input.GetKeyDown(key) && (Rank(name)==3 || chord.Count>1))trigger=name;
                if(trigger==null && Input.GetKeyUp(key))trigger=name;
            }
            if(trigger==null || chord.Count>5)return null;
            if(chord.Count==1 && !Wheel(trigger) && !trigger.StartsWith("Mouse") && chord[0]==trigger)return null;
            chord.Remove(trigger);
            chord.Add(trigger);
            return chord.Count>5?null:Canonical(string.Join("+",chord));
        }

        internal void Poll(string next)
        {
            sample.Clear();
            foreach(var key in keys)if(Input.GetKey(key)||Input.GetKeyDown(key))sample.Add(names[key]);
            var wheel=Scroll();
            if(wheel!=null)sample.Add(wheel);
            Resolve(next,Time.unscaledTime);
        }

        // Test events are sampled before the same context, chord and timing resolver as Unity input.
        internal void Feed(string next,float time,params string[] keysHeld)
        {
            sample.Clear();
            foreach(var k in keysHeld)sample.Add(Key(k));
            Resolve(next,time);
        }

        readonly HashSet<string> consumed=new HashSet<string>();
        readonly Dictionary<string,int> specificity=new Dictionary<string,int>();
        void Resolve(string next,float time)
        {
            if(next!=context)Enter(next);
            blocked.IntersectWith(sample);
            consumed.Clear();down.Clear();held.Clear();specificity.Clear();
            // The longest matching chord wins. Equally specific matches suppress this trigger only.
            foreach(var s in slots)
            {
                if(s.keys.Length<2)break;
                bool matches=true;
                foreach(var k in s.keys)
                    if(!sample.Contains(k) || blocked.Contains(k)){matches=false;break;}
                if(!matches)continue;
                if(!specificity.TryGetValue(s.Trigger,out int length))specificity.Add(s.Trigger,s.keys.Length);
                else if(length==s.keys.Length)consumed.Add(s.Trigger);
            }
            foreach(var s in slots)
            {
                bool match=!consumed.Contains(s.Trigger);
                foreach(var k in s.keys)
                    if(!sample.Contains(k) || blocked.Contains(k)){match=false;break;}
                if(!match)
                {
                    if(s.defer && s.pending && !sample.Contains(s.Trigger))down.Add(s.id);
                    s.pending=s.active=false;
                    continue;
                }
                consumed.Add(s.Trigger);
                for(int i=0;i<s.keys.Length-1;i++)
                    if(Rank(s.keys[i])==3)consumed.Add(s.keys[i]);
                bool edge=Wheel(s.Trigger) || !previous.Contains(s.Trigger);
                if(edge)
                {
                    s.since=time;
                    switch(s.mode)
                    {
                        case "Hold":s.pending=true;break;
                        case "Double":
                            s.active=time-s.last<=Current.dbl;
                            s.last=s.active?float.NegativeInfinity:time;
                            break;
                        case "Toggle":
                            if(!toggles.Remove(s.id)){toggles.Add(s.id);down.Add(s.id);}
                            break;
                        default:
                            if(s.defer)s.pending=true;
                            else s.active=true;
                            break;
                    }
                    if(s.active)down.Add(s.id);
                }
                if(!s.defer && s.pending && time-s.since>=Current.hold)
                {
                    s.pending=false;s.active=true;down.Add(s.id);
                }
                if(s.active)held.Add(s.id);
            }
            held.UnionWith(toggles);
            previous.Clear();
            foreach(var k in sample)if(!Wheel(k))previous.Add(k);
        }
    }
}

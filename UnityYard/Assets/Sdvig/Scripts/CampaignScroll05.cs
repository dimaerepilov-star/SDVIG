using System.Collections.Generic;
using UnityEngine;

namespace Sdvig.Yard
{
    internal static class CampaignScroll05
    {
        readonly struct Pane
        {
            public readonly Vector2 pointer;
            public readonly Vector2 limit;
            public readonly bool hovered;
            public Pane(Rect viewport,Rect content)
            {
                pointer=Event.current.mousePosition;
                limit=Vector2.Max(Vector2.zero,content.size-viewport.size);
                hovered=GUI.enabled && viewport.Contains(Event.current.mousePosition) &&
                    (stack.Count==0 || stack.Peek().hovered);
            }
        }
        static readonly Stack<Pane> stack=new Stack<Pane>();
        internal static Vector2 Begin(Rect viewport,Vector2 position,Rect content)
        {
            var pane=new Pane(viewport,content);
            if(Debug.isDebugBuild && Event.current.rawType==EventType.ScrollWheel)
                Debug.Log($"[Scroll05] {viewport} mouse={Event.current.mousePosition} hovered={pane.hovered} type={Event.current.type} delta={Event.current.delta} enabled={GUI.enabled}");
            stack.Push(pane);
            position=Vector2.Min(pane.limit,Vector2.Max(Vector2.zero,position));
            var offset=Vector2Int.RoundToInt(position+content.position);
            GUI.BeginGroup(viewport);
            GUI.BeginGroup(new Rect(-offset.x,-offset.y,Mathf.Max(viewport.width,content.xMax),Mathf.Max(viewport.height,content.yMax)));
            return position;
        }
        internal static Vector2 Scroll(Vector2 position,Vector2 limit,Vector2 delta,bool horizontal)
        {
            if(horizontal || limit.y<=0){delta.x+=delta.y;delta.y=0;}
            return Vector2.Min(limit,Vector2.Max(Vector2.zero,position+delta*20));
        }
        internal static void End(ref Vector2 position)
        {
            GUI.EndGroup();
            GUI.EndGroup();
            var pane=stack.Pop();
            var e=Event.current;
            if(e.rawType==EventType.ScrollWheel)e.mousePosition=pane.pointer;
            if(!pane.hovered || !(e.type==EventType.ScrollWheel || e.type==EventType.Ignore && e.rawType==EventType.ScrollWheel))return;
            var next=Scroll(position,pane.limit,e.delta,e.shift);
            if(next==position)return;
            if(Debug.isDebugBuild)Debug.Log($"[Scroll05] {position} -> {next}");
            position=next;
            e.Use();
        }
    }
}

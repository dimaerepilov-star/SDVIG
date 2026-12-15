using System;
using System.Collections.Generic;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        // A fixed grid keeps the same bounds on the board, in the field and on
        // different screens. Moving the player cannot triangulate an objective.
        readonly List<(Rect bounds,string title,Color tint)> searchAreas=new List<(Rect,string,Color)>();

        bool HasObjective(string key)
        {
            var order=state.orders;
            if(!state.manual && order!=null && catalog.assignments!=null && order.chapter>=0 && order.step>=0 && order.chapter<catalog.assignments.Length)
            {
                var steps=catalog.assignments[order.chapter].steps;
                if(order.step<steps.Length && steps[order.step].@event==key)return true;
            }
            if(state.factionJobs!=null)foreach(var job in state.factionJobs)
                if(job.active && job.done<job.target && job.@event==key)return true;
            if(state.contacts!=null && catalog.merchants!=null)
                for(int i=0;i<state.contacts.Length && i<catalog.merchants.Length;i++)
                {
                    var c=state.contacts[i];
                    var jobs=catalog.merchants[i].jobs;
                    if(c.active && c.trust>=0 && c.trust<jobs.Length && c.done<jobs[c.trust].target &&
                        jobs[c.trust].@event==key)return true;
                }
            return false;
        }

        bool SearchItem(Point b)=>b.kind=="loose" && (Requested(b) || b.name=="airFilter" && HasObjective("airFilter"));

        void CollectSearchAreas(Sector m,int floor,bool field)
        {
            searchAreas.Clear();
            float span=m.region>0?76:18;
            float w=m.width/Mathf.Max(1,Mathf.RoundToInt(m.width/span));
            float h=m.depth/Mathf.Max(1,Mathf.RoundToInt(m.depth/span));
            void Area(Point p,string title,Color tint,float margin=0)
            {
                if(p==null || Floor(p,m)!=floor)return;
                var rect=new Rect(Mathf.Clamp(Mathf.Floor(p.x/w)*w,0,m.width-w),
                    Mathf.Clamp(Mathf.Floor(p.z/h)*h,0,m.depth-h),w,h);
                // The public bay centre can be close to a cell edge. Cover
                // the surrounding work area, including both sides of the aisle.
                if(margin>0)
                {
                    rect.xMin=Mathf.Min(rect.xMin,Mathf.Max(0,p.x-margin));
                    rect.xMax=Mathf.Max(rect.xMax,Mathf.Min(m.width,p.x+margin));
                    rect.yMin=Mathf.Min(rect.yMin,Mathf.Max(0,p.z-margin));
                    rect.yMax=Mathf.Max(rect.yMax,Mathf.Min(m.depth,p.z+margin));
                }
                for(int i=0;i<searchAreas.Count;i++)
                {
                    var a=searchAreas[i];
                    if(a.bounds!=rect && !a.bounds.Contains(new Vector2(p.x,p.z)))continue;
                    rect=Rect.MinMaxRect(Mathf.Min(a.bounds.xMin,rect.xMin),Mathf.Min(a.bounds.yMin,rect.yMin),
                        Mathf.Max(a.bounds.xMax,rect.xMax),Mathf.Max(a.bounds.yMax,rect.yMax));
                    searchAreas[i]=(rect,a.title.Contains(title)?a.title:a.title+" · "+title,a.tint);
                    return;
                }
                searchAreas.Add((rect,title,tint));
            }

            foreach(var l in m.lines)if(!l.running)Area(l,"Линия 0"+l.id,l.ready?Mint:Amber);
            var o=m.outing;
            if(o?.panel?.name!=null)
            {
                if(!o.unlocked)Area(o.panel,"Пульт",Aqua);
                if(o.available && !o.claimed)Area(o.stop,"Груз",Amber);
            }
            // Use public room types, never hidden inventory or discovery state.
            // A sorting line can replace both rooms of a given type. In that
            // case, suggest service buildings without identifying a spare shelf.
            void Premises(string label)
            {
                if(m.district?.buildings==null)return;
                int count=0;
                foreach(var b in m.district.buildings)
                {
                    if(b.kind is not ("depot" or "dispatch" or "store" or "garage" or "shop" or "post" or "depotHall" or "office" or "mill" or "vault" or "cabin" or "station"))continue;
                    Area(new Point{x=(b.x1+b.x2)*.5f,z=(b.z1+b.z2)*.5f},label,Amber,6);
                    if(++count==2)break;
                }
            }
            void Supply(string key,string label)
            {
                string kind=key switch {"powerCell"=>"office","airFilter"=>"compressors","seal"=>"shelves",_=>null};
                if(kind==null)return;
                bool found=false;
                foreach(var bay in m.bays)if(bay.kind==kind)
                {
                    Area(bay,label,Mint,4);
                    found=true;
                }
                if(!found)Premises(label);
            }
            if(floor==0)
            {
                if(m.region==0)
                {
                    var duty=state.manual?null:state.duty;
                    bool requested=duty is {paid:false,serial:>0} && duty.have<duty.qty;
                    if(requested)Supply(duty.key,duty.key=="airFilter" && HasObjective("airFilter")?"КПП · Фильтр":"КПП");
                    if(HasObjective("airFilter") && (!requested || duty.key!="airFilter"))Supply("airFilter","Фильтр");
                }
                if(HasObjective("search"))Premises("Обыск");
            }
            if(!field)return;
            if(frame.air is {duration:>0} flight)Area(flight,"Эйрдроп",Amber);
            foreach(var t in frame.targets)if(t.kind=="relay" && t.hp>0)Area(t,"Реле",Aqua);
            foreach(var b in frame.caches??Array.Empty<Point>())
                if(SearchItem(b))Area(b,Requested(b)?"КПП":"Фильтр",Mint);
            int metalAreas=HasObjective("scrap")?2:0;
            foreach(var d in frame.drops)
            {
                if(!string.IsNullOrEmpty(d.sample))Area(d,"Комплект",Aqua);
                else if(metalAreas>0 && d.kind=="material" && Floor(d,m)==floor)
                {
                    Area(d,"Металл",Amber);
                    metalAreas--;
                }
            }
        }

        void SearchHud()
        {
            if(Event.current.type!=EventType.Repaint)return;
            CollectSearchAreas(map,Floor(player,map),true);
            foreach(var a in searchAreas)
                if(a.bounds.Contains(new Vector2(player.x,player.z)))
                {
                    Fill(573,89,294,30,Glass);
                    Text(580,89,280,30,"Зона поиска  ·  "+a.title,15,a.tint,Mid);
                    break;
                }
        }
    }
}

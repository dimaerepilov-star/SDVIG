using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static readonly Color QuestBg=C("203F62"),QuestEdge=C("5DA9EF"),
            ReadyBg=C("255C40"),BenchBg=C("66501D");
        Find hovered;
        bool onKit,dim;
        int[] hoverLinks;
        int[] HandLinks(int slot)=>slot==ActiveHand?stock.equippedLinks:stock.standby?.links??stock.loanLinks;
        internal Vector2? proofHover;

        void BeginHighlights()
        {
            if(host.CampaignTesting && proofHover is Vector2 pin)mouse=pin+Vector2.right*BagInset;
            hovered=null;
            int hand=new Rect(378,HasBody?516:522,214,HasBody?36:68).Contains(mouse)?1:
                HasBody && new Rect(378,554,214,36).Contains(mouse)?2:0;
            onKit=hand!=0 && (hand==ActiveHand || SecondReady);
            hoverLinks=onKit?HandLinks(hand):null;
            var list=SourceItems;
            int first=stashPage*BatchSize;
            for(int i=0;i<BatchSize && first+i<list.Length;i++)
                if(new Rect(64,182+i*62,292,59).Contains(mouse)){hovered=list[first+i];break;}
            if(hovered==null)foreach(var a in stock.bag)
            {
                var kind=goods[a.key];
                float w=(a.turned?kind.h:kind.w)*Cell-3,h=(a.turned?kind.w:kind.h)*Cell-3;
                if(new Rect(GridX+a.col*Cell,GridY+a.row*Cell,w,h).Contains(mouse)){hovered=a;break;}
            }
            if(carried!=0 || fragment!=0){onKit=false;hovered=null;}
            dim=(onKit || hovered!=null && (goods[hovered.key].slot>=0 || hovered.key.StartsWith("ammo",System.StringComparison.Ordinal))) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }

        static bool Linked(int[] ids,Find part)=>part!=null && !part.Sealed &&
            ids!=null && Array.IndexOf(ids,part.id)>=0;

        bool QuestItem(Find item)
        {
            if(item==null)return false;
            if(state.manual)return !item.Sealed && (item.key=="parcel" || Wanted(item.key)>0 ||
                InField && !item.brought && DistrictGoal(item.origin,item.key)!=null ||
                HasObjective(item.key=="metal"?"scrap":item.key));
            return goods[item.key].quest || Wanted(item.key)>0 ||
                item.key=="metal" && state.orders is {chapter:1,step:0};
        }

        Color ItemBackground(Find item,Color normal,out bool matched)
        {
            // Null represents the equipped kit. The same relation is used in either direction.
            bool body=item==null || goods[item.key].slot==0;
            var part=body?hovered:item;
            var links=body?(item==null?stock.equippedLinks:item.links):onKit?hoverLinks:hovered?.links;
            matched=part!=null && item!=hovered && (body || onKit || hovered!=null && goods[hovered.key].slot==0)
                    && Linked(links,part);
            if(matched)return goods[part.key].benchOnly?BenchBg:ReadyBg;
            var bg=QuestItem(item)?QuestBg:normal;
            bool hot=item==null?onKit:hovered==item;
            return !hot && dim?Color.Lerp(bg,Dark,.65f):bg;
        }
        void ItemRow(Find item,float x,float y,float w,float h,Color normal)
        {
            Color bg=ItemBackground(item,normal,out bool match);
            bool outline=match && QuestItem(item);
            if(outline)Fill(x,y,w,h,QuestEdge);
            float pad=outline?2:0;
            Fill(x+pad,y+pad,w-pad*2,h-pad*2,bg);
        }
    }
}

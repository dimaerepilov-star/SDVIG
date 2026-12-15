using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static int PackCells(int width)=>width==6?30:width*4;
        int PackLimit(int width)=>catalog.packLimits[width-4]+state.effects.capacityBonus;
        string PackDescription(int width)=>PackCells(width)+" ячеек. До перегруза "+Mass(PackLimit(width))+
            (width==6?". Скорость −3%.":width==4?". Скорость +3%.":". Без штрафа к скорости.");
        void OpenPackShop()
        {
            OpenSupply(Depot.Trade);
            SetMerchant(2);
            selection=Math.Max(0,Array.FindIndex(state.factions.contacts[2].offers,o=>o.key==(stock.width<5?"bag20":"bag30")));
        }
        void PackDetails(StockKind kind,bool worn)
        {
            int width=kind.packWidth,count=PackCells(width);
            int diff=count-PackCells(stock.width);
            string delta=diff==0?"":"   ("+(diff>0?"+":"")+diff+")";
            PairText(987,346,384,"Ячейки",count+delta,diff>0?Mint:diff<0?Amber:Paper);
            PairText(987,389,384,"Предел нагрузки",Mass(PackLimit(width)),Paper);
            PairText(987,432,384,"Скорость",width==4?"+3%":width==6?"−3%":"Без изменений",width==4?Mint:width==6?Amber:Paper);
            if(InField)
            {
                Para(987,504,380,128,worn?(state.keepGear || width==4?"Этот рюкзак останется у тебя при гибели.":state.manual?"Если погибнешь, рюкзак сможет вынести только напарник до конца этого рейда.":"При гибели рюкзак можно вернуть через напарника."):
                    "Вынеси его через любой выход и переложи в тайник. На базе рюкзак можно надеть.",17);
                return;
            }
            if(!worn)
            {
                Para(987,504,380,172,(stock.ruck?.id>0?"Прежний рюкзак уйдёт в личный тайник. ":"")+
                    "Вещи останутся с тобой. Если места не хватит, игра отменит замену.",17);
                return;
            }
            var spare=Array.FindAll(stock.personal,x=>goods[x.key].packWidth>0);
            if(spare.Length==0)
            {
                Para(987,504,382,132,"Новые рюкзаки ищи в вылазках или у торговца. При снятии личного рюкзака вернётся стартовый на 16 ячеек.",17);
            }
            else
            {
                Text(987,493,380,34,"В личном тайнике",17,Hint);
                int row=0;
                foreach(string key in new[]{"bag20","bag30"})
                {
                    var other=Array.Find(spare,item=>item.key==key);
                    if(other==null)continue;
                    var k=goods[key];
                    if(Press(987,534+row++*52,388,45,"Надеть   ·   "+k.name+"   /   "+PackCells(k.packWidth)+" яч.",false,true,16))
                        Exchange("wear",other.id,fromBox:-1);
                }
            }
            if(stock.ruck?.id>0 && Press(987,682,388,48,"Рюкзаки у торговца"))OpenPackShop();
        }
    }
}

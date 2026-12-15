using System;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        bool useCommon;
        internal Quote ActiveQuote=>useCommon?state.quotes?.shared:state.quotes?.personal;
        void DraftQuote()
        {
            Sheet(194,62,1052,680,"Подтверждение сборки");
            Text(231,160,517,54,ItemName(state.rack[0].kind),25,Paper);
            if(Tab(728,159,202,53,"Только своё",!useCommon,17))useCommon=false;
            if(Tab(930,159,277,53,"Подключить общий склад",useCommon,17))useCommon=true;
            var q=ActiveQuote;
            if(q==null){Text(237,212,926,58,"Получаем цены…",21,Hint);return;}
            Fill(231,223,975,1,Rule);
            void Source(string title,string[] keys,int row,Color color)
            {
                float y=235+row*104;
                Text(231,y,516,33,title,17,color);
                Para(231,y+33,510,62,keys?.Length>0?string.Join("  ·  ",keys.Select(k=>ItemName(k))):"—",16,keys?.Length>0?Paper:Hint);
            }
            Source("Из тайника",q.@private,0,Mint);
            Source("С общего склада",q.shared,1,Aqua);
            Source("Нужно купить",q.missing,2,Amber);
            Fill(764,246,442,295,PanelBg);
            void Row(string title,string amount,int row,Color color)=>PairText(786,259+row*45,398,title,amount,color,17);
            Row("Цена всех деталей",Rubles.Format(q.replacement),0,Paper);
            Row("При продаже",Rubles.Format(q.sale),1,Hint);
            Row("Вес снаряжения",Mass(q.weight)+" / "+Mass(q.limit),2,q.weight>q.limit?Amber:Paper);
            Row("В кошельке",Rubles.Format(state.me.wallet),3,Paper);
            Fill(786,448,397,1,Rule);
            PairText(786,466,398,"К оплате",Rubles.Format(q.cost),Amber,21);
            bool ok=string.IsNullOrEmpty(q.reason);
            Para(232,561,956,57,ok?(q.sourceId>0?"Найдена готовая сборка. Состояние и история сохранятся.":
                (stock?.wearing>0?"Текущий комплект вернётся в тайник. ":"")+"На полигоне примерка бесплатна. В рюкзаке занято "+q.used+" яч."):q.reason,18,ok?Hint:Amber);
            if(Press(231,641,334,59,"Назад в мастерскую"))Open(Window.None);
            if(Press(584,641,622,59,q.cost>0?"Собрать и надеть    /    "+Rubles.Format(q.cost):"Надеть без доплаты",true,ok))
            {
                net.Send(JsonUtility.ToJson(new Request{type="equip",modern=true,rev=q.revision,
                    stock=new Transfer{item=q.sourceId,other=q.bag,box=useCommon?0:-1,ver=q.ver,quantity=q.cost}}));
                Open(Window.None);
            }
        }
    }
}

using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        string ClothingLabel(Find item)
        {
            int grade=goods[item.key].grade;
            return (grade==0?"Жилет":"Класс "+grade)+"  ·  "+item.integrity+"%";
        }
        void ClothingDetails(StockKind kind,Find item,bool canRestore)
        {
            int top=item?.ceiling??100;
            int now=item?.integrity??stock.loan;
            PairText(987,345,384,"Класс защиты",kind.grade+" из 5",Paper);
            PairText(987,389,384,"Состояние",now+"%   /   "+top+"%",now==0?Salmon:Amber);
            Meter(987,427,383,now,100,now==0?Salmon:Aqua);
            if(top<100)Fill(987+383*top*.01f,423,2,14,Paper);
            string note=kind.cut switch
            {
                1=>"Лёгкая защита груди. Небольшая прибавка к скорости.",
                2=>"Защита груди, живота и плеч. Не меняет базовую скорость.",
                3=>"Усиленное покрытие, включая бока. Снижает скорость передвижения.",
                4=>"Защищает голову. Базовый шанс рикошета.",
                _=>"Более лёгкий вариант. Выше шанс рикошета, ниже защита от обычного попадания."
            };
            if(now==0)note="Защита не работает. Требуется обслуживание.";
            Para(987,460,377,105,note,17,now>0?Hint:Salmon);
            if(item?.service>0 && canRestore)
            {
                int result=Mathf.Max(now+1,top-Mathf.Min(3,(top-now)/6));
                string label="Обслужить    "+Rubles.Format(item.service);
                bool pay=state.me.wallet>=item.service;
                if(Press(987,584,385,48,label,true,pay))Exchange("restore",item.id,fromBox:-1);
                Para(987,647,372,83,pay?"Новый предел состояния    "+result+"%. Оплата из кошелька.":"Недостаточно денег в кошельке.",16);
            }
            else if(item?.service>0)Para(987,577,379,94,"Обслуживание доступно на базе. Положи вещь в личный тайник.",16);
            else if(item==null)Para(987,577,379,94,"Базовый жилет выдаётся бесплатно. Его нельзя передать или продать.",16);
        }
    }
}

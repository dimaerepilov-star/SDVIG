using System;
using UnityEngine;
using static Sdvig.Yard.CampaignData;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static readonly StockKind SearchSymbol=new StockKind{key="inspect",name="Обыск"};
        bool practicePage;
        int PracticeRank(int index)
        {
            int rank=0;
            foreach(int mark in catalog.practice[index].marks)
                if(state.totals[index]>=mark)rank++;
            return rank;
        }
        void PracticeDesk()
        {
            Text(54,170,1132,38,"Навыки растут во время смены. Очки для этого не нужны.",17,Hint);
            Text(56,219,373,32,"Навык",16,Hint);
            Text(468,219,413,32,"Опыт",16,Hint);
            Text(982,219,382,32,"Сейчас",16,Hint);
            for(int i=0;i<catalog.practice.Length;i++)
            {
                var s=catalog.practice[i];
                int rank=PracticeRank(i),count=state.totals[i],length=s.marks.Length;
                bool max=rank==length;
                float y=264+155*i;
                Fill(53,y,1335,1,Rule);
                Icon(103,y+70,78,i==0?SearchSymbol:goods[i==1?"metal":"aid"]);
                Text(162,y+18,273,40,s.name,24,Paper);
                Para(162,y+65,267,79,s.action,16);
                Text(468,y+22,221,33,"Уровень   "+rank+" / "+length,18,max?Mint:Amber);
                Text(690,y+22,218,33,max?"Максимум":count+" / "+s.marks[rank],18,Paper,Right);
                float span=448f/length;
                int start=0;
                for(int j=0;j<length;j++)
                {
                    int target=s.marks[j];
                    Meter(468+span*j,y+69,span-8,count-start,target-start,j<rank?Mint:Amber,10);
                    Text(468+span*j,y+84,span-8,32,target.ToString(),15,j<rank?Mint:Hint,Right);
                    start=target;
                }
                string bonus=i==0?state.effects.search.ToString("0.00").Replace('.',',')+" с на стопку":
                    i==1?"Лимит   +"+Mass(state.effects.capacityBonus):"Аптечка   "+state.effects.heal.ToString("0.0").Replace('.',',')+" с";
                Text(982,y+19,384,39,bonus,22,rank>0?Mint:Paper);
                Para(982,y+63,392,85,s.effect,16);
            }
        }

        void OrderHud(float y)
        {
            var order=state.orders;
            if(state.manual || order==null || catalog.assignments==null || order.step<0 || order.chapter<0 || order.chapter>=catalog.assignments.Length || y>502)return;
            var task=catalog.assignments[order.chapter];
            bool complete=order.step==task.steps.Length;
            var step=complete?null:task.steps[order.step];
            usedLabels[labelCount++]=new Rect(16,y-8,365,101);
            Fill(23,y,351,85,Glass);
            Text(42,y+8,236,29,task.name,17,Amber);
            Text(277,y+8,77,29,complete?"Готово":order.done+" / "+step.target,16,Mint,Right);
            Text(42,y+39,313,39,complete?"Заберите награду на базе":step.label,15,Paper,Left,true);
        }

        void OrderDesk()
        {
            var order=state.orders;var book=catalog.assignments;
            if(state.manual || order==null || book==null || book.Length==0 || order.chapter<0)return;
            bool finished=order.chapter==book.Length;
            int current=Math.Min(order.chapter,book.Length-1);
            var task=book[current];
            Text(52,179,401,50,"Заказы смены",27,Paper);
            Para(54,231,386,64,"Один заказ на смену. Проходите этапы по порядку, вместе или по отдельности.",16);
            for(int i=0;i<book.Length;i++)
            {
                float y=303+82*i;
                bool active=i==order.chapter,done=i<order.chapter;
                Fill(53,y,398,75,active?SelectBg:PanelBg);
                if(active)Fill(53,y,4,75,Amber);
                Text(74,y+6,351,32,(i+1).ToString("00")+"    "+book[i].name,19,active?Amber:Paper);
                Text(74,y+38,222,27,done?"Закрыт":!active?"После заказа "+i.ToString("00"):order.step<0?"Доступен":order.step==task.steps.Length?"Заберите награду":"В работе",16,done?Mint:Hint);
                Text(302,y+38,125,27,Rubles.Gain(book[i].reward),16,done?Mint:Paper,Right);
            }
            if(Press(54,644,395,53,"К торговцам"))OpenSupply(Depot.Trade);
            Fill(482,183,907,529,PanelBg);
            Text(519,205,547,57,task.name,28,Paper);
            Text(1067,210,284,45,"Смене   +"+Rubles.Format(task.reward),20,Amber,Right);
            for(int i=0;i<task.steps.Length;i++)
            {
                float y=284+86*i;
                var step=task.steps[i];
                bool done=finished || i<order.step,active=!finished && i==order.step;
                Fill(519,y,830,1,Rule);
                if(active)Fill(519,y+14,4,58,Amber);
                Text(542,y,57,84,(i+1).ToString("00"),22,done?Mint:active?Amber:Hint);
                Text(609,y,556,84,step.label,19,done?Mint:active || order.step<0?Paper:Hint);
                Text(1169,y,158,84,done?"Выполнено":active?order.done+" / "+step.target:"—",18,done?Mint:active?Amber:Hint,Right);
            }
            Fill(519,542,830,1,Rule);
            string note=finished?"Все заказы смены выполнены. Награды зачислены на базу.":
                order.step<0?"Прогресс начнёт считаться после принятия заказа.":
                string.IsNullOrEmpty(order.last)?"Засчитываются действия любого участника смены.":"Последний вклад   /   "+order.last;
            var job=state.duty;
            bool deliver=order.chapter==2 && order.step==1 && job?.serial>0;
            if(deliver)
                note=job.paid?"Следующая заявка через "+host.Deadline(job)+". Подойди к дежурному во дворе.":
                    $"КПП   /   {job.name} ×{job.qty}     На складе {job.have}     Осталось {host.Deadline(job)}";
            else if(order.chapter==2 && order.step==0)note="Ищи фильтр справа от входа на участок или в ящиках механика.";
            Text(520,555,823,45,note,17,deliver?Amber:Hint);
            if(finished)return;
            bool claim=order.step==task.steps.Length;
            if(order.step<0 || claim)
            {
                if(Press(519,623,831,58,claim?"Забрать для смены   +"+Rubles.Format(task.reward):"Взять заказ для смены",true))
                    Command("orders",order.chapter,claim?"claim":"begin");
            }
            else if(order.chapter==0 && order.step==1)
            {
                if(Press(519,623,831,58,"Изготовить светильник   /   К рецепту"))OpenSupply(Depot.Craft,"lampUnit");
            }
            else if(deliver)
            {
                if(job.have>=job.qty && !job.paid)
                {
                    if(Press(519,623,831,58,"Во двор   /   Передать со склада у дежурного по F",true))Command("home");
                }
                else if(Press(519,623,831,58,"К контрактам"))Go(Page.Board);
            }
            else if(Press(519,623,831,58,"К контрактам"))
            {
                string goal=(order.chapter==0 || order.chapter==3) && order.step==2?"sorting":
                    order.chapter==3 && order.step==0?"relay":null;
                if(goal!=null)
                {
                    var route=Array.Find(state.missions,m=>m.goal==goal);
                    if(route!=null)Select(route.id);
                }
                Go(Page.Board);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        static readonly string[] criteria04={"category","size","value","mass","name","condition","purpose"};
        static readonly string[] criteriaTitles04={"Категория","Размер","Стоимость","Масса","Название","Состояние","Назначение"};
        readonly List<string> sequence04=new List<string>();
        Vector2 remainderScroll04;
        bool options04;
        int discardMode04;
        string threshold04;
        static int Threshold04(YardControls.Profile p)=>p.discardLimit04>0?p.discardLimit04:10000;
        internal void OpenOptions04()
        {
            var profile=Bindings.Current;
            sequence04.Clear();
            foreach(string key in (profile.sort04??"size").Split(','))
                if(criteria04.Contains(key) && !sequence04.Contains(key))sequence04.Add(key);
            discardMode04=Mathf.Clamp(profile.discardMode04,0,2);
            threshold04=Threshold04(profile).ToString();
            options04=true;
        }
        void Options04()
        {
            Fill(258,104,924,572,P.Line);Fill(260,106,920,568,P.Background);
            T04(287,118,855,49,"ПРАВИЛА ИНВЕНТАРЯ",23);
            T04(287,178,422,35,"Порядок сортировки",19,P.Accent);
            T04(287,213,422,35,"Нажмите критерии в нужной последовательности.",15,P.Secondary);
            for(int i=0;i<criteria04.Length;i++)
            {
                string key=criteria04[i];
                int n=sequence04.IndexOf(key);
                if(B04(287,258+i*43,391,38,(n<0?"+    ":(n+1)+"    ")+criteriaTitles04[i],n>=0))
                {
                    if(n>=0)sequence04.RemoveAt(n);
                    else sequence04.Add(key);
                }
            }
            if(B04(287,567,391,37,"Очистить порядок"))sequence04.Clear();
            T04(719,178,425,35,"Подтверждать выброс",19,P.Accent);
            string[] modes={"Ценные и особые вещи","Каждую вещь","Без подтверждения"};
            for(int i=0;i<modes.Length;i++)if(B04(719,223+i*45,427,40,modes[i],discardMode04==i))discardMode04=i;
            T04(719,372,427,34,"Порог стоимости, руб.",16);
            threshold04=Edit(719,411,427,41,"discardLimit04",threshold04,9);
            bool valid=int.TryParse(threshold04,out int limit) && limit>0;
            Para(719,470,423,110,!valid?"Введите сумму больше нуля.":discardMode04==0?
                "Подтверждение потребуется для оружия, вещей заданий, рюкзаков, предметов с содержимым и вещей от указанной суммы.":
                "Настройка действует только для разрешённых вещей в рюкзаке.",16,P.Glyph(P.Secondary));
            if(B04(719,608,211,44,"Сохранить",true,valid && sequence04.Count>0))
            {
                var draft=Bindings.Draft();
                draft.sort04=string.Join(",",sequence04);
                draft.discardMode04=discardMode04;draft.discardLimit04=limit;
                Bindings.Apply(draft);options04=sort04=false;
                GUI.FocusControl(null);
            }
            if(B04(937,608,209,44,"Отмена")){options04=false;GUI.FocusControl(null);}
        }
        string DropRestriction04(Find f)
        {
            if(!InField)return "Выброс доступен в рейде";
            if(stock.slots.Any(s=>s.item==f.id))return "Сначала снимите снаряжение";
            if(InBag(f.id)==null)return "Сначала перенесите в рюкзак";
            if(f.id==stock.secured)return "Сначала выньте из чехла";
            if(f.issued || f.Sealed || f.key is "parcel" or "aid" or "metal")return "Эту вещь нельзя выбросить";
            return null;
        }
        bool FitsAt04(Find f,int col,int row,bool flip)
        {
            int w=f.turned==flip?f.width:f.height,h=f.turned==flip?f.height:f.width;
            if(col<0 || row<0 || col+w>stock.width || row+h>stock.height)return false;
            return !stock.bag.Any(a=>a.id!=f.id && a.col<col+w && a.col+a.width>col && a.row<row+h && a.row+a.height>row);
        }
        bool FitsAnywhere04(Find f)
        {
            for(int y=0;y<stock.height;y++)for(int x=0;x<stock.width;x++)
                if(FitsAt04(f,x,y,false) || FitsAt04(f,x,y,true))return true;
            return false;
        }
        void SpaceHint04(Find f,int col,int row,bool flip)
        {
            int free=stock.width*stock.height-stock.bag.Where(a=>a.id!=f.id).Sum(a=>a.width*a.height);
            string suggestion=FitsAt04(f,col,row,!flip)?"Поверните   "+Bindings.Hint("rotate"):
                FitsAnywhere04(f)?"Выберите другую ячейку":"«Уплотнить» покажет возможную перекладку";
            Note04(f.width+" × "+f.height+"   ·   Свободно "+free+" яч.   ·   "+suggestion);
        }
        void PackDialog04(Find f)
        {
            bool current=stock.packPreviewItem==f.id && AtSource(f.id)!=null;
            var rest=current?stock.packRemainder??Array.Empty<int>():Array.Empty<int>();
            Fill(263,90,914,619,P.Line);Fill(265,92,910,615,P.Background);
            T04(291,105,841,47,"ЗАМЕНА РЮКЗАКА",23);
            int capacity=goods.TryGetValue(f.key,out var kind)?PackCells(kind.packWidth):0;
            void Row(float y,string title,string oldValue,string newValue)
            {
                Fill(292,y,854,1,P.Line);
                T04(292,y,260,40,title,16,P.Secondary);
                T04(561,y,272,40,oldValue,17);
                T04(846,y,300,40,newValue,17,P.Accent);
            }
            bool starter=!(stock.ruck?.id>0);
            Row(164,"Модель",starter?"Стартовый":Name04(stock.ruck),Name04(f));
            Row(205,"Занято / вместимость",stock.bag.Sum(i=>i.width*i.height)+" / "+stock.width*stock.height,
                (current?stock.packOccupancy.ToString():"—")+" / "+capacity);
            Row(246,"Масса с вещами",Mass((starter?stock.load?.backpack??0:stock.ruck.grams)+stock.bag.Sum(a=>a.grams)),Mass(f.grams));
            Row(287,"Состояние",starter?"—":State04(stock.ruck).Trim(),State04(f).Trim());
            T04(292,337,850,40,!current?"Нет актуального прогноза":rest.Length==0?"Все вещи помещаются":"Не помещается   ·   "+rest.Length,18,P.Accent);
            remainderScroll04=CampaignScroll05.Begin(new Rect(292,383,854,140),remainderScroll04,new Rect(0,0,854,rest.Length*33));
            for(int i=0;i<rest.Length;i++)
            {
                var item=Find04(rest[i]);
                T04(5,i*33,535,32,Name04(item)+"    №"+rest[i],16);
                if(item!=null)T04(552,i*33,297,32,item.width+" × "+item.height+"    ·    "+Mass(item.grams),15,P.Secondary,Right);
            }
            CampaignScroll05.End(ref remainderScroll04);
            if(B04(292,542,421,48,"Надеть вместе с содержимым",false,current && (!starter || stock.bag.Length==0))){Loot04("swapPack",f.id);bag04=0;}
            if(B04(721,542,425,48,"Перенести свои вещи",current && rest.Length==0,current && rest.Length==0))
            {Loot04("packTransfer",f.id);bag04=0;}
            if(B04(292,602,421,45,current?(starter?"Осмотреть найденный":"Открыть для сравнения"):"Обновить прогноз"))
            {
                if(!current)Loot04("packPreview",f.id);
                else {bag04=0;if(!starter)Card04(stock.ruck.id);Card04(f.id);compare04=!starter;}
            }
            if(B04(721,602,425,45,"Отмена"))bag04=0;
            T04(292,655,854,32,starter?"Из стартового рюкзака сначала перенесите свои вещи.":"При замене целиком прежний рюкзак останется на месте со всеми вещами.",15,P.Secondary);
        }
    }
}

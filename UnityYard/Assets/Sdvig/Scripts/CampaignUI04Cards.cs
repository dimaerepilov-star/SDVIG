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
        sealed class CardState04
        {
            public int id,tab;
            public bool pinned;
            public Rect rect;
        }
        readonly List<CardState04> cards04=new List<CardState04>();
        internal int Cards04=>cards04.Count;
        internal void Card04(int id)
        {
            if(Find04(id)==null)return;
            var old=cards04.Find(c=>c.id==id);
            if(old!=null)cards04.Remove(old);
            cards04.Add(old??new CardState04{id=id,rect=new Rect(55+cards04.Count%4*116,105+cards04.Count%4*44,484,400)});
        }
        internal void Tab04(int index){if(Cards04>0)cards04.Last().tab=Mathf.Clamp(index,0,3);}
        string State04(Find f)=>!Durable04(f)?"":"    "+f.integrity+" / "+f.ceiling;
        string Value04(Find f)
        {
            if(f.estimateMax>f.estimateMin && f.estimateMin>=0)return Rubles.Format(f.estimateMin)+" – "+Rubles.Format(f.estimateMax);
            int value=f.known?f.price:f.estimate;
            return value>0?"≈ "+Rubles.Format(value):"Цена неизвестна";
        }
        string Detail04(Find f,int tab)
        {
            if(!f.known || !goods.TryGetValue(f.key,out var k))return f.width+" × "+f.height+" яч.    ·    "+Mass(f.grams)+"\nСвойства неизвестны. Изучите тип предмета.";
            if(tab==1)return f.parts?.Length>0?string.Join("   ·   ",f.parts.Select(a=>ItemName(a.kind))):"Нет установленных модулей";
            if(tab==2)return k.hint;
            if(tab==3)return "Экземпляр №"+f.id+"    ·    "+(string.IsNullOrEmpty(f.source)?"Источник неизвестен":f.source)+"\nВылазок    "+f.trips;
            string info=Mass(f.grams)+"    ·    "+f.width+" × "+f.height+"    ·    "+Value04(f);
            if(f.parts?.Length>0 && f.profile!=null)info+="\n"+f.profile.family+"    Урон "+f.profile.volleyDamage+"    Магазин "+f.profile.magazine+"\nОтдача  "+f.profile.vertical+" / "+f.profile.horizontal+"    Перезарядка  "+f.profile.reloadTime+" с";
            else if(k.packWidth>0)info+="\nВместимость   "+k.packWidth*(k.packWidth==6?5:4)+" яч.";
            else if(k.cap>1)info+="\nВ стопке   "+f.qty+" / "+k.cap;
            if(k.grade>0 && k.cut>0)info+="\nКласс защиты    "+k.grade;
            return info+"\n"+k.hint;
        }
        void Tooltip04(Find f)
        {
            if(f==null)return;
            if(host.CampaignTesting && Event.current.type==EventType.Repaint && proofHover.HasValue && proofTooltip04<0)
                proofTooltip04=Time.unscaledTime-hoverSince04;
            float x=Mathf.Clamp(mouse.x+18,5,1095),y=Mathf.Clamp(mouse.y+17,35,656);
            Fill(x,y,338,111,P.Line);Fill(x+1,y+1,336,109,P.Background);
            T04(x+12,y+5,314,32,Name04(f)+State04(f),18,P.Text);
            T04(x+12,y+36,314,30,Mass(f.grams)+"   ·   "+Value04(f),15,P.Accent);
            T04(x+12,y+68,314,31,f.known && goods.TryGetValue(f.key,out var k)?k.hint:"Свойства не изучены",14,P.Secondary);
        }
        void Summary04(float x,float w)
        {
            T04(x,33,w,45,"СВОДКА",22);
            int price=stock.slots.Select(a=>Find04(a.item)?.price??0).Sum()+stock.bag.Sum(f=>f.price);
            T04(x,88,w,36,"Стоимость    "+Rubles.Format(price),18,P.Accent);
            T04(x,126,w,34,"Защита    "+(player?.shield??0)+(player?.maxShield>0?"    /    "+player.maxShield:""));
            T04(x,162,w,34,BodyNow?.bleeding>0?"Кровотечение":BodyNow?.zones?.Any(z=>z<100)==true?"Есть травмы":"Нет сведений о травмах",16,P.Secondary);
            Fill(x,211,w,1,P.Line);
            var f=Find04(chosen);
            if(f==null){T04(x,239,w,42,"Выберите предмет",17,P.Secondary);return;}
            T04(x,226,w,40,Name04(f)+State04(f),20);
            Para(x,282,w,220,Detail04(f,0),16,P.Glyph(P.Text));
            if(B04(x,516,w,42,"Открыть карточку"))Card04(f.id);
            if(!f.known && B04(x,565,w,42,"Изучить",true))Loot04("study",f.id);
        }
        void Split04(Find f){split04=f.id;quantity04=Mathf.Max(1,f.qty/2);}
        void Windows04()
        {
            if(options04){Options04();return;}
            if(subject04!=0){InspectWindow04();return;}
            if(reserve04)
            {
                Fill(453,201,534,380,P.Background);
                T04(474,220,485,42,"ОБЛАСТЬ РЮКЗАКА",20);
                if(B04(474,273,236,44,"Ширина   "+reserveW04))reserveW04=reserveW04%Mathf.Max(1,stock.width-reserveX04)+1;
                if(B04(718,273,236,44,"Высота   "+reserveH04))reserveH04=reserveH04%Mathf.Max(1,stock.height-reserveY04)+1;
                string[] titles={"Медицина","Боеприпасы","Экипировка","Материалы","Закрепить","Снять резерв"};
                string[] categories={"medical","ammo","equipment","materials","locked","clear"};
                for(int i=0;i<6;i++)if(B04(474+i%2*244,331+i/2*50,236,44,titles[i]))
                {
                    Loot04("reserve",col:reserveX04,row:reserveY04,quantity:reserveW04,slot:reserveH04,code:categories[i]);
                    reserve04=false;
                }
                if(B04(474,500,480,43,"Отмена"))reserve04=false;
                return;
            }
            var e=Event.current;
            bool enabled=GUI.enabled;
            foreach(var c in cards04.ToArray())
            {
                var f=Find04(c.id);if(f==null)continue;
                GUI.enabled=enabled && menu04==0 && !compare04 && drop04==0 && split04==0 && bag04==0 && nested04==0 &&
                    !cards04.Skip(cards04.IndexOf(c)+1).Any(a=>a.rect.Contains(mouse));
                var r=c.rect;float x=r.x,y=r.y,w=r.width;
                Fill(x-2,y-2,w+4,r.height+4,P.Line);Fill(x,y,w,r.height,P.Background);
                Fill(x,y,w,42,P.Panel);
                T04(x+13,y,w-110,42,Name04(f)+State04(f),19);
                if(B04(r.xMax-88,y+3,39,35,"◆",c.pinned))c.pinned=!c.pinned;
                if(B04(r.xMax-44,y+3,40,35,"×")){cards04.Remove(c);continue;}
                if(GUI.enabled && !c.pinned && e.type==EventType.MouseDrag && r.Contains(mouse))
                {
                    if(mouse.x>r.xMax-35 && mouse.y>r.yMax-35)c.rect.size=new Vector2(Mathf.Clamp(w+e.delta.x,420,1440-x),Mathf.Clamp(r.height+e.delta.y,376,780-y));
                    else if(mouse.y<y+43)c.rect.position=new Vector2(Mathf.Clamp(x+e.delta.x,1,1439-w),Mathf.Clamp(y+e.delta.y,32,779-r.height));
                    e.Use();
                }
                if(f.known && goods.TryGetValue(f.key,out var kind))GUI.DrawTexture(new Rect(x+15,y+50,86,80),Symbol(kind,f.turned),ScaleMode.ScaleToFit,true);
                else Unknown04(f,new Rect(x+15,y+50,86,80));
                if(f.known && f.parts?.Length>0 && B04(r.xMax-118,y+89,102,36,"3D-осмотр"))Inspect04(f.id);
                T04(x+110,y+52,w-125,35,Mass(f.grams)+"   ·   "+Value04(f),17,P.Accent);
                T04(x+110,y+88,w-125,35,"Количество   "+f.qty,15,P.Secondary);
                string[] tabs={"Свойства","Модули","Описание","История"};
                for(int i=0;i<4;i++)if(B04(x+10+i*(w-20)/4,y+139,(w-20)/4-3,35,tabs[i],i==c.tab))c.tab=i;
                Para(x+15,y+188,w-30,r.height-255,Detail04(f,c.tab),16,P.Glyph(P.Text));
                if(B04(x+10,r.yMax-54,(w-38)/2,42,f.known?"Сравнить":"Изучить",true))
                {if(f.known)compare04=true;else Loot04("study",f.id);}
                if(B04(x+14+(w-38)/2,r.yMax-54,(w-38)/2,42,"Действия")){menu04=f.id;menuPos04=mouse;}
                T04(r.xMax-24,r.yMax-25,22,22,"◢",14,P.Secondary);
            }
            GUI.enabled=enabled;
            if(compare04)Comparison04();
            if(menu04!=0)Menu04();
            else if(split04!=0 || drop04!=0 || bag04!=0 || nested04!=0)Dialog04();
        }
        void Comparison04()
        {
            var list=cards04.Select(c=>Find04(c.id)).Where(f=>f!=null).Reverse().Take(3).ToArray();
            if(list.Length==0){compare04=false;return;}
            Fill(153,170,1134,454,P.Background);
            T04(177,184,640,45,"СРАВНЕНИЕ   /   "+list.Length+" ИЗ 3",22);
            if(B04(840,187,300,40,"Скрыть одинаковые",hideSame04))hideSame04=!hideSame04;
            if(B04(1150,187,113,40,"Закрыть"))compare04=false;
            for(int i=0;i<list.Length;i++)T04(432+i*278,248,265,38,Name04(list[i]),17,P.Accent);
            float y=300;
            void Row(string title,Func<Find,int?> value,int sign)
            {
                var values=list.Select(value).ToArray();
                if(values.All(v=>v==null) || hideSame04 && values.Distinct().Count()==1)return;
                Fill(177,y,1086,1,P.Line);
                T04(177,y,242,48,title,16,P.Secondary);
                for(int i=0;i<values.Length;i++)
                {
                    int? v=values[i],delta=v-values[0];
                    T04(432+i*278,y,269,48,v==null?"—":v.ToString()+(delta!=null && delta!=0?"   ("+delta.Value.ToString("+0;-0")+")":""),
                        16,delta*sign>0?Mint:delta*sign<0?P.Accent:P.Text);
                }
                y+=49;
            }
            Row("Масса, г",f=>f.grams,-1);
            var estimates=list.Select(Value04).ToArray();
            if(!hideSame04 || estimates.Distinct().Count()>1)
            {
                Fill(177,y,1086,1,P.Line);
                T04(177,y,242,48,"Оценка",16,P.Secondary);
                for(int i=0;i<list.Length;i++)T04(432+i*278,y,269,48,estimates[i],16);
                y+=49;
            }
            Row("Состояние",f=>Durable04(f)?f.integrity:(int?)null,1);
            Row("Урон",f=>f.known && f.parts?.Length>0?f.profile?.volleyDamage:null,1);Row("Отдача",f=>f.known && f.parts?.Length>0?f.profile?.vertical:null,-1);
            Row("Магазин",f=>f.known && f.parts?.Length>0?f.profile?.magazine:null,1);
        }
        void Menu04()
        {
            var f=Find04(menu04);if(f==null){menu04=0;return;}
            float x=Mathf.Clamp(menuPos04.x,5,1110),y=Mathf.Clamp(menuPos04.y,39,270);
            var panel=new Rect(x,y,317,490);
            Fill(x-2,y-2,321,494,P.Line);Fill(x,y,317,490,P.Background);
            T04(x+10,y,297,38,Name04(f),17,P.Accent);y+=39;
            void Action04(string text,Action action,bool available=true)
            {
                if(B04(x+6,y,305,34,text,false,available)){menu04=0;action();}
                y+=37;
            }
            Action04("Осмотреть",()=>Card04(f.id));
            Action04("Перенести   "+Bindings.Hint("quickMove"),()=>Transfer04(f));
            Action04("Надеть / снять   "+Bindings.Hint("wear04"),()=>Wear04(f),f.known);
            var pair=stock.bag.FirstOrDefault(b=>b.id!=f.id && b.key==f.key && b.known);
            Action04("Объединить стопки",()=>Loot04("merge",f.id,pair.id),f.known && pair!=null && InBag(f.id)!=null);
            if(zone==0 && stock.storage!=null)
            {
                Action04("Страхование",()=>Insurance05(f.id));
                Action04(Locked05(f.id)?"Снять замок":"Защитить от расхода",()=>SendStorage05("storageLock",f.id));
                if(IsCase05(f))Action04("Открыть кейс",()=>OpenCase05(f.id));
                else Action04("Распределить в схроне",()=>SendStorage05("storageDistribute",f.id));
            }
            else Action04(stock.secured==f.id?"Вынуть из чехла":"Поместить в чехол",()=>Loot04("secure",f.id),InField && stock.pouch>0 && InBag(f.id)!=null);
            Action04("Разделить стопку",()=>Split04(f),f.qty>1 && InBag(f.id)!=null);
            Action04(stock.pinned?.Contains(f.id)==true?"Открепить":"Закрепить",()=>{if(zone==0 && stock.personal.Any(a=>a.id==f.id))SendStorage05("storagePin",f.id);else Loot04("pin",f.id);},InBag(f.id)!=null || zone==0 && stock.personal.Any(a=>a.id==f.id));
            Action04(f.known?"Свойства изучены":"Изучить",()=>Loot04("study",f.id),!f.known);
            Action04("Открыть содержимое",()=>{nested04=f.id;nestedAt04=Time.unscaledTime+(InField?1.5f:0);Loot04("openBag",f.id);},
                f.known && goods.TryGetValue(f.key,out var k) && k.packWidth>0);
            if(zone!=0 || stock.storage==null)Action04("Применить   /   Здоровье",()=>{Open(Window.Care);medicine04=f.id;},f.known && f.key is "aid" or "splint" or "bandage");
            string restriction=DropRestriction04(f);
            if(zone!=0 || stock.storage==null)Action04(restriction??"Выбросить   "+Bindings.Hint("discard04"),()=>Drop04(f),restriction==null);
            Action04("Закрыть",()=>{});
            if(Event.current.type==EventType.MouseDown && !panel.Contains(mouse)){menu04=0;Event.current.Use();}
        }
        void Dialog04()
        {
            var f=Find04(split04!=0?split04:drop04!=0?drop04:bag04!=0?bag04:nested04);
            if(f==null){split04=drop04=bag04=nested04=0;return;}
            if(bag04!=0){PackDialog04(f);return;}
            Fill(397,193,646,405,P.Line);Fill(399,195,642,401,P.Background);
            T04(423,209,594,48,Name04(f)+State04(f),22);
            if(B04(819,533,191,42,"Отмена")){Escape04();return;}
            if(split04!=0)
            {
                var e=Event.current;
                if(e.type==EventType.ScrollWheel || host.CampaignTesting && e.type==EventType.Ignore && e.rawType==EventType.ScrollWheel){quantity04=Mathf.Clamp(quantity04-(int)Mathf.Sign(e.delta.y),1,f.qty-1);e.Use();}
                T04(423,266,594,40,"Отделить   "+quantity04+" из "+f.qty,20,P.Accent);
                quantity04=Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(423,329,585,32),quantity04,1,f.qty-1));
                for(int i=0;i<4;i++)if(B04(423+i*147,386,139,47,new[]{"1","¼","½","¾"}[i]))quantity04=Mathf.Clamp(f.qty*i/4,1,f.qty-1);
                if(B04(423,533,387,42,"Разделить",true)){Loot04("split",f.id,quantity:quantity04);split04=0;}
            }
            else if(drop04!=0)
            {
                string restriction=DropRestriction04(f);
                T04(423,289,590,67,restriction??"Оставить предмет на земле?",20,P.Accent);
                T04(423,360,590,40,Value04(f)+"    ·    "+Mass(f.grams),17);
                if(f.children?.Length>0 || goods.TryGetValue(f.key,out var kind) && kind.packWidth>0)
                    T04(423,412,590,40,"Содержимое останется внутри.",16,P.Secondary);
                if(B04(423,533,387,42,"Выбросить",true,restriction==null)){Loot04("drop",f.id);drop04=0;}
            }
            else if(Time.unscaledTime<nestedAt04)T04(423,310,580,55,"Открываем рюкзак…");
            else
            {
                var children=f.content04??Array.Empty<Find>();
                if(children.Length==0)T04(423,300,580,50,"Нет доступных вещей");
                for(int i=0;i<children.Length;i++)
                {
                    var child=children[i];
                    if(B04(423+i%4*148,264+i/4*42,142,38,Name04(child)))Loot04("unnest",child.id,f.id);
                }
            }
        }
    }
}

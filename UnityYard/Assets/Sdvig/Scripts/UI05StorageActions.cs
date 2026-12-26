using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        internal bool shared05;
        internal void Claim05(int id=0,string key="")=>SendStorage05("storageClaim",id,key,shared05?1:0);
        void Issues05(float x,float w)
        {
            if(B04(x,115,w/2-2,37,"Личная выдача",!shared05)){shared05=false;scroll05=Vector2.zero;}
            if(B04(x+w/2,115,w/2,37,"Общая выдача",shared05)){shared05=true;scroll05=Vector2.zero;}
            var items=(shared05?stock.commonReturns:stock.returns)??Array.Empty<Find>();
            var groups=Store05.issues.Where(a=>a.shared==shared05).OrderByDescending(a=>a.date).GroupBy(a=>(a.source,a.date)).ToArray();
            Rows05(x,w,163,594,(items.Length+groups.Length)*43,width=>
            {
                float y=0;
                foreach(var g in groups)
                {
                    T04(4,y,width-134,40,g.Key.date+"   "+g.Key.source,15,P.Accent);
                    if(B04(width-126,y,126,37,"Всю группу"))Claim05(0,g.Key.source+"|"+g.Key.date);
                    y+=43;
                    foreach(var a in g)
                    {
                        var f=items.FirstOrDefault(i=>i.id==a.id);if(f==null)continue;
                        T04(8,y,width-146,38,Name04(f)+"  ×"+f.qty,16);
                        if(B04(width-126,y,126,37,"Забрать"))Claim05(f.id);
                        y+=43;
                    }
                }
                if(items.Length==0)T04(0,0,width,58,"Нет вещей к получению",16,P.Secondary,Mid);
            });
            T04(x,598,w,31,"Остаток хранится без ограничения срока",15,P.Secondary);
            if(B04(x,632,w,41,"Забрать всё доступное",false,items.Length>0))Claim05();
        }
        internal void Kit05(){insured05.Clear();foreach(var p in Store05.policies.Where(p=>p.kit))insured05.Add(p.id);}
        internal int Premium05=>Store05.policies.Where(p=>insured05.Contains(p.id) && !p.active).Sum(p=>p.price);
        internal void Pay05()=>SendStorage05("storageInsure",text:string.Join(",",insured05));
        void Policies05(float x,float w)
        {
            if(B04(x,115,w/2-2,38,"Весь комплект"))Kit05();
            if(B04(x+w/2,115,w/2,38,"Снять выбор"))insured05.Clear();
            T04(x,161,w,30,"До первой потери   ·   10 % за новый полис",16,P.Secondary);
            var policies=Store05.policies;
            insured05.RemoveWhere(id=>!policies.Any(a=>a.id==id));
            Rows05(x,w,196,585,policies.Length*46,width=>
            {
                float y=0;
                foreach(var p in policies)
                {
                    if(B04(0,y,width-154,41,Name04(Find04(p.id))+"   №"+p.id,insured05.Contains(p.id)))
                        if(!insured05.Add(p.id))insured05.Remove(p.id);
                    T04(width-150,y,148,41,p.active?"Действует":Rubles.Format(p.price),16,p.active?P.Accent:P.Text,Right);
                    y+=46;
                }
                if(policies.Length==0)T04(0,0,width,44,"Нет подходящих вещей",16,P.Secondary,Mid);
            });
            T04(x,590,w,36,$"Выбрано {insured05.Count}   ·   К оплате {Rubles.Format(Premium05)}",18,P.Accent);
            if(B04(x,631,w,42,Premium05>state.me.wallet?"Недостаточно средств":"Оплатить новые полисы",false,Premium05>0 && Premium05<=state.me.wallet))Pay05();
        }
        void History05(float x,float w)
        {
            var history=Store05.history;
            Rows05(x,w,117,680,history.Length*64,width=>
            {
                float y=0;
                foreach(var row in history.Reverse())
                {
                    T04(0,y,width,30,(row.outing>0?"Вылазка "+row.outing+"   ·   ":"")+row.date+"    "+row.name+"   №"+row.id,16);
                    T04(0,y+28,width,28,row.status,15,P.Accent);
                    y+=64;
                }
                if(history.Length==0)T04(0,0,width,50,"Нет подтверждённых событий",16,P.Secondary,Mid);
            });
        }
        void Rights05(float x,float w)
        {
            var labels=new[]{"Внесение","Изъятие","Производство","Торговля"};
            T04(x,113,w,35,Store05.admin?"Доступ к общим запасам":"Изменять права может владелец кампании",17,P.Secondary);
            Rows05(x,w,153,680,Store05.members.Length*116,width=>
            {
                float y=0;
                foreach(var m in Store05.members)
                {
                    T04(0,y,width-260,34,m.name,16,P.Accent);
                    if(B04(width-254,y,122,34,"Полный",m.rights==15,Store05.admin))SendStorage05("storageRights",m.id,line:15);
                    if(B04(width-128,y,128,34,"Просмотр",m.rights==0,Store05.admin))SendStorage05("storageRights",m.id,line:0);
                    for(int i=0;i<4;i++)
                        if(B04(i*width/4,y+40,width/4-3,39,labels[i],(m.rights&(1<<i))!=0,Store05.admin))SendStorage05("storageRights",m.id,line:m.rights^(1<<i));
                    y+=116;
                }
            });
        }
        string areaName05="",areaRect05="0 0 2 2 1";
        int areaKind05;
        void Rules05(float x,float w)
        {
            var p=prefs05;
            if(B04(x,113,w/2-2,36,Store05.auto?"Автоматически":"Только вручную",Store05.auto))SendStorage05("storageAuto");
            if(B04(x+w/2,113,w/2,36,"Границы областей",!p.noBorders)){p.noBorders=!p.noBorders;Save05();}
            T04(x,155,w,27,"Стопка → кейс → область → свободное место",15,P.Secondary);
            areaName05=Edit(x,186,w*.45f,34,"ui05-area",areaName05,24);
            areaRect05=Edit(x+w*.45f+4,186,w*.55f-4,34,"ui05-coords",areaRect05,24);
            T04(x,222,w,25,"Название                       X   Y   ширина   высота   приоритет",14,P.Secondary);
            string[] keys={"medical","ammo","equipment","materials","locked"};
            string[] names={"Медикаменты","Боеприпасы","Снаряжение","Материалы","Не занимать"};
            if(B04(x,250,w/2-2,36,names[areaKind05]+"  ›"))areaKind05=(areaKind05+1)%keys.Length;
            if(B04(x+w/2,250,w/2,36,"Добавить область"))
            {
                int[] v=areaRect05.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Select(a=>int.TryParse(a,out var n)?n:-1).ToArray();
                if(v.Length!=5 || v.Any(n=>n<0))Note04("Введите пять чисел через пробел");
                else SendStorage05("storageArea",text:areaName05,line:v[4],transfer:new Transfer{col=v[0],row=v[1],quantity=v[2],other=v[3],code=keys[areaKind05]});
            }
            var roots=stock.personal.Select(f=>f.id).ToHashSet();
            var all=Owned05().Where(a=>roots.Contains(a.item.id) || roots.Contains(a.parent)).ToArray();
            var groups=all.GroupBy(a=>Group05(a.item)).ToArray();
            var areas=Store05.areas??Array.Empty<Storage05.Area>();
            Rows05(x,w,300,680,(groups.Length+areas.Length+1)*42,width=>
            {
                float y=0;
                for(int i=0;i<areas.Length;i++)
                {
                    var a=areas[i];
                    var sum=all.Where(b=>{var f=b.parent==0?b.item:Find04(b.parent);return f.col>=a.col && f.row>=a.row && f.col<a.col+a.width && f.row<a.row+a.height;}).Sum(b=>Value05(b.item));
                    T04(0,y,width-65,39,$"{a.priority}  {a.name}   {a.category}   {a.width}×{a.height}   ≈ {Rubles.Format(sum)}",15);
                    if(B04(width-61,y,61,37,"×"))SendStorage05("storageArea",i+1);
                    y+=42;
                }
                T04(0,y,width,39,"Оценка схрона   ≈ "+Rubles.Format(all.Sum(a=>Value05(a.item))),17,P.Accent);y+=42;
                foreach(var g in groups)
                {
                    T04(0,y,width-162,38,g.Key+"   ×"+g.Sum(a=>a.item.qty),16);
                    T04(width-160,y,160,38,Rubles.Format(g.Sum(a=>Value05(a.item))),16,P.Text,Right);y+=42;
                }
            });
        }
        readonly HashSet<int> skipped05=new HashSet<int>();
        // At base the preview includes provisional supplies. Only real prepared items can move.
        string UnloadRestriction05(Find f)=>f.id<=0 || f.issued?"Выдаётся при выходе":
            f.Sealed?"Возврат владельцу":Locked05(f.id) || f.children?.Any(c=>Locked05(c.id))==true?"Замок":
            stock.pinned?.Contains(f.id)==true?"Закреплено":null;
        internal int[] UnloadSelection05()=>stock.bag.Where(f=>UnloadRestriction05(f)==null && !skipped05.Contains(f.id) &&
            (string.IsNullOrEmpty(prefs05.unload) || prefs05.unload.Split('|').Contains(Group05(f))) &&
            (string.IsNullOrWhiteSpace(prefs05.exclude) || !Match05(f,prefs05.exclude))).Select(f=>f.id).ToArray();
        void Unload05(float x,float w)
        {
            var p=prefs05;
            T04(x,111,141,35,"Исключить",16);
            p.exclude=Edit(x+145,111,w-145,35,"ui05-exclude",p.exclude,60);
            var groups=stock.bag.Where(f=>UnloadRestriction05(f)==null).Select(Group05).Distinct().ToArray();
            var allowed=p.unload.Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries).ToList();
            var ids=UnloadSelection05();
            Rows05(x,w,155,560,(groups.Length+stock.bag.Length+1)*41,width=>
            {
                float y=0;
                if(B04(0,y,width,37,"Все категории",allowed.Count==0))p.unload="";
                y+=41;
                foreach(var group in groups)
                {
                    if(B04(0,y,width,37,group,allowed.Contains(group)))
                    {if(!allowed.Remove(group))allowed.Add(group);p.unload=string.Join("|",allowed);}
                    y+=41;
                }
                foreach(var f in stock.bag)
                {
                    string reason=UnloadRestriction05(f);
                    if(B04(0,y,width,37,Name04(f)+" ×"+f.qty+(reason!=null?"   ·   "+reason:ids.Contains(f.id)?"   →   Схрон":"   ·   Останется"),ids.Contains(f.id),reason==null))
                        if(!skipped05.Add(f.id))skipped05.Remove(f.id);
                    y+=41;
                }
            });
            T04(x,569,w,45,$"К переносу {ids.Length}   ·   Если места нет, остаток останется в рюкзаке",14,P.Secondary);
            if(B04(x,622,w/2-2,43,"Сохранить правила"))Save05();
            if(B04(x+w/2,622,w/2,43,"Разгрузить",false,ids.Length>0))SendStorage05("storageUnload",text:string.Join(",",ids));
        }
    }
}

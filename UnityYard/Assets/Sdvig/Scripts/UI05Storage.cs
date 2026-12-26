using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static Sdvig.Yard.CampaignData;
using P=Sdvig.Yard.EntryPalette;

namespace Sdvig.Yard
{
#pragma warning disable 0649
    [Serializable] internal class Storage05
    {
        [Serializable] public class Member { public int id,rights; public string name; }
        [Serializable] public class Policy { public int id,price; public bool active,kit; }
        [Serializable] public class History { public int id,outing; public string date,name,status; }
        [Serializable] public class Issue { public int id; public string source,date; public bool shared; }
        [Serializable] public class Reserve { public int id,qty; }
        [Serializable] public class Area { public int col,row,width,height,priority; public string category,name; }
        [Serializable] public class Mark { public int id; public string mark; }
        public int rights;
        public bool admin,auto;
        public int[] locked,priority;
        public Member[] members;
        public Policy[] policies;
        public History[] history;
        public Issue[] issues;
        public Reserve[] reserved;
        public Area[] areas;
        public Mark[] marks;
    }
#pragma warning restore 0649

    internal sealed partial class Campaign
    {
        [Serializable] internal class Case05
        {
            public int id;
            public Rect rect;
            public bool pinned,folded;
            public string title,mark;
            public Vector2 scroll;
            public Rect Visible=>new Rect(rect.x,rect.y,rect.width,folded?38:rect.height);
        }
        [Serializable] internal class Options05
        {
            public bool list,table,noBorders;
            public string query="",preset="",exclude="",unload="";
            public List<Case05> windows=new List<Case05>();
        }
        internal Options05 prefs05;
        string file05;
        internal int tab05;
        Vector2 scroll05;
        readonly HashSet<int> selected05=new HashSet<int>(),insured05=new HashSet<int>();
        static readonly string[] tabs05={"Схрон","Склад","Выдача","Полисы","История","Правила","Разгрузка","Доступ"};
        internal bool StorageTyping05=>FocusedEntry?.StartsWith("ui05-")==true && zone==0;
        Storage05 Store05=>stock.storage;
        internal static bool IsCase05(Find f)=>f?.known==true && f.key?.StartsWith("case_")==true;
        bool Locked05(int id)=>Store05.locked?.Contains(id)==true;
        internal void SendStorage05(string action,int id=0,string text="",int line=0,Transfer transfer=null)
        {
            var req=new OperationRequest04{operationId=Guid.NewGuid().ToString("N"),type=action,id=id,text=text,
                rev=stock.rev,line=line,stock=transfer};
            net.Send(JsonUtility.ToJson(req));
        }
        void Load05()
        {
            if(prefs05!=null)return;
            file05=Path.Combine(Bindings.Folder,"storage-"+state.me.id+"-"+string.Concat(Bindings.Current.name.Where(char.IsLetterOrDigit))+".json");
            try{if(File.Exists(file05))prefs05=JsonUtility.FromJson<Options05>(File.ReadAllText(file05));}
            catch(Exception ex){Debug.LogWarning(ex.Message);}
            prefs05??=new Options05();
            prefs05.windows??=new List<Case05>();
            prefs05.windows.RemoveAll(c=>!IsCase05(Find04(c.id)));
            tab05=privateShelf?0:1;
        }
        internal void Save05()
        {
            if(prefs05==null)return;
            try{Directory.CreateDirectory(Bindings.Folder);File.WriteAllText(file05,JsonUtility.ToJson(prefs05));}
            catch(Exception ex){Note04("Настройки не сохранены");Debug.LogWarning(ex.Message);}
        }
        void CloseStorage05()
        {
            Save05();prefs05=null;selected05.Clear();insured05.Clear();caseDrag05=null;
        }
        bool EscapeStorage05()
        {
            if(StorageTyping05){unfocus=true;return true;}
            if(menu04!=0 || cards04.Count>0 || options04 || subject04!=0 || Drag04!=0 || zone!=0 || Own04 || prefs05==null)return false;
            if(caseDrag05!=null){caseDrag05.rect=startRect05;caseDrag05=null;return true;}
            if(tab05==0 && prefs05.windows.Count>0){prefs05.windows.RemoveAt(prefs05.windows.Count-1);Save05();return true;}
            if(tab05>1){Tab05(privateShelf?0:1);return true;}
            return false;
        }
        internal void Tab05(int i)
        {
            Load05();tab05=i;scroll05=Vector2.zero;unfocus=true;Own04=false;
            if(i<=1)SelectShelf(i==0);
        }
        internal void Insurance05(int id)
        {
            Tab05(3);insured05.Clear();if(Store05.policies.Any(p=>p.id==id))insured05.Add(id);
        }
        internal IEnumerable<(Find item,string path,int parent)> Owned05()
        {
            var seen=new HashSet<int>();
            foreach(var root in stock.personal.Concat(stock.bag).Concat(stock.slots.Select(a=>Find04(a.item))).Concat(stock.carriers??Array.Empty<Find>()))
            {
                if(root==null || root.id<=0 || !seen.Add(root.id))continue;
                string path=stock.personal.Contains(root)?"Схрон":stock.bag.Contains(root)?"Рюкзак":"Надето";
                yield return (root,path,0);
                foreach(var f in root.content04??Array.Empty<Find>())
                    if(seen.Add(f.id))yield return (f,path+" / "+Name04(root),root.id);
            }
        }
        string Group05(Find f)
        {
            if(!f.known || !goods.TryGetValue(f.key,out var k))return "Не изучено";
            if(QuestItem(f))return "Задания";
            if(IsCase05(f))return "Кейсы";
            if(f.brought)return "С базы";
            if(k.area=="office")return "Ценности";
            if(f.construction || k.area is "workshop" or "warehouse" or "service" or "compressors")return "Материалы";
            if(k.slot==0 || f.parts?.Length>0)return "Оружие";
            if(f.key is "aid" or "splint" or "bandage")return "Медикаменты";
            if(f.key.Contains("ammo"))return "Боеприпасы";
            return string.IsNullOrEmpty(k.area)?"Прочее":k.area;
        }
        internal bool Match05(Find f,string query)
        {
            if(string.IsNullOrWhiteSpace(query))return true;
            string text="Не изучено";
            if(f.known && goods.TryGetValue(f.key,out var k))
            {
                var links=f.links?.Select(Find04).Where(a=>a?.known==true).Select(Name04)??Array.Empty<string>();
                text=$"Изучено {Name04(f)} {k.name} {k.hint} {k.area} {Group05(f)} {f.profile?.family} {f.platform} {f.caliber} {(f.construction?"строительство":"")} {(f.crafting?"изготовление":"")} {f.grams}г {f.width}x{f.height} {f.integrity}/{f.ceiling} {Value05(f)} {Value04(f)} {string.Join(" ",links)} "+
                    (Store05.policies.Any(p=>p.id==f.id && p.active)?"полис":"без покрытия");
            }
            return query.Replace("×","x").Split(new[]{' ',',',';'},StringSplitOptions.RemoveEmptyEntries).All(q=>text.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
        }
        internal int Value05(Find f)=>f.known?f.storageValue:f.estimate;
        void StoragePanel05(float x,float w)
        {
            Load05();
            for(int i=0;i<tabs05.Length;i++)
                if(B04(x+i%4*w/4,36+i/4*37,w/4-3,34,tabs05[i],tab05==i))Tab05(i);
            switch(tab05)
            {
                case 0:case 1:StockView05(x,w);break;
                case 2:Issues05(x,w);break;
                case 3:Policies05(x,w);break;
                case 4:History05(x,w);break;
                case 5:Rules05(x,w);break;
                case 6:Unload05(x,w);break;
                case 7:Rights05(x,w);break;
            }
        }
        void Rows05(float x,float w,float y,float bottom,float height,Action<float> draw)
        {
            var view=new Rect(x,y,w,bottom-y);
            storageEnd05=Mathf.Max(0,height-view.height);
            scroll05=CampaignScroll05.Begin(view,scroll05,new Rect(0,0,w,Math.Max(1,height)));
            var original=mouse;bool enabled=GUI.enabled;
            GUI.enabled=enabled && (view.Contains(mouse) || Event.current.type==EventType.Repaint);
            clip04=view;packLocalOffset=view.position-scroll05;mouse-=packLocalOffset;
            draw(w);
            mouse=original;packLocalOffset=Vector2.zero;clip04=default;GUI.enabled=enabled;
            CampaignScroll05.End(ref scroll05);
        }
        int Reserved05(Find f)=>Store05.reserved?.FirstOrDefault(a=>a.id==f.id)?.qty??0;
        string Quantities05(Find f)=>$"{f.qty-Reserved05(f)}   /   {Reserved05(f)}   /   {f.qty}";
        internal void SelectResult05(Find f,int parent)
        {
            chosen=f.id;
            if(IsCase05(f))OpenCase05(f.id);
            else if(IsCase05(Find04(parent)))OpenCase05(parent);
            else if(parent>0){nested04=parent;nestedAt04=Time.unscaledTime;}
            else Card04(f.id);
        }
        void CaseCell05(Find f,Rect r,int hits)
        {
            if(Event.current.type!=EventType.Repaint)return;
            bool compact=r.height<90;
            if(!compact)
            {
                // The decorative icon yields its row before any part of the title does.
                WrapCase05(CaseStyle05(14,P.Text),Name04(f),new Rect(0,0,r.width-4,r.height-43),out _,out bool fits);
                compact=!fits;
            }
            string mark=Store05.marks?.FirstOrDefault(a=>a.id==f.id)?.mark;
            bool searching=!string.IsNullOrWhiteSpace(prefs05.query);
            string badges=(Locked05(f.id)?"З":"")+(stock.pinned?.Contains(f.id)==true?"◆":"");
            string count=searching?(r.width>=94?"Найдено ":"")+hits:(f.children?.Length??0).ToString();
            var style=CaseStyle05(14,P.Accent);
            // Reserve whole font lines before allocating spare padding to the counter.
            float line=style.CalcSize(new GUIContent("Я")).y;
            float footerHeight=compact
                ?Mathf.Clamp(r.height-Mathf.Floor((r.height-15)/line)*line,15,18):18;
            var footer=new Rect(r.x+2,r.yMax-footerHeight+.01f,r.width-4,footerHeight-.01f);
            var badgeRect=default(Rect);
            var icon=default(Rect);
            if(!compact)
            {
                icon=new Rect(r.x+3,r.y+3,25,21);
                if(goods.TryGetValue(f.key,out var kind))GUI.DrawTexture(icon,Symbol(kind,f.turned),ScaleMode.ScaleToFit,true);
                badgeRect=new Rect(icon.xMax+3,r.y+3,r.xMax-icon.xMax-6,21);
            }
            else if(badges.Length>0)
            {
                float width=badges.Length*14;
                badgeRect=new Rect(footer.x,footer.y,width,footer.height);
                footer.xMin+=width;
            }
            if(badges.Length>0)T04(badgeRect.x,badgeRect.y,badgeRect.width,badgeRect.height,badges,14,P.Accent,Right);
            var name=new Rect(r.x+2,r.y+(compact?0:25),r.width-4,0);
            name.yMax=footer.y;
            CaseTitle05(f,"grid",r,name,icon,badgeRect,footer,P.Text);
            style=CaseStyle05(14,P.Accent);
            float numberWidth=Mathf.Min(footer.width,Mathf.Ceil(style.CalcSize(new GUIContent(count)).x)+2);
            if(!searching && !string.IsNullOrEmpty(mark) && footer.width-numberWidth>=22)
            {
                var slot=new Rect(footer.x,footer.y,footer.width-numberWidth-2,footer.height);
                // The compact row can be shorter than the font line box. Measure
                // horizontal fit against one full line, then centre it within the row.
                var lineBox=new Rect(0,0,slot.width,line);
                GUI.Label(slot,WrapCase05(style,mark,lineBox,out _,out _),style);
            }
            T04(footer.xMax-numberWidth,footer.y,numberWidth,footer.height,count,14,P.Accent,Right);
        }
        internal void StockView05(float x,float w)
        {
            var p=prefs05;
            bool mine=tab05==0,list=mine?p.list:p.table;
            if(B04(x,115,108,34,list?"Сетка":mine?"Список":"Таблица"))
            {if(mine)p.list=!p.list;else p.table=!p.table;scroll05=Vector2.zero;Save05();}
            if(mine)
            {
                string q=Edit(x+113,115,w-273,34,"ui05-search",p.query,100);
                if(host.CampaignTesting && focusProof05 && Event.current.type==EventType.Repaint){GUI.FocusControl("ui05-search");focusProof05=false;}
                if(string.IsNullOrEmpty(q) && !StorageTyping05)T04(x+125,115,w-295,34,"Поиск по всем вещам",15,P.Secondary);
                if(q!=p.query){p.query=q;scroll05=Vector2.zero;}
                if(B04(x+w-155,115,78,34,"Сохран.")){p.preset=p.query;Save05();}
                if(B04(x+w-74,115,74,34,"Вернуть"))p.query=p.preset;
            }
            else T04(x+120,115,w-120,34,"Свободно   /   В резерве   /   Всего",16,P.Secondary);
            var all=mine?Owned05().ToArray():stock.items.Select(a=>(item:a,path:"Склад",parent:0)).ToArray();
            var matches=all.Where(a=>!mine || Match05(a.item,p.query)).ToArray();
            var roots=stock.personal.Select(a=>a.id).ToHashSet();
            var stash=all.Where(a=>roots.Contains(a.item.id) || roots.Contains(a.parent)).ToArray();
            int rows=mine?10+2*stock.stashLevel:Math.Max(stock.items.Select(f=>f.row+f.height).DefaultIfEmpty().Max(),new[]{10,20,35,50}[Mathf.Clamp(stock.warehouseLevel,0,3)]);
            T04(x,152,w,30,mine?$"Найдено {matches.Sum(a=>a.item.qty)}   ·   Схрон 10×{rows}   ≈ {Rubles.Format(stash.Sum(a=>Value05(a.item)))}":
                $"Склад 10×{rows}     {stock.items.Sum(f=>f.qty-Reserved05(f))}   /   {stock.items.Sum(Reserved05)}   /   {stock.items.Sum(f=>f.qty)}",16,P.Accent);
            var viewport=new Rect(x,185,w,401);
            if(!list)ZoomGrid04(viewport,true,ref scroll05);
            float cell=Mathf.Min(w/10,49*Scale04(true)/100f);
            Rows05(x,w,185,586,list?matches.Length*43:rows*cell,width=>
            {
                if(list)
                {
                    int i=0;
                    foreach(var a in matches)
                    {
                        float y=i++*43;var f=a.item;
                        if(B04(0,y,35,39,selected05.Contains(f.id)?"✓":"+",selected05.Contains(f.id)))
                        {if(!selected05.Add(f.id))selected05.Remove(f.id);}
                        if(IsCase05(f))
                        {
                            var row=new Rect(39,y,width-230,39);
                            if(B04(row.x,y,row.width,row.height,"",chosen==f.id))SelectResult05(f,a.parent);
                            if(GUI.enabled && row.Contains(mouse))hover04=f.id;
                            var count=new Rect(row.xMax-39,y,36,39);
                            var ink=chosen==f.id?P.Background:P.Text;
                            CaseTitle05(f,"list",row,new Rect(row.x+3,y,row.width-45,39),default,default,count,ink);
                            T04(count.x,y,count.width,39,"×"+f.qty,14,ink,Right);
                        }
                        else if(B04(39,y,width-230,39,Name04(f)+" ×"+f.qty,chosen==f.id))
                            SelectResult05(f,a.parent);
                        T04(width-185,y,185,39,mine?a.path:Quantities05(f),14,P.Secondary);
                    }
                    return;
                }
                for(int row=0;row<rows;row++)for(int col=0;col<10;col++)
                    Fill(col*cell,row*cell,cell-2,cell-2,C("292D30"));
                if(mine && !p.noBorders)foreach(var a in Store05.areas??Array.Empty<Storage05.Area>())
                {
                    float ax=cell*a.col,ay=cell*a.row,aw=cell*a.width,ah=cell*a.height;
                    Fill(ax,ay,aw,2,P.Secondary);Fill(ax,ay+ah-2,aw,2,P.Secondary);
                    Fill(ax,ay,2,ah,P.Secondary);Fill(ax+aw-2,ay,2,ah,P.Secondary);
                }
                foreach(var f in SourceItems)
                {
                    var r=new Rect(f.col*cell,f.row*cell,Math.Max(1,f.width)*cell-2,Math.Max(1,f.height)*cell-2);
                    int hits=matches.Count(a=>a.parent==f.id);
                    Item04(f,r);
                    if(IsCase05(f))
                    {
                        CaseCell05(f,r,hits);
                        if(GUI.enabled && r.Contains(mouse) && Event.current.type==EventType.MouseUp && Event.current.button==0 && Drag04==0)OpenCase05(f.id);
                    }
                    else if(Locked05(f.id))T04(r.x+2,r.y,r.width-4,20,"З",14,P.Accent);
                    if(mine && !Match05(f,p.query) && hits==0)Fill(r.x,r.y,r.width,r.height,new Color(0,0,0,.63f));
                }
            });
            if(GUI.enabled && viewport.Contains(mouse) && Drag04>0 && Event.current.type==EventType.MouseUp)
            {var f=Find04(Drag04);if(f!=null)Transfer04(f);Drag04=pressed04=0;Event.current.Use();}
            var chosenItem=Find04(chosen);
            if(mine)
            {
                T04(x,588,w,28,$"Выбрано {selected05.Count}    ≈ {Rubles.Format(all.Where(a=>selected05.Contains(a.item.id)).Sum(a=>Value05(a.item)))}   ·   Поиск по словам в списке",14,P.Secondary);
                if(B04(x,620,w*.36f-3,36,"Распределить"))SendStorage05("storageDistribute");
                if(B04(x+w*.36f,620,w*.32f-3,36,"Закрыть кейсы")){p.windows.Clear();Save05();}
                if(B04(x+w*.68f,620,w*.32f,36,"Сброс окон")){int n=0;foreach(var c in p.windows){c.rect=DefaultCase05(n++);c.folded=c.pinned=false;}Save05();}
                T04(x,658,w,26,"ПКМ   Действия с вещью     ·     Оценки и области в правилах",14,P.Secondary);
            }
            else if(chosenItem!=null && stock.items.Contains(chosenItem))
            {
                T04(x,588,w,32,Name04(chosenItem)+"    "+Quantities05(chosenItem),16);
                int held=Reserved05(chosenItem);
                if(B04(x,625,w/2-2,39,held>0?"Снять резерв":"Резервировать",false,held>0 || (Store05.rights&4)!=0))
                    SendStorage05("storageReserve",chosen,line:held>0?0:chosenItem.qty);
                if(B04(x+w/2,625,w/2,39,(Store05.rights&2)!=0?"В рюкзак":"Изъятие запрещено",false,(Store05.rights&2)!=0))Transfer04(chosenItem);
            }
        }
    }
}

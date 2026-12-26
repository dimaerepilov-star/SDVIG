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
        [Serializable] sealed class OperationRequest04 : Request { public string operationId; }
        internal bool Modern04=>stock?.slots?.Length==17;
        internal bool Own04;
        internal string Layout04=>Own04?"own":zone==0?"base":stock?.box>0?"search":"own";
        internal string Operation04 {get;private set;}
        string last04;
        internal readonly Rect[] Gear04=new Rect[17],Quick04=new Rect[8];
        internal readonly Dictionary<int,Rect> Cells04=new Dictionary<int,Rect>();
        readonly Dictionary<int,Find> index04=new Dictionary<int,Find>();
        internal Find Find04(int id)=>id>0 && index04.TryGetValue(id,out var f)?f:null;
        internal int Drag04;
        int sound04,hover04,pressed04,menu04,split04,drop04,bag04,nested04,quantity04;
        bool flip04,sort04,compare04,hideSame04,reserve04;
        int reserveX04,reserveY04,reserveW04,reserveH04;
        Vector2 pointer04,held04,menuPos04,personalScroll04,externalScroll04;
        float hoverSince04,nestedAt04,zoom04=1;
        string why04;
        float whyUntil04;
        void Note04(string message04){why04=message04;whyUntil04=Time.unscaledTime+3;}
        internal void Loot04(string action,int item=0,int other=0,int slot=0,int col=-1,int row=-1,int quantity=0,bool flip=false,string code="")
        {
            if(stock==null)return;
            Operation04=Guid.NewGuid().ToString("N");
            last04=JsonUtility.ToJson(new OperationRequest04{type="loot",id=zone,rev=stock.rev,text=action=="drop"?"leave":action,operationId=Operation04,
                stock=new Transfer{item=item,other=other,slot=slot,col=col,row=row,flip=flip,quantity=quantity,code=code,
                    box=action=="drop"?0:zone==0 && privateShelf?-1:stock.box,ver=stock.ver}});
            net.Send(last04);
        }
        internal void Repeat04(){if(last04!=null)net.Send(last04);}
        internal void Search04(string action)
        {
            if(zone<=0 || !(stock?.box>0))return;
            Own04=action=="close";
            Command("search",zone,Own04?"":action,tile:Own04?0:stock.box);
        }
        void Sync04()
        {
            index04.Clear();
            if(!Modern04)return;
            if(stock.search?.soundId>sound04)
            {
                sound04=stock.search.soundId;
                string sample=stock.search.sound??"";
                walk.Mix.Handle(fx,sample.Contains("металл")?YardMix.MaterialSound.Tools:sample.Contains("ткань") || sample.Contains("Шорох")?YardMix.MaterialSound.Fabric:YardMix.MaterialSound.Case);
            }
            void Add(Find f)
            {
                if(f==null || f.id<=0 || index04.ContainsKey(f.id))return;
                index04[f.id]=f;
                if(f.children?.Length>0)
                {
                    f.content04=Array.ConvertAll(f.children,a=>JsonUtility.FromJson<Find>(JsonUtility.ToJson(a)));
                    foreach(var child in f.content04)Add(child);
                }
            }
            foreach(var list in new[]{stock.bag,stock.items,stock.personal,stock.carriers})
                if(list!=null)foreach(var f in list)Add(f);
            Add(stock.secureItem);Add(stock.head);Add(stock.chest);Add(stock.ruck);Add(stock.tool);Add(stock.standby);
            if(Drag04>0 && Find04(Drag04)==null)
            {
                var winner=stock.search?.winners?.FirstOrDefault(w=>w.item==Drag04);
                Note04(winner==null?"Предмет больше недоступен":"Предмет забрал "+winner.name);
                Drag04=pressed04=0;
            }
            cards04.RemoveAll(c=>Find04(c.id)==null);
            if(zone>0 && stock.box==0)Own04=true;
            if(Find04(menu04)==null)menu04=0;
            if(Find04(nested04)==null)nested04=0;
        }
        void Close04()
        {
            Drag04=pressed04=menu04=split04=drop04=bag04=nested04=hover04=0;
            CloseStorage05();cards04.Clear();options04=reserve04=compare04=sort04=false;EndInspect04();
            turning=false;
        }
        internal bool Escape04()
        {
            if(EscapeStorage05())return true; else if(options04)options04=false;
            else if(subject04!=0)EndInspect04();
            else if(Drag04!=0 || pressed04!=0)Drag04=pressed04=0;
            else if(reserve04)reserve04=false;
            else if(menu04!=0)menu04=0;
            else if(drop04!=0 || split04!=0 || bag04!=0)drop04=split04=bag04=0;
            else if(compare04)compare04=false;
            else if(nested04!=0)nested04=0;
            else if(cards04.Count>0)cards04.RemoveAt(cards04.Count-1);
            else if(sort04)sort04=false;
            else if(stock?.search?.taking==true)Search04("stop");
            else return false;
            return true;
        }
        internal void Grid04(int percent,bool external)
        {
            var p=Bindings.Draft();
            percent=Mathf.Clamp(percent,70,150);
            if(!external)p.ownGrid=percent;
            else if(zone==0)p.baseGrid=percent;
            else p.lootGrid=percent;
            Bindings.Apply(p);
        }
        int Scale04(bool external)
        {
            var p=Bindings.Current;
            int value=external?(zone==0?p.baseGrid:p.lootGrid):p.ownGrid;
            return value==0?100:Mathf.Clamp(value,70,150);
        }
        int QuickId04(int i)=>stock.quick?.Length==8?stock.quick[i]:0;
        bool Use04()
        {
            if(window==Window.None && Bindings.Down("dropPack04"))
            {
                if(stock.ruck?.id>0)Loot04("dropPack",stock.ruck.id);
                else Say("Рюкзак не надет");
                return true;
            }
            if(window==Window.None && Bindings.Down("putPack04"))
            {
                var nearby=stock.items.FirstOrDefault(f=>f.known && goods.TryGetValue(f.key,out var k) && k.packWidth>0);
                if(stock.box>0)Loot04("putPack",nearby?.id??0);
                else Say("Подойдите к оставленному рюкзаку");
                return true;
            }
            for(int i=0;i<8;i++)if(Bindings.Down("use"+(i+1)))
            {
                hudSlotsUntil=Time.unscaledTime+3;
                if(window==Window.Pack)
                {
                    if(hover04!=0)Loot04("bind",hover04,slot:i);
                    else Note04("Наведите на вещь в кармане, на поясе или в разгрузке");
                }
                else if(QuickId04(i)>0)Loot04("quick",QuickId04(i),slot:i);
                else Say("Быстрый слот пуст");
                return true;
            }
            return false;
        }
        void Input04()
        {
            if(InField && Time.unscaledTime>=sendAt && (!host.CampaignTesting || host.ui01Keys!=null))
            {
                float Axis04(string a,string b)=>(Bindings.Held(a)?1:0)-(Bindings.Held(b)?1:0);
                Move(Axis04("forward","back"),Axis04("right","left"),false,false);
                sendAt=Time.unscaledTime+1/30f;
            }
            if(options04 || reserve04 || subject04!=0 || menu04!=0 || split04!=0 || drop04!=0 || bag04!=0 || compare04 || nested04!=0)return;
            if(Use04())return;
            var f=Find04(Drag04!=0?Drag04:hover04!=0?hover04:chosen);
            if(f==null)return;
            if(Bindings.Down("discard04"))Drop04(f);
            else if(Bindings.Down("wear04"))Wear04(f);
            else if(Bindings.Down("quickMove"))Transfer04(f);
            else if(Bindings.Down("rotate") && !Input.GetMouseButtonDown(1))
            {
                if(Drag04!=0)flip04=!flip04;
                else if(InBag(f.id)!=null)Loot04(InField?"move":"arrange",f.id,col:f.col,row:f.row,flip:!f.turned);
            }
        }
        void Transfer04(Find f)
        {
            if(f.Sealed || f.issued){Note04("Передача этой вещи ограничена");return;}
            var owner=index04.Values.FirstOrDefault(x=>x.children?.Any(a=>a.id==f.id)==true);
            if(owner!=null){Loot04("unnest",f.id,owner.id);return;}
            bool outside=AtSource(f.id)!=null;
            if(!outside && InBag(f.id)==null){Note04("Сначала снимите снаряжение");return;}
            if(zone>0 && !outside && (Own04 || !stock.deposit)){Note04("Откройте доступный контейнер");return;}
            if(outside && !FitsAnywhere04(f) && !(f.known && goods.TryGetValue(f.key,out var kind) &&
                stock.bag.Any(a=>a.key==f.key && a.qty<kind.cap)))SpaceHint04(f,-1,-1,f.turned);
            Loot04(zone==0?(outside?"prepare":"unpack"):(outside?"take":"leave"),f.id);
        }
        void Wear04(Find f)
        {
            int worn=Array.FindIndex(stock.slots,s=>s.item==f.id);
            int old=worn switch {0=>4,5=>2,11=>5,12=>1,13=>6,15=>3,_=>0};
            if(old!=0){Stow(old,zone==0);return;}
            if(goods.TryGetValue(f.key,out var k) && k.packWidth>0 && AtSource(f.id)!=null && InField)
            {bag04=f.id;remainderScroll04=Vector2.zero;Loot04("packPreview",f.id);return;}
            if(stock.carriers?.Any(c=>c.id==f.id)==true || f.key is "jacket" or "rig" or "belt" or "face" or "eyes" or "ears" or "hands" or "legs" or "feet" or "keys" or "wrist" or "hood")Loot04("carrier",f.id);
            else Loot04("wear",f.id);
        }
        void Drop04(Find f)
        {
            string restriction=DropRestriction04(f);
            if(restriction!=null){Note04(restriction);return;}
            var profile=Bindings.Current;
            bool valuable=(f.known?f.price:Mathf.Max(f.estimate,f.estimateMax))>=Threshold04(profile) || f.children?.Length>0 ||
                f.known && (QuestItem(f) || goods.TryGetValue(f.key,out var kind) && (kind.packWidth>0 || kind.slot==0));
            if(profile.discardMode04==1 || profile.discardMode04!=2 && valuable)drop04=f.id;
            else Loot04("drop",f.id);
        }
        string Name04(Find f)=>f==null?"—":!f.known || f.key=="unknown"?"Не изучено":
            !string.IsNullOrEmpty(f.title)?f.title:goods.TryGetValue(f.key,out var k)?k.name:f.key;
        void HudQuick04(Rect r)
        {
            for(int i=0;i<8;i++)
            {
                var cell=new Rect(r.x+i*r.width/8,r.y,r.width/8-2,r.height);
                var f=Find04(QuickId04(i));
                HudFill(cell,P.Panel);
                HudText(new Rect(cell.x,cell.y,cell.width,cell.height*.46f),Bindings.Hint("use"+(i+1)),14,P.Accent);
                HudText(new Rect(cell.x,cell.y+cell.height*.46f,cell.width,cell.height*.54f),Name04(f),13,f==null?P.Secondary:P.Text);
            }
        }
    }
}

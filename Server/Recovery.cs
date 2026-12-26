namespace Sdvig;

public static partial class Salvage
{
    const string Sealed="Вещь вернётся владельцу при эвакуации.";

    // A transfer through a second player must never change the original recipient.
    // Mark each item separately, since one carrier can be bringing home several kits.
    static void LeaveBag(World w,Player p,List<Find> lost,bool notify=true)
    {
        if(lost.Count==0)return;
        var m=w.Maps[p.Zone];
        if(notify && w.Rules!=null && !RaidSites.Occupied(w,m,p) &&
            (m.Region==0 || w.Locker!.Data05.Pending.Count==0))return;
        if(notify && m.Complete && !w.Players.Values.Any(q=>q!=p && q.Zone==m.Id))return;
        var caches=m.Caches??=[];
        int Owner(Find i)=>i.Owner==0?p.Id:i.Owner;
        int first=Owner(lost[0]);
        string title=lost.All(i=>Owner(i)==first)?"Сумка · "+w.Players.Values.Single(q=>q.Id==first).Name:"Сумка смены";
        var box=caches.Find(b=>b.Kind=="lost" && b.Items.Count>0 && b.Title==title &&
            Math.Abs(b.Y-p.Y)<.25 && Physics.Distance(b.X,b.Z,p.X,p.Z)<.35);
        box??=caches.Find(b=>b.Kind=="lost" && b.Items.Count==0);
        if(box==null)
        {
            box=new Cache{Kind="lost",Id=caches.Count+1};
            caches.Add(box);
        }
        box.Title=title;
        if(box.Items.Count==0){box.X=p.X;box.Y=p.Y;box.Z=p.Z;}
        foreach(var item in lost)
            box.Items.Add(item.Loose() with {Owner=Owner(item)});
        box.Revision++;
        w.Changed=true;
        if(!notify)return;
        foreach(var q in w.Players.Values.Where(q=>q.Zone==m.Id && w.Online.Contains(q.Id)))
            w.Notices.Add(new(q.Id,q==p?(w.Rules!=null?"Напарник может вынести сумку до конца этого рейда.":$"Сумка осталась в секторе № {m.Id}. Место отмечено на карте."):
                $"{box.Title} на карте. Вынеси вещи, чтобы вернуть их владельцу."));
    }

    static Ingredient[] Tally(IEnumerable<Find> items)=>items.GroupBy(a=>a.Key)
        .Select(g=>new Ingredient(g.Key,g.Sum(a=>a.Qty))).ToArray();

    public static void Return(World w,Player p,bool extract,bool down=false)
    {
        p.SearchBox=0;
        if(p.Grid==null)return;
        var goods=p.Grid.Items.Where(i=>!i.Issued && i.Key is not ("metal" or "parcel")).ToList();
        if(extract)
        {
            var map=w.Maps[p.Zone];
            int route=Outing.ExitAt(p,map,w.Rules!=null);
            if(map.Region!=0)
            {
                Factions.Record(w,p,"district"+map.Region);
                if(route==4)Factions.Record(w,p,"gate");
                if(w.Rules!=null)DistrictJobs.Evacuated(w,p,map.Region);
            }
            if(p.Cargo>0)Career.Record(w,p,"scrap",p.LastTrip?.Cargo??p.Cargo);
            if(p.Parcel)Career.Record(w,p,"parcel");
            if(goods.Any(i=>i.Key=="airFilter" && i.Owner==0))w.Locker!.Orders.Record(w,"airFilter",1,p.Name);
            if(p.Pouch!=null && goods.Any(i=>i.Id==p.Grid.Secured && FitsPouch(i)))Career.Record(w,p,"covered");
            if(route==2)Career.Record(w,p,"gate");
            if(route==3)Career.Record(w,p,"lift");
        }
        bool Saved(Find item)=>extract || w.Rules?.KeepGear==true && item.Brought || down && p.Pouch!=null && p.Grid.Secured==item.Id && FitsPouch(item);
        var kept=goods.Where(Saved).ToList();
        var lost=goods.Where(i=>!Saved(i)).ToList();
        var returned=kept.Where(i=>i.Owner!=0).ToArray();
        var personal=kept.Where(i=>i.Owner==0 && Goods.Personal(i)).ToArray();
        if(w.Rules!=null)
        {
            // The same cells are shown on return. Only the player decides which storage
            // gets these items. Issued aid, parcel, scrap and sealed returns settle separately.
            p.Prepared=kept.Where(i=>i.Owner==0).Select(EndTripFlags).ToList();
            p.Carriers=p.Carriers.Select(EndTripFlags).ToList();
            if(p.BagItem!=null)p.BagItem=EndTripFlags(p.BagItem);
            p.Quick=p.AccessibleQuick();
            p.OpenBag=p.PartnerId=0;p.Examined=false;
        }
        else
        {
            foreach(var item in personal)Locker.Deposit(p.Stash,item);
            foreach(var item in kept.Where(i=>i.Owner==0 && !Goods.Personal(i)))w.Locker!.Store(item);
        }
        foreach(var group in returned.GroupBy(i=>i.Owner))
        {
            var owner=w.Players.Values.Single(q=>q.Id==group.Key);
            if(w.Rules==null)
                foreach(var item in group)Locker.Deposit(owner.Stash,item with {Owner=0});
            else
            {
                foreach(var item in group)UI05Storage.Returned(w,owner.Id,EndTripFlags(item.Loose()) with {Owner=0});
            }
            if(owner.Zone==0)owner.BagRevision++;
            w.Report($"{p.Name} доставил вещи в тайник игрока {owner.Name} · {group.Count()}.");
            w.Notices.Add(new(owner.Id,$"Доставлено владельцу · вещей {group.Count()}","ok"));
        }
        if(!extract && kept.Any(i=>!i.Brought))
        {
            p.Pouch=null;
            w.Report($"{p.Name} сохранил в чехле «{kept.First(i=>!i.Brought).Type.Name}» ×{kept.First(i=>!i.Brought).Qty}.");
        }
        if(p.Trophy!=null)p.Trophy=p.Trophy with {Loaded=p.Ammo};
        if(w.Rules!=null)
        {
            bool loseKit=!extract && down && !w.Rules.KeepGear;
            Find? Settle(Find? item)
            {
                if(item==null)return null;
                bool lose=loseKit || !extract && item.FieldFind;
                item=Components.FinishTrip(w.Locker!,item with {FieldFind=false},!extract);
                if(!lose)return item;
                lost.Add(item);
                return null;
            }
            p.Standby=Settle(p.Standby);
            p.VestItem=Settle(p.VestItem);
            p.Helmet=Settle(p.Helmet);
            var held=Settle(p.Trophy);
            if(held==null && p.Trophy!=null)SetSlot(p,p.ActiveSlot,null);
            else p.Trophy=held;
            if(loseKit)p.ActiveSlot=1;
            p.LoanRounds=p.LoanSpecial=0;
        }
        if(!extract)
        {
            if(down && w.Rules?.KeepGear!=true)
            {
                FieldPacks.Lose(p,lost);
                lost.AddRange(p.Carriers);p.Carriers.Clear();p.Quick=new int[8];
                if(w.Rules==null)
                {
                    Unwear(p,false,lost);
                    Unwear(p,true,lost);
                    if(p.Helmet!=null){lost.Add(p.Helmet);p.Helmet=null;}
                }
                if(p.Pouch!=null){lost.Add(p.Pouch);p.Pouch=null;}
            }
            // Count lost rewards in the trip, but do not put them into a transferable cache.
            if(w.Rules!=null && w.Maps[p.Zone].Region!=0)UI05Storage.Lost(w,lost);
            LeaveBag(w,p,lost.Where(i=>i.RewardOwner==0).ToList());
        }
        if(p.LastTrip!=null)p.LastTrip=p.LastTrip with {
            Kept=Tally(kept.Where(i=>i.Owner==0)),Personal=Tally(personal),Returned=Tally(returned),
            LostItems=Tally(lost),LostParcel=!extract && p.Parcel
        };
        p.BroughtBack=kept.Count;
        p.Grid=null;p.BagRevision++;
    }
}

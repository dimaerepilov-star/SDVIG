namespace Sdvig;

public static partial class Salvage
{
    // Per-recipient packet, sent only when proximity or the contents change.
    public static byte[] Snapshot(World w,Player p,Cache? bin)
    {
        bool home=p.Zone==0;
        var bag=home?Preview(w,p):p.Grid;
        // Evaluate just the items this recipient can see. An unopened compartment or
        // a partner's stash must not appear even indirectly in compatibility highlights.
        IEnumerable<Find> available=home?w.Locker!.Items:bin?.Items.Take(bin.Visible)??[];
        var candidates=available.Concat(bag?.Items??[]).Concat(home?p.Stash:[])
            .Where(item=>item.Type.Slot>0 && item.Owner==0).ToArray();
        var stacks=available.Concat(bag?.Items??[]).Concat(home?p.Stash:[])
            .Where(i=>i.Owner==0 && GameCatalog.Ammo(i.Key)).ToArray();
        int[] Links(Part[] current)=>candidates.Where(item=>!LoadoutDraft.Issued(current) && Replacement(w,current,item,out _,out _)==null)
            .Concat(stacks.Where(item=>w.Rules==null || FieldSupply.Matches(current,item) && (!item.Issued || LoadoutDraft.Issued(current))))
            .Select(item=>item.Id).ToArray();
        object View(Find item)=>new{links=item.Assembly?Links(item.Parts!):null,item.Id,item.Key,item.Integrity,item.Ceiling,item.Trips,item.Title,item.Source,service=Wardrobe.Fee(item,w.BaseLevel),item.Brought,item.Origin,price=Goods.Worth(item),item.Qty,item.Col,item.Row,item.Turned,parts=Messages.Worn(item.Parts,item.Integrity),item.Loaded,item.Special,item.Feed,item.Platform,item.Stored,item.Issued,
            profile=item.Assembly && Armory.Validate(item.Parts!,w.Research)==null?Armory.Describe(item.Parts!,true):null,
            returnTo=item.Owner==0?"":w.Players.Values.Single(q=>q.Id==item.Owner).Name,grams=CarryLoad.Weigh(item)};
        var active=InSlot(p,p.ActiveSlot);
        return Messages.Pack(new{
            type="stock",p.Zone,equippedLinks=Links(p.Gear),rev=p.BagRevision,ver=home?w.Locker!.Revision:bin?.Revision??0,
            box=bin?.Id??0,risk=bin?.Risk??0,title=home?"Общий склад":bin?.Title??"",width=p.PackWidth,
            height=p.PackWidth==6?5:4,bag=(bag?.Items??[]).Select(View),
            personal=(home?p.Stash:[]).Select(View),
            items=available.Select(View),
            deposit=bin!=null && bin.Kind is not ("loose" or "lost" or "airdrop"),hidden=bin?.Hidden??0,searching=p.SearchBox!=0 && p.SearchBox==bin?.Id,
            load=CarryLoad.Of(p,bag),
            pouch=p.Pouch?.Id??0,secured=p.Grid?.Secured??0,
            p.ActiveSlot,p.StandbyLoan,standby=p.Standby==null?null:View(p.Standby),
            loanLinks=p.StandbyLoan?Links(LoadoutDraft.Free()):null,
            ruck=p.BagItem==null?null:View(p.BagItem),tool=active==null?null:View(active),chest=p.VestItem==null?null:View(p.VestItem),head=p.Helmet==null?null:View(p.Helmet),loan=p.Body?.Loan,
            wearing=active?.Id??0,vest=p.VestItem?.Id??0,loaded=active?.Loaded??-1
        });
    }

    public static void CheckWorld(World w)
    {
        static void Require(bool ok)
        {
            if(!ok)throw new InvalidDataException("Сохранение инвентаря повреждено. Исходный файл оставлен на месте.");
        }
        if(w.Locker is not {} locker)
        {
            Require(w.Players.Values.All(p=>p.Stash is {Count:0} && p.Prepared is {Count:0} && p.Grid==null && p.Trophy==null && p.Standby==null && !p.StandbyLoan && p.VestItem==null && p.Helmet==null && p.BagItem==null && p.Pouch==null && p.PersonalKit==null)
                && w.Maps.Values.All(m=>m.Caches==null));
            return;
        }
        Require(locker.DutyPaid>=0 && locker.DutyPaid<=ShiftDuty.Number(w));
        Require(w.Home!=null && locker.Next>0 && locker.Revision>0 && locker.Orders?.Valid()==true);
        Require(locker.Projects!=null && locker.Projects.All(key=>Production.Recipes.Any(r=>r.Project && r.Key==key)));
        Require(locker.OrderKey!=null && (locker.OrderKey.Length==0 ||
            Production.Recipes.Any(r=>r.Key==locker.OrderKey) && !locker.Projects!.Contains(locker.OrderKey)));
        var players=w.Players.Values.Select(p=>p.Id).ToHashSet();
        Require(players.Count==w.Players.Count && players.All(id=>id>0));
        var seen=new HashSet<int>();
        void Item(Find? value,bool field=false,bool worn=false)
        {
            if(value==null || value.Key==null || !Goods.ByKey.TryGetValue(value.Key,out var def))
                throw new InvalidDataException("Неизвестный предмет на складе.");
            Require(value.Key is not ("shift" or "bag16") && (def.PackWidth==0 || w.Rules!=null) && value.Id>0 && value.Id<locker.Next && seen.Add(value.Id) && value.Qty>=1 && value.Qty<=def.Cap);
            Require(value.Origin==0 || Routes.Known(value.Origin));
            Require(value.Integrity>=0 && value.Integrity<=value.Ceiling && value.Ceiling<=100 && (!value.Brought || field && w.Rules?.KeepGear==true && value.Owner==0 && !value.Issued));
            Require(!value.FieldFind || (worn || field) && w.Rules!=null && !value.Brought &&
                !value.Issued && value.Owner==0 && Wearable(value));
            Require(value.Owner==0 || field && players.Contains(value.Owner) && value.Key is not ("metal" or "parcel"));
            Require(!value.Issued || field && (value.Key=="aid" || w.Rules!=null && value.Key is ("bandage" or "ammo")) && value.Owner==0);
            Require(value.Trips>=0 && value.Title is {Length:<=24} && value.Source is {Length:<=50});
            if(value.Stored is {} held)
            {
                Require(value.Parts!=null && held.Length<=8);
                var nested=new HashSet<string>();
                foreach(var k in held)
                    Require(k!=null && k.Id>0 && k.Id<locker.Next && seen.Add(k.Id) && nested.Add(k.Key) &&
                        k.Integrity>=0 && k.Integrity<=k.Ceiling && k.Ceiling<=100 &&
                        value.Parts!.Any(t=>t.Id>0 && t.Kind==k.Key && k.Key!=value.Key));
            }
            if(value.Assembly)
            {
                Require(value.Parts is {Length:>0} && value.Parts[0]?.Kind==value.Key &&
                    Armory.Validate(value.Parts,w.Research,true)==null && value.Parts.Any(t=>t.Id==8));
            }
            else if(value.Parts!=null)
            {
                var parts=value.Parts;
                Require(def.Slot==3 && parts.Length==2 && parts[0]?.Kind==value.Key && parts[1]?.Id==7 &&
                    Armory.Validate([Armory.Starter()[0],..parts],w.Research,true)==null);
            }
            string? magazine=def.Slot==4?def.Key:value.Parts?.FirstOrDefault(t=>t.Id==4)?.Kind;
            Require(value.Platform==null || Components.ValidStamp(value.Key,value.Platform));
            Require(magazine==null?value.Loaded==-1:value.Loaded>=0 && value.Loaded<=GameCatalog.Limit(value.Assembly?value.Key:value.Platform??"ks-m",magazine));
            Require(value.Special>=0 && value.Special<=Math.Max(0,value.Loaded) &&
                (value.Feed==null || def.Slot==4 && value.Loaded>0 && GameCatalog.Families.Contains(value.Feed)));
        }
        void Collection(List<Find>? items,bool field=false)
        {
            if(items==null)throw new InvalidDataException("Список инвентаря отсутствует.");
            foreach(var item in items)Item(item,field);
        }
        void CheckLot(Consignment lot)
        {
            if(lot==null)throw new InvalidDataException("Поставка отсутствует.");
            Item(lot.Item);
            Require(Routes.Known(lot.Region) && lot.Price is >=1000 and <=10000000 && lot.Price%1000==0 &&
                LocalTrade.TradeGood(lot.Item) && Factions.Buyer(lot.Item.Type)==lot.Shop);
        }
        Collection(locker.Items);
        if(locker.Trade is not {Inbound:{Count:<=24},Ties:{Length:6}} trade ||
            trade.Ties.Any(value=>value is <-100 or >100))throw new InvalidDataException("Сохранение поставок повреждено.");
        foreach(var lot in trade.Inbound)CheckLot(lot);
        Require(locker.Dispatch is {Serial:>=0,Rolls:>=0} && (w.Rules!=null || !locker.Dispatch.Accepted));
        foreach(var p in w.Players.Values)
        {
            Require(p.Career?.Valid()==true && Production.Valid(w,p));
            Require(p.Body==null || w.Rules!=null && p.Body.Valid(p));
            Require(p.Relations==null || w.Rules!=null && p.Relations.Valid());
            if(p.Relations is {} book)
            {
                foreach(var lot in book.Reserved)CheckLot(lot);
                Require(book.Reserved.DistinctBy(l=>l.Shop).Count()==book.Reserved.Count);
            }
            Require(w.Rules==null?p.Draft==null:p.Draft is {Length:>0} && p.DraftRevision>0 && Armory.Validate(p.Draft,w.Research)==null &&
                (p.Trophy!=null || LoadoutDraft.Issued(p.Gear)));
            Require(p.PackWidth is >=4 and <=6 && (p.Grid==null)==(p.Zone<=0));
            Collection(p.Stash);
            Collection(p.Prepared);
            var ready=new Backpack{Width=p.PackWidth,Items=p.Prepared};
            Require(p.Prepared.All(i=>i.Key is not ("metal" or "parcel") && ready.Fits(i,i.Id)) &&
                (w.Rules!=null || ready.Remaining("aid")>=1) && (p.Grid==null || p.Prepared.Count==0));
            if(p.Grid is {} b)
            {
                Collection(b.Items,true);
                Require(b.Secured==0 || p.Pouch!=null && b.Items.Any(i=>i.Id==b.Secured && FitsPouch(i)));
                Require(b.Width==p.PackWidth && b.Items.All(i=>b.Fits(i,i.Id)) && b.Total("aid")==p.Kits &&
                    b.Total("metal")==p.Cargo && b.Total("parcel")== (p.Parcel?1:0));
            }
            if(p.BagItem!=null)Item(p.BagItem);
            Require(w.Rules==null?p.BagItem==null:p.PackWidth==(p.BagItem?.Type.PackWidth??FieldPacks.Basic));
            if(p.Pouch!=null){Item(p.Pouch);Require(p.Pouch.Key=="pouch");}
            Require(ReadySlot(p.ActiveSlot) && p.LoanRounds>=0 && p.LoanSpecial is >=0 and <=12 &&
                (w.Rules!=null || p.ActiveSlot==1 && p.Standby==null && !p.StandbyLoan && p.LoanRounds==0) &&
                (!p.StandbyLoan || p.Trophy!=null && p.Standby==null));
            if(p.Standby!=null)
            {
                Item(p.Standby,worn:p.Zone>0);
                Require(p.Standby.Assembly && Armory.Validate(p.Standby.Parts!,w.Research)==null);
            }
            if(p.VestItem!=null){Item(p.VestItem,worn:p.Zone>0);Require(BodyArmor(p.VestItem));}
            if(p.Helmet!=null){Item(p.Helmet,worn:p.Zone>0);Require(p.Helmet.Type.Cut>=4);}
            if(p.Trophy!=null)
            {
                Item(p.Trophy,worn:p.Zone>0);
                Require(p.Trophy.Assembly && p.Trophy.Parts!.SequenceEqual(p.Gear) && p.PersonalKit!=null &&
                    (w.Rules==null?Armory.Validate(p.PersonalKit,w.Research)==null:LoadoutDraft.Issued(p.PersonalKit)));
            }
            else Require(p.PersonalKit==null);
        }
        foreach(var m in w.Maps.Values)
        {
            if(m.Air is {} air)Require(w.Rules!=null && air.Manifest<=locker.Dispatch.Rolls && air.Valid(m));
            foreach(var group in m.Patrols??[])
            {
                if(group.Errand is not {} run)continue;
                var carrier=m.Targets.FirstOrDefault(t=>t.Id==run.Carrier);
                Require(w.Rules!=null && Routes.Known(m.Region) && group.Dispatched && carrier is {Hp:>0,PackSize:5 or 6} &&
                    carrier.Rival?.Team==group.Id && run.Box>=1 && run.Box<=m.Caches?.Count &&
                    double.IsFinite(run.Deadline+run.Look) && run.Look is >=0 and <=2.61 &&
                    run.Shelf==new Waypoint(m.Caches[run.Box-1].X,m.Caches[run.Box-1].Z) &&
                    run.Shelf.Distance(run.Approach)<=2.4 && Routes.Crossings(m.Region).Any(c=>c.X==run.Exit.X && c.Z==run.Exit.Z) &&
                    run.Item>0 && run.Item<locker.Next && run.Bag is {Secured:0,Items:{Count:<=1}} && run.Bag.Width==carrier.PackSize);
                foreach(var piece in run.Bag.Items)
                {
                    Item(piece);
                    Require(piece.Id==run.Item && LocalTrade.TradeGood(piece) && run.Bag.Fits(piece,piece.Id));
                }
            }
            if(m.Caches==null)continue;
            Require(m.Id>0);
            for(int i=0;i<m.Caches.Count;i++)
            {
                var box=m.Caches[i];
                if(box==null)throw new InvalidDataException("Отсутствует ящик.");
                Require(box.Id==i+1 && box.Risk is >=0 and <=2 && box.Revision>0 && double.IsFinite(box.X+box.Y+box.Z));
                Collection(box.Items,true);
                Require(box.Items.All(i=>!i.Brought));
                Require(box.Discovered>=0 && box.Discovered<=box.Items.Count);
                Require(box.Kind is "case" or "cabinet" or "pack" or "left" or "loose" or "lost" or "airdrop");
                if(box.Kind=="lost")Require(box.Items.All(i=>i.Owner!=0));
                if(box.Kind=="airdrop" && box.Items.Count!=0)
                    Require(m.Air?.Box==box.Id && box.Items.Count<=6 && box.Items.All(i=>i.Owner==0 && !i.Issued) &&
                        box.Items.Count(i=>i.Key=="parcel")==(m.Air.Freight?1:0));
                if(box.Kind=="loose")Require(box.Items.Count<=1 && box.Items.All(i=>i.Key is "lamp" or "wire" or "bolts" or "powerCell" or "airFilter" or "seal"));
            }
            foreach(var t in m.Targets)
                if(t.Outfit!=null)Require(t.Rival!=null && Armory.Validate(t.Outfit,w.Research)==null);
        }
    }
}

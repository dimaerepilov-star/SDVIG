namespace Sdvig;

// Only ids, integer cell coordinates and revisions cross the network. Clients cannot submit items.
public sealed record Transfer(int Item=0,int Other=0,int Box=0,int Ver=0,int Slot=-1,int Col=-1,int Row=-1,bool Flip=false,int Quantity=0,string Code="");

public static partial class Salvage
{
    const string Stale="Содержимое изменилось. Выбери предмет ещё раз.";
    const string Full="Нет свободного места нужной формы.";
    const string Missing="Предмет уже недоступен.";
    internal const string PersonalReward="Персональную награду нельзя передавать.";
    const string NoBench="Для этого нужен верстак базы.";

    public static string? Apply(World w,Player p,Command cmd)
    {
        if(w.Locker is not {} locker || cmd.Stock is not {} a || cmd.Id!=p.Zone || p.Zone<0 || p.Down || p.Action!=null)
            return "Обыск сейчас недоступен.";
        if(w.Rules!=null && p.Zone==0 && !UI06Atlas.Member(p) &&
            (a.Box==0 && !InventoryVerb(cmd.Text) || cmd.Text is "transfer" or "airOrder" or "clinicFund" or
                "clinicCancel" or "clinicFinish" or "clinicTreat" or "track" or "make" or "fund"))
            return "Нет доступа к общим запасам и проектам.";
        if(cmd.Text=="early")return locker.Early.Apply(w,p,a.Code);
        if(InventoryVerb(cmd.Text))return InventoryCommand(w,p,cmd,a);
        string? error;
        if(p.Zone==0)
        {
            // A second mechanic packing a private bag must not invalidate this operation.
            // Moving across storage locations checks both sides of the transfer.
            bool personal=cmd.Text is "width" or "arrange" ||
                a.Box==-1 && cmd.Text is not ("transfer" or "track" or "buy" or "make");
            if(!personal && a.Ver!=locker.Revision)return Stale;
            bool outfit=w.Rules!=null && cmd.Text is ("wear" or "switchSlot" or "returnPack" or "returnVest" or "returnHelmet" or "returnPouch" or "returnGear");
            if((personal || outfit || cmd.Text is "transfer" or "prepare" or "unpack" or "unloadAll") && cmd.Rev!=p.BagRevision)return Stale;
            error=Base(w,p,cmd.Text,a);
            if(error==null)
            {
                if(!personal)locker.Revision++;
                if(personal || outfit || cmd.Text is "transfer" or "prepare" or "unpack" or "unloadAll")p.BagRevision++;
                if(!personal || cmd.Text is "width" or "wear" or "switchSlot" or "returnGear" or "returnPouch" or "returnVest" or "returnHelmet" or "returnPack" or "restore")
                    w.Changed=true;
            }
        }
        else
        {
            if(p.Grid==null || p.BagRevision!=cmd.Rev)return Stale;
            var sector=w.Maps[p.Zone];
            var bin=Nearby(p,sector);
            if(a.Box!=0 && (bin?.Id!=a.Box || bin.Revision!=a.Ver))return Stale;
            if(a.Box!=0 && p.SectionSearch && (bin!=p.Inspecting || !bin!.LidOpen || cmd.Text=="takeAll"))
                return "Сначала открой объект обыска.";
            error=Field(w,p,sector,a.Box==0?null:bin,cmd.Text,a);
            if(error==null)p.Grid.Sync(p);
        }
        return error;
    }

    static string? Field(World w,Player p,Sector m,Cache? bin,string verb,Transfer a)
    {
        var bag=p.Grid!;
        var inside=bag.Items.Find(i=>i.Id==a.Item);
        var outside=bin?.Items.Take(bin.Visible).FirstOrDefault(i=>i.Id==a.Item);
        if(w.Rules!=null && verb is ("wear" or "switchSlot" or "returnGear" or "returnVest" or "returnHelmet"))
        {
            string? issue=FieldWear(w,p,bin,inside,outside,verb,a);
            if(issue==null)w.Changed=true;
            return issue;
        }
        if(verb is "take" or "takeAll")
        {
            if(bin==null)return Missing;
            var surrendered=m.Region==1 && bin.Kind=="left" && m.Targets.Any(t=>t.Rival is {Team:1,Surrendered:true} r && r.SurrenderCache==bin.Id)
                ?bin.Items.FirstOrDefault(i=>i.Assembly):null;
            int cell=outside==null?-1:bin.Items.TakeWhile(i=>i.Id!=outside.Id)
                .Count(i=>SectionFor(bin,i)==SectionFor(bin,outside));
            var result=ActorActions.Take(bag,bin,a.Ver,verb=="take"?a.Item:null,p.Parcel,w.Rules!=null,verb=="take"?a:null);
            if(result!=ActorActions.Pickup.Taken)return result switch
            {
                ActorActions.Pickup.Unsearched=>"Сначала закончи обыск.",
                ActorActions.Pickup.DuplicateParcel=>"Уже несёшь груз для доставки.",
                ActorActions.Pickup.Full=>Full,
                _=>Missing
            };
            if(outside!=null && !bin.Items.Any(i=>i.Id==outside.Id))
                AnnounceTake(w,m,p,bin,outside,cell);
            if(surrendered!=null && bag.Items.Any(i=>i.Id==surrendered.Id))
                m.Patrols![0].Record(m,"trophy",p.Id,new(surrendered.Id,null,0,0));
            if(bin.Kind=="airdrop" && m.Air is {} flight)
            {
                flight.Freight=bin.Items.Any(i=>i.Key=="parcel");
                w.Changed=true;
            }
            if(bin.Kind=="lost" && bin.Items.Count==0)w.Changed=true;
            if(verb=="takeAll" && bin.Items.Count!=0)
                w.Notices.Add(new(p.Id,$"Не поместилось стопок  ·  {bin.Items.Count}"));
            else if(bin.Kind=="loose")w.Notices.Add(new(p.Id,$"В рюкзаке  ·  {bin.Title}","ok"));
            return null;
        }
        if(verb=="detach")
        {
            var body=inside??outside;
            if(body==null)return Missing;
            if(body.Owner!=0)return Sealed;
            if(body.Id==bag.Secured)return "Сначала вынь вещь из чехла.";
            string? result=Detach(w,body,a.Slot,inside!=null?bag.Items:bin!.Items,bag);
            if(result==null && outside!=null)bin!.Revision++;
            return result;
        }
        if(inside==null)return Missing;
        if(inside.Owner!=0 && verb is not ("move" or "leave"))return Sealed;
        if(verb=="secure")
        {
            if(p.Pouch==null)return "Возьми гермочехол на базе.";
            if(!FitsPouch(inside))return "В чехол помещается находка до двух ячеек.";
            bag.Secured=bag.Secured==inside.Id?0:inside.Id;
            return null;
        }
        if(bag.Secured==inside.Id && verb!="move")return "Сначала вынь вещь из чехла.";
        int index=bag.Items.IndexOf(inside);
        if(verb=="move")
        {
            var moved=inside with {Col=a.Col,Row=a.Row,Turned=a.Flip};
            if(!bag.Fits(moved,inside.Id))return Full;
            bag.Items[index]=moved;
            return null;
        }
        if(verb=="merge")
        {
            var dest=bag.Items.Find(i=>i.Id==a.Other && i.Id!=inside.Id && i.Key==inside.Key);
            if(dest==null || !dest.StacksWith(inside) || dest.Qty>=dest.Type.Cap)return "Стопки не объединяются.";
            int qty=Math.Min(dest.Type.Cap-dest.Qty,inside.Qty);
            bag.Items[bag.Items.IndexOf(dest)]=dest with {Qty=dest.Qty+qty};
            if(qty==inside.Qty)bag.Items.RemoveAt(index);
            else bag.Items[index]=inside with {Qty=inside.Qty-qty};
            return null;
        }
        if(verb=="split")
        {
            if(a.Quantity<1 || a.Quantity>=inside.Qty)return "Проверь количество.";
            var split=inside with {Id=w.Locker!.Next,Qty=a.Quantity,Col=a.Col,Row=a.Row};
            if(!bag.Fits(split))return Full;
            bag.Items[index]=inside with {Qty=inside.Qty-a.Quantity};
            bag.Items.Add(split);
            w.Locker.Next++;
            return null;
        }
        if(inside.Issued)return "Стартовые вещи нельзя оставлять в ящиках.";
        if(verb!="leave")return "Выбери доступное действие.";
        if(inside.RewardOwner!=0)return PersonalReward;
        if(bin?.Kind=="lost" && inside.Owner==0)return "Это сумка для возврата вещей.";
        if(inside.Key=="parcel" || inside.Owner==0 && inside.Key is ("metal" or "aid") && (bin==null || bin.Kind=="loose"))return "Используй выгрузку из рюкзака.";
        if(m.District?.Stairs.Any(s=>s.Contains(p.X,p.Z))==true)return "Сойди с лестницы.";
        if(inside.Owner!=0)
        {
            bag.Items.RemoveAt(index);
            LeaveBag(w,p,[inside],notify:false);
            return null;
        }
        if(bin==null || bin.Kind=="loose")
        {
            m.Caches??=[];
            bin=m.Caches.FirstOrDefault(b=>b.Kind=="left" && b.Items.Count==0);
            if(bin==null)
            {
                if(m.Caches.Count>=(m.Region==0?96:200))return "Сначала собери оставленные вещи.";
                bin=new Cache{Kind="left",Title="Оставленные вещи",Id=m.Caches.Count+1};
                m.Caches.Add(bin);
            }
            bin.X=p.X;bin.Y=p.Y;bin.Z=p.Z;
        }
        if(bin.Kind=="airdrop")return "В ящик снабжения нельзя выкладывать вещи.";
        if(bin.Items.Count>=48)return "Ящик заполнен.";
        if(!ActorActions.DropOne(bag,bin,inside.Id))return Missing;
        if(p.SectionSearch && bin.Kind is "pack" or "cabinet" or "case")
        {
            if(SectionFor(bin,inside)!="worn")bin.Discovered--;
            SearchNoise(w,m,bin,inside);
        }
        return null;
    }

    static string? Base(World w,Player p,string verb,Transfer a)
    {
        // Box -1 names the caller's own stash. No command accepts another player's id.
        if(a.Box is not (0 or -1))return Missing;
        var stash=a.Box==-1?p.Stash:w.Locker!.Items;
        if(w.Rules!=null)
        {
            var l=w.Locker!;
            if((verb=="transfer" && a.Box==-1 || a.Box==0 && verb is ("unpack" or "unloadAll")) && !UI05Storage.Allowed(l,p,1))
                return "Нет права внесения.";
            if(a.Box==0 && verb is ("transfer" or "prepare" or "wear" or "recycle" or "install" or "detach" or "plan"))
            {
                if(!UI05Storage.Allowed(l,p,verb=="recycle"?8:2))return "Нет права на операцию.";
                if(l.Data05.Reserved.ContainsKey(a.Item))return "Сначала снимите резерв.";
            }
            if(a.Box==0 && verb is ("returnPouch" or "returnPack" or "returnGear" or "returnHelmet" or "returnVest"))
                return "Снаряжение возвращается в личный схрон.";
            if(verb is ("transfer" or "recycle" or "detach" or "install" or "plan" or "supply" or "papers") &&
                stash.Any(i=>(i.Id==a.Item || i.Id==a.Other) && UI05Storage.Locked(l,i)))return "Вещь защищена.";
            if(verb=="unloadAll" && p.Prepared.Any(i=>UI05Storage.Locked(l,i) || p.Pinned.Contains(i.Id)))return "В рюкзаке есть защищённые вещи.";
            if(verb=="unpack" && a.Box==0 && p.Prepared.Any(i=>i.Id==a.Item && UI05Storage.Locked(l,i)))return "Вещь защищена.";
        }
        if(verb is "casePut" or "caseTake")return StashCases.Move(w,p,a,verb=="caseTake");
        if(stash.Any(i=>i.Id==a.Item && StashCases.For(i.Key)!=null))return "Кейс остаётся в личном схроне.";
        if(verb is "unpack" or "arrange")return Unpack(w,p,a,stash,verb=="arrange");
        if(verb=="airOrder" && a.Box==-1 && a.Slot==1 && w.Rules!=null)
            return w.Locker!.Dispatch.Accept(w,p,a.Other);
        if(verb is "join" or "collect" or "papers" or "obtain" or "supply")
            return Factions.Command(w,p,verb,a);
        if(verb is "clinicSelf" or "clinicTreat" or "clinicFund" or "clinicCancel" or "clinicFinish")return w.Locker!.Clinic.Apply(w,p,verb,a);
        if(verb=="clinic" && a.Box==-1)return FieldCare.Clinic(w,p);
        if(verb=="fund" && a.Box==0)return Economy.Fund(w,p,a.Quantity);
        if(verb=="track")return Production.Track(w,p,a.Code);
        if(verb=="buy")return Production.Buy(w,p,a.Code);
        if(verb=="make")return Production.Make(w,p,a.Code,a.Quantity==0?1:a.Quantity);
        if(verb=="returnPouch" && p.Pouch!=null)
        {
            Locker.Deposit(stash,p.Pouch);
            p.Pouch=null;
            return null;
        }
        if(verb=="unloadAll")
        {
            if(p.Prepared.Count==0)return "Рюкзак пуст.";
            if(w.Rules!=null)
            {
                var before=stash.ToArray();
                foreach(var entry in p.Prepared)
                {
                    if(BaseStorage.TryDeposit(w.Locker!,p,entry,a.Box==0))continue;
                    stash.Clear();
                    stash.AddRange(before);
                    return "Предмет не подходит или нет места для всего рюкзака.";
                }
            }
            else foreach(var entry in p.Prepared)Locker.Deposit(stash,entry);
            p.Prepared.Clear();
            w.Notices.Add(new(p.Id,a.Box==-1?"Вещи в личном тайнике.":"Вещи на общем складе.","ok"));
            return null;
        }
        if(verb=="width")return Resize(w,p,a.Quantity);
        if(verb=="returnPack" && w.Rules!=null)return FieldPacks.Change(p,stash,null);
        if(verb=="switchSlot" && w.Rules!=null && a.Box==-1)return SelectSlot(p,a.Slot);
        if(verb=="returnGear" && w.Rules!=null)return RackSlot(w,p,stash,null,a.Slot);
        if(verb=="returnGear" && p.Trophy!=null){Unwear(p,false,stash);return null;}
        if(verb=="returnHelmet" && p.Helmet!=null){Locker.Deposit(stash,p.Helmet);p.Helmet=null;return null;}
        if(verb=="returnVest" && p.VestItem!=null){Unwear(p,true,stash);return null;}
        if(stash.Find(i=>i.Id==a.Item) is not {} item)return Missing;
        switch(verb)
        {
            case "transfer":
                if(w.Rules!=null)
                {
                    bool shared=a.Box==-1;
                    if(shared && Goods.Personal(item))return "На общий склад принимаются материалы и детали проектов.";
                    if(!BaseStorage.TryDeposit(w.Locker!,p,item,shared))return "В хранилище недостаточно места.";
                    stash.Remove(item);
                    return null;
                }
                stash.Remove(item);
                Locker.Deposit(a.Box==-1?w.Locker!.Items:p.Stash,item);
                return null;
            case "prepare":return Prepare(w,p,stash,item,a);
            case "recycle":
                int value=Goods.LocalBuyback(item);
                if(value<1 || a.Quantity!=item.Qty)return Stale;
                stash.Remove(item);
                if(a.Box==-1)p.Wallet+=value;else w.Balance+=value;
                w.Changed=true;
                w.Report($"{p.Name} продал «{item.Type.Name}» ×{item.Qty}. {(a.Box==-1?"В кошелёк":"В кассу")} {Rubles.Gain(value)}");
                w.Notices.Add(new(p.Id,$"Продано  ·  {item.Type.Name} ×{item.Qty}    /    {Rubles.Gain(value)}","ok"));
                return null;
            case "wear" when w.Rules!=null && item.Type.PackWidth>0:return FieldPacks.Change(p,stash,item);
            case "wear" when item.Key=="pouch":
                if(p.Pouch!=null)return "Гермочехол уже с собой.";
                p.Pouch=item;stash.Remove(item);
                return null;
            case "restore" when a.Box==-1:return Wardrobe.Restore(w,p,item);
            case "title" when a.Box==-1 && item.Assembly && item.Owner==0 && w.Rules!=null:
                var label=a.Code?.Trim()??"";
                if(label.Length>24 || label.Any(c=>char.IsControl(c) || c is '<' or '>'))
                    return "До 24 символов, без разметки.";
                stash[stash.IndexOf(item)]=item with {Title=label};
                w.Changed=true;
                return null;
            case "wear" when item.Type.Cut>=4:
                if(p.Helmet!=null)Locker.Deposit(stash,p.Helmet);
                p.Helmet=item;stash.Remove(item);
                return null;
            case "wear" when item.Key=="vest" || item.Type.Cut is >=1 and <=3:
                Unwear(p,true,stash);p.VestItem=item;stash.Remove(item);
                return null;
            case "wear" when item.Assembly && item.Parts!=null:
                if(w.Rules!=null)return RackSlot(w,p,stash,item,a.Slot);
                if(Armory.Validate(item.Parts,w.Research) is {} issue)return issue;
                Unwear(p,false,stash);
                p.PersonalKit=p.Gear;p.Trophy=item;p.Gear=item.Parts;
                p.Stats=Armory.Describe(p.Gear,true);
                stash.Remove(item);
                return null;
            case "detach":return Detach(w,item,a.Slot,stash,null);
            case "install":
                if(!item.Assembly || stash.Find(i=>i.Id==a.Other && i.Id!=item.Id && i.Type.Slot>0) is not {} part)return Missing;
                return Install(w,item,part,stash);
            case "plan" when item.Assembly:return ApplyPlan(w,item,a.Other,stash);
            default:return "Выбери действие на стеллаже.";
        }
    }

    static string? Detach(World w,Find body,int slot,List<Find> source,Backpack? bag)
    {
        if(bag!=null && slot is not (3 or 4 or 5))return NoBench;
        if(body.Parts==null || slot is <1 or >7 || body.Type.Slot==slot ||
            body.Parts.FirstOrDefault(t=>t.Id==slot) is not {} part)return Missing;
        if(slot==1 && body.Parts.Any(t=>t.Id is 5 or 6))return "Сначала освободи дочерние слоты.";
        var moved=body.Parts.Where(t=>t.Id==slot || slot==3 && t.Id==7).ToArray();
        var left=body.Parts.Except(moved).ToArray();
        var locker=w.Locker!;
        var loose=Components.Separate(body,moved,locker.Next);
        if(bag!=null && bag.Insert(loose)!=1)return Full;
        if(loose.Id==locker.Next)locker.Next++;
        source[source.IndexOf(body)]=body with {Stored=Components.Update(body,moved),Parts=body.Assembly?left:null,Loaded=slot==4?-1:body.Loaded,Special=slot==4?0:body.Special};
        if(bag==null)Locker.Deposit(source,loose);
        return null;
    }
    static string? Replacement(World w,Part[] current,Find part,out Part[] previous,out Part[] next)
    {
        int slot=part.Type.Slot;
        previous=current.Where(t=>t.Id==slot || slot==3 && t.Id==7).ToArray();
        next=current.Except(previous).Concat(part.Parts??Armory.FromKeys([part.Key])).OrderBy(t=>t.Id).ToArray();
        if(!Components.Matches(next,part))return part.Platform!=null && part.Platform!=current[0].Kind?
            "Модуль предназначен для другой платформы.":"Не подходит запас внутри. Выбери совместимый вариант.";
        return Armory.Validate(next,w.Research,partial:true);
    }

    static string? Install(World w,Find body,Find part,List<Find> stash)
    {
        int slot=part.Type.Slot;
        var locker=w.Locker!;
        if(Replacement(w,body.Parts!,part,out var previous,out var next) is {} issue)return issue;
        if(next.SequenceEqual(body.Parts!) && slot!=4)return "Уже установлено.";
        stash[stash.IndexOf(body)]=body with {Stored=Components.Update(body,previous,[part]),Parts=next,Loaded=slot==4?part.Loaded:body.Loaded,Special=slot==4?part.Special:body.Special};
        stash.Remove(part);
        if(previous.Length>0)Components.Store(locker,stash,body,previous);
        return null;
    }
    static string? ApplyPlan(World w,Find body,int planId,List<Find> stash)
    {
        if(w.Library.FirstOrDefault(b=>b.Id==planId) is not {} plan || plan.Parts[0].Kind!=body.Key)
            return "Выбери чертёж этой платформы.";
        if(Armory.Validate(plan.Parts,w.Research) is {} issue)return issue;
        var locker=w.Locker!;
        // Resolve all replacements before moving any of them. A grouped item must match in full.
        var needed=plan.Parts.Except(body.Parts!).ToHashSet();
        var removed=body.Parts!.Except(plan.Parts).ToArray();
        var used=new List<Find>();
        int load=body.Loaded;
        foreach(var item in stash.Where(i=>i.Type.Slot>0 && !UI05Storage.Locked(locker,i) &&
            !locker.Data05.Reserved.ContainsKey(i.Id)).OrderByDescending(i=>i.Parts?.Length??1))
        {
            var members=item.Parts??Armory.FromKeys([item.Key]);
            if(!members.All(needed.Contains) || !Components.Matches(plan.Parts,item))continue;
            needed.ExceptWith(members);used.Add(item);
            if(item.Type.Slot==4)load=item.Loaded;
        }
        if(needed.Count!=0)return "В этом хранилище не хватает деталей · "+string.Join(", ",needed.Select(a=>Goods.ByKey[a.Kind].Name));
        if(removed.Length==0 && used.Count==0)return "Сборка уже совпадает с чертежом.";
        foreach(var part in used)stash.Remove(part);
        foreach(var part in removed)Components.Store(locker,stash,body,[part]);
        stash[stash.IndexOf(body)]=body with {Stored=Components.Update(body,removed,used),Parts=plan.Parts.ToArray(),Loaded=load,
            Special=used.FirstOrDefault(i=>i.Type.Slot==4)?.Special??body.Special};
        return null;
    }
}

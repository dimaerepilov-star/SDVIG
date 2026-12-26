namespace Sdvig;

// The server owns every countdown. A client supplies the intended object, never
// a reward, duration or success flag. A second participant can win the race.
public static class FieldActions
{
    const int RescueWindow=24;
    static Player? Friend(World w,Sector m,Player p,int who=0) =>
        w.Players.Values.FirstOrDefault(q=>q!=p && UI06Atlas.Group(p,q) && q.Zone==m.Id && q.Down && (who==0||who==q.Id) &&
            w.Online.Contains(q.Id) && Outing.Near(p,m,q.X,q.Y,q.Z,2.4));

    public static FieldPrompt? Prompt(World w,Sector m,Player p)
    {
        if(p.Down||m.Id<=0||p.Action!=null)return null;
        if(Friend(w,m,p) is {} ally)
        {
            if(ally.Body==null)return new("help",ally.Id,"Поднять · "+ally.Name);
            if(ally.Body.State!=Body.Final)
            {
                string verb=FieldCare.Verb(ally);
                string name=verb switch {"revive"=>"Дефибриллятор","stabilize"=>"Стабилизировать",_=>"Помочь очнуться"};
                return new(verb,ally.Id,name+" · "+ally.Name);
            }
        }
        if(p.Native && Routes.Nearby(p,m) is {} crossing)return new("cross",crossing.Id,"Перейти · "+crossing.Name);
        if(m.Outing is {} o)
        {
            if(!o.Unlocked&&Outing.Near(p,m,o.Panel.X,o.Panel.Y,o.Panel.Z,2.4))
                return new("panel",0,"Открыть запасной выход");
            if(o.Available&&Outing.Near(p,m,o.Stop.X,o.Stop.Y,o.Stop.Z,2.4))
                return new("claim",o.Cycle,"Забрать срочный груз");
        }
        if(Inventory.Nearest(m,p) is {} item)return new("take",item.Id,Inventory.Describe(item));
        if(p.Native && Salvage.Nearby(p,m) is {} box)
            return new("search",box.Id,box.Kind=="loose"?"Забрать · "+box.Title+(box.Items[0].Qty>1?$" ×{box.Items[0].Qty}":""):
                "Обыскать · "+box.Title);
        return null;
    }

    public static string? Command(World w,Player p,Command cmd)
    {
        if(p.Zone<=0 || p.Zone!=cmd.Id && !(cmd.Type=="extract"&&cmd.Id==0))return "Сектор изменился.";
        var m=w.Maps[p.Zone];
        if(cmd.Type=="cancel")
        {
            p.Action=null;
            return null;
        }
        if(cmd.Type=="extract" && p.Down)
        {
            w.Return(p,false,true);
            return null;
        }
        if(cmd.Type=="extract" && w.Rules!=null && !CanLeave(p))return "Эвакуация пока недоступна.";
        if(cmd.Type=="extract" && p.Action?.Verb=="exit")
        {
            if(w.Rules!=null)return null;
            p.Action=null;
            w.Notices.Add(new(p.Id,"Эвакуация отменена."));
            return null;
        }
        if(p.Action!=null)return "Действие уже выполняется.";
        if(cmd.Type=="drag")return FieldCare.Drag(w,p,Friend(w,m,p),cmd.Text=="carry");
        if(cmd.Type=="heal")
        {
            if(p.Body!=null)return FieldCare.Self(p,cmd);
            if(p.Health>=100)return "Здоровье полное.";
            if(p.Kits<=0)return "Аптечки закончились.";
            int item=cmd.Stock?.Item??0;
            if(item!=0 && (p.Grid?.Contains("aid",item)!=true || p.BagRevision!=cmd.Rev))
                return "Выбранная аптечка уже недоступна.";
            // The quick key spends a one-trip kit before using a permanent supply.
            // An explicit choice in the inventory always takes precedence.
            if(item==0)item=p.Grid?.Items.FirstOrDefault(i=>i.Issued && i.Key=="aid" && i.Owner==0)?.Id??0;
            p.Action=new("heal",p.Id,p.Career.HealSeconds(p.Down)){Item=item};
            return null;
        }
        if(p.Down)return "Дождитесь помощи или используйте аптечку.";
        if(cmd.Type=="drop")return Inventory.Put(w,m,p,cmd);
        if(cmd.Type=="extract")
        {
            int exit=Outing.ExitAt(p,m,w.Rules!=null);
            if(exit==0)return "Встаньте в зелёный круг выхода. M — карта.";
            if(exit==3 && w.Locker?.Projects.Contains("lift")!=true && !(p.Grid?.Total("pass")>0))
                return "Подъёмник закрыт. Возьми пропуск у электрика на базе.";
            p.Action=new("exit",exit,exit==3?1.5:3);
            return null;
        }
        var prompt=Prompt(w,m,p);
        if(prompt==null||prompt.Id!=cmd.Tile||prompt.Verb!=cmd.Text)return "Объект уже недоступен.";
        switch(prompt.Verb)
        {
            case "search":return "Для обыска войдите через клиент Unity.";
            case "cross":return Routes.Cross(w,p,m,prompt.Id);
            case "take":return Inventory.Take(w,m,p,prompt.Id);
            case "assist" or "stabilize" or "revive":
                if(Friend(w,m,p,prompt.Id) is not {} partner)return "Напарник уже отошёл.";
                return FieldCare.Assist(p,partner,prompt.Verb);
            case "help":p.Action=new("help",prompt.Id,p.Career.AidSeconds(2.4));break;
            case "panel":p.Action=new("panel",0,1.8);break;
            case "claim":
                if(!p.ParcelFits)return p.Grid==null?"Освободите две ячейки в рюкзаке по Tab.":"Освободите квадрат 2 × 2 в рюкзаке.";
                p.Action=new("claim",prompt.Id,1.2);break;
        }
        return null;
    }

    public static void Impact(World w,Sector m,Player p,int points)=>Damage(w,m,p,points,-1,false);

    public static void Damage(World w,Sector m,Player p,int points,int area,bool special)
    {
        if(p.Down||p.Zone!=m.Id || points<=0)return;
        if(p.Action!=null)Cancel(w,p,"Попадание прервало действие.");
        if(p.Body is {} body)
        {
            if(area is <0 or >6)area=body.Roll(m.Seed+17*p.Id);
            else body.Hits++;
            int spillAfterGear=Wardrobe.Absorb(p,area,points,special);
            Body.Strike(w,p,spillAfterGear,area,spillAfterGear>=15 && (m.Seed+body.Hits)%4==0);
            return;
        }
        int spill=Math.Max(0,points-(int)p.Shield);
        p.Shield=Math.Max(0,p.Shield-points);
        p.Recovery=5;
        if(spill==0)return;
        p.Health=Math.Max(0,p.Health-spill);
        if(p.Health!=0)return;
        p.Stop();
        p.DownTime=RescueWindow;
        foreach(var q in w.Players.Values.Where(q=>q!=p && UI06Atlas.Group(p,q) && q.Zone==m.Id && w.Online.Contains(q.Id)))
            w.Notices.Add(new(q.Id,$"{p.Name} нужна помощь. Подойдите и нажмите F.","bad"));
    }

    static void Cancel(World w,Player p,string message)
    {
        p.Action=null;
        w.Notices.Add(new(p.Id,message));
    }

    static void Revive(World w,Player p)
    {
        p.Action=null;
        p.DownTime=0;
        p.Health=45;
        p.Recovery=1;
        p.Stop();
        w.Notices.Add(new(p.Id,"Вы снова в строю. Нужна перевязка.","ok"));
    }

    static bool CanLeave(Player p)=>!p.Arriving && !p.Down && p.Health>0 && (p.Body==null || p.Body.State==Body.Awake);

    static bool Valid(World w,Sector m,Player p,Work a)
    {
        var o=m.Outing;
        return a.Verb switch{
            "inventory"=>!p.Down && !p.Keys.Run && a.InventoryCommand?.Rev==p.BagRevision,
            "exit"=>!p.Down && (w.Rules==null || CanLeave(p)) && Outing.ExitAt(p,m,w.Rules!=null)==a.Id &&
                (a.Id!=3 || w.Locker?.Projects.Contains("lift")==true || p.Grid?.Total("pass")>0),
            "heal"=>p.Kits>0 && p.Health<100 && (p.Down||!p.Keys.Run) &&
                (a.Item==0 || p.Grid?.Contains("aid",a.Item)==true),
            "treat" or "assist" or "stabilize" or "revive"=>FieldCare.Valid(p,Friend(w,m,p,a.Id),a),
            "help"=>!p.Down && Friend(w,m,p,a.Id)!=null,
            "claim"=>o is {Available:true} && o.Cycle==a.Id && p.ParcelFits &&
                Outing.Near(p,m,o.Stop.X,o.Stop.Y,o.Stop.Z,2.4),
            "panel"=>o is {Unlocked:false} && Outing.Near(p,m,o.Panel.X,o.Panel.Y,o.Panel.Z,2.4),
            _=>false
        };
    }

    public static void Step(World w,Sector m,Player p)
    {
        if(p.Zone!=m.Id||m.Id<=0)return;
        p.TripTime+=Simulation.Step;
        Salvage.RefreshPartner(w,p);
        if(p.Dragging!=0)FieldCare.Move(w,m,p);
        if(p.Body?.Advance(w,p)==true)return;
        if(p.Body==null && p.Down && (p.DownTime-=Simulation.Step)<=1e-8)
        {
            w.Return(p,false,true);
            return;
        }
        if(w.Rules!=null && p.Action?.Verb!="exit" && CanLeave(p))
        {
            int exit=Outing.ExitAt(p,m,true);
            // Spending a single-use pass still needs the player's explicit choice.
            if(exit==0)p.ConfirmExit=false;
            if(exit!=0 && !p.ConfirmExit && (exit!=3 || w.Locker?.Projects.Contains("lift")==true))
                p.Action=new("exit",exit,exit==3?1.5:3);
        }
        if(p.Action is not {} a)return;
        if(!Valid(w,m,p,a))
        {
            Cancel(w,p,a.Verb=="exit"?"Вы покинули выход. Эвакуация отменена.":"Действие прервано.");
            return;
        }
        if((a.Left-=Simulation.Step)>1e-8)return;
        p.Action=null;
        switch(a.Verb)
        {
            case "inventory":
                if(Salvage.FinishInventory(w,p,a.InventoryCommand!) is {} error)w.Notices.Add(new(p.Id,error));
                return;
            case "exit":
                if(a.Id==3 && w.Locker?.Projects.Contains("lift")!=true)p.Grid!.Consume("pass");
                FieldCare.EvacuatePartner(w,m,p);
                w.Return(p,true);
                return;
            case "heal":
                p.Grid?.Consume("aid",id:a.Item);
                p.Kits--;p.BagRevision++;
                Career.Record(w,p,"aid");
                if(p.Down)Revive(w,p);
                else
                {
                    p.Health=Math.Min(100,p.Health+45);
                    w.Notices.Add(new(p.Id,p.Health>=100?"Самочувствие в норме.":"Перевязка завершена.","ok"));
                }
                return;
            case "treat" or "assist" or "stabilize" or "revive":
                FieldCare.Complete(w,m,p,Friend(w,m,p,a.Id),a);
                return;
            case "help":
                var ally=Friend(w,m,p,a.Id)!;
                Revive(w,ally);p.Rescues++;m.Contributors.Add(p.Id);
                Career.Record(w,p,"aid");
                w.Notices.Add(new(p.Id,$"{ally.Name} снова в строю.","ok"));
                return;
            case "panel":
                m.Outing!.Unlocked=true;m.Contributors.Add(p.Id);
                w.Report($"{p.Name} открыл запасной выход · {m.Outing.Exit.Name}.");
                break;
            case "claim":
                p.Grid?.Add(w.Locker!,"parcel",1);
                p.Parcel=true;p.BagRevision++;
                m.Outing!.Claimed=true;
                w.Report($"{p.Name} забрал срочный груз для смены.");
                break;
        }
        foreach(var q in w.Players.Values.Where(q=>q.Zone==m.Id||q.Accepted.Contains(m.Id)))
            if(w.Online.Contains(q.Id))
                w.Notices.Add(new(q.Id,a.Verb=="panel"?$"Запасной выход · {m.Outing!.Exit.Name}":
                    $"Груз у {p.Name}. Доставьте его на базу за {Rubles.Format(Outing.ParcelValue)}","ok"));
    }
}

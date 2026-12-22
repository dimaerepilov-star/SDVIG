namespace Sdvig;

public static class FieldCare
{
    const string Changed="Состояние изменилось. Проверь снаряжение и напарника.";

    static Find? FindSupply(Player p,string key,int id=0)=>
        p.Grid?.Items.Where(i=>i.Key==key && i.Owner==0 && (id==0 || i.Id==id))
            .OrderByDescending(i=>i.Issued).FirstOrDefault();

    public static string? Self(Player p,Command cmd)
    {
        if(p.Body is not {} body || p.Down || p.Grid==null)return "Сейчас нужна помощь напарника.";
        if(!body.Hurt && p.Health>=100)return "Самочувствие в норме.";
        int area=cmd.Tile<0?body.Worst():cmd.Tile;
        if(area>6)return Changed;
        int item=cmd.Stock?.Item??0;
        if(item>0 && cmd.Rev!=p.BagRevision)return Changed;
        string key=cmd.Text;
        if(string.IsNullOrEmpty(key))
        {
            if(item>0)key=p.Grid.Items.FirstOrDefault(x=>x.Id==item)?.Key??"";
            else key=body.Bleeding==area+1 && p.Grid.Total("bandage")>0?"bandage":
                body.Zones[area]==0 && area>=3 && p.Grid.Total("splint")>0?"splint":"aid";
        }
        if(key is not ("aid" or "splint" or "bandage"))return Changed;
        if(key=="bandage" && body.Bleeding!=area+1)return "Здесь нет кровотечения.";
        if(key=="splint" && (area<3 || body.Zones[area]>=45))return "Шина нужна при тяжёлой травме конечности.";
        if(body.Zones[area]==0 && area>=3 && key=="aid")return "Для этой зоны нужна шина.";
        if(body.Zones[area]==100 && body.Bleeding!=area+1)return "Зона в порядке.";
        var supply=FindSupply(p,key,item);
        if(supply==null)return "В рюкзаке нет нужного расходника.";
        p.Action=new Work("treat",p.Id,p.Career.HealSeconds(false)){Item=supply.Id,Supply=key,Area=area};
        return null;
    }

    public static string Verb(Player q)=>q.Body?.State==Body.Fallen?"revive":
        q.Body?.Bleeding>0?"stabilize":"assist";

    public static string? Assist(Player p,Player q,string verb)
    {
        if(q.Body is not {} body || body.State==Body.Final || verb!=Verb(q))return Changed;
        string supply=verb switch{"revive"=>"defib","stabilize"=>p.Grid?.Total("bandage")>0?"bandage":"aid",_=>""};
        var item=FindSupply(p,supply);
        if(supply!="" && item==null)return verb=="revive"?"Нужен дефибриллятор.":"Нужен бинт или аптечка.";
        if(verb=="revive" && body.Revived)return Changed;
        p.Dragging=0;
        p.Action=new Work(verb,q.Id,p.Career.AidSeconds(verb=="revive"?3.8:1.55)){Item=item?.Id??0,Supply=supply};
        return null;
    }

    public static bool Valid(Player p,Player? q,Work a)
    {
        if(p.Down || p.Grid==null || p.Keys.Run || (a.Item>0 && !p.Grid.Contains(a.Supply,a.Item)))return false;
        if(a.Verb=="treat")return p.Body!=null && a.Area is >=0 and <7;
        return q?.Body is {} state && state.State!=Body.Final && q.Down && a.Verb==Verb(q) &&
            (a.Verb!="revive" || !state.Revived);
    }

    public static void Complete(World w,Sector m,Player p,Player? q,Work a)
    {
        if(!Valid(p,q,a))return;
        if(a.Item>0)
        {
            if(!ActorActions.Use(p.Grid!,a.Supply,a.Item))return;
            p.Grid!.Sync(p);
        }
        if(a.Verb=="treat")p.Body!.Apply(p,a.Area,a.Supply);
        else
        {
            var b=q!.Body!;
            if(a.Verb=="revive")b.Wake(w,q,true);
            else
            {
                b.Bleeding=0;b.Loss=0;b.Clock=Math.Min(b.Clock,.74);
                w.Notices.Add(new(q.Id,p.Name+" помог тебе.","ok"));
            }
            p.Rescues++;m.Contributors.Add(p.Id);
        }
        Career.Record(w,p,"aid");w.Changed=true;
    }

    public static string? Drag(World w,Player p,Player? q,bool carry=false)
    {
        if(p.Dragging!=0){p.Dragging=0;return null;}
        if(p.Down || p.Action!=null || q?.Body is not {State:Body.Unconscious} ||
           w.Players.Values.Any(other=>other.Dragging==q.Id))return "Сейчас перенести напарника нельзя.";
        if(carry && (p.Stance!=0 || p.Lift>0 || p.Vertical!=0 || p.Reload>0))
            return "Для переноски встаньте на ноги и завершите перезарядку.";
        p.OnShoulders=carry;
        p.Dragging=q.Id;
        w.Notices.Add(new(p.Id,carry?"Несёте напарника. T — опустить.":"Тащите напарника. T — отпустить."));
        return null;
    }
    public static void Move(World w,Sector m,Player p)
    {
        var q=w.Players.Values.FirstOrDefault(v=>v.Id==p.Dragging);
        if(p.Down || p.Action is {Verb:not "exit"} || p.Zone!=m.Id || q==null || q.Zone!=m.Id || !w.Online.Contains(q.Id) ||
            q.Body is not {State:Body.Unconscious}){p.Dragging=0;return;}
        double dx=p.X-q.X,dz=p.Z-q.Z;
        double d=Math.Sqrt(dx*dx+dz*dz);
        if(d>2.66){p.Dragging=0;return;}
        if(p.CarryingPartner)
        {
            if(!Outing.Near(p,m,q.X,q.Y,q.Z,2.66)){p.Dragging=0;return;}
            q.X=p.X;q.Y=p.Y;q.Z=p.Z;
            return;
        }
        if(d<1.08)return;
        double step=Math.Min(.105,d-1.08)/d;
        double x=q.X+dx*step,z=q.Z+dz*step;
        if(Physics.Stand(m,x,z,q.Y,out double y)){q.X=x;q.Z=z;q.Y=y;}
        else p.Dragging=0;
    }
    public static void EvacuatePartner(World w,Sector m,Player p)
    {
        if(w.Rules==null || p.Dragging==0)return;
        var q=w.Players.Values.FirstOrDefault(v=>v.Id==p.Dragging);
        if(q==null || q.Zone!=m.Id || !w.Online.Contains(q.Id) || q.Body is not {State:Body.Unconscious} ||
            !Outing.Near(p,m,q.X,q.Y,q.Z,1.25))return;
        // The dragged partner trails the rescuer by 1.08 m, possibly outside the circle.
        q.X=p.X;q.Y=p.Y;q.Z=p.Z;
        p.Dragging=0;
        p.Rescues++;
        w.Return(q,true);
        w.Notices.Add(new(q.Id,p.Name+" эвакуировал тебя.","ok"));
        w.Notices.Add(new(p.Id,"Вы эвакуировались вместе с "+q.Name+".","ok"));
    }
    public static string? Clinic(World w,Player p)
    {
        if(p.Body==null || !p.Body.Hurt)return "Самочувствие в норме.";
        int cost=p.Body.Fee;
        if(p.Wallet<cost)return "Недостаточно денег в кошельке.";
        p.Wallet-=cost;Restore(w,p);
        return null;
    }

    internal static void Restore(World w,Player p)
    {
        p.Health=100;
        Array.Fill(p.Body!.Zones,100);p.Body.Begin();
        w.Notices.Add(new(p.Id,"Медпункт · восстановление завершено.","ok"));
        w.Changed=true;
    }
}

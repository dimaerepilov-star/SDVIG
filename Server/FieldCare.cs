namespace Sdvig;

public static class FieldCare
{
    const string Changed="Состояние изменилось. Проверь снаряжение и напарника.";

    static Find? FindSupply(Player p,string key,int id=0)=>
        p.Grid?.Items.Concat(p.ReadyItems()).Where(i=>i.Key==key && i.Owner==0 && (id==0 || i.Id==id))
            .OrderByDescending(i=>i.Issued).FirstOrDefault();

    static string? Reason(Body body,int area,string key)
    {
        if(area is <0 or >6 || key is not ("aid" or "splint" or "bandage"))return Changed;
        if(key=="bandage" && body.Bleeding!=area+1)return "Здесь нет кровотечения.";
        if(key=="splint" && (area<3 || body.Zones[area]>=45))return "Шина нужна при тяжёлой травме конечности.";
        if(body.Zones[area]==0 && area>=3 && key=="aid")return "Для этой зоны нужна шина.";
        return body.Zones[area]==100 && body.Bleeding!=area+1?"Зона в порядке.":null;
    }

    static double Duration(Player p,Find supply)=>p.Career.HealSeconds(false)+
        (p.Carriers.Count>0 && p.Grid!.Items.Contains(supply)?.6:0);

    internal static IEnumerable<object> Treatments(Player p)
    {
        if(p.Grid==null || p.Down || p.Body is not {} body)yield break;
        foreach(var supply in p.Grid.Items.Concat(p.ReadyItems()).Where(i=>i.Owner==0 && i.Key is "bandage" or "splint" or "aid"))
            for(int area=0;area<7;area++)
                if(Reason(body,area,supply.Key)==null)
                    yield return new {item=supply.Id,area,supply=supply.Key,duration=Duration(p,supply),
                        after=Math.Min(100,body.Zones[area]+Body.Restoration(supply.Key)),
                        stopsBleeding=body.Bleeding==area+1 && supply.Key!="splint"};
    }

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
            if(item>0)key=p.Grid.Items.Concat(p.ReadyItems()).FirstOrDefault(x=>x.Id==item)?.Key??"";
            else key=body.Bleeding==area+1 && FindSupply(p,"bandage")!=null?"bandage":
                body.Zones[area]==0 && area>=3 && FindSupply(p,"splint")!=null?"splint":"aid";
        }
        if(Reason(body,area,key) is {} issue)return issue;
        var supply=FindSupply(p,key,item);
        if(supply==null)return "В рюкзаке нет нужного расходника.";
        p.Action=new Work("treat",p.Id,Duration(p,supply)){Item=supply.Id,Supply=key,Area=area};
        return null;
    }

    public static string Verb(Player q)=>q.Body?.State==Body.Fallen?"revive":
        q.Body?.Bleeding>0?"stabilize":"assist";

    internal static Find? PartnerSupply(Player p,string verb,int id=0)=>verb switch
    {
        "revive"=>FindSupply(p,"defib",id),
        "stabilize"=>FindSupply(p,"bandage",id)??FindSupply(p,"aid",id),
        _=>null
    };

    internal static double PartnerSeconds(Player p,string verb)=>p.Career.AidSeconds(verb=="revive"?3.8:1.55);

    internal static string? PartnerReason(Player p,Player q,string verb,Find? supply)
    {
        if(q.Body is not {} body || !q.Down || p.Down || p.Grid==null || p.Zone!=q.Zone || q==p)return Changed;
        if(body.State==Body.Final)return "Напарник погиб. Помощь недоступна.";
        if(verb!=Verb(q))return Changed;
        if(verb=="revive" && body.Revived)return "Дефибриллятор уже использован в этом рейде.";
        if(verb!="assist" && supply==null)return verb=="revive"?"Нужен дефибриллятор.":"Нужен бинт или аптечка.";
        return null;
    }

    public static string? Assist(Player p,Player q,string verb,int selected=0)
    {
        var item=PartnerSupply(p,verb,selected);
        if(PartnerReason(p,q,verb,item) is {} issue)return issue;
        p.Dragging=0;
        p.Action=new Work(verb,q.Id,PartnerSeconds(p,verb)){Item=item?.Id??0,Supply=item?.Key??""};
        return null;
    }

    public static bool Valid(Player p,Player? q,Work a)
    {
        if(p.Down || p.Grid==null || p.Keys.Run || (a.Item>0 && FindSupply(p,a.Supply,a.Item)==null))return false;
        if(a.Verb=="treat")return p.Body!=null && Reason(p.Body,a.Area,a.Supply)==null;
        return q!=null && q.Id==a.Id && PartnerReason(p,q,a.Verb,PartnerSupply(p,a.Verb,a.Item))==null;
    }

    public static void Complete(World w,Sector m,Player p,Player? q,Work a)
    {
        if(!Valid(p,q,a))return;
        if(a.Item>0)
        {
            var source=p.Carriers.Find(c=>c.Contents?.Any(i=>i.Id==a.Item)==true);
            if(!ActorActions.Use(source==null?p.Grid!:new Backpack{Items=source.Contents!},a.Supply,a.Item))return;
            p.Quick=p.AccessibleQuick();
            p.Grid!.Sync(p);
        }
        if(a.Verb=="treat")
        {
            int before=p.Body!.Zones[a.Area];
            p.Body.Apply(p,a.Area,a.Supply);
            p.RecordCare(w,a.Area,before,"treat",a.Supply,a.Item);
        }
        else
        {
            var b=q!.Body!;
            int area=b.Worst();
            if(a.Verb=="revive")b.Wake(w,q,true);
            else
            {
                b.Bleeding=0;b.Loss=0;b.Clock=Math.Min(b.Clock,.74);
                w.Notices.Add(new(q.Id,p.Name+" помог тебе.","ok"));
            }
            q.RecordCare(w,area,b.Zones[area],a.Verb,a.Supply,a.Item);
            q.SearchVersion++;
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
        var before=p.Body!.Zones.ToArray();
        int bleeding=p.Body.Bleeding;
        Array.Fill(p.Body.Zones,100);p.Body.Begin();
        for(int i=0;i<7;i++)
            if(before[i]!=100 || bleeding==i+1)p.RecordCare(w,i,before[i],"restore");
        w.Notices.Add(new(p.Id,"Медпункт · восстановление завершено.","ok"));
        w.Changed=true;
    }
}

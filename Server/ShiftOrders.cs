namespace Sdvig;

public record Assignment(string Name,int Reward,Objective[] Steps);

// One shared project per shift. The chapter id and verb protect both ends against a replay.
public class ShiftOrders
{
    public static readonly Assignment[] Book=[
        new("Первая смена",12*Rubles.Unit,[
            new("search","Полностью обыскать два контейнера",2),
            new("lampUnit","Изготовить светильник"),
            new("sorting","Завершить контракт «Сортировочная»")]),
        new("Запасной маршрут",18*Rubles.Unit,[
            new("scrap","Вывезти металлолом",8),
            new("parcel","Доставить посылку или выйти через запасные ворота"),
            new("lift","Выехать на грузовом подъёмнике")]),
        new("Вентиляция цеха",16*Rubles.Unit,[
            new("airFilter","Вывезти воздушный фильтр"),
            new("duty","Сдать заявку дежурному у КПП"),
            new("gate","Эвакуироваться через запасной выход")]),
        new("Приёмка завода",24*Rubles.Unit,[
            new("relay","Завершить «Контрольную смену»"),
            new("search","Обыскать три контейнера до конца",3),
            new("sorting","Запустить все линии «Сортировочной»")])
    ];
    public int Chapter {get;set;}
    public int Step {get;set;}=-1;
    public int Done {get;set;}
    public string Last {get;set;}="";

    public static string? Change(World w,Player p,Command cmd)
    {
        if(w.Rules!=null)return "Заказы двора в этой кампании отключены.";
        var orders=w.Locker?.Orders;
        if(orders==null || cmd.Id!=orders.Chapter || orders.Chapter>=Book.Length)return "Заказ уже изменился.";
        var story=Book[orders.Chapter];
        if(cmd.Text=="begin" && orders.Step==-1)
        {
            orders.Step=0;
            w.Report($"{p.Name} принял заказ «{story.Name}» для всей смены.");
        }
        else if(cmd.Text=="claim" && orders.Step==story.Steps.Length)
        {
            w.Balance+=story.Reward;
            orders.Step=-1;
            orders.Chapter++;
            orders.Last="";
            w.Report($"Заказ «{story.Name}» закрыт. В кассу {Rubles.Gain(story.Reward)}");
        }
        else return "Проверь текущий этап заказа.";
        foreach(int id in w.Online)w.Notices.Add(new(id,w.Log[0],"ok"));
        return null;
    }

    public void Record(World w,string action,int amount,string name)
    {
        if(w.Rules!=null || Chapter>=Book.Length || Step<0 || amount<=0)return;
        var steps=Book[Chapter].Steps;
        if(Step>=steps.Length || !steps[Step].Matches(action))return;
        Done=Math.Min(steps[Step].Target,Done+amount);
        Last=name;
        w.Changed=true;
        if(Done<steps[Step].Target)return;
        Step++;Done=0;
        string message=Step==steps.Length?"Заказ выполнен. Заберите награду на базе.":"Следующий этап   /   "+steps[Step].Label;
        foreach(int id in w.Online)w.Notices.Add(new(id,message,"ok"));
    }

    public bool Valid()
    {
        if(Chapter<0 || Chapter>Book.Length || Step< -1 || Done<0 || Last==null || Last.Length>32)return false;
        if(Chapter==Book.Length || Step<0)return Step==-1 && Done==0 && Last=="";
        var stages=Book[Chapter].Steps;
        return Step==stages.Length?Done==0:Step<stages.Length && Done<stages[Step].Target;
    }
}

namespace Sdvig;

// Values are the balancing data of the campaign. Cut 1..3 is a jacket, 4..5 a helmet.
public static class Wardrobe
{
    static readonly string[] Series=["Двор","Звено","Вахта","Опора","Рубеж"];
    static readonly string[] Names=["Лёгкий","Средний","Тяжёлый","Шлем","Шлем «Скат»"];
    static readonly int[] BasePrices=[160000,344000,640000,1120000,2000000];
    static readonly int[] Mass=[2150,3740,6070,1190,920];
    static readonly int[] Ratio=[100,129,160,52,43];

    public static int Price(int grade,int cut)=>BasePrices[grade-1]*Ratio[cut-1]/1000*10;
    public static IEnumerable<Stock> List
    {
        get
        {
            for(int grade=1;grade<=5;grade++)
            for(int cut=1;cut<=5;cut++)
            {
                bool helmet=cut>=4;
                string series=Series[grade-1];
                yield return new Stock((helmet?"helm":"coat")+grade+cut,$"{Names[cut-1]} · {series}",
                    helmet?2:3,cut==3?3:2,Value:Math.Max(1,Price(grade,cut)/24000),
                    Grams:Mass[cut-1]+(grade-1)*(helmet?70:260),Shape:helmet?"helmet":"armor",
                    Tint:cut switch {1=>"7E9E78",2=>"84929C",3=>"B59A66",4=>"80917D",_=>"90AAA8"},
                    Grade:grade,Cut:cut);
            }
        }
    }

    public static int MassOn(Player p)=>(p.VestItem==null?(p.Body!=null?Mass[0]:0):CarryLoad.Weigh(p.VestItem))+
        (p.Helmet==null?0:CarryLoad.Weigh(p.Helmet));
    public static double Pace(Player p)=>p.Body==null?1:CutPace(p.VestItem?.Type.Cut??1);
    internal static double CutPace(int cut)=>cut switch {1=>1.055,3=>.89,_=>1};
    public static int Protection(Player p)=>p.Body==null?(p.VestItem==null?0:20*p.VestItem.Integrity/100):
        p.VestItem?.Integrity??p.Body.Loan;
    public static int Absorb(Player p,int area,int power,bool special=false)
    {
        if(p.Body is not {} body || power<=0)return power;
        bool head=area==0;
        var item=head?p.Helmet:p.VestItem;
        if(head && item==null)return power;
        int now=item?.Integrity??body.Loan;
        if(now==0)return power;
        int cut=item?.Type.Cut??1,grade=item?.Type.Grade??1;
        if(cut==0){cut=2;grade=1;}
        int next=now;
        int result=Resolve(p.Id,body.Hits,area,power,cut,grade,special,ref next);
        if(next==now)return power;
        if(item==null)body.Loan=next;
        else if(head)p.Helmet=item with {Integrity=next};
        else p.VestItem=item with {Integrity=next};
        p.Shield=p.MaxShield;
        p.BagRevision++;
        return result;
    }

    internal static int Resolve(int id,int hits,int area,int power,int cut,int grade,bool special,ref int now)
    {
        if(cut==0 || now<=0)return power;
        int roll=(int)((uint)(id*103+hits*337+now*23)%100);
        bool covered=area==0 || area==1 || cut>=2 && (area==2 || area is 3 or 4 && roll<(cut==3?65:32));
        if(!covered)return power;
        int reduction=(12+grade*9+(cut==3?6:0)-(cut==5?8:0))*(50+now)/150;
        if(special)reduction/=2;
        now=Math.Max(0,now-Math.Max(1,power/4));
        return area==0 && roll<(cut==5?19:7)?(power+9)/10:Math.Max(1,power-power*reduction/100);
    }

    public static int Fee(Find item,int level=0)=>item.Type.Slot>=0?Components.ServiceCost(item):
        item.Type.Cut==0 || item.Integrity>=item.Ceiling?0:
        Math.Max(1000,Price(item.Type.Grade,item.Type.Cut)*(item.Ceiling-item.Integrity)/25000*(100-4*Math.Clamp(level,0,5)));
    public static string? Restore(World w,Player p,Find item)
    {
        int fee=Fee(item,w.BaseLevel);
        if(fee==0 || item.Owner!=0 || !p.Stash.Contains(item))return "Эта вещь не требует обслуживания.";
        if(p.Wallet<fee)return "Недостаточно денег в кошельке.";
        p.Wallet-=fee;
        int top=Math.Max(item.Integrity+1,item.Ceiling-Math.Min(3,(item.Ceiling-item.Integrity)/6));
        top=Math.Min(item.Ceiling,top);
        p.Stash[p.Stash.IndexOf(item)]=item with {Integrity=top,Ceiling=top,
            Stored=item.Stored?.Select(part=>part with {Integrity=part.Ceiling}).ToArray()};
        w.Notices.Add(new(p.Id,"Мастерская · "+item.Type.Name+" готов.","ok"));
        w.Changed=true;
        return null;
    }
}

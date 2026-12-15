using System.Text.Json;
using Sdvig;

internal static class FactionLinkChecks
{
    static void Check(bool ok,string issue)
    {
        if(!ok)throw new Exception(issue);
    }

    public static void Run()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
        var a=w.Connect("a");var b=w.Connect("b");var vault=w.Locker!;
        var trade=vault.Trade;
        var first=a.Relations!;var second=b.Relations!;
        first.Seats[0].Score=98;first.Seats[2].Score=-97;
        second.Bought["0.bolts"]=1;
        second.Seats[2].Score=22;
        var journal=vault.Create("plant_notebook");
        a.Stash.Add(journal);
        using var state=JsonDocument.Parse(Messages.State(w,a));
        var quote=state.RootElement.GetProperty("factions").GetProperty("contacts")[0];
        Check(quote.GetProperty("paperGain").GetInt32()==2 && quote.GetProperty("paperLoss").GetInt32()==3 &&
            quote.GetProperty("ties")[2].GetInt32()==-10 && quote.GetProperty("paperChange").GetInt32()==-6,"journal quote");
        var request=new Transfer(Item:journal.Id,Box:-1,Slot:0);
        Check(Factions.Command(w,a,"papers",request)==null && Factions.Command(w,a,"papers",request)!=null,"duplicate journal");
        Check(first.Seats[0].Score==100 && first.Seats[2].Score==-100 && trade.Relation(2,0)==-16 &&
            second.Seats[2].Score==22 && second.Bought["0.bolts"]==1 && !second.Papers,"personal consequences leaked");
        var clinic=Production.Recipes.Single(r=>r.Key=="clinic");
        foreach(var need in clinic.Needs)vault.Store(vault.Create(need.Key,need.Qty));
        w.Balance=clinic.Cost;
        Check(Production.Make(w,a,clinic.Key)==null && Production.Make(w,b,clinic.Key)!=null &&
            trade.Relation(0,3)==8 && trade.Relation(3,0)==8,"project credited twice");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        var restored=save.File.Read();
        Check(restored.Locker!.Trade.Ties.SequenceEqual(trade.Ties) && restored.Players["b"].Relations!.Seats[2].Score==22,
            "shared and personal standings lost on reload");
        var raid=w.Maps.Values.Single(m=>m.Goal=="drone");
        a.Accepted.Add(raid.Id);b.Accepted.Add(raid.Id);
        foreach(var t in raid.Targets)t.Hp=0;
        w.Finish(raid);w.Finish(raid);
        Check(trade.Relation(0,1)==4 && second.Seats[2].Score==22,"shared event counted per person");
    }
}

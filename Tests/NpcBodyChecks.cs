using Sdvig;

internal static class NpcBodyChecks
{
    static void Check(bool success,string error)
    {
        if(!success)throw new Exception(error);
    }

    public static void Run()
    {
        var w=World.New();w.Rules=new();Yard17.Attach(w,Yard17.East);
        var p=w.Connect("a");var m=w.Maps[2];w.Enter(p,m);
        var t=m.Targets.First(x=>x.Rival!=null && !x.Visiting);
        int before=m.Count;
        NpcBody.Strike(m,t,24,5,false);
        Check(t.Condition is {Unconscious:false,Mobility:<1} && t.Hp==76,"first zone consequence");
        NpcBody.Strike(m,t,24,6,false);
        Check(t.Condition!.Unconscious && m.Count==before && !t.Settled,"temporary state counted as retirement");
        using var save=new CampaignChecks.TestWorld();
        save.File.Write(w,false);
        w=save.File.Read();m=w.Maps[m.Id];t=m.Targets.Single(q=>q.Id==t.Id);
        var body=t.Condition!;
        var pos=Waypoint.At(t);
        Check(body.Unconscious && body.Zones[5]==52 && body.Zones[6]==52,"zone state lost on reconnect");
        for(int i=0;i<60;i++)t.Rival!.Update(w,m,t,[]);
        Check(body.Unconscious && Waypoint.At(t)==pos && t.Rival!.Mode=="down","unconscious movement");
        for(int i=0;i<150 && body.Unconscious;i++)t.Rival!.Update(w,m,t,[]);
        Check(body.Recovered && t.Hp==52 && body.Mobility<1,"recovery restored health or lost injury");
        int wear=body.Coat;
        NpcBody.Strike(m,t,12,1,true);
        Check(body.Coat<wear && !body.Unconscious,"clothing wear or repeated recovery");
        NpcBody.Strike(m,t,100,2,false);
        Check(t.Hp==0 && body.State==Body.Final && m.Count==before+1,"missing contract credit");
        t=Target.At(23,"drone",1,1,100);
        NpcBody.Strike(m,t,50,0,false);
        Check(t.Hp==0 && t.Condition?.State==Body.Final,"terminal state incorrectly recoverable");
        p=w.Connect("a");
        FieldActions.Damage(w,m,p,10,6,false);
        Check(p.Body!.Zones[6]==80 && p.Body.Hits==1,"explicit player zone");
    }
}

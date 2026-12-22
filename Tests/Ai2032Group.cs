using Sdvig;

internal static partial class Ai2032
{
    static void Help()
    {
        foreach(string kind in new[]{"voice","wall","radio","channel","absent","refuse","silent"})
        {
            var s=new Scene(2);var caller=s.A.Rival!;var r=s.R;
            if(kind is "wall" or "radio" or "channel" or "absent")s.M.Blocks.Add(new(15,16,.3,6,4));
            if(kind is "radio" or "channel" or "absent")
            {
                caller.RadioChannel=4;r.RadioChannel=kind=="channel"?5:4;
                caller.Supplies=new();r.Supplies=new();
                caller.Supplies.Add(s.W.Locker!,"radio",1);
                if(kind!="absent")r.Supplies.Add(s.W.Locker!,"radio",1);
            }
            if(kind=="refuse")r.Traits=new(Empathy:0,Selfishness:1,Attachment:0);
            if(kind=="silent")r.Startle=3;
            NpcBody.Strike(s.M,s.A,12,3,false);
            caller.RequestHelp(s.M,s.A);
            int calls=caller.Event,replies=r.Event;double until=r.HelpUntil;
            caller.RequestHelp(s.M,s.A);s.Trace(kind);
            string expected=kind switch {"voice" or "radio"=>"assist","refuse"=>"refuse",_=>""};
            Check(caller.Event==calls && calls==1 && r.Event==replies && r.HelpUntil==until &&
                r.HelpReply==expected && r.Reaction==expected && r.Suspect==0 && r.Evidence==null &&
                s.M.Targets.Count==2 && r.HelpFrom==(expected==""?null:s.A.Id),"delivery "+kind);
            if(kind=="radio")
            {
                var point=Waypoint.At(s.A);s.A.Z+=4;s.Step(1,s.B);s.Trace("radio after hidden movement");
                Check(r.HelpPoint==point && r.Suspect==0 && r.Focus==0,"unknown movement relayed");
            }
            if(kind=="refuse"){s.Step(20,s.B);s.Trace("refused");Check(r.AidTarget==null,"contradicted refusal");}
            if(kind=="voice"){s.Step(20,s.B);s.Trace("response");Check(r.AidTarget==s.A.Id,"no helper");}
        }
    }

    static void Reports()
    {
        string Trial(double x)
        {
            var s=new Scene();s.Threat();s.R.Experience=.1;
            var other=new Player{Id=77,Zone=2,X=x,Z=46};
            Player[] players=[s.P,other];
            s.Step(1,null,players);s.Trace("hidden "+x);
            var leader=s.A.Rival!;
            var snapshot=string.Join("|",s.M.Targets.Select(t=>$"{t.Rival!.Enemies}/{t.Rival.Role}/{t.Rival.Intent}/{t.Rival.Goal}/{t.X}/{t.Z}"));
            leader.ShareEvidence(s.M,s.A);leader.ShareEvidence(s.M,s.A);
            Check(s.M.Targets.All(t=>t.Rival!.Enemies==1),"duplicate report");
            other.X=16;other.Z=18;
            for(int i=0;i<24 && leader.Enemies<2;i++)s.Step(1,s.A,players);
            s.Trace("revealed");
            Check(leader.Enemies==2 && s.R.Enemies==2 && s.R.EstimatedEnemies==1 && s.R.ClarifyAt>s.M.Time,"second report misread");
            double clarify=s.R.ClarifyAt;
            for(int i=0;i<20 && s.R.Focus!=other.Id;i++)s.Step(1,s.B,players);
            s.Trace("corrected");
            Check(s.R.Focus==other.Id && s.R.EstimatedEnemies==2 && s.R.ClarifyAt==0 && s.M.Time<clarify,"personal correction");
            s.P.Arriving=true;other.Arriving=true;s.A.X=46;
            s.Step(240,s.B,players);s.Trace("expired");
            Check(s.R.Enemies==0 && !s.R.Flanking && s.R.ReservedUntil<=s.M.Time &&
                s.R.Role=="independent" && s.R.Mode!="listen","stale orders");
            return snapshot;
        }
        Check(Trial(4)==Trial(44),"hidden player changed plan");
    }

    static void Maneuver()
    {
        FrozenOrders();
        var counts=new Dictionary<string,int>();
        foreach(int n in new[]{1,2,3})
        foreach(bool willing in new[]{false,true})
        {
            var s=new Scene(n);s.Threat();
            if(!willing)s.A.Rival!.Traits=new(Risk:0,Courage:0);
            s.Step();s.Trace("plan");
            string intent=s.A.Rival!.Intent;
            counts[intent]=counts.GetValueOrDefault(intent)+1;
            Check(intent==(!willing || n==1?"hold":n==2?"flank":"encircle"),"size or risk");
            if(!willing || n==1)continue;
            var goal=s.R.Goal;
            Check(s.R.Role=="left" && goal.X<s.P.X && s.R.Flanking,"left flank");
            if(n==3)Check(s.C.Rival!.Role=="right" && s.C.Rival.Goal.X>s.P.X,"encircle");
            for(int i=0;i<150 && Waypoint.At(s.B).Distance(goal)>.36;i++)
            {
                s.Step(1,s.B);if(n==3)s.C.Rival!.Update(s.W,s.M,s.C,[s.P]);
                if(i%15==0)s.Trace("trajectory");
            }
            s.Trace("arrival");
            Check(Waypoint.At(s.B).Distance(goal)<=.36 && s.B.X<s.P.X-4 && s.B.Z>s.P.Z-3,"flank incomplete");
            if(n==3)Check(s.C.X>s.P.X+4 && s.C.Z>s.P.Z-3,"no other side");
        }
        var blocked=new Scene();blocked.Threat();blocked.M.Blocks.Add(new(11,24,2,2,4));
        blocked.Step();blocked.Trace("closed");Log(counts);
        Check(!blocked.R.Flanking && blocked.R.ReservedUntil<=blocked.M.Time && blocked.R.PlanReason=="routeBlocked","blocked");
        var balance=new Scene();balance.Threat();
        balance.A.Rival!.Focus=balance.A.Rival.Suspect=0;
        for(int i=0;i<40 && balance.A.Rival.Focus==0;i++)balance.Step(1,balance.A);
        balance.Trace("advantage");
        Check(balance.A.Rival.Intent=="encircle","no initial advantage");
        var extra=new Player{Id=77,Zone=2,X=19,Z=27};
        balance.Step(1,balance.A,[balance.P,extra]);balance.Trace("reduced advantage");
        Check(balance.A.Rival.Enemies==2 && balance.A.Rival.Intent=="flank","strength did not change plan");
    }

    static void Replan()
    {
        LateWitnesses();
        foreach(string cause in new[]{"direction","injury","link","leader","alone"})
        {
            var s=new Scene();s.Threat();s.Step();var goal=s.R.Goal;
            Check(s.R.Flanking && s.R.ReservedUntil>s.M.Time,"no order");
            switch(cause)
            {
                case "direction":s.P.X+=4;break;
                case "injury":NpcBody.Strike(s.M,s.B,15,3,false);s.R.React(s.M,s.B,s.P,15);break;
                case "link":s.M.Blocks.Add(new(15,16,.3,1,4));break;
                default:s.A.Hp=0;s.C.Origin=5;break;
            }
            s.Step(1,s.B);s.Trace(cause);
            if(cause=="direction"){Check(s.R.Goal!=goal,"direction");continue;}
            Check(!s.R.Flanking && s.R.ReservedUntil<=s.M.Time,"old plan "+cause);
            if(cause is not ("alone" or "leader"))continue;
            Check(s.Team.Commander==null && s.Team.ElectionAt>s.M.Time,"no hesitation");
            if(cause=="alone")s.R.Morale=s.C.Rival!.Morale=.15;
            s.Step(50,s.B);s.Trace("election");
            Check(s.Team.Commander==(cause=="alone"?null:s.C.Id),"election "+cause);
            if(cause=="alone")Check(s.R.Role=="independent" && !s.R.Flanking && s.R.Mode!="listen","dependent without successor");
        }
    }

    static void Orders()
    {
        foreach(var (trust,experience,laps,reply) in new[]{(.9,.0,0,"delay"),(.9,.9,0,"accept"),
            (.3,.9,0,"object"),(.1,.9,0,"refuse"),(.3,.9,5,"accept")})
        {
            var s=new Scene();
            for(int leg=0;leg<laps*2+1 && laps>0;leg++)
            {
                var stop=s.Team.Stops[s.Team.Index];
                foreach(var t in s.M.Targets)t.Z=stop.Z;
                s.M.Time=Math.Max(s.M.Time,s.Team.Until)+Simulation.Step;
                Patrol.Tick(s.W,s.M,[s.P]);
                Log(new {leg,s.M.Time,s.Team.Laps,s.Team.Index,s.R.Bonds});
            }
            Check(s.Team.Laps==laps && s.R.SharedRuns.GetValueOrDefault(s.A.Rival!.PersistentId)==laps &&
                (laps==0 || s.R.Bonds.ContainsKey(s.A.Rival!.PersistentId)),"no shared history");
            s.Threat();s.R.Traits=s.R.Traits with {Trust=trust};s.R.Experience=experience;
            s.Step();s.Trace(reply);Check(s.R.OrderReply==reply,"reply "+reply);
            if(reply is "object" or "refuse")Check(!s.R.Flanking && s.R.Wind>0 && s.C.Rival!.Role=="left","redistribution");
            if(reply=="delay"){s.Step(18,s.B);s.Trace("delay elapsed");Check(s.R.Flanking,"end delay");}
        }
        var loss=new Scene(4);loss.Threat();loss.Step();
        foreach(var t in new[]{loss.C,loss.M.Targets[3]})
        {
            t.X=loss.A.X+1;t.Z=loss.A.Z;loss.A.Rival!.Bonds[t.Rival!.PersistentId]=.35;
            loss.R.Bonds[t.Rival.PersistentId]=0;
            NpcBody.Strike(loss.M,t,500,0,false);t.Rival.React(loss.M,t,loss.P,500);
        }
        loss.Step(1,loss.B);loss.Trace("loss");
        Check(loss.A.Rival!.Losses.Count==2 && !loss.R.Flanking && loss.R.ReservedUntil<=loss.M.Time &&
            loss.R.PlanReason=="disband" && loss.R.Role=="independent","disband");
    }

    static void Resume()
    {
        foreach(string cause in new[]{"resume","blocked","unready","detour"})
        {
            var s=new Scene();s.Threat();s.Step();s.P.Arriving=true;
            s.Team.Index=1;s.Team.Until=0;
            if(cause=="blocked")s.M.Blocks.Add(new(16,10,4,4,4));
            if(cause=="detour")s.M.Blocks.Add(new(15,13,1,1,4));
            if(cause=="unready")s.B.Hp=40;
            for(int i=0;i<240 && s.R.ReturnReason=="";i++)s.Step(1,s.B);
            s.Trace(cause);
            Check(s.R.ReturnReason==(cause=="detour"?"resume":cause) && !s.R.Flanking,"review "+cause);
            var start=Waypoint.At(s.B);var destination=s.Team.Stops[1];
            for(int i=0;i<180;i++)
            {
                s.Step(1,s.B);
                if(i%30==0)s.Trace("post-review");
                Check(s.M.Paths.Free(Waypoint.At(s.B)),"crossed blocked terrain");
            }
            if(cause is "detour" or "resume")
                Check(Waypoint.At(s.B).Distance(destination)<start.Distance(destination)-2,"no progress "+cause);
            else Check(Waypoint.At(s.B)==start,"continued invalid task "+cause);
        }
        Npc203.Run();
    }

    static void Cover()
    {
        foreach(string cause in new[]{"cancel","destroy","direction"})
        {
            var branch=new Scene(2);branch.Threat(13);
            branch.A.Rival!.Traits=new(Risk:0,Courage:0);
            branch.M.Blocks.Add(new(17.7,19,.8,.5,4));
            branch.Step();var mind=branch.A.Rival;var old=mind.Goal;
            Check(mind.ReservedUntil>branch.M.Time,"no initial slot");
            if(cause=="cancel")branch.A.Condition=new NpcBody{State=Body.Unconscious,Clock=3};
            if(cause=="destroy")branch.M.Blocks.Clear();
            if(cause=="direction")branch.P.X=12;
            branch.Step(1,branch.A);branch.Trace(cause);
            Check(mind.ReservedUntil<=branch.M.Time || mind.Goal!=old && branch.M.Paths.Free(mind.Goal),"stale slot "+cause);
        }
        var s=new Scene(2);s.Threat(13);
        s.A.Rival!.Traits=new(Risk:0,Courage:0);
        s.B.X=15.42;s.B.Z=17.08;
        s.M.Blocks.Add(new(17.7,19,.8,.5,4));
        s.Step();s.Trace("slot");
        var r=s.A.Rival;
        Check(r.ReservedUntil>s.M.Time && s.R.ReservedUntil<=s.M.Time,"one slot");
        var goal=r.Goal;
        Check(s.M.Paths.Free(goal),"unreachable");
        var control=new Scene(2);control.Threat(13);
        control.A.Rival!.Traits=new(Risk:0,Courage:0);
        control.B.X=15.42;control.B.Z=17.08;
        control.M.Blocks.Add(new(17.7,19,.8,.5,4));
        control.Step(1,control.B);control.Trace("second claimant without reservation");
        Check(control.R.ReservedUntil>control.M.Time && control.R.Goal.Distance(goal)<1.5,"not competing");
        for(int i=0;i<110 && r.Mode!="cover";i++)s.Step(1,s.A);
        s.Trace("cover");
        Check(r.Mode=="cover" && Physics.Wall(s.M,s.A.X,s.A.Y,s.A.Z,s.P.X-s.A.X,
            s.P.EyeHeight-s.A.Y,s.P.Z-s.A.Z,1)<.999,"exposed");
        s.M.Blocks[0]=new(40,40,.8,.5,4);s.Step(1,s.A);s.Trace("moved");
        Check(r.ReservedUntil<=s.M.Time && r.Mode!="cover","moved cover");
        s.M.Blocks.Clear();s.P.X=22;s.Step(45,s.A);s.Trace("destroyed");
        Check(r.ReservedUntil<=s.M.Time && r.Mode!="cover","destroyed cover");
        var trapped=new Scene(1);trapped.Threat(13);var solo=trapped.A.Rival!;
        foreach(int side in new[]{-1,1})trapped.M.Blocks.Add(new(16+side,16,.5,3,4));
        trapped.M.Blocks.Add(new(16,15,2,.5,4));
        trapped.M.Blocks.Add(new(16,17,2,.5,.9));
        trapped.Step(120);trapped.Trace("no exit");
        Check(solo.ReservedUntil<=trapped.M.Time && solo.Mode!="cover" && !solo.Flanking,"unreachable cover");
    }

    static void Aid()
    {
        PatrolAidChecks.Run();PatrolAidCoverChecks.Run();
        var s=new Scene();NpcBody.Strike(s.M,s.B,18,3,false);
        int hp=s.B.Hp;s.Step(5,s.B);s.Trace("self");
        Check(s.R.AidTarget==s.B.Id,"self treatment");s.Step(120,s.B);
        Check(s.B.Hp>hp && s.R.Supplies!.Total("aid")==0,"self debit");
        s=new Scene();s.R.Supplies=new();NpcBody.Strike(s.M,s.A,18,3,false);hp=s.A.Hp;
        s.Step(90,s.B);Check(s.A.Hp==hp && s.R.AidTarget==null,"missing kit");
        s=new Scene();s.B.X=14.8;NpcBody.Strike(s.M,s.A,25,3,false);NpcBody.Strike(s.M,s.A,25,4,false);
        hp=s.A.Hp;Check(s.A.Condition!.Unconscious,"not down");s.Step(5,s.B);s.Trace("carry");
        Check(s.R.CarryTarget==s.A.Id && s.A.X==s.B.X && s.A.Z==s.B.Z && s.B.Z<16,"no carry");
        for(int i=0;i<180 && s.A.Condition.Unconscious;i++)s.Step();
        s.Step();s.Trace("awake");
        Check(s.A.Condition.Recovered && s.R.CarryTarget==null && s.A.Hp==hp,"wake");
        s=new Scene();s.B.X=14.8;NpcBody.Strike(s.M,s.A,18,3,false);s.Step(15,s.B);
        s.Trace("procedure before loss of medic");
        Check(s.R.AidProgress>0,"no assignment");
        s.C.Rival!.Preference=-1;s.C.Rival.Supplies=new();s.C.Rival.Supplies.Add(s.W.Locker!,"aid",1);
        NpcBody.Strike(s.M,s.B,500,0,false);s.Step(1,s.B);s.Step(35,s.C);s.Trace("substitute");
        Check(s.R.AidTarget==null && s.R.Supplies!.Total("aid")==1 && s.C.Rival.AidTarget==s.A.Id,"reassignment");
    }
}






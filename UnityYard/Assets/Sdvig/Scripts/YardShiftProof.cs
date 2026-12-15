using UnityEngine;

namespace Sdvig.Yard
{
    // Mixed shift. Tests/yard-orders.mjs is the operator walking over from the browser.
    public sealed partial class YardCoop
    {
        bool orderProof;
        long originalBank; int originalCredit, partnerId, waitingTile=-1, waitingRev;
        float nextTurn;

        void OrderConnected()
        {
            if (walk.Job==null) { Fail("missing order in state"); return; }
            if(connections==1)
            {
                originalId=self.id;
                originalBank=state.balance;
                originalCredit=state.me.credits;
                if(Station!=0 || walk.Job.number!=1 || state.me.joinedOrder!=1) Fail("checkpoint assignment");
                return;
            }
            if(step!="restart" || Station!=2 || walk.Job.Count!=1 || walk.Job.lines[0].startedBy!=partnerId ||
                self.id!=originalId || Vector3.Distance(beforeDrop,own.Position)>.02f || state.balance!=originalBank)
                Fail("restore in warehouse");
            else Advance("back at warehouse");
        }

        // Wait for acknowledgement of each revision, as in normal play.
        void TuneNext()
        {
            if(Time.unscaledTime<nextTurn || (waitingTile>=0 && Line.revisions[waitingTile]==waitingRev)) return;
            waitingTile=ConveyorGrid.Hint(Line.inlet,Line.cells).Tile;
            if(waitingTile<0){Fail("no hint for unsolved line");return;}
            waitingRev=Line.revisions[waitingTile];
            nextTurn=Time.unscaledTime+.175f;
            Activate(waitingTile);
        }

        void DriveOrder(Axes input)
        {
            float side=walk.West?-1:1, t=Time.unscaledTime-changed;
            var order=walk.Job;
            var partner=crew.Find(p=>p!=own);
            switch(step)
            {
                case "join":
                    if (partner==null || t<.7f) break;
                    partnerId=partner.Id;
                    OpenDispatch();
                    SelectLine(3);
                    ToggleGuide();
                    Advance("prepare third");
                    break;
                case "prepare third":
                    if(!Line.Ready) { TuneNext(); break; }
                    if(Line.tunedBy!=self.id){Fail("third operator");break;}
                    waitingTile=-1;
                    SelectLine(1);
                    Advance("both at checkpoint");
                    break;
                case "both at checkpoint":
                    if(!Line.Ready || t<.5f) break;
                    if(Line.tunedBy!=partnerId || Line.Running) { Fail("remote operator");break; }
                    StartCoroutine(Picture("shift-desk"));
                    Advance("release desk");
                    break;
                case "release desk":
                    if(t>.35f){CloseDispatch();Advance("main road");}
                    break;
                case "main road":
                    if(WalkTo(input,0,10)) Advance("front yard");
                    break;
                case "front yard":
                    if(WalkTo(input,0,21.04f)) Advance("yard station");
                    break;
                case "yard station":
                    if(WalkTo(input,-6.94f,21.04f))
                    {
                        if(Station!=1) { Fail("missing yard switch"); break; }
                        heading=82*side;
                        tilt=12;
                        Advance("meet operator");
                    }
                    break;
                case "meet operator":
                    if (partner==null || (partner.Position-own.Position).sqrMagnitude>10) break;
                    StartCoroutine(Picture("shift-meet"));
                    Advance("shared start");
                    break;
                case "shared start":
                    if(!order.lines[0].Running || t<.7f) break;
                    if(order.lines[0].startedBy!=partnerId) {Fail("browser start owner");break;}
                    heading=23*side;
                    tilt=17;
                    Advance("first started");
                    break;
                case "first started":
                    if(t<.75f)break;
                    StartCoroutine(Picture("shift-running"));
                    Advance("to road");
                    break;
                case "to road":
                    if(t>.2f && WalkTo(input,0,21.04f)) Advance("to crossing");
                    break;
                case "to crossing":
                    if(WalkTo(input,0,14.74f)) Advance("to depot");
                    break;
                case "to depot":
                    if(WalkTo(input,16,14.74f)) Advance("depot door");
                    break;
                case "depot door":
                    if(WalkTo(input,16,24.75f)) Advance("depot station");
                    break;
                case "depot station":
                    if(!WalkTo(input,13.13f,24.75f)) break;
                    if(Station!=2 || order.lines[1].Ready){Fail("unfinished warehouse line");break;}
                    beforeDrop=Local(self.x,self.y,self.z);
                    heading=-76*side;
                    tilt=14;
                    OpenDispatch();
                    StartCoroutine(Picture("shift-warehouse"));
                    Advance("restart");
                    break;
                case "back at warehouse":
                    if(t<1.6f || partner==null) break;
                    if(dispatch || partner.Id!=partnerId){Fail("stale dispatch on reconnect");break;}
                    OpenDispatch();
                    ToggleGuide();
                    Advance("finish second");
                    break;
                case "finish second":
                    if(!Line.Ready) { TuneNext(); break; }
                    if(Line.tunedBy!=self.id){Fail("local setup");break;}
                    Activate();
                    Advance("relay start");
                    break;
                case "relay start":
                    if(!Line.Running || t<.8f) break;
                    if(Line.startedBy!=self.id || state.balance!=originalBank){Fail("premature reward");break;}
                    StartCoroutine(Picture("shift-map"));
                    Advance("wait for third");
                    break;
                case "wait for third":
                    if(!order.Complete) break;
                    if(order.lines[2].startedBy!=partnerId || state.me.credits!=originalCredit+1 ||
                        state.balance!=originalBank+FactoryOrder.Reward){Fail("joint payment");break;}
                    StartCoroutine(Picture("shift-credit"));
                    Advance("new order");
                    break;
                case "new order":
                    if(order.number!=2) break;
                    if(Station!=2 || order.Count!=0 || state.me.joinedOrder!=2 || state.me.credits!=originalCredit+1 ||
                       state.balance!=originalBank+FactoryOrder.Reward) {Fail("renewal");break;}
                    CloseDispatch();
                    Debug.Log("[YardNet] PASS two operators, meet, restart, rotating locally, shared credit and renewal");
                    step="exit";
                    StartCoroutine(ReturnToSolo());
                    break;
            }
        }
    }
}

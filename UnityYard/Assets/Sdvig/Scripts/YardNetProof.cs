using System.Collections;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    // Tests/browser.mjs --yard --unity=... drives the other client. This path sends
    // normal input through the public socket and never moves a transform directly.
    public sealed partial class YardCoop
    {
        bool proof, examine, reached;
        int connections, originalId;
        float started, changed;
        Vector3 beforeDrop;
        string folder, step;
        void StartProof()
        {
            proof=true;
            orderProof=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-yardOrderNet")>=0;
            folder=Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"YardProof");
            directory=Path.Combine(folder,"Profiles");
            Directory.CreateDirectory(folder);
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=0;
            started=Time.unscaledTime;
            Advance("join");
        }

        void Advance(string name)
        {
            step=name;
            changed=Time.unscaledTime;
            Debug.Log("[YardNet] "+name);
        }

        void Fail(string reason)
        {
            if (step=="exit") return;
            step="exit";
            Debug.LogError("[YardNet] FAIL "+reason);
            Application.Quit(1);
        }

        void ProofWatch()
        {
            if (!Playing) Fail(error??"session ended unexpectedly");
            else if (Time.unscaledTime-started>(orderProof?170f:108f) || Time.unscaledTime-changed>(orderProof?42f:step=="gate"?28f:17f))
                Fail(step+" timeout at "+(self==null?"-":new Vector3(self.x,self.y,self.z).ToString("F3")));
        }

        void ProofConnected()
        {
            if (!proof) return;
            connections++;
            if(orderProof){ OrderConnected(); return; }
            if (connections==1)
            {
                originalId=self.id;
                if (round.round==2)
                {
                    if (Mathf.Abs(self.y-2.371f)>.02f || Done()!=0 || !own.Jacket || own.Backpack || own.IsForeman ||
                        !walk.supply.Open || round.supply.revision!=3) Fail("upper deck, case and outfit on relaunch");
                    else Advance("relaunch");
                }
            }
            else
            {
                if (step!="drop" || originalId!=self.id || Done()!=2 || !own.Jacket || own.Backpack || own.IsForeman ||
                    !walk.supply.Open || round.supply.revision!=3 ||
                    Vector3.Distance(beforeDrop,own.Position)>.015f || round.points[1].by!=self.id)
                    Fail("identity, position or inspection lost");
                else Advance("resumed");
            }
        }

        IEnumerator Picture(string name)
        {
            yield return new WaitForEndOfFrame();
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            if (!shot) { Fail("capture "+name); yield break; }
            var bytes=shot.EncodeToPNG();
            if (bytes.Length<shot.width*shot.height/14) Fail("empty "+name);
            else File.WriteAllBytes(Path.Combine(folder,"net-"+name+".png"),bytes);
            Destroy(shot);
        }

        bool WalkTo(Axes input,float x,float z)
        {
            var delta=new Vector2((walk.West?-x:x)-(self.x-site.startX),z-(site.startZ-self.z));
            float d=delta.magnitude;
            if (d<.028f) return !self.moving;
            heading=Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
            input.run=d>1.5f;
            input.forward=Mathf.Min(1,d*1.55f);
            return false;
        }

        void DriveProof(Axes input)
        {
            if(orderProof){ DriveOrder(input); return; }
            float side=walk.West?-1:1;
            float t=Time.unscaledTime-changed;
            switch (step)
            {
                case "join":
                    if (crew.Count==2 && t>.7f)
                    {
                        var partner=crew.Find(p=>p!=own);
                        if (!own.Jacket || !own.Backpack || partner.Jacket || !partner.Backpack ||
                            !own.IsForeman || !partner.IsForeman || !supplies) Fail("independent starting outfits");
                        else Advance("meet");
                    }
                    break;
                case "meet":
                    if (WalkTo(input,1.25f,6f))
                    {
                        heading=-168f*side;
                        tilt=12f;
                        CommandToServer("wave");
                        Advance("wave");
                    }
                    break;
                case "wave":
                    if (own.Motion=="wave" && t>.76f)
                    {
                        StartCoroutine(Picture("meeting"));
                        Advance("watch");
                    }
                    break;
                case "watch":
                    if (t>1.1f)
                    {
                        ChangeClothes(true);
                        ChangeClothes(false);
                        ChangeWorker();
                        Advance("outfit");
                    }
                    break;
                case "outfit":
                    if (!own.Jacket && !own.Backpack && !own.IsForeman && t>.65f)
                    {
                        help=true;
                        StartCoroutine(Picture("outfit"));
                        Advance("coat");
                    }
                    break;
                case "coat":
                    if (t>.4f)
                    {
                        help=false;
                        ChangeClothes(true);
                        heading=0;
                        tilt=9f;
                        Advance("gate");
                    }
                    break;
                case "gate":
                    if (round.points[0].by!=0 && round.points[0].by!=self.id)
                    {
                        StartCoroutine(Picture("gate"));
                        Advance("apron");
                    }
                    break;
                case "apron":
                    if (WalkTo(input,1.25f,14.74f)) Advance("box");
                    break;
                case "box":
                    if (WalkTo(input,-3.47f,17.35f))
                    {
                        if (!AtCase || !walk.supply.Open || round.supply.revision!=1)
                        { Fail("browser opened case"); break; }
                        examine=true;
                        UseCase();
                        Advance("close");
                    }
                    break;
                case "close":
                    if (!walk.supply.Open && round.supply.revision==2 && t>.82f)
                    {
                        if (!walk.supply.Inspecting || own.Visible) { Fail("closed lid close-up"); break; }
                        UseCase();
                        Advance("open");
                    }
                    break;
                case "open":
                    if (!reached && walk.supply.Reaching && walk.supply.Progress is >.4f and <.65f)
                    {
                        if (own.Visible || walk.hands.gameObject.activeSelf || !walk.supply.Inspecting)
                        { Fail("hand during lid motion"); break; }
                        reached=true;
                        StartCoroutine(Picture("reach"));
                    }
                    if (walk.supply.Open && round.supply.revision==3 && t>.86f)
                    {
                        if (!reached || walk.supply.Reaching || !walk.supply.Inspecting || own.Visible || walk.hands.gameObject.activeSelf)
                        { Fail("case close-up"); break; }
                        StartCoroutine(Picture("supply"));
                        Advance("compare");
                    }
                    break;
                case "compare":
                    if (t>.22f && walk.supply.Metal) walk.ChangeArt();
                    if (t>.38f)
                    {
                        if (!walk.supply.Open || walk.supply.Lamps!=round.supply.lamps || walk.supply.Bolts!=round.supply.bolts)
                        { Fail("contents after replacing case"); break; }
                        StartCoroutine(Picture("supply-stock"));
                        Advance("supplyDone");
                    }
                    break;
                case "supplyDone":
                    if (t>.22f)
                    {
                        examine=false;
                        walk.ChangeArt();
                        Advance("return");
                    }
                    break;
                case "return":
                    if (WalkTo(input,1.25f,14.74f)) Advance("east");
                    break;
                case "east":
                    if (WalkTo(input,16,14.74f)) Advance("warehouse");
                    break;
                case "warehouse":
                    if (WalkTo(input,16,27.06f)) Advance(walk.West?"rear":"markDepot");
                    break;
                case "rear":
                    if (WalkTo(input,17,30.05f)) Advance("rearDoor");
                    break;
                case "rearDoor":
                    if (WalkTo(input,17,35.05f)) Advance("desk");
                    break;
                case "desk":
                    if (WalkTo(input,21.92f,35.05f)) Advance("markDepot");
                    break;
                case "markDepot":
                    {
                        if (Nearby()?.id!=2) { Fail("warehouse prompt"); break; }
                        CommandToServer("inspect",2);
                        heading=walk.West?-91:0;
                        tilt=7f;
                        Advance("depot");
                    }
                    break;
                case "depot":
                    if (t>.4f && round.points[1].by==self.id)
                    {
                        beforeDrop=own.Position;
                        StartCoroutine(Picture("depot"));
                        Advance("drop");
                    }
                    break;
                case "resumed":
                    if (t>.6f && crew.Count==2)
                    {
                        firstPerson=true;
                        heading=walk.West?-91f:-128f;
                        tilt=4f;
                        Advance("eyes");
                    }
                    break;
                case "eyes":
                    if (t>.35f)
                    {
                        if (own.Visible || !walk.hands.gloves.isVisible || !walk.hands.sleeves.enabled) Fail("first-person mesh");
                        StartCoroutine(Picture("reconnect"));
                        Advance(walk.West?"doorway":"south");
                    }
                    break;
                case "doorway":
                    if (t>.2f && WalkTo(input,23.19f,33.87f)) Advance("lane");
                    break;
                case "lane":
                    if (WalkTo(input,23.19f,20.15f)) Advance("pipe");
                    break;
                case "pipe":
                    if (WalkTo(input,22.13f,18.16f)) Advance("south");
                    break;
                case "south":
                    if (t>.2f && WalkTo(input,walk.West?22.13f:16,14.74f))
                    {
                        firstPerson=false;
                        Advance("west");
                    }
                    break;
                case "west":
                    if (WalkTo(input,1.65f,14.74f)) Advance("threshold");
                    break;
                case "threshold":
                    if (WalkTo(input,1.65f,25.72f))
                    {
                        firstPerson=true;
                        tilt=12;
                        heading=-30*side;
                        ToggleHud();
                        Advance("entrance");
                    }
                    break;
                case "entrance":
                    if (t>.48f)
                    {
                        var partner=crew.Find(p=>p!=own);
                        if (partner==null || partner.Area!="Ворота" || partner.Jacket || !partner.Backpack || !partner.IsForeman)
                        { Fail("partner outfit after reconnect in gate"); break; }
                        StartCoroutine(Picture("entrance"));
                        Advance("shop");
                    }
                    break;
                case "shop":
                    if (WalkTo(input,1.65f,33.06f))
                    {
                        heading=54f*side;
                        tilt=5f;
                        firstPerson=true;
                        Advance("aisle");
                    }
                    break;
                case "aisle":
                    if (t>.4f)
                    {
                        StartCoroutine(Picture("aisle"));
                        Advance("turn");
                    }
                    break;
                case "turn":
                    if (t>.2f && hidden) ToggleHud();
                    if (t>.2f && WalkTo(input,6.4f,33.06f))
                    {
                        heading=0;
                        tilt=0;
                        firstPerson=false;
                        Advance("stairs");
                    }
                    break;
                case "stairs":
                    if (t>.55f && WalkTo(input,6.4f,38.9f))
                    {
                        if (Mathf.Abs(self.y-2.371f)>.02f || Nearby()?.id!=3) { Fail("stairs prompt"); break; }
                        CommandToServer("inspect",3);
                        heading=-161f*side;
                        tilt=17f;
                        Advance("landing");
                    }
                    break;
                case "landing":
                    if (Done()==3 && t>.6f)
                    {
                        if (round.points[2].by!=self.id || own.Area!="Площадка") Fail("upper mark owner or area");
                        StartCoroutine(Picture("landing"));
                        Advance("next");
                    }
                    break;
                case "next":
                    if (round.round==2 && Done()==0)
                    {
                        Debug.Log("[YardNet] PASS Unity and browser, restart, upstairs and new round");
                        Application.Quit(0);
                        step="exit";
                    }
                    break;
                case "relaunch":
                    if (crew.Count==2 && t>1f)
                    {
                        Debug.Log("[YardNet] PASS fresh process restored upper deck");
                        step="exit";
                        StartCoroutine(ReturnToSolo());
                    }
                    break;
            }
        }

        IEnumerator ReturnToSolo()
        {
            yield return null;
            Leave();
            yield return null;
            if (Playing || !walk.worker.isActiveAndEnabled || !GetComponent<CharacterController>().enabled ||
                FindObjectsByType<YardWorker>(FindObjectsSortMode.None).Length!=1 ||
                !walk.worker.jacket.enabled || !walk.worker.backpack.enabled || walk.hands.gameObject.activeSelf)
            {
                Debug.LogError("[YardNet] FAIL restoring offline worker");
                Application.Quit(1);
                yield break;
            }
            Debug.Log("[YardNet] PASS restored the offline worker and camera");
            Application.Quit(0);
        }
    }
}

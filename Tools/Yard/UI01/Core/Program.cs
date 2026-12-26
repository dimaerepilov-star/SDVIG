using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;

namespace Sdvig.Yard
{
    // Standalone tests exercise the production resolver and file transactions. Unity serialization is tested in-player.
    static class JsonUtility
    {
        static readonly JsonSerializerOptions options=new JsonSerializerOptions{IncludeFields=true};
        internal static string ToJson(object value,bool pretty)=>JsonSerializer.Serialize(value,options);
        internal static T FromJson<T>(string json)=>JsonSerializer.Deserialize<T>(json,options);
    }
    static class Program
    {
        static void Check(bool ok,string name)
        {
            if(!ok)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        static void Matrix()
        {
            string[] contexts="field pack care map base report orders bench rack hub dispatch lines modal menu".Split();
            int total=0;
            foreach(var b in new YardControls(null).Current.bindings)
            {
                var controls=new YardControls(null);
                var draft=controls.Draft();
                YardControls.Bind(draft,b.id,1,"Alt+Mouse6",true);
                controls.Apply(draft);
                bool seen=false;
                foreach(var context in contexts)
                {
                    controls.Feed(context,0);controls.Feed(context,1,b.primary.Split('+'));
                    bool first=controls.Down(b.id);
                    controls.Feed(context,2);controls.Feed(context,3,"Alt","Mouse6");
                    if(first!=controls.Down(b.id))throw new Exception(context+" "+b.id);
                    if(first){seen=true;total++;}
                }
                Check(seen,"both slots "+b.id);
            }
            Console.WriteLine("Resolved command/context pairs "+total);
        }
        static void RejectWheel(Action action,string name)
        {
            try {action();}
            catch(InvalidOperationException ex) when(ex.Message.Contains("Прокрутку"))
            {Check(true,name);return;}
            throw new Exception(name);
        }
        static void Regression(string root)
        {
            var c=new YardControls(null);
            var p=c.Draft();
            var interact=p.bindings.Single(b=>b.id=="interact");
            var reload=p.bindings.Single(b=>b.id=="reload");
            YardControls.Bind(p,"interact",0,"Mouse3");
            YardControls.Bind(p,"reload",0,"F");
            YardControls.Bind(p,"reload",1,"Mouse5");
            YardControls.SetMode(interact,"Toggle");
            p.dbl=.8f;
            string before=JsonUtility.ToJson(p,false);
            Check(YardControls.Reset(p,"interact")?.Contains(reload.title)==true &&
                JsonUtility.ToJson(p,false)==before,"reset one cancel atomic");
            Check(YardControls.Reset(p,category:interact.category)?.Contains(reload.title)==true &&
                JsonUtility.ToJson(p,false)==before,"reset category cancel atomic");
            var single=p.Clone();
            YardControls.Reset(single,"interact",replace:true);
            Check(single.bindings.Single(b=>b.id=="interact").primary=="F" &&
                single.bindings.Single(b=>b.id=="reload").primary=="" &&
                single.bindings.Single(b=>b.id=="reload").secondary=="Mouse5","reset one explicit replace");
            YardControls.Reset(p,category:interact.category,replace:true);
            Check(interact.primary=="F" && interact.mode=="Press" && reload.primary=="" &&
                reload.secondary=="Mouse5" && p.dbl==.8f,"reset category explicit replace");
            Check(YardControls.Reset(p)==null && JsonUtility.ToJson(p,false)==JsonUtility.ToJson(c.Draft(),false),"reset all");
            string export=Path.Combine(root,"wheel.json");
            c.Export(export);
            foreach(string wheel in new[]{"WheelUp","Ctrl+WheelDown"})
            foreach(int slot in new[]{0,1})
            {
                var d=c.Draft();
                var b=d.bindings.Single(x=>x.id=="interact");
                YardControls.SetMode(b,"Hold");
                RejectWheel(()=>YardControls.Bind(d,b.id,slot,wheel,true),"reject bind "+slot+" "+wheel);
                YardControls.SetMode(b,"Press");
                YardControls.Bind(d,b.id,slot,wheel);
                RejectWheel(()=>YardControls.SetMode(b,"Hold"),"reject mode "+slot+" "+wheel);
                Check(b.mode=="Press","mode remains press");
                b.mode="Hold";
                RejectWheel(()=>c.Apply(d),"reject apply "+slot+" "+wheel);
                string invalid=Path.Combine(root,"invalid-wheel.json");
                File.WriteAllText(invalid,File.ReadAllText(export).Replace(
                    JsonUtility.ToJson(c.Current.bindings.Single(x=>x.id==b.id),false),JsonUtility.ToJson(b,false)));
                RejectWheel(()=>c.Preview(invalid,out _),"reject import "+slot+" "+wheel);
                Check(c.Hint("interact")=="F","invalid operation leaves profile unchanged");
            }
            YardControls.Bind(p,"interact",0,"Ctrl+G");
            YardControls.Bind(p,"reload",0,"Alt+G");
            c.Apply(p);
            c.Feed("field",1,"Ctrl","Alt","G","W","Shift");
            Check(!c.Down("interact") && !c.Down("reload") && c.Held("forward") && c.Held("run"),"tie suppresses only ambiguous key");
            c.Feed("field",2);c.Feed("field",3,"Ctrl","G");
            Check(c.Down("interact") && !c.Down("reload"),"Ctrl+G alone");
            c.Feed("field",4);c.Feed("field",5,"Alt","G");
            Check(!c.Down("interact") && c.Down("reload"),"Alt+G alone");
            YardControls.Bind(p,"drag",0,"Ctrl+Alt+G");
            c.Apply(p);
            c.Feed("field",6);c.Feed("field",7,"Ctrl","Alt","G");
            Check(c.Down("drag") && !c.Down("interact") && !c.Down("reload"),"explicit longer chord");
            foreach(string mode in new[]{"Press","Toggle","Hold","Double"})
            {
                var d=c.Draft();
                YardControls.SetMode(d.bindings.Single(b=>b.id=="forward"),mode);
                c.Apply(d);
                c.Feed("field",10);c.Feed("field",11,"W");
                if(mode=="Double"){c.Feed("field",11.1f);c.Feed("field",11.2f,"W");}
                c.Feed("field",11.5f,"W");
                Check(c.Held("forward"),mode+" active before focus loss");
                c.Cancel();c.Feed("blocked",12,"W","R","F10");
                Check(!c.Held("forward") && !c.Down("reload") && !c.Down("settings"),mode+" blocked");
                c.Feed("field",13,"W","R","F10");c.Feed("field",14,"W");
                Check(!c.Held("forward") && !c.Down("forward"),mode+" release required after focus");
            }
        }
        static void Main(string[] args)
        {
            Matrix();
            string root=Path.GetFullPath(args.Single());
            if(Directory.Exists(root))throw new IOException("Use a new isolated folder");
            Directory.CreateDirectory(root);
            Regression(root);
            string legacy=Path.Combine(root,"profile.json");
            File.WriteAllText(legacy,"legacy sentinel");
            var c=new YardControls(root);
            c.Feed("field",0,"F","LeftShift");
            Check(c.Down(KeyCode.F) && c.Held("run"),"F + Shift");
            c.Feed("pack",1,"F");
            Check(!c.Down("interact") && !c.Held("interact"),"context quarantine");
            c.Feed("pack",2,"R");
            Check(c.Down("rotate") && !c.Down("reload"),"pack R");
            c.Cancel();c.Feed("field",3,"R");
            Check(!c.Down("reload"),"focus quarantine");
            c.Feed("field",4);c.Feed("field",5,"R");
            Check(c.Down("reload"),"field R after release");
            var d=c.Draft();
            YardControls.Bind(d,"interact",0,"Mouse3");
            YardControls.Bind(d,"interact",1,"Ctrl+G");
            Check(YardControls.Bind(d,"reload",1,"Mouse3")!=null && d.bindings.Single(b=>b.id=="reload").secondary=="","conflict cancel");
            YardControls.Bind(d,"reload",1,"Mouse3",true);
            Check(d.bindings.Single(b=>b.id=="interact").primary=="","replace single slot");
            YardControls.Reset(d,"reload");
            YardControls.Bind(d,"interact",0,"Mouse3");
            c.Apply(d);
            c=new YardControls(root);
            Check(c.Hint(KeyCode.F)=="Mouse 4 / Ctrl+G","restart hint");
            c.Feed("field",5,"F");Check(!c.Down("interact"),"old key removed");
            c.Feed("field",6,"Mouse3");Check(c.Down("interact"),"mouse side");
            c.Feed("field",7,"LeftControl","G");Check(c.Down("interact"),"Ctrl+G");
            string transfer=Path.Combine(root,"portable.json");
            c.Export(transfer);c.Create("Test",false);
            var incoming=c.Preview(transfer,out var diff);
            Check(diff.Contains("Mouse 4") && c.Hint("interact")=="F","preview cancel");
            c.Apply(incoming);c.Restore();
            Check(c.Hint("interact")=="F" && c.Names.Length==2,"backup restore");
            c.Rename("Test 2");c.Create("Copy",true);c.Select("Основной");
            Check(c.Hint("interact").Contains("Mouse 4") && File.ReadAllText(legacy)=="legacy sentinel","independent profiles and untouched legacy");
            var bad=Path.Combine(root,"bad.json");
            File.WriteAllText(bad,File.ReadAllText(transfer).Replace("\"schema\":1","\"schema\":2"));
            try {c.Preview(bad,out _);throw new Exception("accepted bad version");}catch(InvalidDataException){}
            Check(c.Hint("interact").Contains("Mouse 4"),"bad version unchanged");
            foreach(string k in new[]{"Mouse2","Mouse4","Mouse5","Mouse6","WheelUp","WheelDown","Shift+G","Alt+G","K+G"})
            {
                d=c.Draft();YardControls.Bind(d,"interact",0,k,true);c.Apply(d);
                c.Feed("field",8);c.Feed("field",9,k.Split('+'));Check(c.Down("interact"),k);
            }
            c.Feed("field",9.1f);c.Feed("field",9.2f,"K");
            Check(!c.Down("orders"),"wait for chord before opening orders");
            c.Feed("field",9.3f,"K","G");
            Check(c.Down("interact") && !c.Down("orders"),"chord consumes prefix");
            c.Feed("field",9.4f);
            Check(!c.Down("orders"),"prefix release consumed");
            c.Feed("field",9.5f,"K");c.Feed("field",9.6f);
            Check(c.Down("orders"),"standalone prefix still works");
            foreach(float interval in new[]{.2f,.6f})
            foreach(string mode in new[]{"Hold","Double","Toggle"})
            {
                d=c.Draft();d.hold=d.dbl=interval;
                YardControls.Bind(d,"interact",0,"Mouse3");
                d.bindings.Single(b=>b.id=="interact").mode=mode;c.Apply(d);
                c=new YardControls(root);
                c.Feed("field",10,"Mouse3");
                Check(c.Down("interact")== (mode=="Toggle"),mode+" first "+interval);
                c.Feed("field",10+interval/2,"Mouse3");
                Check(!c.Down("interact"),mode+" no repeat");
                if(mode=="Hold")c.Feed("field",10+interval+.01f,"Mouse3");
                else {c.Feed("field",10+interval*.6f);c.Feed("field",10+interval*.8f,"Mouse3");}
                Check(c.Held("interact")== (mode!="Toggle"),mode+" final "+interval);
                c.Feed("field",12);Check(!c.Held("interact"),mode+" release");
            }
        }
    }
}

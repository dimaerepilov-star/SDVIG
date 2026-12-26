using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class YardControls
    {
        // PlayerProfile schema 1 remains the owner of sound and camera. This sidecar never rewrites it.
        [Serializable] sealed class Library
        {
            public int schema;
            public string active;
            public Profile[] profiles;
        }
        [Serializable] sealed class Transfer
        {
            public int schema;
            public string category;
            public float hold,dbl;
            public Binding[] bindings;
        }
        Library library;
        internal string Folder {get;}
        internal string Error {get;private set;}
        internal Profile Current=>library.profiles.Single(p=>p.name==library.active);
        internal string[] Names=>library.profiles.Select(p=>p.name).ToArray();
        internal Profile Draft()=>Current.Clone();
        string FileName=>Path.Combine(Folder,"controls.json");
        string Backup=>FileName+".bak";
        internal YardControls(string folder)
        {
            Folder=folder;
            var initial=new Profile{bindings=Defaults()};
            library=new Library{schema=1,active=initial.name,profiles=new[]{initial}};
            if(string.IsNullOrEmpty(folder) || !File.Exists(FileName))return;
            try {library=Load(FileName);}
            catch(Exception){Error="Профили повреждены. Восстановите резервную копию.";}
        }
        static void Require(bool ok)
        {
            if(!ok)throw new InvalidDataException("Проверьте версию, назначения и значения профиля.");
        }
        static void Validate(Profile p)
        {
            // Upgrade complete UI-02 and UI-03 profiles only. Never repair arbitrary missing bindings.
            int previous=Array.FindIndex(commands,c=>c.initial.id=="use1");
            if(p?.bindings!=null && (p.bindings.Length==previous || p.bindings.Length==previous-4 || p.bindings.Length==previous+10 ||
                p.bindings.Length==Array.FindIndex(commands,c=>c.initial.id=="atlasMark")) &&
                p.bindings.All(b=>b!=null && b.id!=null && commands.Take(p.bindings.Length).Any(c=>c.initial.id==b.id)))
            {
                var added=Defaults().Skip(p.bindings.Length).ToArray();
                foreach(var b in added)
                    if(p.bindings.Any(old=>Overlap(old.id,b.id) && (old.primary==b.primary || old.secondary==b.primary)))
                        b.primary="";
                p.bindings=p.bindings.Concat(added).ToArray();
            }
            if(p!=null)
            {
                p.camera??=new Camera03();
                p.hud??=new HudLayout.Data();
                Require(p.camera.Valid && p.hud.Valid());
                Require(p.sensitivity06 is >=1 and <=100 && p.local06 is >=0 and <=100 && p.receive06 is >=0 and <=100 &&
                    p.level06 is >=0 and <=2 && p.first06 is >=0 and <6 && p.dynamics06 is >=0 and <=2);
            }
            Require(p!=null && !string.IsNullOrWhiteSpace(p.name) && p.name.Length<=40 && p.name==p.name.Trim() &&
                !p.name.Any(char.IsControl) && p.favorites!=null && p.favorites.All(x=>x!=null && x.Length<=200) &&
                p.hold>=.05f && p.hold<=5 && p.dbl>=.05f && p.dbl<=5 &&
                p.ui>=75 && p.ui<=150 && p.text>=80 && p.text<=200 && p.hints>=75 && p.hints<=175 &&
                p.cursor>=75 && p.cursor<=200 && p.density>=0 && p.density<=2 &&
                p.bindings?.Length==commands.Length);
            var ids=new HashSet<string>();
            var slots=new HashSet<string>();
            foreach(var b in p.bindings)
            {
                Require(b!=null && b.id!=null && byId.ContainsKey(b.id) && ids.Add(b.id) &&
                    (b.mode=="Press" || b.mode=="Double" || b.mode=="Hold" || b.mode=="Toggle"));
                var c=byId[b.id];
                b.title=c.initial.title;b.category=c.initial.category;
                Check(b.primary);Check(b.secondary);
                void Check(string chord)
                {
                    Require(chord!=null && chord.Length<=120 && Canonical(chord)==chord);
                    if(chord=="")return;
                    CheckMode(b.mode,chord);
                    foreach(var context in c.contexts)Require(slots.Add(context+":"+chord));
                }
            }
        }
        static void Validate(Library data)
        {
            Require(data!=null && data.schema==1 && data.profiles!=null);
            foreach(var p in data.profiles)Validate(p);
            Require(data.profiles.Any(p=>p.name==data.active) &&
                data.profiles.Select(p=>p.name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==data.profiles.Length);
        }
        const int Limit=4*1024*1024;
        static T Read<T>(string file)
        {
            Require(Path.IsPathRooted(file) && (file.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".json.bak",StringComparison.OrdinalIgnoreCase)));
            Require(new FileInfo(file).Length<=Limit);
            return JsonUtility.FromJson<T>(File.ReadAllText(file));
        }
        static Library Load(string file)
        {
            var data=Read<Library>(file);
            Validate(data);
            return data;
        }
        static void Write(string file,object value,string backup=null)
        {
            Require(Path.IsPathRooted(file) && file.EndsWith(".json",StringComparison.OrdinalIgnoreCase));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,JsonUtility.ToJson(value,true));
                Require(new FileInfo(temp).Length<=Limit);
                if(backup!=null && File.Exists(file))File.Replace(temp,file,backup);
                else File.Move(temp,file);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
        void Commit(string active,Profile[] profiles,bool restoring=false)
        {
            var next=new Library{schema=1,active=active,profiles=profiles};
            Validate(next);
            if(!string.IsNullOrEmpty(Folder))
            {
                Require(Error==null || restoring);
                if(!restoring && !File.Exists(FileName))Write(FileName,library);
                Write(FileName,next,restoring?FileName+".before-restore":Backup);
            }
            library=next;Error=null;Cancel();
        }
        internal void Apply(Profile draft)
        {
            Require(draft.name==Current.name);
            var next=draft.Clone();
            Commit(next.name,library.profiles.Select(p=>p.name==next.name?next:p).ToArray());
        }
        internal void Select(string name)=>Commit(name,library.profiles);
        internal void Create(string name,bool copy)
        {
            var p=copy?Draft():new Profile{bindings=Defaults()};
            p.name=name.Trim();
            Commit(p.name,library.profiles.Concat(new[]{p}).ToArray());
        }
        internal void Rename(string name)
        {
            var next=Draft();
            next.name=name.Trim();
            Commit(next.name,library.profiles.Select(p=>p.name==library.active?next:p).ToArray());
        }
        internal void Restore()
        {
            Require(!string.IsNullOrEmpty(Folder));
            var previous=Load(Backup);
            Commit(previous.active,previous.profiles,true);
        }
        internal void Export(string file)
        {
            var p=Current;
            Require(!File.Exists(file) && (string.IsNullOrEmpty(Folder) ||
                !string.Equals(Path.GetFullPath(file),Path.GetFullPath(FileName),StringComparison.OrdinalIgnoreCase)));
            Write(file,new Transfer{schema=1,category="controls",bindings=p.bindings,hold=p.hold,dbl=p.dbl});
        }
        internal Profile Preview(string file,out string diff)
        {
            var incoming=Read<Transfer>(file);
            Require(incoming!=null && incoming.schema==1 && incoming.category=="controls");
            var p=Draft();
            p.bindings=incoming.bindings;p.hold=incoming.hold;p.dbl=incoming.dbl;
            Validate(p);
            p.bindings=commands.Select(c=>p.bindings.Single(b=>b.id==c.initial.id)).ToArray();
            var lines=new List<string>();
            foreach(var b in p.bindings)
            {
                var old=Array.Find(Current.bindings,x=>x.id==b.id);
                if(old.primary!=b.primary || old.secondary!=b.secondary || old.mode!=b.mode)
                    lines.Add(b.title+"  "+Describe(old)+" → "+Describe(b));
            }
            if(p.hold!=Current.hold)lines.Add($"Удержание  {Current.hold} → {p.hold} с");
            if(p.dbl!=Current.dbl)lines.Add($"Двойное нажатие  {Current.dbl} → {p.dbl} с");
            diff=lines.Count==0?"Назначения совпадают":string.Join("\n",lines);
            return p;
        }
        static string Describe(Binding b)=>Label(b.primary)+" / "+Label(b.secondary)+" ("+b.mode+")";
    }
}


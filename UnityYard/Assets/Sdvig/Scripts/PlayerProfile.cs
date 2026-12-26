using System;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class YardMix
    {
        [Serializable] sealed class Profile
        {
            public int schema;
            public int[] levels;
            public bool muted;
            public int motion;
        }
        internal string ProfilePath { get; private set; }
        internal string ProfileError { get; private set; }
        internal bool Portable { get; private set; }
        bool Redirected,invalid;
        internal string Folder=>Path.GetDirectoryName(ProfilePath);

        void ConfigureProfile()
        {
            var args=System.Environment.GetCommandLineArgs();
            int root=Array.IndexOf(args,"--settings-root");
            Redirected=root>=0 && root+1<args.Length && Path.IsPathRooted(args[root+1]);
            if(isolated && !(Redirected && Array.IndexOf(args,"-yardProfileProof")>=0))return;
            Portable=Array.IndexOf(args,"--portable")>=0;
            var folder=Portable?Path.GetFullPath(Path.Combine(Application.dataPath,"..","PortableSettings")):
                Path.Combine(Redirected?args[root+1]:Application.persistentDataPath,"Settings");
            ProfilePath=Path.Combine(folder,"profile.json");
            invalid=File.Exists(ProfilePath);
            Application.logMessageReceived+=PlayerFeedback.Record;
        }

        internal void Export(string file)
        {
            if(ProfilePath==null || !Path.IsPathRooted(file) || !file.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException();
            WriteProfile(file,new Profile{schema=1,levels=values,muted=Silent,motion=CameraMotion});
        }

        static void WriteProfile(string file,Profile data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,JsonUtility.ToJson(data,true));
                if(File.Exists(file))File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }

        Profile ReadProfile(string file)
        {
            if(ProfilePath==null || !Path.IsPathRooted(file) || new FileInfo(file).Length>4096)throw new InvalidDataException();
            var data=JsonUtility.FromJson<Profile>(File.ReadAllText(file));
            if(data==null || data.schema!=1 || (data.levels?.Length!=values.Length && data.levels?.Length!=4) ||
                Array.Exists(data.levels,n=>n<0 || n>100) || data.motion<0 || data.motion>100)
                throw new InvalidDataException();
            if(data.levels.Length==4)
            {
                Array.Resize(ref data.levels,values.Length);
                data.levels[(int)Bus.Music]=100;
            }
            return data;
        }

        internal Action PreviewProfile(string file,string[] channels,out string diff)
        {
            var next=ReadProfile(file);
            var lines=new System.Collections.Generic.List<string>();
            for(int i=0;i<values.Length;i++)
                if(values[i]!=next.levels[i])lines.Add($"{channels[i]}  {values[i]} → {next.levels[i]} %");
            if(CameraMotion!=next.motion)lines.Add($"Тряска камеры  {CameraMotion} → {next.motion} %");
            if(Silent!=next.muted)lines.Add(next.muted?"Отключить звук":"Включить звук");
            diff=lines.Count==0?"Настройки совпадают":string.Join("\n",lines);
            return ()=>{
                if(File.Exists(ProfilePath))File.Copy(ProfilePath,ProfilePath+".bak",true);
                else WriteProfile(ProfilePath+".bak",new Profile{schema=1,levels=values,muted=Silent,motion=CameraMotion});
                WriteProfile(ProfilePath,next);
                ApplyProfile(next);
            };
        }

        internal void Import(string file)=>ApplyProfile(ReadProfile(file));

        void ApplyProfile(Profile data)
        {
            data.levels.CopyTo(values,0);
            CameraMotion=data.motion;
            Silent=data.muted;
            Apply();
            invalid=false;
            ProfileError=null;
        }

        public void Save()
        {
            if(ProfilePath==null || invalid)return;
            try { Directory.CreateDirectory(Folder);Export(ProfilePath);ProfileError=null; }
            catch(Exception) { ProfileError="Не удалось сохранить настройки. Проверьте права на папку."; }
        }
    }
}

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
            var data=new Profile{schema=1,levels=values,muted=Silent,motion=CameraMotion};
            var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,JsonUtility.ToJson(data,true));
                if(File.Exists(file))File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }

        internal void Import(string file)
        {
            if(ProfilePath==null || !Path.IsPathRooted(file) || new FileInfo(file).Length>4096)throw new InvalidDataException();
            var data=JsonUtility.FromJson<Profile>(File.ReadAllText(file));
            if(data==null || data.schema!=1 || data.levels?.Length!=values.Length ||
                Array.Exists(data.levels,n=>n<0 || n>100) || data.motion<0 || data.motion>100)
                throw new InvalidDataException();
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

    public sealed partial class YardCoop
    {
        string transferFile;
        void ProfileMenu(float x,float y)
        {
            var mix=walk.Mix;
            Text(x,y+120,570,51,"Профиль настроек",30,Paper);
            if(mix.ProfilePath==null)return;
            Text(x,y+193,570,36,mix.Portable?"Переносимый режим • рядом с игрой":"Профиль Windows",18,Amber);
            Text(x,y+239,570,36,"Для переносимого режима запустите игру с --portable",16,Subtle);
            Text(x,y+302,570,36,"Файл для обмена настройками (.json)",17,Paper);
            transferFile=Entry(new Rect(x,y+346,570,44),"transfer",transferFile??Path.Combine(mix.Folder,"export.json"),500);
            try
            {
                if(Button(new Rect(x,y+408,278,44),"Экспортировать"))
                {
                    Directory.CreateDirectory(mix.Folder);
                    if(File.Exists(transferFile)) { error="Файл уже есть. Укажите новое имя.";return; }
                    mix.Export(transferFile);
                    error="Настройки экспортированы.";
                }
                if(Button(new Rect(x+292,y+408,278,44),"Импортировать",true))
                {
                    mix.Import(transferFile);
                    if(walk.Muted!=mix.Silent)walk.ToggleSound();
                    mix.Save();
                    error=mix.ProfileError??"Настройки применены и сохранены.";
                }
            }
            catch(Exception) { error="Проверьте полный путь, права и формат файла настроек."; }
        }
    }
}

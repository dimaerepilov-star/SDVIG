using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    public sealed partial class YardCoop
    {
        [Serializable] sealed class WorldSlot
        {
            public string id,title;
            public int difficulty=1,port,profile=1;
            public bool keepGear,west;
            [NonSerialized] public DateTime saved;
            public bool Named=>!string.IsNullOrEmpty(id);
            public string FileName=>west?"world-17005.json":"world.json";
        }
        readonly List<WorldSlot> worlds=new List<WorldSlot>();
        string expectedWorld;
        string CampaignRoot=>campaignTest?Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"TestData"):
            Path.GetFullPath(Path.Combine(Application.dataPath,"..","CampaignData"));

        void ReadSlots()
        {
            worlds.Clear();
            listPage=0;
            bool incomplete=false;
            void Register(WorldSlot item,string folder)
            {
                string save=Path.Combine(folder,item.FileName);
                if(!File.Exists(save))return;
                item.saved=File.GetLastWriteTimeUtc(save);
                worlds.Add(item);
            }
            try
            {
                Register(new WorldSlot{title="Восточный двор"},CampaignRoot);
                Register(new WorldSlot{title="Западный двор",west=true},CampaignRoot);
                string slots=Path.Combine(CampaignRoot,"Worlds");
                if(Directory.Exists(slots))
                foreach(string folder in Directory.EnumerateDirectories(slots))
                {
                    if(!Guid.TryParseExact(Path.GetFileName(folder),"N",out var guid) || guid==Guid.Empty)continue;
                    try
                    {
                        string info=Path.Combine(folder,"slot.json");
                        if(!File.Exists(info) || new FileInfo(info).Length>4096) {incomplete=true;continue;}
                        var item=JsonUtility.FromJson<WorldSlot>(File.ReadAllText(info));
                        if(item==null || guid.ToString("N")!=item.id || item.port<21000 || item.port>48000 ||
                           item.profile<1 || item.profile>4 || item.difficulty<0 || item.difficulty>2 ||
                           string.IsNullOrWhiteSpace(item.title) || item.title.Length>28){incomplete=true;continue;}
                        Register(item,folder);
                    }
                    catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                    { incomplete=true; }
                }
            }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException){incomplete=true;}
            worlds.Sort((a,b)=>b.saved.CompareTo(a.saved));
            if(incomplete && error==null)error="Не все сохранения удалось прочитать. Проверь папку CampaignData.";
        }

        void PlaySlot(WorldSlot item,bool create)
        {
            if(create)
            {
                item.title=item.title.Trim();
                if(item.title.Length==0){error="Укажи название мира.";return;}
                item.id=Guid.NewGuid().ToString("N");
                item.port=22000+Convert.ToInt32(item.id.Substring(0,6),16)%25000;
                item.profile=slot;
                try
                {
                    string folder=Path.Combine(CampaignRoot,"Worlds",item.id);
                    Directory.CreateDirectory(folder);
                    using var stream=new FileStream(Path.Combine(folder,"slot.json"),FileMode.CreateNew,FileAccess.Write);
                    using var writer=new StreamWriter(stream);
                    writer.Write(JsonUtility.ToJson(item,true));
                }
                catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
                {error="Нужен доступ на запись в папку CampaignData.";return;}
            }
            else
            {
                slot=item.profile;
                nickname="";
                string folder=item.Named?Path.Combine(CampaignRoot,"Worlds",item.id):CampaignRoot;
                if(!File.Exists(Path.Combine(folder,item.FileName))){error="Сохранение перемещено.";ReadSlots();return;}
            }
            if(!LocalCampaign(Environment.GetCommandLineArgs(),item.west,item,create))return;
            Join();
            openOnArrival=Playing && create && inviteAfterStart;
        }
    }
}

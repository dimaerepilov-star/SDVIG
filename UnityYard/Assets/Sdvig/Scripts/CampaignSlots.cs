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
            public string Key=>Named?id:west?"west":"east";
            // Location and identity are independent for the original two root saves.
            public string WorldId=>Named?id:Guid.TryParse(snapshot?.worldId,out var value) && value!=Guid.Empty?value.ToString("N"):null;
            [NonSerialized] public Rules rules;
            [NonSerialized] public SlotSnapshot snapshot;
            [NonSerialized] public HeroPreview hero;
            [NonSerialized] public DateTime visited;
            [NonSerialized] public string problem;
            public string Mode=>rules!=null?modes[rules.mode]:Named?difficultyNames[difficulty]+" · прежние правила":"Прежняя кампания";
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

        WorldSlot RecoverSlot(string folder,string id)
        {
            bool east=File.Exists(Path.Combine(folder,"world.json"));
            bool west=File.Exists(Path.Combine(folder,"world-17005.json"));
            if(east==west)return null;
            var recovered=new WorldSlot{id=id,west=west,title="Мир "+id.Substring(0,8),profile=0};
            if(Directory.Exists(directory))
            foreach(string path in Directory.EnumerateFiles(directory,"127.0.0.1-*-"+id+"-?.txt"))
            {
                var parts=Path.GetFileNameWithoutExtension(path).Split('-');
                if(parts.Length!=4 || parts[2]!=id || !int.TryParse(parts[1],out int port) || port<21000 || port>48000 ||
                    !int.TryParse(parts[3],out int profile) || profile<1 || profile>4)continue;
                if(recovered.profile!=0){recovered.profile=0;break;}
                recovered.port=port;recovered.profile=profile;
            }
            if(recovered.profile==0)recovered.problem="Не удалось однозначно определить профиль. Восстанови slot.json из резервной копии.";
            return recovered;
        }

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
                try { ReadSnapshot(item,save); }
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
                {item.problem="Не удалось прочитать снимок. Проверь целостность мира.";}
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
                        if(!File.Exists(info))
                        {
                            if(File.Exists(Path.Combine(folder,"slot.pending.json")))continue;
                            var recovered=RecoverSlot(folder,guid.ToString("N"));
                            if(recovered!=null)Register(recovered,folder);else incomplete=true;
                            continue;
                        }
                        if(new FileInfo(info).Length>4096) {incomplete=true;continue;}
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
            worlds.Sort((a,b)=>a.visited!=b.visited?b.visited.CompareTo(a.visited):b.saved.CompareTo(a.saved));
            menuFocus=worlds.Count>0?0:1;
            if(incomplete && error==null)error="Не все сохранения удалось прочитать. Проверь папку CampaignData.";
        }

        void PlaySlot(WorldSlot item,bool create)
        {
            if(item==null)return;
            if(item.problem!=null){error=item.problem;return;}
            if(create)
            {
                if(item.rules!=null)
                {
                    item.keepGear=item.rules.keepGear;
                    item.difficulty=1;
                }
                item.title=item.title.Trim();
                if(item.title.Length==0){error="Укажи название мира.";return;}
                item.id=Guid.NewGuid().ToString("N");
                item.port=22000+Convert.ToInt32(item.id.Substring(0,6),16)%25000;
                item.profile=slot;
                try
                {
                    string folder=Path.Combine(CampaignRoot,"Worlds",item.id);
                    Directory.CreateDirectory(folder);
                    using var stream=new FileStream(Path.Combine(folder,"slot.pending.json"),FileMode.CreateNew,FileAccess.Write);
                    using var writer=new StreamWriter(stream);
                    writer.Write(JsonUtility.ToJson(item,true));
                }
                catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
                {error="Нужен доступ на запись в папку CampaignData.";return;}
            }
            else
            {
                string folder=item.Named?Path.Combine(CampaignRoot,"Worlds",item.id):CampaignRoot;
                if(!File.Exists(Path.Combine(folder,item.FileName))){error="Сохранение перемещено.";ReadSlots();return;}
            }
            if(!create && editRules && titlePage==TitlePage.Create)
            {
                string locked=Path.Combine(CampaignRoot,"Worlds",item.id,item.FileName+".lock");
                if(File.Exists(locked))
                {
                    try { using var check=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.None); }
                    catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
                    {error="Мир ещё открыт. Дождись завершения смены перед изменением правил.";return;}
                }
            }
            if(item.rules!=null && (create || editRules && titlePage==TitlePage.Create))
            {
                try { File.WriteAllText(Path.Combine(CampaignRoot,"Worlds",item.id,"rules.json"),JsonUtility.ToJson(item.rules)); }
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException)
                {error="Не удалось записать выбранные правила.";return;}
            }
            if(!LocalCampaign(Environment.GetCommandLineArgs(),item.west,item,create))return;
            if(!create){slot=item.profile;nickname="";}
            opening=item;
            loadingWorld=item.title;
            editRules=false;
            Join();
            openOnArrival=Playing && create && inviteAfterStart;
        }
    }
}

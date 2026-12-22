using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sdvig.Yard
{
    // Optional local listening bank, kept outside Assets and release packages.
    // The preview exporter writes canonical stereo PCM16 WAV at 48 kHz.
    internal sealed class ModelAudio
    {
        static readonly Dictionary<string,ModelAudio> banks=new Dictionary<string,ModelAudio>();
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        static readonly string[] Names={"First","Next","Next2","Next3","Concrete","Metal","Earth",
            "Cloth","Out","Rustle","In","Draw","Snap"};
        public AudioClip this[string key]=>clips[key];
        public static ModelAudio For(string key)=>key!=null && banks.TryGetValue(key,out var bank)?bank:null;

        public void Play(AudioSource source,bool first,int index,FloorSound floor,float effects)
        {
            if(effects<=0)return;
            string take=first?"First":(index%3) switch {0=>"Next",1=>"Next2",_=>"Next3"};
            string surface=floor switch {FloorSound.Metal=>"Metal",FloorSound.Concrete=>"Concrete",_=>"Earth"};
            float gain=(first?.74f:.49f)*effects;
            source.PlayOneShot(clips[take],gain);
            // The landing delay and room tail are already in the listening mix.
            source.PlayOneShot(clips[surface],gain);
        }

        public static void Load()
        {
            var root=Path.GetFullPath(Path.Combine(Application.dataPath,"..","LocalAudio"));
            if(!Directory.Exists(root))return;
            foreach(var model in Campaign.Samples)
            {
                if(banks.ContainsKey(model))continue;
                string folder=Path.Combine(root,model);
                if(!Directory.Exists(folder))continue;
                var bank=new ModelAudio();
                if(bank.TryLoad(folder,model))banks.Add(model,bank);
            }
            Debug.Log($"[Campaign] Local model audio {banks.Count}/{Campaign.Samples.Length}");
        }

        bool TryLoad(string folder,string model)
        {
            try
            {
                foreach(string key in Names)
                {
                    using var file=File.OpenRead(Path.Combine(folder,key+".wav"));
                    using var reader=new BinaryReader(file);
                    if(file.Length<=44 || file.Length>384044 || file.Length%4!=0 ||
                       reader.ReadUInt32()!=0x46464952 || reader.ReadUInt32()!=file.Length-8 ||
                       reader.ReadUInt32()!=0x45564157 || reader.ReadUInt32()!=0x20746d66 ||
                       reader.ReadUInt32()!=16 || reader.ReadUInt16()!=1 || reader.ReadUInt16()!=2 ||
                       reader.ReadUInt32()!=48000 || reader.ReadUInt32()!=192000 ||
                       reader.ReadUInt16()!=4 || reader.ReadUInt16()!=16 ||
                       reader.ReadUInt32()!=0x61746164 || reader.ReadUInt32()!=file.Length-44)
                        throw new InvalidDataException(key);
                    var bytes=reader.ReadBytes((int)file.Length-44);
                    if(bytes.Length!=file.Length-44)throw new InvalidDataException(key);
                    var pcm=new float[bytes.Length/2];
                    for(int i=0;i<pcm.Length;i++)pcm[i]=BitConverter.ToInt16(bytes,i*2)/32768f;
                    var clip=AudioClip.Create(model+"-local-"+key,pcm.Length/2,2,48000,false);
                    clips.Add(key,clip);
                    if(!clip.SetData(pcm,0))throw new InvalidDataException(key);
                }
                return true;
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            {
                foreach(var clip in clips.Values)UnityEngine.Object.Destroy(clip);
                clips.Clear();
                Debug.LogWarning(model+". Используется встроенный звук. "+e.Message);
                return false;
            }
        }
    }
}

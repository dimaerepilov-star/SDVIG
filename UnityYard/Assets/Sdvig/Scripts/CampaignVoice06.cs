using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {
        [Serializable] internal class Packet06
        {
            public int id,channel,level;
            public string name,text;
            public bool audio,radio,gesture,quick,wall,self;
            public float pan,gain,height,distance;
        }
        [Serializable] internal class Radio06
        {
            public int model,channel,frequency,network,signal;
            public float charge;
            public bool receive,relay;
        }
        internal Radio06 radio06;
        internal readonly List<Packet06> history06=new List<Packet06>();
        internal float lastMessage06=-100,lastSpeech06=-100;
        internal string speaker06="";
        internal int sent06,received06,notices06;
        internal float[] localOut06,radioOut06;
        internal Packet06 lastPacket06;
        internal string encoded06;
        AudioClip mic06;
        string device06;
        int cursor06;
        readonly float[] samples06=new float[640];
        readonly Dictionary<(int,bool),AudioSource> speakers06=new Dictionary<(int,bool),AudioSource>();
        readonly bool synthetic06=YardCoop.IsAutomatedInput(Environment.GetCommandLineArgs());
        readonly VoiceDevice06 deviceOut06=new VoiceDevice06();

        void EndMic06()
        {
            if(!mic06)return;
            Microphone.End(device06);UnityEngine.Object.Destroy(mic06);mic06=null;
        }
        internal void StopVoice06()
        {
            EndMic06();
            foreach(var s in speakers06.Values)if(s)UnityEngine.Object.Destroy(s.gameObject);
            speakers06.Clear();
            deviceOut06.Dispose();
        }
        void Capture06()
        {
            if(synthetic06 || host.CampaignTesting || walk.AutomatedInput)return;
            var pref=Bindings.Current;
            bool talk=Bindings.Held("talk06"),radio=Bindings.Held("radio06");
            if(!talk && !radio && !pref.threshold06 || !Application.isFocused){EndMic06();return;}
            if(mic06 && device06!=pref.microphone06)EndMic06();
            if(!mic06)
            {
                device06=pref.microphone06;
                if(Microphone.devices.Length==0)return;
                mic06=Microphone.Start(device06,true,1,16000);
                cursor06=0;
                return;
            }
            int pos=Microphone.GetPosition(device06);
            if(pos<0){EndMic06();return;}
            int pending=(pos-cursor06+mic06.samples)%mic06.samples;
            if(pending<samples06.Length)return;
            if(pending>samples06.Length*3)cursor06=(pos+mic06.samples-samples06.Length)%mic06.samples;
            if(mic06.GetData(samples06,cursor06))Transmit06(samples06,talk,radio);
            cursor06=(cursor06+samples06.Length)%mic06.samples;
        }
        internal bool Transmit06(float[] input,bool local,bool radio)
        {
            var prefs=Bindings.Current;
            float peak=0;
            foreach(float x in input)peak=Mathf.Max(peak,Mathf.Abs(x));
            if(input.Length!=640 || peak<.0001f || !local && !radio && (!prefs.threshold06 || peak<prefs.sensitivity06*.01f) ||
                radio && (radio06==null || !radio06.receive || radio06.signal<=0))return false;
            var pcm=new short[input.Length];
            for(int i=0;i<pcm.Length;i++)pcm[i]=(short)Mathf.RoundToInt(Mathf.Clamp(input[i],-1,1)*32767);
            var raw=new byte[pcm.Length*2];
            Buffer.BlockCopy(pcm,0,raw,0,raw.Length);
            encoded06=Convert.ToBase64String(raw);
            Command("voice06",text:encoded06,line:prefs.level06,take:radio);
            sent06++;
            return true;
        }
        void Receive06(Packet06 packet)
        {
            var prefs=Bindings.Current;
            if(!packet.audio)
            {
                history06.Add(packet);
                if(history06.Count>150)history06.RemoveAt(0);
                if((prefs.visible06 & 1<<packet.channel)!=0)
                {
                    lastMessage06=Time.unscaledTime;
                    historyOffset06=0;
                }
                if((prefs.alerts06 & 1<<packet.channel)!=0 && !packet.self)
                {
                    notices06++;
                    if(!synthetic06)Sound("ok",.18f);
                }
                return;
            }
            if(!packet.self)
            {
                float gain=packet.gain*SpeechGain05(packet.id)*(packet.radio?prefs.receive06:prefs.local06)*.01f;
                if(gain<=0 || packet.radio && radio06?.receive!=true || walk.Mix.Silent)return;
                var raw=Convert.FromBase64String(packet.text);
                var output=new float[raw.Length];
                float pan=packet.radio?0:Mathf.Clamp(packet.pan,-1,1);
                float low=0;
                float cutoff=packet.radio?.65f:packet.wall?.16f:Mathf.Clamp(1-packet.distance*.024f-.12f*Mathf.Abs(packet.height),.25f,1);
                int delay=prefs.binaural06?Mathf.RoundToInt(10*Mathf.Abs(pan)):0;
                for(int i=0;i<raw.Length/2;i++)
                {
                    low+=cutoff*(BitConverter.ToInt16(raw,i*2)/32768f-low);
                    float v=low*gain;
                    if(prefs.dynamics06!=0)v=Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),prefs.dynamics06==1?.8f:1.2f);
                    if(prefs.limiter06)v=Mathf.Clamp(v,-.85f,.85f);
                    int l=i+(pan>0?delay:0),r=i+(pan<0?delay:0);
                    if(2*l<output.Length)output[2*l]=v*Mathf.Sqrt((1-pan)*.5f);
                    if(2*r+1<output.Length)output[2*r+1]=v*Mathf.Sqrt((1+pan)*.5f);
                }
                received06++;
                lastPacket06=packet;
                if(packet.radio)radioOut06=output;else localOut06=output;
                if(!synthetic06 && !host.CampaignTesting)Play06(packet,output);
            }
            speaker06=(packet.radio?"РАЦИЯ":"РЕЧЬ")+"   ·   "+(packet.self?"Вы":packet.name);
            lastSpeech06=Time.unscaledTime;
        }
        void Play06(Packet06 packet,float[] output)
        {
            var target=Bindings.Current.output06;
            if(!string.IsNullOrEmpty(target) && deviceOut06.Play(target,output,AudioListener.volume))return;
            var key=(packet.id,packet.radio);
            if(!speakers06.TryGetValue(key,out var src) || !src)
            {
                src=new GameObject(packet.radio?"Рация":"Речь").AddComponent<AudioSource>();
                src.playOnAwake=false;src.spatialBlend=0;
                speakers06[key]=src;
            }
            var clip=AudioClip.Create(packet.radio?"Рация":"Речь",640,2,16000,false);
            clip.SetData(output,0);src.PlayOneShot(clip);
            UnityEngine.Object.Destroy(clip,.25f);
        }
    }
}

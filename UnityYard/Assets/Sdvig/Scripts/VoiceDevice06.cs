using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Sdvig.Yard
{
    // Windows x64. The default path stays on Unity's mixer. An explicitly chosen
    // endpoint receives stereo PCM without changing the system default or volume.
    internal sealed class VoiceDevice06 : IDisposable
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Caps
        {
            public ushort maker,product;
            public uint version;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
            public uint formats;
            public ushort channels,reserved;
            public uint support;
        }
        [StructLayout(LayoutKind.Sequential,Pack=2)]
        struct Format
        {
            public ushort type,channels;
            public uint rate,bytes;
            public ushort align,bits,extra;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public IntPtr data;
            public uint length,recorded;
            public UIntPtr user;
            public uint flags,loops;
            public IntPtr next,reserved;
        }
        [DllImport("winmm")] static extern uint waveOutGetNumDevs();
        [DllImport("winmm")] static extern uint waveOutGetDevCapsW(UIntPtr index,out Caps caps,uint size);
        [DllImport("winmm")] static extern uint waveOutOpen(out IntPtr handle,uint index,ref Format format,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm")] static extern uint waveOutPrepareHeader(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm")] static extern uint waveOutWrite(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm")] static extern uint waveOutUnprepareHeader(IntPtr handle,IntPtr header,uint size);
        [DllImport("winmm")] static extern uint waveOutReset(IntPtr handle);
        [DllImport("winmm")] static extern uint waveOutClose(IntPtr handle);
        static readonly uint size=(uint)Marshal.SizeOf<Header>();
        static IEnumerable<(uint id,string name)> Devices()
        {
            if(Application.platform!=RuntimePlatform.WindowsPlayer && Application.platform!=RuntimePlatform.WindowsEditor)yield break;
            uint count=waveOutGetNumDevs();
            for(uint i=0;i<count;i++)
                if(waveOutGetDevCapsW((UIntPtr)i,out var caps,(uint)Marshal.SizeOf<Caps>())==0)yield return (i,caps.name);
        }
        internal static string Next(string current)
        {
            bool next=string.IsNullOrEmpty(current);
            foreach(var d in Devices()){if(next)return d.name;next=d.name==current;}
            return "";
        }
        readonly Queue<IntPtr> buffers=new Queue<IntPtr>();
        IntPtr handle;
        string selected;
        void Release()
        {
            while(buffers.Count>0)
            {
                var ptr=buffers.Peek();
                if(waveOutUnprepareHeader(handle,ptr,size)!=0)return;
                Marshal.FreeHGlobal(buffers.Dequeue());
            }
        }
        internal bool Play(string name,float[] output,float gain)
        {
            if(selected!=name)Dispose();
            if(handle==IntPtr.Zero)
            {
                var f=new Format{type=1,channels=2,rate=16000,bytes=64000,align=4,bits=16};
                foreach(var d in Devices())
                    if(d.name==name && waveOutOpen(out handle,d.id,ref f,IntPtr.Zero,IntPtr.Zero,0)==0){selected=name;break;}
                if(selected!=name)return false;
            }
            Release();
            if(buffers.Count>=4)return true;
            var samples=Array.ConvertAll(output,x=>(short)(Mathf.Clamp(x*gain,-1,1)*32767));
            var ptr=Marshal.AllocHGlobal((int)size+samples.Length*2);
            var h=new Header{data=ptr+(int)size,length=(uint)(samples.Length*2)};
            Marshal.Copy(samples,0,h.data,samples.Length);
            Marshal.StructureToPtr(h,ptr,false);
            if(waveOutPrepareHeader(handle,ptr,size)!=0){Marshal.FreeHGlobal(ptr);return false;}
            buffers.Enqueue(ptr);
            return waveOutWrite(handle,ptr,size)==0;
        }
        public void Dispose()
        {
            if(handle==IntPtr.Zero)return;
            waveOutReset(handle);Release();waveOutClose(handle);
            handle=IntPtr.Zero;selected=null;
        }
    }
}

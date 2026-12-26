# Windows only. Never switch desktops or fall back to the caller's desktop.
if(-not ('Hidden203' -as [type])){
Add-Type -TypeDefinition @"
using System;
using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class Hidden203 {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Startup {
        public int size;
        public string reserved,desktop,title;
        public int x,y,width,height,columns,lines,fill,flags;
        public short show,count;
        public IntPtr bytes,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Info { public IntPtr process,thread; public int pid,tid; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,int flags,int access,IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr pa,IntPtr ta,bool inherit,int flags,
        IntPtr env,string cwd,ref Startup startup,out Info info);
    public static Process Start(string exe,string args,string cwd,bool renderOnPrivateDesktop=false) {
        string name="Sdvig203_"+Guid.NewGuid().ToString("N");
        IntPtr desk=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x01ff,IntPtr.Zero);
        if(desk==IntPtr.Zero)throw new Win32Exception();
        try {
            var si=new Startup{size=Marshal.SizeOf<Startup>(),desktop=name,flags=renderOnPrivateDesktop?0:1};
            Info pi;
            if(!CreateProcess(exe,new StringBuilder("\""+exe+"\" "+args),IntPtr.Zero,IntPtr.Zero,false,
                0x08000000,IntPtr.Zero,cwd,ref si,out pi))throw new Win32Exception();
            try {
                var p=Process.GetProcessById(pi.pid);
                var handle=p.Handle;
                Console.WriteLine("Hidden desktop "+name+" pid="+pi.pid);
                var retained=desk;
                p.Exited+=(sender,e)=>CloseDesktop(retained);
                p.EnableRaisingEvents=true;
                desk=IntPtr.Zero;
                return p;
            } finally { CloseHandle(pi.thread); CloseHandle(pi.process); }
        } finally { if(desk!=IntPtr.Zero)CloseDesktop(desk); }
    }
}
"@
}


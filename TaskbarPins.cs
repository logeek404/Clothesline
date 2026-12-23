using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

sealed record Launcher(string Name,string Target,string? Executable,BitmapSource? Icon){
    public static (string? path,string? appId) Identity(uint pid){
        // Elevated windows often deny module enumeration and WM_GETICON.
        // Query only the executable path and app ID with limited access.
        using var process=OpenProcess(0x1000,false,pid);
        if(process.IsInvalid)return (null,null);
        uint pathLength=1024;
        var fullName=new System.Text.StringBuilder((int)pathLength);
        string? path=QueryFullProcessImageNameW(process,0,fullName,ref pathLength)?fullName.ToString():null;
        uint length=256;
        var id=new System.Text.StringBuilder((int)length);
        return (path,GetApplicationUserModelId(process,ref length,id)==0?TaskbarPins.Apps+id:null);
    }
    [DllImport("kernel32.dll")] static extern Microsoft.Win32.SafeHandles.SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern bool QueryFullProcessImageNameW(Microsoft.Win32.SafeHandles.SafeProcessHandle process,uint flags,System.Text.StringBuilder path,ref uint length);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetApplicationUserModelId(Microsoft.Win32.SafeHandles.SafeProcessHandle process,ref uint length,System.Text.StringBuilder id);
    public void Launch()=>Process.Start(new ProcessStartInfo(Target){UseShellExecute=true})?.Dispose();
}

static class TaskbarPins {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband";
    public const string Apps=@"shell:AppsFolder\";
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
    public static byte[]? Read(){
        using var key=Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue("Favorites") as byte[];
    }
    // Explorer stores ordered absolute shell item ID lists, including Store apps.
    // Validate each length and the PIDL terminator before passing it to Shell.
    public static List<byte[]> Parse(byte[] bytes){
        List<byte[]> items=[];
        int i=0;
        while(i<bytes.Length&&bytes[i]!=0xff){
            if(bytes[i]!=0||bytes.Length-i<5)throw new InvalidDataException();
            int size=BitConverter.ToInt32(bytes,i+1);
            i+=5;
            if(size<4||size>bytes.Length-i)throw new InvalidDataException();
            int stop=i+size-2;
            for(int j=i;j<stop;){
                int len=BitConverter.ToUInt16(bytes,j);
                if(len<2||len>stop-j)throw new InvalidDataException();
                j+=len;
            }
            if(BitConverter.ToUInt16(bytes,stop)!=0)throw new InvalidDataException();
            items.Add(bytes[i..(stop+2)]);
            i=stop+2;
        }
        if(i!=bytes.Length-1)throw new InvalidDataException();
        return items;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfo {
        public nint icon;
        public int index;
        public uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string display;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
    }
    [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(byte[] item,uint mode,out nint name);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern nint SHGetFileInfoW(byte[] item,uint attributes,out FileInfo info,uint size,uint flags);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern nint SHGetFileInfoW(string path,uint attributes,out FileInfo info,uint size,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
    static string Name(byte[] item,uint mode){
        if(SHGetNameFromIDList(item,mode,out var p)!=0)return "";
        try{return Marshal.PtrToStringUni(p)??"";}finally{Marshal.FreeCoTaskMem(p);}
    }
    public static BitmapSource? Image(byte[]? item,string? exe){
        FileInfo info=default;
        // Prefer the application's icon without the .lnk shortcut overlay.
        if(exe!=null)SHGetFileInfoW(exe,0,out info,(uint)Marshal.SizeOf<FileInfo>(),0x100);
        if(info.icon==0&&item!=null)SHGetFileInfoW(item,0,out info,(uint)Marshal.SizeOf<FileInfo>(),0x100|0x8);
        if(info.icon==0)return null;
        try{
            var image=Imaging.CreateBitmapSourceFromHIcon(info.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();return image;
        }finally{DestroyIcon(info.icon);}
    }
    static string? LinkTarget(string file){
        object? shell=null,link=null;
        try{
            var type=Type.GetTypeFromProgID("WScript.Shell");
            if(type==null)return null;
            shell=Activator.CreateInstance(type);
            link=((dynamic)shell!).CreateShortcut(file);
            string path=((dynamic)link).TargetPath;
            if(path.Length==0||path.EndsWith("msedge_proxy.exe",StringComparison.OrdinalIgnoreCase)){
                string location=((dynamic)link).IconLocation;
                var source=Environment.ExpandEnvironmentVariables(location.Split(',')[0].Trim('"'));
                if(File.Exists(source))path=source;
            }
            return Path.IsPathFullyQualified(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?path:null;
        }catch(COMException){return null;}
        finally{
            if(link!=null)Marshal.ReleaseComObject(link);
            if(shell!=null)Marshal.ReleaseComObject(shell);
        }
    }
    public static Launcher[] Resolve(byte[] bytes){
        List<Launcher> apps=[];
        foreach(var item in Parse(bytes)){
            var target=Name(item,0x80028000);
            string? exe=null;
            if(target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&
                string.Equals(Path.GetDirectoryName(target),folder,StringComparison.OrdinalIgnoreCase)&&File.Exists(target))
                exe=LinkTarget(target);
            else if(target.Contains('!')&&target.All(c=>char.IsLetterOrDigit(c)||"._!-".Contains(c)))
                target=Apps+target;
            else continue;
            var name=Name(item,0);
            if(name.Length>0)apps.Add(new(name,target,exe,Image(item,exe)));
        }
        return apps.ToArray();
    }
}

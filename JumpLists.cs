using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;

// Explorer keeps app-supplied tasks and custom groups separately from the
// system-generated Recent category. Read only the selected app's list.
static class JumpLists {
    internal sealed record Entry(string Group,string Label,string Target,string[] Args){
        // Custom task groups are identified while reading the shell link.
        // Recent URLs may only open a tab and must not reserve a new window.
        public bool OpensBrowserWindow=>Group=="任务"&&
            Path.GetFileName(Target).ToLowerInvariant() is "msedge.exe" or "chrome.exe"&&
            !Args.Any(a=>Uri.TryCreate(a,UriKind.Absolute,out var uri)&&uri.Scheme is "http" or "https");

        public void Open()=>DesktopLaunch.Open(Target,Args);
    }
    static readonly Guid linkClass=new("00021401-0000-0000-C000-000000000046");
    [ComImport,Guid("00000109-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Persist {
        void GetClassID(out Guid id);
        [PreserveSig] int IsDirty();
        void Load(IStream stream);
    }
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Link {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder s,int size,nint data,uint flags);
        void _VtblGap1_6();
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder s,int size);
    }
    [StructLayout(LayoutKind.Sequential,Pack=4)] struct Key(Guid guid,int index){
        public Guid guid=guid;
        public int index=index;
    }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {
        [FieldOffset(0)] public ushort type;
        [FieldOffset(8)] public nint text;
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties {
        void GetCount(out uint count);
        void GetAt(uint index,out Key key);
        void GetValue(ref Key key,out Value value);
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value v);
    [DllImport("shlwapi.dll")] static extern IStream SHCreateMemStream(byte[] data,uint count);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHGetPropertyStoreFromParsingName(string file,nint bind,uint flags,ref Guid iid,out Properties store);
    static string ReadString(Properties store,Guid guid,int index){
        Key k=new(guid,index);
        store.GetValue(ref k,out var v);
        try{return v.type switch {
            8 when v.text!=0=>Marshal.PtrToStringBSTR(v.text),
            31=>Marshal.PtrToStringUni(v.text)??"",
            _=>""
        };}
        finally{PropVariantClear(ref v);}
    }
    internal static string AppId(Launcher app){
        if(app.Target.StartsWith(TaskbarPins.Apps,StringComparison.OrdinalIgnoreCase))
            return app.Target[TaskbarPins.Apps.Length..];
        var iid=typeof(Properties).GUID;
        if(app.Target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&
            SHGetPropertyStoreFromParsingName(app.Target,0,0,ref iid,out var store)==0){
            try{
                var id=ReadString(store,new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),5);
                if(id.Length>0)return id;
            }finally{Marshal.ReleaseComObject(store);}
        }
        return app.Executable??"";
    }
    static string ListName(string id){
        ulong v=ulong.MaxValue;
        foreach(byte b in Encoding.Unicode.GetBytes(id.ToUpperInvariant())){
            v^=b;
            for(int i=0;i<8;i++)v=(v>>1)^((v&1)==0?0:0x92c64265d32139a4UL);
        }
        return v.ToString("x")+".customDestinations-ms";
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern nint CommandLineToArgvW(string s,out int count);
    [DllImport("kernel32.dll")] static extern nint LocalFree(nint ptr);
    // A cached link can be stale or edited. Never execute its raw command,
    // a different binary, or an unrecognised switch.
    internal static string[]? AllowedArgs(string exe,string raw){
        if(raw.Length==0)return null;
        var p=CommandLineToArgvW("app "+raw,out int count);
        if(p==0)return null;
        try{
            if(count<=1||count>12)return null;
            string[] args=Enumerable.Range(1,count-1).Select(i=>Marshal.PtrToStringUni(Marshal.ReadIntPtr(p,i*IntPtr.Size))??"").ToArray();
            string name=Path.GetFileName(exe).ToLowerInvariant();
            if(name=="spotify.exe"){
                string uri=args.Length==2&&args[0]=="--uri"?args[1]:
                    args.Length==1&&args[0].StartsWith("--uri=")?args[0][6..]:"";
                return Regex.IsMatch(uri,@"^spotify:[a-zA-Z0-9:._%~?&=+/-]+$")?args:null;
            }
            if(name is not ("chrome.exe" or "msedge.exe"))return null;
            foreach(var arg in args){
                if(arg is "--incognito" or "--inprivate" or "--new-window" or "--edge-jumplist-new-window")continue;
                if(Regex.IsMatch(arg,@"^--(?:profile-directory|win-jumplist-action)=[\p{L}\p{N} _-]+$"))continue;
                if(Uri.TryCreate(arg,UriKind.Absolute,out var uri)&&uri.Scheme is "https" or "http")continue;
                return null;
            }
            return args;
        }finally{LocalFree(p);}
    }
    static Entry? ReadLink(string group,string expected,IStream stream){
        object obj=Activator.CreateInstance(Type.GetTypeFromCLSID(linkClass)!)!;
        try{
            ((Persist)obj).Load(stream);
            var link=(Link)obj;
            var path=new StringBuilder(2048);
            link.GetPath(path,path.Capacity,0,4);
            if(!string.Equals(Environment.ExpandEnvironmentVariables(path.ToString()),expected,StringComparison.OrdinalIgnoreCase))return null;
            var title=ReadString((Properties)obj,new("F29F85E0-4FF9-1068-AB91-08002B27B3D9"),2);
            if(string.IsNullOrWhiteSpace(title))return null;
            var command=new StringBuilder(8192);
            link.GetArguments(command,command.Capacity);
            var raw=command.Length>0?command.ToString():ReadString((Properties)obj,new("436F2667-14E2-4FEB-B30A-146C53B5B674"),100);
            var args=AllowedArgs(expected,raw);
            return args==null?null:new(group,title,expected,args);
        }finally{Marshal.ReleaseComObject(obj);}
    }
    static void Parse(byte[] data,string expected,List<Entry> entries){
        using var br=new BinaryReader(new MemoryStream(data));
        if(br.ReadInt32()!=2)return;
        int groups=br.ReadInt32();
        if(groups is <1 or >32||br.ReadInt32()!=0)return;
        for(int g=0;g<groups&&entries.Count<12;g++){
            int type=br.ReadInt32();
            if(type==1)br.ReadInt32();
            else{
                if(type is not (0 or 2))return;
                string section=type==2?"任务":Encoding.Unicode.GetString(br.ReadBytes(br.ReadUInt16()*2));
                int count=br.ReadInt32();
                if(count is <0 or >128)return;
                for(int i=0;i<count&&entries.Count<12;i++){
                    if(new Guid(br.ReadBytes(16))!=linkClass)return;
                    int start=(int)br.BaseStream.Position;
                    if(br.ReadUInt32()!=76||new Guid(br.ReadBytes(16))!=linkClass)return;
                    var rest=data[start..];
                    var stream=SHCreateMemStream(rest,(uint)rest.Length);
                    if(stream==null)return;
                    var pos=Marshal.AllocCoTaskMem(8);
                    try{
                        var item=ReadLink(section,expected,stream);
                        if(item!=null)entries.Add(item);
                        stream.Seek(0,1,pos);
                        long length=Marshal.ReadInt64(pos);
                        if(length<76||length>rest.Length)return;
                        br.BaseStream.Position=start+length;
                    }finally{Marshal.FreeCoTaskMem(pos);Marshal.ReleaseComObject(stream);}
                }
            }
            if(br.ReadUInt32()!=0xbabffbab)return;
        }
    }
    [ComImport,Guid("3C594F9F-9F30-47A1-979A-C9E83D3D0A06"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Documents {
        void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id);
        Objects GetList(int kind,uint count,ref Guid iid);
    }
    [ComImport,Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Objects {
        uint Count();
        Item At(uint index,ref Guid iid);
    }
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Item {
        void _VtblGap1_2();
        [return: MarshalAs(UnmanagedType.LPWStr)] string DisplayName(uint kind);
    }
    static void Recent(string id,List<Entry> items){
        var docs=(Documents)Activator.CreateInstance(Type.GetTypeFromCLSID(new("86BEC222-30F2-47E0-9F25-60D11CD75C28"))!)!;
        try{
            docs.SetAppID(id);
            var arrayId=typeof(Objects).GUID;
            var list=docs.GetList(0,8,ref arrayId);
            if(list==null)return;
            try{
                var iid=typeof(Item).GUID;
                uint count=Math.Min(8u,list.Count());
                for(uint i=0;i<count;i++){
                    try{
                        var entry=list.At(i,ref iid);
                        try{
                            var path=entry.DisplayName(0x80058000); // SIGDN_FILESYSPATH
                            if(string.IsNullOrEmpty(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||
                                !Regex.IsMatch(path,@"\.(?:txt|md|pdf|png|jpe?g|webp|gif|bmp|docx?|xlsx?|pptx?|csv|mp3|mp4|wav|mkv)$",RegexOptions.IgnoreCase)
                                &&!Directory.Exists(path))continue;
                            items.Add(new("最近使用",entry.DisplayName(0),path,[]));
                        }finally{Marshal.ReleaseComObject(entry);}
                    }catch(COMException){ /* Not a filesystem destination. */ }
                }
            }finally{Marshal.ReleaseComObject(list);}
        }finally{Marshal.ReleaseComObject(docs);}
    }
    internal static List<Entry> Read(Launcher app){
        List<Entry> list=[];
        try{
            var id=AppId(app);
            if(id.Length==0)return list;
            if(app.Executable!=null&&Path.GetFileName(app.Executable).ToLowerInvariant() is "chrome.exe" or "msedge.exe" or "spotify.exe"){
                var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Recent),"CustomDestinations",ListName(id));
                if(File.Exists(path)&&new FileInfo(path).Length<=2_000_000)Parse(File.ReadAllBytes(path),app.Executable,list);
            }
            if(list.Count==0)Recent(id,list);
        }catch(Exception ex) when(ex is COMException or IOException or ArgumentException or UnauthorizedAccessException or InvalidCastException){
            Debug.WriteLine(ex.Message);
        }
        // Edge can temporarily publish links bound to a different profile.
        // Never reuse those switches. Keep a clean new-window command available.
        if(string.Equals(Path.GetFileName(app.Executable),"msedge.exe",StringComparison.OrdinalIgnoreCase)&&
           !list.Any(e=>e.OpensBrowserWindow&&!e.Args.Contains("--inprivate")))
            list.Add(new("任务","新建窗口",app.Executable!,["--edge-jumplist-new-window"]));
        return list;
    }
}

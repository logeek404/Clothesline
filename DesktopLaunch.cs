using System.Runtime.InteropServices;
using System.Text;

// The manager needs elevated window access. Ask the interactive desktop to
// launch shortcuts and documents so they use the shell's normal privileges.
static class DesktopLaunch {
    [ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ShellWindows {
        void _VtblGap1_12();
        [return:MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW([In,MarshalAs(UnmanagedType.Struct)]ref object loc,
            [In,MarshalAs(UnmanagedType.Struct)]ref object root,int kind,out int hwnd,int options);
    }

    static string Quote(string value){
        if(value.Length!=0&&!value.Any(c=>char.IsWhiteSpace(c)||c=='"'))return value;
        var text=new StringBuilder("\"");
        int slashes=0;
        foreach(char c in value){
            if(c=='\\'){slashes++;continue;}
            text.Append('\\',c=='"'?2*slashes+1:slashes).Append(c);
            slashes=0;
        }
        return text.Append('\\',2*slashes).Append('"').ToString();
    }

    public static void Open(string target,string[] args){
        object? windows=null,desktop=null,view=null,shell=null;
        try{
            windows=Activator.CreateInstance(Type.GetTypeFromCLSID(new("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))!);
            object loc=0,root=null!;
            desktop=((ShellWindows)windows!).FindWindowSW(ref loc,ref root,8,out _,1);
            if(desktop==null)throw new InvalidOperationException("Desktop unavailable");
            view=((dynamic)desktop).Document;
            shell=((dynamic)view).Application;
            ((dynamic)shell).ShellExecute(target,string.Join(" ",args.Select(Quote)),"","open",1);
        }catch(Exception e) when(e is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){
            throw new InvalidOperationException("Windows Shell could not launch this item",e);
        }finally{
            foreach(var obj in new[]{shell,view,desktop,windows})
                if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);
        }
    }
}

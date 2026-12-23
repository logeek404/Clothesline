using System;
using System.Runtime.InteropServices;
static class TaskbarMenu {
    // IUIAutomation, IUIAutomationElement and IUIAutomationElement3 from UIAutomationClient.h.
    [ComImport, Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Client {
        void _VtblGap1_3();
        Element ElementFromHandle(IntPtr hwnd);
        void _VtblGap2_16();
        [return: MarshalAs(UnmanagedType.Interface)] object CreatePropertyCondition(int propertyId,[MarshalAs(UnmanagedType.Struct)] object value);
    }
    [ComImport, Guid("D22108AA-8AC5-49A5-837B-37BBB3D7591E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Element {
        void _VtblGap1_3();
        Elements FindAll(int scope,[MarshalAs(UnmanagedType.Interface)] object filter);
        void _VtblGap2_22();
        [return: MarshalAs(UnmanagedType.BStr)] string AutomationId();
    }
    [ComImport, Guid("14314595-B4BC-4055-95F2-58F2E42C9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Elements {
        int Count();
        Element Item(int index);
    }
    [ComImport, Guid("8471DF34-AEE0-4A01-A7DE-7DB9AF12C296"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Element3 {
        void _VtblGap1_88();
        [PreserveSig] int ShowContextMenu();
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindow(string className,string? window);
    // Let Explorer own pinning and system-specific commands. No mouse
    // injection, no writing Explorer settings, no matching by icon index.
    public static bool Show(Launcher app){
        string id=JumpLists.AppId(app);
        if(id.Length==0)return false;
        var hwnd=FindWindow("Shell_TrayWnd",null);
        if(hwnd==0)return false;
        var client=(Client)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("e22ad333-b25f-460c-83d0-0581107395c9"))!)!;
        try{
            var bar=client.ElementFromHandle(hwnd);
            var filter=client.CreatePropertyCondition(30012,"Taskbar.TaskListButtonAutomationPeer");
            var buttons=bar.FindAll(4,filter);
            try{
                int count=buttons.Count();
                for(int i=0;i<count;i++){
                    var el=buttons.Item(i);
                    try{
                        var button=el.AutomationId();
                        if(!string.Equals(button,"Appid: "+id,StringComparison.OrdinalIgnoreCase))continue;
                        return el is Element3 target&&target.ShowContextMenu()==0;
                    }finally{Marshal.ReleaseComObject(el);}
                }
            }finally{
                Marshal.ReleaseComObject(buttons);
                Marshal.ReleaseComObject(filter);
                Marshal.ReleaseComObject(bar);
            }
            return false;
        }finally{Marshal.ReleaseComObject(client);}
    }
}

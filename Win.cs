using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Win {
    const string U="user32.dll";
    public delegate bool Visit(nint h,nint data);
    public delegate void Event(nint hook,uint code,nint h,int obj,int child,uint thread,uint time);
    [StructLayout(LayoutKind.Sequential)] public struct Box {
        public int l,t,r,b;
        public Rect Rect => new(l,t,Math.Max(0,r-l),Math.Max(0,b-t));
    }
    [StructLayout(LayoutKind.Sequential)] public struct Placement {
        public int size,flags,show,minX,minY,maxX,maxY;
        public Box normal;
    }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {
        public int Size;
        public Box Screen,Work;
        public uint Flags;
    }
    [DllImport(U)] static extern nint MonitorFromPoint(intPoint pt,uint flags);
    [DllImport(U)] static extern bool GetMonitorInfoW(nint monitor,ref MonitorInfo info);
    public static Rect PrimaryWork(Rect fallback){
        MonitorInfo info=new(){Size=Marshal.SizeOf<MonitorInfo>()};
        return GetMonitorInfoW(MonitorFromPoint(default,1),ref info)&&info.Work.Rect.Height>0
            ?info.Work.Rect:fallback;
    }
    [DllImport(U)] static extern bool EnumWindows(Visit callback,nint data);
    [DllImport(U)] static extern bool IsWindowVisible(nint h);
    [DllImport(U)] public static extern bool IsIconic(nint h);
    [DllImport(U)] public static extern bool IsZoomed(nint h);
    [DllImport(U)] static extern nint GetWindow(nint h,int cmd);
    [DllImport(U)] public static extern bool IsWindowEnabled(nint h);
    public static nint Owner(nint h)=>GetWindow(h,4);
    public static bool Popup(nint h)=>(GetWindowLongW(h,-16)&0x80000000)!=0;
    public static bool DialogFrame(nint h)=>(GetWindowLongW(h,-20)&1)!=0;
    [DllImport(U)] static extern int GetWindowLongW(nint h,int index);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder s,int len);
    [DllImport(U)] static extern bool GetWindowRect(nint h,out Box rect);
    [DllImport(U)] static extern bool GetWindowPlacement(nint h,ref Placement p);
    [DllImport(U)] public static extern bool SetWindowPlacement(nint h,ref Placement p);
    [DllImport(U)] public static extern bool ShowWindowAsync(nint h,int cmd);
    [DllImport(U)] public static extern bool SetForegroundWindow(nint h);
    [DllImport(U)] public static extern nint GetForegroundWindow();
    [DllImport(U)] static extern nint GetAncestor(nint h,int flags);
    [DllImport(U)] static extern nint WindowFromPoint(intPoint point);
    public static nint RootAt(Point p)=>GetAncestor(WindowFromPoint(new intPoint{x=(int)p.X,y=(int)p.Y}),2);
    public static int ResizeHit(nint h,Point p){
        var packed=((int)p.X&0xffff)|((int)p.Y<<16);
        return SendMessageTimeoutW(h,0x84,0,packed,2,8,out var hit)!=0?(int)hit:0;
    }
    public static bool Root(nint h)=>GetAncestor(h,2)==h;
    public static bool Caption(nint h)=>(GetWindowLongW(h,-16)&0xC00000)==0xC00000;
    public static bool Resizable(nint h)=>(GetWindowLongW(h,-16)&0x40000)!=0;
    [DllImport(U,EntryPoint="SetWindowPos")] static extern bool SetNativePos(nint h,nint after,int x,int y,int w,int height,int flags);
    [DllImport(U)] static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport(U)] static extern nint GetWindowDpiAwarenessContext(nint h);
    [DllImport(U)] static extern int GetAwarenessFromDpiAwarenessContext(nint context);
    static bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,int flags){
        // DWM reports physical pixels. Avoid virtualizing the opposite corner
        // using the adjacent monitor's scale when the invisible border crosses it.
        var context=GetWindowDpiAwarenessContext(h);
        var previous=GetAwarenessFromDpiAwarenessContext(context)==2?SetThreadDpiAwarenessContext(context):0;
        try{return SetNativePos(h,after,x,y,w,height,flags);}
        finally{if(previous!=0)SetThreadDpiAwarenessContext(previous);}
    }
    [DllImport(U)] static extern bool GetCursorPos(out intPoint p);
    [StructLayout(LayoutKind.Sequential)] struct intPoint {public int x,y;}
    [DllImport(U)] public static extern short GetAsyncKeyState(int key);
    public static bool ControlDown=>GetAsyncKeyState(0x11)<0;
    public static bool IsWindowAlive(nint h)=>IsWindowVisible(h)&&Pid(h)!=0;
    [DllImport(U)] static extern int GetSystemMetrics(int index);
    public static bool PrimaryDown=>GetAsyncKeyState(GetSystemMetrics(23)==0?1:2)<0;
    [DllImport(U)] static extern bool RedrawWindow(nint h,nint rect,nint region,uint flags);
    public static void Repaint(nint h)=>RedrawWindow(h,0,0,0x0400|0x0080|0x0001);
    [DllImport(U)] public static extern nint SetWinEventHook(uint min,uint max,nint dll,Event callback,uint pid,uint tid,uint flags);
    [DllImport(U)] public static extern bool UnhookWinEvent(nint hook);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int attr,out Box value,int len);
    [DllImport(U)] static extern nint GetClassLongPtrW(nint h,int index);
    [DllImport(U)] static extern nint SendMessageTimeoutW(nint h,int msg,nint w,nint l,int flags,int timeout,out nint result);
    [StructLayout(LayoutKind.Sequential)] struct MinMax {
        public intPoint Reserved,Maximum,Position,TrackMin,TrackMax;
    }
    [DllImport(U,EntryPoint="SendMessageTimeoutW")]
    static extern nint QueryMinimum(nint h,int msg,nint w,ref MinMax data,int flags,int timeout,out nint result);
    public static Size Minimum(nint h,Rect r,double dpi){
        if(!Resizable(h))return r.Size;
        var m=new MinMax();
        double w=Math.Round(280*dpi),height=Math.Round(160*dpi);
        if(QueryMinimum(h,0x24,0,ref m,3,12,out _)!=0){
            var b=Border(h,Frame(h));
            w=Math.Max(w,m.TrackMin.x-b.Left-b.Right);
            height=Math.Max(height,m.TrackMin.y-b.Top-b.Bottom);
        }
        return new Size(Math.Min(w,r.Width),Math.Min(height,r.Height));
    }
    public static Point Cursor {get{GetCursorPos(out var p);return new(p.x,p.y);}}
    public static uint Pid(nint h){GetWindowThreadProcessId(h,out var id);return id;}
    public static string AppName(nint h){
#if LIVE_CHECK
        if(TestAppName?.Invoke(h) is string app)return app;
#endif
        try{
            using var process=System.Diagnostics.Process.GetProcessById((int)Pid(h));
            return process.ProcessName;
        }catch(Exception){return "";}
    }
    public static void Restore(nint h){
        var p=Save(h);
        // SW_RESTORE alone can return a minimized browser to maximized state.
        p.flags=4;
        p.show=1;
        if(!SetWindowPlacement(h,ref p))ShowWindowAsync(h,9);
    }
    public static string Title(nint h){var s=new StringBuilder(512);GetWindowText(h,s,512);return s.ToString().Trim();}
#if LIVE_CHECK
    public static Func<nint,bool>? TestFilter;
    public static Func<nint,string?>? TestAppName;
    public static void Probe(nint h,Rect r,Thickness border,int flags){
        SetWindowPos(h,0,(int)(r.Left-border.Left),(int)(r.Top-border.Top),(int)(r.Width+border.Left+border.Right),(int)(r.Height+border.Top+border.Bottom),flags);
    }
#endif
    public static bool Eligible(nint h){
#if LIVE_CHECK
        if(TestFilter!=null)return TestFilter(h)&&IsWindowAlive(h);
#endif
        if(!IsWindowVisible(h)||Pid(h)==Environment.ProcessId||Owner(h)!=0||
           (GetWindowLongW(h,-20)&0x08000080)!=0||(GetWindowLongW(h,-16)&0x20000)==0)return false;
        if(DwmGetWindowAttribute(h,14,out var cloak,4)==0&&cloak.l!=0)return false;
        return Title(h) is not ("" or "Program Manager");
    }
    public static Placement Save(nint h){
        Placement p=new(){size=Marshal.SizeOf<Placement>()};
        GetWindowPlacement(h,ref p);return p;
    }
    public static Rect Frame(nint h){
        if(!IsIconic(h)&&DwmGetWindowAttribute(h,9,out var frame,16)==0)return frame.Rect;
        GetWindowRect(h,out var box);return box.Rect;
    }
    // Include existing visible windows on other monitors and minimized
    // windows, even if their titles are temporarily empty.
    public static HashSet<nint> AllToplevel(){
        HashSet<nint> windows=[];
        EnumWindows((h,_)=>{
            if(IsWindowVisible(h))windows.Add(h);
            return true;
        },0);
        return windows;
    }
    public static List<nint> All(Rect screen){
        List<nint> result=[];
        EnumWindows((h,_)=>{
            if(Eligible(h)){
                var r=IsIconic(h)?Save(h).normal.Rect:Frame(h);
                if(screen.Contains(r.Left+r.Width/2,r.Top+r.Height/2))result.Add(h);
            }
            return true;
        },0);
        return result;
    }
    public static ImageSource? Icon(nint h){
        SendMessageTimeoutW(h,127,1,0,2,12,out var icon);
        if(icon==0)icon=GetClassLongPtrW(h,-14);
        if(icon==0)return null;
        try{return Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
        catch(Exception){return null;}
    }
    // Avoid mixing a lagging DWM snapshot with a newer native window rect.
    public static Thickness Border(nint h,Rect visible){
        GetWindowRect(h,out var b);
        // Discard transient offsets from a stale DWM frame during maximize or restore.
        static double Edge(double v)=>v>=0&&v<=48?v:0;
        return new(Edge(visible.Left-b.l),Edge(visible.Top-b.t),Edge(b.r-visible.Right),Edge(b.b-visible.Bottom));
    }
    public static Rect LiveFrame(nint h,Thickness border){
        GetWindowRect(h,out var b);
        return new(b.l+border.Left,b.t+border.Top,Math.Max(0,b.r-b.l-border.Left-border.Right),
            Math.Max(0,b.b-b.t-border.Top-border.Bottom));
    }
    public static bool PlaceLive(nint h,Rect target,Thickness border,bool moveOnly,bool wait=false){
        return SetWindowPos(h,0,(int)Math.Round(target.Left-border.Left),(int)Math.Round(target.Top-border.Top),
            (int)Math.Round(target.Width+border.Left+border.Right),(int)Math.Round(target.Height+border.Top+border.Bottom),
            // Don't copy stale client pixels into a resized Explorer view.
            (moveOnly?0x15:wait?0x14:0x114)|(wait?0:0x4000));
    }
    public static bool MoveOnly(nint h,Rect target){
        GetWindowRect(h,out var box);
        var f=Frame(h);
        // SWP_NOSIZE also preserves the app's own non-client borders.
        return SetWindowPos(h,0,(int)Math.Round(target.Left+box.l-f.Left),(int)Math.Round(target.Top+box.t-f.Top),
            0,0,0x4015);
    }
    public static bool Place(nint h,Rect target){
        GetWindowRect(h,out var box);
        var f=Frame(h);
        return SetWindowPos(h,0,(int)Math.Round(target.Left+box.l-f.Left),(int)Math.Round(target.Top+box.t-f.Top),
            (int)Math.Round(target.Width+box.Rect.Width-f.Width),(int)Math.Round(target.Height+box.Rect.Height-f.Height),0x4014);
    }
}


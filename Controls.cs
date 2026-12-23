using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Interop;

partial class Line {
    [ComImport,Guid("56FDF342-FD6D-11D0-958A-006097C9A090"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList {
        void HrInit();
        void AddTab(nint handle);
        void DeleteTab(nint handle);
    }
    ITaskbarList? taskbar;
    nint panelHandle;
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(nint h,int index,int value);
    static void MarkToolWindow(nint h,bool passive){
        const int tool=0x80,app=0x40000,noActivate=0x08000000;
        int style=(GetWindowLongW(h,-20)&~app)|tool;
        SetWindowLongW(h,-20,passive?style|noActivate:style);
    }
    [DllImport("user32.dll")] static extern int RegisterWindowMessageW([MarshalAs(UnmanagedType.LPWStr)]string name);
    readonly int explorerReady=RegisterWindowMessageW("TaskbarCreated");
    void RegisterPanel(){
        try{
            if(taskbar==null){
                var cls=Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090"))!;
                taskbar=(ITaskbarList)Activator.CreateInstance(cls)!;
                taskbar.HrInit();
            }
            taskbar.AddTab(panelHandle);
        }catch(COMException){taskbar=null;}
    }
    Window? controls;
    Forms.NotifyIcon? tray;
    System.Drawing.Icon? trayIcon;
    bool closing;
    void ToggleLine(){
        fold=!fold;
        Draw();
        if(controls!=null)controls.WindowState=WindowState.Minimized;
    }
    void OpenControls(){
        if(controls==null)return;
        controls.WindowState=WindowState.Normal;
        controls.Activate();
    }
    void InstallControls(){
        var uri=new Uri("pack://application:,,,/hanger.ico");
        var logo=new IconBitmapDecoder(uri,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames.First(f=>f.PixelWidth==48);
        var stack=new StackPanel{Margin=new(20)};
        controls=new Window{
            Title=Title,Icon=logo,ShowInTaskbar=true,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,
            WindowState=WindowState.Minimized,ResizeMode=ResizeMode.CanMinimize,
            Width=320,SizeToContent=SizeToContent.Height,Background=Paint(light),
            Content=stack,FontFamily=FontFamily
        };
        stack.Children.Add(new Image{Source=logo,Height=48,Width=48});
        stack.Children.Add(new TextBlock{Text="晾衣绳",FontSize=20,FontWeight=FontWeights.SemiBold,
            Foreground=Paint(ink),TextAlignment=TextAlignment.Center,Margin=new(0,6,0,10)});
        Button ActionButton(string title,Action action){
            var button=new Button{Content=title,Height=38,Margin=new(0,4,0,0),FontSize=14,
                Background=Paint(ink),Foreground=Paint(light),BorderThickness=new(0)};
            button.Click+=(_,_)=>action();stack.Children.Add(button);return button;
        }
        var toggle=ActionButton("收起晾衣绳",ToggleLine);
        ActionButton("最小化到任务栏",()=>controls.WindowState=WindowState.Minimized);
        var quit=ActionButton("退出并恢复原窗口",Close);
        quit.Background=Paint(accent);quit.Foreground=Paint(ink);
        controls.Activated+=(_,_)=>toggle.Content=fold?"展开晾衣绳":"收起晾衣绳";
        controls.SourceInitialized+=(_,_)=>{
            panelHandle=new WindowInteropHelper(controls).Handle;
            MarkToolWindow(panelHandle,false);
            HwndSource.FromHwnd(panelHandle).AddHook(PanelMessage);
        };
        controls.Closing+=(_,e)=>{
            if(!closing){e.Cancel=true;controls.WindowState=WindowState.Minimized;}
        };
        controls.Show();
        RegisterPanel();

        using var stream=Application.GetResourceStream(uri).Stream;
        trayIcon=new System.Drawing.Icon(stream,32,32);
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开晾衣绳控制面板",null,(_,_)=>OpenControls());
        var entry=menu.Items.Add("收起晾衣绳",null,(_,_)=>ToggleLine());
        menu.Opening+=(_,_)=>entry.Text=fold?"展开晾衣绳":"收起晾衣绳";
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出并恢复原窗口",null,(_,_)=>Close());
        tray=new Forms.NotifyIcon{Text=Title,Icon=trayIcon,ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)OpenControls();};
    }
    nint PanelMessage(nint h,int msg,nint w,nint l,ref bool handled){
        if(msg==explorerReady&&!closing){taskbar=null;RegisterPanel();}
        return 0;
    }
    void RemoveControls(){
        closing=true;
        if(tray!=null){
            tray.Visible=false;
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
        }
        trayIcon?.Dispose();
        try{taskbar?.DeleteTab(panelHandle);}catch(COMException){}
        controls?.Close();
    }
}

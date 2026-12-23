using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// DWM owns the live images. Only the handles are kept while the flyout exists.
static class Thumbnails {
    [StructLayout(LayoutKind.Sequential)] struct Pixels { public int w,h; }
    [StructLayout(LayoutKind.Sequential)] struct Properties {
        public uint flags;
        public Win.Box destination,source;
        public byte opacity;
        public int visible,client;
    }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(nint destination,nint source,out nint thumbnail);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(nint thumbnail,out Pixels size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(nint thumbnail,ref Properties properties);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(nint thumbnail);
    public static nint Attach(Window window,nint source,FrameworkElement box){
        if(DwmRegisterThumbnail(new WindowInteropHelper(window).Handle,source,out var handle)!=0)return 0;
        if(DwmQueryThumbnailSourceSize(handle,out var s)==0&&s.w>0&&s.h>0){
            var origin=window.PointToScreen(new Point());
            var p=box.PointToScreen(new Point())-origin;
            var extent=box.PointToScreen(new Point(box.ActualWidth,box.ActualHeight))-origin-p;
            double scale=Math.Min(extent.X/s.w,extent.Y/s.h);
            int w=(int)(s.w*scale),h=(int)(s.h*scale);
            int x=(int)Math.Round(p.X+(extent.X-w)/2),y=(int)Math.Round(p.Y+(extent.Y-h)/2);
            var settings=new Properties{flags=1|4|8,opacity=255,visible=1,
                destination=new Win.Box{l=x,t=y,r=x+w,b=y+h}};
            if(w>0&&h>0&&DwmUpdateThumbnailProperties(handle,ref settings)==0)return handle;
        }
        DwmUnregisterThumbnail(handle);return 0;
    }
}

partial class Line {
    Window? previews;
    Grid? previewOwner;
    readonly List<nint> thumbnails=[];
    int previewTicket;
    async void ArmPreview(AppGroup group,Grid icon){
        if(drag!=0||hot||moving!=0||launcherMenu!=null||loadingMenu)return;
        int ticket=++previewTicket;
        if(previewOwner==icon)return;
        await Task.Delay(previews==null?260:160);
        if(ticket!=previewTicket||!icon.IsMouseOver||!icon.IsVisible)return;
        ShowPreviews(group,icon);
    }
    async void DelayHide(){
        if(previews==null||drag!=0)return;
        int ticket=++previewTicket;
        await Task.Delay(330);
        if(ticket==previewTicket&&drag==0&&previews?.IsMouseOver!=true&&previewOwner?.IsMouseOver!=true)HidePreviews();
    }
    void HidePreviews(){
        previewTicket++;
        var popup=previews;previews=null;previewOwner=null;
        foreach(var handle in thumbnails)Thumbnails.DwmUnregisterThumbnail(handle);
        thumbnails.Clear();
        popup?.Close();
    }
    void ShowPreviews(AppGroup group,Grid icon){
        if(drag!=0||moving!=0||closing||hot||picker!=null||editor!=null||loadingMenu||launcherMenu!=null)return;
        if(previewOwner==icon){previewTicket++;return;}
        HidePreviews();
        var ids=Waiting(group);
        if(ids.Length==0)return;
        double available=Width-32;
        int columns=Math.Min(ids.Length,Math.Max(1,(int)(available/264)));
        int maxRows=Math.Max(1,(int)((primaryWork.Height/dpi-145)/140));
        columns=Math.Max(columns,(ids.Length+maxRows-1)/maxRows);
        int rows=(ids.Length+columns-1)/columns;
        double w=Math.Min(284,available/columns),h=Math.Min(196,(primaryWork.Height/dpi-145)/rows);
        var host=new UniformGrid{Columns=columns,Rows=rows,Margin=new(6)};
        var pos=icon.PointToScreen(new Point(icon.Width/2,icon.Height));
        var popup=new Window{
            WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,Topmost=true,
            ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.Manual,
            Width=w*columns+12,Height=h*rows+12,
            Left=Math.Clamp(pos.X/dpi-w*columns/2-6,6,Width-w*columns-18),
            Top=Math.Min(pos.Y/dpi+5,primaryWork.Bottom/dpi-h*rows-16),
            Background=Paint("#17232C"),FontFamily=FontFamily,Content=host
        };
        previews=popup;previewOwner=icon;
        popup.SourceInitialized+=(_,_)=>MarkToolWindow(new WindowInteropHelper(popup).Handle,true);
        popup.MouseEnter+=(_,_)=>previewTicket++;
        popup.MouseLeave+=(_,_)=>DelayHide();
        List<(nint id,Border image)> sources=[];
        foreach(var id in ids){
            var title=Win.Title(id);
            var head=new DockPanel{Height=28,Margin=new(2,0,2,5)};
            var logo=group.App.Icon;
            if(logo!=null)head.Children.Add(new Image{Source=logo,Height=17,Width=17,Margin=new(0,0,7,0)});
            var pid=Win.Pid(id);
            var close=new Button{
                Width=28,Height=27,Padding=new Thickness(0),Cursor=Cursors.Hand,
                Background=Brushes.Transparent,BorderThickness=new Thickness(0),
                Content=Text("×",19,light),ToolTip="关闭窗口",Focusable=false
            };
            var face=new FrameworkElementFactory(typeof(Border));
            face.Name="face";face.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));
            face.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            face.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var template=new ControlTemplate(typeof(Button)){VisualTree=face};
            var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
            hover.Setters.Add(new Setter(Border.BackgroundProperty,Paint("#CC3342"),"face"));
            template.Triggers.Add(hover);close.Template=template;
            System.Windows.Automation.AutomationProperties.SetName(close,"关闭 "+title);
            close.Click+=(_,e)=>{e.Handled=true;RequestClose(id,pid,true);};
            DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
            var label=Text(title,12,light);label.TextAlignment=TextAlignment.Left;
            head.Children.Add(label);
            DockPanel.SetDock(head,Dock.Top);
            var panel=new DockPanel();panel.Children.Add(head);
            var image=new Border{Background=Paint("#0E171D"),CornerRadius=new(5),
                Child=logo==null?Text(group.App.Name,14,light):new Image{Source=logo,Width=34,Height=34}};
            panel.Children.Add(image);
            var tile=new Border{Tag=id,Child=panel,Background=Paint("#253640"),BorderBrush=Brushes.Transparent,
                BorderThickness=new(2),Margin=new(4),Padding=new(7),CornerRadius=new(10),Cursor=Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(tile,title);
            tile.MouseEnter+=(_,_)=>{tile.BorderBrush=Paint(DeskColor(current));tile.Background=Paint("#354C59");};
            tile.MouseLeave+=(_,_)=>{tile.BorderBrush=Brushes.Transparent;tile.Background=Paint("#253640");};
            tile.MouseLeftButtonDown+=(_,e)=>{
                if(close.IsMouseOver||close.IsMouseCaptured)return;
                e.Handled=true;PullWindow(popup,id);
            };
            host.Children.Add(tile);sources.Add((id,image));
        }
        popup.Show();popup.UpdateLayout();
        foreach(var (id,image) in sources){
            var handle=Thumbnails.Attach(popup,id,image);
            if(handle!=0){image.Child=null;thumbnails.Add(handle);}
        }
    }
    void PullWindow(UIElement source,nint id){
        if(drag!=0||opening.Contains(id)||!cards.Contains(id)||!Win.IsWindowAlive(id))return;
        var start=Win.Cursor;
        var pid=Win.Pid(id);
        if(!source.CaptureMouse())return;
        drag=id;
        bool pulled=false,finished=false;
        Point lastPoint=start;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        void Finish(bool cancel){
            if(finished)return;
            finished=true;timer.Stop();
            source.LostMouseCapture-=Lost;
            source.MouseLeftButtonUp-=Release;
            source.MouseMove-=MoveWindow;
            var end=Win.Cursor;
            var preview=dropMap;
            bool valid=Active.Count==4||dropOutline?.Visibility==Visibility.Visible;
            drag=0;source.ReleaseMouseCapture();HideDrop();HidePreviews();
            if(cancel||!screen.Contains(end)||!Win.IsWindowAlive(id)||Win.Pid(id)!=pid||!cards.Contains(id))return;
            if(!pulled){AddCard(id);return;}
            if(!valid||!BoundsForGesture.Contains(end))return;
            AddCard(id,end,preview);
        }
        void Follow(){
            if(finished)return;
            if(closing||Win.GetAsyncKeyState(27)<0||!Win.IsWindowAlive(id)){Finish(true);return;}
            var point=Win.Cursor;
            if(point==lastPoint&&Win.PrimaryDown)return;
            lastPoint=point;
            if(!pulled&&(point-start).Length>=4*dpi){
                pulled=true;
                if(source is Window popup)popup.Left=SystemParameters.VirtualScreenLeft-popup.Width-40;
            }
            if(pulled)ShowDropOutline(id,point);
            if(!Win.PrimaryDown)Finish(false);
        }
        void Lost(object sender,MouseEventArgs e)=>Finish(true);
        void Release(object sender,MouseButtonEventArgs e){Follow();Finish(false);}
        void MoveWindow(object sender,MouseEventArgs e)=>Follow();
        source.LostMouseCapture+=Lost;
        source.MouseLeftButtonUp+=Release;
        source.MouseMove+=MoveWindow;
        timer.Tick+=(_,_)=>Follow();timer.Start();
    }
}

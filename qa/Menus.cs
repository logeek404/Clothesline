using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Automation;

partial class Line {
    async Task CheckMenus(nint[] ids){
        Top=112;Topmost=false;Topmost=true;
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(800);
        Grid Icon()=>canvas.Children.OfType<Grid>().Single(g=>g.Tag is AppGroup);
        void Preview(){
            var icon=Icon();ShowPreviews((AppGroup)icon.Tag,icon);
        }
        static void Capture(FrameworkElement node,string name){
            node.UpdateLayout();
            var img=new RenderTargetBitmap((int)Math.Ceiling(node.ActualWidth),(int)Math.Ceiling(node.ActualHeight),96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())
                dc.DrawRectangle(new VisualBrush(node),null,new Rect(node.RenderSize));
            img.Render(visual);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
            using var file=System.IO.File.Create("qa/"+name+".png");png.Save(file);
        }
        static Button CloseButton(Border tile){
            var header=(DockPanel)((DockPanel)tile.Child).Children[0];
            return header.Children.OfType<Button>().Single();
        }
        var grid=Icon();var entry=(AppGroup)grid.Tag;
        Check(entry.Windows.Count==5&&cards.Count==5,"five isolated samples");
        Preview();
        await Task.Delay(100);
        Check(previews!=null&&thumbnails.Count==5,"original DWM previews");
        grid.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){
            RoutedEvent=Mouse.MouseUpEvent,Source=grid});
        await Task.Delay(700);
        Check(launcherMenu?.IsOpen==true&&previews==null&&thumbnails.Count==0&&drag==0,"right click replaces preview with menu");
        if(launcherMenu==null)throw new Exception("missing menu");
        var waiting=launcherMenu.Items.OfType<MenuItem>().Single(i=>AutomationProperties.GetName(i).StartsWith("显示待用"));
        waiting.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,waiting));
        await Task.Delay(100);
        Check(previews?.Content is UniformGrid&&launcherMenu==null,"waiting item opens previews");
        var tiles=((UniformGrid)previews!.Content).Children.OfType<Border>().ToArray();
        Check(tiles.All(t=>CloseButton(t).ActualWidth>=24&&CloseButton(t).TranslatePoint(new Point(),t).X>t.ActualWidth-46),
            "one close button at right of each heading");
        var chosen=tiles[1];var close=CloseButton(chosen);var id=(nint)chosen.Tag;
        Capture(chosen,"menu-preview");
        RequestClose(id,Win.Pid(id)+1,true);
        Check(Win.IsWindowAlive(id)&&drag==0,"stale pid cannot close a window");
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,close));
        await Task.Delay(650);
        Check(previews==null&&drag==0&&thumbnails.Count==0&&Active.Count==0&&picker==null,"close without drag, opening or replacement");
        Check(!Win.IsWindowAlive(id)&&!cards.Contains(id)&&ids.Where(h=>h!=id).All(h=>Win.IsIconic(h)&&cards.Contains(h)),"only chosen sample closed");
        var remaining=ids.First(h=>h!=id);
        AddCard(remaining);await Task.Delay(630);
        var initial=Win.Frame(remaining);
        RequestClose(remaining,Win.Pid(remaining),true);
        Check(Active.Contains(remaining)&&Win.IsWindowAlive(remaining),"old thumbnail cannot close a window now on desk");
        var guarded=new Window{Title="Pending changes",ShowActivated=false,Width=530,Height=310};
        guarded.SourceInitialized+=(_,_)=>{
            var hwnd=new WindowInteropHelper(guarded).Handle;
            SetWindowLongW(hwnd,-16,GetWindowLongW(hwnd,-16)&~0x20000);
        };
        bool veto=true,asked=false;
        guarded.Closing+=(_,e)=>{asked=true;e.Cancel=veto;};
        guarded.Show();
        nint guard=new WindowInteropHelper(guarded).Handle;
        testHandles.Add(guard);
        try{
            Refresh();await Task.Delay(450);
            RequestClose(guard,Win.Pid(guard),true);
            await Task.Delay(920);
            Check(asked&&Win.IsWindowAlive(guard)&&cards.Contains(guard),"application may cancel WM_CLOSE");
        }finally{veto=false;guarded.Close();Refresh();}
        Check(Win.Frame(remaining)==initial&&Active.SequenceEqual(new[]{remaining}),"existing desk unchanged");
        grid=Icon();entry=(AppGroup)grid.Tag;
        var mock=Enumerable.Range(1,5).Select(i=>new JumpLists.Entry("Recently Played","Test playlist "+i,"",[])).ToList();
        var demo=BuildMenu(entry,grid,mock);
        demo.IsOpen=true;await Task.Delay(200);
        Check(demo.IsVisible&&demo.Items.OfType<MenuItem>().Count(i=>AutomationProperties.GetName(i).StartsWith("Test playlist"))==5,"custom group and five menu entries");
        Capture(demo,"menu-demo");demo.IsOpen=false;
        Check(JumpLists.AllowedArgs("Spotify.exe","--uri=spotify:playlist:123")!=null&&
              JumpLists.AllowedArgs("Spotify.exe","--uri=spotify:track:123 --other")==null&&
              JumpLists.AllowedArgs("chrome.exe","--incognito")!=null&&
              JumpLists.AllowedArgs("chrome.exe","--unsupported")==null,"unknown task arguments refused");
        Log("COMPLETE failures="+failures);
    }
}

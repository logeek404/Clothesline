using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Line {
    async Task CheckLaunchers(nint[] ids){
        // Leave the running release's always-on-top ribbon alone.
        Top=110;Topmost=false;Topmost=true;
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(900);
        for(int i=0;i<60&&loadingPins;i++)await Task.Delay(100);
        var bytes=TaskbarPins.Read()??throw new Exception("Taskband missing");
        Log("fixed apps "+string.Join(" | ",launchers.Select(a=>a.Name)));
        Check(launchers.Length>0&&TaskbarPins.Parse(bytes).Count==launchers.Length,"resolved all pinned shell items");
        Check(launchers.Length>0&&launchers.All(a=>a.Icon?.IsFrozen==true),"all icons loaded");
        Check(launchers.Where(a=>a.Target.EndsWith(".lnk")).All(a=>a.Executable!=null),"resolved desktop executables");
        Log("desktop processes "+string.Join(" | ",launchers.Select(a=>Path.GetFileName(a.Executable))));
        Check(launchers.Any(a=>a.Target.StartsWith(TaskbarPins.Apps)),"resolved packaged apps");
        Grid[] Left()=>canvas.Children.OfType<Grid>().Where(g=>g.Tag is AppGroup group&&group.App.Target.Length>0).ToArray();
        double Center(Grid g)=>Canvas.GetLeft(g)+g.Width/2;
        var mid=Math.Floor(Width/2);
        var left=Left();
        Check(left.Length==launchers.Length&&left.Select(g=>((AppGroup)g.Tag).App).SequenceEqual(launchers)&&
            left.Select(Center).SequenceEqual(left.Select(Center).OrderDescending())&&
            left.All(g=>Center(g)<=mid-Layout.RackClearance),"taskbar first nearest, reverse from left to right");
        Check(labels.Count==ids.Length&&labels.Values.All(x=>Center(x.card)>=mid+Layout.RackClearance),"recent windows only on right");
        var bitmap=new RenderTargetBitmap((int)Width,112,96,96,PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create("qa/launchers-strip.png"))png.Save(f);
        var before=launchers;
        var wide=Width;
        Width=1080;Draw();await Task.Delay(200);
        Check(labels.Count==ids.Length&&Left().Length==launchers.Length,"both sides always visible on small screen");
        launchers=Enumerable.Range(0,72).Select(i=>before[i%before.Length] with {Name=$"App {i}"}).ToArray();
        Draw();await Task.Delay(200);
        var boxes=Left().Select(g=>new Rect(Canvas.GetLeft(g),Canvas.GetTop(g),g.Width,g.Height)).ToArray();
        Check(boxes.Length==72&&Admission.Clear(boxes,0)&&boxes.All(r=>r.Left>=0&&r.Right<Width/2-120&&r.Bottom<115),"72 icons fit without pages");
        Width=wide;launchers=before;Draw();await Task.Delay(430);
        var slots=left.Select(Center).ToArray();
        var first=cards[0];var second=cards[1];
        var handle=new WindowInteropHelper(this).Handle;
        var from=labels[first].card.PointToScreen(new Point(51,44));
        var to=labels[second].card.PointToScreen(new Point(51,44));
        await Pull(handle,from,new Vector(to.X-from.X,0),9);
        await Task.Delay(380);
        Check(cards[0]==second&&cards[1]==first&&Left().Select(Center).SequenceEqual(slots),"right reorder keeps pins fixed");
        await AddByMouse(first);
        Win.ShowWindowAsync(first,7);await Task.Delay(570);
        Check(cards[0]==first&&Center(labels[first].card)==mid+Layout.RackClearance,"most recent next to rack");
        Check(Left().Select(Center).SequenceEqual(slots),"left icons stay put on minimize");
        string dir=Path.GetFullPath("obj/LiveQA");
        string link=Path.Combine(dir,"TestLauncher.lnk");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic shortcut=shell.CreateShortcut(link);
        shortcut.TargetPath=Environment.ProcessPath!;shortcut.WorkingDirectory=dir;
        shortcut.Arguments="--sample 4 --front --isolated";shortcut.Save();
        var sample=new Launcher("Test",link,null,null);
        launchers=[sample];Draw();await Task.Delay(220);
        var old=Process.GetProcessesByName("Live").Select(p=>p.Id).ToHashSet();
        var start=Left()[0].PointToScreen(new Point(30,38));
        await Pull(handle,start,new(),0);
        Process? launched=null;
        for(int i=0;i<45&&launched==null;i++){
            await Task.Delay(90);
            launched=Process.GetProcessesByName("Live").FirstOrDefault(p=>!old.Contains(p.Id)&&p.MainWindowHandle!=0&&
                p.MainModule?.FileName==Environment.ProcessPath&&p.MainWindowTitle=="Clothesline test 4");
        }
        Check(launched!=null,"click starts unopened shortcut");
        if(launched!=null){
            PostMessageW(launched.MainWindowHandle,16,0,0);launched.Dispose();await Task.Delay(300);
        }
        launchers=[sample with {Executable=Environment.ProcessPath}];Draw();await Task.Delay(180);
        await Pull(handle,start,new(),0);await Task.Delay(430);
        Check(previews!=null&&Left().Length==1&&((AppGroup)Left()[0].Tag).Windows.Count==5,
            "running windows merged into one matching pin");
        HidePreviews();
        launchers=before;Draw();
        Log("COMPLETE failures="+failures);
    }
}

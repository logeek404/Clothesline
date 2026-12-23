using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

partial class Line {
    async Task CheckFull(nint[] ids,List<Process> processes){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(900);
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        Check(Active.Count==0&&ids.All(Win.IsIconic),"start empty");
        async Task Focus(nint id){
            if(Win.GetForegroundWindow()==id)return;
            var r=Win.Frame(id);
            await Pull(id,new Point(r.Left+162,r.Top+58),new(),0);
            if(Win.GetForegroundWindow()!=id)throw new Exception("test application did not receive focus");
        }
        async Task Fill(nint id){
            await Focus(id);
            var before=Win.Frame(id);
            Win.ShowWindowAsync(id,3);
            for(int i=0;i<70&&!restoreFrames.ContainsKey(id);i++)await Task.Delay(20);
            Check(restoreFrames.TryGetValue(id,out var saved)&&Motion.Distance(saved.original,before)<=2&&
                Motion.Distance(Win.Frame(id),BoundsForGesture)<=2,"maximize "+before+" -> "+Win.Frame(id));
        }
        async Task<nint> Launch(int index){
            // A new process, absent from the rope and from every workspace.
            var proc=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,$"--sample {index} --front --isolated"){
                UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden})!;
            processes.Add(proc);
            for(int i=0;i<60&&proc.MainWindowHandle==0;i++){await Task.Delay(40);proc.Refresh();}
            var h=proc.MainWindowHandle;
            if(h==0||(GetWindowLongW(h,-16)&0x20000)!=0)throw new Exception("missing isolated fixture");
            // Focus using a real click before exposing the new fixture to
            // isolation. A background test runner cannot force foreground.
            await Task.Delay(140);
            var pt=Win.Frame(h).Location+new Vector(162,60);
            Move(pt);await Task.Delay(90);
            testHandles.Add(h);
            if(Win.PrimaryDown||Win.RootAt(Win.Cursor)!=h)throw new Exception("launch target obscured");
            Log($"new HWND {h}");
            mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);
            await Task.Delay(950);
            return h;
        }
        bool Same(Dictionary<nint,Rect> before)=>before.All(p=>Active.Contains(p.Key)&&Win.Frame(p.Key)==p.Value);
        void Regions(Dictionary<nint,Rect> before){
            if(picker?.Content is not Canvas content)throw new Exception("missing picker");
            var zones=content.Children.OfType<Border>().ToArray();
            Check(zones.Length==4&&zones.All(z=>z.Tag is nint h&&before.TryGetValue(h,out var r)&&
                Motion.Distance(r,new Rect(z.PointToScreen(new Point()),new Size(z.ActualWidth*dpi,z.ActualHeight*dpi)))<3),
                "hit areas match all four original slots");
        }
        AddCard(a);await Task.Delay(600);
        AddCard(b);await Task.Delay(600);
        var slots=Layout.Pack(area,4,dpi);
        Win.Place(a,slots[0]);Win.Place(b,slots[1]);
        await Task.Delay(320);
        var pair=Active.ToDictionary(h=>h,Win.Frame);
        ToggleColumn(a);await Task.Delay(380);
        Check(columnRestores.ContainsKey(a)&&Win.Frame(a).Height>pair[a].Height,"double click layout fill");
        await Fill(a);
        AddCard(c);await Task.Delay(680);
        Check(Active.Count==3&&Active.Contains(c)&&Same(pair)&&!columnRestores.ContainsKey(a)&&!restoreFrames.ContainsKey(a),
            "rope join unwinds both fills");
        Win.Place(c,slots[2]);await Task.Delay(300);
        var three=Active.ToDictionary(h=>h,Win.Frame);
        await Fill(b);
        var fresh=await Launch(3);
        Check(Active.Count==4&&Active.Contains(fresh)&&Same(three)&&picker==null&&
            Admission.Clear(Active.Select(Win.Frame).ToArray(),1),"3/4 new application joins without moving neighbours");
        Log("after join "+string.Join(" | ",Active.Select(Win.Frame)));
        var four=Active.ToDictionary(h=>h,Win.Frame);
        await Fill(c);
        var incoming=await Launch(4);
        Check(Same(four)&&Active.Count==4&&Win.IsIconic(incoming)&&cards.Contains(incoming),"4/4 restore before choosing");
        Regions(four);
        var slot=four[b];
        var point=new Point(slot.Left+slot.Width*.48,slot.Top+slot.Height*.54);
        Move(point);await Task.Delay(110);
        if((Win.Cursor-point).Length>3||Win.PrimaryDown||Win.RootAt(point)!=new WindowInteropHelper(picker!).Handle)
            throw new Exception("picker click interrupted");
        mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);
        await Task.Delay(600);
        four.Remove(b);
        Check(Same(four)&&picker==null&&Active.Contains(incoming)&&Win.Frame(incoming)==slot&&Win.IsIconic(b)&&cards.Contains(b),
            "mouse click replaces selected region only");
        var after=Active.ToDictionary(h=>h,Win.Frame);
        await Fill(a);
        AddCard(d);await Task.Delay(430);
        Check(Same(after)&&Win.IsIconic(d),"4/4 rope opens over restored layout");
        Regions(after);
        if(Win.GetForegroundWindow()!=new WindowInteropHelper(picker!).Handle)throw new Exception("picker lost focus");
        keybd_event(27,0,0,0);keybd_event(27,0,2,0);await Task.Delay(300);
        Check(picker==null&&Same(after)&&Win.IsIconic(d),"Escape retains original four");
        await Fill(incoming);
        controls!.Topmost=true;OpenControls();await Task.Delay(200);
        var panel=new WindowInteropHelper(controls!).Handle;
        var pos=Win.Frame(panel).Location+new Vector(70,78);
        Move(pos);await Task.Delay(90);
        if(Win.PrimaryDown||Win.RootAt(Win.Cursor)!=panel)throw new Exception("test controls obscured");
        mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);await Task.Delay(120);
        Win.ShowWindowAsync(e,9);await Task.Delay(25);Win.SetForegroundWindow(e);await Task.Delay(750);
        Check(Same(after)&&picker!=null&&Win.IsIconic(e),"restore existing application from taskbar");
        picker?.Close();
        controls.WindowState=WindowState.Minimized;
        await Task.Delay(250);
        await Focus(a);
        Win.ShowWindowAsync(a,3);
        for(int i=0;i<50&&!pushing.Contains(a);i++)await Task.Delay(10);
        Check(pushing.Contains(a),"maximize in progress");
        AddCard(d);
        await Task.Delay(950);
        Check(Same(after)&&picker!=null&&!restoreFrames.ContainsKey(a),"immediate join waits for maximize");
        Regions(after);picker!.Close();
        var narrow=after[a];
        narrow.X=after[incoming].Left-395;narrow.Width=380;
        Win.Place(a,narrow);await Task.Delay(300);
        var constrained=Active.ToDictionary(h=>h,Win.Frame);
        await Fill(c);
        AddCard(b);await Task.Delay(430);
        Regions(constrained);picker!.Close();
        ReplaceWindow(b,a);await Task.Delay(800);
        Check(Same(constrained)&&Win.IsIconic(b)&&cards.Contains(b),"oversized replacement keeps all original windows");
        Log("COMPLETE failures="+failures);
    }
}

using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

partial class Line {
    static bool liveCheck;
    static bool IsGlass(Border box,bool active){
        if(box.Background is not DrawingBrush{Drawing:DrawingGroup group})return false;
        return group.Children.OfType<GeometryDrawing>().Any(d=>d.Brush==Paint(active?"#33FFFFFF":"#0FFFFFFF"))
            &&group.Children.Any(d=>d is ImageDrawing||d is DrawingGroup inner&&inner.Children.Any(x=>x is ImageDrawing));
    }
    static bool perfCheck=Environment.GetCommandLineArgs().Contains("--perf");
    readonly HashSet<nint> testHandles=[];
    static bool apps=Environment.GetCommandLineArgs().Contains("--apps");
    static bool zoomCheck=Environment.GetCommandLineArgs().Contains("--zoom");
    static bool dropCheck=Environment.GetCommandLineArgs().Contains("--drop");
    static bool ctrlCheck=Environment.GetCommandLineArgs().Contains("--ctrl");
    static bool ropeCheck=Environment.GetCommandLineArgs().Contains("--rope");
    static bool cycleCheck=Environment.GetCommandLineArgs().Contains("--cycle");
    static bool placementCheck=Environment.GetCommandLineArgs().Contains("--placement");
    static bool cornerCheck=Environment.GetCommandLineArgs().Contains("--corner");
    static bool bannerCheck=Environment.GetCommandLineArgs().Contains("--banner");
    static bool edges=Environment.GetCommandLineArgs().Contains("--edges");
    static bool cornerChrome=(cornerCheck||edges)&&Environment.GetCommandLineArgs().Contains("--chrome");
    static bool lanesCheck=Environment.GetCommandLineArgs().Contains("--lanes");
    static bool strictLanes=lanesCheck&&Environment.GetCommandLineArgs().Contains("--strict");
    static bool anchorCheck=Environment.GetCommandLineArgs().Contains("--anchors");
    static bool splitCheck=anchorCheck||lanesCheck||bannerCheck||edges||cornerCheck||Environment.GetCommandLineArgs().Contains("--split");
    static bool columnCheck=Environment.GetCommandLineArgs().Contains("--column");
    static bool regionCheck=Environment.GetCommandLineArgs().Contains("--regions");
    static bool fullCheck=Environment.GetCommandLineArgs().Contains("--full");
    static bool rackCheck=Environment.GetCommandLineArgs().Contains("--rack");
    static bool matrixCheck=Environment.GetCommandLineArgs().Contains("--matrix");
    static bool limitedCheck=Environment.GetCommandLineArgs().Contains("--limited");
    static bool deskCheck=Environment.GetCommandLineArgs().Contains("--desks");
    static bool historyCheck=Environment.GetCommandLineArgs().Contains("--history");
    static bool doubleCheck=Environment.GetCommandLineArgs().Contains("--doubles");
    static bool launcherCheck=Environment.GetCommandLineArgs().Contains("--launchers");
    static bool stressCheck=Environment.GetCommandLineArgs().Contains("--stress");
    static bool flowCheck=Environment.GetCommandLineArgs().Contains("--flow");
    static bool previewCheck=Environment.GetCommandLineArgs().Contains("--previews");
    static bool columnsFlow=Environment.GetCommandLineArgs().Contains("--columns-flow");
    static bool ctrlGuideCheck=Environment.GetCommandLineArgs().Contains("--ctrl-guides");
    static bool guideCheck=ctrlGuideCheck||Environment.GetCommandLineArgs().Contains("--guides");
    static bool unevenCheck=Environment.GetCommandLineArgs().Contains("--uneven");
    static bool companionCheck=Environment.GetCommandLineArgs().Contains("--companions");
    static bool menuCheck=Environment.GetCommandLineArgs().Contains("--menus");
    static bool browserCheck=Environment.GetCommandLineArgs().Contains("--browser-launch");
    static bool isolationCheck=browserCheck||menuCheck||companionCheck||unevenCheck||guideCheck||columnsFlow||previewCheck||flowCheck||stressCheck||launcherCheck||doubleCheck||historyCheck||deskCheck||regionCheck||fullCheck||matrixCheck||Environment.GetCommandLineArgs().Contains("--isolation");
    static string LogFile=>browserCheck?"qa/browser-launch.log":menuCheck?"qa/menus.log":companionCheck?"qa/companions.log":ctrlGuideCheck?"qa/ctrl-guides.log":unevenCheck?"qa/uneven.log":guideCheck?"qa/guide-drag.log":regionCheck?"qa/regions.log":columnsFlow?"qa/columns-flow.log":previewCheck?"qa/previews.log":flowCheck?"qa/flow.log":stressCheck?"qa/stress.log":launcherCheck?"qa/launchers.log":doubleCheck?"qa/doubles.log":historyCheck?"qa/history.log":anchorCheck?"qa/anchors.log":lanesCheck?(strictLanes?"qa/lanes-strict.log":"qa/lanes.log"):deskCheck?"qa/desks.log":rackCheck?(limitedCheck?"qa/v225-rack-limited.log":"qa/v225-rack.log"):matrixCheck?(limitedCheck?"qa/v225-matrix-limited.log":"qa/v225-matrix.log"):fullCheck?"qa/full.log":bannerCheck?"qa/banner.log":edges?"qa/edges.log":cornerCheck?(cornerChrome?"qa/corner-chrome.log":"qa/corner.log"):isolationCheck?"qa/isolation.log":columnCheck?"qa/column.log":splitCheck?"qa/split.log":placementCheck?"qa/placement.log":cycleCheck?"qa/cycle.log":perfCheck?"qa/perf.log":ropeCheck?"qa/rope.log":dropCheck?"qa/drop.log":ctrlCheck?"qa/ctrl.log":zoomCheck?"qa/zoom.log":apps?"qa/apps.log":"qa/live.log";
    [DllImport("user32.dll")] static extern bool EnumWindows(Win.Visit visitor,nint ptr);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,System.Text.StringBuilder s,int count);
    static string ClassName(nint h){var s=new System.Text.StringBuilder(128);GetClassName(h,s,128);return s.ToString();}
    static List<nint> FindExplorer(){
        List<nint> all=[];
        EnumWindows((h,_)=>{if(ClassName(h)=="CabinetWClass")all.Add(h);return true;},0);
        return all;
    }
    int failures;
    static void Log(string message)=>File.AppendAllText(LogFile,message+Environment.NewLine);
    void Check(bool ok,string name){
        if(!ok)failures++;
        Log((ok?"PASS ":"FAIL ")+name);
    }
    static int Sample(string[] args){
        var app=new Application();
        int i=int.Parse(args[1]);
        var w=new Window{Title="Clothesline test "+i,Topmost=args.Contains("--front"),Left=220+i*65,Top=225+i*48,
            Width=i==0?1700:1510,Height=840,MinWidth=i==1&&!args.Contains("--narrow")?530:380,MinHeight=270,
            Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(new[]{"#e2eef8","#f3e2d8","#d4eee3","#eeddf4","#faeab5"}[i])),
            Content=new TextBlock{Text="晾衣绳  /  窗口测试  "+(i+1),FontSize=26,Margin=new Thickness(52)}};
        if(args.Contains("--tall")){
            w.MinHeight=new[]{167,427,417,607}[i];
            w.MinWidth=new[]{516,514,494,814}[i];
        }
        if(args.Contains("--limited")&&i==1)w.MinHeight=Math.Floor(SystemParameters.WorkArea.Height*.58);
        if(args.Contains("--columns-flow")){
            w.MinWidth=new[]{516,516,494,530,814}[i];
            w.MinHeight=new[]{167,167,547,415,547}[i];
        }
        if(args.Contains("--uneven")){
            w.MinWidth=new[]{814,492,516,516,516}[i];
            w.MinHeight=new[]{587,407,407,167,167}[i];
        }
        if(args.Contains("--strict")){
            w.MinWidth=new[]{516,440,734,380}[i];
            w.MinHeight=new[]{408,452,447,270}[i];
        }
        if(args.Contains("--client-caption"))InstallClientCaption(w);
        if(args.Contains("--isolated")){
            w.SourceInitialized+=(_,_)=>{
                var hwnd=new WindowInteropHelper(w).Handle;
                SetWindowLongW(hwnd,-16,GetWindowLongW(hwnd,-16)&~0x20000);
            };
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(args.Contains("--matrix")?125:50)};
        timer.Tick+=(_,_)=>w.Close();timer.Start();
        return app.Run(w);
    }
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    async Task CheckCtrl(nint a,nint b,nint c){
        var original=new Rect[]{new(120,780,850,500),new(120,130,850,580),new(1050,130,870,950)};
        var ids=new[]{a,b,c};
        async Task Reset(){
            for(int i=0;i<3;i++)Win.Place(ids[i],original[i]);
            Win.SetForegroundWindow(a);await Task.Delay(320);
            if(Win.RootAt(new Point(500,796))!=a)throw new Exception("test title bar obscured");
        }
        bool Unchanged()=>Win.Frame(b)==original[1]&&Win.Frame(c)==original[2];
        bool held=false;
        void Ctrl(bool down){
            if(held==down)return;
            if(down&&Win.ControlDown)throw new Exception("Control already down");
            keybd_event(0xA2,0x1D,down?0u:2u,0);held=down;
        }
        try{
            await Reset();
            Check(Unchanged(),"test layout");
            Ctrl(true);
            bool stable=true;
            await Pull(a,new(500,796),new(500,-340),24,i=>{
                if(i==14)Ctrl(false);
                stable&=Unchanged();
            });
            Check(stable&&Unchanged()&&Win.Frame(a)==original[0],"Ctrl release on overlap returns to original");
            await Reset();
            await Pull(a,new(500,796),new(0,-170),16);
            Check(Win.Frame(b).Height<original[1].Height,"normal push after Ctrl release");
            await Reset();
            bool pressed=false;
            await Pull(a,new(500,796),new(0,-300),24,i=>{
                if(i==12){pressed=!Unchanged();Ctrl(true);}
            });
            Ctrl(false);
            Check(pressed&&Unchanged(),"press Ctrl halfway");
            await Reset();
            Ctrl(true);stable=true;
            await Pull(a,new(500,796),new(200,-750),30,i=>stable&=Unchanged());
            Ctrl(false);
            await Task.Delay(350);
            Check(stable&&Unchanged(),"both neighbours unchanged throughout");
            Check(Win.IsIconic(a)&&cards.Contains(a)&&!Active.Contains(a),"hang with Ctrl");
            Check(labels.ContainsKey(a)&&Math.Abs(Canvas.GetLeft(labels[a].card)+51-700)<2,"drop position");
            Log("COMPLETE failures="+failures);
        }finally{Ctrl(false);}
    }
    [DllImport("user32.dll")] static extern bool PostMessageW(nint h,uint message,nint w,nint l);
    static void Move(Point p)=>SetCursorPos((int)Math.Round(p.X),(int)Math.Round(p.Y));
    async Task Pull(nint id,Point start,Vector travel,int steps=18,Action<int>? tick=null,int pause=130){
        if(Win.PrimaryDown||Win.GetAsyncKeyState(27)<0)throw new Exception("Input busy");
        Move(start);await Task.Delay(pause);
        var root=Win.RootAt(Win.Cursor);
        bool handle=gripOwner==id&&grip!=null&&new WindowInteropHelper(grip).Handle==root;
        if((Win.Cursor-start).Length>3||root!=id&&!handle||root==0)throw new Exception($"Not over expected target {start}, root={root}, expected={id}");
        if(id!=new WindowInteropHelper(this).Handle&&!testHandles.Contains(id))throw new Exception("Invalid test target");
        if(travel.Length>0)Log($"mouse {start} delta {travel} grip={handle} hit={Win.ResizeHit(id,Win.Cursor)}");
        mouse_event(2,0,0,0,0);
        try{
            await Task.Delay(65);
            for(int s=1;s<=steps;s++){
                if(Win.GetAsyncKeyState(27)<0)throw new Exception("cancelled");
                var pt=start+travel*((double)s/steps);
                Move(pt);await Task.Delay(19);tick?.Invoke(s);
            }
            await Task.Delay(65);
        }finally{mouse_event(4,0,0,0,0);}
        await Task.Delay(95);
        if(moving!=0)Check(false,"stuck after release");
    }
    async Task CheckRope(nint a,nint b,nint c){
        Topmost=false;Topmost=true;
        var handle=new WindowInteropHelper(this).Handle;
        double Center(nint id)=>Canvas.GetLeft(labels[id].card)+51;
        async Task Slide(nint id,double x,int down){
            var p=labels[id].card.PointToScreen(new Point(51,44));
            await Pull(handle,p,new Vector(x-Center(id),down));
            await Task.Delay(360);
        }
        await Task.Delay(400);
        var left=Center(a);var right=Center(b);var other=Center(c);
        var frames=testHandles.ToDictionary(h=>h,Win.Frame);
        await Slide(a,right,47);
        Check(Active.Count==0&&Center(a)==right&&Center(b)==left&&Center(c)==other,"swap occupied");
        await Slide(a,Width-118,8);
        Draw();await Task.Delay(320);
        Check(Center(a)==Width-118&&Center(b)==left&&Center(c)==other,"free position retained");
        Check(frames.All(k=>Win.Frame(k.Key)==k.Value),"reorder leaves windows untouched");
        await AddByMouse(a);
        var r=Win.Frame(a);
        var root=System.Windows.Automation.AutomationElement.FromHandle(a);
        var minButton=root.FindFirst(System.Windows.Automation.TreeScope.Descendants,
            new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty,"Minimize"));
        if(minButton==null)throw new Exception("missing minimize control");
        var btn=minButton.Current.BoundingRectangle;
        Log($"minimize {btn} frame {r}");
        if(!r.Contains(new Point(btn.X+btn.Width/2,btn.Y+btn.Height/2)))throw new Exception("button not inside sample");
        await Pull(a,new Point(btn.X+btn.Width/2,btn.Y+btn.Height/2),new(),0);
        await Task.Delay(510);
        Check(Win.IsIconic(a)&&!Active.Contains(a)&&cards.Contains(a),"minimize parks");
        Check(Math.Abs(Center(a)-Width/2)==Layout.RackClearance,"park beside rack");
        await AddByMouse(a);
        Check(Motion.Distance(r,Win.Frame(a))<4,"restored desktop frame");
        Switch(1);await Task.Delay(380);
        Switch(0);await Task.Delay(530);
        Check(Active.Contains(a)&&!cards.Contains(a)&&!Win.IsIconic(a),"workspace preserved");
        Log("COMPLETE failures="+failures);
    }
    async Task AddByMouse(nint h){
        await Task.Delay(360);
        var grid=labels[h].card;
        var p=grid.PointToScreen(new Point(51,44));
        await Pull(new WindowInteropHelper(this).Handle,p,new Vector(0,72),6);
        await Task.Delay(450);
        Check(Active.Contains(h)&&!Win.IsIconic(h),"card drag "+Win.Title(h));
    }
    async Task DropAt(nint id,Point p){
        await Task.Delay(400);
        var start=labels[id].card.PointToScreen(new Point(51,44));
        Rect preview=Rect.Empty;
        await Pull(new WindowInteropHelper(this).Handle,start,p-start,25,step=>{
            if(dropOutline is {Visibility:Visibility.Visible} o)
                preview=new Rect(Canvas.GetLeft(o)*dpi,Canvas.GetTop(o)*dpi,o.Width*dpi,o.Height*dpi);
        });
        await Task.Delay(470);
        var actual=Win.Frame(id);
        Check(Active.Contains(id)&&!Win.IsIconic(id)&&actual.Contains(p)&&Height==RibbonHeight,"drop "+p+" frame="+actual);
        Check(!preview.IsEmpty&&Motion.Distance(preview,actual)<36,"preview "+preview);
    }
    async Task CheckDropAndAxes(nint a,nint b,nint c){
        Topmost=false;Topmost=true;
        await DropAt(a,new Point(190,280));
        await DropAt(b,new Point(220,1280));
        await DropAt(c,new Point(2310,290));
        Check(Admission.Clear([Win.Frame(a),Win.Frame(b),Win.Frame(c)],1),"all three free");
        Hang(c);
        await Task.Delay(360);
        Check(Win.IsIconic(c),"parked before redrop");
        await DropAt(c,new Point(2360,180));
        Check(Admission.Clear([Win.Frame(a),Win.Frame(b),Win.Frame(c)],1),"minimized upper-right drop");
        Hang(c);
        await Task.Delay(320);
        Win.Place(a,new(115,117,1320,733));
        Win.Place(b,new(188,884,990,475));
        Win.SetForegroundWindow(b);
        await Task.Delay(370);
        async Task MoveB(int x,int y){
            var f=Win.Frame(b);
            await Pull(b,new Point(f.Left+320,f.Top+16),new Vector(x-f.Left,y-f.Top),30);
            await Task.Delay(240);
            Log($"frames {Win.Frame(a)} | {Win.Frame(b)}");
        }
        await MoveB(188,708);
        Check(Win.Frame(a).Width==1320&&Win.Frame(a).Height<733,"push from below");
        await MoveB(1510,500);
        var side=Win.Frame(a);
        Check(side.Right<Win.Frame(b).Left&&side.Height==733,"horizontal separation restores height");
        await MoveB(1060,500);
        var left=Win.Frame(a);
        Check(left.Height==side.Height&&left.Top==side.Top&&left.Width<side.Width&&left.Right<Win.Frame(b).Left,"push from right");
        await MoveB(1510,500);
        var prior=Win.Frame(a);
        var driver=Win.Frame(b);
        await Pull(b,new(driver.Left-1,driver.Y+180),new(-380,0),24);
        await Task.Delay(210);
        var squeezed=Win.Frame(a);
        Check(squeezed.Height==prior.Height&&squeezed.Width<prior.Width&&squeezed.Right<Win.Frame(b).Left,"resize from right "+squeezed);
        Log("COMPLETE failures="+failures);
    }
    async Task ZoomRoundtrip(nint id,bool button){
        Win.SetForegroundWindow(id);
        if(Win.IsZoomed(id)||Win.IsIconic(id))Win.Restore(id);
        await Task.Delay(200);
        var initial=new Rect(248,233,1260,810);
        Win.Place(id,initial);await Task.Delay(370);
        string label=ClassName(id)+" "+(button?"button":"double-click");
        async Task Click(){
            var r=Win.Frame(id);
            Point p=button?new(r.Right-69,r.Top+17):new(r.Left+610,r.Top+16);
            int hit=Win.ResizeHit(id,p);
            Log($"{label} click {p} hit {hit} native={Win.IsZoomed(id)} normal={Win.Save(id).normal.Rect}");
            if(button&&hit!=9&&hit!=1)throw new Exception("unexpected button hit");
            if(!button&&hit!=2&&!(ClassName(id)=="CabinetWClass"&&hit==1))throw new Exception("unexpected caption hit");
            await Pull(id,p,new(),0);
            if(!button)await Pull(id,p,new(),0,null,20);
            await Task.Delay(750);
        }
        await Click();
        var full=Win.Frame(id);
        Check(Motion.Distance(full,BoundsForGesture)<=4,label+" fill "+full);
        if(Motion.Distance(full,BoundsForGesture)>12)return;
        await Click();
        Check(!Win.IsZoomed(id)&&Motion.Distance(Win.Frame(id),initial)<=4,label+" restore "+Win.Frame(id));
    }
    async void RunLive(){
        var saved=Win.Cursor;
        var processes=new List<Process>();
        var folder="Clothesline-QA-"+Environment.ProcessId;
        nint explorer=0;
        File.WriteAllText(LogFile,"desktop "+primaryWork+" scale "+dpi+Environment.NewLine);
        try{
            if(browserCheck){await CheckBrowserLaunch();return;}
            if(apps){
                string profile=Path.Combine(Path.GetTempPath(),folder+"-Chrome");
                string dir=Path.Combine(Path.GetFullPath("obj"),folder);
                Directory.CreateDirectory(dir);
                for(int i=1;i<=12;i++)File.WriteAllText(Path.Combine(dir,$"Window test {i:00}.txt"),"Clothesline test");
                var original=FindExplorer();
                Process.Start(new ProcessStartInfo("explorer.exe",$"/n,\"{dir}\""){UseShellExecute=false})?.Dispose();
                for(int i=0;i<45&&explorer==0;i++){
                    await Task.Delay(100);
                    explorer=FindExplorer().FirstOrDefault(h=>!original.Contains(h)&&Win.Title(h).Contains(folder));
                }
                if(explorer==0)throw new Exception("no isolated Explorer window");
                testHandles.Add(explorer);
                var browser=Process.Start(new ProcessStartInfo(@"C:\Program Files\Google\Chrome\Application\chrome.exe",
                    $"--user-data-dir=\"{profile}\" --disable-background-networking --disable-sync --no-default-browser-check --no-first-run --new-window about:blank"){UseShellExecute=false})!;
                processes.Add(browser);
            }
            if(cornerChrome){
                string profile=Path.Combine(Path.GetTempPath(),folder+"-Chrome");
                processes.Add(Process.Start(new ProcessStartInfo(@"C:\Program Files\Google\Chrome\Application\chrome.exe",
                    $"--user-data-dir=\"{profile}\" --disable-background-networking --disable-sync --no-default-browser-check --no-first-run --new-window about:blank"){UseShellExecute=false})!);
            }
            for(int i=apps?2:cornerChrome?1:0;i<(isolationCheck?5:placementCheck||splitCheck?4:3);i++){
                var proc=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--sample "+i+(ctrlCheck||cycleCheck||splitCheck&&!cornerChrome||isolationCheck&&!guideCheck&&!flowCheck&&!previewCheck&&!launcherCheck?" --front":"")+(isolationCheck||splitCheck?" --isolated":"")+(cornerCheck||edges||bannerCheck||lanesCheck||doubleCheck?" --narrow":"")+(strictLanes?" --strict":"")+(bannerCheck?" --tall":"")+(doubleCheck&&i==1?" --client-caption":"")+(unevenCheck?" --uneven":"")+(columnsFlow?" --columns-flow":"")+(matrixCheck||stressCheck?" --matrix":"")+(limitedCheck?" --limited":"")){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden})!;
                processes.Add(proc);
            }
            foreach(var proc in processes){
                for(int j=0;j<60&&proc.MainWindowHandle==0;j++){await Task.Delay(80);proc.Refresh();}
                if(proc.MainWindowHandle==0)throw new Exception("Missing sample "+proc.Id);
                testHandles.Add(proc.MainWindowHandle);
            }
            var ids=processes.Select(p=>p.MainWindowHandle).ToArray();
            if(apps){
                ids=[ids[0],explorer,ids[1]];
                await Task.Delay(600);
                foreach(var id in ids){
                    Log($"fixture {ClassName(id)}");
                    if(Win.IsZoomed(id)||Win.IsIconic(id))Win.Restore(id);
                }
                await Task.Delay(260);
                Win.Place(ids[0],new(100,225,1690,830));
                Win.Place(ids[1],new(320,240,1640,830));
                await Task.Delay(400);
            }
            var (a,b,c)=(ids[0],ids[1],ids[2]);
            Rect[] Frames()=>ids.Select(Win.Frame).ToArray();
            string Coords()=>string.Join(" | ",Frames());
            Refresh();Draw();
            Log("samples "+Coords());
            if(perfCheck){await Bench(ids);return;}
            if(ropeCheck){await CheckRope(a,b,c);return;}
            if(zoomCheck||dropCheck||ctrlCheck||cycleCheck||placementCheck||splitCheck||columnCheck||isolationCheck){
                Log("Test run "+Environment.ProcessId);
                // A running older build only considers windows with a minimize
                // button. Exclude just the test fixtures from that build.
                if(Process.GetProcessesByName("Clothesline").Length>0){
                    foreach(var id in ids){
                        SetWindowLongW(id,-16,GetWindowLongW(id,-16)&~0x20000);
                        if((GetWindowLongW(id,-16)&0x20000)!=0)throw new Exception("fixture isolation");
                    }
                }
                if(menuCheck){await CheckMenus(ids);return;}
                if(companionCheck){await CheckCompanions(ids);return;}
                if(unevenCheck){await CheckUneven(ids);return;}
                if(ctrlGuideCheck){await CheckCtrlGuides(ids);return;}
                if(guideCheck){await CheckGuideDrags(ids);return;}
                if(columnsFlow){await CheckColumnFlow(ids);return;}
                if(previewCheck){await CheckPreviews(ids);return;}
                if(flowCheck){await CheckFlow(ids);return;}
                if(stressCheck){await CheckStress(ids);return;}
                if(doubleCheck){await CheckDoubles(ids);return;}
                if(launcherCheck){await CheckLaunchers(ids);return;}
                if(regionCheck){await CheckRegions(ids);return;}
                if(historyCheck){await CheckHistory(ids);return;}
                if(deskCheck){await CheckDeskKeys(ids);return;}
                if(matrixCheck){await CheckMatrix(ids);return;}
                if(fullCheck){await CheckFull(ids,processes);return;}
                if(isolationCheck){await CheckIsolation(ids);return;}
                if(placementCheck){await CheckPlacement(ids);return;}
                if(columnCheck){await CheckColumns(a,b,c);return;}
                if(dropCheck){await CheckDropAndAxes(a,b,c);return;}
                Active.AddRange(ids);cards.Clear();Draw();
                if(anchorCheck){await CheckAnchors(ids);return;}
                if(lanesCheck){await CheckLanes(ids);return;}
                if(bannerCheck){await CheckBanner(ids);return;} if(edges){await CheckEdges(ids);return;} if(splitCheck){await CheckSplit(ids);return;}
                if(cycleCheck){await CheckCycle(ids);return;} if(ctrlCheck){await CheckCtrl(a,b,c);return;}
                for(int i=0;i<ids.Length;i++){
                    await ZoomRoundtrip(ids[i],true);
                    await ZoomRoundtrip(ids[i],false);
                }
                Win.SetForegroundWindow(a);
                Win.Place(a,BoundsForGesture);
                await Task.Delay(450);
                await Pull(a,new(BoundsForGesture.Right-69,BoundsForGesture.Top+17),new(),0);
                await Task.Delay(710);
                var recovered=Win.Frame(a);
                Check(recovered.Width<BoundsForGesture.Width&&recovered.Height<BoundsForGesture.Height&&
                    WorkBounds.Inside(BoundsForGesture,recovered),"legacy restore "+recovered);
                Log("COMPLETE failures="+failures);
                return;
            }
            if(Environment.GetCommandLineArgs().Contains("--probe")){
                foreach(var id in ids){
                    Win.SetForegroundWindow(id);
                    await Task.Delay(180);
                    var requested=new Rect(90,150,1120,645);
                    var border=Win.Border(id,Win.Frame(id));
                    Log($"before {Win.Frame(id)} raw {Win.LiveFrame(id,new Thickness())} border {border} min {Win.Minimum(id,Win.Frame(id),dpi)}");
                    foreach(int pad in new[]{0,4,7,8,12,0}){
                        int flag=0x4114; requested.X=2560-requested.Width-pad;
                        Win.Probe(id,requested,border,flag);
                        await Task.Delay(230);
                        Log($"{flag:X} pad {pad} sent {requested} frame {Win.Frame(id)} raw {Win.LiveFrame(id,new Thickness())} border {Win.Border(id,Win.Frame(id))}");
                    }
                    Win.PlaceLive(id,requested,border,false);
                    await Task.Delay(200);
                    Log($"live sent {requested} frame {Win.Frame(id)} raw {Win.LiveFrame(id,new Thickness())}");
                }
                return;
            }
            await AddByMouse(a);
            var first=Win.Frame(a);
            await AddByMouse(b);
            Check(Admission.Clear(Frames()[..2],1)&&Win.Frame(a).Width==first.Width&&Frames()[..2].All(f=>WorkBounds.Inside(BoundsForGesture,f)),"wide pair "+Coords());
            await AddByMouse(c);
            Check(Admission.Clear(Frames(),1)&&Frames().All(f=>WorkBounds.Inside(BoundsForGesture,f)),"three "+Coords());
            var start=new Rect[]{new(0,117,1010,1120),new(1053,117,1384,645),new(1049,774,880,512)};
            async Task Reset(){
                for(int i=0;i<3;i++){
                    if(Win.IsZoomed(ids[i])||Win.IsIconic(ids[i])){Win.Restore(ids[i]);await Task.Delay(180);}
                    Win.Place(ids[i],start[i]);
                }
                Win.SetForegroundWindow(a);
                await Task.Delay(300);Log("reset "+Coords());
            }
            await Reset();
            var trace=new List<Rect[]>();
            int titleX=apps?510:350;
            var menuHandle=new WindowInteropHelper(this).Handle;
            await Pull(menuHandle,new(Width/2-45,86),new(),0);
            await Task.Delay(340);
            Check(current==1&&ids.All(Win.IsIconic),"switch away");
            await Pull(menuHandle,new(Width/2-88,86),new(),0);
            await Task.Delay(420);
            Check(current==0&&ids.All(h=>!Win.IsIconic(h))&&Frames().SequenceEqual(start),"switch back "+Coords());
            await Pull(a,new(titleX,133),new(530,8),35,i=>trace.Add(Frames()));
            await Task.Delay(190);
            var end=Frames();
            Log("forward "+Coords());
            Check(trace.All(f=>Enumerable.Range(1,2).All(i=>f[i].Top==start[i].Top&&f[i].Height==start[i].Height)),"stable rows");
            Check(end[1].Left>1500&&end[2].Left>1500&&Admission.Clear(end,1)&&end.All(f=>WorkBounds.Inside(BoundsForGesture,f)),"parallel");
            Log("trace "+string.Join(" ",trace.Select(f=>$"{f[0].X}/{f[1].X}/{f[2].X}")));
            var steady=trace.Skip(5).ToArray();
            Log($"following difference mean={steady.Average(f=>Math.Abs(f[1].X-f[2].X)):0.0} max={steady.Max(f=>Math.Abs(f[1].X-f[2].X))}");
            if(apps&&end[1].Width>820&&end[1].Height>520){
                int x=(int)end[1].Left+240,y=(int)end[1].Top+145;
                if(new Point[]{new(x,y),new(x+570,y),new(x,y+350),new(x+570,y+350)}.All(p=>Win.RootAt(p)==b)){
                    using var bmp=new System.Drawing.Bitmap(570,350);
                    using(var gfx=System.Drawing.Graphics.FromImage(bmp))gfx.CopyFromScreen(x,y,0,0,bmp.Size);
                    bmp.Save("qa/Explorer-after.png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            await Pull(a,new(end[0].Left+titleX,end[0].Top+16),new(-end[0].Left,117-end[0].Top),30);
            await Task.Delay(180);
            Check(Frames().Zip(start).All(v=>Motion.Distance(v.First,v.Second)<8),"recovery "+Coords());
            await Reset();
            var edge=Win.Frame(a);
            await Pull(a,new(edge.Right+1,470),new(240,0),20);
            var released=Frames();
            Move(new(1550,600));await Task.Delay(380);
            Check(released.SequenceEqual(Frames())&&moving==0,"release "+Coords());
            Check(Win.Frame(a).Width>1200&&Win.Frame(b).Left>=Win.Frame(a).Right&&Admission.Clear(Frames(),1)
                &&Frames().All(f=>WorkBounds.Inside(BoundsForGesture,f)),"edge resize");
            await Reset();
            Win.Place(a,new Rect(210,250,710,790));
            await Task.Delay(230);
            var old=Win.Frame(a);
            await Pull(a,new(old.Right+1,520),new(90,0),10);
            var after=Win.Frame(a);
            Check(after.Width==old.Width+180&&after.Left==old.Left-90,"center anchor "+after);
            await Reset();
            await Pull(a,new(titleX,133),new(),0);
            await Pull(a,new(titleX,133),new(),0,null,20);
            await Task.Delay(870);
            Check(!Win.IsZoomed(a)&&Motion.Distance(BoundsForGesture,Win.Frame(a))<5,"maximize "+Win.Frame(a));
            await Reset();
            await Pull(a,new(titleX,133),new(200,-90),12);
            await Task.Delay(380);
            Check(!Active.Contains(a)&&Win.IsIconic(a)&&cards.Contains(a),"hang via title bar "+Coords());
            if(Win.IsIconic(a)&&labels.ContainsKey(a)){
                await AddByMouse(a);
                Check(!Win.IsIconic(a)&&Active.Count==3&&Admission.Clear(Frames(),1),"restore hung Chrome "+Coords());
            }
            Log("COMPLETE failures="+failures);
        }catch(Exception ex){failures++;Log("ABORT "+ex);}
        finally{
            if(!browserCheck&&!menuCheck&&!companionCheck&&!perfCheck&&!regionCheck&&!matrixCheck&&!columnsFlow&&!unevenCheck&&!ctrlGuideCheck)Move(saved);
            if(explorer!=0&&Win.Title(explorer).Contains(folder))PostMessageW(explorer,16,0,0);
            foreach(var proc in processes){
                if(!proc.HasExited&&testHandles.Contains(proc.MainWindowHandle))PostMessageW(proc.MainWindowHandle,16,0,0);
                proc.Dispose();
            }
            originals.Clear();
            Close();
        }
    }
}

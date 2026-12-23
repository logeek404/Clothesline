using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class Line : Window {
    readonly List<nint>[] spaces=[[],[],[],[]];
    readonly List<nint> cards=[];
    readonly Dictionary<nint,long> visits=[];
    readonly Dictionary<nint,(uint pid,Win.Placement pos)> originals=[];
    readonly Dictionary<nint,Rect> positions=[];
    readonly Dictionary<nint,Rect> hungFrames=[];
    readonly Dictionary<nint,Rect> parked=[];
    readonly HashSet<nint> restoringWindows=[];
    readonly HashSet<nint> joining=[];
    readonly Dictionary<nint,Size> sizes=[];
    readonly Dictionary<nint,(double x,long order)> pins=[];
    long sequence;
    readonly Dictionary<nint,ImageSource?> icons=[];
    readonly DispatcherTimer scan=new(){Interval=TimeSpan.FromSeconds(1.5)};
    readonly DispatcherTimer watch=new(){Interval=TimeSpan.FromMilliseconds(12)};
    int current;
    List<nint> Active=>spaces[current];
    double dpi=1;
    Rect screen,area,primaryWork;
    nint hook,moving,drag,foregroundHook,locationHook,minimizeHook,destroyHook;
    Rect before;
    bool titleDrag,hot,fold,wasZoomed,freeMove;
    Win.Placement dragOrigin;
    readonly Win.Event handler;
    readonly Canvas canvas=new();
    [STAThread] static int Main(string[] args){
#if LIVE_CHECK
        if(args.Contains("--sample"))return Sample(args);
        if(args.Contains("--inventory"))return new Line(false).CheckInventory();
        if(args.Contains("--jump-check"))return CheckJumpLists();
        if(args.Contains("--guide-render")){
            try{return new Line(false).CheckGuides();}
            catch(Exception ex){System.IO.File.AppendAllText("qa/guides.log","FAIL "+ex);return 1;}
        }
        liveCheck=args.Contains("--live");
#endif
        if(args.Contains("--geometry"))return GeometryTests.Run();
        bool test=args.Contains("--test");
        string instance="Clothesline.Desktop.01"+test;
#if LIVE_CHECK
        if(liveCheck&&(zoomCheck||dropCheck||ctrlCheck||ropeCheck||cycleCheck||placementCheck||splitCheck||columnCheck||isolationCheck))instance+=".IsolatedQA";
#endif
        using var mutex=new Mutex(true,instance,out bool first);
        if(!first){
            if(!test)MessageBox.Show("晾衣绳已在运行。请先通过衣架的「···」退出旧版，再启动新版。","晾衣绳");
            return 0;
        }
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        var window=new Line(test);
        return app.Run(window);
    }
    Line(bool test){
        handler=OnEvent;
        Title="晾衣绳 · Clothesline";
        WindowStyle=WindowStyle.None; AllowsTransparency=true;Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=true;ShowActivated=false;
        SourceInitialized+=(_,_)=>{
            var overlay=new WindowInteropHelper(this).Handle;
            // The interactive rope is a separate HWND from the taskbar panel.
            MarkToolWindow(overlay,true);
        };
        Left=0;Top=0;Width=SystemParameters.PrimaryScreenWidth;Height=RibbonHeight;
        Content=canvas;FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
        Loaded+=(_,_)=>{
            dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
            screen=new Rect(0,0,Width*dpi,SystemParameters.PrimaryScreenHeight*dpi);
            var work=SystemParameters.WorkArea;
            primaryWork=Win.PrimaryWork(new Rect(work.X*dpi,work.Y*dpi,work.Width*dpi,work.Height*dpi));
            area=new Rect((work.X+18)*dpi,(work.Y+117)*dpi,(work.Width-36)*dpi,Math.Max(240,work.Height-135)*dpi);
            InstallControls();
            if(test){RunTests();return;}
            LoadDesks();
            RefreshLaunchers();
            InstallHotkeys();
#if LIVE_CHECK
            if(liveCheck){Win.TestFilter=h=>testHandles.Contains(h);isolation=false;}
#endif
            hook=Win.SetWinEventHook(10,11,0,handler,0,0,2);
            foregroundHook=Win.SetWinEventHook(3,3,0,handler,0,0,2);
            locationHook=Win.SetWinEventHook(0x800B,0x800B,0,handler,0,0,2);
            minimizeHook=Win.SetWinEventHook(0x16,0x16,0,handler,0,0,2);
            destroyHook=Win.SetWinEventHook(0x8001,0x8001,0,handler,0,0,2);
            pendingTimer.Tick+=(_,_)=>FlushPending();
            Refresh();if(canvas.Children.Count==0)Draw();
            if(hook==0)Hint("无法监听窗口拖动");
            scan.Tick+=(_,_)=>Refresh();scan.Start();
            watch.Tick+=OnDragFrame;
            EnableGrips();
#if LIVE_CHECK
            if(liveCheck)RunLive();
#endif
        };
        Closing+=(_,_)=>{
            menuTicket++;
            if(launcherMenu!=null)launcherMenu.IsOpen=false;
            // A fading WPF popup can hold mouse capture past Closed. Release
            // before the dispatcher shuts down the tablet input worker.
            if(Mouse.Captured!=null)Mouse.Capture(null);
        };
        Closed+=(_,_)=>{
            HidePreviews();
            SyncBorderClicks(true);SyncSideKeys(true);RemoveHotkeys();editor?.Close();picker?.Close();
            CancelMotion();DisableGrips();
            RemoveControls();
            scan.Stop();StopTracking();pendingTimer.Stop();
            if(foregroundHook!=0)Win.UnhookWinEvent(foregroundHook);
            if(locationHook!=0)Win.UnhookWinEvent(locationHook);
            if(minimizeHook!=0)Win.UnhookWinEvent(minimizeHook);
            if(destroyHook!=0)Win.UnhookWinEvent(destroyHook);
            if(hook!=0)Win.UnhookWinEvent(hook);
            foreach(var (h,old) in originals){
                if(Win.Pid(h)!=old.pid)continue;
                var p=old.pos;p.flags|=4;
                Win.SetWindowPlacement(h,ref p);
            }
        };
    }
    void Refresh(){
        if(drag!=0||moving!=0||transitioning)return;
        RefreshLaunchers();
        primaryWork=Win.PrimaryWork(primaryWork);
        var found=Win.All(screen);
        foreach(var h in companions.Keys.Except(found).ToArray())companions.Remove(h);
        found.RemoveAll(h=>IsCompanion(h));
        if(picker!=null&&!found.Contains(pickerTarget))picker.Close();
        if(!isolation)foreach(var h in found)Protect(h);
        var previous=cards.ToArray();
        bool changed=false;
        foreach(var (h,old) in originals.ToArray()){
            if(Win.Pid(h)==old.pid&&Win.Eligible(h))continue;
            for(int index=0;index<spaces.Length;index++){
                var group=spaces[index];
                if(group.Contains(h))LeavingDesk(index,h);
                histories[index].Forget(h);
                if(!group.Remove(h))continue;
                changed=true;
                refillHistory.Remove(index);
                if(group==Active){picker?.Close();QueueRefill();}
                else if(group.Count>0)pendingRefill.Add(index);
            }
            positions.Remove(h);originals.Remove(h);pins.Remove(h);sizes.Remove(h);
            restoreFrames.Remove(h);retryAfter.Remove(h);hungFrames.Remove(h);
            columnRestores.Remove(h);
            parked.Remove(h);minimizedByUs.Remove(h);
        }
        cards.RemoveAll(h=>!found.Contains(h));
        foreach(var h in visits.Keys.Except(found).ToArray())visits.Remove(h);
        foreach(var h in Active.ToArray())
            if(found.Contains(h)&&ReturnMinimized(h))changed=true;
        foreach(var h in found)
            if(!cards.Contains(h)&&!spaces.Any(s=>s.Contains(h)))cards.Add(h);
        if(isolation){
            foreach(var h in found)EnforceWorkspace(h);
            initialSweep=false;
        }
        foreach(var h in icons.Keys.Except(found).ToArray())icons.Remove(h);
        if(changed||!cards.SequenceEqual(previous))Draw();
        else foreach(var (h,(card,label)) in labels){
            var title=Win.Title(h);
            if(label.Text==title)continue;
            label.Text=title;
            card.ToolTip=title+"\n横拖换位 · 下拉加入衣架 · 拖到桌面指定位置 · 右键收回";
        }
    }
    void Remember(nint h)=>originals.TryAdd(h,(Win.Pid(h),Win.Save(h)));
    async void ArrangeGroup(){
        if(Active.Count==0||joining.Count>0)return;
        History.Clear();
        vacancies.Remove(current);
        refillHistory.Remove(current);
        pendingRefill.Remove(current);
        if(Active.Count>1){
            await Repack(false);
            return;
        }
        ResetMotion();
        var group=Active.ToArray();
        foreach(var h in group)restoreFrames.Remove(h);
        positions[group[0]]=SingleWindow(group[0]);
        await Reveal(group);
    }
    async Task Reveal(nint[] group){
        var restoring=group.Where(h=>Win.IsIconic(h)||Win.IsZoomed(h)).ToArray();
        int version=gestureVersion;
        bool Stale()=>closing||version!=gestureVersion||!group.SequenceEqual(Active);
        foreach(var h in restoring){minimizedByUs.Remove(h);restoringWindows.Add(h);Win.Restore(h);}
        if(restoring.Length>0){
            for(int i=0;i<25&&!Stale()&&restoring.Any(h=>Win.IsIconic(h)||Win.IsZoomed(h));i++)await Task.Delay(16);
            // A restored HWND can report its normal state one compositor
            // frame before its extended border is measurable.
            await Task.Delay(65);
            foreach(var h in restoring)restoringWindows.Remove(h);
        }
        if(Stale())return;
        foreach(var h in group){
            if(!positions.TryGetValue(h,out var r))continue;
            var actual=Win.Frame(h);
            if(Win.IsIconic(h)||!Win.PlaceLive(h,r,Win.Border(h,actual),actual.Size==r.Size))
                Hint("窗口无法调整，请检查应用权限");
            else Win.SetForegroundWindow(h);
        }
        if(restoring.Length==0)return;
        await Task.Delay(145);
        if(Stale())return;
        foreach(var h in restoring){
            if(Win.IsIconic(h)||Win.IsZoomed(h)||!positions.TryGetValue(h,out var target))continue;
            var actual=Win.Frame(h);
            if(actual!=target&&Motion.Distance(target,actual)<=64)
                Win.PlaceLive(h,target,Win.Border(h,actual),actual.Size==target.Size);
        }
    }
    // Commands share one dispatcher, but their native placements finish
    // asynchronously. Preserve the user's order across those await points.
    readonly Queue<Func<Task>> requests=[];
    readonly HashSet<nint> opening=[];
    bool processing;
    async void Schedule(Func<Task> request){
        if(closing)return;
        requests.Enqueue(request);
        if(processing)return;
        processing=true;
        try{
            while(!closing&&requests.TryDequeue(out var next)){
                while(!closing&&(moving!=0||drag!=0||transitioning||joining.Count>0||
                    restoringWindows.Count>0||Active.Any(pushing.Contains)))await Task.Delay(16);
                if(!closing)await next();
            }
        }finally{processing=false;}
    }
    void AddCard(nint h,Point? drop=null,DropLayout? preview=null){
        if(closing||!opening.Add(h))return;
        var pid=Win.Pid(h);
        Schedule(async ()=>{
            try{
                if(pid!=0&&Win.Pid(h)==pid&&Win.Eligible(h))await JoinCard(h,drop,preview);
            }finally{opening.Remove(h);browserJoins.Remove(h);}
        });
    }
    async Task JoinCard(nint h,Point? drop,DropLayout? preview){
        if(!Win.IsWindowAlive(h)||Active.Contains(h))return;
        if(IsCompanion(h,true)){
            minimizedByUs.Remove(h);
            if(cards.Remove(h))Draw();
            if(Win.IsIconic(h))Win.Restore(h);
            Win.SetForegroundWindow(h);
            return;
        }
        if(picker!=null){picker.Activate();return;}
        if(!await RestoreBeforeJoin(h)){
            if(!closing&&!Active.Contains(h)&&Win.IsWindowAlive(h)){
                PutAway(h);Draw();Hint("未能还原原布局，新窗口已收回");
            }
            return;
        }
        if(Active.Count>=4){PickReplacement(h);return;}
        if(Win.Pid(h)==0)return;
        if(!cards.Remove(h)){
            int old=Array.FindIndex(spaces,s=>s.Contains(h));
            if(!drop.HasValue||old<0||old==current)return;
            LeavingDesk(old,h);
            spaces[old].Remove(h);
            histories[old].Forget(h);
            refillHistory.Remove(old);
            if(spaces[old].Count>0)pendingRefill.Add(old);
        }
        pendingRefill.Remove(current);
        minimizedByUs.Remove(h);
        bool returning=parked.Remove(h,out var prior)&&drop==null&&WorkBounds.Inside(BoundsForGesture,prior);
        ResetMotion();
        Remember(h);
        Active.Add(h);
        Draw();
        if(Active.Count==1&&drop==null&&!returning){ArrangeGroup();return;}
        var group=Active;
        joining.Add(h);
        if(Win.IsIconic(h)||Win.IsZoomed(h)){
            Win.Restore(h);
            for(int i=0;i<25&&(Win.IsIconic(h)||Win.IsZoomed(h));i++)await Task.Delay(16);
            // Wait for the compositor to publish the restored frame bounds.
            await Task.Delay(32);
        }
        try{
            if(closing||Active!=group||!group.Contains(h))return;
            if(Win.IsIconic(h)||Win.IsZoomed(h)){
                Win.ShowWindowAsync(h,9);
                await Task.Delay(150);
                if(closing||Active!=group||!group.Contains(h))return;
                if(Win.IsIconic(h)||Win.IsZoomed(h)){
                    group.Remove(h);cards.Add(h);Draw();Hint("窗口无法还原，请检查应用权限");return;
                }
            }
            await PlaceIncoming(h,drop,returning?prior:null,preview);
        }finally{joining.Remove(h);}
    }
    bool ReturnMinimized(nint h){
        if(!Active.Contains(h)||joining.Contains(h)||restoringWindows.Contains(h)||
            moving==h||drag!=0||!Win.IsIconic(h))return false;
        if(positions.TryGetValue(h,out var frame))parked[h]=hungFrames[h]=frame;
        Hang(h,false);
        return true;
    }
    void Hang(nint h,bool redraw=true,double? x=null,bool refill=true,Gesture? dragStart=null){
        ParkCompanions(h,false);
        bool removed=Active.Contains(h)&&refill;
        if(removed){
            LeavingDesk(current,h,dragStart);
            RememberLayout(h);
        }
        if(Active.Contains(h))picker?.Close();
        ResetMotion(false);
        columnRestores.Remove(h);
        if(!Win.IsIconic(h)&&!Win.IsZoomed(h))hungFrames[h]=Win.Frame(h);
        restoreFrames.Remove(h);
        Remember(h);
        foreach(var group in spaces)group.Remove(h);
        positions.Remove(h);
        RecentCard(h,x);
        if(!Win.IsIconic(h))PutAway(h);
        fold=false;
        if(redraw)Draw(h);
        if(removed)QueueRefill();
    }
    void Switch(int index,nint focus=0)=>Schedule(()=>SwitchTo(index,focus));
    async Task SwitchTo(int index,nint focus=0,int direction=0){
        switchingDesk=true;
        try{await ChangeDesk(index,focus,direction);}
        finally{switchingDesk=false;}
    }
    async Task ChangeDesk(int index,nint focus,int direction){
        picker?.Close();
        CancelMotion();gestureVersion++;
        var outgoing=index==current?Array.Empty<nint>():Active.ToArray();
        if(index!=current){
            launches.Clear();
            foreach(var h in Active){
                ParkCompanions(h,true);
                if(!Win.IsIconic(h)&&!Win.IsZoomed(h))positions[h]=Win.Frame(h);
                PutAway(h);
            }
            if(direction==0)direction=Math.Sign(index-current);
            current=index;Draw();
            if(rack!=null){
                var slide=new TranslateTransform();
                rack.RenderTransform=slide;
                Tween(slide,TranslateTransform.XProperty,direction*32,0,250,true);
            }
        }
        await Reveal(Active.ToArray());
        RevealCompanions();
        for(int i=0;i<20&&!closing&&outgoing.Any(h=>Win.IsWindowAlive(h)&&!Win.IsIconic(h));i++)
            await Task.Delay(16);
        if(closing)return;
        if(current==index&&pendingRefill.Contains(index))QueueRefill();
        if(focus!=0&&current==index&&Active.Contains(focus))Win.SetForegroundWindow(focus);
    }
    void OnEvent(nint _,uint code,nint h,int obj,int child,uint thread,uint time){
        if(code==0x8001){
            // Remove a closed window promptly instead of waiting for the
            // periodic scan. Defer enumeration until destruction completes.
            if(obj==0&&child==0&&h!=0&&!closing&&(Active.Contains(h)||pickerTarget==h))
                Dispatcher.BeginInvoke(()=>{if(!closing&&(Active.Contains(h)||pickerTarget==h))Refresh();});
            return;
        }
        if(code==0x16){
            if(Active.Contains(h)){pending.Add(h);pendingTimer.Start();}
            return;
        }
        if(code==3||code==0x800B){
            if(code==3&&(Active.Contains(h)||cards.Contains(h)))visits[h]=++sequence;
            if(code==0x800B&&h!=0&&h==moving&&obj==0&&child==0&&gesture is {OwnsResize:false}){
                // Use the OS move notification instead of waiting for another
                // composition tick before issuing the dependent window moves.
                OnDragFrame(null,EventArgs.Empty);
                return;
            }
            if(h!=0&&obj==0&&child==0&&moving!=h&&gesture?.Ids.Contains(h)!=true&&!pushing.Contains(h)&&!closing){
                pending.Add(h);
                pendingTimer.Start();
            }
            return;
        }
        if(code==10){
            if(!Win.PrimaryDown||!Win.Eligible(h)||IsCompanion(h))return;
            if(moving==h&&gesture?.CtrlOrigin!=null)return;
            if(moving!=0)FinishTracking(moving,true);
            freeMove=Win.ControlDown;
            moving=h;before=Win.Frame(h);dragOrigin=Win.Save(h);wasZoomed=Win.IsZoomed(h);
            var p=Win.Cursor;
            BeginGesture(h,p);
#if LIVE_CHECK
            if(liveCheck)Log($"OS start {before} at {p}");
#endif
            titleDrag=wasZoomed||Win.ResizeHit(h,p)==2||
                (p.Y>=before.Top+3*dpi&&p.Y<before.Top+85*dpi&&p.X>before.Left+5*dpi&&p.X<before.Right-5*dpi);
            StartTracking();CheckDrop();return;
        }
        if(gesture?.OwnsResize!=true)FinishTracking(h,Win.GetAsyncKeyState(27)<0);
    }
    void FinishTracking(nint h,bool cancel){
        if(h!=moving||h==0)return;
        moving=0;
        StopTracking();
        var g=gesture;gesture=null;
        var release=g?.Up?.point??Win.Cursor;
        bool ctrl=g?.Up?.ctrl??Win.ControlDown;
        var preview=splitPreview;
        var previewPoint=lastSplitPoint;
        ClearSplit();
        bool bypass=(freeMove||ctrl)&&g?.OwnsResize!=true&&g?.Resizing!=true;
        freeMove=false;
        if(g?.OwnsResize==true)EndGrip();
        if(cancel||!Win.IsWindowAlive(h)){
            if(g!=null&&(!bypass||g.Last!=null))ApplyFrames(g,g.Initial,true,!g.OwnsResize);
            if(hot){hot=false;Draw();}
            return;
        }
        bool wasHot=hot;hot=false;
        var rect=g==null?Win.Frame(h):Win.LiveFrame(h,g.Borders[0]);
        bool resize=g?.Resizing==true||Math.Abs(rect.Width-before.Width)>2||Math.Abs(rect.Height-before.Height)>2;
        bypass&=!resize||wasZoomed;
        if(bypass)FreezeLayout(g);
        bool drop=(titleDrag||!resize&&IsTranslation(rect))&&InZone(release)&&Win.GetAsyncKeyState(27)>=0;
#if LIVE_CHECK
        if(liveCheck)Log($"finish {rect} pointer={release} title={titleDrag} drop={drop} resize={g?.Resizing}");
#endif
        if(drop&&g?.OwnsResize!=true&&(!resize||wasZoomed||Win.IsZoomed(h))){
            if(!bypass&&Active.Count==4&&g?.Last!=null)ApplyFrames(g,g.Initial,false,true);
            else if(!bypass)ReleaseNeighbours(g);
            originals.TryAdd(h,(Win.Pid(h),dragOrigin));
            Hang(h,x:release.X/dpi,dragStart:g);return;
        }
        if(wasHot)Draw();
        if(bypass){
            var chosen=ctrl&&preview!=null&&(previewPoint-release).Length<=2*dpi
                ?preview:SplitAt(g,release,rect,ctrl);
            if(g!=null&&chosen is LocalSplit plan){
                CommitSplit(g,plan);
                return;
            }
            if(g!=null&&!Win.IsIconic(h)&&!Win.IsZoomed(h)&&RejectOverlap(g,rect,release))return;
            if(Active.Contains(h)){
                recovery.Remove(current);
                if(!Win.IsIconic(h)&&!Win.IsZoomed(h))positions[h]=rect;
            }
            Protect(h);
            return;
        }
        if(Win.IsIconic(h)||Win.IsZoomed(h)||!OnPrimary(rect))ReleaseNeighbours(g);
        if(Win.IsIconic(h))return;
        if(!Active.Contains(h)||Win.IsZoomed(h)){
            Protect(h,resize&&!wasZoomed);return;
        }
        bool primary=OnPrimary(rect);
        if(primary&&g!=null){
            TrackGesture(g,release,rect,true);
            return;
        }
        if(!primary){positions[h]=rect;return;}
        if(primary&&resize)rect=Layout.Below(rect,CeilingY);
        foreach(var other in Active.Where(x=>x!=h&&!Win.IsIconic(x)&&!Win.IsZoomed(x))){
            var old=Win.Frame(other);
            var fit=Layout.Fit(resize?before:rect,rect,old,dpi,resize);
            if(resize&&old!=fit){
                if(!area.Contains(fit))continue;
                positions[other]=fit;Win.MoveOnly(other,fit);
            }
            if(!resize)rect=fit;
        }
        if(primary&&rect.Top<CeilingY){
            Protect(h);return;
        }
        if(primary&&resize)sizes[h]=rect.Size;
        positions[h]=rect;
        if(rect!=Win.Frame(h))Win.Place(h,rect);
    }
    bool OnPrimary(Rect r)=>screen.Contains(r.Left+r.Width/2,r.Top+r.Height/2);
    // Chromium may cross the top edge before it reports MOVESIZESTART.
    bool IsTranslation(Rect r)=>r.Size==before.Size&&(r.Location-before.Location).Length>=4;
    bool InZone(Point p)=>screen.Contains(p)&&p.Y<68*dpi;
    void CheckDrop(){
        showTargets=false;
        var p=Win.Cursor;
        LocalSplit? plan=null;
        if(!wasZoomed&&!Win.IsIconic(moving)&&!Win.IsZoomed(moving)){
            var r=gesture==null?Win.Frame(moving):Win.LiveFrame(moving,gesture.Borders[0]);
            if(gesture?.Resizing!=true&&IsTranslation(r))titleDrag=true;
            bool resizing=gesture?.Resizing==true||Math.Abs(r.Height-before.Height)>2||Math.Abs(r.Width-before.Width)>2;
            if(!resizing&&(freeMove||Win.ControlDown)){
                // Latch for the rest of this drag, even if Ctrl comes up first.
                freeMove=true;
                FreezeLayout(gesture);
                plan=SplitAt(gesture,p,r,Win.ControlDown);
            }else if(gesture!=null&&OnPrimary(r)&&Active.Contains(moving)){
                TrackGesture(gesture,p,r,false);
            }else if(Math.Abs(r.Height-before.Height)>2||Math.Abs(r.Width-before.Width)>2){
                titleDrag=false;
            }
        }
        bool next=titleDrag&&InZone(p);
        if(next!=hot){hot=next;Draw();}
        PreviewSplit(plan);
        if(next&&marker!=null)Canvas.SetLeft(marker,Math.Clamp(p.X/dpi,Math.Floor(Width/2)+Layout.RackClearance,Width-Layout.RopeEdge)-5);
    }
}

using System.Windows;
using System.Windows.Threading;
using System.Diagnostics;

static class WorkBounds {
    public static Rect Usable(Rect work,double ceiling){
        double top=Math.Clamp(Math.Ceiling(ceiling),work.Top,work.Bottom-1);
        return new Rect(work.Left,top,work.Width,work.Bottom-top);
    }
    public static Rect Fit(Rect bounds,Rect frame,bool maximize,bool resize){
        if(maximize)return bounds;
        double height=Math.Min(frame.Height,bounds.Height);
        if(resize&&frame.Top<bounds.Top)height=Math.Min(height,Layout.Below(frame,bounds.Top).Height);
        double width=Math.Min(frame.Width,bounds.Width);
        return new Rect(Math.Clamp(frame.X,bounds.Left,bounds.Right-width),
            Math.Clamp(frame.Y,bounds.Top,bounds.Bottom-height),width,height);
    }
    public static bool Inside(Rect bounds,Rect r)=>r.Left>=bounds.Left&&r.Top>=bounds.Top&&
        r.Right<=bounds.Right&&r.Bottom<=bounds.Bottom;
    public static bool Matches(Rect r,Rect expected)=>Motion.Distance(r,expected)<=12;
}

partial class Line {
    readonly Dictionary<nint,(uint pid,Rect original,Rect full)> restoreFrames=[];
    readonly HashSet<nint> pending=[],pushing=[];
    readonly DispatcherTimer pendingTimer=new(){Interval=TimeSpan.FromMilliseconds(35)};
    readonly Dictionary<nint,long> retryAfter=[];
    void FlushPending(){
        pendingTimer.Stop();
        var batch=pending.ToArray();pending.Clear();
        foreach(var h in batch)
            if(Win.Root(h)&&Win.Eligible(h)){
                if(ReturnMinimized(h))Draw(h);
                else if(isolation)EnforceWorkspace(h);
                else Protect(h);
            }
    }
    double CeilingY=>primaryWork.Top+Math.Ceiling((fold?36:117)*dpi);
    Rect BeforeFill(nint h,Rect frame){
        // An ordinary maximize can sit on top of a double-click layout fill.
        // A manual move, on the other hand, supersedes the old restore record.
        var pid=Win.Pid(h);
        var original=frame;
        if(restoreFrames.TryGetValue(h,out var zoom)&&zoom.pid==pid&&WorkBounds.Matches(original,zoom.full))
            original=zoom.original;
        if(columnRestores.TryGetValue(h,out var column)&&column.pid==pid&&WorkBounds.Matches(original,column.filled))
            original=column.original;
        return original==frame?frame:WorkBounds.Fit(BoundsForGesture,original,false,false);
    }
    // A fitted column is part of the visible layout. Only unwind a global
    // maximize (including a nested fill), or an intentional rotation.
    Rect BeforeAdmission(nint h,Rect frame){
        if(Active.Count>=2&&!(restoreFrames.TryGetValue(h,out var zoom)&&
            zoom.pid==Win.Pid(h)&&WorkBounds.Matches(frame,zoom.full)))return frame;
        return BeforeFill(h,frame);
    }
    async Task<bool> RestoreBeforeJoin(nint incoming=0){
        var group=Active;
        var pid=incoming==0?0:Win.Pid(incoming);
        int version=gestureVersion;
        bool Current()=>!closing&&group==Active&&version==gestureVersion&&(incoming==0||Win.Pid(incoming)==pid);
        if(incoming!=0)joining.Add(incoming);
        List<nint> restoring=[];
        try{
            // Protect publishes the pre-maximize rectangle only after Windows
            // has confirmed the fitted frame. Don't read an intermediate frame.
            for(int i=0;Current()&&(transitioning||group.Any(pushing.Contains));i++){
                if(i>=75)return false;
                await Task.Delay(16);
            }
            if(!Current())return false;
            foreach(var h in group.ToArray()){
                if(Win.IsIconic(h)||!OnPrimary(Win.Frame(h)))continue;
                var owner=Win.Pid(h);
                bool Valid()=>Current()&&group.Contains(h)&&Win.Pid(h)==owner&&!Win.IsIconic(h);
                // If focus changed before Protect ran, the OS may still own
                // the maximize. Let it restore its normal frame first.
                bool native=Win.IsZoomed(h);
                if(!native&&!restoreFrames.ContainsKey(h)&&!columnRestores.ContainsKey(h))continue;
                joining.Add(h);restoring.Add(h);
                if(native){
                    Win.ShowWindowAsync(h,9);
                    for(int i=0;i<25&&Valid()&&Win.IsZoomed(h);i++)await Task.Delay(16);
                    await Task.Delay(70);
                    if(!Valid()||Win.IsZoomed(h))return false;
                }
                var frame=Win.Frame(h);
                var target=incoming==0?BeforeFill(h,frame):BeforeAdmission(h,frame);
                if(target!=frame){
                    // Placement is asynchronous across processes. Never build
                    // picker hit areas or a new plan from the old full frame.
                    for(int i=0;Motion.Distance(frame,target)>2;i++){
                        if(i>=30||!Valid()||Win.IsZoomed(h))return false;
                        if(i%10==0&&!Win.PlaceLive(h,target,Win.Border(h,frame),false))return false;
                        await Task.Delay(16);
                        if(!Valid())return false;
                        frame=Win.Frame(h);
                    }
                }
                positions[h]=frame;
                restoreFrames.Remove(h);
                columnRestores.Remove(h);
            }
            return Current();
        }finally{
            foreach(var h in restoring)joining.Remove(h);
            if(incoming!=0)joining.Remove(incoming);
        }
    }
    async void Protect(nint h,bool resize=false){
        bool Busy()=>closing||h==moving||gesture?.Ids.Contains(h)==true||joining.Contains(h)||Win.IsIconic(h);
        if(Busy()||pushing.Contains(h)||transitioning&&Active.Contains(h))return;
        var r=Win.Frame(h);
        if(!OnPrimary(r)||r.Width<=0||r.Height<=0)return;
        bool zoomed=Win.IsZoomed(h);
        if(!Win.Caption(h)&&r.Contains(screen))return;
        if(zoomed&&Win.GetForegroundWindow()!=h)return;
        if(zoomed)primaryWork=Win.PrimaryWork(primaryWork);
        var bounds=BoundsForGesture;
        if(!zoomed&&Active.Count>=2&&Active.Contains(h)&&WorkspaceLayout.Half(primaryWork,r,dpi)!=0){
            QueueSnap(h);
            return;
        }
        if(zoomed&&Motion.Distance(r,bounds)<=4)return;
        bool overflow=r.Bottom>bounds.Bottom&&(Active.Contains(h)||r.Top<=bounds.Top+1||r.Width>=bounds.Width-2);
        if(!zoomed&&r.Top>=bounds.Top&&!overflow)return;
        if(retryAfter.TryGetValue(h,out var until)&&Environment.TickCount64<until)return;
        var pid=Win.Pid(h);
        if(pid==0)return;
        pushing.Add(h);
        int version=gestureVersion;
        bool Cancel()=>Busy()||Win.Pid(h)!=pid||bounds!=BoundsForGesture||version!=gestureVersion;
        try{
            var target=WorkBounds.Fit(bounds,r,zoomed,resize);
            Rect? remember=null;
            if(zoomed){
                Remember(h);
                bool layoutZoom=TakeClientDouble(h,pid,out var clickFrame);
                bool repeat=restoreFrames.TryGetValue(h,out var saved)&&saved.pid==pid;
                // Restore directly, without round-tripping a DPI-virtualized
                // WINDOWPLACEMENT. Windows can clamp a full-width rect here.
                Win.ShowWindowAsync(h,9);
                for(int i=0;i<20&&Win.IsZoomed(h)&&!Cancel();i++)await Task.Delay(15);
                await Task.Delay(70);
                if(Cancel()||Win.IsZoomed(h))return;
                var normal=Win.Frame(h);
#if LIVE_CHECK
                if(liveCheck)Log($"restore readback {normal} repeat={repeat} cached={saved.original} style={GetWindowLongW(h,-16):X}");
#endif
                if(repeat&&WorkBounds.Matches(normal,saved.full)){
                    target=WorkBounds.Fit(bounds,saved.original,false,false);
                }else if(layoutZoom){
                    target=ColumnTarget(h,clickFrame);
                }else if(WorkBounds.Matches(normal,bounds)){
                    // A previous version may have left a fitted normal window
                    // without a restore record. The first click should unfill it.
                    target=Layout.Single(bounds,Win.AppName(h),normal.Size,dpi);
                }else{
                    remember=normal;
                }
                restoreFrames.Remove(h);
            }
            var border=Win.Border(h,Win.Frame(h));
            if(!resize&&!zoomed&&!fold&&r.Top<bounds.Top&&SystemParameters.ClientAreaAnimation){
                var clock=Stopwatch.StartNew();
                while(clock.ElapsedMilliseconds<155){
                    await Task.Delay(14);
                    if(Cancel()||Win.IsZoomed(h))return;
                    double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/155);
                    var step=target;
                    step.Y=Math.Round(target.Top-(target.Top-r.Y)*Math.Pow(1-t,3));
                    if(!Win.PlaceLive(h,step,border,false))break;
                }
            }
            for(int attempt=0;attempt<3;attempt++){
                if(Cancel()||Win.IsZoomed(h))return;
                Win.PlaceLive(h,target,border,false);
                await Task.Delay(attempt==0?90:145);
                if(Cancel()||Win.IsZoomed(h))return;
                var actual=Win.Frame(h);
                if(WorkBounds.Inside(bounds,actual)&&(!zoomed||Motion.Distance(actual,target)<=4)){
                    if(remember.HasValue)restoreFrames[h]=(pid,remember.Value,actual);
                    if(Active.Contains(h))positions[h]=actual;
                    retryAfter.Remove(h);
                    return;
                }
                border=Win.Border(h,actual);
            }
            retryAfter[h]=Environment.TickCount64+3000;
        }finally{pushing.Remove(h);}
    }
}

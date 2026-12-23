using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

static class ColumnFit {
    public static Rect Expand(Rect area,Rect source,IEnumerable<Rect> neighbours,double scale){
        if(!area.Contains(source))return source;
        double gap=Math.Round(Layout.Gap(source,scale));
        // Pad obstacles, but don't shrink the starting window to make a
        // pre-existing narrow gap wider. A diagonal obstacle can constrain
        // either axis, so compare all containing rectangles, not just one axis.
        var blocked=new List<Rect>();
        foreach(var other in neighbours){
            if(!Vacancies.Separated(source,other,0))return source;
            double left=other.Left-gap,right=other.Right+gap;
            double top=other.Top-gap,bottom=other.Bottom+gap;
            if(other.Left>=source.Right)left=Math.Max(left,source.Right);
            if(other.Right<=source.Left)right=Math.Min(right,source.Left);
            if(other.Top>=source.Bottom)top=Math.Max(top,source.Bottom);
            if(other.Bottom<=source.Top)bottom=Math.Min(bottom,source.Top);
            blocked.Add(new Rect(new Point(left,top),new Point(right,bottom)));
        }
        return Vacancies.Rooms(area,blocked.ToArray(),source.Size,0)
            .Where(r=>r.Contains(source))
            .OrderByDescending(r=>r.Width*r.Height)
            .ThenByDescending(r=>r.Height)
            .FirstOrDefault(source);
    }
}

partial class Line {
    readonly Dictionary<nint,(uint pid,Rect original,Rect filled)> columnRestores=[];
    delegate nint BorderCallback(int code,nint message,nint data);
    [DllImport("user32.dll")] static extern nint SetWindowsHookExW(int kind,BorderCallback callback,nint module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook,int code,nint message,nint data);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern nint GetModuleHandleW(string? name);
    nint borderHook,firstClick;
    (nint window,uint pid,Rect source,long until)? clientDouble;
    BorderCallback? borderCallback;
    Point firstPoint;
    uint firstTime;
    Rect firstFrame;
    int firstHit;
    bool consumeUp;
    void SyncBorderClicks(bool stop=false){
        if(stop||Active.Count==0){
            if(borderHook!=0)UnhookWindowsHookEx(borderHook);
            borderHook=firstClick=0;
            hoverCaption=default;
            clientDouble=null;
            consumeUp=false;
        }else if(borderHook==0){
            borderCallback??=BorderClick;
            borderHook=SetWindowsHookExW(14,borderCallback,GetModuleHandleW(null),0);
            if(borderHook==0)Dispatcher.BeginInvoke(()=>Hint("无法启用上边框双击"));
        }
    }
    // A first click can still be waiting on the dispatcher when the second
    // arrives. Use the grip's known hit, or retry the bounded hit test once.
    int CaptionHit(nint h,Point p){
        if(!OnPrimary(firstFrame)||p.Y<firstFrame.Top-12*dpi||p.Y>firstFrame.Top+78*dpi)return 0;
        int hit=Win.ResizeHit(h,p);
        if(hit is 2 or 12)return hit;
        if(hit is not (0 or 1))return 0;
        // Unconfirmed client captions must still receive their clicks. Only
        // reinterpret a subsequent native maximize, never a button click.
        return p.X>firstFrame.Right-155*dpi&&p.Y<firstFrame.Top+44*dpi?0:1;
    }
    bool TakeClientDouble(nint h,uint pid,out Rect source){
        source=Rect.Empty;
        if(clientDouble is not {} click||click.window!=h)return false;
        clientDouble=null;
        if(click.pid!=pid||Environment.TickCount64>click.until||!Active.Contains(h))return false;
        source=click.source;
        return true;
    }
    nint BorderClick(int code,nint msg,nint data){
        if(code>=0&&msg==0x202&&consumeUp){consumeUp=false;return 1;}
        // The window move-end event can arrive after Ctrl has already been
        // released. Bind the drop to the actual mouse-up, not that later event.
        if(code>=0&&msg==0x202&&moving!=0&&gesture is {OwnsResize:false} g&&g.Up==null){
            g.Up=(new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4)),Win.ControlDown);
        }
        if(code>=0&&msg==0x201&&!closing&&drag==0){
            consumeUp=false;
            clientDouble=null;
            var p=new Point(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4));
            uint time=unchecked((uint)Marshal.ReadInt32(data,16));
            var h=Win.RootAt(p);
#if LIVE_CHECK
            if(doubleCheck){
                var info=$"down {h} {p} prior={firstClick} age={unchecked(time-firstTime)} grip={gripOwner}/{(grip==null?0:new WindowInteropHelper(grip).Handle)} hit={firstHit} moving={moving}";
                Dispatcher.BeginInvoke(()=>Log(info));
            }
#endif
            bool onGrip=gripOwner!=0&&grip!=null&&h==new WindowInteropHelper(grip).Handle;
            if(onGrip)h=gripOwner;
            if(h!=0&&Active.Contains(h)&&Win.ControlDown&&moving==0){
                // Chrome may wait for a second mouse move before announcing
                // MOVESIZESTART, or never send it for a short flick.
                firstClick=0;
                Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>PrimeCtrlMove(h,p));
                return CallNextHookEx(0,code,msg,data);
            }
            if(h==0||!Active.Contains(h))firstClick=0;
            else if(firstClick==h&&unchecked(time-firstTime)<=GetDoubleClickTime()
                &&Math.Abs(p.X-firstPoint.X)<=GetSystemMetrics(36)/2d
                &&Math.Abs(p.Y-firstPoint.Y)<=GetSystemMetrics(37)/2d){
                firstClick=0;
                // During activation, the first hit test may time out or
                // temporarily report HTCLIENT. Recheck before forwarding.
                if(firstHit is -1 or 1)firstHit=CaptionHit(h,firstPoint);
                if(firstHit==2||firstHit==12){
                    consumeUp=true;
                    Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>ToggleColumn(h));
                    return 1;
                }
                // Some Explorer title bars return HTCLIENT. Only interpret
                // these as title clicks when Windows actually maximizes.
                if(firstHit==1)clientDouble=(h,Win.Pid(h),firstFrame,Environment.TickCount64+1800);
#if LIVE_CHECK
                if(liveCheck)Dispatcher.BeginInvoke(()=>Log($"native double: pending={clientDouble?.window==h}"));
#endif
            }else{
                firstClick=h;firstPoint=p;firstTime=time;
                firstFrame=Win.Frame(h);
                firstHit=onGrip?gripHit:-1;
                if(!onGrip&&hoverCaption.window==h&&hoverCaption.frame==firstFrame&&
                    hoverCaption.point==p&&Environment.TickCount64-hoverCaption.at<=300&&
                    hoverCaption.hit is 2 or 12)firstHit=hoverCaption.hit;
                hoverCaption=default;
                Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>{
                    if(firstClick!=h||time!=firstTime||!Active.Contains(h)||firstHit!=-1)return;
                    firstHit=CaptionHit(h,p);
#if LIVE_CHECK
                    if(liveCheck)Log($"caption resolved {firstHit}");
#endif
                });
            }
        }
        return CallNextHookEx(0,code,msg,data);
    }
    Rect ColumnTarget(nint h,Rect source){
        uint pid=Win.Pid(h);
        if(columnRestores.Remove(h,out var last)&&last.pid==pid&&WorkBounds.Matches(source,last.filled))
            return WorkBounds.Fit(BoundsForGesture,last.original,false,false);
        var neighbours=Active.Where(o=>o!=h&&Win.IsWindowAlive(o)&&!Win.IsIconic(o)).Select(Win.Frame).Where(OnPrimary);
        var fit=ColumnFit.Expand(BoundsForGesture,source,neighbours,dpi);
        if(!WorkBounds.Matches(fit,source))columnRestores[h]=(pid,source,fit);
        return fit;
    }
    async void ToggleColumn(nint h){
        // The first mouse-up may still be ending a resize grip.
        for(int i=0;i<24&&!closing&&(moving==h||transitioning);i++)await Task.Delay(12);
#if LIVE_CHECK
        if(doubleCheck)Log($"toggle {h} busy={LayoutBusy} transition={transitioning}");
#endif
        if(LayoutBusy||transitioning||!Active.Contains(h)||!Win.IsWindowAlive(h)||Win.IsIconic(h)||Win.IsZoomed(h))return;
        EndGrip();
        var source=Win.Frame(h);
        if(!OnPrimary(source))return;
        primaryWork=Win.PrimaryWork(primaryWork);
        if(restoreFrames.TryGetValue(h,out var global)&&global.pid==Win.Pid(h)&&WorkBounds.Matches(source,global.full)){
            restoreFrames.Remove(h);
            await Transition([h],[source],[WorkBounds.Fit(BoundsForGesture,global.original,false,false)],0);
            return;
        }
        var target=ColumnTarget(h,source);
        if(WorkBounds.Matches(source,target)){Hint("当前区域已经填满");return;}
        await Transition([h],[source],[target],0);
    }
}

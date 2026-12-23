using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

partial class Line {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(nint h,int id,uint modifiers,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(nint h,int id);
    const int NextKey=0x4C4A,PreviousKey=0x4C4B;
    const int LeftDeskKey=0x4C48,RightDeskKey=0x4C4C;
    const uint CtrlShiftNoRepeat=0x4006;
    nint keyWindow;
    bool keysRequested,jBound,kBound,transitioning;
    bool hBound,lBound;
    int queuedRotation,snapRequest;
    void InstallHotkeys(){
        keyWindow=new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(keyWindow).AddHook(HotkeyMessage);
        // Desk navigation stays available even when a desk is empty.
        hBound=RegisterHotKey(keyWindow,LeftDeskKey,CtrlShiftNoRepeat,0x48);
        lBound=RegisterHotKey(keyWindow,RightDeskKey,CtrlShiftNoRepeat,0x4C);
        if(!hBound||!lBound){
            string key=!hBound&&!lBound?"H/L":!hBound?"H":"L";
            Dispatcher.BeginInvoke(()=>Hint($"Ctrl+Shift+{key} 已被占用，可用 ··· 菜单"));
        }
    }
    void RemoveHotkeys(){
        RemoveRotation();
        if(hBound)UnregisterHotKey(keyWindow,LeftDeskKey);
        if(lBound)UnregisterHotKey(keyWindow,RightDeskKey);
        hBound=lBound=false;
    }
    void RemoveRotation(){
        if(jBound)UnregisterHotKey(keyWindow,NextKey);
        if(kBound)UnregisterHotKey(keyWindow,PreviousKey);
        jBound=kBound=keysRequested=false;
    }
    void SyncRotationKeys(){
        if(keyWindow==0)return;
        if(Active.Count<2){RemoveRotation();return;}
        if(keysRequested)return;
        keysRequested=true;
        jBound=RegisterHotKey(keyWindow,NextKey,CtrlShiftNoRepeat,0x4A);
        kBound=RegisterHotKey(keyWindow,PreviousKey,CtrlShiftNoRepeat,0x4B);
        if(!jBound||!kBound)Dispatcher.BeginInvoke(()=>Hint("轮换快捷键冲突，可用 ··· 菜单"));
    }
    nint HotkeyMessage(nint hwnd,int msg,nint wp,nint lp,ref bool handled){
        if(msg!=0x312||closing)return 0;
        Action? run=(int)wp switch{
            LeftDeskKey=>()=>StepDesk(-1),
            RightDeskKey=>()=>StepDesk(1),
            NextKey=>()=>Rotate(1),
            PreviousKey=>()=>Rotate(-1),
            _=>null
        };
        if(run!=null){handled=true;Dispatcher.BeginInvoke(run);}
        return 0;
    }
    nint[] VisibleOrder()=>Active.Where(h=>Win.IsWindowAlive(h)&&!Win.IsIconic(h)&&!Win.IsZoomed(h))
        .Select(h=>(h,r:Win.Frame(h))).Where(p=>OnPrimary(p.r))
        .OrderBy(p=>p.r.Left).ThenBy(p=>p.r.Top).Select(p=>p.h).ToArray();
    bool LayoutBusy=>closing||switchingDesk||moving!=0||drag!=0||joining.Count>0||restoringWindows.Count>0||editor!=null||picker!=null;
    async void Rotate(int direction){
        if(LayoutBusy)return;
        if(transitioning){queuedRotation=Math.Clamp(queuedRotation+direction,-4,4);return;}
        if(Active.Count<2||!await RestoreBeforeJoin())return;
        var ids=VisibleOrder();
        if(ids.Length<2)return;
        var from=ids.Select(Win.Frame).ToArray();
        var target=WorkspaceLayout.Rotate(from,direction);
        var limits=Limits(ids,from);
        if(target.Where((r,i)=>r.Width<limits[i].Width||r.Height<limits[i].Height).Any()){
            var order=Enumerable.Range(0,ids.Length).OrderBy(i=>(i-direction+ids.Length)%ids.Length).ToArray();
            var fit=WorkspaceLayout.Fit(BoundsForGesture,from,order.Select(i=>limits[i]).ToArray(),
                Math.Round(Layout.Gap(BoundsForGesture,dpi)));
            if(fit==null){Hint("当前窗口最小尺寸限制了轮换");return;}
            for(int j=0;j<ids.Length;j++)target[order[j]]=fit[j];
        }
        await Transition(ids,from,target,direction);
    }
    async void QueueSnap(nint h){
        int ticket=++snapRequest,version=gestureVersion;
        await Task.Delay(85);
        if(ticket!=snapRequest||version!=gestureVersion||LayoutBusy||transitioning||
            !Active.Contains(h)||Win.IsIconic(h)||Win.IsZoomed(h))return;
        var side=WorkspaceLayout.Half(primaryWork,Win.Frame(h),dpi);
        if(side==0)return;
        await ApplySide(h,side);
    }
    async Task ApplySide(nint h,int side){
        if(!Active.Contains(h)||Win.IsIconic(h)||Win.IsZoomed(h)||!OnPrimary(Win.Frame(h)))return;
        var ids=VisibleOrder().Where(id=>id!=h).Prepend(h).ToArray();
        var from=ids.Select(Win.Frame).ToArray();
        var limits=Limits(ids,from);
        var target=WorkspaceLayout.Snap(BoundsForGesture,from,limits,side,dpi);
        if(target==null){
            target=WorkspaceLayout.Fit(BoundsForGesture,from,limits,Math.Round(Layout.Gap(BoundsForGesture,dpi)));
            if(target==null){
                Win.Place(h,WorkBounds.Fit(BoundsForGesture,from[0],false,false));
                Hint("窗口最小尺寸限制了贴靠");return;
            }
        }
        await Transition(ids,from,target,0);
    }
    async Task Transition(nint[] ids,Rect[] from,Rect[] to,int direction){
        ResetMotion();
        transitioning=true;
        int version=gestureVersion;
        var writers=ids.Select(id=>new WindowMotion(id,Win.Pid(id))).ToArray();
        outputs=writers;
        var borders=ids.Select((id,i)=>Win.Border(id,from[i])).ToArray();
        bool Valid()=>version==gestureVersion&&!closing&&ids.All(h=>Active.Contains(h)&&Win.IsWindowAlive(h)&&!Win.IsIconic(h));
        try{
            foreach(var id in ids)restoreFrames.Remove(id);
            if(direction!=0&&SystemParameters.ClientAreaAnimation){
                int wrap=direction>0?0:ids.Length-1;
                var clock=Stopwatch.StartNew();
                var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                void Render(object? sender,EventArgs args){
                    double t=clock.Elapsed.TotalMilliseconds/310;
                    if(t>=1||!Valid()){done.TrySetResult(true);return;}
                    for(int i=0;i<ids.Length;i++){
                        var r=WorkspaceLayout.Interpolate(from[i],to[i],t,i==wrap);
                        writers[i].Offer(r,borders[i],false,false);
                    }
                }
                CompositionTarget.Rendering+=Render;
                try{await Task.WhenAny(done.Task,Task.Delay(400));}
                finally{CompositionTarget.Rendering-=Render;}
            }
            if(!Valid())return;
            for(int i=0;i<ids.Length;i++){
                positions[ids[i]]=to[i];
                writers[i].Offer(to[i],borders[i],false,true);
            }
            for(int k=0;k<18&&writers.Any(w=>w.Busy);k++)await Task.Delay(12);
            if(!Valid())return;
            await Task.Delay(55);
            if(!Valid())return;
            for(int i=0;i<ids.Length;i++){
                var actual=Win.Frame(ids[i]);
                if(actual!=to[i])Win.PlaceLive(ids[i],to[i],Win.Border(ids[i],actual),false);
                Win.Repaint(ids[i]);
            }
        }finally{
            transitioning=false;
            if(version!=gestureVersion)queuedRotation=0;
            if(queuedRotation!=0&&!LayoutBusy){
                int next=Math.Sign(queuedRotation);
                queuedRotation-=next;
                _=Dispatcher.BeginInvoke(()=>Rotate(next));
            }else queuedRotation=0;
        }
    }
}


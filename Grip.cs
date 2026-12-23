using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

static class GesturePolicy {
    // During a native drag we may only move neighbouring windows. The final
    // layout can enforce the boundary once Windows releases its sizing loop.
    public static bool NativeOnly(bool ownsResize,bool final)=>!ownsResize&&!final;
    public static (int x,int y) Edge(int hit)=>hit switch {
        10=>(-1,0),11=>(1,0),12=>(0,-1),13=>(-1,-1),
        14=>(1,-1),15=>(0,1),16=>(-1,1),17=>(1,1),_=>(0,0)
    };
    // Classify the two axes independently at mouse-down. Only neighbours in
    // the same horizontal/vertical span count, even with staggered rows.
    public static (bool x,bool y) Pinned(Rect bounds,Rect[] frames,int x,int y,double dpi){
        var r=frames[0];
        bool left=false,right=false,above=false,below=false;
        for(int i=1;i<frames.Length;i++){
            var other=frames[i];
            if(other.Top<r.Bottom&&other.Bottom>r.Top){
                left|=other.Right<=r.Left;
                right|=other.Left>=r.Right;
            }
            if(other.Left<r.Right&&other.Right>r.Left){
                above|=other.Bottom<=r.Top;
                below|=other.Top>=r.Bottom;
            }
        }
        // An isolated floating window keeps its centre. A lone window along
        // a work-area edge can still have an outer margin worth preserving.
        double margin=64*dpi;
        bool pinX=x>0&&!left&&(right||r.Left-bounds.Left<=margin)
            ||x<0&&!right&&(left||bounds.Right-r.Right<=margin);
        bool pinY=y>0&&!above&&(below||r.Top-bounds.Top<=margin)
            ||y<0&&!below&&(above||bounds.Bottom-r.Bottom<=margin);
        return (pinX,pinY);
    }
    public static bool End(bool buttonDown,bool escape,bool alive)=>!buttonDown||escape||!alive;
    public static bool WaitForPrevious(bool final,bool previousPending,double elapsedMs)=>!final&&previousPending&&elapsedMs<32;
    public static bool CanRefresh(int version,int current,bool closing,nint active)=>!closing&&version==current&&active==0;
}

// Offer a small, non-activating handle only while the pointer is on an actual
// resize border. If the app starts native sizing first, leave it in charge.
partial class Line {
    readonly DispatcherTimer hover=new(){Interval=TimeSpan.FromMilliseconds(25)};
    Window? grip;
    nint gripOwner;
    int gripHit;
    Point gripPoint;
    Point lastHover;
    long hoverAt;
    (nint window,Point point,Rect frame,int hit,long at) hoverCaption;
    void EnableGrips(){
        hover.Tick+=(_,_)=>UpdateGrip();
        hover.Start();
    }
    void DisableGrips(){
        hover.Stop();
        grip?.Close();
        grip=null;
    }
    void EndGrip(){
        if(grip?.IsMouseCaptured==true)grip.ReleaseMouseCapture();
        grip?.Hide();
        gripOwner=0;
    }
    void UpdateGrip(){
        if(gesture?.OwnsResize==true)return;
        if(closing||transitioning||picker!=null||moving!=0||drag!=0||Active.Count==0||joining.Count>0){
            if(gripOwner!=0)EndGrip();
            return;
        }
        var p=Win.Cursor;
        long now=Environment.TickCount64;
        if(lastHover==p&&now-hoverAt<200)return;
        lastHover=p;hoverAt=now;
        if(gripOwner!=0){
            if(centerAnchor&&Active.Contains(gripOwner)&&!Win.IsIconic(gripOwner)&&!Win.IsZoomed(gripOwner)
                &&Math.Abs(p.X-gripPoint.X)<=2*dpi&&Math.Abs(p.Y-gripPoint.Y)<=2*dpi
                &&Win.ResizeHit(gripOwner,p)==gripHit)return;
            EndGrip();
        }
        if(Win.GetAsyncKeyState(1)<0||Win.GetAsyncKeyState(2)<0||!screen.Contains(p))return;
        var h=Win.RootAt(p);
        if(!Active.Contains(h)||Win.IsZoomed(h)||Win.IsIconic(h))return;
        var f=Win.Frame(h);
        if(!OnPrimary(f))return;
        bool nearTop=p.Y>=f.Top-12*dpi&&p.Y<=f.Top+78*dpi;
        bool nearEdge=centerAnchor&&Math.Min(Math.Min(Math.Abs(p.X-f.Left),Math.Abs(p.X-f.Right)),
            Math.Min(Math.Abs(p.Y-f.Top),Math.Abs(p.Y-f.Bottom)))<=11*dpi;
        if(!nearTop&&!nearEdge)return;
        int hit=Win.ResizeHit(h,p);
        // Before activation the app can answer hit tests that would time
        // out during its native move loop. Never infer a caption from Y alone.
        if(nearTop&&hit!=0)hoverCaption=(h,p,f,hit,now);
        if(!nearEdge||!Win.Resizable(h))return;
        var (x,y)=GesturePolicy.Edge(hit);
        if(x==0&&y==0)return;
        if(grip==null){
            grip=new Window{
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
                Background=new SolidColorBrush(Color.FromArgb(1,0,0,0)),ShowActivated=false,
                Topmost=true,ShowInTaskbar=false,Width=5,Height=5,WindowStartupLocation=WindowStartupLocation.Manual
            };
            grip.SourceInitialized+=(_,_)=>MarkToolWindow(new WindowInteropHelper(grip).Handle,true);
            grip.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;StartGrip();};
            grip.MouseLeftButtonUp+=(_,e)=>{
                if(gesture?.OwnsResize==true)FinishTracking(moving,false);
            };
        }
        gripOwner=h;gripPoint=p;gripHit=hit;
        grip.Cursor=x==0?Cursors.SizeNS:y==0?Cursors.SizeWE:x==y?Cursors.SizeNWSE:Cursors.SizeNESW;
        grip.Left=p.X/dpi-2;grip.Top=p.Y/dpi-2;
        grip.Show();
    }
    void StartGrip(){
        var h=gripOwner;
        var p=Win.Cursor;
        if(moving!=0||!Win.PrimaryDown||!centerAnchor||!Active.Contains(h)||Win.IsZoomed(h)||
            Win.IsIconic(h)||Win.ResizeHit(h,p)!=gripHit){EndGrip();return;}
        before=Win.Frame(h);
        wasZoomed=false;titleDrag=false;
        BeginGesture(h,p);
        if(gesture==null){EndGrip();return;}
        moving=h;
        gesture.OwnsResize=true;
        (gesture.X,gesture.Y)=GesturePolicy.Edge(gripHit);
        gesture.Pinned=GesturePolicy.Pinned(BoundsForGesture,gesture.Initial,gesture.X,gesture.Y,dpi);
        Win.SetForegroundWindow(h);
        // Capture loss is not a reliable button-up signal for a no-activate
        // window. The frame callback also polls the physical button.
        grip!.CaptureMouse();
        StartTracking();
    }
}

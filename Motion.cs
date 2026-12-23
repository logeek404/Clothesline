using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

static class Motion {
    public static double Distance(Rect a,Rect b)=>Math.Abs(a.Left-b.Left)+Math.Abs(a.Top-b.Top)+
        Math.Abs(a.Right-b.Right)+Math.Abs(a.Bottom-b.Bottom);

    // Forward pressure is immediate. Relaxation eases toward the latest solution,
    // never past it. A new collision takes priority over unfinished relaxation.
    public static Rect[] Follow(Rect[] home,Rect[] prior,Rect[] desired,double seconds){
        var shown=desired.ToArray();
        double amount=1-Math.Exp(-Math.Clamp(seconds,0,.1)/.008);
        double Step(double a,double b){
            double d=b-a;
            return d==0?a:a+Math.Sign(d)*Math.Min(Math.Abs(d),Math.Max(1,Math.Round(Math.Abs(d)*amount)));
        }
        for(int i=1;i<shown.Length;i++){
            Rect a=prior[i],b=desired[i];
            if(a==b||Distance(b,home[i])>=Distance(a,home[i]))continue;
            shown[i]=new Rect(new Point(Step(a.Left,b.Left),Step(a.Top,b.Top)),
                              new Point(Step(a.Right,b.Right),Step(a.Bottom,b.Bottom)));
        }
        return Admission.Clear(shown,1)?shown:desired;
    }
}

partial class Line {
    readonly Dictionary<int,Gesture> recovery=[];
    long lastTick;
    void ResetMotion(bool cancel=true){
        if(cancel)CancelMotion();
        gestureVersion++;
        recovery.Remove(current);
    }
    void StartTracking(){
        lastTick=0;
        CompositionTarget.Rendering-=OnDragFrame;
        CompositionTarget.Rendering+=OnDragFrame;
        watch.Start();
    }
    void StopTracking(){
        CompositionTarget.Rendering-=OnDragFrame;
        watch.Stop();
    }
    void OnDragFrame(object? sender,EventArgs e){
        if(moving==0)return;
        bool escape=Win.GetAsyncKeyState(27)<0;
        if(GesturePolicy.End(Win.PrimaryDown,escape,Win.IsWindowAlive(moving))){
            FinishTracking(moving,escape);
            return;
        }
        long now=Stopwatch.GetTimestamp();
        double elapsed=Stopwatch.GetElapsedTime(lastTick,now).TotalMilliseconds;
        if(elapsed<(sender==watch?19:3))return;
        lastTick=now;
        CheckDrop();
    }
}

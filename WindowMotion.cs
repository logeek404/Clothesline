using System.Windows;
using System.Diagnostics;

// One independent consumer per HWND. A slow app never queues a sequence of
// obsolete sizes, and a blocking native resize never runs on the UI thread.
sealed class WindowMotion(nint handle,uint pid){
    readonly object gate=new();
    bool running,queued,cancelled;
    long driverSent;
    Rect requested;
    Rect latest;
    Thickness inset;
    public bool Busy{get{lock(gate)return running;}}
    public void Cancel(){lock(gate){queued=false;cancelled=true;}}
    public bool Offer(Rect target,Thickness border,bool driver,bool final){
        if(driver){
            var current=Win.LiveFrame(handle,border);
            bool pending=driverSent!=0&&current!=requested;
            if(GesturePolicy.WaitForPrevious(final,pending,Stopwatch.GetElapsedTime(driverSent).TotalMilliseconds))return false;
            if(current!=target||pending){
                if(!Win.PlaceLive(handle,target,border,!pending&&current.Size==target.Size))return false;
                driverSent=Stopwatch.GetTimestamp();
                requested=target;
            }
            return true;
        }
        lock(gate){
            if(cancelled)return false;
            latest=target;inset=border;queued=true;
            if(running)return true;
            running=true;
        }
        ThreadPool.UnsafeQueueUserWorkItem(static m=>m.Drain(),this,false);
        return true;
    }
    void Drain(){
        while(true){
            Rect target;Thickness border;
            lock(gate){
                if(!queued){running=false;return;}
                target=latest;border=inset;queued=false;
            }
            if(Win.Pid(handle)!=pid||Win.IsIconic(handle)||Win.IsZoomed(handle))continue;
            var current=Win.LiveFrame(handle,border);
            if(current!=target)Win.PlaceLive(handle,target,border,current.Size==target.Size,true);
        }
    }
}


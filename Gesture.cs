using System.Windows;
using System.Diagnostics;

partial class Line {
    sealed class Gesture {
        public required nint[] Ids;
        public required Rect[] Initial;
        public required Rect[] Home;
        public required Thickness[] Borders;
        public required Size[] Minimum;
        public required Point Start;
        public long Tick=Stopwatch.GetTimestamp();
        public Vector? PreviousDelta;
        public Rect[]? Target;
        public Rect[]? Rooms;
        public Rect[]? DropOrigin;
        public (Point point,bool ctrl)? Up;
        public Point? CtrlOrigin;
        public int X,Y;
        public (bool x,bool y) Pinned;
        public bool OwnsResize;
        public required WindowMotion[] Outputs;
        public bool[] Dirty=new bool[4];
        public bool Resizing=>X!=0||Y!=0;
        public Rect[]? Last;
    }
    Gesture? gesture;
    int gestureVersion;
    bool centerAnchor=true;
    void PrimeCtrlMove(nint h,Point at){
        if(closing||moving!=0||!Win.PrimaryDown||!Active.Contains(h)||Win.IsIconic(h)||
            Win.IsZoomed(h)||Win.ResizeHit(h,at)!=2)return;
        var source=Win.Frame(h);
        if(!OnPrimary(source))return;
        before=source;dragOrigin=Win.Save(h);wasZoomed=false;
        moving=h;titleDrag=true;freeMove=true;
        BeginGesture(h,at);
        if(gesture!=null)gesture.CtrlOrigin=at;
        StartTracking();
    }
    Rect BoundsForGesture=>WorkBounds.Usable(primaryWork,CeilingY);
    Rect[] SolveGesture(Gesture g,Vector delta){
        if(!g.Resizing){
            var desiredMove=Collision.Move(BoundsForGesture,[g.Initial[0]],delta,dpi,g.Minimum)[0];
            g.Home=Collision.Rebase(g.Home,desiredMove);
            return Collision.Resolve(BoundsForGesture,g.Home,desiredMove,dpi,g.Minimum,true);
        }
        var desired=Collision.Resize(BoundsForGesture,[g.Initial[0]],delta,dpi,g.Minimum,g.OwnsResize,g.X,g.Y,g.Pinned)[0];
        return Collision.Resolve(BoundsForGesture,g.Home,desired,dpi,g.Minimum,false);
    }
    void FreezeLayout(Gesture? g){
        // Ctrl pressed mid-drag cancels only this gesture's displacement.
        // Home may predate an earlier gesture and must not be restored here.
        if(g?.Last==null)return;
        ApplyFrames(g,g.Initial,true,true);
        g.Last=null;
        g.Target=null;
        g.PreviousDelta=null;
    }
    void ReleaseNeighbours(Gesture? g){
        if(g?.Last==null)return;
        ApplyFrames(g,g.Home,false,true);
        g.PreviousDelta=null;
    }
    WindowMotion[] outputs=[];
    void CancelMotion(){foreach(var output in outputs)output.Cancel();}
    void BeginGesture(nint h,Point p){
        CancelMotion();gestureVersion++;
        gesture=null;
        if(!Active.Contains(h)||wasZoomed||!OnPrimary(before))return;
        var ids=Active.Where(o=>o!=h&&!Win.IsIconic(o)&&!Win.IsZoomed(o)&&OnPrimary(Win.Frame(o))).Prepend(h).ToArray();
        var frames=ids.Select(Win.Frame).ToArray();
        var home=frames;
        if(recovery.TryGetValue(current,out var saved)&&saved.Ids.SequenceEqual(ids)&&saved.Last!=null
            &&frames.Skip(1).Zip(saved.Last.Skip(1)).All(pair=>Motion.Distance(pair.First,pair.Second)<=12)
            &&Math.Abs(saved.Last[0].Width-frames[0].Width)<=3&&Math.Abs(saved.Last[0].Height-frames[0].Height)<=3){
            // With no displaced neighbours there is nothing left to restore.
            // In particular, a new resize must start from the current layout.
            if(frames.Skip(1).Zip(saved.Home.Skip(1)).Any(pair=>Motion.Distance(pair.First,pair.Second)>3))
                home=Collision.Rebase(saved.Home,frames[0]);
        }
        // Cache borders before asking other apps for their constraints. A slow
        // reply must not turn pointer motion into a spurious width change.
        var borders=ids.Select((id,i)=>Win.Border(id,frames[i])).ToArray();
        gesture=new Gesture{Ids=ids,Initial=frames,Home=home,Start=p,Borders=borders,Minimum=Limits(ids,home),Outputs=ids.Select(id=>new WindowMotion(id,Win.Pid(id))).ToArray()};
        outputs=gesture.Outputs;
        if(home!=frames&&saved!=null)gesture.Minimum=saved.Minimum.ToArray();
    }
    void TrackGesture(Gesture g,Point p,Rect observed,bool final){
        var first=g.Initial[0];
        if(!g.OwnsResize&&g.X==0&&Math.Abs(observed.Width-first.Width)>2)
            g.X=Math.Abs(g.Start.X-first.Left)<Math.Abs(g.Start.X-first.Right)?-1:1;
        if(!g.OwnsResize&&g.Y==0&&Math.Abs(observed.Height-first.Height)>2)
            g.Y=Math.Abs(g.Start.Y-first.Top)<Math.Abs(g.Start.Y-first.Bottom)?-1:1;
        if(!g.Resizing&&!final&&titleDrag&&InZone(p)){
            ReleaseNeighbours(g);
            return;
        }
        if(g.Resizing)titleDrag=false;
        var delta=g.Resizing?new Vector(g.X*(p.X-g.Start.X),g.Y*(p.Y-g.Start.Y)):observed.Location-first.Location;
        if(g.Resizing&&!g.OwnsResize)
            delta=new Vector(observed.Width-first.Width,observed.Height-first.Height);
        // Follow the actual native rectangle. A one-frame mouse/position
        // mismatch on drag start must not become a permanent offset.
        if(final&&!g.Resizing&&titleDrag&&g.Home!=g.Initial){
            var home=g.Home[0].Location;
            if((first.Location-home).Length>70*dpi&&(observed.Location-home).Length<=22*dpi)
                delta=home-first.Location;
        }
        if(g.PreviousDelta!=delta||g.Target==null){
            g.Target=SolveGesture(g,delta);
            g.PreviousDelta=delta;
        }
        // A native sizing loop is the sole writer of its active window.
        if(final&&!Admission.Clear(g.Target,0)&&Admission.Clear(g.Initial,0)){
            ApplyFrames(g,g.Initial,true);
            recovery.Remove(current);
            return;
        }
        bool neighboursOnly=GesturePolicy.NativeOnly(g.OwnsResize,final);
        ApplyFrames(g,g.Target,final,neighboursOnly,!final);
        if(final){
            recovery[current]=g;
            RepaintAfterRelease(g,gestureVersion);
        }
    }
    void ApplyFrames(Gesture g,Rect[] frames,bool final,bool neighboursOnly=false,bool smooth=false){
        long now=Stopwatch.GetTimestamp();
        if(smooth&&SystemParameters.ClientAreaAnimation)
            frames=Motion.Follow(g.Home,g.Last??g.Initial,frames,Stopwatch.GetElapsedTime(g.Tick,now).TotalSeconds);
        g.Tick=now;
        for(int i=frames.Length-1;i>=(neighboursOnly?1:0);i--){
            var h=g.Ids[i];
            if(!Active.Contains(h)||Win.IsIconic(h)||Win.IsZoomed(h))continue;
            var target=frames[i];
            var prior=(g.Last??g.Initial)[i];
            if(!final&&target==prior)continue;
            if(prior.Size!=target.Size)g.Dirty[i]=true;
            if(!g.Outputs[i].Offer(target,g.Borders[i],i==0,final)){
                if(ReferenceEquals(frames,g.Target)||ReferenceEquals(frames,g.Home))frames=frames.ToArray();
                frames[i]=prior;
                continue;
            }
            positions[h]=target;
            if(final&&i==0&&target.Size!=g.Initial[i].Size)sizes[h]=target.Size;
        }
        g.Last=frames;
    }
    async void RepaintAfterRelease(Gesture g,int version){
        // Only invalidate paint and remember actual constraints. Never queue a
        // delayed resize after button-up.
        await Task.Delay(65);
        for(int i=0;i<8&&g.Outputs.Any(o=>o.Busy)&&version==gestureVersion;i++)await Task.Delay(15);
        if(!GesturePolicy.CanRefresh(version,gestureVersion,closing,moving))return;
        for(int i=0;i<g.Ids.Length;i++){
            var id=g.Ids[i];
            if(!Active.Contains(id)||Win.IsIconic(id)||Win.IsZoomed(id)||!Win.IsWindowAlive(id))continue;
            if(g.Dirty[i]||i==0&&g.Resizing)Win.Repaint(id);
            var actual=Win.Frame(id);var planned=g.Last![i];
            if(actual.Width>planned.Width+2&&planned.Width<g.Home[i].Width)g.Minimum[i].Width=actual.Width;
            if(actual.Height>planned.Height+2&&planned.Height<g.Home[i].Height)g.Minimum[i].Height=actual.Height;
            positions[id]=actual;
            g.Last[i]=actual;
        }
    }
}

using System.Windows;
using System.Windows.Interop;

partial class Line {
    async Task CheckFlow(nint[] ids){
        Top=104;Topmost=false;Topmost=true;
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(900);
        var handle=new WindowInteropHelper(this).Handle;
        var ordered=cards.ToArray();
        var (a,b,c,d,e)=(ordered[0],ordered[1],ordered[2],ordered[3],ordered[4]);
        Point CardPoint(nint id)=>labels[id].card.PointToScreen(new Point(51,44));
        Point Desk(int index)=>canvas.PointToScreen(new Point(Width/2-96+index*50,86));
        async Task Tap(Point p){
            Move(p);await Task.Delay(25);
            if(Win.GetAsyncKeyState(27)<0||Win.ControlDown||Win.PrimaryDown||(Win.Cursor-p).Length>3||
                Win.RootAt(Win.Cursor)!=handle)throw new Exception("ribbon input interrupted at "+p);
            mouse_event(2,0,0,0,0);
            try{await Task.Delay(25);}finally{mouse_event(4,0,0,0,0);}
            await Task.Delay(18);
        }
        async Task AssertDesk(string label,int desk,params nint[] expected){
            await Task.Delay(840);
            Log($"CASE {label} active={Active.Count} desk={current+1}");
            Check(current==desk&&Active.Count==expected.Length&&expected.All(Active.Contains)&&
                ids.All(id=>Win.IsIconic(id)!=expected.Contains(id)),label+" correct windows");
            Check(!processing&&!LayoutBusy&&Admission.Clear(Active.Select(Win.Frame).ToArray(),0),label+" stable and separate");
        }
        var first=CardPoint(a);
        await Tap(first);await Tap(first);
        await AssertDesk("double click card",0,a);
        // Select from the outer end so the next target is not sliding.
        await Tap(CardPoint(e));await Tap(CardPoint(d));
        await AssertDesk("rapid two different cards",0,a,e,d);
        await Tap(CardPoint(c));await Tap(Desk(1));
        await AssertDesk("open then switch via ribbon",1);
        await Tap(CardPoint(b));
        await AssertDesk("last visible card",1,b);
        await Tap(Desk(0));await Tap(Desk(1));await Tap(Desk(0));
        await AssertDesk("rapid tabs",0,a,e,d,c);
        if(Active.Count!=4)return;
        var layout=Active.ToDictionary(h=>h,Win.Frame);
        var r=layout[a];
        var start=r.Location+new Vector(155,16);
        if(Win.ResizeHit(a,start)!=2||Win.RootAt(start)!=a)throw new Exception("title obstructed");
        int moved=0;
        await Pull(a,start,new Vector(155,0),18,_=>{
            if(Active.Any(h=>h!=a&&Win.Frame(h)!=layout[h]))moved++;
        });
        await AssertDesk("ordinary push",0,a,e,d,c);
        Check(moved>0,"neighbours move during ordinary drag");
        var back=Win.Frame(a).Location+new Vector(155,16);
        await Pull(a,back,start-back,18);
        await AssertDesk("ordinary reverse",0,a,e,d,c);
        Check(layout.All(k=>Win.Frame(k.Key)==k.Value),"push and reverse exact recovery");
        var target=Win.Frame(e);
        var end=target.Location+new Vector(200,185);
        start=Win.Frame(a).Location+new Vector(155,16);
        if(Win.ResizeHit(a,start)!=2||Win.RootAt(start)!=a||Win.ControlDown)throw new Exception("Ctrl drag unavailable");
        var fixedFrames=Active.ToDictionary(h=>h,Win.Frame);
        bool steady=true;
        keybd_event(0xA2,0x1D,0,0);
        try{
            await Pull(a,start,end-start,21,i=>{
                if(i==16)keybd_event(0xA2,0x1D,2,0);
                steady&=fixedFrames.All(k=>k.Key==a||Win.Frame(k.Key)==k.Value);
            });
        }finally{keybd_event(0xA2,0x1D,2,0);}
        await AssertDesk("Ctrl released first",0,a,e,d,c);
        Check(steady&&fixedFrames.All(k=>Win.Frame(k.Key)==k.Value),"cancelled overlap returns to start");
        await Task.Delay(1700);
        Check(fixedFrames.All(k=>Win.Frame(k.Key)==k.Value),"no drift after refresh");
        Log("COMPLETE failures="+failures);
    }
}

using System.Windows;
using System.Windows.Interop;

partial class Line {
    static void InstallClientCaption(Window w){
        // Simulate a custom title bar whose app handles the double click after
        // a busy UI thread. Its window hit test returns HTCLIENT.
        w.PreviewMouseLeftButtonDown+=async (_,e)=>{
            if(e.ClickCount!=2||e.GetPosition(w).Y>45)return;
            e.Handled=true;
            await Task.Delay(750);
            w.WindowState=WindowState.Maximized;
        };
    }
    async Task CheckDoubles(nint[] samples){
        var ids=samples[..3];
        foreach(var unused in samples[3..])Win.ShowWindowAsync(unused,7);
        Active.AddRange(ids);cards.Clear();Draw();
        var bounds=BoundsForGesture;
        var side=Math.Round(bounds.Width*.195);
        Rect left=new(0,bounds.Top,side,bounds.Height-18);
        Rect right=new(bounds.Right-side,bounds.Top,side,bounds.Height-18);
        Rect middle=new(side+24,bounds.Top+125,bounds.Width-2*side-48,bounds.Height-260);
        var target=ColumnFit.Expand(bounds,middle,[left,right],dpi);
        nint id=0;
        async Task Reset(bool custom=false,bool fullColumn=false){
            id=custom?ids[1]:ids[0];
            EndGrip();ResetMotion();
            restoreFrames.Clear();columnRestores.Clear();
            foreach(var h in ids)if(Win.IsIconic(h)||Win.IsZoomed(h))Win.Restore(h);
            await Task.Delay(150);
            foreach(var h in ids){
                var r=h==id?(fullColumn?target:middle):h==ids[2]?right:left;
                positions[h]=r;Win.Place(h,r);
            }
            Win.SetForegroundWindow(ids[2]);
            await Task.Delay(270);
            if(!ids.All(h=>Win.Frame(h)==positions[h]))throw new Exception("initial frame mismatch");
        }
        async Task Click(string name,int y,int delay,Rect expected,bool button=false,bool slow=false,bool nearButtons=false){
            var r=Win.Frame(id);
            var p=new Point(button?r.Right-69:nearButtons?r.Right-151:r.Left+Math.Round(r.Width*.47),r.Top+y);
            bool OverTarget()=>Win.RootAt(Win.Cursor)==id||gripOwner==id&&grip!=null&&Win.RootAt(Win.Cursor)==new WindowInteropHelper(grip).Handle;
            Move(p);await Task.Delay(140);
            for(int i=0;i<10&&!OverTarget()&&(Win.Cursor-p).Length<=2;i++)await Task.Delay(35);
            var hit=Win.ResizeHit(id,p);
            if(!OverTarget())Log($"target covered by {ClassName(Win.RootAt(p))} pid {Win.Pid(Win.RootAt(p))}");
            if(!OverTarget()||(Win.Cursor-p).Length>2||Win.PrimaryDown||Win.ControlDown||!testHandles.Contains(id)
                ||(button?hit!=9:y==1?hit!=12:y==50?hit!=1:hit!=2))throw new Exception($"unexpected target {p} hit {hit} cursor={Win.Cursor} expected={id} root={Win.RootAt(Win.Cursor)} grip={gripOwner}");
            Log($"CASE {name} {p} hit {hit} delay {delay}");
            // Generate input independently of the UI dispatcher. A native
            // move/size loop can otherwise stall the second test press.
            var gripHandle=grip==null?0:new WindowInteropHelper(grip).Handle;
            await Task.Run(()=>{
                for(int i=0;i<(button?1:2);i++){
                    var over=Win.RootAt(p);
                    if((over!=id&&(gripHandle==0||over!=gripHandle||gripOwner!=id))||
                        (Win.Cursor-p).Length>2||Win.GetAsyncKeyState(27)<0)throw new Exception("input interrupted");
                    mouse_event(2,0,0,0,0);
                    try{if(delay!=0)Thread.Sleep(25);}
                    finally{mouse_event(4,0,0,0,0);}
                    if(i==0&&!button&&delay>0)Thread.Sleep(delay);
                }
            });
            bool covered=false;
            for(int i=0;i<(slow?78:32);i++){
                await Task.Delay(17);
                if(Win.IsZoomed(id)||Win.Frame(id).Width>=bounds.Width-4)covered=true;
            }
            if(!button&&!slow)Check(!covered,name+" no transient maximize");
            var f=Win.Frame(id);
            Check(!Win.IsZoomed(id)&&Motion.Distance(f,expected)<=2,name+" frame "+f+" expected "+expected);
            Check(ids.Where(h=>h!=id).All(h=>Win.Frame(h)==(h==ids[2]?right:left)),name+" neighbours fixed");
            Check(button||!restoreFrames.ContainsKey(id)&&Admission.Clear(ids.Select(Win.Frame).ToArray(),1),name+" no global spill");
        }
        Check(borderHook!=0,"hook installed");
        await Reset();
        await Click("fast title",17,0,target);
        await Click("fast title restore",17,0,middle);
        await Reset();
        await Click("top border",1,85,target);
        await Click("border restore",1,90,middle);
        await Reset();
        await Click("fast border",1,0,target);
        await Click("fast border restore",1,0,middle);
        await Reset(false,true);
        await Click("already filled",17,75,target);
        await Click("already filled fast",17,0,target);
        await Reset();
        await Click("near buttons",17,45,target,nearButtons:true);
        await Click("near buttons restore",17,90,middle,nearButtons:true);
        for(int j=0;j<3;j++){
            await Click("repeat fill "+j,1,j*50,target);
            await Click("repeat restore "+j,17,j*50,middle);
        }
        await Reset(true);
        await Click("delayed custom title",50,95,target,slow:true);
        await Click("delayed custom restore",50,95,middle,slow:true);
        await Reset();
        await Click("maximize button",17,30,bounds,true);
        await Click("restore button",17,30,middle,true);
        Log("COMPLETE failures="+failures);
    }
}

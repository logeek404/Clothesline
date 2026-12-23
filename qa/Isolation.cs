using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
partial class Line {
    async Task CheckIsolation(nint[] ids){
        Topmost=false;Topmost=true;
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(950);
        Check(Active.Count==0&&ids.All(h=>cards.Contains(h)&&Win.IsIconic(h)),"startup 0/4 desktop empty");
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        async Task External(nint h){
            OpenControls();await Task.Delay(140);
            var panel=new System.Windows.Interop.WindowInteropHelper(controls!).Handle;
            var r=Win.Frame(panel);
            var pos=new Point(r.Left+70,r.Top+78);
            if(Win.RootAt(pos)==panel){
                Move(pos);await Task.Delay(80);
                if(Win.RootAt(pos)==panel&&!Win.PrimaryDown){
                    mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);
                }
            }
            Win.ShowWindowAsync(h,9);await Task.Delay(18);
            if(!Win.IsIconic(h))Win.SetForegroundWindow(h);
            await Task.Delay(620);
            Log($"restore {h} active={Active.Count} min={Win.IsIconic(h)} foreground={Win.AppName(Win.GetForegroundWindow())}");
            controls!.WindowState=WindowState.Minimized;
        }
        await External(a);
        Check(Active.SequenceEqual(new[]{a})&&!Win.IsIconic(a)&&!cards.Contains(a),"external activation joins");
        if(!Active.Contains(a))return;
        async Task KeySnap(int side){
            Win.SetForegroundWindow(a);await Task.Delay(150);
            if(Win.GetForegroundWindow()!=a){
                var f1=Win.Frame(a);
                await Pull(a,new Point(f1.X+176,f1.Y+16),new(),0);
            }
            if(Win.GetForegroundWindow()!=a||Win.PrimaryDown||Win.GetAsyncKeyState(0x5b)<0||sideHook==0)
                throw new Exception("no safe active test window");
            byte arrow=(byte)(side<0?0x25:0x27);
            keybd_event(0x5b,0,1,0);
            try{
                await Task.Delay(70);keybd_event(arrow,0,1,0);
                await Task.Delay(45);
            }finally{keybd_event(arrow,0,3,0);keybd_event(0x5b,0,3,0);}
            bool shell=false;
            for(int i=0;i<36;i++){
                await Task.Delay(20);
                var cls=ClassName(Win.GetForegroundWindow());
                if(cls is "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "Windows.UI.Core.CoreWindow")shell=true;
            }
            var f=Win.Frame(a);
            Check(Math.Abs(f.Width-BoundsForGesture.Width/2)<4&&f.Top==CeilingY&&
                (side<0?f.Left==0:f.Right==BoundsForGesture.Right),"half "+side+" "+f);
            Check(!shell&&Win.GetForegroundWindow()==a,"no system picker "+side+" foreground="+ClassName(Win.GetForegroundWindow())+" app="+Win.AppName(Win.GetForegroundWindow()));
            if(shell&&ClassName(Win.GetForegroundWindow())=="XamlExplorerHostIslandWindow"){
                keybd_event(27,0,0,0);keybd_event(27,0,2,0);await Task.Delay(250);
            }
        }
        await KeySnap(-1);
        await AddByMouse(b);
        await KeySnap(1);
        Check(Win.Frame(b).Right<Win.Frame(a).Left,"adaptive companion");
        await AddByMouse(c);await AddByMouse(d);
        Check(Active.Count==4,"four windows");
        ArrangeGroup();await Task.Delay(480);
        var baseline=Active.ToDictionary(h=>h,Win.Frame);
        async Task Choose(nint id){
            if(picker?.Content is not Canvas content)throw new Exception("missing replacement regions");
            var regions=content.Children.OfType<Border>().Where(zone=>zone.Tag is nint).ToArray();
            Check(regions.Length==4&&regions.All(zone=>{
                var r=Win.Frame((nint)zone.Tag);
                var position=zone.PointToScreen(new Point());
                return Motion.Distance(r,new Rect(position,new Size(zone.ActualWidth*dpi,zone.ActualHeight*dpi)))<4;
            }),"four hit areas match live windows");
            var slot=Win.Frame(id);
            var pt=new Point(slot.Left+slot.Width*.23,slot.Top+slot.Height*.67);
            Move(pt);await Task.Delay(130);
            if(Win.RootAt(pt)!=new WindowInteropHelper(picker).Handle||Win.PrimaryDown)throw new Exception("dialog obscured");
            mouse_event(2,0,0,0,0);await Task.Delay(50);mouse_event(4,0,0,0,0);await Task.Delay(680);
        }
        var start=labels[e].card.PointToScreen(new Point(51,44));
        await Pull(new WindowInteropHelper(this).Handle,start,new Vector(0,76),7);await Task.Delay(400);
        Check(picker!=null&&Active.Count==4&&Win.IsIconic(e),"card opens replacement picker");
        await Choose(b);
        Check(Active.Count==4&&Active.Contains(e)&&cards.Contains(b)&&Win.IsIconic(b)&&Win.Frame(e)==baseline[b],"card replacement");
        Check(new[]{a,c,d}.All(h=>Win.Frame(h)==baseline[h]),"unselected unchanged");
        await External(b);
        Check(picker!=null&&Win.IsIconic(b),"external activation opens picker");
        await Choose(c);
        Check(Active.Contains(b)&&Win.IsIconic(c)&&cards.Contains(c)&&Win.Frame(b)==baseline[c],"external replacement");
        await Task.Delay(360);
        var unchanged=Active.ToDictionary(h=>h,Win.Frame);
        var parkedPoint=labels[c].card.PointToScreen(new Point(51,44));
        await Pull(new WindowInteropHelper(this).Handle,parkedPoint,new Vector(0,330),14);
        await Task.Delay(220);
        if(picker==null||Win.GetForegroundWindow()!=new System.Windows.Interop.WindowInteropHelper(picker).Handle)
            throw new Exception("cancel target not focused");
        keybd_event(27,0,0,0);keybd_event(27,0,2,0);await Task.Delay(300);
        Check(picker==null&&Win.IsIconic(c)&&unchanged.All(kv=>Active.Contains(kv.Key)&&Win.Frame(kv.Key)==kv.Value),"cancel leaves all slots intact");
        Switch(1);await Task.Delay(750);
        Check(ids.All(Win.IsIconic)&&Active.Count==0,"empty workspace");
        Switch(0);await Task.Delay(930);
        Check(Active.Count==4&&Active.All(h=>!Win.IsIconic(h))&&Win.IsIconic(c),"switch back");
        Log("COMPLETE failures="+failures);
    }
}


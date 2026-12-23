using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

partial class Line {
    Window? picker;
    nint pickerTarget;
    void PickReplacement(nint incoming){
        if(!Win.IsWindowAlive(incoming)||Active.Contains(incoming)||Active.Count!=4)return;
        if(picker!=null){picker.Activate();return;}
        EndGrip();
        var ids=Active.OrderBy(h=>Win.Frame(h).Left).ThenBy(h=>Win.Frame(h).Top).ToArray();
        var surface=new Canvas{Background=Paint("#01FFFFFF"),ClipToBounds=true};
        var overlay=new Window{
            Title="晾衣绳 · 选择替换区域",ShowInTaskbar=false,Topmost=true,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.Manual,AllowsTransparency=true,
            Left=primaryWork.X/dpi,Top=primaryWork.Y/dpi,Width=primaryWork.Width/dpi,Height=primaryWork.Height/dpi,
            Background=Brushes.Transparent,FontFamily=FontFamily,Content=surface
        };
        picker=overlay;pickerTarget=incoming;
        overlay.SourceInitialized+=(_,_)=>MarkToolWindow(new WindowInteropHelper(overlay).Handle,false);
        void Choose(int index){
            if(picker!=overlay)return;
            overlay.Close();
            ReplaceWindow(incoming,ids[index]);
        }
        // Window coordinates are physical pixels. The overlay uses WPF units.
        // Preserve z-order so overlapping windows remain directly selectable.
        var order=Win.All(screen);
        for(int i=0;i<ids.Length;i++){
            var id=ids[i];int index=i;
            Rect slot=Rect.Intersect(primaryWork,Win.Frame(id));
            if(slot.IsEmpty||slot.Width<2||slot.Height<2)continue;
            var zone=new GlassBorder{
                Width=slot.Width/dpi,Height=slot.Height/dpi,Tag=id,Cursor=Cursors.Hand,
                CornerRadius=new(12)
            };
            Canvas.SetLeft(zone,(slot.Left-primaryWork.Left)/dpi);
            Canvas.SetTop(zone,(slot.Top-primaryWork.Top)/dpi);
            Panel.SetZIndex(zone,Math.Max(1,order.Count-order.IndexOf(id)));
            var patch=Frost(slot);
            Shade(zone,false,patch);
            zone.MouseEnter+=(_,_)=>Shade(zone,true,patch);
            zone.MouseLeave+=(_,_)=>Shade(zone,false,patch);
            zone.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;Choose(index);};
            surface.Children.Add(zone);
        }
        surface.MouseLeftButtonUp+=(_,_)=>overlay.Close();
        overlay.MouseRightButtonUp+=(_,_)=>overlay.Close();
        overlay.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape)overlay.Close();
            else if(e.Key>=Key.D1&&e.Key<=Key.D4)Choose(e.Key-Key.D1);
            else if(e.Key>=Key.NumPad1&&e.Key<=Key.NumPad4)Choose(e.Key-Key.NumPad1);
            else return;
            e.Handled=true;
        };
        overlay.Closed+=(_,_)=>{picker=null;pickerTarget=0;};
        overlay.Show();overlay.Activate();
    }
    async void ReplaceWindow(nint incoming,nint victim){
        if(!Win.IsWindowAlive(incoming)||!Active.Contains(victim)||Active.Contains(incoming))return;
        var group=Active;
        int index=group.IndexOf(victim);
        var slot=Win.IsIconic(victim)?positions.GetValueOrDefault(victim):Win.Frame(victim);
        if(slot.Width<=0||slot.Height<=0)return;
        Remember(incoming);
        joining.Add(incoming);
        try{
            minimizedByUs.Remove(incoming);
            if(Win.IsIconic(incoming)||Win.IsZoomed(incoming)){
                Win.Restore(incoming);
                for(int j=0;j<25&&(Win.IsIconic(incoming)||Win.IsZoomed(incoming));j++)await Task.Delay(16);
                await Task.Delay(55);
            }
            if(closing||!Win.IsWindowAlive(incoming))return;
            if(Active!=group||group.IndexOf(victim)!=index||Win.IsIconic(incoming)||Win.IsZoomed(incoming)){
                PutAway(incoming);Hint("未能还原新窗口，已保留原布局");return;
            }
            var actual=Win.Frame(incoming);
            var min=Win.Minimum(incoming,actual,dpi);
            var target=WorkBounds.Fit(BoundsForGesture,new Rect(slot.Location,new Size(
                Math.Max(min.Width,slot.Width),Math.Max(min.Height,slot.Height))),false,false);
            bool Clear(Rect frame)=>WorkBounds.Inside(BoundsForGesture,frame)&&group
                .Where(id=>id!=victim&&!Win.IsIconic(id)).All(id=>Vacancies.Separated(frame,Win.Frame(id),0));
            if(!Clear(target)){
                PutAway(incoming);Hint("所选区域放不下新窗口，已保留原布局");return;
            }
            if(!Win.PlaceLive(incoming,target,Win.Border(incoming,actual),false)){
                PutAway(incoming);Hint("无法调整新窗口，已保留原布局");return;
            }
            // Keep the outgoing window until the incoming app has accepted
            // the slot. Some applications enforce a larger minimum at resize.
            int version=gestureVersion;
            for(int i=0;i<16&&actual!=target;i++){
                await Task.Delay(16);
                if(closing||!Win.IsWindowAlive(incoming))return;
                actual=Win.Frame(incoming);
                // DWM can publish the restored client bounds before the
                // invisible resize inset is current. Correct the placement
                // against a fresh inset while we still own this layout.
                if(i is 4 or 10&&actual!=target&&version==gestureVersion&&Active==group&&
                    group.IndexOf(victim)==index&&!Win.IsIconic(incoming)&&!Win.IsZoomed(incoming))
                    Win.PlaceLive(incoming,target,Win.Border(incoming,actual),false);
            }
            if(version!=gestureVersion||Active!=group||group.IndexOf(victim)!=index||
                Win.IsIconic(incoming)||Win.IsZoomed(incoming)||!WorkBounds.Matches(actual,target)||!Clear(actual)){
                PutAway(incoming);Hint("新窗口未能适应所选区域，已保留原布局");return;
            }
            parked[victim]=slot;
            History.Replaced(group.ToArray(),group.Select(Win.Frame).ToArray(),index,incoming,actual);
            Hang(victim,false,refill:false);
            refillHistory.Remove(current);
            for(int desk=0;desk<spaces.Length;desk++){
                if(!spaces[desk].Contains(incoming))continue;
                LeavingDesk(desk,incoming);
                spaces[desk].Remove(incoming);
                histories[desk].Forget(incoming);
                refillHistory.Remove(desk);
                if(spaces[desk].Count>0)pendingRefill.Add(desk);
                else pendingRefill.Remove(desk);
            }
            cards.Remove(incoming);parked.Remove(incoming);
            group.Insert(index,incoming);
            positions[incoming]=actual;
            Draw(victim);Win.SetForegroundWindow(incoming);
        }finally{joining.Remove(incoming);}
    }
}

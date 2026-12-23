using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Line {
    bool GuidesCleared()=>Height==RibbonHeight&&dropOutline==null&&dropGuides.Count==0&&fallbackBadge==null&&
        !canvas.Children.OfType<DropBadge>().Any();
    bool ShowsDestination(LocalSplit plan){
        var markers=canvas.Children.OfType<DropBadge>().Where(b=>b.Visibility==Visibility.Visible).ToArray();
        var selected=markers.Where(b=>b.Selected).ToArray();
        if(selected.Length!=1||selected[0].Hint.Kind!=plan.Kind||
            markers.Any(b=>b.IsHitTestVisible||b.Child is not Image||b.Background is not DrawingBrush||
                b.Effect is not System.Windows.Media.Effects.DropShadowEffect))return false;
        Rect Bounds(FrameworkElement b)=>new(Canvas.GetLeft(b)*dpi,Canvas.GetTop(b)*dpi,b.Width*dpi,b.Height*dpi);
        if(!Admission.Clear(markers.Select(Bounds).ToArray(),9*dpi))return false;
        var outlines=canvas.Children.OfType<GlassBorder>().Where(b=>b.Visibility==Visibility.Visible).ToArray();
        if(plan.Action==DropAction.Blocked)return outlines.Length==0;
        if(outlines.Length!=1||outlines[0].IsHitTestVisible||outlines[0].Background is not DrawingBrush)return false;
        var slot=Bounds(outlines[0]);
        return Motion.Distance(slot,plan.Destination)<.01&&slot.Contains(Bounds(selected[0]))&&
            markers.Where(b=>!b.Selected).All(b=>Vacancies.Separated(slot,Bounds(b),7*dpi));
    }
    async Task CheckGuideDrags(nint[] ids){
        var (a,b,c)=(ids[0],ids[1],ids[2]);
        Active.AddRange([a,b]);
        cards.RemoveAll(Active.Contains);
        var work=BoundsForGesture;
        double edge=Math.Floor(work.Width*.5825);
        Rect[] frames=[new(work.Left,work.Top+8,edge,work.Height-8),
            new(edge+23,work.Top+8,work.Right-edge-23,work.Height-8),
            new(80,work.Top+8,502,work.Height-8)];
        for(int i=0;i<3;i++)Win.Place(ids[i],frames[i]);
        await Task.Delay(370);
        foreach(var id in ids[3..])Win.ShowWindowAsync(id,7);
        Hang(c);
        await Task.Delay(500);
        var map=new DropLayout(work,frames,Limits(ids[..3],frames),dpi);
        var targets=map.Hints();
        Check(targets.Count==9,"two pane screenshot has nine usable actions");
        var ribbon=new WindowInteropHelper(this).Handle;
        foreach(var hint in targets){
            if(Active.Contains(c)){
                Win.ShowWindowAsync(c,7);await Task.Delay(620);
            }
            if(!labels.ContainsKey(c)||!Active.SequenceEqual(new[]{a,b}))throw new Exception("missing card after restore");
            Check(Active.Select(Win.Frame).SequenceEqual(frames[..2]),"baseline restored");
            Topmost=false;Topmost=true;
            // Leave the live version's ribbon untouched. Only move the test
            // card below it so the actual guide coordinates stay on screen.
            Canvas.SetTop(labels[c].card,116);
            await Task.Delay(135);
            var start=labels[c].card.PointToScreen(new Point(51,44));
            var end=new Point(Math.Round(hint.Badge.X+hint.Badge.Width/2),Math.Round(hint.Badge.Y+hint.Badge.Height/2));
            var preview=Rect.Empty;
            bool fixedNeighbours=true,clean=true;
            int seen=0;
            Log("CASE "+hint.Kind+" "+end);
            await Pull(ribbon,start,end-start,18,i=>{
                if((Win.Cursor-(start+(end-start)*(i/18d))).Length>6)throw new Exception("cursor interrupted");
                fixedNeighbours&=Active.Select(Win.Frame).SequenceEqual(frames[..2]);
                clean&=canvas.Children.OfType<GlassBorder>().Count(g=>g.IsVisible)<=1;
                seen=Math.Max(seen,dropGuides.Count);
                if(dropOutline is {IsVisible:true} box)
                    preview=new Rect(Canvas.GetLeft(box)*dpi,Canvas.GetTop(box)*dpi,box.Width*dpi,box.Height*dpi);
            });
            await Task.Delay(460);
            var actual=Win.Frame(c);
            Log($"preview={preview} actual={actual}");
            Check(fixedNeighbours&&clean&&seen==targets.Count,"no crossed previews, neighbours stable");
            Check(Active.Contains(c)&&!preview.IsEmpty&&Motion.Distance(actual,preview)<=2&&actual.Contains(end),"drop matches preview");
            Check(Active.Count==3&&Admission.Clear(Active.Select(Win.Frame).ToArray(),1),"final windows separated");
            Check(drag==0&&Height==RibbonHeight&&dropGuides.Count==0&&dropOutline==null,"released cleanly");
        }
        Log("COMPLETE failures="+failures);
    }
    // Render just the guide layer over two synthetic light windows, with
    // the dimensions of the reported case. No desktop pixels are collected.
    int CheckGuides(){
        Width=2560;Height=1440;dpi=1;
        screen=new Rect(0,0,Width,Height);
        canvas.Width=Width;canvas.Height=Height;
        canvas.Background=Paint("#CCD7DC");
        var work=new Rect(0,117,2560,1275);
        Rect[] pair=[new(0,125,1491,1267),new(1514,125,1046,1267),new(0,0,502,1267)];
        Size[] min=[new(502,160),new(502,160),new(502,160)];
        var map=new DropLayout(work,pair,min,1);
        foreach(var r in pair[..2]){
            var pane=Put(new Canvas{Width=r.Width,Height=r.Height,Background=Brushes.White},r.Left,r.Top);
            Panel.SetZIndex(pane,-10);
            void Block(double x,double y,double w,double h,string color){
                var line=new Border{Background=Paint(color),Width=w,Height=h,CornerRadius=new(4)};
                Canvas.SetLeft(line,x);Canvas.SetTop(line,y);pane.Children.Add(line);
            }
            Block(0,0,r.Width,85,"#E4E8EC");
            Block(16,38,r.Width-32,33,"#F8FAFC");
            Block(0,86,210,r.Height-86,"#F5F6F8");
            for(int j=0;j<21;j++)Block(18,133+46*j,134+(j*19)%42,10,"#CDD6DD");
            for(int j=0;j<5;j++){
                Block(300,175+j*209,205,18,"#9EAEB8");
                for(int k=0;k<4;k++)Block(300,228+j*209+26*k,(r.Width-405)*(k==3?.53:1),10,"#E0E6EB");
            }
        }
        BeginDrop(map);
        void Verify(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
        void Render(string name,Point p){
            UpdateDrop(p,true);
            canvas.InvalidateMeasure();canvas.InvalidateArrange();
            canvas.Measure(screen.Size);canvas.Arrange(screen);canvas.UpdateLayout();
            if(dropOutline is {Visibility:Visibility.Visible} frame){
                var pt=frame.TranslatePoint(new Point(),canvas);
                Verify(pt.X==Canvas.GetLeft(frame)&&pt.Y==Canvas.GetTop(frame)&&frame.ActualWidth==frame.Width&&
                    frame.ActualHeight==frame.Height,"rendered bounds match requested slot");
            }
            var bitmap=new RenderTargetBitmap(1536,864,57.6,57.6,PixelFormats.Pbgra32);
            bitmap.Render(canvas);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file=File.Create("qa/guide-"+name+".png");png.Save(file);
        }
        Render("idle",new(1280,50));
        Verify(dropGuides.Count==9&&dropOutline!.Visibility==Visibility.Hidden,"all actions, no preview yet");
        Render("middle",new(1502,701));
        Render("upper",new(742,218));
        int checks=0;
        for(int x=0;x<2560;x+=23)for(int y=117;y<1392;y+=31){
            var p=new Point(x,y);
            UpdateDrop(p,true);
            var visible=canvas.Children.OfType<GlassBorder>().Where(b=>b.Visibility==Visibility.Visible).ToArray();
            var plan=map.Select(p,out _);
            Verify(visible.Length==(plan==null?0:1),"only the selected frame may appear");
            if(plan!=null){
                var f=visible.Single();
                Rect preview=new(Canvas.GetLeft(f),Canvas.GetTop(f),f.Width,f.Height);
                Verify(preview==plan[^1],"preview is actual placement");
                foreach(var b in dropGuides.Where(b=>b.Visibility==Visibility.Visible)){
                    var badge=((DropHint)b.Tag).Badge;
                    Verify(preview.Contains(badge)||Vacancies.Separated(preview,badge,8),"no marker overlaps an outline");
                }
            }
            checks++;
        }
        HideDrop();
        Verify(dropGuides.Count==0&&dropOutline==null&&canvas.Children.Count==2,"complete cleanup");
        File.WriteAllText("qa/guides.log",$"PASS rope {checks} pointer positions, 9 separate markers, 0 or 1 placement frame, cleared after release.\n");
        canvas.Children.Clear();
        primaryWork=new Rect(0,0,2560,1392);
        titleDrag=true;
        Rect[] shot=[new(1760,117,800,626),new(0,179,502,1213),new(524,117,1214,1275)];
        foreach(var r in shot){
            var pane=Put(new Border{Width=r.Width,Height=r.Height,Background=r.X==0?Brushes.White:Paint("#151C24")},r.X,r.Y);
            Panel.SetZIndex(pane,-10);
        }
        var actions=new HashSet<DropKind>();
        int points=0,markers=0;
        void Exercise(Rect[] frames,Size[] limits,bool screenshot=false){
            var grip=frames[0].Location+new Vector(135,16);
            gesture=new Gesture{Ids=new nint[frames.Length],Initial=frames,Home=frames,Minimum=limits,
                Start=grip,CtrlOrigin=grip,Borders=[],Outputs=[]};
            LocalSplit? Drag(Point p,bool ctrl=true){
                showTargets=false;
                var result=SplitAt(gesture,p,frames[0],ctrl);
                PreviewSplit(result);
                return result;
            }
            var start=grip+new Vector(7,0);
            Verify(Drag(start,false)==null&&GuidesCleared(),"normal move has no guides");
            Verify(Drag(start)==null&&dropOutline?.Visibility==Visibility.Hidden,"early hints before selection");
            var hints=dropGuides.Select(b=>b.Hint).ToArray();
            Verify(Admission.Clear(hints.Select(h=>h.Badge).ToArray(),10*dpi),"badges separated");
            if(screenshot){
                Verify(hints.Any(h=>h.Kind==DropKind.Free)&&hints.Any(h=>h.Kind==DropKind.Replace),"screenshot vacancy and swap targets");
                Render("ctrl-idle",start);
            }
            foreach(var hint in hints){
                var p=hint.Badge.Location+new Vector(23*dpi,20*dpi);
                var plan=Drag(p);
                Verify(plan!=null&&plan.Kind==hint.Kind&&ShowsDestination(plan),"marker resolves "+hint.Kind+" at "+p);
                actions.Add(hint.Kind);
                markers++;
            }
            for(int x=0;x<2560;x+=47)for(int y=118;y<1392;y+=49){
                var p=new Point(x,y);
                var plan=Drag(p);
                if(plan!=null){
                    Verify(ShowsDestination(plan),"preview mismatch "+plan.Kind+" at "+p);
                    actions.Add(plan.Kind);
                }else Verify(dropOutline?.Visibility!=Visibility.Visible,"inactive outline");
                points++;
            }
            if(screenshot){
                Verify(Drag(new(1120,165))?.Kind==DropKind.Top,"upper split on editor");
                Render("ctrl-upper",new(1120,165));
            }
            Drag(start,false);
            Verify(GuidesCleared()&&splitPreview==null,"Ctrl released");
        }
        Exercise([shot[1],shot[2],shot[0]],[new(502,160),new(478,450),new(800,310)],true);
        Exercise(shot,[new(800,310),new(502,160),new(478,450)]);
        Rect[] grid=[new(18,117,932,499),new(969,117,933,499),new(18,635,932,499),new(969,635,933,499)];
        Rect[] row=[new(0,150,530,1100),new(546,150,560,1100),new(1122,150,680,1100),new(1818,150,742,1100)];
        foreach(var scene in new[]{grid,row,shot[..2],new Rect[]{new(980,643,939,508),new(13,117,934,1034),new(1094,117,720,507)}})
            for(int i=0;i<scene.Length;i++){
                Rect[] ordered=[scene[i],..scene.Where((_,j)=>i!=j)];
                Exercise(ordered,ordered.Select(_=>new Size(380,160)).ToArray());
            }
        Exercise([new(0,117,1920,324),new(0,450,505,702),new(528,450,569,702),new(1120,450,800,702)],
            [new(502,160),new(500,420),new(480,410),new(800,600)]);
        Exercise([new(0,117,2560,394),new(0,531,2560,390),new(0,941,2560,451)],
            [new(502,160),new(502,160),new(502,160)]);
        Verify(Enum.GetValues<DropKind>().All(actions.Contains),"missing action "+string.Join(", ",Enum.GetValues<DropKind>().Except(actions)));
        File.AppendAllText("qa/guides.log",$"PASS Ctrl {points} positions, {markers} marker centres, actions {string.Join(", ",actions)}.\n");
        return 0;
    }
}

using System.Windows;

enum DropAction { Split, Vacancy, Swap, Insert, Blocked }
partial record LocalSplit(int[] Indices,Rect[] Slots,bool Columns,DropAction Action=DropAction.Split) {
    public int Partner {get;init;}=-1;
    // Index 0 is the dragged window. Evaluate real seams before window bodies.
    public static Rect[] Targets(Rect area,Rect[] original,Size[] minimum,double dpi){
        if(original.Length<2)return [];
        var source=original[0];
        var others=original[1..];
        var preferred=Math.Round(Layout.Gap(source,dpi));
        var targets=new List<Rect>();
        foreach(double gap in new[]{preferred,Math.Round(8*dpi),1}.Distinct()){
            foreach(var room in Vacancies.Rooms(area,others,minimum[0],gap).Distinct().OrderByDescending(r=>r.Width*r.Height)){
                if(room.Contains(source.Left+source.Width/2,source.Top+source.Height/2))continue;
                // Edge combinations can produce fragments of the vacated slot
                // which do not contain its centre. Those are not new vacancies.
                var shared=Rect.Intersect(room,source);
                if(!shared.IsEmpty&&shared.Width*shared.Height>=.90*room.Width*room.Height)continue;
                if(targets.Any(t=>Rect.Inflate(t,preferred,preferred).Contains(room)))continue;
                targets.Add(room);
            }
        }
        return targets.ToArray();
    }
    public static LocalSplit? Plan(Rect area,Rect[] original,Size[] minimum,Point pointer,double dpi,Rect? movingFrame=null,Rect[]? targets=null){
        if(original.Length<2||!area.Contains(pointer))return null;
        var promoted=PullOut(area,original,minimum,pointer,dpi,true)
            ??PullOut(area,original,minimum,pointer,dpi,false);
        if(promoted!=null)return promoted;
        var insert=InsertAtGap(area,original,minimum,pointer,dpi,out bool atGap);
        if(atGap)return insert??new LocalSplit([0],[original[0]],false,DropAction.Blocked);
        if(original.Length==3&&OuterColumn(area,original,minimum,pointer,dpi) is {} edge)return edge;
        int hit=Array.FindIndex(original,1,r=>r.Contains(pointer));
        LocalSplit Swap(int i)=>Exchange(area,original,minimum,i,dpi)??
            new LocalSplit([i],[original[i]],false,DropAction.Blocked);
        if(hit>0&&Rect.Inflate(original[hit],-Math.Min(64*dpi,original[hit].Width*.10),-Math.Min(96*dpi,original[hit].Height*.10)).Contains(pointer))
            return Swap(hit);
        var source=original[0];
        var visible=movingFrame.HasValue?Rect.Intersect(area,movingFrame.Value):Rect.Empty;
        Rect best=Rect.Empty;
        double score=double.NegativeInfinity;
        foreach(var room in targets??Targets(area,original,minimum,dpi)){
                double coverage=0;
                if(!visible.IsEmpty&&visible.Width>0&&visible.Height>0){
                    var overlap=Rect.Intersect(room,visible);
                    if(!overlap.IsEmpty)coverage=overlap.Width*overlap.Height/(visible.Width*visible.Height);
                }
                bool direct=room.Contains(pointer);
                if(!direct){
                    // The cursor can be just outside the slot when the title
                    // bar was grabbed near a corner. Require a real overlap.
                    double dx=Math.Max(0,Math.Max(room.Left-pointer.X,pointer.X-room.Right));
                    double dy=Math.Max(0,Math.Max(room.Top-pointer.Y,pointer.Y-room.Bottom));
                    bool onRim=dx<=40*dpi&&dy<=12*dpi&&coverage>=.17;
                    if(!onRim&&(coverage<.45||dx>Math.Min(210*dpi,source.Width*.42)||dy>56*dpi))continue;
                }
                double rank=(direct?3:0)+coverage+room.Width*room.Height/(area.Width*area.Height);
                if(rank>score){best=room;score=rank;}
        }
        if(!best.IsEmpty)return new LocalSplit([0],[best],false,DropAction.Vacancy);
        if(hit<0&&movingFrame is Rect moved){
            for(int i=1;i<original.Length;i++){
                var r=original[i];
                if(Rect.Inflate(r,8*dpi,20*dpi).Contains(pointer)&&!Vacancies.Separated(moved,r,0)){hit=i;break;}
            }
        }
        // A full-width source and one of several windows in the next row
        // aren't an isolated pair. Even its title strip is a swap target.
        if(hit>0&&original.Skip(1).Any(r=>r!=original[hit]&&
            (r.Left<original[hit].Right&&r.Right>original[hit].Left&&source.Height>original[hit].Height*1.35||
             r.Top<original[hit].Bottom&&r.Bottom>original[hit].Top&&source.Width>original[hit].Width*1.35)))
            return Swap(hit);
        var adjoining=ArrangeAdjacent(area,original,minimum,pointer,dpi);
        if(adjoining!=null)return adjoining;
        return hit>0?Swap(hit):null;
    }
    static LocalSplit? ArrangeAdjacent(Rect area,Rect[] original,Size[] minimum,Point pointer,double dpi){
        var driver=original[0];
        static double Overlap(double a,double b,double c,double d)=>Math.Min(b,d)-Math.Max(a,c);
        LocalSplit? best=null;
        double score=double.PositiveInfinity;
        bool paired=false;
        for(int i=1;i<original.Length;i++){
            Rect other=original[i];
            double x=Overlap(driver.Left,driver.Right,other.Left,other.Right);
            double y=Overlap(driver.Top,driver.Bottom,other.Top,other.Bottom);
            bool stacked=x>=.70*Math.Min(driver.Width,other.Width)&&y>=-120*dpi&&y<=12*dpi;
            bool beside=y>=.70*Math.Min(driver.Height,other.Height)&&x>=-120*dpi&&x<=12*dpi;
            if(!stacked&&!beside)continue;
            var region=Rect.Intersect(area,Rect.Union(driver,other));
            if(region.IsEmpty)continue;
            // Unequal row widths can extend the bounding box a few pixels
            // into the next column. Trim the pair, never resize that column.
            for(int k=1;k<original.Length;k++){
                if(k==i)continue;
                Rect fixedWindow=original[k];
                if(Vacancies.Separated(region,fixedWindow,1))continue;
                double minX=region.Left,maxX=region.Right,minY=region.Top,maxY=region.Bottom;
                if(stacked){
                    if(fixedWindow.Left>=Math.Min(driver.Right,other.Right)-12*dpi)maxX=fixedWindow.Left-8*dpi;
                    if(fixedWindow.Right<=Math.Max(driver.Left,other.Left)+12*dpi)minX=fixedWindow.Right+8*dpi;
                }else{
                    if(fixedWindow.Top>=Math.Min(driver.Bottom,other.Bottom)-12*dpi)maxY=fixedWindow.Top-8*dpi;
                    if(fixedWindow.Bottom<=Math.Max(driver.Top,other.Top)+12*dpi)minY=fixedWindow.Bottom+8*dpi;
                }
                if(maxX>minX&&maxY>minY)region=new Rect(minX,minY,maxX-minX,maxY-minY);
            }
            bool Clear(Rect box){
                for(int k=1;k<original.Length;k++)
                    if(k!=i&&!Vacancies.Separated(box,original[k],1))return false;
                return true;
            }
            if(!Clear(region))continue;
            paired|=stacked;
            double cross=stacked?pointer.Y:pointer.X;
            if(cross<(stacked?other.Top:other.Left)-12*dpi||
               cross>(stacked?other.Bottom:other.Right)+12*dpi)continue;
            double u=stacked?pointer.X:pointer.Y;
            double start=stacked?other.Left:other.Top, end=stacked?other.Right:other.Bottom;
            double dist=Math.Min(Math.Abs(u-start),Math.Abs(u-end));
            double strip=Math.Min((end-start)*.25,150*dpi);
            if(dist>strip||u<start-62*dpi||u>end+62*dpi||dist>=score)continue;
            bool low=u<(start+end)/2;
            int[] order=low?[0,i]:[i,0];
            double minLength=order.Sum(k=>stacked?minimum[k].Width:minimum[k].Height);
            // The browser and editor may both have large minimum widths.
            // Only borrow unused margins, never displace a neighbouring column.
            if(minLength+8*dpi>(stacked?region.Width:region.Height)){
                var expanded=region;
                double a=stacked?area.Left:area.Top,b=stacked?area.Right:area.Bottom;
                for(int j=1;j<original.Length;j++){
                    if(j==i)continue;
                    var r=original[j];
                    if(stacked){
                        if(Overlap(r.Top,r.Bottom,region.Top,region.Bottom)<=0)continue;
                        if(r.Right<=region.Left)a=Math.Max(a,r.Right+8*dpi);
                        if(r.Left>=region.Right)b=Math.Min(b,r.Left-8*dpi);
                    }else{
                        if(Overlap(r.Left,r.Right,region.Left,region.Right)<=0)continue;
                        if(r.Bottom<=region.Top)a=Math.Max(a,r.Bottom+8*dpi);
                        if(r.Top>=region.Bottom)b=Math.Min(b,r.Top-8*dpi);
                    }
                }
                if(b>a){
                    expanded=stacked?new Rect(a,region.Y,b-a,region.Height):new Rect(region.X,a,region.Width,b-a);
                    if(Clear(expanded))region=expanded;
                }
            }
            var plan=Divide(region,minimum,order,stacked,dpi);
            if(plan!=null){best=plan;score=dist;}
        }
        if(best!=null||paired||original.Length!=3)return best;

        // Reorder a single row only when the other windows have a real seam.
        int l=original[1].Left<original[2].Left?1:2,rgt=3-l;
        var left=original[l];var right=original[rgt];
        double top=original.Max(r=>r.Top),bottom=original.Min(r=>r.Bottom);
        if(bottom-top<.65*original.Min(r=>r.Height)||pointer.Y<top||pointer.Y>bottom||
            Math.Abs(left.Right-right.Left)>90*dpi||Math.Abs(pointer.X-(left.Right+right.Left)/2)>58*dpi)return null;
        var row=Rect.Intersect(area,Rect.Union(driver,Rect.Union(left,right)));
        return Divide(row,minimum,[l,0,rgt],true,dpi);
    }
    static LocalSplit? Divide(Rect r,Size[] min,int[] order,bool columns,double dpi){
        if(r.IsEmpty)return null;
        int n=order.Length;
        if(order.Any(k=>columns?min[k].Height>r.Height:min[k].Width>r.Width))return null;
        var floors=order.Select(k=>columns?min[k].Width:min[k].Height).ToArray();
        double span=columns?r.Width:r.Height;
        double gap=Math.Min(Math.Round(Layout.Gap(r,dpi)),Math.Floor((span-floors.Sum())/(n-1)));
        if(gap<1)return null;
        double space=span-gap*(n-1);
        var widths=new double[n];
        int count=n;
        foreach(int i in Enumerable.Range(0,n).OrderByDescending(i=>floors[i])){
            widths[i]=Math.Max(floors[i],Math.Floor(space/count));
            space-=widths[i];count--;
        }
        var slots=new Rect[n];
        double edge=columns?r.Left:r.Top;
        for(int i=0;i<n;i++){
            slots[i]=columns?new Rect(edge,r.Top,widths[i],r.Height):new Rect(r.Left,edge,r.Width,widths[i]);
            edge+=widths[i]+gap;
        }
        return new LocalSplit(order,slots,columns);
    }
}

partial class Line {
    LocalSplit? splitPreview;
    bool showTargets;
    Point lastSplitPoint;
    LocalSplit? SplitAt(Gesture? g,Point p,Rect frame,bool ctrl){
        if(g==null||!ctrl||!titleDrag||InZone(p)||!BoundsForGesture.Contains(p)||
           g.Resizing||g.OwnsResize||transitioning||drag!=0)return null;
        if(g.CtrlOrigin is Point origin){
            frame=g.Initial[0];
            frame.Offset(p-origin);
        }
        double travel=(frame.Location-g.Initial[0].Location).Length;
        if(travel<5*dpi)return null;
        var layout=g.DropOrigin??=DropBaseline(g);
        g.Rooms??=LocalSplit.Targets(BoundsForGesture,layout,g.Minimum,dpi);
        showTargets=true;
        lastSplitPoint=p;
        // Show the choices immediately, retaining the existing commit threshold.
        if(travel<24*dpi)return null;
        return LocalSplit.Plan(BoundsForGesture,layout,g.Minimum,p,dpi,frame,g.Rooms);
    }
    void ClearSplit(){
        showTargets=false;
        splitPreview=null;
        if(dropOutline!=null&&dropMap==null)HideDrop();
    }
    void PreviewSplit(LocalSplit? plan){
        if(!showTargets||gesture?.Rooms==null||gesture.Ids.Length<2){ClearSplit();return;}
        if(dropOutline!=null&&dropOutline.Parent!=canvas)HideDrop();
        if(dropOutline==null){
            var frames=gesture.DropOrigin??gesture.Initial;
            BeginGuides(LocalSplit.Hints(BoundsForGesture,frames,gesture.Minimum,dpi,gesture.Rooms,
                gesture.CtrlOrigin??gesture.Start));
        }
        splitPreview=plan;
        ShowPlacement(lastSplitPoint,plan?.Kind??DropKind.Free,plan?.Destination??Rect.Empty);
    }
    Rect[] DropBaseline(Gesture g){
        var layout=g.Initial.ToArray();
        var safe=SlotFit.SafeOrigin(BoundsForGesture,layout,g.Minimum[0],dpi);
        if(safe.HasValue)layout[0]=safe.Value;
        return layout;
    }
    bool RejectOverlap(Gesture g,Rect frame,Point release){
        if(g.Ids.Length<2||(!OnPrimary(frame)&&!screen.Contains(release)))return false;
        var slot=WorkBounds.Fit(BoundsForGesture,frame,false,false);
        if(g.Initial.Skip(1).All(o=>Vacancies.Separated(slot,o,0)))return false;
        RollBackDrop(g);
        return true;
    }
    void RollBackDrop(Gesture g){
        var safe=g.DropOrigin??=DropBaseline(g);
        if(!Admission.Clear(safe,0)){
            var fitted=Admission.Plan(BoundsForGesture,g.Initial,g.Minimum,dpi)
                ??WorkspaceLayout.Fit(BoundsForGesture,g.Initial,g.Minimum,Math.Round(8*dpi));
            if(fitted==null){Hang(g.Ids[0]);return;}
            safe=fitted;
        }
        RestoreDrop(g,safe);
    }
    async void RestoreDrop(Gesture g,Rect[] safe){
        var changes=Enumerable.Range(0,g.Ids.Length).Where(i=>i==0||g.Initial[i]!=safe[i]).ToArray();
        var ids=changes.Select(i=>g.Ids[i]).ToArray();
        await Transition(ids,ids.Select(Win.Frame).ToArray(),changes.Select(i=>safe[i]).ToArray(),0);
    }
    async void CommitSplit(Gesture g,LocalSplit plan){
        var ids=plan.Indices.Select(i=>g.Ids[i]).ToArray();
        var baseline=g.DropOrigin??g.Initial;
        if(plan.Action==DropAction.Blocked||ids.Any(id=>!Active.Contains(id)||!Win.IsWindowAlive(id)||Win.IsIconic(id)||Win.IsZoomed(id))){
            if(Active.Contains(g.Ids[0]))RollBackDrop(g);
            return;
        }
        int version=gestureVersion+1;
        await Transition(ids,ids.Select(Win.Frame).ToArray(),plan.Slots,0);
        // A foreign app may silently enforce a larger minimum than it reported.
        // Roll the affected slots back together, never over a newer gesture.
        await Task.Delay(105);
        if(closing||gestureVersion!=version||moving!=0||g.Ids.Any(id=>!Active.Contains(id)||Win.IsIconic(id)||Win.IsZoomed(id)))return;
        var actual=g.Ids.Select(Win.Frame).ToArray();
        if(Admission.Clear(actual,0))return;
        if(!Admission.Clear(baseline,0)){RollBackDrop(g);return;}
        await Transition(ids,ids.Select(Win.Frame).ToArray(),plan.Indices.Select(i=>baseline[i]).ToArray(),0);
    }
}

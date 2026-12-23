using System.Windows;

// The last entry is the incoming window. Work with integral visible-frame pixels.
static class Admission {
    // Prefer shrinking the newcomer. Slide the first window before taking
    // any of its width, and only take enough to satisfy the other minimum.
    static Rect[]? Pair(Rect area,Rect[] frames,Size[] min,double gap,bool vertical){
        double Start(Rect r)=>vertical?r.Y:r.X;
        double Length(Rect r)=>vertical?r.Height:r.Width;
        double Cross(Rect r)=>vertical?r.Width:r.Height;
        double Floor(int i)=>vertical?min[i].Height:min[i].Width;
        if(min.Any(m=>m.Width>area.Width||m.Height>area.Height))return null;
        double space=Length(area)-gap;
        if(Floor(0)+Floor(1)>space)return null;
        var first=frames[0];var second=frames[1];
        double a=Math.Min(Length(first),space-Floor(1));
        double b=Math.Min(Length(second),space-a);
        double lo=Start(area),hi=lo+Length(area);
        double pos=Math.Clamp(Start(first),lo,hi-a);
        double left=pos-lo-gap,right=hi-pos-a-gap;
        bool after=right>=left;
        if(Length(first)+Length(second)>space&&Math.Max(left,right)>=Floor(1))
            b=Math.Min(b,Math.Max(left,right));
        pos=after?Math.Min(pos,hi-a-gap-b):Math.Max(pos,lo+b+gap);
        double crossLo=vertical?area.Left:area.Top;
        double align=vertical?first.Left:first.Top;
        Rect Slot(double start,double length,Rect source){
            double breadth=Math.Min(Cross(source),Cross(area));
            double c=Math.Clamp(align,crossLo,crossLo+Cross(area)-breadth);
            return vertical?new(c,start,breadth,length):new(start,c,length,breadth);
        }
        return [Slot(pos,a,first),Slot(after?pos+a+gap:pos-b-gap,b,second)];
    }
    public static bool Clear(Rect[] frames,double gap){
        for(int i=0;i<frames.Length;i++){
            var a=frames[i];
            for(int j=0;j<i;j++){
                var b=frames[j];
                if(a.Left<b.Right+gap&&a.Right+gap>b.Left&&a.Top<b.Bottom+gap&&a.Bottom+gap>b.Top)return false;
            }
        }
        return true;
    }

    // Reduce widths or row heights proportionally to their available slack.
    static double[]? Fit(double[] desired,double[] min,double room){
        if(min.Sum()>room)return null;
        var sizes=desired.Select((s,i)=>Math.Max(s,min[i])).ToArray();
        double excess=sizes.Sum()-room;
        if(excess<=0)return sizes;
        double slack=sizes.Sum()-min.Sum();
        for(int i=0;i<sizes.Length&&excess>0;i++){
            double free=sizes[i]-min[i];
            double trim=Math.Min(free,Math.Round(excess*free/slack));
            sizes[i]-=trim;
            excess-=trim;
            slack-=free;
        }
        return sizes;
    }
    public static Rect[]? Plan(Rect area,Rect[] frames,Size[] minimum,double dpi,bool vacancyOnly=false){
        int n=frames.Length;
        if(n<2||n>4||frames.Any(r=>r.Width<1||r.Height<1))return null;
        frames=frames.Select((r,i)=>new Rect(r.X,r.Y,Math.Max(r.Width,minimum[i].Width),
            Math.Max(r.Height,minimum[i].Height))).ToArray();
        double gap=Math.Round(frames.Max(r=>Layout.Gap(r,dpi)));
        var old=frames[..^1];
        if(old.All(area.Contains)&&Clear(old,1)){
            foreach(double spacing in new[]{gap,Math.Round(8*dpi),1}.Distinct()){
                var open=Vacancies.Auto(area,frames,minimum[^1],spacing);
                if(open!=null)return open;
            }
        }
        if(vacancyOnly)return null;
        if(n==2)return Pair(area,frames,minimum,gap,false)??Pair(area,frames,minimum,gap,true);
        // Up to four windows: enumerate all row assignments. Keep horizontal
        // order within a row, testing both ends for the new window.
        Rect[]? best=null;
        double score=double.PositiveInfinity;
        for(int count=1;count<=n;count++){
            for(int code=0;code<(int)Math.Pow(count,n);code++){
                var rows=Enumerable.Range(0,count).Select(_=>new List<int>()).ToArray();
                int value=code;
                foreach(int i in Enumerable.Range(0,n).OrderBy(i=>frames[i].Left)){
                    rows[value%count].Add(i);value/=count;
                }
                if(rows.Any(row=>row.Count==0))continue;
                var heights=Fit(rows.Select(row=>row.Max(i=>frames[i].Height)).ToArray(),
                    rows.Select(row=>row.Max(i=>minimum[i].Height)).ToArray(),area.Height-gap*(count-1));
                if(heights==null)continue;
                var targetRow=rows.First(row=>row.Contains(n-1));
                targetRow.Remove(n-1);
                for(int at=targetRow.Count;at>=0;at--){
                    targetRow.Insert(at,n-1);
                    Rect[] result=new Rect[n];
                    double y=area.Top;
                    bool valid=true;
                    for(int k=0;k<count;k++){
                        var row=rows[k];
                        var widths=Fit(row.Select(i=>frames[i].Width).ToArray(),
                            row.Select(i=>minimum[i].Width).ToArray(),area.Width-gap*(row.Count-1));
                        if(widths==null){valid=false;break;}
                        double right=area.Right-widths.Sum()-gap*(row.Count-1);
                        double x=area.Left;
                        for(int j=0;j<row.Count;j++){
                            int i=row[j];
                            double height=Math.Min(frames[i].Height,heights[k]);
                            double top=i==n-1?old[^1].Top:frames[i].Top;
                            double wanted=i!=n-1?frames[i].Left:j==0?right:x;
                            if(i==n-1&&j==0&&row.Count>1)wanted=frames[row[1]].Left-gap-widths[j];
                            x=Math.Clamp(wanted,x,right);
                            top=Math.Clamp(top,y,(count==1?area.Bottom:y+heights[k])-height);
                            result[i]=new Rect(x,top,widths[j],height);
                            x+=widths[j]+gap;right+=widths[j]+gap;
                        }
                        y+=heights[k]+gap;
                    }
                    targetRow.RemoveAt(at);
                    if(!valid)continue;
                    double loss=0,travel=0;
                    for(int i=0;i<n;i++){
                        loss+=1-result[i].Width*result[i].Height/(frames[i].Width*frames[i].Height);
                        if(i<n-1)travel+=(result[i].Location-frames[i].Location).Length;
                    }
                    double cost=loss*100000+travel;
                    if(cost<score){score=cost;best=result;}
                }
            }
        }
        return best;
    }
}

partial class Line {
    Size[] Limits(nint[] ids,Rect[] frames)=>frames.Select((r,i)=>Win.Minimum(ids[i],r,dpi)).ToArray();

    Task PlaceIncoming(nint incoming,Point? drop,Rect? prior,DropLayout? preview){
        var ids=Active.Where(id=>id==incoming||(!Win.IsIconic(id)&&OnPrimary(Win.Frame(id)))).ToArray();
        var original=ids.Select(Win.Frame).ToArray();
        primaryWork=Win.PrimaryWork(primaryWork);
        if(drop!=null)refillHistory.Remove(current);
        return ApplyLayout(ids,original,original[..^1],null,incoming,drop,prior,preview);
    }
    async Task ApplyLayout(nint[] ids,Rect[] original,Rect[] fallback,Rect[]? affinity,
        nint incoming=0,Point? drop=null,Rect? prior=null,DropLayout? preview=null){
        int version=gestureVersion;
        var min=Limits(ids,original);
        var bounds=BoundsForGesture;
        columnOrigins.Remove(current,out var columnsBeforeRemoval);
        bool Current()=>!closing&&version==gestureVersion&&ids.All(id=>Active.Contains(id)&&Win.IsWindowAlive(id)&&!Win.IsIconic(id));
        Rect[]? Plan(){
            if(incoming==0){
                if(affinity!=null&&History.Restore(ids,affinity,bounds,min,false) is Rect[] previous)return previous;
                // A manual edit or a new size constraint can invalidate the
                // saved triple between removal and the delayed reflow.
                if(affinity!=null&&ids.Length==3&&Tiling.Valid(bounds,affinity,min))return affinity;
                if(affinity!=null&&columnsBeforeRemoval!=null&&
                    ColumnLayout.CloseGaps(bounds,columnsBeforeRemoval,affinity,min,dpi) is Rect[] compact)return compact;
                return Tile(min,affinity);
            }
            if(drop is Point p)return preview?.Confirm(bounds,fallback,min,p)??DropLayout.Plan(bounds,original,min,dpi,p);
            if(History.Restore(ids,fallback,bounds,min,true) is Rect[] next)return next;
            var returning=ReturnLayout(ids,original,min);
            if(returning!=null)return returning;
            if(VacantSlot(ids,fallback,min,bounds) is Rect[] vacant)return vacant;
            if(ids.Length>=3){
                var adapted=ColumnLayout.Add(bounds,fallback,min,dpi);
                if(adapted!=null||ColumnLayout.IsStrip(fallback))return adapted;
            }
            if(prior is Rect saved&&Tiling.Valid(bounds,[..fallback,saved],min))return [..fallback,saved];
            if(ids.Length==1)return [SingleWindow(incoming)];
            // Honor a real vacancy. When the neighbours would all have to
            // move, use the same aligned grid as an explicit rearrangement.
            return Admission.Plan(bounds,original,min,dpi,vacancyOnly:ids.Length>2)??Tile(min);
        }
        foreach(var id in ids)joining.Add(id);
        try{
            for(int attempt=0;attempt<=ids.Length+1;attempt++){
                if(!Current())return;
                Rect[]? plan=Plan();
                if(plan==null||!Tiling.Valid(bounds,plan,min))break;
                for(int i=0;i<ids.Length;i++){
                    nint id=ids[i];var current=Win.Frame(id);
                    if(current==plan[i])continue;
                    Win.PlaceLive(id,plan[i],Win.Border(id,current),current.Size==plan[i].Size);
                }
                if(attempt==0&&incoming!=0)Win.SetForegroundWindow(incoming);
                await Task.Delay(100);
                if(!Current())return;
                var actual=ids.Select(Win.Frame).ToArray();
                if(actual.Where((r,i)=>r==original[i]&&r!=plan[i]).Any()){
                    await Task.Delay(100);
                    if(!Current())return;
                    actual=ids.Select(Win.Frame).ToArray();
                }
                // A restored HWND can acquire its invisible border after the
                // first placement. Correct small errors before saving history.
                bool corrected=false;
                if(attempt==0){
                    for(int i=0;i<ids.Length;i++){
                        if(actual[i]==plan[i]||original[i]==plan[i]||Motion.Distance(actual[i],plan[i])>64*dpi)continue;
                        corrected|=Win.PlaceLive(ids[i],plan[i],Win.Border(ids[i],actual[i]),false);
                    }
                }
                if(corrected){
                    await Task.Delay(70);
                    if(!Current())return;
                    actual=ids.Select(Win.Frame).ToArray();
                }
                if(Tiling.Valid(bounds,actual,min)){
                    for(int i=0;i<ids.Length;i++)positions[ids[i]]=actual[i];
                    if(incoming!=0){
                        vacancies.Remove(current);
                        History.Joined(ids,fallback,actual);
                    }
                    else if(affinity!=null)History.Refilled(ids,actual);
                    RecordRefill(ids,actual);
                    return;
                }
                // Some applications enforce a larger minimum after SetWindowPos.
                for(int i=0;i<ids.Length;i++){
                    if(actual[i].Width>plan[i].Width)min[i].Width=Math.Max(min[i].Width,actual[i].Width);
                    if(actual[i].Height>plan[i].Height)min[i].Height=Math.Max(min[i].Height,actual[i].Height);
                }
            }
            if(!Current())return;
            // Never leave an oversized newcomer on top of its neighbours.
            if(incoming!=0)Hang(incoming,refill:false);
            for(int i=0;i<fallback.Length;i++){
                var id=ids[i];var actual=Win.Frame(id);
                if(actual!=fallback[i])Win.PlaceLive(id,fallback[i],Win.Border(id,actual),false);
                positions[id]=fallback[i];
            }
            Hint(incoming==0?"最小尺寸受限，已保留原布局":"可用空间不足，新窗口已挂回");
        }finally{foreach(var id in ids)joining.Remove(id);}
    }
}

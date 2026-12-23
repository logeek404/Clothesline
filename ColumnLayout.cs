using System.Windows;

// Array order is admission order. All decisions about neighbours and gaps
// must use physical X order, especially after a swap or rotation.
static class ColumnLayout {
    public static bool IsStrip(Rect[] frames){
        if(frames.Length<2||frames.Any(r=>r.Width<=0||r.Height<=0))return false;
        double shared=frames.Min(r=>r.Bottom)-frames.Max(r=>r.Top);
        double tallest=frames.Max(r=>r.Height);
        // A short, vertically centred player leaves two small margins, not
        // one usable upper or lower slot. Keep offset corner layouts distinct.
        if(shared<.8*tallest){
            double midpoint=frames.Average(r=>r.Top+r.Height/2);
            if(shared<.6*tallest||frames.Any(r=>Math.Abs(r.Top+r.Height/2-midpoint)>.1*tallest))return false;
        }
        var sorted=frames.OrderBy(r=>r.Left).ToArray();
        return sorted.Zip(sorted.Skip(1)).All(p=>p.First.Right<=p.Second.Left);
    }

    // Sizes are proportional until a minimum binds. Allocate the remainder
    // only among the still flexible windows.
    static double[]? Widths(double available,double[] weights,double[] floors){
        if(floors.Sum()>available)return null;
        var widths=new double[weights.Length];
        var free=Enumerable.Range(0,weights.Length).ToList();
        while(free.Count>0){
            double total=free.Sum(i=>weights[i]);
            int tight=free.FirstOrDefault(i=>available*weights[i]/total<floors[i],-1);
            if(tight>=0){
                widths[tight]=floors[tight];available-=floors[tight];free.Remove(tight);
                continue;
            }
            foreach(int i in free)widths[i]=Math.Floor(available*weights[i]/total);
            int extra=(int)(available-widths.Where((_,i)=>free.Contains(i)).Sum());
            foreach(int i in free.OrderByDescending(i=>available*weights[i]/total-widths[i]).Take(extra))widths[i]++;
            break;
        }
        return widths;
    }

    static Rect[]? Append(Rect area,Rect[] old,Size[] min,double gap,bool stackLast){
        var order=Enumerable.Range(0,old.Length).OrderBy(i=>old[i].Left).ToArray();
        int last=order[^1];
        if(min.Any(m=>m.Height>area.Height))return null;
        if(stackLast&&min[last].Height+gap+min[^1].Height>area.Height)return null;
        var sequence=stackLast?order:order.Append(old.Length).ToArray();
        var weights=sequence.Select(i=>i==old.Length?old.Average(r=>r.Width):old[i].Width).ToArray();
        var floors=sequence.Select(i=>stackLast&&i==last?Math.Max(min[i].Width,min[^1].Width):min[i].Width).ToArray();
        var widths=Widths(area.Width-gap*(sequence.Length-1),weights,floors);
        if(widths==null)return null;
        var result=new Rect[min.Length];
        double x=area.Left;
        for(int j=0;j<sequence.Length;j++){
            int id=sequence[j];
            bool keepHeight=id<old.Length&&(!stackLast||id!=last);
            result[id]=keepHeight?new Rect(x,old[id].Top,widths[j],old[id].Height)
                :new Rect(x,area.Top,widths[j],area.Height);
            x+=widths[j]+gap;
        }
        if(stackLast){
            var right=result[last];
            double height=Math.Clamp(Math.Floor((area.Height-gap)/2),min[last].Height,area.Height-gap-min[^1].Height);
            result[last].Height=height;
            result[^1]=new Rect(right.Left,right.Top+height+gap,right.Width,area.Height-height-gap);
        }
        return result;
    }

    public static Rect[]? Add(Rect bounds,Rect[] old,Size[] min,double dpi){
        if(old.Length<2||!Admission.Clear(old,0)||!old.All(bounds.Contains))return null;
        var envelope=old.Aggregate(Rect.Union);
        double gap=Math.Round(Layout.Gap(envelope,dpi));
        // Keep the user's outer margins where the layout already spans
        // the workspace. A large unused margin is part of the available room.
        double margin=64*dpi;
        var area=new Rect(new Point(envelope.Left-bounds.Left<=margin?envelope.Left:bounds.Left,
                                    envelope.Top-bounds.Top<=margin?envelope.Top:bounds.Top),
                          new Point(bounds.Right-envelope.Right<=margin?envelope.Right:bounds.Right,
                                    bounds.Bottom-envelope.Bottom<=margin?envelope.Bottom:bounds.Bottom));
        if(IsStrip(old)){
            var sorted=old.OrderBy(r=>r.X).ToArray();
            double space=area.Right-sorted[^1].Right-gap;
            if(space>=min[^1].Width&&area.Height>=min[^1].Height)
                return [..old,new Rect(area.Right-space,area.Top,space,area.Height)];
            foreach(bool split in new[]{false,true}){
                foreach(var box in new[]{area,bounds}){
                    var plan=Append(box,old,min,gap,split)??Append(box,old,min,1,split);
                    if(plan!=null)return plan;
                }
            }
            return null;
        }

        // Discover the hole independently of the incoming app's minimum.
        // A taller app can borrow height from the window below it instead of
        // invalidating the entire layout. Try a direct fit first.
        var probe=new Size(Math.Min(220*dpi,min[^1].Width),Math.Min(135*dpi,min[^1].Height));
        var rooms=Vacancies.Rooms(area,old,probe,gap).OrderByDescending(r=>r.Width*r.Height).ToArray();
        foreach(var room in rooms){
            var proposed=old.Append(room).ToArray();
            if(Tiling.Valid(bounds,proposed,min))return proposed;
        }
        foreach(var room in rooms){
            var proposed=old.Append(room).ToArray();
            var fitted=SlotFit.Fit(area,proposed,min,gap)??SlotFit.Fit(bounds,proposed,min,gap);
            if(fitted!=null&&Tiling.Valid(bounds,fitted,min))return fitted;
        }
        return null;
    }

    public static Rect[]? CloseGaps(Rect bounds,Rect[] original,Rect[] remaining,Size[] min,double dpi){
        if(remaining.Length==0||remaining.Length>=original.Length||!IsStrip(original)||
           !remaining.All(original.Contains))return null;
        var order=Enumerable.Range(0,remaining.Length).OrderBy(i=>remaining[i].Left).ToArray();
        var result=remaining.ToArray();
        var first=order[0];var last=order[^1];
        double left=original.Min(r=>r.Left),right=original.Max(r=>r.Right);
        result[first].Width+=result[first].Left-left;
        result[first].X=left;
        result[last].Width=right-result[last].Left;
        double gap=Math.Round(Layout.Gap(original.Aggregate(Rect.Union),dpi));
        for(int i=1;i<order.Length;i++){
            int a=order[i-1],b=order[i];
            var l=remaining[a];var r=remaining[b];
            if(!original.Any(o=>o.Left>=l.Right&&o.Right<=r.Left))continue;
            double split=Math.Floor((l.Right+r.Left-gap)/2);
            result[a].Width=split-result[a].Left;
            double far=result[b].Right;
            result[b].X=split+gap;
            result[b].Width=far-result[b].Left;
        }
        return Tiling.Valid(bounds,result,min)?result:null;
    }
}

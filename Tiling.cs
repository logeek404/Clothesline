using System.Windows;

// All calculations use integral, visible frame pixels. Prefer one shared row
// boundary across both columns, then independent columns if minima require it.
static class Tiling {
    public static bool Valid(Rect bounds,Rect[] slots,Size[] min)=>slots.Length==min.Length&&
        slots.Select((r,i)=>bounds.Contains(r)&&r.Width>=min[i].Width&&r.Height>=min[i].Height).All(x=>x)
        &&Admission.Clear(slots,1);

    static IEnumerable<int[]> Orders(int[] ids){
        if(ids.Length==0){yield return [];yield break;}
        foreach(int i in ids)
            foreach(var tail in Orders(ids.Where(j=>j!=i).ToArray()))yield return [i,..tail];
    }
    static Rect[]? Grid(Rect area,Size[] min,int[] order,int leftCount,double gap,Rect[]? prior){
        var left=order[..leftCount];var right=order[leftCount..];
        double Width(int[] col)=>col.Max(i=>min[i].Width);
        double Height(int[] col)=>col.Sum(i=>min[i].Height)+(col.Length-1)*gap;
        if(Width(left)+gap+Width(right)>area.Width||Math.Max(Height(left),Height(right))>area.Height)return null;
        var result=new Rect[order.Length];
        double room=area.Width-gap;
        double wanted=room*(order.Length!=3?.5:leftCount==1?.585:.415);
        // Keep an existing divider when collapsing one half of a grid.
        if(prior!=null){
            double l=left.Max(i=>prior[i].Right),r=right.Min(i=>prior[i].Left);
            if(l<=r&&r-l<=gap+12)wanted=l-area.Left;
        }
        double split=Math.Clamp(Math.Round(wanted),Width(left),room-Width(right));
        double? shared=null;
        if(left.Length==2&&right.Length==2){
            double lo=Math.Max(min[left[0]].Height,min[right[0]].Height);
            double hi=area.Height-gap-Math.Max(min[left[1]].Height,min[right[1]].Height);
            if(lo<=hi)shared=Math.Clamp(Math.Floor((area.Height-gap)/2),lo,hi);
        }
        void Place(int[] col,double x,double w){
            double y=area.Top;
            for(int j=0;j<col.Length;j++){
                int i=col[j];
                double h=area.Bottom-y;
                if(j<col.Length-1){
                    var rest=col[(j+1)..];
                    double desired=shared??Math.Floor((h-gap*rest.Length)/(rest.Length+1));
                    if(prior!=null&&col.Length==2&&prior[i].Bottom<=prior[rest[0]].Top&&
                        prior[rest[0]].Top-prior[i].Bottom<=gap+12)
                        desired=prior[i].Bottom-y;
                    h=Math.Clamp(desired,min[i].Height,area.Bottom-y-gap-Height(rest));
                }
                result[i]=new Rect(x,y,w,h);y+=h+gap;
            }
        }
        Place(left,area.Left,split);
        Place(right,area.Left+split+gap,room-split);
        return result;
    }
    public static Rect[]? Pack(Rect area,Size[] min,double dpi,Rect[]? prior=null){
        int n=min.Length;
        if(n<1||n>4||min.Any(s=>s.Width>area.Width||s.Height>area.Height))return null;
        if(n==1)return [area];
        var order=n==4?new[]{0,2,1,3}:Enumerable.Range(0,n).ToArray();
        double normal=Math.Round(Layout.Gap(area,dpi));
        foreach(double gap in new[]{normal,1d}){
            var standard=Grid(area,min,order,n==4?2:1,gap,prior);
            if(prior==null&&standard!=null)return standard;
            if(prior!=null){
                Rect[]? best=null;double score=double.PositiveInfinity;
                foreach(var ids in Orders(order))
                foreach(int cut in n==3?new[]{1,2}:new[]{n==4?2:1}){
                    var plan=Grid(area,min,ids,cut,gap,prior);
                    if(plan==null)continue;
                    double cost=plan.Select((r,i)=>Motion.Distance(r,prior[i])).Sum();
                    if(cost<score){score=cost;best=plan;}
                }
                if(best!=null)return best;
            }
        }
        // Try a different main window, stacked rows, a 1+3 split or a strip.
        static Rect Flip(Rect r)=>new(r.Y,r.X,r.Height,r.Width);
        foreach(double gap in new[]{normal,1d})
        foreach(bool vertical in new[]{false,true}){
            var bounds=vertical?Flip(area):area;
            var sizes=vertical?min.Select(s=>new Size(s.Height,s.Width)).ToArray():min;
            foreach(var ids in Orders(order))
            for(int cut=1;cut<n;cut++){
                var plan=Grid(bounds,sizes,ids,cut,gap,null);
                if(plan!=null)return vertical?plan.Select(Flip).ToArray():plan;
            }
            var strip=WorkspaceLayout.Fit(area,Enumerable.Repeat(area,n).ToArray(),min,gap);
            if(strip!=null)return strip;
        }
        return null;
    }
}

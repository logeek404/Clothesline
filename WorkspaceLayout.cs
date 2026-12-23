using System.Windows;

static class WorkspaceLayout {
    // Detect native mouse snaps as well as changes from external tools.
    public static int Half(Rect work,Rect r,double scale){
        double tolerance=14*scale;
        if(Math.Abs(r.Top-work.Top)>tolerance||Math.Abs(r.Bottom-work.Bottom)>tolerance||
           Math.Abs(r.Width-work.Width/2)>tolerance)return 0;
        return Math.Abs(r.Left-work.Left)<=tolerance?-1:Math.Abs(r.Right-work.Right)<=tolerance?1:0;
    }
    public static Rect[] Rotate(Rect[] slots,int direction){
        int count=slots.Length;
        return slots.Select((_,i)=>slots[(i-direction+count)%count]).ToArray();
    }
    // Divide available space according to the previous sizes and minimums.
    static Rect[]? Strip(Rect area,Rect[] source,Size[] limits,double gap,bool vertical){
        var count=source.Length;
        if(count==0)return [];
        double room=(vertical?area.Height:area.Width)-(count-1)*gap;
        var sizes=limits.Select(m=>vertical?m.Height:m.Width).ToArray();
        var weights=source.Select(f=>vertical?f.Height:f.Width).ToArray();
        if(room<sizes.Sum()||limits.Any(m=>m.Width>area.Width||m.Height>area.Height))return null;
        double spare=room-sizes.Sum(),total=weights.Sum();
        var frames=new Rect[count];
        double edge=vertical?area.Top:area.Left;
        for(int i=0;i<count;i++){
            double extra=i==count-1?spare:Math.Clamp(Math.Round(spare*weights[i]/Math.Max(1,total)),0,spare);
            double length=sizes[i]+extra;
            total-=weights[i];spare-=extra;
            frames[i]=vertical?new Rect(area.Left,edge,area.Width,length):new Rect(edge,area.Top,length,area.Height);
            edge+=length+gap;
        }
        return frames;
    }
    public static Rect[]? Fit(Rect area,Rect[] source,Size[] limits,double gap){
        var strip=Strip(area,source,limits,gap,false)??Strip(area,source,limits,gap,true);
        if(strip!=null)return strip;
        for(int split=1;split<source.Length;split++){
            double minW=limits[..split].Max(s=>s.Width),maxW=area.Width-gap-limits[split..].Max(s=>s.Width);
            if(minW>maxW)continue;
            double w=Math.Clamp(Math.Floor((area.Width-gap)/2),minW,maxW);
            var left=Strip(new Rect(area.X,area.Y,w,area.Height),source[..split],limits[..split],gap,true);
            var right=Strip(new Rect(area.X+w+gap,area.Y,area.Width-w-gap,area.Height),source[split..],limits[split..],gap,true);
            if(left!=null&&right!=null)return [..left,..right];
        }
        return null;
    }
    public static Rect[]? Snap(Rect area,Rect[] source,Size[] limits,int side,double scale){
        double gap=Math.Round(Layout.Gap(area,scale));
        double w=Math.Max(Math.Floor(area.Width/2),limits[0].Width);
        if(w+gap>=area.Width||limits[0].Height>area.Height)return null;
        var main=new Rect(side<0?area.Left:area.Right-w,area.Top,w,area.Height);
        var rest=new Rect(side<0?main.Right+gap:area.Left,area.Top,area.Width-w-gap,area.Height);
        // Don't create nearly immovable strips when two or three neighbours
        // already consume almost all of the remaining half at minimum width.
        double slack=rest.Width-limits.Skip(1).Sum(m=>m.Width)-gap*(source.Length-2);
        Rect[]? slots=null;
        if(source.Length>2&&slack<Math.Min(180*scale,rest.Width*.20))
            slots=Strip(rest,source[1..],limits[1..],gap,true);
        slots??=Fit(rest,source[1..],limits[1..],gap);
        return slots==null?null:[main,..slots];
    }
    public static Rect Interpolate(Rect from,Rect to,double t,bool wrap){
        if(t>=1)return to;
        double mix=t*t*(3-2*t);
        double wave=Math.Sin(Math.PI*mix);
        double factor=1-(wrap ? .095 : .028)*wave;
        double width=(from.Width+(to.Width-from.Width)*mix);
        double height=(from.Height+(to.Height-from.Height)*mix);
        double x=from.Left+(to.Left-from.Left)*mix+width*(1-factor)/2;
        double y=from.Top+(to.Top-from.Top)*mix+height*(1-factor)*(wrap ? .88 : .12);
        return new Rect(Math.Round(x),Math.Round(y),Math.Round(width*factor),Math.Round(height*factor));
    }
}

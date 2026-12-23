using System.Windows;

static class Layout {
    public const double CardStep=114, RopeEdge=98, RackClearance=178;
    public static int RecentCapacity(double width)=>Math.Max(1,1+(int)Math.Floor(
        (width-Math.Floor(width/2)-RopeEdge-RackClearance)/CardStep));
    // Fit all items inside the existing ribbon without covering any window.
    public static Rect[] Strip(double width,int total,bool left){
        if(total==0)return [];
        double mid=Math.Floor(width/2),room=Math.Max(1,mid-144);
        int rows=1;
        double Size(int n)=>Math.Min(room/Math.Ceiling((double)total/n),100d/n);
        if(Size(1)<43){
            while(rows<total&&Size(rows+1)>Size(rows))rows++;
        }
        int count=(int)Math.Ceiling((double)total/rows);
        double pitch=Math.Min(left?80:CardStep,room/count);
        double w=Math.Min(left?60:102,Math.Min(pitch,rows>1?100d/rows:110)*.91);
        double h=rows==1?Math.Min(77,w+13):Math.Min(94d/rows,w+6);
        double origin=Math.Min(RackClearance,mid-8-w/2-(count-1)*pitch);
        var result=new Rect[total];
        for(int i=0;i<total;i++){
            double distance=origin+(i%count)*pitch;
            double y=rows==1?15-12*Math.Pow(distance/mid,2):6+(i/count)*100d/rows;
            result[i]=new Rect(mid+(left?-distance:distance)-w/2,y,w,h);
        }
        return result;
    }
    public static bool AlongRope(double y,Vector travel)=>
        y>=0&&y<=140&&Math.Abs(travel.X)>=8&&
        (travel.Y<43||Math.Abs(travel.X)>=Math.Abs(travel.Y)*1.15);

    // A vacant center or an exchange with a single occupied slot. Never
    // rebuild the order from the process list while the user is dragging.
    public static (double x,nint exchange) RopeTarget(double width,
        IReadOnlyDictionary<nint,double> slots,nint moving,double wanted){
        double mid=Math.Floor(width/2);
        var others=slots.Where(k=>k.Key!=moving).ToArray();
        var candidates=new List<double>{Math.Round(wanted),width-RopeEdge,mid+RackClearance,slots[moving]};
        foreach(var (_,center) in others){
            candidates.Add(center-CardStep);
            candidates.Add(center+CardStep);
        }
        var best=slots[moving];
        foreach(var x in candidates){
            if(x<mid+RackClearance||x>width-RopeEdge)continue;
            if(Math.Abs(x-wanted)<Math.Abs(best-wanted)&&others.All(k=>Math.Abs(k.Value-x)>=CardStep))
                best=x;
        }
        if(others.Length>0){
            var nearest=others.MinBy(k=>Math.Abs(k.Value-wanted));
            if(Math.Abs(nearest.Value-wanted)<Math.Abs(best-wanted))
                return (nearest.Value,nearest.Key);
        }
        return (best,0);
    }
    public static Rect Single(Rect area,string app,Size original,double dpi,bool custom=false){
        var (w,h)=app.ToLowerInvariant() switch {
            "wechat" or "weixin" or "qq" or "telegram" or "discord" or "feishu" => (.43,.76),
            "calculatorapp" or "calc" => (.23,.58),
            "notepad" or "windowsterminal" or "explorer" => (.51,.70),
            "code" or "devenv" or "idea64" or "pycharm64" => (.74,.87),
            "chrome" or "msedge" or "firefox" or "brave" => (.67,.82),
            _ => (.58,.76)
        };
        double Dimension(double length,double fraction,double prior,double min){
            if(custom&&prior>0)return Math.Min(length,prior);
            double target=length*fraction;
            if(prior>0&&prior<length*.96)target=.55*prior+.45*target;
            return Math.Round(Math.Clamp(target,Math.Min(min*dpi,length*.75),length*.89));
        }
        double width=Dimension(area.Width,w,original.Width,320);
        double height=Dimension(area.Height,h,original.Height,230);
        return new(Math.Round(area.X+(area.Width-width)/2),Math.Round(area.Y+(area.Height-height)/2),width,height);
    }
    public static Rect Below(Rect r,double top){
        if(r.Top>=top)return r;
        return new(r.Left,top,r.Width,r.Bottom>top+100?r.Bottom-top:r.Height);
    }

    // Reserve enough space for every remaining card, even on a full page.
    public static Dictionary<nint,double> Centers(nint[] items,double width,
        IReadOnlyDictionary<nint,(double x,long order)> pins){
        var result=new Dictionary<nint,double>();
        double mid=Math.Floor(width/2),edge=RopeEdge,inner=RackClearance;
        double step=CardStep;
        var ranges=new List<(double a,double b)>{(mid+inner,width-edge)};
        int Capacity(double span)=>span<0?0:1+(int)Math.Floor((span+.0001)/step);
        foreach(var id in items.OrderByDescending(id=>pins.GetValueOrDefault(id).order)){
            int i=Array.IndexOf(items,id);
            double desired=pins.TryGetValue(id,out var pin)?pin.x:mid+inner+step*i;
            int spare=ranges.Sum(r=>Capacity(r.b-r.a))-(items.Length-result.Count);
            double distance=double.PositiveInfinity,best=0;
            int chosen=-1;
            for(int j=0;j<ranges.Count;j++){
                var (a,b)=ranges[j];
                int reserve=Math.Max(0,Capacity(b-a)-1-spare);
                for(int left=0;left<=reserve;left++){
                    double lo=a+left*step,hi=b-(reserve-left)*step;
                    double x=Math.Clamp(Math.Round(desired),lo,Math.Max(lo,hi));
                    if(Math.Abs(x-desired)>=distance)continue;
                    best=x;chosen=j;distance=Math.Abs(x-desired);
                }
            }
            if(chosen<0)break;
            result[id]=best;
            var range=ranges[chosen];ranges.RemoveAt(chosen);
            if(best-step>=range.a)ranges.Add((range.a,best-step));
            if(best+step<=range.b)ranges.Add((best+step,range.b));
        }
        return result;
    }
    public static double Gap(Rect r,double dpi)=>Math.Clamp(Math.Min(r.Width,r.Height)*.019,8*dpi,22*dpi);
    public static Rect[] Pack(Rect area,int count,double dpi){
        double gap=Gap(area,dpi), x=area.X,y=area.Y,w=area.Width,h=area.Height;
        double col=(w-gap)/2,row=(h-gap)/2;
        if(count==3)col*=1.17;
        var a=new Rect(x,y,col,h);
        var b=new Rect(x+col+gap,y,w-col-gap,h);
        Rect Top(Rect r)=>new(r.X,r.Y,r.Width,row);
        Rect Bottom(Rect r)=>new(r.X,y+row+gap,r.Width,row);
        return count switch {
            0=>[],1=>[Single(area,"",new Size(),dpi)],2=>[a,b],
            3=>[a,Top(b),Bottom(b)],4=>[Top(a),Top(b),Bottom(a),Bottom(b)],
            _=>throw new ArgumentOutOfRangeException()
        };
    }
    public static Rect Fit(Rect before,Rect moved,Rect other,double dpi,bool resize){
        double gap=Gap(moved,dpi), range=36*dpi;
        bool Near(double x,double y)=>Math.Abs(x-y)<range;
        bool vertical=Math.Min(before.Bottom,other.Bottom)-Math.Max(before.Top,other.Top)>40*dpi;
        bool horizontal=Math.Min(before.Right,other.Right)-Math.Max(before.Left,other.Left)>40*dpi;
        if(!resize){
            if(vertical){
                if(Near(moved.Right,other.Left))moved.X=other.Left-gap-moved.Width;
                else if(Near(moved.Left,other.Right))moved.X=other.Right+gap;
            }
            if(horizontal){
                if(Near(moved.Bottom,other.Top))moved.Y=other.Top-gap-moved.Height;
                else if(Near(moved.Top,other.Bottom))moved.Y=other.Bottom+gap;
            }
            return moved;
        }
        var translated=other;
        if(vertical){
            if(Near(before.Right,other.Left))translated.X=moved.Right+gap;
            else if(Near(before.Left,other.Right))translated.X=moved.Left-gap-other.Width;
        }
        if(horizontal){
            if(Near(before.Bottom,other.Top))translated.Y=moved.Bottom+gap;
            else if(Near(before.Top,other.Bottom))translated.Y=moved.Top-gap-other.Height;
        }
        return translated;
    }
}



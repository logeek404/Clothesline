using System.Windows;

// Only the last rectangle represents the new window.
static class Vacancies {
    public static IEnumerable<Rect> Rooms(Rect area,Rect[] old,Size minimum,double gap){
        foreach(double left in old.Select(o=>o.Right+gap).Prepend(area.Left))
        foreach(double top in old.Select(o=>o.Bottom+gap).Prepend(area.Top))
        foreach(double right in old.Select(o=>o.Left-gap).Prepend(area.Right))
        foreach(double bottom in old.Select(o=>o.Top-gap).Prepend(area.Bottom)){
            if(left<area.Left||top<area.Top||right>area.Right||bottom>area.Bottom||
                right-left<minimum.Width||bottom-top<minimum.Height)continue;
            var room=new Rect(left,top,right-left,bottom-top);
            if(old.All(o=>Separated(o,room,gap)))yield return room;
        }
    }
    public static bool Separated(Rect a,Rect b,double gap)=>
        a.Right+gap<=b.Left||b.Right+gap<=a.Left||a.Bottom+gap<=b.Top||b.Bottom+gap<=a.Top;

    public static Rect[]? Auto(Rect area,Rect[] frames,Size min,double gap){
        var old=frames[..^1];var incoming=frames[^1];
        var anchor=old[^1];
        double best=double.PositiveInfinity;
        Rect? choice=null;
        foreach(var room in Rooms(area,old,min,gap)){
            double w=Math.Min(room.Width,incoming.Width),h=Math.Min(room.Height,incoming.Height);
            double x=Math.Clamp(anchor.Right+gap,room.Left,room.Right-w);
            double y=Math.Clamp(anchor.Top,room.Top,room.Bottom-h);
            var slot=new Rect(x,y,w,h);
            // Favor the most usable area, then alignment with the last window.
            double cost=-w*h+(Math.Abs(x-anchor.Right-gap)+Math.Abs(y-anchor.Top))*.01;
            if(cost<best){best=cost;choice=slot;}
        }
        return choice.HasValue?[..old,choice.Value]:null;
    }

    // Evaluate both horizontal and vertical seams. The incoming window owns
    // the pointer, and only the two facing edges are allowed to retreat.
    public static Rect[]? Insert(Rect area,Rect[] frames,Size[] minimum,double dpi,Point point,double gap,out bool nearSeam)=>
        Insert(area,frames,minimum,dpi,point,gap,out nearSeam,out _);
    public static Rect[]? Insert(Rect area,Rect[] frames,Size[] minimum,double dpi,Point point,double gap,out bool nearSeam,out bool isVertical){
        Rect[]? best=null;
        bool selectedVertical=false;
        double distance=double.PositiveInfinity;
        bool detected=false;
        void TryAxis(bool vertical){
            double Start(Rect r)=>vertical?r.Top:r.Left;
            double End(Rect r)=>vertical?r.Bottom:r.Right;
            double Low(Rect r)=>vertical?r.Left:r.Top;
            double High(Rect r)=>vertical?r.Right:r.Bottom;
            double MinSpan(Size s)=>vertical?s.Height:s.Width;
            double MinCross(Size s)=>vertical?s.Width:s.Height;
            Rect Make(double start,double low,double length,double breadth)=>
                vertical?new Rect(low,start,breadth,length):new Rect(start,low,length,breadth);
            double u=vertical?point.Y:point.X,v=vertical?point.X:point.Y;
            var newMin=minimum[^1];
            for(int i=0;i<frames.Length-1;i++)
            for(int j=0;j<frames.Length-1;j++){
                if(i==j)continue;
                var a=frames[i];var b=frames[j];
                double separation=Start(b)-End(a);
                if(separation < -8*dpi||separation>115*dpi)continue;
                double lo=Math.Max(Low(a),Low(b)),hi=Math.Min(High(a),High(b));
                double center=(End(a)+Start(b))/2;
                double dist=Math.Abs(u-center);
                if(hi<=lo||v<lo||v>hi||dist>Math.Max(58*dpi,separation/2+12*dpi))continue;
                detected=true;
                if(dist>=distance||MinCross(newMin)>hi-lo)continue;
                double outerStart=Start(a),outerEnd=End(b);
                double available=outerEnd-outerStart-MinSpan(minimum[i])-MinSpan(minimum[j])-MinSpan(newMin);
                double spacing=Math.Min(gap,Math.Floor(available/2));
                if(spacing<1)continue;
                double from=outerStart+MinSpan(minimum[i])+spacing;
                double to=outerEnd-MinSpan(minimum[j])-spacing;
                if(u<from||u>to)continue;
                double desired=Math.Max(MinSpan(newMin),Math.Min(MinSpan(frames[^1].Size),Math.Floor((outerEnd-outerStart-2*spacing)/3)));
                double length=Math.Min(desired,to-from);
                double start=Math.Clamp(Math.Round(u-length/2),from,to-length);
                double breadth=Math.Clamp(MinCross(frames[^1].Size),MinCross(newMin),hi-lo);
                double low=Math.Clamp(Math.Round(v-breadth/2),lo,hi-breadth);
                var inserted=Make(start,low,length,breadth);
                if(!area.Contains(inserted)||!inserted.Contains(point))continue;
                bool clear=true;
                for(int k=0;k<frames.Length-1;k++)
                    if(k!=i&&k!=j&&!Separated(frames[k],inserted,1)){clear=false;break;}
                if(!clear)continue;
                var plan=frames.ToArray();
                double right=start+length+spacing;
                plan[i]=Make(outerStart,Low(a),start-spacing-outerStart,High(a)-Low(a));
                plan[j]=Make(right,Low(b),outerEnd-right,High(b)-Low(b));
                plan[^1]=inserted;
                best=plan;distance=dist;selectedVertical=vertical;
            }
        }
        TryAxis(false);TryAxis(true);
        nearSeam=detected;
        isVertical=selectedVertical;
        return best;
    }
}

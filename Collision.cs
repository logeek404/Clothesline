using System.Windows;

// All coordinates are visible frame pixels. Index zero is the user's window.
static class Collision {
    // A saved return position is valid only while the driver remains on
    // the same side. Crossing a clear corner changes the contact axis.
    public static Rect[] Rebase(Rect[] home,Rect driver){
        static (int x,int y) Side(Rect a,Rect b)=>(
            a.Right<=b.Left?-1:a.Left>=b.Right?1:0,
            a.Bottom<=b.Top?-1:a.Top>=b.Bottom?1:0);
        bool changed=false;
        for(int i=1;i<home.Length;i++){
            var side=Side(driver,home[i]);
            if(side==(0,0))return home;
            changed|=side!=Side(home[0],home[i]);
        }
        if(!changed)return home;
        var reset=home.ToArray();
        reset[0]=driver;
        return reset;
    }
    public static Rect[] Move(Rect area,Rect[] original,Vector delta,double dpi,Size[] minimum){
        var first=original[0];
        first.Offset(delta);
        first.X=Math.Clamp(first.X,area.Left,Math.Max(area.Left,area.Right-first.Width));
        first.Y=Math.Clamp(first.Y,area.Top,Math.Max(area.Top,area.Bottom-first.Height));
        return Resolve(area,original,first,dpi,minimum,true);
    }
    public static Rect[] Resolve(Rect area,Rect[] original,Rect first,double dpi,Size[] minimum,bool moving){
        var result=original.ToArray();
        result[0]=first;
        var delta=first.Location-original[0].Location;
        double gap=Math.Round(Layout.Gap(first,dpi));
        void Slide(bool vertical){
            bool low=vertical?first.Top<original[0].Top:first.Left<original[0].Left;
            bool high=vertical?first.Bottom>original[0].Bottom:first.Right>original[0].Right;
            if(low||high)Push(result,original,minimum,area,gap,vertical,moving&&low!=high?(low?-1:1):0);
        }
        bool verticalFirst=Math.Abs(delta.Y)>Math.Abs(delta.X);
        Slide(verticalFirst);
        Slide(!verticalFirst);
        return result;
    }

    // Mirror the dragged edge until the opposite side reaches the work area.
    static (double pos,double size) Expand(double start,double end,double delta,double lo,double hi,double min){
        double length=end-start;
        if(delta==0)return(start,length);
        double radius=Math.Max((Math.Min(min,length)-length)/2,delta);
        double left=start-radius,right=end+radius;
        if(radius>0){
            left=Math.Max(lo,left);right=Math.Min(hi,right);
        }
        return(Math.Round(left),Math.Max(1,Math.Round(right)-Math.Round(left)));
    }
    public static Rect[] Resize(Rect area,Rect[] original,Vector delta,double dpi,Size[] minimum,
        bool center=true,int edgeX=1,int edgeY=1,(bool x,bool y) pinned=default){
        var r=original[0];
        (double pos,double size) Axis(double a,double b,double d,int side,double lo,double hi,double min,bool pin){
            if(side==0)return(a,b-a);
            if(center&&!pin)return Expand(a,b,d,lo,hi,min);
            double length=Math.Max(min,Math.Min(b-a+d,side>0?hi-a:b-lo));
            return(side>0?a:b-length,length);
        }
        var x=Axis(r.Left,r.Right,delta.X,edgeX,area.Left,area.Right,minimum[0].Width,pinned.x);
        var y=Axis(r.Top,r.Bottom,delta.Y,edgeY,area.Top,area.Bottom,minimum[0].Height,pinned.y);
        return Resolve(area,original,new Rect(x.pos,y.pos,x.size,y.size),dpi,minimum,false);
    }
    static void Push(Rect[] frames,Rect[] original,Size[] min,Rect area,double gap,bool vertical,int direction=0){
        double Start(Rect r)=>vertical?r.Top:r.Left;
        double End(Rect r)=>vertical?r.Bottom:r.Right;
        double Mid(Rect r)=>(Start(r)+End(r))/2;
        double CrossOverlap(Rect a,Rect b)=>vertical?
            Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left):
            Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top);
        bool Linked(int i,int j){
            // Determine the separating axis from the pre-drag rectangles.
            // A slight overlap between rows must never turn them into a chain.
            var a=original[i];var b=original[j];
            double along=Math.Min(End(a),End(b))-Math.Max(Start(a),Start(b));
            double across=CrossOverlap(a,b);
            if(along>0&&across<along)return false;
            if(across>0&&along==across)return !vertical;
            return CrossOverlap(frames[i],frames[j])>0;
        }
        void Set(int i,double a,double b){
            Rect f=frames[i];
            frames[i]=vertical?new Rect(f.Left,a,f.Width,b-a):new Rect(a,f.Top,b-a,f.Height);
        }
        foreach(int sign in new[]{-1,1}){
            if(direction!=0&&sign!=direction)continue;
            // Work in outward coordinates, so left and right use the same solver.
            double Near(Rect f)=>sign>0?Start(f):-End(f);
            double Far(Rect f)=>sign>0?End(f):-Start(f);
            double Floor(int i)=>Math.Min(End(original[i])-Start(original[i]),vertical?min[i].Height:min[i].Width);
            void Place(int i,double a,double b){if(sign>0)Set(i,a,b);else Set(i,-b,-a);}
            var order=Enumerable.Range(1,frames.Length-1)
                .Where(i=>sign*(Mid(original[i])-Mid(original[0]))>0)
                .OrderBy(i=>Near(original[i])).Prepend(0).ToArray();
            var limit=new double[frames.Length];
            // Reserve only the minimum footprint downstream. The outermost window
            // therefore absorbs the shortage before the inner one loses any size.
            for(int p=order.Length-1;p>=0;p--){
                int i=order[p];limit[i]=Far(area);
                for(int q=p+1;q<order.Length;q++){
                    int j=order[q];
                    if(Linked(i,j))
                        limit[i]=Math.Min(limit[i],limit[j]-Floor(j)-gap);
                }
            }
            if(Far(frames[0])<=Far(original[0]))continue;
            double edge=Math.Max(Far(original[0]),Math.Min(Far(frames[0]),limit[0]));
            double start=direction==0?Near(frames[0]):edge-(End(frames[0])-Start(frames[0]));
            Place(0,start,edge);
            var touched=new bool[frames.Length];touched[0]=true;
            for(int p=1;p<order.Length;p++){
                int i=order[p];
                double near=Near(original[i]);
                for(int q=0;q<p;q++){
                    int j=order[q];
                    if(touched[j]&&Linked(j,i))near=Math.Max(near,Far(frames[j])+gap);
                }
                if(near<=Near(original[i]))continue;
                double length=Math.Min(Far(original[i])-Near(original[i]),limit[i]-near);
                if(length<Floor(i))continue;
                Place(i,near,near+length);touched[i]=true;
            }
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

enum DropKind { Free,Left,Right,Top,Bottom,InsertColumn,InsertRow,Replace,Blocked }
readonly record struct DropHint(DropKind Kind,Rect Region,Rect Badge);

// Prepare once when the drag starts. Only the selected rectangle is drawn
// at full size; alternative placements can occupy the same screen pixels.
sealed class DropLayout {
    readonly Rect area;
    readonly Rect[] frames,old,rooms;
    readonly Size[] minimum;
    readonly double dpi,gap;
    readonly (Rect slot,Rect[] rest,DropKind kind)[] splits;
    public DropLayout(Rect area,Rect[] frames,Size[] minimum,double dpi){
        this.area=area;this.frames=frames;this.minimum=minimum;this.dpi=dpi;
        old=frames[..^1];
        gap=Math.Round(frames.Max(r=>Layout.Gap(r,dpi)));
        rooms=old.Length>=4?[]:Vacancies.Rooms(area,old,minimum[^1],gap).Distinct().ToArray();
        splits=old.Length>=4?[]:Splits(area,frames,minimum,gap).ToArray();
    }
    public static Rect[]? Plan(Rect area,Rect[] frames,Size[] minimum,double dpi,Point point)=>
        new DropLayout(area,frames,minimum,dpi).Select(point,out _);
    public Rect[]? Confirm(Rect bounds,Rect[] neighbours,Size[] limits,Point release){
        if(bounds!=area||!old.SequenceEqual(neighbours)||old.Length>=4)return null;
        var slots=Select(release,out _);
        return slots!=null&&Tiling.Valid(bounds,slots,limits)?slots:null;
    }
    public Rect[]? Select(Point point,out DropKind kind){
        kind=DropKind.Free;
        if(!area.Contains(point))return null;
        if(old.Length>=4){
            kind=DropKind.Replace;
            int hit=Array.FindIndex(old,r=>r.Contains(point));
            return hit<0?null:[old[hit]];
        }
        var size=frames[^1].Size;
        var min=minimum[^1];
        double w=Math.Max(size.Width,min.Width),h=Math.Max(size.Height,min.Height);
        Rect Anchor(Rect room){
            double width=Math.Min(room.Width,w),height=Math.Min(room.Height,h);
            return new(Math.Clamp(Math.Round(point.X-width/2),room.Left,room.Right-width),
                Math.Clamp(Math.Round(point.Y-height/2),room.Top,room.Bottom-height),width,height);
        }
        if(old.Length==0)return [Anchor(area)];
        // Every maximal free rectangle is bounded by a screen or window edge.
        // Rank by cursor containment, then by retained window area.
        double best=double.PositiveInfinity;
        Rect[]? chosen=null;
        void Consider(Rect room){
            if(room.Width<min.Width||room.Height<min.Height)return;
            var candidate=Anchor(room);
            var dx=Math.Max(0,Math.Max(candidate.Left-point.X,point.X-candidate.Right));
            var dy=Math.Max(0,Math.Max(candidate.Top-point.Y,point.Y-candidate.Bottom));
            double loss=1-candidate.Width*candidate.Height/(w*h);
            double cost=dx*dx+dy*dy+loss*1200;
            if(cost>=best||!candidate.Contains(point))return;
            best=cost;
            chosen=[..old,candidate];
        }
        foreach(var room in rooms)
            if(room.Contains(point))Consider(room);
        if(chosen!=null)return chosen;
        var insert=Vacancies.Insert(area,frames,minimum,dpi,point,gap,out var nearSeam,out var vertical);
        if(nearSeam){
            kind=vertical?DropKind.InsertRow:DropKind.InsertColumn;
            return insert;
        }
        // At corners both splits can fit. Prefer the nearer edge, not the
        // largest area or whichever split was enumerated first.
        foreach(var (slot,rest,side) in splits){
            if(!slot.Contains(point))continue;
            double distance=side switch{
                DropKind.Left=>point.X-slot.Left, DropKind.Right=>slot.Right-point.X,
                DropKind.Top=>point.Y-slot.Top, _=>slot.Bottom-point.Y
            };
            if(distance>=best)continue;
            best=distance;kind=side;
            chosen=[..rest,Anchor(slot)];
        }
        return chosen;
    }
    // Use the same split candidates for the initial guides and final placement.
    static IEnumerable<(Rect slot,Rect[] rest,DropKind kind)> Splits(Rect area,Rect[] frames,Size[] minimum,double gap){
        var old=frames[..^1];var min=minimum[^1];
        for(int i=0;i<old.Length;i++){
            var o=old[i];
            foreach(bool vertical in new[]{false,true}){
                double available=(vertical?o.Height:o.Width)-gap;
                double smallest=vertical?min.Height:min.Width;
                double keep=vertical?minimum[i].Height:minimum[i].Width;
                if(available<smallest+keep)continue;
                double wanted=vertical?frames[^1].Height:frames[^1].Width;
                double part=Math.Clamp(Math.Min(wanted,Math.Floor(available/2)),smallest,available-keep);
                foreach(bool low in new[]{true,false}){
                    var rest=old.ToArray();var slot=o;
                    if(vertical){
                        slot.Height=part;rest[i].Height=available-part;
                        if(low)rest[i].Y=slot.Bottom+gap;else slot.Y=o.Bottom-part;
                    }else{
                        slot.Width=part;rest[i].Width=available-part;
                        if(low)rest[i].X=slot.Right+gap;else slot.X=o.Right-part;
                    }
                    // Splitting within an existing slot never narrows the
                    // gap to an unrelated window. Respect its original margin.
                    if(area.Contains(slot)&&rest.All(r=>Vacancies.Separated(r,slot,1)))
                        yield return (slot,rest,vertical?(low?DropKind.Top:DropKind.Bottom):(low?DropKind.Left:DropKind.Right));
                }
            }
        }
    }
    IEnumerable<(Rect region,DropKind kind)> Choices(){
        if(old.Length==0){yield return (area,DropKind.Free);yield break;}
        if(old.Length>=4){
            foreach(var r in old)yield return (Rect.Intersect(area,r),DropKind.Replace);
            yield break;
        }
        foreach(var room in rooms.OrderByDescending(r=>r.Width*r.Height))
            if(!rooms.Any(other=>other!=room&&other.Contains(room)))yield return (room,DropKind.Free);
        foreach(var (slot,_,kind) in splits)yield return (slot,kind);
        // Mark only seams that the insertion solver can actually use.
        foreach(var a in old)foreach(var b in old){
            if(a==b)continue;
            double top=Math.Max(a.Top,b.Top),bottom=Math.Min(a.Bottom,b.Bottom);
            double left=Math.Max(a.Left,b.Left),right=Math.Min(a.Right,b.Right);
            Rect seam;
            if(bottom>top&&b.Left>=a.Right&&b.Left-a.Right<=115*dpi)
                seam=new Rect(a.Right,top,b.Left-a.Right,bottom-top);
            else if(right>left&&b.Top>=a.Bottom&&b.Top-a.Bottom<=115*dpi)
                seam=new Rect(left,a.Bottom,right-left,b.Top-a.Bottom);
            else continue;
            var point=new Point(seam.X+seam.Width/2,seam.Y+seam.Height/2);
            if(Vacancies.Insert(area,frames,minimum,dpi,point,gap,out _,out var vertical)!=null)
                yield return (seam,vertical?DropKind.InsertRow:DropKind.InsertColumn);
        }
    }
    public List<DropHint> Hints()=>PlaceHints(area,dpi,Choices(),p=>Select(p,out var kind)==null?null:kind);
    public static List<DropHint> PlaceHints(Rect area,double dpi,IEnumerable<(Rect region,DropKind kind)> choices,
        Func<Point,DropKind?> resolve,bool ctrl=false){
        List<DropHint> hints=[];
        foreach(var (r,kind) in choices){
            if(r.IsEmpty)continue;
            double x=r.Left+r.Width/2,y=r.Top+r.Height/2;
            // Ctrl splits are narrow strips along the stationary window.
            double dx=ctrl?Math.Min(48*dpi,r.Width*.065):Math.Min(105*dpi,r.Width*.5);
            double dy=ctrl?Math.Min(56*dpi,r.Height*.065):Math.Min(92*dpi,r.Height*.5);
            if(kind==DropKind.Left)x=r.Left+dx;
            if(kind==DropKind.Right)x=r.Right-dx;
            if(kind==DropKind.Top)y=r.Top+dy;
            if(kind==DropKind.Bottom)y=r.Bottom-dy;
            bool horizontal=kind is DropKind.Top or DropKind.Bottom or DropKind.InsertRow;
            foreach(double fraction in new[]{0,.22,-.22,.34,-.34}){
                var p=new Point(x+(horizontal?r.Width*fraction:0),y+(horizontal?0:r.Height*fraction));
                var badge=new Rect(p.X-23*dpi,p.Y-20*dpi,46*dpi,40*dpi);
                if(!area.Contains(badge)||hints.Any(other=>!Vacancies.Separated(other.Badge,badge,10*dpi)))continue;
                // Only advertise an action if dropping at the marker does it.
                if(resolve(p)!=kind)continue;
                hints.Add(new(kind,r,badge));break;
            }
        }
        return hints;
    }
}

partial class Line {
    Border? dropOutline;
    readonly List<DropBadge> dropGuides=[];
    DropBadge? fallbackBadge;
    DropLayout? dropMap;
    const double RibbonHeight=225;
    bool DesktopDrop(Point p,double travelX)=>BoundsForGesture.Contains(p)
        &&(p.Y>=140*dpi||Math.Abs(travelX)>150);
    Rect SingleWindow(nint h){
        bool custom=sizes.TryGetValue(h,out var size);
        if(!custom)size=originals.TryGetValue(h,out var record)?record.pos.normal.Rect.Size:Win.Save(h).normal.Rect.Size;
        return Layout.Single(area,Win.AppName(h),size,dpi,custom);
    }
    void HideDrop(){
        foreach(var guide in dropGuides)canvas.Children.Remove(guide);
        dropGuides.Clear();
        if(fallbackBadge!=null)canvas.Children.Remove(fallbackBadge);
        fallbackBadge=null;
        if(dropOutline!=null)canvas.Children.Remove(dropOutline);
        dropOutline=null;dropMap=null;
        if(Height!=RibbonHeight)Height=RibbonHeight;
    }
    void ShowDropOutline(nint h,Point p,bool select=true){
        if(dropOutline==null){
            var ids=Active.Where(o=>o!=h&&!Win.IsIconic(o)&&OnPrimary(Win.Frame(o))).Append(h).ToArray();
            var dragFrames=ids.Select(Win.Frame).ToArray();
            for(int i=0;i<ids.Length-1;i++)dragFrames[i]=BeforeAdmission(ids[i],dragFrames[i]);
            if(ids.Length==1)dragFrames[^1]=SingleWindow(h);
            else if(Win.IsIconic(h)||Win.IsZoomed(h))
                dragFrames[^1]=hungFrames.GetValueOrDefault(h,Win.Save(h).normal.Rect);
            BeginDrop(new DropLayout(BoundsForGesture,dragFrames,Limits(ids,dragFrames),dpi));
        }
        UpdateDrop(p,select);
    }
    void BeginDrop(DropLayout map){
        dropMap=map;
        BeginGuides(map.Hints());
    }
    void BeginGuides(List<DropHint> hints){
        Height=screen.Height/dpi;
        foreach(var hint in hints)dropGuides.Add(ShowMarker(hint));
        dropOutline=Put(new GlassBorder{
            IsHitTestVisible=false,CornerRadius=new(12),Visibility=Visibility.Hidden
        },0,0);
        Shade(dropOutline,true);
        dropOutline.BorderBrush=Paint("#CC79E3C1");
        Panel.SetZIndex(dropOutline,-2);
    }
    void UpdateDrop(Point p,bool select){
        if(dropOutline==null||dropMap==null)return;
        var kind=DropKind.Free;
        var plan=select?dropMap.Select(p,out kind):null;
        ShowPlacement(p,kind,plan==null?Rect.Empty:plan[^1]);
    }
    void ShowPlacement(Point p,DropKind kind,Rect f){
        if(dropOutline==null)return;
        // Choose one symbol even when two seams share a destination.
        DropBadge? target=null;
        double nearest=double.PositiveInfinity;
        foreach(var guide in dropGuides){
            var hint=guide.Hint;
            if(kind!=hint.Kind||f.IsEmpty)continue;
            var region=hint.Region;
            var closest=new Point(Math.Clamp(p.X,region.Left,region.Right),Math.Clamp(p.Y,region.Top,region.Bottom));
            double distance=(closest-p).LengthSquared;
            if(distance<nearest){nearest=distance;target=guide;}
        }
        var selected=target!=null&&f.Contains(target.Hint.Badge)?target:null;
        // Reordering can put the final slot far from the selected seam.
        // Keep its symbol inside the preview. A rejected drop has no frame.
        Rect extra=Rect.Empty;
        if(kind==DropKind.Blocked||selected==null&&!f.IsEmpty&&f.Width>=46*dpi&&f.Height>=40*dpi){
            var region=f.IsEmpty?BoundsForGesture:f;
            double x=f.IsEmpty?Math.Clamp(p.X-23*dpi,region.Left,region.Right-46*dpi):f.X+f.Width/2-23*dpi;
            double y=f.IsEmpty?Math.Clamp(p.Y-52*dpi,region.Top,region.Bottom-40*dpi):f.Y+f.Height/2-20*dpi;
            extra=new Rect(x,y,46*dpi,40*dpi);
            if(fallbackBadge?.Hint.Kind!=kind){
                if(fallbackBadge!=null)canvas.Children.Remove(fallbackBadge);
                fallbackBadge=ShowMarker(new(kind,region,extra),false);
                fallbackBadge.Highlight(true);
            }
            Canvas.SetLeft(fallbackBadge,x/dpi);Canvas.SetTop(fallbackBadge,y/dpi);
            fallbackBadge.Visibility=Visibility.Visible;
        }else if(fallbackBadge!=null)fallbackBadge.Visibility=Visibility.Hidden;
        foreach(var guide in dropGuides){
            var badge=guide.Hint.Badge;
            bool clear=guide!=target&&(f.IsEmpty||Vacancies.Separated(badge,f,8*dpi))&&
                (extra.IsEmpty||Vacancies.Separated(badge,extra,10*dpi));
            guide.Visibility=guide==selected||clear?Visibility.Visible:Visibility.Hidden;
            guide.Highlight(guide==selected);
        }
        dropOutline.Visibility=f.IsEmpty?Visibility.Hidden:Visibility.Visible;
        if(f.IsEmpty)return;
        Canvas.SetLeft(dropOutline,f.Left/dpi);Canvas.SetTop(dropOutline,f.Top/dpi);
        dropOutline.Width=f.Width/dpi;dropOutline.Height=f.Height/dpi;
    }
    DropBadge ShowMarker(DropHint hint,bool sample=true){
        var r=hint.Badge;
        var marker=Put(new DropBadge(hint,sample&&IsLoaded?Frost(r):null){
            Width=r.Width/dpi,Height=r.Height/dpi,IsHitTestVisible=false,Tag=hint,
            BorderThickness=new(1.25),CornerRadius=new(11),
            Effect=new System.Windows.Media.Effects.DropShadowEffect{
                Color=Color.FromRgb(8,26,39),BlurRadius=9,Direction=270,ShadowDepth=2,Opacity=.55}
        },r.X/dpi,r.Y/dpi);
        Panel.SetZIndex(marker,-1);
        return marker;
    }
    sealed class DropBadge : Border {
        public readonly DropHint Hint;
        readonly Brush idle,hover;
        readonly Image normal,selected;
        bool? active;
        public bool Selected=>active==true;
        public DropBadge(DropHint hint,ImageSource? frost){
            Hint=hint;
            idle=Surface(frost,false,false);hover=Surface(frost,true,hint.Kind==DropKind.Blocked);
            normal=DropSymbol(hint.Kind,false);selected=DropSymbol(hint.Kind,true);
            Highlight(false);
        }
        public void Highlight(bool value){
            if(value==active)return;
            active=value;
            Background=value?hover:idle;
            BorderBrush=value?selectedRim:idleRim;
            Child=value?selected:normal;
        }
        static Brush Surface(ImageSource? frost,bool active,bool blocked){
            var group=new DrawingGroup();
            var unit=new Rect(0,0,1,1);
            using(var dc=group.Open()){
                if(frost!=null){
                    dc.PushOpacity(.38);dc.DrawImage(frost,unit);dc.Pop();
                }
                var tint=new LinearGradientBrush(
                    blocked?Color.FromArgb(237,187,54,68):active?Color.FromArgb(230,21,137,112):Color.FromArgb(236,255,255,255),
                    blocked?Color.FromArgb(235,143,35,50):active?Color.FromArgb(235,7,81,76):Color.FromArgb(190,207,229,234),68);
                dc.DrawRectangle(tint,null,unit);
                dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(48,255,255,255),Colors.Transparent,105),null,unit);
            }
            var result=new DrawingBrush(group){Stretch=Stretch.Fill};result.Freeze();return result;
        }
    }
    static Image DropSymbol(DropKind kind,bool active){
        var drawing=new DrawingGroup();
        var mint=Paint(active?"#F5FFFC":"#006D5C");
        var muted=Paint(active?"#82C7BA":"#8399A3");
        var pen=new Pen(mint,2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        using(var dc=drawing.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,26,20));
            if(kind==DropKind.Blocked){
                dc.DrawGeometry(null,pen,Geometry.Parse("M 6,3 L 20,17 M 20,3 L 6,17"));
            }else if(kind==DropKind.Free){
                dc.DrawRoundedRectangle(null,new Pen(muted,1.5),new Rect(1,1,24,18),3,3);
                dc.DrawLine(pen,new(9,10),new(17,10));dc.DrawLine(pen,new(13,6),new(13,14));
            }else if(kind==DropKind.Replace){
                dc.DrawGeometry(null,pen,Geometry.Parse("M 3,6 H 22 L 18,2 M 23,14 H 4 L 8,18"));
            }else{
                bool row=kind is DropKind.Top or DropKind.Bottom or DropKind.InsertRow;
                int count=kind is DropKind.InsertRow or DropKind.InsertColumn?3:2;
                int selected=kind is DropKind.Left or DropKind.Top?0:1;
                double step=(row?22d:28d)/count;
                for(int i=0;i<count;i++){
                    var cell=row?new Rect(0,i*step,26,step-2):new Rect(i*step,0,step-2,20);
                    dc.DrawRoundedRectangle(i==selected?mint:muted,null,cell,1.8,1.8);
                }
            }
        }
        drawing.Freeze();
        return new Image{Source=new DrawingImage(drawing),Width=26,Height=20};
    }
}

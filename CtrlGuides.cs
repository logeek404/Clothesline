using System.Windows;

partial record LocalSplit {
    public DropKind Kind=>Action switch {
        DropAction.Swap=>DropKind.Replace,
        DropAction.Vacancy=>DropKind.Free,
        DropAction.Blocked=>DropKind.Blocked,
        DropAction.Insert=>Columns?DropKind.InsertColumn:DropKind.InsertRow,
        _ when Indices.Length>2&&Indices[1]==0=>Columns?DropKind.InsertColumn:DropKind.InsertRow,
        _ when Columns=>Indices[0]==0?DropKind.Left:DropKind.Right,
        _=>Indices[0]==0?DropKind.Top:DropKind.Bottom
    };
    public Rect Destination=>Action==DropAction.Blocked?Rect.Empty:Slots[Array.IndexOf(Indices,0)];

    // The previous slot of the dragged window is not a stationary target.
    // Resolve candidates through the actual Ctrl planner, including size limits.
    public static List<DropHint> Hints(Rect area,Rect[] frames,Size[] min,double dpi,Rect[] rooms,Point grip){
        IEnumerable<(Rect,DropKind)> Candidates(){
            var others=frames[1..];
            foreach(var r in others)yield return (r,DropKind.Replace);
            foreach(var room in rooms)yield return (room,DropKind.Free);
            foreach(var a in others)foreach(var b in others){
                double top=Math.Max(a.Top,b.Top),bottom=Math.Min(a.Bottom,b.Bottom);
                double left=Math.Max(a.Left,b.Left),right=Math.Min(a.Right,b.Right);
                if(a.Right<=b.Left&&top<bottom)
                    yield return (new Rect(a.Right,top,b.Left-a.Right,bottom-top),DropKind.InsertColumn);
                if(a.Bottom<=b.Top&&left<right)
                    yield return (new Rect(left,a.Bottom,right-left,b.Top-a.Bottom),DropKind.InsertRow);
            }
            foreach(var r in others){
                yield return (r,DropKind.Left);
                yield return (r,DropKind.Right);
                yield return (r,DropKind.Top);
                yield return (r,DropKind.Bottom);
            }
            // The original row can also be pulled out at its own outer edge.
            if(frames.Length==3){
                yield return (frames[0],DropKind.Left);
                yield return (frames[0],DropKind.Right);
            }
        }
        DropKind? Resolve(Point p){
            var moved=frames[0];
            moved.Offset(p-grip);
            return Plan(area,frames,min,p,dpi,moved,rooms)?.Kind;
        }
        return DropLayout.PlaceHints(area,dpi,Candidates(),Resolve,true);
    }
}

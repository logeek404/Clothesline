using System.Windows;

// One branch per desk, bounded by the four available window counts. Ordered
// handles distinguish "close the newcomer" from "remove a different window".
sealed class LayoutHistory {
    sealed record State(nint[] Ids,Rect[] Frames){
        public bool Matches(nint[] ids,Rect[] frames)=>Ids.SequenceEqual(ids)&&Frames.SequenceEqual(frames);
    }
    readonly Dictionary<int,State> levels=[];
    State? pending;
    public bool HasPendingRestore=>pending!=null;

    public void Clear(){
        levels.Clear();
        pending=null;
    }
    public void Forget(nint id){
        foreach(var key in levels.Where(x=>x.Value.Ids.Contains(id)).Select(x=>x.Key).ToArray())
            levels.Remove(key);
    }
    public void Joined(nint[] ids,Rect[] before,Rect[] actual){
        if(before.Length==0){Clear();return;}
        var previous=ids[..^1];
        if(!levels.TryGetValue(previous.Length,out var prior)||!prior.Matches(previous,before))Clear();
        pending=null;
        levels[previous.Length]=new(previous,before.ToArray());
        if(levels.TryGetValue(ids.Length,out var next)&&next.Matches(ids,actual))return;
        foreach(var key in levels.Keys.Where(k=>k>=ids.Length).ToArray())levels.Remove(key);
        levels[ids.Length]=new(ids.ToArray(),actual.ToArray());
    }
    public void Replaced(nint[] ids,Rect[] frames,int index,nint replacement,Rect actual){
        // Replacing only the temporary fourth slot keeps the same original
        // triple. Replacing an original member invalidates that snapshot.
        if(ids.Length!=4||index!=3||!levels.TryGetValue(4,out var prior)||
            !prior.Matches(ids,frames)||!levels.ContainsKey(3)){
            Clear();return;
        }
        levels[4]=new([..ids[..3],replacement],[..frames[..3],actual]);
        pending=null;
    }
    public void Leaving(nint[] ids,Rect[] frames,nint leaving){
        // Two minimize notifications can precede the first queued reflow.
        var expected=pending??levels.GetValueOrDefault(ids.Length);
        if(ids.Length<2||ids[^1]!=leaving||expected==null||!expected.Matches(ids,frames)||
            !levels.ContainsKey(ids.Length-1)){
            Clear();
            return;
        }
        // Keep the pre-join level intact. The surviving rectangles are only
        // a guard against intervening edits while the restore is queued.
        pending=new(ids[..^1],frames[..^1]);
    }
    public Rect[]? Restore(nint[] ids,Rect[] current,Rect bounds,Size[] min,bool adding){
        var baseline=adding?levels.GetValueOrDefault(current.Length):pending;
        if(baseline==null||!baseline.Matches(adding?ids[..^1]:ids,current)||
            !levels.TryGetValue(ids.Length,out var target)||!target.Ids.SequenceEqual(ids)||
            !Tiling.Valid(bounds,target.Frames,min))return null;
        return target.Frames.ToArray();
    }
    public void Refilled(nint[] ids,Rect[] actual){
        if(pending==null||!levels.TryGetValue(ids.Length,out var target)||!target.Matches(ids,actual))Clear();
        pending=null;
    }
}

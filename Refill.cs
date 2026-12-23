using System.Windows;

partial class Line {
    readonly LayoutHistory[] histories=[new(),new(),new(),new()];
    LayoutHistory History=>histories[current];
    // Preserve the missing column as well as the survivors, even for close
    // events where the departing HWND has already been destroyed.
    readonly Dictionary<int,Rect[]> columnOrigins=[];
    sealed record Vacancy(Dictionary<nint,Rect> Remaining,Rect Empty);
    readonly Dictionary<int,Vacancy> vacancies=[];
    Rect[]? VacantSlot(nint[] ids,Rect[] before,Size[] minimum,Rect bounds){
        if(ids.Length!=4||!vacancies.TryGetValue(current,out var slot)||
            ids[..^1].Where((id,i)=>slot.Remaining.GetValueOrDefault(id)!=before[i]).Any())return null;
        Rect[] plan=[..before,slot.Empty];
        return Tiling.Valid(bounds,plan,minimum)?plan:null;
    }
    void LeavingDesk(int index,nint leaving,Gesture? dragStart=null){
        var ids=spaces[index].ToArray();
        Rect ReadFrame(nint id){
            // A title-bar drag to the rope has already moved the HWND. Use
            // the pre-drag coordinates, not its temporary position on the rope.
            if(dragStart!=null&&Array.IndexOf(dragStart.Ids,id) is int i&&i>=0)return dragStart.Initial[i];
            if(index==current&&Win.IsWindowAlive(id)&&!Win.IsIconic(id)&&!Win.IsZoomed(id))
                return BeforeFill(id,Win.Frame(id));
            var frame=positions.GetValueOrDefault(id);
            if(restoreFrames.TryGetValue(id,out var zoom)&&WorkBounds.Matches(frame,zoom.full))frame=zoom.original;
            if(columnRestores.TryGetValue(id,out var column)&&WorkBounds.Matches(frame,column.filled))frame=column.original;
            return frame;
        }
        var frames=ids.Select(ReadFrame).ToArray();
        bool hasGap=vacancies.Remove(index,out var gap)&&ids.Length==3&&
            ids.Select((id,i)=>gap.Remaining.GetValueOrDefault(id)==frames[i]).All(match=>match);
        if(ids.Length==4){
            var remaining=ids.Select((id,i)=>(id,i)).Where(p=>p.id!=leaving).ToDictionary(p=>p.id,p=>frames[p.i]);
            vacancies[index]=new(remaining,frames[Array.IndexOf(ids,leaving)]);
        }
        if((!hasGap&&!pendingRefill.Contains(index))||!columnOrigins.TryGetValue(index,out var prior)||
            !frames.All(prior.Contains)){
            if(ColumnLayout.IsStrip(frames))columnOrigins[index]=frames;
            else columnOrigins.Remove(index);
        }
        histories[index].Leaving(ids,frames,leaving);
    }
    // Keep both the layout before minimization and the last automatic result.
    // A subsequent manual edit supersedes the saved group.
    sealed record Refill(Dictionary<nint,Rect> Original,Dictionary<nint,Rect> Current);
    readonly Dictionary<int,Refill> refillHistory=[];
    readonly HashSet<int> pendingRefill=[];
    int refillTicket;
    void RememberLayout(nint leaving){
        if(Active.Count<=1){refillHistory.Remove(current);return;}
        var frames=Active.ToDictionary(h=>h,h=>positions.GetValueOrDefault(h));
        foreach(var h in Active)
            if(!Win.IsIconic(h)&&!Win.IsZoomed(h)&&h!=leaving)
                frames[h]=BeforeFill(h,Win.Frame(h));
        if(restoreFrames.TryGetValue(leaving,out var max))frames[leaving]=max.original;
        var original=frames;
        if(refillHistory.TryGetValue(current,out var saved)&&frames.Count==saved.Current.Count&&
            frames.All(p=>saved.Current.GetValueOrDefault(p.Key)==p.Value))original=saved.Original;
        refillHistory[current]=new(original,frames.Where(p=>p.Key!=leaving).ToDictionary());
    }
    Rect[]? ReturnLayout(nint[] ids,Rect[] before,Size[] min){
        if(!refillHistory.TryGetValue(current,out var saved))return null;
        if(!ids.All(saved.Original.ContainsKey)||saved.Current.Count!=ids.Length-1||
            ids[..^1].Where((h,i)=>saved.Current.GetValueOrDefault(h)!=before[i]).Any()){
            refillHistory.Remove(current);return null;
        }
        var old=ids.Select(h=>saved.Original[h]).ToArray();
        if(ids.Length==saved.Original.Count)
            return Tiling.Valid(BoundsForGesture,old,min)?old:null;
        var full=saved.Original.Values.ToArray();
        return ColumnLayout.CloseGaps(BoundsForGesture,full,old,min,dpi)??Tile(min,old);
    }
    void RecordRefill(nint[] ids,Rect[] actual){
        if(!refillHistory.TryGetValue(current,out var saved))return;
        if(ids.Length>=saved.Original.Count){refillHistory.Remove(current);return;}
        saved.Current.Clear();
        for(int i=0;i<ids.Length;i++)saved.Current.Add(ids[i],actual[i]);
    }
    async void QueueRefill(){
        int ticket=++refillTicket,index=current;
        if(Active.Count==0){pendingRefill.Remove(index);refillHistory.Remove(index);columnOrigins.Remove(index);return;}
        // Removing a different window, or editing the four-window layout,
        // still leaves the three current slots alone.
        if(Active.Count==3&&!History.HasPendingRestore){pendingRefill.Remove(index);return;}
        pendingRefill.Add(index);
        // Coalesce a burst of minimize/close events and ignore desk switches.
        await Task.Delay(65);
        while(!closing&&ticket==refillTicket&&index==current&&pendingRefill.Contains(index)){
            if(LayoutBusy||transitioning||Active.Any(pushing.Contains)){await Task.Delay(45);continue;}
            if(Active.Any(h=>!Win.IsWindowAlive(h)||Win.IsIconic(h)))return;
            pendingRefill.Remove(index);
            await Repack(true);
            return;
        }
    }
    Rect[]? Tile(Size[] min,Rect[]? prior=null){
        var bounds=BoundsForGesture;
        var inner=Rect.Intersect(area,bounds);
        if(!inner.IsEmpty&&inner.Width>2&&inner.Height>2){
            inner=new Rect(new Point(Math.Ceiling(inner.Left),Math.Ceiling(inner.Top)),
                new Point(Math.Floor(inner.Right),Math.Floor(inner.Bottom)));
            var slots=Tiling.Pack(inner,min,dpi,prior);
            if(slots!=null)return slots;
        }
        return Tiling.Pack(bounds,min,dpi,prior);
    }
    async Task Repack(bool automatic){
        var ids=Active.Where(h=>Win.IsWindowAlive(h)&&!Win.IsIconic(h)&&OnPrimary(Win.Frame(h))).ToArray();
        if(ids.Length==0||ids.Any(Win.IsZoomed))return;
        ResetMotion();
        primaryWork=Win.PrimaryWork(primaryWork);
        var original=ids.Select(Win.Frame).ToArray();
        var prior=ids.Select((h,i)=>BeforeFill(h,original[i])).ToArray();
        foreach(var id in ids){restoreFrames.Remove(id);columnRestores.Remove(id);}
        await ApplyLayout(ids,original,prior,automatic?prior:null);
    }
}

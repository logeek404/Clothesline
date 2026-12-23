using System.Windows;

partial class Line {
    async Task CheckLanes(nint[] ids){
        Rect[] Read()=>Active.Select(Win.Frame).ToArray();
        async Task Reset(params Rect[] frames){
            ResetMotion();
            Active.Clear();Active.AddRange(ids[..frames.Length]);
            for(int i=0;i<ids.Length;i++){
                if(i>=frames.Length)Win.ShowWindowAsync(ids[i],7);
                else if(Win.IsIconic(ids[i]))Win.Restore(ids[i]);
            }
            Draw();await Task.Delay(250);
            for(int i=0;i<frames.Length;i++)Win.Place(ids[i],frames[i]);
            await Task.Delay(320);
            Log("start "+string.Join(" | ",Read()));
            Check(Read().SequenceEqual(frames),"reset exact frames");
        }
        async Task<Rect[]> Drag(int driver,Point end,DropAction action,string label){
            var before=Read();
            var id=ids[driver];
            var start=new Point(before[driver].Left+154,before[driver].Top+16);
            Log("CASE "+label+" to "+end);
            if(!testHandles.Contains(id)||Win.ControlDown||Win.PrimaryDown||Win.GetAsyncKeyState(27)<0)
                throw new Exception("input busy");
            Move(start);await Task.Delay(110);
            if((Win.Cursor-start).Length>3||Win.RootAt(start)!=id||Win.ResizeHit(id,start)!=2)
                throw new Exception("test title not available");
            bool stable=true;
            LocalSplit? plan=null;
            nint[] ordered=[];
            keybd_event(0xA2,0x1D,0,0);
            try{
                mouse_event(2,0,0,0,0);await Task.Delay(50);
                for(int i=1;i<=18;i++){
                    if(Win.GetAsyncKeyState(27)<0)throw new Exception("interrupted");
                    var point=start+(end-start)*(i/18d);
                    Move(point);await Task.Delay(18);
                    if((Win.Cursor-point).Length>8)throw new Exception("input changed");
                    stable&=before.Where((r,j)=>j!=driver&&r!=Win.Frame(ids[j])).Count()==0;
                }
                await Task.Delay(100);
                plan=splitPreview;ordered=gesture?.Ids??[];
                Log("plan "+plan?.Action+" "+(plan==null?"":string.Join(" | ",plan.Slots)));
                Check(plan?.Action==action&&ShowsDestination(plan),"preview "+action);
                if(action==DropAction.Insert)Check(plan?.Kind is DropKind.InsertColumn or DropKind.InsertRow,"directional insertion mark");
                Check(stable,"other windows fixed while dragging");
            }finally{
                mouse_event(4,0,0,0,0);await Task.Delay(70);keybd_event(0xA2,0x1D,2,0);
            }
            await Task.Delay(460);
            var after=Read();
            Log("result "+string.Join(" | ",after));
            Check(moving==0&&splitPreview==null&&GuidesCleared(),"release and cleanup");
            Check(Admission.Clear(after,1)&&after.All(r=>BoundsForGesture.Contains(r))&&after.Length==before.Length,"no overlap or clipping");
            if(action==DropAction.Blocked)Check(after.SequenceEqual(before),"blocked returns to start");
            else Check(plan!=null&&plan.Indices.Select(i=>Win.Frame(ordered[i])).SequenceEqual(plan.Slots),"matches preview");
            return after;
        }
        bool Strip(Rect[] r,params int[] order)=>r.All(x=>x.Top==r[0].Top&&x.Bottom==r[0].Bottom)
            &&order.Zip(order.Skip(1)).All(pair=>r[pair.First].Right<r[pair.Second].Left);
        Point Between(Rect x,Rect y)=>new(Math.Round((x.Right+y.Left)/2),x.Top+120);
        Rect[] shot=[new(980,643,939,508),new(13,117,934,1034),new(1094,117,720,507)];
        await Reset(shot);
        var r=await Drag(0,new(1020,380),DropAction.Insert,"screenshot");
        Check(Strip(r,1,0,2)&&r[0].Height==1034&&(!strictLanes||r[2].Width>=720),"three columns, lower right in middle");
        r=await Drag(0,new(r[2].Left+200,r[2].Bottom-32),DropAction.Split,"return to right stack");
        Check(r[2].Bottom<r[0].Top&&r[0].Left==r[2].Left&&r[1].Height==1034,"reverse stack");
        r=await Drag(0,Between(r[1],r[2]),DropAction.Insert,"repeat without reset");
        Check(Strip(r,1,0,2),"three columns again");
        await Reset(shot);
        r=await Drag(0,new(963,820),DropAction.Insert,"below old separator");
        Check(Strip(r,1,0,2),"lower seam");
        Rect[] grid=[new(18,117,932,499),new(969,117,933,499),new(18,635,932,499),new(969,635,933,499)];
        await Reset(grid);
        r=await Drag(3,new(960,324),DropAction.Insert,"grid to three columns");
        Check(r[0]==grid[0]&&r[2]==grid[2]&&r[3].Right<r[1].Left&&r[3].Height==1017,"opposite stack unchanged");
        r=await Drag(2,Between(r[0],r[3]),strictLanes?DropAction.Blocked:DropAction.Insert,"three columns to four");
        if(!strictLanes){
            Check(Strip(r,0,2,3,1),"four columns in chosen order");
            r=await Drag(2,new(r[0].Left+170,r[0].Bottom-30),DropAction.Split,"four to three");
            Check(r[0].Bottom<r[2].Top&&r[0].Left==r[2].Left,"left stack");
            r=await Drag(3,new(r[1].Left+175,r[1].Bottom-30),DropAction.Split,"three back to grid");
            Check(r[0].Bottom<r[2].Top&&r[1].Bottom<r[3].Top&&r[1].Left==r[3].Left,"two stacks");
        }
        Log("COMPLETE failures="+failures);
    }
}

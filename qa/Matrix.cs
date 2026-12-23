using System.Windows;

partial class Line {
    async Task CheckMatrix(nint[] ids){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(950);
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        string Name(nint h)=>((char)('A'+Array.IndexOf(ids,h))).ToString();
        string Names(IEnumerable<nint> x)=>string.Concat(x.Select(Name));
        Dictionary<nint,Rect> Read()=>Active.ToDictionary(h=>h,Win.Frame);
        string Frames(Dictionary<nint,Rect> x)=>string.Join(" | ",x.Select(p=>$"{Name(p.Key)}={p.Value}"));
        bool Holds(Dictionary<nint,Rect> x)=>x.All(p=>Active.Contains(p.Key)&&Win.Frame(p.Key)==p.Value);
        void Filled(string step){
            var r=Active.Select(Win.Frame).ToArray();
            double used=r.Sum(f=>f.Width*f.Height)/(area.Width*area.Height);
            Check(used>.93,step+" coverage "+used.ToString("P1"));
            if(r.Length==2)Check(r.All(f=>f.Top==area.Top&&f.Bottom==area.Bottom),step+" two full columns");
            if(step is "2-3" or "2-3-new-after-close")Check(ColumnLayout.IsStrip(r)&&r.All(f=>f.Top==area.Top&&f.Bottom==area.Bottom)&&
                r[^1].Left>r[..^1].Max(f=>f.Right),step+" append third column on right");
            else if(r.Length==3)Check(r.Count(f=>f.Top==area.Top&&f.Bottom==area.Bottom)==1,step+" one spanning column");
            if(r.Length==4)Check(r.Select(f=>f.Left).Distinct().Count()==2&&r.Select(f=>f.Top).Distinct().Count()==2,step+" aligned grid");
        }
        Log("WORK "+BoundsForGesture);
        Check(ids.All(Win.IsIconic)&&Active.Count==0,"isolation");
        async Task Result(string step,nint[] expected,bool wait=false,nint[]? inactive=null){
            await Task.Delay(380);
            for(int i=0;i<30&&(joining.Count>0||transitioning||restoringWindows.Count>0);i++)await Task.Delay(22);
            var early=Read();
            if(wait)await Task.Delay(1650);
            var state=Read();
            Log($"STEP {step} :: {Frames(state)}");
            Check(Active.Count==expected.Length&&expected.All(Active.Contains)&&
                ids.Where(Win.IsWindowAlive).All(h=>expected.Contains(h)?!Win.IsIconic(h)&&!cards.Contains(h):
                    Win.IsIconic(h)&&(inactive?.Contains(h)==true?spaces[0].Contains(h)&&!cards.Contains(h):cards.Contains(h)))
                &&!LayoutBusy&&!transitioning,step+" membership");
            Check(state.Values.All(r=>r.Width>0&&r.Height>0&&WorkBounds.Inside(BoundsForGesture,r)),step+" bounds");
            Check(Admission.Clear(state.Values.ToArray(),0),step+" no overlap");
            Check(state.All(p=>positions.ContainsKey(p.Key)&&Motion.Distance(p.Value,positions[p.Key])<=2),step+" saved positions");
            if(wait)Check(Holds(early)&&state.Count==early.Count,step+" stable through refresh");
        }
        async Task Pack(string step,bool wait=false){
            var order=Active.ToArray();
            if(rackCheck){
                // Make the layout observably different before the double-click.
                // A single click reveals positions, so disturb that cache too.
                var first=order[0];var changed=Win.Frame(first);
                changed.Width-=96;
                Win.Place(first,changed);await Task.Delay(220);
                positions[first]=Win.Frame(first);
                Check(positions[first]==changed,step+" offset before click");
                Topmost=false;Topmost=true;
                await Task.Delay(180);
                var start=rack!.PointToScreen(new Point(76,14));
                var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
                var initial=Win.Cursor;
                try{
                    if(Win.PrimaryDown||Win.ControlDown||Win.GetAsyncKeyState(27)<0)throw new Exception("input busy");
                    Move(start);await Task.Delay(110);
                    for(int click=0;click<2;click++){
                        if(Win.PrimaryDown||(Win.Cursor-start).Length>3||Win.RootAt(Win.Cursor)!=handle)
                            throw new Exception("test hanger obscured or interrupted");
                        mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);
                        await Task.Delay(80);
                    }
                }finally{if((Win.Cursor-start).Length<=3&&!Win.PrimaryDown)Move(initial);}
                Check(Win.Frame(first)!=changed,step+" double click moved window");
                Log($"double click {start} {step}");
            }else ArrangeGroup();
            await Result(step,order,wait);
            Filled(step);
            var r=order.Select(Win.Frame).ToArray();
            bool Stacked(int i,int j)=>r[i].Bottom<=r[j].Top&&Math.Abs(r[i].Left-r[j].Left)<=1;
            bool Side(int i,int j)=>r[i].Right<=r[j].Left&&Math.Abs(r[i].Top-r[j].Top)<=1;
            Check(r.Length switch{
                2=>Side(0,1)&&Math.Abs(r[0].Width-r[1].Width)<=1,
                3=>Side(0,1)&&Stacked(1,2)&&Math.Abs(r[0].Bottom-r[2].Bottom)<=1,
                4=>Side(0,1)&&Stacked(0,2)&&Stacked(1,3)&&Side(2,3),
                _=>false},step+" topology");
        }
        async Task Cycle(){
            var order=VisibleOrder();var before=Read();
            string count=order.Length.ToString();
            Rotate(1);await Result("rotate-"+count,order);
            Check(order.Select((id,i)=>Win.Frame(id)==before[order[(i+order.Length-1)%order.Length]]).All(ok=>ok),count+" rotation");
            Rotate(-1);await Result("inverse-"+count,order);
            Check(Holds(before),count+" inverse");
        }
        async Task Remove(nint[] removed,string step,bool wait=false){
            var keep=Read();
            foreach(var h in removed){keep.Remove(h);Win.ShowWindowAsync(h,7);}
            await Result(step,keep.Keys.ToArray(),wait);
            if(keep.Count==3)Check(Holds(keep),step+" three original rectangles retained");
            else Filled(step);
        }
        async Task Join(nint h,string step,bool wait=false){
            var expected=Active.Append(h).ToArray();
            AddCard(h);await Result(step,expected,wait);
        }
        await Join(a,"start");
        await Join(b,"1-2");
        await Pack("arrange-2",true);
        if(!limitedCheck&&!rackCheck)await Cycle();
        await Join(c,"2-3",true);
        Filled("2-3");
        await Pack("arrange-3",true);
        if(!limitedCheck&&!rackCheck)await Cycle();
        await Join(d,"3-4",true);
        Filled("3-4");
        await Pack("arrange-4",true);
        if(limitedCheck)Check(Win.Frame(b).Height>=Math.Floor(primaryWork.Height*.58)-8,"large minimum retained");
        if(rackCheck){
            Log("minimum B "+Win.Minimum(b,Win.Frame(b),dpi));
            Log("COMPLETE failures="+failures);return;
        }
        if(!limitedCheck)await Cycle();
        var grid=Read();
        foreach(var h in new[]{d,c,b,a}){
            await Remove([h],"4-3-minus"+Name(h),h==d);
            await Join(h,"3-4-return"+Name(h));
            Check(Holds(grid),"restore "+Name(h)+" exact slot");
        }
        foreach(var pair in new nint[][]{[a,b],[c,d],[a,c],[b,d],[a,d],[b,c]}){
            await Remove(pair,"4-2-minus"+Names(pair),pair[0]==a&&pair[1]==d);
            await Join(pair[1],"2-3-return"+Names(pair));
            Filled("partial-return-"+Names(pair));
            await Join(pair[0],"3-4-return"+Names(pair));
            Check(Holds(grid),"restore "+Names(pair)+" exact slots");
        }
        await Remove([b],"4-3-before-arrange");
        await Pack("repack-3");
        await Remove([c],"3-2");
        await Pack("repack-2");
        await Join(c,"2-3-after-repack");
        await Join(b,"3-4-after-repack");
        await Pack("repack-4");
        await Remove([a,d],"4-2-before-arrange");
        await Pack("repack-after-4-2",true);
        await Join(a,"add-again-A");
        await Join(d,"add-again-D");
        await Pack("before-switch");
        var stored=Read();
        Switch(1);await Result("switch-away",[],true,[a,b,c,d]);
        Switch(0);await Result("switch-back",[a,b,c,d]);
        Check(Holds(stored),"switch roundtrip");
        var survive=Read();
        foreach(var h in new[]{a,d}){
            survive.Remove(h);
            PostMessageW(h,16,0,0);
            await Task.Delay(280);
            await Result("close-"+Name(h),survive.Keys.ToArray());
            Check(!Win.IsWindowAlive(h)&&!cards.Contains(h),"closed "+Name(h));
            if(survive.Count==3)Check(Holds(survive),"closed window leaves empty slot");
            else Filled("closed "+Name(h));
        }
        await Join(e,"2-3-new-after-close",true);
        Filled("2-3-new-after-close");
        Hang(e);await Result("hang-to-rope",[b,c]);Filled("hang-to-rope");
        await Remove([b],"2-1");
        await Join(b,"1-2-return");Filled("1-2-return");
        Log("COMPLETE failures="+failures);
    }
}

using System.Windows;

partial record LocalSplit {
    public Rect? Seam {get;init;}
    // A full column beside two stacked windows. Dropping at the outer
    // edge of either row promotes the driver to a full-height column.
    static LocalSplit? OuterColumn(Rect area,Rect[] frames,Size[] min,Point p,double dpi){
        for(int single=0;single<3;single++){
            int top=(single+1)%3,bottom=(single+2)%3;
            if(frames[top].Top>frames[bottom].Top)(top,bottom)=(bottom,top);
            var a=frames[top];var b=frames[bottom];var side=frames[single];
            if(a.Bottom>b.Top||side.Bottom<=b.Top||side.Top>=a.Bottom||
                Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left)<.55*Math.Min(a.Width,b.Width))continue;
            var stack=Rect.Union(a,b);
            bool left=stack.Right<=side.Left;
            if(!left&&stack.Left<side.Right)continue;
            var row=p.Y>=a.Top&&p.Y<=a.Bottom?a:p.Y>=b.Top&&p.Y<=b.Bottom?b:Rect.Empty;
            if(row.IsEmpty)return null;
            double inset=left?p.X-row.Left:row.Right-p.X;
            if(inset>Math.Min(120*dpi,row.Width*.20)||inset < -120*dpi)return null;

            int peer=top==0?bottom:top;
            int[] order=single==0?(left?[0,top,bottom]:[top,bottom,0])
                :(left?[0,peer,single]:[single,peer,0]);
            var region=Rect.Intersect(area,Rect.Union(stack,side));
            if(single!=0&&!region.IsEmpty){
                // Keep the single column's width when possible. Otherwise
                // take only the missing width plus a normal divider.
                double gap=Math.Round(Layout.Gap(region,dpi));
                double required=min[0].Width+min[peer].Width;
                double oldGap=left?side.Left-stack.Right:stack.Left-side.Right;
                double width=stack.Width>=required+1?stack.Width:required+gap;
                double keep=Math.Min(side.Width,region.Width-width-Math.Clamp(oldGap,1,gap));
                if(keep>=min[single].Width){
                    var pair=new Rect(left?region.Left:region.Right-width,region.Top,width,region.Height);
                    var split=Divide(pair,min,left?[0,peer]:[peer,0],true,dpi);
                    var fixedSlot=new Rect(left?region.Right-keep:region.Left,region.Top,keep,region.Height);
                    if(split!=null&&fixedSlot.Height>=min[single].Height){
                        Rect[] slots=left?[..split.Slots,fixedSlot]:[fixedSlot,..split.Slots];
                        if(Admission.Clear(slots,1))return new(order,slots,true);
                    }
                }
            }
            return Divide(region,min,order,true,dpi)??Divide(area,min,order,true,dpi)
                ??new LocalSplit([0],[frames[0]],true,DropAction.Blocked);
        }
        return null;
    }
    // Pull one member of a stack into a lane of its own. A separator belongs
    // to the whole pair of columns (or rows), including the vacated part.
    static LocalSplit? PullOut(Rect area,Rect[] frames,Size[] mins,Point p,double dpi,bool columns){
        if(frames.Length<3)return null;
        double Start(Rect r)=>columns?r.Left:r.Top;
        double End(Rect r)=>columns?r.Right:r.Bottom;
        double Low(Rect r)=>columns?r.Top:r.Left;
        double High(Rect r)=>columns?r.Bottom:r.Right;
        double u=columns?p.X:p.Y,v=columns?p.Y:p.X;
        var lanes=new List<List<int>>();
        var region=Rect.Empty;
        foreach(int id in Enumerable.Range(0,frames.Length).OrderBy(i=>Start(frames[i]))){
            var r=frames[id];
            region.Union(r);
            if(lanes.Count==0||lanes[^1].All(i=>End(frames[i])<=Start(r))){
                lanes.Add([id]);continue;
            }
            // Reject crossing strips, e.g. one full-height window across
            // two rows. They can still be handled in the other orientation.
            foreach(var i in lanes[^1]){
                var other=frames[i];
                double overlap=Math.Min(End(other),End(r))-Start(r);
                if(overlap<.55*Math.Min(End(r)-Start(r),End(other)-Start(other))||
                    Math.Min(High(other),High(r))>Math.Max(Low(other),Low(r)))return null;
            }
            lanes[^1].Add(id);
        }
        var home=lanes.Find(l=>l.Contains(0))!;
        if(lanes.Count<2||home.Count==1)return null;
        region.Intersect(area);
        if(region.IsEmpty||v<Low(region)||v>High(region))return null;
        // Edges can be staggered. Use the stationary neighbour at the
        // pointer's height, falling back to the nearest one in that column.
        Rect Facing(List<int> lane)=>lane.Where(i=>i!=0).Select(i=>frames[i])
            .MinBy(r=>Math.Max(0,Math.Max(Low(r)-v,v-High(r))));
        int cut=-1;
        double mark=0;
        for(int k=1;k<lanes.Count;k++){
            double a=End(Facing(lanes[k-1])),b=Start(Facing(lanes[k]));
            double pad=Math.Max(0,6*dpi-(b-a)/2);
            if(u<a-pad||u>b+pad)continue;
            // A large empty slot that can take the dragged window remains
            // a vacancy. Only use the narrow, shared divider there.
            double gap=b-a;
            // A third item in the source row can be a bystander. When
            // the two facing slots line up, split just their shared span.
            if(home.Count>=3&&gap<=115*dpi){
                var first=Facing(lanes[k-1]);var second=Facing(lanes[k]);
                if(v>=Math.Max(Low(first),Low(second))&&v<=Math.Min(High(first),High(second))&&
                    Math.Abs(Low(first)-Low(second))<=12*dpi&&Math.Abs(High(first)-High(second))<=12*dpi)
                    return null;
            }
            if(gap>Math.Max(180*dpi,(End(region)-Start(region))*.18)&&
                gap>=(columns?mins[0].Width:mins[0].Height))continue;
            cut=k;mark=Math.Round((a+b)/2);break;
        }
        if(cut<0)return null;
        foreach(var lane in lanes)lane.Remove(0);
        lanes.Insert(cut,[0]);
        var sizes=lanes.Select(l=>new Size(l.Max(i=>mins[i].Width),l.Max(i=>mins[i].Height))).ToArray();
        int[] order=Enumerable.Range(0,lanes.Count).ToArray();
        var guide=columns?new Rect(mark-2*dpi,region.Top,4*dpi,region.Height)
                         :new Rect(region.Left,mark-2*dpi,region.Width,4*dpi);
        LocalSplit Blocked()=>new LocalSplit([0],[frames[0]],columns,DropAction.Blocked){Seam=guide};
        // For a 2x2 grid, keep the opposite stack exactly where it is if
        // the two new neighbours can fit inside the original stack.
        if(lanes.Count==3&&home.Count==1&&lanes.Any(l=>l.Count==2)){
            var pair=Rect.Intersect(area,Rect.Union(frames[0],frames[home[0]]));
            int[] localOrder=lanes.IndexOf(home)<cut?[home[0],0]:[0,home[0]];
            var local=Divide(pair,mins,localOrder,columns,dpi);
            if(local!=null&&Safe(area,frames,localOrder,local.Slots))
                return local with {Action=DropAction.Insert,Seam=guide};
        }
        var strip=Divide(region,sizes,order,columns,dpi)??Divide(area,sizes,order,columns,dpi);
        if(strip==null)return Blocked();
        List<int> indices=[];
        List<Rect> slots=[];
        for(int k=0;k<lanes.Count;k++){
            var box=strip.Slots[k];
            var lane=lanes[k].OrderBy(i=>Low(frames[i])).ToArray();
            if(lane.Length==1){indices.Add(lane[0]);slots.Add(box);continue;}
            var stack=Divide(box,mins,lane,!columns,dpi);
            if(stack==null)return Blocked();
            indices.AddRange(lane);slots.AddRange(stack.Slots);
        }
        return new LocalSplit(indices.ToArray(),slots.ToArray(),columns,DropAction.Insert){Seam=guide};
    }
    static bool Fits(Rect r,Size min)=>r.Width>=min.Width&&r.Height>=min.Height;
    static bool Safe(Rect area,Rect[] original,int[] ids,Rect[] slots){
        if(!Admission.Clear(slots,1))return false;
        foreach(var slot in slots){
            if(!area.Contains(slot))return false;
            for(int k=1;k<original.Length;k++)
                if(!ids.Contains(k)&&!Vacancies.Separated(slot,original[k],1))return false;
        }
        return true;
    }
    static LocalSplit? Exchange(Rect area,Rect[] frames,Size[] mins,int hit,double dpi){
        int[] ids=[0,hit];
        Rect[] slots=[frames[hit],frames[0]];
        if(Fits(slots[0],mins[0])&&Fits(slots[1],mins[hit])&&Safe(area,frames,ids,slots))
            return new(ids,slots,false,DropAction.Swap);
        // A window may not fit the narrower destination. Transfer only the
        // missing width or height from its partner, preserving all other slots.
        bool vertical=slots[0].Bottom<=slots[1].Top||slots[1].Bottom<=slots[0].Top;
        if(vertical?slots[0].Top>slots[1].Top:slots[0].Left>slots[1].Left){
            Array.Reverse(ids);Array.Reverse(slots);
        }
        var pair=Reorder(area,frames,mins,ids,slots,vertical,DropAction.Swap,dpi);
        if(pair!=null)return pair;
        var fitted=SlotFit.Exchange(area,frames,mins,hit,dpi);
        if(fitted==null)return null;
        var touched=Enumerable.Range(0,frames.Length).Where(i=>i==0||i==hit||fitted[i]!=frames[i]).ToArray();
        return new(touched,touched.Select(i=>fitted[i]).ToArray(),false,DropAction.Swap){Partner=hit};
    }

    static LocalSplit? Reorder(Rect area,Rect[] frames,Size[] mins,int[] ids,Rect[] slots,bool vertical,DropAction action,double dpi){
        double Start(Rect r)=>vertical?r.Top:r.Left;
        double End(Rect r)=>vertical?r.Bottom:r.Right;
        double Length(Rect r)=>End(r)-Start(r);
        var sizes=slots.Select(Length).ToArray();
        var min=ids.Select(i=>vertical?mins[i].Height:mins[i].Width).ToArray();
        if(min.Sum()>sizes.Sum())return null;
        for(int i=0;i<ids.Length;i++){
            double shortage=min[i]-sizes[i];
            if(shortage<=0)continue;
            foreach(int j in Enumerable.Range(0,ids.Length).OrderBy(j=>Math.Abs(j-i))){
                double take=Math.Min(shortage,Math.Max(0,sizes[j]-min[j]));
                sizes[i]+=take;sizes[j]-=take;shortage-=take;
                if(shortage<=0)break;
            }
        }
        double cursor=Start(slots[0]);
        Rect[] output=new Rect[ids.Length];
        for(int i=0;i<ids.Length;i++){
            Rect slot=slots[i];
            if(i>0){
                double gap=Start(slot)-End(slots[i-1]);
                if(gap<0||gap>120*dpi)return null;
                cursor+=gap;
            }
            var r=vertical?new Rect(slot.Left,cursor,slot.Width,sizes[i]):new Rect(cursor,slot.Top,sizes[i],slot.Height);
            if(!Fits(r,mins[ids[i]]))return null;
            output[i]=r;cursor+=sizes[i];
        }
        return Safe(area,frames,ids,output)?new(ids,output,!vertical,action):null;
    }

    static LocalSplit? InsertAtGap(Rect area,Rect[] frames,Size[] mins,Point p,double dpi,out bool atGap){
        atGap=false;
        if(frames.Length<3)return null;
        // Only two stationary windows can delimit an insertion. The dragged
        // window can be far from both, and the admission order is irrelevant.
        for(int axis=0;axis<2;axis++){
            bool vertical=axis==1;
            double Start(Rect r)=>vertical?r.Top:r.Left;
            double End(Rect r)=>vertical?r.Bottom:r.Right;
            double Low(Rect r)=>vertical?r.Left:r.Top;
            double High(Rect r)=>vertical?r.Right:r.Bottom;
            double u=vertical?p.Y:p.X,v=vertical?p.X:p.Y;
            for(int i=1;i<frames.Length;i++)
            for(int j=1;j<frames.Length;j++){
                if(i==j)continue;
                var left=frames[i];var right=frames[j];
                double gap=Start(right)-End(left);
                if(gap<0||gap>115*dpi)continue;
                double lo=Math.Max(Low(left),Low(right)),hi=Math.Min(High(left),High(right));
                double margin=Math.Max(0,6*dpi-gap/2);
                if(v<lo||v>hi||hi<=lo||u<End(left)-margin||u>Start(right)+margin)continue;
                atGap=true;
                double mark=Math.Round((End(left)+Start(right))/2);
                double thickness=Math.Round(4*dpi);
                double length=Math.Min(hi-lo,160*dpi);
                double along=Math.Clamp(v-length/2,lo,Math.Max(lo,hi-length));
                var guide=vertical?new Rect(along,mark-thickness/2,length,thickness)
                    :new Rect(mark-thickness/2,along,thickness,length);
                // If the source belongs to this row, close its hole by shifting
                // only the intervening windows. Keep the physical slots intact.
                bool InLane(int k){
                    var f=frames[k];
                    return Math.Min(hi,High(f))-Math.Max(lo,Low(f))>=.65*Math.Min(hi-lo,High(f)-Low(f));
                }
                if(InLane(0)){
                    var lane=Enumerable.Range(0,frames.Length).Where(InLane).OrderBy(k=>Start(frames[k])).ToList();
                    int origin=lane.IndexOf(0);
                    int dest=lane.IndexOf(j)-(origin<lane.IndexOf(j)?1:0);
                    if(origin!=dest&&lane.IndexOf(i)+1==lane.IndexOf(j)){
                        int first=Math.Min(origin,dest),count=Math.Abs(origin-dest)+1;
                        var slots=lane.Skip(first).Take(count).Select(k=>frames[k]).ToArray();
                        lane.RemoveAt(origin);lane.Insert(dest,0);
                        var ids=lane.Skip(first).Take(count).ToArray();
                        if(frames.Length==3){
                            var row=Rect.Union(frames[0],Rect.Union(left,right));
                            var equal=Divide(row,mins,lane.ToArray(),!vertical,dpi);
                            if(equal!=null&&Safe(area,frames,equal.Indices,equal.Slots))
                                return equal with {Action=DropAction.Insert,Seam=guide};
                        }
                        var moved=Reorder(area,frames,mins,ids,slots,vertical,DropAction.Insert,dpi);
                        if(moved!=null)return moved with {Seam=guide};
                    }
                }
                // The source came from another row. Restrict the adjustment to
                // the windows either side of the seam, retaining their outer edges.
                var frameSet=new[]{left,right,frames[0]};
                var limits=new[]{mins[i],mins[j],mins[0]};
                var seam=vertical?new Point((lo+hi)/2,(End(left)+Start(right))/2)
                                 :new Point((End(left)+Start(right))/2,(lo+hi)/2);
                var cut=Vacancies.Insert(area,frameSet,limits,dpi,seam,Math.Round(Layout.Gap(frames[0],dpi)),out _);
                if(cut!=null&&Safe(area,frames,[i,j,0],cut))return new LocalSplit([i,j,0],cut,!vertical,DropAction.Insert){Seam=guide};
            }
        }
        return null;
    }
}

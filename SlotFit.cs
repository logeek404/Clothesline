using System.Windows;

// Keep the separating edge of each original pair. A spanning window can
// share one edge with several windows, so constraints apply to the whole row.
static class SlotFit {
    public static Rect[]? Exchange(Rect area,Rect[] before,Size[] min,int hit,double dpi){
        var wanted=before.ToArray();
        (wanted[0],wanted[hit])=(wanted[hit],wanted[0]);
        return Fit(area,wanted,min,Math.Round(12*dpi));
    }
    public static Rect[]? Fit(Rect area,Rect[] wanted,Size[] min,double preferredGap){
        if(!Admission.Clear(wanted,0))return null;
        for(double gap=preferredGap;gap>=1;gap--){
            var next=wanted.ToArray();
            if(!Axis(false,area,wanted,min,gap,next)||!Axis(true,area,wanted,min,gap,next))continue;
            if(next.All(area.Contains)&&Admission.Clear(next,1))return next;
        }
        return null;
    }

    static bool Axis(bool vertical,Rect area,Rect[] r,Size[] minimum,double gap,Rect[] output){
        double Start(Rect b)=>vertical?b.Top:b.Left;
        double End(Rect b)=>vertical?b.Bottom:b.Right;
        double Min(int i)=>vertical?minimum[i].Height:minimum[i].Width;
        double Separation(int i,int j){
            double horizontal=Math.Max(r[j].Left-r[i].Right,r[i].Left-r[j].Right);
            double height=Math.Max(r[j].Top-r[i].Bottom,r[i].Top-r[j].Bottom);
            if((height>horizontal)!=vertical||End(r[i])>Start(r[j]))return -1;
            return Math.Clamp(Start(r[j])-End(r[i]),1,gap);
        }
        int n=r.Length;
        var order=Enumerable.Range(0,n).OrderBy(i=>Start(r[i])).ToArray();
        var limit=Enumerable.Repeat(End(area),n).ToArray();
        var start=new double[n];
        // Bound each slot using only downstream minimum sizes.
        for(int p=n-1;p>=0;p--){
            int i=order[p];
            for(int q=p+1;q<n;q++){
                int j=order[q];double space=Separation(i,j);
                if(space>=0)limit[i]=Math.Min(limit[i],limit[j]-Min(j)-space);
            }
        }
        for(int p=0;p<n;p++){
            int i=order[p];
            double earliest=Start(area);
            for(int q=0;q<p;q++){
                int j=order[q];double space=Separation(j,i);
                if(space>=0)earliest=Math.Max(earliest,start[j]+Min(j)+space);
            }
            if(earliest>limit[i]-Min(i))return false;
            start[i]=Math.Clamp(Math.Min(Start(r[i]),End(r[i])-Min(i)),earliest,limit[i]-Min(i));
        }
        for(int p=0;p<n;p++){
            int i=order[p];
            double far=limit[i];
            for(int q=p+1;q<n;q++){
                int j=order[q];double space=Separation(i,j);
                if(space>=0)far=Math.Min(far,start[j]-space);
            }
            if(far<start[i]+Min(i))return false;
            double end=Math.Clamp(End(r[i]),start[i]+Min(i),far);
            Rect b=output[i];
            output[i]=vertical?new Rect(b.Left,start[i],b.Width,end-start[i]):
                new Rect(start[i],b.Top,end-start[i],b.Height);
        }
        return true;
    }

    public static Rect? SafeOrigin(Rect area,Rect[] initial,Size minimum,double dpi){
        var source=initial[0];
        if(area.Contains(source)&&initial.Skip(1).All(o=>Vacancies.Separated(source,o,0)))return source;
        var others=initial[1..];
        foreach(double gap in new[]{Math.Round(Layout.Gap(source,dpi)),1d}){
            var room=Vacancies.Rooms(area,others,minimum,gap)
                .OrderByDescending(r=>Math.Min(r.Width,source.Width)*Math.Min(r.Height,source.Height))
                .ThenBy(r=>Motion.Distance(r,source)).FirstOrDefault(Rect.Empty);
            if(!room.IsEmpty)return WorkBounds.Fit(room,source,false,false);
        }
        return null;
    }
}

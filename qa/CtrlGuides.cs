using System.Windows;
using System.Windows.Media;

partial class Line {
    // Feed client coordinates to the production gesture and release handlers.
    // All HWNDs are real test windows. The user's input devices stay untouched.
    async Task CheckCtrlGuides(nint[] ids){
        var group=ids[..3];
        Active.AddRange(group);
        cards.RemoveAll(Active.Contains);
        foreach(var h in ids[3..])Win.ShowWindowAsync(h,7);
        Draw();
        Rect[] Read()=>group.Select(Win.Frame).ToArray();
        Rect[] scene=[new(0,179,502,1213),new(524,117,1214,1275),new(1760,117,800,626)];
        Rect[] stacked=[new(0,117,2560,394),new(0,531,2560,390),new(0,941,2560,451)];
        async Task TryDrop(Rect[] slots,DropKind kind,Point? release=null,bool columns=false){
            ResetMotion();
            for(int i=0;i<3;i++)Win.Place(group[i],slots[i]);
            await Task.Delay(330);
            Check(Read().SequenceEqual(slots),"start "+kind);
            before=Win.Frame(group[0]);
            var start=before.Location+new Vector(124,16);
            wasZoomed=false;freeMove=titleDrag=true;
            BeginGesture(group[0],start);
            var g=gesture!;
            g.CtrlOrigin=start;
            void MoveTo(Point p){
                showTargets=false;
                PreviewSplit(SplitAt(g,p,before,true));
            }
            MoveTo(start+new Vector(7,0));
            Check(dropOutline?.Visibility==Visibility.Hidden&&dropGuides.Count>0,"early markers only");
            Check(dropGuides.All(b=>b.Background is DrawingBrush{Drawing:DrawingGroup layer}&&
                layer.Children.OfType<DrawingGroup>().Any(x=>x.Children.OfType<ImageDrawing>().Any())),"frosted marker surfaces");
            Log("CASE "+kind+" candidates "+string.Join(", ",dropGuides.Select(b=>b.Hint.Kind)));
            var badge=dropGuides.First(b=>b.Hint.Kind==kind&&(!columns||b.Hint.Region==slots[2])).Hint.Badge;
            var end=release??(badge.Location+new Vector(23*dpi,20*dpi));
            Log("from "+slots[0]+" to "+end+" over "+slots[2]);
            for(int i=1;i<=15;i++)MoveTo(start+(end-start)*(i/15d));
            await Task.Delay(100);
            var plan=splitPreview!;
            Check(plan.Kind==kind&&ShowsDestination(plan)&&dropOutline?.IsVisible==true,"one visible destination "+kind);
            Check(Read().SequenceEqual(slots),"unchanged until release");
            g.Up=(end,true);moving=group[0];
            FinishTracking(group[0],false);
            await Task.Delay(480);
            Log("preview "+plan.Destination+" actual "+Win.Frame(group[0]));
            Check(Win.Frame(group[0])==plan.Destination&&plan.Indices.Select(i=>Win.Frame(group[i])).SequenceEqual(plan.Slots),"exact final slots "+kind);
            Check(GuidesCleared()&&splitPreview==null&&Admission.Clear(Read(),1),"clear on release, no overlap");
            if(columns){
                var result=Read();
                Log("result "+string.Join(" | ",result));
                Check(result.All(r=>r.Top==117&&r.Bottom==1374)&&result[0].Left>result[1].Right&&
                    result[0].Left>result[2].Right&&Active.SequenceEqual(group),"three full columns, driver rightmost");
                await Task.Delay(1600);
                Check(Read().SequenceEqual(result),"no delayed reversion to rows");
            }
        }
        foreach(var kind in new[]{DropKind.Top,DropKind.Bottom,DropKind.Replace,DropKind.Free,DropKind.InsertColumn})
            await TryDrop(scene,kind);
        foreach(var kind in new[]{DropKind.InsertRow,DropKind.Left,DropKind.Right})
            await TryDrop(stacked,kind);
        Rect tall=new(18,117,1852,1257),upper=new(1892,117,650,610),lower=new(1892,749,650,625);
        Rect[] narrow=[upper,tall,lower];
        await TryDrop(narrow,DropKind.Right,null,true);
        await TryDrop(narrow,DropKind.Right,new(2452,1000),true);
        await TryDrop(narrow,DropKind.Right,new(2559,1170),true);
        await TryDrop([tall,upper,lower],DropKind.Right,new(2500,1000),true);
        await TryDrop([lower,tall,upper],DropKind.Right,new(2496,1060),true);
        await TryDrop(narrow,DropKind.Replace,new(2200,930));
        await TryDrop(narrow,DropKind.InsertColumn,new(1881,930));
        await TryDrop([new(1210,117,1332,610),new(18,117,1170,1257),new(1210,749,1332,625)],
            DropKind.Right,new(2490,950),true);
        Log("COMPLETE failures="+failures);
    }
}

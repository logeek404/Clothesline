using System.Windows;
using System.Windows.Interop;

partial class Line {
    async Task CheckPlacement(nint[] ids){
        var next=ids[3];
        Rect[] initial=[new(8,132,1177,660),new(1200,118,719,1012),new(553,827,613,324),new(248,220,1260,810)];
        Rect[] Frames()=>ids.Select(Win.Frame).ToArray();
        Active.AddRange(ids[..3]);
        cards.RemoveAll(Active.Contains);
        Topmost=false;Topmost=true;
        async Task Reset(){
            if(Active.Contains(next))Hang(next);
            await Task.Delay(230);
            if(Win.IsIconic(next)){Win.Restore(next);await Task.Delay(230);}
            for(int i=0;i<4;i++)Win.Place(ids[i],initial[i]);
            await Task.Delay(350);
            Hang(next);
            await Task.Delay(430);
            Draw();
            await Task.Delay(330);
            Log("initial "+string.Join(" | ",Frames()[..3]));
        }
        await Reset();
        var start=Frames();
        var p=labels[next].card.PointToScreen(new Point(51,44));
        await Pull(new WindowInteropHelper(this).Handle,p,new Vector(),0);
        await Task.Delay(780);
        var actual=Frames();
        Log("click "+string.Join(" | ",actual));
        Check(Active.Contains(next)&&!Win.IsIconic(next)&&actual[3].Right<=start[2].Left&&actual[3].Top>=start[0].Bottom,"automatic bottom left");
        Check(start[..3].SequenceEqual(actual[..3]),"other three unchanged");
        await Reset();
        var prior=Frames();
        await DropAt(next,new Point(1206,320));
        var after=Frames();
        Log("drop "+string.Join(" | ",after));
        Check(after[0].Right<after[3].Left&&after[3].Right<after[1].Left&&after[3].Contains(1206,320),"insert at seam");
        Check(after[2]==prior[2]&&after[0].Left==prior[0].Left&&after[1].Right==prior[1].Right,"unrelated window and outer edges fixed");
        Check(after.All(r=>BoundsForGesture.Contains(r))&&Admission.Clear(after,1),"no overlap");
        Log("COMPLETE failures="+failures);
    }
}

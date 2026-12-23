using System.Windows;

partial class Line {
    async Task CheckHistory(nint[] ids){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(850);
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        Dictionary<nint,Rect> Read()=>Active.ToDictionary(h=>h,Win.Frame);
        bool Same(Dictionary<nint,Rect> expected)=>Active.Count==expected.Count&&
            expected.All(p=>Active.Contains(p.Key)&&Win.Frame(p.Key)==p.Value&&positions[p.Key]==p.Value);
        async Task Verify(string name,params nint[] visible){
            await Task.Delay(580);
            var state=Read();
            Log(name+" "+string.Join(" | ",state.Select(p=>$"{(char)('A'+Array.IndexOf(ids,p.Key))}={p.Value}")));
            Check(Active.SequenceEqual(visible)&&ids.Where(Win.IsWindowAlive).All(h=>Win.IsIconic(h)!=visible.Contains(h))
                &&!LayoutBusy&&!transitioning&&pendingRefill.Count==0,name+" membership");
            Check(Admission.Clear(state.Values.ToArray(),1)&&state.Values.All(BoundsForGesture.Contains),name+" clear");
        }
        async Task Place(params Rect[] slots){
            ResetMotion();
            for(int i=0;i<slots.Length;i++){
                Win.Place(Active[i],slots[i]);positions[Active[i]]=slots[i];
            }
            await Task.Delay(300);
            Check(Active.Select(Win.Frame).SequenceEqual(slots),"custom geometry applied");
        }
        AddCard(a);await Verify("one",a);
        AddCard(b);await Verify("two",a,b);
        var work=BoundsForGesture;
        double cut=Math.Round(work.Width*.41);
        await Place(new Rect(53,work.Top+16,cut-75,work.Height-46),
            new Rect(cut,work.Top+12,work.Width-cut-27,work.Height-34));
        var two=Read();
        AddCard(c);await Verify("two to three",a,b,c);
        var three=Read();
        AddCard(d);await Verify("three to four",a,b,c,d);
        var four=Read();
        Check(three.Any(p=>four[p.Key]!=p.Value),"fourth changes pre-join positions");
        Switch(1);await Verify("other desk");
        AddCard(e);await Verify("other desk single",e);
        var other=Read();
        Switch(0);await Verify("switch back",a,b,c,d);
        Check(Same(four),"switch preserves four slots");
        Win.ShowWindowAsync(d,7);await Verify("minimize D",a,b,c);
        Check(Same(three),"4 -> 3 exact");
        Win.ShowWindowAsync(c,7);await Verify("minimize C",a,b);
        Check(Same(two),"3 -> 2 exact custom pair");
        AddCard(c);await Verify("reopen C",a,b,c);
        Check(Same(three),"2 -> 3 exact");
        AddCard(d);await Verify("reopen D",a,b,c,d);
        Check(Same(four),"3 -> 4 exact");
        Win.ShowWindowAsync(b,7);await Verify("remove older B",a,c,d);
        Check(Same(four.Where(p=>p.Key!=b).ToDictionary()),"non-last removal leaves space");
        AddCard(b);await Verify("restore older B",a,c,d,b);
        Check(Same(four),"older B gets original slot");
        Hang(b);await Verify("park B",a,c,d);
        double width=BoundsForGesture.Width;
        double height=BoundsForGesture.Height;
        double x1=Math.Round(width*.29),x2=Math.Round(width*.64);
        double y=BoundsForGesture.Top;
        await Place(new Rect(32,y+16,x1-54,height-65),new Rect(x1,y+30,x2-x1-21,height-80),
            new Rect(x2,y+8,width-x2-25,height-35));
        var columns=Read();
        AddCard(b);await Verify("columns to four",a,c,d,b);
        var grid=Read();
        Check(!columns.All(p=>Win.Frame(p.Key)==p.Value),"fourth actually changed layout");
        var caption=grid[b].Location+new Vector(160,16);
        if(Win.ResizeHit(b,caption)!=2||Win.ControlDown)throw new Exception("test caption unavailable");
        keybd_event(0xA2,0x1D,0,0);
        try{await Pull(b,caption,new Point(690,46)-caption,19);}
        finally{keybd_event(0xA2,0x1D,2,0);}
        await Verify("Ctrl park B",a,c,d);
        Check(Same(columns),"Ctrl drag to rope restores custom three columns");
        AddCard(b);await Verify("restore from rope",a,c,d,b);
        Check(Same(grid),"restore from rope exact four");
        bool pushed=false;
        if(Win.ResizeHit(b,caption)!=2||Win.RootAt(caption)!=b||Win.ControlDown)throw new Exception("test caption unavailable");
        await Pull(b,caption,new Point(690,46)-caption,26,_=>{
            pushed|=grid.Any(kv=>kv.Key!=b&&Win.Frame(kv.Key)!=kv.Value);
        });
        await Verify("normal park B",a,c,d);
        Check(pushed,"ordinary drag put pressure on neighbour");
        Check(Same(columns),"ordinary hang restores pre-join columns after temporary displacement");
        AddCard(b);await Verify("normal return",a,c,d,b);
        Check(Same(grid),"ordinary return fills original gap");
        Rotate(1);await Task.Delay(720);
        var edited=Read();
        Check(!Same(grid),"manual edit via rotation");
        Win.ShowWindowAsync(b,7);await Verify("minimize after edit",a,c,d);
        Check(Same(edited.Where(p=>p.Key!=b).ToDictionary()),"keep positions after rotation");
        AddCard(b);await Verify("recover edited four",a,c,d,b);
        Check(Same(edited),"reopen preserves edited geometry");
        Hang(b);await Verify("prepare close",a,c,d);
        await Place(columns[a],columns[c],columns[d]);
        AddCard(b);await Verify("join before close",a,c,d,b);
        PostMessageW(b,16,0,0);await Task.Delay(250);await Verify("close B",a,c,d);
        Check(!Win.IsWindowAlive(b)&&!cards.Contains(b)&&Same(columns),"close restores pre-join rectangles");
        await Task.Delay(1600);
        Check(Same(columns),"no later reflow");
        Switch(1);await Verify("return to second desk",e);
        Check(Same(other),"independent desk");
        Log("COMPLETE failures="+failures);
    }
}

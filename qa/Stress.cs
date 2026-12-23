using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

partial class Line {
    async Task CheckStress(nint[] ids){
        Top=108;Topmost=false;Topmost=true;
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(900);
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        string Names(IEnumerable<nint> set)=>string.Concat(set.Select(h=>(char)('A'+Array.IndexOf(ids,h))));
        var ribbon=new WindowInteropHelper(this).Handle;
        Rect[] Read()=>Active.Select(Win.Frame).ToArray();
        async Task Verify(string name,int wait,params nint[] expected){
            await Task.Delay(wait);
            var rects=Read();
            Log($"CASE {name} desk={current+1} active={Names(Active)} cards={Names(cards)} visible={Names(ids.Where(h=>!Win.IsIconic(h)))} frames={string.Join(" | ",rects)}");
            Check(Active.Count==expected.Length&&expected.All(Active.Contains)&&ids.All(h=>Win.IsIconic(h)!=expected.Contains(h)),name+" visible set");
            Check(ids.All(h=>cards.Count(x=>x==h)+spaces.Sum(g=>g.Count(x=>x==h))==1),name+" single owner");
            Check(Admission.Clear(rects,0)&&rects.All(BoundsForGesture.Contains),name+" bounds and separation");
            Check(!LayoutBusy&&!transitioning&&canvas.IsHitTestVisible&&Active.All(h=>positions.TryGetValue(h,out var r)&&Motion.Distance(r,Win.Frame(h))<=2),name+" settled");
        }
        async Task Click(nint id){
            var pt=labels[id].card.PointToScreen(new Point(51,44));
            await Pull(ribbon,pt,new(),0,null,70);
        }
        async Task Ensure(nint id){
            if(!Active.Contains(id)){AddCard(id);await Task.Delay(520);}
        }
        await Click(a);
        await Verify("click first",430,a);
        AddCard(b);await Task.Delay(35);AddCard(c);
        await Verify("two requests 35 ms apart",780,a,b,c);
        await Ensure(c);
        var triple=Read();
        AddCard(d);AddCard(d);
        await Verify("double action same window",590,a,b,c,d);
        Win.ShowWindowAsync(d,7);
        for(int i=0;i<150&&!cards.Contains(d);i++)await Task.Delay(10);
        await Task.Delay(90);AddCard(d);
        await Verify("reopen while space refills",750,a,b,c,d);
        await Ensure(d);
        Hang(d);
        await Verify("park again",600,a,b,c);
        Check(Read().SequenceEqual(triple),"triple still original");
        AddCard(d);await Task.Delay(12);Switch(1);
        await Verify("switch during opening",750);
        await Ensure(e);
        await Verify("new card on second desk",160,e);
        Switch(0);
        await Verify("return after interrupted open",780,a,b,c,d);
        ArrangeGroup();await Task.Delay(520);
        var four=Read();
        Switch(1);await Task.Delay(22);Switch(0);await Task.Delay(30);Switch(1);
        await Verify("three rapid desk clicks",850,e);
        Switch(0);await Verify("return to full desk",800,a,b,c,d);
        Check(Read().SequenceEqual(four),"rapid switch preserves slots");
        ArrangeGroup();await Task.Delay(500);
        var normal=Read();
        var point=normal[0].Location+new Vector(160,74);
        await Pull(a,point,new(),0,null,75);
        Win.ShowWindowAsync(a,3);await Task.Delay(760);
        Check(restoreFrames.ContainsKey(a)&&WorkBounds.Matches(Win.Frame(a),BoundsForGesture),"maximize before rotation");
        Rotate(1);await Verify("rotate maximized group",800,a,b,c,d);
        Check(Read().ToHashSet().SetEquals(normal),"rotation uses pre-maximize slots");
        ArrangeGroup();await Task.Delay(490);
        AddCard(e);await Task.Delay(420);
        Check(picker!=null&&Active.Count==4&&spaces[1].Contains(e),"other desk full picker");
        picker?.Close();await Verify("cancel external replacement",420,a,b,c,d);
        AddCard(e);await Task.Delay(380);
        if(picker==null)throw new Exception("missing second picker");
        var slot=Win.Frame(d);
        var p=slot.Location+new Vector(160,110);
        Move(p);await Task.Delay(125);
        if(Win.PrimaryDown||Win.RootAt(Win.Cursor)!=new WindowInteropHelper(picker).Handle||(p-Win.Cursor).Length>3)
            throw new Exception("unsafe picker target");
        mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);
        await Verify("replace after cancel",550,a,b,c,e);
        Check(Win.Frame(e)==slot&&spaces[1].Count==0&&cards.Contains(d),"transfer uses correct slot");
        Switch(1);await Verify("old desk now empty",460);
        Switch(0);await Verify("stable after periodic refresh",1950,a,b,c,e);
        AddCard(d);await Task.Delay(340);
        Check(picker!=null,"picker before incoming closes");
        PostMessageW(d,16,0,0);
        await Task.Delay(2000);
        Check(!Win.IsWindowAlive(d)&&picker==null&&Active.Count==4&&!cards.Contains(d),"closed candidate dismisses picker");
        Log("COMPLETE failures="+failures);
    }
}

using System.Windows;

partial class Line {
    async Task CheckColumnFlow(nint[] ids){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(850);
        var (a,b,c,d,e)=(ids[0],ids[1],ids[2],ids[3],ids[4]);
        async Task<Rect[]> Read(string name,params nint[] order){
            await Task.Delay(530);
            var state=order.Select(Win.Frame).ToArray();
            Log($"CASE {name} "+string.Join(" | ",state));
            Check(order.Length==Active.Count&&order.All(Active.Contains)&&ids.Where(Win.IsWindowAlive)
                .All(h=>Win.IsIconic(h)!=order.Contains(h))&&!LayoutBusy,name+" members");
            Check(Tiling.Valid(BoundsForGesture,state,Limits(order,state)),name+" valid frames");
            return state;
        }
        bool Columns(Rect[] f)=>f.All(r=>r.Top==117&&r.Bottom==1374)&&f.Zip(f.Skip(1)).All(p=>p.First.Right<p.Second.Left);
        AddCard(b);await Task.Delay(500);
        AddCard(a);await Task.Delay(500);
        ArrangeGroup();await Task.Delay(400);
        // Left-to-right order differs from the admission order.
        Win.Place(a,new(18,117,1251,1257));Win.Place(b,new(1291,117,1251,1257));
        var pair=await Read("two",a,b);
        AddCard(c);
        var three=await Read("append third",a,b,c);
        Check(Columns(three),"third is rightmost, both old columns stay in order");
        AddCard(d);
        var four=await Read("append fourth",a,b,c,d);
        Check(Columns(four)&&four.Max(f=>f.Width)-four.Min(f=>f.Width)<=1,"four aligned columns");
        Win.ShowWindowAsync(d,7);
        Check((await Read("minimize newcomer",a,b,c)).SequenceEqual(three),"recover original three columns");
        AddCard(d);
        Check((await Read("recover fourth",a,b,c,d)).SequenceEqual(four),"recover four exact slots");
        Win.ShowWindowAsync(c,7);
        var remaining=await Read("minimize third",a,b,d);
        Check(Columns(remaining)&&remaining.SequenceEqual(new[]{four[0],four[1],four[3]}),"third slot stays empty");
        await Task.Delay(1650);
        Check(remaining.SequenceEqual(new[]{a,b,d}.Select(Win.Frame)),"no delayed resize");
        Switch(1);await Task.Delay(420);Switch(0);await Task.Delay(730);
        Check(remaining.SequenceEqual(new[]{a,b,d}.Select(Win.Frame)),"gap survives desk switch");
        AddCard(c);
        Check((await Read("restore third",a,b,c,d)).SequenceEqual(four),"exact four on return");
        foreach(var removed in new[]{a,b}){
            var row=new[]{a,b,c,d};
            var survivors=row.Where(h=>h!=removed).ToArray();
            Win.ShowWindowAsync(removed,7);
            var rest=await Read("remove column "+(Array.IndexOf(row,removed)+1),survivors);
            Check(rest.SequenceEqual(survivors.Select(h=>four[Array.IndexOf(row,h)])),"outer and inner columns stay fixed");
            AddCard(removed);
            Check((await Read("put column back",row)).SequenceEqual(four),"fill original slot");
        }
        Win.ShowWindowAsync(d,7);
        Check((await Read("remove older window at right edge",a,b,c)).SequenceEqual(four[..3]),"older right edge stays empty");
        Rect[] hole=[new(18,117,798,1257),new(838,117,841,1257),new(1701,584,841,790)];
        void SetHole(){
            int i=0;
            foreach(var h in new[]{a,b,c}){Win.Place(h,hole[i]);positions[h]=hole[i++];}
        }
        SetHole();
        Check((await Read("screenshot 4",a,b,c)).SequenceEqual(hole),"initial geometry");
        AddCard(d);
        var small=await Read("Feishu size",a,b,c,d);
        Check(small[..3].SequenceEqual(hole)&&small[3]==new Rect(1701,117,841,445),"fill upper right without disturbing existing windows");
        Win.ShowWindowAsync(d,7);
        Check((await Read("remove Feishu",a,b,c)).SequenceEqual(hole),"restore vacancy");
        AddCard(e);
        var large=await Read("Youdao size",a,b,c,e);
        Log("minimum "+Win.Minimum(e,large[^1],dpi));
        Check(large[0]==hole[0]&&large[1]==hole[1]&&large[2].Bottom==hole[2].Bottom&&large[2].Left==hole[2].Left,
            "left two columns and lower right outer edges fixed");
        Check(large[3]==new Rect(1701,117,841,540)&&large[2].Top==679,"borrow exactly 95 px for upper right");
        await Task.Delay(1600);
        Check(new[]{a,b,c,e}.Select(Win.Frame).SequenceEqual(large),"stable after refresh");
        PostMessageW(e,16,0,0);await Task.Delay(280);
        Check((await Read("close Youdao",a,b,c)).SequenceEqual(hole),"return borrowed 95 pixels on close");
        AddCard(d);
        var replacement=await Read("different app in vacant slot",a,b,c,d);
        Check(replacement.SequenceEqual(small),"next app fits the original vacancy");
        Log("COMPLETE failures="+failures);
    }
}

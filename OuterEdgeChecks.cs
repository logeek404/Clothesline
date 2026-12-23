using System.Windows;

static partial class GeometryTests {
    static void CheckOuterEdge(Action<bool,string> check){
        Rect area=new(0,117,1920,1035);
        Rect solo=new(18,117,1080,1017),top=new(1120,117,782,495),bottom=new(1120,634,782,500);
        Size[] min=[new(502,320),new(640,450),new(502,300)];
        Rect[] layout=[top,solo,bottom];
        var plan=LocalSplit.Plan(area,layout,min,new(1854,884),1);
        check(plan?.Kind==DropKind.Right&&plan.Destination.Height==1017,
            $"top onto lower right requires three columns, got {plan?.Kind} {plan?.Destination}");
        check(plan!.Slots[0].Left==solo.Left&&plan.Slots[0].Width<solo.Width&&plan.Slots[2].Right==bottom.Right,
            "borrow width without moving outer edges");
        check(LocalSplit.Plan(area,layout,min,new(1511,884),1)?.Action==DropAction.Swap,"row centre still swaps");
        check(LocalSplit.Plan(area,layout,min,new(1110,884),1)?.Kind==DropKind.InsertColumn,"inner seam still inserts");
        check(LocalSplit.Plan(area,layout,[new(700,320),new(900,450),new(700,300)],new(1854,884),1)?.Kind==DropKind.Blocked,
            "no accidental swap when widths cannot fit");
        Rect[] roomy=[new(800,117,1102,495),new(18,117,760,1017),new(800,634,1102,500)];
        var wide=LocalSplit.Plan(area,roomy,min,new(1880,900),1);
        check(wide?.Slots[0]==roomy[1],"wide enough pair keeps original solo column");
        foreach(double scale in new[]{1,1.25,1.5,2})
        foreach(bool mirror in new[]{false,true})
        foreach(bool stagger in new[]{false,true})
        foreach(int driver in new[]{0,1,2})
        foreach(bool reverse in new[]{false,true}){
            Rect Reflect(Rect r)=>mirror?new Rect(area.Right-r.Right,r.Top,r.Width,r.Height):r;
            Rect[] source=[Reflect(stagger?new(1140,117,680,495):top),Reflect(solo),Reflect(bottom)];
            int[] order=[driver,(driver+1)%3,(driver+2)%3];
            if(reverse)(order[1],order[2])=(order[2],order[1]);
            var frames=order.Select(i=>source[i]).ToArray();
            var minimum=order.Select(i=>min[i]).ToArray();
            var kind=mirror?DropKind.Left:DropKind.Right;
            var grip=frames[0].Location+new Vector(150,16);
            var rooms=LocalSplit.Targets(area,frames,minimum,scale);
            var hints=LocalSplit.Hints(area,frames,minimum,scale,rooms,grip);
            foreach(var target in new[]{source[0],source[2]}){
                check(hints.Any(h=>h.Region==target&&h.Kind==kind),"edge badge "+kind+" "+target);
                foreach(double distance in new[]{-17,0,48,100}){
                    var p=new Point(mirror?target.Left+distance:target.Right-distance,target.Top+target.Height/2);
                    var moved=frames[0];moved.Offset(p-grip);
                    var result=LocalSplit.Plan(area,frames,minimum,p,scale,moved,rooms);
                    check(result?.Kind==kind&&result.Indices.Length==3&&result.Indices[mirror?0:2]==0,
                        $"driver {driver}, edge {kind} at {p}, got {result?.Kind}");
                    var limits=result!.Indices.Select(i=>minimum[i]).ToArray();
                    check(Tiling.Valid(area,result.Slots,limits)&&result.Slots.All(r=>r.Top==117&&r.Bottom==1134)&&
                        result.Slots.Zip(result.Slots.Skip(1)).All(pair=>pair.First.Right<pair.Second.Left),"valid full-height three columns");
                }
            }
        }
    }
}

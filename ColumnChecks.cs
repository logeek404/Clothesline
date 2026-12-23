using System.Windows;

static partial class GeometryTests {
    static void CheckColumns(Action<bool,string> check){
        Rect work=new(0,117,2560,1275);
        Rect[] pocket=[new(18,117,798,1257),new(838,117,841,1257),new(1701,584,841,790)];
        Size[] lower=[new(502,160),new(502,160),new(480,540)];
        Rect[] uneven=[new(0,268,800,955),new(809,117,1240,1275),new(2058,117,502,1275)];
        Size[] limits=[new(800,580),new(478,400),new(502,400),new(502,160)];
        check(ColumnLayout.IsStrip(uneven)&&!ColumnLayout.IsStrip(pocket),"centred shorter column vs open corner");
        foreach(var order in new int[][]{[0,1,2],[0,2,1],[1,0,2],[1,2,0],[2,0,1],[2,1,0]}){
            var visible=order.Select(i=>uneven[i]).ToArray();
            Size[] floors=[..order.Select(i=>limits[i]),limits[^1]];
            var columns=ColumnLayout.Add(work,visible,floors,1)!;
            check(Tiling.Valid(work,columns,floors)&&ColumnLayout.IsStrip(columns),"uneven columns continue");
            check(visible.Select((r,i)=>r.Top==columns[i].Top&&r.Height==columns[i].Height).All(v=>v),"preserve per-window heights");
            var drop=DropLayout.Plan(work,[..visible,new(0,117,509,1275)],floors,1,new(1780,750));
            int middle=Array.IndexOf(order,1);
            check(drop!=null&&Tiling.Valid(work,drop,floors)&&drop[middle].Height==1275&&drop[middle].Top==117&&
                drop[^1].Right==uneven[1].Right&&drop[middle].Right<drop[^1].Left,"split a narrow-margin column horizontally");
            var old=order.Select(i=>pocket[i]).ToArray();
            foreach(double h in new[]{408,445,446,540,600,700}){
                Size[] min=[..order.Select(i=>lower[i]),new(800,h)];
                var plan=ColumnLayout.Add(work,old,min,1)!;
                int bottom=Array.IndexOf(order,2);
                check(plan!=null&&Tiling.Valid(work,plan,min),"pocket constraints");
                check(plan![^1]==new Rect(1701,117,841,Math.Max(h,445)),"fill upper right");
                double gap=Math.Min(22,1257-min[bottom].Height-plan[^1].Height);
                check(plan[bottom].Bottom==1374&&plan[bottom].Top==plan[^1].Bottom+gap,"borrow only required height");
                check(order.Where(i=>i!=2).All(i=>plan[Array.IndexOf(order,i)]==pocket[i]),"unrelated columns untouched");
            }
        }
        var random=new Random(234);
        foreach(var area in new[]{work,new Rect(0,117,1920,1035),new Rect(0,146,1536,678)})
        foreach(double scale in new[]{1,1.25,1.5})for(int n=2;n<=3;n++)for(int k=0;k<40;k++){
            double width=Math.Floor((area.Width-36-22*(n-1))/n);
            var row=Enumerable.Range(0,n).Select(i=>new Rect(18+i*(width+22),area.Top,width,area.Height-18))
                .OrderBy(_=>random.Next()).ToArray();
            var minimum=Enumerable.Range(0,n+1).Select(_=>new Size(random.Next(250,(int)(area.Width/(n+1)-30)),220)).ToArray();
            var result=ColumnLayout.Add(area,row,minimum,scale)!;
            var physical=Enumerable.Range(0,n).OrderBy(i=>row[i].Left).Append(n).ToArray();
            check(Tiling.Valid(area,result,minimum)&&ColumnLayout.IsStrip(result),"column continuation");
            check(physical.Select(i=>result[i].Left).SequenceEqual(result.Select(r=>r.Left).Order()),"preserve physical order");
            foreach(int gone in physical){
                var remain=physical.Where(i=>i!=gone).Reverse().ToArray();
                var rest=remain.Select(i=>result[i]).ToArray();
                var floors=remain.Select(i=>minimum[i]).ToArray();
                var filled=ColumnLayout.CloseGaps(area,result,rest,floors,scale)!;
                check(Tiling.Valid(area,filled,floors)&&ColumnLayout.IsStrip(filled),"refill keeps columns");
                check(filled.Min(r=>r.Left)==result.Min(r=>r.Left)&&filled.Max(r=>r.Right)==result.Max(r=>r.Right),"keep outside edges");
                for(int i=0;i<remain.Length;i++){
                    int d=Array.IndexOf(physical,remain[i])-Array.IndexOf(physical,gone);
                    check(Math.Abs(d)>1?filled[i]==rest[i]:d<0?filled[i].Left==rest[i].Left&&filled[i].Right>rest[i].Right:
                        filled[i].Right==rest[i].Right&&filled[i].Left<rest[i].Left,"only immediate neighbours grow");
                }
            }
        }
        var three=new Rect[]{new(0,117,620,1035),new(640,117,620,1035),new(1280,117,640,1035)};
        Size[] tight=[new(500,400),new(500,400),new(500,400),new(800,540)];
        Rect laptop=new(0,117,1920,1035);
        var split=ColumnLayout.Add(laptop,three,tight,1)!;
        check(Tiling.Valid(laptop,split,tight)&&split[2].Bottom<split[3].Top&&split[0].Height==1035&&split[1].Height==1035,"width shortage splits only last column");
    }
}

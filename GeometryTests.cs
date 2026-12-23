using System.Windows;
using System.IO;

static partial class GeometryTests {
    public static int Run(){
        int checks=0;
        void Check(bool value,string message){
            checks++;
            if(!value)throw new Exception(message);
        }
        try{
            Rect usableColumn=new(0,117,2560,1275);
            Rect laptop=new(0,117,1920,1035);
            CheckColumns(Check);
            CheckOuterEdge(Check);
            var trail=new LayoutHistory();
            nint[] members=[11,22,33,44];
            Size[] lowerBounds=[new(280,180),new(280,180),new(280,180),new(280,180)];
            Rect[] customPair=[new(45,160,702,891),new(781,145,1100,940)];
            Rect[] customThree=[new(24,123,504,1000),new(540,120,800,1003),new(1360,130,540,987)];
            var fourGrid=Tiling.Pack(laptop,lowerBounds,1)!;
            void SeedTrail(){
                trail.Clear();
                trail.Joined(members[..3],customPair,customThree);
                trail.Joined(members,customThree,fourGrid);
            }
            SeedTrail();
            trail.Leaving(members,fourGrid,44);
            trail.Leaving(members[..3],fourGrid[..3],33);
            Check(trail.Restore(members[..2],fourGrid[..2],laptop,lowerBounds[..2],false)!.SequenceEqual(customPair),
                "two removals before queued layout");
            trail.Refilled(members[..2],customPair);
            Check(trail.Restore(members[..3],customPair,laptop,lowerBounds[..3],true)!.SequenceEqual(customThree),"redo three restores original triple");
            Check(trail.Restore([11,22,55],customPair,laptop,lowerBounds[..3],true)==null,"different newcomer");
            Check(trail.Restore(members[..3],customPair,new Rect(0,117,1300,900),lowerBounds[..3],true)==null,"smaller work area");
            Check(trail.Restore(members[..3],customPair,laptop,[new(customThree[0].Width+1,180),..lowerBounds[1..3]],true)==null,"larger minimum");
            SeedTrail();
            trail.Leaving(members,fourGrid,44);
            trail.Forget(44);
            Check(trail.Restore(members[..3],fourGrid[..3],laptop,lowerBounds[..3],false)!.SequenceEqual(customThree),"close fourth restores original triple");
            Check(trail.Restore(members,customThree,laptop,lowerBounds,true)==null,"closed handle never reused");
            SeedTrail();
            trail.Replaced(members,fourGrid,3,55,fourGrid[3]);
            trail.Replaced([11,22,33,55],fourGrid,3,66,fourGrid[3]);
            trail.Leaving([11,22,33,66],fourGrid,66);
            trail.Forget(66);
            Check(trail.Restore(members[..3],fourGrid[..3],laptop,lowerBounds[..3],false)!.SequenceEqual(customThree),"repeated replacement of guest slot keeps triple");
            SeedTrail();
            trail.Replaced(members,fourGrid,1,55,fourGrid[1]);
            trail.Leaving([11,55,33,44],fourGrid,44);
            Check(!trail.HasPendingRestore,"original member replacement invalidates triple");
            SeedTrail();
            var revised=fourGrid.ToArray();revised[0].Width-=40;
            trail.Leaving(members,revised,44);
            Check(trail.Restore(members[..3],revised[..3],laptop,lowerBounds[..3],false)==null,"manual changes win");
            SeedTrail();
            trail.Replaced(members,revised,3,55,revised[3]);
            trail.Leaving([11,22,33,55],revised,55);
            Check(!trail.HasPendingRestore,"manual edit before guest replacement wins");
            SeedTrail();
            trail.Leaving(members,fourGrid,33);
            Check(!trail.HasPendingRestore,"non-last removal leaves remaining slots intact");
            SeedTrail();
            trail.Leaving(members,fourGrid,44);
            Check(trail.HasPendingRestore&&trail.Restore(members[..3],revised[..3],laptop,lowerBounds[..3],false)==null,"edit during delayed restore wins");
            Check(trail.Restore(members[..3],fourGrid[..3],laptop,[new(600,180),..lowerBounds[1..3]],false)==null,"reject too small saved slot");
            Check(trail.Restore(members[..3],fourGrid[..3],laptop,lowerBounds[..3],false)!.SequenceEqual(customThree),"untouched triple restored");
            trail.Refilled(members[..3],customThree);
            Check(!trail.HasPendingRestore&&trail.Restore(members,customThree,laptop,lowerBounds,true)!.SequenceEqual(fourGrid),"recover fourth after restoring three");
            Rect[] uneven=[new(980,643,939,508),new(13,117,934,1034),new(1094,117,719,507)];
            Size[] unevenMin=[new(502,401),new(426,445),new(720,440)];
            foreach(var cursor in new Point[]{new(1020,380),new(965,680),new(976,620)}){
                var insertedColumn=LocalSplit.Plan(laptop,uneven,unevenMin,cursor,1);
                Check(insertedColumn?.Action==DropAction.Insert&&insertedColumn.Indices.SequenceEqual(new[]{1,0,2})&&
                    insertedColumn.Slots.All(r=>r.Top==117&&r.Bottom==1151)&&insertedColumn.Slots[2].Width>=720&&
                    Admission.Clear(insertedColumn.Slots,1),"uneven stack to three columns at "+cursor);
            }
            // Every corner can be pulled out, including mirrored and transposed
            // arrangements. Test with the stationary handles in either order.
            foreach(bool columns in new[]{true,false})
            foreach(bool leftStack in new[]{true,false})
            foreach(bool upper in new[]{true,false})
            foreach(bool reverseHandles in new[]{true,false})
            foreach(int gap in new[]{2,19,115,147,210}){
                Rect Orient(Rect r)=>columns?r:new Rect(r.Top,r.Left,r.Height,r.Width);
                var frame=Orient(new Rect(0,0,1920,1020));
                double splitX=leftStack?0:900+gap;
                Rect src=Orient(new Rect(splitX,upper?0:520,800,500));
                Rect peer=Orient(new Rect(splitX,upper?520:0,800,500));
                Rect single=Orient(new Rect(leftStack?800+gap:0,0,900,1020));
                Rect[] group=reverseHandles?[src,single,peer]:[src,peer,single];
                Size[] limits=Enumerable.Repeat(new Size(320,200),3).ToArray();
                double x=(leftStack?800:900)+gap/2d;
                foreach(double y in new[]{200,510,820}){
                    var pull=LocalSplit.Plan(frame,group,limits,columns?new(x,y):new(y,x),1);
                    Check(pull?.Action==DropAction.Insert&&pull.Columns==columns&&pull.Indices[1]==0&&
                        pull.Indices[0]==(leftStack!=reverseHandles?1:2)&&pull.Seam.HasValue&&
                        pull.Slots.All(r=>frame.Contains(r)&&(columns?r.Height:r.Width)==1020)&&
                        Admission.Clear(pull.Slots,1),"pull out from either side");
                }
                var swapAt=new Point(single.Left+single.Width/2,single.Top+single.Height/2);
                Check(LocalSplit.Plan(frame,group,limits,swapAt,1)?.Action==DropAction.Swap,"body still swaps");
                var grid=new[]{src,peer,Orient(new Rect(leftStack?800+gap:0,0,900,500)),
                    Orient(new Rect(leftStack?800+gap:0,520,900,500))};
                var gridPull=LocalSplit.Plan(frame,grid,[..limits,new Size(320,200)],columns?new(x,255):new(255,x),1);
                Check(gridPull?.Action==DropAction.Insert&&gridPull.Columns==columns&&gridPull.Indices.Length==2&&
                    gridPull.Indices.Contains(1)&&gridPull.Indices.Contains(0),"grid leaves opposite pair untouched");
            }
            Check(LocalSplit.Plan(laptop,uneven,[new(850,300),new(790,410),new(720,410)],new(1020,400),1)?.Action==
                DropAction.Blocked,"cannot fit three minimum widths");
            var rackArea=new Rect(18,117,1884,1017);
            Size[] tall=[new(366,263),new(516,661),new(366,263),new(366,263)];
            for(int count=3;count<=4;count++){
                var grid=Tiling.Pack(rackArea,tall[..count],1)!;
                Check(Tiling.Valid(rackArea,grid,tall[..count])&&grid[1].Height==661&&
                    grid[^1].Top==797&&grid[^1].Bottom==rackArea.Bottom,"tall application must not overlap");
            }
            Check(Tiling.Pack(laptop,[new(1200,800),new(1000,700)],1)==null,"impossible pair refused");
            Size[] alt=[new(1200,300),new(1100,680),new(300,400)];
            Check(Tiling.Pack(laptop,alt,1) is Rect[] alternate&&Tiling.Valid(laptop,alternate,alt),"alternate layout");
            var generator=new Random(225);
            foreach(double scale in new[]{1,1.25,1.5,2})
            foreach(var canvasBounds in new[]{rackArea,new Rect(0,117,2560,1275),new Rect(0,146,1366,582)}){
                for(int n=2;n<=4;n++)
                for(int sample=0;sample<40;sample++){
                    var minimum=Enumerable.Range(0,n).Select(_=>new Size(generator.Next(220,(int)(canvasBounds.Width*.47)),
                        generator.Next(150,(int)(canvasBounds.Height*.45)))).ToArray();
                    var layout=Tiling.Pack(canvasBounds,minimum,scale)!;
                    Check(layout!=null&&Tiling.Valid(canvasBounds,layout,minimum),"tiling constraints");
                    for(int mask=1;mask<(1<<n)-1;mask++){
                        var remain=Enumerable.Range(0,n).Where(i=>(mask&(1<<i))!=0).ToArray();
                        var surviving=remain.Select(i=>minimum[i]).ToArray();
                        var after=Tiling.Pack(canvasBounds,surviving,scale,remain.Select(i=>layout![i]).ToArray());
                        Check(after!=null&&Tiling.Valid(canvasBounds,after,surviving)&&after.Sum(r=>r.Width*r.Height)>.9*canvasBounds.Width*canvasBounds.Height,
                            "removal fills the remaining work area");
                    }
                }
            }
            Rect[] banner=[new(0,117,1920,324),new(0,450,505,702),new(528,450,569,702),new(1120,450,800,702)];
            Size[] bannerMin=[new(502,160),new(500,420),new(480,410),new(800,600)];
            var bannerPlan=LocalSplit.Plan(laptop,banner,bannerMin,new(800,491),1);
            Check(bannerPlan?.Action==DropAction.Swap,"wide top over short lower row");
            foreach(int dest in new[]{1,2,3}){
                foreach(int y in new[]{442,450,475,600,900}){
                    var p=new Point(banner[dest].Left+banner[dest].Width/2,y);
                    var layout=LocalSplit.Plan(laptop,banner,bannerMin,p,1,new Rect(0,y-16,1920,324));
                    Check(layout?.Action==DropAction.Swap,"target "+dest+" y "+y+" actual "+layout?.Action+" "+(layout==null?"":string.Join(" | ",layout.Slots)));
                    var full=banner.ToArray();
                    for(int k=0;k<layout!.Indices.Length;k++)full[layout.Indices[k]]=layout.Slots[k];
                    Check(full[dest].Top==117&&full[0].Left==banner[dest].Left&&Admission.Clear(full,1),"screen exchange");
                    Check(full.Select((r,i)=>laptop.Contains(r)&&r.Width>=bannerMin[i].Width&&r.Height>=bannerMin[i].Height).All(b=>b),"app minimum");
                }
            }
            var impossible=banner.Select(r=>r.Size).ToArray();
            Check(LocalSplit.Plan(laptop,banner,impossible,new Point(800,500),1)?.Action==DropAction.Blocked,"impossible swap blocked");
            var damaged=banner.ToArray();
            damaged[0].Y=475;
            var repaired=SlotFit.SafeOrigin(laptop,damaged,bannerMin[0],1);
            Check(repaired.HasValue&&Admission.Clear([repaired.Value,..banner[1..]],1),"repair pre-existing overlap");
            // Reorder the input array to make the dragged HWND index zero.
            // Physical slot order must not depend on the order of admission.
            foreach(bool verticalAxis in new[]{false,true})
            foreach(int count in new[]{2,3,4})
            foreach(int gap in new[]{1,4,8,16,28})
            foreach(double dpi in new[]{1,1.25,1.5,2}){
                var stripBounds=verticalAxis?new Rect(0,0,1400,2600):new Rect(0,0,2600,1400);
                var slots=Enumerable.Range(0,count).Select(i=>verticalAxis?
                    new Rect(120,i*(600+gap),920,600):new Rect(i*(600+gap),120,600,920)).ToArray();
                var minimums=slots.Select(r=>new Size(300,180)).ToArray();
                for(int driver=0;driver<count;driver++){
                    var frames=new[]{slots[driver]}.Concat(slots.Where((_,i)=>i!=driver).Reverse()).ToArray();
                    for(int hit=1;hit<count;hit++){
                        var r=frames[hit];
                        var swap=LocalSplit.Plan(stripBounds,frames,minimums,new Point(r.X+r.Width/2,r.Y+r.Height/2),dpi);
                        Check(swap?.Action==DropAction.Swap&&swap.Slots[0]==r&&swap.Slots[1]==frames[0],"exchange physical slots");
                    }
                    for(int j=1;j<count;j++){
                        if(driver==j||driver==j-1)continue;
                        var seam=verticalAxis?new Point(550,slots[j].Y-gap/2d):new Point(slots[j].X-gap/2d,550);
                        var insert=LocalSplit.Plan(stripBounds,frames,minimums,seam,dpi);
                        Check(insert?.Action==DropAction.Insert&&insert.Seam!=null,"insertion mode");
                        var after=frames.ToArray();
                        for(int k=0;k<insert!.Slots.Length;k++)after[insert.Indices[k]]=insert.Slots[k];
                        var order=after.OrderBy(r=>verticalAxis?r.Top:r.Left).ToList();
                        Check(Admission.Clear(after,1)&&order.IndexOf(after[0])==(driver<j?j-1:j),"insertion order");
                    }
                }
            }
            Rect[] fourColumns=[new(470,117,521,1275),new(0,117,461,1275),new(1003,117,835,1275),new(1849,117,685,779)];
            Size[] fourMin=[new(502,160),new(380,270),new(460,300),new(530,270)];
            var cornerDrop=LocalSplit.Plan(usableColumn,fourColumns,fourMin,new(2040,954),1);
            Check(cornerDrop!=null&&cornerDrop.Indices.SequenceEqual(new[]{0})&&cornerDrop.Slots[0]==new Rect(1848,906,712,486),"Ctrl move second into space below right window");
            Rect chrome=new(902,382,1657,708);
            Rect neighbour=new(0,137,888,1219);
            Check(ColumnFit.Expand(usableColumn,chrome,[neighbour],1)==new Rect(901,117,1659,1275),"Chrome column");
            var between=ColumnFit.Expand(usableColumn,chrome,[neighbour,new(1200,130,500,200),new(950,1190,800,200)],1);
            Check(between.Top>330&&between.Top<382&&between.Bottom>1090&&between.Bottom<1190&&between.Right==2560&&between.X==901,"vertical bounds");
            var small=new Rect(1160,380,790,600);
            var bothAxes=ColumnFit.Expand(usableColumn,small,[neighbour],1);
            Check(bothAxes==new Rect(899,117,1661,1275),"fill both axes");
            var diagonal=ColumnFit.Expand(new Rect(0,0,1200,900),new(100,450,500,300),[new(720,0,480,350)],1);
            Check(diagonal==new Rect(0,358,1200,542),"maximum area around diagonal");
            Check(ColumnFit.Expand(usableColumn,small,[],1)==usableColumn,"no obstacles");
            Check(ColumnFit.Expand(usableColumn,chrome,[chrome],1)==chrome,"no overlap expansion");
            Rect desktop=new(0,117,1920,1035);
            Rect[] tiled=[new(12,752,914,400),new(75,117,851,619),new(942,117,978,606),new(942,744,978,408)];
            Size[] floors4=[new(360,200),new(502,160),new(460,250),new(530,270)];
            var local=LocalSplit.Plan(desktop,tiled,floors4,new(908,505),1);
            Check(local!=null&&local.Columns&&local.Indices.SequenceEqual(new[]{1,0}),"split only left pair");
            Check(local!.Slots[0].Width>=502&&local.Slots[1].Width>=360&&local.Slots[1].Right<=926&&
                  local.Slots.All(r=>r.Top==117&&r.Bottom==1152),"minimum and fixed right");
            var backToRows=LocalSplit.Plan(desktop,[local.Slots[1],local.Slots[0],tiled[2],tiled[3]],floors4,new(201,1100),1);
            Check(backToRows!=null&&!backToRows.Columns&&backToRows.Indices.SequenceEqual(new[]{1,0}),"back to rows");
            var liveRows=LocalSplit.Plan(usableColumn,[new(545,117,381,1035),new(12,117,516,1035),tiled[2],tiled[3]],
                floors4,new(250,1070),1);
            Check(liveRows?.Action==DropAction.Split&&!liveRows.Columns,"bottom edge changes columns back to rows");
            var exchange=LocalSplit.Plan(desktop,tiled,floors4,new(500,330),1);
            Check(exchange?.Action==DropAction.Swap&&exchange.Slots.SequenceEqual(new[]{tiled[1],tiled[0]}),"swap interior");
            Check(LocalSplit.Plan(desktop,tiled,floors4,new(950,42),1)==null,"rope first");
            var thirds=LocalSplit.Plan(desktop,[new(0,117,600,880),new(616,117,624,880),new(1256,117,660,880)],
                floors4,new(1248,548),1);
            Check(thirds!=null&&thirds.Indices.SequenceEqual(new[]{1,0,2})&&thirds.Slots.Max(r=>r.Width)-thirds.Slots.Min(r=>r.Width)<=1,"middle insertion");
            Rect[] scene=[new(8,132,1177,660),new(1200,118,719,1012),new(553,827,613,324),new(248,220,1260,810)];
            Size[] sceneMin=[new(620,360),new(410,300),new(350,200),new(502,220)];
            var automatic=Admission.Plan(desktop,scene,sceneMin,1)!;
            var guides=new DropLayout(desktop,scene,sceneMin,1).Hints();
            Check(guides.Any(g=>g.Region.Contains(225,940))&&guides.Any(g=>g.Region.Contains(1193,330)),"vacancy and seam guides");
            Check(new DropLayout(desktop,[desktop,scene[3]],[new(300,175),new(400,200)],1).Hints().Count==4,"four split sides");
            Check(!new DropLayout(desktop,[desktop,scene[3]],[desktop.Size,new(400,200)],1).Hints().Any(),"no impossible split guide");
            Check(new DropLayout(desktop,[scene[3]],[sceneMin[3]],1).Hints().Single().Region==desktop,"first window workspace guide");
            foreach(double scale in new[]{1,1.25,1.5,2}){
                foreach(int width in new[]{1280,1920,2560,3440}){
                    Rect usable=new(0,117*scale,width,1000*scale);
                    for(int count=0;count<=4;count++){
                        var panes=Layout.Pack(usable,count,scale).Append(new Rect(0,0,800*scale,650*scale)).ToArray();
                        var limits=panes.Select(r=>new Size(Math.Min(r.Width,290*scale),Math.Min(r.Height,160*scale))).ToArray();
                        var map=new DropLayout(usable,panes,limits,scale);
                        var hints=map.Hints();
                        Check(Admission.Clear(hints.Select(h=>h.Badge).ToArray(),10*scale),"non-overlapping marks");
                        foreach(var hint in hints){
                            var box=hint.Badge;
                            var pt=new Point(box.X+box.Width/2,box.Y+box.Height/2);
                            var selected=map.Select(pt,out var kind);
                            Check(usable.Contains(box)&&selected!=null&&kind==hint.Kind&&selected[^1].Contains(pt),
                                "marker selects advertised action");
                            Check(selected!=null&&selected.All(usable.Contains)&&Admission.Clear(selected,1),"no overlay spills or invalid slots");
                        }
                    }
                }
            }
            Rect[] screenshotPair=[new(0,125,1491,1267),new(1514,125,1046,1267),new(0,0,502,1267)];
            var pairMap=new DropLayout(usableColumn,screenshotPair,[new(502,160),new(502,160),new(502,160)],1);
            Check(pairMap.Hints().Count==9,"two browser windows: eight edge markers and one insertion");
            pairMap.Select(new(200,142),out var atTop);
            pairMap.Select(new(15,310),out var atLeft);
            pairMap.Select(new(1502,701),out var atSeam);
            Check(atTop==DropKind.Top&&atLeft==DropKind.Left&&atSeam==DropKind.InsertColumn,"corner resolves to nearer edge");
            Check(automatic[..3].SequenceEqual(scene[..3])&&automatic[3].Right<=553&&automatic[3].Top>=792,
                "click should fit lower left "+string.Join(" | ",automatic));
            foreach(int x in new[]{1163,1184,1193,1206,1236}){
                Point release=new(x,328);
                var insert=DropLayout.Plan(desktop,scene,sceneMin,1,release)!;
                Check(insert[3].Contains(release)&&insert[0].Right<insert[3].Left&&insert[3].Right<insert[1].Left
                    &&insert[2]==scene[2],"insert between apps "+string.Join(" | ",insert));
            }
            foreach(int[] order in new int[][]{[1,0,2,3],[2,1,0,3],[0,2,1,3]}){
                var rel=order.Select(i=>scene[i]).ToArray();
                var mins=order.Select(i=>sceneMin[i]).ToArray();
                var result=DropLayout.Plan(desktop,rel,mins,1,new Point(1203,312))!;
                int l=Array.IndexOf(order,0),r=Array.IndexOf(order,1);
                Check(result[l].Right<result[3].Left&&result[3].Right<result[r].Left,"spatial order");
                Check(Admission.Plan(desktop,rel,mins,1)![..3].SequenceEqual(rel[..3]),"vacancy scan order");
            }
            Rect Flip(Rect f)=>new(f.Y,f.X,f.Height,f.Width);
            var verticalInsert=DropLayout.Plan(Flip(desktop),scene.Select(Flip).ToArray(),
                sceneMin.Select(m=>new Size(m.Height,m.Width)).ToArray(),1,new Point(320,1192))!;
            Check(verticalInsert[0].Bottom<verticalInsert[3].Top&&verticalInsert[3].Bottom<verticalInsert[1].Top,"vertical seam");
            var blocked=sceneMin.ToArray();blocked[0]=scene[0].Size;blocked[1]=scene[1].Size;
            Check(DropLayout.Plan(desktop,scene,blocked,1,new Point(1192,320))==null,"do not redirect impossible drop");
            foreach(int width in new[]{1280,1920,2560,3440}){
                var primary=new Rect(0,0,width,1152);
                var usable=WorkBounds.Usable(primary,117);
                for(int n=2;n<=4;n++){
                    var frames=Layout.Pack(usable,n,1);
                    var floorsForSnap=Enumerable.Repeat(new Size(280,160),n).ToArray();
                    var rotated=WorkspaceLayout.Rotate(frames,1);
                    Check(WorkspaceLayout.Rotate(rotated,-1).SequenceEqual(frames),"round trip");
                    for(int step=1;step<n;step++)rotated=WorkspaceLayout.Rotate(rotated,1);
                    Check(rotated.SequenceEqual(frames),"complete cycle");
                    foreach(int side in new[]{-1,1}){
                        var native=new Rect(side<0?0:width/2,0,width/2,1152);
                        Check(WorkspaceLayout.Half(primary,native,1)==side,"native half");
                        var snap=WorkspaceLayout.Snap(usable,frames,floorsForSnap,side,1)!;
                        Check(snap.Length==n&&snap.All(r=>usable.Contains(r))&&Admission.Clear(snap,8),"snap layout");
                        Check(WorkspaceLayout.Half(primary,snap[0],1)==0,"no feedback");
                        Check(snap[0].Width==width/2,"half retained");
                        for(int k=0;k<=20;k++){
                            var frame=WorkspaceLayout.Interpolate(snap[0],snap[1],k/20d,true);
                            Check(frame.Width>0&&frame.Height>0&&usable.Contains(frame),"animation bounds");
                        }
                    }
                }
            }
            Check(Layout.AlongRope(106,new Vector(215,47)),"horizontal motion wins");
            Check(!Layout.AlongRope(126,new Vector(3,70)),"short pull");
            Check(!Layout.AlongRope(240,new Vector(810,190)),"desktop drop");
            Check(Layout.RopeTarget(2560,new Dictionary<nint,double>{{1,1480}},1,2110)==(2110,0),"single card");
            foreach(double width in new[]{1280d,1706d,2048d,2560d}){
                int capacity=Layout.RecentCapacity(width);
                var ids=Enumerable.Range(1,capacity).Select(i=>(nint)i).ToArray();
                var centers=Layout.Centers(ids,width,new Dictionary<nint,(double,long)>());
                Check(centers.Count==capacity&&centers.Values.SequenceEqual(centers.Values.Order())&&
                    centers[1]==Math.Floor(width/2)+Layout.RackClearance,"newest on right next to rack");
                foreach(bool leftSide in new[]{true,false})
                for(int n=1;n<=120;n++){
                    var boxes=Layout.Strip(width,n,leftSide);
                    Check(boxes.Length==n&&boxes.All(b=>b.Left>=0&&b.Right<=width&&b.Top>=0&&b.Bottom<115&&
                        b.Width>0&&b.Height>0&&(leftSide?b.Right<width/2-123:b.Left>width/2+123))
                        &&Admission.Clear(boxes,0),"all rope items fit");
                }
                for(int x=0;x<width;x+=17){
                    var moving=ids[x%capacity];
                    var dest=Layout.RopeTarget(width,centers,moving,x);
                    if(dest.exchange!=0)centers[dest.exchange]=centers[moving];
                    centers[moving]=dest.x;
                    var pins=centers.ToDictionary(k=>k.Key,k=>(k.Value,(long)k.Key));
                    var redrawn=Layout.Centers(ids,width,pins);
                    Check(redrawn.Values.All(px=>px>=Math.Floor(width/2)+Layout.RackClearance&&px<=width-Layout.RopeEdge),"right stays separate");
                    Check(centers.All(pair=>redrawn[pair.Key]==pair.Value),"stable full page");
                }
            }
            Check(TaskbarPins.Parse([0,4,0,0,0,2,0,0,0,255]).Count==1,"single shell item");
            foreach(byte[] malformed in new byte[][]{[],[0,10,0,0,0,3,0,0,0,255],[0,4,0,0,0,10,0,0,0,255],[0,4,0,0,0,2,0,1,0,255]}){
                try{TaskbarPins.Parse(malformed);Check(false,"malformed item accepted");}
                catch(InvalidDataException){Check(true,"bad taskband data rejected");}
            }
            Check(GesturePolicy.End(false,false,true),"missed move-size end");
            Check(GesturePolicy.End(true,true,true),"escape");
            Check(GesturePolicy.End(true,false,false),"closed window");
            Check(!GesturePolicy.End(true,false,true),"button held");
            Check(!GesturePolicy.CanRefresh(1,2,false,0),"previous drag");
            Check(!GesturePolicy.CanRefresh(2,2,false,42),"next drag in progress");
            Check(!GesturePolicy.CanRefresh(2,2,true,0),"shutdown");
            Check(GesturePolicy.CanRefresh(2,2,false,0),"paint once released");
            Check(GesturePolicy.Edge(2)==(0,0)&&GesturePolicy.Edge(1)==(0,0),"exclude caption/client");
            Check(GesturePolicy.WaitForPrevious(false,true,15)&&!GesturePolicy.WaitForPrevious(true,true,15)
                &&!GesturePolicy.WaitForPrevious(false,false,2),"coalesce updates");
            var area=new Rect(0,117,2560,1275);
            var music=new Rect(115,117,1320,733);
            var note=new Rect(188,884,990,475);
            Size[] floors=[new(530,270),new(520,300)];
            Rect[] basePair=[note,music];
            var below=Collision.Move(area,basePair,new Vector(0,-176),1,floors);
            Check(below[1].Width==music.Width&&below[1].Height<music.Height,"compress above");
            var turned=Collision.Rebase(basePair,new Rect(1510,500,990,475));
            var horizontal=Collision.Move(area,turned,new Vector(-450,0),1,floors);
            Check(horizontal[1].Height==music.Height&&horizontal[1].Width<music.Width,"axis after turn");
            var enlarged=Collision.Resize(area,turned,new Vector(380,0),1,floors);
            Check(enlarged[1].Height==music.Height&&enlarged[1].Width<music.Width,"resize after turn");
            foreach(var p in new Point[]{new(205,1270),new(2280,180),new(2360,1290)}){
                var layout=DropLayout.Plan(area,[music,note],floors,1,p)!;
                Check(layout[0]==music&&layout[1].Contains(p)&&area.Contains(layout[1])&&Admission.Clear(layout,8),"drop "+p);
            }
            var crowded=DropLayout.Plan(area,[area,note],floors,1,new(2210,260))!;
            Check(crowded[1].Contains(new Point(2210,260))&&Admission.Clear(crowded,8),"occupied corner");
            var work=new Rect(0,0,2560,1392);
            Check(WorkBounds.Usable(work,117)==area,"primary work area");
            var overshoot=new Rect(0,117,2560,1392);
            Check(!WorkBounds.Inside(area,overshoot)&&WorkBounds.Fit(area,overshoot,false,false)==area,"late bottom overflow");
            foreach(var desk in new[]{work,new Rect(46,0,2514,1440),new Rect(0,48,2560,1392),new Rect(0,0,1920,1032)}){
                foreach(double scale in new[]{1,1.25,1.5,2}){
                    var safe=WorkBounds.Usable(desk,desk.Top+Math.Ceiling(117*scale));
                    var filled=WorkBounds.Fit(safe,new Rect(-8,-8,2576,1456),true,false);
                    Check(filled==safe&&filled.Bottom==desk.Bottom&&filled.Left==desk.Left&&filled.Right==desk.Right,"taskbar on maximize");
                }
            }
            // Tall left window beside two independent rows. Vertical pointer
            // drift must never turn the side collision into a vertical push.
            Rect[] split=[new(0,117,1010,1120),new(1053,117,1384,645),new(1049,774,880,512)];
            var splitMin=split.Select(_=>new Size(280,160)).ToArray();
            var closeRows=split.ToArray();
            closeRows[2].Y=760;
            var shiftedRows=Collision.Move(area,closeRows,new Vector(120,2),1,splitMin);
            Check(shiftedRows[1].Left==shiftedRows[2].Left&&shiftedRows[2].Width==880,$"stack misread as chain: {string.Join(" | ",shiftedRows)}");
            foreach(int overlap in new[]{-12,0,1,4,9}){
                var source=split.ToArray();
                source[2].Y=source[1].Bottom-overlap;
                var limits=new Size[]{new(280,160),new(520,270),new(690,390)};
                for(int dx=0;dx<=1400;dx+=7){
                    var delta=new Vector(dx,dx%19);
                    var moved=Collision.Move(area,source,delta,1,limits);
                    var reordered=Collision.Move(area,[source[0],source[2],source[1]],delta,1,[limits[0],limits[2],limits[1]]);
                    Check(moved[1]==reordered[2]&&moved[2]==reordered[1],"order-independent branches");
                    Check(moved[0].Right<=area.Right-690-19,"narrower branch limit");
                    for(int i=1;i<3;i++){
                        Check(moved[i].Y==source[i].Y&&moved[i].Height==source[i].Height,"vertical stability");
                        Check(moved[i].Width>=limits[i].Width&&moved[i].Right<=area.Right&&moved[i].Left>=moved[0].Right+19,"branch bounds");
                    }
                }
            }
            foreach(int dx in new[]{50,60,250,580,850,1500}){
                foreach(int dy in new[]{0,2,60,100,150}){
                    var pushed=Collision.Move(area,split,new Vector(dx,dy),1,splitMin);
                    for(int i=1;i<=2;i++){
                        Check(pushed[i].Y==split[i].Y&&pushed[i].Height==split[i].Height,$"row jump ({dx},{dy}) {pushed[i]}");
                        double left=Math.Max(split[i].Left,pushed[0].Right+Math.Round(Layout.Gap(pushed[0],1)));
                        Check(pushed[i].Left==left&&pushed[i].Width==Math.Min(split[i].Width,area.Right-left),$"parallel push {dx},{dy}");
                    }
                }
            }
            var baseFrame=new Rect(700,400,700,580);
            Rect[] outerScene=[new(42,117,1098,1034),new(1160,117,759,498),new(1160,635,759,498)];
            foreach(var (driver,hit) in new[]{(0,11),(1,10),(2,10),(1,15),(2,12),(1,16),(2,13)}){
                var f=outerScene.Where((r,i)=>i!=driver).Prepend(outerScene[driver]).ToArray();
                var (ex,ey)=GesturePolicy.Edge(hit);
                var pins=GesturePolicy.Pinned(laptop,f,ex,ey,1);
                Check(pins==(ex!=0,ey!=0),"outside anchors on screenshot");
                Size[] floorsForGrip=f.Select(_=>new Size(280,160)).ToArray();
                for(int amount=-360;amount<=120;amount+=4){
                    var result=Collision.Resize(laptop,f,new Vector(Math.Abs(ex)*amount,Math.Abs(ey)*amount),1,floorsForGrip,true,ex,ey,pins);
                    var first=result[0];
                    Check((ex<0?first.Right==f[0].Right:first.Left==f[0].Left)&&
                        (ey<0?first.Bottom==f[0].Bottom:first.Top==f[0].Top),"outer edge stays fixed");
                    Check(first.Width==Math.Max(280,f[0].Width+Math.Abs(ex)*amount)&&
                        first.Height==Math.Max(160,f[0].Height+Math.Abs(ey)*amount),"one-to-one resize with minimum");
                    Check(Admission.Clear(result,0)&&result.All(laptop.Contains),"pinned neighbour clearance");
                }
            }
            Rect[] mixed=[new(650,200,520,380),new(65,200,555,720),new(1200,200,620,720),new(650,610,520,310)];
            Check(GesturePolicy.Pinned(laptop,mixed,1,1,1)==(false,true),"horizontal middle and vertical top");
            Check(GesturePolicy.Pinned(laptop,[mixed[0],mixed[1],mixed[3]],-1,1,1)==(true,true),"outer right with wide margin");
            Check(GesturePolicy.Pinned(laptop,[mixed[0],mixed[1],mixed[3]],1,-1,1)==(false,false),"opposite grip retains centre");
            Check(GesturePolicy.Pinned(laptop,[new(42,180,620,700)],1,1,1)==(true,true),"isolated near edge");
            Check(GesturePolicy.Pinned(laptop,[baseFrame],1,1,1)==(false,false),"floating centre unchanged");
            for(int hit=10;hit<=17;hit++){
                var (x,y)=GesturePolicy.Edge(hit);
                Check(x!=0||y!=0,"resize border");
                foreach(bool owned in new[]{true,false}){
                    Check(GesturePolicy.NativeOnly(owned,false)==!owned,"single writer");
                    Check(!GesturePolicy.NativeOnly(owned,true),"final position");
                    for(int amount=-60;amount<=60;amount++){
                        var r=Collision.Resize(area,[baseFrame],new Vector(Math.Abs(x)*amount,Math.Abs(y)*amount),
                            1,[new(280,160)],owned,x,y)[0];
                        if(owned){
                            Check(r.Left+r.Right==baseFrame.Left+baseFrame.Right&&r.Top+r.Bottom==baseFrame.Top+baseFrame.Bottom,"center fixed");
                        }else{
                            Check((x<0?r.Right==baseFrame.Right:r.Left==baseFrame.Left)&&
                                  (y<0?r.Bottom==baseFrame.Bottom:r.Top==baseFrame.Top),"native anchor");
                        }
                    }
                }
            }
            Rect[] trio=[new(0,205,710,862),new(869,160,885,773),new(1826,258,654,892)];
            Rect[] Drag(Rect[] list,double dx,double dy=0)=>Collision.Move(area,list,new Vector(dx,dy),1,
                list.Select(r=>new Size(280,160)).ToArray());
            Rect[] reverse=[trio[2],trio[1],trio[0]];
            var back=Drag(reverse,-238);
            Check(back[0].Left==1588&&back[0].Size==trio[2].Size,"grabbed window");
            Check(back[1].Right==1588-Math.Round(Layout.Gap(back[0],1))&&back[1].Size==trio[1].Size,"push middle");
            Check(back[2].Left==0&&back[2].Width<trio[0].Width,"compress left");
            Check(Drag(reverse,0).SequenceEqual(reverse),"reverse drag");
            var right=Drag([trio[1],trio[0],trio[2]],105,3);
            Check(right[0].Left==974&&right[0].Size==trio[1].Size&&right[1]==trio[0]
                &&right[2].Left>trio[2].Left&&right[2].Size==trio[2].Size,"push right by location");
            var verticalMove=Drag([new(0,150,500,300),new(0,490,500,300),new(0,830,500,300)],0,160);
            Check(verticalMove[1].Top>490&&verticalMove[2].Top>830,"vertical drag");
            Rect[] Solve(Rect[] rects,int i,double dx,double dy=0,bool centered=true){
                var index=Enumerable.Range(0,rects.Length).Where(j=>j!=i).Prepend(i).ToArray();
                var frames=index.Select(j=>rects[j]).ToArray();
                var result=Collision.Resize(area,frames,new Vector(dx,dy),1,frames.Select(r=>new Size(280,160)).ToArray(),centered);
                var output=new Rect[result.Length];
                for(int k=0;k<result.Length;k++)output[index[k]]=result[k];
                return output;
            }
            var one=Solve(trio,0,190);
            Check(one[1].Left>trio[1].Left&&one[2]==trio[2],"only second");
            var chain=Solve(trio,0,255);
            Check(chain[1].Left>one[1].Left&&chain[2].Left>trio[2].Left&&chain[2].Width==trio[2].Width,"push third");
            var squeeze=Solve(trio,0,400);
            Check(squeeze[2].Right==area.Right&&squeeze[2].Width<trio[2].Width&&squeeze[1].Width==trio[1].Width,"compress far");
            var middle=Solve(trio,1,240);
            Check(middle[0].Width<trio[0].Width&&middle[2].Width<trio[2].Width,"middle");
            Check(middle[1].Left+middle[1].Right==trio[1].Left+trio[1].Right,"center");
            var corner=Solve([new Rect(800,450,600,500)],0,40,50)[0];
            Check(corner==new Rect(760,400,680,600),"corner");
            Check(Solve(trio,1,50,0,false)[1].Left==trio[1].Left,"standard anchor");
            var rows=new Rect[]{new(0,120,600,300),new(0,455,600,300),new(0,820,600,400)};
            Check(Solve(rows,0,0,190)[2].Y>rows[2].Y,"vertical");
            var random=new Random(103);
            Rect[] Plan(Rect work,Rect[] frames,double scale=1){
                var lower=frames.Select(f=>new Size(Math.Min(f.Width,Math.Round(280*scale)),Math.Min(f.Height,Math.Round(160*scale)))).ToArray();
                var result=Admission.Plan(work,frames,lower,scale);
                Check(result!=null,"no admission");
                Check(Admission.Clear(result!,Math.Round(frames.Max(r=>Layout.Gap(r,scale)))),"join clearance");
                for(int i=0;i<frames.Length;i++){
                    Check(work.Contains(result![i]),"outside work area");
                    Check(result[i].Width>=lower[i].Width&&result[i].Height>=lower[i].Height,"below minimum");
                    Check(result[i].Width<=frames[i].Width&&result[i].Height<=frames[i].Height,"unnecessary expansion");
                }
                return result!;
            }
            Rect[] screenshot=[new(44,155,886,613),new(82,193,1307,630)];
            var pairPlan=Plan(area,screenshot);
            Check(pairPlan[0]==screenshot[0]&&pairPlan[1].Size==screenshot[1].Size,"screenshot");
            var shifted=Plan(area,[new(730,200,1100,730),new(30,190,1210,700)]);
            Check(shifted[0].Width==1100&&shifted[1].Width==1210,"shift before shrinking");
            var wide=Plan(area,[new(310,190,1730,890),new(40,270,1650,970)]);
            Check(wide[0]==new Rect(310,190,1730,890)&&wide[1].Width==502&&wide[1].Height==970,"shrink incoming first");
            var minConstrained=Admission.Plan(area,[new(310,190,1730,890),new(40,270,1650,970)],[new(280,160),new(930,400)],1)!;
            Check(minConstrained[1].Width==930&&minConstrained[0].Width==1612&&Admission.Clear(minConstrained,18),"new window minimum");
            var above=Admission.Plan(area,[new(0,117,2030,835),new(0,117,1880,890)],[new(1790,410),new(1010,440)],1)!;
            Check(above[0].Bottom<above[1].Top&&above.All(r=>area.Contains(r)),"vertical pair fallback");
            var fixedSize=Admission.Plan(area,[new(90,200,1510,920),new(0,220,1880,860)],[new(1510,920),new(280,160)],1);
            var edgePair=Plan(area,[area,new(0,0,1700,1400)]);
            Check(Admission.Clear(edgePair,8)&&edgePair[1].Width>=280&&edgePair[1].Bottom==area.Bottom,"fill then add");
            var flipped=Plan(area,[new(920,190,1640,900),new(0,0,1640,900)]);
            Check(flipped[0].Left==920&&flipped[0].Width==1640&&flipped[1].Right<920,"use left space");
            Check(fixedSize!=null&&fixedSize[0].Width==1510&&Admission.Clear(fixedSize,8),"fixed");
            Check(Admission.Plan(area,[new(0,150,1610,1000),new(0,160,1700,970)],[new(1610,1000),new(1700,970)],1)==null,"impossible");
            for(int n=2;n<=4;n++){
                for(int t=0;t<60;t++){
                    double scale=1+.25*(t%5);
                    var frames=Enumerable.Range(0,n).Select(i=>new Rect(random.Next(1000),random.Next(117,600),
                        random.Next(400,2450),random.Next(350,1390))).ToArray();
                    Plan(area,frames,scale);
                }
            }
            foreach(int hz in new[]{60,120,144}){
                var previous=trio;
                for(int j=1;j<=hz;j++){
                    var wanted=Drag(trio,Math.Round(j*450d/hz));
                    previous=Motion.Follow(trio,previous,wanted,1d/hz);
                    Check(previous.SequenceEqual(wanted),"forward lag");
                }
                var pressed=previous;
                var rapid=pressed;
                for(int j=0;j<hz/4;j++){
                    var next=Motion.Follow(trio,rapid,trio,1d/hz);
                    Check(next[2].Width>=rapid[2].Width&&next[2].Width<=trio[2].Width,"fast rebound");
                    Check(next[1].X>=trio[1].X&&next[1].X<=rapid[1].X,"position overshoot");
                    if(j==0)Check(next[2].Width<trio[2].Width&&next[2].Width>pressed[2].Width,"abrupt return");
                    rapid=next;
                }
                Check(rapid.SequenceEqual(trio),"fast release");
                var resizedBack=squeeze;
                for(int j=1;j<=hz;j++){
                    var wanted=Solve(trio,0,400-(int)Math.Round(j*400d/hz));
                    var next=Motion.Follow(trio,resizedBack,wanted,1d/hz);
                    Check(next[2].Width>=resizedBack[2].Width&&Admission.Clear(next,1),"resize return");
                    resizedBack=next;
                }
                Check(resizedBack.SequenceEqual(trio),"resize recovery");
                for(int j=1;j<=hz;j++){
                    Rect drive=pressed[0];
                    drive.Offset(-Math.Round(j*450d/hz),0);
                    var wanted=Collision.Resolve(area,trio,drive,1,[new(280,160),new(280,160),new(280,160)],true);
                    var next=Motion.Follow(trio,previous,wanted,1d/hz);
                    Check(next[0]==drive&&Admission.Clear(next,1),"reverse overlap");
                    Check(next[2].Width>=previous[2].Width&&next[1].Left<=previous[1].Left,"reverse direction");
                    previous=next;
                }
                for(int j=0;j<hz/4;j++)previous=Motion.Follow(trio,previous,trio,1d/hz);
                Check(previous.SequenceEqual(trio),"recover home");
            }
            for(int n=2;n<=4;n++){
                for(int trial=0;trial<300;trial++){
                    double cell=area.Width/n;
                    var row=Enumerable.Range(0,n).Select(i=>new Rect(Math.Round(cell*i+25),200,Math.Floor(cell)-60,650)).ToArray();
                    int at=random.Next(n);
                    var dx=random.Next(-100,2200);
                    var output=Solve(row,at,dx);
                    var mirror=row.Select(r=>new Rect(area.Width-r.Right,r.Top,r.Width,r.Height)).ToArray();
                    var opposite=Solve(mirror,at,dx);
                    var moving=Drag(row,dx);
                    var reflected=Drag(mirror,-dx);
                    Check(moving[0].Size==row[0].Size,"drag size");
                    for(int i=0;i<n;i++){
                        Check(moving[i].Left==area.Width-reflected[i].Right&&moving[i].Width==reflected[i].Width,"drag symmetry");
                        Check(area.Contains(moving[i])&&moving[i].Width>=280,"drag bounds");
                        if(i>0)Check(moving[i].Left-moving[i-1].Right>=8,"drag spacing");
                        var r=output[i];
                        Check(area.Contains(r)&&r.Width>=280,"bounds");
                        Check(r.Width==opposite[i].Width&&r.Left==area.Width-opposite[i].Right,"mirror");
                        if(i>0)Check(r.Left-output[i-1].Right>=8,"gap");
                    }
                }
            }
            var actualWork=Win.PrimaryWork(Rect.Empty);
            string display=actualWork.IsEmpty?"No desktop":$"Primary work {actualWork}";
            File.WriteAllText("geometry.log",$"PASS {checks} checks. {display}. Pair {string.Join(" | ",pairPlan)}. Wide {string.Join(" | ",wide)}.");
            return 0;
        }catch(Exception e){File.WriteAllText("geometry.log",e.ToString());return 1;}
    }
}






using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

partial class Line {
    // No windows are shown or moved. Record counts, never user window titles.
    int CheckInventory(){
        var b=System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        var ids=Win.All(new Rect(b.X,b.Y,b.Width,b.Height));
        cards.AddRange(ids);
        launchers=TaskbarPins.Resolve(TaskbarPins.Read()!);
        var groups=AppGroups();
        var edge=groups.Where(g=>string.Equals(System.IO.Path.GetFileName(g.App.Executable),"msedge.exe",StringComparison.OrdinalIgnoreCase)).ToArray();
        var edgeCount=ids.Count(h=>string.Equals(Win.AppName(h),"msedge",StringComparison.OrdinalIgnoreCase));
        DrawLaunchers();
        var actual=canvas.Children.OfType<Grid>().Where(g=>g.Tag is AppGroup).ToArray();
        bool ok=groups.SelectMany(g=>g.Windows).Order().SequenceEqual(ids.Order())&&groups.Count==actual.Length&&
            (edgeCount==0||edge.Length==1&&edge[0].Windows.Count==edgeCount);
        System.IO.File.WriteAllText("qa/inventory.log",$"pinned={launchers.Length} extra={groups.Count-launchers.Length} icons={actual.Length} windows={ids.Count} Edge={edgeCount} EdgeGroups={edge.Length} iconFallbacks={groups.Count(g=>g.App.Icon==null)} ok={ok} fallback={string.Join(",",groups.Where(g=>g.App.Icon==null).Select(g=>Win.AppName(g.Windows.FirstOrDefault())))}");
        return ok?0:1;
    }
    async Task CheckPreviews(nint[] ids){
        Top=110;Topmost=false;Topmost=true;
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(850);
        Grid Icon()=>canvas.Children.OfType<Grid>().Single(g=>g.Tag is AppGroup);
        Check(launchers.Length==0&&((AppGroup)Icon().Tag).Windows.Count==5,"five unpinned windows share one icon");
        Check(((AppGroup)Icon().Tag).App.Icon!=null,"executable supplies application icon");
        async Task<Border[]> Hover(){
            var icon=Icon();
            var p=icon.PointToScreen(new Point(icon.Width/2,icon.Height/2));
            Move(p);await Task.Delay(650);
            if(previews?.Content is not UniformGrid list)throw new Exception("preview missing");
            var tiles=list.Children.OfType<Border>().ToArray();
            Check(tiles.Length==cards.Count&&tiles.Select(x=>(nint)x.Tag).ToHashSet().SetEquals(cards),
                $"only waiting windows ({cards.Count})");
            Check(thumbnails.Count==cards.Count,"one DWM source per waiting window");
            var badge=icon.Children.OfType<Border>().Select(b=>b.Child).OfType<TextBlock>().SingleOrDefault(t=>int.TryParse(t.Text,out _));
            Check(cards.Count>1?badge?.Text==cards.Count.ToString():badge==null,"badge counts only waiting windows");
            return tiles;
        }
        async Task Choose(nint id,Point? end=null,bool capture=false){
            var tiles=await Hover();
            var tile=tiles.Single(x=>(nint)x.Tag==id);
            var start=tile.PointToScreen(new Point(tile.ActualWidth*.5,tile.ActualHeight*.5));
            var window=new WindowInteropHelper(previews!).Handle;
            Move(start);await Task.Delay(400);
            if(previews==null||Win.PrimaryDown||Win.RootAt(Win.Cursor)!=window||(Win.Cursor-start).Length>3)
                throw new Exception("test tile unavailable");
            if(capture){
                var r=Win.Frame(window);
                var p=previews.PointToScreen(new Point(0,0));
                int width=(int)Math.Floor(previews.ActualWidth*dpi),height=(int)Math.Floor(previews.ActualHeight*dpi);
                if(r.Contains(start)&&tiles.All(t=>Win.RootAt(t.PointToScreen(new Point(60,70)))==window)){
                    using var bitmap=new System.Drawing.Bitmap(width,height);
                    using var graphics=System.Drawing.Graphics.FromImage(bitmap);
                    graphics.CopyFromScreen((int)p.X,(int)p.Y,0,0,bitmap.Size);
                    bitmap.Save("qa/preview-fixtures.png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            if(Win.RootAt(Win.Cursor)!=window||Win.PrimaryDown)throw new Exception("click interrupted");
            mouse_event(2,0,0,0,0);
            try{
                await Task.Delay(80);
                if(end is Point dest){
                    Move(start+new Vector(0,9));await Task.Delay(100);
                    Check(dropGuides.Count>0&&dropGuides.All(z=>z.Tag is DropHint)&&
                        dropGuides.Any(z=>z.IsVisible)&&canvas.Children.OfType<GlassBorder>().Count(z=>z.IsVisible)<=1,
                        "compact guides and at most one large preview");
                    if(Active.Count==4)Check(dropGuides.Count==4,"four replacement regions before release");
                    for(int i=1;i<=16;i++){
                        if(Win.GetAsyncKeyState(27)<0)throw new Exception("interrupted");
                        var p=start+(dest-start)*(i/16d);
                        Move(p);await Task.Delay(22);
                        if((Win.Cursor-p).Length>5)throw new Exception("input changed");
                    }
                    await Task.Delay(80);
                    if(Active.Count<4)Check(dropOutline?.IsVisible==true,"drag target shown");
                }
            }finally{mouse_event(4,0,0,0,0);}
            await Task.Delay(650);
            Check(previews==null&&thumbnails.Count==0&&drag==0&&dropOutline==null&&dropGuides.Count==0,"preview disposed");
        }
        var items=await Hover();
        Move(new Point(320,740));await Task.Delay(580);
        Check(previews==null&&ids.All(Win.IsIconic),"leaving preview does not restore");
        var selected=(nint)items[1].Tag;
        await Choose(selected,capture:true);
        Check(Active.SequenceEqual(new[]{selected})&&!Win.IsIconic(selected),"second preview selects exact window");
        var others=ids.Where(h=>h!=selected).ToArray();
        var point=new Point(BoundsForGesture.Right-125,BoundsForGesture.Bottom-95);
        await Choose(others[0],point);
        Check(Active.Count==2&&Active.Contains(others[0])&&Win.Frame(others[0]).Contains(point)&&
            Admission.Clear(Active.Select(Win.Frame).ToArray(),1),"drag exact window to requested spot");
        await Choose(others[1]);await Choose(others[2]);
        Check(Active.Count==4&&ids.Count(Win.IsIconic)==1,"filled desk");
        await Choose(others[3],point);
        Check(picker!=null&&pickerTarget==others[3]&&Active.Count==4,"fifth preview opens replacement for chosen window");
        picker?.Close();await Task.Delay(150);
        Check(cards.Contains(others[3])&&Win.IsIconic(others[3]),"cancel preserves group");
        Switch(1);await Task.Delay(560);
        var only=others[3];
        var single=await Hover();
        Check(single.Length==1&&(nint)single[0].Tag==only,"other desks excluded");
        var start=Icon().PointToScreen(new Point(29,39));
        bool immediate=false;
        await Pull(new WindowInteropHelper(this).Handle,start,point-start,24,i=>{
            if(i==2)immediate=drag==only&&dropGuides.Count==1&&dropGuides[0].IsVisible;
        });
        await Task.Delay(620);
        Check(immediate,"drag single icon shows workspace immediately");
        Check(Active.SequenceEqual(new[]{only})&&Win.Frame(only).Contains(point)&&dropGuides.Count==0,
            "direct icon drag places correct window");
        Move(Icon().PointToScreen(new Point(29,39)));await Task.Delay(450);
        Check(previews==null&&Waiting((AppGroup)Icon().Tag).Length==0,"zero waiting means no preview");
        Move(new Point(320,740));Win.ShowWindowAsync(only,7);await Task.Delay(620);
        await Choose(only,point);
        Check(Active.SequenceEqual(new[]{only})&&Win.Frame(only).Contains(point),"single thumbnail drag");
        Switch(0);await Task.Delay(850);
        Check(Active.Count==4&&Active.All(h=>!Win.IsIconic(h))&&Admission.Clear(Active.Select(Win.Frame).ToArray(),1),"source desk still valid");
        Log("COMPLETE failures="+failures);
    }
}

using System.Windows;

partial class Line {
    async Task CheckBanner(nint[] ids){
        var source=ids[0];
        Rect[] initial=[new(0,117,1920,324),new(0,450,505,702),new(528,450,569,702),new(1120,450,800,702)];
        Rect[] Read()=>ids.Select(Win.Frame).ToArray();
        async Task Reset(bool stacked=false){
            ResetMotion();
            for(int i=0;i<4;i++)Win.Place(ids[i],i==0&&stacked?new Rect(0,475,1920,324):initial[i]);
            Win.SetForegroundWindow(source);await Task.Delay(400);
            Log("start "+string.Join(" | ",Read()));
        }
        async Task Drag(int x,int y,bool early=false,bool fast=false,bool blocked=false){
            var frames=Read();
            var point=new Point(frames[0].X+900,frames[0].Y+16);
            if(Win.ControlDown||Win.PrimaryDown||Win.GetAsyncKeyState(27)<0||!testHandles.Contains(source))throw new Exception("input busy");
            Move(point);await Task.Delay(100);
            if(Win.RootAt(point)!=source||(Win.Cursor-point).Length>3||Win.ResizeHit(source,point)!=2)throw new Exception("title obscured");
            bool stable=true;
            LocalSplit? preview=null;
            Log($"CASE {x},{y} early={early} quick={fast}");
            keybd_event(0xA2,0x1D,0,0);
            try{
                mouse_event(2,0,0,0,0);await Task.Delay(45);
                for(int i=1;i<=18;i++){
                    if(Win.GetAsyncKeyState(27)<0)throw new Exception("interrupted");
                    if(early&&i==12)keybd_event(0xA2,0x1D,2,0);
                    Move(point+(new Point(x,y)-point)*(i/18d));
                    await Task.Delay(17);
                    stable&=frames.Skip(1).SequenceEqual(Read().Skip(1));
                }
                await Task.Delay(80);
                preview=splitPreview;
                Check(stable,"neighbours stationary before release");
                if(early)Check(preview==null,"free mode no target");
                else if(blocked)Check(preview?.Action==DropAction.Blocked&&ShowsDestination(preview),"unavailable target visible");
                else Check(preview?.Action==DropAction.Swap&&ShowsDestination(preview),"swap UI present");
            }finally{
                mouse_event(4,0,0,0,0);
                if(!fast)await Task.Delay(70);
                keybd_event(0xA2,0x1D,2,0);
            }
            await Task.Delay(440);
            var result=Read();
            Log("end "+string.Join(" | ",result));
            Check(Admission.Clear(result,0)&&result.All(r=>BoundsForGesture.Contains(r)),"no overlap or clipping");
            Check(moving==0&&splitPreview==null&&Height==RibbonHeight&&Active.Count==4,"four windows retained and preview cleared");
            if(preview!=null&&!blocked)Check(preview.Indices.Select(i=>result[i]).SequenceEqual(preview.Slots),"exact preview");
            if(early||blocked)Check(result.SequenceEqual(initial),"invalid drop rolled back");
            else{
                var target=Array.FindIndex(frames,1,r=>r.Contains(x,Math.Max(450,y)));
                Check(target>0&&result[target].Y==117&&result[0].X==initial[target].X,"correct exchange");
            }
        }
        await Reset();await Drag(798,491);
        await Reset();await Drag(248,457,false,true);
        await Reset();await Drag(248,442);
        await Reset();await Drag(1540,715);
        await Reset();await Drag(800,490,true);
        await Reset(true);await Drag(815,850);
        await Reset();
        foreach(var h in ids)SetWindowLongW(h,-16,GetWindowLongW(h,-16)&~0x40000);
        await Drag(820,581,blocked:true);
        Log("COMPLETE failures="+failures);
    }
}

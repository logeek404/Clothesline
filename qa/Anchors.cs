using System.Windows;

partial class Line {
    async Task CheckAnchors(nint[] ids){
        Rect[] scene=[new(42,117,1098,1034),new(1160,117,759,498),new(1160,635,759,498)];
        Rect[] mixed=[new(650,200,520,380),new(65,200,555,720),new(1200,200,620,720),new(650,610,520,310)];
        async Task Reset(Rect[] frames){
            EndGrip();ResetMotion();Move(new(500,300));
            Active.Clear();Active.AddRange(ids[..frames.Length]);
            if(frames.Length<4)Win.ShowWindowAsync(ids[3],7);
            else if(Win.IsIconic(ids[3])){Win.Restore(ids[3]);await Task.Delay(220);}
            Draw();
            for(int i=0;i<frames.Length;i++)Win.Place(ids[i],frames[i]);
            await Task.Delay(320);
            if(!Active.Select(Win.Frame).SequenceEqual(frames))throw new Exception("fixture could not reproduce layout");
        }
        async Task Edge(int index,int hit,int dx,int dy,Rect expected,string label,bool stationary=true){
            var start=Active.Select(Win.Frame).ToArray();
            var id=ids[index];var r=start[index];
            var (x,y)=GesturePolicy.Edge(hit);
            var p=new Point(x<0?r.Left-1:x>0?r.Right+1:Math.Round(r.Left+r.Width/2),
                y<0?r.Top+1:y>0?r.Bottom+1:Math.Round(r.Top+r.Height/2));
            if(Win.ResizeHit(id,p)!=hit)throw new Exception("unexpected edge at "+p+" hit="+Win.ResizeHit(id,p));
            bool owned=false;bool steady=true;
            Log("CASE "+label+" initial "+r+" expected "+expected);
            await Pull(id,p,new Vector(dx,dy),15,_=>{
                if((Win.Cursor-p).Length>Math.Sqrt(dx*dx+dy*dy)+12)throw new Exception("mouse interrupted");
                owned|=gesture?.OwnsResize==true;
                var now=Win.Frame(id);
                if(expected.Left==r.Left)steady&=now.Left==r.Left;
                if(expected.Top==r.Top)steady&=now.Top==r.Top;
                if(expected.Right==r.Right)steady&=now.Right==r.Right;
                if(expected.Bottom==r.Bottom)steady&=now.Bottom==r.Bottom;
                if(stationary)steady&=start.Where((f,i)=>i!=index&&Win.Frame(ids[i])!=f).Count()==0;
            },190);
            await Task.Delay(220);
            var actual=Active.Select(Win.Frame).ToArray();
            Check(owned,label+" controlled grip");
            Check(steady,label+" stable throughout");
            Check(actual[index]==expected,label+" actual "+actual[index]);
            Check(moving==0&&gesture==null&&Admission.Clear(actual,0)&&actual.All(BoundsForGesture.Contains),label+" release and clearance");
            if(stationary)Check(start.Where((f,i)=>i!=index&&f!=actual[i]).Count()==0,label+" neighbours unchanged");
        }
        await Reset(scene);
        await Edge(0,11,-100,0,new(42,117,998,1034),"left");
        await Edge(0,11,100,0,scene[0],"left expand back");
        await Edge(1,10,90,0,new(1250,117,669,498),"right");
        await Edge(1,10,-90,0,scene[1],"right expand back");
        await Edge(1,15,0,-80,new(1160,117,759,418),"top");
        await Edge(1,15,0,80,scene[1],"top expand back");
        await Edge(2,12,0,75,new(1160,710,759,423),"bottom");
        await Edge(2,12,0,-75,scene[2],"bottom expand back");
        await Edge(1,16,72,-48,new(1232,117,687,450),"upper right corner");
        await Reset(scene);
        await Edge(0,11,120,0,new(42,117,1218,1034),"push right pair",false);
        Check(Win.Frame(ids[1]).Left>1260&&Win.Frame(ids[2]).Left>1260,"both neighbours pushed");
        await Edge(0,11,-120,0,scene[0],"release pressure",false);
        Check(Active.Select(Win.Frame).SequenceEqual(scene),"all three recover");
        await Reset(mixed);
        await Edge(0,11,-35,0,new(685,200,450,380),"middle symmetric");
        await Reset(mixed);
        await Edge(0,17,-30,-45,new(680,200,460,335),"corner mixed axes");
        Log("COMPLETE failures="+failures);
    }
}

using System.Diagnostics;
using System.Windows;
partial class Line {
    async Task Bench(nint[] ids){
        Log("QA ID "+Environment.ProcessId);
        var proc=Process.GetCurrentProcess();
        double Cpu()=>proc.TotalProcessorTime.TotalMilliseconds;
        await Task.Delay(1400);double cpu=Cpu();await Task.Delay(1800);
        Log($"idle for 1800ms: {Cpu()-cpu:F1} ms CPU");
        var watch=Stopwatch.StartNew();
        long alloc=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<240;i++){
            ShowDropOutline(ids[0],new Point(200+i*8,400+i*3));
            RackHint("松手放在这里",true);
        }
        Log($"preview 240 callbacks: {watch.Elapsed.TotalMilliseconds:F1}ms {(GC.GetAllocatedBytesForCurrentThread()-alloc)/1024} KiB");
        HideDrop();
        Active.AddRange(ids);cards.Clear();Draw();
        var a=ids[0];
        Rect[] start=[new(0,117,1010,1120),new(1053,117,1384,645),new(1049,774,880,512)];
        for(int pass=0;pass<4;pass++){
            ResetMotion();
            for(int i=0;i<3;i++)Win.Place(ids[i],start[i]);
            await Task.Delay(420);
            before=Win.Frame(a);moving=a;wasZoomed=false;titleDrag=false;
            var p=new Point(1011,570);
            BeginGesture(a,p);
            var g=gesture!;g.OwnsResize=true;g.X=1;
            List<int> error=[],activeError=[],mismatch=[];
            List<double> calls=[];
            int updates=0;
            double lastX=0;
            cpu=Cpu();alloc=GC.GetAllocatedBytesForCurrentThread();
            watch.Restart();
            int frames=0;
            while(watch.ElapsedMilliseconds<1800){
                double t=watch.Elapsed.TotalMilliseconds;
                double dx=Math.Round(600*(1-Math.Abs(1-t/900)));
                var driver=Win.Frame(a);
                var b=Win.Frame(ids[1]);var c=Win.Frame(ids[2]);
                if(t>100&&t<1700){
                    var expect=Collision.Resize(BoundsForGesture,start,new Vector(dx,0),dpi,g.Minimum);
                    error.Add((int)Math.Abs(b.Left-expect[1].Left));
                    activeError.Add((int)Math.Abs(driver.Width-expect[0].Width));
                    mismatch.Add((int)Math.Abs(b.Left-c.Left));
                    if(b.X!=lastX)updates++;
                }
                lastX=b.X;
                long tick=Stopwatch.GetTimestamp();
                TrackGesture(g,p+new Vector(dx,0),driver,false);frames++;
                calls.Add(Stopwatch.GetElapsedTime(tick).TotalMilliseconds);
                await Task.Delay(8);
            }
            TrackGesture(g,p,Win.Frame(a),true);moving=0;gesture=null;
            static double P95<T>(List<T> items)=>Convert.ToDouble(items.Order().ElementAt((int)(items.Count*.95)));
            Log($"pass {pass} calls {frames}, observed changes {updates}, error(px) Explorer avg={error.Average():F1} p95={P95(error):F0}, Chrome avg={activeError.Average():F1} p95={P95(activeError)}, mismatch avg={mismatch.Average():F1} p95={P95(mismatch)} callback p95={P95(calls):F2}ms cpu={Cpu()-cpu:F1}ms");
            await Task.Delay(310);
            Check(ids.Select(Win.Frame).SequenceEqual(start),"return to origin");
        }
        Log($"COMPLETE failures={failures}");
    }
}


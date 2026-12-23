using System.Windows;
partial class Line {
    async Task CheckColumns(nint chrome,nint explorer,nint sample){
        // Wait for any minimize requested before fixture isolation to settle.
        await Task.Delay(420);
        foreach(var h in new[]{chrome,explorer})
            if(Win.IsIconic(h)||Win.IsZoomed(h))Win.Restore(h);
        await Task.Delay(350);
        Win.ShowWindowAsync(sample,6);
        Active.AddRange([chrome,explorer]);
        cards.Clear();Draw();
        Check(borderHook!=0,"double-click detection running");
        Rect a=new(1160,380,790,600),b=new(0,137,888,1219);
        async Task SetUp(nint owner){
            Win.Place(chrome,a);Win.Place(explorer,b);Win.SetForegroundWindow(owner);
            await Task.Delay(530);
            Check(Win.Frame(chrome)==a&&Win.Frame(explorer)==b,"initial layout");
        }
        async Task Click(nint id,string action){
            var f=Win.Frame(id);
            var point=action=="button"?new Point(f.Right-69,f.Top+17):new Point(f.Left+570,f.Top+(action=="border"?1:17));
            var hit=Win.ResizeHit(id,point);
            Log($"{ClassName(id)} {action} at {point} hit {hit}");
            if(action=="button"&&hit!=9&&hit!=1)throw new Exception("wrong caption button");
            if(action=="caption"&&hit!=2&&hit!=1)throw new Exception("wrong title bar");
            if(action=="border"&&hit!=12&&hit!=2)throw new Exception("wrong border");
            await Pull(id,point,new(),0);
            if(action!="button")await Pull(id,point,new(),0,null,25);
            await Task.Delay(600);
        }
        foreach(var action in new[]{"caption","border","button"}){
            await SetUp(chrome);
            await Click(chrome,action);
            var expected=action=="button"?BoundsForGesture:new Rect(899,117,1661,1275);
            Check(Win.Frame(chrome)==expected,"Chrome "+action+" fill "+Win.Frame(chrome));
            Check(Win.Frame(explorer)==b,"neighbour fixed");
            await Click(chrome,action);
            Check(Win.Frame(chrome)==a&&Win.Frame(explorer)==b,"Chrome "+action+" restore "+Win.Frame(chrome));
        }
        await SetUp(explorer);
        await Click(explorer,"caption");
        Check(Win.Frame(explorer)==new Rect(0,117,1143,1275)&&Win.Frame(chrome)==a,"Explorer fill "+Win.Frame(explorer));
        await Click(explorer,"caption");
        Check(Win.Frame(explorer)==b&&Win.Frame(chrome)==a,"Explorer restore "+Win.Frame(explorer));
        Win.ShowWindowAsync(sample,9);
        await Task.Delay(280);
        var obstacle=new Rect(1020,117,980,280);
        var low=new Rect(902,520,1657,600);
        Win.Place(sample,obstacle);Win.Place(chrome,low);
        Active.Add(sample);cards.Remove(sample);Draw();
        Win.SetForegroundWindow(chrome);await Task.Delay(470);
        await Click(chrome,"caption");
        var fitted=Win.Frame(chrome);
        Check(fitted.Top>obstacle.Bottom&&fitted.Top<low.Top&&fitted.Bottom==BoundsForGesture.Bottom&&
            fitted.Left>=b.Right&&fitted.Left<=low.Left&&fitted.Right==BoundsForGesture.Right&&Win.Frame(explorer)==b&&Win.Frame(sample)==obstacle,
            "stop at upper neighbour "+fitted);
        await Click(chrome,"caption");
        Check(Win.Frame(chrome)==low&&Win.Frame(sample)==obstacle,"restore below neighbour");
        Log("COMPLETE failures="+failures);
    }
}

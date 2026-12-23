partial class Line {
    // A new Edge window may be created by an already running browser process.
    // Track windows rather than the short-lived process returned by ShellExecute.
    sealed record BrowserLaunch(string Executable,HashSet<nint> Existing,long Until);
    readonly List<BrowserLaunch> launches=[];
    readonly HashSet<nint> browserJoins=[];

    void RunTask(JumpLists.Entry task){
        if(!task.OpensBrowserWindow){task.Open();return;}
        LaunchBrowser(task.Target,task.Open);
    }
    void LaunchBrowser(string executable,Action launch){
        var old=Win.AllToplevel();
        old.UnionWith(cards);
        foreach(var desk in spaces)old.UnionWith(desk);
        var request=new BrowserLaunch(executable,old,Environment.TickCount64+10000);
        launches.Add(request);
        try{launch();}catch{
            launches.Remove(request);
            throw;
        }
        _=WatchLaunch(request);
    }
    async Task WatchLaunch(BrowserLaunch request){
        // Some background launches deliver neither a foreground nor a move event.
        // Probe briefly, then let the regular scan cover cold starts.
        foreach(int delay in new[]{100,200,400,800}){
            await Task.Delay(delay);
            if(closing||!launches.Contains(request))return;
            foreach(var h in Win.All(screen)){
                if(!request.Existing.Contains(h)&&MatchLaunch(h)==request)EnforceWorkspace(h);
                if(!launches.Contains(request))return;
            }
        }
        await Task.Delay((int)Math.Max(0,request.Until-Environment.TickCount64));
        launches.Remove(request);
    }
    BrowserLaunch? MatchLaunch(nint h){
        if(launches.Count==0||!Win.Root(h)||Win.Owner(h)!=0||Win.DialogFrame(h)||!Win.Resizable(h))return null;
        string? path=null;
        foreach(var request in launches){
            if(request.Until<=Environment.TickCount64||request.Existing.Contains(h))continue;
            path??=Launcher.Identity(Win.Pid(h)).path;
            if(string.Equals(path,request.Executable,StringComparison.OrdinalIgnoreCase))return request;
        }
        return null;
    }
    bool AdmitBrowser(nint h){
        if(MatchLaunch(h) is not {} request)return false;
        var frame=Win.IsIconic(h)?Win.Save(h).normal.Rect:Win.Frame(h);
        if(!OnPrimary(frame)||frame.Width<=0||frame.Height<=0)return false;
        if(picker!=null){launches.Remove(request);return false;}
        if(LayoutBusy){pending.Add(h);pendingTimer.Start();return true;}
        launches.Remove(request);
        foreach(var other in launches)other.Existing.Add(h);
        browserJoins.Add(h);
        companions.Remove(h);
        minimizedByUs.Remove(h);
        if(!cards.Contains(h)){RecentCard(h);Draw();}
        if(Active.Count==4)PutAway(h);
        AddCard(h);
        return true;
    }
}

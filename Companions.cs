// Owned Win32 windows are already excluded by Win.Eligible. Some applications
// use unowned, minimizable top-level windows for viewers and dialogs instead.
partial class Line {
    sealed record Companion(nint Parent,uint Pid,bool Parked=false);
    readonly Dictionary<nint,Companion> companions=[];

    static bool WeChatMain(string app,string title)=>
        (app.Equals("Weixin",StringComparison.OrdinalIgnoreCase)||
         app.Equals("WeChat",StringComparison.OrdinalIgnoreCase))&&
        title.Trim() is "微信" or "WeChat" or "Weixin" or "WeChat (Weixin)";

    nint CompanionParent(nint h,uint pid){
        // A shared executable or PID alone is not sufficient. In particular,
        // independent browser windows must still be available as separate tiles.
        foreach(var parent in Active){
            if(Win.Pid(parent)!=pid||!Win.IsWindowAlive(parent)||Win.IsIconic(parent)||
                !OnPrimary(Win.Frame(parent)))continue;
            if(Win.DialogFrame(h)||!Win.IsWindowEnabled(parent)||
                (Win.Popup(h)&&!Win.Popup(parent)))return parent;
            if(WeChatMain(Win.AppName(parent),Win.Title(parent)))return parent;
        }
        return 0;
    }
    bool ValidCompanion(nint h,Companion link)=>Win.Pid(h)==link.Pid&&Win.IsWindowAlive(h)&&
        Win.Pid(link.Parent)==link.Pid&&Win.IsWindowAlive(link.Parent);

    bool IsCompanion(nint h,bool openingCard=false){
        if(!isolation||h==0||spaces.Any(group=>group.Contains(h)))return false;
        if(browserJoins.Contains(h)||MatchLaunch(h)!=null)return false;
        var owner=Win.Owner(h);
        if(owner!=0)return Active.Contains(owner);
        if(companions.TryGetValue(h,out var link)){
            if(ValidCompanion(h,link)){
                if(Active.Contains(link.Parent)&&!Win.IsIconic(link.Parent)&&OnPrimary(Win.Frame(link.Parent))&&
                    (openingCard||!Win.IsIconic(h)||link.Parked))
                    return true;
                if(link.Parked&&spaces.Any(group=>group.Contains(link.Parent))&&Win.IsIconic(h))return true;
            }
            companions.Remove(h);
        }
        if(Active.Count==0||!Win.IsWindowAlive(h)||
            (!openingCard&&(Win.IsIconic(h)||!OnPrimary(Win.Frame(h)))))return false;
        var pid=Win.Pid(h);
        if(pid==0)return false;
        var parent=CompanionParent(h,pid);
        if(parent==0)return false;
        companions[h]=new(parent,pid);
        return true;
    }

    void ParkCompanions(nint parent,bool switching){
        foreach(var (h,link) in companions.ToArray()){
            if(link.Parent!=parent)continue;
            companions.Remove(h);
            if(!ValidCompanion(h,link)||Win.IsIconic(h))continue;
            if(switching)companions[h]=link with {Parked=true};
            PutAway(h);
        }
    }
    void RevealCompanions(){
        foreach(var (h,link) in companions.ToArray()){
            if(!link.Parked||!Active.Contains(link.Parent)||!ValidCompanion(h,link)||
                Win.IsIconic(link.Parent))continue;
            companions[h]=link with {Parked=false};
            minimizedByUs.Remove(h);
            if(Win.IsIconic(h))Win.ShowWindowAsync(h,4);
        }
    }
}

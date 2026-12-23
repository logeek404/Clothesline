using System.Windows;

partial class Line {
    bool isolation=true,initialSweep=true;
    readonly Dictionary<nint,long> minimizedByUs=[];
    void PutAway(nint h){
        if(Win.IsIconic(h)||!Win.IsWindowAlive(h))return;
        if(minimizedByUs.TryGetValue(h,out var until)&&Environment.TickCount64<until)return;
        Remember(h);
        if(!Win.IsZoomed(h))hungFrames[h]=Win.Frame(h);
        minimizedByUs[h]=Environment.TickCount64+650;
        Win.ShowWindowAsync(h,7); // Minimize without selecting a different application.
    }
    void EnforceWorkspace(nint h){
        if(!isolation||closing||h==moving||drag!=0||opening.Contains(h)||joining.Contains(h)||restoringWindows.Contains(h))return;
        if(launches.Count!=0&&!spaces.Any(s=>s.Contains(h))&&AdmitBrowser(h))return;
        if(IsCompanion(h)){
            if(cards.Remove(h))Draw();
            return;
        }
        if(Win.IsIconic(h)){
            minimizedByUs.Remove(h);
            return;
        }
        var frame=Win.Frame(h);
        if(!OnPrimary(frame)||frame.Width<=0||frame.Height<=0)return;
        if(Active.Contains(h)){Protect(h);return;}
        if(minimizedByUs.TryGetValue(h,out var until)&&Environment.TickCount64<until)return;
        int owner=Array.FindIndex(spaces,s=>s.Contains(h));
        bool foreground=h==Win.GetForegroundWindow();
#if LIVE_CHECK
        if(isolationCheck)Log($"visibility h={h} owner={owner} foreground={foreground} startup={initialSweep} picker={picker!=null}");
#endif
        if(!initialSweep&&foreground&&picker==null){
            if(LayoutBusy||transitioning){
                // The foreground event can arrive while a title-bar fill is settling.
                if(transitioning||joining.Count>0||restoringWindows.Count>0||switchingDesk){pending.Add(h);pendingTimer.Start();}
                return;
            }
            if(Active.Count==4){
                if(owner<0){RecentCard(h);Draw();}
                PutAway(h);
                AddCard(h);
                return;
            }
            if(owner>=0){
                Switch(owner,h);
                return;
            }
            if(!cards.Contains(h))cards.Add(h);
            if(Active.Count==0){
                Remember(h);
                cards.Remove(h);parked.Remove(h);
                Active.Add(h);positions[h]=frame;
                Draw();Protect(h);
            }else AddCard(h);
            return;
        }
        if(owner<0&&!cards.Contains(h)){
            cards.Add(h);Draw();
        }
        PutAway(h);
    }
}

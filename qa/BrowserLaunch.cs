using System.Windows;
using System.Windows.Interop;
using System.IO;

partial class Line {
    async Task CheckBrowserLaunch(){
        var samples=new List<Window>();
        string exe=Environment.ProcessPath!;
        nint New(bool minimized=false){
            var w=new Window{Title="Window "+samples.Count,Width=840,Height=550,Left=380,Top=170,
                ShowActivated=false,WindowState=minimized?WindowState.Minimized:WindowState.Normal};
            w.SourceInitialized+=(_,_)=>{
                var hwnd=new WindowInteropHelper(w).Handle;
                SetWindowLongW(hwnd,-16,GetWindowLongW(hwnd,-16)&~0x20000);
            };
            samples.Add(w);w.Show();
            var id=new WindowInteropHelper(w).Handle;
            testHandles.Add(id);return id;
        }
        try{
            isolation=true;initialSweep=true;
            var old=New();Refresh();await Task.Delay(650);
            Check(Win.IsIconic(old)&&cards.Contains(old),"old window on rope");
            var background=New();
            EnforceWorkspace(background);await Task.Delay(260);
            Check(Win.IsIconic(background)&&cards.Contains(background),"unrequested background window stays on rope");
            nint first=0;
            LaunchBrowser(exe,()=>first=New());
            Check(Win.GetForegroundWindow()!=first,"new window never had foreground");
            Check(MatchLaunch(old)==null&&MatchLaunch(background)==null,"same-process old windows excluded");
            pending.Add(first);FlushPending();await Task.Delay(680);
            Check(Active.SequenceEqual(new[]{first})&&!Win.IsIconic(first)&&!cards.Contains(first),"nonforeground admission on empty desk");
            Check(launches.Count==0&&browserJoins.Count==0,"request consumed");
            nint second=0;
            LaunchBrowser(exe,()=>second=New(true));
            Refresh();await Task.Delay(670);
            Check(Active.Count==2&&Active.Contains(second)&&!Win.IsIconic(second),"initially minimized newcomer restored on scan");
            nint third=0,fourth=0;
            LaunchBrowser(exe,()=>{});LaunchBrowser(exe,()=>{});
            third=New();fourth=New();
            EnforceWorkspace(third);EnforceWorkspace(third);EnforceWorkspace(fourth);
            await Task.Delay(1700);
            Check(Active.Count==4&&Active.Contains(third)&&Active.Contains(fourth)&&launches.Count==0,"two rapid new windows exactly once");
            Check(Active.All(h=>!Win.IsIconic(h))&&Admission.Clear(Active.Select(Win.Frame).ToArray(),1),"four visible with no overlap");
            var baseline=Active.Select(Win.Frame).ToArray();
            nint fifth=0;LaunchBrowser(exe,()=>fifth=New());
            await Task.Delay(850);
            Check(picker!=null&&pickerTarget==fifth&&Win.IsIconic(fifth)&&cards.Contains(fifth),"full desk opens replacement picker for newcomer");
            picker?.Close();await Task.Delay(540);Refresh();
            Check(picker==null&&Active.Select(Win.Frame).SequenceEqual(baseline)&&Win.IsIconic(fifth),"cancel leaves the original four intact");
            Check(Win.IsIconic(old)&&Win.IsIconic(background),"no wrong window restored");
            LaunchBrowser("not-the-same.exe",()=>{});
            var unrelated=New();
            Check(MatchLaunch(unrelated)==null,"different browser ignored");
            launches.Clear();
            try{LaunchBrowser(exe,()=>throw new IOException("test"));}catch(IOException){}
            Check(launches.Count==0,"failed launch cleaned up");
            LaunchBrowser(exe,()=>{});
            launches[0]=launches[0] with {Until=Environment.TickCount64-1};
            Check(MatchLaunch(New())==null,"expired launch ignored");
            await SwitchTo(1);
            Check(launches.Count==0,"desktop change clears stale launch");
            Check(new JumpLists.Entry("任务","New","msedge.exe",["--edge-jumplist-new-window"]).OpensBrowserWindow&&
                new JumpLists.Entry("任务","Private","msedge.exe",["--inprivate"]).OpensBrowserWindow&&
                new JumpLists.Entry("任务","New","chrome.exe",["--new-window"]).OpensBrowserWindow&&
                !new JumpLists.Entry("Recent","Link","msedge.exe",["https://example.org"]).OpensBrowserWindow&&
                !new JumpLists.Entry("任务","Play","Spotify.exe",["--uri=spotify:track:123"]).OpensBrowserWindow,
                "browser tasks only");
            Log("COMPLETE failures="+failures);
        }finally{
            foreach(var w in samples)w.Close();
        }
    }

}

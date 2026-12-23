using System.Windows;
using System.Windows.Interop;

partial class Line {
    async Task CheckDeskKeys(nint[] ids){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(800);
        bool fallback=System.Diagnostics.Process.GetProcessesByName("Clothesline").Length>0;
        Check((fallback||hBound&&lBound)&&!jBound&&!kBound,"empty desk key scope");
        if(!fallback&&(!hBound||!lBound))throw new Exception($"shortcut collision: H={hBound} L={lBound}");
        var (a,b,c)=(ids[0],ids[1],ids[2]);
        controls!.Topmost=true;
        var panel=new WindowInteropHelper(controls).Handle;
        bool TestFocus()=>Win.GetForegroundWindow()==panel||ids.Contains(Win.GetForegroundWindow());
        async Task FocusTest(){
            if(TestFocus())return;
            OpenControls();await Task.Delay(150);
            var point=Win.Frame(panel).Location+new Vector(70,78);
            Move(point);await Task.Delay(110);
            if(Win.PrimaryDown||(Win.Cursor-point).Length>3||Win.RootAt(point)!=panel)
                throw new Exception("test controls obscured");
            mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);await Task.Delay(130);
        }
        void Key(char key){
            if(!TestFocus()||Win.PrimaryDown||new[]{16,17,18,27,91,92,(int)key}.Any(k=>Win.GetAsyncKeyState(k)<0))
                throw new Exception("input in use");
            // Another instance may already own J/K. Exercise the test HWND's
            // WM_HOTKEY handler without moving the user's windows in that case.
            if((key=='J'&&!jBound)||(key=='K'&&!kBound)||(key=='H'&&!hBound)||(key=='L'&&!lBound)){
                Log("test WM_HOTKEY only "+key);
                PostMessageW(keyWindow,0x312,key switch{'J'=>NextKey,'K'=>PreviousKey,'H'=>LeftDeskKey,_=>RightDeskKey},0);return;
            }
            Log("system key "+key);
            try{
                keybd_event(17,0,0,0);keybd_event(16,0,0,0);keybd_event((byte)key,0,0,0);
            }finally{
                keybd_event((byte)key,0,2,0);keybd_event(16,0,2,0);keybd_event(17,0,2,0);
            }
        }
        async Task Go(string keys,int expected,params nint[] visible){
            await FocusTest();
            foreach(char key in keys)Key(key);
            await Task.Delay(670);
            Check(current==expected&&!switchingDesk&&Active.SequenceEqual(visible)&&(fallback||hBound&&lBound),
                keys+" desk "+(current+1)+" expected "+(expected+1));
            Check(ids.All(h=>Win.IsIconic(h)!=visible.Contains(h)),keys+" visibility");
        }
        await Go("H",3);
        await Go("L",0);
        AddCard(a);await Task.Delay(550);
        AddCard(b);await Task.Delay(550);
        ArrangeGroup();await Task.Delay(340);
        var ra=Win.Frame(a);var rb=Win.Frame(b);
        Check(ra.Right<rb.Left,"pair established");
        await FocusTest();Key('J');await Task.Delay(660);
        Check(Win.Frame(a)==rb&&Win.Frame(b)==ra&&current==0,"J rotates windows on same desk");
        await FocusTest();Key('K');await Task.Delay(660);
        Check(Win.Frame(a)==ra&&Win.Frame(b)==rb&&current==0,"K restores windows on same desk");
        await Go("L",1);
        Check(!jBound&&!kBound,"empty desk releases J/K only");
        AddCard(c);await Task.Delay(600);
        var rc=Win.Frame(c);
        await Go("H",0,a,b);
        Check(Win.Frame(a)==ra&&Win.Frame(b)==rb,"two-window layout restored");
        await Go("L",1,c);
        Check(Win.Frame(c)==rc,"single window restored");
        await Go("LL",3);
        await Go("L",0,a,b);
        await Go("HL",0,a,b);
        await Go("LLL",3);
        await Go("HH",1,c);
        await Go("H",0,a,b);
        await Task.Delay(1600);
        Check(Win.Frame(a)==ra&&Win.Frame(b)==rb&&spaces[1].SequenceEqual(new[]{c})&&
            Win.IsIconic(c)&&cards.Count==2,"preserved groups, cards and geometry through refresh");
        Log("COMPLETE failures="+failures);
    }
}

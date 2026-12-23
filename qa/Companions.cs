using System.Windows;
using System.Windows.Interop;

partial class Line {
    async Task CheckCompanions(nint[] ids){
        isolation=true;initialSweep=true;Refresh();Draw();
        await Task.Delay(800);
        var demo=new List<Window>();
        nint Open(string title,Window? owner=null,bool popup=false){
            var w=new Window{Title=title,Left=425,Top=250,Width=770,Height=545,
                WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false};
            if(owner!=null)w.Owner=owner;
            w.SourceInitialized+=(_,_)=>{
                var id=new WindowInteropHelper(w).Handle;
                int style=GetWindowLongW(id,-16)&~0x20000;
                if(popup)style|=unchecked((int)0x80000000);
                SetWindowLongW(id,-16,style);
            };
            demo.Add(w);w.Show();
            var h=new WindowInteropHelper(w).Handle;
            testHandles.Add(h);return h;
        }
        try{
            var main=Open("微信",popup:true);
            var app="Weixin";
            Win.TestAppName=h=>Win.Pid(h)==Environment.ProcessId?app:null;
            cards.Add(main);AddCard(main);await Task.Delay(650);
            Check(Active.SequenceEqual(new[]{main})&&!Win.IsIconic(main),"parent active");
            var native=Open("Owned dialog",demo[0]);
            Refresh();await Task.Delay(150);
            Check(Win.Owner(native)==main&&!cards.Contains(native)&&!Win.IsIconic(native),"OS owned window stays independent");
            demo[^1].Close();
            var photo=Open("Viewer 1",popup:true);
            Check(Win.Pid(photo)==Win.Pid(main)&&Win.Owner(photo)==0&&Win.Popup(photo)&&Win.Popup(main),
                "unowned popup pair in one process");
            var alone=Win.Frame(main);
            EnforceWorkspace(photo);Refresh();await Task.Delay(350);
            Check(Active.Count==1&&Win.Frame(main)==alone&&!Win.IsIconic(photo)&&!cards.Contains(photo)&&
                companions.GetValueOrDefault(photo)?.Parent==main,"no admission at 1/4");
            demo[^1].Close();Refresh();
            Check(!companions.ContainsKey(photo),"destroyed viewer forgotten");
            foreach(var id in ids[..3]){AddCard(id);await Task.Delay(550);}
            var four=Active.ToArray();var baseline=four.Select(Win.Frame).ToArray();
            bool Stable()=>picker==null&&Active.SequenceEqual(four)&&four.Select(Win.Frame).SequenceEqual(baseline)&&
                four.All(h=>!Win.IsIconic(h))&&pendingRefill.Count==0;
            Check(four.Length==4&&Admission.Clear(baseline,1),"full desk");
            var a=Open("Viewer 2",popup:true);var b=Open("Viewer 3",popup:true);
            Win.SetForegroundWindow(a);pending.Add(a);FlushPending();Refresh();
            await Task.Delay(1750);
            Check(Stable()&&new[]{a,b}.All(h=>companions.ContainsKey(h)&&!Win.IsIconic(h)&&!cards.Contains(h)),
                "two floating viewers, no picker after foreground and periodic scan");
            var overlap=new Rect(280,290,910,583);
            Win.Place(a,overlap);await Task.Delay(330);Refresh();
            Check(Stable()&&Win.Frame(a)==overlap&&baseline.Any(r=>r.IntersectsWith(overlap)),
                "intentional overlap allowed, no neighbour moved");
            Win.ShowWindowAsync(b,7);await Task.Delay(220);Refresh();
            Check(Stable()&&cards.Contains(b)&&!companions.ContainsKey(b),"manual minimize leaves layout alone");
            AddCard(b);await Task.Delay(450);
            Check(Stable()&&!Win.IsIconic(b)&&!cards.Contains(b),"reopen viewer from rope on full desk");
            await SwitchTo(1,0);await Task.Delay(420);Refresh();
            Check(Active.Count==0&&Win.IsIconic(a)&&Win.IsIconic(b)&&!cards.Contains(a)&&!cards.Contains(b),
                "viewers follow parent out");
            await SwitchTo(0,0);await Task.Delay(430);Refresh();
            Check(Stable()&&!Win.IsIconic(a)&&!Win.IsIconic(b),"viewers follow parent back");
            demo[^1].Close();demo[^2].Close();await Task.Delay(370);Refresh();
            Check(Stable()&&!companions.ContainsKey(a)&&!companions.ContainsKey(b),"closing both leaves four exact frames");
            app="msedge";
            var independent=Open("Independent browser",popup:true);
            Check(!IsCompanion(independent),"shared browser PID and popup style do not imply ownership");
            cards.Add(independent);AddCard(independent);await Task.Delay(380);
            Check(picker!=null&&pickerTarget==independent&&four.Select(Win.Frame).SequenceEqual(baseline),
                "independent fifth window still asks for replacement");
            picker?.Close();demo[^1].Close();
            Check(!IsCompanion(ids[3],true),"different PID still independent");
            app="Weixin";
            var next=Open("Viewer 4",popup:true);
            Refresh();await Task.Delay(250);
            Check(Stable()&&companions.ContainsKey(next),"new viewer after closing previous ones");
            Hang(main);await Task.Delay(750);Refresh();
            Check(!Active.Contains(main)&&Win.IsIconic(next)&&!companions.ContainsKey(next)&&
                !IsCompanion(next,true),"no exemption once main is parked");
            Log("COMPLETE failures="+failures);
        }finally{
            Win.TestAppName=null;
            foreach(var w in demo.AsEnumerable().Reverse())if(w.IsVisible)w.Close();
        }
    }
}

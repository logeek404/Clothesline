using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

partial class Line {
    async void RunTests(){
        List<Window> samples=[];
        try{
            if(Environment.GetCommandLineArgs().Contains("--shell-probe")){
                Title="Clothesline V23 Rope";
                controls!.Title="Clothesline V23 Panel";
                Draw();
                await Task.Delay(8000);
                return;
            }
            if(controls is not {ShowInTaskbar:true,WindowState:WindowState.Minimized,Icon:not null}
                ||tray is not {Visible:true,Icon:not null})throw new Exception("taskbar or tray");
            OpenControls();
            await Task.Delay(120);
            if(controls.WindowState!=WindowState.Normal||!controls.IsVisible)throw new Exception("control panel");
            controls.Close();
            if(controls.WindowState!=WindowState.Minimized||taskbar==null||
               (GetWindowLongW(panelHandle,-20)&0x40080)!=0x80)throw new Exception("tool window");
            void CheckOverlay(){
                int style=GetWindowLongW(new WindowInteropHelper(this).Handle,-20);
                if((style&0x08040080)!=0x08000080)throw new Exception($"overlay style {style:X}");
            }
            CheckOverlay();
            ToggleLine();
            if(!fold||controls.WindowState!=WindowState.Minimized)throw new Exception("fold");
            ToggleLine();
            var probe=Win.SetWinEventHook(10,11,0,handler,0,0,2);
            if(probe==0||!Win.UnhookWinEvent(probe))throw new Exception("WinEvent hook");
            foreach(double scale in new[]{1,1.25,1.5,2}){
                double width=2560/scale;
                int count=Layout.RecentCapacity(width);
                var ids=Enumerable.Range(1,count).Select(i=>(nint)i).ToArray();
                var anchors=new Dictionary<nint,(double,long)>();
                var random=new Random(23);
                for(int i=0;i<100;i++){
                    anchors[ids[i%count]]=(random.NextDouble()*width,i+1);
                    var xs=Layout.Centers(ids,width,anchors).Values.Order().ToArray();
                    if(xs.Length!=count||xs[0]<width/2+177||xs[^1]>width-97
                        ||xs.Zip(xs.Skip(1)).Any(pair=>pair.Second-pair.First<112))throw new Exception($"card spacing {scale} {i} {string.Join(",",xs)}");
                }
                var small=Layout.Single(area,"Weixin",new Size(900,700),scale);
                var large=Layout.Single(area,"chrome",new Size(900,700),scale);
                if(small.Width>=large.Width||large.Height>=area.Height||Math.Abs(large.Left+large.Right-area.Left-area.Right)>1)
                    throw new Exception("app size");
                var limited=Layout.Below(new Rect(30,0,800,900),117*scale);
                if(limited.Y!=117*scale||limited.Bottom!=900)throw new Exception("resize limit");
                for(int n=1;n<=4;n++){
                    var slots=Layout.Pack(area,n,scale);
                    if(slots.Length!=n||slots.Any(r=>!area.Contains(r))||slots.Any(r=>slots.Any(s=>s!=r&&r.IntersectsWith(s))))throw new Exception("pack");
                }
            }
            var pair=Layout.Pack(area,2,dpi);var resized=pair[0];resized.Width+=90;
            var fit=Layout.Fit(pair[0],resized,pair[1],dpi,true);
            if(fit.Size!=pair[1].Size||Math.Abs(fit.Left-resized.Right-Layout.Gap(resized,dpi))>.1)throw new Exception("gap");
            var tight=new Rect(0,0,1100,700);
            var pairPlan=Admission.Plan(tight,[new(0,0,950,600),new(0,0,800,590)],[new(280,160),new(280,160)],1);
            if(pairPlan==null||!Admission.Clear(pairPlan,8)||!pairPlan.All(r=>tight.Contains(r)))throw new Exception("join");
            foreach(var title in new[]{"速记","项目计划","工作日历","收件箱","文档","资料库"}){
                var w=new Window{Title=title,ShowActivated=false,ShowInTaskbar=false,Width=360,Height=210,Left=300,Top=350};
                samples.Add(w);w.Show();cards.Add(new WindowInteropHelper(w).Handle);
            }
            Draw();await Task.Delay(120);
            var bmp=new RenderTargetBitmap((int)Width,120,96,96,PixelFormats.Pbgra32);
            bmp.Render(canvas);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create("check.png"))png.Save(f);
            var first=cards[0];
            var initial=Win.Frame(first);
            Win.Place(first,new Rect(49,37,initial.Width,initial.Height));
            await Task.Delay(80);
            Protect(first);
            await Task.Delay(340);
            var pushed=Win.Frame(first);
            if(Active.Count!=0||Math.Abs(pushed.Top-area.Top)>2||Math.Abs(pushed.Height-initial.Height)>3)
                throw new Exception($"unassigned window {pushed}");
            samples[0].WindowState=WindowState.Maximized;
            await Task.Delay(100);
            AddCard(first);await Task.Delay(180);
            var actual=Win.Frame(first);
            if(Math.Abs(actual.Top+actual.Bottom-area.Top-area.Bottom)>6||actual.Height>=area.Height)throw new Exception("single");
            moving=first;before=actual;titleDrag=false;
            Win.Place(first,new Rect(actual.Left,15,actual.Width,actual.Bottom-15));
            await Task.Delay(80);
            CheckDrop();
            OnEvent(0,11,first,0,0,0,0);
            await Task.Delay(100);
            var constrained=Win.Frame(first);
            if(Math.Abs(constrained.Top-area.Top)>2||Math.Abs(constrained.Bottom-actual.Bottom)>3)
                throw new Exception($"native resize release {constrained} {actual}");
            if(!sizes.ContainsKey(first))throw new Exception("remember size");
            Hang(first,x:Width*.23);await Task.Delay(180);
            AddCard(first);await Task.Delay(220);
            if(Math.Abs(Win.Frame(first).Height-constrained.Height)>3)throw new Exception("custom height");
            for(int i=1;i<4;i++){
                var existing=Active.ToDictionary(h=>h,h=>Win.Frame(h));
                var next=cards[0];
                var incoming=Win.Frame(next);
                if(i==1){Hang(next);await Task.Delay(180);}
                AddCard(next);
                await Task.Delay(230);
                if(!Admission.Clear(Active.Select(Win.Frame).ToArray(),1))throw new Exception($"overlap {i}");
                if(i==1&&existing[first].Right+30+incoming.Width<screen.Width&&
                    (Win.Frame(first)!=existing[first]||Win.Frame(next).Size!=incoming.Size))throw new Exception("unused space");
            }
            await Task.Delay(250);
            AddCard(cards[0]);
            if(Active.Count!=4||Math.Abs(Win.Frame(first).Width-positions[first].Width)>5)throw new Exception("four");
            Switch(1);await Task.Delay(250);
            if(!Win.IsIconic(first))throw new Exception("minimize");
            Switch(0);await Task.Delay(350);
            CheckOverlay();
            if(Win.IsIconic(first))throw new Exception("restore");
            Hang(first,x:Width-219);await Task.Delay(250);
            if(Math.Abs(Canvas.GetLeft(labels[first].card)+51-(Width-219))>1||Active.Count!=3||!Win.IsIconic(first))throw new Exception("hang");
            Draw();
            if(Math.Abs(Canvas.GetLeft(labels[first].card)+51-(Width-219))>1)throw new Exception("redraw");
            File.WriteAllText("result.log","PASS");
        }catch(Exception ex){File.WriteAllText("result.log",ex.ToString());}
        finally{foreach(var w in samples)w.Close();Close();}
    }
}



using System.Windows;

partial class Line {
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetWindowPos")]
    static extern bool RaiseTestBrowser(nint h,nint after,int x,int y,int width,int height,uint flags);
    async Task CheckSplit(nint[] ids){
        Rect[] initial=[new(12,752,914,400),new(75,117,851,619),new(942,117,978,606),new(942,744,978,408)];
        Rect[] Frames()=>ids.Select(Win.Frame).ToArray();
        async Task Reset(Rect[] layout){
            ResetMotion();
            for(int i=0;i<layout.Length;i++)Win.Place(ids[i],layout[i]);
            if(cornerChrome&&testHandles.Contains(ids[0])&&Win.AppName(ids[0])=="chrome")
                RaiseTestBrowser(ids[0],-1,0,0,0,0,0x13);
            Win.SetForegroundWindow(ids[0]);await Task.Delay(410);
            Log("before "+string.Join(" | ",Frames()));
        }
        async Task<LocalSplit?> DragTo(Point end,bool releaseEarly=false){
            var baseline=Frames();
            var start=new Point(baseline[0].Left+(cornerChrome?325:175),baseline[0].Top+16);
            if(cornerChrome&&Win.ResizeHit(ids[0],start)!=2)throw new Exception("not Chrome title bar");
            if(Win.RootAt(start)!=ids[0]||Win.ControlDown||Win.PrimaryDown)throw new Exception("test input unavailable");
            bool held=true,stable=true;
            bool showedVacancy=false,highlight=false;
            LocalSplit? preview=null;
            keybd_event(0xA2,0x1D,0,0);
            try{
                await Pull(ids[0],start,end-start,30,i=>{
                    if(releaseEarly&&i==17){keybd_event(0xA2,0x1D,2,0);held=false;}
                    stable&=Frames().Skip(1).SequenceEqual(baseline.Skip(1));
                    preview=splitPreview;
                    if(cornerCheck){
                        showedVacancy|=dropGuides.Any(box=>box.IsVisible&&box.Hint.Kind==DropKind.Free);
                        highlight|=preview?.Action==DropAction.Vacancy&&ShowsDestination(preview);
                    }
                });
            }finally{if(held)keybd_event(0xA2,0x1D,2,0);}
            await Task.Delay(320);
            Check(stable,"stationary until release");
            if(cornerCheck){
                Check(showedVacancy&&highlight,"text-free vacancy and 20 percent white selection");
                Check(GuidesCleared(),"overlay removed");
            }
            Log("after "+string.Join(" | ",Frames()));
            if(preview!=null)Check(preview.Indices.Select(i=>Win.Frame(ids[i])).SequenceEqual(preview.Slots),"preview matches");
            return preview;
        }
        if(cornerCheck){
            Rect[] scene=[new(470,117,521,1275),new(0,117,461,1275),new(1003,117,835,1275),new(1849,117,685,779)];
            if(Win.IsZoomed(ids[0])||Win.IsIconic(ids[0])){Win.Restore(ids[0]);await Task.Delay(250);}
            await Reset(scene);
            Check(Frames().SequenceEqual(scene),"screenshot layout");
            var target=await DragTo(new Point(1640+(cornerChrome?325:175),943));
            Check(target?.Indices.Length==1&&target.Indices[0]==0,"only driver in preview");
            Check(Frames()[0]==new Rect(1848,906,712,486),"bottom-right gap");
            Check(Frames().Skip(1).SequenceEqual(scene.Skip(1)),"other three unchanged");
            await Reset(scene);
            var again=await DragTo(new Point(2090,954));
            Check(again?.Indices.Length==1&&Frames()[0]==new Rect(1848,906,712,486),"direct pointer in gap");
            Check(Frames().Skip(1).SequenceEqual(scene.Skip(1)),"others unchanged after second drop");
            Log("COMPLETE failures="+failures);
            return;
        }
        await Reset(initial);
        var pre=await DragTo(new(908,470));
        var cols=Frames();
        Check(pre?.Columns==true&&cols[0].Left>cols[1].Right&&cols[1].Height==cols[0].Height,"two columns");
        Check(cols[2]==initial[2]&&cols[3]==initial[3],"right side fixed");
        if(pre!=null){
            var reverse=await DragTo(new(250,1070));
            var rows=Frames();
            Check(reverse?.Columns==false&&rows[0].Top>rows[1].Bottom&&rows[2]==initial[2]&&rows[3]==initial[3],"back to rows");
        }
        await Reset(initial);
        var free=await DragTo(new(924,470),true);
        Check(free==null&&Frames().Skip(1).SequenceEqual(initial.Skip(1)),"release Ctrl for free move");
        await Reset(initial);
        var rope=await DragTo(new(600,48));
        Check(rope==null&&!Active.Contains(ids[0])&&Win.IsIconic(ids[0])&&Frames().Skip(1).SequenceEqual(initial.Skip(1)),"rope takes priority");
        Win.Restore(ids[0]);await Task.Delay(260);
        Active.Remove(ids[3]);Win.ShowWindowAsync(ids[3],6);
        Active.Add(ids[0]);cards.Remove(ids[0]);Draw();
        await Reset([new(0,150,600,820),new(616,150,624,820),new(1256,150,660,820)]);
        var row=await DragTo(new(1248,505));
        var order=Frames();
        Check(row?.Indices.Length==3&&order[1].Right<order[0].Left&&order[0].Right<order[2].Left,"three columns");
        Log("COMPLETE failures="+failures);
    }
}

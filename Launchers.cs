using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class Line {
    Launcher[] launchers=[];
    byte[]? pinData;
    bool loadingPins,pinsRedraw;
    readonly Dictionary<uint,(string? path,string? appId)> identities=[];
    readonly List<string> extraOrder=[];
    sealed record AppGroup(Launcher App,List<nint> Windows);
    long nextPinScan;

    void RefreshLaunchers(){
#if LIVE_CHECK
        if(liveCheck&&!launcherCheck)return;
#endif
        if(closing||loadingPins||drag!=0||moving!=0||hot)return;
        if(pinsRedraw){pinsRedraw=false;Draw();}
        if(Environment.TickCount64<nextPinScan)return;
        nextPinScan=Environment.TickCount64+3000;
        byte[]? bytes;
        try{bytes=TaskbarPins.Read();}
        catch(Exception ex) when(ex is UnauthorizedAccessException or System.IO.IOException or System.Security.SecurityException){return;}
        if(bytes==null||bytes.AsSpan().SequenceEqual(pinData))return;
        loadingPins=true;
        // Shell icon extraction and shortcut resolution can block Explorer.
        // Keep both off the thread responsible for window movement and hooks.
        var worker=new Thread(()=>{
            Launcher[]? updated=null;
            try{updated=TaskbarPins.Resolve(bytes);}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(()=>{
                loadingPins=false;
                if(closing||updated==null)return;
                pinData=bytes;launchers=updated;
                if(drag!=0||moving!=0||hot||transitioning)pinsRedraw=true;
                else Draw();
            });
        }){IsBackground=true,Name="Clothesline taskbar icons"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    List<AppGroup> AppGroups(){
        var result=launchers.Select(a=>new AppGroup(a,[])).ToList();
        var extra=new Dictionary<string,AppGroup>(StringComparer.OrdinalIgnoreCase);
        HashSet<uint> alive=[];
        foreach(var h in cards.Concat(spaces.SelectMany(s=>s)).Distinct().OrderByDescending(id=>visits.GetValueOrDefault(id))){
            uint pid=Win.Pid(h);
            if(pid==0||!Win.IsWindowAlive(h))continue;
            alive.Add(pid);
            if(!identities.TryGetValue(pid,out var key))identities[pid]=key=Launcher.Identity(pid);
            var group=result.FirstOrDefault(g=>
                key.path!=null&&string.Equals(g.App.Executable,key.path,StringComparison.OrdinalIgnoreCase)||
                key.appId!=null&&string.Equals(g.App.Target,key.appId,StringComparison.OrdinalIgnoreCase));
            if(group==null){
                string identity=key.appId??key.path??("pid:"+pid);
                if(!extra.TryGetValue(identity,out group)){
                    var name=System.IO.Path.GetFileNameWithoutExtension(key.path);
                    if(string.IsNullOrWhiteSpace(name))name=Win.AppName(h);
                    if(string.IsNullOrWhiteSpace(name))name=Win.Title(h);
                    if(string.IsNullOrWhiteSpace(name))name="应用";
                    if(!icons.TryGetValue(h,out var icon))icons[h]=icon=Win.Icon(h)??TaskbarPins.Image(null,key.path);
                    group=new AppGroup(new Launcher(name,"",key.path,icon as System.Windows.Media.Imaging.BitmapSource),[]);
                    extra[identity]=group;
                    if(!extraOrder.Contains(identity,StringComparer.OrdinalIgnoreCase))extraOrder.Add(identity);
                }
            }
            group.Windows.Add(h);
            if(group.App.Icon!=null&&icons.GetValueOrDefault(h)==null)icons[h]=group.App.Icon;
        }
        foreach(var pid in identities.Keys.Except(alive).ToArray())identities.Remove(pid);
        extraOrder.RemoveAll(key=>!extra.ContainsKey(key));
        result.AddRange(extraOrder.Select(key=>extra[key]));
        return result;
    }
    // Keep the application icon even when all its windows are on desks.
    // Only unassigned cards are available to pull off the rope.
    nint[] Waiting(AppGroup group)=>group.Windows.Where(h=>cards.Contains(h)&&Win.IsWindowAlive(h))
        .OrderByDescending(h=>visits.GetValueOrDefault(h)).ToArray();
    void OpenLauncher(AppGroup group,Grid icon){
        if(closing||drag!=0||moving!=0||picker!=null||editor!=null)return;
        menuTicket++;loadingMenu=false;
        if(launcherMenu!=null)launcherMenu.IsOpen=false;
        var app=group.App;
        var waiting=Waiting(group);
        if(waiting.Length>1){ShowPreviews(group,icon);return;}
        HidePreviews();
        if(waiting.Length==1){PullWindow(icon,waiting[0]);return;}
        var existing=group.Windows.Where(Win.IsWindowAlive).OrderByDescending(Active.Contains)
            .ThenByDescending(h=>visits.GetValueOrDefault(h)).FirstOrDefault();
        if(existing!=0){
            int owner=Array.FindIndex(spaces,s=>s.Contains(existing));
            if(owner==current)Win.SetForegroundWindow(existing);
            else if(owner>=0)Switch(owner,existing);
            return;
        }
        if(app.Target.Length==0)return;
        try{app.Launch();}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException){
            Hint("无法打开 "+app.Name);
        }
    }

    void DrawLaunchers(){
#if LIVE_CHECK
        if(liveCheck&&!launcherCheck&&!previewCheck&&!menuCheck)return;
#endif
        var apps=AppGroups();
        var boxes=Layout.Strip(Width,apps.Count,true);
        for(int i=0;i<apps.Count;i++){
            var entry=apps[i];
            var app=entry.App;
            int count=Waiting(entry).Length;
            var box=boxes[i];
            bool small=box.Height<54;
            double angle=small?0:i%2==0?2:-2;
            double clip=small?0:10;
            double size=Math.Min(32,Math.Min(box.Width,box.Height-clip)*.74);
            var tilt=new RotateTransform(angle);
            var grid=Put(new Grid{
                Tag=entry,ToolTip=count==0?app.Name:null,Width=box.Width,Height=box.Height,Cursor=Cursors.Hand,
                RenderTransformOrigin=new(.5,.07),RenderTransform=tilt
            },box.X,box.Y);
            System.Windows.Automation.AutomationProperties.SetName(grid,app.Name);
            grid.Children.Add(new Border{Margin=new(1,clip+2,0,0),CornerRadius=new(10),Background=Paint("#48202B31")});
            grid.Children.Add(new Border{
                Margin=new(0,clip,0,2),CornerRadius=new(10),Background=Paint(paper[i%paper.Length]),
                Child=app.Icon==null?Text(app.Name[..1],Math.Max(1,size*.65),ink):
                    new Image{Source=app.Icon,Width=size,Height=size,SnapsToDevicePixels=true}
            });
            if(!small)grid.Children.Add(new Border{Width=9,Height=18,CornerRadius=new(2),VerticalAlignment=VerticalAlignment.Top,
                Background=Paint("#DF9A54"),BorderBrush=Paint("#865937"),BorderThickness=new(1),Child=Text("•",10,ink)});
            if(count>1&&size>=18)grid.Children.Add(new Border{
                Background=Paint(ink),CornerRadius=new(8),HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Bottom,MinWidth=16,Padding=new(3,1,3,1),
                Child=Text(count.ToString(),10,light)});
            grid.MouseEnter+=(_,_)=>{Tween(tilt,RotateTransform.AngleProperty,tilt.Angle,0,115);ArmPreview(entry,grid);};
            grid.MouseLeave+=(_,_)=>{Tween(tilt,RotateTransform.AngleProperty,tilt.Angle,angle,135);DelayHide();};
            grid.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;if(e.ClickCount==1)OpenLauncher(entry,grid);};
            grid.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenMenu(entry,grid);};
        }
    }
}

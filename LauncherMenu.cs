using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Line {
    ContextMenu? launcherMenu;
    bool loadingMenu;
    int menuTicket;
    [DllImport("user32.dll",EntryPoint="PostMessageW",SetLastError=true)]
    static extern bool RequestWindowMessage(nint h,uint message,nint w,nint l);
    async void RequestClose(nint id,uint pid,bool waitingOnly){
        if(pid==0||Win.Pid(id)!=pid||!Win.IsWindowAlive(id)||
           (!cards.Contains(id)&&(waitingOnly||!spaces.Any(s=>s.Contains(id)))))return;
        HidePreviews();
        // WM_CLOSE leaves confirmation and unsaved documents to the owner.
        if(!RequestWindowMessage(id,0x10,0,0)){
            Hint("窗口未能关闭，请检查应用权限");return;
        }
        for(int i=0;i<12&&Win.Pid(id)==pid&&Win.IsWindowAlive(id);i++)await Task.Delay(70);
        if(!closing)Refresh();
    }
    static ControlTemplate MenuSurface(){
        var outer=new FrameworkElementFactory(typeof(Border));
        outer.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));
        outer.SetValue(Border.BackgroundProperty,Paint("#F525333D"));
        outer.SetValue(Border.BorderBrushProperty,Paint("#666C808D"));
        outer.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        outer.SetValue(Border.PaddingProperty,new Thickness(6));
        var scroll=new FrameworkElementFactory(typeof(ScrollViewer));
        scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
        scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);
        scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        outer.AppendChild(scroll);
        return new ControlTemplate(typeof(ContextMenu)){VisualTree=outer};
    }
    static ControlTemplate MenuRow(){
        var root=new FrameworkElementFactory(typeof(Border));
        root.Name="row";
        root.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        root.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        root.SetValue(Border.PaddingProperty,new Thickness(10,7,10,7));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.ContentSourceProperty,"Header");
        root.AppendChild(content);
        var template=new ControlTemplate(typeof(MenuItem)){VisualTree=root};
        var hover=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};
        hover.Setters.Add(new Setter(Border.BackgroundProperty,Paint("#495F6B"),"row"));
        template.Triggers.Add(hover);
        return template;
    }
    void MenuAction(Action action){
        try{action();}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException){
            Hint("无法打开此项目");
        }
    }
    async void ShowSystemMenu(Launcher app){
        try{
            if(await Task.Run(()=>TaskbarMenu.Show(app)))return;
        }catch(Exception ex) when(ex is COMException or InvalidCastException or InvalidOperationException or ArgumentException){
            Debug.WriteLine(ex.Message);
        }
        if(!closing)Hint("请在 Windows 任务栏右键此应用");
    }
    ContextMenu BuildMenu(AppGroup group,Grid icon,List<JumpLists.Entry> entries){
        var app=group.App;
        var menu=new ContextMenu{PlacementTarget=icon,Placement=PlacementMode.Bottom,
            VerticalOffset=5,MinWidth=285,MaxHeight=Math.Max(180,BoundsForGesture.Height/dpi-35),
            Template=MenuSurface(),HasDropShadow=true,FontFamily=FontFamily};
        var style=MenuRow();
        void Section(string name){
            var label=Text(name,12,"#BFD1D8");label.HorizontalAlignment=HorizontalAlignment.Left;
            label.Margin=new(11,5,8,5);
            menu.Items.Add(new MenuItem{IsEnabled=false,Header=label,Template=style});
        }
        void Row(string label,Action action,string? symbol=null){
            var head=new DockPanel{Width=272,Height=23};
            FrameworkElement glyph=symbol!=null?Text(symbol,17,"#B4EFDB"):
                app.Icon==null?Text("•",16,light):new Image{Source=app.Icon,Width=19,Height=19};
            glyph.Width=23;glyph.Margin=new(0,0,9,0);head.Children.Add(glyph);
            var text=Text(label,13,light);
            text.TextAlignment=TextAlignment.Left;text.FontWeight=FontWeights.Normal;
            head.Children.Add(text);
            var item=new MenuItem{Header=head,Template=style,ToolTip=label.Length>26?label:null};
            System.Windows.Automation.AutomationProperties.SetName(item,label);
            item.Click+=(_,_)=>{
                if(menu==launcherMenu){launcherMenu=null;menu.IsOpen=false;}
                MenuAction(action);
            };
            menu.Items.Add(item);
        }
        foreach(var section in entries.GroupBy(e=>e.Group)){
            Section(section.Key);
            foreach(var entry in section)Row(entry.Label,()=>RunTask(entry));
        }
        if(entries.Count!=0)menu.Items.Add(new Separator{Opacity=.35,Margin=new Thickness(6,4,6,4)});
        string target=app.Target.Length>0?app.Target:app.Executable??"";
        if(target.Length>0)Row(app.Name,()=>new Launcher(app.Name,target,app.Executable,app.Icon).Launch());
        var available=Waiting(group);
        if(available.Length>0)Row("显示待用窗口 ("+available.Length+")",()=>ShowPreviews(group,icon),"▤");
        if(group.Windows.Count==1){
            var id=group.Windows[0];var pid=Win.Pid(id);
            Row("关闭窗口",()=>RequestClose(id,pid,false),"×");
        }
        if(target.Length>0)Row("Windows 任务栏菜单…",()=>ShowSystemMenu(app),"⋯");
        return menu;
    }
    async void OpenMenu(AppGroup group,Grid icon){
        if(closing||drag!=0||moving!=0||picker!=null||editor!=null)return;
        int ticket=++menuTicket;
        if(launcherMenu!=null)launcherMenu.IsOpen=false;
        HidePreviews();
        loadingMenu=true;
        // Load COM data off the UI thread. Do not rearrange rows under
        // the pointer after opening the menu.
        var pendingList=Task.Run(()=>JumpLists.Read(group.App));
        await Task.WhenAny(pendingList,Task.Delay(500));
        if(ticket!=menuTicket)return;
        loadingMenu=false;
        if(closing||!icon.IsVisible||drag!=0||moving!=0||picker!=null)return;
        var menu=BuildMenu(group,icon,pendingList.IsCompletedSuccessfully?pendingList.Result:[]);
        launcherMenu=menu;
        menu.Closed+=(_,_)=>{if(launcherMenu==menu)launcherMenu=null;};
        menu.IsOpen=true;
    }
}

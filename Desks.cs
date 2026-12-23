using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;

partial class Line {
    bool switchingDesk;
    void StepDesk(int delta){
        bool Blocked()=>closing||drag!=0||moving!=0||editor!=null||picker!=null;
        if(Blocked())return;
        Schedule(()=>Blocked()?Task.CompletedTask:SwitchTo((current+delta+spaces.Length)%spaces.Length,direction:delta));
    }
    record Desk(string Name,int Color);
    static readonly string[] tones=[accent,"#8DE2C2","#90CCFF","#E3B1FF","#FFABAA","#EDF39A","#90E4EA","#E6D9BF"];
    readonly Desk[] desks=Enumerable.Range(0,4).Select(i=>new Desk("",i)).ToArray();
    string DeskName(int i)=>desks[i].Name.Length==0?$"衣架 {i+1}":desks[i].Name;
    string DeskColor(int i)=>tones[desks[i].Color];
    string RackTitle=>$"{DeskName(current)}   {Active.Count}/4";
    string DeskFile=>System.IO.Path.Combine(AppContext.BaseDirectory,"workspaces.json");
    void LoadDesks(){
        try{
            if(!File.Exists(DeskFile))return;
            var saved=JsonSerializer.Deserialize<Desk[]>(File.ReadAllText(DeskFile));
            if(saved?.Length==4&&saved.All(d=>d?.Name is {Length:<=12}&&d.Color>=0&&d.Color<tones.Length))
                saved.CopyTo(desks,0);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
    }
    bool SaveDesk(int index,string name,int color){
        var next=desks.ToArray();
        next[index]=new Desk(name.Trim(),color);
        try{
            File.WriteAllText(DeskFile+".tmp",JsonSerializer.Serialize(next));
            File.Move(DeskFile+".tmp",DeskFile,true);
            next.CopyTo(desks,0);
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
    Window? editor;
    void EditDesk(int i){
        if(editor!=null){editor.Activate();return;}
        int selected=desks[i].Color;
        var stack=new StackPanel{Margin=new(20)};
        var dialog=new Window{Title=$"编辑衣架 {i+1}",Width=342,SizeToContent=SizeToContent.Height,
            ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.ToolWindow,ShowInTaskbar=false,Topmost=true,
            Background=Paint(light),FontFamily=FontFamily,Content=stack,
            WindowStartupLocation=WindowStartupLocation.Manual,Top=115,Left=Width/2-171};
        editor=dialog;
        var name=new TextBox{Text=desks[i].Name,MaxLength=12,Padding=new(8,6,8,6),FontSize=15,Margin=new(0,6,0,16)};
        stack.Children.Add(new TextBlock{Text="桌面名称（留空恢复编号）",Foreground=Paint(ink)});
        stack.Children.Add(name);
        stack.Children.Add(new TextBlock{Text="衣架颜色",Foreground=Paint(ink)});
        var colors=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,8,0,20)};
        stack.Children.Add(colors);
        void Select(int k){
            selected=k;
            for(int n=0;n<colors.Children.Count;n++){
                var item=(Border)colors.Children[n];
                item.BorderBrush=n==k?Paint(ink):Brushes.Transparent;
                item.Child=n==k?Text("✓",15,ink):null;
            }
        }
        for(int k=0;k<tones.Length;k++){
            int c=k;
            var circle=new Border{Width=29,Height=29,Background=Paint(tones[k]),CornerRadius=new(15),
                Cursor=Cursors.Hand,Margin=new(0,0,7,0),BorderThickness=new(2)};
            circle.MouseLeftButtonDown+=(_,_)=>Select(c);
            colors.Children.Add(circle);
        }
        Select(selected);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=new Button{Content="取消",Width=78,Height=32,IsCancel=true};
        var save=new Button{Content="保存",Width=84,Height=32,IsDefault=true,Margin=new(10,0,0,0),
            Background=Paint(ink),Foreground=Paint(light)};
        actions.Children.Add(cancel);actions.Children.Add(save);stack.Children.Add(actions);
        cancel.Click+=(_,_)=>dialog.Close();
        save.Click+=(_,_)=>{
            if(!SaveDesk(i,name.Text,selected)){MessageBox.Show(dialog,"无法写入程序目录下的 workspaces.json。");return;}
            dialog.Close();Draw();
        };
        dialog.KeyDown+=(_,e)=>{if(e.Key==Key.Escape)dialog.Close();};
        dialog.Closed+=(_,_)=>editor=null;
        dialog.Show();dialog.Activate();name.Focus();name.SelectAll();
    }
}

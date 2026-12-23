using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class Line {
    readonly Dictionary<nint,(Grid card,TextBlock label)> labels=[];
    readonly string[] paper=["#FCEAC4","#C4E8DA","#F6C7B9","#D5DCF9","#E8D5F4","#DAEAB6"];
    const string ink="#202D35",light="#F9F6EB",accent="#FFBB72";
    static readonly Dictionary<string,Brush> palette=[];
    static Brush Paint(string color){
        if(palette.TryGetValue(color,out var cached))return cached;
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));b.Freeze();
        return palette[color]=b;
    }
    void RackHint(string caption,bool highlight){
        if(rack?.Child is not TextBlock label)return;
        if(label.Text==caption&&rack.Background==Paint(highlight?accent:ink))return;
        rack.Background=Paint(highlight?accent:ink);
        label.Foreground=Paint(highlight?ink:light);
        label.Text=caption;
    }
    static TextBlock Text(string value,double size,string color)=>new(){
        Text=value,FontSize=size,Foreground=Paint(color),FontWeight=FontWeights.SemiBold,
        TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
        TextTrimming=TextTrimming.CharacterEllipsis
    };
    T Put<T>(T element,double x,double y) where T:UIElement{
        canvas.Children.Add(element);Canvas.SetLeft(element,x);Canvas.SetTop(element,y);return element;
    }
    Border Chip(string name,string tip,double x,double y,double width,Action action,bool selected=false){
        var chip=Put(new Border{Width=width,Height=29,CornerRadius=new(14.5),Cursor=Cursors.Hand,
            Background=Paint(selected?accent:ink),Child=Text(name,13,selected?ink:light),ToolTip=tip},x,y);
        chip.MouseEnter+=(_,_)=>chip.Background=Paint(selected?"#FFCE98":"#435563");
        chip.MouseLeave+=(_,_)=>chip.Background=Paint(selected?accent:ink);
        chip.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;action();};
        return chip;
    }
    static void Tween(Animatable target,DependencyProperty prop,double from,double to,int ms,bool spring=false){
        target.BeginAnimation(prop,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
            EasingFunction=spring?new BackEase{Amplitude=.65,EasingMode=EasingMode.EaseOut}:new CubicEase{EasingMode=EasingMode.EaseOut}
        });
    }
    Border? rack;
    Border? marker;
    void RecentCard(nint h,double? x=null){
        double first=Math.Floor(Width/2)+Layout.RackClearance;
        pins[h]=(Math.Max(first,x??first),++sequence);
        cards.Remove(h);
        cards.Insert(0,h);
    }
    void Draw(nint arrival=0){
        if(drag!=0)return;
        HidePreviews();
        SyncRotationKeys();
        SyncSideKeys();
        SyncBorderClicks();
        var previous=labels.ToDictionary(k=>k.Key,k=>Canvas.GetLeft(k.Value.card)+
            ((TranslateTransform)((TransformGroup)k.Value.card.RenderTransform).Children[1]).X);
        canvas.Children.Clear();labels.Clear();
        double c=Width/2;
        var wire=new PathGeometry();
        var curve=new PathFigure{StartPoint=new(0,8)};
        curve.Segments.Add(new QuadraticBezierSegment(new(c,32),new(Width,8),true));wire.Figures.Add(curve);
        Put(new Path{Data=wire,Stroke=Paint("#90212A33"),StrokeThickness=3},0,1);
        Put(new Path{Data=wire,Stroke=Paint(hot?accent:light),StrokeThickness=hot?3:1.4},0,0);
        if(fold&&!hot){Chip("⌄","展开晾衣绳",c-20,5,40,()=>{fold=false;Draw();});return;}
        DrawLaunchers();
        bool dense=cards.Count>Layout.RecentCapacity(Width);
        var boxes=Layout.Strip(Width,cards.Count,false);
        var centers=dense?null:Layout.Centers(cards.ToArray(),Width,pins);
        for(int i=0;i<cards.Count;i++){
            var h=cards[i];
            var box=boxes[i];
            if(centers!=null&&centers.TryGetValue(h,out double center))
                box=new Rect(center-51,15-12*Math.Pow((center-c)/c,2),102,77);
            Card(h,box,i,arrival==h,previous.GetValueOrDefault(h,box.Left),dense);
        }
        if(hot){

            marker=Put(new Border{Width=10,Height=32,CornerRadius=new(5),Background=Paint(accent),
                BorderBrush=Paint(ink),BorderThickness=new(2)},0,2);
            return;
        }
        var hanger=Geometry.Parse("M 112,15 C 112,4 128,4 128,14 C 128,20 120,21 120,26 L 120,29 L 211,54 Q 220,60 210,60 L 30,60 Q 20,60 29,54 L 120,29");
        foreach(var (color,thickness) in new[]{(ink,6d),(DeskColor(current),3d)})
            Put(new Path{Data=hanger,Stroke=Paint(color),StrokeThickness=thickness,StrokeLineJoin=PenLineJoin.Round},c-120,0);
        rack=Chip(RackTitle,$"{DeskName(current)} · 双击重新排布 · 右键编辑",c-82,36,164,()=>Switch(current));
        ((TextBlock)rack.Child).Margin=new(7,0,7,0);
        rack.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2)ArrangeGroup();};
        rack.MouseRightButtonUp+=(_,_)=>EditDesk(current);
        for(int i=0;i<4;i++){
            int j=i;
            var title=desks[i].Name.Length==0?$"{i+1}"+(spaces[i].Count>0?" •":""):desks[i].Name;
            var tab=Chip(title,$"{DeskName(i)} · {spaces[i].Count}/4 · 右键改名和选色",c-119+i*50,72,47,()=>Switch(j));
            var label=(TextBlock)tab.Child;
            label.FontSize=12;label.Margin=new(4,0,4,0);
            var tone=Paint(DeskColor(i));
            label.Foreground=i==current?Paint(ink):tone;
            tab.Background=i==current?tone:Paint(ink);
            tab.MouseLeave+=(_,_)=>tab.Background=j==current?tone:Paint(ink);
            tab.MouseEnter+=(_,_)=>{if(j==current)tab.Background=tone;};
            tab.MouseRightButtonUp+=(_,e)=>{e.Handled=true;EditDesk(j);};
        }
        Chip("···","收起、整理或退出",c+81,72,38,Menu);
        if(cards.Count==0&&Active.Count==0)Hint("拖动窗口标题栏到绳上");
    }
    void Menu(){
        var menu=new ContextMenu();
        void Entry(string title,Action action){
            var item=new MenuItem{Header=title};item.Click+=(_,_)=>action();menu.Items.Add(item);
        }
        Entry("重新排列当前衣架",ArrangeGroup);
        Entry("上一个衣架    Ctrl+Shift+H",()=>StepDesk(-1));
        Entry("下一个衣架    Ctrl+Shift+L",()=>StepDesk(1));
        Entry("向左轮换    Ctrl+Shift+J",()=>Rotate(1));
        Entry("向右轮换    Ctrl+Shift+K",()=>Rotate(-1));
        Entry("桌面名称和颜色",()=>EditDesk(current));
        Entry(centerAnchor?"✓ 以窗口中心缩放":"以窗口中心缩放",()=>centerAnchor=!centerAnchor);
        Entry("将当前衣架全部挂回",()=>{
            foreach(var h in Active.OrderBy(id=>visits.GetValueOrDefault(id)).ToArray())Hang(h,false);
            Draw();
        });
        Entry("把主屏所有窗口挂上绳",()=>{
            foreach(var h in Win.All(screen).AsEnumerable().Reverse())if(!Win.IsIconic(h))Hang(h,false);
            Draw();
        });
        Entry("收起晾衣绳",()=>{fold=true;Draw();});
        Entry("退出并恢复原窗口",Close);
        menu.IsOpen=true;
    }
    void Hint(string msg){
        var tip=Put(new Border{CornerRadius=new(14),Width=250,Height=32,Background=Paint(ink),Child=Text(msg,13,light)},Width/2-125,111);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        timer.Tick+=(_,_)=>{timer.Stop();canvas.Children.Remove(tip);};timer.Start();
    }
    void Card(nint h,Rect box,int index,bool arrival,double oldX,bool dense){
        double x=box.Left;
        double angle=dense?0:index%2==0?-3:3;
        var rot=new RotateTransform(angle);
        var offset=new TranslateTransform();
        var transforms=new TransformGroup();transforms.Children.Add(rot);transforms.Children.Add(offset);
        var card=Put(new Grid{Width=box.Width,Height=box.Height,RenderTransformOrigin=new(.5,.07),RenderTransform=transforms,
            Cursor=Cursors.Hand,ToolTip=Win.Title(h)+"\n横拖换位 · 下拉加入衣架 · 拖到桌面指定位置 · 右键收回"},x,box.Top);
        bool compact=box.Height<55||box.Width<48;
        double clip=compact?0:10;
        card.Children.Add(new Border{Margin=new(1,clip+2,0,0),Background=Paint("#48202B31"),CornerRadius=new(9)});
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        if(!icons.TryGetValue(h,out var icon))icons[h]=icon=Win.Icon(h);
        double iconSize=Math.Min(25,Math.Min(box.Width,box.Height)*.7);
        if(icon!=null)body.Children.Add(new Image{Source=icon,Height=iconSize,Width=iconSize,Margin=new(0,1,0,compact?0:3)});
        else body.Children.Add(Text("▣",19,ink));
        var label=Text(Win.Title(h),11.5,ink);labels[h]=(card,label);label.Width=Math.Max(1,box.Width-12);
        if(!compact)body.Children.Add(label);
        card.Children.Add(new Border{Margin=new(0,clip,0,2),CornerRadius=new(9),Background=Paint(paper[index%paper.Length]),Child=body});
        if(!compact)card.Children.Add(new Border{Width=9,Height=18,CornerRadius=new(2),VerticalAlignment=VerticalAlignment.Top,
            Background=Paint("#DF9A54"),BorderBrush=Paint("#865937"),BorderThickness=new(1),Child=Text("•",10,ink)});
        if(arrival){Tween(offset,TranslateTransform.YProperty,95,0,380,true);Tween(rot,RotateTransform.AngleProperty,-18,angle,450,true);}
        else if(!dense&&oldX!=x){
            Tween(offset,TranslateTransform.XProperty,oldX-x,0,285,true);
            Tween(rot,RotateTransform.AngleProperty,Math.Sign(oldX-x)*9,angle,360,true);
        }
        card.MouseEnter+=(_,_)=>{if(drag==0){Tween(rot,RotateTransform.AngleProperty,rot.Angle,0,160);Tween(offset,TranslateTransform.YProperty,offset.Y,7,180,true);}};
        card.MouseLeave+=(_,_)=>{if(drag==0)Return();};
        void Return(){
            Tween(offset,TranslateTransform.XProperty,offset.X,0,280,true);
            Tween(offset,TranslateTransform.YProperty,offset.Y,0,320,true);
            Tween(rot,RotateTransform.AngleProperty,rot.Angle,angle,370,true);
        }
        Point start=default;
        bool ready=false,travelled=false;
        Dictionary<nint,double> slots=[];
        Border? slotPreview=null;
        void ClearSlot(){
            if(slotPreview!=null)canvas.Children.Remove(slotPreview);
            slotPreview=null;
        }
        (double x,nint exchange) Destination(Vector d){
            if(!dense)return Layout.RopeTarget(Width,slots,h,slots[h]+d.X);
            var pt=new Point(box.Left+box.Width/2+d.X,box.Top+box.Height/2+d.Y);
            var near=labels.MinBy(pair=>{
                var tile=pair.Value.card;
                return (pt-new Point(Canvas.GetLeft(tile)+tile.Width/2,Canvas.GetTop(tile)+tile.Height/2)).LengthSquared;
            });
            return (slots[near.Key],near.Key);
        }
        bool Reordering(Point pos,Vector d)=>Layout.AlongRope(pos.Y,d)||
            dense&&box.Height<=47&&pos.X>=Width/2+120&&pos.Y>=0&&pos.Y<110&&d.Length>=8;
        card.MouseRightButtonUp+=(_,_)=>Hang(h);
        card.MouseLeftButtonDown+=(_,e)=>{
            if(drag!=0||opening.Contains(h)||e.ClickCount>1)return;
            if(!card.CaptureMouse())return;
            start=e.GetPosition(canvas);drag=h;ready=false;travelled=false;
            slots=labels.ToDictionary(k=>k.Key,k=>Canvas.GetLeft(k.Value.card)+k.Value.card.Width/2);
            Panel.SetZIndex(card,10);ToolTipService.SetIsEnabled(card,false);
            offset.BeginAnimation(TranslateTransform.YProperty,null);offset.BeginAnimation(TranslateTransform.XProperty,null);
            rot.BeginAnimation(RotateTransform.AngleProperty,null);
        };
        card.MouseMove+=(_,e)=>{
            if(drag!=h)return;
            var p=e.GetPosition(canvas);var d=p-start;
            travelled|=d.Length>=4;
            var pointer=Win.Cursor;
            if(Reordering(p,d)){
                HideDrop();ready=false;
                var dest=Destination(d);
                slotPreview??=Put(new Border{Width=110,Height=74,CornerRadius=new(12),BorderThickness=new(2),
                    BorderBrush=Paint("#68EDCA"),Background=Paint("#3332C8A1"),IsHitTestVisible=false},0,0);
                Panel.SetZIndex(slotPreview,9);
                slotPreview.Width=box.Width;slotPreview.Height=box.Height;
                Canvas.SetLeft(slotPreview,dest.x-box.Width/2);
                Canvas.SetTop(slotPreview,dense?Canvas.GetTop(labels[dest.exchange].card):15-12*Math.Pow((dest.x-Width/2)/(Width/2),2));
                offset.X=d.X;offset.Y=dense?d.Y:Math.Clamp(d.Y+12,8,50);rot.Angle=Math.Clamp(-d.X*.035,-7,7);
                RackHint(RackTitle,true);
                return;
            }
            ClearSlot();
            bool desktop=Active.Count<4&&DesktopDrop(pointer,d.X);
            if(travelled)ShowDropOutline(h,pointer,desktop||Active.Count==4);else HideDrop();
            ready=d.Y>=43||(Math.Abs(p.X-Width/2)<130&&p.Y>=32);
            offset.X=d.X;offset.Y=desktop?d.Y:Math.Clamp(d.Y,-9,142);rot.Angle=Math.Clamp(-d.X*.055,-13,13);
            RackHint(RackTitle,ready);
        };
        card.LostMouseCapture+=(_,_)=>{if(drag==h){drag=0;ClearSlot();HideDrop();Draw();}};
        card.MouseLeftButtonUp+=(_,e)=>{
            if(drag!=h)return;
            var release=Win.Cursor;
            var up=e.GetPosition(canvas);var travel=up-start;
            bool direct=DesktopDrop(release,travel.X);
            var preview=dropMap;
            if(direct&&preview!=null)UpdateDrop(release,true);
            bool invalid=direct&&Active.Count<4&&dropOutline?.Visibility==Visibility.Hidden;
            ClearSlot();
            drag=0;card.ReleaseMouseCapture();HideDrop();ToolTipService.SetIsEnabled(card,true);Panel.SetZIndex(card,0);
            RackHint(RackTitle,false);
#if LIVE_CHECK
            if(launcherCheck)Log($"card up {h} {start} -> {up} release {release} along={Layout.AlongRope(up.Y,travel)}");
#endif
            if(!screen.Contains(release)){Draw();return;}
            if(invalid){Draw();return;}
            if(Reordering(up,travel)){
                var dest=Destination(travel);
                if(dense){
                    int other=cards.IndexOf(dest.exchange);
                    if(other>=0&&index<cards.Count&&cards[index]==h&&index!=other){
                        (cards[index],cards[other])=(cards[other],cards[index]);
                        pins.Clear();
                    }
                    Draw();return;
                }
                if(dest.exchange!=0)slots[dest.exchange]=slots[h];
                slots[h]=dest.x;
                int startIndex=0;
                foreach(var (id,center) in slots.OrderBy(s=>s.Value)){
                    pins[id]=(center,++sequence);
                    cards[startIndex++]=id;
                }
                Draw();
                return;
            }
            if(direct&&Active.Count<4&&Win.Eligible(h)){
                AddCard(h,release,preview);
                return;
            }
            if(ready||(!travelled&&travel.Length<5)){
                if(Active.Count==4){Return();AddCard(h);return;}
                Return();
                AddCard(h);
            }else Return();
        };
    }
}

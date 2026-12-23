using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
partial class Line {
    async Task CheckRegions(nint[] ids){
        var white=new Canvas{Width=520,Height=148,Background=Brushes.White};
        foreach(bool active in new[]{false,true}){
            var frame=new GlassBorder{Width=222,Height=108,CornerRadius=new(12)};
            Shade(frame,active);
            Canvas.SetTop(frame,20);Canvas.SetLeft(frame,active?276:22);
            white.Children.Add(frame);
        }
        white.Measure(new Size(520,148));white.Arrange(new Rect(0,0,520,148));white.UpdateLayout();
        var bitmap=new RenderTargetBitmap(520,148,96,96,PixelFormats.Pbgra32);
        bitmap.Render(white);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var file=System.IO.File.Create("qa/rims-white.png"))png.Save(file);
        byte[] pixels=new byte[520*148*4];
        bitmap.CopyPixels(pixels,520*4,0);
        int Luma(int x)=>pixels[(74*520+x)*4+1];
        Check(Luma(21)<235&&Luma(275)<Luma(21)&&Luma(390)>245,"rim contrast on white; clear interior");
        Active.AddRange(ids[..4]);
        cards.RemoveAll(h=>Active.Contains(h));Draw();
        var incoming=ids[^1];
        Win.ShowWindowAsync(incoming,7);
        ArrangeGroup();await Task.Delay(530);
        var baseline=Active.ToDictionary(h=>h,Win.Frame);
        PickReplacement(incoming);
        await Task.Delay(360);
        if(picker?.Content is not Canvas panel)throw new Exception("no overlay");
        Check(panel.Children.OfType<GlassBorder>().Count()==4&&panel.Children.OfType<Border>().All(z=>z.Child==null),"four shadowed zones without text");
        var zone=(Border)panel.Children[0];
        zone.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
        Check(IsGlass(zone,true)&&zone.Child==null,"frosted hover white 20 percent opacity");
        foreach(var id in Active){
            var r=Win.Frame(id);
            foreach(double u in new[]{.05,.5,.95}){
                var point=panel.PointFromScreen(new Point(r.Left+u*r.Width,r.Top+u*r.Height));
                var hit=panel.InputHitTest(point) as DependencyObject;
                while(hit!=null&&hit is not Border{Tag:nint})hit=System.Windows.Media.VisualTreeHelper.GetParent(hit);
                Check(hit is Border{Tag:nint value}&&value==id,"area hit "+u);
            }
        }
        var slot=baseline[ids[2]];
        var pos=panel.PointFromScreen(new Point(slot.Left+50,slot.Top+80));
        var target=panel.InputHitTest(pos) as UIElement;
        Log($"hit={(target as Border)?.Tag} expected={ids[2]} slot={slot} picker open={picker!=null}");
        target!.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
        await Task.Delay(500);
        Log($"picker open={picker!=null} actual={Win.Frame(incoming)} active={Active.Contains(incoming)} minimized={Win.IsIconic(ids[2])}");
        Check(picker==null&&Win.Frame(incoming)==slot&&Active.Contains(incoming)&&Win.IsIconic(ids[2]),"select area");
        Check(Active.Where(h=>h!=incoming).All(h=>Win.Frame(h)==baseline[h]),"other windows stay");
        PickReplacement(ids[2]);await Task.Delay(220);
        if(picker==null)throw new Exception("second picker not opened");
        picker.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(picker),0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        Check(picker==null&&Active.Contains(incoming)&&Win.IsIconic(ids[2]),"Esc cancels");
        Rect[] layout=[new(1100,520,900,600),new(0,137,888,1219),new(980,117,880,310),new(2030,117,520,310)];
        for(int i=0;i<4;i++)Win.Place(Active[i],layout[i]);
        await Task.Delay(420);
        var beforeFit=Active.Select(Win.Frame).ToArray();
        ToggleColumn(Active[0]);await Task.Delay(450);
        var fit=Win.Frame(Active[0]);
        Check(fit.Top>beforeFit[2].Bottom&&fit.Top<520&&fit.Left>beforeFit[1].Right&&fit.Left<1100&&fit.Right==2560&&fit.Bottom==1392,
            "fit around blockers "+fit);
        Check(Active.Skip(1).Select(Win.Frame).SequenceEqual(beforeFit.Skip(1)),"three neighbours stationary");
        ToggleColumn(Active[0]);await Task.Delay(420);
        Check(Active.Select(Win.Frame).SequenceEqual(beforeFit),"restore from bounded fit");
        Log("COMPLETE failures="+failures);
    }
}

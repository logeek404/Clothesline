using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
partial class Line {
    async Task CheckCycle(nint[] ids){
        var c=ids[2];
        var width=BoundsForGesture.Width;
        var third=Math.Floor(width/3);
        Rect[] start=[new(5,152,third-18,640),new(third,191,third-15,601),new(2*third,130,third-4,735)];
        Rect[] Read()=>ids.Select(Win.Frame).ToArray();
        string Frames()=>string.Join(" | ",Read());
        async Task Reset(){
            for(int i=0;i<3;i++)Win.Place(ids[i],start[i]);
            Win.SetForegroundWindow(c);
            await Task.Delay(370);
            await Pull(c,new(start[2].Left+185,start[2].Top+16),new(),0);
        }
        void Keys(params byte[] keys){
            if(!ids.Contains(Win.GetForegroundWindow())||Win.PrimaryDown||keys.Any(k=>Win.GetAsyncKeyState(k)<0))
                throw new Exception("unsafe key target");
            try{foreach(byte key in keys)keybd_event(key,0,key is 0x5B or 0x25 or 0x27?1u:0u,0);}
            finally{foreach(byte key in keys.Reverse())keybd_event(key,0,key is 0x5B or 0x25 or 0x27?3u:2u,0);}
        }
        Topmost=false;Topmost=true;
        await Reset();
        Check(jBound&&kBound,"hotkey registration");
        if(!jBound||!kBound)throw new Exception("shortcut conflict");
        Log("initial "+Frames());
        Keys(17,16,0x4a);
        await Task.Delay(160);
        Check(transitioning&&!Read().SequenceEqual(start),"mid animation "+Frames());
        await Task.Delay(630);
        Check(Read().SequenceEqual(new[]{start[2],start[0],start[1]}),"J 231 "+Frames());
        Keys(17,16,0x4b);await Task.Delay(750);
        Check(Read().SequenceEqual(start),"K 123 "+Frames());
        Keys(17,16,0x4b);await Task.Delay(750);
        Check(Read().SequenceEqual(new[]{start[1],start[2],start[0]}),"K 312 "+Frames());
        foreach(int dir in new[]{1,-1}){
            await Reset();
            Keys(0x5B,(byte)(dir==1?0x27:0x25));
            await Task.Delay(900);
            if(ClassName(Win.GetForegroundWindow())=="XamlExplorerHostIslandWindow"){
                keybd_event(27,0,0,0);keybd_event(27,0,2,0);await Task.Delay(280);
            }
            var before=Read();
            bool ok=Math.Abs(before[2].Width-width/2)<5&&before[2].Top==CeilingY&&Admission.Clear(before,1);
            Check(ok,"snap "+dir+" "+Frames());
            if(ok){
                var side=dir==1?before[2].Left-1:before[2].Right+1;
                await Pull(c,new(side,430),new(-dir*135,0),15);
                await Task.Delay(260);
                Check(Read()[2].Width>before[2].Width+90&&Admission.Clear(Read(),1)&&Read()[0]!=before[0],"resize after snap "+Frames());
            }
        }
        Hang(c);await Task.Delay(430);
        Check(labels.ContainsKey(c)&&Math.Abs(Canvas.GetLeft(labels[c].card)+51-Width/2)==Layout.RackClearance,"park beside hanger");
        var p=new Point(Width/2-45,86);
        Move(p);await Task.Delay(150);
        if(Win.RootAt(p)!=new WindowInteropHelper(this).Handle)throw new Exception("test overlay obscured");
        mouse_event(8,0,0,0,0);mouse_event(16,0,0,0,0);
        await Task.Delay(350);
        Check(editor!=null,"right click editor");
        if(editor?.Content is StackPanel stack){
            ((TextBox)stack.Children[1]).Text="工作";
            var swatch=((StackPanel)stack.Children[3]).Children[3];
            swatch.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonDownEvent});
            ((Button)((StackPanel)stack.Children[4]).Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            desks[1]=new Desk("",0);LoadDesks();
            Check(DeskName(1)=="工作"&&desks[1].Color==3,"saved name and color");
        }
        Log("COMPLETE failures="+failures);
    }
}

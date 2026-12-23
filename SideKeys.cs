using System.Runtime.InteropServices;
using System.Windows.Threading;

partial class Line {
    nint sideHook;
    [DllImport("user32.dll",EntryPoint="keybd_event")]
    static extern void MenuMask(byte key,byte scan,uint flags,nuint extra);
    BorderCallback? sideCallback;
    int heldSide;
    void SyncSideKeys(bool stop=false){
        if(stop||Active.Count==0){
            if(sideHook!=0)UnhookWindowsHookEx(sideHook);
            sideHook=0;heldSide=0;
        }else if(sideHook==0){
            sideCallback??=SideKey;
            sideHook=SetWindowsHookExW(13,sideCallback,GetModuleHandleW(null),0);
            if(sideHook==0)Dispatcher.BeginInvoke(()=>Hint("左右贴靠快捷键未接管"));
        }
    }

    // Only handle bare Win+Left/Right over a managed foreground window.
    // Leave all other keys and other monitors to the shell.
    nint SideKey(int code,nint msg,nint data){
        if(code>=0&&!closing){
            int key=Marshal.ReadInt32(data);
            if(key is 0x25 or 0x27){
                if(msg==0x101&&heldSide==key){heldSide=0;return 1;}
                if(msg==0x100&&(Win.GetAsyncKeyState(0x5b)<0||Win.GetAsyncKeyState(0x5c)<0)
                    &&!Win.ControlDown&&Win.GetAsyncKeyState(0x10)>=0&&Win.GetAsyncKeyState(0x12)>=0){
                    var h=Win.GetForegroundWindow();
                    if(Active.Contains(h)&&OnPrimary(Win.Frame(h))&&!Win.IsIconic(h)){
                        if(heldSide!=key){
                            heldSide=key;
                            // The shell has already seen Win down. Mask the lone
                            // Win release with an unassigned, non-text VK so it
                            // doesn't open Start when the arrow is consumed.
                            MenuMask(0xE8,0,0,0);
                            MenuMask(0xE8,0,2,0);
                            int side=key==0x25?-1:1;
                            int group=current;
                            Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>RequestSide(h,side,group));
                        }
                        return 1;
                    }
                }
            }
        }
        return CallNextHookEx(0,code,msg,data);
    }
    async void RequestSide(nint h,int side,int group){
        int request=++snapRequest;
        for(int i=0;i<32&&(transitioning||joining.Count!=0||restoringWindows.Count!=0);i++)await Task.Delay(16);
        if(request!=snapRequest||group!=current||!Active.Contains(h)||LayoutBusy||transitioning||Win.IsIconic(h))return;
        if(Win.IsZoomed(h)){
            Win.ShowWindowAsync(h,9);
            await Task.Delay(110);
            if(request!=snapRequest||group!=current||closing)return;
        }
        await ApplySide(h,side);
    }
}

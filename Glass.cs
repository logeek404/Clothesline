using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// A narrow, layered shadow follows the rim. No full-window blur pass on
// every pointer move. The inner stroke stays visible at the screen edges.
sealed class GlassBorder : Border {
    static Pen Shadow(byte alpha,double width){
        var pen=new Pen(new SolidColorBrush(Color.FromArgb(alpha,14,28,39)),width);
        pen.Freeze();return pen;
    }
    static readonly Pen[] idle=[Shadow(10,10),Shadow(20,6),Shadow(54,3)];
    static readonly Pen[] selected=[Shadow(12,18),Shadow(22,12),Shadow(42,8),Shadow(108,4.5)];
    protected override void OnRender(DrawingContext dc){
        var rect=new Rect(RenderSize);
        double stroke=BorderThickness.Left;
        if(rect.Width>stroke&&rect.Height>stroke){
            rect.Inflate(-stroke/2,-stroke/2);
            double radius=CornerRadius.TopLeft;
            foreach(var pen in stroke>=2?selected:idle)
                dc.DrawRoundedRectangle(null,pen,rect,radius,radius);
        }
        base.OnRender(dc);
    }
}

partial class Line {
    [DllImport("user32.dll")] static extern nint GetDC(nint h);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint h,nint dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(nint dc,int mode);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(nint dest,int x,int y,int w,int h,nint src,int l,int t,int sw,int sh,uint op);

    // The only managed pixel buffer is a tiny, downsampled patch of the
    // target. Never take a full-resolution snapshot or write image files.
    static BitmapSource? Frost(Rect r){
        if(r.IsEmpty||r.Width<2||r.Height<2)return null;
        int w=Math.Max(2,(int)Math.Ceiling(r.Width/12)),h=Math.Max(2,(int)Math.Ceiling(r.Height/12));
        using var image=new System.Drawing.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(var graphics=System.Drawing.Graphics.FromImage(image)){
            nint source=GetDC(0);
            if(source==0)return null;
            try{
                var dest=graphics.GetHdc();
                try{
                    SetStretchBltMode(dest,4);
                    if(!StretchBlt(dest,0,0,w,h,source,(int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height,0x00CC0020))return null;
                }finally{graphics.ReleaseHdc(dest);}
            }finally{ReleaseDC(0,source);}
        }
        var data=image.LockBits(new System.Drawing.Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,image.PixelFormat);
        var pixels=new byte[w*h*4];
        try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{image.UnlockBits(data);}
        var temp=new byte[pixels.Length];
        for(int pass=0;pass<4;pass++){
            int step=pass%2==0?4:w*4;
            for(int i=0;i<pixels.Length;i+=4){
                int pos=pass%2==0?i/4%w:i/(4*w),count=pass%2==0?w:h;
                int prev=pos==0?i:i-step,next=pos==count-1?i:i+step;
                for(int k=0;k<3;k++)temp[i+k]=(byte)((pixels[prev+k]+2*pixels[i+k]+pixels[next+k]+2)/4);
            }
            (pixels,temp)=(temp,pixels);
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,pixels,w*4);
        result.Freeze();
        return result;
    }
    static LinearGradientBrush Rim(bool active){
        var b=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1)};
        b.GradientStops.Add(new(Colors.White,0));
        b.GradientStops.Add(new(Color.FromArgb(148,255,255,255),.48));
        b.GradientStops.Add(new(Color.FromArgb(221,255,255,255),1));
        b.Opacity=active?1:.62;
        b.Freeze();return b;
    }
    static readonly Brush selectedRim=Rim(true),idleRim=Rim(false);
    static void Shade(Border box,bool active,BitmapSource? frost=null){
        var group=new DrawingGroup();
        var unit=new Rect(0,0,1,1);
        using(var dc=group.Open()){
            if(frost!=null){
                dc.PushOpacity(active ? .44 : .14);
                dc.DrawImage(frost,unit);
                dc.Pop();
            }
            dc.DrawRectangle(Paint(active?"#33FFFFFF":"#0FFFFFFF"),null,unit);
            var sheen=new LinearGradientBrush(Color.FromArgb(active?(byte)16:(byte)8,255,255,255),Colors.Transparent,62);
            dc.DrawRectangle(sheen,null,unit);
        }
        var surface=new DrawingBrush(group){Stretch=Stretch.Fill};surface.Freeze();
        box.Background=surface;
        box.BorderBrush=active?selectedRim:idleRim;
        box.BorderThickness=new(active?2.5:1.5);
    }
}


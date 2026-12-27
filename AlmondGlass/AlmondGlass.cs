// AlmondGlass for Windows 11 x64. Build with 64-bit .NET Framework 4.8 csc.exe:
// csc /nologo /target:winexe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll AlmondGlass.cs
// Place an original 16:10 background as Almond.png beside the executable.
// Starts in the current session only. A normal shortcut in Startup is optional.
// The tray menu changes opacity, pauses, or exits. No chat data, screen capture,
// input hooks, network access, modifications to the target app or debug ports.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class Win {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int l,t,r,b; }
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    internal struct Blend { public byte op, flags, opacity, alpha; }
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetClassName(IntPtr h,StringBuilder name,int size);
    [StructLayout(LayoutKind.Sequential)]
    internal struct WindowInfo {
        internal int size;
        internal Rect window,client;
        internal uint style,extended,status,borderX,borderY;
        internal ushort type,version;
    }
    [DllImport("user32.dll")] static extern bool GetWindowInfo(IntPtr h,ref WindowInfo info);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int mode);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point zero,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int n);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr h);


    internal delegate bool WindowScan(IntPtr h,IntPtr unused);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowScan scan,IntPtr unused);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]
    static extern int GetCloak(IntPtr h,int attr,out int value,int size);

    internal static bool Drawable(IntPtr h) {
        int cloak;
        return h!=IntPtr.Zero && IsWindowVisible(h) && !IsIconic(h)
            && (GetCloak(h,14,out cloak,4)!=0||cloak==0);
    }
    internal static bool LargeEnough(Rectangle b,IntPtr h){
        double scale=Math.Max(1,GetDpiForWindow(h)/96.0);
        return b.Width>=400*scale && b.Height>=280*scale && (long)b.Width*b.Height<=34000000;
    }
    // Select the frontmost visible main client even if another app has focus.
    // Don't open any content or inspect the accessibility tree.
    internal static IntPtr FindClient(){
        IntPtr found=IntPtr.Zero;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            int id;
            GetWindowThreadProcessId(h,out id);
            if(id!=0 && Drawable(h) && (GetWindowLong(h,-20)&0x80)==0 &&
               LargeEnough(Bounds(h),h) && Official(h,id)){
                found=h;
                return false;
            }
            return true;
        },IntPtr.Zero);
        return found;
    }
    // Return the nearest visible window above the client. Anchor below that
    // window while the client is inactive. Pin only while it has focus.
    internal static IntPtr Above(IntPtr h){
        for(int n=0;n<240;n++){
            IntPtr prev=GetWindow(h,3);
            if(prev==IntPtr.Zero || prev==h || IsWindowVisible(prev))return prev;
            h=prev;
        }
        return new IntPtr(-2);
    }

    internal static Rectangle Bounds(IntPtr h) {
        // Fetch origin and size together so a moving edge cannot mix frames.
        var info=new WindowInfo{size=60};
        if(!GetWindowInfo(h,ref info))return Rectangle.Empty;
        var c=info.client;
        return Rectangle.FromLTRB(c.l,c.t,c.r,c.b);
    }

    internal static bool Official(IntPtr h,int pid) {
        var type=new StringBuilder(100);
        GetClassName(h,type,type.Capacity);
        if(!type.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return false;
        try {
            using(var p=Process.GetProcessById(pid)) {
                if(!String.Equals(p.ProcessName,"ChatGPT",StringComparison.OrdinalIgnoreCase)
                && !String.Equals(p.ProcessName,"Codex",StringComparison.OrdinalIgnoreCase)) return false;
                string exe=p.MainModule.FileName;
                string pkg=Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(exe)));
                return pkg.StartsWith("OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)
                    && pkg.EndsWith("__2p2nqsd0c76g0",StringComparison.OrdinalIgnoreCase)
                    && String.Equals(Path.GetFileName(Path.GetDirectoryName(exe)),"app",StringComparison.OrdinalIgnoreCase);
            }
        } catch {return false;}
    }
}
internal sealed class Glass:Form {
    const int StyleFlags=0x80000|0x20|0x80|0x08000000; // layered, mouse transparent, tool, no activate
    protected override CreateParams CreateParams {
        get{var c=base.CreateParams;c.ExStyle|=StyleFlags;return c;}
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    Bitmap art;
    Rectangle placed;
    bool shown, maximized;
    int opacity;
    internal Glass(){
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;
        Text="AlmondGlass";
        using(var img=Image.FromFile(Program.FileAt("Almond.png")))art=new Bitmap(img);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            if(source!=null)source.Dispose();
            if(buffer!=null)buffer.Dispose();
            if(art!=null)art.Dispose();
        }
        base.Dispose(disposing);
    }
    static double Smooth(double t){
        t=Math.Min(1,Math.Max(0,t));return t*t*(3-2*t);
    }
    internal Bitmap PaintArt(int w,int h,bool max){
        // Bound the per-pixel work on high-DPI screens. Scale the premultiplied
        // image once, with no blank frame while the user drags a resize border.
        double ratio=Math.Min(1.0,1050.0/Math.Max(w,h));
        if(ratio>=1)return MakeLayer(w,h,max);
        using(var tmp=MakeLayer(Math.Max(1,(int)Math.Round(w*ratio)),Math.Max(1,(int)Math.Round(h*ratio)),max)){
            var result=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(result)){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.InterpolationMode=InterpolationMode.Bilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(tmp,new Rectangle(0,0,w,h),0,0,tmp.Width,tmp.Height,GraphicsUnit.Pixel);
            }
            return result;
        }
    }
    Bitmap MakeLayer(int w,int h,bool max){
        var bm=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bm)){
            g.CompositingMode=CompositingMode.SourceCopy;
            g.InterpolationMode=InterpolationMode.Bilinear;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            double scale=Math.Max((double)w/art.Width,(double)h/art.Height);
            int rw=(int)Math.Ceiling(scale*art.Width),rh=(int)Math.Ceiling(scale*art.Height);
            g.DrawImage(art,new Rectangle((w-rw)/2,0,rw,rh),0,0,art.Width,art.Height,GraphicsUnit.Pixel);
        }
        var bd=bm.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try{
            int[] pixels=new int[w];
            var edge=new int[w];
            for(int x=0;x<w;x++){
                double fraction=(double)x/w;
                edge[x]=(int)(256*(1-.32*(1-Smooth((fraction-.10)/.15))-.18*Smooth((fraction-.95)/.05)));
            }
            var factors=new int[256];
            for(int y=0;y<h;y++){
                double v=(double)y/h;
                double baseAlpha=(.074+.173*(1-Smooth((v-.30)/.51))+.226*(1-Smooth((v-.16)/.32)))
                      *(.72+.28*Smooth((double)y/56));
                // Calm bright petals where text is likely, preserve the teal sky.
                for(int n=0;n<256;n++)factors[n]=(int)(255*baseAlpha*(1-.25*Smooth((n-110)/110.0)));
                IntPtr row=IntPtr.Add(bd.Scan0,y*bd.Stride);
                Marshal.Copy(row,pixels,0,w);
                for(int x=0;x<w;x++){
                    int c=pixels[x],r=(c>>16)&255,g=(c>>8)&255,b=c&255;
                    int a=(factors[(r*3+g*6+b)/10]*edge[x])>>8;
                    if(!max){
                        int dx=11-Math.Min(x,w-1-x),dy=11-Math.Min(y,h-1-y);
                        if(dx>0&&dy>0&&dx*dx+dy*dy>121)a=0;
                    }
                    pixels[x]=(a<<24)|((r*a/255)<<16)|((g*a/255)<<8)|(b*a/255);
                }
                Marshal.Copy(pixels,0,row,w);
            }
        }finally{bm.UnlockBits(bd);}
        return bm;
    }

    // Cache premultiplied BGRA artwork. DIB sections never contain desktop pixels.
    // Capacity grows in tiles; no per-frame allocations and no empty window frame.
    [StructLayout(LayoutKind.Sequential)]
    struct Info {
        public int size,w,h;
        public short planes,bits;
        public int compression,bytes,xppm,yppm,used,important;
    }
    [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref Info data,uint usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32.dll")]static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,IntPtr source,int sx,int sy,int sw,int sh,uint op);
    [DllImport("gdi32.dll")]static extern int SetStretchBltMode(IntPtr dc,int mode);
    sealed class Surface:IDisposable{
        internal IntPtr dc,bmp,old,data;
        internal int width,height;
        internal Surface(IntPtr bitmap,int w,int h){
            bmp=bitmap;width=w;height=h;
            dc=Win.CreateCompatibleDC(IntPtr.Zero);
            if(dc!=IntPtr.Zero&&bmp!=IntPtr.Zero)old=Win.SelectObject(dc,bmp);
            if(old==IntPtr.Zero){Dispose();throw new InvalidOperationException("No bitmap surface");}
            SetStretchBltMode(dc,3);
        }
        internal static Surface Create(int w,int h){
            w=(w+255)&~255; h=(h+127)&~127;
            var header=new Info{size=40,w=w,h=-h,planes=1,bits=32};
            IntPtr address;
            var dib=CreateDIBSection(IntPtr.Zero,ref header,0,out address,IntPtr.Zero,0);
            return new Surface(dib,w,h){data=address};
        }
        public void Dispose(){
            if(old!=IntPtr.Zero)Win.SelectObject(dc,old);
            if(bmp!=IntPtr.Zero)Win.DeleteObject(bmp);
            if(dc!=IntPtr.Zero)Win.DeleteDC(dc);
            dc=bmp=old=IntPtr.Zero;
        }
    }
    Surface source,buffer;
    internal int Presented;
    internal void Preload(){
        if(source!=null)return;
        using(var bm=MakeLayer(art.Width,art.Height,true))
            source=new Surface(bm.GetHbitmap(Color.FromArgb(0)),bm.Width,bm.Height);
        // The premultiplied surface is sufficient for every subsequent size.
        art.Dispose();art=null;
    }
    // Work only on the app's private top-down BGRA DIB, after GDI is done
    // with it. The unused right/bottom of the live canvas is transparent.
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    const int Rim=12;
    readonly int[] edgeRow=new int[Rim],emptyRow=new int[768];
    int[] pixels=new int[0];
    static int Fade(int pixel,int factor){
        uint c=(uint)pixel,f=(uint)factor;
        uint rb=(((c&0xff00ffu)*f)>>8)&0xff00ffu;
        uint ag=((((c>>8)&0xff00ffu)*f)&0xff00ff00u);
        return (int)(rb|ag);
    }
    static readonly int[] weights={0,0,7,27,55,90,128,166,201,229,249,256};
    static int Weight(int n){return weights[n];}
    void FadeSide(IntPtr row,int start,bool right){
        IntPtr pos=IntPtr.Add(row,start*4);
        Marshal.Copy(pos,edgeRow,0,Rim);
        for(int i=0;i<Rim;i++)
            edgeRow[i]=Fade(edgeRow[i],Weight(right?Rim-1-i:i));
        Marshal.Copy(edgeRow,0,pos,Rim);
    }
    void FinishEdges(int w,int h,Size canvas,bool max){
        if(!GdiFlush())throw new InvalidOperationException("Incomplete GDI frame");
        if(w<2*Rim||h<2*Rim||canvas.Width>buffer.width||canvas.Height>buffer.height||
           canvas.Width-w>emptyRow.Length||buffer.data==IntPtr.Zero)throw new ArgumentException("Bad DIB extent");
        if(pixels.Length<buffer.width)pixels=new int[buffer.width];
        for(int y=0;y<h;y++){
            IntPtr row=IntPtr.Add(buffer.data,checked(y*buffer.width*4));
            if(canvas.Width>w)Marshal.Copy(emptyRow,0,IntPtr.Add(row,w*4),canvas.Width-w);
            if(max)continue;
            int depth=Math.Min(y,h-1-y);
            if(depth<Rim){
                Marshal.Copy(row,pixels,0,w);
                int f=Weight(depth);
                for(int x=0;x<w;x++){
                    int dx=Math.Min(x,w-1-x);
                    int gain=dx<Rim?Math.Min(f,Weight(dx)):f;
                    if(dx<10&&depth<10&&(10-dx)*(10-dx)+(10-depth)*(10-depth)>100)gain=0;
                    pixels[x]=Fade(pixels[x],gain);
                }
                Marshal.Copy(pixels,0,row,w);
            }else{
                FadeSide(row,0,false);
                FadeSide(row,w-Rim,true);
            }
        }
        if(canvas.Height>h){
            Array.Clear(pixels,0,canvas.Width);
            for(int y=h;y<canvas.Height;y++)
                Marshal.Copy(pixels,0,IntPtr.Add(buffer.data,checked(y*buffer.width*4)),canvas.Width);
        }
    }
    readonly Stopwatch clock=Stopwatch.StartNew();
    long trimAfter;
    bool padded;
    Size posted;
    void PostFrame(Point pt,Size sz,int level){
        Point zero=Point.Empty;
        var mix=new Win.Blend{alpha=1,opacity=(byte)level};
        if(!Win.UpdateLayeredWindow(Handle,IntPtr.Zero,ref pt,ref sz,buffer.dc,ref zero,0,ref mix,2))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        posted=sz;
    }
    static int FitAxis(int n,int previous,int limit,int quantum){
        if(n<=previous&&previous-n<=limit)return previous;
        // Extra room only along the axis that has moved. Keep the same DWM
        // allocation when reversing course near a boundary.
        return n>previous?n+quantum:n+quantum/2;
    }
    void SendFrame(Rectangle b,int level,bool max,bool resizing){
        Preload();
        Size canvas=b.Size;
        if(resizing&&!max){
            int w=FitAxis(b.Width,posted.Width,704,480);
            int h=FitAxis(b.Height,posted.Height,416,248);
            if((long)w*h<=17000000)canvas=new Size(w,h);
        }
        if(buffer==null||buffer.width<canvas.Width||buffer.height<canvas.Height){
            var fresh=Surface.Create(canvas.Width,canvas.Height);
            if(buffer!=null)buffer.Dispose();
            buffer=fresh;
        }
        int sw=Math.Min(source.width,(int)Math.Round((double)source.height*b.Width/b.Height));
        int sh=Math.Min(source.height,(int)Math.Round((double)source.width*b.Height/b.Width));
        sh=Math.Max(sh,source.height*9/10);
        if(!StretchBlt(buffer.dc,0,0,b.Width,b.Height,source.dc,(source.width-sw)/2,0,sw,sh,0x00cc0020))
            throw new InvalidOperationException("Scale failed");
        FinishEdges(b.Width,b.Height,canvas,max);
        PostFrame(b.Location,canvas,level);
        padded=canvas!=b.Size;
        trimAfter=clock.ElapsedMilliseconds+145;
        Presented++;
    }
    internal bool CheckEdges(Rectangle b){
        if(posted.Width<b.Width||posted.Height<b.Height||buffer==null)return false;
        var row=new int[posted.Width];
        for(int y=0;y<posted.Height;y++){
            var ptr=IntPtr.Add(buffer.data,checked(y*buffer.width*4));
            if(y<2||y>=b.Height-2){
                Marshal.Copy(ptr,row,0,posted.Width);
                for(int x=0;x<posted.Width;x++)if(row[x]!=0)return false;
            }else{
                if(Marshal.ReadInt64(ptr)!=0)return false;
                int n=posted.Width-b.Width+2;
                Marshal.Copy(IntPtr.Add(ptr,(b.Width-2)*4),row,0,n);
                for(int i=0;i<n;i++)if(row[i]!=0)return false;
            }
        }
        return true;
    }
    IntPtr renderedHandle;
    bool pinned;
    internal void Conceal(){
        if(shown){
            Win.ShowWindow(Handle,0);shown=false;
            if(pinned)Win.SetWindowPos(Handle,new IntPtr(-2),0,0,0,0,0x213);
            pinned=false;
        }
    }
    internal void Put(Rectangle b,bool max,int level,IntPtr target){
        bool active=target!=IntPtr.Zero && Win.GetForegroundWindow()==target;
        bool needsFrame=renderedHandle!=Handle||b.Size!=placed.Size||level!=opacity||max!=maximized;
        bool top=(Win.GetWindowLong(Handle,-20)&8)!=0;
        bool visible=shown&&Win.IsWindowVisible(Handle);
        bool ordered=active?top:(!top&&target!=IntPtr.Zero&&Win.Above(target)==Handle);
        if(!needsFrame&&padded&&clock.ElapsedMilliseconds>=trimAfter){
            PostFrame(b.Location,b.Size,level);
            padded=false;
        }
        if(!needsFrame&&visible&&ordered&&b==placed)return;
        if(needsFrame){
            SendFrame(b,level,max,visible&&b.Size!=placed.Size);
            renderedHandle=Handle;
        }
        if(target!=IntPtr.Zero&&!Win.Drawable(target)){Conceal();return;}
        active=target!=IntPtr.Zero&&Win.GetForegroundWindow()==target;
        uint flags=0x01|0x10|0x200;
        if(!visible)flags|=0x40;
        if(needsFrame)flags|=0x02;
        IntPtr after=IntPtr.Zero;
        if(active){
            after=new IntPtr(-1);
            if(top)flags|=0x04;
        }else{
            if(top)Win.SetWindowPos(Handle,new IntPtr(-2),0,0,0,0,0x213);
            after=target==IntPtr.Zero?IntPtr.Zero:Win.Above(target);
            if(after==Handle)flags|=0x04;
            else if(after!=IntPtr.Zero&&(Win.GetWindowLong(after,-20)&8)!=0)after=IntPtr.Zero;
        }
        if(!(visible&&needsFrame&&ordered)&&!Win.SetWindowPos(Handle,after,b.X,b.Y,0,0,flags))return;
        placed=b;opacity=level;maximized=max;pinned=active;shown=true;
    }
}

internal sealed class MonitorContext:ApplicationContext{
    Glass glass;
    readonly Timer timer=new Timer();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem pause=new ToolStripMenuItem("暂停壁纸");
    readonly int[] values={108,155,198,226,255};
    readonly string[] names={"极淡","轻柔","阅读","均衡","花枝更清晰"};
    readonly ToolStripMenuItem[] levels=new ToolStripMenuItem[5];
    int choice=2,pid;
    bool paused;
    int failures;
    IntPtr previousForeground;
    long nextSearch;
    IntPtr last;
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly Icon flower;
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    static Icon IconFlower(){
        using(var b=new Bitmap(32,32)){
            using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var dark=new SolidBrush(Color.FromArgb(13,81,91)))g.FillEllipse(dark,0,0,32,32);
                g.TranslateTransform(16,16);
                for(int n=0;n<5;n++){
                    g.FillEllipse(Brushes.Ivory,-4.5f,-13,9,12);
                    g.RotateTransform(72);
                }
                g.FillEllipse(Brushes.Goldenrod,-3,-3,6,6);
            }
            IntPtr ptr=b.GetHicon();
            try{using(var ico=Icon.FromHandle(ptr))return (Icon)ico.Clone();}
            finally{DestroyIcon(ptr);}
        }
    }
    internal MonitorContext(){
        try{
            int n;
            if(int.TryParse(File.ReadAllText(Program.FileAt("level.txt")),out n)&&n>=0&&n<5)choice=n;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        flower=IconFlower();
        tray.Icon=flower;
        var title=new ToolStripMenuItem("杏花  ·  ChatGPT 壁纸");
        title.Enabled=false;menu.Items.Add(title);
        menu.Items.Add(new ToolStripSeparator());
        for(int n=0;n<levels.Length;n++){
            int index=n;
            var item=new ToolStripMenuItem(names[n]);
            item.Click+=delegate{
                choice=index;paused=false;Mark();
                try{File.WriteAllText(Program.FileAt("level.txt"),choice.ToString());}
                catch(Exception){tray.ShowBalloonTip(2500,"杏花","本次浓度已调整，未能保存偏好。",ToolTipIcon.Info);}
            };
            levels[n]=item;
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);
        pause.Click+=Toggle;
        menu.Items.Add("打开壁纸目录",null,delegate{ Process.Start("explorer.exe","\""+AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')+"\""); });
        menu.Items.Add("退出",null,delegate{ExitThread();});
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=Toggle;
        tray.Visible=true;
        timer.Tick+=delegate{
            try{Follow();failures=0;}
            catch(Exception){
                if(++failures<5){timer.Interval=150;return;}
                paused=true;Mark();
                tray.ShowBalloonTip(4000,"杏花","显示暂不可用，请从托盘恢复。",ToolTipIcon.Warning);
            }
        };
        Mark();
    }
    void Mark(){
        for(int n=0;n<levels.Length;n++)levels[n].Checked=n==choice;
        if(paused)StopMonitoring();
        else if(!timer.Enabled){timer.Interval=32;timer.Start();}
        UpdateLabel();
    }
    void UpdateLabel(){
        tray.Text="杏花 · "+(paused?"暂停中":glass==null?"智能休眠":names[choice])+"  |  双击暂停或恢复";
        pause.Text=paused?"恢复壁纸":"暂停壁纸";
    }
    void Toggle(object sender,EventArgs args){paused=!paused;Mark();}
    // Receive geometry changes only, out of process and scoped to the selected
    // window's process and thread. No keyboard/mouse events or UI text.
    delegate void GeometryNotice(IntPtr reg,uint what,IntPtr h,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint lo,uint hi,IntPtr module,GeometryNotice cb,uint process,uint thread,uint mode);
    [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
    GeometryNotice onLocation;
    IntPtr registration;
    bool drawing;
    void Subscribe(IntPtr target){
        if(registration!=IntPtr.Zero){UnhookWinEvent(registration);registration=IntPtr.Zero;}
        if(target==IntPtr.Zero)return;
        int id;uint thread=Win.GetWindowThreadProcessId(target,out id);
        if(id<=0||thread==0)return;
        if(onLocation==null)onLocation=Changed;
        registration=SetWinEventHook(0x800b,0x800b,IntPtr.Zero,onLocation,(uint)id,thread,2);
    }
    void Changed(IntPtr reg,uint what,IntPtr h,int obj,int child,uint thread,uint time){
        if(glass==null||drawing||paused||reg!=registration||last!=h||obj!=0||child!=0)return;
        drawing=true;
        try{
            if(!Win.Drawable(h)){glass.Conceal();return;}
            var b=Win.Bounds(h);
            if(b.Width>=190&&b.Height>=145&&(long)b.Width*b.Height<=34000000)
                glass.Put(b,Win.IsZoomed(h),values[choice],h);
        }catch(Exception){/* The independent timer retries after a transient resize. */}
        finally{drawing=false;}
    }
    const int GraceMs=10000, IdlePollMs=400, RecoveryMs=15000;
    long releaseAt;
    IntPtr hidden;
    int hiddenPid;
    void SetInterval(int ms){if(timer.Interval!=ms)timer.Interval=ms;}
    void FreeRenderer(){
        if(glass==null)return;
        Glass old=glass;
        glass=null;
        old.Conceal();
        old.Dispose(); // destroys the layered HWND and both GDI surfaces
        releaseAt=0;
        UpdateLabel();
    }
    void StopMonitoring(){
        timer.Stop();
        Subscribe(IntPtr.Zero);
        last=hidden=previousForeground=IntPtr.Zero;
        pid=hiddenPid=0;
        nextSearch=releaseAt=0;
        FreeRenderer();
    }
    static bool SameWindow(IntPtr h,int expected){
        int owner;
        return h!=IntPtr.Zero&&Win.GetWindowThreadProcessId(h,out owner)!=0&&owner==expected;
    }
    static bool Eligible(IntPtr h){
        return Win.Drawable(h)&&(Win.GetWindowLong(h,-20)&0x80)==0&&Win.LargeEnough(Win.Bounds(h),h);
    }
    // A sleeping tick normally only compares native handles. No drawing, PNG
    // decoding, process enumeration or window enumeration on that fast path.
    IntPtr LookForClient(IntPtr fg,long now){
        if(hidden!=IntPtr.Zero){
            if(!SameWindow(hidden,hiddenPid)){
                hidden=IntPtr.Zero;
                FreeRenderer();
                nextSearch=0;
            }else if(Win.Drawable(hidden)){
                return hidden;
            }
        }
        if(fg!=previousForeground&&Eligible(fg)){
            int id;
            if(Win.GetWindowThreadProcessId(fg,out id)!=0&&Win.Official(fg,id))return fg;
        }
        if(now<nextSearch)return IntPtr.Zero;
        nextSearch=now+RecoveryMs;
        return Win.FindClient(); // fallback for a client that opened behind another window
    }
    void Follow(){
        if(paused)return;
        var fg=Win.GetForegroundWindow();
        long now=watch.ElapsedMilliseconds;
        if(last!=IntPtr.Zero&&(!SameWindow(last,pid)||!Win.Drawable(last))){
            Subscribe(IntPtr.Zero);
            if(glass!=null)glass.Conceal();
            hidden=last;hiddenPid=pid;
            last=IntPtr.Zero;
            nextSearch=0;releaseAt=now+GraceMs;
        }
        IntPtr candidate=last;
        if(last==IntPtr.Zero){
            candidate=LookForClient(fg,now);
        }else if(fg!=previousForeground&&fg!=last&&fg!=IntPtr.Zero){
            int id;
            Win.GetWindowThreadProcessId(fg,out id);
            if(id==pid&&Eligible(fg)&&Win.Official(fg,id))candidate=fg;
        }
        previousForeground=fg;
        if(candidate==IntPtr.Zero){
            if(glass!=null&&now>=releaseAt)FreeRenderer();
            SetInterval(glass==null?IdlePollMs:95);
            return;
        }
        if(glass==null){
            var created=new Glass();
            try{created.Preload();}
            catch{created.Dispose();nextSearch=0;throw;}
            glass=created;
            UpdateLabel();
        }
        if(candidate!=last){
            last=candidate;
            hidden=IntPtr.Zero;releaseAt=0;
            Win.GetWindowThreadProcessId(last,out pid);
            Subscribe(last);
        }
        SetInterval(fg==last?32:80);
        var b=Win.Bounds(last);
        if(b.Width<190||b.Height<145||(long)b.Width*b.Height>34000000){
            glass.Conceal();return;
        }
        glass.Put(b,Win.IsZoomed(last),values[choice],last);
        if(!Win.Drawable(last))glass.Conceal();
    }
    protected override void ExitThreadCore(){
        StopMonitoring();
        tray.Visible=false;
        timer.Dispose();tray.Dispose();menu.Dispose();flower.Dispose();
        base.ExitThreadCore();
    }

}
internal static class Program{
    internal static string FileAt(string name){return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name);}
    // This check uses only our own sample geometry and the painting, no desktop pixels.
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("msimg32.dll")]static extern bool AlphaBlend(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,Win.Blend blend);
    // Probe only in-memory bitmaps. Nothing is sampled from a real window.
    static string TestBlend(Bitmap bitmap){
        int w=bitmap.Width,h=bitmap.Height;
        using(var canvas=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
            using(var gr=Graphics.FromImage(canvas))gr.Clear(Color.FromArgb(18,52,61));
            IntPtr bg=canvas.GetHbitmap(Color.FromArgb(0)),fg=bitmap.GetHbitmap(Color.FromArgb(0));
            if(bg==IntPtr.Zero||fg==IntPtr.Zero)throw new Exception("Bitmap allocation");
            IntPtr a=CreateCompatibleDC(IntPtr.Zero),b=CreateCompatibleDC(IntPtr.Zero);
            var p=SelectObject(a,bg);var q=SelectObject(b,fg);
            try{
                if(!AlphaBlend(a,0,0,w,h,b,0,0,w,h,new Win.Blend{opacity=198,alpha=1}))throw new Exception("Blend");
                int lo=255,hi=0,peak=0;
                for(int x=20;x<w-20;x+=8)for(int y=5;y<h;y+=9){
                    int green=(int)(GetPixel(a,x,y)>>8)&255;
                    if(y<h/3){lo=Math.Min(lo,green);hi=Math.Max(hi,green);}
                    if(y>h*4/5)peak=Math.Max(peak,Math.Abs(green-52));
                }
                if(hi-lo<35||peak>16)throw new Exception("Unexpected composition "+lo+" "+hi+" "+peak);
                return "PASS synthetic GDI composition, green range "+lo+".."+hi+", bottom deviation "+peak;
            }finally{
                SelectObject(a,p);SelectObject(b,q);DeleteDC(a);DeleteDC(b);DeleteObject(bg);DeleteObject(fg);
            }
        }
    }
    static void Test(){
        var results=new StringBuilder();
        using(var g=new Glass()){
            foreach(Size s in new[]{new Size(1280,800),new Size(2560,1380),new Size(820,1040)}){
                var sw=Stopwatch.StartNew();
                using(Bitmap bitmap=g.PaintArt(s.Width,s.Height,false)){
                    int top=0,body=0,bottom=0;
                    if(s.Width==1280)results.AppendLine(TestBlend(bitmap));
                    for(int y=0;y<s.Height;y+=5)for(int x=0;x<s.Width;x+=5){
                        int a=bitmap.GetPixel(x,y).A*198/255;
                        if(y<s.Height/4)top=Math.Max(top,a);
                        if(y>=s.Height/2)body=Math.Max(body,a);
                        if(y>=s.Height*4/5)bottom=Math.Max(bottom,a);
                    }
                    if(top<80||top>100||body>45||bottom>17)throw new Exception("Alpha test failed");
                    results.AppendLine(s+" max alpha (of 255) "+top+"/"+body+"/"+bottom+" "+sw.ElapsedMilliseconds+"ms");
                }
            }
            IntPtr initial=Win.GetForegroundWindow();
            foreach(var b in new[]{new Rectangle(-8800,-8800,512,380),new Rectangle(-8600,-8550,512,380),new Rectangle(-8650,-8290,800,512)}){
                g.Put(b,false,198,IntPtr.Zero);
                Win.Rect rc;
                if(!Win.GetWindowRect(g.Handle,out rc)||!Win.IsWindowVisible(g.Handle)||rc.l!=b.Left||rc.t!=b.Top||rc.r!=b.Right||rc.b!=b.Bottom)throw new Exception("Window geometry check failed");
                if((Win.GetWindowLong(g.Handle,-20)&0x08080020)!=0x08080020)throw new Exception("Window flags");
                g.Conceal();
                if(Win.IsWindowVisible(g.Handle))throw new Exception("Hide");
            }
            var timing=Stopwatch.StartNew();
            int frames=g.Presented;
            for(int i=0;i<60;i++){
                var box=new Rectangle(-8200+i,-8100+i,1300+3*i,820+i);
                g.Put(box,false,198,IntPtr.Zero);
                if(!Win.IsWindowVisible(g.Handle))throw new Exception("Hidden during live resize");
                if(i%11==0&&!g.CheckEdges(box))throw new Exception("Nonzero edge pixel");
            }
            if(g.Presented-frames!=60)throw new Exception("Missing frame");
            long scaled=timing.ElapsedMilliseconds;timing.Restart();
            for(int i=0;i<60;i++){
                g.Put(new Rectangle(-8100+i,-8100+i,1477,879),false,198,IntPtr.Zero);
                if(!Win.IsWindowVisible(g.Handle))throw new Exception("Hidden during move");
            }
            if(g.Presented-frames!=60)throw new Exception("Redundant paint");
            results.AppendLine("PASS 60 live resizes in "+scaled+"ms; 60 moves in "+timing.ElapsedMilliseconds+"ms, zero hidden frames");
            System.Threading.Thread.Sleep(180);
            var finalBox=new Rectangle(-8041,-8041,1477,879);
            g.Put(finalBox,false,198,IntPtr.Zero);
            Win.Rect end;
            if(!Win.GetWindowRect(g.Handle,out end)||end.r!=finalBox.Right||end.b!=finalBox.Bottom||!g.CheckEdges(finalBox))
                throw new Exception("Final trim failed");
            results.AppendLine("PASS transparent padding, feathered perimeter, exact final trim");
            g.Conceal();
            results.AppendLine("PASS geometry, no-activate flags, transparent, hidden. Focus retained: "+(initial==Win.GetForegroundWindow()));
        }
        File.WriteAllText(FileAt("test-result.txt"),results.ToString());
    }
    [STAThread] static int Main(string[] args){
        Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool check=args.Length==1&&args[0]=="--check";
        try{
            if(check){Test();return 0;}
            bool first;
            using(var mutex=new System.Threading.Mutex(true,@"Local\AlmondGlass.94DB601A",out first)){
                if(!first)return 0;
                Application.Run(new MonitorContext());
                GC.KeepAlive(mutex);
            }
            return 0;
        }catch(Exception e){
            if(check)File.WriteAllText(FileAt("test-result.txt"),e.ToString());
            else MessageBox.Show("杏花壁纸未能加载。请检查同目录的 Almond.png。\n"+e.Message,"杏花");
            return 1;
        }
    }
}

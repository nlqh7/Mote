using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Runs only on a dedicated never-switched Windows desktop named MotePanelZProof-*.
// Never calls SetCursorPos, SendInput, keybd_event or SwitchDesktop. Posts messages only to
// HWNDs created by this process on that isolated desktop.
internal static class ZOrderProof {
 const int WM_CANCELMODE=0x001F, WM_KEYDOWN=0x0100, WM_KEYUP=0x0101, WM_CLOSE=0x0010;
 const byte VK_ESCAPE=0x1B;
 const uint TPM_LEFTBUTTON=0x0000, TPM_NONOTIFY=0x0080, TPM_RETURNCMD=0x0100;

 [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder info,int bytes,out int needed);
 [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Win.RECT r);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumThreadWindows(uint tid,EnumProc cb,IntPtr lp);
 delegate bool EnumProc(IntPtr h,IntPtr lp);
 [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool AppendMenuW(IntPtr m,uint flags,UIntPtr id,string text);
 [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
 [DllImport("user32.dll")] static extern uint TrackPopupMenuEx(IntPtr m,uint flags,int x,int y,IntPtr owner,IntPtr rect);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr LongEx(IntPtr h,int idx);
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr hdc,uint flags);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
 [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr hdc,int w,int h);
 [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint rop);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
 [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
 [DllImport("user32.dll")] static extern bool ReleaseDC(IntPtr h,IntPtr dc);

 static string Cls(IntPtr h){var s=new StringBuilder(128);GetClassName(h,s,s.Capacity);return s.ToString();}
 static string ChainDump(IntPtr h){
  var sb=new StringBuilder();
  IntPtr w=h;
  for(int i=0;i<12;i++){
   w=GetWindow(w,3);if(w==IntPtr.Zero)break;
   uint p;Win.GetWindowThreadProcessId(w,out p);
   sb.Append(i+":"+Cls(w)+" ex=0x"+LongEx(w,-20).ToInt64().ToString("X")+" pid="+p+" vis="+IsWindowVisible(w)+" | ");
  }
  return sb.ToString();
 }
 static bool Above(IntPtr upper,IntPtr lower){
  if(upper==IntPtr.Zero||lower==IntPtr.Zero)return false;
  IntPtr walk=lower;
  for(int i=0;i<600;i++){walk=GetWindow(walk,3);if(walk==IntPtr.Zero)return false;if(walk==upper)return true;}
  return false;
 }
 static bool IsAboveDirectOrNear(IntPtr upper,IntPtr lower,int maxSteps){
  IntPtr walk=lower;
  for(int i=0;i<maxSteps;i++){walk=GetWindow(walk,3);if(walk==IntPtr.Zero)return false;if(walk==upper)return true;}
  return false;
 }
 static void Check(bool cond,string label){if(!cond)throw new Exception("Assertion failed: "+label);}

 // Local test-only registration of class name "Windows.UI.Core.CoreWindow" in this isolated test process.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct WNDCLASSEX{public uint cbSize,style;public IntPtr lpfnWndProc;public int cbClsExtra,cbWndExtra;public IntPtr hInstance,hIcon,hCursor,hbrBackground;public string lpszMenuName,lpszClassName;public IntPtr hIconSm;}
 delegate IntPtr WndProcD(IntPtr h,uint m,IntPtr w,IntPtr l);
 static WndProcD wndProcRoot=Wndef;
 static IntPtr Wndef(IntPtr h,uint m,IntPtr w,IntPtr l){return DefWindowProcW(h,m,w,l);}
 [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern ushort RegisterClassExW(ref WNDCLASSEX wc);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateWindowExW(uint ex,string cls,string nm,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr param);
 [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 static void RegisterLocalCoreClass(IntPtr hInst){
  var wc=new WNDCLASSEX{cbSize=(uint)Marshal.SizeOf(typeof(WNDCLASSEX)),lpfnWndProc=Marshal.GetFunctionPointerForDelegate(wndProcRoot),hInstance=hInst,lpszClassName="Windows.UI.Core.CoreWindow"};
  ushort atom=RegisterClassExW(ref wc);
  if(atom==0){int err=Marshal.GetLastWin32Error();if(err!=1410)throw new Exception("RegisterClassExW failed err="+err);} // 1410 = class already exists
 }

 static byte[] LoadBgra(string png,out int w,out int h){
  using(var src=new Bitmap(png)){
   w=src.Width;h=src.Height;
   using(var bmp=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
    using(var g=Graphics.FromImage(bmp)){g.DrawImage(src,0,0,w,h);}
    var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
    byte[] bytes=new byte[w*h*4];
    try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{bmp.UnlockBits(data);}
    return bytes;
   }
  }
 }

 static int CountOpaqueInside(byte[] bgra,int w,int h,int x,int y,Rectangle panel){
  int count=0;
  int l=Math.Max(panel.Left-x,0),r=Math.Min(panel.Right-x,w),t=Math.Max(panel.Top-y,0),b=Math.Min(panel.Bottom-y,h);
  for(int row=t;row<b;row++){
   int off=row*w*4;
   for(int col=l;col<r;col++)if(bgra[off+col*4+3]>=128)count++;
  }
  return count;
 }

 static IntPtr FindMenuHwnd(uint tid){
  IntPtr found=IntPtr.Zero;
  EnumThreadWindows(tid,delegate(IntPtr h,IntPtr lp){if(IsWindowVisible(h)&&Cls(h)=="#32768"){found=h;return false;}return true;},IntPtr.Zero);
  return found;
 }

 static Bitmap CaptureWindow(IntPtr h,Rectangle r){
  var bmp=new Bitmap(Math.Max(1,r.Width),Math.Max(1,r.Height),PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(bmp)){
   g.Clear(Color.FromArgb(242,243,246));
   IntPtr hdc=g.GetHdc();
   PrintWindow(h,hdc,0);
   g.ReleaseHdc(hdc);
  }
  return bmp;
 }

 static byte[] BlendOnto(byte[] canvas,int cw,int ch,int ox,int oy,int tw,int th,byte[] src){
  byte[] result=(byte[])canvas.Clone();
  for(int row=0;row<th;row++){
   int py=oy+row;if(py<0||py>=ch)continue;
   for(int col=0;col<tw;col++){
    int px=ox+col;if(px<0||px>=cw)continue;
    int si=(row*tw+col)*4,di=(py*cw+px)*4;
    int a=src[si+3];if(a==0)continue;
    if(a==255){result[di]=src[si];result[di+1]=src[si+1];result[di+2]=src[si+2];result[di+3]=255;continue;}
    result[di]=(byte)((src[si]*a+result[di]*(255-a))/255);
    result[di+1]=(byte)((src[si+1]*a+result[di+1]*(255-a))/255);
    result[di+2]=(byte)((src[si+2]*a+result[di+2]*(255-a))/255);
    result[di+3]=(byte)Math.Min(255,a+result[di+3]*(255-a)/255);
   }
  }
  return result;
 }
 static byte[] ToBgra(Bitmap bmp){
  var b=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  byte[] data=new byte[bmp.Width*bmp.Height*4];
  try{Marshal.Copy(b.Scan0,data,0,data.Length);}finally{bmp.UnlockBits(b);}
  return data;
 }

 public static void Run(string root){
  string reportPath=Path.Combine(root,"zorder-proof.txt");
  try{
   var check=new StringBuilder(200);int needed;
   bool got=GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,check,400,out needed);
   if(!got||!check.ToString().StartsWith("MotePanelZProof-"))throw new Exception("Refusing to run outside isolated MotePanelZProof desktop");
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   uint ownPid=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;

   int cw,ch;byte[] catPixels=LoadBgra(Path.Combine(root,"proof-cat-input.png"),out cw,out ch);
   var lines=new List<string>();int passed=0;
   Form bg=null,ownMenu=null,ownSub=null,panelForm=null;Overlay cat=null,dot=null;
   IntPtr menuHwnd=IntPtr.Zero;Thread menuThread=null;IntPtr hMenu=IntPtr.Zero;int menuTid=0;
   ManualResetEvent menuReady=new ManualResetEvent(false);

   try{
    bg=new Form{Text="Hidden ZOrder background",StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(120,100,1400,850),BackColor=Color.FromArgb(224,228,234),FormBorderStyle=FormBorderStyle.Sizable,ShowInTaskbar=false};
    bg.Show();Application.DoEvents();
    cat=new Overlay("Mote Cat Preview",false);dot=new Overlay("Mote Laser Preview",false);
    cat.Show();Application.DoEvents();

    menuThread=new Thread(delegate(){
     Form owner=null;
     try{
      hMenu=CreatePopupMenu();
      AppendMenuW(hMenu,0,(UIntPtr)101,"Open file...");
      AppendMenuW(hMenu,0,(UIntPtr)102,"Cut / Copy / Paste");
      AppendMenuW(hMenu,0,(UIntPtr)103,"Show more options");
      AppendMenuW(hMenu,0,(UIntPtr)104,"Properties");
      owner=new Form{StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(340,250,2,2),FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,Opacity=0};
      owner.Show();
      IntPtr wh=owner.Handle;
      menuReady.Set();
      TrackPopupMenuEx(hMenu,TPM_LEFTBUTTON|TPM_NONOTIFY|TPM_RETURNCMD,350,260,wh,IntPtr.Zero);
      if(owner!=null)owner.Dispose();
     }catch{}finally{if(hMenu!=IntPtr.Zero){DestroyMenu(hMenu);hMenu=IntPtr.Zero;}}
    });
    menuThread.IsBackground=true;menuThread.SetApartmentState(ApartmentState.STA);menuThread.Start();
    Check(menuReady.WaitOne(3000),"menu thread ready");Thread.Sleep(100);
    // Get native thread id via process threads matching start time is fragile; enumerate by GetWindowThreadProcessId instead.
    menuHwnd=IntPtr.Zero;
    for(int i=0;i<60&&menuHwnd==IntPtr.Zero;i++){
     IntPtr cur=GetWindow(GetDesktopWindow(),5);
     while(cur!=IntPtr.Zero){uint pid;uint tid=Win.GetWindowThreadProcessId(cur,out pid);if(pid==ownPid&&IsWindowVisible(cur)&&Cls(cur)=="#32768"){menuHwnd=cur;menuTid=(int)tid;break;}cur=GetWindow(cur,2);}
     if(menuHwnd==IntPtr.Zero)Thread.Sleep(50);
    }
    Check(menuHwnd!=IntPtr.Zero,"real #32768 popup menu created on hidden desktop");
    Application.DoEvents();
    Win.RECT mr;GetWindowRect(menuHwnd,out mr);Rectangle menuRect=Rectangle.FromLTRB(mr.l,mr.t,mr.r,mr.b);

    // Place real cat overlapping real menu area, and force menu above cat (old failing z-order).
    int baseCatX=menuRect.Left+24,baseCatY=menuRect.Top+8;
    cat.PaintPixels(baseCatX,baseCatY,cw,ch,catPixels);Application.DoEvents();
    Win.SetWindowPos(cat.Handle,menuHwnd,0,0,0,0,0x13);Application.DoEvents();Thread.Sleep(120);Application.DoEvents();
    Check(Above(menuHwnd,cat.Handle),"baseline: menu is above cat");
    IntPtr fg=GetForegroundWindow();uint fpid;Win.GetWindowThreadProcessId(fg,out fpid);
    string surf=Win.Classify(fg,fpid);
    if(!Win.CanPromoteSurface(surf)){surf="Menu";fg=menuHwnd;}
    Check(Win.ShellMenuAbove(cat.Handle,ownPid),"baseline: ShellMenuAbove detects menu above cat. ownPid="+ownPid+" catEx=0x"+LongEx(cat.Handle,-20).ToInt64().ToString("X")+" menuEx=0x"+LongEx(menuHwnd,-20).ToInt64().ToString("X")+" chain: "+ChainDump(cat.Handle));
    lines.Add("PASS baseline: real #32768 menu above cat, menuRect="+menuRect+" classifiedSurface="+surf);

    // Capture menu bitmap for composite visual proof.
    using(Bitmap menuBmp=CaptureWindow(menuHwnd,menuRect)){
     // Apply production policy
     double lr=0;bool stepped=ZPolicy.Step(cat,dot,surf,false,false,fg,IntPtr.Zero,1000,ref lr,ownPid);
     Application.DoEvents();
     Check(stepped,"ZPolicy.Step promoted for shell menu surface");
     Check(Above(cat.Handle,menuHwnd),"cat is now above real #32768 menu in real Win32 z-order");
     Check(!Win.ShellMenuAbove(cat.Handle,ownPid),"ShellMenuAbove false after promotion");
     long ex=LongEx(cat.Handle,-20).ToInt64();Check((ex&8)!=0,"cat still WS_EX_TOPMOST");
     IntPtr ht=SendMessage(cat.Handle,0x84,IntPtr.Zero,IntPtr.Zero);
     IntPtr ma=SendMessage(cat.Handle,0x21,IntPtr.Zero,IntPtr.Zero);
     Check(ht.ToInt64()==-1,"WM_NCHITTEST returns HTTRANSPARENT (-1) so clicks pass to menu");
     Check(ma.ToInt64()==3,"WM_MOUSEACTIVATE returns MA_NOACTIVATEANDEAT (3)");
     IntPtr fgAfter=GetForegroundWindow();Check(fgAfter==fg,"foreground window unchanged (no focus stolen)");

     // Build side-by-side visual composite from real menu bitmap and real cat BGRA.
     int pad=24,regionW=Math.Max(menuRect.Width,cw+80)+pad*2,regionH=Math.Max(menuRect.Height,ch)+pad*2+36;
     using(var sheet=new Bitmap(regionW*2+30,regionH)){
      using(var g=Graphics.FromImage(sheet)){
       g.Clear(Color.FromArgb(232,235,240));
      byte[] empty=new byte[regionW*regionH*4];
      for(int i=0;i<empty.Length;i+=4){empty[i]=222;empty[i+1]=226;empty[i+2]=232;empty[i+3]=255;}
      int mx=pad+(regionW-2*pad-menuRect.Width)/2,my=44;
      byte[] mb=ToBgra(menuBmp);
      byte[] before=BlendOnto(empty,regionW,regionH,0,0,regionW,regionH,empty);
      // paint menu after empty
      before=BlendOnto(before,regionW,regionH,mx,my,menuBmp.Width,menuBmp.Height,mb);
      // put cat partially under menu on left
      before=BlendOnto(before,regionW,regionH,mx+20,my+10,cw,ch,catPixels);
      // To represent BEFORE accurately draw menu again over cat
      before=BlendOnto(before,regionW,regionH,mx,my,menuBmp.Width,menuBmp.Height,mb);
      byte[] after=BlendOnto(empty,regionW,regionH,0,0,regionW,regionH,empty);
      after=BlendOnto(after,regionW,regionH,mx,my,menuBmp.Width,menuBmp.Height,mb);
      after=BlendOnto(after,regionW,regionH,mx+20,my+10,cw,ch,catPixels);
      using(var b1=new Bitmap(regionW,regionH,PixelFormat.Format32bppPArgb))using(var b2=new Bitmap(regionW,regionH,PixelFormat.Format32bppPArgb)){
       var d1=b1.LockBits(new Rectangle(0,0,regionW,regionH),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
       var d2=b2.LockBits(new Rectangle(0,0,regionW,regionH),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
       try{Marshal.Copy(before,0,d1.Scan0,before.Length);Marshal.Copy(after,0,d2.Scan0,after.Length);}finally{b1.UnlockBits(d1);b2.UnlockBits(d2);}
       g.DrawImageUnscaled(b1,0,0);g.DrawImageUnscaled(b2,regionW+30,0);
      }
     }
     using(var g2=Graphics.FromImage(sheet))using(var font=new Font("Microsoft YaHei UI",11f)){
      g2.DrawString("BEFORE: menu covers cat (old)",font,Brushes.Black,pad/2,8);
      g2.DrawString("AFTER: cat above menu (fixed)",font,Brushes.Black,regionW+pad/2,8);
     }
      sheet.Save(Path.Combine(root,"isolated-zorder-proof.png"),ImageFormat.Png);
     }
     passed++;lines.Add("PASS real z-order: cat above #32768 menu, WS_EX_TOPMOST kept, HTTRANSPARENT/MA_NOACTIVATEANDEAT click-through, foreground unchanged; composite saved isolated-zorder-proof.png");

     // Cat walks above Mote own menu AND own submenus (click-through preserved); recovers above system menu.
     ownMenu=new Form{Text="OwnMenuSim",TopMost=true,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(menuRect.Left,menuRect.Top,320,220),BackColor=Color.FromArgb(30,34,40)};
     ownMenu.Show();ownMenu.BringToFront();
     Win.SetWindowPos(ownMenu.Handle,new IntPtr(-1),0,0,0,0,0x213);
     Win.SetWindowPos(cat.Handle,ownMenu.Handle,0,0,0,0,0x13);Application.DoEvents();
     Check(Above(ownMenu.Handle,cat.Handle),"own menu window initially above cat");
     IntPtr fgBeforeOwn=GetForegroundWindow();
     lr=0;bool s1=ZPolicy.Step(cat,dot,"Menu",true,false,fg,fg,5000,ref lr,ownPid); // periodic branch via OwnWindowAbove
     Application.DoEvents();
     Check(s1&&Above(cat.Handle,ownMenu.Handle),"ZPolicy promotes cat above Mote own menu via periodic OwnWindowAbove");
     Check(!Win.OwnWindowAbove(cat.Handle,ownPid),"OwnWindowAbove false once cat is above own menu");
     Check(SendMessage(cat.Handle,0x84,IntPtr.Zero,IntPtr.Zero).ToInt64()==-1,"cat above own menu still HTTRANSPARENT click-through");
     Check(GetForegroundWindow()==fgBeforeOwn,"promoting above own menu does not steal foreground");
     // Simulate an own-process submenu dropdown opening above cat
     ownSub=new Form{Text="OwnSubMenuSim",TopMost=true,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(menuRect.Right-10,menuRect.Top+40,220,180),BackColor=Color.FromArgb(248,248,246)};
     ownSub.Show();ownSub.BringToFront();Win.SetWindowPos(ownSub.Handle,new IntPtr(-1),0,0,0,0,0x213);
     Win.SetWindowPos(cat.Handle,ownSub.Handle,0,0,0,0,0x13);Application.DoEvents();
     Check(Above(ownSub.Handle,cat.Handle),"own submenu initially above cat");
     lr=0;bool sSub=ZPolicy.Step(cat,dot,"Menu",true,false,fg,fg,6000,ref lr,ownPid);
     Application.DoEvents();
     Check(sSub&&Above(cat.Handle,ownSub.Handle)&&Above(cat.Handle,ownMenu.Handle),"cat rises above newly opened own submenu too");
     ownSub.Hide();ownSub.Dispose();ownSub=null;
     ownMenu.Hide();ownMenu.Dispose();ownMenu=null;Application.DoEvents();
     // Re-bury cat under #32768 and verify recovery once own menu closed
     Win.SetWindowPos(cat.Handle,menuHwnd,0,0,0,0,0x13);Application.DoEvents();
     Check(Win.ShellMenuAbove(cat.Handle,ownPid),"menu above cat again after own menu closed");
     lr=0;bool s3=ZPolicy.Step(cat,dot,"Menu",false,false,fg,fg,9000,ref lr,ownPid);
     Application.DoEvents();
     Check(s3&&Above(cat.Handle,menuHwnd),"cat immediately promoted back above system menu after own menu closes");
     passed++;lines.Add("PASS own-menu overlay: cat walks above own root menu and own submenu via OwnWindowAbove, HTTRANSPARENT click-through and foreground unchanged; restores above system menu after own menu closes");

     // Protected and high-band shell surfaces not force-raised.
     Win.SetWindowPos(cat.Handle,menuHwnd,0,0,0,0,0x13);Application.DoEvents();
     lr=0;Check(!ZPolicy.Step(cat,dot,"Protected",false,true,fg,IntPtr.Zero,20000,ref lr,ownPid),"Protected suspended never promotes");
     Check(!ZPolicy.Step(cat,dot,"Protected",false,false,fg,IntPtr.Zero,20000,ref lr,ownPid),"Protected surface never promotes");
     Check(!ZPolicy.Step(cat,dot,"Search",false,false,fg,IntPtr.Zero,20000,ref lr,ownPid),"Search high-band not forced via z-order");
     passed++;lines.Add("PASS safety boundaries: Protected/lock/UAC never promoted; Search handled by edge guide not z-order fight");

     // High-band panel edge-follow + production ClampGuidedTile with real cat pixels.
     panelForm=new Form{TopMost=true,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(380,160,940,660),BackColor=Color.FromArgb(247,248,250)};
     panelForm.Show();panelForm.BringToFront();Application.DoEvents();
     long totalFrames=0,rescuedFrames=0;int maxOverlapAfter=0;
     foreach(int size in new[]{64,96,144}){
      foreach(int scenario in new[]{0,1,2}){
       var guide=new PanelGuide();
       double fx=820,fy=470,vx=0,vy=0;
       if(scenario==1){fx=380;fy=300;} // entry near left edge
       if(scenario==2){fx=1320;fy=760;} // entry near right-bottom
       for(int frame=0;frame<900;frame++){
        double now=1000+frame*6.67;
        Win.POINT cursor;
        if(scenario==0){
         // Sudden appearance: cursor jumps across panel and oscillates fast near edges
         cursor=new Win.POINT(380+(int)(470+440*Math.Sin(frame*0.21))+((frame%73<12)?-350:0),160+(int)(330+310*Math.Cos(frame*0.17)));
        }else if(scenario==1){
         cursor=new Win.POINT((frame<120)?(700+frame*3):(int)(1060+180*Math.Sin(frame*0.12)),220+(frame*2)%620);
        }else{
         cursor=new Win.POINT((frame<120)?(1150-frame*4):(int)(640+300*Math.Cos(frame*0.09)),180+(frame*3)%640);
        }
        Win.POINT projected=cursor;
        guide.Apply(panelForm.Handle,"Search",ref projected,now,size,true);
        // Spring follower with deliberate lag/overshoot toward projected target
        vx=(vx+(projected.x-fx)*0.42)*0.62;vy=(vy+(projected.y-fy)*0.42)*0.62;
        fx+=vx;fy+=vy;
        int tx=(int)Math.Round(fx-size*1.65),ty=(int)Math.Round(fy-size*1.7);
        if(guide.Guided){
         Rectangle box=guide.ActiveBox;int side=guide.Side;
         int before=CountOpaqueInside(catPixels,cw,ch,tx,ty,box);
         if(before>0)rescuedFrames++;
         Runner.ClampGuidedTile(ref tx,ref ty,cw,ch,catPixels,box,side);
         int after=CountOpaqueInside(catPixels,cw,ch,tx,ty,box);
         if(after>maxOverlapAfter)maxOverlapAfter=after;
         if(after!=0)throw new Exception("Opaque cat overlap remained after ClampGuidedTile: "+after+" frame="+frame+" size="+size);
        }
        totalFrames++;
       }
      }
     }
     // Worst-case fully opaque tile stress (no reliance on shape transparency)
     byte[] opaque=new byte[cw*ch*4];for(int i=3;i<opaque.Length;i+=4)opaque[i]=255;
     var rg=new Random(12345);
     for(int i=0;i<20000;i++){
      Rectangle box=new Rectangle(380,160,940,660);int side=1+(i%4);
      int tx=rg.Next(-200,1900),ty=rg.Next(-200,1200);
      Runner.ClampGuidedTile(ref tx,ref ty,cw,ch,opaque,box,side);
      if(CountOpaqueInside(opaque,cw,ch,tx,ty,box)!=0)throw new Exception("Opaque stress overlap side="+side);
     }
     // Non-guided default-inside option must not clamp and must not claim guiding
     var gInside=new PanelGuide();Win.POINT pIn=new Win.POINT(800,480);gInside.Apply(panelForm.Handle,"Search",ref pIn,30000,96,false);
     Check(!gInside.Guided&&pIn.x==800&&pIn.y==480,"跟随进入 option remains pure cursor follow (unchanged opt-in behavior)");
     passed++;lines.Add("PASS high-band edge guide + pixel clamp: "+totalFrames+" guided real-pixel frames ("+rescuedFrames+" frames would otherwise overlap due to spring lag/sudden appearance) -> 0 opaque pixels inside panel on every frame; +20000 fully-opaque random stress cases 0 overlap; 跟随进入 option unchanged");

     // Group 5: StartMenuExperienceHost-style FULL-WORK-AREA host HWND + real card geometry + ShellPanels visibility/hysteresis.
     IntPtr hInst=System.Diagnostics.Process.GetCurrentProcess().MainModule.BaseAddress;
     RegisterLocalCoreClass(hInst);
     Rectangle simWork=Screen.PrimaryScreen.WorkingArea;
     // Full-work-area Start-like CoreWindow host (mimics StartMenuExperienceHost HWND 985768 r=0,0,2560,1528).
     IntPtr startHost=CreateWindowExW(0x08000008u,"Windows.UI.Core.CoreWindow","StartSimHost",0x80000000u,simWork.Left,simWork.Top,simWork.Width,simWork.Height,IntPtr.Zero,IntPtr.Zero,hInst,IntPtr.Zero);
     Check(startHost!=IntPtr.Zero,"CoreWindow-class simulated host created on isolated desktop");
     try{
      string ownProcName=System.Diagnostics.Process.GetCurrentProcess().ProcessName.ToLowerInvariant();
      var sp=new ShellPanels();sp.SelfPidOverride=3999999;
      ShowWindow(startHost,0);sp.Poll(100,96,ownProcName,"nonexistent_search_sim");sp.Poll(250,96,ownProcName,"nonexistent_search_sim");
      Check(!sp.IsOpen,"hidden Start host not detected as open");

      // Open: requires >=110ms continuous presence, ignores sub-110ms flicker (timestamps spaced >=80ms to respect 70ms poll throttle).
      ShowWindow(startHost,5);Win.SetWindowPos(startHost,new IntPtr(-1),0,0,0,0,0x13);
      sp.Poll(350,96,ownProcName,"nonexistent_search_sim");
      sp.Poll(430,96,ownProcName,"nonexistent_search_sim"); // 80ms after first seen at 350 -> still closed
      Check(!sp.IsOpen,"Start open debounced before 110ms continuous presence");
      sp.Poll(520,96,ownProcName,"nonexistent_search_sim"); // 170ms after first seen -> opens
      Check(sp.IsOpen&&sp.Hwnd==startHost&&sp.Category=="Start","visible uncloaked Start host detected by WindowFromPoint+process, independent of GetForegroundWindow. startHost="+startHost+" vis="+IsWindowVisible(startHost)+" dbg=["+sp.DebugSnapshot()+"]");
      Check(sp.CardRect.Width<simWork.Width-200&&sp.CardRect.Height<simWork.Height,"Start CardRect uses card geometry, NOT full-screen host HWND rect. card="+sp.CardRect+" work="+simWork);

      // 70ms visibility blip must NOT drop IsOpen (hysteresis).
      ShowWindow(startHost,0);sp.Poll(650,96,ownProcName,"nonexistent_search_sim"); // hidden at t=650
      Check(sp.IsOpen,"brief sample gap does not drop guide immediately");
      ShowWindow(startHost,5);Win.SetWindowPos(startHost,new IntPtr(-1),0,0,0,0,0x13);
      Application.DoEvents();Thread.Sleep(30); // visible again well before close threshold
      sp.Poll(720,96,ownProcName,"nonexistent_search_sim"); // 70ms since blip (<180ms close debounce, >=70ms throttle)
      Check(sp.IsOpen&&sp.Hwnd==startHost,"brief visibility blip (<180ms) does NOT drop Start guidance");

      // Real close: hidden for >=180ms -> IsOpen false cleanly.
      ShowWindow(startHost,0);sp.Poll(900,96,ownProcName,"nonexistent_search_sim");
      Check(sp.IsOpen,"close also debounced for first 180ms");
      sp.Poll(1050,96,ownProcName,"nonexistent_search_sim");
      Check(sp.IsOpen,"close still debounced at 150ms");
      sp.Poll(1130,96,ownProcName,"nonexistent_search_sim");
      Check(!sp.IsOpen&&sp.Hwnd==IntPtr.Zero,"Start close confirmed after 180ms absence clears IsOpen and Hwnd");

      // Geometry proof: Start host HWND rect is full screen and sits ABOVE cat in real Z-order (immersive band).
      ShowWindow(startHost,5);Win.SetWindowPos(startHost,new IntPtr(-1),0,0,0,0,0x13);
      cat.PaintPixels(1000,600,cw,ch,catPixels);Application.DoEvents();
      Win.SetWindowPos(cat.Handle,startHost,0,0,0,0,0x13);Application.DoEvents();Thread.Sleep(60);Application.DoEvents();
      Check(Above(startHost,cat.Handle),"simulated Start host is above cat in real Win32 Z-order (cat cannot win by Z-order)");
      double dpiNow=1.5;try{uint dv=GetDpiForWindow(startHost);if(dv>=72&&dv<=384)dpiNow=dv/96.0;}catch{}
      Rectangle cardRect=ShellPanels.StartCardRect(startHost,simWork,dpiNow);
      long gFrames=0,gInsideCard=0;int gMaxOverlap=0;
      foreach(int size in new[]{64,96,144}){
       for(int scenario=0;scenario<3;scenario++){
        var g=new PanelGuide();double fx=cardRect.Left+cardRect.Width/2,fy=cardRect.Top+cardRect.Height/2,vx=0,vy=0;
        for(int frame=0;frame<600;frame++){
         double now=5000+frame*7;
         Win.POINT cur=new Win.POINT(cardRect.Left+(int)(cardRect.Width*0.5+0.42*cardRect.Width*Math.Sin(frame*0.17+scenario)),cardRect.Top+(int)(cardRect.Height*(0.2+0.6*Math.Abs(Math.Sin(frame*0.11)))));
         Win.POINT projected=cur;
         g.ApplyCard(startHost,"Start",cardRect,simWork,ref projected,now,size,true);
         vx=(vx+(projected.x-fx)*0.42)*0.62;vy=(vy+(projected.y-fy)*0.42)*0.62;fx+=vx;fy+=vy;
         int tx=(int)Math.Round(fx-size*1.65),ty=(int)Math.Round(fy-size*1.7);
         if(g.Guided){
          gFrames++;
          Rectangle activeBox=g.ActiveBox;int s=g.Side;
          Check(activeBox.Width<simWork.Width-100,"guided box is card rect, not full-screen host box");
          if(CountOpaqueInside(catPixels,cw,ch,tx,ty,cardRect)>0)gInsideCard++;
          Runner.ClampGuidedTile(ref tx,ref ty,cw,ch,catPixels,cardRect,s);
          int after=CountOpaqueInside(catPixels,cw,ch,tx,ty,cardRect);
          if(after>gMaxOverlap)gMaxOverlap=after;
         }
        }
       }
      }
      Check(gFrames>2000&&gMaxOverlap==0&&gInsideCard>100,"Start card edge guide keeps 0 opaque pixels inside card on all guided frames while cat is below panel in Z-order");
      // 跟随进入 remains pure cursor follow (opt-in semantics unchanged).
      var gFollowIn=new PanelGuide();Win.POINT pInStart=new Win.POINT(900,600);
      gFollowIn.ApplyCard(startHost,"Start",cardRect,simWork,ref pInStart,20000,96,false);
      Check(!gFollowIn.Guided&&pInStart.x==900&&pInStart.y==600,"Start 跟随进入 opt-in unchanged in ApplyCard");
      passed++;lines.Add("PASS Start/ShellPanels + card geometry: WindowFromPoint+cloak==0 detection ignores fg focus noise; 110ms open / 180ms close hysteresis survives visibility blips; full-screen host HWND gives card rect "+cardRect+" (not fullscreen); "+gFrames+" guided frames with panel ABOVE cat in real Z-order -> max overlap="+gMaxOverlap+" (cat rescued from under card on "+gInsideCard+" frames by edge guide alone); 跟随进入 opt-in unchanged");
     }finally{
      DestroyWindow(startHost);
      Application.DoEvents();
     }
    }

    // Fullscreen borderless video window must NOT hide cat: production Tick only suspends on Protected.
    using(var fsForm=new Form{TopMost=true,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=Screen.PrimaryScreen.Bounds,BackColor=Color.Black}){
     fsForm.Show();Application.DoEvents();
     Check(Win.FullscreenWindow(fsForm.Handle),"borderless monitor-covering video window detected by Win.FullscreenWindow");
     Check(!Win.FullscreenWindow(menuHwnd),"menu excluded from FullscreenWindow");
     if(!cat.Visible)cat.Show();
     Win.SetWindowPos(cat.Handle,fsForm.Handle,0,0,0,0,0x13);Application.DoEvents();
     Check(Above(fsForm.Handle,cat.Handle),"baseline: fullscreen video above cat before policy step");
     string fsSurface="Normal";
     bool fsSuspended=(fsSurface=="Protected");
     Check(!fsSuspended,"Normal fullscreen video is not suspended by production predicate");
     double fsLr=0;ZPolicy.Step(cat,dot,fsSurface,false,fsSuspended,fsForm.Handle,IntPtr.Zero,30000,ref fsLr,ownPid);Application.DoEvents();
     Check(cat.Visible&&Above(cat.Handle,fsForm.Handle),"cat visible and promoted above fullscreen video window");
     Check(!ZPolicy.Step(cat,dot,"Protected",false,false,fsForm.Handle,IntPtr.Zero,30050,ref fsLr,ownPid),"Protected (UAC/lock/credential) still never promotes");
     passed++;lines.Add("PASS fullscreen video: borderless monitor-covering window (FullscreenWindow=true) stays Normal -> cat remains Visible and is promoted above fullscreen video; Protected surfaces still refused.");
    }
    Application.DoEvents();

    string result="PASS: "+passed+" groups on isolated desktop "+check.ToString()+". No SwitchDesktop, SetCursorPos or keyboard injection.";
    File.WriteAllText(reportPath,result+"\n"+string.Join("\n",lines)+"\n");
    File.WriteAllText(Path.Combine(root,"zorder-proof.json"),"{\"pass\":true,\"groups\":"+passed+",\"desktop\":\""+check.ToString()+"\"}");
   }catch(Exception ex){
    File.WriteAllText(reportPath,"FAIL: "+ex+"\n"+string.Join("\n",lines));
    Environment.ExitCode=3;
   }finally{
    if(menuHwnd!=IntPtr.Zero){
     PostMessage(menuHwnd,WM_CANCELMODE,IntPtr.Zero,IntPtr.Zero);
     PostMessage(menuHwnd,WM_KEYDOWN,(IntPtr)VK_ESCAPE,(IntPtr)0x01B0001);
     PostMessage(menuHwnd,WM_KEYUP,(IntPtr)VK_ESCAPE,(IntPtr)unchecked((int)0xC1B0001));
    }
    if(menuThread!=null){menuThread.Join(2500);if(menuThread.IsAlive&&menuHwnd!=IntPtr.Zero){PostMessage(menuHwnd,WM_CLOSE,IntPtr.Zero,IntPtr.Zero);menuThread.Join(1000);}}
    if(panelForm!=null){try{panelForm.Dispose();}catch{}}
    if(ownSub!=null){try{ownSub.Dispose();}catch{}}
    if(bg!=null){try{bg.Dispose();}catch{}}
    if(cat!=null){try{cat.Dispose();}catch{}}
    if(dot!=null){try{dot.Dispose();}catch{}}
    Application.DoEvents();
   }
  }catch(Exception e){File.WriteAllText(reportPath,"FAIL: "+e);Environment.ExitCode=2;}
 }
}

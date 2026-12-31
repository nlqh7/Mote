using System;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Text;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class Win {
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x,y; public POINT(int a,int b){x=a;y=b;} }
 [StructLayout(LayoutKind.Sequential)] public struct SIZE {public int cx,cy; public SIZE(int a,int b){cx=a;cy=b;}}
 [StructLayout(LayoutKind.Sequential,Pack=1)] public struct BLEND {public byte op,flags,alpha,format;}
 [StructLayout(LayoutKind.Sequential)] public struct BI {public uint size; public int width,height; public ushort planes,bpp; public uint compression,sizeImage; public int xppm,yppm; public uint used,important;}
 [StructLayout(LayoutKind.Sequential)] public struct RID {public ushort page,usage; public uint flags; public IntPtr hwnd;}
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
 [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT pt,uint flags);
 [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("shcore.dll")] public static extern int SetProcessDpiAwareness(int awareness);
 [DllImport("user32.dll")] public static extern bool RegisterRawInputDevices([In]RID[] devices,uint count,uint size);
 [DllImport("user32.dll")] public static extern uint GetRawInputData(IntPtr input,uint command,IntPtr data,ref uint len,uint header);
 [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
 [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
 [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BI info,uint usage,out IntPtr bits,IntPtr section,uint offset);
 [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc,IntPtr obj);
 [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
 [DllImport("user32.dll",SetLastError=true)] public static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref POINT pt,ref SIZE size,IntPtr src,ref POINT origin,uint color,ref BLEND blend,uint flags);
 [StructLayout(LayoutKind.Sequential)] public struct RECT{public int l,t,r,b;}
 [StructLayout(LayoutKind.Sequential)] public struct MI{public uint cbSize;public RECT monitor,work;public uint flags;}
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
 [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr h,ref MI m);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtr")] static extern IntPtr Style(IntPtr h,int idx);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int n);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr above,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")] public static extern bool GetWindowBand(IntPtr h,out int band);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr LongExStyle(IntPtr h,int idx);
 // Ordinary shell menus/flyouts/taskbar live in the normal topmost band and can be raised above safely.
 public static bool IsShellMenuClass(string c){
  return c=="#32768"||c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd"||c=="Xaml_WindowedPopupClass"||c=="ThumbnailDeviceHelperWnd"||c=="TopLevelWindowForOverflowXamlIsland"||c=="NotifyIconOverflowWindow"||c=="TaskListOverlay";
 }
 public static bool CanPromoteSurface(string s){return s=="Normal"||s=="Menu"||s=="Taskbar"||s=="Unknown";}
 // True only if a Windows shell menu/popup is above our overlay inside our own topmost band.
 // Invisible own-process helper/IME windows are ignored; a VISIBLE own-process window above us blocks.
 public static bool ShellMenuAbove(IntPtr overlayHwnd,uint ownPid){
  if(overlayHwnd==IntPtr.Zero)return false;
  IntPtr walk=overlayHwnd;
  for(int i=0;i<60;i++){
   walk=GetWindow(walk,3);if(walk==IntPtr.Zero)return false;
   if((LongExStyle(walk,-20).ToInt64()&8)==0)return false;
   if(IsShellMenuClass(ForegroundClass(walk)))return true;
   uint pid;GetWindowThreadProcessId(walk,out pid);
   if(pid==ownPid)continue;
  }
  return false;
 }
 public static bool OwnWindowAbove(IntPtr overlayHwnd,uint ownPid){
  if(overlayHwnd==IntPtr.Zero)return false;
  IntPtr walk=overlayHwnd;
  for(int i=0;i<60;i++){
   walk=GetWindow(walk,3);if(walk==IntPtr.Zero)return false;
   if((LongExStyle(walk,-20).ToInt64()&8)==0)return false;
   uint pid;GetWindowThreadProcessId(walk,out pid);
   if(pid==ownPid&&IsWindowVisible(walk))return true;
  }
  return false;
 }
 public static string ForegroundClass(IntPtr h){var c=new StringBuilder(128);GetClassName(h,c,c.Capacity);return c.ToString();}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
 public static string WindowTitle(IntPtr h){if(h==IntPtr.Zero)return "";var sb=new StringBuilder(256);try{GetWindowText(h,sb,sb.Capacity);}catch{}return sb.ToString();}
 public static bool FullscreenWindow(IntPtr h){
  if(h==IntPtr.Zero||!IsWindowVisible(h))return false;string n=ForegroundClass(h);if(n=="WorkerW"||n=="Progman"||n=="Shell_TrayWnd"||n=="#32768")return false;
  long s=Style(h,-16).ToInt64();if((s&0x00C00000)!=0)return false;
  RECT r;var m=new MI{cbSize=(uint)Marshal.SizeOf(typeof(MI))};if(!GetWindowRect(h,out r)||!GetMonitorInfo(MonitorFromWindow(h,2),ref m))return false;
  return Math.Abs(r.l-m.monitor.l)<=2&&Math.Abs(r.t-m.monitor.t)<=2&&Math.Abs(r.r-m.monitor.r)<=2&&Math.Abs(r.b-m.monitor.b)<=2;
 }
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder file,ref int length);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 // Limited query only on a foreground change. No enumeration, no stored app names.
 public static string Classify(IntPtr fg,uint pid){
  if(fg==IntPtr.Zero||pid==0)return "Unknown";
  string c=ForegroundClass(fg);
  if(c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd")return "Taskbar";
  if(c=="#32768")return "Menu";
  if(GameGuard.IsGameWindowClass(c))return "Game";
  IntPtr h=OpenProcess(0x1000,false,pid);
  if(h==IntPtr.Zero){
   string fb=GameGuard.ProcessBaseNameByToolhelp(pid);
   if(fb!=null&&GameGuard.IsGameProcessName(fb))return "Game";
   return "Unknown";
  }
  try{
   int len=1024;var file=new StringBuilder(len);
   if(!QueryFullProcessImageName(h,0,file,ref len)){
    string fb=GameGuard.ProcessBaseNameByToolhelp(pid);
    if(fb!=null&&GameGuard.IsGameProcessName(fb))return "Game";
    return "Unknown";
   }
   string baseName=Path.GetFileNameWithoutExtension(file.ToString()).ToLowerInvariant();
   if(GameGuard.IsGameProcessName(baseName))return "Game";
   if(GameGuard.IsMinecraftJava(baseName,WindowTitle(fg)))return "Game";
   if(!GameGuard.IsNonGameFullscreenProcess(baseName)&&FullscreenWindow(fg))return "Game";
   switch(baseName){
    case "startmenuexperiencehost":return "Start";
    case "searchhost":return "Search";
    case "shellexperiencehost":case "textinputhost":return "Shell";
    case "lockapp":case "credentialuibroker":case "consent":return "Protected";
    default:return "Normal";
   }
  }finally{CloseHandle(h);}
 }
 [StructLayout(LayoutKind.Sequential)] struct NII {public uint cbSize;public IntPtr hwnd;public uint id;public Guid guid;}
 [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref NII id,out RECT r);
 public static string VerifyTray(NotifyIcon tray){
  try{var f=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;var t=typeof(NotifyIcon);
   var fid=t.GetField("id",f)??t.GetField("_id",f);var fw=t.GetField("window",f)??t.GetField("_window",f);
   var window=fw.GetValue(tray) as NativeWindow;var id=new NII{cbSize=(uint)Marshal.SizeOf(typeof(NII)),hwnd=window.Handle,id=Convert.ToUInt32(fid.GetValue(tray))};
   RECT r;int status=Shell_NotifyIconGetRect(ref id,out r);return "Icon loaded="+(tray.Icon!=null)+"; visible request="+tray.Visible+"; Shell_NotifyIconGetRect HRESULT=0x"+status.ToString("X8")+"; rect size="+(r.r-r.l)+"x"+(r.b-r.t);
  }catch(Exception ex){return "Tray verification error "+ex.Message;}
 }
 public static double Dpi(POINT p){try{uint x,y;if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0 && x>=72 && x<=384)return x/96.0;}catch{}return 1.0;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] public struct DEVMODE {
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string dmDeviceName;
  public short dmSpecVersion,dmDriverVersion,dmSize,dmDriverExtra; public int dmFields;
  public int dmPositionX,dmPositionY,dmDisplayOrientation,dmDisplayFixedOutput;
  public short dmColor,dmDuplex,dmYResolution,dmTTOption,dmCollate;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string dmFormName;
  public short dmLogPixels; public int dmBitsPerPel,dmPelsWidth,dmPelsHeight,dmDisplayFlags,dmDisplayFrequency;
  public int dmICMMethod,dmICMIntent,dmMediaType,dmDitherType,dmReserved1,dmReserved2,dmPanningWidth,dmPanningHeight;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev,int mode,ref DEVMODE dm);
 public static int DisplayHz(){
  try{var d=new DEVMODE();d.dmSize=(short)Marshal.SizeOf(typeof(DEVMODE));if(EnumDisplaySettings(null,-1,ref d)&&d.dmDisplayFrequency>=30&&d.dmDisplayFrequency<=1000)return d.dmDisplayFrequency;}catch{}
  return 60;
 }
 public static byte[] Premultiply(byte[] input){var output=new byte[input.Length];for(int i=0;i<input.Length;i+=4){int a=input[i+3];output[i]=(byte)((input[i+2]*a+127)/255);output[i+1]=(byte)((input[i+1]*a+127)/255);output[i+2]=(byte)((input[i]*a+127)/255);output[i+3]=(byte)a;}return output;}
}

internal sealed class Overlay : Form {
 IntPtr dc=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero,bits=IntPtr.Zero,rawBuf=IntPtr.Zero;
 int w,h;
 public static bool Invisible; public event Action<int> Wheel;
 public event Action PauseShortcut; public event Action RawButtonDown;
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 bool registered;
 public bool EnablePauseShortcut(){return registered=RegisterHotKey(Handle,55,0x4007,0x4D);}
 public Overlay(string title,bool raw){Text=title;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(-300,-300,1,1);
 // Create handles while hidden; nothing captures focus or input.
 IntPtr handle=Handle;
 if(raw){var rid=new[]{new Win.RID{page=1,usage=2,flags=0x100,hwnd=handle}};Win.RegisterRawInputDevices(rid,1,(uint)Marshal.SizeOf(typeof(Win.RID)));}
 }
 public void Promote(){if(!Invisible&&Visible)Win.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x213);}
 protected override bool ShowWithoutActivation { get{return true;} }
 protected override CreateParams CreateParams {get {var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x8000000|0x80;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&m.WParam.ToInt32()==55&&registered){if(PauseShortcut!=null)PauseShortcut();return;}
  if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
  if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
  if(m.Msg==0xff && (Wheel!=null||RawButtonDown!=null)){uint len=0;uint header= (uint)(IntPtr.Size==8?24:16);
   if(Win.GetRawInputData(m.LParam,0x10000003,IntPtr.Zero,ref len,header)==0&&len>=header+8&&len<=1024){
    if(rawBuf==IntPtr.Zero)rawBuf=Marshal.AllocHGlobal(1024);
    IntPtr data=rawBuf;
    if(Win.GetRawInputData(m.LParam,0x10000003,data,ref len,header)==len && Marshal.ReadInt32(data)==0){
     var flags=(ushort)Marshal.ReadInt16(data,(int)header+4);if((flags&0x400)!=0&&Wheel!=null)Wheel((short)Marshal.ReadInt16(data,(int)header+6));if((flags&0x155)!=0&&RawButtonDown!=null)RawButtonDown();
    }
   }
  }base.WndProc(ref m);
 }
 void ReleaseBitmap(){if(bitmap!=IntPtr.Zero){Win.SelectObject(dc,old);Win.DeleteObject(bitmap);bitmap=IntPtr.Zero;}}
 public bool PaintPixels(int x,int y,int width,int height,byte[] bgra){
  if(width<1||height<1||width>1500||height>1500||bgra.Length!=width*height*4)return false;
  if(dc==IntPtr.Zero)dc=Win.CreateCompatibleDC(IntPtr.Zero);
  if(bitmap==IntPtr.Zero||w!=width||h!=height){ReleaseBitmap();w=width;h=height;
   var bi=new Win.BI{size=(uint)Marshal.SizeOf(typeof(Win.BI)),width=w,height=-h,planes=1,bpp=32,compression=0};
   bitmap=Win.CreateDIBSection(dc,ref bi,0,out bits,IntPtr.Zero,0);
   if(bitmap==IntPtr.Zero)return false;old=Win.SelectObject(dc,bitmap);
  }
  Marshal.Copy(bgra,0,bits,bgra.Length);var pt=new Win.POINT(x,y);var size=new Win.SIZE(w,h);var origin=new Win.POINT(0,0);var blend=new Win.BLEND{alpha=(byte)(Invisible?0:255),format=1};
  return Win.UpdateLayeredWindow(Handle,IntPtr.Zero,ref pt,ref size,dc,ref origin,0,ref blend,2);
 }
 protected override void Dispose(bool disposing){if(registered&&IsHandleCreated)UnregisterHotKey(Handle,55);registered=false;if(rawBuf!=IntPtr.Zero){Marshal.FreeHGlobal(rawBuf);rawBuf=IntPtr.Zero;}ReleaseBitmap();if(dc!=IntPtr.Zero){Win.DeleteDC(dc);dc=IntPtr.Zero;}base.Dispose(disposing);}
}


internal sealed class FramePulse:IDisposable {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateWaitableTimerEx(IntPtr attrs,string name,uint flags,uint access);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr routine,IntPtr arg,bool resume);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,uint ms);
 [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(IntPtr h);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 readonly Control target; readonly Action tick; readonly Func<bool> dueCheck; IntPtr handle;Thread thread;volatile bool done;int posted;
 public FramePulse(Control c,Action t,Func<bool> isMenuActive,Func<bool> frameDue){target=c;tick=t;dueCheck=frameDue;handle=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x1F0003);if(handle==IntPtr.Zero)throw new Exception("High-resolution timer unavailable");
  long due=-20000;if(!SetWaitableTimer(handle,ref due,2,IntPtr.Zero,IntPtr.Zero,false)){CloseHandle(handle);handle=IntPtr.Zero;throw new Exception("Cannot arm frame pulse");}
  thread=new Thread(Run);thread.IsBackground=true;thread.Name="Mote frame pulse";thread.Start();
 }
 void Run(){while(!done){if(WaitForSingleObject(handle,100)!=0)continue;if(done)break;if(dueCheck!=null&&!dueCheck())continue;if(Interlocked.Exchange(ref posted,1)!=0)continue;
  try{target.BeginInvoke((Action)(()=>{Interlocked.Exchange(ref posted,0);if(!done)tick();}));}catch{Interlocked.Exchange(ref posted,0);}}}
 public void Dispose(){done=true;if(handle!=IntPtr.Zero){CancelWaitableTimer(handle);if(thread!=null)thread.Join(200);CloseHandle(handle);handle=IntPtr.Zero;}}
}

internal static class ZPolicy {
 // Shared production policy for Tick and isolated proof. Click-through overlays stay below Mote's own
 // menu and Protected/secure surfaces (UAC, lock screen, credential prompts); normal fullscreen videos
 // and ordinary shell menus stay below cat/laser.
 public static bool Step(Overlay cat,Overlay dot,string surface,bool ownMenu,bool suspended,IntPtr fg,IntPtr prevFg,double now,ref double lastRaise,uint ownPid){
  if(suspended||(!ownMenu&&!Win.CanPromoteSurface(surface)))return false;
  bool catVis=cat!=null&&cat.Visible,dotVis=dot!=null&&dot.Visible;
  if(!catVis&&!dotVis)return false;
  IntPtr probe=catVis?cat.Handle:dot.Handle;
  bool want=(fg!=prevFg)||(now-lastRaise>=100&&(Win.ShellMenuAbove(probe,ownPid)||(ownMenu&&Win.OwnWindowAbove(probe,ownPid))));
  if(!want)return false;
  if(dotVis)dot.Promote();if(catVis)cat.Promote();lastRaise=now;return true;
 }
}

internal static class DotPolicy {
 public static bool IsResting(string kind,bool active,bool held){
  if(kind=="sit"||kind=="lieDown"||kind=="sleep")return true;
  if(kind=="idle"&&!active&&!held)return true;
  return false;
 }
 public static double Coverage(byte[] bgra,int w,int h,int tileX,int tileY,int cx,int cy,double scale){
  if(bgra==null||w<1||h<1||bgra.Length<w*h*4)return 0;
  double r=3.2*Math.Max(0.5,scale);int ri=(int)Math.Ceiling(r);int step=Math.Max(1,(int)Math.Round(1.1*scale));
  int total=0,hit=0;
  for(int dy=-ri;dy<=ri;dy+=step){
   for(int dx=-ri;dx<=ri;dx+=step){
    if(dx*dx+dy*dy>r*r)continue;
    total++;
    int px=cx+dx-tileX,py=cy+dy-tileY;
    if(px<0||py<0||px>=w||py>=h)continue;
    if(bgra[(py*w+px)*4+3]>=70)hit++;
   }
  }
  return total==0?0:(double)hit/total;
 }
 public static bool StepCovered(bool covered,double cov){
  if(!covered&&cov>=0.22)return true;
  if(covered&&cov<=0.06)return false;
  return covered;
 }
 public static double SmoothAlpha(double current,double target,double dtMs){
  if(dtMs<=0)return current;
  double k=1.0-Math.Exp(-dtMs/90.0);double next=current+(target-current)*k;
  if(target==0&&next<0.01)return 0;
  if(target==1&&next>0.99)return 1;
  return Math.Max(0,Math.Min(1,next));
 }
 public static bool ShouldTargetHide(bool catOn,string kind,bool active,bool held,bool covered){
  if(!catOn)return false; // 仅红点 mode must never hide dot (no cat visible as fallback cursor)
  return IsResting(kind,active,held)||covered;
 }
 public static void Proof(string root){
  var lines=new List<string>();
  Action<bool,string> check=(ok,msg)=>{if(!ok){lines.Add("FAIL: "+msg);File.WriteAllText(Path.Combine(root,"dot-proof.txt"),String.Join("\n",lines.ToArray()),Encoding.UTF8);Environment.Exit(2);}lines.Add("PASS: "+msg);};
  try{
   check(IsResting("sit",false,false)&&IsResting("lieDown",false,false)&&IsResting("sleep",false,false),"sit/lieDown/sleep recognized as cat rest");
   check(IsResting("idle",false,false)&&!IsResting("idle",true,false),"idle only resting when not active");
   check(!IsResting("walk",false,false)&&!IsResting("run",false,false)&&!IsResting("roll",false,false)&&!IsResting("pawLeft",false,false)&&!IsResting("wake",false,false),"moving/action kinds never treated as rest even if cursor paused");
   byte[] tile=new byte[80*80*4];for(int y=20;y<45;y++)for(int x=20;x<45;x++)tile[(y*80+x)*4+3]=255;
   double fullCov=Coverage(tile,80,80,0,0,32,32,1.5),farCov=Coverage(tile,80,80,0,0,70,70,1.5);
   check(fullCov>0.9&&farCov==0,"cat alpha coverage >0.9 on opaque fur, 0 when dot away from cat (full="+fullCov.ToString("0.00")+", far="+farCov+")");
   bool c1=StepCovered(false,0.15),c2=StepCovered(true,0.15),c3=StepCovered(false,0.3),c4=StepCovered(true,0.02);
   check(!c1&&c2&&c3&&!c4,"occlusion hysteresis avoids flicker between 0.06 and 0.22 bands");
   double a=1.0;int stepsToZero=0;for(int i=0;i<100&&a>0;i++){a=SmoothAlpha(a,0,16);stepsToZero++;}
   double b=0;int stepsToOne=0;for(int i=0;i<100&&b<1;i++){b=SmoothAlpha(b,1,16);stepsToOne++;}
   check(a==0&&b==1&&stepsToZero<=26&&stepsToOne<=26,"smooth fade reaches exact 0 and 1 cleanly within ~420ms ("+stepsToZero+" and "+stepsToOne+" ticks)");
   check(!ShouldTargetHide(false,"sleep",false,false,true),"仅红点 mode (catOn=false) never hides dot even if rest/covered flags set");
   check(ShouldTargetHide(true,"sleep",false,false,false)&&ShouldTargetHide(true,"walk",true,false,true)&&!ShouldTargetHide(true,"walk",true,false,false),"cat+dot hides on rest or covered, shows when active and uncovered");
   bool cA=true,lA=true,sN=true;ApplyLaserMode(ref cA,ref lA,ref sN);check(cA&&lA&&!sN,"selecting 猫咪 + 红点 hides native arrow so arrow and dot never coexist");
   cA=false;lA=true;sN=true;ApplyLaserMode(ref cA,ref lA,ref sN);check(!cA&&lA&&!sN,"selecting 仅红点 hides native arrow too");
   cA=true;lA=true;sN=true;ApplyNativeToggle(ref cA,ref lA,ref sN);check(cA&&!lA&&sN,"turning 显示原鼠标 ON switches back to 猫咪 (red dot off)");
   cA=true;lA=false;sN=false;ApplyNativeToggle(ref cA,ref lA,ref sN);check(cA&&!lA&&!sN,"unchecking 显示原鼠标 keeps pure cat mode");
   check(!ReadShowNativeSetting(null,false)&&!ReadShowNativeSetting("",false)&&!ReadShowNativeSetting("0",true)&&ReadShowNativeSetting("1",true)&&ReadShowNativeSetting("0",true)==false,"native cursor default HIDDEN when no setting file; explicit user setting 0/1 respected");
   lines.Add("ALL DOT POLICY PROOFS PASSED.");
   File.WriteAllText(Path.Combine(root,"dot-proof.txt"),String.Join("\n",lines.ToArray())+"\n",Encoding.UTF8);
   Environment.Exit(0);
  }catch(Exception ex){lines.Add("FAIL exception: "+ex);File.WriteAllText(Path.Combine(root,"dot-proof.txt"),String.Join("\n",lines.ToArray()),Encoding.UTF8);Environment.Exit(3);}
 }
 public static bool ReadShowNativeSetting(string text,bool exists){if(!exists)return false;return (text??"").Trim()=="1";}
 // Red dot and native arrow never act as pointers at the same time.
 public static void ApplyLaserMode(ref bool catOn,ref bool laserOn,ref bool showNative){if(laserOn&&showNative)showNative=false;}
 public static void ApplyNativeToggle(ref bool catOn,ref bool laserOn,ref bool showNative){if(showNative&&laserOn)laserOn=false;}
}

// Passive Windows Core Audio master volume watcher (IAudioEndpointVolume).
// Catches EVERY way system master volume changes: mouse dragging the taskbar volume slider, clicking speaker icon,
// keyboard/Fn volume keys, HID consumer volume, volume mixer, touch, apps — without hooks, hotkeys, or changing volume.
internal sealed class VolumeWatcher : IDisposable {
 [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint clsContext, ref Guid iid, out IntPtr ppv);
 internal static float BitsToFloat(int bits){return BitConverter.ToSingle(BitConverter.GetBytes(bits),0);}
 internal static int FloatToBits(float f){return BitConverter.ToInt32(BitConverter.GetBytes(f),0);}
 [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 private interface IMMDeviceEnumerator {
  void EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
  void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
  void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
  void RegisterEndpointNotificationCallback(IntPtr client);
  void UnregisterEndpointNotificationCallback(IntPtr client);
 }
 [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 private interface IMMDevice {
  void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, out IntPtr iface);
  void OpenPropertyStore(int access, out IntPtr store);
  void GetId(out IntPtr id);
  void GetState(out int state);
 }
 [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface IAudioEndpointVolumeCallback { void OnNotify(IntPtr data); }
 [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 private interface IAudioEndpointVolume {
  void RegisterControlChangeNotify(IAudioEndpointVolumeCallback cb);
  void UnregisterControlChangeNotify(IAudioEndpointVolumeCallback cb);
  void GetChannelCount(out uint count);
  void SetMasterVolumeLevel(float db, ref Guid ctx);
  void SetMasterVolumeLevelScalar(float lvl, ref Guid ctx);
  void GetMasterVolumeLevel(out float db);
  void GetMasterVolumeLevelScalar(out float lvl);
  void SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
  void SetChannelVolumeLevelScalar(uint ch, float lvl, ref Guid ctx);
  void GetChannelVolumeLevel(uint ch, out float db);
  void GetChannelVolumeLevelScalar(uint ch, out float lvl);
  void SetMute(int mute, ref Guid ctx);
  void GetMute(out int mute);
 }
 // Windows AUDIO_VOLUME_NOTIFICATION_DATA: GUID(0..15), BOOL bMuted(16..19), float fMasterVolume(20..23), UINT nChannels(24..27)
 [StructLayout(LayoutKind.Sequential)] internal struct NotifyPrefix { public Guid Context; public int Mute; public float Level; }
 private sealed class Sink : IAudioEndpointVolumeCallback {
  readonly VolumeWatcher owner;
  public Sink(VolumeWatcher o){owner=o;}
  public void OnNotify(IntPtr data){owner.HandleNotify(data);}
 }
 readonly object sync=new object();
 int seq, seenSeq, events, muteFlag;
 float level;
 bool registered, disposed;
 IMMDeviceEnumerator enumerator; IMMDevice device; IAudioEndpointVolume volume; Sink sink;
 public string Status="not started";
 public int EventCount { get { lock(sync) return events; } }
 public bool Registered { get { return registered; } }
 public float CurrentLevel { get { lock(sync) return level; } }
 public bool CurrentMute { get { lock(sync) return muteFlag!=0; } }
 public bool Start(){
  lock(sync){if(registered)return true;if(disposed){Status="disposed";return false;}}
  try{
   sink=new Sink(this);
   Guid clsid=new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), iidEnum=typeof(IMMDeviceEnumerator).GUID;
   IntPtr pe=IntPtr.Zero;
   int hr=CoCreateInstance(ref clsid,IntPtr.Zero,0x17,ref iidEnum,out pe);
   if(hr!=0||pe==IntPtr.Zero)throw new System.Runtime.InteropServices.COMException("CoCreateInstance MMDeviceEnumerator failed",hr);
   try{enumerator=(IMMDeviceEnumerator)Marshal.GetObjectForIUnknown(pe);}finally{Marshal.Release(pe);}
   enumerator.GetDefaultAudioEndpoint(0,0,out device); // eRender=0, eConsole=0 (what taskbar speaker slider controls)
   Guid iid=typeof(IAudioEndpointVolume).GUID;IntPtr p=IntPtr.Zero;
   device.Activate(ref iid,0x17,IntPtr.Zero,out p); // CLSCTX_ALL
   try{volume=(IAudioEndpointVolume)Marshal.GetObjectForIUnknown(p);}finally{Marshal.Release(p);}
   volume.RegisterControlChangeNotify(sink);
   float l;int m;volume.GetMasterVolumeLevelScalar(out l);volume.GetMute(out m);
   lock(sync){level=l;muteFlag=m;seenSeq=seq;} // baseline only: initial read never meows
   registered=true;
   Status="registered, level="+(l*100).ToString("0.0",CultureInfo.InvariantCulture)+"%, mute="+(m!=0);
   return true;
  }catch(Exception ex){
   registered=false;Status="error: "+ex.GetType().Name+" 0x"+ex.HResult.ToString("X8");
   ReleaseCom();
   return false;
  }
 }
 internal void HandleNotify(IntPtr data){
  if(data==IntPtr.Zero)return;
  int m=Marshal.ReadInt32(data,16);float l=BitsToFloat(Marshal.ReadInt32(data,20));
  if(float.IsNaN(l)||float.IsInfinity(l))return;if(l<0f)l=0f;if(l>1f)l=1f;
  lock(sync){if(!registered)return;level=l;muteFlag=m;events++;seq++;}
 }
 public bool TryDrain(out float lvl,out bool mute,out int totalEvents){
  lock(sync){
   lvl=level;mute=muteFlag!=0;totalEvents=events;
   if(!registered||seq==seenSeq)return false;
   seenSeq=seq;return true;
  }
 }
 void ReleaseCom(){
  if(volume!=null){try{volume.UnregisterControlChangeNotify(sink);}catch{}}
  if(volume!=null){try{Marshal.FinalReleaseComObject(volume);}catch{}volume=null;}
  if(device!=null){try{Marshal.FinalReleaseComObject(device);}catch{}device=null;}
  if(enumerator!=null){try{Marshal.FinalReleaseComObject(enumerator);}catch{}enumerator=null;}
 }
 public void Dispose(){
  lock(sync){if(disposed)return;disposed=true;registered=false;}
  ReleaseCom();GC.KeepAlive(sink);
 }
}

// Six CC0 calls from the same kitten. See sounds/README.md for provenance.
// The worker only touches private copies. The Windows mixer applies system volume separately.
internal static class MeowClips {
 public const int Count=6;
 static readonly byte[][] samples=Enumerable.Range(0,Count).Select(i=>Load("meow"+i)).ToArray();
 internal static byte[] Load(string index){
  using(var stream=typeof(MeowClips).Assembly.GetManifestResourceStream("Mote."+index+".wav")){
   if(stream==null)throw new InvalidDataException("Missing meow clip "+index);
   using(var reader=new BinaryReader(stream)){
    byte[] b=reader.ReadBytes((int)stream.Length);
    if(b.Length<46||BitConverter.ToInt32(b,24)!=22050||BitConverter.ToInt16(b,22)!=1||
       BitConverter.ToInt16(b,34)!=16||BitConverter.ToInt32(b,40)!=b.Length-44)
     throw new InvalidDataException("Invalid meow clip "+index);
    return b;
   }
  }
 }
 public static byte[] BuildWav(int index,float level,bool ginger){
  byte[] wav=(byte[])samples[index].Clone();
  // Change speed slightly between coats, never in response to crossing 50% volume.
  int rate=ginger?20727:22050;
  BitConverter.GetBytes(rate).CopyTo(wav,24);
  BitConverter.GetBytes(rate*2).CopyTo(wav,28);
  double gain=level<=0?0:0.50+0.23*Math.Min(1f,level);
  for(int i=44;i<wav.Length;i+=2){
   int v=(int)Math.Round(BitConverter.ToInt16(wav,i)*gain);
   wav[i]=unchecked((byte)v);wav[i+1]=unchecked((byte)(v>>8));
  }
  return wav;
 }
}

// Dedicated background audio worker. UI thread Enqueue is O(1) non-blocking, single-slot queue (no backlog).
internal sealed class MeowAudio : IDisposable {
 readonly object gate=new object();
 readonly AutoResetEvent signal=new AutoResetEvent(false);
 readonly bool silentTestMode;
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 Thread worker;
 bool closed,hasQueued;
 float nextLoud;
 bool nextGinger;
 double lastStartMs=-1e9,lastInputMs=-1e9;
 public int PlayedCount,GapSkipped,TriggerCount,AudioErrors;
 public string LastAudioError="";
 public MeowAudio(bool silent=false){silentTestMode=silent;worker=new Thread(Run){IsBackground=true,Name="Mote meow audio"};worker.Start();}
 double Now(){return clock.Elapsed.TotalMilliseconds;}
 public void Enqueue(float loud,bool ginger,bool force){
  lock(gate){
   if(closed)return;
   TriggerCount++;
   if(loud<=0){hasQueued=false;return;}
   double now=Now(),quiet=now-lastInputMs;
   lastInputMs=now;
   // A continuous slider movement gets one call. Manual clicks can still request another.
   if(!force&&(hasQueued||quiet<420||now-lastStartMs<820)){GapSkipped++;return;}
   nextLoud=loud;nextGinger=ginger;hasQueued=true;
   signal.Set();
  }
 }
 void Run(){
  var rnd=new Random();
  int last=-1;
  int[] soft={1,5},full={3,0,4,2};
  while(true){
   signal.WaitOne();
   while(true){
    float loud;bool ginger;
    lock(gate){
     if(closed)return;
     if(!hasQueued)break;
     loud=nextLoud;ginger=nextGinger;hasQueued=false;lastStartMs=Now();
    }
    try{
     // Uniform selection without repeating the immediately preceding recording.
     int[] pool=loud>.5f?full:soft;
     int previous=Array.IndexOf(pool,last);
     int index=previous<0?pool[rnd.Next(pool.Length)]:pool[(previous+1+rnd.Next(pool.Length-1))%pool.Length];
     byte[] wav=MeowClips.BuildWav(index,loud,ginger);
     last=index;
     Interlocked.Increment(ref PlayedCount);
     if(silentTestMode){Thread.Sleep(180);continue;}
     using(var ms=new System.IO.MemoryStream(wav,false))
     using(var sp=new System.Media.SoundPlayer(ms)){sp.Load();sp.PlaySync();}
    }catch(Exception ex){lock(gate){AudioErrors++;LastAudioError=ex.GetType().Name+" 0x"+ex.HResult.ToString("X8");}}
   }
  }
 }
 int disposeFlag;
 public void Dispose(){
  if(System.Threading.Interlocked.Exchange(ref disposeFlag,1)!=0)return;
  lock(gate){closed=true;}
  signal.Set();
  if(worker!=null)worker.Join(1200);
  try{signal.Close();}catch{}
 }
}


// Volume requests and sound must be bound to a visible, successfully submitted meow frame.
internal sealed class VisibleMeowGate {
 public int Receipts,Expired;
 float pending=-1f; bool manual=false; double deadline; int version, sentVersion;
 public void Offer(float loud, bool force, double now){pending=loud;manual=force;deadline=now+900;version++;}
 public bool Has(double now){if(pending>=0f&&now>deadline){Expired++;Cancel();}return pending>=0f;}
 public float ForFrame(double now, bool allowed){if(!allowed||!Has(now)){sentVersion=-1;return -1f;}sentVersion=version;return pending;}
 public bool Acknowledge(double now,bool visible,out float loud,out bool force){
  loud=-1f;force=false;
  if(!visible||!Has(now)||sentVersion!=version)return false;
  loud=pending;force=manual;Receipts++;Cancel();return true;
 }
 public void Cancel(){if(pending>=0f)version++;pending=-1f;manual=false;}
 public void CancelAutomatic(){if(!manual)Cancel();}
}

internal sealed class VolPolicy {
 // Unified passive volume trigger: Core Audio master-volume events (all inputs, incl. taskbar slider drag)
 // plus VK_VOLUME_UP (0xAF) / VK_VOLUME_DOWN (0xAE) / VK_VOLUME_MUTE (0xAD) fallback polling (never RegisterHotKey).
 // Loudness follows the RESULTING system master volume level (0 when muted), never direction-only constants.
 // Returns -1f for no impulse this tick, or a target loudness in [0..1].
 const double MasterMinGapMs=45, KeyAfterMasterBlockMs=300, MasterAfterKeyBlockMs=120;
 bool upHeld, downHeld, muteHeld, masterInit;
 float lastLevel; bool lastMute;
 double nextRepeatMs, lastMasterEmitMs=-1e9, lastKeyEmitMs=-1e9, lastMasterEventMs=-1e9;
 static float Clamp01(float x){return x<0f?0f:(x>1f?1f:x);}
 public static float LevelToLoud(float masterLevel, bool masterMute){return masterMute?0f:Clamp01(masterLevel);}
 public void SetBaseline(float masterLevel, bool masterMute){lastLevel=masterLevel;lastMute=masterMute;masterInit=true;}
 public float StepLoud(double nowMs, bool upDown, bool downDown, bool muteDown, bool enabled, bool hasMaster=false, float masterLevel=0f, bool masterMute=false){
  float loud=-1f;
  float curLoud=LevelToLoud(masterLevel,masterMute);
  if(!enabled){
   nextRepeatMs=nowMs+420;
   if(hasMaster){lastLevel=masterLevel;lastMute=masterMute;masterInit=true;}
   upHeld=upDown;downHeld=downDown;muteHeld=muteDown;
   return -1f;
  }
  if(hasMaster){
   lastMasterEventMs=nowMs;
   if(!masterInit){lastLevel=masterLevel;lastMute=masterMute;masterInit=true;}
   else{
    bool changed=(masterMute!=lastMute)||(System.Math.Abs(masterLevel-lastLevel)>0.0003f);
    lastLevel=masterLevel;lastMute=masterMute;
    if(changed&&nowMs-lastMasterEmitMs>=MasterMinGapMs&&nowMs-lastKeyEmitMs>=MasterAfterKeyBlockMs){
     loud=curLoud;lastMasterEmitMs=nowMs;nextRepeatMs=nowMs+420;
    }
   }
  }
  // Keyboard polling fallback (e.g. volume already at 0%/100% so scalar unchanged): meow at current volume level.
  if(loud<0f&&nowMs-lastMasterEventMs>=KeyAfterMasterBlockMs){
   if(muteDown&&!muteHeld){loud=masterMute?Clamp01(masterLevel):0f;nextRepeatMs=nowMs+420;lastKeyEmitMs=nowMs;}
   else if((upDown&&!upHeld)||(downDown&&!downHeld)){loud=curLoud;nextRepeatMs=nowMs+420;lastKeyEmitMs=nowMs;}
   else if((upDown||downDown)&&nowMs>=nextRepeatMs){loud=curLoud;nextRepeatMs=nowMs+95;lastKeyEmitMs=nowMs;}
  }
  upHeld=upDown;downHeld=downDown;muteHeld=muteDown;
  return loud;
 }
 public static void Proof(string root){
  var lines=new List<string>();
  Func<float,float,bool> near=(a,b)=>Math.Abs(a-b)<0.0002f;
  Action<bool,string> check=(ok,msg)=>{if(!ok){lines.Add("FAIL: "+msg);File.WriteAllText(Path.Combine(root,"vol-proof.txt"),String.Join("\n",lines.ToArray()),Encoding.UTF8);Environment.Exit(2);}lines.Add("PASS: "+msg);};
  try{
   // Keyboard fallback uses current system volume level (not fixed up/down constants).
   var p=new VolPolicy();
   check(near(p.StepLoud(0,true,false,false,true,false,0.62f,false),0.62f),"volume-up key with master level 62% meows at loudness 0.62");
   bool earlyQuiet=true;for(int i=1;i<=20;i++){if(p.StepLoud(i*16.0,true,false,false,true,false,0.62f,false)>=0)earlyQuiet=false;}
   check(earlyQuiet,"held volume-up key does not repeat before 420ms initial delay when master unchanged");
   check(near(p.StepLoud(420,true,false,false,true,false,0.62f,false),0.62f),"held volume-up key repeats at current master loudness after 420ms");
   check(p.StepLoud(430,false,false,false,true,false,0.62f,false)<0,"releasing volume key emits nothing");
   var pk=new VolPolicy();
   check(near(pk.StepLoud(0,false,false,true,true,false,0.4f,false),0f),"mute key meows at mute loudness 0");
   check(pk.StepLoud(100,false,false,true,true,false,0f,true)<0,"holding mute key never auto-repeats");

   var g=new VolPolicy();
   check(g.StepLoud(0,true,false,false,false,true,0.5f,false)<0,"volume change during disabled (game/paused/menu) emits nothing");
   bool gameSilent=true;float lv=0.4f;
   for(int i=0;i<20;i++){lv+=0.02f;if(g.StepLoud(16+i*16.0,false,false,false,false,true,lv,false)>=0)gameSilent=false;}
   check(gameSilent&&g.StepLoud(1000,false,false,false,true,true,lv,false)<0,"game-time master changes never catch-up fire on exit");
   check(near(g.StepLoud(1016,false,false,false,true,true,lv+0.03f,false),lv+0.03f),"change after leaving game meows at new master level");

   // Master-volume level mapping: resulting level IS the loudness regardless of direction.
   var ms=new VolPolicy();
   check(ms.StepLoud(0,false,false,false,true,true,0.35f,false)<0,"initial master volume baseline read never meows on startup");
   check(near(ms.StepLoud(10,false,false,false,true,true,0.72f,false),0.72f),"increase to 72% meows at 0.72 (not fixed 1.0)");
   check(near(ms.StepLoud(70,false,false,false,true,true,0.44f,false),0.44f),"decrease to 44% meows at 0.44 (not fixed 0.2)");
   check(ms.StepLoud(80,false,false,false,true,true,0.44f,false)<0&&ms.StepLoud(200,false,false,false,true,true,0.44f,false)<0,"unchanged master volume emits nothing");

   // Full slider drag from low -> high -> low: loudness tracks resulting level continuously without long gaps.
   var drag=new VolPolicy();
   drag.StepLoud(0,false,false,false,true,true,0.1f,false);
   var pairs=new List<string>();var emitT=new List<double>();var emitL=new List<float>();
   for(int i=0;i<240;i++){
    double now=20+i*8; // callbacks every 8ms
    float lvl=(float)(i<120 ? 0.12+0.76*(i/120.0) : 0.88-0.66*((i-120)/120.0)); // 12%->88%->22%
    float l=drag.StepLoud(now,false,false,false,true,true,lvl,false);
    if(l>=0){emitT.Add(now);emitL.Add(l);pairs.Add(now.ToString("0",CultureInfo.InvariantCulture)+","+l.ToString("0.###",CultureInfo.InvariantCulture));}
   }
   double maxGap=0;for(int i=1;i<emitT.Count;i++){double gap=emitT[i]-emitT[i-1];if(gap>maxGap)maxGap=gap;}
   float maxL=0,minL=1;foreach(float l in emitL){if(l>maxL)maxL=l;if(l<minL)minL=l;}
   check(emitT.Count>=35&&maxGap<=110,"continuous slider drag emits smoothly (count="+emitT.Count+", maxGap="+maxGap.ToString("0")+"ms)");
   check(maxL>0.78f&&minL<0.30f,"emitted loudness tracks post-change volume across range (min="+minL.ToString("0.00")+", max="+maxL.ToString("0.00")+")");

   // Mute transitions: mute -> loudness 0, unmute to 58% -> loudness 0.58.
   check(near(ms.StepLoud(300,false,false,false,true,true,0.44f,true),0f),"mute change meows softly at loudness 0");
   check(near(ms.StepLoud(400,false,false,false,true,true,0.58f,false),0.58f),"unmute to 58% meows at restored loudness 0.58");

   // Dedup: key rising edge and its resulting master event 12ms later produce one clean impulse.
   var dedup=new VolPolicy();
   float d1=dedup.StepLoud(0,true,false,false,true,false,0.37f,false);
   float d2=dedup.StepLoud(12,false,false,false,true,true,0.37f,false);
   check(near(d1,0.37f)&&d2<0,"key rising edge + master event 12ms later dedup into one clean impulse");

   // Struct ABI layout check for AUDIO_VOLUME_NOTIFICATION_DATA (GUID 0..15, BOOL 16..19, float 20..23).
   check(Marshal.OffsetOf(typeof(VolumeWatcher.NotifyPrefix),"Mute").ToInt32()==16&&Marshal.OffsetOf(typeof(VolumeWatcher.NotifyPrefix),"Level").ToInt32()==20,"AUDIO_VOLUME_NOTIFICATION_DATA offsets Mute=16, Level=20 match ABI");
   // Real Core Audio registration on this machine (read-only: never calls SetMasterVolume / SetMute), plus cross-thread OnNotify delivery test.
   using(var w=new VolumeWatcher()){
    bool okReg=w.Start();
    check(okReg,"real Core Audio IAudioEndpointVolume RegisterControlChangeNotify succeeded ("+w.Status+")");
    int baseEvents=w.EventCount;
    float dl;bool dm;int de;
    check(!w.TryDrain(out dl,out dm,out de)&&de==baseEvents,"watcher baseline read has no pending initial event");
    IntPtr mem=Marshal.AllocHGlobal(32);
    try{
     Marshal.WriteInt32(mem,0,0);Marshal.WriteInt64(mem,8,0);
     int wantMute=1;float wantLvl=0.42f;
     var t1=new System.Threading.Thread(()=>{Marshal.WriteInt32(mem,16,wantMute);Marshal.WriteInt32(mem,20,VolumeWatcher.FloatToBits(wantLvl));w.HandleNotify(mem);});
     t1.Start();t1.Join(2000);
     check(w.TryDrain(out dl,out dm,out de)&&Math.Abs(dl-wantLvl)<1e-5&&dm==true&&de==baseEvents+1,"OnNotify from worker thread parses Mute@16/Level@20 and delivers via TryDrain");
     check(!w.TryDrain(out dl,out dm,out de),"second TryDrain without new OnNotify returns false");
    }finally{Marshal.FreeHGlobal(mem);}
    w.Dispose();
    check(!w.Registered&&!w.TryDrain(out dl,out dm,out de),"watcher Dispose unregisters cleanly and TryDrain stops delivering");
   }

   // Regression: baseline seeded from VolumeWatcher.Start() -> FIRST real slider change MUST meow immediately.
   var sb=new VolPolicy();sb.SetBaseline(0.23f,false);
   check(near(sb.StepLoud(16,false,false,false,true,true,0.31f,false),0.31f),"baseline seeded via SetBaseline -> FIRST real slider change 23%->31% meows immediately (not swallowed)");

   {
    var gate=new VisibleMeowGate();float ackLevel;bool ackManual;
    gate.Offer(.7f,false,0);check(gate.ForFrame(1,true)==.7f,"first frame sends");
    check(!gate.Acknowledge(10,false,out ackLevel,out ackManual),"rejected pose never sounds");
    check(gate.ForFrame(15,true)==.7f,"retries rejected pose");
    check(gate.Acknowledge(20,true,out ackLevel,out ackManual)&&ackLevel==.7f&&!ackManual,"visible frame sounds exactly once");
    check(!gate.Acknowledge(21,true,out ackLevel,out ackManual),"duplicate receipt silent");
    gate.Offer(.2f,false,30);gate.ForFrame(31,true);gate.Offer(.8f,false,32);
    check(!gate.Acknowledge(33,true,out ackLevel,out ackManual),"older frame cannot acknowledge newer event");
    check(gate.ForFrame(34,true)==.8f&&gate.Acknowledge(35,true,out ackLevel,out ackManual)&&ackLevel==.8f,"latest level wins");
    gate.Offer(.7f,false,100);check(gate.ForFrame(1001,true)<0,"stale impulse expires");
    gate.Offer(.4f,true,1100);gate.CancelAutomatic();check(gate.ForFrame(1101,false)<0,"manual waits until menu closes");
    check(gate.ForFrame(1102,true)==.4f&&gate.Acknowledge(1103,true,out ackLevel,out ackManual)&&ackManual,"manual visible acknowledgment");
    gate.Offer(.5f,false,1200);gate.ForFrame(1201,true);gate.Cancel();check(!gate.Acknowledge(1202,true,out ackLevel,out ackManual),"guard cancels in-flight");
   }
   foreach(string paw in new[]{"pawLeft","pawRight","pawBoth"}){
    var mix=new ActionAudio.Mixer();
    mix.Update(new ActionAudio.State{Kind=paw,Hit=true,Effects=true,Purr=true});
    check(!mix.Active&&mix.Hits==0,paw+" silent with other sounds on");
    mix.Update(new ActionAudio.State{Kind="idle",Pat=true});
    mix.Update(new ActionAudio.State{Kind=paw,Hit=true,Pat=true});
    check(mix.Active&&mix.Hits==1,paw+" independent opt-in");
   }
   // Exercise each embedded resource and both coat rates without playing on the user's device.
   Func<byte[],int,short> s16=(w,off)=>BitConverter.ToInt16(w,44+off*2);
   Func<byte[],double> peak=(w)=>{double m=0;for(int i=0;i<(w.Length-44)/2;i++){double v=Math.Abs((int)s16(w,i));if(v>m)m=v;}return m/32768.0;};
   for(int i=0;i<MeowClips.Count;i++){
    foreach(bool ginger in new[]{false,true}){
     byte[] w=MeowClips.BuildWav(i,1f,ginger);
     int rate=BitConverter.ToInt32(w,24),n=(w.Length-44)/2;
     string id="meow "+i+" @"+rate;
     check(rate==(ginger?20727:22050)&&BitConverter.ToInt32(w,28)==2*rate&&n>rate*0.30&&n<rate*0.86,id+" valid byte rate and duration");
     check(peak(w)<0.75&&peak(w)>peak(MeowClips.BuildWav(i,0.20f,ginger))&&peak(MeowClips.BuildWav(i,0,ginger))==0,id+" mute, gain and headroom");
     check(s16(w,0)==0&&s16(w,n-1)==0,id+" fade boundaries");
     using(var sp=new System.Media.SoundPlayer(new MemoryStream(w,false))){sp.Load();}
    }
   }
   using(var ma=new MeowAudio(true)){
    ma.Enqueue(0,false,false);Thread.Sleep(40);
    check(ma.PlayedCount==0,"mute skips playback");
    ma.Enqueue(0.85f,false,true);
    double t0w=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();while(ma.PlayedCount<1&&DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-t0w<3000){System.Threading.Thread.Sleep(15);}
    check(ma.PlayedCount>=1,"MeowAudio worker thread loads and processes queued meow in silent test mode");
    int basePlayed=ma.PlayedCount;
    for(int i=0;i<40;i++){ma.Enqueue(i%2==0?0.2f:0.85f,false,false);Thread.Sleep(28);}
    System.Threading.Thread.Sleep(420);
    int burstAdded=ma.PlayedCount-basePlayed;
    check(burstAdded==0&&ma.GapSkipped==40&&ma.AudioErrors==0,"40 slider events across 50% over 1.1 seconds do not machine-gun audio (played="+burstAdded+", gapSkipped="+ma.GapSkipped+")");
    ma.Enqueue(0.2f,true,false);Thread.Sleep(80);
    check(ma.PlayedCount==basePlayed+1,"new gesture after release plays again");
    double dBefore=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();ma.Dispose();double dAfter=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    check(dAfter-dBefore<1200,"MeowAudio.Dispose stops worker cleanly without hanging");
   }

   File.WriteAllLines(Path.Combine(root,"vol-emit-sequence.txt"),pairs.ToArray());
   lines.Add("ALL VOLUME MEOW POLICY PROOFS PASSED.");
   File.WriteAllText(Path.Combine(root,"vol-proof.txt"),String.Join("\n",lines.ToArray())+"\n",Encoding.UTF8);
   Environment.Exit(0);
  }catch(Exception ex){lines.Add("FAIL exception: "+ex);File.WriteAllText(Path.Combine(root,"vol-proof.txt"),String.Join("\n",lines.ToArray()),Encoding.UTF8);Environment.Exit(3);}
 }
}

internal sealed class Runner:ApplicationContext {
 volatile bool menuOpen; readonly uint ownPid=(uint)Process.GetCurrentProcess().Id; TrayGesture traySession; readonly PanelGuide guide=new PanelGuide(); readonly ShellPanels shellPanels=new ShellPanels();bool lastSpOpen;string lastSpCat="";bool avoid;bool showNative;ToolStripMenuItem nativePointerItem;volatile CursorGuardHost cursorHost;volatile bool cursorHostStarting;double cursorHostRetryAtMs; Overlay cat,dot;NotifyIcon tray;ContextMenuStrip menuStrip;System.Windows.Forms.Timer timer;FramePulse pulse;readonly bool probe; readonly string logPath; bool rendererStarting=false;EventWaitHandle stopEvent; bool bench=false;int benchCount=0,benchIndex=0;List<double> benchmark=new List<double>();List<double> benchWall=new List<double>();HashSet<string> benchKinds=new HashSet<string>();
 readonly Stopwatch watch=Stopwatch.StartNew();double last=0;bool ready=false,busy=false,paused=false,catOn=true,laserOn=false,soft=false,ginger=false,closing=false,reset=true;
 int displayHz=Win.DisplayHz(); double nextDueMs=0,lastPaceMs=0,lastSurfaceCheck=0,lastFgObs=0; bool trayVerified=false;
 sealed class FileJob{public string path,data;public bool append;} readonly Queue<FileJob> fileQ=new Queue<FileJob>(); readonly object fileLock=new object(); readonly AutoResetEvent fileSignal=new AutoResetEvent(false); Thread fileThread; volatile bool fileDone;
 int old=0,pending=0,wheel=0,cssSize=64,frames=0,wheelEvents=0;readonly VisibleMeowGate meowGate=new VisibleMeowGate();float lastVolEmitLoud=-1f;readonly VolPolicy volPolicy=new VolPolicy();readonly VolumeWatcher volWatcher=new VolumeWatcher();readonly MeowAudio meowAudio=new MeowAudio();bool meowSound,effectSound,purrSound,patSound;
 readonly ActionAudio actionAudio=new ActionAudio();
 int meowPainted,volMeowTriggers=0;string lastVolEmitAt="never";bool volInit=false,volPolling=false,volWatcherTried=false;int lastVolDiagEvents=-1;double lastVolDiagMs=-1e9;double nowDpi=1,roundTrip=0,lastFrameTime=0,started=0,windowMs=0,rendererMs=0,lastReportMs=0,lastReportFrame=0;readonly List<double> recent=new List<double>();readonly List<double> moving=new List<double>();int prevX,prevY,movedFrames=0;bool hadPoint=false,requestMoving=false,fullscreenSuspended=false,visibleBench=false;double visibleBenchStart=-1;IntPtr prevFg=IntPtr.Zero;double lastRaise=0;bool snapshot=false,laserSnapshot=false;
 readonly string binDir=AppDomain.CurrentDomain.BaseDirectory; readonly string root;
 public Runner(bool initialCat,bool initialLaser,bool benchmarkOnly,bool visualBench,bool invisible){string dataOverride=Environment.GetEnvironmentVariable("MOTE_DATA_DIR");root=(!string.IsNullOrEmpty(dataOverride))?dataOverride:((invisible||benchmarkOnly||visualBench)?binDir:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mote"));Directory.CreateDirectory(root);probe=invisible;Overlay.Invisible=probe;logPath=Path.Combine(root,(probe?"probe-":visualBench?"replay-":"live-")+Process.GetCurrentProcess().Id+".csv");File.WriteAllText(logPath,"time,surface,durationMs,frames,submitHz,motionGaps,activeHz,p95,p99,maxGap,pipeline95,ageMs,buttons,wheels,actions,busy,suspended,dpi,wakeMs,render95,transfer95,dispatch95,upload95\n");visibleBench=visualBench;catOn=initialCat;laserOn=initialLaser;if(!invisible&&!benchmarkOnly&&!visualBench){string[] cmd=Environment.GetCommandLineArgs();if(!cmd.Contains("--laser-only")&&!cmd.Contains("--cat-laser"))ReadMode();}bench=benchmarkOnly;string stopEvtName=Environment.GetEnvironmentVariable("MOTE_STOP_EVENT");if(string.IsNullOrEmpty(stopEvtName))stopEvtName="Local\\MoteDesktopCandidateV5MenuFixStop"+(probe?"Probe":"");stopEvent=new EventWaitHandle(false,EventResetMode.ManualReset,stopEvtName);
  cat=new Overlay("Mote Cat Preview",true);dot=new Overlay("Mote Laser Preview",false);cat.Wheel+=v=>{wheelEvents++;wheel=Math.Max(-960,Math.Min(960,wheel-v));};
  tray=new NotifyIcon{Icon=new Icon(Path.Combine(binDir,"assets","mote-tray.ico")),Visible=!probe&&!bench&&!visibleBench,Text="Mote"};
  var menu=new ContextMenuStrip();menuStrip=menu;menu.ShowImageMargin=false;menu.ShowCheckMargin=true;menu.Font=new Font("Microsoft YaHei UI",9f);menu.RenderMode=ToolStripRenderMode.System;
  var catOnly=Choice(menu.Items,"猫咪",()=>SetMode(true,false));var catAndLight=Choice(menu.Items,"猫咪 + 红点",()=>SetMode(true,true));var lightOnly=Choice(menu.Items,"仅红点",()=>SetMode(false,true));menu.Items.Add(new ToolStripSeparator());
  var role=new ToolStripMenuItem("角色");menu.Items.Add(role);var inkRole=Choice(role.DropDownItems,"Ink",()=>{soft=false;reset=true;});var softRole=Choice(role.DropDownItems,"SoftStep",()=>{soft=true;reset=true;});role.DropDownItems.Add(new ToolStripSeparator());Choice(role.DropDownItems,"叫一声",()=>{if(!catOn)SetMode(true,laserOn);if(paused)return;float ml=VolPolicy.LevelToLoud(volWatcher.Registered?volWatcher.CurrentLevel:0.7f,volWatcher.Registered&&volWatcher.CurrentMute);meowGate.Offer(ml,true,watch.Elapsed.TotalMilliseconds);lastVolEmitLoud=ml;lastVolEmitAt=DateTime.Now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture);});
  var color=new ToolStripMenuItem("毛色");menu.Items.Add(color);var black=Choice(color.DropDownItems,"黑色",()=>{ginger=false;});var orange=Choice(color.DropDownItems,"橙色",()=>{ginger=true;});
  var size=new ToolStripMenuItem("大小");menu.Items.Add(size);var small=Choice(size.DropDownItems,"小",()=>{cssSize=40;reset=true;});var normal=Choice(size.DropDownItems,"标准",()=>{cssSize=64;reset=true;});var large=Choice(size.DropDownItems,"大",()=>{cssSize=96;reset=true;});
  var sound=new ToolStripMenuItem("声音");menu.Items.Add(sound);menu.Items.Add(new ToolStripSeparator());
  SoundChoice(sound,"喵叫声","meow",v=>meowSound=v);
  SoundChoice(sound,"呼噜声","purr",v=>purrSound=v);
  SoundChoice(sound,"拍击音效","pat",v=>patSound=v);
  SoundChoice(sound,"其他动作音效","effects",v=>effectSound=v);
  avoid=File.Exists(Path.Combine(root,"edge-mode.setting"));
  var panels=new ToolStripMenuItem("系统面板");menu.Items.Add(panels);
  var inside=Choice(panels.DropDownItems,"跟随进入",()=>PanelMode(false));
  var outside=Choice(panels.DropDownItems,"沿边跟随",()=>PanelMode(true));
  showNative=ReadShowNative();
  string[] startupArgs=Environment.GetCommandLineArgs();bool cliLaser=startupArgs.Contains("--laser-only")||startupArgs.Contains("--cat-laser");
  if(cliLaser){showNative=false;cursorHostRetryAtMs=0;}
  else if(!File.Exists(Path.Combine(root,"mode.setting"))){catOn=true;laserOn=true;}
  if(showNative&&laserOn){laserOn=false;}
  var nativePointer=Choice(menu.Items,"显示原鼠标",()=>{showNative=!showNative;DotPolicy.ApplyNativeToggle(ref catOn,ref laserOn,ref showNative);SaveShowNative();SaveMode();if(!laserOn){dot.Hide();dotAlpha=0;lastDotAlphaByte=-1;}if(catOn)StartRenderer();cursorHostRetryAtMs=0;if(!showNative&&cursorHost!=null)cursorHost.ClearEmergency();SyncNativePointer(true);UpdateDotVisual();UpdateTooltip();});nativePointerItem=nativePointer;nativePointer.Checked=showNative;nativePointer.Enabled=true;nativePointer.ToolTipText="默认不勾选（隐藏原鼠标，用猫咪+红点当指针）；勾选则显示原鼠标并关闭红点";var pause=Choice(menu.Items,"暂停",Toggle);menu.Items.Add(new ToolStripSeparator());Choice(menu.Items,"退出 Mote",()=>ExitThread());
  if(!bench&&!probe&&!visibleBench){
   cat.PauseShortcut+=()=>{Toggle();File.AppendAllText(Path.Combine(root,"pause-events.txt"),DateTime.Now.ToString("HH:mm:ss")+" paused="+paused+"\n");};
   bool shortcut=cat.EnablePauseShortcut();if(shortcut)pause.ShortcutKeyDisplayString="Ctrl+Alt+Shift+M";
   File.WriteAllText(Path.Combine(root,"shortcut.txt"),"Ctrl+Alt+Shift+M registered="+shortcut);
  }
  Action syncMenu=()=>{inside.Checked=!avoid;outside.Checked=avoid;catOnly.Checked=catOn&&!laserOn;catAndLight.Checked=catOn&&laserOn;lightOnly.Checked=!catOn&&laserOn;inkRole.Checked=!soft;softRole.Checked=soft;black.Checked=!ginger;orange.Checked=ginger;small.Checked=cssSize==40;normal.Checked=cssSize==64;large.Checked=cssSize==96;pause.Checked=paused;nativePointer.Checked=showNative;nativePointer.Enabled=true;role.Text="角色";color.Text="毛色";size.Text="大小";if(!probe&&!bench&&!visibleBench){try{QueueWrite(Path.Combine(root,"menu-proof.txt"),String.Join("\n",new[]{catOnly.Text+" checked="+catOnly.Checked,catAndLight.Text+" checked="+catAndLight.Checked,lightOnly.Text+" checked="+lightOnly.Checked,role.Text+": "+inkRole.Text+"="+inkRole.Checked+", "+softRole.Text+"="+softRole.Checked,color.Text+": "+black.Text+"="+black.Checked+", "+orange.Text+"="+orange.Checked,size.Text+": "+small.Text+"="+small.Checked+", "+normal.Text+"="+normal.Checked+", "+large.Text+"="+large.Checked,nativePointer.Text+" checked="+nativePointer.Checked+" enabled="+nativePointer.Enabled,pause.Text+" checked="+pause.Checked}),false);}catch{}}};syncMenu();menu.Opening+=(sender,args)=>syncMenu();
  var skin=MoteMenu.Attach(menu);
  if(Environment.GetCommandLineArgs().Contains("--menu-proof")){
   pause.ShortcutKeyDisplayString="Ctrl+Alt+Shift+M";
   skin.Proof(Path.Combine(root,"menu.png"));
   ((MoteMenu)panels.DropDown.Tag).Proof(Path.Combine(root,"panels.png"));
   cat.Dispose();dot.Dispose();tray.Dispose();stopEvent.Dispose();return;
  }
  traySession=TrayGesture.Attach(tray,menu,root);cat.RawButtonDown+=()=>traySession.OnRawButton();menu.Opened+=(s,e)=>{menuOpen=true;pending=0;wheel=0;lastRaise=0;RaiseAboveMenus();};menu.Closed+=(s,e)=>{menuOpen=false;lastMotion=watch.Elapsed.TotalMilliseconds;lastRaise=0;};foreach(ToolStripMenuItem m in new[]{role,color,size,panels})m.DropDownOpened+=(s,e)=>{lastRaise=0;RaiseAboveMenus();};
  timer=new System.Windows.Forms.Timer{Interval=16};timer.Tick+=(s,e)=>HousekeepTick();
  if(catOn||bench)StartRenderer();
  UpdateTooltip();timer.Start();try{pulse=new FramePulse(cat,Tick,()=>MenuActive,ShouldFramePulse);}catch{}
 }

 static string ResolveNodeExe(){
  string env=Environment.GetEnvironmentVariable("MOTE_NODE");
  if(!string.IsNullOrWhiteSpace(env)&&File.Exists(env))return env;
  string dir=AppDomain.CurrentDomain.BaseDirectory;
  string a=Path.Combine(dir,"node.exe"),b=Path.Combine(dir,"runtime","node.exe");
  if(File.Exists(a))return a;
  if(File.Exists(b))return b;
  string sys=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe");
  if(File.Exists(sys))return sys;
  return "node.exe";
 }
 static string BuildNodePath(string dir){
  var paths=new System.Collections.Generic.List<string>();
  foreach(string cand in new[]{Path.Combine(dir,"node_modules"),Path.GetFullPath(Path.Combine(dir,@"..\node_modules"))}){
   if(Directory.Exists(cand)&&!paths.Contains(cand))paths.Add(cand);
  }
  string cur=Environment.GetEnvironmentVariable("NODE_PATH")??"";
  foreach(string part in cur.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){
   string t=part.Trim();
   if(Directory.Exists(t)&&!paths.Contains(t))paths.Add(t);
  }
  string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".cache\codex-runtimes\codex-primary-runtime\dependencies\node\node_modules");
  if(Directory.Exists(legacy)&&!paths.Contains(legacy))paths.Add(legacy);
  return string.Join(";",paths.ToArray());
 }
 [DllImport("kernel32.dll")] static extern bool IsProcessorFeaturePresent(uint feature);
 System.IO.MemoryMappedFiles.MemoryMappedFile tile;
 System.IO.MemoryMappedFiles.MemoryMappedViewAccessor pixelsView;
 double launchTime; Process child; Stream input; int sequence, inflight;
 void StartRenderer(){
  if(rendererStarting||ready||closing)return;
  rendererStarting=true;launchTime=watch.Elapsed.TotalSeconds;
  try{
   string node=ResolveNodeExe();
   var start=new ProcessStartInfo(node,"\""+Path.Combine(binDir,"render.cjs")+"\""){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=binDir,
    RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8
   };
   start.EnvironmentVariables.Remove("NODE_OPTIONS");
   start.EnvironmentVariables["MOTE_AVX2"]=IsProcessorFeaturePresent(40)&&File.Exists(Path.Combine(binDir,"blur.node"))?"1":"0";
   start.EnvironmentVariables["NODE_PATH"]=BuildNodePath(binDir);
   string map="Local\\MoteTile-"+Guid.NewGuid().ToString("N");
   tile=System.IO.MemoryMappedFiles.MemoryMappedFile.CreateNew(map,9*1024*1024);
   pixelsView=tile.CreateViewAccessor(0,9*1024*1024,System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read);
   start.EnvironmentVariables["MOTE_TILE"]=map;
   child=Process.Start(start);
   try{child.PriorityClass=ProcessPriorityClass.Normal;}catch{}
   child.ErrorDataReceived+=(sender,e)=>{if(e.Data!=null)File.AppendAllText(Path.Combine(root,"worker-errors.txt"),e.Data+"\n");};
   child.BeginErrorReadLine();
   input=child.StandardInput.BaseStream;
   var reader=new Thread(ReadTiles){IsBackground=true,Name="Mote pixel reader"};
   reader.Start();
  }catch(Exception ex){Failure(ex.Message);}
 }
 void ReadTiles(){
  try{
   using(var r=new BinaryReader(child.StandardOutput.BaseStream)){
    if(r.ReadInt32()!=0x35544f4d)throw new IOException("Bad worker");
    safeInvoke(()=>{ready=true;rendererStarting=false;});
    byte[] pixels=null;
    while(!closing){
     int seq=r.ReadInt32(),x=r.ReadInt32(),y=r.ReadInt32(),w=r.ReadInt32(),h=r.ReadInt32();
     double ms=r.ReadInt32()/1000.0; int held=r.ReadInt32(),len=r.ReadInt32();
     if(w<1||h<1||w>1500||h>1500||len<1||len>16)throw new IOException("Bad tile");
     byte[] state=r.ReadBytes(16);
     string kind=Encoding.ASCII.GetString(state,0,len);
     bool impact=len<16&&(state[15]&1)!=0; bool visibleMeow=len<16&&(state[15]&2)!=0;
     if(pixels==null||pixels.Length!=w*h*4)pixels=new byte[w*h*4];
     long received=watch.ElapsedTicks;
     var handle=pixelsView.SafeMemoryMappedViewHandle;
     bool pinned=false;
     try{handle.DangerousAddRef(ref pinned);Marshal.Copy(handle.DangerousGetHandle(),pixels,0,pixels.Length);}
     finally{if(pinned)handle.DangerousRelease();}
     safeInvoke(()=>{
      if(closing||!ready||!busy||seq!=inflight)return;
      if(bench){
       if(!pixels.Any(v=>v!=0)){Failure("Blank mapped frame");return;}
       busy=false;benchmark.Add(ms);benchWall.Add(watch.Elapsed.TotalMilliseconds-started*1000);
       benchKinds.Add(kind);if(held!=0)benchKinds.Add("grip");
       if(++benchCount>=360)BenchEnd();
       return;
      }
      if(kind=="roll"||kind.StartsWith("paw"))seen.Add(kind);
      lastCatKind=kind;lastHeld=(held!=0);
      double arrive=received*1000.0/Stopwatch.Frequency;
      js.Add(ms);transport.Add(arrive-started*1000-ms);dispatch.Add(watch.Elapsed.TotalMilliseconds-arrive);
      int previousFrames=frames;
      ReceivePixels(x,y,w,h,ms,pixels);
      float acknowledgedLoud;bool manualMeow;
      bool painted=visibleMeow&&frames>previousFrames&&cat.Visible&&!MenuActive;
      if(painted)meowPainted++;
      if(meowGate.Acknowledge(watch.Elapsed.TotalMilliseconds,painted,out acknowledgedLoud,out manualMeow)
         &&meowSound&&AllowActionAudio())meowAudio.Enqueue(acknowledgedLoud,ginger,manualMeow);
      if(frames>previousFrames&&AllowActionAudio()&&cat.Visible)actionAudio.Frame(kind,held!=0,impact,ginger,effectSound,purrSound,patSound);
      else actionAudio.Stop();
      // Next frame is driven by the steady FramePulse grid, not immediate recursive resubmit.
     });
    }
   }
  }catch(Exception e){safeInvoke(()=>Failure(e.Message));}
 }
 void Send(string request){
  float ml=meowGate.ForFrame(watch.Elapsed.TotalMilliseconds,!MenuActive&&!bench&&!probe&&!visibleBench);
  byte[] a=Encoding.ASCII.GetBytes(request.Substring(0,request.LastIndexOf(' ')+1)+(++sequence)+" "+ml.ToString("0.###",CultureInfo.InvariantCulture)+"\n");
  inflight=sequence;
  input.Write(a,0,a.Length);input.Flush();
 }
 void StopWorker(){
  ready=false;
  try{if(input!=null)input.Close();}catch{}
  try{if(child!=null&&!child.WaitForExit(350))child.Kill();}catch{}
  if(child!=null)child.Dispose();
  if(pixelsView!=null)pixelsView.Dispose();if(tile!=null)tile.Dispose();
 }

 readonly HashSet<string> seen=new HashSet<string>();
 readonly List<double> js=new List<double>(),transport=new List<double>(),dispatch=new List<double>(),uploadTimes=new List<double>(),gaps=new List<double>(), costs=new List<double>();
 string surface=""; double since,lastSubmit,lastMotion,priorCheck;
 bool active; int samples,clickBits,wheels;double worst,firstCost;bool firstMoving;
 uint prevPid;
 void Inspect(IntPtr fg,double t){
  if(fg==prevFg&&t-priorCheck<250)return;
  uint pid;Win.GetWindowThreadProcessId(fg,out pid);priorCheck=t;
  if(fg==prevFg&&pid==prevPid&&surface!="Unknown")return;
  prevPid=pid;
  string s=Win.Classify(fg,pid);
  if(surface!=s){Record(t);surface=s;lastSubmit=0;}
 }
 void Sample(double end){
  if(lastSubmit>0){
   double interval=end-lastSubmit;
   worst=Math.Max(worst,interval);
   if(active&&!firstMoving)gaps.Add(interval);
  }
  if(firstMoving)firstCost=Math.Max(firstCost,end-started*1000);
  costs.Add(end-started*1000);
  samples++;lastSubmit=end;
 }
 static double P95(List<double> list){list.Sort();double q=Quantile(list.ToArray(),.95);list.Clear();return q;}
 void Record(double t){
  if(surface.Length>0&&t>since){
   var a=gaps.OrderBy(v=>v).ToArray();var b=costs.OrderBy(v=>v).ToArray();
   string row=String.Format(CultureInfo.InvariantCulture,"{0:HH:mm:ss.fff},{1},{2:0},{3},{4:0.0},{5},{6:0.0},{7:0.00},{8:0.00},{9:0.00},{10:0.00},{11:0},{12},{13},{14},{15},{16},{17:0.00},{18:0.00},{19:0.00},{20:0.00},{21:0.00},{22:0.00}\n",
    DateTime.Now,surface,t-since,samples,1000*samples/(t-since),a.Length,a.Length==0?0:1000*a.Length/a.Sum(),Quantile(a,.95),Quantile(a,.99),worst,Quantile(b,.95),t-lastFrameTime,clickBits,wheelEvents-wheels,String.Join("+",seen.ToArray()),busy,fullscreenSuspended,nowDpi,firstCost,P95(js),P95(transport),P95(dispatch),P95(uploadTimes));
   QueueWrite(logPath,row,true);
  }
  since=t;gaps.Clear();costs.Clear();samples=0;worst=firstCost=0;seen.Clear();clickBits=0;wheels=wheelEvents;
 }
 void BenchEnd(){
  double wall95=benchWall.OrderBy(v=>v).ElementAt((int)(benchWall.Count*.95));
  File.WriteAllText(Path.Combine(root,"bench-result.txt"),String.Format(CultureInfo.InvariantCulture,"360 frames; mean Canvas {0:0.00}ms; mean mapped round trip {1:0.00}ms; p95 {2:0.00}ms; kinds {3}",benchmark.Average(),benchWall.Average(),wall95,String.Join(",",benchKinds.ToArray())));
  ExitThread();
 }
 bool MenuActive { get { return menuStrip!=null && !menuStrip.IsDisposed && menuStrip.Visible; } }
 ToolStripMenuItem Choice(ToolStripItemCollection items,string label,Action action){var entry=new ToolStripMenuItem(label);entry.Click+=(sender,args)=>action();items.Add(entry);return entry;}
 void Add(ContextMenuStrip menu,string label,Action action){var entry=new ToolStripMenuItem(label);entry.Click+=(s,e)=>action();menu.Items.Add(entry);}
 void safeInvoke(Action a){try{if(!closing&&cat!=null&&!cat.IsDisposed&&cat.IsHandleCreated)cat.BeginInvoke(a);}catch{}}
 void PanelMode(bool edge){
  avoid=edge;
  try{var file=Path.Combine(root,"edge-mode.setting");if(edge)File.WriteAllText(file,"edge");else if(File.Exists(file))File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void ReadMode(){try{string f=Path.Combine(root,"mode.setting");if(File.Exists(f)){string[] p=File.ReadAllText(f).Trim().Split(',');if(p.Length==2){catOn=p[0]=="1";laserOn=p[1]=="1";}}}catch{}}
 void SaveMode(){if(probe||bench||visibleBench)return;try{File.WriteAllText(Path.Combine(root,"mode.setting"),(catOn?"1":"0")+","+(laserOn?"1":"0"));}catch{}}
 void SetMode(bool c,bool r){catOn=c;laserOn=r;paused=false;reset=true;dotCovered=false;lastDotAlphaByte=-1;bool prevShowNative=showNative;DotPolicy.ApplyLaserMode(ref catOn,ref laserOn,ref showNative);if(showNative!=prevShowNative){SaveShowNative();cursorHostRetryAtMs=0;if(!showNative&&cursorHost!=null)cursorHost.ClearEmergency();}if(catOn)StartRenderer();if(!catOn){cat.Hide();catSnapValid=false;}if(!laserOn){dot.Hide();dotAlpha=0;}SaveMode();SaveShowNative();SyncNativePointer(true);UpdateDotVisual();UpdateTooltip();}
 void Toggle(){paused=!paused;reset=true;pending=0;wheel=0;if(paused){cat.Hide();dot.Hide();}SyncNativePointer(true);UpdateTooltip();}
 bool ReadShowNative(){
  try{var f=Path.Combine(root,"show-native-cursor.setting");if(File.Exists(f))return DotPolicy.ReadShowNativeSetting(File.ReadAllText(f),true);}catch{}
  return false;
 }
 void SaveShowNative(){try{File.WriteAllText(Path.Combine(root,"show-native-cursor.setting"),showNative?"1":"0");}catch{}}
 void SoundChoice(ToolStripMenuItem menu,string label,string key,Action<bool> apply){
  string file=Path.Combine(root,key+"-sound.setting");
  var item=new ToolStripMenuItem(label){CheckOnClick=true};
  if(!probe&&!bench&&!visibleBench){
   try{item.Checked=File.Exists(file)&&File.ReadAllText(file).Trim()=="1";}catch{}
  }
  apply(item.Checked);
  item.Click+=(s,e)=>{
   apply(item.Checked);
   try{File.WriteAllText(file,item.Checked?"1":"0");}catch{}
  };
  menu.DropDownItems.Add(item);
 }
 bool AllowActionAudio(){return volPolling&&!closing&&catOn&&ready&&!paused&&!fullscreenSuspended&&!gameSuppressed&&!MenuActive&&surface!="Protected"&&surface!="Game"&&(!volWatcher.Registered||(!volWatcher.CurrentMute&&volWatcher.CurrentLevel>0));}
 bool gameSuppressed=false;string gameSuppressReason="";IntPtr guardLastFg=IntPtr.Zero;string guardCachedSurface="Unknown";double guardLastClassifyMs;
 // Runs on UI thread (both HousekeepTick 16ms and Tick). Enforces: never show cat/dot and never keep system
 // cursors transparent while a game (or immersive fullscreen game window) is foreground.
 bool EvaluateGameGuard(){return EvaluateGameGuardForWindow(Win.GetForegroundWindow());}
 bool EvaluateGameGuardForWindow(IntPtr fg){
  try{
   double now=watch.Elapsed.TotalMilliseconds;
   uint pid;Win.GetWindowThreadProcessId(fg,out pid);
   if(fg!=guardLastFg||now-guardLastClassifyMs>=80){guardCachedSurface=Win.Classify(fg,pid);guardLastFg=fg;guardLastClassifyMs=now;}
   bool suppress=GameGuard.ShouldSuppress(guardCachedSurface);
   if(suppress){
    bool was=gameSuppressed;
    gameSuppressed=true;gameSuppressReason="game-surface";
    fullscreenSuspended=true;catSnapValid=false;dotCovered=false;dotAlpha=0;lastDotAlphaByte=-1;pending=0;wheel=0;
    if(cat.Visible)cat.Hide();if(dot.Visible)dot.Hide();
    SyncNativePointer(true);
    if(!was){UpdateTooltip();QueueWrite(Path.Combine(root,"game-suppress-events.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" enter game-surface surface="+guardCachedSurface+"\n",true);}
    return true;
   }
   if(gameSuppressed){
    gameSuppressed=false;gameSuppressReason="";if(guardCachedSurface!="Protected")fullscreenSuspended=false;reset=true;hadPoint=false;lastMotion=now;pending=0;wheel=0;
    UpdateTooltip();
    QueueWrite(Path.Combine(root,"game-suppress-events.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" leave surface="+guardCachedSurface+"\n",true);
   }
  }catch{}
  return gameSuppressed;
 }
 bool ShouldHideNative(){
  try{
   if(probe||bench||visibleBench||closing||showNative||paused||fullscreenSuspended||gameSuppressed)return false;
   if(!ready||rendererStarting)return false;
   bool catShown=catOn&&cat!=null&&cat.Visible,dotShown=laserOn&&dot!=null&&dot.Visible;
   if(!catShown&&!dotShown)return false;
   if(catShown&&lastFrameTime>0&&watch.Elapsed.TotalMilliseconds-lastFrameTime>600)return false;
   return true;
  }catch{return false;}
 }
 void SyncNativePointer(bool immediate){
  try{
   if(probe||bench||visibleBench)return;
   bool want=ShouldHideNative();
   var h=cursorHost;
   if(h!=null){
    h.SetDesired(want);
    if(h.EmergencyActive&&!showNative){showNative=true;SaveShowNative();}
    if(nativePointerItem!=null&&!nativePointerItem.IsDisposed)nativePointerItem.Checked=showNative;
    if(h.Failed){
     if(ReferenceEquals(cursorHost,h))cursorHost=null;
     cursorHostRetryAtMs=watch.Elapsed.TotalMilliseconds+3000;
     h.StopSignal();
     ThreadPool.QueueUserWorkItem(delegate{try{h.Dispose();}catch{}});
    }
    return;
   }
   if(!want||cursorHostStarting)return;
   double now=watch.Elapsed.TotalMilliseconds;
   if(now<cursorHostRetryAtMs)return;
   string exePath=Path.Combine(binDir,"MoteCursorGuard.exe");
   if(!File.Exists(exePath))return;
   cursorHostStarting=true;cursorHostRetryAtMs=now+5000;
   ThreadPool.QueueUserWorkItem(delegate{
    CursorGuardHost made=null;
    try{made=new CursorGuardHost(exePath,root,0);}catch{made=null;}
    if(closing){if(made!=null){try{made.Dispose();}catch{}}cursorHostStarting=false;return;}
    if(made!=null)cursorHost=made;
    cursorHostStarting=false;
   });
  }catch{}
 }
 int CatBand(){int b=-1;if(cat!=null&&cat.IsHandleCreated)Win.GetWindowBand(cat.Handle,out b);return b;}
 void UpdateTooltip(){tray.Text=gameSuppressed?"Mote（游戏中已自动隐藏）":paused?"Mote（已暂停）":catOn?(laserOn?"Mote 猫咪 + 红点":"Mote 猫咪"):"Mote 红点";}
 void Failure(string error){if(closing)return;File.AppendAllText(Path.Combine(root,"error.txt"),DateTime.Now.ToString()+" "+error+"\n");ExitThread();}
 double ActiveIntervalMs(){double r=displayHz;double hz=r>=120?(r%120==0?120:Math.Min(r,120)):r;return 1000.0/Math.Max(30,hz);}
 double IdleIntervalMs(){double r=displayHz;double hz=r%60==0?60:Math.Min(r,60);return 1000.0/Math.Max(30,hz);}
 bool ShouldFramePulse(){
  try{
   if(closing||busy||!catOn||paused||fullscreenSuspended||gameSuppressed)return false;
   double now=watch.Elapsed.TotalMilliseconds;
   double interval=(active?ActiveIntervalMs():IdleIntervalMs());
   if(nextDueMs<=0||Math.Abs(interval-lastPaceMs)>0.5){nextDueMs=now+interval;lastPaceMs=interval;return false;}
   if(now+0.35<nextDueMs)return false;
   nextDueMs+=interval;
   if(nextDueMs<now-interval)nextDueMs=now+interval;
   return true;
  }catch{return false;}
 }
 void RaiseAboveMenus(){
  if(closing||paused||fullscreenSuspended||gameSuppressed||cat==null||!cat.Visible)return;
  double lr=0;ZPolicy.Step(cat,dot,"Menu",true,fullscreenSuspended,Win.GetForegroundWindow(),IntPtr.Zero,watch.Elapsed.TotalMilliseconds,ref lr,ownPid);lastRaise=lr;
 }
 void QueueWrite(string path,string data,bool append){
  EnsureFileThread();
  lock(fileLock){
   if(fileQ.Count>400)return;
   fileQ.Enqueue(new FileJob{path=path,data=data,append=append});
  }
  try{fileSignal.Set();}catch{}
 }
 void EnsureFileThread(){
  lock(fileLock){if(fileThread!=null)return;fileThread=new Thread(RunFileWriter){IsBackground=true,Name="Mote file writer"};fileThread.Start();}
 }
 void RunFileWriter(){
  while(true){
   fileSignal.WaitOne(200);
   while(true){
    FileJob job=null;
    lock(fileLock){if(fileQ.Count>0)job=fileQ.Dequeue();}
    if(job==null)break;
    try{if(job.append)File.AppendAllText(job.path,job.data);else File.WriteAllText(job.path,job.data);}catch{}
   }
   if(fileDone)return;
  }
 }
 static int Keys(){int keys=0;if((Win.GetAsyncKeyState(1)&0x8000)!=0)keys|=1;if((Win.GetAsyncKeyState(2)&0x8000)!=0)keys|=2;if((Win.GetAsyncKeyState(4)&0x8000)!=0)keys|=4;return keys;}
 void PollVolumeKeys(){
  if(!volInit){volInit=true;volPolling=!probe&&!bench&&!visibleBench&&string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MOTE_DATA_DIR"));}
  if(!volPolling||closing)return;
  if(!volWatcherTried){volWatcherTried=true;if(volWatcher.Start())volPolicy.SetBaseline(volWatcher.CurrentLevel,volWatcher.CurrentMute);}
  float ml=0f;bool mm=false;int me=volWatcher.EventCount;
  bool reg=volWatcher.Registered;
  bool hasM=reg&&volWatcher.TryDrain(out ml,out mm,out me);
  if(!reg){ml=.7f;mm=false;}
  bool en=!paused&&catOn&&!MenuActive&&!fullscreenSuspended&&!gameSuppressed;
  float loud=volPolicy.StepLoud(watch.Elapsed.TotalMilliseconds,(Win.GetAsyncKeyState(0xAF)&0x8000)!=0,(Win.GetAsyncKeyState(0xAE)&0x8000)!=0,(Win.GetAsyncKeyState(0xAD)&0x8000)!=0,en,hasM,ml,mm);
  if(loud>=0f){
   meowGate.Offer(loud,false,watch.Elapsed.TotalMilliseconds);lastVolEmitLoud=loud;lastVolEmitAt=DateTime.Now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture);volMeowTriggers++;
   // Sound is enqueued by ReadTiles only after the acknowledged meow pose has been painted.
  }
  double nowMs=watch.Elapsed.TotalMilliseconds;
  if(me!=lastVolDiagEvents||nowMs-lastVolDiagMs>=500){
   lastVolDiagEvents=me;lastVolDiagMs=nowMs;
   string diag="Time="+DateTime.Now.ToString("HH:mm:ss.fff",CultureInfo.InvariantCulture)+"\r\nRegistered="+reg+"\r\nStatus="+volWatcher.Status+"\r\nMasterEvents="+me+"\r\nMasterLevel="+(ml*100).ToString("0.0",CultureInfo.InvariantCulture)+"%\r\nMute="+mm+"\r\nLastEmittedLoud="+lastVolEmitLoud.ToString("0.###",CultureInfo.InvariantCulture)+"\r\nLastEmitAt="+lastVolEmitAt+"\r\nTotalVolTriggers="+volMeowTriggers+"\r\nMeowFrames="+meowPainted+"\r\nVisibleReceipts="+meowGate.Receipts+"\r\nExpired="+meowGate.Expired+"\r\nPaused="+paused+"\r\nMenuOpen="+MenuActive+"\r\nSoundEnabled="+meowSound+"\r\nAudioEnqueued="+meowAudio.TriggerCount+"\r\nAudioPlayed="+meowAudio.PlayedCount+"\r\nAudioErrors="+meowAudio.AudioErrors+"\r\nAudioLastError="+meowAudio.LastAudioError+"\r\nPatEnabled="+patSound+"\r\nEffectsEnabled="+effectSound+"\r\nPurrEnabled="+purrSound+"\r\nActionStreams="+actionAudio.Starts+"\r\nActionErrors="+actionAudio.Errors+"\r\nAudioGapSkipped="+meowAudio.GapSkipped+"\r\nEnabled="+en+"\r\n";
   QueueWrite(Path.Combine(root,"volume-watch.txt"),diag,false);
  }
 }
 void HousekeepTick(){
  try{
   if(closing)return;
   PollVolumeKeys();
   if(!AllowActionAudio()||watch.Elapsed.TotalMilliseconds-lastFrameTime>350)actionAudio.Stop();
   if(stopEvent.WaitOne(0)||(probe&&watch.Elapsed.TotalSeconds>1200)){ExitThread();return;}
   if((busy&&watch.Elapsed.TotalSeconds-started>2)||(rendererStarting&&watch.Elapsed.TotalSeconds-launchTime>10)){Failure("Renderer timeout, request "+inflight);return;}
   SyncNativePointer(false);
   UpdateDotVisual();
   if(EvaluateGameGuard()){SyncNativePointer(true);return;}
   if(fullscreenSuspended&&!paused){
    Win.POINT hp;
    IntPtr hfg=Win.GetForegroundWindow();
    uint hpid;Win.GetWindowThreadProcessId(hfg,out hpid);
    string hs=(hfg!=IntPtr.Zero&&hfg==prevFg)?surface:Win.Classify(hfg,hpid);
    if(Win.GetCursorPos(out hp)&&hs!="Protected"&&hs!="Game"&&!gameSuppressed){fullscreenSuspended=false;reset=true;}
   }
  }catch{}
 }
 void Tick(){SyncNativePointer(false);double tickNow=watch.Elapsed.TotalMilliseconds;if(traySession!=null&&MenuActive&&tickNow-lastFgObs>=50){lastFgObs=tickNow;traySession.ObserveForeground();}
  if(stopEvent.WaitOne(0)||(probe&&watch.Elapsed.TotalSeconds>1200)){ExitThread();return;} if((busy&&watch.Elapsed.TotalSeconds-started>2)||(rendererStarting&&watch.Elapsed.TotalSeconds-launchTime>10)){Failure("Renderer timeout, request "+inflight);return;} if(bench){if(watch.Elapsed.TotalSeconds>25){Failure("Benchmark timed out");return;}if(!ready||busy)return;int i=benchIndex++%120;int k=benchIndex/120;int x=i<25?-400+i*10:i<60?1000+(i-25)*8:1800+(i-60)*4,y=i<60?5:1080;int p2=i==29?1:i==55?2:i==67?4:0;bool hold=i>=83&&i<110;string line=String.Join(" ",new[]{x.ToString(),y.ToString(),"0.01667",p2.ToString(),hold?"1":"0",i==75?"120":"0","64",k==1?"1.5":"1",k==1?"1":"0",k==2?"1":"0",i==0?"1":"0","0"});busy=true;started=watch.Elapsed.TotalMilliseconds/1000;Send(line);return;} Report(false); Win.POINT p;if(!Win.GetCursorPos(out p)){cat.Hide();dot.Hide();fullscreenSuspended=true;pending=wheel=0;SyncNativePointer(true);return;}
  if(visibleBench){if(!ready)return;if(visibleBenchStart<0){visibleBenchStart=watch.Elapsed.TotalMilliseconds;recent.Clear();moving.Clear();lastReportMs=visibleBenchStart;lastReportFrame=frames;}double bt=(watch.Elapsed.TotalMilliseconds-visibleBenchStart)/1000;if(bt>=8){Report(true);ExitThread();return;}
 var bounds=Screen.PrimaryScreen.Bounds; p.x=bounds.Left+bounds.Width/2+(int)(240*Math.Sin(bt*3.0));p.y=bounds.Top+bounds.Height/2+(int)(145*Math.Sin(bt*4.3));pending=0;wheel=0;}
 int keys=visibleBench?0:Keys();if(MenuActive){pending=0;wheel=0;old=keys;keys=0;}else{pending|=keys&~old;clickBits|=pending;old=keys;}
  if(paused){meowGate.Cancel();return;}
  if(EvaluateGameGuard()){pending=0;wheel=0;meowGate.Cancel();SyncNativePointer(false);return;}
  var fg=Win.GetForegroundWindow();double ztime=watch.Elapsed.TotalMilliseconds;if(fg!=prevFg||ztime-lastSurfaceCheck>=40){lastSurfaceCheck=ztime;Inspect(fg,ztime);if(surface=="Protected"||surface=="Game"){if(!fullscreenSuspended){cat.Hide();dot.Hide();prevFg=fg;fullscreenSuspended=true;reset=true;}pending=0;wheel=0;meowGate.Cancel();SyncNativePointer(true);return;}if(fullscreenSuspended&&!gameSuppressed){fullscreenSuspended=false;reset=true;}ZPolicy.Step(cat,dot,surface,MenuActive,fullscreenSuspended||gameSuppressed,fg,prevFg,ztime,ref lastRaise,ownPid);prevFg=fg;}SyncNativePointer(false);if(fullscreenSuspended||gameSuppressed){pending=0;wheel=0;meowGate.Cancel();return;}
  if(MenuActive)meowGate.CancelAutomatic();
  if(laserOn)DrawLaser(p);
  if(!catOn||!ready||busy||watch.Elapsed.TotalMilliseconds-started*1000<2.0){if(!catOn||!ready){pending=0;wheel=0;}if(!catOn)meowGate.Cancel();return;}
  var dpi=Win.Dpi(p);if(Math.Abs(dpi-nowDpi)>.01){nowDpi=dpi;reset=true;}
  int physSize=(int)Math.Round(cssSize*dpi);
  shellPanels.Poll(ztime,physSize);
  if(shellPanels.IsOpen){
   Rectangle panelWork=Screen.FromHandle(shellPanels.Hwnd).WorkingArea;
   guide.ApplyCard(shellPanels.Hwnd,shellPanels.Category,shellPanels.CardRect,panelWork,ref p,ztime,physSize,avoid);
  }else if(surface=="Search"||surface=="Shell"){
   guide.Apply(fg,surface,ref p,ztime,physSize,avoid);
  }else{
   guide.Apply(IntPtr.Zero,"",ref p,ztime,physSize,avoid);
  }
  if(shellPanels.IsOpen!=lastSpOpen||(shellPanels.IsOpen&&shellPanels.Category!=lastSpCat)){
   lastSpOpen=shellPanels.IsOpen;lastSpCat=shellPanels.Category;
   QueueWrite(Path.Combine(root,"panel-events.log"),DateTime.Now.ToString("HH:mm:ss.fff")+" open="+shellPanels.IsOpen+" cat="+shellPanels.Category+" card="+shellPanels.CardRect+" guided="+guide.Guided+" side="+guide.Side+" mode="+(avoid?"edge":"inside")+"\n",true);
  }
  requestMoving=hadPoint&&(prevX!=p.x||prevY!=p.y);double current=watch.Elapsed.TotalMilliseconds;firstMoving=requestMoving&&current-lastMotion>900;if(requestMoving||reset||pending!=0||wheel!=0||keys!=0||meowGate.Has(current))lastMotion=current;active=current-lastMotion<900||lastCatKind=="meow";if(!active&&current-last*1000<IdleIntervalMs()*0.85)return;hadPoint=true;prevX=p.x;prevY=p.y;double t=watch.Elapsed.TotalMilliseconds/1000,dt=last==0?1.0/60:Math.Min(.05,t-last);last=t;started=t;
  string args=String.Join(" ",new[]{p.x.ToString(),p.y.ToString(),dt.ToString("0.00000",CultureInfo.InvariantCulture),pending.ToString(),keys.ToString(),wheel.ToString(),cssSize.ToString(),dpi.ToString("0.00",CultureInfo.InvariantCulture),soft?"1":"0",ginger?"1":"0",reset?"1":"0","0"});
  pending=0;wheel=0;reset=false;busy=true;
  try{Send(args);}catch{busy=false;Failure("Renderer input closed");}
 }
 // Web B approved: 5 CSS px #ff3038 core; two restrained Gaussian-like shadow layers.
 // Use physical-pixel supersampling and center the odd tile on the exact cursor coordinate.
 static double Halo(double distance,double radius,double sigma){double z=(distance-radius)/sigma;if(z>5)return 0;if(z < -5)return 1;return 1/(1+Math.Exp(1.702*z));}
 static byte[] LaserPixels(int n,double scale){byte[] pix=new byte[n*n*4];double c=(n-1)/2.0;const int samples=6;for(int y=0;y<n;y++)for(int x=0;x<n;x++){double b=0,g=0,r=0,a=0;for(int sy=0;sy<samples;sy++)for(int sx=0;sx<samples;sx++){double dx=(x-c+(sx+.5)/samples-.5)/scale,dy=(y-c+(sy+.5)/samples-.5)/scale;double d=Math.Sqrt(dx*dx+dy*dy);double outer=.21960784*Halo(d,3.0,1.5),inner=.239215686*Halo(d,3.5,.5),core=d<=2.5?1:0;double f=(1-core),o=outer*(1-inner)*f,i=inner*f;r+=255*(core+i+o);g+=48*core+40*i+36*o;b+=56*core+56*i+54*o;a+=255*(core+i+o);}int off=(y*n+x)*4;double count=samples*samples;pix[off]=(byte)Math.Round(b/count);pix[off+1]=(byte)Math.Round(g/count);pix[off+2]=(byte)Math.Round(r/count);pix[off+3]=(byte)Math.Round(a/count);}return pix;}
 public static void LaserSelfTest(string root){foreach(double scale in new[]{1.0,1.5,2.0}){int n=2*(int)Math.Ceiling(9*scale)+1;var data=LaserPixels(n,scale);int center=(n*n/2)*4;if(data[center]!=56||data[center+1]!=48||data[center+2]!=255||data[center+3]!=255)throw new Exception("Laser center color");for(int i=0;i<n*n;i++)for(int k=0;k<4;k++)if(data[i*4+k]!=data[(n*n-1-i)*4+k])throw new Exception("Laser symmetry");using(var bitmap=new Bitmap(n,n,PixelFormat.Format32bppPArgb)){var d=bitmap.LockBits(new Rectangle(0,0,n,n),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);Marshal.Copy(data,0,d.Scan0,data.Length);bitmap.UnlockBits(d);bitmap.Save(Path.Combine(root,"laser-b-"+scale.ToString("0.0",CultureInfo.InvariantCulture)+"x.png"),ImageFormat.Png);}}File.WriteAllText(Path.Combine(root,"laser-b-selftest.txt"),"PASS: 100%, 150%, 200% scaling; exact RGBA core, symmetric centered hotspots; no live desktop change.\n");}
 byte[] laserPixels,laserFaded,catAlphaSnap;double laserScale,dotAlpha,lastDotVisMs;int laserSize,laserX=int.MinValue,laserY=int.MinValue,catSnapX,catSnapY,catSnapW,catSnapH,lastDotAlphaByte=-1,lastDotDrawX=int.MinValue,lastDotDrawY=int.MinValue;bool catSnapValid,dotCovered,lastHeld;string lastCatKind="idle";
 void DrawLaser(Win.POINT p){laserX=p.x;laserY=p.y;UpdateDotVisual();}
 void UpdateDotVisual(){
  try{
   if(closing){if(dot.Visible)dot.Hide();return;}
   double nowMs=watch.Elapsed.TotalMilliseconds;double dtMs=lastDotVisMs<=0?16:Math.Min(100,nowMs-lastDotVisMs);lastDotVisMs=nowMs;
   if(!laserOn||paused||fullscreenSuspended||gameSuppressed){dotAlpha=0;lastDotAlphaByte=-1;dotCovered=false;if(dot.Visible)dot.Hide();return;}
   if(laserX==int.MinValue){Win.POINT cp;if(!Win.GetCursorPos(out cp))return;laserX=cp.x;laserY=cp.y;}
   if(catOn&&catSnapValid){
    double cov=DotPolicy.Coverage(catAlphaSnap,catSnapW,catSnapH,catSnapX,catSnapY,laserX,laserY,laserScale>0?laserScale:Win.Dpi(new Win.POINT(laserX,laserY)));
    dotCovered=DotPolicy.StepCovered(dotCovered,cov);
   }else dotCovered=false;
   bool hide=DotPolicy.ShouldTargetHide(catOn,lastCatKind,active,lastHeld,dotCovered);
   dotAlpha=DotPolicy.SmoothAlpha(dotAlpha,hide?0:1,dtMs);
   int alphaByte=(int)Math.Round(dotAlpha*255);
   if(alphaByte<=2){if(dot.Visible)dot.Hide();lastDotAlphaByte=0;return;}
   var sp=new Win.POINT(laserX,laserY);double scale=Win.Dpi(sp);int n=2*(int)Math.Ceiling(9*scale)+1;
   bool changed=laserSize!=n||Math.Abs(laserScale-scale)>.001;
   if(changed){laserSize=n;laserScale=scale;laserPixels=LaserPixels(n,scale);}
   if(laserFaded==null||laserFaded.Length!=laserPixels.Length)laserFaded=new byte[laserPixels.Length];
   if(alphaByte>=255)Buffer.BlockCopy(laserPixels,0,laserFaded,0,laserPixels.Length);
   else{double a=alphaByte/255.0;for(int i=0;i<laserPixels.Length;i+=4){laserFaded[i]=(byte)(laserPixels[i]*a);laserFaded[i+1]=(byte)(laserPixels[i+1]*a);laserFaded[i+2]=(byte)(laserPixels[i+2]*a);laserFaded[i+3]=(byte)(laserPixels[i+3]*a);}}
   int drawX=laserX-n/2,drawY=laserY-n/2;
   if(dot.Visible&&lastDotAlphaByte==alphaByte&&lastDotDrawX==drawX&&lastDotDrawY==drawY)return;
   if(!dot.Visible)dot.Show();
   if(dot.PaintPixels(drawX,drawY,n,n,laserFaded)){lastDotAlphaByte=alphaByte;lastDotDrawX=drawX;lastDotDrawY=drawY;if(!laserSnapshot){laserSnapshot=true;SavePixels("native-laser.png",laserPixels,n,n);}}
  }catch{}
 }
 void ReceivePixels(int x,int y,int w,int h,double render,byte[] data){
  if(closing)return;busy=false;if(paused||!catOn||fullscreenSuspended||gameSuppressed)return;
  double t=watch.Elapsed.TotalMilliseconds;
  if(!cat.Visible&&!gameSuppressed&&surface!="Game"){cat.Show();if(!fullscreenSuspended&&!gameSuppressed&&(MenuActive||Win.CanPromoteSurface(surface))){dot.Promote();cat.Promote();lastRaise=watch.Elapsed.TotalMilliseconds;}}
  if(guide.Guided)ClampGuidedTile(ref x,ref y,w,h,data,guide.ActiveBox,guide.Side);
  if(!cat.PaintPixels(x,y,w,h,data)){Failure("Native alpha window creation failed");return;}
  if(catAlphaSnap==null||catAlphaSnap.Length!=w*h*4)catAlphaSnap=new byte[w*h*4];
  Buffer.BlockCopy(data,0,catAlphaSnap,0,w*h*4);catSnapX=x;catSnapY=y;catSnapW=w;catSnapH=h;catSnapValid=true;UpdateDotVisual();
  double end=watch.Elapsed.TotalMilliseconds;rendererMs+=render;windowMs+=end-t;
  if(lastFrameTime>0){double gap=end-lastFrameTime;recent.Add(gap);if(recent.Count>500)recent.RemoveAt(0);if(requestMoving&&!firstMoving){moving.Add(gap);movedFrames++;if(moving.Count>500)moving.RemoveAt(0);}}
  uploadTimes.Add(end-t);Sample(end);frames++;roundTrip+=end-started*1000;lastFrameTime=end;SyncNativePointer(false);
  if(!snapshot){snapshot=true;SavePixels("native-cat.png",data,w,h);}
 }
 // Pure display clamp: while edge-guiding outside a protected high-band panel, guarantee the actual
 // opaque cat pixels never cross into the panel rectangle, even on sudden appearance or fast overshoot.
 public static void ClampGuidedTile(ref int x,ref int y,int w,int h,byte[] bgra,Rectangle panel,int side){
  if(side<1||side>4||panel.Width<32||panel.Height<32||w<1||h<1||bgra==null||bgra.Length<w*h*4)return;
  int minC=w,maxC=-1,minR=h,maxR=-1;
  for(int row=0;row<h;row++){
   int off=row*w*4;
   for(int col=0;col<w;col++)if(bgra[off+col*4+3]>=24){if(col<minC)minC=col;if(col>maxC)maxC=col;if(row<minR)minR=row;if(row>maxR)maxR=row;}
  }
  if(maxC<minC)return;
  int left=x+minC,right=x+maxC+1,top=y+minR,bottom=y+maxR+1;const int margin=6;
  if(side==1){int push=right-(panel.Left-margin);if(push>0)x-=push;}
  else if(side==2){int push=(panel.Right+margin)-left;if(push>0)x+=push;}
  else if(side==3){int push=bottom-(panel.Top-margin);if(push>0)y-=push;}
  else if(side==4){int push=(panel.Bottom+margin)-top;if(push>0)y+=push;}
 }
 void SavePixels(string name,byte[] premult,int w,int h){
  try{using(var bmp=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){var b=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);try{Marshal.Copy(premult,0,b.Scan0,premult.Length);}finally{bmp.UnlockBits(b);}
  bmp.Save(Path.Combine(root,name),ImageFormat.Png);}}catch{}
 }
 static double Quantile(double[] x,double p){return x.Length==0?0:x[Math.Min(x.Length-1,(int)Math.Ceiling(x.Length*p)-1)];} void Report(bool force){
  double now=watch.Elapsed.TotalMilliseconds;if(!force&&now-lastReportMs<2000)return;double elapsed=now-lastReportMs;Record(now);int delta=frames-(int)lastReportFrame;
  displayHz=Win.DisplayHz();
  double[] sort=recent.ToArray();Array.Sort(sort);double p95=Quantile(sort,.95),p99=Quantile(sort,.99);var mv=moving.ToArray();Array.Sort(mv);double m95=Quantile(mv,.95),m99=Quantile(mv,.99),mf=mv.Length==0?0:1000*mv.Length/mv.Sum();
  QueueWrite(Path.Combine(root,"live-metrics.txt"),String.Format(CultureInfo.InvariantCulture,"Frames {0}; windowed FPS {1:0.0}; recent P95 submission interval {2:0.00}ms; mean pipeline {3:0.00}ms; mean Canvas {4:0.00}ms; mean Win32 paint {5:0.00}ms; paused {6}; Cat {7}; Laser {8}; elapsed {9:0}ms; all P99 {10:0.00}ms; moving samples {11}; moving gap-based FPS {12:0.0}; moving P95 {13:0.00}ms P99 {14:0.00}ms\n",frames,elapsed>0?delta*1000/elapsed:0,p95,frames>0?roundTrip/frames:0,frames>0?rendererMs/frames:0,frames>0?windowMs/frames:0,paused,catOn,laserOn,now,p99,movedFrames,mf,m95,m99),false);
  if(!bench&&!visibleBench&&tray.Visible){
   if(!trayVerified){trayVerified=true;string tv;try{tv=Win.VerifyTray(tray);}catch(Exception ex){tv="Tray verification error "+ex.Message;}QueueWrite(Path.Combine(root,"tray-proof.txt"),tv,false);}
   var fg=Win.GetForegroundWindow();
   QueueWrite(Path.Combine(root,"shell-diagnostic.txt"),"ForegroundCategory="+surface+"; geometryFullscreen="+Win.FullscreenWindow(fg)+"; fullscreenSuspended="+fullscreenSuspended+"; gameSuppressed="+gameSuppressed+"; gameReason="+gameSuppressReason+"; menu="+MenuActive+"; busy="+busy+"; ready="+ready+"; catVisible="+cat.Visible+"; panelMode="+(avoid?"edge":"inside")+"; guided="+guide.Guided+"; shellPanelOpen="+shellPanels.IsOpen+"; shellPanelCat="+shellPanels.Category+"; shellPanelCard="+shellPanels.CardRect+"; guidedBox="+guide.ActiveBox+"; guidedSide="+guide.Side+"; catBand="+CatBand()+"; nativeCursorHidden="+(cursorHost!=null&&cursorHost.IsHidden)+"; showNative="+showNative+"; worker=NodeSkia; frameAgeMs="+(now-lastFrameTime).ToString("0",CultureInfo.InvariantCulture),false);
  }
  lastReportMs=now;lastReportFrame=frames;
 }
 protected override void ExitThreadCore(){
  if(closing)return;closing=true;cursorHostStarting=true;var ch=cursorHost;cursorHost=null;if(ch!=null){try{ch.StopSignal();}catch{}}timer.Stop();if(pulse!=null)pulse.Dispose();cat.Hide();dot.Hide();tray.Visible=false;Report(true);lock(fileLock){fileDone=true;}try{fileSignal.Set();}catch{}if(fileThread!=null)fileThread.Join(1200);
  try{volWatcher.Dispose();}catch{}try{meowAudio.Dispose();}catch{}try{actionAudio.Dispose();}catch{}StopWorker();
  // Aggregate timing only: no cursor positions, clicks, app names, or keyboard data.
  try{File.WriteAllText(Path.Combine(root,"last-run.txt"),"Frames: "+frames+"\nMean pipeline ms: "+(frames==0?0:roundTrip/frames).ToString("0.00",CultureInfo.InvariantCulture)+"\nDuration ms: "+watch.Elapsed.TotalMilliseconds.ToString("0",CultureInfo.InvariantCulture)+"\nWheel messages: "+wheelEvents+"\n");}catch{}
  cat.Dispose();dot.Dispose();tray.Dispose();timer.Dispose();stopEvent.Dispose();base.ExitThreadCore();
 }
}

internal static class Program {
 [STAThread] static void Main(string[] a){
  bool probe=Array.IndexOf(a,"--probe")>=0||Array.IndexOf(a,"--stop-probe")>=0;if(a.Length>0&&(a[0]=="--stop"||a[0]=="--stop-probe")){try{using(var stop=EventWaitHandle.OpenExisting("Local\\MoteDesktopCandidateV5MenuFixStop"+(probe?"Probe":"")))stop.Set();}catch{}return;}
  if(a.Length>0&&a[0]=="--laser-self-test"){Runner.LaserSelfTest(AppDomain.CurrentDomain.BaseDirectory);return;}
  if(a.Length>0&&a[0]=="--self-test"){
   byte[] x=Win.Premultiply(new byte[]{255,12,10,128,31,63,121,0,11,22,33,255});
   if(x[0]!=5||x[1]!=6||x[2]!=128||x[3]!=128||x[4]!=0||x[11]!=255)throw new Exception("Pixel alpha conversion failed");
   File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"host-selftest.txt"),"BGRA premultiplied test PASS; no native window shown.\n");return;
  }
  try{Process.GetCurrentProcess().PriorityClass=ProcessPriorityClass.Normal;}catch{}
  try{Win.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{try{Win.SetProcessDpiAwareness(2);}catch{}}
  if(a.Contains("--game-proof")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);GameGuardProof.Run(AppDomain.CurrentDomain.BaseDirectory);return;}
  if(a.Contains("--dot-proof")){DotPolicy.Proof(AppDomain.CurrentDomain.BaseDirectory);return;}
  if(a.Contains("--vol-proof")){VolPolicy.Proof(AppDomain.CurrentDomain.BaseDirectory);return;}
  if(a.Length>0&&a[0]=="--restore-cursor"){CursorCommon.ReloadTheme();return;}
  if(a.Contains("--cursor-proof")){CursorProof.Run(AppDomain.CurrentDomain.BaseDirectory);return;}
  if(a.Length>1&&a[0]=="--cursor-kill-parent"){CursorProof.KillParentMain(a[1]);return;}
  if(a.Contains("--tray-gesture-proof")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);TrayGesture.Proof(AppDomain.CurrentDomain.BaseDirectory);return;}if(a.Contains("--edge-check")){PanelGuide.Verify(AppDomain.CurrentDomain.BaseDirectory);return;}if(a.Contains("--zorder-proof")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);ZOrderProof.Run(AppDomain.CurrentDomain.BaseDirectory);return;}if(a.Contains("--menu-session-proof")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);MenuSessionProof.Run(AppDomain.CurrentDomain.BaseDirectory);return;}if(a.Contains("--menu-proof")){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);new Runner(true,false,true,false,true);return;}
  bool first;using(var m=new Mutex(true,"MoteDesktopCandidateV5MenuFix"+(probe?"Probe":""),out first)){if(!first)return;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool laserOnly=Array.IndexOf(a,"--laser-only")>=0;bool laser=laserOnly||Array.IndexOf(a,"--cat-laser")>=0;Application.Run(new Runner(!laserOnly,laser,Array.IndexOf(a,"--bench")>=0,Array.IndexOf(a,"--bench-visible")>=0,probe));}
 }
}

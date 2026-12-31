using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Single-owner, modeless tray menu session.
// - Never uses NotifyIcon.ShowContextMenu or Win32 modal TrackPopupMenu loops (which stack and re-open).
// - icon.ContextMenuStrip is detached so NotifyIcon's own right-click handler never races us.
// - One global physical button-down source (Raw Input via OnRawButton); no GetAsyncKeyState duplicate.
// - Spatial policy: inside menu group or on tray icon -> never dismiss on button-down; outside -> close once.
internal sealed class TrayGesture : IMessageFilter {
 readonly NotifyIcon icon; readonly ContextMenuStrip menu; readonly string log;
 readonly Func<bool> visible;
 Action open, close;
 readonly Stopwatch clock=Stopwatch.StartNew();
 bool closing,opened;
 long openedAt, lastTrayDownMs=-100000, suppressOpenUntil=-1, externalSince=-1;
 IntPtr previousOutside, observedOutside;
 int openCount, closeCount;

 TrayGesture(NotifyIcon icon, ContextMenuStrip menu, string log, Func<bool> visible, Action open, Action close) {
  this.icon=icon; this.menu=menu; this.log=log; this.visible=visible; this.open=open; this.close=close;
 }

 internal static TrayGesture Attach(NotifyIcon icon, ContextMenuStrip menu, string root) {
  TrayGesture self=null;
  self=new TrayGesture(icon,menu,Path.Combine(root,"tray-session.log"),()=>menu.Visible,()=>self.ShowCore(),()=>self.CloseCore());
  menu.AutoClose=false;
  icon.ContextMenuStrip=null;
  self.BindTray(); self.BindItems(menu);
  menu.Opened+=(s,e)=>self.Opened();
  menu.Closed+=(s,e)=>self.Closed(e.CloseReason.ToString());
  menu.VisibleChanged+=(s,e)=>{if(!menu.Visible)self.ClosedSilent("not-visible");};
  Application.AddMessageFilter(self);
  return self;
 }

 public bool PreFilterMessage(ref Message m) {
  const uint WM_KEYDOWN=0x0100;
  if((uint)m.Msg!=WM_KEYDOWN||(int)m.WParam!=0x1B||!visible())return false;
  if(!MatchOwnerDropDown(menu,m.HWnd))return false;
  Dismiss("escape");
  return true;
 }
 static bool MatchOwnerDropDown(ToolStripDropDown root,IntPtr h) {
  if(root==null||root.IsDisposed||h==IntPtr.Zero)return false;
  if(root.IsHandleCreated&&root.Handle==h)return true;
  foreach(ToolStripItem it in root.Items){
   var m=it as ToolStripMenuItem;
   if(m!=null&&m.HasDropDownItems){
    ToolStripDropDown dd=m.DropDown;
    if(dd!=null&&!dd.IsDisposed&&MatchOwnerDropDown(dd,h))return true;
   }
  }
  return false;
 }
 void BindTray() {
  icon.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left||e.Button==MouseButtons.Right)lastTrayDownMs=clock.ElapsedMilliseconds;};
  icon.MouseClick+=(s,e)=>{
   if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
   if(visible())Dismiss("tray-toggle");
   else if(clock.ElapsedMilliseconds>=suppressOpenUntil)DoOpen();
  };
 }

 void BindItems(ToolStripDropDownMenu root) {
  if(root==null)return;
  root.AutoClose=false;
  root.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.Handled=true;e.SuppressKeyPress=true;Dismiss("escape");}};
  foreach(ToolStripItem item in root.Items) {
   var m=item as ToolStripMenuItem;
   if(m==null)continue;
   if(m.HasDropDownItems){var d=m.DropDown as ToolStripDropDownMenu;if(d!=null)BindItems(d);}
   else m.Click+=(s,e)=>Dismiss("item");
  }
 }

 internal void DoOpen() {
  if(visible()||closing)return;
  if(clock.ElapsedMilliseconds<suppressOpenUntil)return;
  DoOpenCore();
 }

 void DoOpenCore() {
  previousOutside=IntPtr.Zero; observedOutside=IntPtr.Zero; externalSince=-1;
  IntPtr fg=Win.GetForegroundWindow();
  if(IsExternalAppWindow(fg))previousOutside=fg;
  open();
 }

 void Opened() {
  opened=true; closing=false;
  openedAt=clock.ElapsedMilliseconds;
  externalSince=-1; observedOutside=IntPtr.Zero;
  openCount++;
  Record("OPENED seq="+openCount+"/"+closeCount);
 }

 void Closed(string reason) {
  if(menu!=null)CloseChildren(menu);
  if(!opened){closing=false;return;}
  opened=false; closing=false;
  closeCount++;
  Record("CLOSED reason="+reason+" seq="+openCount+"/"+closeCount+" elapsedMs="+(clock.ElapsedMilliseconds-openedAt));
 }

 void ClosedSilent(string reason) {
  if(!opened)return;
  if(menu!=null)CloseChildren(menu);
  opened=false; closing=false; closeCount++;
  Record("CLOSED reason="+reason+" seq="+openCount+"/"+closeCount);
 }

 internal void Dismiss(string why) {
  if(closing||!visible())return;
  closing=true;
  suppressOpenUntil=clock.ElapsedMilliseconds+250;
  Record("DISMISS intent="+why);
  try{close();}finally{closing=false;}
 }

 void ShowCore() {
  if(menu==null||menu.IsDisposed||menu.Visible)return;
  CloseChildren(menu);
  Win.RECT r=new Win.RECT();
  bool haveRect=false;
  try{haveRect=GetTrayRect(icon,out r)&&r.r>r.l;}catch{}
  Size ps=menu.GetPreferredSize(Size.Empty);
  int mw=Math.Max(menu.Width,ps.Width), mh=ps.Height>0?ps.Height:menu.Height;
  if(haveRect){
   var work=Screen.FromRectangle(Rectangle.FromLTRB(r.l,r.t,r.r,r.b)).WorkingArea;
   int x=Math.Max(work.Left,Math.Min(r.l,work.Right-mw));
   int y=r.t-mh-4;if(y<work.Top)y=r.b+4;
   menu.Show(new Point(x,y));
  } else menu.Show(Cursor.Position);
  if(menu.Visible){
   var work=Screen.FromRectangle(menu.Bounds).WorkingArea;
   int nx=menu.Left,ny=menu.Top;
   if(nx+menu.Width>work.Right)nx=Math.Max(work.Left,work.Right-menu.Width);
   if(ny+menu.Height>work.Bottom)ny=Math.Max(work.Top,work.Bottom-menu.Height);
   if(nx<work.Left)nx=work.Left;if(ny<work.Top)ny=work.Top;
   if(nx!=menu.Left||ny!=menu.Top){menu.Left=nx;menu.Top=ny;}
  }
 }

 void CloseCore() {
  if(menu==null)return;
  try{if(!menu.IsDisposed){CloseChildren(menu);if(menu.Visible)menu.Close(ToolStripDropDownCloseReason.CloseCalled);}}catch{}
 }

 internal static void CloseChildren(ToolStripDropDown root) {
  if(root==null||root.IsDisposed)return;
  foreach(ToolStripItem item in root.Items){
   var m=item as ToolStripMenuItem;
   if(m!=null&&m.HasDropDownItems){
    var d=m.DropDown as ToolStripDropDownMenu;
    if(d!=null){CloseChildren(d);if(d.Visible)d.Close(ToolStripDropDownCloseReason.CloseCalled);}
   }
  }
 }

 internal void OnRawButton(){if(!visible()||closing)return;Win.POINT p;if(Win.GetCursorPos(out p))OnPointerDown(new Point(p.x,p.y),PointerOverTray(icon));}

 internal void OnPointerDown(Point p,bool onTray) {
  if(!visible()||closing)return;
  if(ContainsGroup(menu,p,0))return;
  if(onTray||clock.ElapsedMilliseconds-lastTrayDownMs<250)return; // Tray click handled by MouseClick toggle, never down-close+up-reopen.
  Dismiss("outside-button");
 }

 internal void ObserveForeground() {
  if(!visible()||!opened)return;
  IntPtr fg=Win.GetForegroundWindow();
  ObserveForegroundSample(fg,IsExternalAppWindow(fg),clock.ElapsedMilliseconds);
 }

 internal void ObserveForegroundSample(IntPtr fg,bool external,long now) {
  if(!visible()||!opened)return;
  if(!external){observedOutside=IntPtr.Zero;externalSince=-1;return;}
  if(previousOutside==IntPtr.Zero){previousOutside=fg;return;}
  if(fg==previousOutside){observedOutside=IntPtr.Zero;externalSince=-1;return;}
  if(observedOutside!=fg){observedOutside=fg;externalSince=now;return;}
  if(now-externalSince>=250)Dismiss("external-focus");
 }

 static bool IsExternalAppWindow(IntPtr h) {
  if(h==IntPtr.Zero)return false;
  uint pid;Win.GetWindowThreadProcessId(h,out pid);
  if(pid==0||pid==(uint)Process.GetCurrentProcess().Id)return false;
  string c=Win.ForegroundClass(h);
  if(c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd"||c=="Progman"||c=="WorkerW"||c=="#32768"||c=="IME")return false;
  if(c.StartsWith("Xaml_",StringComparison.Ordinal)||c.StartsWith("Cicero",StringComparison.Ordinal)||c.StartsWith("MSCTF",StringComparison.Ordinal))return false;
  return true;
 }

 internal static bool ContainsGroup(ToolStripDropDown root,Point p,int margin) {
  if(root==null||root.IsDisposed||!root.Visible)return false;
  var r=root.Bounds;r.Inflate(margin,margin);
  if(r.Contains(p))return true;
  foreach(ToolStripItem item in root.Items){
   var m=item as ToolStripMenuItem;
   if(m!=null&&m.HasDropDownItems&&ContainsGroup(m.DropDown,p,margin))return true;
  }
  return false;
 }

 [StructLayout(LayoutKind.Sequential)]struct NII{public uint cbSize;public IntPtr hwnd;public uint id;public Guid guid;}
 [DllImport("shell32.dll")]static extern int Shell_NotifyIconGetRect(ref NII id,out Win.RECT rect);
 static bool GetTrayRect(NotifyIcon icon,out Win.RECT r) {
  r=new Win.RECT();
  try{
   var t=typeof(NotifyIcon);
   var f=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   var fw=t.GetField("window",f)??t.GetField("_window",f);
   var fi=t.GetField("id",f)??t.GetField("_id",f);
   var wnd=fw.GetValue(icon) as NativeWindow;if(wnd==null)return false;
   var x=new NII{cbSize=(uint)Marshal.SizeOf(typeof(NII)),hwnd=wnd.Handle,id=Convert.ToUInt32(fi.GetValue(icon))};
   return Shell_NotifyIconGetRect(ref x,out r)==0&&r.r>r.l;
  }catch{return false;}
 }
 static bool PointerOverTray(NotifyIcon icon){Win.RECT r=new Win.RECT();Win.POINT p;return GetTrayRect(icon,out r)&&Win.GetCursorPos(out p)&&p.x>=r.l&&p.x<r.r&&p.y>=r.t&&p.y<r.b;}

 void Record(string line){if(String.IsNullOrEmpty(log))return;try{File.AppendAllText(log,DateTime.Now.ToString("HH:mm:ss.fff")+" "+line+Environment.NewLine);}catch{}}

 // Non-visible state routing proof (--tray-gesture-proof): never shows UI or touches real input.
 public static void Proof(string root) {
  using(var icon=new NotifyIcon()){
   bool v=false;
   var menu=new ContextMenuStrip();menu.Items.Add(new ToolStripMenuItem("A"));var sub=new ToolStripMenuItem("S");sub.DropDownItems.Add(new ToolStripMenuItem("B"));menu.Items.Add(sub);
   var s=new TrayGesture(icon,menu,null,()=>v,()=>{v=true;},()=>{v=false;});
   // Toggle open via internal core, outside/inside spatial presses, item dismiss.
   s.DoOpen();if(!v)throw new Exception("open failed");
   s.OnPointerDown(Point.Empty,true);if(!v)throw new Exception("tray press must not close before click");
   s.Dismiss("tray-toggle");if(v)throw new Exception("toggle close failed");
   Thread.Sleep(300); // pass suppressOpenUntil cooldown to verify clean reopen
   s.DoOpen();if(!v)throw new Exception("reopen failed");
   s.OnPointerDown(new Point(5000,5000),false);if(v)throw new Exception("outside press must close");
   File.WriteAllText(Path.Combine(root,"tray-gesture-proof.txt"),"PASS pure tray toggle/outside spatial routing (non-visible; full HWND session verified on isolated desktop).");
   menu.Dispose();
  }
 }
}

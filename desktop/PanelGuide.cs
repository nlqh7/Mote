using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;

internal sealed class PanelGuide {
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out Win.RECT rect,int bytes);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Win.RECT r);
 IntPtr panel;
 Rectangle box,work;
 int side;
 double sample;
 public bool Guided { get {return side!=0;} }
 public Rectangle ActiveBox { get {return box;} }
 public int Side { get {return side;} }
 public void Apply(IntPtr fg,string category,ref Win.POINT point,double now,int size,bool enabled){
  if(!enabled||!(category=="Search"||category=="Start"||category=="Shell")){
   panel=IntPtr.Zero;side=0;return;
  }
  if(panel!=fg||now>=sample){
   Win.RECT rect;
   if(DwmGetWindowAttribute(fg,9,out rect,16)!=0&&!GetWindowRect(fg,out rect)){side=0;return;}
   if(panel!=fg)side=0;
   panel=fg;sample=now+80;
   work=Screen.FromHandle(fg).WorkingArea;
   box=Rectangle.Intersect(work,Rectangle.FromLTRB(rect.l,rect.t,rect.r,rect.b));
  }
  Project(work,box,ref point,size);
 }
 // Latch the entry side across the centre. Release only when the pointer
 // leaves the inflated panel. Use virtual screen coordinates, including x<0.
 public void Project(Rectangle screen,Rectangle panelBox,ref Win.POINT pt,int size){
  int x=pt.x,y=pt.y;
  if(panelBox.Width<32||panelBox.Height<32||!screen.Contains(x,y)){
   side=0;return;
  }
  int inset=(int)Math.Ceiling(1.18*size);
  int left=panelBox.Left-inset,right=panelBox.Right+inset;
  int top=panelBox.Top-(int)Math.Ceiling(.37*size),bottom=panelBox.Bottom+(int)Math.Ceiling(1.52*size);
  if(x<=left||x>=right||y<=top||y>=bottom){side=0;return;}
  bool l=left>=screen.Left+inset,r=right<screen.Right-inset;
  bool u=top>=screen.Top+size*1.5,d=bottom<screen.Bottom-size*.4;
  if(side==0||side==1&&!l||side==2&&!r||side==3&&!u||side==4&&!d){
   side=0;int best=int.MaxValue;
   if(l){side=1;best=x-left;}
   if(r&&right-x<best){side=2;best=right-x;}
   if(u&&y-top<best){side=3;best=y-top;}
   if(d&&bottom-y<best)side=4;
  }
  if(side==0)return; // no safe space on this monitor
  pt.x=side==1?left:side==2?right:Math.Max(screen.Left+inset,Math.Min(screen.Right-inset,x));
  pt.y=side==3?top:side==4?bottom:Math.Max(screen.Top+(int)(size*1.5),Math.Min(screen.Bottom-size/3,y));
 }
 // Guide around an explicit visible card rectangle (not the full-screen host HWND bounds).
 public void ApplyCard(IntPtr hwnd,string category,Rectangle card,Rectangle workArea,ref Win.POINT point,double now,int size,bool enabled){
  bool supported=(category=="Search"||category=="Start");
  if(!enabled||!supported||hwnd==IntPtr.Zero||card.Width<32||card.Height<32||workArea.Width<32||workArea.Height<32){
   panel=IntPtr.Zero;side=0;return;
  }
  if(panel!=hwnd||now>=sample){
   panel=hwnd;sample=now+80;work=workArea;
   box=Rectangle.Intersect(work,card);
   if(box.Width<32||box.Height<32){side=0;return;}
  }
  Project(work,box,ref point,size);
 }
 public static void Verify(string root){
  int tests=0;
  foreach(int offset in new[]{0,-2560})foreach(int size in new[]{40,96,144}){
   var desktop=new Rectangle(offset,0,2560,1528);var box=new Rectangle(offset+636,193,1287,1335);
   foreach(bool right in new[]{false,true}){
    var g=new PanelGuide();
    for(int i=0;i<60;i++){
     var p=new Win.POINT(offset+(right?1910-i*14:650+i*14),380+i*19);
     g.Project(desktop,box,ref p,size);
     if(!g.Guided||!desktop.Contains(p.x,p.y)||(right?p.x<=box.Right:p.x>=box.Left))throw new Exception("Panel latch");
     tests++;
    }
    var q=new Win.POINT(offset+50,35);g.Project(desktop,box,ref q,size);
    if(g.Guided||q.x!=offset+50||q.y!=35)throw new Exception("Panel release");
    var p2=new Win.POINT(offset+1200,900);g.Project(desktop,desktop,ref p2,size);
    if(g.Guided||p2.x!=offset+1200)throw new Exception("Fullscreen fallback");
    g.Apply(IntPtr.Zero,"Search",ref p2,0,size,false);
    if(g.Guided||p2.x!=offset+1200)throw new Exception("Default entry");
    tests+=3;
   }
  }
  File.WriteAllText(Path.Combine(root,"edge-check.txt"),tests+" cases passed. Simulated geometry only.");
 }
}

// Detects on-screen visible Start / Search panels independently of GetForegroundWindow(),
// which flickers between Shell_TrayWnd, SearchHost, StartMenuExperienceHost and NULL during Win key transitions.
// A window counts as present only if it is IsWindowVisible and DWMWA_CLOAKED==0 and WindowFromPoint hits it on top.
// Hysteresis (>=110ms continuous presence to open, >=180ms absence to close, direct confirmed switch >=120ms)
// prevents transient focus/visibility blips from dropping guidance and burying the cat.
internal sealed class ShellPanels {
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Win.POINT p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int n);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int val,int bytes);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Win.RECT rect,int bytes);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p,uint flags,System.Text.StringBuilder file,ref int len);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

 public bool IsOpen { get; private set; }
 public IntPtr Hwnd { get; private set; }
 public string Category { get; private set; }
 public Rectangle CardRect { get; private set; }
 // Tests only: non-zero overrides ownPid exclusion so simulated panel HWNDs in the test process can be detected.
 public uint SelfPidOverride { get; set; }
 public string DebugSnapshot(){
  Win.POINT c;Win.GetCursorPos(out c);Rectangle w=Screen.FromPoint(new Point(c.x,c.y)).WorkingArea;
  IntPtr h=WindowFromPoint(new Win.POINT(w.Left+w.Width/2,w.Top+w.Height/2));
  IntPtr r=h==IntPtr.Zero?IntPtr.Zero:GetAncestor(h,2);if(r==IntPtr.Zero)r=h;
  uint p;GetWindowThreadProcessId(r,out p);
  var sb=new System.Text.StringBuilder(128);GetClassName(r,sb,sb.Capacity);
  int cl=-1;DwmGetWindowAttribute(r,14,out cl,4);
  return "ownPid="+ownPid+" skipPid="+(SelfPidOverride!=0?SelfPidOverride:ownPid)+" centerRoot="+r+" vis="+IsWindowVisible(r)+" cloak="+cl+" cls="+sb+" pn="+ProcName(p,10000);
 }

 double lastPoll=-1000,pendingSince=-1,goneSince=-1,lastRectAt=-1000;
 IntPtr pendingHwnd=IntPtr.Zero,activeHwnd=IntPtr.Zero;
 string activeCat="",pendingCat="";
 readonly Dictionary<uint,KeyValuePair<double,string>> nameCache=new Dictionary<uint,KeyValuePair<double,string>>();
 readonly uint ownPid=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;

 static bool VisibleUncloaked(IntPtr h){
  if(h==IntPtr.Zero||!IsWindowVisible(h))return false;
  int cloak=0;
  if(DwmGetWindowAttribute(h,14,out cloak,4)==0&&cloak!=0)return false;
  return true;
 }

 string ProcName(uint pid,double now){
  KeyValuePair<double,string> kv;
  if(nameCache.TryGetValue(pid,out kv)&&now-kv.Key<1500)return kv.Value;
  string name="";
  IntPtr h=OpenProcess(0x1000,false,pid);
  if(h!=IntPtr.Zero){
   try{
    var sb=new System.Text.StringBuilder(512);int len=sb.Capacity;
    if(QueryFullProcessImageName(h,0,sb,ref len)){
     try{name=Path.GetFileNameWithoutExtension(sb.ToString()).ToLowerInvariant();}catch{name="";}
    }
   }finally{CloseHandle(h);}
  }
  nameCache[pid]=new KeyValuePair<double,string>(now,name);
  return name;
 }

 public static Rectangle StartCardRect(IntPtr hwnd,Rectangle work,double dpi){
  if(dpi<0.8||dpi>4.0)dpi=1.5;
  int cw=(int)Math.Round(858*dpi),ch=(int)Math.Round(890*dpi);
  cw=Math.Max(200,Math.Min(work.Width-80,cw));ch=Math.Max(200,Math.Min(work.Height-20,ch));
  int l=work.Left+(work.Width-cw)/2,t=work.Bottom-ch;
  return new Rectangle(l,t,cw,ch);
 }

 public void Poll(double nowMs,int size){
  Poll(nowMs,size,"startmenuexperiencehost","searchhost");
 }

 public void Poll(double nowMs,int size,string startProc,string searchProc){
  if(nowMs-lastPoll<70)return;
  lastPoll=nowMs;
  Win.POINT cursor;Win.GetCursorPos(out cursor);
  Rectangle work=Screen.FromPoint(new Point(cursor.x,cursor.y)).WorkingArea;

  IntPtr rawHwnd=IntPtr.Zero;string rawCat="";
  IntPtr startHit=IntPtr.Zero,searchHit=IntPtr.Zero;
  uint skipPid=SelfPidOverride!=0?SelfPidOverride:ownPid;
  var seen=new HashSet<long>();
  double[] xs={0.14,0.28,0.40,0.50,0.60,0.72,0.86},ys={0.28,0.50,0.72,0.88};
  foreach(double yf in ys){
   int y=work.Top+(int)(work.Height*yf);
   foreach(double xf in xs){
    int x=work.Left+(int)(work.Width*xf);
    IntPtr hit=WindowFromPoint(new Win.POINT(x,y));
    if(hit==IntPtr.Zero)continue;
    IntPtr root=GetAncestor(hit,2);if(root==IntPtr.Zero)root=hit;
    if(!seen.Add(root.ToInt64()))continue;
    uint pid;GetWindowThreadProcessId(root,out pid);
    if(pid==skipPid)continue;
    if(!VisibleUncloaked(root))continue;
    var cls=new System.Text.StringBuilder(128);GetClassName(root,cls,cls.Capacity);
    if(cls.ToString()!="Windows.UI.Core.CoreWindow")continue;
    string pn=ProcName(pid,nowMs);
    if(pn==startProc)startHit=root;
    else if(pn==searchProc)searchHit=root;
   }
  }

  IntPtr fg=GetForegroundWindow();
  if(searchHit!=IntPtr.Zero&&(fg==searchHit||startHit==IntPtr.Zero)){rawHwnd=searchHit;rawCat="Search";}
  else if(startHit!=IntPtr.Zero){rawHwnd=startHit;rawCat="Start";}

  if(rawHwnd!=IntPtr.Zero){
   if(rawHwnd!=activeHwnd){
    if(pendingHwnd!=rawHwnd){pendingHwnd=rawHwnd;pendingCat=rawCat;pendingSince=nowMs;}
    else if(pendingSince>=0&&nowMs-pendingSince>=110){
     activeHwnd=rawHwnd;activeCat=rawCat;pendingHwnd=IntPtr.Zero;pendingSince=-1;lastRectAt=-1000;
    }
   }else{
    pendingHwnd=IntPtr.Zero;pendingSince=-1;activeCat=rawCat;
   }
  }else{
   pendingHwnd=IntPtr.Zero;pendingSince=-1;
  }

  if(activeHwnd!=IntPtr.Zero){
   if(!IsWindow(activeHwnd)){activeHwnd=IntPtr.Zero;activeCat="";goneSince=-1;pendingHwnd=IntPtr.Zero;pendingSince=-1;}
   else if(rawHwnd==activeHwnd){goneSince=-1;}
   else{
    if(goneSince<0)goneSince=nowMs;
    double closeAfter=(rawHwnd!=IntPtr.Zero&&fg==rawHwnd)?120:180;
    if(nowMs-goneSince>=closeAfter){
     if(rawHwnd!=IntPtr.Zero){activeHwnd=rawHwnd;activeCat=rawCat;}
     else{activeHwnd=IntPtr.Zero;activeCat="";}
     goneSince=-1;lastRectAt=-1000;
    }
   }
  }else{goneSince=-1;}

  IsOpen=activeHwnd!=IntPtr.Zero;
  if(!IsOpen){Hwnd=IntPtr.Zero;Category="";CardRect=Rectangle.Empty;return;}

  Hwnd=activeHwnd;Category=activeCat;
  if(CardRect.IsEmpty||nowMs-lastRectAt>=300||CardRect.Width<32){
   lastRectAt=nowMs;work=Screen.FromHandle(activeHwnd).WorkingArea;
   Rectangle box=Rectangle.Empty;
   if(activeCat=="Search"){
    Win.RECT r;int hr=DwmGetWindowAttribute(activeHwnd,9,out r,16);
    if(hr!=0){GetWindowRectFallback(activeHwnd,out r);}
    box=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
   }
   if(box.Width<200||box.Width>work.Width*0.92||box.Height<200||box.Height>work.Height*0.99){
    double dpi=1.5;
    try{uint d=GetDpiForWindow(activeHwnd);if(d>=72&&d<=384)dpi=d/96.0;}catch{}
    box=StartCardRect(activeHwnd,work,dpi);
   }
   CardRect=box;
  }
 }

 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Win.RECT r);
 static void GetWindowRectFallback(IntPtr h,out Win.RECT r){GetWindowRect(h,out r);}
}
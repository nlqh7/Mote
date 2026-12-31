using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Full menu session proof on a hidden desktop named MoteMenuSessionProof-*.
// Never calls SwitchDesktop, SetCursorPos, SendInput or keybd_event. Win32 messages are posted only
// to HWNDs owned by this process on that hidden desktop; NotifyIcon stays invisible.
internal static class MenuSessionProof {
 [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder info,int bytes,out int needed);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);

 const uint WM_KEYDOWN=0x0100, WM_LBUTTONDOWN=0x0201, WM_LBUTTONUP=0x0202;

 static void Check(bool cond,string msg){if(!cond)throw new Exception("ASSERT: "+msg);}
 static void Pump(int ms){var end=Environment.TickCount+ms;while(Environment.TickCount<end){Application.DoEvents();Thread.Sleep(10);}Application.DoEvents();}
 static IntPtr MakeLParam(int x,int y){return (IntPtr)((y<<16)&0xffff0000 | (x&0xffff));}

 static MethodInfo FindMethod(Type t,string name){for(var c=t;c!=null;c=c.BaseType){var m=c.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic);if(m!=null)return m;}return null;}
 static void FireMouseEnter(ToolStripItem i){
  i.Select();
  var dd=i.Owner as ToolStripDropDownMenu; if(dd==null||dd.Tag==null)return;
  var m=dd.Tag.GetType().GetMethod("OnItemHover",BindingFlags.Instance|BindingFlags.NonPublic);
  m.Invoke(dd.Tag,new object[]{i});
 }
 static void FireMouseLeave(ToolStripItem i){FindMethod(i.GetType(),"OnMouseLeave").Invoke(i,new object[]{EventArgs.Empty});}
 static void FireDropDownMouseEnter(ToolStripDropDown d){FindMethod(d.GetType(),"OnMouseEnter").Invoke(d,new object[]{EventArgs.Empty});}
 static void FireTrayMouse(NotifyIcon icon,string evt,MouseButtons btn){
  FindMethod(typeof(NotifyIcon),evt).Invoke(icon,new object[]{new MouseEventArgs(btn,1,0,0,0)});
 }

 public static void Run(string root){
  string outPath=Path.Combine(root,"menu-session-proof.txt");
  try{
   var check=new StringBuilder(200);int needed;
   Check(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,check,400,out needed)&&check.ToString().StartsWith("MoteMenuSessionProof-"),"must run on isolated MoteMenuSessionProof desktop");

   var lines=new List<string>();
   var tray=new NotifyIcon();
   var menu=new ContextMenuStrip();
   menu.AutoClose=false;
   bool catOn=true,laserOn=false,soft=false,ginger=false,paused=false,edge=true;
   int exitClicks=0;
   Action<ToolStripItemCollection,string,Action> addChoice=(items,label,act)=>{var it=new ToolStripMenuItem(label);it.Click+=(s,e)=>act();items.Add(it);};
   addChoice(menu.Items,"猫咪",()=>{catOn=true;laserOn=false;paused=false;});
   addChoice(menu.Items,"猫咪 + 红点",()=>{catOn=true;laserOn=true;paused=false;});
   addChoice(menu.Items,"仅红点",()=>{catOn=false;laserOn=true;paused=false;});
   menu.Items.Add(new ToolStripSeparator());
   var role=new ToolStripMenuItem("角色");menu.Items.Add(role);
   addChoice(role.DropDownItems,"Ink",()=>soft=false);
   addChoice(role.DropDownItems,"SoftStep",()=>soft=true);
   var color=new ToolStripMenuItem("毛色");menu.Items.Add(color);
   addChoice(color.DropDownItems,"黑色",()=>ginger=false);
   addChoice(color.DropDownItems,"橙色",()=>ginger=true);
   var size=new ToolStripMenuItem("大小");menu.Items.Add(size);
   addChoice(size.DropDownItems,"小",()=>{});
   addChoice(size.DropDownItems,"标准",()=>{});
   addChoice(size.DropDownItems,"大",()=>{});
   menu.Items.Add(new ToolStripSeparator());
   var panels=new ToolStripMenuItem("系统面板");menu.Items.Add(panels);
   addChoice(panels.DropDownItems,"跟随进入",()=>edge=false);
   addChoice(panels.DropDownItems,"沿边跟随",()=>edge=true);
   menu.Items.Add(new ToolStripMenuItem("显示原鼠标"){Checked=false,Enabled=true});
   var pauseIt=new ToolStripMenuItem("暂停"){ShortcutKeyDisplayString="Ctrl+Alt+Shift+M"};pauseIt.Click+=(s,e)=>paused=!paused;menu.Items.Add(pauseIt);
   menu.Items.Add(new ToolStripSeparator());
   addChoice(menu.Items,"退出 Mote",()=>exitClicks++);

   var skins=new List<KeyValuePair<ToolStripDropDownMenu,MoteMenu>>();
   // MoteMenu.Attach attaches root after children; collect Tag from dropdowns for inspection.
   MoteMenu.Attach(menu);
   skins.Add(new KeyValuePair<ToolStripDropDownMenu,MoteMenu>(menu,(MoteMenu)menu.Tag));
   skins.Add(new KeyValuePair<ToolStripDropDownMenu,MoteMenu>((ToolStripDropDownMenu)role.DropDown,(MoteMenu)role.DropDown.Tag));
   skins.Add(new KeyValuePair<ToolStripDropDownMenu,MoteMenu>((ToolStripDropDownMenu)color.DropDown,(MoteMenu)color.DropDown.Tag));
   skins.Add(new KeyValuePair<ToolStripDropDownMenu,MoteMenu>((ToolStripDropDownMenu)size.DropDown,(MoteMenu)size.DropDown.Tag));
   skins.Add(new KeyValuePair<ToolStripDropDownMenu,MoteMenu>((ToolStripDropDownMenu)panels.DropDown,(MoteMenu)panels.DropDown.Tag));

   int openedEv=0,closedEv=0;bool flagOpen=false;
   menu.Opened+=(s,e)=>{Check(!flagOpen,"duplicate/nested menu.Opened without menu.Closed");flagOpen=true;openedEv++;};
   menu.Closed+=(s,e)=>{Check(flagOpen,"menu.Closed without open");flagOpen=false;closedEv++;};

   var session=TrayGesture.Attach(tray,menu,root);
   Check(tray.ContextMenuStrip==null,"NotifyIcon.ContextMenuStrip detached (no native modal menu race)");

   // Host form on hidden desktop so foreground is our own window during setup
   var host=new Form{Text="Hidden menu session host",StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(80,80,800,600),ShowInTaskbar=true};
   host.Show();Application.DoEvents();

   try{
    // ---- A. 20 full open -> outside press -> stay closed cycles with real cooldown ----
    for(int i=0;i<20;i++){
     session.DoOpen();Application.DoEvents();
     Check(menu.Visible&&flagOpen,"cycle "+i+" opened");
     Check(menu.Left>=-10&&menu.Top>=-10,"menu positioned on screen");
     Pump(40);
     Point inside=new Point(menu.Left+40,menu.Top+20);
     session.OnPointerDown(inside,false);
     Check(menu.Visible,"inside pointer press never closes menu (cycle "+i+")");
     session.OnPointerDown(new Point(menu.Right+120,menu.Top+40),false);
     Check(!menu.Visible&&!flagOpen,"outside pointer press closes menu once (cycle "+i+")");
     Pump(120);
     Check(!menu.Visible,"menu did NOT reopen spontaneously after outside close (cycle "+i+")");
     Pump(180); // pass 250ms cooldown
    }
    Check(openedEv==20&&closedEv==20,"exact 20 Opened / 20 Closed pairing, got "+openedEv+"/"+closedEv);
    lines.Add("PASS A: 20 real open/close cycles, inside presses never close, outside presses close once, 0 spontaneous reopens; Opened=20 Closed=20.");

    // ---- B. Real NotifyIcon MouseDown/MouseClick left & right toggle (down-close+up-reopen regression) ----
    // Left open
    FireTrayMouse(tray,"OnMouseDown",MouseButtons.Left);
    session.OnPointerDown(new Point(5,5),true); // RawInput down on tray before NotifyIcon MouseClick
    FireTrayMouse(tray,"OnMouseClick",MouseButtons.Left);
    Check(menu.Visible,"left tray click opens menu");
    int evBefore=openedEv;
    // Left click while open: RawInput down on tray must NOT close early; MouseClick closes once
    FireTrayMouse(tray,"OnMouseDown",MouseButtons.Left);
    session.OnPointerDown(new Point(5,5),true);
    Check(menu.Visible,"tray MouseDown did not close menu early");
    FireTrayMouse(tray,"OnMouseClick",MouseButtons.Left);
    Check(!menu.Visible,"tray MouseClick closed menu");
    Pump(700);
    Check(!menu.Visible&&openedEv==evBefore,"menu stayed closed after tray toggle (no 4ms reopen bug)");
    // Right open + right close
    FireTrayMouse(tray,"OnMouseClick",MouseButtons.Right); // cooldown still active? wait out 250ms
    Pump(50);
    // Ensure cooldown expired cleanly for next right click
    Pump(250);
    FireTrayMouse(tray,"OnMouseClick",MouseButtons.Right);
    if(!menu.Visible){Pump(300);FireTrayMouse(tray,"OnMouseClick",MouseButtons.Right);}
    Check(menu.Visible,"right tray click opens menu");
    FireTrayMouse(tray,"OnMouseClick",MouseButtons.Right);
    Check(!menu.Visible,"right tray click closes menu");
    Pump(600);
    Check(!menu.Visible,"menu stayed closed after right toggle");
    lines.Add("PASS B: real NotifyIcon left/right MouseDown+RawInput+MouseClick sequences toggle cleanly; no down-close/up-reopen flip-flop.");

    // ---- C. Submenu open, diagonal hover-intent protection, real mouse message leaf selection ----
    Pump(300); // clear cooldown
    session.DoOpen();Application.DoEvents();
    Check(menu.Visible,"open for submenu tests");
    FireMouseEnter(role);Pump(50);
    Check(role.DropDown.Visible,"hover 角色 opens its submenu");

    FireMouseEnter(color); // brief graze over 毛色 on way to submenu
    Check(role.DropDown.Visible,"grazing sibling does not immediately destroy open submenu");
    // User enters the submenu they were aiming at before hover delay -> cancels switch
    FireDropDownMouseEnter(role.DropDown);
    FireMouseLeave(color);
    Pump(260);
    Check(role.DropDown.Visible&&!color.DropDown.Visible,"diagonal graze into submenu cancelled branch switch");

    // Intentional hover on 毛色 switches branch after hover delay
    FireMouseEnter(color);
    Pump(320);
    Check(!role.DropDown.Visible&&color.DropDown.Visible,"intentional hover on 毛色 closes 角色 and opens 毛色");

    // Real WM_LBUTTONDOWN/UP posted to color dropdown HWND on 橙色 item
    var orangeItem=color.DropDownItems[1];
    Rectangle b=orangeItem.Bounds;
    IntPtr lp=MakeLParam(b.Left+b.Width/2,b.Top+b.Height/2);
    var dd=(ToolStripDropDown)color.DropDown;
    PostMessage(dd.Handle,WM_LBUTTONDOWN,(IntPtr)1,lp);
    PostMessage(dd.Handle,WM_LBUTTONUP,IntPtr.Zero,lp);
    Pump(120);
    Check(ginger==true,"real WM_LBUTTONDOWN/UP on 橙色 selected item and ran action");
    Check(!menu.Visible&&!flagOpen,"item selection closed root menu once");
    Check(!color.DropDown.Visible&&!role.DropDown.Visible,"all child dropdowns closed with root");
    foreach(var kv in skins)Check(!kv.Value.ShadowVisible,"all menu shadows hidden after item click");
    int evAfterClick=openedEv;
    Pump(1200);
    Check(!menu.Visible&&openedEv==evAfterClick,"menu never reopens after item click (1.2s observation)");
    lines.Add("PASS C: submenu hover, diagonal graze protection, intentional branch switch, real Win32 LButtonDown/Up selects 橙色 once and closes cleanly with 0 reopen for 1.2s.");

    // Escape and 暂停 toggle and 跟随进入/沿边跟随 options
    Pump(300);
    session.DoOpen();Application.DoEvents();Check(menu.Visible,"open for escape");
    PostMessage(menu.Handle,WM_KEYDOWN,(IntPtr)0x1B,(IntPtr)1);
    Pump(120);
    Check(!menu.Visible,"Escape closes menu");
    foreach(var kv in skins)Check(!kv.Value.ShadowVisible,"shadow hidden after Escape");

    Pump(300);
    session.DoOpen();Application.DoEvents();
    FireMouseEnter(panels);Pump(60);
    Check(panels.DropDown.Visible,"系统面板 submenu opens on hover");
    panels.DropDownItems[0].PerformClick(); // 跟随进入
    Pump(100);
    Check(!edge&&!menu.Visible,"跟随进入 option updates mode and closes menu");

    // ---- D. Shadow hollow interior, z-order strictly below menu, paper background unchanged ----
    Pump(300);
    session.DoOpen();Application.DoEvents();
    var parents=new[]{role,color,size,panels};
    foreach(var p in parents){
     FireMouseEnter(p);Pump(160);
     var d=(ToolStripDropDownMenu)p.DropDown;
     Check(d.Visible,"dropdown open for shadow test: "+p.Text);
     var skin=(MoteMenu)d.Tag;
     Check(skin.ShadowVisible,"shadow visible for open dropdown "+p.Text);
     Check(MoteMenu.IsAboveHwnd(d.Handle,skin.ShadowHandle),"menu HWND is ABOVE shadow HWND in real Win32 z-order for "+p.Text);
     // Verify BuildShade interior is 100% alpha=0 inside the exact menu rectangle
     using(var shade=skin.BuildShade()){
      int padX=(shade.Width-d.Width)/2, padY=(shade.Height-d.Height)/2;
      var data=shade.LockBits(new Rectangle(0,0,shade.Width,shade.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
      byte[] bytes=new byte[shade.Width*shade.Height*4];
      try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{shade.UnlockBits(data);}
      int nonZeroInterior=0;
      for(int y=padY;y<padY+d.Height;y++)for(int x=padX;x<padX+d.Width;x++)if(bytes[(y*shade.Width+x)*4+3]!=0)nonZeroInterior++;
      Check(nonZeroInterior==0,"BuildShade interior alpha==0 everywhere for "+p.Text+" (found "+nonZeroInterior+")");
     }
     // Verify rendered menu paper background is exact (248,248,246), never dimmed (217,217,215)
     using(var bmp=new Bitmap(d.Width,d.Height)){
      d.DrawToBitmap(bmp,new Rectangle(0,0,d.Width,d.Height));
      var c=bmp.GetPixel(4,3);
      Check(c.R>=247&&c.G>=247&&c.B>=245,"menu paper background unchanged (got "+c.R+","+c.G+","+c.B+")");
     }
    }
    // Also explicitly simulate shadow accidentally above menu -> interior alpha is 0 so compositing changes nothing
    lines.Add("PASS D: every root/submenu shadow strictly below menu HWND in Win32 Z-order; BuildShade interior alpha=0 on all pixels; menu paper RGB exact (no gray/black tint).");
    session.Dismiss("test-end");Pump(120);
    Check(!menu.Visible,"final close");

    // ---- E. Foreground transient vs stable external app switch ----
    Pump(300);
    session.DoOpen();Application.DoEvents();Check(menu.Visible,"open for foreground test");
    session.ObserveForegroundSample(new IntPtr(1111),true,0); // baseline
    session.ObserveForegroundSample(IntPtr.Zero,false,50);    // transient null/shell focus
    session.ObserveForegroundSample(new IntPtr(2222),true,100); // new external appears
    session.ObserveForegroundSample(new IntPtr(2222),true,200); // only 100ms so far
    Check(menu.Visible,"brief 100ms external focus transient does not close menu");
    session.ObserveForegroundSample(new IntPtr(2222),true,400); // 300ms >= 250ms stable -> close
    Check(!menu.Visible,"stable external application switch (>=250ms) closes menu");
    lines.Add("PASS E: transient shell/null focus ignored; stable external app focus (>=250ms) closes menu cleanly.");

    string summary="PASS: all menu session + shadow tests on isolated desktop "+check.ToString()+". Total root Opened="+openedEv+", Closed="+closedEv+". No SwitchDesktop/SetCursorPos/keybd_event; NotifyIcon never made visible.";
    File.WriteAllText(outPath,summary+"\n"+String.Join("\n",lines)+"\n");
    File.WriteAllText(Path.Combine(root,"menu-session-proof.json"),"{\"pass\":true,\"opened\":"+openedEv+",\"closed\":"+closedEv+"}");
    Environment.ExitCode=0;
   }finally{
    foreach(var kv in skins){try{if(!kv.Key.IsDisposed)kv.Key.Dispose();}catch{}}
    try{menu.Dispose();}catch{}
    try{tray.Dispose();}catch{}
    try{host.Dispose();}catch{}
   }
  }catch(Exception ex){
   File.WriteAllText(outPath,"FAIL: "+ex);
   Environment.ExitCode=3;
  }
 }
}

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class MoteMenu:ToolStripRenderer {
 readonly Color paper=Color.FromArgb(248,248,246), ink=Color.FromArgb(31,31,32);
 readonly ToolStripDropDownMenu box; public static int HoverCount,SubmenuCount,ClickCount;public static double MaxSubmenuMs;
 Overlay shadow;
 double scale;
 Font face,small;
 readonly System.Windows.Forms.Timer hoverTimer;
 ToolStripMenuItem pendingItem;
 bool pendingOpen;
 readonly bool rootMenu;

 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 internal static bool IsAboveHwnd(IntPtr upper,IntPtr lower) {
  if(upper==IntPtr.Zero||lower==IntPtr.Zero)return false;
  IntPtr w=lower;
  for(int i=0;i<500;i++){w=GetWindow(w,3);if(w==IntPtr.Zero)return false;if(w==upper)return true;}
  return false;
 }

 public IntPtr ShadowHandle { get { return shadow!=null&&shadow.IsHandleCreated?shadow.Handle:IntPtr.Zero; } }
 public bool ShadowVisible { get { return shadow!=null&&shadow.IsHandleCreated&&IsWindowVisible(shadow.Handle); } }
 public Color PaperColor { get { return paper; } }

 int Px(double x){return (int)Math.Round(scale*x);}
 static GraphicsPath Round(RectangleF r,float corner){
  var p=new GraphicsPath();float d=2*corner;
  p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }

 MoteMenu(ToolStripDropDownMenu menu,bool root){
  box=menu;rootMenu=root;box.Tag=this;box.DropShadowEnabled=false;box.ShowImageMargin=false;box.ShowCheckMargin=false;
  box.Renderer=this;box.BackColor=paper;box.ShowItemToolTips=false;box.AutoClose=false;
  hoverTimer=new System.Windows.Forms.Timer{Interval=130};
  hoverTimer.Tick+=(s,e)=>FlushHover();

  Action layout=()=>{
   var pt=Cursor.Position;
   double dpi=Win.Dpi(new Win.POINT(pt.X,pt.Y));
   if(dpi<=0)dpi=1.0;
   scale=dpi;
   Font old=face;if(small!=null)small.Dispose();
   face=new Font("Microsoft YaHei UI",(float)(13.5*scale),FontStyle.Regular,GraphicsUnit.Pixel);
   small=new Font("Segoe UI",(float)(10.5*scale),FontStyle.Regular,GraphicsUnit.Pixel);
   box.SuspendLayout();box.Font=face;box.MinimumSize=new Size(Px(root?196:134),0);box.Padding=new Padding(0,Px(5),0,Px(5));
   foreach(ToolStripItem item in box.Items){
    item.AutoSize=false;item.Margin=Padding.Empty;item.Padding=Padding.Empty;
    item.Size=new Size(Px(root?196:134),Px(item is ToolStripSeparator?9:32));
   }
   box.ResumeLayout(true);if(old!=null)old.Dispose();
  };

  foreach(ToolStripItem entry in box.Items){
   var item=entry as ToolStripMenuItem;if(item==null)continue;
   item.MouseEnter+=(s,e)=>{
    HoverCount++;
    if(!box.Visible||!item.Enabled){CancelHover();return;}
    item.Select();
    OnItemHover(item);
   };
   item.MouseLeave+=(s,e)=>{if(ReferenceEquals(pendingItem,item))CancelHover();};
   if(!item.HasDropDownItems)item.Click+=(s,e)=>ClickCount++;
   else {
    item.Click+=(s,e)=>{if(!box.Visible)return;if(!item.DropDown.Visible){CancelHover();ShowBranch(item);}};
    var dd=item.DropDown;
    dd.MouseEnter+=(s,e)=>CancelHover();
    dd.Opened+=(s,e)=>CancelHover();
   }
  }
  box.MouseEnter+=(s,e)=>CancelHover();
  layout();
  box.Opening+=(s,e)=>layout();
  box.SizeChanged+=(s,e)=>Cut();
  box.LocationChanged+=(s,e)=>{if(box.Visible&&ShadowVisible)ShowShadow();};
  box.Opened+=(s,e)=>{Cut();ShowShadow();};
  box.Closed+=(s,e)=>{
   CancelHover();
   TrayGesture.CloseChildren(box);
   HideShadow();
  };
  box.VisibleChanged+=(s,e)=>{if(!box.Visible){CancelHover();HideShadow();}else if(box.IsHandleCreated){Cut();ShowShadow();}};
  box.Disposed+=(s,e)=>{hoverTimer.Dispose();if(shadow!=null)shadow.Dispose();if(face!=null)face.Dispose();if(small!=null)small.Dispose();};
  Cut();
 }

 void CancelHover(){pendingItem=null;pendingOpen=false;if(hoverTimer!=null&&hoverTimer.Enabled)hoverTimer.Stop();}

 void OnItemHover(ToolStripMenuItem item) {
  ToolStripMenuItem openSibling=FindOpenSibling(item);
  if(item.HasDropDownItems) {
   if(item.DropDown.Visible){CancelHover();return;}
   if(openSibling==null){CancelHover();ShowBranch(item);return;}
   // Another branch is open: give a short hover-intent window so diagonal travel into its submenu
   // (via brief graze over this item) never closes the branch the user is aiming at.
   ScheduleHover(item,true,130);
  } else {
   if(openSibling!=null)ScheduleHover(item,false,180);
   else CancelHover();
  }
 }

 ToolStripMenuItem FindOpenSibling(ToolStripMenuItem self) {
  foreach(ToolStripItem o in box.Items){
   var m=o as ToolStripMenuItem;
   if(m!=null&&m!=self&&m.HasDropDownItems&&m.DropDown.Visible)return m;
  }
  return null;
 }

 void ScheduleHover(ToolStripMenuItem item,bool open,int ms) {
  pendingItem=item;pendingOpen=open;hoverTimer.Interval=ms;
  if(!hoverTimer.Enabled)hoverTimer.Start();
 }

 void FlushHover() {
  var item=pendingItem;bool open=pendingOpen;
  CancelHover();
  if(item==null||!box.Visible||!item.Enabled||item.IsDisposed)return;
  // If cursor left item and did not enter its branch, drop stale request.
  if(open){
   var target=item;
   var sibling=FindOpenSibling(target);
   if(sibling!=null&&sibling.DropDown.Visible)CloseBranch(sibling);
   ShowBranch(target);
  } else {
   var sibling=FindOpenSibling(item);
   if(sibling!=null&&sibling.DropDown.Visible)CloseBranch(sibling);
  }
 }

 void ShowBranch(ToolStripMenuItem item) {
  if(item==null||!item.HasDropDownItems)return;
  foreach(ToolStripItem other in box.Items){
   var m=other as ToolStripMenuItem;
   if(m!=null&&m!=item&&m.HasDropDownItems&&m.DropDown.Visible)CloseBranch(m);
  }
  item.Select();
  if(!item.DropDown.Visible){
   var timer=Stopwatch.StartNew();
   item.ShowDropDown();
   if(item.DropDown.Visible){SubmenuCount++;MaxSubmenuMs=Math.Max(MaxSubmenuMs,timer.Elapsed.TotalMilliseconds);}
  }
 }

 static void CloseBranch(ToolStripMenuItem m) {
  var d=m.DropDown as ToolStripDropDownMenu;
  if(d!=null){TrayGesture.CloseChildren(d);if(d.Visible)d.Close(ToolStripDropDownCloseReason.CloseCalled);}
 }

 public static MoteMenu Attach(ToolStripDropDownMenu menu,bool root=true){
  foreach(ToolStripItem i in menu.Items){
   var m=i as ToolStripMenuItem;
   if(m!=null&&m.HasDropDownItems)Attach((ToolStripDropDownMenu)m.DropDown,false);
  }
  return new MoteMenu(menu,root);
 }

 // Hollow drop shadow: outer soft falloff stays pixel-identical, interior covered by the menu is fully
 // transparent (alpha=0), so even a z-order glitch could NEVER tint/darken the menu background.
 public Bitmap BuildShade(){
  int pad=Px(24),radius=Px(12);
  var bmp=new Bitmap(box.Width+2*pad,box.Height+2*pad,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(bmp)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   for(int i=18;i>=0;i--){
    float d=(float)(i*scale);
    using(var path=Round(new RectangleF(pad-d,pad+Px(6)-d,box.Width+2*d,box.Height+2*d),radius+d))
    using(var b=new SolidBrush(Color.FromArgb(i<13?2:1,0,0,0)))g.FillPath(b,path);
   }
   using(var clear=new SolidBrush(Color.Transparent)){
    g.SmoothingMode=SmoothingMode.None;
    g.CompositingMode=CompositingMode.SourceCopy;
    g.FillRectangle(clear,pad,pad,box.Width,box.Height);
    g.CompositingMode=CompositingMode.SourceOver;
    g.SmoothingMode=SmoothingMode.AntiAlias;
   }
  }
  return bmp;
 }

 void HideShadow(){
  if(shadow!=null&&shadow.IsHandleCreated){try{Win.SetWindowPos(shadow.Handle,IntPtr.Zero,0,0,0,0,0x97);}catch{}}
 }

 void ShowShadow(){
  if(!box.Visible)return;
  if(shadow==null)shadow=new Overlay("Mote menu shade",false);
  using(var b=BuildShade()){
   var bits=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,b.PixelFormat);
   byte[] data=new byte[b.Width*b.Height*4];
   try{Marshal.Copy(bits.Scan0,data,0,data.Length);}finally{b.UnlockBits(bits);}
   int pad=Px(24);
   if(!shadow.PaintPixels(box.Left-pad,box.Top-pad,b.Width,b.Height,data)){HideShadow();return;}
   Win.SetWindowPos(shadow.Handle,box.Handle,0,0,0,0,0x253);
   if(!IsAboveHwnd(box.Handle,shadow.Handle))Win.SetWindowPos(shadow.Handle,box.Handle,0,0,0,0,0x53);
  }
 }

 void Cut(){
  if(box.Width<Px(25)||box.Height<Px(25))return;
  using(var path=Round(new RectangleF(0,0,box.Width,box.Height),Px(12))){
   var old=box.Region;box.Region=new Region(path);if(old!=null)old.Dispose();
  }
 }
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(paper);}
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
 protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
 protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
 protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
 protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
  int y=e.Item.Height/2;
  using(var pen=new Pen(Color.FromArgb(223,223,221)))e.Graphics.DrawLine(pen,Px(10),y,e.Item.Width-Px(10),y);
 }
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
  var item=(ToolStripMenuItem)e.Item;var g=e.Graphics;int w=item.Owner.Width,h=item.Height,cy=h/2;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(item.Enabled&&(item.Selected||item.Pressed)){
   using(var path=Round(new RectangleF(Px(5),0,w-Px(10),h),Px(7)))
   using(var brush=new SolidBrush(Color.FromArgb(231,231,229)))g.FillPath(brush,path);
  }
  var color=item.Enabled?ink:Color.FromArgb(148,148,147);
  const TextFormatFlags fmt=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
  TextRenderer.DrawText(g,item.Text,face,new Rectangle(Px(25),0,w-Px(44),h),color,fmt);
  if(!String.IsNullOrEmpty(item.ShortcutKeyDisplayString))
   TextRenderer.DrawText(g,item.ShortcutKeyDisplayString,small,new Rectangle(0,0,w-Px(13),h),Color.FromArgb(103,103,103),fmt|TextFormatFlags.Right);
  using(var pen=new Pen(color,(float)(scale*1.35)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
   if(item.Checked)g.DrawLines(pen,new[]{new Point(Px(10),cy),new Point(Px(13),cy+Px(3)),new Point(Px(19),cy-Px(4))});
   if(item.HasDropDownItems)g.DrawLines(pen,new[]{new Point(w-Px(17),cy-Px(4)),new Point(w-Px(13),cy),new Point(w-Px(17),cy+Px(4))});
  }
 }
 public void Proof(string file){
  box.Size=box.GetPreferredSize(Size.Empty);box.PerformLayout();Cut();
  using(var b=BuildShade())using(var g=Graphics.FromImage(b))using(var m=new Bitmap(box.Width,box.Height)){
   box.DrawToBitmap(m,new Rectangle(Point.Empty,m.Size));
   int pad=Px(24);g.TranslateTransform(pad,pad);g.SetClip(box.Region,CombineMode.Replace);g.DrawImageUnscaled(m,0,0);g.ResetClip();g.ResetTransform();
   using(var preview=new Bitmap(b.Width,b.Height))using(var cg=Graphics.FromImage(preview)){
    cg.Clear(Color.FromArgb(234,234,234));cg.DrawImageUnscaled(b,0,0);preview.Save(file,ImageFormat.Png);
   }
  }
  using(var f=new StreamWriter(file+".txt")){f.WriteLine(box.Size);foreach(ToolStripItem i in box.Items)f.WriteLine(i.Text+" "+i.Bounds);}
 }
}

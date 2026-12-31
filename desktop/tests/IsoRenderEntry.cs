using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

// Dedicated isolated end-to-end render proof. Refuses to run on the user's interactive desktop.
// Tests production Renderer -> render.cjs (portable runtime\node.exe + local node_modules) -> pixels.node
// shared memory -> ReadTiles -> ReceivePixels -> native layered window PaintPixels -> native-cat.png.
// Note: on a non-input hidden desktop GetCursorPos returns FALSE so autonomous Tick returns early; we stop the
// internal tick pump and feed real draw requests via production Send() so the actual render pipeline runs.
internal static class IsoRenderEntry {
 static Timer keepTimer;
 static Runner runner;
 static double t0;
 static bool done;
 static bool sentAny;

 static object GetField(object o, string name) {
  var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
  return f == null ? null : f.GetValue(o);
 }
 static void SetField(object o, string name, object val) {
  var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
  if (f != null) f.SetValue(o, val);
 }

 static void WriteStateAndExit(string reason) {
  if (done) return;
  done = true;
  string bin = AppDomain.CurrentDomain.BaseDirectory;
  var sb = new StringBuilder();
  try {
   sb.Append("reason=").Append(reason).Append('\n');
   sb.AppendLine("soundMenu=4-independent-opt-in");
   sb.AppendLine("meowQueued="+((MeowAudio)GetField(runner,"meowAudio")).TriggerCount);
   sb.Append("visibleMeows=").Append(GetField(runner,"meowPainted")).Append('\n');
   sb.Append("acknowledged=").Append(((VisibleMeowGate)GetField(runner,"meowGate")).Receipts).Append('\n');
   sb.Append("ready=").Append(GetField(runner, "ready")).Append('\n');
   sb.Append("busy=").Append(GetField(runner, "busy")).Append('\n');
   sb.Append("paused=").Append(GetField(runner, "paused")).Append('\n');
   sb.Append("gameSuppressed=").Append(GetField(runner, "gameSuppressed")).Append('\n');
   sb.Append("frames=").Append(GetField(runner, "frames")).Append('\n');
   var cat = GetField(runner, "cat");
   if (cat is Control) sb.Append("catWindowVisible=").Append(((Control)cat).Visible).Append('\n');
   var ch = GetField(runner, "child") as System.Diagnostics.Process;
   if (ch != null) sb.Append("rendererPid=").Append(ch.Id).Append(" exited=").Append(ch.HasExited).Append('\n');
   string nodeUsed = "";
   try {
    var m = runner.GetType().GetMethod("ResolveNodeExe", BindingFlags.Static | BindingFlags.NonPublic);
    if (m != null) nodeUsed = (string)m.Invoke(null, null);
   } catch { }
   sb.Append("nodeExeUsed=").Append(nodeUsed).Append('\n');
   string png = Path.Combine(GetField(runner, "root") as string ?? bin, "native-cat.png");
   sb.Append("nativeCatPngPath=").Append(png).Append('\n');
   sb.Append("nativeCatPngExists=").Append(File.Exists(png)).Append('\n');
   sb.Append("nativeCatPngBytes=").Append(File.Exists(png) ? new FileInfo(png).Length : 0).Append('\n');
  } catch (Exception ex) { sb.Append("ERR ").Append(ex).Append('\n'); }
  try { File.WriteAllText(Path.Combine(bin, "iso-render-state.txt"), sb.ToString()); } catch { }
  try { keepTimer.Stop(); } catch { }
  try { runner.ExitThread(); } catch { }
  try { Application.ExitThread(); } catch { }
 }

 [STAThread]
 static void Main(string[] args) {
  string desk = CursorCommon.DesktopName();
  if (desk == null || !desk.StartsWith("MoteIsoRender-", StringComparison.Ordinal)) {
   Console.Error.WriteLine("IsoRenderEntry refused outside MoteIsoRender- desktop: " + desk);
   Environment.Exit(2);
   return;
  }
  try { Win.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { try { Win.SetProcessDpiAwareness(2); } catch { } }
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);

  string bin = AppDomain.CurrentDomain.BaseDirectory;
  string dataDir = Path.Combine(bin, "iso-data");
  if (Directory.Exists(dataDir)) { try { Directory.Delete(dataDir, true); } catch { } }
  Directory.CreateDirectory(dataDir);
  Environment.SetEnvironmentVariable("MOTE_DATA_DIR", dataDir);
  Environment.SetEnvironmentVariable("MOTE_STOP_EVENT", "Local\\MoteIsoRenderStop-" + System.Diagnostics.Process.GetCurrentProcess().Id);

  runner = new Runner(true, true, false, false, false);
  var hkTimer = GetField(runner, "timer") as Timer;
  if (hkTimer != null) hkTimer.Stop();
  var pulseObj = GetField(runner, "pulse");
  if (pulseObj != null) pulseObj.GetType().GetMethod("Dispose").Invoke(pulseObj, null);

  var tray=(ContextMenuStrip)GetField(runner,"menuStrip");
  ToolStripMenuItem sound=null;
  foreach(ToolStripItem item in tray.Items)if(item.Text=="声音")sound=item as ToolStripMenuItem;
  if(sound==null||sound.DropDownItems.Count!=4)throw new Exception("Missing sound menu");
  string[] keys={"meow","purr","pat","effects"},fields={"meowSound","purrSound","patSound","effectSound"};
  for(int i=0;i<keys.Length;i++){
   var item=(ToolStripMenuItem)sound.DropDownItems[i];
   string file=Path.Combine(dataDir,keys[i]+"-sound.setting");
   if(item.Checked||(bool)GetField(runner,fields[i]))throw new Exception("Opt-in required: "+keys[i]);
   item.PerformClick();
   if(!item.Checked||File.ReadAllText(file)!="1")throw new Exception("Failed enable: "+keys[i]);
   for(int j=0;j<keys.Length;j++)if((bool)GetField(runner,fields[j])!=(i==j))throw new Exception("Coupled settings");
   item.PerformClick();
   if(item.Checked||(bool)GetField(runner,fields[i])||File.ReadAllText(file)!="0")throw new Exception("Failed disable: "+keys[i]);
  }
  t0 = DateTime.UtcNow.Ticks / 10000.0;
  keepTimer = new Timer();
  keepTimer.Interval = 35;
  keepTimer.Tick += delegate {
   try {
    double elapsed = (DateTime.UtcNow.Ticks / 10000.0 - t0) / 1000.0;
    int frames = (int)GetField(runner, "frames");
    if (elapsed >= 13) { WriteStateAndExit("timeout"); return; }
    if (frames >= 35 && !(bool)GetField(runner, "busy")) { WriteStateAndExit("ok"); return; }

    bool ready = (bool)GetField(runner, "ready");
    bool busy = (bool)GetField(runner, "busy");
    if (ready && !busy && elapsed < 11) {
     var b = Screen.PrimaryScreen.Bounds;
     double sec = (DateTime.UtcNow.Ticks / 10000.0 - t0) / 10000.0;
     int x = (int)(b.Left + b.Width / 2 + 180 * Math.Sin(sec * 3.7));
     int y = (int)(b.Top + b.Height / 2 + 110 * Math.Cos(sec * 2.9));
     int reset = sentAny ? 0 : 1;
     sentAny = true;
     // Drive the real transport and alpha-window receipt, without writing master volume.
     if(frames==2) {
      double now=((System.Diagnostics.Stopwatch)GetField(runner,"watch")).Elapsed.TotalMilliseconds;
      ((VisibleMeowGate)GetField(runner,"meowGate")).Offer(.7f,false,now);
     }
     if(frames==25)SetField(runner,"snapshot",false);
     string line = string.Join(" ", new string[] {
      x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture),
      "0.01667", frames==1?"1":"0", frames>=1&&frames<30?"1":"0", "0", "64", "1.50", "1", "0", reset.ToString(CultureInfo.InvariantCulture), "0"
     });
     SetField(runner, "busy", true);
     try { runner.GetType().GetMethod("Send", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(runner, new object[] { line }); }
     catch { SetField(runner, "busy", false); }
    }
   } catch { }
  };
  keepTimer.Start();
  Application.Run(runner);
 }
}

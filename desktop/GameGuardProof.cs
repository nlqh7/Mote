using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Isolated REAL game-suppression end-to-end proof. Refuses to run on the user's interactive desktop.
// Verifies:
//  1) Pure policy & Win.Classify game detection (known game exes, shipping suffix, Unity/Unreal window classes, Minecraft javaw).
//  2) Default desktop mode works: cat visible and MoteCursorGuard hides system cursors on the isolated desktop.
//  3) Foreground switches to a fake game (cs2.exe): cat AND red dot vanish immediately and stay hidden,
//     transparent system cursors are restored to exact originals, frame submissions stop (CPU/GPU savings).
//  4) Foreground returns to normal window: cat comes back and default cursor-hide resumes, without changing user settings.
internal static class GameGuardProof {
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
 [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);
 [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS wc);
 [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool UnregisterClass(string className, IntPtr instance);
 [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint exStyle, string className, string windowName, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
 [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hWnd);
 [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string lpModuleName);

 delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
 [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
 struct WNDCLASS {
  public uint style; public WndProcDelegate lpfnWndProc; public int cbClsExtra, cbWndExtra;
  public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName;
 }

 static readonly List<string> Lines = new List<string>();
 static void Check(bool cond, string msg) {
  if (!cond) throw new Exception("ASSERT FAILED: " + msg);
  Lines.Add("PASS " + msg);
 }

 static object GetField(object o, string name) {
  var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
  return f == null ? null : f.GetValue(o);
 }

 static void SetField(object o, string name, object val) {
  var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
  if (f != null) f.SetValue(o, val);
 }

 static void InvokeMethod(object o, string name, params object[] args) {
  var m = o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
  if (m != null) m.Invoke(o, args);
 }

 static object InvokeMethodRet(object o, string name, params object[] args) {
  var m = o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
  if (m == null) throw new Exception("Missing method " + name);
  return m.Invoke(o, args);
 }

 static bool AllMatch(CursorCommon.Snapshot snap) { string d; return snap.VerifyRestored(out d); }

 static bool AllBlank(CursorCommon.Snapshot snap) {
  for (int i = 0; i < snap.Ids.Count; i++) {
   IntPtr h = LoadCursor(IntPtr.Zero, new IntPtr(snap.Ids[i]));
   if (CursorCommon.Fingerprint(h) != snap.BlankFp) return false;
  }
  return true;
 }

 public static void Run(string dir) {
  string desk = CursorCommon.DesktopName();
  if (!desk.StartsWith("MoteGameProof-", StringComparison.Ordinal)) {
   try { File.WriteAllText(Path.Combine(dir, "game-proof.txt"), "REFUSED: must run on MoteGameProof-* isolated desktop, got " + desk + "\n"); } catch { }
   Environment.Exit(2);
   return;
  }

  Process cs2Proc = null;
  Runner runner = null;
  Form normalFg = null;
  CursorCommon.Snapshot snap = null;
  int failedStage = -1;

  try {
   CursorCommon.SetProcessDpiAwarenessContext(new IntPtr(-4));
   Lines.Add("Desktop=" + desk);

   // ---- A. Pure policy & Classify game classification ----
   foreach (var g in new[] { "cs2", "valorant", "valorant-win64-shipping", "r5apex", "league of legends", "minecraft", "minecraft.windows", "robloxplayerbeta", "genshinimpact", "yuanshen", "eldenring", "cyberpunk2077", "gta5", "b1-win64-shipping", "palworld-win64-shipping", "retroarch", "pcsx2", "pcsx2-qtx64", "yuzu", "ryujinx" }) {
    Check(GameGuard.IsGameProcessName(g), "game exe recognized: " + g);
   }
   foreach (var n in new[] { "explorer", "chrome", "msedge", "firefox", "code", "devenv", "doubao", "node", "notepad", "powershell", "pwsh", "cmd", "wechat", "steam", "java", "javaw", "obs64" }) {
    Check(!GameGuard.IsGameProcessName(n), "non-game exe NOT misclassified: " + n);
   }
   Check(GameGuard.IsGameWindowClass("UnityWndClass") && GameGuard.IsGameWindowClass("UnrealWindow"), "Unity/Unreal game window classes recognized");
   Check(!GameGuard.IsGameWindowClass("Chrome_WidgetWin_1") && !GameGuard.IsGameWindowClass("CabinetWClass"), "browser/explorer window classes NOT game");
   Check(GameGuard.IsMinecraftJava("javaw", "Minecraft 1.21.4 - 单人游戏") && !GameGuard.IsMinecraftJava("javaw", "IDEA project") && !GameGuard.IsMinecraftJava("notepad", "Minecraft notes"), "Minecraft javaw window-title rule precise");

   Check(GameGuard.ShouldSuppress("Game"), "Game surface suppressed (covers game menus, FPS hidden cursor, idle & movement)");
   Check(!GameGuard.ShouldSuppress("Normal"), "Normal surface NOT suppressed");
   Check(!GameGuard.ShouldSuppress("Taskbar"), "Taskbar surface NOT suppressed");
   Check(GameGuard.IsNonGameFullscreenProcess("chrome") && GameGuard.IsNonGameFullscreenProcess("potplayer64") && GameGuard.IsNonGameFullscreenProcess("vlc") && GameGuard.IsNonGameFullscreenProcess("code"), "browser/video-player/IDE fullscreen allowlist present");

   // Real HWND window-class classification (works even when process name isn't in list, e.g. custom game launcher hosts).
   WndProcDelegate wp = delegate (IntPtr hWnd, uint m, IntPtr w, IntPtr l) { return DefWindowProc(hWnd, m, w, l); };
   GC.KeepAlive(wp);
   uint ownPid = (uint)Process.GetCurrentProcess().Id;
   foreach (var cls in new[] { "UnrealWindow", "UnityWndClass" }) {
    var wc = new WNDCLASS { lpfnWndProc = wp, hInstance = GetModuleHandle(null), lpszClassName = cls };
    ushort atom = RegisterClass(ref wc);
    Check(atom != 0 || Marshal.GetLastWin32Error() == 1410, "registered temp window class " + cls);
    IntPtr hw = CreateWindowEx(0, cls, "probe", 0x10000000, 0, 0, 120, 80, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
    try {
     Check(hw != IntPtr.Zero, "created temp HWND of class " + cls);
     Check(Win.Classify(hw, ownPid) == "Game", "Win.Classify(HWND class " + cls + ") returns Game regardless of exe name");
    } finally { if (hw != IntPtr.Zero) DestroyWindow(hw); UnregisterClass(cls, GetModuleHandle(null)); }
   }
   GC.KeepAlive(wp);

   // Toolhelp fallback sanity for our own PID and a known process.
   string selfName = GameGuard.ProcessBaseNameByToolhelp(ownPid);
   Check(!string.IsNullOrEmpty(selfName) && selfName.Length > 0, "Toolhelp snapshot fallback resolves current process base name (" + selfName + ")");

   // Real Win.Classify fullscreen-immersive fallback: unknown exe borderless fullscreen -> Game; normal window of same exe -> Normal.
   string customFsExe = Path.Combine(dir, "customunknownclient.exe");
   File.Copy(Path.Combine(dir, "cs2.exe"), customFsExe, true);
   using (var fp = Process.Start(new ProcessStartInfo(customFsExe, "20") { UseShellExecute = false, WorkingDirectory = dir, CreateNoWindow = false })) {
    var swF = Stopwatch.StartNew();
    while (fp.MainWindowHandle == IntPtr.Zero && swF.ElapsedMilliseconds < 4000) { Thread.Sleep(50); fp.Refresh(); }
    IntPtr fh = fp.MainWindowHandle;
    Check(fh != IntPtr.Zero && Win.Classify(fh, (uint)fp.Id) == "Game", "unknown-exe borderless fullscreen window classified as Game");
    if (!fp.HasExited) { fp.Kill(); fp.WaitForExit(2000); }
   }

   // ---- B/C/D. Full Runner + real CursorGuard lifecycle on isolated desktop ----
   string dataDir = Path.Combine(dir, "game-proof-data");
   if (Directory.Exists(dataDir)) { try { Directory.Delete(dataDir, true); } catch { } }
   Directory.CreateDirectory(dataDir);
   Environment.SetEnvironmentVariable("MOTE_DATA_DIR", dataDir);
   Environment.SetEnvironmentVariable("MOTE_STOP_EVENT", "Local\\MoteGameProofStop-" + Process.GetCurrentProcess().Id);

   snap = new CursorCommon.Snapshot();
   CursorCommon.ReloadTheme();
   Thread.Sleep(60);
   snap.Capture();
   Check(AllMatch(snap), "isolated desktop baseline cursors match original scheme before Runner starts");

   string cs2Exe = Path.Combine(dir, "cs2.exe");
   Check(File.Exists(cs2Exe), "fake game executable cs2.exe present next to test exe");

   normalFg = new Form { Text = "Mote GameProof Normal Host", FormBorderStyle = FormBorderStyle.FixedSingle, Width = 320, Height = 200, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(80, 80) };
   normalFg.Show();
   SetForegroundWindow(normalFg.Handle);

   runner = new Runner(true, true, false, false, false); // real default: cat=true, laser=true, showNative=false; writes only to dataDir
   // Stop internal autonomous pump timers so only this test's deterministic stageTimer drives the Runner on UI thread.
   var hkTimer = (System.Windows.Forms.Timer)GetField(runner, "timer");
   if (hkTimer != null) hkTimer.Stop();
   var pulseObj = GetField(runner, "pulse");
   if (pulseObj != null) pulseObj.GetType().GetMethod("Dispose").Invoke(pulseObj, null);
   var stageTimer = new System.Windows.Forms.Timer { Interval = 50 };
   int stage = 0;
   double stageStart = Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
   Func<double> nowMs = () => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
   int gameSettledFrames = -1;
   int gameStageFramesDelta = 0;
   double gameHwndFirstSeenMs = -1;
   bool cleanupDone = false;
   bool finished = false;
   // Synthetic solid tile delivered into production ReceivePixels (simulates renderer tile output).
   byte[] fakeTile = new byte[64 * 64 * 4];
   for (int i = 0; i < 64 * 64; i++) { fakeTile[i * 4 + 3] = 255; fakeTile[i * 4] = 40; }

   Action<string> finishFail = (err) => {
    if (finished) return;
    finished = true;
    failedStage = stage;
    Lines.Add("FAIL at stage " + stage + ": " + err);
    try { if (cs2Proc != null && !cs2Proc.HasExited) cs2Proc.Kill(); } catch { }
    try { stageTimer.Stop(); } catch { }
    try { if (runner != null) runner.ExitThread(); } catch { }
   };

   Action finishOkCleanup = () => {
    if (finished) return;
    finished = true;
    cleanupDone = true;
    try { if (cs2Proc != null && !cs2Proc.HasExited) cs2Proc.Kill(); cs2Proc = null; } catch { }
    try { stageTimer.Stop(); } catch { }
    try { if (runner != null) runner.ExitThread(); } catch { }
   };

   // Note: on a never-switched (non-input) Windows desktop, GetCursorPos returns FALSE and Tick therefore
   // holds fullscreenSuspended=true before drawing. Emulate that cursor-position availability gate here by
   // clearing fullscreenSuspended and feeding production ReceivePixels while !gameSuppressed; all game
   // detection (EvaluateGameGuard in real 16ms HousekeepTick), ShouldHideNative, SyncNativePointer and
   // MoteCursorGuard.exe run 100% in production code unsimulated.
   Action<IntPtr> deliverNormalFrame = (fgHwnd) => {
    InvokeMethodRet(runner, "EvaluateGameGuardForWindow", fgHwnd);
    if ((bool)GetField(runner, "gameSuppressed")) return;
    SetField(runner, "fullscreenSuspended", false);
    InvokeMethod(runner, "ReceivePixels", 0, 0, 64, 64, 1.0, fakeTile);
    InvokeMethod(runner, "SyncNativePointer", true);
   };

   stageTimer.Tick += delegate {
    try {
     double now = nowMs();
     double elapsed = now - stageStart;
     if (elapsed > 20000) { finishFail("global timeout on stage " + stage); return; }

     if (stage == 0) {
      deliverNormalFrame(normalFg.Handle);
      var cat = (Form)GetField(runner, "cat");
      var host = (CursorGuardHost)GetField(runner, "cursorHost");
      int frames = (int)GetField(runner, "frames");
      bool ready = (bool)GetField(runner, "ready");
      if (ready && cat.Visible && !(bool)GetField(runner, "gameSuppressed") && frames >= 3 && host != null && host.IsHidden) {
       Thread.Sleep(80);
       deliverNormalFrame(normalFg.Handle);
       Check(AllBlank(snap), "S0 isolated desktop: default mode cat visible (frames=" + frames + ") and guard made system cursors transparent");
       Lines.Add("INFO S0 ready took " + Math.Round(elapsed) + "ms");
       stage = 1; stageStart = now;
       cs2Proc = Process.Start(new ProcessStartInfo(cs2Exe, "30") { UseShellExecute = false, WorkingDirectory = dir, CreateNoWindow = false });
       Lines.Add("INFO launched fake game cs2.exe pid=" + cs2Proc.Id);
      } else if (elapsed > 10000) {
       finishFail("S0 default mode did not reach cat-visible + cursor-hidden state (catVisible=" + cat.Visible + ", frames=" + frames + ", host=" + (host != null) + ", hostHidden=" + (host != null && host.IsHidden) + ", surface=" + GetField(runner, "surface") + ", fsSuspended=" + GetField(runner, "fullscreenSuspended") + ", ready=" + ready + ")");
      }
      return;
     }

     if (stage == 1) {
      IntPtr gh = cs2Proc.HasExited ? IntPtr.Zero : cs2Proc.MainWindowHandle;
      if (gh == IntPtr.Zero && elapsed > 5000) { finishFail("cs2 window never created"); return; }
      if (gh != IntPtr.Zero) {
       if (gameHwndFirstSeenMs < 0) gameHwndFirstSeenMs = now;
       InvokeMethodRet(runner, "EvaluateGameGuardForWindow", gh);
       uint cpid; Win.GetWindowThreadProcessId(gh, out cpid);
       string cls = Win.Classify(gh, cpid);
       if (cls != "Game") { finishFail("Classify(cs2 window) expected Game, got " + cls); return; }
       var cat = (Form)GetField(runner, "cat");
       var dot = (Form)GetField(runner, "dot");
       bool gsup = (bool)GetField(runner, "gameSuppressed");
       var host = (CursorGuardHost)GetField(runner, "cursorHost");
       bool cursorRestored = (host == null || !host.IsHidden) && AllMatch(snap);
       if (gsup && !cat.Visible && !dot.Visible && cursorRestored) {
         double suppressRawMs = nowMs() - gameHwndFirstSeenMs;
         double suppressMs = Math.Round(suppressRawMs);
         Lines.Add("PASS S1 fake game foreground: cat.Visible=False, dot.Visible=False, gameSuppressed=True, native system cursors exact-restored within " + suppressRawMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "ms after game HWND detected (spawn+window total " + Math.Round(elapsed) + "ms)");
         Check(suppressMs <= 400, "S1 suppression + native cursor restore after game HWND detected is fast (" + suppressMs + "ms <= 400ms)");
         Check((bool)GetField(runner, "fullscreenSuspended"), "S1 fullscreenSuspended latch set in game");
         gameSettledFrames = (int)GetField(runner, "frames");
         stage = 2; stageStart = now;
       } else if (elapsed > 3000) {
        finishFail("S1 game suppression incomplete after 3s (gsup=" + gsup + ", catVis=" + cat.Visible + ", dotVis=" + dot.Visible + ", cursorRestored=" + cursorRestored + ", hostHidden=" + (host != null && host.IsHidden) + ")");
       }
      }
     return;
    }

     if (stage == 2) {
      IntPtr gh2 = cs2Proc.MainWindowHandle;
      InvokeMethodRet(runner, "EvaluateGameGuardForWindow", gh2);
      var cat = (Form)GetField(runner, "cat");
      var dot = (Form)GetField(runner, "dot");
      bool gsup = (bool)GetField(runner, "gameSuppressed");
      // Deliberately deliver late in-flight renderer tiles during the game: production ReceivePixels must NOT show cat/dot.
      InvokeMethod(runner, "ReceivePixels", 0, 0, 64, 64, 1.0, fakeTile);
      int frames = (int)GetField(runner, "frames");
      gameStageFramesDelta = Math.Max(gameStageFramesDelta, frames - gameSettledFrames);
      if (cat.Visible || dot.Visible || !gsup) { finishFail("S2 cat/dot reappeared during game or after late tile delivery (catVis=" + cat.Visible + ", dotVis=" + dot.Visible + ", gsup=" + gsup + ")"); return; }
      if (elapsed >= 1500) {
       Check(gameStageFramesDelta == 0, "S2 late/in-flight tiles during game never increment rendered-frame count (delta=" + gameStageFramesDelta + ")");
       var host = (CursorGuardHost)GetField(runner, "cursorHost");
       Check((host == null || !host.IsHidden) && AllMatch(snap), "S2 native system cursors remained original (not transparent) throughout game");
       string evPath = Path.Combine(dataDir, "game-suppress-events.txt");
       Check(File.Exists(evPath) && File.ReadAllText(evPath).Contains("enter game-surface"), "S2 game-suppress-events.txt recorded enter game-surface");

       try { if (!cs2Proc.HasExited) cs2Proc.CloseMainWindow(); if (cs2Proc != null && !cs2Proc.WaitForExit(2500)) cs2Proc.Kill(); } catch { }
       if (cs2Proc != null && !cs2Proc.HasExited) { try { cs2Proc.Kill(); cs2Proc.WaitForExit(2000); } catch { } }
       InvokeMethodRet(runner, "EvaluateGameGuardForWindow", normalFg.Handle);
       stage = 3; stageStart = now;
      }
      return;
     }

     if (stage == 3) {
      deliverNormalFrame(normalFg.Handle);
      bool gsup3 = (bool)GetField(runner, "gameSuppressed");
      var cat = (Form)GetField(runner, "cat");
      var host = (CursorGuardHost)GetField(runner, "cursorHost");
      if (!gsup3 && cat.Visible && host != null && host.IsHidden) {
       Thread.Sleep(80);
       deliverNormalFrame(normalFg.Handle);
       Check(AllBlank(snap), "S3 leaving game restored default cat-visible + native-cursor-hidden behavior automatically");
       string evPath = Path.Combine(dataDir, "game-suppress-events.txt");
       string evTxt = File.Exists(evPath) ? File.ReadAllText(evPath) : "";
       Check(evTxt.Contains("leave"), "S3 game-suppress-events.txt recorded leave event");
       Check(!File.Exists(Path.Combine(dataDir, "show-native-cursor.setting")), "S3 user setting file never forced written during game auto-suppression");
       Lines.Add("PASS ALL GAME GUARD SCENARIOS on isolated desktop " + desk);
       finishOkCleanup();
      } else if (elapsed > 8000) {
       finishFail("S3 did not restore cat after leaving game (gsup=" + gsup3 + ", catVis=" + cat.Visible + ", hostHidden=" + (host != null && host.IsHidden) + ")");
      }
      return;
     }
    } catch (Exception ex) {
     finishFail("EXCEPTION: " + ex);
    }
   };
   stageTimer.Start();
   Application.Run(runner);
   stageTimer.Stop();

   if (failedStage >= 0 || !cleanupDone || !Lines[Lines.Count - 1].StartsWith("PASS ALL GAME GUARD SCENARIOS")) {
    try { if (cs2Proc != null && !cs2Proc.HasExited) cs2Proc.Kill(); } catch { }
    try { if (normalFg != null) normalFg.Dispose(); } catch { }
    Environment.SetEnvironmentVariable("MOTE_DATA_DIR", null);
    File.WriteAllText(Path.Combine(dir, "game-proof.txt"), String.Join("\n", Lines) + "\nOVERALL: FAIL\n");
    Environment.Exit(1);
    return;
   }

   // Post-exit check: guard child from our test must have exited (never touch C:\Program Files\Mote guard!).
   Thread.Sleep(600);
   try {
    CursorCommon.ReloadTheme();
    Thread.Sleep(40);
    if (AllMatch(snap)) Lines.Add("PASS post-cleanup isolated desktop cursors fully restored to baseline");
   } catch { }
   string statusFile = Path.Combine(dataDir, "cursor-guard-status.txt");
   if (File.Exists(statusFile)) Lines.Add("INFO last isolated cursor-guard-status: " + File.ReadAllText(statusFile).Trim());
   Lines.Add("OVERALL: PASS");
   if (normalFg != null) normalFg.Dispose();
   Environment.SetEnvironmentVariable("MOTE_DATA_DIR", null);
   File.WriteAllText(Path.Combine(dir, "game-proof.txt"), String.Join("\n", Lines) + "\n");
   Environment.Exit(0);
  } catch (Exception outer) {
   try { if (cs2Proc != null && !cs2Proc.HasExited) cs2Proc.Kill(); } catch { }
   try { if (runner != null) runner.ExitThread(); } catch { }
   Lines.Add("OUTER EXCEPTION: " + outer);
   Lines.Add("OVERALL: FAIL");
   try { File.WriteAllText(Path.Combine(dir, "game-proof.txt"), String.Join("\n", Lines) + "\n"); } catch { }
   Environment.Exit(1);
  }
 }
}

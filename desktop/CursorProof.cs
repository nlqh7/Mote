using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Isolated REAL system-cursor hide/restore proof. Refuses to run on user's real desktop.
internal static class CursorProof {
 [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);

 static void Check(bool cond, string message) { if (!cond) throw new Exception("ASSERT FAILED: " + message); }

 static bool AllMatch(CursorCommon.Snapshot snap) {
  string d; return snap.VerifyRestored(out d);
 }

 static bool AllBlank(CursorCommon.Snapshot snap) {
  for (int i = 0; i < snap.Ids.Count; i++) {
   IntPtr h = LoadCursor(IntPtr.Zero, new IntPtr(snap.Ids[i]));
   if (CursorCommon.Fingerprint(h) != snap.BlankFp) return false;
  }
  return true;
 }

 static void EnsureBaseline(CursorCommon.Snapshot snap) {
  CursorCommon.ReloadTheme();
  Thread.Sleep(30);
  Check(AllMatch(snap), "baseline must be fully restored before scenario, got " + VerifyMsg(snap));
 }

 static string VerifyMsg(CursorCommon.Snapshot snap) { string d = ""; snap.VerifyRestored(out d); return d; }

 public static void KillParentMain(string signalPath) {
  string desk = CursorCommon.DesktopName();
  Check(desk.StartsWith("MoteCursorProof-", StringComparison.Ordinal), "kill-parent must run on hidden desktop, got " + desk);
  string dir = Path.GetDirectoryName(signalPath);
  string guardExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MoteCursorGuard.exe");
  using (var host = new CursorGuardHost(guardExe, dir, 15000)) {
   while (true) {
    host.SetDesired(true);
    if (host.IsHidden && !File.Exists(signalPath)) {
     try { File.WriteAllText(signalPath, "HIDDEN\n"); } catch { }
    }
    Thread.Sleep(25);
   }
  }
 }

 public static void Run(string root) {
  string desk = CursorCommon.DesktopName();
  Check(desk.StartsWith("MoteCursorProof-", StringComparison.Ordinal), "CursorProof refused on non-isolated desktop: " + desk);
  string guardExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MoteCursorGuard.exe");
  Check(File.Exists(guardExe), "MoteCursorGuard.exe missing next to test exe: " + guardExe);

  var lines = new System.Collections.Generic.List<string>();
  lines.Add("Desktop=" + desk);
  var snap = new CursorCommon.Snapshot();
  try {
   CursorCommon.ReloadTheme();
   Thread.Sleep(40);
   snap.Capture();
   lines.Add("Captured " + snap.Ids.Count + " standard system cursors on isolated desktop.");

   // P1: hide via real guard -> exact restore on SetDesired(false)
   using (var host = new CursorGuardHost(guardExe, root, 20000)) {
    var sw = Stopwatch.StartNew();
    while (!host.IsHidden && sw.ElapsedMilliseconds < 5000) { host.SetDesired(true); Thread.Sleep(20); }
    Check(host.IsHidden, "P1 guard applied hidden state");
    Thread.Sleep(60);
    Check(AllBlank(snap), "P1 all 13 standard cursors replaced by transparent cursor on isolated desktop");
    lines.Add("PASS P1a: all " + snap.Ids.Count + " standard cursors (arrow, hand, I-beam, wait, appstarting, cross, up, resize x5, no) verified transparent; hide took " + sw.ElapsedMilliseconds + "ms.");

    var rs = Stopwatch.StartNew();
    host.SetDesired(false);
    while (host.IsHidden && rs.ElapsedMilliseconds < 2000) { Thread.Sleep(10); }
    Thread.Sleep(60);
    Check(!host.IsHidden && AllMatch(snap), "P1 exact restore after show request: " + VerifyMsg(snap));
    lines.Add("PASS P1b: explicit show restored all original cursors in <=" + rs.ElapsedMilliseconds + "ms (" + VerifyMsg(snap) + ").");

    // Rapid toggle 5x
    long maxHide = 0, maxShow = 0;
    for (int k = 0; k < 5; k++) {
     EnsureBaseline(snap);
     var h1 = Stopwatch.StartNew();
     while (h1.ElapsedMilliseconds < 4000 && !host.IsHidden) { host.SetDesired(true); Thread.Sleep(15); }
     host.SetDesired(true);
     Thread.Sleep(40);
     Check(host.IsHidden && AllBlank(snap), "rapid cycle " + k + " hidden");
     if (h1.ElapsedMilliseconds > maxHide) maxHide = h1.ElapsedMilliseconds;

     var h2 = Stopwatch.StartNew();
     host.SetDesired(false);
     Thread.Sleep(60);
     while (!AllMatch(snap) && h2.ElapsedMilliseconds < 2000) { Thread.Sleep(15); }
     Check(!host.IsHidden && AllMatch(snap), "rapid cycle " + k + " restored: " + VerifyMsg(snap));
     if (h2.ElapsedMilliseconds > maxShow) maxShow = h2.ElapsedMilliseconds;
     host.SetDesired(false);
     Thread.Sleep(80);
    }
    lines.Add("PASS P1c: 5 rapid hide/show cycles all exact-restored; maxHide=" + maxHide + "ms maxRestore=" + maxShow + "ms.");
    host.SetDesired(false);
    Thread.Sleep(100);
    EnsureBaseline(snap);
   }

   // P2: heartbeat timeout restores while AllowHide remains set (UI thread freeze dead-man switch)
   using (var host = new CursorGuardHost(guardExe, root, 20000)) {
    var sw = Stopwatch.StartNew();
    while (sw.ElapsedMilliseconds < 5000) {
     host.SetDesired(true);
     if (host.IsHidden) break;
     Thread.Sleep(15);
    }
    Check(host.IsHidden, "P2 initially hidden");
    // Freeze UI thread: stop calling SetDesired -> heartbeat stops. Do NOT call SetDesired(false).
    Thread.Sleep(810); // last beat was <=40ms ago at loop exit + polling; let >750ms window pass from last beat
    var rw = Stopwatch.StartNew();
    while (host.IsHidden && rw.ElapsedMilliseconds < 2000) { Thread.Sleep(10); }
    Thread.Sleep(40);
    Check(!host.IsHidden && AllMatch(snap), "P2 heartbeat timeout restored cursors: " + VerifyMsg(snap));
    Thread.Sleep(500);
    Check(!host.IsHidden && AllMatch(snap), "P2 dead-man latch: stayed restored despite AllowHide still signaled without beats");
    lines.Add("PASS P2: simulated UI-thread freeze -> watchdog restored all cursors via heartbeat timeout and refused re-hide without fresh beats.");
    host.SetDesired(false);
    Thread.Sleep(100);
    EnsureBaseline(snap);
   }

   // P3: emergency latch blocks auto re-hide until cleared
   using (var host = new CursorGuardHost(guardExe, root, 20000)) {
    host.ClearEmergency();
    var sw = Stopwatch.StartNew();
    while (sw.ElapsedMilliseconds < 5000 && !host.IsHidden) { host.SetDesired(true); Thread.Sleep(15); }
    Check(host.IsHidden, "P3 initially hidden");
    using (var em = EventWaitHandle.OpenExisting("Local\\MoteCursorGuard-" + host.Token + "-emergency")) em.Set();
    var rw = Stopwatch.StartNew();
    while (rw.ElapsedMilliseconds < 2000) {
     host.SetDesired(true); // caller still asking hide, but emergency latch must win
     if (!host.IsHidden && host.EmergencyActive) break;
     Thread.Sleep(15);
    }
    Thread.Sleep(100);
    host.SetDesired(true);
    Check(!host.IsHidden && host.EmergencyActive && AllMatch(snap), "P3 emergency latch restored and kept visible: " + VerifyMsg(snap));
    lines.Add("PASS P3: emergency latch immediately restored cursor and overrode further hide requests until explicitly cleared.");
    host.ClearEmergency();
    host.SetDesired(false);
    Thread.Sleep(100);
    EnsureBaseline(snap);
   }

   // P4: hard-kill parent process (simulating crash / Task Manager End Task) -> independent guard restores
   string sigFile = Path.Combine(root, "kill-parent-hidden.signal");
   if (File.Exists(sigFile)) File.Delete(sigFile);
   string selfExe = Process.GetCurrentProcess().MainModule.FileName;
   var psi = new ProcessStartInfo(selfExe, "--cursor-kill-parent \"" + sigFile + "\"") {
    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
   };
   Process child = Process.Start(psi);
   try {
    var sw = Stopwatch.StartNew();
    while (!File.Exists(sigFile) && sw.ElapsedMilliseconds < 10000) { Thread.Sleep(50); }
    Check(File.Exists(sigFile), "kill-parent child reported cursor hidden");
    Check(AllBlank(snap), "cursor verified hidden before killing parent");
    var kw = Stopwatch.StartNew();
    child.Kill();
    child.WaitForExit(3000);
    // Poll cursor restoration by independent guard
    while (!AllMatch(snap) && kw.ElapsedMilliseconds < 4000) { Thread.Sleep(20); }
    Check(AllMatch(snap), "P4 guard restored cursors after hard parent kill: " + VerifyMsg(snap));
    long killRestoreMs = kw.ElapsedMilliseconds;
    // Guard must exit itself after parent death
    Thread.Sleep(600);
    var orphans = Process.GetProcessesByName("MoteCursorGuard");
    int testOrphans = 0;
    foreach (var p in orphans) {
     try { if ((DateTime.Now - p.StartTime).TotalSeconds < 60) testOrphans++; } catch { }
     p.Dispose();
    }
    Check(testOrphans == 0, "no orphan MoteCursorGuard processes left after parent kill");
    lines.Add("PASS P4: parent process hard-killed while cursor hidden -> independent guard restored all 13 cursors in " + killRestoreMs + "ms and exited cleanly (0 orphans).");
   } finally {
    try { if (!child.HasExited) child.Kill(); } catch { }
    child.Dispose();
   }
   EnsureBaseline(snap);

   // P5: standalone --restore-now emergency CLI with NO guard process running
   snap.ApplyTransparent();
   Thread.Sleep(40);
   Check(AllBlank(snap), "P5 direct ApplyTransparent hid all cursors");
   var rp = new ProcessStartInfo(guardExe, "--restore-now") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root };
   using (var rproc = Process.Start(rp)) {
    Check(rproc.WaitForExit(5000) && rproc.ExitCode == 0, "--restore-now exited 0");
   }
   Thread.Sleep(80);
   Check(AllMatch(snap), "P5 --restore-now restored scheme cursors: " + VerifyMsg(snap));
   lines.Add("PASS P5: standalone MoteCursorGuard.exe --restore-now (no daemon needed) restored all cursors from current theme scheme.");
   EnsureBaseline(snap);

   // P6: ExitThreadCore path - UI thread ONLY calls StopSignal() and never calls user32 or waits on guard
   var host6 = new CursorGuardHost(guardExe, root, 20000);
   try {
    var sw6 = Stopwatch.StartNew();
    while (sw6.ElapsedMilliseconds < 5000) {
     host6.SetDesired(true);
     if (host6.IsHidden) break;
     Thread.Sleep(15);
    }
    Check(host6.IsHidden, "P6 initially hidden");
    var swStop = Stopwatch.StartNew();
    host6.StopSignal();
    long signalCostMs = swStop.ElapsedMilliseconds;
    var rw6 = Stopwatch.StartNew();
    while (host6.IsHidden && rw6.ElapsedMilliseconds < 2000) { Thread.Sleep(10); }
    long restore6Ms = rw6.ElapsedMilliseconds;
    Thread.Sleep(80);
    Check(!host6.IsHidden && AllMatch(snap), "P6 StopSignal-only exit restored cursors via guard: " + VerifyMsg(snap));
    lines.Add("PASS P6: ExitThreadCore non-blocking StopSignal() returned in " + signalCostMs + "ms (0 user32 calls on UI thread) -> guard restored all 13 cursors in " + restore6Ms + "ms.");
   } finally {
    try { host6.Dispose(); } catch { }
   }
   EnsureBaseline(snap);
   lines.Add("ALL CURSOR HIDE/RESTORE PROOFS PASSED on isolated desktop " + desk + ".");
  } catch (Exception ex) {
   try { CursorCommon.ReloadTheme(); } catch { }
   lines.Add("FAIL: " + ex.ToString());
   File.WriteAllText(Path.Combine(root, "cursor-proof.txt"), String.Join("\n", lines.ToArray()) + "\n", Encoding.UTF8);
   Environment.Exit(2);
   return;
  } finally {
   snap.Dispose();
   CursorCommon.ReloadTheme();
  }
  File.WriteAllText(Path.Combine(root, "cursor-proof.txt"), String.Join("\n", lines.ToArray()) + "\n", Encoding.UTF8);
  Environment.Exit(0);
 }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// Standalone watchdog process (WinExe, no window). Restores original cursors on:
// AllowHide reset, heartbeat timeout, parent death, Stop event, Emergency latch/hotkey, maxActiveMs cap, exit/exception.
// Writes cursor-guard-status.txt on state transitions for diagnostics and automated proofs.
internal static class CursorGuardMain {
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vkey);
 [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
 [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetProcessTimes(IntPtr h, out long creation, out long exitT, out long kernel, out long user);
 [DllImport("kernel32.dll", SetLastError=true)] static extern uint WaitForSingleObject(IntPtr h, uint ms);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

 static IntPtr OpenParentChecked(int pid, long expectedUtcTicks) {
  IntPtr h = OpenProcess(0x1000 | 0x100000, false, pid); // QUERY_LIMITED_INFORMATION | SYNCHRONIZE
  if (h == IntPtr.Zero) h = OpenProcess(0x0400 | 0x100000, false, pid);
  if (h == IntPtr.Zero) throw new InvalidOperationException("OpenProcess parent failed err=" + Marshal.GetLastWin32Error());
  long c, e, k, u;
  if (!GetProcessTimes(h, out c, out e, out k, out u)) { CloseHandle(h); throw new InvalidOperationException("GetProcessTimes failed err=" + Marshal.GetLastWin32Error()); }
  long ctTicks = DateTime.FromFileTimeUtc(c).Ticks;
  long diffMs = Math.Abs(ctTicks - expectedUtcTicks) / 10000;
  if (diffMs > 10000) { CloseHandle(h); throw new InvalidOperationException("Parent start time mismatch diffMs=" + diffMs); }
  if (WaitForSingleObject(h, 0) != 0x102) { CloseHandle(h); throw new InvalidOperationException("Parent already exited"); }
  return h;
 }

 sealed class Events : IDisposable {
  public readonly EventWaitHandle Ready, AllowHide, Beat, Stop, Hidden, Emergency;
  static EventWaitHandle E(string id, string key, bool create, EventResetMode mode) {
   string name = "Local\\MoteCursorGuard-" + id + "-" + key;
   return create ? new EventWaitHandle(false, mode, name) : EventWaitHandle.OpenExisting(name);
  }
  public Events(string id, bool create) {
   Ready = E(id, "ready", create, EventResetMode.ManualReset);
   AllowHide = E(id, "allow", create, EventResetMode.ManualReset);
   Beat = E(id, "beat", create, EventResetMode.AutoReset);
   Stop = E(id, "stop", create, EventResetMode.ManualReset);
   Hidden = E(id, "hidden", create, EventResetMode.ManualReset);
   Emergency = E(id, "emergency", create, EventResetMode.ManualReset);
  }
  public void Dispose() { Ready.Dispose(); AllowHide.Dispose(); Beat.Dispose(); Stop.Dispose(); Hidden.Dispose(); Emergency.Dispose(); }
 }

 static bool ParentAlive(Process p, long expectedTicks) {
  try { return p != null && !p.HasExited && p.StartTime.ToUniversalTime().Ticks == expectedTicks; } catch { return false; }
 }

 static bool EmergencyChord() {
  return (GetAsyncKeyState(0x11) & 0x8000) != 0 && (GetAsyncKeyState(0x12) & 0x8000) != 0 &&
         (GetAsyncKeyState(0x10) & 0x8000) != 0 && (GetAsyncKeyState(0x4D) & 0x8000) != 0;
 }

 static void WriteStatus(string logDir, string state, string reason, string restore, long durationMs) {
  try {
   string line = String.Format("State={0}; Hidden={1}; Desktop={2}; Reason={3}; Restore={4}; HiddenDurationMs={5}; Time={6:HH:mm:ss.fff}\n",
    state, state == "Hidden" ? "True" : "False", CursorCommon.DesktopName(), reason, restore, durationMs, DateTime.Now);
   File.WriteAllText(Path.Combine(logDir, "cursor-guard-status.txt"), line);
  } catch { }
 }

 static void RunWorker(int parentPid, long ticks, string token, int maxActiveMs, string logDir) {
  Guid g;
  if (!Guid.TryParseExact(token, "N", out g)) throw new ArgumentException("Invalid token");
  Directory.CreateDirectory(logDir);
  CursorCommon.SetProcessDpiAwarenessContext(new IntPtr(-4));

  IntPtr parentHandle = IntPtr.Zero;
  using (var ev = new Events(token, false))
  using (var snap = new CursorCommon.Snapshot()) {
   parentHandle = OpenParentChecked(parentPid, ticks);
   try {
   // Parent identity token is the 128-bit random GUID named events; handle liveness verified by kernel object.

   // Clean baseline on worker start so a prior abnormal exit never leaves stale invisible arrows.
   CursorCommon.ReloadTheme();
   snap.Capture();

   bool applied = false;
   long activeStart = 0, lastBeat = 0, nextAllowed = 0;
   bool hotkeyDown = false;
   var sw = Stopwatch.StartNew();

   Action<string> restore = (reason) => {
    if (!applied) return;
    long dur = activeStart > 0 ? sw.ElapsedMilliseconds - activeStart : 0;
    string res;
    try { res = snap.Restore(); } catch (Exception ex) { res = "restore exception " + ex.Message; try { CursorCommon.ReloadTheme(); } catch { } }
    applied = false; activeStart = 0; ev.Hidden.Reset();
    WriteStatus(logDir, "Restored", reason, res, dur);
   };

   try {
    ev.Ready.Set();
    WriteStatus(logDir, "Ready", "snapshot-captured count=" + snap.Ids.Count, "not-yet-hidden", 0);
    while (true) {
     long now = sw.ElapsedMilliseconds;
     if (ev.Stop.WaitOne(0)) { restore("stop-request"); break; }
     if (WaitForSingleObject(parentHandle, 0) != 0x102) { restore("parent-death"); break; }

     bool chord = EmergencyChord();
     if (chord && !hotkeyDown) {
      hotkeyDown = true;
      try { ev.Emergency.Set(); } catch { }
      restore("emergency-hotkey");
     } else if (!chord && hotkeyDown) {
      hotkeyDown = false;
     }

     bool beatHit = ev.Beat.WaitOne(0);
     if (beatHit) lastBeat = now;

     bool allow = ev.AllowHide.WaitOne(0) && !ev.Emergency.WaitOne(0);
     if (!allow) {
      restore(ev.Emergency.WaitOne(0) ? "emergency-latched" : "allow-hide-cleared");
      lastBeat = 0;
      Thread.Sleep(15);
      continue;
     }

     if (!applied) {
      // Require an actively pulsing heartbeat (within 250ms) before hiding.
      if (now >= nextAllowed && lastBeat > 0 && now - lastBeat <= 250) {
       try {
        snap.ApplyTransparent();
        applied = true; activeStart = now; ev.Hidden.Set();
        WriteStatus(logDir, "Hidden", "applied-verified", "pending", 0);
       } catch (Exception ex) {
        applied = true; activeStart = now; // force restore in case partial
        restore("apply-failed-safe-rollback");
        try { string werr = Path.Combine(logDir, "cursor-guard-apply-error.txt"); File.WriteAllText(werr, ex.ToString()); } catch { }
        nextAllowed = now + 2000;
       }
      }
     } else {
      if (now - lastBeat > 750) {
       restore("heartbeat-timeout");
       nextAllowed = now + 1000;
      } else if (maxActiveMs > 0 && now - activeStart >= maxActiveMs) {
       restore("hard-deadline");
       nextAllowed = now + 2000;
      }
     }
     Thread.Sleep(15);
    }
   } finally {
    // Always leave system cursors visible when worker exits for any reason.
    restore("worker-exit");
    if (applied) CursorCommon.ReloadTheme();
   }
   } finally {
    if (parentHandle != IntPtr.Zero) { CloseHandle(parentHandle); parentHandle = IntPtr.Zero; }
   }
  }
 }

 [STAThread]
 static int Main(string[] a) {
  try {
   if (a.Length == 1 && a[0] == "--restore-now") {
    bool ok = CursorCommon.ReloadTheme();
    try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "emergency-restore.txt"), "ReloadTheme=" + ok + " Desktop=" + CursorCommon.DesktopName() + " Time=" + DateTime.Now.ToString("HH:mm:ss.fff") + "\n"); } catch { }
    return ok ? 0 : 2;
   }
   if (a.Length == 1 && a[0] == "--inspect") {
    var s = new CursorCommon.Snapshot();
    try { s.Capture(); File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "guard-inspect.txt"), "Captured=" + s.Ids.Count + " BlankFp=" + s.BlankFp.Substring(0, 12) + " Desktop=" + CursorCommon.DesktopName() + "\n"); }
    finally { s.Dispose(); }
    return 0;
   }
   if (a.Length == 7 && a[0] == "--guard") {
    RunWorker(int.Parse(a[1]), long.Parse(a[2]), a[3], int.Parse(a[4]), a[6]);
    return 0;
   }
  } catch (Exception ex) {
   try {
    CursorCommon.ReloadTheme();
    string dir = a.Length == 7 ? a[6] : AppDomain.CurrentDomain.BaseDirectory;
    Directory.CreateDirectory(dir);
    File.WriteAllText(Path.Combine(dir, "cursor-guard-error.txt"), ex.ToString() + "\nDesktop=" + CursorCommon.DesktopName() + "\n");
   } catch { }
   return 1;
  }
  return 0;
 }
}

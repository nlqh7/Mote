using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

// In-process client of MoteCursorGuard.exe (lives in main cat Runner).
// Iron rule: SetDesired / StopSignal run on main UI thread and may ONLY touch Win32 kernel event/handle APIs.
// All user32 cursor APIs (SetSystemCursor / SystemParametersInfo) and process wait/kill run exclusively in guard process
// or on background threads via Dispose().
internal sealed class CursorGuardHost : IDisposable {
 [DllImport("kernel32.dll", SetLastError=true)] static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);
 IntPtr procHandle = IntPtr.Zero;
 public readonly string Token = Guid.NewGuid().ToString("N");
 EventWaitHandle ready, allowHide, beat, stop, hidden, emergency;
 Process proc;
 readonly string logDir;
 bool disposed, failed;
 long lastBeatMs;
 readonly Stopwatch sw = Stopwatch.StartNew();

 public bool Failed { get { return failed; } }
 public bool IsHidden { get { try { return !disposed && hidden.WaitOne(0); } catch { return false; } } }
 public bool EmergencyActive { get { try { return emergency.WaitOne(0); } catch { return false; } } }

 public CursorGuardHost(string guardExe, string logDirectory, int maxActiveMs) {
  logDir = logDirectory;
  Directory.CreateDirectory(logDir);
  ready = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\MoteCursorGuard-" + Token + "-ready");
  allowHide = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\MoteCursorGuard-" + Token + "-allow");
  beat = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\MoteCursorGuard-" + Token + "-beat");
  stop = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\MoteCursorGuard-" + Token + "-stop");
  hidden = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\MoteCursorGuard-" + Token + "-hidden");
  emergency = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\MoteCursorGuard-" + Token + "-emergency");
  try {
   var p = Process.GetCurrentProcess();
   string safeDir = logDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
   string args = String.Join(" ", new string[]{
    "--guard", p.Id.ToString(), p.StartTime.ToUniversalTime().Ticks.ToString(), Token, maxActiveMs.ToString(), "x", "\"" + safeDir + "\""
   });
   var psi = new ProcessStartInfo(guardExe, args) {
    UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
    WorkingDirectory = Path.GetDirectoryName(guardExe)
   };
   proc = Process.Start(psi);
   procHandle = proc.Handle;
   bool gotReady = ready.WaitOne(5000);
   bool exited = proc.HasExited;
   if (!gotReady || exited) {
    string ec = exited ? proc.ExitCode.ToString() : "running";
    throw new InvalidOperationException("CursorGuard did not become ready (pid=" + proc.Id + " exited=" + exited + " exitCode=" + ec + ")");
   }
  } catch {
   try { Dispose(); } catch { }
   throw;
  }
 }

 public void ClearEmergency() {
  try { if (!disposed) emergency.Reset(); } catch { }
 }

 public void SetDesired(bool wantHide) {
  if (disposed) return;
  if (failed) { allowHide.Reset(); return; }
  try {
   // Pure kernel handle wait (0ms timeout): never blocks, never calls user32, never throws on process exit.
   if (procHandle == IntPtr.Zero || WaitForSingleObject(procHandle, 0) != 0x102) {
    failed = true;
    allowHide.Reset();
    // Hand restore off to a background thread so UI thread never enters user32 cursor broadcast calls.
    try { ThreadPool.QueueUserWorkItem(delegate { try { CursorCommon.ReloadTheme(); } catch { } }); } catch { }
    return;
   }
   if (emergency.WaitOne(0)) {
    allowHide.Reset();
    return;
   }
   if (wantHide) {
    allowHide.Set();
    long now = sw.ElapsedMilliseconds;
    if (now - lastBeatMs >= 40) { lastBeatMs = now; beat.Set(); }
   } else {
    allowHide.Reset();
   }
  } catch {
   failed = true;
   allowHide.Reset();
  }
 }

 // Non-blocking exit signal for main UI thread: pure SetEvent/ResetEvent. Guard restores cursors and exits on its own thread.
 public void StopSignal() {
  try { allowHide.Reset(); } catch { }
  try { beat.Set(); } catch { }
  try { stop.Set(); } catch { }
 }

 // Must be called on a BACKGROUND thread (never main UI thread).
 public void Dispose() {
  if (disposed) return;
  StopSignal();
  disposed = true;
  bool exited = false;
  try { if (proc != null) exited = proc.WaitForExit(700); } catch { exited = true; }
  bool stillHidden = false;
  try { stillHidden = hidden.WaitOne(0); } catch { }
  if (!exited || stillHidden) {
   // We are on a background thread here; safe to reload theme scheme from current user settings.
   try { CursorCommon.ReloadTheme(); } catch { }
  }
  try { if (proc != null && !proc.HasExited) { proc.Kill(); } } catch { }
  foreach (EventWaitHandle e in new EventWaitHandle[]{ ready, allowHide, beat, stop, hidden, emergency }) {
   try { if (e != null) e.Dispose(); } catch { }
  }
  try { if (proc != null) proc.Dispose(); } catch { }
 }
}

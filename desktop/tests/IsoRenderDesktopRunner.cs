using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class IsoRenderDesktopRunner {
 [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string lpszDesktop, string lpszDevice, IntPtr pDevmode, uint dwFlags, uint dwDesiredAccess, IntPtr lpsa);
 [DllImport("user32.dll", SetLastError=true)] static extern bool CloseDesktop(IntPtr hDesktop);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcessW(string lpApplicationName, string lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);
 [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr hObject);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateEventW(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);
 [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetEvent(IntPtr hEvent);

 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
 public struct STARTUPINFO {
  public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
  public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
  public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
 }
 [StructLayout(LayoutKind.Sequential)] public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public uint dwProcessId, dwThreadId; }

 public static string RunRender(string deskName, string exe, string cwd, string fakeUserProfile, int waitSec, string stopEventName, out uint pidOut) {
  pidOut = 0;
  IntPtr hDesk = CreateDesktop(deskName, null, IntPtr.Zero, 0, 0x01FF, IntPtr.Zero);
  if (hDesk == IntPtr.Zero) return "CreateDesktop err=" + Marshal.GetLastWin32Error();
  try {
   var env = new Dictionary<string,string>();
   foreach (var k in new[]{"SystemRoot","windir","PATH","TEMP","TMP","USERDOMAIN","COMPUTERNAME","NUMBER_OF_PROCESSORS","OS","PROCESSOR_ARCHITECTURE","PATHEXT","COMSPEC"}) {
    var v = Environment.GetEnvironmentVariable(k); if (v != null) env[k] = v;
   }
   // Simulate a fresh machine: no NODE_PATH, no codex-runtimes cache under USERPROFILE.
   env["USERPROFILE"] = fakeUserProfile;
   env["LOCALAPPDATA"] = System.IO.Path.Combine(fakeUserProfile, "AppData", "Local");
   env["APPDATA"] = System.IO.Path.Combine(fakeUserProfile, "AppData", "Roaming");
   var sb = new StringBuilder();
   foreach (var kv in env) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\0');
   sb.Append('\0');
   byte[] raw = Encoding.Unicode.GetBytes(sb.ToString());
   IntPtr pEnv = Marshal.AllocHGlobal(raw.Length);
   Marshal.Copy(raw, 0, pEnv, raw.Length);
   var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO)); si.lpDesktop = deskName;
   PROCESS_INFORMATION pi;
   bool ok = CreateProcessW(exe, "\"" + exe + "\"", IntPtr.Zero, IntPtr.Zero, false, 0x08000000 | 0x00000400, pEnv, cwd, ref si, out pi);
   Marshal.FreeHGlobal(pEnv);
   if (!ok) { CloseDesktop(hDesk); return "CreateProcess err=" + Marshal.GetLastWin32Error(); }
   pidOut = pi.dwProcessId;
   System.Threading.Thread.Sleep(waitSec * 1000);
   IntPtr hEv = CreateEventW(IntPtr.Zero, true, false, stopEventName);
   if (hEv != IntPtr.Zero) { SetEvent(hEv); CloseHandle(hEv); }
   uint wr = WaitForSingleObject(pi.hProcess, 12000);
   string status = wr == 0 ? "CleanExit" : "TimeoutKilled";
   if (wr != 0) { TerminateProcess(pi.hProcess, 99); WaitForSingleObject(pi.hProcess, 3000); }
   CloseHandle(pi.hProcess); CloseHandle(pi.hThread);
   return status;
  } finally { CloseDesktop(hDesk); }
 }
}
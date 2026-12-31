using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

// Shared Win32 system-cursor primitives. Never writes HKCU cursor registry values:
// SetSystemCursor replaces in-memory desktop cursors; restore uses exact owned copies
// first and SystemParametersInfo(SPI_SETCURSORS, flags=0) reloads user scheme without profile write.
static class CursorCommon {
 public static readonly int[] OcrIds = new int[]{ 32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650 };

 [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { [MarshalAs(UnmanagedType.Bool)] public bool icon; public uint x, y; public IntPtr mask, color; }
 [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int type, w, h, stride; public ushort planes, bits; public IntPtr pixels; }

 [DllImport("user32.dll", SetLastError=true)] static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);
 [DllImport("user32.dll", SetLastError=true)] static extern IntPtr CopyImage(IntPtr image, uint type, int cx, int cy, uint flags);
 [DllImport("user32.dll", SetLastError=true)] static extern IntPtr CreateCursor(IntPtr instance, int xHot, int yHot, int width, int height, byte[] andMask, byte[] xorMask);
 [DllImport("user32.dll", SetLastError=true)] public static extern bool DestroyCursor(IntPtr cursor);
 [DllImport("user32.dll", SetLastError=true)] static extern bool SetSystemCursor(IntPtr cursor, uint id);
 [DllImport("user32.dll", SetLastError=true)] public static extern bool SystemParametersInfo(uint action, uint param, IntPtr data, uint flags);
 [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
 [DllImport("user32.dll", SetLastError=true)] static extern bool GetIconInfo(IntPtr cursor, out ICONINFO info);
 [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int count, out BITMAP bmp);
 [DllImport("gdi32.dll", SetLastError=true)] static extern int GetBitmapBits(IntPtr h, int count, byte[] bits);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
 [DllImport("user32.dll", SetLastError=true)] static extern IntPtr GetThreadDesktop(uint threadId);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool GetUserObjectInformation(IntPtr hObj, int index, StringBuilder info, uint length, out uint needed);
 [DllImport("user32.dll", SetLastError=true)] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

 public static string DesktopName() {
  try {
   IntPtr d = GetThreadDesktop(GetCurrentThreadId());
   if (d == IntPtr.Zero) return "unknown";
   var sb = new StringBuilder(256); uint need = 0;
   if (GetUserObjectInformation(d, 2, sb, 512, out need)) return sb.ToString();
  } catch { }
  return "unknown";
 }

 public static bool ReloadTheme() {
  try { return SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); } catch { return false; }
 }

 static byte[] BitmapBytes(IntPtr h) {
  if (h == IntPtr.Zero) return new byte[0];
  BITMAP b;
  if (GetObject(h, Marshal.SizeOf(typeof(BITMAP)), out b) == 0) throw new IOException("GetObject failed");
  int stride = Math.Abs(b.stride); int height = Math.Abs(b.h);
  int n = checked(stride * height);
  if (n < 0 || n > 8 * 1024 * 1024) throw new IOException("Cursor bitmap size unsupported");
  byte[] header = new byte[16];
  Buffer.BlockCopy(BitConverter.GetBytes(b.w), 0, header, 0, 4);
  Buffer.BlockCopy(BitConverter.GetBytes(b.h), 0, header, 4, 4);
  Buffer.BlockCopy(BitConverter.GetBytes(b.stride), 0, header, 8, 4);
  Buffer.BlockCopy(BitConverter.GetBytes((int)b.bits), 0, header, 12, 4);
  if (n == 0) return header;
  var pixels = new byte[n];
  if (GetBitmapBits(h, n, pixels) != n) throw new IOException("GetBitmapBits failed");
  var result = new byte[header.Length + pixels.Length];
  Buffer.BlockCopy(header, 0, result, 0, header.Length);
  Buffer.BlockCopy(pixels, 0, result, header.Length, pixels.Length);
  return result;
 }

 public static string Fingerprint(IntPtr cursor) {
  if (cursor == IntPtr.Zero) return "NULL";
  ICONINFO info;
  if (!GetIconInfo(cursor, out info)) return "NOINFO";
  try {
   using (var ms = new MemoryStream()) {
    var a = BitmapBytes(info.mask);
    var b = BitmapBytes(info.color);
    var xy = BitConverter.GetBytes(info.x); ms.Write(xy, 0, 4);
    xy = BitConverter.GetBytes(info.y); ms.Write(xy, 0, 4);
    ms.Write(a, 0, a.Length);
    ms.Write(b, 0, b.Length);
    using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(ms.ToArray())).Replace("-", "");
   }
  } finally {
   if (info.mask != IntPtr.Zero) DeleteObject(info.mask);
   if (info.color != IntPtr.Zero) DeleteObject(info.color);
  }
 }

 public static bool Hotspot(IntPtr cursor, out uint x, out uint y) {
  x = 0; y = 0;
  if (cursor == IntPtr.Zero) return false;
  ICONINFO info;
  if (!GetIconInfo(cursor, out info)) return false;
  x = info.x; y = info.y;
  if (info.mask != IntPtr.Zero) DeleteObject(info.mask);
  if (info.color != IntPtr.Zero) DeleteObject(info.color);
  return true;
 }

 public static bool IsAnimated(int id) { return id == 32514 || id == 32650; }

 static IntPtr CreateTransparentTemplate() {
  int w = GetSystemMetrics(13), h = GetSystemMetrics(14);
  if (w < 16 || w > 256) w = 32;
  if (h < 16 || h > 256) h = 32;
  int stride = ((w + 15) / 16) * 2;
  int bytes = stride * h;
  byte[] andMask = new byte[bytes], xorMask = new byte[bytes];
  for (int i = 0; i < bytes; i++) { andMask[i] = 255; xorMask[i] = 0; }
  IntPtr c = CreateCursor(IntPtr.Zero, 0, 0, w, h, andMask, xorMask);
  if (c == IntPtr.Zero) throw new InvalidOperationException("CreateCursor transparent failed: " + Marshal.GetLastWin32Error());
  return c;
 }

 static IntPtr CloneOwned(IntPtr source) {
  IntPtr c = CopyImage(source, 2, 0, 0, 0x2000); // LR_COPYFROMRESOURCE (keeps .ani frames if any)
  if (c == IntPtr.Zero) c = CopyImage(source, 2, 0, 0, 0);
  return c;
 }

 public sealed class Snapshot : IDisposable {
  public readonly List<int> Ids = new List<int>();
  public readonly List<string> OriginalFp = new List<string>();
  readonly List<IntPtr> copies = new List<IntPtr>();
  readonly List<uint> hx = new List<uint>(), hy = new List<uint>();
  public string BlankFp = "";
  public bool Disposed;

  public void Capture() {
   IntPtr blank = CreateTransparentTemplate();
   try { BlankFp = Fingerprint(blank); } finally { DestroyCursor(blank); }
   foreach (int id in OcrIds) {
    IntPtr shared = LoadCursor(IntPtr.Zero, new IntPtr(id));
    if (shared == IntPtr.Zero) continue;
    string fp = Fingerprint(shared);
    if (fp == BlankFp || fp == "NULL" || fp == "NOINFO") throw new InvalidOperationException("Cursor baseline unavailable for " + id);
    uint x, y; Hotspot(shared, out x, out y);
    IntPtr owned = CloneOwned(shared);
    if (owned == IntPtr.Zero) throw new InvalidOperationException("CopyImage failed for " + id);
    Ids.Add(id); OriginalFp.Add(fp); copies.Add(owned); hx.Add(x); hy.Add(y);
   }
   if (Ids.Count < 10) throw new InvalidOperationException("Too few standard cursors snapshotted: " + Ids.Count);
  }

  public void ApplyTransparent() {
   if (Disposed) throw new ObjectDisposedException("Snapshot");
   IntPtr template = CreateTransparentTemplate();
   try {
    foreach (int id in Ids) {
     IntPtr copy = CopyImage(template, 2, 0, 0, 0);
     if (copy == IntPtr.Zero) throw new InvalidOperationException("CopyImage transparent failed");
     if (!SetSystemCursor(copy, (uint)id)) {
      DestroyCursor(copy);
      throw new InvalidOperationException("SetSystemCursor failed for " + id + " err=" + Marshal.GetLastWin32Error());
     }
    }
   } finally {
    DestroyCursor(template);
   }
   string now = Fingerprint(LoadCursor(IntPtr.Zero, new IntPtr(32512)));
   if (now != BlankFp) throw new InvalidOperationException("Transparent verification mismatch on arrow");
  }

  public bool VerifyRestored(out string detail) {
   int exactNonAnim = 0, nonAnimTotal = 0, animOk = 0, animTotal = 0;
   for (int i = 0; i < Ids.Count; i++) {
    int id = Ids[i];
    IntPtr cur = LoadCursor(IntPtr.Zero, new IntPtr(id));
    string fp = Fingerprint(cur);
    if (IsAnimated(id)) {
     animTotal++;
     uint x, y; bool hOk = Hotspot(cur, out x, out y);
     if (fp != BlankFp && fp != "NULL" && fp != "NOINFO" && hOk && x == hx[i] && y == hy[i]) animOk++;
    } else {
     nonAnimTotal++;
     if (fp == OriginalFp[i]) exactNonAnim++;
    }
   }
   detail = String.Format("nonAnim {0}/{1} exact, anim {2}/{3} valid", exactNonAnim, nonAnimTotal, animOk, animTotal);
   return exactNonAnim == nonAnimTotal && animOk == animTotal;
  }

  public string Restore() {
   bool ok = false;
   try {
    for (int i = 0; i < Ids.Count && i < copies.Count; i++) {
     IntPtr c = CloneOwned(copies[i]);
     if (c == IntPtr.Zero) continue;
     if (!SetSystemCursor(c, (uint)Ids[i])) DestroyCursor(c);
    }
    string detail;
    ok = VerifyRestored(out detail);
    if (ok) return "exact originals restored (" + detail + ")";
   } catch { }
   bool theme = ReloadTheme();
   string detail2 = "";
   bool ok2 = false;
   try { ok2 = VerifyRestored(out detail2); } catch { }
   return (theme ? "theme SPI_SETCURSORS reloaded" : "theme reload FAILED") + "; verify: " + (ok2 ? detail2 : "fallback mismatch (" + detail2 + ")");
  }

  public void Dispose() {
   if (Disposed) return;
   Disposed = true;
   foreach (IntPtr c in copies) { if (c != IntPtr.Zero) DestroyCursor(c); }
   copies.Clear();
  }
 }
}

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Dummy game window compiled to a specific game executable name (e.g. cs2.exe) for isolated-desktop proof only.
// Never moves the cursor, never hooks input; just shows a window and optionally calls ShowCursor(false).
internal static class GameDummyWindow {
 [DllImport("user32.dll")] static extern int ShowCursor(bool bShow);

 [STAThread]
 static void Main(string[] args) {
  int seconds = 30;
  bool hideCursor = false;
  foreach (var a in args) {
   int v;
   if (int.TryParse(a, out v) && v > 0 && v <= 120) seconds = v;
   if (a == "--hide-cursor") hideCursor = true;
  }
  Application.EnableVisualStyles();
  var f = new Form {
   Text = "Dummy Game Window",
   FormBorderStyle = FormBorderStyle.None,
   WindowState = FormWindowState.Maximized,
   TopMost = true,
   BackColor = System.Drawing.Color.FromArgb(20, 30, 40)
  };
  var t = new Timer { Interval = seconds * 1000 };
  t.Tick += delegate { t.Stop(); if (hideCursor) ShowCursor(true); f.Close(); };
  t.Start();
  var shown = new Timer { Interval = 300 };
  bool did = false;
  shown.Tick += delegate {
   shown.Stop();
   if (hideCursor && !did) { did = true; ShowCursor(false); }
  };
  f.Shown += delegate { shown.Start(); f.Activate(); };
  f.FormClosed += delegate { if (hideCursor) ShowCursor(true); };
  Application.Run(f);
 }
}

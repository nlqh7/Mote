using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

// Pure policy for game / cursor-hidden safety: when a game is in the foreground or an app hides the
// system pointer while the pointer is actively moving, Mote must NEVER draw the cat or red dot over it,
// and Mote must never keep transparent system cursors applied. Pure static methods are unit-testable.
static class GameGuard {
 static readonly HashSet<string> KnownGames = new HashSet<string>(StringComparer.Ordinal) {
  "cs2", "csgo", "csgo_osx", "valorant", "r5apex", "r5apex_dx12", "overwatch", "overwatch2", "ow2",
  "league of legends", "leagueoflegends", "dota2", "deadlock",
  "pubg", "tslgame", "escapefromtarkov", "tarkov", "rustclient", "rust", "dayz", "dayz_x64", "arma3", "arma3_x64",
  "deltaforceclient", "deltaforce", "naraka", "crossfire", "crossfirehd", "cfhd", "cf",
  "rainbowsix", "rainbowsixgame", "rainbowsix_vulkan", "bf1", "bf5", "bf2042", "battlefield",
  "destiny2", "halo", "haloinfinite", "helldivers2", "insurgency", "squad", "squadgame", "hell let loose",
  "warframe", "warframe.x64", "pubg_lite",
  "gta5", "gta5_enhanced", "gtav", "rdr2", "reddeadredemption2", "cyberpunk2077", "witcher3",
  "eldenring", "sekiro", "darksoulsiii", "darksoulsii", "darksoulsremastered", "armoredcore6",
  "blackmythwukong", "wukong", "palworld", "sifu", "liesofp",
  "genshinimpact", "yuanshen", "starrail", "zenlesszonezero", "bh3", "hi3", "wutheringwaves",
  "minecraft", "minecraft.windows", "minecraftdungeons", "robloxplayerbeta", "robloxplayer",
  "terraria", "stardewvalley", "factorio", "rimworldwin64", "subnautica", "subnauticabelowzero", "valheim", "vrising",
  "lethalcompany", "phasmophobia", "contentwarning", "amongus", "deadbydaylight", "dbdw-in64", "dbd",
  "forzahorizon5", "forzahorizon4", "forza7_x64", "acs", "beamng.drive.x64", "beamngdrive",
  "worldofwarships", "worldoftanks", "wot", "warthunder", "sc2_x64", "diablo_iii", "diablo_iv", "diabloiv", "d2r",
  "pathofexile", "pathofexilesteam", "poe", "poe2",
  // Common emulators
  "retroarch", "pcsx2", "pcsx2-qtx64", "pcsx2x64", "yuzu", "yuzu-qt", "ryujinx", "dolphin", "rpcs3",
  "cemu", "mgba", "duckstation", "ppssppwindows", "ppssppwindows64", "citra", "citra-qt", "melonds",
  "mame64", "mame", "dosbox", "dosbox-x", "scummvm", "shadps4", "vita3k", "xenia"
 };

 public static bool IsGameProcessName(string nameLowerNoExt) {
  if (string.IsNullOrEmpty(nameLowerNoExt)) return false;
  if (KnownGames.Contains(nameLowerNoExt)) return true;
  // Unreal Engine shipping executables all end with -win64-shipping (covers CS2-style custom shipping names, etc.).
  if (nameLowerNoExt.EndsWith("-win64-shipping", StringComparison.Ordinal)) return true;
  if (nameLowerNoExt.EndsWith("-shipping_win64", StringComparison.Ordinal)) return true;
  return false;
 }

 public static bool IsGameWindowClass(string windowClass) {
  return windowClass == "UnityWndClass" || windowClass == "UnrealWindow";
 }

 public static bool IsMinecraftJava(string baseNameLower, string windowTitle) {
  if (baseNameLower != "javaw" && baseNameLower != "java") return false;
  return windowTitle != null && windowTitle.IndexOf("Minecraft", StringComparison.OrdinalIgnoreCase) >= 0;
 }

 // Known non-game fullscreen apps (browsers, video players, presentations, editors/IDEs/terminals).
 // Fullscreen windows of these stay "Normal" so fullscreen video playback keeps the cat as expected.
 public static bool IsNonGameFullscreenProcess(string nameLowerNoExt) {
  if (string.IsNullOrEmpty(nameLowerNoExt)) return false;
  switch (nameLowerNoExt) {
   case "chrome": case "msedge": case "firefox": case "brave": case "opera": case "opera_gx": case "vivaldi":
   case "360chrome": case "360se": case "360chromeie": case "qqbrowser": case "sogouexplorer": case "browser": case "chromium": case "chromium-browser":
   case "vlc": case "potplayer": case "potplayer64": case "potplayermini": case "potplayermini64": case "mpv": case "mpvnet":
   case "smplayer": case "mpc-hc": case "mpc-hc64": case "mpc-be": case "mpc-be64": case "wmplayer": case "video.ui": case "moviesandtv":
   case "kmplayer": case "kmplayer64": case "qqplayer": case "thunderplayer": case "baiduvideo": case "iqiyi": case "youku": case "bilibili":
   case "powerpnt": case "wps": case "wpp": case "et": case "winword": case "excel":
   case "devenv": case "code": case "code - insiders": case "idea64": case "idea": case "webstorm64": case "pycharm64": case "rider64": case "studio64":
   case "windowsterminal": case "wt": case "cmd": case "powershell": case "pwsh": case "explorer": case "obs64": case "obs":
    return true;
  }
  return false;
 }

 // Core decision: suppress ONLY when foreground surface is classified as Game. Games are covered whether
 // their cursor flag is shown or hidden and whether their mouse is moving or idle (menus included). Pure static.
 public static bool ShouldSuppress(string surface) {
  return surface == "Game";
 }

 // Toolhelp snapshot fallback for process executable base name (works when OpenProcess is denied by anti-cheat/elevation).
 [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
 [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
 [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr hObject);

 [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
 struct PROCESSENTRY32W {
  public uint dwSize;
  public uint cntUsage;
  public uint th32ProcessID;
  public IntPtr th32DefaultHeapID;
  public uint th32ModuleID;
  public uint cntThreads;
  public uint th32ParentProcessID;
  public int pcPriClassBase;
  public uint dwFlags;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
 }

 public static string ProcessBaseNameByToolhelp(uint pid) {
  if (pid == 0) return null;
  IntPtr snap = CreateToolhelp32Snapshot(0x00000002, 0); // TH32CS_SNAPPROCESS
  if (snap == IntPtr.Zero || snap.ToInt64() == -1) return null;
  try {
   var pe = new PROCESSENTRY32W();
   pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
   if (!Process32First(snap, ref pe)) return null;
   do {
    if (pe.th32ProcessID == pid && !string.IsNullOrEmpty(pe.szExeFile)) {
     string n = pe.szExeFile;
     int dot = n.LastIndexOf('.');
     if (dot > 0) n = n.Substring(0, dot);
     return n.ToLowerInvariant();
    }
    pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
   } while (Process32Next(snap, ref pe));
  } catch { } finally { CloseHandle(snap); }
  return null;
 }
}

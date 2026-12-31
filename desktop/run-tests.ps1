param(
  [switch]$SkipIsolatedDesktop
)
$ErrorActionPreference = 'Stop'

# All C# tests and isolated proofs run with hidden windows or on separate hidden desktops.
# Never touches the user's active desktop cursor or visible windows.

$work = Join-Path $PSScriptRoot 'out-tests'
if (Test-Path $work) { Remove-Item -LiteralPath $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null

if (-not (Test-Path (Join-Path $PSScriptRoot 'node_modules\@napi-rs\canvas'))) {
  Push-Location $PSScriptRoot
  try {
    & npm install --no-audit --no-fund 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'npm install failed in desktop directory' }
  } finally { Pop-Location }
}

function Invoke-Hidden([string]$exePath, [string]$argLine, [string]$workDir) {
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = $exePath
  $psi.Arguments = $argLine
  $psi.WorkingDirectory = $workDir
  $psi.UseShellExecute = $false
  $psi.CreateNoWindow = $true
  $psi.RedirectStandardOutput = $true
  $psi.RedirectStandardError = $true
  $p = [System.Diagnostics.Process]::Start($psi)
  $so = $p.StandardOutput.ReadToEnd()
  $se = $p.StandardError.ReadToEnd()
  $p.WaitForExit()
  return @{ Exit = $p.ExitCode; Out = $so; Err = $se }
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$guardOut = Join-Path $work 'MoteCursorGuard.exe'
$testOut = Join-Path $work 'MoteTest.exe'

$gArgs = '/nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:"' + $guardOut + '" "' + (Join-Path $PSScriptRoot 'CursorCommon.cs') + '" "' + (Join-Path $PSScriptRoot 'CursorGuardMain.cs') + '"'
$r = Invoke-Hidden $csc $gArgs $work
if ($r.Exit -ne 0) { $r.Out; $r.Err; throw 'Guard compile failed' }

$csNames = @('Program.cs', 'ActionAudio.cs', 'Menu.cs', 'PanelGuide.cs', 'TrayGesture.cs', 'ZOrderProof.cs', 'MenuSessionProof.cs', 'CursorCommon.cs', 'CursorGuardHost.cs', 'CursorProof.cs', 'GameGuard.cs', 'GameGuardProof.cs')
$srcJoined = ($csNames | ForEach-Object { '"' + (Join-Path $PSScriptRoot $_) + '"' }) -join ' '
$tArgs = '/nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:"' + $testOut + '" ' + $srcJoined
$soundArgs = ''
foreach ($clipName in 'meow0','meow1','meow2','meow3','meow4','meow5','pat','rub','drop','fall','roll','purr') {
  $clip = Join-Path $PSScriptRoot "sounds/$clipName.wav"
  $soundArgs += ' /resource:"' + $clip + '",Mote.' + $clipName + '.wav'
}
$r = Invoke-Hidden $csc ($tArgs + $soundArgs) $work
if ($r.Exit -ne 0) { $r.Out; $r.Err; throw 'Test host compile failed' }

# Fake game executable used by GameGuardProof on isolated desktops (never runs on real desktop).
$dummyArgs = '/nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:"' + (Join-Path $work 'cs2.exe') + '" "' + (Join-Path $PSScriptRoot 'tests\GameDummyWindow.cs') + '"'
$rd = Invoke-Hidden $csc $dummyArgs $work
if ($rd.Exit -ne 0) { $rd.Out; $rd.Err; throw 'GameDummyWindow compile failed' }

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'tests\proof-cat-input.png') -Destination $work -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'render.cjs') -Destination $work -Force
foreach ($sub in @('engine', 'assets')) {
  $subDest = Join-Path $work $sub
  New-Item -ItemType Directory -Force -Path $subDest | Out-Null
  foreach ($item in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $sub) -File) {
    Copy-Item -LiteralPath $item.FullName -Destination $subDest -Force
  }
}
# Provide blur.node / pixels.node from a fresh build via build.ps1 staging helper (compiled to work).
Push-Location $PSScriptRoot
try {
  $dllArgs = @('-d', 'node.def', '-l', (Join-Path $work 'libnode.a'))
  & dlltool @dllArgs
  if ($LASTEXITCODE -ne 0) { throw 'dlltool failed' }
  & gcc -shared -O3 -static-libgcc -o (Join-Path $work 'pixels.node') pixels.c (Join-Path $work 'libnode.a')
  if ($LASTEXITCODE -ne 0) { throw 'pixels.node compile failed' }
  & gcc -shared -O3 -ffp-contract=off -mavx2 -static-libgcc -o (Join-Path $work 'blur.node') blur.c (Join-Path $work 'libnode.a')
  if ($LASTEXITCODE -ne 0) { throw 'blur.node compile failed' }
} finally { Pop-Location }

foreach ($flag in @('--edge-check', '--self-test', '--laser-self-test', '--dot-proof', '--vol-proof')) {
  $rt = Invoke-Hidden $testOut $flag $work
  Write-Host "$flag exit=$($rt.Exit)"
  if ($rt.Exit -ne 0) { throw "$flag failed: $($rt.Out)`n$($rt.Err)" }
}

if (-not $SkipIsolatedDesktop) {
  Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class IsoDesktopRunnerMote {
 [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string lpszDesktop, string lpszDevice, IntPtr pDevmode, uint dwFlags, uint dwDesiredAccess, IntPtr lpsa);
 [DllImport("user32.dll", SetLastError=true)] static extern bool CloseDesktop(IntPtr hDesktop);
 [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string lpApplicationName, string lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);
 [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);
 [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr hObject);
 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
 public struct STARTUPINFO {
  public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
  public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
  public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
 }
 [StructLayout(LayoutKind.Sequential)] public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public uint dwProcessId, dwThreadId; }
 public static string RunOnIso(string desktopName, string exePath, string args, string cwd, int timeoutMs) {
  IntPtr hDesk = CreateDesktop(desktopName, null, IntPtr.Zero, 0, 0x01FF, IntPtr.Zero);
  if (hDesk == IntPtr.Zero) return "CreateDesktop failed err=" + Marshal.GetLastWin32Error();
  try {
   var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
   si.lpDesktop = desktopName;
   PROCESS_INFORMATION pi;
   string cmd = "\"" + exePath + "\"" + (string.IsNullOrEmpty(args) ? "" : " " + args);
   bool ok = CreateProcess(exePath, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, cwd, ref si, out pi);
   if (!ok) return "CreateProcess failed err=" + Marshal.GetLastWin32Error();
   try {
    uint wr = WaitForSingleObject(pi.hProcess, (uint)timeoutMs);
    if (wr != 0) { TerminateProcess(pi.hProcess, 99); WaitForSingleObject(pi.hProcess, 3000); return "TIMEOUT"; }
    uint code; GetExitCodeProcess(pi.hProcess, out code);
    return code == 0 ? "OK" : ("EXIT " + code);
   } finally { CloseHandle(pi.hProcess); CloseHandle(pi.hThread); }
  } finally { CloseDesktop(hDesk); }
 }
}
"@
  $stamp = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
  foreach ($case in @(
    @{ name = 'cursor-proof'; prefix = 'MoteCursorProof-'; flag = '--cursor-proof'; timeout = 120000 },
    @{ name = 'zorder-proof'; prefix = 'MotePanelZProof-'; flag = '--zorder-proof'; timeout = 90000 },
    @{ name = 'game-proof'; prefix = 'MoteGameProof-'; flag = '--game-proof'; timeout = 90000 },
    @{ name = 'menu-session-proof'; prefix = 'MoteMenuSessionProof-'; flag = '--menu-session-proof'; timeout = 120000 }
  )) {
    $deskName = $case.prefix + $stamp
    $res = [IsoDesktopRunnerMote]::RunOnIso($deskName, $testOut, $case.flag, $work, $case.timeout)
    Write-Host "$($case.flag) on isolated desktop -> $res"
    if ($res -ne 'OK') {
      $rep = Join-Path $work ($case.name + '.txt')
      if (Test-Path $rep) { Get-Content $rep -Raw }
      throw "Isolated proof $($case.name) failed: $res"
    }
  }
}

  $shake = Invoke-Hidden 'node' "`"$(Join-Path $PSScriptRoot 'tests\shake-proof.cjs')`"" $work
  Write-Host "shake-proof exit=$($shake.Exit)"
  if ($shake.Exit -ne 0) { throw "shake-proof failed: $($shake.Out)`n$($shake.Err)" }

  $effects = Invoke-Hidden 'node' "`"$(Join-Path $PSScriptRoot 'tests\action-audio-proof.cjs')`"" $work
  if ($effects.Exit -ne 0) { throw "action-audio-proof failed: $($effects.Out)`n$($effects.Err)" }
  $volMeow = Invoke-Hidden 'node' "`"$(Join-Path $PSScriptRoot 'tests\vol-meow-proof.cjs')`"" $work
  Write-Host "vol-meow-proof exit=$($volMeow.Exit) $($volMeow.Out.Trim())"
  if ($volMeow.Exit -ne 0) { throw "vol-meow-proof failed: $($volMeow.Out)`n$($volMeow.Err)" }

  # Full isolated end-to-end render proof in a simulated fresh-user environment (no NODE_PATH, no codex cache).
  # Only runs on an isolated hidden desktop (MoteIsoRender-*) with its own stop event and binDir logs.
  $renderDir = Join-Path $work 'render'
  if (Test-Path -LiteralPath $renderDir) { Remove-Item -LiteralPath $renderDir -Recurse -Force -ErrorAction SilentlyContinue }
  New-Item -ItemType Directory -Force -Path $renderDir | Out-Null
  foreach ($f in @('MoteCursorGuard.exe', 'render.cjs', 'pixels.node', 'blur.node', 'proof-cat-input.png')) {
    Copy-Item -LiteralPath (Join-Path $work $f) -Destination $renderDir -Force
  }
  foreach ($sub in @('engine', 'assets')) {
    $subDest = Join-Path $renderDir $sub
    New-Item -ItemType Directory -Force -Path $subDest | Out-Null
    foreach ($item in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $sub) -File) {
      Copy-Item -LiteralPath $item.FullName -Destination $subDest -Force
    }
  }
  # Portable layout check: runtime\node.exe and local node_modules next to exe (no NODE_PATH, fake USERPROFILE).
  $rtDir = Join-Path $renderDir 'runtime'
  New-Item -ItemType Directory -Force -Path $rtDir | Out-Null
  $nodeSrc = (Get-Command node.exe).Source
  Copy-Item -LiteralPath $nodeSrc -Destination (Join-Path $rtDir 'node.exe') -Force
  $nmSrc = Join-Path $PSScriptRoot 'node_modules'
  $nmDest = Join-Path $renderDir 'node_modules'
  try {
    New-Item -ItemType Junction -Path $nmDest -Target $nmSrc | Out-Null
  } catch {
    Copy-Item -LiteralPath $nmSrc -Destination $nmDest -Recurse -Force
  }
  $renderExe = Join-Path $renderDir 'MoteRenderProof.exe'
  $rSrc = $srcJoined + ' "' + (Join-Path $PSScriptRoot 'tests\IsoRenderEntry.cs') + '"'
  $rArgs = '/nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /main:IsoRenderEntry /out:"' + $renderExe + '" ' + $rSrc
  $rc = Invoke-Hidden $csc ($rArgs + $soundArgs) $renderDir
  if ($rc.Exit -ne 0) { $rc.Out; $rc.Err; throw 'IsoRenderEntry compile failed' }

  Add-Type -Path (Join-Path $PSScriptRoot 'tests\IsoRenderDesktopRunner.cs')
  $fakeUser = Join-Path $env:TEMP ('mote-fake-profile-' + $stamp)
  New-Item -ItemType Directory -Force -Path $fakeUser | Out-Null
  $rDesk = 'MoteIsoRender-' + $stamp
  [uint32]$renderPid = 0
  $rRes = [IsoRenderDesktopRunner]::RunRender($rDesk, $renderExe, $renderDir, $fakeUser, 2, "Local\MoteIsoRenderExternalStop-$stamp", [ref]$renderPid)
  Write-Host "IsoRender environment run -> $rRes (pid=$renderPid)"
  if ($rRes -ne 'CleanExit') { throw "IsoRender process did not exit cleanly: $rRes" }

  $statePath = Join-Path $renderDir 'iso-render-state.txt'
  if (-not (Test-Path $statePath)) {
    foreach ($p in @((Join-Path $renderDir 'iso-data\error.txt'), (Join-Path $renderDir 'iso-data\worker-errors.txt'))) {
      if (Test-Path $p) { Get-Content $p -Raw }
    }
    throw 'IsoRender did not write iso-render-state.txt'
  }
  $state = Get-Content $statePath -Raw
  Write-Host "IsoRender final state:`n$state"
  if ($state -notmatch 'reason=ok' -or $state -notmatch 'ready=True' -or $state -notmatch 'catWindowVisible=True') {
    throw "IsoRender renderer/cat not ready: $state"
  }
  if ($state -notmatch 'soundMenu=4-independent-opt-in' -or $state -notmatch '(?m)^meowQueued=0\s*$') { throw "IsoRender muted meow failed: $state" }
  if ($state -notmatch '(?m)^acknowledged=1\s*$' -or $state -notmatch 'visibleMeows=[1-9]') { throw "IsoRender did not confirm a painted meow: $state" }
  $fm = [regex]::Match($state, 'frames=(\d+)')
  if (-not $fm.Success -or [int]$fm.Groups[1].Value -lt 30) { throw "IsoRender rendered too few frames: $state" }
  if ($state -notmatch 'exited=False') { throw "IsoRender renderer child exited prematurely: $state" }
  $expectedNode = Join-Path $renderDir 'runtime\node.exe'
  if ($state -notmatch ('nodeExeUsed=' + [regex]::Escape($expectedNode))) { throw "IsoRender did not use portable runtime\node.exe: $state" }

  # Verify the saved native cat PNG really contains rendered non-transparent cat pixels.
  Add-Type -AssemblyName System.Drawing
  $pngPath = (Join-Path $renderDir 'iso-data\native-cat.png')
  if (-not (Test-Path $pngPath)) { throw 'native-cat.png missing' }
  $bmp = [System.Drawing.Bitmap]::FromFile($pngPath)
  try {
    $opaque = 0
    for ($yy = 0; $yy -lt $bmp.Height; $yy += 2) {
      for ($xx = 0; $xx -lt $bmp.Width; $xx += 2) {
        if ($bmp.GetPixel($xx, $yy).A -gt 20) { $opaque++ }
      }
    }
    Write-Host "IsoRender native-cat.png sampled opaque pixels=$opaque ($($bmp.Width)x$($bmp.Height))"
    if ($opaque -lt 80) { throw "IsoRender rendered cat bitmap appears blank (opaque=$opaque)" }
  } finally { $bmp.Dispose() }

  foreach ($p in @((Join-Path $renderDir 'iso-data\error.txt'), (Join-Path $renderDir 'iso-data\worker-errors.txt'))) {
    if (Test-Path $p) { throw "IsoRender unexpected error log $p : $(Get-Content $p -Raw)" }
  }

  Start-Sleep -Seconds 3
  $orphans = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($renderDir, [StringComparison]::OrdinalIgnoreCase) })
  if ($orphans.Count -gt 0) {
    $orphans | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    throw "IsoRender left $($orphans.Count) child process(es) running after clean exit"
  }
  Write-Host 'IsoRender full-environment render + clean teardown PASS.'

$left = @(Get-Process -Name 'MoteTest' -ErrorAction SilentlyContinue)
if ($left.Count -gt 0) { throw "$($left.Count) MoteTest process(es) left running" }
$leftGuards = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($work, [StringComparison]::OrdinalIgnoreCase) })
if ($leftGuards.Count -gt 0) {
  $leftGuards | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  throw "$($leftGuards.Count) test process(es) from out-tests still running after tests"
}

Write-Host 'ALL DESKTOP TESTS PASSED.'

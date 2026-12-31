param(
  [string]$OutDir = '',
  [string]$SignThumbprint = ''
)
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutDir)) {
  $OutDir = Join-Path $PSScriptRoot 'out'
}
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

function Invoke-Tool([string]$File, [string[]]$Arguments, [string]$WorkDir) {
  Push-Location $WorkDir
  try {
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File failed with exit code $LASTEXITCODE" }
  } finally {
    Pop-Location
  }
}

$nodeVer = (& node --version 2>$null)
if ($LASTEXITCODE -ne 0 -or $nodeVer -notmatch '^v22\.') {
  throw 'Node.js 22 x64 is required on PATH (or run with Node 22).'
}

$canvasPkg = Join-Path $PSScriptRoot 'node_modules\@napi-rs\canvas\package.json'
if (-not (Test-Path -LiteralPath $canvasPkg)) {
  Write-Host 'Local @napi-rs/canvas not found in desktop/node_modules; run "npm ci" or "npm install" in desktop/ for portable setups.'
}

# 1. Native Skia/pixel kernels (pixels.node is required for shared-memory upload; blur.node is optional AVX2).
Push-Location $PSScriptRoot
try {
  if ((& gcc -dumpmachine) -notmatch 'x86_64-w64-mingw32') {
    throw 'x86_64 MinGW-w64 gcc and dlltool are required on PATH to build pixels.node and blur.node.'
  }
  Invoke-Tool 'dlltool' @('-d', 'node.def', '-l', (Join-Path $OutDir 'libnode.a')) $PSScriptRoot
  Invoke-Tool 'gcc' @('-shared', '-O3', '-static-libgcc', '-o', (Join-Path $OutDir 'pixels.node'), 'pixels.c', (Join-Path $OutDir 'libnode.a')) $PSScriptRoot
  Invoke-Tool 'gcc' @('-shared', '-O3', '-ffp-contract=off', '-mavx2', '-static-libgcc', '-o', (Join-Path $OutDir 'blur.node'), 'blur.c', (Join-Path $OutDir 'libnode.a')) $PSScriptRoot
  Remove-Item -LiteralPath (Join-Path $OutDir 'libnode.a') -Force -ErrorAction SilentlyContinue
} finally {
  Pop-Location
}

# 2. Stage runtime files.
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'render.cjs') -Destination $OutDir -Force
foreach ($sub in @('engine', 'assets')) {
  $dstSub = Join-Path $OutDir $sub
  New-Item -ItemType Directory -Force -Path $dstSub | Out-Null
  Copy-Item -Path (Join-Path $PSScriptRoot "$sub\*") -Destination $dstSub -Force
}

# 3. Compile C# WinExe hosts (C# 5 compiler bundled with .NET Framework 4.8).
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$guardOut = Join-Path $OutDir 'MoteCursorGuard.exe'
$appOut = Join-Path $OutDir 'MoteDesktopCandidateV5MenuFix.exe'

# Guard must NOT have uiAccess manifest (it manages system cursors and is spawned by the UIAccess host).
Invoke-Tool $csc @(
  '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
  "/out:$guardOut",
  (Join-Path $PSScriptRoot 'CursorCommon.cs'),
  (Join-Path $PSScriptRoot 'CursorGuardMain.cs')
) $OutDir

$csNames = @('Program.cs', 'ActionAudio.cs', 'Menu.cs', 'PanelGuide.cs', 'TrayGesture.cs', 'ZOrderProof.cs', 'MenuSessionProof.cs', 'CursorCommon.cs', 'CursorGuardHost.cs', 'CursorProof.cs', 'GameGuard.cs', 'GameGuardProof.cs')
$appArgs = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001', "/out:$appOut")
$appArgs += "/win32icon:" + (Join-Path $PSScriptRoot 'assets\mote-tray.ico')
$appArgs += "/win32manifest:" + (Join-Path $PSScriptRoot 'mote-uiaccess.manifest')
foreach ($clipName in 'meow0','meow1','meow2','meow3','meow4','meow5','pat','rub','drop','fall','roll','purr') {
  $clip = Join-Path $PSScriptRoot "sounds/$clipName.wav"
  $appArgs += "/resource:$clip,Mote.$clipName.wav"
}
foreach ($n in $csNames) { $appArgs += (Join-Path $PSScriptRoot $n) }
Invoke-Tool $csc $appArgs $OutDir

if (-not [string]::IsNullOrWhiteSpace($SignThumbprint)) {
  $signtool = 'C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe'
  if (-not (Test-Path -LiteralPath $signtool)) { throw "signtool.exe not found at $signtool" }
  Invoke-Tool $signtool @('sign', '/fd', 'sha256', '/sha1', $SignThumbprint, $guardOut) $OutDir
  Invoke-Tool $signtool @('sign', '/fd', 'sha256', '/sha1', $SignThumbprint, $appOut) $OutDir
  Invoke-Tool $signtool @('verify', '/pa', $appOut) $OutDir
} else {
  Write-Host 'NOTE: Built unsigned. Windows only honors uiAccess=true when the exe is signed by a trusted CA AND located in a secure folder such as Program Files.'
}

Write-Host "Build complete: $OutDir"

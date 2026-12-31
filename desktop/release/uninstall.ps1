param(
  [string]$InstallDir = '',
  [switch]$KeepCertificate,
  [switch]$Quiet
)
$ErrorActionPreference = 'Stop'

function Test-IsAdmin {
  $id = [Security.Principal.WindowsIdentity]::GetCurrent()
  $p = New-Object Security.Principal.WindowsPrincipal($id)
  return $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-IsAdmin)) {
  $psArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"{0}"' -f $PSCommandPath))
  if (-not [string]::IsNullOrWhiteSpace($InstallDir)) { $psArgs += @('-InstallDir', ('"{0}"' -f $InstallDir)) }
  if ($KeepCertificate) { $psArgs += '-KeepCertificate' }
  if ($Quiet) { $psArgs += '-Quiet' }
  Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $psArgs
  exit 0
}

$rootScript = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($InstallDir)) { $InstallDir = Join-Path $env:ProgramFiles 'Mote' }
$InstallDir = [System.IO.Path]::GetFullPath($InstallDir)
if ((Split-Path $InstallDir -Leaf) -notmatch 'Mote') { throw "Refusing to remove non-Mote folder: $InstallDir" }

# Graceful stop: signal shared stop event -> cursor guard restores original cursors before exiting.
try { $ev = [System.Threading.EventWaitHandle]::OpenExisting('Local\MoteDesktopCandidateV5MenuFixStop'); $ev.Set(); $ev.Dispose() } catch {}
$deadline = (Get-Date).AddSeconds(6)
do {
  Start-Sleep -Milliseconds 200
  $alive = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($InstallDir + '\', [StringComparison]::OrdinalIgnoreCase) })
} while ($alive.Count -gt 0 -and (Get-Date) -lt $deadline)
foreach ($p in $alive) {
  try { Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue } catch {}
}
$guardExe = Join-Path $InstallDir 'MoteCursorGuard.exe'
if (Test-Path -LiteralPath $guardExe) { try { & $guardExe --restore-now 2>&1 | Out-Null } catch {} }
Start-Sleep -Milliseconds 400

# Remove exact shortcuts recorded by installer
$meta = $null
$metaPath = Join-Path $InstallDir 'install-meta.json'
if (Test-Path -LiteralPath $metaPath) {
  try {
    $meta = Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json
    foreach ($lnk in @($meta.shortcuts)) {
      if ($lnk -and ($lnk.EndsWith('.lnk')) -and ([System.IO.Path]::GetFileName($lnk) -eq 'Mote.lnk') -and (Test-Path -LiteralPath $lnk)) {
        Remove-Item -LiteralPath $lnk -Force -ErrorAction SilentlyContinue
      }
    }
  } catch {}
}

if (Test-Path -LiteralPath $InstallDir) {
  Remove-Item -LiteralPath $InstallDir -Recurse -Force -ErrorAction SilentlyContinue
}

if (-not $KeepCertificate) {
  $thumb = ''
  if (Test-Path -LiteralPath (Join-Path $rootScript 'Mote-CodeSign.cer')) {
    try { $thumb = (New-Object System.Security.Cryptography.X509Certificates.X509Certificate2((Join-Path $rootScript 'Mote-CodeSign.cer'))).Thumbprint } catch {}
  } elseif ($meta -and $meta.certThumbprint) { $thumb = $meta.certThumbprint }
  if ($thumb) {
    foreach ($store in @('Cert:\LocalMachine\TrustedPublisher', 'Cert:\LocalMachine\Root')) {
      if (Test-Path "$store\$thumb") { try { Remove-Item "$store\$thumb" -Force -ErrorAction SilentlyContinue } catch {} }
    }
  }
}

Write-Host ''
Write-Host 'Mote 已卸载（程序、快捷方式与光标守护已清理）。个人设置目录 %LOCALAPPDATA%\Mote 如不需要可手动删除。'

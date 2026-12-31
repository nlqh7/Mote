param(
  [string]$InstallDir = '',
  [switch]$SkipShortcuts,
  [switch]$NoStartupShortcut,
  [switch]$NoLaunch,
  [switch]$SkipStop,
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
  if ($SkipShortcuts) { $psArgs += '-SkipShortcuts' }
  if ($NoStartupShortcut) { $psArgs += '-NoStartupShortcut' }
  if ($NoLaunch) { $psArgs += '-NoLaunch' }
  if ($SkipStop) { $psArgs += '-SkipStop' }
  if ($Quiet) { $psArgs += '-Quiet' }
  Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $psArgs
  exit 0
}

$rootScript = $PSScriptRoot
$payloadDir = Join-Path $rootScript 'payload'
if (-not (Test-Path -LiteralPath (Join-Path $payloadDir 'Mote.exe'))) { throw 'Package incomplete: payload\Mote.exe missing. Please extract the whole zip first.' }
if ([string]::IsNullOrWhiteSpace($InstallDir)) { $InstallDir = Join-Path $env:ProgramFiles 'Mote' }
$InstallDir = [System.IO.Path]::GetFullPath($InstallDir)

# 1. Trust bundled public signing certificate (only public key .cer is shipped; private key never leaves publisher).
$cerPath = Join-Path $rootScript 'Mote-CodeSign.cer'
if (-not (Test-Path -LiteralPath $cerPath)) { throw 'Mote-CodeSign.cer missing next to install.ps1.' }
$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($cerPath)
$thumb = $cert.Thumbprint
if (-not (Test-Path "Cert:\LocalMachine\Root\$thumb")) {
  Import-Certificate -FilePath $cerPath -CertStoreLocation 'Cert:\LocalMachine\Root' | Out-Null
}
if (-not (Test-Path "Cert:\LocalMachine\TrustedPublisher\$thumb")) {
  Import-Certificate -FilePath $cerPath -CertStoreLocation 'Cert:\LocalMachine\TrustedPublisher' | Out-Null
}
if (-not (Test-Path "Cert:\LocalMachine\Root\$thumb")) { throw 'Certificate import into LocalMachine\Root failed.' }

# 2. Stop a previous running instance of THIS install folder cleanly (and let cursor guard restore system cursors).
if (-not $SkipStop) {
  try { $ev = [System.Threading.EventWaitHandle]::OpenExisting('Local\MoteDesktopCandidateV5MenuFixStop'); $ev.Set(); $ev.Dispose() } catch {}
  $deadline = (Get-Date).AddSeconds(6)
  do {
    Start-Sleep -Milliseconds 200
    $alive = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($InstallDir + '\', [StringComparison]::OrdinalIgnoreCase) })
  } while ($alive.Count -gt 0 -and (Get-Date) -lt $deadline)
  foreach ($p in $alive) {
    try { Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue } catch {}
  }
  Start-Sleep -Milliseconds 300
  # Extra safety: reload user cursor scheme so native pointer is guaranteed visible before replacing files.
  $guardExe = Join-Path $InstallDir 'MoteCursorGuard.exe'
  if (Test-Path -LiteralPath $guardExe) { try { & $guardExe --restore-now 2>&1 | Out-Null } catch {} }
}

# 3. Copy payload (user settings live separately in %LOCALAPPDATA%\Mote and are never touched).
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Path (Join-Path $payloadDir '*') -Destination $InstallDir -Recurse -Force

# 4. Shortcuts
$exePath = Join-Path $InstallDir 'Mote.exe'
$icoPath = Join-Path $InstallDir 'assets\mote-tray.ico'
$shortcutPaths = New-Object System.Collections.Generic.List[string]
if (-not $SkipShortcuts) {
  $ws = New-Object -ComObject WScript.Shell
  $startMenuDir = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs'
  $lnk1 = Join-Path $startMenuDir 'Mote.lnk'
  $s1 = $ws.CreateShortcut($lnk1); $s1.TargetPath = $exePath; $s1.WorkingDirectory = $InstallDir; $s1.IconLocation = $icoPath; $s1.Description = 'Mote cursor companion'; $s1.Save()
  $shortcutPaths.Add($lnk1)

  $deskDir = [Environment]::GetFolderPath('Desktop')
  $lnk2 = Join-Path $deskDir 'Mote.lnk'
  $s2 = $ws.CreateShortcut($lnk2); $s2.TargetPath = $exePath; $s2.WorkingDirectory = $InstallDir; $s2.IconLocation = $icoPath; $s2.Description = 'Mote cursor companion'; $s2.Save()
  $shortcutPaths.Add($lnk2)

  if (-not $NoStartupShortcut) {
    $startupDir = [Environment]::GetFolderPath('Startup')
    $lnk3 = Join-Path $startupDir 'Mote.lnk'
    $s3 = $ws.CreateShortcut($lnk3); $s3.TargetPath = $exePath; $s3.WorkingDirectory = $InstallDir; $s3.IconLocation = $icoPath; $s3.Description = 'Mote cursor companion'; $s3.Save()
    $shortcutPaths.Add($lnk3)
  }
}

$meta = @{
  installDir = $InstallDir
  certThumbprint = $thumb
  shortcuts = $shortcutPaths.ToArray()
  installedAt = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
}
$meta | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $InstallDir 'install-meta.json') -Encoding UTF8

# 5. Launch via Explorer ShellExecute (medium integrity, non-elevated) so uiAccess is honored.
if (-not $NoLaunch) {
  Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList ('"' + $exePath + '"')
}

Write-Host ''
Write-Host 'Mote 安装完成！'
Write-Host "安装位置: $InstallDir"
if (-not $NoLaunch) { Write-Host '小猫咪已经出现在桌面上了。默认使用「猫咪 + 红点」；打游戏时它会自动隐藏并恢复系统原鼠标。' }

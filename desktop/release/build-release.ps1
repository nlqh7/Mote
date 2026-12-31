param(
  [string]$Version = '0.6.0',
  [string]$SignThumbprint = '236C455AE0562B183E447EB441553934D0649DAC',
  [string]$OutDir = ''
)
$ErrorActionPreference = 'Stop'
# Pure ASCII script for Windows PowerShell 5.1 compatibility.

if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path (Split-Path $PSScriptRoot -Parent) 'dist' }
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$desktopRoot = Split-Path $PSScriptRoot -Parent
$buildOut = Join-Path $OutDir '_build-out'
Write-Host "== Building signed desktop binaries =="
& (Join-Path $desktopRoot 'build.ps1') -OutDir $buildOut -SignThumbprint $SignThumbprint

$stageRoot = Join-Path $OutDir 'stage'
$pkgRoot = Join-Path $stageRoot 'Mote'
$payload = Join-Path $pkgRoot 'payload'
New-Item -ItemType Directory -Force -Path $payload | Out-Null

# Main executable gets clean public name Mote.exe (PE signature remains valid after rename).
Copy-Item -LiteralPath (Join-Path $buildOut 'MoteDesktopCandidateV5MenuFix.exe') -Destination (Join-Path $payload 'Mote.exe') -Force
foreach ($f in @('MoteCursorGuard.exe', 'render.cjs', 'pixels.node', 'blur.node')) {
  Copy-Item -LiteralPath (Join-Path $buildOut $f) -Destination (Join-Path $payload $f) -Force
}
foreach ($sub in @('engine', 'assets')) {
  $d = Join-Path $payload $sub
  New-Item -ItemType Directory -Force -Path $d | Out-Null
  foreach ($item in Get-ChildItem -LiteralPath (Join-Path $desktopRoot $sub) -File) {
    Copy-Item -LiteralPath $item.FullName -Destination (Join-Path $d $item.Name) -Force
  }
}

# Bundled official Node 22 runtime (self-contained; end users do not need Node installed).
$rtDir = Join-Path $payload 'runtime'
New-Item -ItemType Directory -Force -Path $rtDir | Out-Null
$sysNode = Join-Path $env:ProgramFiles 'nodejs\node.exe'
if (-not (Test-Path -LiteralPath $sysNode)) { $sysNode = (Get-Command node.exe).Source }
$nodeInfo = (Get-Item -LiteralPath $sysNode).VersionInfo
if ($nodeInfo.ProductVersion -notlike '22.*') { throw "Expected Node 22 runtime, got $($nodeInfo.ProductVersion) at $sysNode" }
Copy-Item -LiteralPath $sysNode -Destination (Join-Path $rtDir 'node.exe') -Force
Write-Host "Bundled Node runtime: $sysNode ($($nodeInfo.ProductVersion))"

# Only @napi-rs/canvas JS glue and its Windows x64 native backend (zero extra packages).
$nmSrcRoot = Join-Path $desktopRoot 'node_modules\@napi-rs'
foreach ($pkg in @('canvas', 'canvas-win32-x64-msvc')) {
  $srcP = Join-Path $nmSrcRoot $pkg
  if (-not (Test-Path -LiteralPath $srcP)) { throw "Missing $srcP - run npm install in desktop/ first." }
  $dstP = Join-Path $payload ("node_modules\@napi-rs\" + $pkg)
  New-Item -ItemType Directory -Force -Path $dstP | Out-Null
  Copy-Item -Path (Join-Path $srcP '*') -Destination $dstP -Recurse -Force
}

# Export public-only signing certificate (.cer DER). Never export private key into release.
$cert = Get-Item ("Cert:\CurrentUser\My\" + $SignThumbprint) -ErrorAction SilentlyContinue
if (-not $cert -or -not $cert.HasPrivateKey) { throw "Signing certificate with private key not found in CurrentUser\My: $SignThumbprint" }
$cerOut = Join-Path $pkgRoot 'Mote-CodeSign.cer'
Export-Certificate -Cert $cert -FilePath $cerOut -Type CERT -Force | Out-Null
Write-Host "Exported public-only cert: $cerOut (thumbprint $SignThumbprint)"

$utf8Bom = New-Object System.Text.UTF8Encoding($true)
foreach ($f in @('install.ps1', 'uninstall.ps1', 'README-user-guide.txt')) {
  $txt = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot $f), [System.Text.Encoding]::UTF8)
  [System.IO.File]::WriteAllText((Join-Path $pkgRoot $f), $txt, $utf8Bom)
}
foreach ($f in @('安装 Mote.cmd', '卸载 Mote.cmd')) {
  $txt = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot $f), [System.Text.Encoding]::UTF8)
  [System.IO.File]::WriteAllText((Join-Path $pkgRoot $f), $txt, [System.Text.Encoding]::ASCII)
}

# Signature verification on staged executables.
foreach ($exe in @((Join-Path $payload 'Mote.exe'), (Join-Path $payload 'MoteCursorGuard.exe'))) {
  $sig = Get-AuthenticodeSignature -FilePath $exe
  if ($sig.Status.ToString() -ne 'Valid') { throw "Signature invalid on $exe : $($sig.Status)" }
  Write-Host "Signature OK: $(Split-Path $exe -Leaf) ($($sig.SignerCertificate.Subject))"
}

# Guard against accidentally bundling private keys or source files at top level.
if (@(Get-ChildItem -LiteralPath $pkgRoot -Recurse -Include '*.pfx', '*.p12' -File).Count -gt 0) {
  throw 'Refusing to build package containing private key files.'
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipName = "Mote-Desktop-$Version-win-x64.zip"
$zipPath = Join-Path $OutDir $zipName
Write-Host "Compressing -> $zipPath"
# Include Mote/ as top-level folder inside the zip (not the staging directory name).
[System.IO.Compression.ZipFile]::CreateFromDirectory($pkgRoot, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $true)

$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$shaFile = Join-Path $OutDir ($zipName + '.sha256')
"$hash  $zipName" | Set-Content -LiteralPath $shaFile -Encoding ASCII

# Clean internal build/stage directories so OutDir contains only final artifacts.
Remove-Item -LiteralPath $buildOut -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $stageRoot -Recurse -Force -ErrorAction SilentlyContinue

$sizeMb = [Math]::Round((Get-Item -LiteralPath $zipPath).Length / 1MB, 2)
Write-Host ''
Write-Host "Release zip ready: $zipPath ($sizeMb MB)"
Write-Host "SHA256: $hash"

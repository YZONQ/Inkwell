$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$running = Get-Process -Name Inkwell -ErrorAction SilentlyContinue
if ($running) { throw "Inkwell is running. Close it before building." }

$icon = Join-Path $root 'assets\app.ico'
if (-not (Test-Path $icon)) { & (Join-Path $PSScriptRoot 'make-icon.ps1') }

$stage = Join-Path $PSScriptRoot 'stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null

$stageExe = Join-Path $stage 'Inkwell.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /debug- `
    "/out:$stageExe" `
    "/win32icon:$icon" `
    "/win32manifest:$(Join-Path $root 'src\app.manifest')" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    (Join-Path $root 'src\Inkwell.cs')

if ($LASTEXITCODE -ne 0) { throw "Build failed ($LASTEXITCODE)" }

$exe = Join-Path $root 'Inkwell.exe'
Copy-Item $stageExe $exe -Force
Copy-Item $stageExe ($exe + '.orig') -Force

# One-file installer with the clean build embedded.
$setup = Join-Path $root 'InkwellSetup.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /debug- `
    "/out:$setup" `
    "/win32icon:$icon" `
    "/win32manifest:$(Join-Path $root 'installer\setup.manifest')" `
    "/resource:$stageExe,Inkwell.exe" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    (Join-Path $root 'installer\Setup.cs')

if ($LASTEXITCODE -ne 0) { throw "Setup build failed ($LASTEXITCODE)" }

# Shareable copies.
$dist = Join-Path $root 'dist'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist | Out-Null
Copy-Item $setup (Join-Path $dist 'InkwellSetup.exe') -Force
Copy-Item (Join-Path $root 'README.md') (Join-Path $dist 'README.md') -Force

$portable = Join-Path $dist 'portable'
New-Item -ItemType Directory -Path $portable | Out-Null
Copy-Item $stageExe (Join-Path $portable 'Inkwell.exe') -Force
Copy-Item (Join-Path $root 'README.md') (Join-Path $portable 'README.md') -Force
Compress-Archive -Path (Join-Path $portable '*') -DestinationPath (Join-Path $dist 'Inkwell-portable.zip') -Force
Remove-Item $portable -Recurse -Force

Write-Host "Built $exe"
Write-Host "Built $setup"
Write-Host "Shareable: $dist\InkwellSetup.exe"
Write-Host "Portable:  $dist\Inkwell-portable.zip"

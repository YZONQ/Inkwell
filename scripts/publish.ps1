# Build Inkwell, commit every change and push it to GitHub.
# The GitHub Actions workflow then builds the installer and refreshes the
# "latest" release automatically.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $env:Path = "$env:Path;C:\Program Files\Git\cmd;C:\Program Files\GitHub CLI"

    powershell -ExecutionPolicy Bypass -File (Join-Path $root 'build\build.ps1')

    git add -A
    $changes = git status --porcelain
    if ($changes) {
        $stamp = Get-Date -Format 'yyyy-MM-dd HH:mm'
        git commit -m "Update Inkwell $stamp"
    } else {
        Write-Host "No changes to commit."
    }

    git push origin HEAD
    Write-Host "Pushed. GitHub Actions will publish the new installer to the latest release."
}
finally {
    Pop-Location
}

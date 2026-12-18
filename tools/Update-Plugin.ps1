# Updates the AsetekButtonLeds SimHub plugin from GitHub and starts SimHub again.
# Started by the plugin's "Update now" button (as administrator, because SimHub is in Program Files).
# Can also be run by hand:
#   powershell -ExecutionPolicy Bypass -File tools\Update-Plugin.ps1 -RepoDir <repo> -SimHubExe <SimHubWPF.exe>

param(
    [Parameter(Mandatory = $true)] [string] $RepoDir,      # git clone of the plugin (folder with .git)
    [Parameter(Mandatory = $true)] [string] $SimHubExe,    # full path of SimHub's program
    [int]    $SimHubPid = 0,                               # SimHub process to wait for (0 = don't wait)
    [string] $LogFile = (Join-Path $env:TEMP "AsetekButtonLeds-update.log")
)

# "Continue": in Windows PowerShell 5.1, "Stop" would abort on the progress messages git writes to stderr.
$ErrorActionPreference = "Continue"
$Host.UI.RawUI.WindowTitle = "Asetek Button LEDs - update"
Remove-Item $LogFile -ErrorAction SilentlyContinue

function Say([string] $text, [string] $color = "Gray") {
    Write-Host $text -ForegroundColor $color
    Add-Content -Path $LogFile -Value $text
}

function Start-SimHub {
    # Started through Explorer, so SimHub runs as the normal user and not as administrator.
    if (Test-Path $SimHubExe) {
        Say "Starting SimHub again."
        Start-Process explorer.exe -ArgumentList "`"$SimHubExe`""
    }
}

$ok = $false
try {
    Say "Asetek Button LEDs update - $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" "Cyan"
    $simHubDir = Split-Path $SimHubExe -Parent

    # 1. Wait until SimHub is closed (its plugin DLL can't be replaced while it runs).
    if ($SimHubPid -gt 0) {
        Say "Waiting for SimHub to close..."
        $p = Get-Process -Id $SimHubPid -ErrorAction SilentlyContinue
        if ($p -and -not $p.WaitForExit(60000)) {
            Say "SimHub did not close within 60 s, stopping it." "Yellow"
            Stop-Process -Id $SimHubPid -Force
            Start-Sleep -Seconds 2
        }
    }

    # 2. Get the latest version.
    foreach ($tool in "git", "dotnet") {
        if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is not installed (or not on PATH)." }
    }
    Set-Location $RepoDir -ErrorAction Stop
    $before = (git rev-parse --short HEAD).Trim()
    Say "Getting the latest version from GitHub (current: $before)..."
    git pull --ff-only 2>&1 | ForEach-Object { Say "  $_" }
    if ($LASTEXITCODE -ne 0) { throw "git pull failed. Local changes in $RepoDir? Commit or undo them, then try again." }
    $after = (git rev-parse --short HEAD).Trim()
    Say "Version: $before -> $after"

    # 3. Build; the Release build copies the plugin (and the RaceHub patcher) into SimHub.
    Say "Building..."
    Set-Location (Join-Path $RepoDir "src") -ErrorAction Stop
    dotnet build -c Release -nologo -v:minimal "-p:SimHubPath=$simHubDir" 2>&1 | ForEach-Object { Say "  $_" }
    if ($LASTEXITCODE -ne 0) { throw "The build failed (see above)." }

    # 4. Check that the new DLL really arrived in SimHub's folder.
    $built = Join-Path $RepoDir "src\bin\Release\net48\AsetekButtonLeds.dll"
    $installed = Join-Path $simHubDir "AsetekButtonLeds.dll"
    if ((Get-FileHash $built).Hash -ne (Get-FileHash $installed).Hash) {
        Copy-Item $built $installed -Force
    }
    if ((Get-FileHash $built).Hash -ne (Get-FileHash $installed).Hash) { throw "Could not copy the plugin into $simHubDir." }

    Say "RESULT: OK $after" "Green"
    $ok = $true
}
catch {
    Say "RESULT: FAILED $($_.Exception.Message)" "Red"
}

Start-SimHub
if (-not $ok) {
    Write-Host ""
    Read-Host "The update failed, SimHub keeps the previous version. Press Enter to close this window"
}
else {
    Start-Sleep -Seconds 3
}

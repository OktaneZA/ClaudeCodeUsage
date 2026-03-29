#Requires -Version 5.1
<#
.SYNOPSIS
    One-command installer for UsageMonitor.
    Clones the repo, installs dependencies, builds, and runs.

.DESCRIPTION
    1. Checks for (and installs if missing) .NET 10 SDK
    2. Checks for (and installs if missing) Git
    3. Clones the repo to a local directory
    4. Publishes a self-contained single-file exe
    5. Creates a desktop shortcut (optional)
    6. Launches the app

.PARAMETER RepoUrl
    GitHub repo URL. Defaults to the project repo.

.PARAMETER InstallDir
    Where to install. Defaults to %LocalAppData%\UsageMonitor.

.PARAMETER NoShortcut
    Skip creating a desktop shortcut.

.PARAMETER NoLaunch
    Skip launching the app after install.

.EXAMPLE
    irm https://raw.githubusercontent.com/YOUR-USERNAME/UsageMonitor/main/setup.ps1 | iex
    .\setup.ps1
    .\setup.ps1 -InstallDir "C:\Tools\UsageMonitor"
#>
param(
    [string] $RepoUrl    = 'https://github.com/OktaneZA/ClaudeCodeUsage.git',
    [string] $InstallDir = (Join-Path $env:LOCALAPPDATA 'UsageMonitor'),
    [switch] $NoShortcut,
    [switch] $NoLaunch
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-Step([string]$msg) {
    Write-Host "`n==> $msg" -ForegroundColor Cyan
}

function Test-Command([string]$cmd) {
    return [bool](Get-Command $cmd -ErrorAction SilentlyContinue)
}

# ─────────────────────────────────────────────────────────────────────────────
# Step 1 — Check / install Git
# ─────────────────────────────────────────────────────────────────────────────
Write-Step "Checking for Git"

if (Test-Command 'git') {
    Write-Host "  Found: $(git --version)"
} else {
    Write-Host "  Git not found. Installing via winget..."
    if (-not (Test-Command 'winget')) {
        Write-Error "Neither git nor winget found. Install Git manually from https://git-scm.com/download/win"
        exit 1
    }
    winget install --id Git.Git -e --accept-source-agreements --accept-package-agreements
    # Refresh PATH
    $env:Path = [System.Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' +
                [System.Environment]::GetEnvironmentVariable('Path', 'User')
    if (-not (Test-Command 'git')) {
        Write-Error "Git installed but not on PATH. Restart your terminal and run this script again."
        exit 1
    }
    Write-Host "  Installed: $(git --version)"
}

# ─────────────────────────────────────────────────────────────────────────────
# Step 2 — Check / install .NET 10 SDK
# ─────────────────────────────────────────────────────────────────────────────
Write-Step "Checking for .NET 10 SDK"

$dotnetExe = $null

# Check common locations
foreach ($candidate in @(
    (Get-Command 'dotnet' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    "$env:ProgramFiles\dotnet\dotnet.exe",
    "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
)) {
    if ($candidate -and (Test-Path $candidate)) {
        $ver = & $candidate --version 2>$null
        if ($ver -and $ver.StartsWith('10.')) {
            $dotnetExe = $candidate
            break
        }
    }
}

if ($dotnetExe) {
    Write-Host "  Found: $dotnetExe ($(& $dotnetExe --version))"
} else {
    Write-Host "  .NET 10 SDK not found. Installing..."

    $installScript = Join-Path $env:TEMP 'dotnet-install.ps1'
    Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installScript -UseBasicParsing
    & $installScript -Channel 10.0 -InstallDir "$env:LOCALAPPDATA\Microsoft\dotnet"

    $dotnetExe = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
    if (-not (Test-Path $dotnetExe)) {
        Write-Error ".NET 10 SDK installation failed. Install manually from https://dotnet.microsoft.com/download/dotnet/10.0"
        exit 1
    }

    # Add to current session PATH
    $dotnetDir = Split-Path $dotnetExe
    if ($env:Path -notlike "*$dotnetDir*") {
        $env:Path = "$dotnetDir;$env:Path"
    }

    Write-Host "  Installed: $(& $dotnetExe --version)"
}

# ─────────────────────────────────────────────────────────────────────────────
# Step 3 — Clone the repo
# ─────────────────────────────────────────────────────────────────────────────
Write-Step "Cloning repository"

$sourceDir = Join-Path $InstallDir 'source'
$appDir    = Join-Path $InstallDir 'app'

if (Test-Path (Join-Path $sourceDir '.git')) {
    Write-Host "  Repo already cloned. Pulling latest..."
    Push-Location $sourceDir
    git pull --ff-only 2>&1 | ForEach-Object { Write-Host "  $_" }
    Pop-Location
} else {
    if (Test-Path $sourceDir) { Remove-Item $sourceDir -Recurse -Force }
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    git clone $RepoUrl $sourceDir 2>&1 | ForEach-Object { Write-Host "  $_" }
    if (-not (Test-Path (Join-Path $sourceDir '.git'))) {
        Write-Error "Clone failed. Check the repo URL: $RepoUrl"
        exit 1
    }
}

# Find the .csproj — could be at root or in a subfolder
$csproj = Get-ChildItem $sourceDir -Filter '*.csproj' -Recurse |
          Where-Object { $_.Name -notlike '*.Tests.*' } |
          Select-Object -First 1

if (-not $csproj) {
    Write-Error "No .csproj file found in cloned repo."
    exit 1
}

Write-Host "  Project: $($csproj.FullName)"

# ─────────────────────────────────────────────────────────────────────────────
# Step 4 — Build & publish
# ─────────────────────────────────────────────────────────────────────────────
Write-Step "Building and publishing"

if (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force }

& $dotnetExe publish $csproj.FullName `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:EnableCompressionInSingleFile=true `
    --output $appDir `
    --nologo 2>&1 | ForEach-Object { Write-Host "  $_" }

if ($LASTEXITCODE -ne 0) {
    Write-Error "Build failed with exit code $LASTEXITCODE."
    exit $LASTEXITCODE
}

$exe = Get-ChildItem $appDir -Filter '*.exe' | Select-Object -First 1
if (-not $exe) {
    Write-Error "No .exe found in $appDir after publish."
    exit 1
}

$sizeMB = [math]::Round($exe.Length / 1MB, 1)
Write-Host "  Published: $($exe.FullName) ($sizeMB MB)" -ForegroundColor Green

# ─────────────────────────────────────────────────────────────────────────────
# Step 5 — Create desktop shortcut
# ─────────────────────────────────────────────────────────────────────────────
if (-not $NoShortcut) {
    Write-Step "Creating desktop shortcut"

    $desktopPath  = [Environment]::GetFolderPath('Desktop')
    $shortcutPath = Join-Path $desktopPath 'Usage Monitor.lnk'

    $shell    = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath       = $exe.FullName
    $shortcut.WorkingDirectory = $appDir
    $shortcut.Description      = 'Usage Monitor — AI subscription usage overlay'
    $shortcut.Save()

    Write-Host "  Shortcut: $shortcutPath"
}

# ─────────────────────────────────────────────────────────────────────────────
# Step 6 — Launch
# ─────────────────────────────────────────────────────────────────────────────
if (-not $NoLaunch) {
    Write-Step "Launching Usage Monitor"
    Start-Process $exe.FullName
    Write-Host "  Running."
}

# ─────────────────────────────────────────────────────────────────────────────
# Done
# ─────────────────────────────────────────────────────────────────────────────
Write-Host "`n" -NoNewline
Write-Host "Installation complete!" -ForegroundColor Green
Write-Host ""
Write-Host "  Install location : $InstallDir"
Write-Host "  Executable       : $($exe.FullName)"
Write-Host "  To update later  : cd $sourceDir && git pull && .\setup.ps1"
Write-Host ""
Write-Host "  To uninstall     : Remove-Item '$InstallDir' -Recurse -Force"
Write-Host ""

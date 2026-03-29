#Requires -Version 5.1
<#
.SYNOPSIS
    Publishes UsageMonitor and packages it as a Windows installer.
.PARAMETER Configuration
    Build configuration: Release (default) or Debug.
.PARAMETER SkipPublish
    Skip the dotnet publish step.
.PARAMETER SkipInstaller
    Skip the Inno Setup compilation step.
.PARAMETER InnoSetupPath
    Full path to ISCC.exe.
#>
param(
    [string] $Configuration  = 'Release',
    [switch] $SkipPublish,
    [switch] $SkipInstaller,
    [string] $InnoSetupPath  = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$ScriptDir    = $PSScriptRoot
$ProjectFile  = Join-Path $ScriptDir 'ClaudeUsage.csproj'
$InstallerDir = Join-Path $ScriptDir 'installer'
$PublishDir   = Join-Path $InstallerDir 'publish'
$OutputDir    = Join-Path $InstallerDir 'output'
$IssFile      = Join-Path $InstallerDir 'UsageMonitor.iss'

function Write-Step([string]$msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Assert-ExitCode([string]$tool) {
    if ($LASTEXITCODE -ne 0) { Write-Error "$tool failed with exit code $LASTEXITCODE."; exit $LASTEXITCODE }
}

Write-Step "Checking prerequisites"
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) { Write-Error "dotnet SDK not found. Install .NET 10 SDK."; exit 1 }
Write-Host "  dotnet SDK : $(& dotnet --version)"

if (-not $SkipPublish) {
    Write-Step "Publishing UsageMonitor ($Configuration, win-x64, self-contained, single-file)"
    if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }

    & dotnet publish $ProjectFile `
        --configuration $Configuration `
        --runtime win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:EnableCompressionInSingleFile=true `
        --output $PublishDir --nologo

    Assert-ExitCode 'dotnet publish'

    $exe = Join-Path $PublishDir 'UsageMonitor.exe'
    if (-not (Test-Path $exe)) { Write-Error "UsageMonitor.exe not found after publish."; exit 1 }
    $sizeMB = [math]::Round((Get-Item $exe).Length / 1MB, 1)
    Write-Host "  Published : $exe ($sizeMB MB)"
}

if (-not $SkipInstaller) {
    Write-Step "Locating Inno Setup compiler"
    $candidates = @($InnoSetupPath,
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe') | Where-Object { $_ -ne '' }
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1

    if (-not $iscc) {
        Write-Error "ISCC.exe not found. Install Inno Setup 6 or pass -InnoSetupPath."
        exit 1
    }
    Write-Host "  ISCC : $iscc"

    Write-Step "Compiling installer"
    if (-not (Test-Path $OutputDir)) { New-Item -ItemType Directory -Path $OutputDir | Out-Null }

    Push-Location $InstallerDir
    try { & $iscc $IssFile; Assert-ExitCode 'ISCC' } finally { Pop-Location }

    $installerExe = Get-ChildItem $OutputDir -Filter 'UsageMonitor-Setup-*.exe' |
                    Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($installerExe) {
        $sizeMB = [math]::Round($installerExe.Length / 1MB, 1)
        Write-Host "`n  Installer : $($installerExe.FullName) ($sizeMB MB)" -ForegroundColor Green
    }
}

Write-Host "`nDone." -ForegroundColor Green

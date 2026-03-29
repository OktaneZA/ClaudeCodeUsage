# UsageMonitor -- Installation Guide

## Quick Install (One Command)

Open PowerShell and run:

```powershell
Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned  # one-time
irm https://raw.githubusercontent.com/OktaneZA/ClaudeCodeUsage/main/setup.ps1 -OutFile setup.ps1; .\setup.ps1
```

Or clone first, then run:

```powershell
git clone https://github.com/OktaneZA/ClaudeCodeUsage.git
cd ClaudeCodeUsage
.\setup.ps1
```

The script automatically:
1. Installs **Git** (via winget) if not found
2. Installs **.NET 10 SDK** (via dotnet-install) if not found
3. Clones the repo to `%LocalAppData%\UsageMonitor\source\`
4. Publishes a self-contained single-file exe to `%LocalAppData%\UsageMonitor\app\`
5. Creates a **desktop shortcut**
6. Launches the app

No admin rights required.

---

## Setup Script Options

```powershell
# Install to a custom directory
.\setup.ps1 -InstallDir "C:\Tools\UsageMonitor"

# Skip creating a desktop shortcut
.\setup.ps1 -NoShortcut

# Skip auto-launching after install
.\setup.ps1 -NoLaunch

# Use a specific repo URL (fork)
.\setup.ps1 -RepoUrl "https://github.com/my-fork/UsageMonitor.git"
```

---

## Updating

Re-run the setup script from the install directory. It pulls the latest code and rebuilds:

```powershell
cd %LocalAppData%\UsageMonitor\source
.\setup.ps1
```

---

## What Gets Installed

```
%LocalAppData%\UsageMonitor\
├── source\              <- cloned repo (for updates)
│   ├── ClaudeUsage.csproj
│   ├── UsageMonitor.sln
│   ├── setup.ps1
│   └── ...
└── app\                 <- published self-contained exe
    ├── UsageMonitor.exe
    ├── config.json      (created on first run)
    └── usagemonitor.log (runtime log)
```

Desktop shortcut: `%UserProfile%\Desktop\Usage Monitor.lnk`

---

## Uninstalling

```powershell
# Remove everything
Remove-Item "$env:LOCALAPPDATA\UsageMonitor" -Recurse -Force

# Remove desktop shortcut
Remove-Item "$env:USERPROFILE\Desktop\Usage Monitor.lnk" -Force
```

---

## Manual Install (No Script)

If you prefer to do it yourself:

```powershell
# 1. Install .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0

# 2. Clone
git clone https://github.com/OktaneZA/ClaudeCodeUsage.git
cd ClaudeCodeUsage

# 3. Publish
dotnet publish ClaudeUsage.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o out\

# 4. Run
.\out\UsageMonitor.exe
```

---

## Optional: Run at Windows Startup

1. Press `Win+R`, type `shell:startup`, press Enter
2. Copy the desktop shortcut into that folder

---

## Troubleshooting

| Issue | Fix |
|-------|-----|
| `winget` not found | Install Git manually from https://git-scm.com/download/win |
| .NET install fails | Install manually from https://dotnet.microsoft.com/download/dotnet/10.0 |
| "Rate limited" / 429 | Normal -- the app backs off automatically (3m -> 12m -> 30m max) |
| Window off-screen | Delete `config.json` in the `app\` folder, restart |
| "Access denied" during publish | Kill the running exe: `taskkill /F /IM UsageMonitor.exe` |
| Script blocked by execution policy | Run: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned` |

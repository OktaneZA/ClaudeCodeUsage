# UsageMonitor

A Windows desktop overlay that displays your AI subscription usage in real time.

```
 ___________________________
| * Usage Monitor       [x] |
|---------------------------|
| CURRENT SESSION           |
| ======-------- 35%        |
| Resets in 3h 42m          |
|                           |
| WEEKLY - ALL MODELS       |
| ==-------------  8%       |
| Resets Sat 10:00 PM (4d)  |
|                           |
| WEEKLY - SONNET           |
| ----------------  0%      |
| Resets Sat 10:00 PM (4d)  |
|---------------------------|
| Updated 14:32:01       @  |
|___________________________|
```

## Features

- **Live usage data** from your AI subscription (session limits, weekly limits)
- **Auto-detects OAuth credentials** -- no manual key entry if you use the CLI tool
- **Session key fallback** for browser-only users
- **Auto-refreshes every 3 minutes** with manual refresh button
- **Smart rate-limit backoff** -- on 429 errors, backs off from 12m to 30m automatically, resets on success
- **Always-on-top** floating overlay with drag-to-move
- **Semi-transparent** dark theme with rounded corners
- **Colour-coded progress bars** -- purple (normal), yellow (>60%), red (>85%)
- **Remembers window position** across restarts

## What it shows

| Metric | Source |
|--------|--------|
| Current Session | 5-hour rolling window utilisation % |
| Weekly - All Models | 7-day rolling window utilisation % |
| Weekly - Sonnet | 7-day Sonnet-specific utilisation % |
| Reset times | Countdown and absolute time for each bucket |

## Quick Start

### One-command install

Open PowerShell and run:

```powershell
git clone https://github.com/OktaneZA/ClaudeCodeUsage.git
cd ClaudeCodeUsage
.\setup.ps1
```

The script installs Git and .NET 10 SDK if needed, builds the app, creates a desktop shortcut, and launches it. No admin rights required. See [INSTALLER.md](INSTALLER.md) for options and details.

### Prerequisites (manual install)

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- An AI subscription (Pro, Team, or Max plan)

### Run from source

```bash
git clone https://github.com/OktaneZA/ClaudeCodeUsage.git
cd ClaudeCodeUsage
dotnet run
```

### Build a portable exe

```bash
dotnet publish ClaudeUsage.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o out/
# Run: out/UsageMonitor.exe
```

## Authentication

UsageMonitor tries these methods in order:

### 1. OAuth (automatic)

If you use the CLI tool, your OAuth credentials are auto-detected from `~/.claude/.credentials.json`. Nothing to configure.

### 2. Session key (manual fallback)

If OAuth credentials aren't found, you'll be prompted for a session key:

1. Open your AI provider's web app in Chrome
2. Press **F12** (DevTools) -> **Application** tab -> **Cookies**
3. Copy the `sessionKey` value (starts with `sk-ant-sid...`)
4. Paste into the dialog

## Configuration

Settings are stored in `config.json` next to the executable:

```json
{
  "SessionKey": "",
  "WindowLeft": 16.0,
  "WindowTop": 820.0,
  "Opacity": 0.85
}
```

| Field | Default | Description |
|-------|---------|-------------|
| `SessionKey` | `""` | Session cookie (only used if OAuth unavailable) |
| `WindowLeft` | `-1` | Window X position (`-1` = bottom-left default) |
| `WindowTop` | `-1` | Window Y position (`-1` = bottom-left default) |
| `Opacity` | `0.85` | Overlay opacity (0.0 - 1.0) |

## Project Structure

```
UsageMonitor/
  UsageMonitor.csproj       # .NET 10 WPF project
  Program.cs                # Entry point with crash logging
  App.xaml / App.xaml.cs    # Application startup + global exception handlers
  Logger.cs                 # File logger (usagemonitor.log)
  MainWindow.xaml / .cs     # Floating overlay window
  ApiKeyWindow.xaml / .cs   # Session key entry dialog (fallback)
  Models/
    UsageData.cs            # UsageBucket + UsageData models
  Services/
    ApiService.cs           # OAuth/session key HTTP client
    SettingsService.cs      # config.json + OAuth credential reader
UsageMonitor.Tests/
  UsageDataTests.cs         # Model + formatting tests
  SettingsServiceTests.cs   # Config persistence tests
  ApiServiceTests.cs        # API response parsing tests
```

## Running Tests

```bash
dotnet test UsageMonitor.sln --logger "console;verbosity=normal"
```

## Rate-Limit Backoff

The usage API enforces rate limits. The app handles this automatically:

| State | Polling Interval |
|-------|-----------------|
| Normal | Every **3 minutes** (180s) |
| First 429 | Backs off to **12 minutes** (720s) |
| Second consecutive 429 | Doubles to **24 minutes** (1440s) |
| Third+ consecutive 429 | Caps at **30 minutes** (1800s) |
| Next successful fetch | Resets to **3 minutes** |

The footer shows the current interval (e.g. "next: 3m" or "next: 12m") so you know when the next refresh will happen. You can always click the refresh button to try immediately.

## Building the Installer

See [INSTALLER.md](INSTALLER.md) for full instructions using Inno Setup.

## Logging

The app writes to `usagemonitor.log` next to the executable. This includes startup events, API responses, and errors. Useful for debugging auth or connectivity issues.

## License

[MIT](LICENSE)

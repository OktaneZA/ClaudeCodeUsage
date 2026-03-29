# UsageMonitor -- Requirements

## Overview

UsageMonitor is a Windows 11 desktop overlay that displays real-time AI subscription usage. It reads session limits, weekly limits, percentage used, and reset times, then displays them as a persistent, transparent floating window.

---

## 1. Functional Requirements

### 1.1 Usage Data Display

| ID | Requirement |
|----|-------------|
| F-01 | The overlay MUST display the current session (5-hour rolling window) utilisation percentage. |
| F-02 | The overlay MUST display the weekly all-models (7-day rolling window) utilisation percentage. |
| F-03 | The overlay MUST display the weekly Sonnet-only (7-day) utilisation percentage. |
| F-04 | Each usage bucket MUST show a horizontal progress bar reflecting the utilisation percentage. |
| F-05 | Each usage bucket MUST show a human-readable reset countdown (e.g. "3h 42m", "in 4d 2h"). |
| F-06 | Progress bar colour MUST be purple at 0-80%, amber at 81-90%, and red above 90%. |
| F-07 | The footer MUST show the local time of the last successful data fetch (format: `HH:mm:ss`). |

### 1.2 Data Refresh and Rate-Limit Backoff

| ID | Requirement |
|----|-------------|
| F-08 | Usage data MUST refresh automatically every **180 seconds** (3 minutes) by default. |
| F-09 | A manual refresh button MUST trigger an immediate fetch and reset the timer. |
| F-10 | Only one fetch MUST be in flight at a time; concurrent fetches MUST be suppressed. |
| F-11 | The refresh button MUST be disabled while a fetch is in progress. |
| F-12a | On HTTP 429 (rate limited), the timer MUST back off to **720 seconds** (12 minutes) on the first occurrence. |
| F-12b | On each subsequent consecutive 429, the interval MUST double (720 → 1440 → 1800). |
| F-12c | The backoff interval MUST NOT exceed **1800 seconds** (30 minutes). |
| F-12d | On a successful fetch after any backoff, the interval MUST reset to **180 seconds**. |
| F-12e | The footer MUST show the next refresh interval so the user knows the current polling rate. |

### 1.3 Authentication

| ID | Requirement |
|----|-------------|
| F-12 | The app MUST first attempt to use OAuth credentials auto-detected from `~/.claude/.credentials.json`. |
| F-13 | If OAuth credentials are found, no manual input MUST be required. |
| F-14 | If the OAuth token is expired (based on `expiresAt`), it MUST be treated as unavailable. |
| F-15 | If OAuth is unavailable, the app MUST check `config.json` for a saved `SessionKey`. |
| F-16 | If no session key is saved, the app MUST display a modal dialog prompting the user. |
| F-17 | The session key dialog MUST validate that the key starts with `sk-ant-sid`. |
| F-18 | A valid session key MUST be saved to `config.json` before the dialog closes. |
| F-19 | If the user dismisses the session key dialog, the application MUST exit. |

### 1.4 API Integration

| ID | Requirement |
|----|-------------|
| F-20 | **OAuth mode:** Usage data MUST be fetched via `GET https://api.anthropic.com/api/oauth/usage`. |
| F-21 | **Session key mode:** The organisation ID MUST be discovered via the organizations API. |
| F-22 | **Session key mode:** Usage data MUST be fetched via the organizations usage API. |
| F-23 | The HTTP request timeout MUST be 15 seconds. |

### 1.5 API Response Format

```json
{
  "five_hour":        { "utilization": 6.0,  "resets_at": "2026-03-28T23:59:59+00:00" },
  "seven_day":        { "utilization": 35.0, "resets_at": "2026-04-01T03:59:59+00:00" },
  "seven_day_sonnet": { "utilization": 0.0,  "resets_at": null }
}
```

| JSON Field | Maps To | Description |
|------------|---------|-------------|
| `five_hour.utilization` | `UsageData.CurrentSession.Utilization` | 5-hour session % (0.0 - 100.0) |
| `five_hour.resets_at` | `UsageData.CurrentSession.ResetsAtUtc` | RFC 3339 reset timestamp |
| `seven_day.utilization` | `UsageData.WeeklyAll.Utilization` | 7-day all models % |
| `seven_day.resets_at` | `UsageData.WeeklyAll.ResetsAtUtc` | RFC 3339 reset timestamp |
| `seven_day_sonnet.utilization` | `UsageData.WeeklySonnet.Utilization` | 7-day Sonnet-only % |
| `seven_day_sonnet.resets_at` | `UsageData.WeeklySonnet.ResetsAtUtc` | RFC 3339 reset timestamp |

### 1.6 Window Behaviour

| ID | Requirement |
|----|-------------|
| F-24 | On first launch the overlay MUST appear in the bottom-left corner with a 16 px margin. |
| F-25 | Window position MUST be saved to `config.json` on close and restored on next launch. |
| F-26 | The overlay MUST be draggable by clicking and holding the title bar area. |
| F-27 | A close button in the title bar MUST close the application. |
| F-28 | If an OAuth subscription type is detected, it MUST be displayed in the title bar. |

---

## 2. Non-Functional Requirements

### 2.1 UI / Visual

| ID | Requirement |
|----|-------------|
| N-01 | `WindowStyle=None` and `AllowsTransparency=True`. |
| N-02 | Dark panel background (`#1A1A2E`) with ~80% opacity. |
| N-03 | `Topmost=True`. |
| N-04 | `ShowInTaskbar=False`. |
| N-05 | Drop shadow effect. |
| N-06 | 10 px rounded corners. |
| N-07 | Opacity persisted in `config.json` (default: `0.85`). |

### 2.2 Performance

| N-08 | Fetching usage MUST NOT consume any API tokens (read-only GET request). |
| N-09 | The UI MUST remain responsive during background fetches. |
| N-10 | UI updates MUST execute on the WPF dispatcher thread. |

### 2.3 Reliability

| N-11 | Network errors MUST be caught and displayed without crashing. |
| N-12 | On HTTP 401/403 the auto-refresh timer MUST stop. |
| N-13 | Request timeouts handled gracefully with retry on next 30s tick. |
| N-14 | Corrupted/missing `config.json` MUST not crash the app. |
| N-15 | Corrupted/missing credentials file MUST not crash the app. |

### 2.4 Logging

| N-16 | Log file (`usagemonitor.log`) written next to the executable. |
| N-17 | Log includes: startup, credential detection, API responses, errors, shutdown. |
| N-18 | Startup crashes logged from `Program.Main` before WPF init. |
| N-19 | Unhandled exceptions on UI and background threads logged. |

### 2.5 Security

| N-20 | Session keys stored in plaintext in local `config.json`. |
| N-21 | OAuth tokens read-only from external credentials file, never copied. |
| N-22 | Credentials MUST NOT be logged in plaintext. |
| N-23 | Credentials MUST NOT be displayed in the UI. |

### 2.6 Platform

| N-24 | `.NET 10` on `net10.0-windows`. |
| N-25 | WPF. |
| N-26 | No external NuGet packages for the main project. |

---

## 3. Error Handling

| Scenario | Expected Behaviour |
|----------|--------------------|
| No network | Show error; re-enable refresh; retry next tick. |
| OAuth token expired | Skip OAuth; fall back to session key prompt. |
| HTTP 401/403 | Show auth error; stop auto-refresh. |
| HTTP 429 | Show rate-limited message; apply backoff (180s → 720s → 1440s → 1800s max). Reset to 180s on next success. |
| HTTP 5xx | Show generic error; continue auto-refresh. |
| Request timeout | Show timeout message; re-enable refresh. |
| Missing JSON fields | Display 0% with no reset time. |
| `config.json` unreadable | Use defaults. |
| Credentials file missing | Fall back to session key. |
| Session key dialog dismissed | Shut down. |
| Startup crash | Log to `usagemonitor.log`; show MessageBox. |

---

## 4. Configuration

### `config.json`

```json
{
  "SessionKey": "",
  "WindowLeft": -1,
  "WindowTop": -1,
  "Opacity": 0.85
}
```

---

## 5. Out of Scope

- Token-level breakdowns (input vs output)
- Billing / cost data
- System tray icon
- Multi-monitor DPI awareness
- Automatic Windows startup
- Credential Manager storage
- OAuth token refresh

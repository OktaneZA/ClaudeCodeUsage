using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UsageMonitor.Models;
using UsageMonitor.Services;

namespace UsageMonitor;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService = new();
    private ApiService? _apiService;
    private DispatcherTimer? _refreshTimer;
    private AppSettings _settings = new();
    private bool _isFetching = false;

    // --- Backoff configuration ---
    // Base interval: 180s. On 429: jump to 720s, then double each time, cap at 1800s (30m).
    // On success: reset to base.
    private const int BaseIntervalSec  = 180;
    private const int FirstBackoffSec  = 720;
    private const int MaxBackoffSec    = 1800; // 30 minutes
    private int _currentIntervalSec    = BaseIntervalSec;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Logger.Log("MainWindow loaded");
        _settings = _settingsService.Load();

        // Try OAuth first (auto-detected from CLI credentials)
        var oauth = _settingsService.TryLoadOAuthCredentials();
        if (oauth != null)
        {
            Logger.Log($"Using OAuth token (plan: {oauth.SubscriptionType})");
            _apiService = ApiService.FromOAuth(oauth.AccessToken);
            PlanText.Text = oauth.SubscriptionType.ToUpperInvariant();
        }
        else if (!string.IsNullOrWhiteSpace(_settings.SessionKey))
        {
            Logger.Log("Using saved session key");
            _apiService = ApiService.FromSessionKey(_settings.SessionKey);
        }
        else
        {
            Logger.Log("No credentials — showing session key dialog");
            var dlg = new ApiKeyWindow { Owner = this };
            var result = dlg.ShowDialog();
            Logger.Log($"ApiKeyWindow closed — DialogResult: {result}");
            if (result != true)
            {
                Logger.Log("User cancelled — shutting down");
                Application.Current.Shutdown();
                return;
            }
            _settings = _settingsService.Load();
            _apiService = ApiService.FromSessionKey(_settings.SessionKey);
        }

        MainBorder.Opacity = _settings.Opacity;
        PositionWindow();
        Logger.Log($"Window at ({Left},{Top})");

        _currentIntervalSec = BaseIntervalSec;
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_currentIntervalSec) };
        _refreshTimer.Tick += async (_, _) => await FetchAndUpdateAsync();
        _refreshTimer.Start();
        Logger.Log($"Timer started ({_currentIntervalSec}s)");

        await FetchAndUpdateAsync();
    }

    private void SetTimerInterval(int seconds)
    {
        _currentIntervalSec = seconds;
        if (_refreshTimer != null)
            _refreshTimer.Interval = TimeSpan.FromSeconds(seconds);
        Logger.Log($"Timer interval set to {seconds}s");
    }

    private void PositionWindow()
    {
        var area = SystemParameters.WorkArea;

        // Restore saved position, but only if it's still on-screen
        if (_settings.WindowLeft >= 0 && _settings.WindowTop >= 0 &&
            _settings.WindowLeft < area.Right - 50 &&
            _settings.WindowTop  < area.Bottom - 50 &&
            _settings.WindowLeft >= area.Left &&
            _settings.WindowTop  >= area.Top)
        {
            Left = _settings.WindowLeft;
            Top  = _settings.WindowTop;
        }
        else
        {
            Left = area.Left + 16;
            Top = area.Bottom - 280;
        }
    }

    private async Task FetchAndUpdateAsync()
    {
        if (_isFetching || _apiService == null) return;
        _isFetching = true;
        Logger.Log("Fetch started");
        ShowLoading();

        try
        {
            var data = await _apiService.FetchUsageAsync();
            Logger.Log($"Fetch OK — Session: {data.CurrentSession.Utilization:F1}%, Weekly: {data.WeeklyAll.Utilization:F1}%, Sonnet: {data.WeeklySonnet.Utilization:F1}%");

            // Success — reset to base interval if we were backed off
            if (_currentIntervalSec != BaseIntervalSec)
                SetTimerInterval(BaseIntervalSec);

            UpdateUI(data);
        }
        catch (RateLimitedException)
        {
            // 429 — apply backoff: first hit → 720s, then double, cap at 1800s
            int newInterval = _currentIntervalSec <= BaseIntervalSec
                ? FirstBackoffSec
                : Math.Min(_currentIntervalSec * 2, MaxBackoffSec);

            SetTimerInterval(newInterval);

            var mins = newInterval / 60;
            var secs = newInterval % 60;
            var intervalText = mins > 0 ? $"{mins}m{(secs > 0 ? $" {secs}s" : "")}" : $"{secs}s";

            Logger.Log($"Rate limited (429) — backing off to {intervalText}");
            ShowError($"Rate limited. Retrying in {intervalText}.");
        }
        catch (InvalidOperationException ex)
        {
            Logger.Log($"Fetch FAILED — {ex.Message}");
            ShowError(ex.Message);
            _refreshTimer?.Stop();
        }
        catch (TaskCanceledException ex)
        {
            Logger.Log("Fetch FAILED — timeout", ex);
            ShowError($"Timed out. Retrying in {_currentIntervalSec}s.");
        }
        catch (Exception ex)
        {
            Logger.Log("Fetch FAILED", ex);
            ShowError($"Error: {ex.Message}");
        }
        finally
        {
            _isFetching = false;
        }
    }

    private void ShowLoading()
    {
        Dispatcher.Invoke(() =>
        {
            LoadingText.Visibility  = Visibility.Visible;
            ErrorText.Visibility    = Visibility.Collapsed;
            UsagePanel.Visibility   = Visibility.Collapsed;
            LastUpdatedText.Text    = "Fetching...";
            RefreshButton.IsEnabled = false;
        });
    }

    private void ShowError(string message)
    {
        Dispatcher.Invoke(() =>
        {
            LoadingText.Visibility  = Visibility.Collapsed;
            UsagePanel.Visibility   = Visibility.Collapsed;
            ErrorText.Text          = message;
            ErrorText.Visibility    = Visibility.Visible;
            LastUpdatedText.Text    = "Error";
            RefreshButton.IsEnabled = true;
        });
    }

    private void UpdateUI(UsageData data)
    {
        Dispatcher.Invoke(() =>
        {
            LoadingText.Visibility  = Visibility.Collapsed;
            ErrorText.Visibility    = Visibility.Collapsed;
            UsagePanel.Visibility   = Visibility.Visible;

            UpdateBar(SessionBar, SessionPctText, SessionResetText, data.CurrentSession);
            UpdateBar(WeeklyBar, WeeklyPctText, WeeklyResetText, data.WeeklyAll);
            UpdateBar(SonnetBar, SonnetPctText, SonnetResetText, data.WeeklySonnet);

            var nextIn = _currentIntervalSec >= 60
                ? $"{_currentIntervalSec / 60}m"
                : $"{_currentIntervalSec}s";
            LastUpdatedText.Text    = $"Updated {data.FetchedAtUtc.ToLocalTime():HH:mm:ss} (next: {nextIn})";
            RefreshButton.IsEnabled = true;
        });
    }

    private void UpdateBar(
        System.Windows.Controls.Border bar,
        System.Windows.Controls.TextBlock pctText,
        System.Windows.Controls.TextBlock resetText,
        UsageBucket bucket)
    {
        var pct = Math.Clamp(bucket.Utilization, 0, 100);
        pctText.Text = $"{pct:F0}%";
        resetText.Text = $"Resets {bucket.ResetDisplay}";

        if (pct >= 100)
        {
            bar.Width = double.NaN; // auto
            bar.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        else
        {
            bar.HorizontalAlignment = HorizontalAlignment.Left;
            var parent = bar.Parent as System.Windows.Controls.Border;
            var maxWidth = parent?.ActualWidth ?? 180;
            if (maxWidth > 0)
                bar.Width = maxWidth * (pct / 100.0);
        }

        bar.Background = pct switch
        {
            > 90 => new SolidColorBrush(Color.FromRgb(255, 80, 80)),
            > 80 => new SolidColorBrush(Color.FromRgb(255, 190, 60)),
            _    => new SolidColorBrush(Color.FromRgb(123, 104, 238))
        };
    }

    private void DragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1) DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        _refreshTimer?.Stop();
        await FetchAndUpdateAsync();
        _refreshTimer?.Start();
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _settings.WindowLeft = Left;
        _settings.WindowTop  = Top;
        _settingsService.Save(_settings);
        _refreshTimer?.Stop();
        _apiService?.Dispose();
    }
}

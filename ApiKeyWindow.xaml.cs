using System.Windows;
using UsageMonitor.Services;

namespace UsageMonitor;

public partial class ApiKeyWindow : Window
{
    private readonly SettingsService _settingsService = new();

    public ApiKeyWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Logger.Log("ApiKeyWindow shown (session key fallback)");
            SessionKeyBox.Focus();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
                SaveButton_Click(this, new RoutedEventArgs());
        };
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var key = SessionKeyBox.Password.Trim();

        if (string.IsNullOrWhiteSpace(key))
        {
            ErrorText.Text = "Please enter your session key.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        if (!key.StartsWith("sk-ant-sid", StringComparison.OrdinalIgnoreCase))
        {
            ErrorText.Text = "Session key should start with 'sk-ant-sid'. Check your browser cookies.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        var settings = _settingsService.Load();
        settings.SessionKey = key;
        _settingsService.Save(settings);
        Logger.Log("Session key saved");

        DialogResult = true;
        Close();
    }
}

using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SaferKiosk;

public partial class MainWindow : Window
{
    private readonly string _file = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "SaferKiosk", "settings.json");
    private Settings _settings = new();
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);

        try
        {
            if (File.Exists(_file))
                _settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(_file)) ?? new();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"לא ניתן לטעון את ההגדרות: {ex.Message}", "SaferKiosk");
            _settings = new();
        }

        // Old installations used a plaintext default PIN. Never keep or accept it:
        // require the administrator to establish a new PIN during this first-run setup.
        if (!string.IsNullOrEmpty(_settings.LegacyAdminPin))
        {
            _settings.LegacyAdminPin = null;
            _settings.AdminPinHash = null;
            _settings.AdminPinSalt = null;
        }

        if (!_settings.HasAdminPin)
        {
            MessageBox.Show(
                "זוהי הפעלה ראשונה או שהגדרות מנהל ישנות זוהו. יש להגדיר כעת קוד מנהל חדש.",
                "הגדרה ראשונית", MessageBoxButton.OK, MessageBoxImage.Information);
            var setup = new AdminWindow(_settings) { Owner = this };
            if (setup.ShowDialog() != true || !setup.Result.HasAdminPin)
            {
                _allowClose = true;
                Application.Current.Shutdown();
                return;
            }
            _settings = setup.Result;
            SaveSettings();
        }

        RenderApps();
    }

    private void RenderApps()
    {
        AppsList.Items.Clear();
        var available = _settings.Apps.Where(a => File.Exists(a.Path)).ToList();
        EmptyText.Visibility = available.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var app in available)
        {
            var button = new Button
            {
                Content = app.Name,
                Width = 210,
                Height = 100,
                Margin = new Thickness(8),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Background = new SolidColorBrush(Color.FromRgb(35, 49, 67)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(1),
                Tag = app
            };
            button.Click += (_, _) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(((AppEntry)button.Tag).Path)
                    {
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "לא ניתן להפעיל");
                }
            };
            AppsList.Items.Add(button);
        }
    }

    private void Admin_Click(object sender, RoutedEventArgs e)
    {
        var pin = new PinWindow(_settings) { Owner = this };
        if (pin.ShowDialog() != true) return;
        var admin = new AdminWindow(_settings) { Owner = this };
        if (admin.ShowDialog() == true)
        {
            _settings = admin.Result;
            SaveSettings();
            RenderApps();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F8)
        {
            e.Handled = true;
            RequestExit();
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        RequestExit();
    }

    private void RequestExit()
    {
        var pin = new PinWindow(_settings) { Owner = this };
        if (pin.ShowDialog() != true) return;
        _allowClose = true;
        Close();
    }

    private void SaveSettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temp = _file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(
            _settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, _file, true);
    }
}

public sealed class Settings
{
    private const int PinIterations = 310_000;

    [JsonPropertyName("AdminPin")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyAdminPin { get; set; }

    public string? AdminPinHash { get; set; }
    public string? AdminPinSalt { get; set; }
    public bool StartWithWindows { get; set; }
    public bool AutoLoginAfterRestart { get; set; }
    public List<AppEntry> Apps { get; set; } = new();

    [JsonIgnore]
    public bool HasAdminPin =>
        !string.IsNullOrWhiteSpace(AdminPinHash) &&
        !string.IsNullOrWhiteSpace(AdminPinSalt);

    public void SetAdminPin(string pin)
    {
        if (string.IsNullOrWhiteSpace(pin) || pin.Length < 6)
            throw new ArgumentException("קוד מנהל חייב להכיל לפחות 6 תווים.", nameof(pin));

        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            pin, salt, PinIterations, HashAlgorithmName.SHA256, 32);

        AdminPinSalt = Convert.ToBase64String(salt);
        AdminPinHash = Convert.ToBase64String(hash);
        LegacyAdminPin = null;
    }

    public bool VerifyAdminPin(string pin)
    {
        if (!HasAdminPin || string.IsNullOrEmpty(pin)) return false;
        try
        {
            var salt = Convert.FromBase64String(AdminPinSalt!);
            var expected = Convert.FromBase64String(AdminPinHash!);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                pin, salt, PinIterations, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class AppEntry
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
}
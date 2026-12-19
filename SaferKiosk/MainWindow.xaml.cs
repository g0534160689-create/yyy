using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SaferKiosk;

public partial class MainWindow : Window
{
    private readonly string _file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SaferKiosk", "settings.json");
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
                try { Process.Start(new ProcessStartInfo(((AppEntry)button.Tag).Path) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "לא ניתן להפעיל"); }
            };
            AppsList.Items.Add(button);
        }
    }

    private void Admin_Click(object sender, RoutedEventArgs e)
    {
        var pin = new PinWindow(_settings.AdminPin) { Owner = this };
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
        var pin = new PinWindow(_settings.AdminPin) { Owner = this };
        if (pin.ShowDialog() != true) return;
        _allowClose = true;
        Close();
    }

    private void SaveSettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temp = _file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, _file, true);
    }
}

public sealed class Settings
{
    public string AdminPin { get; set; } = "1234";
    public bool StartWithWindows { get; set; }
    public bool AutoLoginAfterRestart { get; set; }
    public List<AppEntry> Apps { get; set; } = new();
}

public sealed class AppEntry
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
}
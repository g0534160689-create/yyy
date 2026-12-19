using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace SaferKiosk;

public partial class AdminWindow : Window
{
    private const string RunKeyPath = @"Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    private const string RunValueName = "SaferKiosk";

    public Settings Result { get; private set; }

    public AdminWindow(Settings settings)
    {
        InitializeComponent();
        Result = System.Text.Json.JsonSerializer.Deserialize<Settings>(
            System.Text.Json.JsonSerializer.Serialize(settings))!;
        PinBox.Password = Result.AdminPin;
        StartupBox.IsChecked = Result.StartWithWindows;
        Refresh();
    }

    private void Refresh()
    {
        AppBox.ItemsSource = null;
        AppBox.ItemsSource = Result.Apps
            .Select(app => $"{app.Name} — {app.Path}")
            .ToList();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "יישומים (*.exe)|*.exe" };
        if (dialog.ShowDialog() != true) return;

        Result.Apps.Add(new AppEntry
        {
            Name = Path.GetFileNameWithoutExtension(dialog.FileName),
            Path = dialog.FileName
        });
        Refresh();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (AppBox.SelectedIndex < 0) return;
        Result.Apps.RemoveAt(AppBox.SelectedIndex);
        Refresh();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (PinBox.Password.Length < 4)
        {
            MessageBox.Show("קוד הניהול חייב להכיל לפחות 4 תווים.");
            return;
        }

        try
        {
            ApplyStartupSetting(StartupBox.IsChecked == true);
            Result.AdminPin = PinBox.Password;
            Result.StartWithWindows = StartupBox.IsChecked == true;
            // Windows automatic sign-in is intentionally not configured here.
            Result.AutoLoginAfterRestart = false;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"לא ניתן לשמור את הגדרת ההפעלה האוטומטית: {ex.Message}",
                "SaferKiosk", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void ApplyStartupSetting(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("לא ניתן לפתוח את מפתח ההפעלה של המשתמש.");

        if (!enabled)
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
            return;
        }

        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
            throw new InvalidOperationException("לא ניתן לזהות את קובץ ההפעלה של הקיוסק.");

        key.SetValue(RunValueName, $"\\\"{executable}\\\"");
    }
}
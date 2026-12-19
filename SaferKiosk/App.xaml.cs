using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace SaferKiosk;

public partial class App : Application
{
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SaferKiosk", "Logs");

    private static string LogFile => Path.Combine(LogDirectory, "startup.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteLog("WPF dispatcher exception", e.Exception);
        MessageBox.Show(
            "התוכנה נתקלה בשגיאה ולא הצליחה להמשיך.\n\n" +
            e.Exception.Message + "\n\n" +
            "פרטי התקלה נשמרו בקובץ:\n" + LogFile,
            "SaferKiosk - שגיאת הפעלה",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        Current.Shutdown(1);
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            WriteLog("Unhandled application exception", exception);
        else
            WriteLog("Unhandled application exception", new Exception(
                Convert.ToString(e.ExceptionObject) ?? "Unknown exception"));
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteLog("Unobserved task exception", e.Exception);
        e.SetObserved();
    }

    private static void WriteLog(string source, Exception exception)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(
                LogFile,
                $"[{DateTimeOffset.Now:O}] {source}{Environment.NewLine}" +
                exception + Environment.NewLine + Environment.NewLine,
                Encoding.UTF8);
        }
        catch
        {
            // Logging must never cause another startup failure.
        }
    }
}
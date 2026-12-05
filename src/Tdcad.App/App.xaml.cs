using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Tdcad.App;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogCrash("UI Exception", e.Exception);
        MessageBox.Show(
            $"TDCAD encountered an unexpected error:\n\n{e.Exception.Message}\n\nDetails were saved to tdcad_crash.log.",
            "TDCAD Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            LogCrash("Fatal Exception", ex);
    }

    private static void LogCrash(string header, Exception ex)
    {
        try
        {
            string logPath = Path.Combine(AppContext.BaseDirectory, "tdcad_crash.log");
            File.AppendAllText(logPath, $"[{DateTime.Now:O}] {header}\n{ex}\n\n");
        }
        catch { }
    }
}

using System.IO;
using System.Text.Json;
using System.Windows;

namespace Tdcad.App.Services;

public sealed class UserSettings
{
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public bool IsMaximized { get; set; } = true;
    public string? LastFilePath { get; set; }
    public string? LastDirectory { get; set; }
    public string LastDesignMode { get; set; } = "Starships";
    public bool ShowReferenceOverlay { get; set; } = false;
    public bool LiveSymmetryX { get; set; } = false;
    public string? BlenderExecutablePath { get; set; }
    public string LastBlenderRenderEngine { get; set; } = "Cycles";
}

/// <summary>
/// Persists user workspace preferences (window placement, maximized state, last opened file/folder)
/// to a human-readable JSON file in %APPDATA%\TDCAD\settings.json.
/// </summary>
public static class UserSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string SettingsFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TDCAD",
        "settings.json");

    public static UserSettings Load(string? pathOverride = null)
    {
        string path = pathOverride ?? SettingsFilePath;
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                var parsed = JsonSerializer.Deserialize<UserSettings>(json, JsonOptions);
                if (parsed is not null)
                    return parsed;
            }
        }
        catch
        {
            // Fall back cleanly to defaults if settings file is unreadable/corrupt
        }
        return new UserSettings();
    }

    public static void Save(UserSettings settings, string? pathOverride = null)
    {
        string path = pathOverride ?? SettingsFilePath;
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(path, json);
        }
        catch
        {
            // Never block app shutdown if settings path cannot be written
        }
    }

    public static void RememberFile(UserSettings settings, string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        try
        {
            string full = Path.GetFullPath(filePath);
            settings.LastFilePath = full;
            string? dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrWhiteSpace(dir))
                settings.LastDirectory = dir;
        }
        catch { }
    }

    /// <summary>
    /// Restores saved normal window size and position before the window is shown,
    /// validating that the rect is visible on the current virtual desktop (safe across monitor changes).
    /// Call ApplyWindowState in SourceInitialized so maximization targets the restored monitor.
    /// </summary>
    public static void ApplyWindowBounds(Window window, UserSettings settings)
    {
        if (settings.WindowWidth is not double w || settings.WindowHeight is not double h ||
            settings.WindowLeft is not double left || settings.WindowTop is not double top)
        {
            return;
        }

        if (double.IsNaN(w) || double.IsNaN(h) || double.IsNaN(left) || double.IsNaN(top))
            return;

        double minW = System.Math.Max(400, window.MinWidth);
        double minH = System.Math.Max(300, window.MinHeight);
        w = System.Math.Max(minW, w);
        h = System.Math.Max(minH, h);

        // Verify at least part of the title bar is inside the current virtual screen bounds
        double vLeft = SystemParameters.VirtualScreenLeft;
        double vTop = SystemParameters.VirtualScreenTop;
        double vRight = vLeft + SystemParameters.VirtualScreenWidth;
        double vBottom = vTop + SystemParameters.VirtualScreenHeight;

        const double margin = 60.0;
        bool visibleOnDesktop =
            left + w > vLeft + margin &&
            left < vRight - margin &&
            top >= vTop - 20 &&
            top < vBottom - margin;

        if (!visibleOnDesktop)
            return;

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = left;
        window.Top = top;
        window.Width = w;
        window.Height = h;
    }

    public static void ApplyWindowState(Window window, UserSettings settings)
    {
        window.WindowState = settings.IsMaximized ? WindowState.Maximized : WindowState.Normal;
    }

    public static void CaptureWindowPlacement(Window window, UserSettings settings)
    {
        settings.IsMaximized = window.WindowState == WindowState.Maximized;

        // When maximized/minimized, capture RestoreBounds so un-maximizing later returns to the normal rect
        Rect bounds = window.WindowState == WindowState.Normal
            ? new Rect(window.Left, window.Top, window.Width, window.Height)
            : window.RestoreBounds;

        if (!bounds.IsEmpty && bounds.Width >= 400 && bounds.Height >= 300 &&
            !double.IsNaN(bounds.Left) && !double.IsNaN(bounds.Top))
        {
            settings.WindowLeft = bounds.Left;
            settings.WindowTop = bounds.Top;
            settings.WindowWidth = bounds.Width;
            settings.WindowHeight = bounds.Height;
        }
    }
}

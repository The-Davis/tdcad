using System.IO;
using System.Windows.Threading;

namespace Tdcad.App.Services;

public sealed class ExternalFileWatcher : IDisposable
{
    private FileSystemWatcher? _watcher;
    private readonly DispatcherTimer _debounce;
    private string? _watchedPath;
    private DateTime _suppressUntilUtc = DateTime.MinValue;

    public event Action<string>? ExternalFileChanged;

    public ExternalFileWatcher(Dispatcher dispatcher)
    {
        _debounce = new DispatcherTimer(TimeSpan.FromMilliseconds(260), DispatcherPriority.Background, (_, _) =>
        {
            _debounce?.Stop();
            if (_watchedPath is not null && DateTime.UtcNow >= _suppressUntilUtc)
                ExternalFileChanged?.Invoke(_watchedPath);
        }, dispatcher);
        _debounce.Stop();
    }

    public void Watch(string? filePath)
    {
        Stop();
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;

        _watchedPath = Path.GetFullPath(filePath);
        string? dir = Path.GetDirectoryName(_watchedPath);
        string file = Path.GetFileName(_watchedPath);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return;

        _watcher = new FileSystemWatcher(dir, file)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
            EnableRaisingEvents = true
        };
        _watcher.Changed += OnFsEvent;
        _watcher.Created += OnFsEvent;
        _watcher.Renamed += OnFsEvent;
    }

    public void SuppressBriefly(int ms = 700) =>
        _suppressUntilUtc = DateTime.UtcNow.AddMilliseconds(ms);

    private void OnFsEvent(object sender, FileSystemEventArgs e)
    {
        if (DateTime.UtcNow < _suppressUntilUtc) return;
        _debounce.Dispatcher.BeginInvoke(() =>
        {
            _debounce.Stop();
            _debounce.Start();
        });
    }

    public void Stop()
    {
        _debounce.Stop();
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }
        _watchedPath = null;
    }

    public void Dispose() => Stop();
}

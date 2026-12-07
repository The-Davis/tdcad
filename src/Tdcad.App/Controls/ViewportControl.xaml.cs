using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OpenTK.Wpf;
using Tdcad.App.Rendering;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;
using Tdcad.Core.Scene;

namespace Tdcad.App.Controls;

public partial class ViewportControl : UserControl
{
    public ViewportCamera Camera { get; } = new();
    public Func<BuiltScene?>? SceneProvider { get; set; }
    public Func<SceneRenderData?>? RenderDataProvider { get; set; }
    public Func<ClipPlaneSettings?>? ClipPlaneProvider { get; set; }
    public Func<FacePickHit?>? WorkplaneProvider { get; set; }
    public Func<bool>? ShowGridProvider { get; set; }
    public Func<DesignModeProfile?>? ModeProfileProvider { get; set; }
    public Func<ReferenceOverlayData?>? ReferenceOverlayProvider { get; set; }

    public event Action<ViewportControl>? Activated;
    public event Action<ViewportControl, FacePickHit?, bool, bool>? ElementPicked;
    public event Action<ViewportControl>? MaximizeRequested;
    public event Action<ViewportControl>? PopOutRequested;

    private readonly GlSceneRenderer _renderer = new();
    private ViewPreset _lastFixedPreset = ViewPreset.IsoNE;
    private bool _suppressUiEvents;
    private bool _isPanning;
    private bool _isOrbiting;
    private Point _lastMouse;
    private bool _glStarted;
    private bool _useFallbackGl;
    private bool _fallbackRenderQueued;
    private OffscreenGlTarget? _fallbackTarget;

    private FrameworkElement ActiveSurface => _useFallbackGl ? FallbackGlHost : GlControl;

    private sealed record PendingSnapshot(string Path, int Width, int Height, CoolRenderStyle Style, bool TransparentBg, bool ForceCoolRender, Action<string>? OnDone);
    private PendingSnapshot? _pendingSnapshot;

    private static readonly SolidColorBrush ActiveBrush = new(Color.FromRgb(0x38, 0xBD, 0xF8));
    private static readonly SolidColorBrush InactiveBrush = new(Color.FromRgb(0x2C, 0x35, 0x45));

    public ViewportControl()
    {
        InitializeComponent();
        PopulateCombos();
        Loaded += OnLoaded;
    }

    public void HideWindowButtons()
    {
        PopOutButton.Visibility = Visibility.Collapsed;
        MaxButton.Visibility = Visibility.Collapsed;
    }

    public void SetActive(bool active)
    {
        OuterBorder.BorderBrush = active ? ActiveBrush : InactiveBrush;
        OuterBorder.BorderThickness = active ? new Thickness(2.0) : new Thickness(1.0);
    }

    public void Configure(ViewPreset preset, DisplayMode displayMode = DisplayMode.ShadedEdges)
    {
        Camera.SetPreset(preset);
        Camera.DisplayMode = displayMode;
        if (preset != ViewPreset.Free) _lastFixedPreset = preset;
        SyncHudFromCamera();
    }

    public void QueueSnapshotPng(string outputPath, int width, int height, CoolRenderStyle style, bool transparentBg, Action<string>? onDone = null, bool forceCoolRender = true)
    {
        _pendingSnapshot = new PendingSnapshot(outputPath, width, height, style, transparentBg, forceCoolRender, onDone);
        RequestRedraw();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_glStarted) return;
        _glStarted = true;

        bool forceFallback = string.Equals(
            Environment.GetEnvironmentVariable("TDCAD_GL_FALLBACK"),
            "1",
            StringComparison.OrdinalIgnoreCase);

        if (!forceFallback)
        {
            try
            {
                var settings = new GLWpfControlSettings
                {
                    MajorVersion = 3,
                    MinorVersion = 3,
                    Profile = OpenTK.Windowing.Common.ContextProfile.Core,
                    RenderContinuously = false
                };
                GlControl.Start(settings);
            }
            catch (PlatformNotSupportedException)
            {
                EnableFallbackGl();
            }
        }
        else
        {
            EnableFallbackGl();
        }

        SyncHudFromCamera();
        RequestRedraw();
    }

    private void EnableFallbackGl()
    {
        _useFallbackGl = true;
        _fallbackTarget = new OffscreenGlTarget();
        GlControl.Visibility = Visibility.Collapsed;
        FallbackGlHost.Visibility = Visibility.Visible;
    }

    public void RequestRedraw()
    {
        if (!_glStarted) return;

        if (_useFallbackGl)
        {
            if (_fallbackRenderQueued) return;
            _fallbackRenderQueued = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, RenderFallbackFrame);
        }
        else
        {
            GlControl.InvalidateVisual();
        }
    }

    private void FallbackGlImage_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_useFallbackGl)
            RequestRedraw();
    }

    private void RenderFallbackFrame()
    {
        _fallbackRenderQueued = false;
        if (!_useFallbackGl || _fallbackTarget is null || !IsLoaded) return;

        var dpi = VisualTreeHelper.GetDpi(this);
        int w = (int)System.Math.Round(FallbackGlHost.ActualWidth * dpi.DpiScaleX);
        int h = (int)System.Math.Round(FallbackGlHost.ActualHeight * dpi.DpiScaleY);
        if (w <= 0 || h <= 0) return;

        var bmp = _fallbackTarget.Render(w, h, RenderSceneIntoCurrentContext);
        if (bmp is not null && !ReferenceEquals(FallbackGlImage.Source, bmp))
            FallbackGlImage.Source = bmp;
    }

    public void DisposeRenderer()
    {
        if (_useFallbackGl)
        {
            try { OffscreenGlContext.EnsureCurrent(); } catch { }
            _renderer.Dispose();
            _fallbackTarget?.Dispose();
            _fallbackTarget = null;
        }
        else
        {
            _renderer.Dispose();
        }
    }

    private void PopulateCombos()
    {
        _suppressUiEvents = true;
        PresetCombo.ItemsSource = Enum.GetValues<ViewPreset>();
        DisplayModeCombo.ItemsSource = Enum.GetValues<DisplayMode>();
        CoolStyleCombo.ItemsSource = Enum.GetValues<CoolRenderStyle>();
        _suppressUiEvents = false;
        SyncHudFromCamera();
    }

    private void SyncHudFromCamera()
    {
        _suppressUiEvents = true;
        PresetCombo.SelectedItem = Camera.Preset;
        DisplayModeCombo.SelectedItem = Camera.DisplayMode;
        CoolStyleCombo.SelectedItem = Camera.CoolStyle;
        CoolStyleCombo.Visibility = Camera.DisplayMode == DisplayMode.CoolRender ? Visibility.Visible : Visibility.Collapsed;
        OrbitToggleButton.Content = Camera.CanOrbit ? "Free ↻" : "Fixed 🔒";
        ProjButton.Content = Camera.IsPerspective ? "Persp" : "Ortho";
        UpdateInfoLabel();
        _suppressUiEvents = false;
    }

    private void UpdateInfoLabel()
    {
        string modeHint = Camera.CanOrbit
            ? "Right-Drag: Orbit | Mid-Drag: Pan | Wheel: Zoom"
            : "Mid/Right-Drag: Pan | Wheel: Zoom (Angle Locked)";
        InfoLabel.Text = $"{Camera.Preset} | Dist {Camera.Distance:0.#} | {modeHint}";
    }

    public int RenderCount { get; private set; }
    public string LastGlError { get; private set; } = "None";

    private void GlControl_OnRender(TimeSpan delta)
    {
        int w = (int)System.Math.Max(1, GlControl.FrameBufferWidth);
        int h = (int)System.Math.Max(1, GlControl.FrameBufferHeight);
        RenderSceneIntoCurrentContext(w, h);
    }

    private void RenderSceneIntoCurrentContext(int w, int h)
    {
        RenderCount++;
        var data = RenderDataProvider?.Invoke();
        var clip = ClipPlaneProvider?.Invoke();

        // Execute queued HD snapshot while this viewport's OpenGL context is current
        if (_pendingSnapshot is { } snap)
        {
            _pendingSnapshot = null;
            var prevMode = Camera.DisplayMode;
            var prevStyle = Camera.CoolStyle;
            try
            {
                if (snap.ForceCoolRender)
                {
                    Camera.DisplayMode = DisplayMode.CoolRender;
                    Camera.CoolStyle = snap.Style;
                }
                _renderer.CaptureSnapshotPng(snap.Path, data, Camera, snap.Width, snap.Height, clip, snap.TransparentBg);
                snap.OnDone?.Invoke($"Rendered {snap.Width}x{snap.Height} PNG to {snap.Path}");
            }
            finally
            {
                Camera.DisplayMode = prevMode;
                Camera.CoolStyle = prevStyle;
            }
        }

        _renderer.RenderViewport(
            data,
            Camera,
            w,
            h,
            clip,
            WorkplaneProvider?.Invoke(),
            ShowGridProvider?.Invoke() ?? true,
            transparentBackground: false,
            modeProfile: ModeProfileProvider?.Invoke(),
            referenceOverlay: ReferenceOverlayProvider?.Invoke());
        LastGlError = OpenTK.Graphics.OpenGL4.GL.GetError().ToString();
    }

    private void GlControl_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        Activated?.Invoke(this);
        var surface = ActiveSurface;
        _lastMouse = e.GetPosition(surface);

        if (e.ChangedButton == MouseButton.Middle ||
            (e.ChangedButton == MouseButton.Left && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)))
        {
            _isPanning = true;
            surface.CaptureMouse();
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Right)
        {
            if (Camera.CanOrbit)
                _isOrbiting = true;
            else
                _isPanning = true;
            surface.CaptureMouse();
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Left)
        {
            var scene = SceneProvider?.Invoke();
            if (scene is not null)
            {
                var pos = e.GetPosition(surface);
                var ray = Camera.ScreenPointToRay(pos.X, pos.Y, surface.ActualWidth, surface.ActualHeight);
                double tol = System.Math.Max(0.15, Camera.Distance * 0.02);
                var hit = scene.Pick(ray, tol);
                bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
                ElementPicked?.Invoke(this, hit, ctrl, shift);
            }
            e.Handled = true;
        }
    }

    private void GlControl_OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning && !_isOrbiting) return;
        var surface = ActiveSurface;
        Point cur = e.GetPosition(surface);
        double dx = cur.X - _lastMouse.X;
        double dy = cur.Y - _lastMouse.Y;
        _lastMouse = cur;

        if (_isPanning)
        {
            Camera.PanPixels(dx, dy, surface.ActualWidth, surface.ActualHeight);
            UpdateInfoLabel();
            RequestRedraw();
        }
        else if (_isOrbiting)
        {
            Camera.OrbitPixels(dx, dy);
            UpdateInfoLabel();
            RequestRedraw();
        }
    }

    private void GlControl_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning || _isOrbiting)
        {
            _isPanning = false;
            _isOrbiting = false;
            ActiveSurface.ReleaseMouseCapture();
        }
    }

    private void GlControl_OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        Activated?.Invoke(this);
        Camera.ZoomByWheel(e.Delta);
        UpdateInfoLabel();
        RequestRedraw();
        e.Handled = true;
    }

    private void PresetCombo_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || PresetCombo.SelectedItem is not ViewPreset p) return;
        if (p != ViewPreset.Free) _lastFixedPreset = p;
        Camera.SetPreset(p);
        SyncHudFromCamera();
        RequestRedraw();
    }

    private void OrbitToggleButton_OnClick(object sender, RoutedEventArgs e)
    {
        Activated?.Invoke(this);
        if (Camera.CanOrbit)
            Camera.SetPreset(_lastFixedPreset);
        else
            Camera.SetPreset(ViewPreset.Free);
        SyncHudFromCamera();
        RequestRedraw();
    }

    private void DisplayModeCombo_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || DisplayModeCombo.SelectedItem is not DisplayMode dm) return;
        Camera.DisplayMode = dm;
        SyncHudFromCamera();
        RequestRedraw();
    }

    private void CoolStyleCombo_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || CoolStyleCombo.SelectedItem is not CoolRenderStyle cs) return;
        Camera.CoolStyle = cs;
        RequestRedraw();
    }

    private void ProjButton_OnClick(object sender, RoutedEventArgs e)
    {
        Camera.IsPerspective = !Camera.IsPerspective;
        SyncHudFromCamera();
        RequestRedraw();
    }

    private void FitButton_OnClick(object sender, RoutedEventArgs e) => FrameScene();

    public void FrameScene()
    {
        var scene = SceneProvider?.Invoke();
        if (scene is not null)
            Camera.FrameBounds(scene.TotalBounds);
        UpdateInfoLabel();
        RequestRedraw();
    }

    private void PopOutButton_OnClick(object sender, RoutedEventArgs e) => PopOutRequested?.Invoke(this);
    private void MaxButton_OnClick(object sender, RoutedEventArgs e) => MaximizeRequested?.Invoke(this);
}

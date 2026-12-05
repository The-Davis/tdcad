using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Tdcad.App.Controls;
using Tdcad.App.Dialogs;
using Tdcad.App.Rendering;
using Tdcad.App.Services;
using Tdcad.Core.Document;
using Tdcad.Core.Editing;
using Tdcad.Core.Export;
using Tdcad.Core.Greebling;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.App;

public partial class MainWindow : Window
{
    private TdcadDocument _document = new();
    private BuiltScene _scene = new();
    private SceneRenderData? _renderData;
    private readonly HashSet<int> _selectedLines = [];
    private readonly NudgeSettings _nudge = new();
    private readonly UndoRedoStack _undoRedo = new();
    private readonly ClipPlaneSettings _clipPlane = new();
    private FacePickHit? _activeWorkplane;
    private bool _showGrid = true;

    private readonly ViewportControl[] _viewports;
    private readonly List<DetachedViewportWindow> _detachedWindows = [];
    private ViewportControl _activeViewport;
    private ViewportControl? _maximizedViewport;

    private readonly DispatcherTimer _parseDebounce;
    private readonly ExternalFileWatcher _fileWatcher;
    private readonly UserSettings _settings;
    private bool _suppressEditorSync;
    private bool _suppressStepSync;
    private bool _isDirty;

    public MainWindow()
    {
        InitializeComponent();

        _settings = UserSettingsService.Load();
        UserSettingsService.ApplyWindowBounds(this, _settings);
        SourceInitialized += (_, _) => UserSettingsService.ApplyWindowState(this, _settings);

        CodeEditor.SyntaxHighlighting = TdcadSyntaxHighlighting.Create();
        CodeEditor.TextArea.Caret.PositionChanged += Caret_PositionChanged;

        _viewports = [VpTopLeft, VpTopRight, VpBotLeft, VpBotRight];
        _activeViewport = VpBotRight;

        // Default MLCad-inspired 4-viewport setup: 3 fixed orthogonal + 1 Free Cool Render showcase!
        VpTopLeft.Configure(ViewPreset.Top, DisplayMode.ShadedEdges);
        VpTopRight.Configure(ViewPreset.Front, DisplayMode.ShadedEdges);
        VpBotLeft.Configure(ViewPreset.Right, DisplayMode.ShadedEdges);
        VpBotRight.Configure(ViewPreset.Free, DisplayMode.CoolRender);

        foreach (var vp in _viewports)
            AttachViewport(vp);

        SetActiveViewport(VpBotRight);

        _parseDebounce = new DispatcherTimer(TimeSpan.FromMilliseconds(120), DispatcherPriority.Background, (_, _) =>
        {
            _parseDebounce?.Stop();
            RebuildFromEditorText(pushUndo: false);
        }, Dispatcher);
        _parseDebounce.Stop();

        _fileWatcher = new ExternalFileWatcher(Dispatcher);
        _fileWatcher.ExternalFileChanged += OnExternalFileChanged;

        Loaded += MainWindow_Loaded;
        Closing += (_, _) =>
        {
            UserSettingsService.CaptureWindowPlacement(this, _settings);
            if (!string.IsNullOrWhiteSpace(_document.FilePath))
                UserSettingsService.RememberFile(_settings, _document.FilePath);
            UserSettingsService.Save(_settings);
        };
        Closed += (_, _) =>
        {
            _fileWatcher.Dispose();
            foreach (var dw in _detachedWindows.ToArray()) dw.Close();
        };
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_settings.LastFilePath) && File.Exists(_settings.LastFilePath))
            {
                LoadDocumentFromFile(_settings.LastFilePath, frameAll: true);
                return;
            }

            string workspaceRoot = FindWorkspaceRoot();
            string samplePath = SampleAssets.EnsureSampleWorkspace(workspaceRoot);
            LoadDocumentFromFile(samplePath, frameAll: true);
        }
        catch
        {
            SetEditorText(SampleAssets.FrigateSampleTdcad, null, resetUndo: true, frameAll: true);
        }
    }

    private static string FindWorkspaceRoot()
    {
        string dir = AppContext.BaseDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 6 && cur is not null; i++)
        {
            if (File.Exists(System.IO.Path.Combine(cur.FullName, "tdcad.slnx")) ||
                File.Exists(System.IO.Path.Combine(cur.FullName, "tdcad.sln")))
                return cur.FullName;
            cur = cur.Parent;
        }
        return Environment.CurrentDirectory;
    }

    private void AttachViewport(ViewportControl vp)
    {
        vp.SceneProvider = () => _scene;
        vp.RenderDataProvider = () => _renderData;
        vp.ClipPlaneProvider = () => _clipPlane;
        vp.WorkplaneProvider = () => _activeWorkplane;
        vp.ShowGridProvider = () => _showGrid;
        vp.Activated += SetActiveViewport;
        vp.ElementPicked += Viewport_ElementPicked;
        vp.MaximizeRequested += ToggleMaximizeViewport;
        vp.PopOutRequested += PopOutViewport;
    }

    private void SetActiveViewport(ViewportControl vp)
    {
        _activeViewport = vp;
        foreach (var v in _viewports)
            v.SetActive(ReferenceEquals(v, vp));
        foreach (var dw in _detachedWindows)
            dw.Viewport.SetActive(ReferenceEquals(dw.Viewport, vp));
    }

    private void RedrawAllViewports()
    {
        foreach (var vp in _viewports)
            vp.RequestRedraw();
        foreach (var dw in _detachedWindows)
            dw.Viewport.RequestRedraw();
    }

    private void FrameAllViewports()
    {
        foreach (var vp in _viewports)
            vp.FrameScene();
        foreach (var dw in _detachedWindows)
            dw.Viewport.FrameScene();
    }

    private void LoadDocumentFromFile(string path, bool frameAll)
    {
        string text = File.ReadAllText(path);
        SetEditorText(text, path, resetUndo: true, frameAll: frameAll);
        _fileWatcher.Watch(path);
        UserSettingsService.RememberFile(_settings, path);
        _isDirty = false;
        UpdateTitle();
        StatusText.Text = $"Loaded {System.IO.Path.GetFileName(path)} (watching for external text edits)";
    }

    private string? GetPreferredDialogDirectory()
    {
        if (!string.IsNullOrWhiteSpace(_document.FilePath))
        {
            string? docDir = System.IO.Path.GetDirectoryName(_document.FilePath);
            if (!string.IsNullOrWhiteSpace(docDir) && Directory.Exists(docDir))
                return docDir;
        }
        if (!string.IsNullOrWhiteSpace(_settings.LastDirectory) && Directory.Exists(_settings.LastDirectory))
            return _settings.LastDirectory;
        return null;
    }

    private void SetEditorText(string text, string? filePath, bool resetUndo, bool frameAll)
    {
        if (resetUndo) _undoRedo.Clear();
        _document.FilePath = filePath;

        _suppressEditorSync = true;
        int prevCaret = System.Math.Min(CodeEditor.CaretOffset, text.Length);
        CodeEditor.Text = text;
        CodeEditor.CaretOffset = prevCaret;
        _suppressEditorSync = false;

        RebuildFromEditorText(pushUndo: false);
        if (frameAll) FrameAllViewports();
        UpdateTitle();
    }

    private void ApplyProgrammaticEdit(string newSource, string statusMessage)
    {
        _undoRedo.PushState(CodeEditor.Text);
        _isDirty = true;

        _suppressEditorSync = true;
        int prevLine = CodeEditor.TextArea.Caret.Line;
        CodeEditor.Text = newSource;
        if (prevLine >= 1 && prevLine <= CodeEditor.LineCount)
        {
            var docLine = CodeEditor.Document.GetLineByNumber(prevLine);
            CodeEditor.CaretOffset = docLine.Offset;
        }
        _suppressEditorSync = false;

        RebuildFromEditorText(pushUndo: false);
        StatusText.Text = statusMessage;
        UpdateTitle();
    }

    private void RebuildFromEditorText(bool pushUndo)
    {
        string? existingPath = _document.FilePath;
        _document = TdcadParser.Parse(CodeEditor.Text, existingPath);
        _scene = SceneBuilder.Build(_document);

        // Keep selection valid
        _selectedLines.RemoveWhere(ln => _document.GetLine(ln)?.Element is not GeometryElement);

        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath)
            ? System.IO.Path.GetDirectoryName(_document.FilePath)
            : null;

        _renderData = new SceneRenderData(_scene, baseDir, _selectedLines);
        RedrawAllViewports();

        UpdateDiagnosticsUi();
        RefreshMaterialsAndLayersUi();
        RefreshPartsLibraryUi();
        UpdateSelectionStatus();
        StatsStatusText.Text = $"{_scene.Triangles.Count:N0} tris | {_scene.Lines.Count(l => l.IsExplicitLine)} lines | {_scene.Points.Count} pts";
    }

    private void UpdateDiagnosticsUi()
    {
        if (_document.Diagnostics.Count == 0)
        {
            DiagnosticsBar.Visibility = Visibility.Collapsed;
            return;
        }
        DiagnosticsBar.Visibility = Visibility.Visible;
        var lines = _document.Diagnostics.Take(3)
            .Select(d => $"Line {d.LineNumber} [{d.Severity}]: {d.Message}");
        DiagnosticsText.Text = string.Join(Environment.NewLine, lines);
    }

    private void UpdateTitle()
    {
        string name = string.IsNullOrWhiteSpace(_document.FilePath)
            ? "Untitled.tdcad"
            : System.IO.Path.GetFileName(_document.FilePath);
        string dirty = _isDirty ? "*" : "";
        Title = $"TDCAD — {name}{dirty}";
        FileBadgeText.Text = $"{name}{dirty}";
    }

    private void UpdateSelectionStatus()
    {
        if (_selectedLines.Count == 0)
        {
            SelectionStatusText.Text = "No selection";
            return;
        }
        if (_selectedLines.Count == 1)
        {
            int ln = _selectedLines.First();
            var el = _document.GetLine(ln)?.Element;
            SelectionStatusText.Text = $"Selected Line {ln}: {el?.GetType().Name.Replace("Element", "") ?? "Element"}";
        }
        else
        {
            SelectionStatusText.Text = $"Selected {_selectedLines.Count} elements (lines {string.Join(", ", _selectedLines.Order().Take(6))})";
        }
    }

    // === Two-way Text <-> 3D Selection Sync ===

    private void Viewport_ElementPicked(ViewportControl vp, FacePickHit? hit, bool ctrlHeld, bool shiftHeld)
    {
        if (shiftHeld && hit is not null)
        {
            _activeWorkplane = hit;
            WorkplaneStatusText.Text = $"Active Face Workplane: Line {hit.SourceLineNumber} at ({hit.HitPoint.X:0.##}, {hit.HitPoint.Y:0.##}, {hit.HitPoint.Z:0.##}), Normal ({hit.FaceNormal.X:0.##}, {hit.FaceNormal.Y:0.##}, {hit.FaceNormal.Z:0.##})";
            StatusText.Text = "Stick-to-Face workplane aligned! New greebles & parts will snap flush to this surface.";
            RedrawAllViewports();
            return;
        }

        if (hit is null)
        {
            if (!ctrlHeld) _selectedLines.Clear();
        }
        else
        {
            if (ctrlHeld)
            {
                if (!_selectedLines.Add(hit.SourceLineNumber))
                    _selectedLines.Remove(hit.SourceLineNumber);
            }
            else
            {
                _selectedLines.Clear();
                _selectedLines.Add(hit.SourceLineNumber);
            }

            // Highlight & scroll line in built-in text editor
            ScrollEditorToLine(hit.SourceLineNumber);
        }

        RebuildSelectionRenderData();
        UpdateSelectionStatus();
        RedrawAllViewports();
    }

    private void RebuildSelectionRenderData()
    {
        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath)
            ? System.IO.Path.GetDirectoryName(_document.FilePath)
            : null;
        _renderData = new SceneRenderData(_scene, baseDir, _selectedLines);
    }

    private void ScrollEditorToLine(int lineNumber)
    {
        if (lineNumber < 1 || lineNumber > CodeEditor.LineCount) return;
        _suppressEditorSync = true;
        var line = CodeEditor.Document.GetLineByNumber(lineNumber);
        CodeEditor.Select(line.Offset, line.Length);
        CodeEditor.ScrollToLine(lineNumber);
        _suppressEditorSync = false;
    }

    private void Caret_PositionChanged(object? sender, EventArgs e)
    {
        if (_suppressEditorSync || !CodeEditor.TextArea.IsKeyboardFocusWithin) return;
        int lineNum = CodeEditor.TextArea.Caret.Line;
        var docLine = _document.GetLine(lineNum);
        if (docLine?.Element is GeometryElement && docLine.SubmodelScope is null)
        {
            _selectedLines.Clear();
            _selectedLines.Add(lineNum);
            RebuildSelectionRenderData();
            UpdateSelectionStatus();
            RedrawAllViewports();
        }
    }

    private void CodeEditor_TextChanged(object? sender, EventArgs e)
    {
        if (_suppressEditorSync) return;
        _isDirty = true;
        UpdateTitle();
        _parseDebounce.Stop();
        _parseDebounce.Start();
    }

    private void OnExternalFileChanged(string path)
    {
        if (!File.Exists(path)) return;
        try
        {
            string diskText = File.ReadAllText(path);
            if (diskText == CodeEditor.Text) return;
            _undoRedo.PushState(CodeEditor.Text);
            SetEditorText(diskText, path, resetUndo: false, frameAll: false);
            _isDirty = false;
            UpdateTitle();
            StatusText.Text = $"Reloaded external edit from {System.IO.Path.GetFileName(path)} (cameras preserved)";
        }
        catch { }
    }

    // === MLCad-Style Keyboard Controls ===

    private void Window_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        bool alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        bool inTextBox = Keyboard.FocusedElement is TextBox || CodeEditor.TextArea.IsKeyboardFocusWithin;

        // Global step presets F9–F12 always work!
        if (e.Key == Key.F9) { ApplyNudgePreset(0); e.Handled = true; return; }
        if (e.Key == Key.F10) { ApplyNudgePreset(1); e.Handled = true; return; }
        if (e.Key == Key.F11) { ApplyNudgePreset(2); e.Handled = true; return; }
        if (e.Key == Key.F12) { ApplyNudgePreset(3); e.Handled = true; return; }

        if (ctrl && e.Key == Key.S) { SaveFile_Click(sender, e); e.Handled = true; return; }
        if (ctrl && e.Key == Key.O) { OpenFile_Click(sender, e); e.Handled = true; return; }
        if (ctrl && e.Key == Key.N) { NewFile_Click(sender, e); e.Handled = true; return; }
        if (ctrl && e.Key == Key.M) { NumericTransform_Click(sender, e); e.Handled = true; return; }

        if (!inTextBox)
        {
            if (ctrl && e.Key == Key.Z) { Undo_Click(sender, e); e.Handled = true; return; }
            if (ctrl && e.Key == Key.Y) { Redo_Click(sender, e); e.Handled = true; return; }
            if (ctrl && e.Key == Key.D) { Duplicate_Click(sender, e); e.Handled = true; return; }
            if (e.Key == Key.Delete && _selectedLines.Count > 0) { DeleteSelected_Click(sender, e); e.Handled = true; return; }
            if (e.Key == Key.F && !ctrl) { _activeViewport.FrameScene(); e.Handled = true; return; }
        }

        // Viewport-aware keyboard nudging (works whenever not editing text, OR anytime with Alt held!)
        if ((!inTextBox || alt) && _selectedLines.Count > 0)
        {
            double mult = shift ? 10.0 : (ctrl ? 0.1 : 1.0);
            var (rightAxis, upAxis, depthAxis) = _activeViewport.Camera.GetCardinalNudgeAxes();

            Vec3? moveDir = e.Key switch
            {
                Key.Right => rightAxis,
                Key.Left => -rightAxis,
                Key.Up => upAxis,
                Key.Down => -upAxis,
                Key.PageUp => depthAxis,
                Key.PageDown => -depthAxis,
                _ => null
            };

            if (moveDir.HasValue)
            {
                Vec3 delta = new(
                    moveDir.Value.X * _nudge.StepX * mult,
                    moveDir.Value.Y * _nudge.StepY * mult,
                    moveDir.Value.Z * _nudge.StepZ * mult);
                NudgeSelected(delta);
                e.Handled = true;
                return;
            }

            if (!inTextBox && (e.Key == Key.Q || e.Key == Key.E))
            {
                double ang = (e.Key == Key.E ? 1.0 : -1.0) * _nudge.RotationStepDeg;
                Vec3 rot = shift ? new Vec3(ang, 0, 0) : (ctrl ? new Vec3(0, 0, ang) : new Vec3(0, ang, 0));
                RotateSelected(rot);
                e.Handled = true;
            }
        }
    }

    private void NudgeSelected(Vec3 delta)
    {
        if (_selectedLines.Count == 0)
        {
            StatusText.Text = "Click an element in any viewport (or a line in Text Editor) first to move it.";
            return;
        }
        string updated = TransformService.TranslateLines(CodeEditor.Text, _document, _selectedLines, delta);
        ApplyProgrammaticEdit(updated, $"Moved {_selectedLines.Count} element(s) by ({delta.X:0.###}, {delta.Y:0.###}, {delta.Z:0.###})");
    }

    private void RotateSelected(Vec3 deltaRotDeg)
    {
        if (_selectedLines.Count == 0) return;
        string updated = TransformService.RotateLines(CodeEditor.Text, _document, _selectedLines, deltaRotDeg);
        ApplyProgrammaticEdit(updated, $"Rotated {_selectedLines.Count} element(s) by ({deltaRotDeg.X:0.#}°, {deltaRotDeg.Y:0.#}°, {deltaRotDeg.Z:0.#}°)");
    }

    private void ApplyNudgePreset(int idx)
    {
        _nudge.ApplyPreset(idx);
        _suppressStepSync = true;
        StepXBox.Text = _nudge.StepX.ToString("0.###", CultureInfo.InvariantCulture);
        StepYBox.Text = _nudge.StepY.ToString("0.###", CultureInfo.InvariantCulture);
        StepZBox.Text = _nudge.StepZ.ToString("0.###", CultureInfo.InvariantCulture);
        RotStepBox.Text = _nudge.RotationStepDeg.ToString("0.###", CultureInfo.InvariantCulture);
        _suppressStepSync = false;
        StatusText.Text = $"Grid step set to {NudgeSettings.DefaultPresets[idx].Name} (ΔX={_nudge.StepX}, ΔY={_nudge.StepY}, ΔZ={_nudge.StepZ}, Rot={_nudge.RotationStepDeg}°)";
    }

    private void StepBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressStepSync || StepXBox is null || StepYBox is null || StepZBox is null || RotStepBox is null) return;
        if (double.TryParse(StepXBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double sx) && sx > 0) _nudge.StepX = sx;
        if (double.TryParse(StepYBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double sy) && sy > 0) _nudge.StepY = sy;
        if (double.TryParse(StepZBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double sz) && sz > 0) _nudge.StepZ = sz;
        if (double.TryParse(RotStepBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double rd) && rd > 0) _nudge.RotationStepDeg = rd;
    }

    private void PresetCoarse_Click(object s, RoutedEventArgs e) => ApplyNudgePreset(0);
    private void PresetMed_Click(object s, RoutedEventArgs e) => ApplyNudgePreset(1);
    private void PresetFine_Click(object s, RoutedEventArgs e) => ApplyNudgePreset(2);
    private void PresetMicro_Click(object s, RoutedEventArgs e) => ApplyNudgePreset(3);

    private void NudgeNegX_Click(object s, RoutedEventArgs e) => NudgeSelected(new Vec3(-_nudge.StepX, 0, 0));
    private void NudgePosX_Click(object s, RoutedEventArgs e) => NudgeSelected(new Vec3(_nudge.StepX, 0, 0));
    private void NudgeNegY_Click(object s, RoutedEventArgs e) => NudgeSelected(new Vec3(0, -_nudge.StepY, 0));
    private void NudgePosY_Click(object s, RoutedEventArgs e) => NudgeSelected(new Vec3(0, _nudge.StepY, 0));
    private void NudgeNegZ_Click(object s, RoutedEventArgs e) => NudgeSelected(new Vec3(0, 0, -_nudge.StepZ));
    private void NudgePosZ_Click(object s, RoutedEventArgs e) => NudgeSelected(new Vec3(0, 0, _nudge.StepZ));
    private void RotNegY_Click(object s, RoutedEventArgs e) => RotateSelected(new Vec3(0, -_nudge.RotationStepDeg, 0));
    private void RotPosY_Click(object s, RoutedEventArgs e) => RotateSelected(new Vec3(0, _nudge.RotationStepDeg, 0));

    private void ClipSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (ClipEnableCheck is null || ClipAxisCombo is null || ClipPosSlider is null || ClipInvertCheck is null) return;
        _clipPlane.Enabled = ClipEnableCheck.IsChecked == true;
        _clipPlane.Axis = ClipAxisCombo.SelectedIndex;
        _clipPlane.Position = ClipPosSlider.Value;
        _clipPlane.Invert = ClipInvertCheck.IsChecked == true;
        RedrawAllViewports();
    }

    // === Viewport Layout & Detached Windows ===

    private void ToggleMaximizeViewport(ViewportControl vp)
    {
        if (_maximizedViewport == vp)
        {
            _maximizedViewport = null;
            VpRow0.Height = new GridLength(1, GridUnitType.Star);
            VpRow1.Height = new GridLength(1, GridUnitType.Star);
            VpCol0.Width = new GridLength(1, GridUnitType.Star);
            VpCol1.Width = new GridLength(1, GridUnitType.Star);
            VpSplitRow.Height = new GridLength(4);
            VpSplitCol.Width = new GridLength(4);
            HGridSplitter.Visibility = Visibility.Visible;
            VGridSplitter.Visibility = Visibility.Visible;
            foreach (var v in _viewports) v.Visibility = Visibility.Visible;
        }
        else
        {
            _maximizedViewport = vp;
            bool top = vp == VpTopLeft || vp == VpTopRight;
            bool left = vp == VpTopLeft || vp == VpBotLeft;
            VpRow0.Height = top ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            VpRow1.Height = !top ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            VpCol0.Width = left ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            VpCol1.Width = !left ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            VpSplitRow.Height = new GridLength(0);
            VpSplitCol.Width = new GridLength(0);
            HGridSplitter.Visibility = Visibility.Collapsed;
            VGridSplitter.Visibility = Visibility.Collapsed;
            foreach (var v in _viewports)
                v.Visibility = ReferenceEquals(v, vp) ? Visibility.Visible : Visibility.Collapsed;
        }
        RedrawAllViewports();
    }

    private void PopOutViewport(ViewportControl sourceVp)
    {
        var win = new DetachedViewportWindow(sourceVp.Camera) { Owner = this };
        AttachViewport(win.Viewport);
        win.Closed += (_, _) => _detachedWindows.Remove(win);
        _detachedWindows.Add(win);
        win.Show();
        win.Viewport.RequestRedraw();
    }

    private void QuadLayout_Click(object s, RoutedEventArgs e)
    {
        if (_maximizedViewport is not null)
            ToggleMaximizeViewport(_maximizedViewport);
    }

    private void OpenDetachedWindow_Click(object s, RoutedEventArgs e) => PopOutViewport(_activeViewport);
    private void FrameAll_Click(object s, RoutedEventArgs e) => FrameAllViewports();

    private void ResetDefaultViews_Click(object s, RoutedEventArgs e)
    {
        VpTopLeft.Configure(ViewPreset.Top, DisplayMode.ShadedEdges);
        VpTopRight.Configure(ViewPreset.Front, DisplayMode.ShadedEdges);
        VpBotLeft.Configure(ViewPreset.Right, DisplayMode.ShadedEdges);
        VpBotRight.Configure(ViewPreset.Free, DisplayMode.CoolRender);
        FrameAllViewports();
    }

    private void ToggleGrid_Click(object s, RoutedEventArgs e)
    {
        _showGrid = GridToggleMenu.IsChecked;
        RedrawAllViewports();
    }

    // === File & Export Operations ===

    private void NewFile_Click(object s, RoutedEventArgs e)
    {
        string template = """
            # New TDCAD Sci-Fi Model
            UNIT meters

            MAT hull_gray   COLOR #7A8696  ROUGH 0.45  METAL 0.60
            MAT canopy      COLOR #48C4FF  ALPHA 0.30  ROUGH 0.10
            MAT engine_glow COLOR #38E0FF  EMISSIVE 3.5

            LAYER hull
            LAYER interior

            BOX hull_gray   POS 0 0 0  SIZE 4 2 6  LAYER hull
            """;
        _fileWatcher.Stop();
        _activeWorkplane = null;
        _selectedLines.Clear();
        SetEditorText(template, null, resetUndo: true, frameAll: true);
        _isDirty = false;
        UpdateTitle();
    }

    private void OpenFile_Click(object s, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Title = "Open TDCAD Model",
            Filter = "TDCAD Models (*.tdcad;*.txt)|*.tdcad;*.txt|All Files (*.*)|*.*"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            ofd.InitialDirectory = initDir;
        if (ofd.ShowDialog(this) == true)
            LoadDocumentFromFile(ofd.FileName, frameAll: true);
    }

    private void LoadSample_Click(object s, RoutedEventArgs e)
    {
        string samplePath = SampleAssets.EnsureSampleWorkspace(FindWorkspaceRoot());
        LoadDocumentFromFile(samplePath, frameAll: true);
    }

    private void SaveFile_Click(object s, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_document.FilePath))
        {
            SaveAsFile_Click(s, e);
            return;
        }
        _fileWatcher.SuppressBriefly(800);
        File.WriteAllText(_document.FilePath, CodeEditor.Text);
        UserSettingsService.RememberFile(_settings, _document.FilePath);
        _isDirty = false;
        UpdateTitle();
        StatusText.Text = $"Saved {_document.FilePath}";
    }

    private void SaveAsFile_Click(object s, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "Save TDCAD Model",
            Filter = "TDCAD Model (*.tdcad)|*.tdcad|All Files (*.*)|*.*",
            DefaultExt = ".tdcad"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            sfd.InitialDirectory = initDir;
        if (sfd.ShowDialog(this) == true)
        {
            _document.FilePath = sfd.FileName;
            _fileWatcher.SuppressBriefly(800);
            File.WriteAllText(sfd.FileName, CodeEditor.Text);
            _fileWatcher.Watch(sfd.FileName);
            UserSettingsService.RememberFile(_settings, sfd.FileName);
            _isDirty = false;
            UpdateTitle();
            StatusText.Text = $"Saved {sfd.FileName}";
        }
    }

    private void ExportPovRay_Click(object s, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "Export POV-Ray Scene",
            Filter = "POV-Ray Scene (*.pov)|*.pov",
            DefaultExt = ".pov",
            FileName = "model.pov"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            sfd.InitialDirectory = initDir;
        if (sfd.ShowDialog(this) == true)
        {
            string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : null;
            string pov = PovRayExporter.Export(_scene, _activeViewport.Camera.ToExportInfo(), baseDir);
            File.WriteAllText(sfd.FileName, pov);
            StatusText.Text = $"Exported POV-Ray scene to {sfd.FileName}";
        }
    }

    private void ExportGlb_Click(object s, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "Export glTF 2.0 Binary (Blender Cycles / 3D Viewer)",
            Filter = "glTF Binary (*.glb)|*.glb",
            DefaultExt = ".glb",
            FileName = "model.glb"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            sfd.InitialDirectory = initDir;
        if (sfd.ShowDialog(this) == true)
        {
            string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : null;
            byte[] glb = GltfExporter.ExportGlb(_scene, baseDir);
            File.WriteAllBytes(sfd.FileName, glb);
            StatusText.Text = $"Exported glTF 2.0 ({glb.Length / 1024.0:0.#} KB) to {sfd.FileName} — ready for Blender Cycles!";
        }
    }

    private void ExportObj_Click(object s, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Title = "Export Wavefront OBJ",
            Filter = "Wavefront OBJ (*.obj)|*.obj",
            DefaultExt = ".obj",
            FileName = "model.obj"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            sfd.InitialDirectory = initDir;
        if (sfd.ShowDialog(this) == true)
        {
            string mtlName = System.IO.Path.GetFileNameWithoutExtension(sfd.FileName) + ".mtl";
            string mtlPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(sfd.FileName)!, mtlName);
            var (obj, mtl) = ObjExporter.Export(_scene, mtlName);
            File.WriteAllText(sfd.FileName, obj);
            File.WriteAllText(mtlPath, mtl);
            StatusText.Text = $"Exported OBJ + MTL to {sfd.FileName}";
        }
    }

    private void RenderSnapshot_Click(object s, RoutedEventArgs e)
    {
        var opts = ActionDialogs.ShowSnapshotDialog(this, _activeViewport.Camera.CoolStyle);
        if (opts is null) return;

        var sfd = new SaveFileDialog
        {
            Title = "Save Cool Render PNG Snapshot",
            Filter = "PNG Image (*.png)|*.png",
            DefaultExt = ".png",
            FileName = "tdcad_render.png"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            sfd.InitialDirectory = initDir;
        if (sfd.ShowDialog(this) != true) return;

        _activeViewport.QueueSnapshotPng(
            sfd.FileName,
            opts.Value.Width,
            opts.Value.Height,
            opts.Value.Style,
            opts.Value.TransparentBg,
            msg => Dispatcher.BeginInvoke(() => StatusText.Text = msg));
    }

    private void Exit_Click(object s, RoutedEventArgs e) => Close();

    // === Edit & Insert Commands ===

    private void Undo_Click(object s, RoutedEventArgs e)
    {
        string? prev = _undoRedo.Undo(CodeEditor.Text);
        if (prev is null) return;
        _suppressEditorSync = true;
        CodeEditor.Text = prev;
        _suppressEditorSync = false;
        RebuildFromEditorText(pushUndo: false);
        StatusText.Text = "Undid last edit.";
    }

    private void Redo_Click(object s, RoutedEventArgs e)
    {
        string? next = _undoRedo.Redo(CodeEditor.Text);
        if (next is null) return;
        _suppressEditorSync = true;
        CodeEditor.Text = next;
        _suppressEditorSync = false;
        RebuildFromEditorText(pushUndo: false);
        StatusText.Text = "Redid edit.";
    }

    private void Duplicate_Click(object s, RoutedEventArgs e)
    {
        if (_selectedLines.Count == 0) return;
        string updated = TransformService.DuplicateLines(CodeEditor.Text, _document, _selectedLines, new Vec3(_nudge.StepX, 0, 0));
        ApplyProgrammaticEdit(updated, $"Duplicated {_selectedLines.Count} element(s).");
    }

    private void DeleteSelected_Click(object s, RoutedEventArgs e)
    {
        if (_selectedLines.Count == 0) return;
        string updated = TransformService.DeleteLines(CodeEditor.Text, _selectedLines);
        _selectedLines.Clear();
        ApplyProgrammaticEdit(updated, "Deleted selected element(s).");
    }

    private void NumericTransform_Click(object s, RoutedEventArgs e)
    {
        if (_selectedLines.Count == 0)
        {
            MessageBox.Show(this, "Select one or more elements first.", "Numeric Transform", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (ActionDialogs.ShowNumericTransform(this, out var dp, out var dr))
        {
            string src = CodeEditor.Text;
            var doc = _document;
            if (dp.LengthSquared > 1e-12)
            {
                src = TransformService.TranslateLines(src, doc, _selectedLines, dp);
                doc = TdcadParser.Parse(src, _document.FilePath);
            }
            if (dr.LengthSquared > 1e-12)
                src = TransformService.RotateLines(src, doc, _selectedLines, dr);
            ApplyProgrammaticEdit(src, "Applied numeric transform.");
        }
    }

    private void ExplodeSelected_Click(object s, RoutedEventArgs e)
    {
        if (_selectedLines.Count != 1)
        {
            MessageBox.Show(this, "Select a single BOX or GREEBLE element to explode/bake into individual editable lines.", "Explode Element", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        int ln = _selectedLines.First();
        string updated = TransformService.ExplodeLine(CodeEditor.Text, _document, ln);
        if (updated != CodeEditor.Text)
            ApplyProgrammaticEdit(updated, $"Exploded line {ln} into editable lines.");
    }

    private void AppendElementLines(IEnumerable<TdcadElement> elements, string status)
    {
        var newLines = elements.Select(el => TdcadSerializer.SerializeElement(el)).ToList();
        if (newLines.Count == 0) return;

        string sep = CodeEditor.Text.EndsWith('\n') || string.IsNullOrEmpty(CodeEditor.Text) ? "" : Environment.NewLine;
        int startLine = CodeEditor.LineCount + (string.IsNullOrEmpty(sep) ? 0 : 1);
        string updated = CodeEditor.Text + sep + string.Join(Environment.NewLine, newLines);
        ApplyProgrammaticEdit(updated, status);

        _selectedLines.Clear();
        for (int i = 0; i < newLines.Count; i++)
            _selectedLines.Add(startLine + i);
        RebuildSelectionRenderData();
        ScrollEditorToLine(startLine);
        UpdateSelectionStatus();
        RedrawAllViewports();
    }

    private (Vec3 Pos, Vec3 Rot) GetPlacementPose(double yOffset = 0)
    {
        if (_activeWorkplane is not null)
        {
            Vec3 rot = TransformService.ComputeFaceAlignedEulerDeg(_activeWorkplane);
            Vec3 pos = _activeWorkplane.HitPoint + _activeWorkplane.FaceNormal * yOffset;
            return (pos, rot);
        }
        return (new Vec3(0, yOffset, 0), Vec3.Zero);
    }

    private string DefaultMat() => _document.Materials.ContainsKey("hull_plated") ? "hull_plated" : "hull_gray";

    private void InsertPt_Click(object s, RoutedEventArgs e)
    {
        var (pos, _) = GetPlacementPose(0);
        int idx = _scene.Points.Count + 1;
        AppendElementLines([new PtElement { Name = $"pt_{idx}", Position = pos }], "Inserted PT anchor.");
    }

    private void InsertLine_Click(object s, RoutedEventArgs e)
    {
        var (pos, _) = GetPlacementPose(0);
        AppendElementLines([new LineElement { Material = "glow_cyan", P1 = pos, P2 = pos + new Vec3(0, 0, 3) }], "Inserted LINE.");
    }

    private void InsertTri_Click(object s, RoutedEventArgs e)
    {
        var (pos, _) = GetPlacementPose(0);
        AppendElementLines([new TriElement { Material = DefaultMat(), P1 = pos + new Vec3(-1.5, 0, 0), P2 = pos + new Vec3(1.5, 0, 0), P3 = pos + new Vec3(0, 2, 0) }], "Inserted TRI.");
    }

    private void InsertQuad_Click(object s, RoutedEventArgs e)
    {
        var (pos, _) = GetPlacementPose(0);
        AppendElementLines([new QuadElement { Material = DefaultMat(), P1 = pos + new Vec3(-1.5, 0, -1.5), P2 = pos + new Vec3(1.5, 0, -1.5), P3 = pos + new Vec3(1.5, 0, 1.5), P4 = pos + new Vec3(-1.5, 0, 1.5) }], "Inserted QUAD.");
    }

    private void InsertBox_Click(object s, RoutedEventArgs e)
    {
        var (pos, rot) = GetPlacementPose(0.5);
        AppendElementLines([new BoxElement { Material = DefaultMat(), Position = pos, Size = new Vec3(2, 1, 2), RotationDeg = rot }], "Inserted BOX.");
    }

    private void InsertWedge_Click(object s, RoutedEventArgs e)
    {
        var (pos, rot) = GetPlacementPose(0.5);
        AppendElementLines([new WedgeElement { Material = DefaultMat(), Position = pos, Size = new Vec3(2, 1, 2.5), RotationDeg = rot }], "Inserted WEDGE.");
    }

    private void InsertCyl_Click(object s, RoutedEventArgs e)
    {
        var (pos, rot) = GetPlacementPose(0.6);
        AppendElementLines([new CylElement { Material = DefaultMat(), Position = pos, Radius = 0.6, Length = 1.2, Segments = 20, RotationDeg = rot }], "Inserted CYL.");
    }

    private void InsertExternalRef_Click(object s, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Title = "Insert External Sub-Model (.tdcad)",
            Filter = "TDCAD Models (*.tdcad)|*.tdcad|All Files (*.*)|*.*"
        };
        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : null;
        if (!string.IsNullOrWhiteSpace(baseDir) && Directory.Exists(baseDir))
            ofd.InitialDirectory = baseDir;

        if (ofd.ShowDialog(this) == true)
        {
            string target = ofd.FileName;
            if (!string.IsNullOrWhiteSpace(baseDir))
            {
                try { target = System.IO.Path.GetRelativePath(baseDir, target).Replace('\\', '/'); } catch { }
            }
            var (pos, rot) = GetPlacementPose(0);
            AppendElementLines([new RefElement { Target = target, Position = pos, RotationDeg = rot }], $"Inserted external sub-model {target}");
        }
    }

    // === Materials & Cutaway Layers Tab ===

    private void RefreshMaterialsAndLayersUi()
    {
        string? prevSelected = (MaterialsList.SelectedItem as FrameworkElement)?.Tag as string;
        MaterialsList.Items.Clear();

        foreach (var mat in _document.Materials.Values.OrderBy(m => m.Name))
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Tag = mat.Name, Margin = new Thickness(2) };
            var swatch = new Rectangle
            {
                Width = 16,
                Height = 16,
                RadiusX = 3,
                RadiusY = 3,
                Stroke = Brushes.Gray,
                StrokeThickness = 1,
                Fill = new SolidColorBrush(Color.FromArgb(
                    (byte)(mat.Alpha * 255),
                    (byte)(mat.Color.R * 255),
                    (byte)(mat.Color.G * 255),
                    (byte)(mat.Color.B * 255))),
                Margin = new Thickness(0, 0, 8, 0)
            };
            string tags = "";
            if (!string.IsNullOrWhiteSpace(mat.TexturePath)) tags += " [TEX]";
            if (mat.Alpha < 0.99f) tags += $" [α={mat.Alpha:0.##}]";
            if (mat.Emissive > 0.05f) tags += " [GLOW]";

            var tb = new TextBlock { Text = $"{mat.Name}{tags}", VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            sp.Children.Add(swatch);
            sp.Children.Add(tb);
            MaterialsList.Items.Add(sp);
            if (mat.Name == prevSelected) MaterialsList.SelectedItem = sp;
        }

        // Layers panel with instant Visible & Cutaway toggles
        LayersPanel.Children.Clear();
        var allLayerNames = new HashSet<string>(_document.Layers.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var l in _document.Lines)
            if (l.Element is GeometryElement g) allLayerNames.Add(g.Layer);

        foreach (string layerName in allLayerNames.OrderBy(x => x))
        {
            var layer = _document.ResolveLayer(layerName);
            var row = new DockPanel { Margin = new Thickness(2, 3, 2, 3) };

            var cutawayCb = new CheckBox
            {
                Content = "Cutaway",
                IsChecked = layer.Cutaway,
                Margin = new Thickness(8, 0, 0, 0),
                FontSize = 11.5
            };
            DockPanel.SetDock(cutawayCb, Dock.Right);

            var visCb = new CheckBox
            {
                Content = layerName,
                IsChecked = !layer.Hidden,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };

            string captured = layerName;
            visCb.Click += (_, _) => UpdateLayerState(captured, hidden: visCb.IsChecked != true, cutaway: cutawayCb.IsChecked == true);
            cutawayCb.Click += (_, _) => UpdateLayerState(captured, hidden: visCb.IsChecked != true, cutaway: cutawayCb.IsChecked == true);

            row.Children.Add(cutawayCb);
            row.Children.Add(visCb);
            LayersPanel.Children.Add(row);
        }
    }

    private void UpdateLayerState(string layerName, bool hidden, bool cutaway)
    {
        var updatedLayer = new LayerDef { Name = layerName, Hidden = hidden, Cutaway = cutaway, Alpha = 0.22f };
        var existingLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals(layerName, StringComparison.OrdinalIgnoreCase));

        string newSource;
        if (existingLine is not null)
        {
            newSource = TdcadSerializer.ReplaceLineInSource(CodeEditor.Text, existingLine.LineNumber, updatedLayer);
        }
        else
        {
            string lineText = TdcadSerializer.SerializeElement(updatedLayer);
            newSource = lineText + Environment.NewLine + CodeEditor.Text;
        }
        ApplyProgrammaticEdit(newSource, $"Updated layer '{layerName}' (Hidden={hidden}, Cutaway={cutaway})");
    }

    private void NewMaterial_Click(object s, RoutedEventArgs e)
    {
        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : null;
        var mat = ActionDialogs.ShowMaterialEditor(this, null, baseDir);
        if (mat is null) return;
        UpsertMaterialLine(mat);
    }

    private void EditSelectedMaterial_Click(object s, RoutedEventArgs e)
    {
        string? matName = (MaterialsList.SelectedItem as FrameworkElement)?.Tag as string;
        if (string.IsNullOrWhiteSpace(matName) || !_document.Materials.TryGetValue(matName, out var existing)) return;
        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : null;
        var edited = ActionDialogs.ShowMaterialEditor(this, existing, baseDir);
        if (edited is null) return;
        UpsertMaterialLine(edited);
    }

    private void UpsertMaterialLine(MaterialDef mat)
    {
        var existingLine = _document.Lines.FirstOrDefault(l => l.Element is MaterialDef md && md.Name.Equals(mat.Name, StringComparison.OrdinalIgnoreCase));
        string newSource;
        if (existingLine is not null)
        {
            newSource = TdcadSerializer.ReplaceLineInSource(CodeEditor.Text, existingLine.LineNumber, mat);
        }
        else
        {
            string lineText = TdcadSerializer.SerializeElement(mat);
            // Insert near top after UNIT/MAT directives
            var lines = CodeEditor.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
            int insertAt = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].TrimStart().ToUpperInvariant();
                if (t.StartsWith('#') || t.StartsWith("UNIT ") || t.StartsWith("MAT "))
                    insertAt = i + 1;
                else if (!string.IsNullOrWhiteSpace(t))
                    break;
            }
            lines.Insert(insertAt, lineText);
            newSource = string.Join(Environment.NewLine, lines);
        }
        ApplyProgrammaticEdit(newSource, $"Updated material '{mat.Name}'.");
    }

    private void ApplySelectedMaterial_Click(object s, RoutedEventArgs e)
    {
        string? matName = (MaterialsList.SelectedItem as FrameworkElement)?.Tag as string;
        if (string.IsNullOrWhiteSpace(matName) || _selectedLines.Count == 0) return;
        string updated = TransformService.SetMaterialOnLines(CodeEditor.Text, _document, _selectedLines, matName);
        ApplyProgrammaticEdit(updated, $"Applied material '{matName}' to {_selectedLines.Count} element(s).");
    }

    private void MaterialsList_DoubleClick(object s, MouseButtonEventArgs e)
    {
        if (_selectedLines.Count > 0) ApplySelectedMaterial_Click(s, e);
        else EditSelectedMaterial_Click(s, e);
    }

    // === Greebling & Sub-Models Tab ===

    private void ClearWorkplane_Click(object s, RoutedEventArgs e)
    {
        _activeWorkplane = null;
        WorkplaneStatusText.Text = "Shift+Click any polygon face in a viewport to align new greebles & sub-models flush onto angled armor plates.";
        RedrawAllViewports();
    }

    private void InsertQuickGreeble(GreebleStyle style)
    {
        var (pos, rot) = GetPlacementPose(0);
        var g = new GreebleElement
        {
            Material = DefaultMat(),
            AccentMaterial = "hull_dark",
            Position = pos,
            Size = new Vec3(3.2, 0.2, 2.4),
            RotationDeg = rot,
            Style = style,
            Density = 4,
            Height = 0.2,
            Seed = Random.Shared.Next(1, 9999)
        };
        AppendElementLines([g], $"Added {style} greeble patch.");
    }

    private void QuickGreeblePanels_Click(object s, RoutedEventArgs e) => InsertQuickGreeble(GreebleStyle.Panels);
    private void QuickGreebleRibs_Click(object s, RoutedEventArgs e) => InsertQuickGreeble(GreebleStyle.Ribs);
    private void QuickGreebleVents_Click(object s, RoutedEventArgs e) => InsertQuickGreeble(GreebleStyle.Vents);
    private void QuickGreebleScatter_Click(object s, RoutedEventArgs e) => InsertQuickGreeble(GreebleStyle.Scatter);

    private void InsertGreeble_Click(object s, RoutedEventArgs e)
    {
        var res = ActionDialogs.ShowGreebleDialog(this, _document.Materials.Keys.OrderBy(x => x), _activeWorkplane);
        if (res is null) return;
        if (res.Value.BakeToLines)
        {
            var baked = GreebleGenerator.BakeToWorldElements(res.Value.Element);
            AppendElementLines(baked, $"Baked {baked.Count} editable greeble lines.");
        }
        else
        {
            AppendElementLines([res.Value.Element], $"Inserted {res.Value.Element.Style} greeble patch.");
        }
    }

    private void BuildPipeFromPts_Click(object s, RoutedEventArgs e)
    {
        var pts = _selectedLines.Order()
            .Select(ln => _document.GetLine(ln)?.Element as PtElement)
            .Where(p => p is not null)
            .Select(p => p!.Position)
            .ToList();

        if (pts.Count < 2)
        {
            // Fallback: use all PT elements in document if fewer than 2 selected
            pts = _document.Lines
                .Where(l => l.SubmodelScope is null && l.Element is PtElement)
                .Select(l => ((PtElement)l.Element!).Position)
                .ToList();
        }

        if (pts.Count < 2)
        {
            MessageBox.Show(this, "Place or select at least 2 PT (Point) elements to route a sci-fi pipe/conduit between them.", "Pipe Builder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var pipeEls = GreebleGenerator.BuildPipeRun(pts, 0.14, "hull_dark");
        AppendElementLines(pipeEls, $"Generated conduit run across {pts.Count} points ({pipeEls.Count} elements).");
    }

    private void RefreshPartsLibraryUi()
    {
        PartsLibraryList.Items.Clear();

        // 1. Inline submodels
        foreach (string sm in _document.Submodels.Keys.OrderBy(x => x))
            PartsLibraryList.Items.Add($"#{sm}");

        // 2. External parts/*.tdcad next to current document
        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : null;
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            string partsDir = System.IO.Path.Combine(baseDir, "parts");
            if (Directory.Exists(partsDir))
            {
                foreach (string file in Directory.GetFiles(partsDir, "*.tdcad").OrderBy(x => x))
                {
                    string rel = System.IO.Path.GetRelativePath(baseDir, file).Replace('\\', '/');
                    PartsLibraryList.Items.Add(rel);
                }
            }
        }
    }

    private void InsertSelectedPart_Click(object s, RoutedEventArgs e)
    {
        if (PartsLibraryList.SelectedItem is not string target) return;
        var (pos, rot) = GetPlacementPose(0);
        AppendElementLines([new RefElement { Target = target, Position = pos, RotationDeg = rot }], $"Inserted part {target}.");
    }

    private void PartsLibraryList_DoubleClick(object s, MouseButtonEventArgs e) => InsertSelectedPart_Click(s, e);

    private void SaveSelectionAsSubmodel_Click(object s, RoutedEventArgs e)
    {
        if (_selectedLines.Count == 0)
        {
            MessageBox.Show(this, "Select one or more elements to package into a reusable inline SUBMODEL.", "Save as Sub-Model", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string smName = $"part_{_document.Submodels.Count + 1}";
        var geomLines = _selectedLines.Order()
            .Select(ln => _document.GetLine(ln)?.Element as GeometryElement)
            .Where(g => g is not null)
            .Cast<GeometryElement>()
            .ToList();

        if (geomLines.Count == 0) return;

        // Compute bounding center to normalize sub-model around origin
        var bounds = BBox.Empty;
        foreach (int ln in _selectedLines)
            if (_scene.ElementBounds.TryGetValue(ln, out var eb)) bounds.Expand(eb);
        Vec3 center = bounds.IsValid ? bounds.Center : Vec3.Zero;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine();
        sb.AppendLine($"BEGIN SUBMODEL {smName}");
        foreach (var g in geomLines)
        {
            var centered = TransformService.Translate(g, -center);
            sb.AppendLine("  " + TdcadSerializer.SerializeElement(centered));
        }
        sb.AppendLine("END SUBMODEL");
        sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement { Target = $"#{smName}", Position = center }));

        string withoutOld = TransformService.DeleteLines(CodeEditor.Text, _selectedLines);
        _selectedLines.Clear();
        ApplyProgrammaticEdit(withoutOld + sb.ToString(), $"Packaged {geomLines.Count} element(s) into reusable sub-model #{smName}.");
    }
}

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
using Tdcad.Core.FilmStudio;
using Tdcad.Core.Greebling;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;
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
    private DesignMode _activeMode = DesignMode.Starships;
    private DesignModeProfile _activeProfile = DesignModeCatalog.Get(DesignMode.Starships);
    private ReferenceOverlayData _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Starships);
    private bool _showReferenceOverlay;
    private bool _liveSymmetryX;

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
    private bool _isExportingBlender;

    public MainWindow()
    {
        InitializeComponent();

        _settings = UserSettingsService.Load();
        UserSettingsService.ApplyWindowBounds(this, _settings);
        SourceInitialized += (_, _) => UserSettingsService.ApplyWindowState(this, _settings);

        CodeEditor.SyntaxHighlighting = TdcadSyntaxHighlighting.Create();
        CodeEditor.Options.HighlightCurrentLine = true;
        CodeEditor.TextArea.Caret.PositionChanged += Caret_PositionChanged;
        CodeEditor.TextArea.SelectionChanged += Editor_SelectionChanged;
        CodeEditor.PreviewMouseLeftButtonUp += CodeEditor_PreviewMouseLeftButtonUp;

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

        // Restore persisted design mode & scale overlay toggle
        if (Enum.TryParse<DesignMode>(_settings.LastDesignMode, true, out var savedMode))
            _activeMode = savedMode;
        _showReferenceOverlay = _settings.ShowReferenceOverlay;
        ScaleOverlayCheck.IsChecked = _showReferenceOverlay;
        _liveSymmetryX = _settings.LiveSymmetryX;
        LiveSymmetryCheck.IsChecked = _liveSymmetryX;
        SetDesignMode(_activeMode, announce: false);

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
            _settings.LastDesignMode = _activeMode.ToString();
            _settings.ShowReferenceOverlay = _showReferenceOverlay;
            _settings.LiveSymmetryX = _liveSymmetryX;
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
            var cmdArgs = Environment.GetCommandLineArgs();
            int movieIdx = Array.FindIndex(cmdArgs, a => a.Equals("--render-movie", StringComparison.OrdinalIgnoreCase));
            if (movieIdx >= 0 && movieIdx + 1 < cmdArgs.Length)
            {
                string outMp4 = cmdArgs[movieIdx + 1];
                double dur = (movieIdx + 2 < cmdArgs.Length && double.TryParse(cmdArgs[movieIdx + 2], CultureInfo.InvariantCulture, out double dv)) ? dv : 15.0;
                int seed = (movieIdx + 3 < cmdArgs.Length && int.TryParse(cmdArgs[movieIdx + 3], CultureInfo.InvariantCulture, out int sv)) ? sv : 1337;
                int width = (movieIdx + 4 < cmdArgs.Length && int.TryParse(cmdArgs[movieIdx + 4], CultureInfo.InvariantCulture, out int wv)) ? wv : 1280;
                int height = (movieIdx + 5 < cmdArgs.Length && int.TryParse(cmdArgs[movieIdx + 5], CultureInfo.InvariantCulture, out int hv)) ? hv : 720;
                int fps = (movieIdx + 6 < cmdArgs.Length && int.TryParse(cmdArgs[movieIdx + 6], CultureInfo.InvariantCulture, out int fv)) ? fv : 30;
                string? keyframeDir = (movieIdx + 7 < cmdArgs.Length && !string.IsNullOrWhiteSpace(cmdArgs[movieIdx + 7]) && cmdArgs[movieIdx + 7] != "-") ? cmdArgs[movieIdx + 7] : null;
                string scenarioId = (movieIdx + 8 < cmdArgs.Length && !string.IsNullOrWhiteSpace(cmdArgs[movieIdx + 8])) ? cmdArgs[movieIdx + 8] : "avenger_showcase";

                string modelDir = FilmStudioRegistry.ResolveDefaultAvengerModelDirectory(FindWorkspaceRoot());
                var autoOpts = new FilmStudioDialog.AutoExportOptions(outMp4, dur, seed, width, height, fps, keyframeDir, scenarioId);
                var studio = new FilmStudioDialog(modelDir, autoOpts) { Owner = this };
                studio.ShowDialog();
                Dispatcher.BeginInvoke(Close);
                return;
            }

            int snapIdx = Array.FindIndex(cmdArgs, a => a.Equals("--snapshot", StringComparison.OrdinalIgnoreCase));
            if (snapIdx >= 0 && snapIdx + 2 < cmdArgs.Length)
            {
                string inFile = cmdArgs[snapIdx + 1];
                string outPng = cmdArgs[snapIdx + 2];
                double yaw = (snapIdx + 3 < cmdArgs.Length && double.TryParse(cmdArgs[snapIdx + 3], CultureInfo.InvariantCulture, out double yv)) ? yv : 42.0;
                double pitch = (snapIdx + 4 < cmdArgs.Length && double.TryParse(cmdArgs[snapIdx + 4], CultureInfo.InvariantCulture, out double pv)) ? pv : 22.0;
                double distScale = (snapIdx + 5 < cmdArgs.Length && double.TryParse(cmdArgs[snapIdx + 5], CultureInfo.InvariantCulture, out double dv)) ? dv : 0.92;

                _showReferenceOverlay = false;
                ScaleOverlayCheck.IsChecked = false;
                LoadDocumentFromFile(inFile, frameAll: true);
                VpBotRight.Configure(ViewPreset.Free, DisplayMode.CoolRender);
                VpBotRight.Camera.YawDeg = yaw;
                VpBotRight.Camera.PitchDeg = pitch;
                VpBotRight.Camera.Distance *= distScale;
                VpBotRight.Camera.CoolStyle = CoolRenderStyle.SpaceStudio;

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    VpBotRight.QueueSnapshotPng(
                        outPng, 1280, 800, CoolRenderStyle.SpaceStudio, false,
                        _ => Dispatcher.BeginInvoke(Close));
                };
                timer.Start();
                return;
            }

            int blendIdx = Array.FindIndex(cmdArgs, a => a.Equals("--export-blend", StringComparison.OrdinalIgnoreCase));
            if (blendIdx >= 0 && blendIdx + 2 < cmdArgs.Length)
            {
                string inFile = cmdArgs[blendIdx + 1];
                string outBlend = cmdArgs[blendIdx + 2];
                RunCliBlenderExportAsync(inFile, outBlend);
                return;
            }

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

    private async void RunCliBlenderExportAsync(string inFile, string outBlend)
    {
        try
        {
            LoadDocumentFromFile(inFile, frameAll: true);
            string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath)
                ? System.IO.Path.GetDirectoryName(_document.FilePath)
                : null;
            var opts = new BlenderExportOptions
            {
                ModelName = System.IO.Path.GetFileNameWithoutExtension(inFile),
                BlenderExecutablePath = _settings.BlenderExecutablePath
            };
            var result = await BlenderExporter.ExportBlendAsync(
                _scene,
                outBlend,
                _activeViewport.Camera.ToExportInfo(),
                baseDir,
                opts);

            if (!result.Success)
                Console.Error.WriteLine($"Blender export failed: {result.ErrorMessage}\n{result.LogOutput}");

            Application.Current.Shutdown(result.Success ? 0 : 1);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Blender CLI export error: {ex}");
            Application.Current.Shutdown(1);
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
        vp.ModeProfileProvider = () => _activeProfile;
        vp.ReferenceOverlayProvider = () => _showReferenceOverlay ? _referenceOverlay : null;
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

        // Keep Aircraft Mode pilot sight-line cone, Vehicle Mode turret arcs, Mech Mode CG/stability, & Starship Mode tactical overlay dynamically anchored!
        if (_activeMode == DesignMode.Aircraft)
        {
            Vec3? cockpitMount = AircraftHardpoints.TryGet(_document, AircraftHardpoints.Cockpit, out var cm) ? cm : null;
            _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(_activeMode, cockpitMount);
        }
        else if (_activeMode == DesignMode.Vehicles)
        {
            Vec3? turretMount = VehicleHardpoints.TryGet(_document, VehicleHardpoints.Turret, out var tm) ? tm : null;
            _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(_activeMode, turretMount);
        }
        else if (_activeMode == DesignMode.Mechs)
        {
            var stability = ComputeLiveMechStability();
            _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(_activeMode, null, stability);
        }
        else if (_activeMode == DesignMode.Starships)
        {
            var starshipInfo = ComputeLiveStarshipOverlayInfo();
            _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(_activeMode, null, null, starshipInfo);
        }
        else if (_activeMode == DesignMode.HumanScale)
        {
            _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(_activeMode, null, null, null, _lastHumanClearance);
        }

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

    private void Caret_PositionChanged(object? sender, EventArgs e) => SyncSelectionFromEditor();

    private void Editor_SelectionChanged(object? sender, EventArgs e) => SyncSelectionFromEditor();

    private void CodeEditor_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // Run after AvalonEdit finishes placing the caret on the clicked line
        Dispatcher.BeginInvoke(SyncSelectionFromEditor, DispatcherPriority.Input);
    }

    private void SyncSelectionFromEditor()
    {
        if (_suppressEditorSync || CodeEditor.Document is null) return;

        int startLine;
        int endLine;
        if (CodeEditor.SelectionLength > 0)
        {
            startLine = CodeEditor.Document.GetLineByOffset(CodeEditor.SelectionStart).LineNumber;
            endLine = CodeEditor.Document.GetLineByOffset(CodeEditor.SelectionStart + CodeEditor.SelectionLength).LineNumber;
        }
        else
        {
            startLine = endLine = CodeEditor.TextArea.Caret.Line;
        }

        var nextSelection = new HashSet<int>();
        for (int ln = startLine; ln <= endLine; ln++)
        {
            var docLine = _document.GetLine(ln);
            if (docLine is null) continue;

            if (docLine.Element is GeometryElement && docLine.SubmodelScope is null)
            {
                nextSelection.Add(ln);
            }
            else if (docLine.SubmodelScope is string smScope)
            {
                AddSubmodelRefLines(smScope, nextSelection);
            }
            else if (docLine.Element is SubmodelBegin smBegin)
            {
                AddSubmodelRefLines(smBegin.Name, nextSelection);
            }
            else if (docLine.Element is MaterialDef matDef)
            {
                foreach (var gl in _document.GetMainGeometryLines())
                {
                    if (gl.Element is GeometryElement g &&
                        (g.Material.Equals(matDef.Name, StringComparison.OrdinalIgnoreCase) ||
                         (g is RefElement r && string.Equals(r.MaterialOverride, matDef.Name, StringComparison.OrdinalIgnoreCase))))
                    {
                        nextSelection.Add(gl.LineNumber);
                    }
                }
            }
        }

        if (!_selectedLines.SetEquals(nextSelection))
        {
            _selectedLines.Clear();
            foreach (int ln in nextSelection) _selectedLines.Add(ln);
            RebuildSelectionRenderData();
            UpdateSelectionStatus();
            RedrawAllViewports();
        }
    }

    private void AddSubmodelRefLines(string submodelName, HashSet<int> target)
    {
        foreach (var gl in _document.GetMainGeometryLines())
        {
            if (gl.Element is RefElement r && r.IsInlineSubmodel &&
                r.InlineSubmodelName.Equals(submodelName, StringComparison.OrdinalIgnoreCase))
            {
                target.Add(gl.LineNumber);
            }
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
        string updated = _liveSymmetryX
            ? TransformService.TranslateLinesSymmetricX(CodeEditor.Text, _document, _selectedLines, delta)
            : TransformService.TranslateLines(CodeEditor.Text, _document, _selectedLines, delta);
        string symTag = _liveSymmetryX ? " [Live X-Symmetry]" : "";
        ApplyProgrammaticEdit(updated, $"Moved {_selectedLines.Count} element(s) by ({delta.X:0.###}, {delta.Y:0.###}, {delta.Z:0.###}){symTag}");
    }

    private void RotateSelected(Vec3 deltaRotDeg)
    {
        if (_selectedLines.Count == 0) return;
        string updated = _liveSymmetryX
            ? TransformService.RotateLinesSymmetricX(CodeEditor.Text, _document, _selectedLines, deltaRotDeg)
            : TransformService.RotateLines(CodeEditor.Text, _document, _selectedLines, deltaRotDeg);
        string symTag = _liveSymmetryX ? " [Live X-Symmetry]" : "";
        ApplyProgrammaticEdit(updated, $"Rotated {_selectedLines.Count} element(s) by ({deltaRotDeg.X:0.#}°, {deltaRotDeg.Y:0.#}°, {deltaRotDeg.Z:0.#}°){symTag}");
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
        StatusText.Text = $"Grid step set to {_nudge.ActivePresets[idx].Name} (ΔX={_nudge.StepX}, ΔY={_nudge.StepY}, ΔZ={_nudge.StepZ}, Rot={_nudge.RotationStepDeg}°)";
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

    private void ImportLDraw_Click(object s, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Title = "Import LDraw Model (.ldr / .mpd)",
            Filter = "LDraw Models (*.ldr;*.mpd;*.dat)|*.ldr;*.mpd;*.dat|All Files (*.*)|*.*"
        };
        string wsModels = System.IO.Path.Combine(FindWorkspaceRoot(), "Models");
        if (Directory.Exists(wsModels)) ofd.InitialDirectory = wsModels;
        else if (GetPreferredDialogDirectory() is string initDir) ofd.InitialDirectory = initDir;

        if (ofd.ShowDialog(this) != true) return;

        string defaultLib = System.IO.Path.Combine(FindWorkspaceRoot(), "ldraw");
        var opts = ActionDialogs.ShowImportLDrawDialog(this, defaultLib);
        if (opts is null) return;

        try
        {
            var (tdcadSrc, _, rep) = Core.Interop.LDraw.LDrawConverter.ConvertModelToTdcad(ofd.FileName, opts);
            _fileWatcher.Stop();
            _activeWorkplane = null;
            _selectedLines.Clear();
            SetEditorText(tdcadSrc, null, resetUndo: true, frameAll: true);
            _isDirty = true;
            UpdateTitle();
            string missNote = rep.MissingParts.Count > 0 ? $" | Missing: {string.Join(", ", rep.MissingParts)}" : "";
            StatusText.Text = $"Imported LDraw '{System.IO.Path.GetFileName(ofd.FileName)}': {rep.FinalFaces:N0} faces ({rep.StudsStripped} studs stripped, {rep.InternalFacesWelded:N0} internal faces welded){missNote}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"LDraw import failed: {ex.Message}", "Import LDraw", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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

    private async void ExportBlender_Click(object s, RoutedEventArgs e)
    {
        if (_isExportingBlender)
        {
            StatusText.Text = "A Blender export is already in progress...";
            return;
        }

        var opts = ActionDialogs.ShowBlenderExportDialog(
            this,
            _settings.BlenderExecutablePath,
            _settings.LastBlenderRenderEngine);
        if (opts is null) return;

        _settings.BlenderExecutablePath = opts.BlenderExecutablePath;
        _settings.LastBlenderRenderEngine = opts.RenderEngine.ToString();
        UserSettingsService.Save(_settings);

        string defaultStem = !string.IsNullOrWhiteSpace(_document.FilePath)
            ? System.IO.Path.GetFileNameWithoutExtension(_document.FilePath)
            : "model";
        if (string.IsNullOrWhiteSpace(defaultStem))
            defaultStem = "model";
        opts.ModelName = defaultStem;

        string? detectedBlender = BlenderExporter.DetectBlenderExecutable(opts.BlenderExecutablePath);
        bool preferPythonFallback = string.IsNullOrWhiteSpace(detectedBlender);

        var sfd = new SaveFileDialog
        {
            Title = "Export Blender Scene",
            Filter = "Blender Scene (*.blend)|*.blend|Blender Python Script (*.py)|*.py",
            FilterIndex = preferPythonFallback ? 2 : 1,
            DefaultExt = preferPythonFallback ? ".py" : ".blend",
            FileName = preferPythonFallback ? $"{defaultStem}.py" : $"{defaultStem}.blend"
        };
        if (GetPreferredDialogDirectory() is string initDir)
            sfd.InitialDirectory = initDir;

        if (sfd.ShowDialog(this) != true) return;

        string? baseDir = !string.IsNullOrWhiteSpace(_document.FilePath)
            ? System.IO.Path.GetDirectoryName(_document.FilePath)
            : null;
        var camInfo = _activeViewport.Camera.ToExportInfo();

        if (System.IO.Path.GetExtension(sfd.FileName).Equals(".py", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                string py = BlenderExporter.ExportPythonScript(_scene, camInfo, baseDir, opts);
                File.WriteAllText(sfd.FileName, py);
                StatusText.Text = $"Exported standalone Blender Python script ({py.Length / 1024.0:0.#} KB) to {sfd.FileName}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Blender script export failed: {ex.Message}", "Export Blender Scene", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return;
        }

        _isExportingBlender = true;
        var prevCursor = Mouse.OverrideCursor;
        Mouse.OverrideCursor = Cursors.Wait;
        StatusText.Text = "Exporting native Blender scene (.blend) via Blender CLI...";

        try
        {
            var sceneSnapshot = _scene;
            var result = await Task.Run(() => BlenderExporter.ExportBlendAsync(
                sceneSnapshot,
                sfd.FileName,
                camInfo,
                baseDir,
                opts));

            if (result.Success)
            {
                double kb = File.Exists(result.OutputPath) ? new FileInfo(result.OutputPath).Length / 1024.0 : 0.0;
                string verTag = !string.IsNullOrWhiteSpace(result.BlenderVersion) ? $" [Blender {result.BlenderVersion}]" : "";
                string texTag = result.PackedTextureCount > 0 ? $", {result.PackedTextureCount} packed tex" : "";
                StatusText.Text = $"Exported Blender scene ({kb:0.#} KB){verTag}: {result.MeshObjectCount} mesh(es), {result.PolygonCount:N0} tris, {result.MaterialCount} mat(s){texTag} → {result.OutputPath}";
            }
            else
            {
                StatusText.Text = $"Blender export failed: {result.ErrorMessage}";
                string detail = string.IsNullOrWhiteSpace(result.LogOutput)
                    ? result.ErrorMessage ?? "Unknown error."
                    : $"{result.ErrorMessage}\n\nBlender Log:\n{TrimLog(result.LogOutput, 1200)}";
                MessageBox.Show(this, detail, "Export Blender Scene", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Blender export failed: {ex.Message}";
            MessageBox.Show(this, $"Blender export failed: {ex.Message}", "Export Blender Scene", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Mouse.OverrideCursor = prevCursor;
            _isExportingBlender = false;
        }
    }

    private static string TrimLog(string log, int maxChars)
    {
        if (log.Length <= maxChars) return log;
        return "...\n" + log[^maxChars..];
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

    private void OpenFilmStudio_Click(object s, RoutedEventArgs e)
    {
        string modelDir = FilmStudioRegistry.ResolveDefaultAvengerModelDirectory(FindWorkspaceRoot());
        var studio = new FilmStudioDialog(modelDir) { Owner = this };
        studio.ShowDialog();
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
        string updated = _liveSymmetryX
            ? TransformService.DeleteLinesSymmetricX(CodeEditor.Text, _document, _selectedLines)
            : TransformService.DeleteLines(CodeEditor.Text, _selectedLines);
        _selectedLines.Clear();
        ApplyProgrammaticEdit(updated, _liveSymmetryX ? "Deleted selected element(s) + mirrored twin(s)." : "Deleted selected element(s).");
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
                src = _liveSymmetryX
                    ? TransformService.TranslateLinesSymmetricX(src, doc, _selectedLines, dp)
                    : TransformService.TranslateLines(src, doc, _selectedLines, dp);
                doc = TdcadParser.Parse(src, _document.FilePath);
            }
            if (dr.LengthSquared > 1e-12)
            {
                src = _liveSymmetryX
                    ? TransformService.RotateLinesSymmetricX(src, doc, _selectedLines, dr)
                    : TransformService.RotateLines(src, doc, _selectedLines, dr);
            }
            ApplyProgrammaticEdit(src, _liveSymmetryX ? "Applied numeric transform [Live X-Symmetry]." : "Applied numeric transform.");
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

    private void AppendElementLines(IEnumerable<TdcadElement> elements, string status, bool allowLiveSymmetryMirror = false)
    {
        var list = allowLiveSymmetryMirror && _liveSymmetryX
            ? TransformService.ExpandOffCenterWithMirrorX(elements)
            : elements.ToList();

        var newLines = new List<string>();
        bool insideSubmodel = false;
        foreach (var el in list)
        {
            if (el is SubmodelEnd) insideSubmodel = false;
            string indent = insideSubmodel ? "  " : "";
            newLines.Add(TdcadSerializer.SerializeElement(el, null, indent));
            if (el is SubmodelBegin) insideSubmodel = true;
        }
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
        AppendElementLines([new BoxElement { Material = DefaultMat(), Position = pos, Size = new Vec3(2, 1, 2), RotationDeg = rot }], "Inserted BOX.", allowLiveSymmetryMirror: true);
    }

    private void InsertWedge_Click(object s, RoutedEventArgs e)
    {
        var (pos, rot) = GetPlacementPose(0.5);
        AppendElementLines([new WedgeElement { Material = DefaultMat(), Position = pos, Size = new Vec3(2, 1, 2.5), RotationDeg = rot }], "Inserted WEDGE.", allowLiveSymmetryMirror: true);
    }

    private void InsertCyl_Click(object s, RoutedEventArgs e)
    {
        var (pos, rot) = GetPlacementPose(0.6);
        AppendElementLines([new CylElement { Material = DefaultMat(), Position = pos, Radius = 0.6, Length = 1.2, Segments = 20, RotationDeg = rot }], "Inserted CYL.", allowLiveSymmetryMirror: true);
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

    // === Design Modes & Contextual Mode Helpers ===

    private static readonly SolidColorBrush ModeActiveBg = new(Color.FromRgb(0x0E, 0x4A, 0x6F));
    private static readonly SolidColorBrush ModeActiveBorder = new(Color.FromRgb(0x38, 0xBD, 0xF8));

    private void SetDesignMode(DesignMode mode, bool announce = true)
    {
        _activeMode = mode;
        _activeProfile = DesignModeCatalog.Get(mode);
        Vec3? anchorMount = mode switch
        {
            DesignMode.Aircraft when AircraftHardpoints.TryGet(_document, AircraftHardpoints.Cockpit, out var cm) => cm,
            DesignMode.Vehicles when VehicleHardpoints.TryGet(_document, VehicleHardpoints.Turret, out var tm) => tm,
            _ => null
        };
        MechStabilityReport? mechStability = mode == DesignMode.Mechs ? ComputeLiveMechStability() : null;
        StarshipOverlayInfo? starshipInfo = mode == DesignMode.Starships ? ComputeLiveStarshipOverlayInfo() : null;
        HumanClearanceReport? humanClearance = mode == DesignMode.HumanScale ? _lastHumanClearance : null;
        _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(mode, anchorMount, mechStability, starshipInfo, humanClearance);

        // Apply mode-calibrated coarse/medium/fine/micro nudge steps
        _nudge.SetPresets(_activeProfile.NudgePresets, _activeProfile.DefaultNudgePresetIndex);
        _suppressStepSync = true;
        StepXBox.Text = _nudge.StepX.ToString("0.###", CultureInfo.InvariantCulture);
        StepYBox.Text = _nudge.StepY.ToString("0.###", CultureInfo.InvariantCulture);
        StepZBox.Text = _nudge.StepZ.ToString("0.###", CultureInfo.InvariantCulture);
        RotStepBox.Text = _nudge.RotationStepDeg.ToString("0.###", CultureInfo.InvariantCulture);
        _suppressStepSync = false;

        // Highlight active mode button
        var modeButtons = new (DesignMode Mode, Button Btn)[]
        {
            (DesignMode.HumanScale, ModeBtnHuman),
            (DesignMode.Vehicles, ModeBtnVehicles),
            (DesignMode.Mechs, ModeBtnMechs),
            (DesignMode.Aircraft, ModeBtnAircraft),
            (DesignMode.Starships, ModeBtnStarships),
            (DesignMode.Buildings, ModeBtnBuildings)
        };
        foreach (var (m, btn) in modeButtons)
        {
            bool active = m == mode;
            if (active)
            {
                btn.Background = ModeActiveBg;
                btn.BorderBrush = ModeActiveBorder;
                btn.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                btn.ClearValue(BackgroundProperty);
                btn.ClearValue(BorderBrushProperty);
                btn.FontWeight = FontWeights.Normal;
            }
        }

        ModeScaleSummaryText.Text = _activeProfile.ScaleSummary;
        ModeHelpersTab.Header = $"Mode: {_activeProfile.ShortLabel}";
        ModeHelperTitleText.Text = $"{_activeProfile.DisplayName} Mode";
        ModeHelperScaleText.Text = _activeProfile.ScaleSummary;
        ModeHelperDescText.Text = _activeProfile.Description;
        ModeRoadmapList.ItemsSource = _activeProfile.RoadmapHighlights.Select(h => "• " + h).ToList();

        RebuildModeHelperButtons();
        RedrawAllViewports();

        if (announce)
            StatusText.Text = $"Switched to {_activeProfile.DisplayName} mode ({_activeProfile.ScaleSummary})";
    }

    private void RebuildModeHelperButtons()
    {
        ModeHelperButtonsPanel.Children.Clear();

        void AddToolButton(string title, string subtitle, Action action)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
            sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = subtitle, FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)), TextWrapping = TextWrapping.Wrap });

            var btn = new Button
            {
                Content = sp,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 6)
            };
            btn.Click += (_, _) => action();
            ModeHelperButtonsPanel.Children.Add(btn);
        }

        switch (_activeMode)
        {
            case DesignMode.HumanScale:
                AddToolButton(
                    "1. Articulated Human Rig, Battle Armor & Clearance Studio...",
                    "5 poses (A-Pose, Combat, Kneeling, Sprint, Cockpit), 4 armor suits, live motion loop & 3D joint clearance heatmap!",
                    () =>
                    {
                        var dlg = new HumanArmorDialog(_document.Materials.Keys) { Owner = this };
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            _lastHumanClearance = dlg.Result.Clearance;
                            AppendElementLines(
                                dlg.Result.AllDocumentElements,
                                $"Inserted human rig & armor ({dlg.Result.ArmorGeometry.Count} armor parts, {dlg.Result.MountPoints.Count} mounts) — {dlg.Result.Clearance.Summary}");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "2. Curved Armor Plate & Visor Contour Tool...",
                    "Bend custom QUAD grids around cylindrical/spherical contours for helmet visors, cuirasses, pauldrons & greaves.",
                    () =>
                    {
                        var mounts = HumanAnatomicalMounts.FindMounts(_document);
                        var res = ActionDialogs.ShowCurvedArmorPlateDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "3. Infantry Weapon Kitbasher Studio...",
                    "Conventional, Bullpup, Pulse LMG, Rail Sniper & Pistol with Picatinny rails, optics, suppressors & ergonomic grip angle.",
                    () =>
                    {
                        var mounts = HumanAnatomicalMounts.FindMounts(_document);
                        var res = ActionDialogs.ShowInfantryWeaponDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "Toggle Reference Human Dummy Cutaway ('ref_human')",
                    "Toggles visibility of the cutaway 'ref_human' articulated dummy layer while sculpting armor plates.",
                    () =>
                    {
                        var layer = _document.ResolveLayer("ref_human");
                        UpdateLayerState("ref_human", hidden: !layer.Hidden, cutaway: true);
                    });
                break;

            case DesignMode.Vehicles:
                AddToolButton(
                    "1. Vehicle Hull & Chassis Generator...",
                    "Root vehicle builder: MBT, APC, Scout, Hovertank, Mobile Artillery + live preview & bolt-on mounts.",
                    () =>
                    {
                        var dlg = new VehicleHullDialog(this, _document.Materials.Keys);
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            AppendElementLines(
                                dlg.Result.AllDocumentElements,
                                $"Inserted {dlg.CurrentSpec.Archetype} hull ({dlg.Result.GeometryElements.Count} panels, Approach {dlg.Result.ApproachAngleDeg:0.#}°).");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "2. Propulsion & Running Gear Studio...",
                    "Treads+Axles, Wheels-Only+Axles, Wheeled Tires+Axles, Skirted Hover, Mag-Lev, Anti-Gravity & Repulsorlift.",
                    () =>
                    {
                        var mounts = VehicleHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowVehiclePropulsionDialog(this, _document.Materials.Keys, mounts, _scene.TotalBounds);
                        if (res is not null)
                        {
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "3. Wrap Treads Around Existing Wheels...",
                    "Place/adjust wheel CYLs first, then intelligently wrap convex-hull segmented treads + catenary sag around them!",
                    () =>
                    {
                        var wheels = VehiclePropulsionBuilder.DetectWheelsFromDocument(_document, _selectedLines);
                        var opts = ActionDialogs.ShowWrapTreadsDialog(this, wheels.Count);
                        if (opts is null) return;
                        if (wheels.Count < 2)
                        {
                            MessageBox.Show(this, "Need at least 2 wheel CYL elements (use '2. Propulsion Studio -> TrackWheelsAndAxlesOnly' or select wheel CYLs first).", "Wrap Treads", MessageBoxButton.OK, MessageBoxImage.Information);
                            return;
                        }
                        var treads = VehiclePropulsionBuilder.WrapTreadsAroundWheels(wheels, opts);
                        AppendElementLines(treads, $"Wrapped segmented treads around {wheels.Count} wheel(s) ({treads.Count} lines).");
                    });
                AddToolButton(
                    "4. Turret & Cannon Studio...",
                    "MBT Cannon, Twin Autocannon, Railgun Lance, Missile Artillery, or Remote RWS + elevation/yaw, smoke & pintle.",
                    () =>
                    {
                        bool snapped = VehicleHardpoints.TryGet(_document, VehicleHardpoints.Turret, out var tm);
                        var els = ActionDialogs.ShowVehicleTurretDialog(this, _document.Materials.Keys, snapped ? tm : null);
                        if (els is not null)
                            AppendElementLines(els, snapped ? "Bolted turret assembly onto mount_turret." : "Inserted turret assembly.");
                    });
                AddToolButton(
                    "5. ERA Armor, Stowage & Crew Interior...",
                    "Sloped glacis/side ERA brick arrays, stowage rack + tow hooks + mudguards, and cutaway crew/engine interior.",
                    () =>
                    {
                        var mounts = VehicleHardpoints.FindMounts(_document);
                        var els = ActionDialogs.ShowVehicleArmorAndInteriorDialog(this, mounts);
                        if (els is not null)
                            AppendElementLines(els, $"Inserted vehicle armor/stowage/interior details ({els.Count} elements).");
                    });
                AddToolButton(
                    "Toggle Hull Cutaway (Inspect Crew & Engine)",
                    "Flips the 'outer_hull' layer between solid armor and transparent cutaway mode.",
                    ToggleOuterHullCutaway);
                break;

            case DesignMode.Mechs:
                AddToolButton(
                    "1. Mech Chassis, IK Rigging & Walk-Cycle Studio...",
                    "Digitigrade OmniMech, Assault Humanoid, Quad, 4–8 Leg Spider, Tripod & Loader with live IK walk cycle & CG solver.",
                    () =>
                    {
                        var dlg = new MechChassisDialog(_document.Materials.Keys) { Owner = this };
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            AppendElementLines(
                                dlg.Result.AllDocumentElements,
                                $"Inserted mech chassis ({dlg.Result.GeometryElements.Count} parts, {dlg.Result.MountPoints.Count} mounts) — {dlg.Result.Stability.Summary}");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "2. External BattleTech Weapons Studio...",
                    "Shoulder LRM-15 Pods, 6-Barrel Rotary Autocannons, PPCs, Gauss Rifles, Dual Lasers & BattleFist + Shield.",
                    () =>
                    {
                        var mounts = MechHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowMechWeaponsDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "3. Internal Missile Bays, Jump Jets & Heatsinks...",
                    "Recessed LT/RT/CT missile bays (open/closed toggle layers), 2x/4x Jump Jets, Double Heatsinks, ECM Mast & Roll-Cage.",
                    () =>
                    {
                        var mounts = MechHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowMechSystemsDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "Toggle Internal Missile Bays (Open ↔ Closed)",
                    "Flips visibility between 'mech_bays_open' hinged doors + warheads and 'mech_bays_closed' flush armor panels.",
                    ToggleMechMissileBaysOpenClosed);
                AddToolButton(
                    "Route Hydraulic Piston / Cable (2 Selected Elements)...",
                    "Select any 2 PT mounts or geometry parts to auto-route a telescoping hydraulic actuator or drooping power cable.",
                    RouteMechHydraulicOrCable);
                AddToolButton(
                    "Check Center of Gravity & Footprint Stability",
                    "Evaluates live mech CG vs. foot support polygon and illuminates the 3D stability overlay in all viewports.",
                    CheckMechStability_Click);
                break;

            case DesignMode.Aircraft:
                AddToolButton(
                    "1. Fuselage Generator (Cross-Section Loft & Mounts)...",
                    "Root aircraft builder: Stealth, X-Class Hex, Interceptor, Viper, Gunship + Ogive/Sharp/Chisel/Blunt nose + bolt-on PT sockets.",
                    () =>
                    {
                        var dlg = new FuselageGeneratorDialog(this, _document.Materials.Keys);
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            AppendElementLines(
                                dlg.Result.AllDocumentElements,
                                $"Inserted {dlg.CurrentSpec.CrossSection} fuselage ({dlg.Result.GeometryElements.Count} panels + {dlg.Result.MountPoints.Count} bolt-on mounts).");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "2. Wing & Airfoil Studio (Mono / X-Foils / Gull / Biplane)...",
                    "NACA / Diamond / Wedge airfoils, mid-crank/gull-wing, flaps/ailerons/slats/LERX, root engines & wingtip cannons.",
                    () =>
                    {
                        bool snapped = AircraftHardpoints.TryGet(_document, AircraftHardpoints.WingRight, out var wingMount);
                        var dlg = new WingGeneratorDialog(this, _document.Materials.Keys, snapped ? wingMount : null);
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            AppendElementLines(
                                dlg.Result.AllDocumentElements,
                                snapped
                                    ? $"Bolted {dlg.CurrentSpec.Layout} wings ({dlg.CurrentSpec.Airfoil}) onto fuselage mount_wing_L/R."
                                    : $"Inserted {dlg.CurrentSpec.Layout} wings ({dlg.CurrentSpec.Airfoil}).");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "3. Canopy & Cockpit Studio...",
                    "Multi-segment Bubble, Framed Stealth, or Tandem Two-Seat canopy with frame ribs, seats/HUD & optional astromech droid.",
                    () =>
                    {
                        var mounts = AircraftHardpoints.FindMounts(_document);
                        Vec3? cockpit = mounts.TryGetValue(AircraftHardpoints.Cockpit, out var c) ? c : null;
                        Vec3? droid = mounts.TryGetValue(AircraftHardpoints.DroidSocket, out var d) ? d : null;
                        var els = ActionDialogs.ShowCanopyStudioDialog(this, _document.Materials.Keys, cockpit, droid);
                        if (els is not null)
                            AppendElementLines(els, cockpit.HasValue ? "Bolted canopy onto fuselage mount_cockpit." : "Inserted canopy assembly.");
                    });
                AddToolButton(
                    "4. Intakes & Vectoring Nozzles Studio...",
                    "DSI, Caret Stealth, or Box intakes (side/ventral/dorsal) + Circular or Stealth 2D vectoring nozzles with afterburner plumes.",
                    () =>
                    {
                        var mounts = AircraftHardpoints.FindMounts(_document);
                        var els = ActionDialogs.ShowIntakesAndNozzlesDialog(this, _document.Materials.Keys, mounts);
                        if (els is not null)
                            AppendElementLines(els, $"Inserted intakes & propulsion nozzles ({els.Count} elements).");
                    });
                AddToolButton(
                    "5. Tail Stabilizers, Canards & Strakes...",
                    "Twin-Cant, V-Tail, H-Tail, or Single Fin + optional horizontal stabilators, forward canards & ventral stability strakes.",
                    () =>
                    {
                        var mounts = AircraftHardpoints.FindMounts(_document);
                        var els = ActionDialogs.ShowTailAndCanardsDialog(this, _document.Materials.Keys, mounts);
                        if (els is not null)
                            AppendElementLines(els, $"Inserted tail & control stabilizers ({els.Count} elements).");
                    });
                AddToolButton(
                    "6. Ordnance Pylons & Landing Gear Studio...",
                    "Underwing/belly pylons (Missiles, Drop Tanks, Gun Pods, Sensor Pods) + Tricycle/VTOL gear with ground-clearance check.",
                    () =>
                    {
                        var mounts = AircraftHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowOrdnanceAndGearDialog(this, mounts, _scene.TotalBounds);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "Toggle Landing Gear (Deployed ↔ Retracted)",
                    "Flips visibility between 'landing_gear_deployed' struts and 'landing_gear_retracted' flush bay doors.",
                    ToggleLandingGearDeployedRetracted);
                break;

            case DesignMode.Starships:
                AddToolButton(
                    "1. Starship Hull & Multi-Deck Planner...",
                    "Wedge, Frigate, Corvette, Carrier, Saucer, Ring Station + Mon Cal & Covenant organic hulls with decks & hangar.",
                    () =>
                    {
                        var dlg = new StarshipHullDialog(_document.Materials.Keys) { Owner = this };
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            if (dlg.Result.HangarBay != null)
                                _lastStarshipHangarSize = dlg.Result.HangarBay.InteriorSize;
                            var elsToInsert = PrependMissingOrganicMaterials(dlg.Result.AllDocumentElements);
                            AppendElementLines(
                                elsToInsert,
                                $"Inserted {dlg.CurrentSpec.Archetype} ({dlg.Result.GeometryElements.Count} parts, {dlg.CurrentSpec.DeckCount} decks, thrust Δ{dlg.Result.ThrustOffsetMeters:0.1}m).");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "2. Organic Shipyard (Lay Keel → Set Ribs → Wrap Hull)...",
                    "Procedural naval drydock: sculpt curving keel spine, set organic/faceted ribs (Mon Cal, Covenant, Manta, Vorlon), and skin!",
                    () =>
                    {
                        var existingKeel = StarshipKeelRibSkinBuilder.DetectKeelStations(_document);
                        var dlg = new StarshipShipyardDialog(_document.Materials.Keys, existingKeel) { Owner = this };
                        if (dlg.ShowDialog() == true && dlg.OutputElements.Count > 0)
                        {
                            var elsToInsert = PrependMissingOrganicMaterials(dlg.OutputElements);
                            AppendElementLines(elsToInsert, dlg.OutputStatus);
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "3. Wrap Hull Plates Around Existing Ribs...",
                    "Stage 3 skinning: reads your sculpted PT rib_SS_VV rings and wraps watertight organic/armored QUAD hull plates around them!",
                    () =>
                    {
                        var rings = StarshipKeelRibSkinBuilder.DetectRibRingsFromDocument(_document);
                        var skinSpec = ActionDialogs.ShowWrapHullAroundRibsDialog(this, _document.Materials.Keys, rings.Count);
                        if (skinSpec is null) return;
                        if (rings.Count < 2)
                        {
                            MessageBox.Show(this, "Need at least 2 rib station rings (PT rib_SS_VV). Run '2. Organic Shipyard -> Lay Keel / Set Ribs Only' first!", "Wrap Hull Plates", MessageBoxButton.OK, MessageBoxImage.Information);
                            return;
                        }
                        var skinned = StarshipKeelRibSkinBuilder.WrapHullPlates(rings, skinSpec);
                        var elsToInsert = PrependMissingOrganicMaterials(skinned.AllElements);
                        AppendElementLines(elsToInsert, $"Wrapped {skinned.SkinGeometry.Count} {skinSpec.SkinStyle} hull plates around {rings.Count} rib stations (+{skinned.DerivedMounts.Count} hardpoints).");
                    });
                AddToolButton(
                    "4. Capital Engines & Command Bridge Studio...",
                    "Ion Clusters, Heavy Fusion Bells, Linear Warp Nacelles, Ring Drive + Imperial Tower, CIC Citadel, or Observation Dome.",
                    () =>
                    {
                        var mounts = StarshipHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowStarshipEnginesAndBridgeDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "5. Capital Turret Batteries & Spinal MAC...",
                    "Quad Turbolasers, Twin Rail Batteries, Point-Defense, VLS Missile Silos & Prow Spinal MAC Cannon onto hardpoints.",
                    () =>
                    {
                        var mounts = StarshipHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowStarshipWeaponsDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "6. Lit Window Strips, Hull Ribs & Habitat Ring...",
                    "Procedural glowing porthole arrays, docking airlocks, armored hull ribs & rotating centrifuge habitat rings.",
                    () =>
                    {
                        var mounts = StarshipHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowStarshipWindowsAndRingsDialog(this, _document.Materials.Keys, _scene.TotalBounds, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "7. Cross-Mode Hangar Bay Validator...",
                    "Import any saved Aircraft, Mech, or Vehicle .tdcad file into your hangar bay and validate exact 3D clearances!",
                    () =>
                    {
                        var mounts = StarshipHardpoints.FindMounts(_document);
                        Vec3 hCenter = mounts.TryGetValue(StarshipHardpoints.HangarBay, out var hc) ? hc : Vec3.Zero;
                        string? docDir = !string.IsNullOrWhiteSpace(_document.FilePath) ? System.IO.Path.GetDirectoryName(_document.FilePath) : _settings.LastDirectory;
                        var res = ActionDialogs.ShowHangarValidatorDialog(this, docDir, hCenter, _lastStarshipHangarSize);
                        if (res is not null)
                        {
                            if (res.Value.Elements.Count > 0)
                                AppendElementLines(res.Value.Elements, res.Value.Status);
                            else
                                StatusText.Text = res.Value.Status;
                        }
                    });
                AddToolButton(
                    "Clean Construction Points (keel_* / rib_*)",
                    "Removes temporary keel_00..N and rib_SS_VV anchor dots once your hull skin is wrapped, keeping all hull plates & mounts.",
                    CleanShipyardConstructionPoints);
                AddToolButton(
                    "Toggle Outer Hull Cutaway (Inspect Keel, Ribs & Decks)",
                    "Flips 'outer_hull' between solid armor and transparent cutaway mode to inspect internal keel, ribs, decks & hangar.",
                    ToggleOuterHullCutaway);
                break;

            case DesignMode.Buildings:
                AddToolButton(
                    "1. Sci-Fi Architecture & Modular Building Planner...",
                    "Command Bunker, Colony Dome, Modular Corridor, Orbital Tower & Starport Hangar on 3m/4m/6m structural bays.",
                    () =>
                    {
                        var dlg = new BuildingStudioDialog(_document.Materials.Keys) { Owner = this };
                        if (dlg.ShowDialog() == true && dlg.Result is not null)
                        {
                            AppendElementLines(
                                dlg.Result.AllDocumentElements,
                                $"Inserted {dlg.CurrentSpec.Archetype} ({dlg.Result.TotalWidth:0.#}×{dlg.Result.TotalDepth:0.#}×{dlg.Result.TotalHeight:0.#}m, {dlg.Result.GeometryElements.Count} parts).");
                            FrameAllViewports();
                        }
                    });
                AddToolButton(
                    "2. Doors, Bulkhead Airlocks & Blast Hatches...",
                    "Sliding sci-fi airlocks, circular pressure hatches & giant mech/vehicle garage doors with Open/Closed layers.",
                    () =>
                    {
                        var mounts = BuildingHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowArchDoorDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "3. Staircases, Vehicle/Mech Ramps & Elevators...",
                    "Code-calibrated staircases with railings, sloped vehicle/mech access ramps (with slope pitch) & glass elevators.",
                    () =>
                    {
                        var mounts = BuildingHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowVerticalCirculationDialog(this, _document.Materials.Keys, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "4. Catwalks, Solar Arrays & Exterior Facade Kits...",
                    "Gridded elevated catwalks with safety railings, rooftop solar/radiator wings & illuminated curtain-wall ribs.",
                    () =>
                    {
                        var mounts = BuildingHardpoints.FindMounts(_document);
                        var res = ActionDialogs.ShowCatwalkFacadeDialog(this, mounts);
                        if (res is not null)
                            AppendElementLines(res.Value.Elements, res.Value.Status);
                    });
                AddToolButton(
                    "5. Park Saved Craft on Landing Pad (mount_landing_pad)...",
                    "Import any saved Aircraft, Mech, or Vehicle .tdcad file and land it floor-aligned onto your Starport or rooftop pad!",
                    ParkSavedCraftOnLandingPad);
                AddToolButton(
                    "Toggle Doors & Airlocks (Open ↔ Closed)",
                    "Flips visibility between 'doors_open' and 'doors_closed' layers across all sliding airlocks & blast doors.",
                    ToggleArchDoorsOpenClosed);
                AddToolButton(
                    "Toggle Roof Visibility (Roof-Off Interior Inspector)",
                    "Hides or shows the 'roof' layer so you can inspect and furnish top-floor interiors from above.",
                    () =>
                    {
                        var layer = _document.ResolveLayer("roof");
                        UpdateLayerState("roof", hidden: !layer.Hidden, cutaway: layer.Cutaway);
                    });
                AddToolButton(
                    "Toggle Exterior Walls Cutaway ('outer_walls')",
                    "Flips 'outer_walls' between solid masonry/armor and transparent cutaway mode to inspect multi-story rooms.",
                    () =>
                    {
                        var layer = _document.ResolveLayer("outer_walls");
                        UpdateLayerState("outer_walls", hidden: layer.Hidden, cutaway: !layer.Cutaway);
                    });
                break;
        }
    }

    private void ModeBtnHuman_Click(object s, RoutedEventArgs e) => SetDesignMode(DesignMode.HumanScale);
    private void ModeBtnVehicles_Click(object s, RoutedEventArgs e) => SetDesignMode(DesignMode.Vehicles);
    private void ModeBtnMechs_Click(object s, RoutedEventArgs e) => SetDesignMode(DesignMode.Mechs);
    private void ModeBtnAircraft_Click(object s, RoutedEventArgs e) => SetDesignMode(DesignMode.Aircraft);
    private void ModeBtnStarships_Click(object s, RoutedEventArgs e) => SetDesignMode(DesignMode.Starships);
    private void ModeBtnBuildings_Click(object s, RoutedEventArgs e) => SetDesignMode(DesignMode.Buildings);

    private void ScaleOverlayCheck_Changed(object s, RoutedEventArgs e)
    {
        if (ScaleOverlayCheck is null) return;
        _showReferenceOverlay = ScaleOverlayCheck.IsChecked == true;
        RedrawAllViewports();
        StatusText.Text = _showReferenceOverlay
            ? $"Showing {_activeProfile.DisplayName} 3D scale reference overlay."
            : "Scale reference overlay hidden.";
    }

    private void LiveSymmetryCheck_Changed(object s, RoutedEventArgs e)
    {
        if (LiveSymmetryCheck is null) return;
        _liveSymmetryX = LiveSymmetryCheck.IsChecked == true;
        StatusText.Text = _liveSymmetryX
            ? "Live Bilateral Symmetry (X) ENABLED — moves, rotations, deletes, and off-center inserts automatically mirror across X=0."
            : "Live Bilateral Symmetry (X) disabled.";
    }

    private void ToggleLandingGearDeployedRetracted()
    {
        var depLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals("landing_gear_deployed", StringComparison.OrdinalIgnoreCase));
        var retLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals("landing_gear_retracted", StringComparison.OrdinalIgnoreCase));
        if (depLine is null)
        {
            StatusText.Text = "Generate Landing Gear via '6. Ordnance Pylons & Landing Gear Studio...' first.";
            return;
        }

        var dep = (LayerDef)depLine.Element!;
        bool nextDeployedVisible = dep.Hidden; // flip!
        string src = TdcadSerializer.ReplaceLineInSource(CodeEditor.Text, depLine.LineNumber, new LayerDef { Name = "landing_gear_deployed", Hidden = !nextDeployedVisible });
        if (retLine is not null)
            src = TdcadSerializer.ReplaceLineInSource(src, retLine.LineNumber, new LayerDef { Name = "landing_gear_retracted", Hidden = nextDeployedVisible });

        ApplyProgrammaticEdit(src, nextDeployedVisible ? "Landing Gear: DEPLOYED" : "Landing Gear: RETRACTED (bay doors closed)");
    }

    private void ToggleOuterHullCutaway()
    {
        var layer = _document.ResolveLayer("outer_hull");
        UpdateLayerState("outer_hull", hidden: layer.Hidden, cutaway: !layer.Cutaway);
    }

    private MechStabilityReport? ComputeLiveMechStability()
    {
        var feet = MechHardpoints.FindFootMounts(_document);
        if (feet.Count < 2) return null;

        var geom = _document.Lines
            .Where(l => l.SubmodelScope is null && l.Element is GeometryElement)
            .Select(l => (GeometryElement)l.Element!)
            .ToList();
        if (geom.Count == 0) return null;

        Vec3 cg = MechChassisBuilder.EstimateCenterOfGravity(geom);
        return MechChassisBuilder.AnalyzeStability(cg, feet);
    }

    private void ToggleMechMissileBaysOpenClosed()
    {
        var openLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals("mech_bays_open", StringComparison.OrdinalIgnoreCase));
        var closedLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals("mech_bays_closed", StringComparison.OrdinalIgnoreCase));
        if (openLine is null)
        {
            StatusText.Text = "Generate Internal Missile Bays via '3. Internal Missile Bays, Jump Jets & Heatsinks...' first.";
            return;
        }

        var openDef = (LayerDef)openLine.Element!;
        bool nextOpenVisible = openDef.Hidden; // flip!
        string src = TdcadSerializer.ReplaceLineInSource(CodeEditor.Text, openLine.LineNumber, new LayerDef { Name = "mech_bays_open", Hidden = !nextOpenVisible });
        if (closedLine is not null)
            src = TdcadSerializer.ReplaceLineInSource(src, closedLine.LineNumber, new LayerDef { Name = "mech_bays_closed", Hidden = nextOpenVisible });

        ApplyProgrammaticEdit(src, nextOpenVisible ? "Internal Missile Bays: OPEN (warheads armed)" : "Internal Missile Bays: CLOSED (bay doors sealed)");
    }

    private void RouteMechHydraulicOrCable()
    {
        var positions = new List<Vec3>();
        foreach (int ln in _selectedLines.Order())
        {
            var el = _document.GetLine(ln)?.Element;
            Vec3? p = el switch
            {
                PtElement pt => pt.Position,
                BoxElement b => b.Position,
                WedgeElement w => w.Position,
                CylElement c => c.Position,
                _ => null
            };
            if (p.HasValue) positions.Add(p.Value);
        }

        if (positions.Count < 2)
        {
            MessageBox.Show(
                this,
                "Select at least 2 PT mounts or geometry elements (Shift+Click in a viewport or select lines) to route a telescoping hydraulic piston or drooping power cable between them.",
                "Hydraulic / Cable Router",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var els = ActionDialogs.ShowMechConnectorDialog(this, _document.Materials.Keys, positions[0], positions[1]);
        if (els is not null)
            AppendElementLines(els, $"Auto-routed mech actuator/cable ({els.Count} lines).");
    }

    private List<TdcadElement> PrependMissingOrganicMaterials(List<TdcadElement> elements)
    {
        var palette = StarshipKeelRibSkinBuilder.BuildOrganicMaterialPalette();
        var usedMats = elements.OfType<GeometryElement>().Select(g => g.Material).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = palette.Where(m => usedMats.Contains(m.Name) && !_document.Materials.ContainsKey(m.Name)).Cast<TdcadElement>().ToList();
        if (missing.Count == 0) return elements;
        missing.AddRange(elements);
        return missing;
    }

    private void CleanShipyardConstructionPoints()
    {
        var (cleaned, count) = StarshipKeelRibSkinBuilder.RemoveConstructionPointsFromSource(CodeEditor.Text);
        if (count == 0)
        {
            StatusText.Text = "No temporary keel_* or rib_* construction points found in document.";
            return;
        }
        ApplyProgrammaticEdit(cleaned, $"Cleaned {count} temporary keel_*/rib_* construction point(s).");
    }

    private HumanClearanceReport? _lastHumanClearance;

    private void ToggleArchDoorsOpenClosed()
    {
        var openLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals("doors_open", StringComparison.OrdinalIgnoreCase));
        var closedLine = _document.Lines.FirstOrDefault(l => l.Element is LayerDef ld && ld.Name.Equals("doors_closed", StringComparison.OrdinalIgnoreCase));
        if (openLine is null)
        {
            StatusText.Text = "Insert a Door/Airlock via '2. Doors, Bulkhead Airlocks & Blast Hatches...' first.";
            return;
        }
        var openDef = (LayerDef)openLine.Element!;
        bool nextOpenVisible = openDef.Hidden;
        string src = TdcadSerializer.ReplaceLineInSource(CodeEditor.Text, openLine.LineNumber, new LayerDef { Name = "doors_open", Hidden = !nextOpenVisible });
        if (closedLine is not null)
            src = TdcadSerializer.ReplaceLineInSource(src, closedLine.LineNumber, new LayerDef { Name = "doors_closed", Hidden = nextOpenVisible });
        ApplyProgrammaticEdit(src, nextOpenVisible ? "Doors & Airlocks: OPEN" : "Doors & Airlocks: CLOSED (sealed)");
    }

    private void ParkSavedCraftOnLandingPad()
    {
        var mounts = BuildingHardpoints.FindMounts(_document);
        Vec3 padPos = mounts.TryGetValue(BuildingHardpoints.LandingPad, out var lp)
            ? lp
            : (mounts.TryGetValue(BuildingHardpoints.Roof, out var rp) ? rp : new Vec3(0, 0.35, 16.0));

        string? docDir = !string.IsNullOrWhiteSpace(_document.FilePath)
            ? System.IO.Path.GetDirectoryName(_document.FilePath)
            : _settings.LastDirectory;

        var ofd = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "TDCAD Models (*.tdcad)|*.tdcad|All files (*.*)|*.*",
            Title = "Select Aircraft, Mech, or Vehicle .tdcad Craft to Park on Landing Pad",
            InitialDirectory = !string.IsNullOrWhiteSpace(docDir) && Directory.Exists(docDir) ? docDir : ""
        };
        if (ofd.ShowDialog(this) != true) return;

        try
        {
            string src = File.ReadAllText(ofd.FileName);
            var craftDoc = TdcadParser.Parse(src, ofd.FileName);
            var craftScene = SceneBuilder.Build(craftDoc);
            double minY = craftScene.TotalBounds.IsValid ? craftScene.TotalBounds.Min.Y : 0.0;
            Vec3 sz = craftScene.TotalBounds.IsValid ? craftScene.TotalBounds.Size : Vec3.Zero;

            string target = ofd.FileName;
            if (!string.IsNullOrWhiteSpace(docDir))
            {
                try { target = System.IO.Path.GetRelativePath(docDir, ofd.FileName).Replace('\\', '/'); } catch { }
            }

            var refEl = new RefElement
            {
                Target = target,
                Layer = "roof",
                Position = new Vec3(padPos.X, padPos.Y + 0.28 - minY, padPos.Z),
                RotationDeg = Vec3.Zero
            };
            AppendElementLines([refEl], $"Parked '{System.IO.Path.GetFileName(ofd.FileName)}' ({sz.X:0.#}×{sz.Y:0.#}×{sz.Z:0.#}m) onto landing pad.");
            FrameAllViewports();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Could not load craft model: {ex.Message}", "Park Craft", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private Vec3 _lastStarshipHangarSize = new(18.0, 9.0, 24.0);

    private StarshipOverlayInfo? ComputeLiveStarshipOverlayInfo()
    {
        if (!_scene.TotalBounds.IsValid) return null;
        var mounts = StarshipHardpoints.FindMounts(_document);
        var geom = _document.Lines
            .Where(l => l.SubmodelScope is null && l.Element is GeometryElement)
            .Select(l => (GeometryElement)l.Element!)
            .ToList();
        if (geom.Count == 0) return null;

        Vec3 com = MechChassisBuilder.EstimateCenterOfGravity(geom);
        Vec3? eng = mounts.TryGetValue(StarshipHardpoints.Engines, out var e) ? e : null;
        Vec3? hangar = mounts.TryGetValue(StarshipHardpoints.HangarBay, out var h) ? h : null;

        var turrets = new List<Vec3>();
        foreach (string key in new[]
        {
            StarshipHardpoints.DorsalTurret1,
            StarshipHardpoints.DorsalTurret2,
            StarshipHardpoints.BroadsideLeft,
            StarshipHardpoints.BroadsideRight
        })
        {
            if (mounts.TryGetValue(key, out var tp)) turrets.Add(tp);
        }

        double offset = eng.HasValue
            ? System.Math.Sqrt((com.X - eng.Value.X) * (com.X - eng.Value.X) + (com.Y - eng.Value.Y) * (com.Y - eng.Value.Y))
            : 0.0;

        return new StarshipOverlayInfo(_scene.TotalBounds, com, eng, hangar, _lastStarshipHangarSize, turrets, offset);
    }

    private void CheckMechStability_Click()
    {
        var report = ComputeLiveMechStability();
        if (report is null)
        {
            StatusText.Text = "No mech chassis with mount_foot_* hardpoints detected yet — generate a mech via '1. Mech Chassis Studio...' first.";
            return;
        }
        _showReferenceOverlay = true;
        ScaleOverlayCheck.IsChecked = true;
        _referenceOverlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Mechs, null, report);
        RedrawAllViewports();
        StatusText.Text = report.Summary;
    }

    private void MirrorSelectedX_Click(object s, RoutedEventArgs e)
    {
        if (_selectedLines.Count == 0)
        {
            StatusText.Text = "Select one or more elements first to mirror across X=0.";
            return;
        }
        string updated = TransformService.MirrorLinesX(CodeEditor.Text, _document, _selectedLines);
        ApplyProgrammaticEdit(updated, $"Mirrored {_selectedLines.Count} element(s) across X=0.");
    }

    private void NewBlankInMode_Click(object s, RoutedEventArgs e)
    {
        string template = $"""
            # TDCAD {_activeProfile.DisplayName} Design ({_activeProfile.ScaleSummary})
            UNIT meters

            MAT armor_white   COLOR #DCE3EC  ROUGH 0.36  METAL 0.40
            MAT hull_gray     COLOR #7A8696  ROUGH 0.45  METAL 0.62
            MAT hull_dark     COLOR #363E4A  ROUGH 0.52  METAL 0.75
            MAT accent_orange COLOR #E87A24  ROUGH 0.35  METAL 0.30
            MAT glass_cyan      COLOR #48C4FF  ALPHA 0.30  ROUGH 0.10
            MAT glow_cyan       COLOR #38E0FF  EMISSIVE 3.5
            MAT glow_amber      COLOR #FFB020  EMISSIVE 3.0
            MAT bio_pearl       COLOR #E4D7C5  ROUGH 0.34  METAL 0.18
            MAT covenant_violet COLOR #6E4E9E  ROUGH 0.24  METAL 0.72
            MAT bio_chitin      COLOR #9E7342  ROUGH 0.38  METAL 0.45
            MAT bio_glow_teal   COLOR #24FFD0  EMISSIVE 3.4

            LAYER outer_hull
            LAYER interior
            """;

        _fileWatcher.Stop();
        _activeWorkplane = null;
        _selectedLines.Clear();
        _showReferenceOverlay = true;
        ScaleOverlayCheck.IsChecked = true;
        SetEditorText(template, null, resetUndo: true, frameAll: false);
        FrameScaleGuide_Click(s, e);
        _isDirty = false;
        UpdateTitle();
        StatusText.Text = $"Started new blank {_activeProfile.DisplayName} design with 3D scale guide enabled.";
    }

    private void FrameScaleGuide_Click(object s, RoutedEventArgs e)
    {
        Vec3 target = _activeMode switch
        {
            DesignMode.HumanScale => new Vec3(0, 0.9, 0),
            DesignMode.Vehicles => new Vec3(0, 1.2, 0),
            DesignMode.Mechs => new Vec3(0, 4.8, 0),
            DesignMode.Aircraft => new Vec3(0, 1.5, 0),
            DesignMode.Buildings => new Vec3(0, 6.0, 0),
            _ => Vec3.Zero
        };
        foreach (var vp in _viewports)
        {
            vp.Camera.Target = target;
            vp.Camera.Distance = _activeProfile.DefaultCameraDistance;
            vp.RequestRedraw();
        }
        foreach (var dw in _detachedWindows)
        {
            dw.Viewport.Camera.Target = target;
            dw.Viewport.Camera.Distance = _activeProfile.DefaultCameraDistance;
            dw.Viewport.RequestRedraw();
        }
    }
}

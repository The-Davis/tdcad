using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using OpenTK.Wpf;
using Tdcad.App.FilmStudio;
using Tdcad.Core.FilmStudio;

namespace Tdcad.App.Dialogs;

public partial class FilmStudioDialog : Window
{
    public sealed record AutoExportOptions(
        string OutputMp4Path,
        double DurationSeconds,
        int Seed,
        int Width,
        int Height,
        int Fps,
        string? KeyframeOutputDir = null,
        string ScenarioId = "avenger_showcase",
        int? VideoBitrateBps = null);

    private readonly string _modelBaseDir;
    private readonly AutoExportOptions? _autoExport;
    private readonly GlFilmRenderer _renderer = new();
    private FilmAssetLibrary? _cachedAssets;
    private IFilmDirector? _director;

    private bool _glStarted;
    private bool _assetsUploaded;
    private bool _isPlaying;
    private bool _isExporting;
    private bool _suppressSlider;
    private int _currentFrame;
    private readonly DispatcherTimer _playTimer;

    // Pending export job executed directly on the GL render thread callback so OpenGL context is active!
    private PendingExportJob? _pendingExport;

    private sealed class PendingExportJob
    {
        public required string OutputPath;
        public required int Width;
        public required int Height;
        public required int Fps;
        public required IFilmDirector Director;
        public required short[] StereoAudioPcm16;
        public Mp4MediaFoundationEncoder? Encoder;
        public byte[]? FrameBuffer;
        public int NextFrameIndex;
        public int AudioSampleCursor;
        public string? KeyframeOutputDir;
        public HashSet<int>? KeyframeIndices;
        public bool CloseWindowWhenDone;
    }

    public FilmStudioDialog(string modelBaseDir, AutoExportOptions? autoExport = null)
    {
        InitializeComponent();
        _modelBaseDir = modelBaseDir;
        _autoExport = autoExport;

        ScenarioCombo.ItemsSource = FilmStudioRegistry.Scenarios;
        ScenarioCombo.SelectedIndex = 0;

        if (_autoExport is not null)
        {
            for (int i = 0; i < FilmStudioRegistry.Scenarios.Count; i++)
            {
                if (FilmStudioRegistry.Scenarios[i].Id.Equals(_autoExport.ScenarioId, StringComparison.OrdinalIgnoreCase))
                {
                    ScenarioCombo.SelectedIndex = i;
                    break;
                }
            }
            DurationBox.Text = _autoExport.DurationSeconds.ToString("0.##", CultureInfo.InvariantCulture);
            SeedBox.Text = _autoExport.Seed.ToString(CultureInfo.InvariantCulture);
            if (_autoExport.Width == 1920) ResCombo.SelectedIndex = 1;
            else if (_autoExport.Width == 960) ResCombo.SelectedIndex = 2;
            else ResCombo.SelectedIndex = 0;
            FpsCombo.SelectedIndex = _autoExport.Fps == 60 ? 1 : 0;
        }

        _playTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _playTimer.Tick += PlayTimer_Tick;

        Loaded += FilmStudioDialog_Loaded;
        Closed += (_, _) =>
        {
            _playTimer.Stop();
            _pendingExport?.Encoder?.Dispose();
            _pendingExport = null;
            _renderer.Dispose();
        };
    }

    private void FilmStudioDialog_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_glStarted)
        {
            _glStarted = true;
            var settings = new GLWpfControlSettings
            {
                MajorVersion = 3,
                MinorVersion = 3,
                Profile = OpenTK.Windowing.Common.ContextProfile.Core,
                RenderContinuously = false
            };
            GlPreview.Start(settings);
        }

        BuildSequenceFromUi();

        if (_autoExport is not null)
        {
            var startTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            startTimer.Tick += (_, _) =>
            {
                startTimer.Stop();
                StartExportJob(_autoExport.OutputMp4Path, _autoExport.Width, _autoExport.Height, _autoExport.Fps, _autoExport.KeyframeOutputDir, closeWhenDone: true, videoBitrateBps: _autoExport.VideoBitrateBps);
            };
            startTimer.Start();
        }
        else
        {
            _isPlaying = true;
            PlayPauseBtn.Content = "⏸ Pause";
            _playTimer.Start();
        }
    }

    private FilmProjectConfig ReadConfigFromUi()
    {
        string scenarioId = (ScenarioCombo.SelectedItem as FilmScenarioInfo)?.Id ?? "avenger_showcase";
        double duration = double.TryParse(DurationBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
            ? System.Math.Clamp(d, 4.0, 120.0)
            : 15.0;
        int seed = int.TryParse(SeedBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : 1337;
        int fps = FpsCombo.SelectedIndex == 1 ? 60 : 30;
        (int w, int h) = ResCombo.SelectedIndex switch
        {
            1 => (1920, 1080),
            2 => (960, 540),
            _ => (1280, 720)
        };

        string targetDir = scenarioId.StartsWith("atlas_", StringComparison.OrdinalIgnoreCase)
            ? FilmStudioRegistry.ResolveDefaultAtlasModelDirectory(_modelBaseDir)
            : scenarioId.StartsWith("arrow4_", StringComparison.OrdinalIgnoreCase)
                ? FilmStudioRegistry.ResolveDefaultArrow4ModelDirectory(_modelBaseDir)
                : scenarioId.StartsWith("partisan_", StringComparison.OrdinalIgnoreCase)
                    ? FilmStudioRegistry.ResolveDefaultPartisanModelDirectory(_modelBaseDir)
                    : scenarioId.StartsWith("piranha_", StringComparison.OrdinalIgnoreCase)
                        ? FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory(_modelBaseDir)
                        : FilmStudioRegistry.ResolveDefaultAvengerModelDirectory(_modelBaseDir);

        return new FilmProjectConfig
        {
            ScenarioId = scenarioId,
            DurationSeconds = duration,
            Seed = seed,
            Fps = fps,
            Width = w,
            Height = h,
            ModelBaseDirectory = targetDir
        };
    }

    private void BuildSequenceFromUi()
    {
        var cfg = ReadConfigFromUi();
        StatusText.Text = $"Loading modular meshes & landscape for {cfg.ScenarioId}...";
        if (_cachedAssets is null || !string.Equals(_cachedAssets.BaseDirectory, cfg.ModelBaseDirectory, StringComparison.OrdinalIgnoreCase))
            _cachedAssets = new FilmAssetLibrary(cfg.ModelBaseDirectory);
        _director = FilmStudioRegistry.CreateDirector(cfg, _cachedAssets);
        _assetsUploaded = false;

        _currentFrame = 0;
        _suppressSlider = true;
        TimelineSlider.Minimum = 0;
        TimelineSlider.Maximum = System.Math.Max(0, _director.Frames.Count - 1);
        TimelineSlider.Value = 0;
        _suppressSlider = false;

        _playTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / cfg.Fps);
        StatusText.Text = $"Generated {_director.Frames.Count} frames ({cfg.DurationSeconds:0.#}s @ {cfg.Fps} fps, Seed {cfg.Seed}) — {_director.AudioEvents.Count} weapon/VFX audio events.";
        UpdateHudLabels();
        GlPreview.InvalidateVisual();
    }

    private void StartExportJob(string outMp4Path, int width, int height, int fps, string? keyframeDir, bool closeWhenDone, int? videoBitrateBps = null)
    {
        if (_director is null || _isExporting) return;

        _isPlaying = false;
        _playTimer.Stop();
        PlayPauseBtn.Content = "▶ Play";
        _isExporting = true;
        SetControlsEnabled(false);

        StatusText.Text = "Synthesizing 44.1 kHz stereo sci-fi audio track...";
        short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(
            _director.Config.DurationSeconds,
            _director.AudioTelemetry,
            _director.AudioEvents,
            _director.Config.Seed);

        HashSet<int>? kfSet = null;
        if (!string.IsNullOrWhiteSpace(keyframeDir))
        {
            Directory.CreateDirectory(keyframeDir);
            int total = _director.Frames.Count;
            // Capture 10 representative showcase keyframes spanning every major beat!
            kfSet =
            [
                (int)(total * 0.02),
                (int)(total * 0.07),
                (int)(total * 0.19),
                (int)(total * 0.30),
                (int)(total * 0.39),
                (int)(total * 0.49),
                (int)(total * 0.57),
                (int)(total * 0.67),
                (int)(total * 0.81),
                (int)(total * 0.93)
            ];
        }

        int bitrateBps = videoBitrateBps ?? (width >= 1920 ? 16_000_000 : width <= 960 ? 4_000_000 : 10_000_000);
        var encoder = new Mp4MediaFoundationEncoder(
            outMp4Path, width, height, fps,
            videoBitrateBps: bitrateBps,
            includeAudio: true);

        _pendingExport = new PendingExportJob
        {
            OutputPath = outMp4Path,
            Width = width,
            Height = height,
            Fps = fps,
            Director = _director,
            StereoAudioPcm16 = pcm,
            Encoder = encoder,
            FrameBuffer = new byte[width * height * 4],
            NextFrameIndex = 0,
            AudioSampleCursor = 0,
            KeyframeOutputDir = keyframeDir,
            KeyframeIndices = kfSet,
            CloseWindowWhenDone = closeWhenDone
        };

        ExportProgress.Value = 0;
        StatusText.Text = $"Rendering {width}×{height} @ {fps} fps H.264/AAC MP4 -> {Path.GetFileName(outMp4Path)}...";
        GlPreview.InvalidateVisual();
    }

    private void GlPreview_OnRender(TimeSpan delta)
    {
        if (_director is null || _director.Frames.Count == 0) return;

        if (!_assetsUploaded)
        {
            _renderer.UploadAssetLibrary(_director.Assets);
            _assetsUploaded = true;
        }

        // Process export chunks directly inside the active OpenGL context (4 frames per UI tick so progress bar stays responsive!)
        if (_pendingExport is not null)
        {
            var job = _pendingExport;
            try
            {
                int total = job.Director.Frames.Count;
                int batchEnd = System.Math.Min(total, job.NextFrameIndex + 4);
                int totalAudioSamples = job.StereoAudioPcm16.Length / 2;

                while (job.NextFrameIndex < batchEnd)
                {
                    int idx = job.NextFrameIndex;
                    var frame = job.Director.Frames[idx];
                    _renderer.RenderFrameToBgraBytes(frame, job.Width, job.Height, job.FrameBuffer!, bottomUpForMediaFoundation: false);
                    job.Encoder!.WriteVideoFrame(job.FrameBuffer!);

                    if (job.KeyframeIndices is not null && job.KeyframeIndices.Contains(idx) && !string.IsNullOrWhiteSpace(job.KeyframeOutputDir))
                    {
                        string pngPath = Path.Combine(job.KeyframeOutputDir, $"frame_{idx:D4}_{frame.TimeSeconds:00.0}s.png");
                        GlFilmRenderer.SaveBgraAsPng(pngPath, job.FrameBuffer!, job.Width, job.Height);
                    }

                    // Interleave the corresponding slice of synthesized stereo PCM audio!
                    int targetAudioEnd = (int)System.Math.Round(((idx + 1) / (double)total) * totalAudioSamples);
                    int sampleCount = System.Math.Max(0, System.Math.Min(totalAudioSamples, targetAudioEnd) - job.AudioSampleCursor);
                    if (sampleCount > 0)
                    {
                        job.Encoder.WriteAudioChunk(job.StereoAudioPcm16, job.AudioSampleCursor, sampleCount);
                        job.AudioSampleCursor += sampleCount;
                    }

                    job.NextFrameIndex++;
                    _currentFrame = idx;
                }

                // Also draw latest rendered frame onto preview control so the user watches the movie render live!
                int pw = System.Math.Max(1, (int)System.Math.Round(GlPreview.ActualWidth * GetDpiScale()));
                int ph = System.Math.Max(1, (int)System.Math.Round(GlPreview.ActualHeight * GetDpiScale()));
                _renderer.RenderFrameToCurrentFramebuffer(job.Director.Frames[_currentFrame], pw, ph);

                double pct = (job.NextFrameIndex / (double)total) * 100.0;
                ExportProgress.Value = pct;
                StatusText.Text = $"Encoding MP4: frame {job.NextFrameIndex} / {total} ({pct:0.0}%) — {job.Director.Frames[_currentFrame].HudCaption}";
                UpdateHudLabels();

                if (job.NextFrameIndex >= total)
                {
                    // Flush any final tail audio samples and finalize MP4 container
                    if (job.AudioSampleCursor < totalAudioSamples)
                        job.Encoder!.WriteAudioChunk(job.StereoAudioPcm16, job.AudioSampleCursor, totalAudioSamples - job.AudioSampleCursor);

                    job.Encoder!.Finish();
                    job.Encoder.Dispose();
                    string savedPath = job.OutputPath;
                    bool shouldClose = job.CloseWindowWhenDone;
                    _pendingExport = null;
                    _isExporting = false;
                    SetControlsEnabled(true);
                    ExportProgress.Value = 100;
                    StatusText.Text = $"Exported MP4 successfully -> {savedPath}";

                    if (shouldClose)
                    {
                        Dispatcher.BeginInvoke(Close);
                    }
                    else
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            MessageBox.Show(this, $"Movie saved successfully!\n\n{savedPath}", "TDCAD Film Studio", MessageBoxButton.OK, MessageBoxImage.Information);
                        });
                    }
                }
                else
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Render, () => GlPreview.InvalidateVisual());
                }
            }
            catch (Exception ex)
            {
                job.Encoder?.Dispose();
                _pendingExport = null;
                _isExporting = false;
                SetControlsEnabled(true);
                StatusText.Text = "Export failed: " + ex.Message;
                if (job.CloseWindowWhenDone)
                {
                    File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "film_export_error.log"), ex.ToString());
                    Dispatcher.BeginInvoke(() => { DialogResult = false; Close(); });
                }
                else
                {
                    Dispatcher.BeginInvoke(() => MessageBox.Show(this, "MP4 export failed:\n\n" + ex.Message, "Export Error", MessageBoxButton.OK, MessageBoxImage.Error));
                }
            }
            return;
        }

        // Standard live preview draw
        int vw = System.Math.Max(1, (int)System.Math.Round(GlPreview.ActualWidth * GetDpiScale()));
        int vh = System.Math.Max(1, (int)System.Math.Round(GlPreview.ActualHeight * GetDpiScale()));
        var curFrame = _director.Frames[System.Math.Clamp(_currentFrame, 0, _director.Frames.Count - 1)];
        _renderer.RenderFrameToCurrentFramebuffer(curFrame, vw, vh);
    }

    private void PlayTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isPlaying || _director is null || _director.Frames.Count == 0 || _isExporting) return;
        _currentFrame = (_currentFrame + 1) % _director.Frames.Count;
        _suppressSlider = true;
        TimelineSlider.Value = _currentFrame;
        _suppressSlider = false;
        UpdateHudLabels();
        GlPreview.InvalidateVisual();
    }

    private void UpdateHudLabels()
    {
        if (_director is null || _director.Frames.Count == 0) return;
        int idx = System.Math.Clamp(_currentFrame, 0, _director.Frames.Count - 1);
        var f = _director.Frames[idx];
        var tel = idx < _director.AudioTelemetry.Count ? _director.AudioTelemetry[idx] : default;

        BeatCaptionText.Text = f.HudCaption;
        TelemetryText.Text = $"Frame {idx + 1}/{_director.Frames.Count} | Accel {tel.EngineAcceleration01 * 100:0}% ({tel.EnginePulseRateHz:0.0} Hz) | Missiles {tel.ActiveMissilesCount} | VFX: {f.Particles.Count} pts, {f.Beams.Count} beams, {f.LightningArcs.Count} arcs";
        TimeReadoutText.Text = $"{f.TimeSeconds:00.00}s / {_director.Config.DurationSeconds:00.00}s";
    }

    private void SetControlsEnabled(bool enabled)
    {
        ScenarioCombo.IsEnabled = enabled;
        DurationBox.IsEnabled = enabled;
        SeedBox.IsEnabled = enabled;
        ResCombo.IsEnabled = enabled;
        FpsCombo.IsEnabled = enabled;
        RegenerateBtn.IsEnabled = enabled;
        ExportMp4Btn.IsEnabled = enabled;
        PlayPauseBtn.IsEnabled = enabled;
        TimelineSlider.IsEnabled = enabled;
    }

    private double GetDpiScale()
    {
        var src = PresentationSource.FromVisual(this);
        return src?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
    }

    private void RandomSeed_Click(object sender, RoutedEventArgs e)
    {
        SeedBox.Text = Random.Shared.Next(1, 999_999).ToString(CultureInfo.InvariantCulture);
        BuildSequenceFromUi();
    }

    private void Regenerate_Click(object sender, RoutedEventArgs e) => BuildSequenceFromUi();

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_isExporting) return;
        _isPlaying = !_isPlaying;
        PlayPauseBtn.Content = _isPlaying ? "⏸ Pause" : "▶ Play";
        if (_isPlaying) _playTimer.Start();
        else _playTimer.Stop();
    }

    private void Rewind_Click(object sender, RoutedEventArgs e)
    {
        if (_isExporting || _director is null) return;
        _currentFrame = 0;
        _suppressSlider = true;
        TimelineSlider.Value = 0;
        _suppressSlider = false;
        UpdateHudLabels();
        GlPreview.InvalidateVisual();
    }

    private void TimelineSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSlider || _director is null || _isExporting) return;
        _currentFrame = System.Math.Clamp((int)System.Math.Round(e.NewValue), 0, _director.Frames.Count - 1);
        UpdateHudLabels();
        GlPreview.InvalidateVisual();
    }

    private void ExportMp4_Click(object sender, RoutedEventArgs e)
    {
        if (_isExporting) return;
        BuildSequenceFromUi();
        if (_director is null) return;

        var dlg = new SaveFileDialog
        {
            Title = "Export TDCAD Film Studio Movie (H.264 + AAC MP4)",
            Filter = "MP4 Video (*.mp4)|*.mp4",
            FileName = $"{_director.Config.ScenarioId}_seed{_director.Config.Seed}_{_director.Config.DurationSeconds:0}s.mp4"
        };
        if (dlg.ShowDialog(this) != true) return;

        StartExportJob(dlg.FileName, _director.Config.Width, _director.Config.Height, _director.Config.Fps, keyframeDir: null, closeWhenDone: false);
    }
}

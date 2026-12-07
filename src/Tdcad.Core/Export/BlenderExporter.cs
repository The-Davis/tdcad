using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.Export;

public enum BlenderRenderEngine
{
    Cycles,
    Eevee
}

public sealed class BlenderExportOptions
{
    public BlenderRenderEngine RenderEngine { get; set; } = BlenderRenderEngine.Cycles;
    public bool SplitObjectsByLayer { get; set; } = true;
    public bool IncludeCameraAndLighting { get; set; } = true;
    public bool IncludeAnchorsAndLines { get; set; } = true;
    public bool PackTextures { get; set; } = true;
    public bool OpenInBlenderAfterExport { get; set; } = false;
    public string? BlenderExecutablePath { get; set; }
    public string ModelName { get; set; } = "TdcadModel";
    public int TimeoutSeconds { get; set; } = 120;
}

public sealed record BlenderExportResult(
    bool Success,
    string OutputPath,
    string? BlenderVersion,
    int MeshObjectCount,
    int PolygonCount,
    int MaterialCount,
    int PackedTextureCount,
    string? ErrorMessage = null,
    string? LogOutput = null);

/// <summary>
/// Exports a TDCAD <see cref="BuiltScene"/> to a native Blender (.blend) scene via the installed
/// Blender CLI (supporting native Linux, native Windows, and Windows-under-Wine invoking Linux Blender),
/// or to a self-contained Blender Python (.py) builder script.
/// </summary>
public static class BlenderExporter
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    private static readonly Lazy<bool> CachedIsWine = new(DetectWineRuntime);

    /// <summary>
    /// Converts a right-handed Y-up TDCAD position/vector into Blender's right-handed Z-up frame.
    /// This is an exact +90 deg rotation around +X (determinant = +1), preserving outward triangle winding.
    /// </summary>
    public static Vec3 ToBlenderPoint(Vec3 p) => new(p.X, -p.Z, p.Y);

    /// <summary>
    /// Converts an sRGB color channel [0..1] to linear RGB for Blender Principled BSDF sockets.
    /// </summary>
    public static float SrgbToLinear(float channel)
    {
        float c = System.Math.Clamp(channel, 0f, 1f);
        return c <= 0.04045f
            ? c / 12.92f
            : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }

    /// <summary>
    /// Returns true when the current Windows process is executing under Wine on Linux/macOS.
    /// </summary>
    public static bool IsRunningUnderWine() => CachedIsWine.Value;

    private static bool DetectWineRuntime()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            if (NativeLibrary.TryLoad("ntdll.dll", out nint handle))
            {
                bool hasWine = NativeLibrary.TryGetExport(handle, "wine_get_version", out _);
                NativeLibrary.Free(handle);
                return hasWine;
            }
        }
        catch
        {
            // Ignore probe failures on non-Wine environments
        }

        return false;
    }

    /// <summary>
    /// Converts a Windows/Wine path (e.g. Z:\home\user\file.blend or C:\users\...) into a Unix path.
    /// Uses Wine's kernel32!wine_get_unix_file_name when available, with deterministic fallback mapping.
    /// </summary>
    public static string TryConvertWindowsPathToUnix(string path, string? winePrefixOverride = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;

        if (path.StartsWith('/') && !path.StartsWith("//"))
            return path;

        // First try Wine's authoritative API when actually running under Wine
        if (IsRunningUnderWine())
        {
            string? resolved = TryWineGetUnixFileName(path);
            if (!string.IsNullOrWhiteSpace(resolved))
                return resolved;

            // If target file doesn't exist yet, resolve existing parent directory and append filename
            string? parent = Path.GetDirectoryName(path);
            string fileName = Path.GetFileName(path);
            if (!string.IsNullOrWhiteSpace(parent) && !string.IsNullOrWhiteSpace(fileName))
            {
                string? resolvedParent = TryWineGetUnixFileName(parent);
                if (!string.IsNullOrWhiteSpace(resolvedParent))
                    return resolvedParent.TrimEnd('/') + "/" + fileName;
            }
        }

        // Deterministic fallback for Z:\... (Wine root drive) and C:\... (Wine prefix drive_c)
        string norm = path.Replace('\\', '/');
        if (norm.Length >= 2 && norm[1] == ':')
        {
            char drive = char.ToUpperInvariant(norm[0]);
            string rest = norm[2..].TrimStart('/');
            if (drive == 'Z')
                return "/" + rest;

            if (drive == 'C')
            {
                string? prefix = winePrefixOverride ?? Environment.GetEnvironmentVariable("WINEPREFIX");
                if (!string.IsNullOrWhiteSpace(prefix))
                    return prefix.TrimEnd('/') + "/drive_c/" + rest;
            }
        }

        return norm;
    }

    /// <summary>
    /// Converts a Unix path (e.g. /usr/bin/blender) to a Wine Z: Windows path (Z:\usr\bin\blender).
    /// </summary>
    public static string TryConvertUnixPathToWindows(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;

        if (path.Length >= 2 && path[1] == ':')
            return path.Replace('/', '\\');

        if (path.StartsWith('/'))
            return "Z:" + path.Replace('/', '\\');

        return path;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "wine_get_unix_file_name")]
    private static extern nint WineGetUnixFileNameNative(string dosPath);

    [DllImport("kernel32.dll")]
    private static extern nint GetProcessHeap();

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HeapFree(nint hHeap, uint dwFlags, nint lpMem);

    private static string? TryWineGetUnixFileName(string dosPath)
    {
        try
        {
            nint ptr = WineGetUnixFileNameNative(dosPath);
            if (ptr == nint.Zero)
                return null;
            try
            {
                return Marshal.PtrToStringUTF8(ptr);
            }
            finally
            {
                HeapFree(GetProcessHeap(), 0, ptr);
            }
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Returns true if the specified executable path points to a Linux/Unix Blender binary
    /// being invoked from a Windows process running under Wine.
    /// </summary>
    public static bool IsWineNativeUnixBlender(string blenderPath)
    {
        if (!IsRunningUnderWine() || string.IsNullOrWhiteSpace(blenderPath))
            return false;

        if (blenderPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            blenderPath.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) ||
            blenderPath.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (blenderPath.StartsWith('/'))
            return true;

        string norm = blenderPath.Replace('/', '\\');
        return norm.StartsWith(@"Z:\", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Auto-detects an installed Blender executable across native Linux, Windows-under-Wine
    /// (preferring host Linux Blender), and native Windows installations.
    /// </summary>
    public static string? DetectBlenderExecutable(string? preferredPath = null)
    {
        bool isWine = IsRunningUnderWine();

        // 1. Explicit user preference or environment override
        foreach (string? candidate in new[]
        {
            preferredPath,
            Environment.GetEnvironmentVariable("TDCAD_BLENDER_PATH"),
            Environment.GetEnvironmentVariable("BLENDER_PATH")
        })
        {
            string? resolved = ResolveCandidateExecutable(candidate, isWine);
            if (resolved is not null)
                return resolved;
        }

        // 2. Native Linux
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            string? fromPath = FindInPath("blender");
            if (fromPath is not null)
                return fromPath;

            string[] unixCandidates =
            [
                "/usr/bin/blender",
                "/usr/local/bin/blender",
                "/opt/blender/blender",
                "/snap/bin/blender",
                "/var/lib/flatpak/exports/bin/org.blender.Blender",
                "/Applications/Blender.app/Contents/MacOS/Blender"
            ];
            foreach (string path in unixCandidates)
            {
                if (File.Exists(path))
                    return path;
            }
            return null;
        }

        // 3. Windows running under Wine: check host Linux Blender via Z:\ first
        if (isWine)
        {
            string[] hostLinuxCandidates =
            [
                "/usr/bin/blender",
                "/usr/local/bin/blender",
                "/opt/blender/blender",
                "/snap/bin/blender",
                "/var/lib/flatpak/exports/bin/org.blender.Blender"
            ];
            foreach (string unixPath in hostLinuxCandidates)
            {
                string winePath = TryConvertUnixPathToWindows(unixPath);
                if (File.Exists(winePath))
                    return unixPath; // Return clean Unix path for display & execution
            }
        }

        // 4. Native Windows (or Windows Blender installed inside Wine)
        string? winFromPath = FindInPath("blender.exe");
        if (winFromPath is not null)
            return winFromPath;

        var winSearchRoots = new List<string>();
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(progFiles))
            winSearchRoots.Add(Path.Combine(progFiles, "Blender Foundation"));

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
            winSearchRoots.Add(Path.Combine(localAppData, "Programs", "Blender Foundation"));

        foreach (string root in winSearchRoots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                // Prefer newest Blender version folder first (e.g. Blender 5.2 before Blender 4.2)
                var dirs = Directory.GetDirectories(root, "Blender*")
                    .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase);
                foreach (string dir in dirs)
                {
                    string exe = Path.Combine(dir, "blender.exe");
                    if (File.Exists(exe))
                        return exe;
                }
            }
            catch { }
        }

        string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(progFilesX86))
        {
            string steamBlender = Path.Combine(progFilesX86, "Steam", "steamapps", "common", "Blender", "blender.exe");
            if (File.Exists(steamBlender))
                return steamBlender;
        }

        return null;
    }

    private static string? ResolveCandidateExecutable(string? candidate, bool isWine)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return null;

        string trimmed = candidate.Trim().Trim('"');
        if (File.Exists(trimmed))
            return trimmed;

        if (isWine && trimmed.StartsWith('/'))
        {
            string wineMapped = TryConvertUnixPathToWindows(trimmed);
            if (File.Exists(wineMapped))
                return trimmed;
        }

        if (!Path.IsPathRooted(trimmed))
            return FindInPath(trimmed);

        return null;
    }

    private static string? FindInPath(string exeName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
            return null;

        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string full = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(full))
                    return full;
            }
            catch { }
        }
        return null;
    }

    /// <summary>
    /// Generates a self-contained Blender Python (.py) script that reconstructs the full TDCAD scene
    /// (collections, meshes, PBR materials, anchors, curves, camera, studio lighting) when executed in Blender.
    /// </summary>
    public static string ExportPythonScript(
        BuiltScene scene,
        CameraExportInfo? camera = null,
        string? sourceBaseDir = null,
        BlenderExportOptions? options = null,
        string? outputBlendPath = null)
    {
        var opts = options ?? new BlenderExportOptions();
        bool mapPathsToUnix = false;
        var (manifestJson, geometryBytes) = BuildScenePayload(scene, camera, sourceBaseDir, opts, mapPathsToUnix);

        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            byte[] jsonBytes = Encoding.UTF8.GetBytes(manifestJson);
            byte[] lenBytes = BitConverter.GetBytes(jsonBytes.Length);
            if (!BitConverter.IsLittleEndian) Array.Reverse(lenBytes);
            gz.Write(lenBytes, 0, 4);
            gz.Write(jsonBytes, 0, jsonBytes.Length);
            gz.Write(geometryBytes, 0, geometryBytes.Length);
        }

        string b64 = Convert.ToBase64String(ms.ToArray());
        return BuildPythonScript(
            embeddedPayloadBase64: b64,
            manifestPath: null,
            geometryPath: null,
            outputBlendPath: outputBlendPath,
            statusPath: null,
            logPath: null);
    }

    /// <summary>
    /// Exports a TDCAD <see cref="BuiltScene"/> directly to a native Blender (.blend) file
    /// by invoking Blender in background mode.
    /// </summary>
    public static async Task<BlenderExportResult> ExportBlendAsync(
        BuiltScene scene,
        string outputBlendPath,
        CameraExportInfo? camera = null,
        string? sourceBaseDir = null,
        BlenderExportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var opts = options ?? new BlenderExportOptions();
        string fullOutPath = Path.GetFullPath(outputBlendPath);

        string? blenderExe = DetectBlenderExecutable(opts.BlenderExecutablePath);
        if (string.IsNullOrWhiteSpace(blenderExe))
        {
            return new BlenderExportResult(
                false, fullOutPath, null, 0, 0, 0, 0,
                "Blender executable not found. Install Blender or specify the path to the Blender binary in the export dialog.");
        }

        string? outDir = Path.GetDirectoryName(fullOutPath);
        if (!string.IsNullOrWhiteSpace(outDir))
            Directory.CreateDirectory(outDir);

        bool wineNativeUnix = IsWineNativeUnixBlender(blenderExe);

        string stagingDir = Path.Combine(Path.GetTempPath(), $"tdcad_blender_{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDir);

        try
        {
            string hostManifestPath = Path.Combine(stagingDir, "manifest.json");
            string hostGeometryPath = Path.Combine(stagingDir, "geometry.bin");
            string hostScriptPath = Path.Combine(stagingDir, "build_scene.py");
            string hostStatusPath = Path.Combine(stagingDir, "status.json");
            string hostLogPath = Path.Combine(stagingDir, "export.log");

            var (manifestJson, geometryBytes) = BuildScenePayload(scene, camera, sourceBaseDir, opts, wineNativeUnix);

            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            await File.WriteAllTextAsync(hostManifestPath, manifestJson, utf8NoBom, cancellationToken);
            await File.WriteAllBytesAsync(hostGeometryPath, geometryBytes, cancellationToken);

            string blenderManifestPath = wineNativeUnix ? TryConvertWindowsPathToUnix(hostManifestPath) : hostManifestPath;
            string blenderGeometryPath = wineNativeUnix ? TryConvertWindowsPathToUnix(hostGeometryPath) : hostGeometryPath;
            string blenderOutPath = wineNativeUnix ? TryConvertWindowsPathToUnix(fullOutPath) : fullOutPath;
            string blenderStatusPath = wineNativeUnix ? TryConvertWindowsPathToUnix(hostStatusPath) : hostStatusPath;
            string blenderLogPath = wineNativeUnix ? TryConvertWindowsPathToUnix(hostLogPath) : hostLogPath;
            string blenderScriptPath = wineNativeUnix ? TryConvertWindowsPathToUnix(hostScriptPath) : hostScriptPath;

            string pyScript = BuildPythonScript(
                embeddedPayloadBase64: null,
                manifestPath: blenderManifestPath,
                geometryPath: blenderGeometryPath,
                outputBlendPath: blenderOutPath,
                statusPath: blenderStatusPath,
                logPath: blenderLogPath);

            await File.WriteAllTextAsync(hostScriptPath, pyScript, utf8NoBom, cancellationToken);

            var runOutcome = await RunBlenderHeadlessAsync(
                blenderExe,
                wineNativeUnix,
                blenderScriptPath,
                hostStatusPath,
                hostLogPath,
                TimeSpan.FromSeconds(System.Math.Clamp(opts.TimeoutSeconds, 10, 600)),
                cancellationToken);

            if (!runOutcome.Success)
            {
                return new BlenderExportResult(
                    false, fullOutPath, runOutcome.BlenderVersion, 0, 0, 0, 0,
                    runOutcome.ErrorMessage,
                    runOutcome.LogOutput);
            }

            if (!File.Exists(fullOutPath))
            {
                return new BlenderExportResult(
                    false, fullOutPath, runOutcome.BlenderVersion, 0, 0, 0, 0,
                    "Blender completed without producing the output .blend file.",
                    runOutcome.LogOutput);
            }

            if (opts.OpenInBlenderAfterExport)
                TryLaunchBlenderGui(fullOutPath, blenderExe, wineNativeUnix);

            return new BlenderExportResult(
                true,
                fullOutPath,
                runOutcome.BlenderVersion,
                runOutcome.MeshObjectCount,
                runOutcome.PolygonCount,
                runOutcome.MaterialCount,
                runOutcome.PackedTextureCount,
                null,
                runOutcome.LogOutput);
        }
        finally
        {
            try
            {
                if (Directory.Exists(stagingDir))
                    Directory.Delete(stagingDir, recursive: true);
            }
            catch
            {
                // Non-fatal temp cleanup failure
            }
        }
    }

    /// <summary>
    /// Launches the Blender GUI detached to open an exported .blend file.
    /// </summary>
    public static bool TryLaunchBlenderGui(string blendFilePath, string? preferredBlenderPath = null)
    {
        string? blenderExe = DetectBlenderExecutable(preferredBlenderPath);
        if (string.IsNullOrWhiteSpace(blenderExe))
            return false;
        return TryLaunchBlenderGui(blendFilePath, blenderExe, IsWineNativeUnixBlender(blenderExe));
    }

    private static bool TryLaunchBlenderGui(string blendFilePath, string blenderExe, bool wineNativeUnix)
    {
        try
        {
            string fullBlend = Path.GetFullPath(blendFilePath);
            var psi = new ProcessStartInfo
            {
                UseShellExecute = false,
                CreateNoWindow = false
            };

            if (wineNativeUnix)
            {
                psi.FileName = TryConvertUnixPathToWindows(blenderExe);
                psi.ArgumentList.Add(TryConvertWindowsPathToUnix(fullBlend));
            }
            else
            {
                psi.FileName = blenderExe;
                psi.ArgumentList.Add(fullBlend);
            }

            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private sealed record BlenderHeadlessOutcome(
        bool Success,
        string? BlenderVersion,
        int MeshObjectCount,
        int PolygonCount,
        int MaterialCount,
        int PackedTextureCount,
        string? ErrorMessage,
        string? LogOutput);

    private static async Task<BlenderHeadlessOutcome> RunBlenderHeadlessAsync(
        string blenderExe,
        bool wineNativeUnix,
        string scriptArgPath,
        string hostStatusPath,
        string hostLogPath,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo
        {
            FileName = wineNativeUnix ? TryConvertUnixPathToWindows(blenderExe) : blenderExe,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = !wineNativeUnix,
            RedirectStandardError = !wineNativeUnix
        };
        psi.ArgumentList.Add("--background");
        psi.ArgumentList.Add("--factory-startup");
        psi.ArgumentList.Add("--python-exit-code");
        psi.ArgumentList.Add("1");
        psi.ArgumentList.Add("--python");
        psi.ArgumentList.Add(scriptArgPath);

        Process? proc;
        try
        {
            proc = Process.Start(psi);
        }
        catch (Exception ex)
        {
            return new BlenderHeadlessOutcome(false, null, 0, 0, 0, 0,
                $"Failed to start Blender ({psi.FileName}): {ex.Message}", null);
        }

        if (!wineNativeUnix && proc is null)
        {
            return new BlenderHeadlessOutcome(false, null, 0, 0, 0, 0,
                $"Failed to launch Blender process ({psi.FileName}).", null);
        }

        using (proc)
        {
            Task<string>? stdoutTask = (!wineNativeUnix && proc is not null) ? proc.StandardOutput.ReadToEndAsync(cancellationToken) : null;
            Task<string>? stderrTask = (!wineNativeUnix && proc is not null) ? proc.StandardError.ReadToEndAsync(cancellationToken) : null;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            if (wineNativeUnix)
            {
                // Under Wine, CreateProcessW starts native Linux ELF binaries asynchronously with
                // hProcess=NULL / pid=0 (so Process.Start returns null). Wait for the atomic status.json
                // written by the Blender Python script upon completion or error.
                try
                {
                    while (!File.Exists(hostStatusPath))
                    {
                        await Task.Delay(75, timeoutCts.Token);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    string partialLog = TryReadTextSafe(hostLogPath);
                    return new BlenderHeadlessOutcome(false, null, 0, 0, 0, 0,
                        $"Blender export timed out after {(int)timeout.TotalSeconds}s.",
                        string.IsNullOrWhiteSpace(partialLog) ? null : partialLog);
                }
            }
            else if (proc is not null)
            {
                try
                {
                    await proc.WaitForExitAsync(timeoutCts.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    try { proc.Kill(entireProcessTree: true); } catch { }
                    return new BlenderHeadlessOutcome(false, null, 0, 0, 0, 0,
                        $"Blender export timed out after {(int)timeout.TotalSeconds}s.",
                        TryReadTextSafe(hostLogPath));
                }
            }

            string stdCombined = "";
            if (stdoutTask is not null && stderrTask is not null)
            {
                string so = await stdoutTask;
                string se = await stderrTask;
                stdCombined = (so + "\n" + se).Trim();
            }

            string scriptLog = TryReadTextSafe(hostLogPath);
            string fullLog = string.IsNullOrWhiteSpace(scriptLog)
                ? stdCombined
                : (string.IsNullOrWhiteSpace(stdCombined) ? scriptLog : scriptLog + "\n" + stdCombined);

            if (File.Exists(hostStatusPath))
            {
                try
                {
                    string statusText = await File.ReadAllTextAsync(hostStatusPath, cancellationToken);
                    using var statusDoc = JsonDocument.Parse(statusText);
                    var root = statusDoc.RootElement;
                    bool ok = root.TryGetProperty("ok", out var okProp) && okProp.GetBoolean();
                    string? ver = root.TryGetProperty("blender_version", out var vp) ? vp.GetString() : null;
                    int objCount = root.TryGetProperty("mesh_objects", out var op) ? op.GetInt32() : 0;
                    int polyCount = root.TryGetProperty("polygons", out var pp) ? pp.GetInt32() : 0;
                    int matCount = root.TryGetProperty("materials", out var mp) ? mp.GetInt32() : 0;
                    int texCount = root.TryGetProperty("packed_textures", out var tp) ? tp.GetInt32() : 0;
                    string? err = root.TryGetProperty("error", out var ep) ? ep.GetString() : null;

                    if (ok)
                        return new BlenderHeadlessOutcome(true, ver, objCount, polyCount, matCount, texCount, null, fullLog);

                    return new BlenderHeadlessOutcome(false, ver, objCount, polyCount, matCount, texCount,
                        err ?? "Blender reported an unknown export error.", fullLog);
                }
                catch (Exception ex)
                {
                    return new BlenderHeadlessOutcome(false, null, 0, 0, 0, 0,
                        $"Failed to parse Blender export status: {ex.Message}", fullLog);
                }
            }

            int exitCode = (!wineNativeUnix && proc is not null) ? proc.ExitCode : -1;
            return new BlenderHeadlessOutcome(false, null, 0, 0, 0, 0,
                $"Blender exited unexpectedly (code {exitCode}) without writing export status.", fullLog);
        }
    }

    private static string TryReadTextSafe(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        catch
        {
            return "";
        }
    }

    // === Binary Geometry + JSON Manifest Serialization ===

    private sealed class SceneManifest
    {
        public string ModelName { get; set; } = "TdcadModel";
        public string RenderEngine { get; set; } = "CYCLES";
        public bool SplitObjectsByLayer { get; set; } = true;
        public bool IncludeCameraAndLighting { get; set; } = true;
        public bool IncludeAnchorsAndLines { get; set; } = true;
        public bool PackTextures { get; set; } = true;
        public float[] BoundsCenter { get; set; } = [0f, 0f, 0f];
        public float BoundsRadius { get; set; } = 5f;
        public CameraManifest? Camera { get; set; }
        public List<MaterialManifest> Materials { get; set; } = [];
        public List<MeshObjectManifest> Objects { get; set; } = [];
        public List<AnchorManifest> Anchors { get; set; } = [];
        public List<LineManifest> Lines { get; set; } = [];
    }

    private sealed class CameraManifest
    {
        public float[] Eye { get; set; } = [10f, -10f, 8f];
        public float[] Target { get; set; } = [0f, 0f, 0f];
        public float[] Up { get; set; } = [0f, 0f, 1f];
        public float FovDeg { get; set; } = 42f;
        public bool Orthographic { get; set; }
        public float OrthoScale { get; set; } = 12f;
    }

    private sealed class MaterialManifest
    {
        public string Name { get; set; } = "default";
        public float[] BaseColorLinear { get; set; } = [0.5f, 0.5f, 0.5f];
        public float Alpha { get; set; } = 1f;
        public float Roughness { get; set; } = 0.45f;
        public float Metallic { get; set; } = 0.35f;
        public float Emissive { get; set; }
        public string? TexturePath { get; set; }
        public float[] Tile { get; set; } = [1f, 1f];
    }

    private sealed class MeshObjectManifest
    {
        public string Name { get; set; } = "Model";
        public string Layer { get; set; } = "default";
        public int TriangleCount { get; set; }
        public int PositionsOffsetBytes { get; set; }
        public int UvsOffsetBytes { get; set; }
        public int MaterialIndicesOffsetBytes { get; set; }
        public List<int> MaterialSlots { get; set; } = [];
    }

    private sealed class AnchorManifest
    {
        public string Name { get; set; } = "pt";
        public float[] Position { get; set; } = [0f, 0f, 0f];
    }

    private sealed class LineManifest
    {
        public float[] P0 { get; set; } = [0f, 0f, 0f];
        public float[] P1 { get; set; } = [0f, 0f, 1f];
        public int MaterialIndex { get; set; }
    }

    private static (string ManifestJson, byte[] GeometryBytes) BuildScenePayload(
        BuiltScene scene,
        CameraExportInfo? camera,
        string? sourceBaseDir,
        BlenderExportOptions opts,
        bool mapPathsToUnix)
    {
        var manifest = new SceneManifest
        {
            ModelName = SanitizeName(opts.ModelName, "TdcadModel"),
            RenderEngine = opts.RenderEngine == BlenderRenderEngine.Eevee ? "BLENDER_EEVEE" : "CYCLES",
            SplitObjectsByLayer = opts.SplitObjectsByLayer,
            IncludeCameraAndLighting = opts.IncludeCameraAndLighting,
            IncludeAnchorsAndLines = opts.IncludeAnchorsAndLines,
            PackTextures = opts.PackTextures
        };

        Vec3 cadCenter = scene.TotalBounds.IsValid ? scene.TotalBounds.Center : Vec3.Zero;
        double rad = scene.TotalBounds.IsValid ? System.Math.Max(1.0, scene.TotalBounds.Radius) : 5.0;
        Vec3 bCenter = ToBlenderPoint(cadCenter);
        manifest.BoundsCenter = [(float)bCenter.X, (float)bCenter.Y, (float)bCenter.Z];
        manifest.BoundsRadius = (float)rad;

        // Camera (explicit viewport camera or nicely framed 3/4 default)
        var camInfo = camera ?? new CameraExportInfo(
            cadCenter + new Vec3(rad * 1.9, rad * 1.35, rad * 2.1),
            cadCenter,
            Vec3.UnitY,
            42.0,
            false);

        Vec3 bEye = ToBlenderPoint(camInfo.Eye);
        Vec3 bTarget = ToBlenderPoint(camInfo.Target);
        Vec3 bUp = ToBlenderPoint(camInfo.Up);
        double camDist = System.Math.Max(0.5, Vec3.Distance(camInfo.Eye, camInfo.Target));
        manifest.Camera = new CameraManifest
        {
            Eye = [(float)bEye.X, (float)bEye.Y, (float)bEye.Z],
            Target = [(float)bTarget.X, (float)bTarget.Y, (float)bTarget.Z],
            Up = [(float)bUp.X, (float)bUp.Y, (float)bUp.Z],
            FovDeg = (float)System.Math.Clamp(camInfo.FovDeg, 5.0, 140.0),
            Orthographic = camInfo.Orthographic,
            OrthoScale = (float)System.Math.Max(0.4, camDist * 0.9)
        };

        // Material registry deduplicated by (materialName, alphaBucket)
        var matKeyToIndex = new Dictionary<(string MatName, int AlphaKey), int>();
        var usedMatNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        int GetOrAddMaterial(string matName, float effectiveAlpha)
        {
            int alphaKey = (int)System.Math.Round(System.Math.Clamp(effectiveAlpha, 0f, 1f) * 100f);
            string normKey = string.IsNullOrWhiteSpace(matName) ? "default" : matName;
            var key = (normKey.ToLowerInvariant(), alphaKey);
            if (matKeyToIndex.TryGetValue(key, out int existing))
                return existing;

            var def = scene.Materials.TryGetValue(normKey, out var found) ? found : new MaterialDef { Name = normKey };
            int baseAlphaKey = (int)System.Math.Round(System.Math.Clamp(def.Alpha, 0f, 1f) * 100f);

            string displayName = alphaKey == baseAlphaKey
                ? SanitizeName(def.Name, "default")
                : $"{SanitizeName(def.Name, "default")}_cutaway_{alphaKey}";

            string uniqueName = displayName;
            int suffix = 2;
            while (!usedMatNames.Add(uniqueName))
                uniqueName = $"{displayName}_{suffix++}";

            string? resolvedTex = ResolveTexturePath(def.TexturePath, sourceBaseDir, mapPathsToUnix);

            int idx = manifest.Materials.Count;
            manifest.Materials.Add(new MaterialManifest
            {
                Name = uniqueName,
                BaseColorLinear =
                [
                    SrgbToLinear(def.Color.R),
                    SrgbToLinear(def.Color.G),
                    SrgbToLinear(def.Color.B)
                ],
                Alpha = alphaKey / 100f,
                Roughness = System.Math.Clamp(def.Roughness, 0.02f, 1f),
                Metallic = System.Math.Clamp(def.Metallic, 0f, 1f),
                Emissive = System.Math.Max(0f, def.Emissive),
                TexturePath = resolvedTex,
                Tile = [(float)def.Tile.X, (float)def.Tile.Y]
            });

            matKeyToIndex[key] = idx;
            return idx;
        }

        using var binStream = new MemoryStream();
        using var bw = new BinaryWriter(binStream);

        static void Align4(MemoryStream ms, BinaryWriter writer)
        {
            while (ms.Length % 4 != 0)
                writer.Write((byte)0);
        }

        // Group non-degenerate triangles by layer (or into a single mesh object)
        var validTriangles = scene.Triangles
            .Where(t => Vec3.Cross(t.P1 - t.P0, t.P2 - t.P0).LengthSquared >= 1e-12)
            .ToList();

        IEnumerable<(string Layer, string ObjName, List<RenderTriangle> Tris)> objectGroups = opts.SplitObjectsByLayer
            ? validTriangles
                .GroupBy(t => string.IsNullOrWhiteSpace(t.LayerName) ? "default" : t.LayerName, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Layer: g.Key, ObjName: SanitizeName(g.Key, "default"), Tris: g.ToList()))
            : validTriangles.Count > 0
                ? [(Layer: "default", ObjName: manifest.ModelName, Tris: validTriangles)]
                : [];

        foreach (var (layerName, objName, tris) in objectGroups)
        {
            if (tris.Count == 0) continue;

            var localSlots = new List<int>();
            var globalToLocalSlot = new Dictionary<int, int>();

            int triCount = tris.Count;
            var posFloats = new float[triCount * 9];
            var uvFloats = new float[triCount * 6];
            var matIndices = new int[triCount];

            int pIdx = 0, uIdx = 0;
            for (int i = 0; i < triCount; i++)
            {
                var tri = tris[i];
                int globalMat = GetOrAddMaterial(tri.MaterialName, tri.EffectiveAlpha);
                if (!globalToLocalSlot.TryGetValue(globalMat, out int localSlot))
                {
                    localSlot = localSlots.Count;
                    localSlots.Add(globalMat);
                    globalToLocalSlot[globalMat] = localSlot;
                }
                matIndices[i] = localSlot;

                Vec3 p0 = ToBlenderPoint(tri.P0);
                Vec3 p1 = ToBlenderPoint(tri.P1);
                Vec3 p2 = ToBlenderPoint(tri.P2);

                posFloats[pIdx++] = (float)p0.X; posFloats[pIdx++] = (float)p0.Y; posFloats[pIdx++] = (float)p0.Z;
                posFloats[pIdx++] = (float)p1.X; posFloats[pIdx++] = (float)p1.Y; posFloats[pIdx++] = (float)p1.Z;
                posFloats[pIdx++] = (float)p2.X; posFloats[pIdx++] = (float)p2.Y; posFloats[pIdx++] = (float)p2.Z;

                // TDCAD and Blender both use bottom-left UV origin
                uvFloats[uIdx++] = (float)tri.Uv0.X; uvFloats[uIdx++] = (float)tri.Uv0.Y;
                uvFloats[uIdx++] = (float)tri.Uv1.X; uvFloats[uIdx++] = (float)tri.Uv1.Y;
                uvFloats[uIdx++] = (float)tri.Uv2.X; uvFloats[uIdx++] = (float)tri.Uv2.Y;
            }

            Align4(binStream, bw);
            int posOffset = (int)binStream.Length;
            byte[] posBytes = new byte[posFloats.Length * sizeof(float)];
            Buffer.BlockCopy(posFloats, 0, posBytes, 0, posBytes.Length);
            bw.Write(posBytes);

            Align4(binStream, bw);
            int uvOffset = (int)binStream.Length;
            byte[] uvBytes = new byte[uvFloats.Length * sizeof(float)];
            Buffer.BlockCopy(uvFloats, 0, uvBytes, 0, uvBytes.Length);
            bw.Write(uvBytes);

            Align4(binStream, bw);
            int matOffset = (int)binStream.Length;
            byte[] matBytes = new byte[matIndices.Length * sizeof(int)];
            Buffer.BlockCopy(matIndices, 0, matBytes, 0, matBytes.Length);
            bw.Write(matBytes);

            manifest.Objects.Add(new MeshObjectManifest
            {
                Name = objName,
                Layer = layerName,
                TriangleCount = triCount,
                PositionsOffsetBytes = posOffset,
                UvsOffsetBytes = uvOffset,
                MaterialIndicesOffsetBytes = matOffset,
                MaterialSlots = localSlots
            });
        }

        // Anchor points (PT elements) and explicit LINE elements
        if (opts.IncludeAnchorsAndLines)
        {
            foreach (var pt in scene.Points)
            {
                Vec3 bp = ToBlenderPoint(pt.Position);
                manifest.Anchors.Add(new AnchorManifest
                {
                    Name = string.IsNullOrWhiteSpace(pt.Name) ? "pt" : pt.Name,
                    Position = [(float)bp.X, (float)bp.Y, (float)bp.Z]
                });
            }

            foreach (var ln in scene.Lines)
            {
                if (!ln.IsExplicitLine) continue;
                if (Vec3.Distance(ln.P0, ln.P1) < 1e-5) continue;

                var def = scene.Materials.TryGetValue(ln.MaterialName, out var found) ? found : new MaterialDef();
                int matIdx = GetOrAddMaterial(ln.MaterialName, def.Alpha);
                Vec3 bp0 = ToBlenderPoint(ln.P0);
                Vec3 bp1 = ToBlenderPoint(ln.P1);
                manifest.Lines.Add(new LineManifest
                {
                    P0 = [(float)bp0.X, (float)bp0.Y, (float)bp0.Z],
                    P1 = [(float)bp1.X, (float)bp1.Y, (float)bp1.Z],
                    MaterialIndex = matIdx
                });
            }
        }

        string json = JsonSerializer.Serialize(manifest, JsonOpts);
        return (json, binStream.ToArray());
    }

    private static string? ResolveTexturePath(string? texturePath, string? sourceBaseDir, bool mapPathsToUnix)
    {
        if (string.IsNullOrWhiteSpace(texturePath))
            return null;

        try
        {
            string normalized = texturePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            string full = Path.IsPathRooted(normalized) || string.IsNullOrWhiteSpace(sourceBaseDir)
                ? Path.GetFullPath(normalized)
                : Path.GetFullPath(Path.Combine(sourceBaseDir, normalized));

            if (!File.Exists(full))
                return null;

            return mapPathsToUnix ? TryConvertWindowsPathToUnix(full) : full;
        }
        catch
        {
            return null;
        }
    }

    private static string SanitizeName(string? name, string fallback)
    {
        if (string.IsNullOrWhiteSpace(name))
            return fallback;
        string trimmed = name.Trim();
        return trimmed.Length > 0 ? trimmed : fallback;
    }

    private static string PyStringLiteral(string? value) =>
        value is null ? "None" : JsonSerializer.Serialize(value);

    private static string BuildPythonScript(
        string? embeddedPayloadBase64,
        string? manifestPath,
        string? geometryPath,
        string? outputBlendPath,
        string? statusPath,
        string? logPath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Exported by TDCAD — Native Blender Scene Builder");
        sb.AppendLine("# Compatible with Blender 3.6 – 5.2+ (Cycles & EEVEE)");
        sb.AppendLine("import base64");
        sb.AppendLine("import gzip");
        sb.AppendLine("import json");
        sb.AppendLine("import math");
        sb.AppendLine("import os");
        sb.AppendLine("import struct");
        sb.AppendLine("import traceback");
        sb.AppendLine("import bpy");
        sb.AppendLine("import numpy as np");
        sb.AppendLine("from mathutils import Matrix, Vector");
        sb.AppendLine();
        sb.AppendLine($"MANIFEST_PATH = {PyStringLiteral(manifestPath)}");
        sb.AppendLine($"GEOMETRY_PATH = {PyStringLiteral(geometryPath)}");
        sb.AppendLine($"OUTPUT_BLEND_PATH = {PyStringLiteral(outputBlendPath)}");
        sb.AppendLine($"STATUS_PATH = {PyStringLiteral(statusPath)}");
        sb.AppendLine($"LOG_PATH = {PyStringLiteral(logPath)}");

        if (embeddedPayloadBase64 is not null)
        {
            sb.AppendLine("EMBEDDED_PAYLOAD_B64 = (");
            for (int i = 0; i < embeddedPayloadBase64.Length; i += 100)
            {
                int len = System.Math.Min(100, embeddedPayloadBase64.Length - i);
                sb.Append("    \"").Append(embeddedPayloadBase64.AsSpan(i, len)).AppendLine("\"");
            }
            sb.AppendLine(")");
        }
        else
        {
            sb.AppendLine("EMBEDDED_PAYLOAD_B64 = None");
        }

        sb.AppendLine();
        sb.AppendLine(PythonBuilderBody);
        return sb.ToString();
    }

    private const string PythonBuilderBody = """
_LOG_LINES = []


def _log(msg):
    _LOG_LINES.append(str(msg))
    print("[TDCAD]", msg, flush=True)


def _flush_log():
    if LOG_PATH:
        try:
            with open(LOG_PATH, "w", encoding="utf-8") as f:
                f.write("\n".join(_LOG_LINES) + "\n")
        except Exception:
            pass


def _write_status(ok, mesh_objects=0, polygons=0, materials=0, packed_textures=0, error=None):
    _flush_log()
    if not STATUS_PATH:
        return
    payload = {
        "ok": bool(ok),
        "blender_version": ".".join(str(v) for v in bpy.app.version),
        "mesh_objects": int(mesh_objects),
        "polygons": int(polygons),
        "materials": int(materials),
        "packed_textures": int(packed_textures),
        "error": error,
    }
    tmp_path = STATUS_PATH + ".tmp"
    with open(tmp_path, "w", encoding="utf-8") as f:
        json.dump(payload, f)
    os.replace(tmp_path, STATUS_PATH)


def _load_payload():
    if EMBEDDED_PAYLOAD_B64:
        raw = gzip.decompress(base64.b64decode(EMBEDDED_PAYLOAD_B64))
        json_len = struct.unpack_from("<I", raw, 0)[0]
        manifest = json.loads(raw[4 : 4 + json_len].decode("utf-8"))
        geom_bytes = memoryview(raw)[4 + json_len :]
        return manifest, geom_bytes
    with open(MANIFEST_PATH, "r", encoding="utf-8-sig") as f:
        manifest = json.load(f)
    with open(GEOMETRY_PATH, "rb") as f:
        geom_bytes = memoryview(f.read())
    return manifest, geom_bytes


def _reset_scene():
    # Keep default Blender workspaces/screens (Layout, Shading, Rendering) while clearing starter objects
    scene = bpy.context.scene
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for col in list(bpy.data.collections):
        bpy.data.collections.remove(col)
    for block_coll in (
        bpy.data.meshes,
        bpy.data.curves,
        bpy.data.lights,
        bpy.data.cameras,
        bpy.data.materials,
        bpy.data.images,
    ):
        for block in list(block_coll):
            if block.users == 0:
                block_coll.remove(block)
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    return scene


def _get_or_create_collection(name, parent):
    existing = bpy.data.collections.get(name)
    if existing is not None:
        return existing
    col = bpy.data.collections.new(name)
    parent.children.link(col)
    return col


def _ensure_node_tree(id_block):
    nt = getattr(id_block, "node_tree", None)
    if nt is None and hasattr(id_block, "use_nodes"):
        id_block.use_nodes = True
        nt = id_block.node_tree
    return nt


def _build_materials(manifest):
    created = []
    packed_images = set()

    for mdef in manifest.get("materials", []):
        mat = bpy.data.materials.new(name=mdef["name"])
        nt = _ensure_node_tree(mat)
        nodes = nt.nodes
        links = nt.links

        bsdf = nodes.get("Principled BSDF")
        if bsdf is None:
            nodes.clear()
            out_node = nodes.new("ShaderNodeOutputMaterial")
            out_node.location = (300, 0)
            bsdf = nodes.new("ShaderNodeBsdfPrincipled")
            bsdf.location = (0, 0)
            links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

        col = mdef.get("base_color_linear", [0.5, 0.5, 0.5])
        alpha = float(mdef.get("alpha", 1.0))
        roughness = float(mdef.get("roughness", 0.45))
        metallic = float(mdef.get("metallic", 0.35))
        emissive = float(mdef.get("emissive", 0.0))

        if "Base Color" in bsdf.inputs:
            bsdf.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1.0)
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = metallic
        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = roughness
        if "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha

        if alpha < 0.99:
            if hasattr(mat, "surface_render_method"):
                mat.surface_render_method = "BLENDED"
            elif hasattr(mat, "blend_method"):
                mat.blend_method = "BLEND"
            if "IOR" in bsdf.inputs:
                bsdf.inputs["IOR"].default_value = 1.45

        if emissive > 0.01:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (col[0], col[1], col[2], 1.0)
            elif "Emission" in bsdf.inputs:
                bsdf.inputs["Emission"].default_value = (col[0], col[1], col[2], 1.0)
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emissive

        tex_path = mdef.get("texture_path")
        if tex_path and os.path.isfile(tex_path):
            try:
                img = bpy.data.images.load(tex_path, check_existing=True)
                if manifest.get("pack_textures", True) and img.packed_file is None:
                    img.pack()
                if img.packed_file is not None:
                    packed_images.add(img.name)

                tex_coord = nodes.new("ShaderNodeTexCoord")
                tex_coord.location = (-780, 0)
                mapping = nodes.new("ShaderNodeMapping")
                mapping.location = (-560, 0)
                tile = mdef.get("tile", [1.0, 1.0])
                mapping.inputs["Scale"].default_value = (float(tile[0]), float(tile[1]), 1.0)

                tex_node = nodes.new("ShaderNodeTexImage")
                tex_node.location = (-320, 0)
                tex_node.image = img

                links.new(tex_coord.outputs["UV"], mapping.inputs["Vector"])
                links.new(mapping.outputs["Vector"], tex_node.inputs["Vector"])
                links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
            except Exception as exc:
                _log(f"Warning: failed to load texture '{tex_path}': {exc}")

        mat.diffuse_color = (col[0], col[1], col[2], alpha)
        created.append(mat)

    return created, len(packed_images)


def _build_meshes(scene, manifest, geom_bytes, materials):
    root_col = _get_or_create_collection(manifest.get("model_name", "TdcadModel"), scene.collection)
    split_by_layer = bool(manifest.get("split_objects_by_layer", True))

    mesh_obj_count = 0
    total_polys = 0

    for odef in manifest.get("objects", []):
        tri_count = int(odef["triangle_count"])
        if tri_count <= 0:
            continue

        vert_count = tri_count * 3
        pos_off = int(odef["positions_offset_bytes"])
        uv_off = int(odef["uvs_offset_bytes"])
        mat_off = int(odef["material_indices_offset_bytes"])

        positions = np.frombuffer(geom_bytes, dtype="<f4", count=vert_count * 3, offset=pos_off)
        uvs = np.frombuffer(geom_bytes, dtype="<f4", count=vert_count * 2, offset=uv_off)
        mat_indices = np.frombuffer(geom_bytes, dtype="<i4", count=tri_count, offset=mat_off)

        mesh = bpy.data.meshes.new(name=odef["name"])
        mesh.vertices.add(vert_count)
        mesh.vertices.foreach_set("co", positions)

        mesh.loops.add(vert_count)
        mesh.loops.foreach_set("vertex_index", np.arange(vert_count, dtype=np.int32))

        mesh.polygons.add(tri_count)
        mesh.polygons.foreach_set("loop_start", np.arange(0, vert_count, 3, dtype=np.int32))
        mesh.polygons.foreach_set("loop_total", np.full(tri_count, 3, dtype=np.int32))
        mesh.polygons.foreach_set("material_index", mat_indices)

        uv_layer = mesh.uv_layers.new(name="UVMap")
        if hasattr(uv_layer, "uv"):
            uv_layer.uv.foreach_set("vector", uvs)
        else:
            uv_layer.data.foreach_set("uv", uvs)

        for global_mat_idx in odef.get("material_slots", []):
            if 0 <= global_mat_idx < len(materials):
                mesh.materials.append(materials[global_mat_idx])

        mesh.update()

        obj = bpy.data.objects.new(name=odef["name"], object_data=mesh)
        if split_by_layer:
            layer_col = _get_or_create_collection(odef.get("layer", "default"), root_col)
            layer_col.objects.link(obj)
        else:
            root_col.objects.link(obj)

        mesh_obj_count += 1
        total_polys += tri_count

    return root_col, mesh_obj_count, total_polys


def _build_anchors_and_lines(root_col, manifest, materials):
    rad = max(1.0, float(manifest.get("bounds_radius", 5.0)))

    anchors = manifest.get("anchors", [])
    if anchors:
        anchors_col = _get_or_create_collection("Anchors", root_col)
        empty_size = max(0.15, rad * 0.03)
        for pt in anchors:
            emp = bpy.data.objects.new(name=pt["name"], object_data=None)
            emp.empty_display_type = "PLAIN_AXES"
            emp.empty_display_size = empty_size
            emp.location = tuple(pt["position"])
            anchors_col.objects.link(emp)

    lines = manifest.get("lines", [])
    if lines:
        lines_col = _get_or_create_collection("Lines", root_col)
        bevel_rad = max(0.015, rad * 0.004)
        for idx, ln in enumerate(lines):
            curve_data = bpy.data.curves.new(name=f"Line_{idx + 1}", type="CURVE")
            curve_data.dimensions = "3D"
            curve_data.bevel_depth = bevel_rad
            curve_data.bevel_resolution = 2
            spline = curve_data.splines.new(type="POLY")
            spline.points.add(1)
            p0 = ln["p0"]
            p1 = ln["p1"]
            spline.points[0].co = (p0[0], p0[1], p0[2], 1.0)
            spline.points[1].co = (p1[0], p1[1], p1[2], 1.0)
            mat_idx = int(ln.get("material_index", -1))
            if 0 <= mat_idx < len(materials):
                curve_data.materials.append(materials[mat_idx])
            curve_obj = bpy.data.objects.new(name=f"Line_{idx + 1}", object_data=curve_data)
            lines_col.objects.link(curve_obj)


def _look_at_matrix(eye, target, up):
    fwd = (target - eye)
    if fwd.length < 1e-6:
        fwd = Vector((0.0, 1.0, 0.0))
    else:
        fwd.normalize()

    up_vec = up.normalized() if up.length > 1e-6 else Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up_vec)
    if right.length < 1e-6:
        fallback = Vector((0.0, 1.0, 0.0)) if abs(fwd.z) > 0.9 else Vector((0.0, 0.0, 1.0))
        right = fwd.cross(fallback)
    right.normalize()
    true_up = right.cross(fwd).normalized()

    rot = Matrix((
        (right.x, true_up.x, -fwd.x),
        (right.y, true_up.y, -fwd.y),
        (right.z, true_up.z, -fwd.z),
    ))
    return rot.to_4x4()


def _build_camera_and_lighting(scene, manifest):
    studio_col = _get_or_create_collection("Studio", scene.collection)
    center = Vector(manifest.get("bounds_center", [0.0, 0.0, 0.0]))
    rad = max(1.0, float(manifest.get("bounds_radius", 5.0)))

    cam_def = manifest.get("camera")
    if cam_def:
        eye = Vector(cam_def["eye"])
        target = Vector(cam_def["target"])
        up = Vector(cam_def["up"])
        cam_dist = max(1.0, (target - eye).length)

        cam_data = bpy.data.cameras.new(name="TDCAD_Camera")
        cam_data.sensor_fit = "VERTICAL"
        if cam_def.get("orthographic", False):
            cam_data.type = "ORTHO"
            cam_data.ortho_scale = float(cam_def.get("ortho_scale", rad * 2.4))
        else:
            cam_data.type = "PERSP"
            cam_data.lens_unit = "FOV"
            cam_data.angle = math.radians(float(cam_def.get("fov_deg", 42.0)))

        cam_data.clip_start = max(0.01, rad * 0.002)
        cam_data.clip_end = max(1000.0, max(rad, cam_dist) * 20.0)

        cam_obj = bpy.data.objects.new(name="TDCAD_Camera", object_data=cam_data)
        cam_mat = _look_at_matrix(eye, target, up)
        cam_mat.translation = eye
        cam_obj.matrix_world = cam_mat
        studio_col.objects.link(cam_obj)
        scene.camera = cam_obj

    # 3-Point Sci-Fi Studio Lighting (inverse-square scaled to model radius)
    light_specs = [
        ("Key_Light",  center + Vector(( rad * 2.2, -rad * 2.4, rad * 2.6)), (1.00, 0.97, 0.92), rad * 1.4, 11.0),
        ("Fill_Light", center + Vector((-rad * 2.6, -rad * 1.5, rad * 1.2)), (0.65, 0.80, 1.00), rad * 1.8,  3.8),
        ("Rim_Light",  center + Vector((-rad * 0.6,  rad * 2.8, rad * 2.0)), (0.75, 0.88, 1.00), rad * 1.5,  5.5),
    ]
    for name, pos, color, size, intensity in light_specs:
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.shape = "RECTANGLE"
        ldata.size = size
        ldata.size_y = size * 0.75
        ldata.color = color
        dist = max(1.0, (center - pos).length)
        ldata.energy = intensity * (dist * dist)
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        lmat = _look_at_matrix(pos, center, Vector((0.0, 0.0, 1.0)))
        lmat.translation = pos
        lobj.matrix_world = lmat
        studio_col.objects.link(lobj)

    # Space Studio gradient World shader
    world = bpy.data.worlds.new(name="TDCAD_SpaceStudio")
    scene.world = world
    nt = _ensure_node_tree(world)
    nodes = nt.nodes
    links = nt.links
    nodes.clear()

    out_world = nodes.new("ShaderNodeOutputWorld")
    out_world.location = (420, 0)
    bg = nodes.new("ShaderNodeBackground")
    bg.location = (180, 0)
    bg.inputs["Strength"].default_value = 0.45

    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.location = (-120, 0)
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (0.008, 0.012, 0.024, 1.0)
    ramp.color_ramp.elements[1].position = 1.0
    ramp.color_ramp.elements[1].color = (0.005, 0.008, 0.018, 1.0)
    mid = ramp.color_ramp.elements.new(0.5)
    mid.color = (0.020, 0.032, 0.058, 1.0)

    sep = nodes.new("ShaderNodeSeparateXYZ")
    sep.location = (-340, 0)
    tc = nodes.new("ShaderNodeTexCoord")
    tc.location = (-560, 0)

    links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], bg.inputs["Color"])
    links.new(bg.outputs["Background"], out_world.inputs["Surface"])


def _configure_render_settings(scene, manifest):
    requested = manifest.get("render_engine", "CYCLES")
    if requested == "CYCLES":
        try:
            scene.render.engine = "CYCLES"
            scene.cycles.samples = 64
            if hasattr(scene.cycles, "use_denoising"):
                scene.cycles.use_denoising = True
        except Exception as exc:
            _log(f"Warning: could not select CYCLES ({exc}); using default engine.")
    else:
        for candidate in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
            try:
                scene.render.engine = candidate
                break
            except Exception:
                continue

    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    scene.render.resolution_percentage = 100

    for view_transform in ("AgX", "Filmic"):
        try:
            scene.view_settings.view_transform = view_transform
            break
        except Exception:
            continue

    rad = max(1.0, float(manifest.get("bounds_radius", 5.0)))
    clip_end = max(1000.0, rad * 25.0)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                for space in area.spaces:
                    if space.type == "VIEW_3D":
                        space.clip_start = max(0.01, rad * 0.002)
                        space.clip_end = clip_end


def main():
    try:
        manifest, geom_bytes = _load_payload()
        scene = _reset_scene()
        materials, packed_tex_count = _build_materials(manifest)
        root_col, mesh_obj_count, total_polys = _build_meshes(scene, manifest, geom_bytes, materials)

        if manifest.get("include_anchors_and_lines", True):
            _build_anchors_and_lines(root_col, manifest, materials)

        if manifest.get("include_camera_and_lighting", True):
            _build_camera_and_lighting(scene, manifest)

        _configure_render_settings(scene, manifest)

        if OUTPUT_BLEND_PATH:
            out_dir = os.path.dirname(os.path.abspath(OUTPUT_BLEND_PATH))
            if out_dir:
                os.makedirs(out_dir, exist_ok=True)
            bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(OUTPUT_BLEND_PATH), compress=True)
            _log(f"Saved Blender scene to {OUTPUT_BLEND_PATH}")

        _log(
            f"Built {mesh_obj_count} mesh object(s), {total_polys} polygon(s), "
            f"{len(materials)} material(s), {packed_tex_count} packed texture(s)."
        )
        _write_status(
            ok=True,
            mesh_objects=mesh_obj_count,
            polygons=total_polys,
            materials=len(materials),
            packed_textures=packed_tex_count,
        )
    except Exception as exc:
        tb = traceback.format_exc()
        _log(tb)
        _write_status(ok=False, error=f"{type(exc).__name__}: {exc}")
        raise


if __name__ == "__main__":
    main()
""";
}

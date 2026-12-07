using System.Diagnostics;
using System.Text.Json;
using Tdcad.Core.Export;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class BlenderExporterTests
{
    private const string SampleDoc = """
        # Test Sci-Fi Module
        UNIT meters
        MAT hull   COLOR #7A828C  ROUGH 0.40  METAL 0.70
        MAT glass  COLOR #48C4FF  ALPHA 0.30
        MAT glow   COLOR #33E6FF  EMISSIVE 4.0
        LAYER outer CUTAWAY ALPHA 0.25
        BEGIN SUBMODEL fin
          BOX hull POS 0 0 0 SIZE 0.5 1 2
        END SUBMODEL
        PT   anchor1  1 2 3
        LINE glow     0 0 0   4 0 0
        TRI  hull     0 0 0   2 0 0   1 2 0
        QUAD glass    0 0 0   2 0 0   2 2 0   0 2 0  LAYER outer
        BOX  hull     POS 0 0 0  SIZE 4 2 6  ROT 0 15 0  LAYER outer
        CYL  hull     POS 2 0 0  RAD 0.5 LEN 3 SEG 16
        REF  #fin     POS -3 0 0  ROT 0 90 0
        GREEBLE hull  POS 0 1 0  SIZE 3 0.2 3  STYLE panels  DENSITY 3  HEIGHT 0.2  SEED 77
        """;

    [Fact]
    public void CoordinateConversion_IsRightHandedZUp()
    {
        Vec3 bx = BlenderExporter.ToBlenderPoint(Vec3.UnitX);
        Vec3 by = BlenderExporter.ToBlenderPoint(Vec3.UnitY);
        Vec3 bz = BlenderExporter.ToBlenderPoint(Vec3.UnitZ);

        Assert.Equal(new Vec3(1, 0, 0), bx);
        Assert.Equal(new Vec3(0, 0, 1), by);
        Assert.Equal(new Vec3(0, -1, 0), bz);

        // Determinant of rotation matrix must be +1 (preserves outward triangle winding)
        double det = Vec3.Dot(bx, Vec3.Cross(by, bz));
        Assert.Equal(1.0, det, 6);

        // Concrete anchor point (1, 2, 3) in Y-up -> (1, -3, 2) in Z-up
        Assert.Equal(new Vec3(1, -3, 2), BlenderExporter.ToBlenderPoint(new Vec3(1, 2, 3)));
    }

    [Fact]
    public void SrgbToLinear_ConvertsCorrectly()
    {
        Assert.Equal(0f, BlenderExporter.SrgbToLinear(0f), 5);
        Assert.Equal(1f, BlenderExporter.SrgbToLinear(1f), 5);
        Assert.InRange(BlenderExporter.SrgbToLinear(0.5f), 0.21f, 0.22f);
        Assert.True(BlenderExporter.SrgbToLinear(0.2f) < 0.2f);
    }

    [Fact]
    public void PathTranslation_HandlesWinePaths()
    {
        Assert.Equal("/home/justin/model.blend",
            BlenderExporter.TryConvertWindowsPathToUnix(@"Z:\home\justin\model.blend"));
        Assert.Equal("/tmp/wineprefix/drive_c/users/justin/Temp/a.py",
            BlenderExporter.TryConvertWindowsPathToUnix(@"C:\users\justin\Temp\a.py", "/tmp/wineprefix"));
        Assert.Equal(@"Z:\usr\bin\blender",
            BlenderExporter.TryConvertUnixPathToWindows("/usr/bin/blender"));
    }

    [Fact]
    public async Task ExportPythonScript_IsSelfContainedAndRunsInBlender()
    {
        string? blenderExe = BlenderExporter.DetectBlenderExecutable();
        Assert.False(string.IsNullOrWhiteSpace(blenderExe), "Blender must be installed to run Blender export integration tests.");

        var doc = TdcadParser.Parse(SampleDoc);
        var scene = SceneBuilder.Build(doc);

        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_py_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string scriptPath = Path.Combine(tempDir, "model.py");
            string outBlend = Path.Combine(tempDir, "from_py.blend");

            string py = BlenderExporter.ExportPythonScript(
                scene,
                options: new BlenderExportOptions { ModelName = "PyTestModel" },
                outputBlendPath: outBlend);

            Assert.Contains("EMBEDDED_PAYLOAD_B64", py);
            Assert.Contains("Principled BSDF", py);
            await File.WriteAllTextAsync(scriptPath, py);

            var psi = new ProcessStartInfo
            {
                FileName = blenderExe!,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.ArgumentList.Add("--background");
            psi.ArgumentList.Add("--factory-startup");
            psi.ArgumentList.Add("--python-exit-code");
            psi.ArgumentList.Add("1");
            psi.ArgumentList.Add("--python");
            psi.ArgumentList.Add(scriptPath);

            using var proc = Process.Start(psi)!;
            string stdout = await proc.StandardOutput.ReadToEndAsync();
            string stderr = await proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync();

            Assert.True(proc.ExitCode == 0, $"Standalone .py failed in Blender (code {proc.ExitCode}):\n{stdout}\n{stderr}");
            Assert.True(File.Exists(outBlend), "Standalone .py did not write output .blend file.");
            Assert.True(new FileInfo(outBlend).Length > 1000);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task ExportBlend_SampleDoc_CreatesValidBlendFileWithCollectionsMaterialsAnchorsAndStudio()
    {
        string? blenderExe = BlenderExporter.DetectBlenderExecutable();
        Assert.False(string.IsNullOrWhiteSpace(blenderExe), "Blender must be installed to run Blender export integration tests.");

        var doc = TdcadParser.Parse(SampleDoc);
        var scene = SceneBuilder.Build(doc);
        int expectedValidTris = scene.Triangles.Count(t => Vec3.Cross(t.P1 - t.P0, t.P2 - t.P0).LengthSquared >= 1e-12);

        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_blend_sample_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string outBlend = Path.Combine(tempDir, "sample.blend");
            var result = await BlenderExporter.ExportBlendAsync(
                scene,
                outBlend,
                camera: new CameraExportInfo(new Vec3(10, 8, 12), Vec3.Zero, Vec3.UnitY, 42.0, false),
                options: new BlenderExportOptions
                {
                    ModelName = "SampleModule",
                    RenderEngine = BlenderRenderEngine.Cycles,
                    SplitObjectsByLayer = true,
                    IncludeCameraAndLighting = true,
                    IncludeAnchorsAndLines = true,
                    PackTextures = true
                });

            Assert.True(result.Success, $"Blender export failed: {result.ErrorMessage}\n{result.LogOutput}");
            Assert.True(File.Exists(outBlend));
            Assert.Equal(expectedValidTris, result.PolygonCount);
            Assert.True(result.MeshObjectCount >= 2); // default + outer layers
            Assert.False(string.IsNullOrWhiteSpace(result.BlenderVersion));

            using var report = await InspectBlendFileAsync(blenderExe!, outBlend);
            var root = report.RootElement;

            Assert.Equal("METRIC", root.GetProperty("unit_system").GetString());
            Assert.Equal("CYCLES", root.GetProperty("render_engine").GetString());
            Assert.Equal(expectedValidTris, root.GetProperty("total_polygons").GetInt32());
            Assert.True(root.GetProperty("all_meshes_have_uv").GetBoolean());
            Assert.True(root.GetProperty("has_active_camera").GetBoolean());
            Assert.Equal(3, root.GetProperty("light_count").GetInt32());
            Assert.True(root.GetProperty("has_world_nodes").GetBoolean());

            var collections = root.GetProperty("collections").EnumerateArray().Select(e => e.GetString()).ToHashSet();
            Assert.Contains("SampleModule", collections);
            Assert.Contains("outer", collections);
            Assert.Contains("default", collections);
            Assert.Contains("Anchors", collections);
            Assert.Contains("Lines", collections);
            Assert.Contains("Studio", collections);

            // Verify PT anchor1 at Z-up (1, -3, 2)
            var anchors = root.GetProperty("anchors");
            Assert.True(anchors.TryGetProperty("anchor1", out var a1));
            Assert.Equal(1.0, a1[0].GetDouble(), 3);
            Assert.Equal(-3.0, a1[1].GetDouble(), 3);
            Assert.Equal(2.0, a1[2].GetDouble(), 3);

            // Verify explicit LINE curve exists
            Assert.Equal(1, root.GetProperty("curve_count").GetInt32());

            // Verify cutaway hull variant and emissive glow material
            var mats = root.GetProperty("materials");
            Assert.True(mats.TryGetProperty("hull_cutaway_25", out var cutawayHull));
            Assert.InRange(cutawayHull.GetProperty("alpha").GetDouble(), 0.24, 0.26);
            Assert.True(mats.TryGetProperty("glow", out var glowMat));
            Assert.InRange(glowMat.GetProperty("emission_strength").GetDouble(), 3.9, 4.1);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task ExportBlend_FrigateSample_PacksTexturesAndPreservesLayersAndEmissive()
    {
        string? blenderExe = BlenderExporter.DetectBlenderExecutable();
        Assert.False(string.IsNullOrWhiteSpace(blenderExe), "Blender must be installed to run Blender export integration tests.");

        string repoRoot = FindRepoRoot();
        string frigatePath = Path.Combine(repoRoot, "samples", "frigate_bow.tdcad");
        Assert.True(File.Exists(frigatePath), $"Missing sample file at {frigatePath}");

        var doc = TdcadParser.Parse(await File.ReadAllTextAsync(frigatePath), frigatePath);
        Assert.Empty(doc.Diagnostics);
        var scene = SceneBuilder.Build(doc);

        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_blend_frigate_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string outBlend = Path.Combine(tempDir, "frigate_bow.blend");
            var result = await BlenderExporter.ExportBlendAsync(
                scene,
                outBlend,
                sourceBaseDir: Path.GetDirectoryName(frigatePath),
                options: new BlenderExportOptions
                {
                    ModelName = "VanguardCorvette",
                    RenderEngine = BlenderRenderEngine.Cycles,
                    SplitObjectsByLayer = true,
                    IncludeCameraAndLighting = true,
                    IncludeAnchorsAndLines = true,
                    PackTextures = true
                });

            Assert.True(result.Success, $"Frigate Blender export failed: {result.ErrorMessage}\n{result.LogOutput}");
            Assert.Equal(2, result.PackedTextureCount); // hull_panel.png + hazard_stripe.png

            using var report = await InspectBlendFileAsync(blenderExe!, outBlend);
            var root = report.RootElement;

            var collections = root.GetProperty("collections").EnumerateArray().Select(e => e.GetString()).ToHashSet();
            Assert.Contains("outer_hull", collections);
            Assert.Contains("interior", collections);
            Assert.Contains("greebles", collections);
            Assert.Contains("Anchors", collections);
            Assert.Contains("Lines", collections);
            Assert.Contains("Studio", collections);

            var packedImages = root.GetProperty("packed_images").EnumerateArray().Select(e => e.GetString()!).ToList();
            Assert.Contains(packedImages, n => n.Contains("hull_panel", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(packedImages, n => n.Contains("hazard_stripe", StringComparison.OrdinalIgnoreCase));

            var mats = root.GetProperty("materials");
            Assert.True(mats.TryGetProperty("reactor_glow", out var reactorMat));
            Assert.True(reactorMat.GetProperty("emission_strength").GetDouble() >= 3.9);
            Assert.True(mats.TryGetProperty("canopy_glass", out var glassMat));
            Assert.True(glassMat.GetProperty("alpha").GetDouble() < 0.4);

            // PT nose_hardpoint (0, 0, 9.0) -> Blender (0, -9.0, 0)
            var anchors = root.GetProperty("anchors");
            Assert.True(anchors.TryGetProperty("nose_hardpoint", out var nose));
            Assert.Equal(0.0, nose[0].GetDouble(), 3);
            Assert.Equal(-9.0, nose[1].GetDouble(), 3);
            Assert.Equal(0.0, nose[2].GetDouble(), 3);
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public async Task ExportBlend_EeveeEngineAndSingleMeshOption_RespectsFlags()
    {
        string? blenderExe = BlenderExporter.DetectBlenderExecutable();
        Assert.False(string.IsNullOrWhiteSpace(blenderExe));

        var doc = TdcadParser.Parse(SampleDoc);
        var scene = SceneBuilder.Build(doc);

        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_blend_eevee_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string outBlend = Path.Combine(tempDir, "single_eevee.blend");
            var result = await BlenderExporter.ExportBlendAsync(
                scene,
                outBlend,
                options: new BlenderExportOptions
                {
                    ModelName = "SingleMesh",
                    RenderEngine = BlenderRenderEngine.Eevee,
                    SplitObjectsByLayer = false,
                    IncludeCameraAndLighting = false,
                    IncludeAnchorsAndLines = false
                });

            Assert.True(result.Success, $"EEVEE Blender export failed: {result.ErrorMessage}\n{result.LogOutput}");
            Assert.Equal(1, result.MeshObjectCount);

            using var report = await InspectBlendFileAsync(blenderExe!, outBlend);
            var root = report.RootElement;

            string engine = root.GetProperty("render_engine").GetString() ?? "";
            Assert.StartsWith("BLENDER_EEVEE", engine);
            Assert.Equal(1, root.GetProperty("mesh_count").GetInt32());
            Assert.False(root.GetProperty("has_active_camera").GetBoolean());
            Assert.Equal(0, root.GetProperty("light_count").GetInt32());
            Assert.Equal(0, root.GetProperty("curve_count").GetInt32());
            Assert.Equal(0, root.GetProperty("anchor_count").GetInt32());
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    private static async Task<JsonDocument> InspectBlendFileAsync(string blenderExe, string blendPath)
    {
        const string inspectPy = """
            import bpy, json
            scene = bpy.context.scene
            meshes = [o for o in bpy.data.objects if o.type == 'MESH']
            curves = [o for o in bpy.data.objects if o.type == 'CURVE']
            lights = [o for o in bpy.data.objects if o.type == 'LIGHT']
            empties = [o for o in bpy.data.objects if o.type == 'EMPTY']

            mats = {}
            for m in bpy.data.materials:
                bsdf = m.node_tree.nodes.get('Principled BSDF') if m.node_tree else None
                mats[m.name] = {
                    'alpha': float(bsdf.inputs['Alpha'].default_value) if bsdf and 'Alpha' in bsdf.inputs else 1.0,
                    'metallic': float(bsdf.inputs['Metallic'].default_value) if bsdf and 'Metallic' in bsdf.inputs else 0.0,
                    'roughness': float(bsdf.inputs['Roughness'].default_value) if bsdf and 'Roughness' in bsdf.inputs else 0.5,
                    'emission_strength': float(bsdf.inputs['Emission Strength'].default_value) if bsdf and 'Emission Strength' in bsdf.inputs else 0.0,
                }

            report = {
                'unit_system': scene.unit_settings.system,
                'render_engine': scene.render.engine,
                'collections': [c.name for c in bpy.data.collections],
                'mesh_count': len(meshes),
                'total_polygons': sum(len(o.data.polygons) for o in meshes),
                'all_meshes_have_uv': all(len(o.data.uv_layers) > 0 for o in meshes),
                'curve_count': len(curves),
                'light_count': len(lights),
                'anchor_count': len(empties),
                'anchors': {o.name: [float(o.location.x), float(o.location.y), float(o.location.z)] for o in empties},
                'has_active_camera': scene.camera is not None,
                'has_world_nodes': bool(scene.world and scene.world.node_tree),
                'packed_images': [img.name for img in bpy.data.images if img.packed_file is not None],
                'materials': mats,
            }
            print('INSPECT_JSON:' + json.dumps(report))
            """;

        var psi = new ProcessStartInfo
        {
            FileName = blenderExe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("--background");
        psi.ArgumentList.Add(blendPath);
        psi.ArgumentList.Add("--python-exit-code");
        psi.ArgumentList.Add("1");
        psi.ArgumentList.Add("--python-expr");
        psi.ArgumentList.Add(inspectPy);

        using var proc = Process.Start(psi)!;
        string stdout = await proc.StandardOutput.ReadToEndAsync();
        string stderr = await proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();

        Assert.True(proc.ExitCode == 0, $"Blender inspection failed (code {proc.ExitCode}):\n{stdout}\n{stderr}");

        string? jsonLine = stdout
            .Split('\n')
            .Select(l => l.Trim())
            .FirstOrDefault(l => l.StartsWith("INSPECT_JSON:", StringComparison.Ordinal));

        Assert.False(string.IsNullOrWhiteSpace(jsonLine), $"Inspection JSON marker not found in Blender output:\n{stdout}\n{stderr}");
        return JsonDocument.Parse(jsonLine!["INSPECT_JSON:".Length..]);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tdcad.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repository root containing tdcad.slnx.");
    }
}

using Tdcad.Core.Document;
using Tdcad.Core.FilmStudio;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class LDrawInteropTests
{
    [Fact]
    public void ColorTable_DecodesDirectRgbTranslucentAndDitheredLegacyCodes()
    {
        var table = new LDrawColorTable();

        // 0x029BC29B = 43762331 (opaque 24-bit RGB #9BC29B)
        var opaque = table.Resolve(43762331);
        Assert.Equal(1.0f, opaque.Alpha);
        Assert.InRange(opaque.Color.R, 0.59f, 0.62f);
        Assert.InRange(opaque.Color.G, 0.75f, 0.77f);

        // 0x03C8C9EE = 63490542 (translucent bridge glass #C8C9EE)
        var trans = table.Resolve(63490542);
        Assert.True(trans.Alpha < 0.6f);
        Assert.InRange(trans.Color.B, 0.92f, 0.95f);

        // 0x049A99A9 = 77240745 (classic 12-bit dithered olive-sage #99AA99)
        var dith = table.Resolve(77240745);
        Assert.Equal(1.0f, dith.Alpha);
        Assert.InRange(dith.Color.R, 0.58f, 0.62f);
        Assert.InRange(dith.Color.G, 0.65f, 0.68f);

        var scifiMat = table.ToMaterialDef(dith, modernizeSciFi: true);
        Assert.True(scifiMat.Metallic >= 0.5f);
    }

    [Fact]
    public void Converter_StripsStudsJoinsAdjacentBricksAndConvertsLibraryBatch()
    {
        string tmpRoot = Path.Combine(Path.GetTempPath(), "tdcad_ldraw_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            string pDir = Path.Combine(tmpRoot, "p");
            string partsDir = Path.Combine(tmpRoot, "parts");
            string outDir = Path.Combine(tmpRoot, "out_lib");
            Directory.CreateDirectory(pDir);
            Directory.CreateDirectory(partsDir);

            // Minimal stud primitive
            File.WriteAllText(Path.Combine(pDir, "stud.dat"), """
                0 Stud
                4 16 -6 -4 -6 6 -4 -6 6 -4 6 -6 -4 6
                """);

            // Standard rectangular 1x1 Brick referencing stud.dat
            File.WriteAllText(Path.Combine(partsDir, "testbrick.dat"), """
                0 Brick 1 x 1
                1 16 0 0 0 1 0 0 0 1 0 0 0 1 stud.dat
                4 16 -10 0 -10 10 0 -10 10 0 10 -10 0 10
                4 16 -10 24 10 10 24 10 10 24 -10 -10 24 -10
                4 16 -10 0 -10 -10 24 -10 10 24 -10 10 0 -10
                4 16 10 0 10 10 24 10 -10 24 10 -10 0 10
                4 16 -10 0 10 -10 24 10 -10 24 -10 -10 0 -10
                4 16 10 0 -10 10 24 -10 10 24 10 10 0 10
                """);

            // Model with 2 side-by-side touching bricks (should join into 1 single BOX!)
            string modelPath = Path.Combine(tmpRoot, "two_bricks.ldr");
            File.WriteAllText(modelPath, """
                0 Two Bricks
                1 7 0 0 0 1 0 0 0 1 0 0 0 1 testbrick.dat
                1 7 20 0 0 1 0 0 0 1 0 0 0 1 testbrick.dat
                """);

            var opts = new LDrawImportOptions
            {
                LDrawLibraryRoot = tmpRoot,
                LduToMeters = 0.1,
                StripLegoStuds = true,
                JoinAdjacentBlocks = true,
                WeldInternalFaces = true
            };

            var (src, els, rep) = LDrawConverter.ConvertModelToTdcad(modelPath, opts);
            Assert.True(rep.StudsStripped >= 2);
            Assert.Empty(rep.MissingParts);

            // Two touching 2m x 2.4m x 2m bricks should have merged into ONE 4m x 2.4m x 2m BOX!
            var boxes = els.OfType<Tdcad.Core.Document.BoxElement>().ToList();
            Assert.Single(boxes);
            Assert.InRange(boxes[0].Size.X, 3.95, 4.05);
            Assert.InRange(boxes[0].Size.Y, 2.35, 2.45);
            Assert.InRange(boxes[0].Size.Z, 1.95, 2.05);

            var parsed = TdcadParser.Parse(src);
            Assert.Empty(parsed.Diagnostics);
            Assert.Equal(12, SceneBuilder.Build(parsed).Triangles.Count);

            // Repeatable batch library conversion test
            var batchRep = LDrawConverter.ConvertLibraryPartsAndPrimitives(tmpRoot, outDir);
            Assert.Equal(1, batchRep.PrimitivesConverted);
            Assert.Equal(1, batchRep.PartsConverted);
            Assert.Equal(0, batchRep.FailedCount);
            Assert.True(File.Exists(Path.Combine(outDir, "p", "stud.tdcad")));
            Assert.True(File.Exists(Path.Combine(outDir, "parts", "testbrick.tdcad")));
        }
        finally
        {
            if (Directory.Exists(tmpRoot))
                Directory.Delete(tmpRoot, recursive: true);
        }
    }

    [Fact]
    public void AvengerModernizer_ProducesValidZeroDiagnosticSciFiBattlecruiserWhenModelPresent()
    {
        // Locate workspace root (works regardless of test bin working directory)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? wsRoot = null;
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tdcad.slnx")))
            {
                wsRoot = dir.FullName;
                break;
            }
            dir = dir.Parent;
        }
        if (wsRoot is null) return;

        string avengerPath = Path.Combine(wsRoot, "Models", "Starships", "Avenger Class Battlecruiser", "Avenger.ldr");
        string ldrawRoot = Path.Combine(wsRoot, "ldraw");
        if (!File.Exists(avengerPath) || !Directory.Exists(ldrawRoot)) return;

        var (src, rep) = AvengerModernizer.Modernize(avengerPath, ldrawRoot, scale: 0.10);
        Assert.Equal(3, rep.HellgunTurretsUpgraded);
        Assert.True(rep.BroadsideBatteriesUpgraded >= 16);
        Assert.True(rep.MissileBaysUpgraded >= 6);
        Assert.Equal(6, rep.EngineNacellesUpgraded);

        var parsed = TdcadParser.Parse(src);
        Assert.Empty(parsed.Diagnostics);
        Assert.True(parsed.Layers.ContainsKey("avenger_bridge"));
        Assert.True(parsed.Layers.ContainsKey("avenger_engines"));
        Assert.True(parsed.Layers.ContainsKey("avenger_hellgun"));
        Assert.True(parsed.Layers.ContainsKey("missile_bays_open"));
        Assert.True(parsed.Layers.ContainsKey("missile_bays_closed"));

        // Verify engine & lower hull layers use their external high-res submodel REFs!
        var engineRefs = parsed.Lines
            .Select(l => l.Element)
            .OfType<RefElement>()
            .Where(r => r.Layer.Equals("avenger_engines", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Single(engineRefs);
        Assert.Equal(AvengerEngineBuilder.EngineSubmodelFileName, engineRefs[0].Target);

        var bottomHullRefs = parsed.Lines
            .Select(l => l.Element)
            .OfType<RefElement>()
            .Where(r => r.Layer.Equals("avenger_hull_bottom", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Single(bottomHullRefs);
        Assert.Equal(AvengerHullBottomBuilder.HullBottomSubmodelFileName, bottomHullRefs[0].Target);

        var topHullRefs = parsed.Lines
            .Select(l => l.Element)
            .OfType<RefElement>()
            .Where(r => r.Layer.Equals("avenger_hull_top", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Single(topHullRefs);
        Assert.Equal(AvengerHullTopBuilder.HullTopSubmodelFileName, topHullRefs[0].Target);

        var bridgeRefs = parsed.Lines
            .Select(l => l.Element)
            .OfType<RefElement>()
            .Where(r => r.Layer.Equals("avenger_bridge", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Single(bridgeRefs);
        Assert.Equal(AvengerBridgeBuilder.BridgeSubmodelFileName, bridgeRefs[0].Target);

        // Verify all 3 articulated Hellgun batteries (Base + Turret + Barrels x 3 = 9 REFs)
        var hellgunRefs = parsed.Lines
            .Select(l => l.Element)
            .OfType<RefElement>()
            .Where(r => r.Layer.Equals("avenger_hellgun", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Equal(9, hellgunRefs.Count);
        Assert.Equal(3, hellgunRefs.Count(r => r.Target == AvengerHellgunBuilder.BaseFileName));
        Assert.Equal(3, hellgunRefs.Count(r => r.Target == AvengerHellgunBuilder.TurretFileName));
        Assert.Equal(3, hellgunRefs.Count(r => r.Target == AvengerHellgunBuilder.BarrelsFileName));
        Assert.Equal(0, rep.BaseHullElements);
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesSixValidPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_eng_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateAvengerEngineTextures(tempDir);

            string[] expectedFiles =
            [
                "engine_casing_industrial.png",
                "engine_armor_sage.png",
                "engine_armor_olive.png",
                "engine_radiator_vent.png",
                "engine_hazard_trim.png",
                "engine_plasma_core.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerEngineBuilder_ProducesHighResTexturedSceneWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_eng_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = AvengerEngineBuilder.BuildStandaloneEngine(tempDir);

            Assert.Equal(6, report.NacelleCount);
            Assert.Equal(3, report.ReactorTurbineCount);
            Assert.Equal(6, report.TextureFilesGenerated);
            Assert.True(File.Exists(report.EngineSubmodelPath));

            string source = File.ReadAllText(report.EngineSubmodelPath);
            var doc = TdcadParser.Parse(source, report.EngineSubmodelPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("avenger_industrial_nacelle"));
            Assert.True(doc.Submodels.ContainsKey("avenger_reactor_turbine"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 10_000, $"Expected high-res engine mesh (>10k tris), got {scene.Triangles.Count}");
            Assert.True(scene.Materials.ContainsKey("eng_casing_tex"));
            Assert.True(scene.Materials.ContainsKey("eng_plasma_tex"));
            Assert.Equal("textures/engine_casing_industrial.png", scene.Materials["eng_casing_tex"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerModernized_ResolvesAllFiveExternalSubmodelsAndTextures()
    {
        string? repoRoot = FindWorkspaceRoot();
        if (repoRoot is null) return;
        string avengerModern = Path.Combine(repoRoot, "Models", "Starships", "Avenger Class Battlecruiser", "Avenger_Modernized.tdcad");
        string bridgeSub = Path.Combine(repoRoot, "Models", "Starships", "Avenger Class Battlecruiser", AvengerBridgeBuilder.BridgeSubmodelFileName);
        string hellgunSub = Path.Combine(repoRoot, "Models", "Starships", "Avenger Class Battlecruiser", AvengerHellgunBuilder.BarrelsFileName);
        string engineSub = Path.Combine(repoRoot, "Models", "Starships", "Avenger Class Battlecruiser", AvengerEngineBuilder.EngineSubmodelFileName);
        string bottomSub = Path.Combine(repoRoot, "Models", "Starships", "Avenger Class Battlecruiser", AvengerHullBottomBuilder.HullBottomSubmodelFileName);
        string topSub = Path.Combine(repoRoot, "Models", "Starships", "Avenger Class Battlecruiser", AvengerHullTopBuilder.HullTopSubmodelFileName);
        if (!File.Exists(avengerModern) || !File.Exists(bridgeSub) || !File.Exists(hellgunSub) || !File.Exists(engineSub) || !File.Exists(bottomSub) || !File.Exists(topSub)) return;

        var doc = TdcadParser.Parse(File.ReadAllText(avengerModern), avengerModern);
        Assert.Empty(doc.Diagnostics);

        var scene = SceneBuilder.Build(doc);
        Assert.True(scene.Materials.ContainsKey("br_armor_sage"));
        Assert.True(scene.Materials.ContainsKey("br_viewport_glow"));
        Assert.True(scene.Materials.ContainsKey("br_radar_array"));
        Assert.True(scene.Materials.ContainsKey("hg_armor_sage"));
        Assert.True(scene.Materials.ContainsKey("hg_barrel_coil"));
        Assert.True(scene.Materials.ContainsKey("hg_cap_drum"));
        Assert.True(scene.Materials.ContainsKey("eng_casing_tex"));
        Assert.True(scene.Materials.ContainsKey("hb_armor_sage"));
        Assert.True(scene.Materials.ContainsKey("hb_bay_door"));
        Assert.True(scene.Materials.ContainsKey("ht_armor_sage"));
        Assert.True(scene.Materials.ContainsKey("ht_casemate_lit"));
        Assert.True(scene.Materials.ContainsKey("ht_vls_deck"));
        Assert.Contains(scene.Triangles, t => t.LayerName.Equals("avenger_bridge", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(scene.Triangles, t => t.LayerName.Equals("avenger_hellgun", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(scene.Triangles, t => t.LayerName.Equals("avenger_engines", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(scene.Triangles, t => t.LayerName.Equals("avenger_hull_bottom", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(scene.Triangles, t => t.LayerName.Equals("avenger_hull_top", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(3, scene.Points.Count(p => p.Name == "hellgun_muzzle_left"));
        Assert.Equal(3, scene.Points.Count(p => p.Name == "hellgun_muzzle_right"));
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesThreeValidHellgunPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_hg_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateAvengerHellgunTextures(tempDir);

            string[] expectedFiles =
            [
                "hellgun_turret_armor.png",
                "hellgun_barrel_coil.png",
                "hellgun_capacitor_drum.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated Hellgun texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Hellgun texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerHellgunBuilder_ProducesArticulatedDualRailgunSubmodelsWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_hg_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = AvengerHellgunBuilder.BuildStandaloneHellgun(tempDir);

            Assert.Equal(3, report.TextureFilesGenerated);
            Assert.True(File.Exists(report.BaseSubmodelPath));
            Assert.True(File.Exists(report.TurretSubmodelPath));
            Assert.True(File.Exists(report.BarrelsSubmodelPath));
            Assert.True(File.Exists(report.ShowcaseSubmodelPath));

            foreach (string path in new[] { report.BaseSubmodelPath, report.TurretSubmodelPath, report.BarrelsSubmodelPath, report.ShowcaseSubmodelPath })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(path), path);
                Assert.Empty(doc.Diagnostics);
            }

            var showcaseDoc = TdcadParser.Parse(File.ReadAllText(report.ShowcaseSubmodelPath), report.ShowcaseSubmodelPath);
            var scene = SceneBuilder.Build(showcaseDoc);
            Assert.True(scene.Triangles.Count > 2_000, $"Expected high-res Hellgun mesh (>2k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "hellgun_muzzle_left");
            Assert.Contains(scene.Points, p => p.Name == "hellgun_muzzle_right");
            Assert.True(scene.Materials.ContainsKey("hg_armor_sage"));
            Assert.True(scene.Materials.ContainsKey("hg_barrel_coil"));
            Assert.True(scene.Materials.ContainsKey("hg_cap_drum"));
            Assert.Equal("textures/hellgun_barrel_coil.png", scene.Materials["hg_barrel_coil"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesFourValidBridgePngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_br_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateAvengerBridgeTextures(tempDir);

            string[] expectedFiles =
            [
                "bridge_citadel_armor.png",
                "bridge_viewport_glow.png",
                "bridge_radar_array.png",
                "bridge_deck_olive.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated bridge texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Bridge texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerBridgeBuilder_ProducesHeroFlagshipCitadelWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_br_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = AvengerBridgeBuilder.BuildStandaloneBridge(tempDir);

            Assert.Equal(2, report.ParabolicDishCount);
            Assert.Equal(2, report.CiwsTurretCount);
            Assert.Equal(4, report.TextureFilesGenerated);
            Assert.True(File.Exists(report.BridgeSubmodelPath));

            string source = File.ReadAllText(report.BridgeSubmodelPath);
            var doc = TdcadParser.Parse(source, report.BridgeSubmodelPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("avenger_comms_dish"));
            Assert.True(doc.Submodels.ContainsKey("avenger_bridge_ciws"));
            Assert.True(doc.Submodels.ContainsKey("avenger_satcom_radome"));
            Assert.True(doc.Submodels.ContainsKey("avenger_iff_scanner"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 2_000, $"Expected high-res bridge mesh (>2k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "ciws_muzzle");
            Assert.True(scene.Materials.ContainsKey("br_viewport_glow"));
            Assert.True(scene.Materials.ContainsKey("br_radar_array"));
            Assert.Equal("textures/bridge_viewport_glow.png", scene.Materials["br_viewport_glow"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesFourValidHullTopPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_ht_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateAvengerHullTopTextures(tempDir);

            string[] expectedFiles =
            [
                "hull_top_armor_sage.png",
                "hull_top_deck_olive.png",
                "hull_top_casemate_lit.png",
                "hull_vls_silo_deck.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated upper hull texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Upper hull texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerHullTopBuilder_ProducesMonolithicTexturedArmedSceneWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_ht_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = AvengerHullTopBuilder.BuildStandaloneHullTop(tempDir);

            Assert.Equal(5, report.DorsalVlsBayCount);
            Assert.Equal(2, report.LateralSalvoBayCount);
            Assert.Equal(18, report.PointDefenseCasemateCount);
            Assert.Equal(60, report.LaunchableMissileCount);
            Assert.Equal(4, report.TextureFilesGenerated);
            Assert.True(File.Exists(report.HullTopSubmodelPath));
            Assert.True(File.Exists(report.MissileSubmodelPath));

            string source = File.ReadAllText(report.HullTopSubmodelPath);
            var doc = TdcadParser.Parse(source, report.HullTopSubmodelPath);
            Assert.Empty(doc.Diagnostics);

            // Verify articulated 2-axis PD gimbal submodels, hinged bay doors & 60 launchable missile REFs!
            Assert.True(doc.Submodels.ContainsKey("avenger_dorsal_vls_housing"));
            Assert.True(doc.Submodels.ContainsKey("avenger_vls_door_port"));
            Assert.True(doc.Submodels.ContainsKey("avenger_vls_door_starboard"));
            Assert.True(doc.Submodels.ContainsKey("avenger_lateral_salvo_housing"));
            Assert.True(doc.Submodels.ContainsKey("avenger_salvo_door_upper"));
            Assert.True(doc.Submodels.ContainsKey("avenger_salvo_door_lower"));
            Assert.True(doc.Submodels.ContainsKey("avenger_pd_base"));
            Assert.True(doc.Submodels.ContainsKey("avenger_pd_turret_head"));
            Assert.True(doc.Submodels.ContainsKey("avenger_pd_barrels"));

            var missileRefs = doc.Lines.Select(l => l.Element).OfType<RefElement>()
                .Where(r => r.Target.Equals(AvengerMissileBuilder.MissileSubmodelFileName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            Assert.Equal(60, missileRefs.Count);

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 20_000, $"Expected high-res armed upper hull mesh (>20k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "pd_muzzle_upper");
            Assert.Contains(scene.Points, p => p.Name == "pd_muzzle_lower");
            Assert.Contains(scene.Points, p => p.Name == "exhaust_origin");
            Assert.Contains(scene.Points, p => p.Name == "warhead_tip");
            Assert.True(scene.Materials.ContainsKey("ht_armor_sage"));
            Assert.True(scene.Materials.ContainsKey("ht_casemate_lit"));
            Assert.Equal("textures/hull_top_casemate_lit.png", scene.Materials["ht_casemate_lit"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerMissileBuilder_AndArticulatedPoses_ParseCleanly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_msl_" + Guid.NewGuid().ToString("N"));
        try
        {
            var mRep = AvengerMissileBuilder.BuildStandaloneMissile(tempDir);
            Assert.True(File.Exists(mRep.MissileSubmodelPath));
            var mDoc = TdcadParser.Parse(File.ReadAllText(mRep.MissileSubmodelPath), mRep.MissileSubmodelPath);
            Assert.Empty(mDoc.Diagnostics);
            var mScene = SceneBuilder.Build(mDoc);
            Assert.Contains(mScene.Points, p => p.Name == "exhaust_origin");
            Assert.Contains(mScene.Points, p => p.Name == "warhead_tip");
            Assert.True(mScene.Triangles.Count > 200);

            // Verify closed doors & actively aimed/launching pose both parse & build cleanly
            var closedRig = new AvengerHullTopRigOptions(DorsalDoorOpenDeg: 0, LateralDoorOpenDeg: 0);
            var (closedSrc, _) = AvengerHullTopBuilder.GenerateHullTopTdcadSource(closedRig);
            Assert.Empty(TdcadParser.Parse(closedSrc).Diagnostics);

            var actionRig = new AvengerHullTopRigOptions(DorsalDoorOpenDeg: 108, LateralDoorOpenDeg: 110, PortPdYawDeg: 52, StarboardPdYawDeg: -52, PdPitchDeg: -34, DemoLaunchOffsetMeters: 3.8);
            var (actionSrc, _) = AvengerHullTopBuilder.GenerateHullTopTdcadSource(actionRig);
            Assert.Empty(TdcadParser.Parse(actionSrc).Diagnostics);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesFiveValidHullBottomPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_hb_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateAvengerHullBottomTextures(tempDir);

            string[] expectedFiles =
            [
                "hull_armor_sage_plates.png",
                "hull_armor_olive_heavy.png",
                "hull_keel_gunmetal.png",
                "hull_ventral_bay_door.png",
                "hull_sensor_emitter.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated hull texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Hull texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerHullBottomBuilder_ProducesMonolithicTexturedSceneWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_hb_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = AvengerHullBottomBuilder.BuildStandaloneHullBottom(tempDir);

            Assert.Equal(4, report.VentralEmitterCount);
            Assert.Equal(5, report.TextureFilesGenerated);
            Assert.True(File.Exists(report.HullBottomSubmodelPath));

            string source = File.ReadAllText(report.HullBottomSubmodelPath);
            var doc = TdcadParser.Parse(source, report.HullBottomSubmodelPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("avenger_ventral_emitter"));
            Assert.True(doc.Submodels.ContainsKey("avenger_ventral_rcs"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 2_500, $"Expected high-res lower hull mesh (>2.5k tris), got {scene.Triangles.Count}");
            Assert.True(scene.Materials.ContainsKey("hb_armor_sage"));
            Assert.True(scene.Materials.ContainsKey("hb_bay_door"));
            Assert.Equal("textures/hull_armor_sage_plates.png", scene.Materials["hb_armor_sage"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void LDrawConverter_PreservesExternalSubmodelRefsForKirovClassDestroyer()
    {
        string? repoRoot = FindWorkspaceRoot();
        if (repoRoot is null) return;
        string kirovDir = Path.Combine(repoRoot, "Models", "Starships", "Kirov Class Destroyer");
        string kirovRoot = Path.Combine(kirovDir, "Kirov.tdcad");
        if (!File.Exists(kirovRoot)) return;

        var doc = TdcadParser.Parse(File.ReadAllText(kirovRoot), kirovRoot);
        Assert.Empty(doc.Diagnostics);

        // Root Kirov.tdcad preserves its two top-level sub-model REFs instead of inlining geometry
        var rootRefs = doc.Lines.Select(l => l.Element).OfType<RefElement>().ToList();
        Assert.Equal(2, rootRefs.Count);
        Assert.Contains(rootRefs, r => r.Target == "Kirov_rear_Modernized.tdcad");
        Assert.Contains(rootRefs, r => r.Target == "Kirov_forehull.tdcad");

        // Nested Kirov_rear_Modernized.tdcad preserves all 7 angled/flipped modernized sub-model REFs
        string rearPath = Path.Combine(kirovDir, "Kirov_rear_Modernized.tdcad");
        var rearDoc = TdcadParser.Parse(File.ReadAllText(rearPath), rearPath);
        Assert.Empty(rearDoc.Diagnostics);
        Assert.Equal(7, rearDoc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => !r.Target.StartsWith('#')));

        // Full recursive SceneBuilder resolution produces the exact 100%-modernized Kirov bounds!
        var scene = SceneBuilder.Build(doc);
        Assert.True(scene.TotalBounds.IsValid);
        Assert.InRange(scene.TotalBounds.Size.X, 34.0, 41.0);
        Assert.InRange(scene.TotalBounds.Size.Y, 23.0, 28.0);
        Assert.InRange(scene.TotalBounds.Size.Z, 95.0, 102.0);
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesTwelveValidKirovPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_kr_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateKirovTextures(tempDir);
            string[] expected =
            [
                "kirov_armor_bronze.png",
                "kirov_cobalt_trim.png",
                "kirov_deck_gunmetal.png",
                "kirov_sensor_viewport.png",
                "kirov_radiator_fins.png",
                "kirov_spine_machinery.png",
                "kirov_citadel_armor.png",
                "kirov_turret_plating.png",
                "kirov_broadside_armor.png",
                "kirov_broadside_casemate.png",
                "kirov_reactor_bulkhead.png",
                "kirov_engine_plasma.png"
            ];
            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expected)
            {
                string p = Path.Combine(tempDir, name);
                Assert.True(File.Exists(p), $"Expected Kirov texture {name}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 2048);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void KirovRearBuilder_ProducesCompleteAftCoreAndSuperstructureWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_kr_rear_" + Guid.NewGuid().ToString("N"));
        try
        {
            // Build all aft deck dependencies into tempDir so Kirov_rear_Modernized resolves all 7 REFs!
            KirovTopBottomDeckBuilder.BuildStandaloneDeck(tempDir);
            KirovSideDeckBuilder.BuildStandaloneSideDecks(tempDir);
            var rep = KirovRearBuilder.BuildStandaloneRear(tempDir);

            Assert.Equal(3, rep.ArticulatedTurretCount);
            Assert.Equal(4, rep.MainEngineNozzleCount);
            Assert.Equal(12, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.RearSkeletonSubmodelPath));
            Assert.True(File.Exists(rep.RearSubmodelPath));

            var skelDoc = TdcadParser.Parse(File.ReadAllText(rep.RearSkeletonSubmodelPath), rep.RearSkeletonSubmodelPath);
            var rearDoc = TdcadParser.Parse(File.ReadAllText(rep.RearSubmodelPath), rep.RearSubmodelPath);
            Assert.Empty(skelDoc.Diagnostics);
            Assert.Empty(rearDoc.Diagnostics);

            Assert.True(skelDoc.Submodels.ContainsKey("kirov_stern_pd_head"));
            Assert.True(skelDoc.Submodels.ContainsKey("kirov_stern_pd_barrels"));
            Assert.True(rearDoc.Submodels.ContainsKey("kirov_rear_neck_pd_head"));
            Assert.True(rearDoc.Submodels.ContainsKey("kirov_rear_neck_pd_barrels"));
            Assert.True(rearDoc.Submodels.ContainsKey("kirov_rear_radar_array"));

            var skelScene = SceneBuilder.Build(skelDoc);
            Assert.True(skelScene.Triangles.Count > 3_000, $"Expected high-res rearskeleton mesh (>3k tris), got {skelScene.Triangles.Count}");
            Assert.Contains(skelScene.Points, p => p.Name == "kirov_engine_main_upper");
            Assert.Contains(skelScene.Points, p => p.Name == "kirov_engine_main_lower");
            Assert.Contains(skelScene.Points, p => p.Name == "kirov_engine_aux_port");
            Assert.Contains(skelScene.Points, p => p.Name == "kirov_engine_aux_stbd");
            Assert.Contains(skelScene.Points, p => p.Name == "kirov_flank_lance_port");
            Assert.Contains(skelScene.Points, p => p.Name == "kirov_stern_pd_muzzle_left");
            Assert.Equal("textures/kirov_reactor_bulkhead.png", skelScene.Materials["kr_reactor_bulkhead"].TexturePath);
            Assert.Equal("textures/kirov_engine_plasma.png", skelScene.Materials["kr_engine_plasma"].TexturePath);

            var rearScene = SceneBuilder.Build(rearDoc);
            Assert.True(rearScene.Triangles.Count > 15_000, $"Expected full modernized Kirov aft hull mesh (>15k tris), got {rearScene.Triangles.Count}");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void KirovSideDeckBuilder_ProducesMirroredArticulatedSideDecksWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_kr_sides_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = KirovSideDeckBuilder.BuildStandaloneSideDecks(tempDir);
            Assert.Equal(2, rep.ArticulatedTurretCountPerDeck);
            Assert.Equal(2, rep.TorpedoDrumCountPerDeck);
            Assert.Equal(10, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.SideDeckLeftPath));
            Assert.True(File.Exists(rep.SideDeckRightPath));

            var docL = TdcadParser.Parse(File.ReadAllText(rep.SideDeckLeftPath), rep.SideDeckLeftPath);
            var docR = TdcadParser.Parse(File.ReadAllText(rep.SideDeckRightPath), rep.SideDeckRightPath);
            Assert.Empty(docL.Diagnostics);
            Assert.Empty(docR.Diagnostics);

            foreach (var doc in new[] { docL, docR })
            {
                Assert.True(doc.Submodels.ContainsKey("kirov_side_turret_head"));
                Assert.True(doc.Submodels.ContainsKey("kirov_side_turret_barrels"));
                Assert.True(doc.Submodels.ContainsKey("kirov_side_torp_drum"));
                Assert.True(doc.Submodels.ContainsKey("kirov_side_silo_door_l"));
                Assert.True(doc.Submodels.ContainsKey("kirov_side_silo_door_r"));
            }

            var scL = SceneBuilder.Build(docL);
            var scR = SceneBuilder.Build(docR);
            Assert.True(scL.Triangles.Count > 2_000, $"Expected high-res side-deckl mesh (>2k tris), got {scL.Triangles.Count}");
            Assert.True(scR.Triangles.Count > 2_000, $"Expected high-res side-deckr mesh (>2k tris), got {scR.Triangles.Count}");
            Assert.Contains(scL.Points, p => p.Name == "kirov_side_muzzle_left");
            Assert.Contains(scL.Points, p => p.Name == "kirov_side_torp_1");
            Assert.Equal("textures/kirov_broadside_armor.png", scL.Materials["kr_broadside_armor"].TexturePath);
            Assert.Equal("textures/kirov_broadside_casemate.png", scR.Materials["kr_broadside_casemate"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void KirovTopBottomDeckBuilder_ProducesArticulatedCitadelDeckWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_kr_topbot_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = KirovTopBottomDeckBuilder.BuildStandaloneDeck(tempDir);
            Assert.Equal(3, rep.ArticulatedTurretCount);
            Assert.Equal(4, rep.VlsPodCount);
            Assert.Equal(8, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.DeckSubmodelPath));

            var doc = TdcadParser.Parse(File.ReadAllText(rep.DeckSubmodelPath), rep.DeckSubmodelPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("kirov_citadel_turret_head"));
            Assert.True(doc.Submodels.ContainsKey("kirov_citadel_turret_barrels"));
            Assert.True(doc.Submodels.ContainsKey("kirov_citadel_ciws_head"));
            Assert.True(doc.Submodels.ContainsKey("kirov_citadel_ciws_barrels"));
            Assert.True(doc.Submodels.ContainsKey("kirov_citadel_vls_housing"));
            Assert.True(doc.Submodels.ContainsKey("kirov_citadel_vls_lid"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 3_000, $"Expected high-res Kirov citadel deck mesh (>3k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "kirov_citadel_muzzle_left");
            Assert.Contains(scene.Points, p => p.Name == "kirov_citadel_muzzle_right");
            Assert.Contains(scene.Points, p => p.Name == "kirov_citadel_ciws_muzzle_left");
            Assert.Contains(scene.Points, p => p.Name == "kirov_citadel_vls_1");
            Assert.Equal("textures/kirov_citadel_armor.png", scene.Materials["kr_citadel_armor"].TexturePath);
            Assert.Equal("textures/kirov_turret_plating.png", scene.Materials["kr_turret_plating"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void KirovSpineBuilder_ProducesArticulatedDualHalfSpineWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_kr_spine_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = KirovSpineBuilder.BuildStandaloneSpines(tempDir);
            Assert.Equal(4, rep.ArticulatedTurretCount);
            Assert.Equal(4, rep.TorpedoCasemateCount);
            Assert.Equal(6, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.Spine1SubmodelPath));
            Assert.True(File.Exists(rep.Spine2SubmodelPath));

            var doc1 = TdcadParser.Parse(File.ReadAllText(rep.Spine1SubmodelPath), rep.Spine1SubmodelPath);
            var doc2 = TdcadParser.Parse(File.ReadAllText(rep.Spine2SubmodelPath), rep.Spine2SubmodelPath);
            Assert.Empty(doc1.Diagnostics);
            Assert.Empty(doc2.Diagnostics);

            Assert.True(doc1.Submodels.ContainsKey("kirov_spine_flank_pd_head"));
            Assert.True(doc1.Submodels.ContainsKey("kirov_spine_flank_pd_barrels"));
            Assert.True(doc2.Submodels.ContainsKey("kirov_spine_dorsal_head"));
            Assert.True(doc2.Submodels.ContainsKey("kirov_spine_dorsal_barrels"));
            Assert.True(doc2.Submodels.ContainsKey("kirov_spine_ventral_head"));
            Assert.True(doc2.Submodels.ContainsKey("kirov_spine_ventral_barrels"));
            Assert.True(doc2.Submodels.ContainsKey("kirov_spine_flank_pd_head"));
            Assert.True(doc2.Submodels.ContainsKey("kirov_spine_flank_pd_barrels"));

            var sc1 = SceneBuilder.Build(doc1);
            var sc2 = SceneBuilder.Build(doc2);
            Assert.True(sc1.Triangles.Count > 1_000, $"Expected high-res spine1 mesh (>1k tris), got {sc1.Triangles.Count}");
            Assert.True(sc2.Triangles.Count > 2_000, $"Expected high-res spine2 mesh (>2k tris), got {sc2.Triangles.Count}");
            Assert.Contains(sc1.Points, p => p.Name == "kirov_spine_torp_port_fwd");
            Assert.Contains(sc1.Points, p => p.Name == "kirov_spine_flank_muzzle_upper");
            Assert.Contains(sc2.Points, p => p.Name == "kirov_spine_dorsal_muzzle_left");
            Assert.Contains(sc2.Points, p => p.Name == "kirov_spine_ventral_muzzle_right");
            Assert.Contains(sc2.Points, p => p.Name == "kirov_spine_torp_stbd_aft");
            Assert.Equal("textures/kirov_radiator_fins.png", sc2.Materials["kr_radiator_fins"].TexturePath);
            Assert.Equal("textures/kirov_spine_machinery.png", sc2.Materials["kr_spine_machinery"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void KirovHeadBuilder_ProducesArticulatedHammerheadBowWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_kr_head_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = KirovHeadBuilder.BuildStandaloneHead(tempDir);
            Assert.Equal(4, rep.ArticulatedTurretCount);
            Assert.Equal(2, rep.VlsPodCount);
            Assert.Equal(4, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.HeadSubmodelPath));

            var doc = TdcadParser.Parse(File.ReadAllText(rep.HeadSubmodelPath), rep.HeadSubmodelPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("kirov_cheek_turret_head"));
            Assert.True(doc.Submodels.ContainsKey("kirov_cheek_barrels"));
            Assert.True(doc.Submodels.ContainsKey("kirov_pd_turret_head"));
            Assert.True(doc.Submodels.ContainsKey("kirov_pd_barrels"));
            Assert.True(doc.Submodels.ContainsKey("kirov_vls_pod_housing"));
            Assert.True(doc.Submodels.ContainsKey("kirov_vls_lid"));
            Assert.True(doc.Submodels.ContainsKey("kirov_radar_yoke"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 2_000, $"Expected high-res Kirov head mesh (>2k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "kirov_cheek_muzzle_upper");
            Assert.Contains(scene.Points, p => p.Name == "kirov_pd_muzzle_left");
            Assert.Contains(scene.Points, p => p.Name == "kirov_chin_cannon_muzzle");
            Assert.Contains(scene.Points, p => p.Name == "kirov_sensor_lance_tip");
            Assert.True(scene.Materials.ContainsKey("kr_armor_bronze"));
            Assert.True(scene.Materials.ContainsKey("kr_cobalt_trim"));
            Assert.True(scene.Materials.ContainsKey("kr_sensor_lit"));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesFourValidPiranhaHoundPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_ph_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GeneratePiranhaHoundTextures(tempDir);

            string[] expectedFiles =
            [
                "hound_body_plating.png",
                "hound_fin_titanium.png",
                "hound_radome_ceramic.png",
                "hound_nozzle_glow.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated Hound texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 1024, $"Hound texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void PiranhaHoundBuilder_ProducesHighResAerospaceMissileWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_ph_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = PiranhaHoundBuilder.BuildStandaloneHound(tempDir);
            Assert.Equal(4, rep.TextureFilesGenerated);
            Assert.True(rep.TotalElements > 500, $"Expected high-res Hound missile (>500 elements), got {rep.TotalElements}");
            Assert.True(File.Exists(rep.MissileSubmodelPath));

            var doc = TdcadParser.Parse(File.ReadAllText(rep.MissileSubmodelPath), rep.MissileSubmodelPath);
            Assert.Empty(doc.Diagnostics);

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 1_500, $"Expected high-res Hound mesh (>1.5k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "hound_seeker_tip");
            Assert.Contains(scene.Points, p => p.Name == "hound_exhaust");
            Assert.True(scene.Materials.ContainsKey("hd_body_obsidian"));
            Assert.True(scene.Materials.ContainsKey("hd_fin_titanium"));
            Assert.True(scene.Materials.ContainsKey("hd_radome_white"));
            Assert.True(scene.Materials.ContainsKey("hd_nozzle_glow"));
            Assert.Equal("textures/hound_body_plating.png", scene.Materials["hd_body_obsidian"].TexturePath);
            Assert.Equal("textures/hound_nozzle_glow.png", scene.Materials["hd_nozzle_glow"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesFourValidPiranhaWingPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_pw_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GeneratePiranhaWingTextures(tempDir);

            string[] expectedFiles =
            [
                "piranha_wing_skin_sage.png",
                "piranha_wing_belly_olive.png",
                "piranha_gear_bay_interior.png",
                "piranha_tire_tread.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated Piranha wing texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Wing texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void PiranhaWingBuilder_ProducesForwardSweptWingsAndExtendedRetractedGearSubmodels()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_pw_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = PiranhaWingBuilder.BuildStandaloneWingsAndGear(tempDir);
            Assert.Equal(4, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.LeftWingRetractedPath));
            Assert.True(File.Exists(rep.RightWingRetractedPath));
            Assert.True(File.Exists(rep.LeftWingExtendedPath));
            Assert.True(File.Exists(rep.RightWingExtendedPath));
            Assert.True(File.Exists(rep.GearExtendedSubmodelPath));
            Assert.True(File.Exists(rep.GearRetractedSubmodelPath));

            // Verify all 6 generated files parse with zero diagnostics & resolve external wing-gear REFs cleanly
            foreach (string file in new[]
            {
                rep.LeftWingRetractedPath, rep.RightWingRetractedPath,
                rep.LeftWingExtendedPath, rep.RightWingExtendedPath,
                rep.GearExtendedSubmodelPath, rep.GearRetractedSubmodelPath
            })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(file), file);
                Assert.Empty(doc.Diagnostics);
                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 100, $"Expected triangulated mesh in {Path.GetFileName(file)}");
            }

            // Verify extended left wing references Piranha_WingGear_Extended.tdcad & contains articulated bay doors + hardpoints
            var extDoc = TdcadParser.Parse(File.ReadAllText(rep.LeftWingExtendedPath), rep.LeftWingExtendedPath);
            Assert.True(extDoc.Submodels.ContainsKey("wing_gear_door_fwd"));
            Assert.True(extDoc.Submodels.ContainsKey("wing_gear_door_aft"));
            Assert.Contains(extDoc.Lines.Select(l => l.Element).OfType<RefElement>(),
                r => r.Target.Equals(PiranhaWingBuilder.GearExtendedFileName, StringComparison.OrdinalIgnoreCase));

            var extScene = SceneBuilder.Build(extDoc);
            Assert.Contains(extScene.Points, p => p.Name == "mount_hound_inboard");
            Assert.Contains(extScene.Points, p => p.Name == "mount_hound_wingtip");
            Assert.Contains(extScene.Points, p => p.Name == "gear_contact_patch");
            Assert.True(extScene.Materials.ContainsKey("pw_skin_sage"));
            Assert.Equal("textures/piranha_wing_skin_sage.png", extScene.Materials["pw_skin_sage"].TexturePath);

            // Verify retracted wing references Piranha_WingGear_Retracted.tdcad
            var retDoc = TdcadParser.Parse(File.ReadAllText(rep.LeftWingRetractedPath), rep.LeftWingRetractedPath);
            Assert.Contains(retDoc.Lines.Select(l => l.Element).OfType<RefElement>(),
                r => r.Target.Equals(PiranhaWingBuilder.GearRetractedFileName, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesFiveValidPiranhaBodyPngTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_pb_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GeneratePiranhaBodyTextures(tempDir);

            string[] expectedFiles =
            [
                "piranha_body_armor_sage.png",
                "piranha_body_belly_olive.png",
                "piranha_tailfin_sage.png",
                "piranha_cockpit_avionics.png",
                "piranha_afterburner_glow.png"
            ];

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string name in expectedFiles)
            {
                string path = Path.Combine(tempDir, name);
                Assert.True(File.Exists(path), $"Expected generated Piranha body texture {name}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 2048, $"Body texture {name} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void PiranhaBodyBuilder_ProducesAerodynamicFuselageCanopyAndNoseGearWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_pb_build_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = PiranhaBodyBuilder.BuildStandaloneBodyAndNoseGear(tempDir);
            Assert.Equal(5, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.BodyFlightPath));
            Assert.True(File.Exists(rep.BodyParkedPath));
            Assert.True(File.Exists(rep.NoseGearExtendedPath));
            Assert.True(File.Exists(rep.NoseGearRetractedPath));

            foreach (string file in new[]
            {
                rep.BodyFlightPath, rep.BodyParkedPath,
                rep.NoseGearExtendedPath, rep.NoseGearRetractedPath
            })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(file), file);
                Assert.Empty(doc.Diagnostics);
                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 150, $"Expected triangulated mesh in {Path.GetFileName(file)}");
            }

            // Verify flight fuselage has articulated canopy, nose bay doors, GAU-20 muzzles, afterburner socket & retracted gear REF
            var flightDoc = TdcadParser.Parse(File.ReadAllText(rep.BodyFlightPath), rep.BodyFlightPath);
            Assert.True(flightDoc.Submodels.ContainsKey("piranha_canopy"));
            Assert.True(flightDoc.Submodels.ContainsKey("nose_gear_door_L"));
            Assert.True(flightDoc.Submodels.ContainsKey("nose_gear_door_R"));
            Assert.Contains(flightDoc.Lines.Select(l => l.Element).OfType<RefElement>(),
                r => r.Target.Equals(PiranhaBodyBuilder.NoseGearRetractedFileName, StringComparison.OrdinalIgnoreCase));

            var flightScene = SceneBuilder.Build(flightDoc);
            Assert.True(flightScene.Triangles.Count > 2_000, $"Expected high-res fuselage mesh (>2k tris), got {flightScene.Triangles.Count}");
            Assert.Contains(flightScene.Points, p => p.Name == "piranha_cannon_L");
            Assert.Contains(flightScene.Points, p => p.Name == "piranha_cannon_R");
            Assert.Contains(flightScene.Points, p => p.Name == "piranha_exhaust");
            Assert.Equal("textures/piranha_body_armor_sage.png", flightScene.Materials["pb_armor_sage"].TexturePath);
            Assert.Equal("textures/piranha_cockpit_avionics.png", flightScene.Materials["pb_avionics_lit"].TexturePath);

            // Verify parked fuselage references extended nose gear & exposes ground contact patch
            var parkedDoc = TdcadParser.Parse(File.ReadAllText(rep.BodyParkedPath), rep.BodyParkedPath);
            Assert.Contains(parkedDoc.Lines.Select(l => l.Element).OfType<RefElement>(),
                r => r.Target.Equals(PiranhaBodyBuilder.NoseGearExtendedFileName, StringComparison.OrdinalIgnoreCase));
            var parkedScene = SceneBuilder.Build(parkedDoc);
            Assert.Contains(parkedScene.Points, p => p.Name == "nose_gear_contact");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ValkyrieTailBuilder_ProducesTwoSleekGullWingTailsReplacingFourLegoSegments()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_valkyrie_tails_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = ValkyrieTailBuilder.BuildStandaloneTails(tempDir);
            Assert.Equal(2, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.LeftTailPath));
            Assert.True(File.Exists(rep.RightTailPath));

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[] { "valkyrie_tail_upper_sage.png", "valkyrie_tail_lower_olive.png" })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Valkyrie tail texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            foreach (string tailPath in new[] { rep.LeftTailPath, rep.RightTailPath })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(tailPath), tailPath);
                Assert.Empty(doc.Diagnostics);
                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 250, $"Expected streamlined gull-wing mesh (>250 tris), got {scene.Triangles.Count}");
                Assert.True(scene.TotalBounds.Size.X > 2.1, $"Expected wide gull-wing span (>2.1 m), got {scene.TotalBounds.Size.X:F3}");
                Assert.True(scene.TotalBounds.Size.Y > 0.9, $"Expected gull dihedral rise (>0.9 m), got {scene.TotalBounds.Size.Y:F3}");
                Assert.Equal("textures/valkyrie_tail_upper_sage.png", scene.Materials["vt_upper_sage"].TexturePath);
                Assert.Equal("textures/valkyrie_tail_lower_olive.png", scene.Materials["vt_lower_olive"].TexturePath);
            }

            // Verify both repository Valkyrie root models replaced the 4 legacy LEGO tail REFs with the 2 modernized gull-wing tails.
            string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            string valkDir = Path.Combine(repoRoot, "models", "Aerospace", "Fighters", "F-9 Carrier Fighter - Valkyrie");
            foreach (string rootName in new[] { "Valkyrie.tdcad", "Valkyrie with Landing Gear down.tdcad" })
            {
                string rootPath = Path.Combine(valkDir, rootName);
                var rootDoc = TdcadParser.Parse(File.ReadAllText(rootPath), rootPath);
                Assert.Empty(rootDoc.Diagnostics);
                var refTargets = rootDoc.Lines.Select(l => l.Element).OfType<RefElement>().Select(r => r.Target).ToList();
                Assert.Contains(ValkyrieTailBuilder.LeftTailFileName, refTargets);
                Assert.Contains(ValkyrieTailBuilder.RightTailFileName, refTargets);
                Assert.DoesNotContain("Valkyrie_Tail_Bottom_Left.tdcad", refTargets);
                Assert.DoesNotContain("Valkyrie_Tail_Bottom_Right.tdcad", refTargets);
                Assert.DoesNotContain("Valkyrie_Tail_Top_Left.tdcad", refTargets);
                Assert.DoesNotContain("Valkyrie_Tail_Top_Right.tdcad", refTargets);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ValkyrieBodyBuilder_ProducesAerodynamicGullWingBodySlidingCanopyAndGen5Nozzles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_valkyrie_body_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = ValkyrieBodyBuilder.BuildStandaloneBody(tempDir);
            Assert.Equal(8, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.BodyFlightPath));
            Assert.True(File.Exists(rep.BodyParkedPath));

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "valkyrie_body_armor_sage.png",
                "valkyrie_body_belly_olive.png",
                "valkyrie_wing_upper_sage.png",
                "valkyrie_wing_lower_olive.png",
                "valkyrie_cockpit_avionics.png",
                "valkyrie_gear_bay_interior.png",
                "valkyrie_nozzle_metal.png",
                "valkyrie_nozzle_core_glow.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Valkyrie body texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            foreach (string bodyPath in new[] { rep.BodyFlightPath, rep.BodyParkedPath })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(bodyPath), bodyPath);
                Assert.Empty(doc.Diagnostics);
                Assert.True(doc.Submodels.ContainsKey("valkyrie_canopy"));
                Assert.True(doc.Submodels.ContainsKey("valkyrie_nose_door_L"));
                Assert.True(doc.Submodels.ContainsKey("valkyrie_nose_door_R"));
                Assert.True(doc.Submodels.ContainsKey("valkyrie_main_door_L"));
                Assert.True(doc.Submodels.ContainsKey("valkyrie_main_door_R"));

                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 1500, $"Expected streamlined body+wings mesh (>1500 tris), got {scene.Triangles.Count}");
                Assert.True(scene.TotalBounds.Size.X > 11.4, $"Expected integrated gull-wing span (>11.4 m), got {scene.TotalBounds.Size.X:F3}");
                Assert.Contains(scene.Points, p => p.Name == "valkyrie_exhaust_L");
                Assert.Contains(scene.Points, p => p.Name == "valkyrie_exhaust_R");
                Assert.Contains(scene.Points, p => p.Name == "valkyrie_canopy_closed");
                Assert.Contains(scene.Points, p => p.Name == "valkyrie_canopy_open");
            }

            var flightDoc = TdcadParser.Parse(File.ReadAllText(rep.BodyFlightPath), rep.BodyFlightPath);
            var parkedDoc = TdcadParser.Parse(File.ReadAllText(rep.BodyParkedPath), rep.BodyParkedPath);
            var flightCanopyRef = flightDoc.Lines.Select(l => l.Element).OfType<RefElement>().Single(r => r.Target == "#valkyrie_canopy");
            var parkedCanopyRef = parkedDoc.Lines.Select(l => l.Element).OfType<RefElement>().Single(r => r.Target == "#valkyrie_canopy");
            Assert.True(parkedCanopyRef.Position.Z > flightCanopyRef.Position.Z + 0.8);

            // Verify repository root models reference modernized body variants + IS nose lasers instead of legacy Body/Wing_Tip
            string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            string valkDir = Path.Combine(repoRoot, "models", "Aerospace", "Fighters", "F-9 Carrier Fighter - Valkyrie");

            var rootFlight = TdcadParser.Parse(File.ReadAllText(Path.Combine(valkDir, "Valkyrie.tdcad")), Path.Combine(valkDir, "Valkyrie.tdcad"));
            Assert.Empty(rootFlight.Diagnostics);
            var flightRefs = rootFlight.Lines.Select(l => l.Element).OfType<RefElement>().Select(r => r.Target).ToList();
            Assert.Contains(ValkyrieBodyBuilder.BodyFlightFileName, flightRefs);
            Assert.Equal(2, flightRefs.Count(t => t == "../../../Weapons/IS_WingMediumLaser.tdcad"));
            Assert.Equal(4, flightRefs.Count(t => t == "../F-16 Piranha Superiority Fighter/Piranha_Hound_Modernized.tdcad"));
            Assert.Equal(2, flightRefs.Count(t => t == ValkyrieApocalypseBuilder.ApocalypseFileName));
            Assert.Single(flightRefs, t => t == "../../../Characters/HRE Fighter Pilot/HREFighterPilot_Seated.tdcad");
            Assert.DoesNotContain("Valkyrie_Body.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_Wing_Tip_Left.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_Wing_Tip_Right.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_Hound.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_Apocalypse.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_Pilot.tdcad", flightRefs);

            var rootParked = TdcadParser.Parse(File.ReadAllText(Path.Combine(valkDir, "Valkyrie with Landing Gear down.tdcad")), Path.Combine(valkDir, "Valkyrie with Landing Gear down.tdcad"));
            Assert.Empty(rootParked.Diagnostics);
            var parkedRefs = rootParked.Lines.Select(l => l.Element).OfType<RefElement>().Select(r => r.Target).ToList();
            Assert.Contains(ValkyrieBodyBuilder.BodyParkedFileName, parkedRefs);
            Assert.Equal(2, parkedRefs.Count(t => t == "../../../Weapons/IS_WingMediumLaser.tdcad"));
            Assert.Single(parkedRefs, t => t == "../../../Characters/HRE Fighter Pilot/HREFighterPilot_Seated.tdcad");
            Assert.DoesNotContain("Valkyrie_Body.tdcad", parkedRefs);
            Assert.DoesNotContain("Valkyrie_Wing_Tip_Left.tdcad", parkedRefs);
            Assert.DoesNotContain("Valkyrie_Wing_Tip_Right.tdcad", parkedRefs);
            Assert.DoesNotContain("Valkyrie_Pilot.tdcad", parkedRefs);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ValkyrieApocalypseBuilder_ProducesHeroNuclearSpaceTorpedoWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_valkyrie_apocalypse_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = ValkyrieApocalypseBuilder.BuildStandaloneApocalypse(tempDir);
            Assert.Equal(4, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.TorpedoPath));

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "apocalypse_body_plating.png",
                "apocalypse_warhead_nose.png",
                "apocalypse_fin_titanium.png",
                "apocalypse_nozzle_glow.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Apocalypse texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.TorpedoPath), rep.TorpedoPath);
            Assert.Empty(doc.Diagnostics);
            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 400, $"Expected high-detail space torpedo mesh (>400 tris), got {scene.Triangles.Count}");
            Assert.InRange(scene.TotalBounds.Size.Z, 3.80, 3.98);
            Assert.Contains(scene.Points, p => p.Name == "apocalypse_exhaust");
            Assert.Contains(scene.Points, p => p.Name == "apocalypse_nose");
            Assert.Contains(scene.Points, p => p.Name == "apocalypse_pylon_mount");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ValkyrieIntakeAndLandingGearBuilders_ProduceF16TurbineIntakeAndLevelCarrierGearWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_valkyrie_intake_gear_" + Guid.NewGuid().ToString("N"));
        try
        {
            var intakeRep = ValkyrieIntakeBuilder.BuildStandaloneIntake(tempDir);
            var gearRep = ValkyrieLandingGearBuilder.BuildStandaloneLandingGear(tempDir);

            Assert.Equal(3, intakeRep.TextureFilesGenerated);
            Assert.True(File.Exists(intakeRep.IntakePath));
            Assert.True(File.Exists(gearRep.NoseExtendedPath));
            Assert.True(File.Exists(gearRep.NoseRetractedPath));
            Assert.True(File.Exists(gearRep.RearExtendedPath));
            Assert.True(File.Exists(gearRep.RearRetractedPath));

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[] { "valkyrie_intake_cowl.png", "valkyrie_intake_liner.png", "valkyrie_tire_tread.png" })
            {
                string p = Path.Combine(intakeRep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Valkyrie Step 5 texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var intakeDoc = TdcadParser.Parse(File.ReadAllText(intakeRep.IntakePath), intakeRep.IntakePath);
            Assert.Empty(intakeDoc.Diagnostics);
            Assert.True(intakeDoc.Submodels.ContainsKey(ValkyrieIntakeBuilder.TurbineSubmodelName));
            Assert.True(intakeDoc.Submodels[ValkyrieIntakeBuilder.TurbineSubmodelName].Count >= 100);
            var intakeScene = SceneBuilder.Build(intakeDoc);
            Assert.True(intakeScene.Triangles.Count > 600, $"Expected F-16 intake + 18-blade fan (>600 tris), got {intakeScene.Triangles.Count}");
            Assert.Contains(intakeScene.Points, p => p.Name == "valkyrie_turbine_pivot");
            Assert.Equal("textures/valkyrie_intake_cowl.png", intakeScene.Materials["vi_cowl_olive"].TexturePath);
            Assert.Equal("textures/valkyrie_intake_liner.png", intakeScene.Materials["vi_duct_liner"].TexturePath);

            // Extended nose and main gear must rest dead-level at GroundContactWorldY (-1.68 m)
            var noseExtScene = SceneBuilder.Build(TdcadParser.Parse(File.ReadAllText(gearRep.NoseExtendedPath), gearRep.NoseExtendedPath));
            var rearExtScene = SceneBuilder.Build(TdcadParser.Parse(File.ReadAllText(gearRep.RearExtendedPath), gearRep.RearExtendedPath));
            double noseWorldGroundY = ValkyrieLandingGearBuilder.NoseTrunnionWorldPos.Y + noseExtScene.TotalBounds.Min.Y;
            double rearWorldGroundY = ValkyrieLandingGearBuilder.RearTrunnionWorldPosLeft.Y + rearExtScene.TotalBounds.Min.Y;
            Assert.True(System.Math.Abs(noseWorldGroundY - ValkyrieLandingGearBuilder.GroundContactWorldY) < 0.01,
                $"Expected nose ground contact at {ValkyrieLandingGearBuilder.GroundContactWorldY}, got {noseWorldGroundY:F3}");
            Assert.True(System.Math.Abs(rearWorldGroundY - ValkyrieLandingGearBuilder.GroundContactWorldY) < 0.01,
                $"Expected rear ground contact at {ValkyrieLandingGearBuilder.GroundContactWorldY}, got {rearWorldGroundY:F3}");
            Assert.True(System.Math.Abs(noseWorldGroundY - rearWorldGroundY) < 0.005);

            // Retracted nose and rear gear must stow strictly inside ValkyrieBodyBuilder wheel wells
            var noseRetScene = SceneBuilder.Build(TdcadParser.Parse(File.ReadAllText(gearRep.NoseRetractedPath), gearRep.NoseRetractedPath));
            var rearRetScene = SceneBuilder.Build(TdcadParser.Parse(File.ReadAllText(gearRep.RearRetractedPath), gearRep.RearRetractedPath));
            double noseRetMinY = ValkyrieLandingGearBuilder.NoseTrunnionBodyLocal.Y + noseRetScene.TotalBounds.Min.Y;
            double rearRetMinY = ValkyrieLandingGearBuilder.RearTrunnionBodyLocalLeft.Y + rearRetScene.TotalBounds.Min.Y;
            Assert.True(noseRetMinY >= -0.39, $"Retracted nose gear must stay above closed bay door (-0.42), got {noseRetMinY:F3}");
            Assert.True(rearRetMinY >= -0.13, $"Retracted rear gear must stay above closed bay door (-0.16), got {rearRetMinY:F3}");

            // Verify both repository Valkyrie root assemblies use modernized intake & landing gear REFs
            string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            string valkDir = Path.Combine(repoRoot, "models", "Aerospace", "Fighters", "F-9 Carrier Fighter - Valkyrie");

            var flightDoc = TdcadParser.Parse(File.ReadAllText(Path.Combine(valkDir, "Valkyrie.tdcad")), Path.Combine(valkDir, "Valkyrie.tdcad"));
            Assert.Empty(flightDoc.Diagnostics);
            var flightRefs = flightDoc.Lines.Select(l => l.Element).OfType<RefElement>().Select(r => r.Target).ToList();
            Assert.Contains(ValkyrieIntakeBuilder.IntakeFileName, flightRefs);
            Assert.Contains(ValkyrieLandingGearBuilder.NoseRetractedFileName, flightRefs);
            Assert.Equal(2, flightRefs.Count(t => t == ValkyrieLandingGearBuilder.RearRetractedFileName));
            Assert.DoesNotContain("Valkyrie_Intake.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_LandingGear_Front.tdcad", flightRefs);
            Assert.DoesNotContain("Valkyrie_LandingGear_Rear.tdcad", flightRefs);

            var landedDoc = TdcadParser.Parse(File.ReadAllText(Path.Combine(valkDir, "Valkyrie with Landing Gear down.tdcad")), Path.Combine(valkDir, "Valkyrie with Landing Gear down.tdcad"));
            Assert.Empty(landedDoc.Diagnostics);
            var landedRefs = landedDoc.Lines.Select(l => l.Element).OfType<RefElement>().Select(r => r.Target).ToList();
            Assert.Contains(ValkyrieIntakeBuilder.IntakeFileName, landedRefs);
            Assert.Contains(ValkyrieLandingGearBuilder.NoseExtendedFileName, landedRefs);
            Assert.Equal(2, landedRefs.Count(t => t == ValkyrieLandingGearBuilder.RearExtendedFileName));
            Assert.DoesNotContain("Valkyrie_Intake.tdcad", landedRefs);
            Assert.DoesNotContain("Valkyrie_LandingGear_Front.tdcad", landedRefs);
            Assert.DoesNotContain("Valkyrie_LandingGear_Rear.tdcad", landedRefs);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ValkyrieFighterRig_SpinsIntakeTurbineAtHighSpeedAndArticulatesGearAndCanopy()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string valkDir = Path.Combine(repoRoot, "models", "Aerospace", "Fighters", "F-9 Carrier Fighter - Valkyrie");
        if (!Directory.Exists(valkDir)) return;

        var rig = new ValkyrieFighterRig(valkDir);
        Assert.True(rig.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetIntakeShell));
        Assert.True(rig.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetIntakeTurbine));
        Assert.True(rig.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetNoseGear));
        Assert.True(rig.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetRearGear));

        var pose = new ValkyrieRigPose
        {
            Position = Vec3.Zero,
            Throttle01 = 0.85f,
            Afterburner01 = 0.60f,
            CanopyOpen01 = 1.0,
            GearDeploy01 = 1.0,
            GearDoorsOpen01 = 1.0,
            NoseLasersFiring = true
        };

        var frameA = new FilmFrameState { TimeSeconds = 0.00, FrameIndex = 0 };
        var frameB = new FilmFrameState { TimeSeconds = 0.05, FrameIndex = 1 };
        rig.EmitIntoFrame(frameA, pose, 0.00, new Random(1));
        rig.EmitIntoFrame(frameB, pose, 0.05, new Random(2));

        var turbA = frameA.Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetIntakeTurbine);
        var turbB = frameB.Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetIntakeTurbine);
        Assert.NotEqual(turbA.ModelMatrix, turbB.ModelMatrix);
        Assert.True(ValkyrieFighterRig.ComputeTurbineSpinAngleDeg(pose, 0.05) > 300.0);

        // Extended nose/rear gear + forward-slid canopy + nose laser beams should all emit when deployed
        Assert.Contains(frameB.Meshes, m => m.AssetId == ValkyrieFighterRig.AssetNoseGear);
        Assert.Equal(2, frameB.Meshes.Count(m => m.AssetId == ValkyrieFighterRig.AssetRearGear));
        var canopy = frameB.Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetCanopy);
        Assert.True(canopy.ModelMatrix.TransformPoint(Vec3.Zero).Z > 0.90);
        Assert.Equal(2, frameB.Beams.Count(b => b.G > 0.9f && b.R < 0.3f));
    }

    [Fact]
    public void PartisanGunBuilder_ProducesHighResUrbanCamoArticulatedPodsWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_partisan_guns_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = PartisanGunBuilder.BuildStandaloneGunPods(tempDir, updateRootPartisan: false);
            Assert.Equal(5, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.LeftGunPath));
            Assert.True(File.Exists(rep.RightGunPath));
            Assert.InRange(rep.TotalLengthMeters, 7.0, 7.3);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "partisan_camo_urban_slate.png",
                "partisan_camo_urban_concrete.png",
                "partisan_camo_urban_charcoal.png",
                "partisan_cannon_steel.png",
                "partisan_gun_mech_detail.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Partisan texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            foreach (string podPath in new[] { rep.LeftGunPath, rep.RightGunPath })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(podPath), podPath);
                Assert.Empty(doc.Diagnostics);
                Assert.True(doc.Submodels.ContainsKey("partisan_quad_barrels"));
                Assert.True(doc.Submodels["partisan_quad_barrels"].Count >= 100);

                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 4_000, $"Expected high-res gun pod (>4k tris), got {scene.Triangles.Count}");
                Assert.Contains(scene.Points, p => p.Name == "trunnion_pivot");
                Assert.Contains(scene.Points, p => p.Name == "barrel_spin_axis");
                Assert.Contains(scene.Points, p => p.Name == "muzzle_top_fire");
                Assert.Contains(scene.Points, p => p.Name == "shell_ejection_port");
                Assert.Equal("textures/partisan_camo_urban_slate.png", scene.Materials["pg_camo_slate"].TexturePath);
                Assert.Equal("textures/partisan_cannon_steel.png", scene.Materials["pg_cannon_steel"].TexturePath);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void PartisanTurretBuilder_ProducesHighResUrbanCamoTurretAndTwoAxisRadarWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_partisan_turret_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = PartisanTurretBuilder.BuildStandaloneTurret(tempDir, updateRootPartisan: false);
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(File.Exists(rep.TurretPath));
            Assert.True(rep.RadarPedestalElements >= 20);
            Assert.True(rep.RadarDishElements >= 60);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "partisan_camo_urban_olive.png",
                "partisan_radar_face.png",
                "partisan_turret_aft_panel.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Partisan turret texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.TurretPath), rep.TurretPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("partisan_radar_pedestal"));
            Assert.True(doc.Submodels.ContainsKey("partisan_radar_dish"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 2_000, $"Expected high-res turret mesh (>2k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "turret_yaw_pivot");
            Assert.Contains(scene.Points, p => p.Name == "trunnion_socket_L");
            Assert.Contains(scene.Points, p => p.Name == "trunnion_socket_R");
            Assert.Contains(scene.Points, p => p.Name == "radar_yaw_pivot");
            Assert.Contains(scene.Points, p => p.Name == "radar_tilt_pivot");
            Assert.Equal("textures/partisan_radar_face.png", scene.Materials["pt_radar_face"].TexturePath);
            Assert.Equal("textures/partisan_turret_aft_panel.png", scene.Materials["pt_aft_panel"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void PartisanChassisBuilder_ProducesHighResUrbanCamoChassisAndChevronWheelsWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_partisan_chassis_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = PartisanChassisBuilder.BuildStandaloneChassis(tempDir, updateRootPartisan: false);
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(File.Exists(rep.ChassisPath));
            Assert.True(rep.WheelSubmodelElements >= 150, $"Expected sculpted wheel submodel (>=150 elements), got {rep.WheelSubmodelElements}");
            Assert.InRange(rep.WheelRadiusMeters, 1.05, 1.12);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "partisan_heavy_tire_tread.png",
                "partisan_wheel_hub.png",
                "partisan_chassis_grille.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Partisan chassis texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.ChassisPath), rep.ChassisPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("partisan_wheel"));
            Assert.Equal(6, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#partisan_wheel"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 10_000, $"Expected high-res 6x6 chassis mesh (>10k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "wheel_hub_FL");
            Assert.Contains(scene.Points, p => p.Name == "wheel_hub_FR");
            Assert.Contains(scene.Points, p => p.Name == "wheel_hub_ML");
            Assert.Contains(scene.Points, p => p.Name == "wheel_hub_MR");
            Assert.Contains(scene.Points, p => p.Name == "wheel_hub_RL");
            Assert.Contains(scene.Points, p => p.Name == "wheel_hub_RR");
            Assert.Contains(scene.Points, p => p.Name == "turret_ring_seat");
            Assert.Contains(scene.Points, p => p.Name == "ground_contact");
            Assert.Equal("textures/partisan_heavy_tire_tread.png", scene.Materials["pc_tire_rubber"].TexturePath);
            Assert.Equal("textures/partisan_wheel_hub.png", scene.Materials["pc_wheel_hub"].TexturePath);
            Assert.Equal("textures/partisan_chassis_grille.png", scene.Materials["pc_grille"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Arrow4MissileBuilder_ProducesDeployedAndStowedArticulatedArtilleryMissilesWithZeroDiagnostics()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_arrow4_msl_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = Arrow4MissileBuilder.BuildStandaloneMissiles(tempDir);
            Assert.Equal(4, rep.TextureFilesGenerated);
            Assert.True(File.Exists(rep.DeployedMissilePath));
            Assert.True(File.Exists(rep.StowedMissilePath));
            Assert.InRange(rep.TotalLengthMeters, 6.5, 6.85);
            Assert.InRange(rep.BodyDiameterMeters, 0.58, 0.66);
            Assert.InRange(rep.DeployedFinSpanMeters, 1.9, 2.2);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "arrow4_nose_crimson.png",
                "arrow4_body_armor.png",
                "arrow4_fin_composite.png",
                "arrow4_nozzle_glow.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Arrow IV missile texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 2048);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var depDoc = TdcadParser.Parse(File.ReadAllText(rep.DeployedMissilePath), rep.DeployedMissilePath);
            var stoDoc = TdcadParser.Parse(File.ReadAllText(rep.StowedMissilePath), rep.StowedMissilePath);
            Assert.Empty(depDoc.Diagnostics);
            Assert.Empty(stoDoc.Diagnostics);

            Assert.True(depDoc.Submodels.ContainsKey("arrow4_tail_fin"));
            Assert.True(depDoc.Submodels.ContainsKey("arrow4_canard_fin"));
            Assert.Equal(4, depDoc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#arrow4_tail_fin"));
            Assert.Equal(4, depDoc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#arrow4_canard_fin"));

            var depScene = SceneBuilder.Build(depDoc);
            var stoScene = SceneBuilder.Build(stoDoc);
            Assert.True(depScene.Triangles.Count > 2_000, $"Expected high-res Arrow IV missile mesh (>2k tris), got {depScene.Triangles.Count}");
            // Stowed missile width fits tightly inside the 1.125 m launcher tube; deployed fins expand dramatically!
            Assert.True(stoScene.TotalBounds.Size.X < 0.85, $"Stowed missile too wide for launcher tube: {stoScene.TotalBounds.Size.X:0.00} m");
            Assert.True(depScene.TotalBounds.Size.X > 1.35, $"Deployed fins should expand significantly: {depScene.TotalBounds.Size.X:0.00} m");
            Assert.Contains(depScene.Points, p => p.Name == "nose_tip");
            Assert.Contains(depScene.Points, p => p.Name == "exhaust_nozzle");
            Assert.Equal("textures/arrow4_nose_crimson.png", depScene.Materials["a4_nose_crimson"].TexturePath);
            Assert.Equal("textures/arrow4_body_armor.png", depScene.Materials["a4_body_armor"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Arrow4RackBuilder_ProducesMuddyCamoHollowRacksArticulatedDoorsAndLoadedMissiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_arrow4_racks_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = Arrow4RackBuilder.BuildStandaloneRacks(tempDir, updateRootTank: false);
            Assert.Equal(4, rep.NewTextureFilesGenerated);
            Assert.True(File.Exists(rep.UpperRackPath));
            Assert.True(File.Exists(rep.LowerRackPath));
            Assert.True(File.Exists(rep.UpperRackOpenPath));
            Assert.True(File.Exists(rep.LowerRackOpenPath));
            Assert.True(rep.FrontDoorElements >= 12);
            Assert.True(rep.RearDoorElements >= 10);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "arrow4_camo_muddy_olive.png",
                "arrow4_camo_dark_armor.png",
                "arrow4_blast_door.png",
                "arrow4_launcher_louver.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Arrow IV rack texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            foreach (string rackPath in new[] { rep.UpperRackPath, rep.LowerRackPath, rep.UpperRackOpenPath, rep.LowerRackOpenPath })
            {
                var doc = TdcadParser.Parse(File.ReadAllText(rackPath), rackPath);
                Assert.Empty(doc.Diagnostics);
                Assert.True(doc.Submodels.ContainsKey("arrow4_front_door"));
                Assert.True(doc.Submodels.ContainsKey("arrow4_rear_door"));
                // Verify each launcher tube embeds the stowed Arrow IV rocket sub-model!
                Assert.Contains(doc.Lines.Select(l => l.Element).OfType<RefElement>(),
                    r => r.Target.Equals(Arrow4MissileBuilder.StowedFileName, StringComparison.OrdinalIgnoreCase));

                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 2_500, $"Expected high-res loaded rack mesh (>2.5k tris), got {scene.Triangles.Count}");
                Assert.Contains(scene.Points, p => p.Name == "front_door_hinge");
                Assert.Contains(scene.Points, p => p.Name == "rear_door_hinge");
                Assert.Contains(scene.Points, p => p.Name == "launch_muzzle");
                Assert.Contains(scene.Points, p => p.Name == "backblast_exit");
                Assert.Equal("textures/arrow4_camo_muddy_olive.png", scene.Materials["ar_camo_muddy"].TexturePath);
                Assert.Equal("textures/arrow4_blast_door.png", scene.Materials["ar_blast_door"].TexturePath);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Arrow4ChassisBuilder_ProducesMuddyCamoTrackedChassisWithArticulatedTracksWheelsAndSideTurrets()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_arrow4_chassis_" + Guid.NewGuid().ToString("N"));
        try
        {
            var rep = Arrow4ChassisBuilder.BuildStandaloneChassis(tempDir, updateRootTank: false);
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(File.Exists(rep.ChassisPath));
            Assert.Equal(12, rep.RoadwheelCount);
            Assert.Equal(4, rep.SprocketCount);
            Assert.Equal(112, rep.TrackLinkCount);
            Assert.InRange(rep.TrackLoopPerimeterMeters, 17.5, 20.0);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "arrow4_camo_muddy_skirt.png",
                "arrow4_track_steel.png",
                "arrow4_turntable_deck.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Arrow IV chassis texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.ChassisPath), rep.ChassisPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("arrow4_roadwheel"));
            Assert.True(doc.Submodels.ContainsKey("arrow4_drive_sprocket"));
            Assert.True(doc.Submodels.ContainsKey("arrow4_track_link"));
            Assert.True(doc.Submodels.ContainsKey("arrow4_side_laser_turret"));
            Assert.Equal(12, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#arrow4_roadwheel"));
            Assert.Equal(4, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#arrow4_drive_sprocket"));
            Assert.Equal(112, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#arrow4_track_link"));
            Assert.Equal(2, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#arrow4_side_laser_turret"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 15_000, $"Expected high-res tracked chassis (>15k tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "side_laser_pivot_L");
            Assert.Contains(scene.Points, p => p.Name == "side_laser_pivot_R");
            Assert.Contains(scene.Points, p => p.Name == "turntable_yaw_pivot");
            Assert.Contains(scene.Points, p => p.Name == "ground_contact");
            Assert.Contains(scene.Points, p => p.Name == "med_laser_muzzle_L");
            Assert.Contains(scene.Points, p => p.Name == "med_laser_muzzle_R");
            Assert.Equal("textures/arrow4_camo_muddy_skirt.png", scene.Materials["ac_camo_skirt"].TexturePath);
            Assert.Equal("textures/arrow4_track_steel.png", scene.Materials["ac_track_steel"].TexturePath);
            Assert.Equal("textures/arrow4_turntable_deck.png", scene.Materials["ac_turntable"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasFootBuilder_BuildsHighResThreeToeHeelSpurAndMeshingAnkleGearsWithMetallicTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_foot_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasFootBuilder.BuildStandaloneFoot(tempDir, updateRootAtlas: false);
            Assert.True(File.Exists(rep.FootPath));
            Assert.Equal(4, rep.TextureFilesGenerated);
            Assert.Equal(3, rep.ToeCount);
            Assert.True(rep.TotalElements >= 280);
            Assert.True(rep.AnkleGearElements >= 25);
            Assert.True(rep.PinionGearElements >= 10);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_armor_khaki.png",
                "atlas_armor_umber.png",
                "atlas_armor_slate.png",
                "atlas_mech_gear_steel.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas foot texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.FootPath), rep.FootPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("atlas_ankle_gear"));
            Assert.True(doc.Submodels.ContainsKey("atlas_ankle_pinion"));
            Assert.Equal(2, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#atlas_ankle_gear"));
            Assert.Equal(2, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#atlas_ankle_pinion"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 3_500, $"Expected high-res Atlas foot (>3500 tris), got {scene.Triangles.Count}");
            Assert.InRange(scene.TotalBounds.Min.Y, AtlasFootBuilder.GroundY - 0.02, AtlasFootBuilder.GroundY + 0.02);
            Assert.Contains(scene.Points, p => p.Name == "ankle_pitch_pivot");
            Assert.Contains(scene.Points, p => p.Name == "foot_ground_center");
            Assert.Contains(scene.Points, p => p.Name == "toe_tip_center");
            Assert.Contains(scene.Points, p => p.Name == "heel_tip_center");
            Assert.Equal("textures/atlas_armor_khaki.png", scene.Materials["at_khaki"].TexturePath);
            Assert.Equal("textures/atlas_armor_umber.png", scene.Materials["at_umber"].TexturePath);
            Assert.Equal("textures/atlas_armor_slate.png", scene.Materials["at_slate"].TexturePath);
            Assert.Equal("textures/atlas_mech_gear_steel.png", scene.Materials["at_gear"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasLowerLegBuilder_BuildsHighResShinGreaveLouversKneeRotorsAndMetallicTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_ll_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasLowerLegBuilder.BuildStandaloneLowerLeg(tempDir, updateRootAtlas: false);
            Assert.True(File.Exists(rep.LowerLegPath));
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(rep.TotalElements >= 240);
            Assert.True(rep.KneeRotorElements >= 60);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_shin_greave.png",
                "atlas_shin_louver.png",
                "atlas_knee_actuator.png",
                "atlas_armor_khaki.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas lower-leg texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.LowerLegPath), rep.LowerLegPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("atlas_knee_rotor"));
            Assert.Equal(2, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#atlas_knee_rotor"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 3_500, $"Expected high-res Atlas lower leg (>3500 tris), got {scene.Triangles.Count}");
            Assert.Contains(scene.Points, p => p.Name == "ankle_pivot");
            Assert.Contains(scene.Points, p => p.Name == "knee_pivot");
            Assert.Contains(scene.Points, p => p.Name == "kneecap_front");
            Assert.Contains(scene.Points, p => p.Name == "shin_center");
            Assert.Equal("textures/atlas_shin_greave.png", scene.Materials["al_shin"].TexturePath);
            Assert.Equal("textures/atlas_shin_louver.png", scene.Materials["al_louver"].TexturePath);
            Assert.Equal("textures/atlas_knee_actuator.png", scene.Materials["al_knee"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasUpperLegBuilder_BuildsHighResBallSocketHipXBracedThighsAndWideStance()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_ul_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasUpperLegBuilder.BuildBothUpperLegs(tempDir, updateRootAtlas: false);
            Assert.True(File.Exists(rep.LeftUpperLegPath));
            Assert.True(File.Exists(rep.RightUpperLegPath));
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(rep.LeftTotalElements >= 120);
            Assert.True(rep.RightTotalElements >= 120);
            Assert.True(rep.HipJointElements >= 350);
            Assert.InRange(rep.WideStanceHalfSpacingMeters, 2.50, 2.60);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_thigh_xpanel.png",
                "atlas_thigh_armor.png",
                "atlas_hip_socket.png",
                "atlas_armor_khaki.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas upper-leg texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var leftDoc = TdcadParser.Parse(File.ReadAllText(rep.LeftUpperLegPath), rep.LeftUpperLegPath);
            var rightDoc = TdcadParser.Parse(File.ReadAllText(rep.RightUpperLegPath), rep.RightUpperLegPath);
            Assert.Empty(leftDoc.Diagnostics);
            Assert.Empty(rightDoc.Diagnostics);
            Assert.True(leftDoc.Submodels.ContainsKey("atlas_hip_ball_socket"));
            Assert.True(rightDoc.Submodels.ContainsKey("atlas_hip_ball_socket"));

            var leftScene = SceneBuilder.Build(leftDoc);
            var rightScene = SceneBuilder.Build(rightDoc);
            Assert.True(leftScene.Triangles.Count > 3_000, $"Expected high-res Atlas ULLeg (>3000 tris), got {leftScene.Triangles.Count}");
            Assert.True(rightScene.Triangles.Count > 3_000, $"Expected high-res Atlas URLeg (>3000 tris), got {rightScene.Triangles.Count}");

            // Verify mirrored hip-ball -> knee-pivot coordinates lock cleanly onto LowerLeg knee axle
            var leftKnee = Assert.Single(leftScene.Points, p => p.Name == "knee_pivot");
            var rightKnee = Assert.Single(rightScene.Points, p => p.Name == "knee_pivot");
            Assert.InRange(leftKnee.Position.X, AtlasUpperLegBuilder.FemurLateralOffset - 0.001, AtlasUpperLegBuilder.FemurLateralOffset + 0.001);
            Assert.InRange(rightKnee.Position.X, -AtlasUpperLegBuilder.FemurLateralOffset - 0.001, -AtlasUpperLegBuilder.FemurLateralOffset + 0.001);
            Assert.InRange(leftKnee.Position.Y, -AtlasUpperLegBuilder.HipToKneeDropY - 0.001, -AtlasUpperLegBuilder.HipToKneeDropY + 0.001);
            Assert.Contains(leftScene.Points, p => p.Name == "hip_ball_pivot");
            Assert.Contains(leftScene.Points, p => p.Name == "thigh_front_x_center");
            Assert.Equal("textures/atlas_thigh_xpanel.png", leftScene.Materials["au_xpanel"].TexturePath);
            Assert.Equal("textures/atlas_thigh_armor.png", leftScene.Materials["au_thigh"].TexturePath);
            Assert.Equal("textures/atlas_hip_socket.png", leftScene.Materials["au_socket"].TexturePath);

            // Verify exact 0.000 m wide-stance world joint alignment from UpperLeg -> LowerLeg -> Foot
            var leftKneeWorldFromUpper = AtlasUpperLegBuilder.LeftUpperLegMountInAtlas + leftKnee.Position;
            var leftKneeWorldFromLower = AtlasUpperLegBuilder.LeftLowerLegWideMountInAtlas + AtlasLowerLegBuilder.KneePivotLocal;
            Assert.True((leftKneeWorldFromUpper - leftKneeWorldFromLower).Length < 0.001,
                $"Left knee world mismatch: upper={leftKneeWorldFromUpper}, lower={leftKneeWorldFromLower}");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasHipsBuilder_BuildsWidenedPelvisWaistTurntableLoweredKeelAndMetallicTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_hips_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasHipsBuilder.BuildStandaloneHips(tempDir, updateRootAtlas: false);
            Assert.True(File.Exists(rep.HipsPath));
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(rep.TotalElements >= 170);
            Assert.True(rep.WaistTurntableElements >= 50);
            Assert.InRange(rep.PelvisWidthMeters, 5.5, 6.2);
            Assert.InRange(rep.LoweredKeelDepthMeters, 4.2, 4.7);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_hip_armor.png",
                "atlas_pelvis_codpiece.png",
                "atlas_waist_turntable.png",
                "atlas_armor_khaki.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas hips texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.HipsPath), rep.HipsPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("atlas_waist_turntable"));
            Assert.Single(doc.Lines.Select(l => l.Element).OfType<RefElement>(), r => r.Target == "#atlas_waist_turntable");

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 4_000, $"Expected high-res Atlas hips (>4000 tris), got {scene.Triangles.Count}");
            Assert.True(scene.TotalBounds.Size.X > 5.5, $"Expected widened Atlas pelvis (>5.5 m), got {scene.TotalBounds.Size.X:0.00} m");
            Assert.True(scene.TotalBounds.Min.Y < -2.65, $"Expected deeply lowered codpiece/buttock keel (<-2.65 m), got {scene.TotalBounds.Min.Y:0.00} m");

            // Verify exact alignment between Hips left/right hip sockets and UpperLeg hip_ball_pivot mounts!
            var hipLeft = Assert.Single(scene.Points, p => p.Name == "hip_socket_left");
            var hipRight = Assert.Single(scene.Points, p => p.Name == "hip_socket_right");
            Assert.Contains(scene.Points, p => p.Name == "waist_twist_pivot");
            Assert.Contains(scene.Points, p => p.Name == "codpiece_keel_bottom");
            Assert.True((AtlasHipsBuilder.HipsMountInAtlas + hipLeft.Position - AtlasUpperLegBuilder.LeftUpperLegMountInAtlas).Length < 0.001);
            Assert.True((AtlasHipsBuilder.HipsMountInAtlas + hipRight.Position - AtlasUpperLegBuilder.RightUpperLegMountInAtlas).Length < 0.001);

            Assert.Equal("textures/atlas_hip_armor.png", scene.Materials["ah_hip"].TexturePath);
            Assert.Equal("textures/atlas_pelvis_codpiece.png", scene.Materials["ah_codpiece"].TexturePath);
            Assert.Equal("textures/atlas_waist_turntable.png", scene.Materials["ah_turntable"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasTorsoBuilder_BuildsSculptedSkullDistinctLrm10Srm6Ac20WaistGearsAndTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_torso_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasTorsoBuilder.BuildStandaloneTorso(tempDir, updateRootAtlas: false);
            Assert.True(File.Exists(rep.TorsoPath));
            Assert.Equal(4, rep.NewTextureFilesGenerated);
            Assert.True(rep.TotalElements >= 140);
            Assert.True(rep.SkullHeadElements >= 450);
            Assert.True(rep.WaistGearElements >= 55);
            Assert.True(rep.Lrm10PodElements >= 30);
            Assert.True(rep.Srm6PodElements >= 20);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_skull_bone.png",
                "atlas_torso_armor.png",
                "atlas_chest_era.png",
                "atlas_reactor_grille.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas torso texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var doc = TdcadParser.Parse(File.ReadAllText(rep.TorsoPath), rep.TorsoPath);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Submodels.ContainsKey("atlas_skull_head"));
            Assert.True(doc.Submodels.ContainsKey("atlas_lrm10_pod"));
            Assert.True(doc.Submodels.ContainsKey("atlas_srm6_pod"));
            Assert.True(doc.Submodels.ContainsKey("atlas_torso_waist_gear"));
            Assert.True(doc.Submodels.ContainsKey("atlas_torso_drive_pinion"));
            Assert.Equal(2, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#atlas_lrm10_pod"));
            Assert.Single(doc.Lines.Select(l => l.Element).OfType<RefElement>(), r => r.Target == "#atlas_srm6_pod");
            Assert.Equal(3, doc.Lines.Select(l => l.Element).OfType<RefElement>().Count(r => r.Target == "#atlas_torso_drive_pinion"));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 6_000, $"Expected high-res Atlas torso (>6000 tris), got {scene.Triangles.Count}");

            // Verify SRM-6 and AC/20 sit parallel in elevation (Y) on opposite sides of the lower torso!
            var srmMuzzle = Assert.Single(scene.Points, p => p.Name == "srm6_left_muzzle");
            var acMuzzle  = Assert.Single(scene.Points, p => p.Name == "ac20_right_muzzle");
            Assert.InRange(System.Math.Abs(srmMuzzle.Position.Y - acMuzzle.Position.Y), 0.0, 0.01);
            Assert.True(srmMuzzle.Position.X > 1.8 && acMuzzle.Position.X < -1.8);

            // Verify Torso waist_twist_pivot locks cleanly onto Hips waist turntable!
            var hipsWaistWorld = AtlasHipsBuilder.HipsMountInAtlas + new Tdcad.Core.Math.Vec3(0, AtlasHipsBuilder.WaistTurntableTopY, 0.04);
            Assert.True((AtlasTorsoBuilder.TorsoMountInAtlas - hipsWaistWorld).Length < 0.001);

            Assert.Equal("textures/atlas_skull_bone.png", scene.Materials["at_skull"].TexturePath);
            Assert.Equal("textures/atlas_torso_armor.png", scene.Materials["at_torso"].TexturePath);
            Assert.Equal("textures/atlas_chest_era.png", scene.Materials["at_era"].TexturePath);
            Assert.Equal("textures/atlas_reactor_grille.png", scene.Materials["at_reactor"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasShoulderBuilder_BuildsMirroredConceptArtPauldronsSlateArchAndTextures()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_sh_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasShoulderBuilder.BuildBothShoulders(tempDir, updateRootAtlas: false);
            Assert.True(File.Exists(rep.LeftShoulderPath));
            Assert.True(File.Exists(rep.RightShoulderPath));
            Assert.Equal(2, rep.NewTextureFilesGenerated);
            Assert.True(rep.LeftTotalElements >= 60);
            Assert.True(rep.RightTotalElements >= 60);
            Assert.True(rep.ShoulderJointElements >= 25);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_shoulder_pauldron.png",
                "atlas_shoulder_slate_rib.png",
                "atlas_armor_khaki.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas shoulder texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var leftDoc  = TdcadParser.Parse(File.ReadAllText(rep.LeftShoulderPath), rep.LeftShoulderPath);
            var rightDoc = TdcadParser.Parse(File.ReadAllText(rep.RightShoulderPath), rep.RightShoulderPath);
            Assert.Empty(leftDoc.Diagnostics);
            Assert.Empty(rightDoc.Diagnostics);
            Assert.True(leftDoc.Submodels.ContainsKey("atlas_shoulder_joint"));
            Assert.True(rightDoc.Submodels.ContainsKey("atlas_shoulder_joint"));

            var leftScene  = SceneBuilder.Build(leftDoc);
            var rightScene = SceneBuilder.Build(rightDoc);
            Assert.True(leftScene.Triangles.Count > 2_000, $"Expected high-res LShoulder (>2000 tris), got {leftScene.Triangles.Count}");
            Assert.True(rightScene.Triangles.Count > 2_000, $"Expected high-res RShoulder (>2000 tris), got {rightScene.Triangles.Count}");

            // Verify mirrored outer pauldron boss X signs & flush alignment onto Torso shoulder pivots!
            var lBoss = Assert.Single(leftScene.Points, p => p.Name == "pauldron_outer_boss");
            var rBoss = Assert.Single(rightScene.Points, p => p.Name == "pauldron_outer_boss");
            Assert.True(lBoss.Position.X > 2.0 && rBoss.Position.X < -2.0);
            Assert.Contains(leftScene.Points, p => p.Name == "shoulder_pitch_pivot");
            Assert.Contains(leftScene.Points, p => p.Name == "upper_arm_mount");

            var torsoLeftPivotWorld = AtlasTorsoBuilder.TorsoMountInAtlas + new Tdcad.Core.Math.Vec3(3.28, 4.35, 0.18);
            var torsoRightPivotWorld = AtlasTorsoBuilder.TorsoMountInAtlas + new Tdcad.Core.Math.Vec3(-3.28, 4.35, 0.18);
            Assert.True((AtlasShoulderBuilder.LeftShoulderMountInAtlas - torsoLeftPivotWorld).Length < 0.001);
            Assert.True((AtlasShoulderBuilder.RightShoulderMountInAtlas - torsoRightPivotWorld).Length < 0.001);

            Assert.Equal("textures/atlas_shoulder_pauldron.png", leftScene.Materials["as_pauldron"].TexturePath);
            Assert.Equal("textures/atlas_shoulder_slate_rib.png", leftScene.Materials["as_slaterib"].TexturePath);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasArmBuilder_BuildsUpperArmsElbowRotorsLowerArmGauntletAndMediumLaserPod()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_arms_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasArmBuilder.BuildAllArms(tempDir, updateParentFiles: false);
            Assert.True(File.Exists(rep.LeftUpperArmPath));
            Assert.True(File.Exists(rep.RightUpperArmPath));
            Assert.True(File.Exists(rep.LowerArmPath));
            Assert.Equal(2, rep.NewTextureFilesGenerated);
            Assert.True(rep.UpperArmElements >= 40);
            Assert.True(rep.ElbowRotorElements >= 25);
            Assert.True(rep.LowerArmElements >= 65);
            Assert.True(rep.MediumLaserElements >= 45);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_arm_armor.png",
                "atlas_laser_housing.png",
                "atlas_armor_khaki.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected Atlas arm texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var leftDoc  = TdcadParser.Parse(File.ReadAllText(rep.LeftUpperArmPath), rep.LeftUpperArmPath);
            var rightDoc = TdcadParser.Parse(File.ReadAllText(rep.RightUpperArmPath), rep.RightUpperArmPath);
            var lowerDoc = TdcadParser.Parse(File.ReadAllText(rep.LowerArmPath), rep.LowerArmPath);
            Assert.Empty(leftDoc.Diagnostics);
            Assert.Empty(rightDoc.Diagnostics);
            Assert.Empty(lowerDoc.Diagnostics);
            Assert.True(leftDoc.Submodels.ContainsKey("atlas_elbow_rotor"));
            Assert.True(rightDoc.Submodels.ContainsKey("atlas_elbow_rotor"));
            Assert.True(lowerDoc.Submodels.ContainsKey("atlas_arm_medium_laser"));

            var leftScene  = SceneBuilder.Build(leftDoc);
            var lowerScene = SceneBuilder.Build(lowerDoc);
            Assert.True(leftScene.Triangles.Count > 1_800, $"Expected high-res ULArm (>1800 tris), got {leftScene.Triangles.Count}");
            Assert.True(lowerScene.Triangles.Count > 3_500, $"Expected high-res LowerArm+Laser (>3500 tris), got {lowerScene.Triangles.Count}");

            // Verify exact 0.000 m elbow lock between Shoulder -> UpperArm -> LowerArm!
            var ulElbow = Assert.Single(leftScene.Points, p => p.Name == "elbow_pitch_pivot");
            var laElbow = Assert.Single(lowerScene.Points, p => p.Name == "elbow_socket_pivot");
            var ulElbowWorld = AtlasShoulderBuilder.LeftShoulderMountInAtlas + AtlasArmBuilder.LeftUpperArmMountInShoulder + ulElbow.Position;
            var laElbowWorld = AtlasArmBuilder.LeftLowerArmMountInAtlas + laElbow.Position;
            Assert.True((ulElbowWorld - laElbowWorld).Length < 0.002, $"Elbow mismatch: upper={ulElbowWorld}, lower={laElbowWorld}");

            Assert.Contains(lowerScene.Points, p => p.Name == "wrist_pivot");
            Assert.Contains(lowerScene.Points, p => p.Name == "medium_laser_muzzle");
            Assert.Equal("textures/atlas_arm_armor.png", lowerScene.Materials["al_arm"].TexturePath);
            Assert.Equal("textures/atlas_laser_housing.png", lowerScene.Materials["al_laser"].TexturePath);
            Assert.True(lowerScene.Materials["al_laser_glow"].Emissive > 1.5f);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasHandsAndAmsBuilder_BuildsDarkMetallicAmsRadarAndArticulatedBattleFists()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_hands_ams_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasHandsAndAmsBuilder.BuildHandsAndAms(tempDir, updateParentFiles: false);
            Assert.True(File.Exists(rep.AmsPath));
            Assert.True(File.Exists(rep.LeftHandPath));
            Assert.True(File.Exists(rep.RightHandPath));
            Assert.Equal(3, rep.NewTextureFilesGenerated);
            Assert.True(rep.AmsElements >= 35);
            Assert.True(rep.AmsRadarElements >= 6);
            Assert.True(rep.HandElementsPerSide >= 85);

            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string tex in new[]
            {
                "atlas_hand_dark_armor.png",
                "atlas_hand_knuckle_steel.png",
                "atlas_ams_dark_steel.png"
            })
            {
                string p = Path.Combine(rep.TexturesDirectory, tex);
                Assert.True(File.Exists(p), $"Expected dark Atlas texture {tex}");
                byte[] bytes = File.ReadAllBytes(p);
                Assert.True(bytes.Length > 4096);
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }

            var amsDoc   = TdcadParser.Parse(File.ReadAllText(rep.AmsPath), rep.AmsPath);
            var leftDoc  = TdcadParser.Parse(File.ReadAllText(rep.LeftHandPath), rep.LeftHandPath);
            var rightDoc = TdcadParser.Parse(File.ReadAllText(rep.RightHandPath), rep.RightHandPath);
            Assert.Empty(amsDoc.Diagnostics);
            Assert.Empty(leftDoc.Diagnostics);
            Assert.Empty(rightDoc.Diagnostics);
            Assert.True(amsDoc.Submodels.ContainsKey("atlas_ams_radar"));

            var amsScene   = SceneBuilder.Build(amsDoc);
            var leftScene  = SceneBuilder.Build(leftDoc);
            var rightScene = SceneBuilder.Build(rightDoc);
            Assert.True(amsScene.Triangles.Count > 1_200, $"Expected high-res AMS (>1200 tris), got {amsScene.Triangles.Count}");
            Assert.True(leftScene.Triangles.Count > 1_900, $"Expected high-res LHand (>1900 tris), got {leftScene.Triangles.Count}");
            Assert.True(rightScene.Triangles.Count > 1_900, $"Expected high-res RHand (>1900 tris), got {rightScene.Triangles.Count}");

            // Verify darker metallic hand/AMS textures and articulation markers
            Assert.Contains(amsScene.Points, p => p.Name == "ams_radar_pivot");
            Assert.Contains(amsScene.Points, p => p.Name == "ams_battery_muzzle");
            Assert.Contains(leftScene.Points, p => p.Name == "wrist_attach_pivot");
            Assert.Contains(leftScene.Points, p => p.Name == "knuckle_impact_crest");
            Assert.Equal("textures/atlas_ams_dark_steel.png", amsScene.Materials["am_dark"].TexturePath);
            Assert.Equal("textures/atlas_hand_dark_armor.png", leftScene.Materials["af_dark"].TexturePath);
            Assert.Equal("textures/atlas_hand_knuckle_steel.png", leftScene.Materials["af_knuckle"].TexturePath);

            // Verify OpenHand extends fingers noticeably further forward (+Z) than ClenchedFist
            string openPath = Path.Combine(tempDir, "AtlasMW4-LHand_OpenTest.tdcad");
            AtlasHandsAndAmsBuilder.WritePosedHand(openPath, isLeft: true, AtlasHandFingerPose.OpenHand);
            var openDoc = TdcadParser.Parse(File.ReadAllText(openPath), openPath);
            Assert.Empty(openDoc.Diagnostics);
            var openScene = SceneBuilder.Build(openDoc);
            Assert.True(openScene.TotalBounds.Max.Z > leftScene.TotalBounds.Max.Z + 0.35,
                $"OpenHand should extend farther in +Z ({openScene.TotalBounds.Max.Z:0.00}) than ClenchedFist ({leftScene.TotalBounds.Max.Z:0.00})");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasMechRig_EvaluatesFullKinematicChainGroundSnapsAndExportsHeroPose()
    {
        var heroState = Tdcad.Core.FilmStudio.AtlasMechRig.Evaluate(Tdcad.Core.FilmStudio.AtlasMechPose.ConceptArtHero, groundY: 0.0);
        Assert.InRange(heroState.LowestFootSoleY, -0.002, 0.002);

        // Verify exact 0.000 m world joint continuity across all articulated kinematic links
        var leftKneeFromHip   = heroState.LeftUpperLeg.TransformPoint(new Tdcad.Core.Math.Vec3(AtlasUpperLegBuilder.FemurLateralOffset, -AtlasUpperLegBuilder.HipToKneeDropY, 0.0));
        var leftKneeFromShin  = heroState.LeftLowerLeg.TransformPoint(AtlasLowerLegBuilder.KneePivotLocal);
        Assert.True((leftKneeFromHip - leftKneeFromShin).Length < 0.002, $"Left knee split: {leftKneeFromHip} vs {leftKneeFromShin}");

        var rightKneeFromHip  = heroState.RightUpperLeg.TransformPoint(new Tdcad.Core.Math.Vec3(-AtlasUpperLegBuilder.FemurLateralOffset, -AtlasUpperLegBuilder.HipToKneeDropY, 0.0));
        var rightKneeFromShin = heroState.RightLowerLeg.TransformPoint(AtlasLowerLegBuilder.KneePivotLocal);
        Assert.True((rightKneeFromHip - rightKneeFromShin).Length < 0.002, $"Right knee split: {rightKneeFromHip} vs {rightKneeFromShin}");

        var leftAnkleFromShin = heroState.LeftLowerLeg.TransformPoint(Tdcad.Core.Math.Vec3.Zero);
        var leftAnkleFromFoot = heroState.LeftFoot.TransformPoint(new Tdcad.Core.Math.Vec3(1.125, 0.12, -1.22));
        Assert.True((leftAnkleFromShin - leftAnkleFromFoot).Length < 0.002, $"Left ankle split: {leftAnkleFromShin} vs {leftAnkleFromFoot}");

        var leftElbowFromArm  = heroState.LeftUpperArm.TransformPoint(new Tdcad.Core.Math.Vec3(0.0913, -AtlasArmBuilder.UpperArmElbowDropY, 0.0));
        var leftElbowFromFore = heroState.LeftLowerArm.TransformPoint(new Tdcad.Core.Math.Vec3(0.0, -1.05, 0.22));
        Assert.True((leftElbowFromArm - leftElbowFromFore).Length < 0.002, $"Left elbow split: {leftElbowFromArm} vs {leftElbowFromFore}");

        var leftWristFromFore = heroState.LeftLowerArm.TransformPoint(new Tdcad.Core.Math.Vec3(0.0, -1.18, 3.28));
        var leftWristFromHand = heroState.LeftHand.TransformPoint(Tdcad.Core.Math.Vec3.Zero);
        Assert.True((leftWristFromFore - leftWristFromHand).Length < 0.002, $"Left wrist split: {leftWristFromFore} vs {leftWristFromHand}");

        // Verify world weapon muzzles sit at realistic combat height on the 17.8 m BattleMech
        Assert.InRange(heroState.Ac20MuzzleWorld.Y, 9.5, 13.5);
        Assert.InRange(heroState.Lrm10LeftMuzzleWorld.Y, 12.0, 15.5);
        Assert.InRange(heroState.LeftLaserMuzzleWorld.Y, 6.0, 12.0);

        // Verify Euler round-trip & clean zero-diagnostic Hero Pose export
        var euler = Tdcad.Core.FilmStudio.AtlasMechRig.ExtractEulerDegZYX(heroState.LeftUpperLeg);
        var rebuilt = Tdcad.Core.Math.Mat4.FromEulerDeg(euler);
        var testVec = new Tdcad.Core.Math.Vec3(1.0, -2.0, 0.5);
        Assert.True((heroState.LeftUpperLeg.TransformDirection(testVec) - rebuilt.TransformDirection(testVec)).Length < 0.001);

        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_rig_{Guid.NewGuid():N}");
        try
        {
            string heroPath = Tdcad.Core.FilmStudio.AtlasMechRig.ExportPosedAtlasAssembly(
                tempDir,
                Tdcad.Core.FilmStudio.AtlasMechPose.ConceptArtHero);
            Assert.True(File.Exists(heroPath));
            Assert.True(File.Exists(Path.Combine(tempDir, "AtlasMW4-LShoulder_Rigged.tdcad")));
            Assert.True(File.Exists(Path.Combine(tempDir, "AtlasMW4-RShoulder_Rigged.tdcad")));

            var heroDoc = TdcadParser.Parse(File.ReadAllText(heroPath), heroPath);
            Assert.Empty(heroDoc.Diagnostics);
            Assert.Equal(16, heroDoc.Lines.Select(l => l.Element).OfType<RefElement>().Count());
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void VigilantFrigate_ConvertsWithZeroMissingPartsAndValidBounds()
    {
        string? wsRoot = FindWorkspaceRoot();
        Assert.NotNull(wsRoot);

        string vigilantDir = Path.Combine(wsRoot!, "models", "Starships", "Vigilant Class Frigate");
        string ldrPath = Path.Combine(vigilantDir, "Vigilant.ldr");
        string tdcadPath = Path.Combine(vigilantDir, "Vigilant.tdcad");
        Assert.True(File.Exists(ldrPath), $"Missing {ldrPath}");
        Assert.True(File.Exists(tdcadPath), $"Missing {tdcadPath}");

        var opts = new LDrawImportOptions
        {
            LDrawLibraryRoot = Path.Combine(wsRoot!, "ldraw"),
            LduToMeters = 0.10,
            StripLegoStuds = true,
            WeldInternalFaces = true,
            ModernizeSciFiMaterials = true
        };

        var (src, _, rep) = LDrawConverter.ConvertModelToTdcad(ldrPath, opts);
        Assert.Empty(rep.MissingParts);

        Assert.Equal(28, rep.PartInstances.Count(p => p.PartName.Equals("X978.DAT", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(4, rep.PartInstances.Count(p => p.PartName.Equals("clickit3.dat", StringComparison.OrdinalIgnoreCase)));

        var parsed = TdcadParser.Parse(src);
        Assert.Empty(parsed.Diagnostics);
        Assert.True(SceneBuilder.Build(parsed).Triangles.Count > 1000);

        Assert.InRange(rep.BoundsMeters.Size.X, 20.0, 24.0);
        Assert.InRange(rep.BoundsMeters.Size.Y, 18.0, 22.0);
        Assert.InRange(rep.BoundsMeters.Size.Z, 80.0, 85.0);

        var diskDoc = TdcadParser.Parse(File.ReadAllText(tdcadPath), tdcadPath);
        Assert.Empty(diskDoc.Diagnostics);
        Assert.Equal(3, diskDoc.Lines.Select(l => l.Element).OfType<RefElement>().Count());
    }

    [Theory]
    [InlineData("Dauntless Class Destroyer", "Dauntless.ldr", "Dauntless.tdcad", 6)]
    [InlineData("Atlas Class Carrier", "Atlas.ldr", "Atlas.tdcad", 7)]
    [InlineData("Alexandrovna Class Corvette", "Alexandrovna.ldr", "Alexandrovna.tdcad", 3)]
    [InlineData("Petrov Class Frigate", "Petrov.ldr", "Petrov.tdcad", 7)]
    public void ImportedStarship_ConvertsWithZeroMissingPartsAndPreservedSubmodelRefs(
        string folderName,
        string ldrFile,
        string tdcadFile,
        int expectedRootRefs)
    {
        string? wsRoot = FindWorkspaceRoot();
        Assert.NotNull(wsRoot);

        string shipDir = Path.Combine(wsRoot!, "models", "Starships", folderName);
        string ldrPath = Path.Combine(shipDir, ldrFile);
        string tdcadPath = Path.Combine(shipDir, tdcadFile);
        Assert.True(File.Exists(ldrPath), $"Missing {ldrPath}");
        Assert.True(File.Exists(tdcadPath), $"Missing {tdcadPath}");

        var opts = new LDrawImportOptions
        {
            LDrawLibraryRoot = Path.Combine(wsRoot!, "ldraw"),
            LduToMeters = 0.10,
            StripLegoStuds = true,
            WeldInternalFaces = true,
            ModernizeSciFiMaterials = true
        };

        var (src, _, rep) = LDrawConverter.ConvertModelToTdcad(ldrPath, opts);
        Assert.Empty(rep.MissingParts);

        var parsed = TdcadParser.Parse(src);
        Assert.Empty(parsed.Diagnostics);
        Assert.True(SceneBuilder.Build(parsed).Triangles.Count > 500);

        var diskDoc = TdcadParser.Parse(File.ReadAllText(tdcadPath), tdcadPath);
        Assert.Empty(diskDoc.Diagnostics);
        var refs = diskDoc.Lines.Select(l => l.Element).OfType<RefElement>().Where(r => !r.IsInlineSubmodel).ToList();
        Assert.Equal(expectedRootRefs, refs.Count);
        Assert.All(refs, r => Assert.EndsWith(".tdcad", r.Target, StringComparison.OrdinalIgnoreCase));
        Assert.True(SceneBuilder.Build(diskDoc).Triangles.Count > 500);
    }

    [Fact]
    public void AtlasCarrierBuilder_BuildsModularAvengerFactionCarrierWithOpeningHangarDoors()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_carrier_{Guid.NewGuid():N}");
        try
        {
            var rep = AtlasCarrierBuilder.BuildStandaloneCarrier(tempDir);
            Assert.True(File.Exists(rep.CarrierPath));
            Assert.True(File.Exists(rep.HalfOpenCarrierPath));
            Assert.True(File.Exists(rep.ClosedCarrierPath));
            Assert.Equal(3, rep.HangarBayCount);
            Assert.Equal(34, rep.TotalDoorSlats);
            Assert.Equal(6, rep.NacelleCount);
            Assert.Equal(10, rep.SubmodelFiles.Count);

            foreach (string tex in new[] { "atlas_flight_deck.png", "atlas_hangar_door.png", "atlas_squadron_roundel.png", "engine_casing_industrial.png", "hull_top_armor_sage.png", "bridge_viewport_glow.png" })
                Assert.True(File.Exists(Path.Combine(rep.TexturesDirectory, tex)), $"Missing texture {tex}");

            foreach (string sub in rep.SubmodelFiles)
            {
                string subPath = Path.Combine(tempDir, sub);
                Assert.True(File.Exists(subPath), $"Missing submodel {sub}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(subPath), subPath);
                Assert.Empty(subDoc.Diagnostics);
            }

            var openDoc = TdcadParser.Parse(File.ReadAllText(rep.CarrierPath), rep.CarrierPath);
            Assert.Empty(openDoc.Diagnostics);
            var openRefs = openDoc.Lines.Select(l => l.Element).OfType<RefElement>().Where(r => !r.IsInlineSubmodel).ToList();
            Assert.Equal(40, openRefs.Count);
            Assert.Equal(34, openRefs.Count(r => r.Target.Contains("Slat", StringComparison.OrdinalIgnoreCase)));
            Assert.Equal(3, openRefs.Count(r => r.Target.Contains("LeadSlat", StringComparison.OrdinalIgnoreCase)));

            var openScene = SceneBuilder.Build(openDoc);
            Assert.True(openScene.Triangles.Count > 5000);
            Assert.InRange(openScene.TotalBounds.Size.Z, 154.0, 159.0);
            Assert.InRange(openScene.TotalBounds.Size.X, 75.0, 82.0);
            Assert.InRange(openScene.TotalBounds.Size.Y, 39.5, 41.5);

            var halfDoc = TdcadParser.Parse(File.ReadAllText(rep.HalfOpenCarrierPath), rep.HalfOpenCarrierPath);
            Assert.Empty(halfDoc.Diagnostics);
            var halfScene = SceneBuilder.Build(halfDoc);
            Assert.InRange(halfScene.TotalBounds.Size.Y, 39.5, 41.5);

            var closedDoc = TdcadParser.Parse(File.ReadAllText(rep.ClosedCarrierPath), rep.ClosedCarrierPath);
            Assert.Empty(closedDoc.Diagnostics);
            var closedRefs = closedDoc.Lines.Select(l => l.Element).OfType<RefElement>().Where(r => !r.IsInlineSubmodel).ToList();
            Assert.Equal(34, closedRefs.Count(r => r.Target.Contains("Slat", StringComparison.OrdinalIgnoreCase)));
            // All closed slats sit at positive bay slope (~14.1 deg Bow, ~15.1 deg Wing)
            Assert.All(closedRefs.Where(r => r.Target.Contains("Slat", StringComparison.OrdinalIgnoreCase)),
                r => Assert.InRange(r.RotationDeg.X, 13.5, 16.0));

            var closedScene = SceneBuilder.Build(closedDoc);
            Assert.True(closedScene.Triangles.Count > 5000);
            Assert.InRange(closedScene.TotalBounds.Size.Z, 154.0, 159.0);
            // Garage doors stay strictly inside hull bounds across open, half-open, and closed poses!
            Assert.Equal(openScene.TotalBounds.Size.Y, closedScene.TotalBounds.Size.Y, 3);
            Assert.Equal(openScene.TotalBounds.Size.Y, halfScene.TotalBounds.Size.Y, 3);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AtlasCarrierRig_GarageDoorTracksStayContinuousAndInsideHullBounds()
    {
        // Verify C1 track continuity at every segment junction for Bow & Wing tracks
        foreach (var track in new[] { AtlasCarrierRig.BowBayTrack, AtlasCarrierRig.PortWingBayTrack, AtlasCarrierRig.StarboardWingBayTrack })
        {
            foreach (double boundary in new[] { track.S_BStart, track.S_CStart, track.S_DStart, track.S_EStart })
            {
                var before = track.EvaluatePoseAtArcLength(boundary - 1e-6);
                var after = track.EvaluatePoseAtArcLength(boundary + 1e-6);
                Assert.True((before.Position - after.Position).Length < 1e-3, $"{track.Name} discontinuity at s={boundary}");
                Assert.InRange(System.Math.Abs(before.PitchDeg - after.PitchDeg), 0.0, 0.25);
            }
        }

        // Sweep openFraction01 and verify every retracted slat corner stays strictly inside hull & wing sponson bounds
        static double EvalHullXBot(double z) => 7.2 + 2.0 * ((z - 20.0) / 14.5);
        static double EvalHullXDeck(double z) => 7.4 + 3.4 * ((z - 20.0) / 14.5);

        foreach (double open01 in new[] { 0.0, 0.25, 0.5, 0.75, 1.0 })
        {
            foreach (var pose in AtlasCarrierRig.BowBayTrack.EvaluateSlats(open01))
            {
                foreach (Vec3 corner in AtlasCarrierRig.BowBayTrack.EvaluateSlatBoundsCorners(pose))
                {
                    Assert.True(corner.Y <= 8.20, $"Bow slat exceeded roof height at open={open01}: Y={corner.Y}");
                    Assert.True(corner.Y >= -4.80, $"Bow slat penetrated belly at open={open01}: Y={corner.Y}");
                    if (corner.Z <= 34.45)
                    {
                        Assert.True(corner.Z >= 20.5, $"Bow slat reached midship waist pinch at open={open01}: Z={corner.Z}");
                        double minHullHalfX = System.Math.Min(EvalHullXBot(corner.Z), EvalHullXDeck(corner.Z));
                        Assert.True(System.Math.Abs(corner.X) < minHullHalfX, $"Bow slat clipped hull wall at Z={corner.Z}: |X|={System.Math.Abs(corner.X)} >= {minHullHalfX}");
                    }
                }
            }

            foreach (var wingTrack in new[] { AtlasCarrierRig.PortWingBayTrack, AtlasCarrierRig.StarboardWingBayTrack })
            {
                foreach (var pose in wingTrack.EvaluateSlats(open01))
                {
                    foreach (Vec3 corner in wingTrack.EvaluateSlatBoundsCorners(pose))
                    {
                        double zLocal = corner.Z + 39.0; // relative to wing mount Z = -39.0
                        Assert.True(corner.Y <= 8.30, $"{wingTrack.Name} slat exceeded roof at open={open01}: Y={corner.Y}");
                        Assert.True(corner.Y >= -3.80, $"{wingTrack.Name} slat pierced belly at open={open01}: Y={corner.Y}");
                        Assert.True(zLocal >= -17.30, $"{wingTrack.Name} slat poked out aft wing wall at open={open01}: zLocal={zLocal}");
                    }
                }
            }
        }

        // Verify Film Studio rig loader & per-frame draw calls
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_atlas_rig_{Guid.NewGuid():N}");
        try
        {
            var lib = new FilmAssetLibrary(tempDir);
            AtlasCarrierRig.LoadAssets(lib);
            Assert.True(lib.Assets.ContainsKey(AtlasCarrierRig.AssetStaticHull));
            Assert.True(lib.Assets.ContainsKey(AtlasCarrierRig.AssetBowSlat));
            Assert.True(lib.Assets.ContainsKey(AtlasCarrierRig.AssetBowLeadSlat));
            Assert.True(lib.Assets.ContainsKey(AtlasCarrierRig.AssetWingSlat));
            Assert.True(lib.Assets.ContainsKey(AtlasCarrierRig.AssetWingLeadSlat));

            var actor = new AtlasCarrierActorState { BowDoorOpen01 = 0.5, PortWingDoorOpen01 = 0.75, StarboardWingDoorOpen01 = 0.25 };
            var calls = new List<MeshDrawCall>();
            AtlasCarrierRig.EmitActorDrawCalls(actor, calls);
            Assert.Equal(1 + AtlasCarrierRig.TotalSlatCount, calls.Count);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AircraftMinifigConversions_ResolveCustomAndExtrapolatedPartsAndBuildCleanly()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string ldrawDir = Path.Combine(root, "ldraw");
        string aircraftDir = Path.Combine(root, "models", "Aerospace", "Fighters");
        Assert.True(File.Exists(Path.Combine(ldrawDir, "parts", "10034.dat")));

        // Verify Stingray.dat converts cleanly at 0.01875 minifig scale using extrapolated 10034.dat with zero missing parts
        var opts = new LDrawImportOptions
        {
            LDrawLibraryRoot = ldrawDir,
            LduToMeters = ScaleConversionRules.MinifigLduToMeters,
            StripLegoStuds = true,
            WeldInternalFaces = true,
            ModernizeSciFiMaterials = true
        };
        var (stingraySrc, _, stingrayRep) = LDrawConverter.ConvertModelToTdcad(
            Path.Combine(aircraftDir, "Stingray", "Stingray.dat"), opts);
        Assert.Empty(stingrayRep.MissingParts);
        var stingrayDoc = TdcadParser.Parse(stingraySrc);
        Assert.Empty(stingrayDoc.Diagnostics);
        var stingrayScene = SceneBuilder.Build(stingrayDoc);
        Assert.True(stingrayScene.Triangles.Count > 200);

        // Verify all 13 newly converted aircraft roots parse and build cleanly on disk
        string[] aircraftTdcads =
        [
            "Cheetah/Cheetah.tdcad",
            "Corsair/Corsair.tdcad",
            "F-11 Heavy Fighter - Stuka/Stuka.tdcad",
            "F-12 Fighter - Vampire/Vampire.tdcad",
            "F-12 Fighter - Vampire/Vampire_A.tdcad",
            "F-9 Carrier Fighter - Valkyrie/Valkyrie.tdcad",
            "F-9 Carrier Fighter - Valkyrie/Valkyrie with Landing Gear down.tdcad",
            "Sabutai/Sabutai.tdcad",
            "Sholagar/Sholagar.tdcad",
            "Sparrowhawk/Sparrowhawk.tdcad",
            "Stingray/Stingray.tdcad",
            "Yak-163 Fighter - Supercobra/Yak163.tdcad",
            "Yak-163 Fighter - Supercobra/Yak163_A.tdcad"
        ];
        foreach (string rel in aircraftTdcads)
        {
            string fullPath = Path.Combine(aircraftDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"Missing converted aircraft file: {fullPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(fullPath), fullPath);
            Assert.Empty(doc.Diagnostics);
            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 200, $"Expected built triangles for {rel}");
        }
    }

    [Fact]
    public void ClanWeaponBuilder_AndSabutaiBuilder_ProduceReusableWeaponsVariantsAndRig()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"tdcad_sabutai_mod_{Guid.NewGuid():N}");
        string weaponsDir = Path.Combine(tempRoot, "Weapons");
        string sabutaiDir = Path.Combine(tempRoot, "Aerospace", "Fighters", "Sabutai");
        try
        {
            var wRep = ClanWeaponBuilder.BuildAllWeapons(weaponsDir);
            Assert.Equal(5, wRep.WeaponFiles.Count);
            Assert.Equal(4, wRep.TextureFilesGenerated);
            foreach (string wf in wRep.WeaponFiles)
            {
                string wPath = Path.Combine(weaponsDir, wf);
                Assert.True(File.Exists(wPath), $"Missing weapon {wf}");
                var wDoc = TdcadParser.Parse(File.ReadAllText(wPath), wPath);
                Assert.Empty(wDoc.Diagnostics);
                var wScene = SceneBuilder.Build(wDoc);
                Assert.True(wScene.Triangles.Count > 100);
                Assert.NotEmpty(wScene.Points);
            }

            var sRep = SabutaiBuilder.BuildModernizedSabutai(sabutaiDir, weaponsDir);
            Assert.Equal(8, sRep.SubmodelFiles.Count);
            Assert.Equal(3, sRep.VariantPaths.Count);

            // Verify all 5 root configurations (Flight, Landed, ClanTeal, JadeFalcon, Stealth) parse cleanly with distinct liveries
            string[] allRoots = [sRep.FlightPath, sRep.LandedPath, .. sRep.VariantPaths];
            var seenHullTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rootPath in allRoots)
            {
                Assert.True(File.Exists(rootPath), $"Missing root variant {rootPath}");
                var doc = TdcadParser.Parse(File.ReadAllText(rootPath), rootPath);
                Assert.Empty(doc.Diagnostics);
                var scene = SceneBuilder.Build(doc);
                Assert.True(scene.Triangles.Count > 2500);
                Assert.Contains(scene.Points, pt => pt.Name == "sabutai_exhaust_L");
                Assert.Contains(scene.Points, pt => pt.Name == "weapon_muzzle");
                Assert.Contains(scene.Points, pt => pt.Name == "ordnance_tail");
                seenHullTextures.Add(scene.Materials["sb_hull_skin"].TexturePath!);

                // Verify cross-directory weapon textures resolved to absolute existing PNG paths in temp weaponsDir/textures
                Assert.True(Path.IsPathRooted(scene.Materials["wp_bomb_tex"].TexturePath));
                Assert.True(File.Exists(scene.Materials["wp_bomb_tex"].TexturePath));

                // Verify ventral stabilizer fins anchor solidly into the lower-aft fuselage flanks in EVERY variant
                var rootRefs = doc.Lines.Select(l => l.Element).OfType<RefElement>().ToList();
                var finRefs = rootRefs.Where(r => r.Target.Contains("VentralFin", StringComparison.OrdinalIgnoreCase)).ToList();
                Assert.Equal(2, finRefs.Count);
                Assert.All(finRefs, fr =>
                {
                    Assert.InRange(System.Math.Abs(fr.Position.X), 0.55, 0.90);
                    Assert.InRange(fr.Position.Z, -4.50, -2.50);
                });
            }
            Assert.Equal(4, seenHullTextures.Count);

            // Verify landed configuration opens canopy, folds ventral fins upward, and rests gear level at Y = -1.90 m
            var landedDoc = TdcadParser.Parse(File.ReadAllText(sRep.LandedPath), sRep.LandedPath);
            var landedRefs = landedDoc.Lines.Select(l => l.Element).OfType<RefElement>().ToList();
            Assert.Equal(20, landedRefs.Count);
            Assert.Contains(landedRefs, r => r.Target == SabutaiBuilder.CanopySubmodelFileName && System.Math.Abs(r.RotationDeg.X + 46.0) < 0.01);
            Assert.Contains(landedRefs, r => r.Target == SabutaiBuilder.VentralFinLeftFileName && System.Math.Abs(r.RotationDeg.Z - 96.0) < 0.01);
            Assert.Contains(landedRefs, r => r.Target == SabutaiBuilder.NoseGearSubmodelFileName && System.Math.Abs(r.RotationDeg.X) < 0.01);

            // Verify SabutaiFighterRig asset loader & dynamic draw calls
            var rig = new SabutaiFighterRig(sabutaiDir, weaponsDir);
            var pose = new SabutaiRigPose { CanopyOpen01 = 1.0, VentralFinFold01 = 1.0, GearDeploy01 = 1.0 };
            pose.OrdnanceMounted[0] = false; // drop 1 missile
            var calls = new List<MeshDrawCall>();
            SabutaiFighterRig.EmitDrawCalls(pose, calls);
            Assert.Equal(19, calls.Count); // 1 fuselage + 2 wings + 1 canopy + 2 ventral fins + 3 gear + 5 fixed weapons + 5 remaining ordnance
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void InnerSphereWeaponBuilder_AndSparrowhawkBuilder_ProduceAerodynamicSledGearAndPiranhaMissiles()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"tdcad_sparrowhawk_mod_{Guid.NewGuid():N}");
        string weaponsDir = Path.Combine(tempRoot, "Weapons");
        string piranhaDir = Path.Combine(tempRoot, "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter");
        string sparrowhawkDir = Path.Combine(tempRoot, "Aerospace", "Fighters", "Sparrowhawk");
        try
        {
            // Seed a local Piranha Hound missile + texture in the isolated temp tree so sibling REF resolution is 100% self-contained
            Directory.CreateDirectory(Path.Combine(piranhaDir, "textures"));
            IndustrialTextureGenerator.WriteRgbaPng(Path.Combine(piranhaDir, "textures", "hound_test.png"), 4, 4, new byte[4 * 4 * 4]);
            File.WriteAllText(Path.Combine(piranhaDir, SparrowhawkBuilder.PiranhaHoundFileName), """
                UNIT meters
                MAT hd_body_obsidian COLOR #F5F5FA ROUGH 0.42 METAL 0.48 TEXTURE "textures/hound_test.png"
                LAYER piranha_hound
                CYL hd_body_obsidian POS 0 0 -0.45 RAD 0.14 LEN 2.50 SEG 12 ROT 90 0 0 LAYER piranha_hound
                PT hound_exhaust 0 0 -1.75 LAYER piranha_hound
                """);

            var wRep = InnerSphereWeaponBuilder.BuildAllWeapons(weaponsDir);
            Assert.Equal(2, wRep.WeaponFiles.Count);
            Assert.Equal(1, wRep.TextureFilesGenerated);
            foreach (string wf in wRep.WeaponFiles)
            {
                string wPath = Path.Combine(weaponsDir, wf);
                Assert.True(File.Exists(wPath), $"Missing IS weapon {wf}");
                var wDoc = TdcadParser.Parse(File.ReadAllText(wPath), wPath);
                Assert.Empty(wDoc.Diagnostics);
                var wScene = SceneBuilder.Build(wDoc);
                Assert.True(wScene.Triangles.Count > 100);
                Assert.Contains(wScene.Points, pt => pt.Name == "weapon_muzzle");
                Assert.True(Path.IsPathRooted(wScene.Materials["wp_is_laser_metal"].TexturePath) ||
                            File.Exists(Path.Combine(weaponsDir, wScene.Materials["wp_is_laser_metal"].TexturePath!)));
            }

            var sRep = SparrowhawkBuilder.BuildModernizedSparrowhawk(sparrowhawkDir, weaponsDir);
            Assert.Equal(6, sRep.SubmodelFiles.Count);
            Assert.Equal(9, sRep.TextureFilesGenerated);

            // Both Flight (16 REFs) & Landed (18 REFs) must parse, build with metallic/checkerboard textures & cross-dir REFs
            var flightDoc = TdcadParser.Parse(File.ReadAllText(sRep.FlightPath), sRep.FlightPath);
            Assert.Empty(flightDoc.Diagnostics);
            var flightScene = SceneBuilder.Build(flightDoc);
            Assert.True(flightScene.Triangles.Count > 2500);
            Assert.Contains(flightScene.Points, pt => pt.Name == "sparrowhawk_exhaust_L");
            Assert.Contains(flightScene.Points, pt => pt.Name == "weapon_muzzle");
            Assert.Contains(flightScene.Points, pt => pt.Name == "hound_exhaust");
            Assert.True(flightScene.Materials["sp_boom_skin"].Metallic >= 0.80f);
            Assert.True(Path.IsPathRooted(flightScene.Materials["wp_is_laser_metal"].TexturePath));
            Assert.True(File.Exists(flightScene.Materials["wp_is_laser_metal"].TexturePath));
            Assert.True(Path.IsPathRooted(flightScene.Materials["hd_body_obsidian"].TexturePath));
            Assert.True(File.Exists(flightScene.Materials["hd_body_obsidian"].TexturePath));

            var landedDoc = TdcadParser.Parse(File.ReadAllText(sRep.LandedPath), sRep.LandedPath);
            Assert.Empty(landedDoc.Diagnostics);
            var landedScene = SceneBuilder.Build(landedDoc);
            Assert.True(landedScene.TotalBounds.Min.Y < flightScene.TotalBounds.Min.Y - 0.50);
            Assert.InRange(landedScene.TotalBounds.Min.Y, -2.06, -1.98);

            var landedRefs = landedDoc.Lines.Select(l => l.Element).OfType<RefElement>().ToList();
            Assert.Equal(18, landedRefs.Count);
            Assert.Contains(landedRefs, r => r.Target == SparrowhawkBuilder.CanopySubmodelFileName && System.Math.Abs(r.RotationDeg.X + 46.0) < 0.01);
            Assert.Equal(2, landedRefs.Count(r => r.Target == SparrowhawkBuilder.SledGearSubmodelFileName));
            Assert.Equal(4, landedRefs.Count(r => r.Target.EndsWith(SparrowhawkBuilder.PiranhaHoundFileName, StringComparison.OrdinalIgnoreCase)));

            // Verify 5-wheel inline sled geometry contains 5 distinct wheel centers in a row
            string sledPath = Path.Combine(sparrowhawkDir, SparrowhawkBuilder.SledGearSubmodelFileName);
            var sledDoc = TdcadParser.Parse(File.ReadAllText(sledPath), sledPath);
            int sledTires = sledDoc.Lines.Select(l => l.Element).OfType<CylElement>().Count(c => c.Material == "sp_tire_rubber");
            Assert.Equal(5, sledTires);

            // Verify SparrowhawkFighterRig asset loader & dynamic draw calls
            var rig = new SparrowhawkFighterRig(sparrowhawkDir, weaponsDir, piranhaDir);
            var pose = new SparrowhawkRigPose { CanopyOpen01 = 1.0, SledGearDeploy01 = 1.0 };
            pose.HoundMounted[0] = false; // drop 1 Piranha Hound missile
            var calls = new List<MeshDrawCall>();
            SparrowhawkFighterRig.EmitDrawCalls(pose, calls);
            Assert.Equal(17, calls.Count); // 1 fuselage + 2 wings + 1 canopy + 4 bay doors + 2 sled gear + 4 IS lasers + 3 remaining Hounds
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void LDrawConverter_HollowInterior_RemovesOccludedInnerGeometryWhilePreservingExteriorShell()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_hollow_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string ldrPath = Path.Combine(tempDir, "hollow_test.ldr");
            File.WriteAllText(ldrPath, """
                0 Hollow Test Model
                0 Outer opaque closed shell (-100..100 LDU, Light Bluish Gray 71)
                4 71 -100 -100 -100  -100  100 -100   100  100 -100   100 -100 -100
                4 71 -100 -100  100   100 -100  100   100  100  100  -100  100  100
                4 71 -100 -100 -100   100 -100 -100   100 -100  100  -100 -100  100
                4 71 -100  100 -100  -100  100  100   100  100  100   100  100 -100
                4 71 -100 -100 -100  -100 -100  100  -100  100  100  -100  100 -100
                4 71  100 -100 -100   100  100 -100   100  100  100   100 -100  100
                0 Completely buried inner box (-40..40 LDU, Red 4)
                4 4 -40 -40 -40  -40  40 -40   40  40 -40   40 -40 -40
                4 4 -40 -40  40   40 -40  40   40  40  40  -40  40  40
                4 4 -40 -40 -40   40 -40 -40   40 -40  40  -40 -40  40
                4 4 -40  40 -40  -40  40  40   40  40  40   40  40 -40
                4 4 -40 -40 -40  -40 -40  40  -40  40  40  -40  40 -40
                4 4  40 -40 -40   40  40 -40   40  40  40   40 -40  40
                0 External fin protruding outside shell (+100..+140 LDU, Dark Bluish Gray 72)
                4 72 100 -20 -20  140 -20 0  140 20 0  100 20 -20
                """);

            string emptyLib = Path.Combine(tempDir, "ldraw");
            Directory.CreateDirectory(emptyLib);

            var fullOpts = new LDrawImportOptions
            {
                LDrawLibraryRoot = emptyLib,
                LduToMeters = 0.01,
                WeldInternalFaces = false,
                HollowInterior = false
            };
            var (fullSrc, _, fullRep) = LDrawConverter.ConvertModelToTdcad(ldrPath, fullOpts);
            Assert.Equal(13, fullRep.FinalFaces);
            Assert.Contains("MAT ld_red", fullSrc);

            var hollowOpts = new LDrawImportOptions
            {
                LDrawLibraryRoot = emptyLib,
                LduToMeters = 0.01,
                WeldInternalFaces = false,
                HollowInterior = true,
                HollowResolution = 512
            };
            var (hollowSrc, _, hollowRep) = LDrawConverter.ConvertModelToTdcad(ldrPath, hollowOpts);

            Assert.True(hollowRep.HollowedFacesRemoved >= 6, $"Expected >= 6 hollowed faces removed, got {hollowRep.HollowedFacesRemoved}");
            Assert.Equal(7, hollowRep.FinalFaces);
            Assert.DoesNotContain("MAT ld_red", hollowSrc);
            Assert.Contains("MAT ld_light_bluish_gray", hollowSrc);
            Assert.Contains("MAT ld_dark_bluish_gray", hollowSrc);
            Assert.InRange(hollowRep.BoundsMeters.Size.X, 2.39, 2.41);
            Assert.InRange(hollowRep.BoundsMeters.Size.Y, 1.99, 2.01);
            Assert.InRange(hollowRep.BoundsMeters.Size.Z, 1.99, 2.01);

            var parsed = TdcadParser.Parse(hollowSrc, Path.Combine(tempDir, "hollow_test.tdcad"));
            Assert.Empty(parsed.Diagnostics);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string? FindWorkspaceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tdcad.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }
}

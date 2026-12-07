using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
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

        string avengerPath = Path.Combine(wsRoot, "Models", "Avenger Class Battlecruiser", "Avenger.ldr");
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
        string avengerModern = Path.Combine(repoRoot, "Models", "Avenger Class Battlecruiser", "Avenger_Modernized.tdcad");
        string bridgeSub = Path.Combine(repoRoot, "Models", "Avenger Class Battlecruiser", AvengerBridgeBuilder.BridgeSubmodelFileName);
        string hellgunSub = Path.Combine(repoRoot, "Models", "Avenger Class Battlecruiser", AvengerHellgunBuilder.BarrelsFileName);
        string engineSub = Path.Combine(repoRoot, "Models", "Avenger Class Battlecruiser", AvengerEngineBuilder.EngineSubmodelFileName);
        string bottomSub = Path.Combine(repoRoot, "Models", "Avenger Class Battlecruiser", AvengerHullBottomBuilder.HullBottomSubmodelFileName);
        string topSub = Path.Combine(repoRoot, "Models", "Avenger Class Battlecruiser", AvengerHullTopBuilder.HullTopSubmodelFileName);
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
        string kirovDir = Path.Combine(repoRoot, "Models", "Kirov Class Destroyer");
        string kirovRoot = Path.Combine(kirovDir, "Kirov.tdcad");
        if (!File.Exists(kirovRoot)) return;

        var doc = TdcadParser.Parse(File.ReadAllText(kirovRoot), kirovRoot);
        Assert.Empty(doc.Diagnostics);

        // Root Kirov.tdcad preserves its two top-level sub-model REFs instead of inlining geometry
        var rootRefs = doc.Lines.Select(l => l.Element).OfType<RefElement>().ToList();
        Assert.Equal(2, rootRefs.Count);
        Assert.Contains(rootRefs, r => r.Target == "Kirov_rear.tdcad");
        Assert.Contains(rootRefs, r => r.Target == "Kirov_forehull.tdcad");

        // Nested Kirov_rear.tdcad preserves its 7 angled/flipped sub-model REFs
        string rearPath = Path.Combine(kirovDir, "Kirov_rear.tdcad");
        var rearDoc = TdcadParser.Parse(File.ReadAllText(rearPath), rearPath);
        Assert.Empty(rearDoc.Diagnostics);
        Assert.Equal(7, rearDoc.Lines.Select(l => l.Element).OfType<RefElement>().Count());

        // Full recursive SceneBuilder resolution produces the exact 37.40 W x 25.60 H x 98.00 L Kirov bounds!
        var scene = SceneBuilder.Build(doc);
        Assert.True(scene.TotalBounds.IsValid);
        Assert.InRange(scene.TotalBounds.Size.X, 37.3, 37.5);
        Assert.InRange(scene.TotalBounds.Size.Y, 25.5, 25.7);
        Assert.InRange(scene.TotalBounds.Size.Z, 97.9, 98.1);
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

using Tdcad.Core.FilmStudio;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;

namespace Tdcad.Core.Tests;

public sealed class FilmStudioTests
{
    private static string? FindAvengerModelDir()
    {
        var cur = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Starships", "Avenger Class Battlecruiser");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        return null;
    }

    [Fact]
    public void AvengerShowcaseDirector_ProducesAllRequiredVfxAndVariesBySeed()
    {
        string? modelDir = FindAvengerModelDir();
        if (modelDir is null) return;

        var assets = new FilmAssetLibrary(modelDir);
        AvengerShipRig.LoadAssets(assets);

        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetStaticHull));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetHellgunTurret));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetHellgunBarrels));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetMissile));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetPdTurretHead));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetPdBarrels));

        var cfgA = new FilmProjectConfig { DurationSeconds = 10.0, Fps = 20, Seed = 101, ModelBaseDirectory = modelDir };
        var cfgB = new FilmProjectConfig { DurationSeconds = 10.0, Fps = 20, Seed = 909, ModelBaseDirectory = modelDir };

        var dirA1 = FilmStudioRegistry.CreateDirector(cfgA, assets);
        var dirA2 = FilmStudioRegistry.CreateDirector(cfgA, assets);
        var dirB  = FilmStudioRegistry.CreateDirector(cfgB, assets);

        Assert.Equal(200, dirA1.Frames.Count);
        Assert.Equal(200, dirA1.AudioTelemetry.Count);

        // Determinism: identical seed yields identical camera & audio event count
        Assert.Equal(dirA1.AudioEvents.Count, dirA2.AudioEvents.Count);
        Assert.Equal(dirA1.Frames[100].Camera.Eye.X, dirA2.Frames[100].Camera.Eye.X, 6);

        // Seed randomization: different seeds vary flight/camera choreography
        Assert.True((dirA1.Frames[100].Camera.Eye - dirB.Frames[100].Camera.Eye).Length > 1.0);

        // Verify acceleration-driven engine pulse rate & glow variation (burn vs. deceleration!)
        float minAccel = dirA1.AudioTelemetry.Min(t => t.EngineAcceleration01);
        float maxAccel = dirA1.AudioTelemetry.Max(t => t.EngineAcceleration01);
        float minPulse = dirA1.AudioTelemetry.Min(t => t.EnginePulseRateHz);
        float maxPulse = dirA1.AudioTelemetry.Max(t => t.EnginePulseRateHz);
        Assert.True(maxAccel - minAccel > 0.5f, $"Expected clear acceleration/deceleration contrast, got {minAccel:0.00}..{maxAccel:0.00}");
        Assert.True(maxPulse > minPulse * 2.5f, $"Expected engine pulse rate to scale with acceleration, got {minPulse:0.0}..{maxPulse:0.0} Hz");

        // Verify all required weapon & VFX systems fire during the showcase
        Assert.Contains(dirA1.AudioEvents, e => e.Kind == FilmAudioEventKind.MissileBayDoorServo);
        Assert.Contains(dirA1.AudioEvents, e => e.Kind == FilmAudioEventKind.MissileLaunch);
        Assert.Contains(dirA1.AudioEvents, e => e.Kind == FilmAudioEventKind.PointDefenseShot);
        Assert.Contains(dirA1.AudioEvents, e => e.Kind == FilmAudioEventKind.HellgunShot);
        Assert.Contains(dirA1.AudioEvents, e => e.Kind == FilmAudioEventKind.SpinalMacCharge);
        Assert.Contains(dirA1.AudioEvents, e => e.Kind == FilmAudioEventKind.SpinalMacBlast);

        // Verify particles (blue engine + orange missiles), gauss lightning arcs, beams, and MAC shockwave rings
        Assert.Contains(dirA1.Frames, f => f.Particles.Any(p => p.B > 0.8f && p.R < 0.4f)); // Blue engine particles
        Assert.Contains(dirA1.Frames, f => f.Particles.Any(p => p.R > 0.9f && p.G > 0.25f && p.B < 0.2f)); // Orange missile particles
        Assert.Contains(dirA1.Frames, f => f.LightningArcs.Count > 4); // Hellgun & Spinal MAC gauss arcs
        Assert.Contains(dirA1.Frames, f => f.ShockRings.Count >= 3); // Heroic Spinal MAC blast shockwaves
    }

    [Fact]
    public void FilmAudioSynthesizer_SynthesizesNonSilentStereoPcmAndValidWav()
    {
        var telemetry = new List<FilmAudioTelemetry>
        {
            new(0.0, 0.5f, 0.2f, 4.0f, 0.8f, 0.0f, 0.0f, 0),
            new(1.0, 1.0f, 1.0f, 16.0f, 1.0f, -0.2f, 0.8f, 4),
            new(2.0, 0.4f, 0.1f, 3.0f, 0.7f, 0.2f, 0.0f, 0)
        };
        var events = new List<FilmAudioEvent>
        {
            new(0.2, FilmAudioEventKind.MissileLaunch, 0.9f, -0.4f, 1.0f, 0.5),
            new(0.5, FilmAudioEventKind.PointDefenseShot, 0.5f, 0.3f, 1.0f, 0.08),
            new(0.7, FilmAudioEventKind.HellgunShot, 0.8f, 0.1f, 1.0f, 0.16),
            new(0.8, FilmAudioEventKind.HellgunGaussCrackle, 0.5f, 0.1f, 1.0f, 0.12),
            new(1.0, FilmAudioEventKind.SpinalMacCharge, 1.0f, 0.0f, 1.0f, 0.5),
            new(1.5, FilmAudioEventKind.SpinalMacBlast, 1.0f, 0.0f, 1.0f, 0.5)
        };

        short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.0, telemetry, events, seed: 42);
        Assert.Equal(FilmAudioSynthesizer.SampleRate * 2 * 2, pcm.Length);
        int peak = pcm.Max(s => System.Math.Abs((int)s));
        Assert.True(peak > 12_000, $"Expected punchy synthesized waveform peak > 12000, got {peak}");

        string tmpWav = Path.Combine(Path.GetTempPath(), $"tdcad_audio_{Guid.NewGuid():N}.wav");
        try
        {
            FilmAudioSynthesizer.WriteWavFile(tmpWav, pcm);
            byte[] header = File.ReadAllBytes(tmpWav).Take(12).ToArray();
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(header, 0, 4));
            Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(header, 8, 4));
        }
        finally
        {
            if (File.Exists(tmpWav)) File.Delete(tmpWav);
        }
    }

    [Fact]
    public void ScaleConversionRules_CalibratesStarshipsAndFightersTo665mAvengerAnchor()
    {
        // Avenger canonical anchor: 1302 LDU -> 665.0 m
        Assert.Equal(665.0, ScaleConversionRules.LduToRealMeters(1302.0, ModelScaleClass.CapitalStarship), 6);
        Assert.Equal(665.0, 130.2 * ScaleConversionRules.StarshipCad010ToRealMeters, 6);

        // Alexandrovna Corvette (463.12 LDU) -> ~236.54 m
        double corvetteM = ScaleConversionRules.LduToRealMeters(463.12, ModelScaleClass.CapitalStarship);
        Assert.InRange(corvetteM, 236.0, 237.0);

        // F-09 Valkyrie fighter (586 LDU at minifig scale) -> ~10.99 m (~1/60th of Avenger!)
        double valkyrieM = ScaleConversionRules.LduToRealMeters(586.0, ModelScaleClass.MinifigAircraft);
        Assert.InRange(valkyrieM, 10.5, 11.5);

        // Custom known-length helper
        double customScale = ScaleConversionRules.ComputeLduToMetersForKnownLength(856.0, 16.5);
        Assert.Equal(16.5, 856.0 * customScale, 6);
    }

    [Fact]
    public void IndustrialTextureGenerator_CreatesThreeValidBattleDamageDecalPngs()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "tdcad_dmg_tex_" + Guid.NewGuid().ToString("N"));
        try
        {
            IndustrialTextureGenerator.GenerateBattleDamageDecalTextures(tempDir);
            string[] expected = ["damage_scorch_blast.png", "damage_armor_breach.png", "damage_slashed_burn.png"];
            byte[] pngSig = [137, 80, 78, 71, 13, 10, 26, 10];
            foreach (string f in expected)
            {
                string path = Path.Combine(tempDir, f);
                Assert.True(File.Exists(path), $"Expected damage decal {f}");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 4096, $"Decal {f} unexpectedly small ({bytes.Length} bytes)");
                Assert.Equal(pngSig, bytes.Take(8).ToArray());
            }
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AvengerDestructionSuite_AllNineModesProduceValidFractureDecalsSmokeAndAudio()
    {
        string? modelDir = FindAvengerModelDir();
        if (modelDir is null) return;

        var assets = new FilmAssetLibrary(modelDir);
        AvengerShipRig.LoadAssets(assets);
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetHullFwdHalf));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetHullAftHalf));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetBridgeCitadel));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetEngineNacelle));
        Assert.True(assets.Assets.ContainsKey(AvengerShipRig.AssetDebrisArmorSlab));

        string[] destructionIds =
        [
            "avenger_power_loss",
            "avenger_battle_damage",
            "avenger_hull_breach",
            "avenger_engines_sheared",
            "avenger_bridge_decapitation",
            "avenger_magazine_cookoff",
            "avenger_keel_snap",
            "avenger_reactor_breach",
            "avenger_destruction_reel"
        ];

        foreach (string id in destructionIds)
        {
            var cfg = new FilmProjectConfig { ScenarioId = id, DurationSeconds = 6.0, Fps = 15, Seed = 77, ModelBaseDirectory = modelDir };
            var dir = FilmStudioRegistry.CreateDirector(cfg, assets);
            Assert.Equal(90, dir.Frames.Count);
            Assert.NotEmpty(dir.AudioEvents);

            // Verify every mode synthesizes valid non-silent stereo audio
            short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(6.0, dir.AudioTelemetry, dir.AudioEvents, 77);
            Assert.True(pcm.Max(s => System.Math.Abs((int)s)) > 5_000, $"Mode {id} produced quiet/empty audio");
        }

        // Spot-check key signature features:
        // 1. Power loss darkens global emissive & albedo to blackout
        var pwrDir = FilmStudioRegistry.CreateDirector(new FilmProjectConfig { ScenarioId = "avenger_power_loss", DurationSeconds = 6.0, Fps = 15, Seed = 77, ModelBaseDirectory = modelDir }, assets);
        Assert.True(pwrDir.Frames[0].Meshes[0].GlobalEmissiveScale > 0.9f);
        Assert.True(pwrDir.Frames[^1].Meshes[0].GlobalEmissiveScale < 0.05f);
        Assert.True(pwrDir.Frames[^1].Meshes[0].GlobalAlbedoScale < 0.85f);
        Assert.Contains(pwrDir.AudioEvents, e => e.Kind == FilmAudioEventKind.PowerDownSpool);

        // 2. Full destruction reel emits decals, alpha-blended smoke, keel snap, and reactor breach detonation!
        var reelDir = FilmStudioRegistry.CreateDirector(new FilmProjectConfig { ScenarioId = "avenger_destruction_reel", DurationSeconds = 8.0, Fps = 15, Seed = 77, ModelBaseDirectory = modelDir }, assets);
        Assert.Contains(reelDir.Frames, f => f.Decals.Count >= 3);
        Assert.Contains(reelDir.Frames, f => f.Particles.Any(p => p.IsAlphaBlended));
        Assert.Contains(reelDir.AudioEvents, e => e.Kind == FilmAudioEventKind.MetalShearSnap);
        Assert.Contains(reelDir.AudioEvents, e => e.Kind == FilmAudioEventKind.HullBreachDecompression);
        Assert.Contains(reelDir.AudioEvents, e => e.Kind == FilmAudioEventKind.ReactorBreachDetonation);
    }

    private static string? FindPiranhaModelDir()
    {
        var cur = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        return null;
    }

    [Fact]
    public void LandscapeConfig_RoundTripsJsonAndCarvesFlatRunwayAndCanyon()
    {
        var cfg = LandscapeConfig.CreatePiranhaCanyonAirbase(seed: 1337);
        string tmpJson = Path.Combine(Path.GetTempPath(), $"tdcad_landscape_{Guid.NewGuid():N}.json");
        string tmpTex = Path.Combine(Path.GetTempPath(), $"tdcad_land_tex_{Guid.NewGuid():N}");
        try
        {
            cfg.SaveToFile(tmpJson);
            var loaded = LandscapeConfig.LoadFromFile(tmpJson);

            Assert.Equal(cfg.Name, loaded.Name);
            Assert.Equal(FilmEnvironmentMode.AtmosphereGround, loaded.EnvironmentMode);
            Assert.Equal(SkyAtmospherePreset.GoldenHourAlpine, loaded.SkyPreset);
            Assert.Equal(1337, loaded.Seed);
            Assert.True(loaded.Runway.Enabled);
            Assert.Equal(cfg.Runway.Length, loaded.Runway.Length, 4);

            // Dead-flat runway pad along tarmac centerline (18cm beneath Y=0 tarmac mesh)
            Assert.Equal(-0.18, loaded.EvaluateTerrainHeight(0.0, 0.0), 4);
            Assert.Equal(-0.18, loaded.EvaluateTerrainHeight(0.0, 300.0), 4);

            // Winding canyon walls rise dramatically outside CanyonHalfWidth
            double canyonMidZ = 1500.0;
            double cx = loaded.GetCanyonCenterX(canyonMidZ);
            double floorY = loaded.EvaluateTerrainHeight(cx, canyonMidZ);
            double wallY = loaded.EvaluateTerrainHeight(cx + loaded.CanyonHalfWidth * 2.5, canyonMidZ);
            Assert.True(wallY > floorY + 80.0, $"Expected dramatic canyon walls, floor={floorY:0.0} wall={wallY:0.0}");

            // Landscape geometry & procedural PNG texture generation
            var lib = new FilmAssetLibrary(tmpTex);
            LandscapeGeometryGenerator.BuildIntoLibrary(lib, loaded, tmpTex);
            Assert.True(lib.Assets["env_terrain"].Triangles.Count > 10_000);
            Assert.True(lib.Assets["env_runway"].Triangles.Count > 100);
            foreach (string f in new[] { "env_runway_asphalt.png", "env_canyon_rock.png", "env_valley_terrain.png", "env_alpine_snow.png" })
                Assert.True(File.Exists(Path.Combine(tmpTex, f)), $"Expected landscape texture {f}");
        }
        finally
        {
            if (File.Exists(tmpJson)) File.Delete(tmpJson);
            if (Directory.Exists(tmpTex)) Directory.Delete(tmpTex, recursive: true);
        }
    }

    [Fact]
    public void PiranhaShowcase_CanyonAndSpaceModes_LoadArticulatedRigAndSynthesizeCinemaAudio()
    {
        string? piranhaDir = FindPiranhaModelDir();
        if (piranhaDir is null) return;

        // 1. Verify articulated fighter rig extracts every sub-assembly (including transparent canopy & bay doors!)
        var rig = new PiranhaFighterRig(piranhaDir);
        string[] requiredAssets =
        [
            "piranha_body_shell", "piranha_canopy",
            "piranha_nose_door_L", "piranha_nose_door_R",
            "piranha_wing_L", "piranha_wing_R",
            "piranha_wing_door_fwd_L", "piranha_wing_door_aft_L",
            "piranha_wing_door_fwd_R", "piranha_wing_door_aft_R",
            "piranha_nose_gear", "piranha_wing_gear", "piranha_hound"
        ];
        foreach (string id in requiredAssets)
        {
            Assert.True(rig.Assets.Assets.ContainsKey(id), $"Missing articulated rig asset '{id}'");
            Assert.True(rig.Assets.Assets[id].Triangles.Count > 0, $"Articulated rig asset '{id}' has zero triangles");
        }

        // 2. Canyon Ground Mode Sortie (atmosphere, heat shimmer, afterburner, GAU-20, 4x Hound missiles, jet audio)
        var canyonCfg = new FilmProjectConfig
        {
            ScenarioId = "piranha_canyon_sortie",
            DurationSeconds = 10.0,
            Fps = 15,
            Seed = 4207,
            ModelBaseDirectory = piranhaDir
        };
        var canyonDir = FilmStudioRegistry.CreateDirector(canyonCfg, rig.Assets);
        Assert.Equal(150, canyonDir.Frames.Count);
        Assert.All(canyonDir.Frames, f => Assert.NotNull(f.Atmosphere));
        Assert.Contains(canyonDir.Frames, f => f.Particles.Any(p => p.IsHeatShimmer));
        Assert.Contains(canyonDir.Frames, f => f.Meshes.Any(m => m.AssetId == "env_runway"));
        Assert.Contains(canyonDir.Frames, f => f.Meshes.Any(m => m.AssetId == "piranha_canopy"));
        // Verify full canopy closing sweep (-42 deg open -> intermediate closing -> 0 deg sealed) & strut retraction
        static double CanopyForwardPitchSin(FilmFrameState f)
        {
            var fwd = f.Meshes.First(m => m.AssetId == "piranha_canopy").ModelMatrix
                .TransformDirection(Tdcad.Core.Math.Vec3.UnitZ).Normalized();
            var bodyUp = f.Meshes.First(m => m.AssetId == "piranha_body_shell").ModelMatrix
                .TransformDirection(Tdcad.Core.Math.Vec3.UnitY).Normalized();
            return Tdcad.Core.Math.Vec3.Dot(fwd, bodyUp);
        }
        var canopyOpenFrame = canyonDir.Frames[0];
        var canopyClosingMidFrame = canyonDir.Frames[10]; // nt ~ 1.33s while canopy closes
        var canopySealedFrame = canyonDir.Frames[30];     // nt = 4.0s (sealed shut)
        Assert.Contains(canopyOpenFrame.Meshes, m => m.AssetId == "piranha_canopy_strut");
        Assert.Contains(canopyClosingMidFrame.Meshes, m => m.AssetId == "piranha_canopy_strut");
        Assert.DoesNotContain(canopySealedFrame.Meshes, m => m.AssetId == "piranha_canopy_strut");
        Assert.InRange(CanopyForwardPitchSin(canopyOpenFrame), 0.63, 0.70);       // sin(42 deg) ~= 0.669
        Assert.InRange(CanopyForwardPitchSin(canopyClosingMidFrame), 0.05, 0.60); // smoothly closing downward
        Assert.InRange(CanopyForwardPitchSin(canopySealedFrame), -0.02, 0.02);    // flush sealed at 0 deg
        Assert.Contains(canyonDir.AudioEvents, e => e.Kind == FilmAudioEventKind.CanopySealServo);
        Assert.Contains(canyonDir.AudioEvents, e => e.Kind == FilmAudioEventKind.JetAfterburnerIgnite);
        Assert.Contains(canyonDir.AudioEvents, e => e.Kind == FilmAudioEventKind.GearAndWingFoldServo);
        Assert.Contains(canyonDir.AudioEvents, e => e.Kind == FilmAudioEventKind.Gau20CannonBurst);
        Assert.Equal(4, canyonDir.AudioEvents.Count(e => e.Kind == FilmAudioEventKind.MissileLaunch));
        Assert.Contains(canyonDir.AudioTelemetry, t => t.IsAtmosphericJet && t.Afterburner01 > 0.8f);
        // Verify steep climb breaks atmosphere into deep space (SpaceBlend01 -> 1.0) & hands off to ion drive!
        Assert.True(canyonDir.Frames[^1].Atmosphere!.Value.SpaceBlend01 >= 0.95f);
        Assert.False(canyonDir.AudioTelemetry[^1].IsAtmosphericJet);
        // Verify landing gear retracts BEFORE wings fold down to -30 deg attack anhedral (measured in body-local frame!)
        var taxiFrame = canyonDir.Frames[30];          // nt ~ 4.0s (gear down, parasol wings +2 deg)
        var gearRetractedFrame = canyonDir.Frames[55]; // nt ~ 7.3s (gear retracted, wings STILL level +2 deg)
        var foldedFrame = canyonDir.Frames[70];        // nt ~ 9.3s (wings folded down -30 deg!)
        Assert.Contains(taxiFrame.Meshes, m => m.AssetId == "piranha_wing_gear");
        Assert.DoesNotContain(gearRetractedFrame.Meshes, m => m.AssetId == "piranha_wing_gear");
        static double LeftWingBodyUpDot(FilmFrameState f)
        {
            var bodyUp = f.Meshes.First(m => m.AssetId == "piranha_body_shell").ModelMatrix.TransformDirection(Tdcad.Core.Math.Vec3.UnitY).Normalized();
            var wingSpan = f.Meshes.First(m => m.AssetId == "piranha_wing_L").ModelMatrix.TransformDirection(Tdcad.Core.Math.Vec3.UnitX).Normalized();
            return Tdcad.Core.Math.Vec3.Dot(wingSpan, bodyUp);
        }
        Assert.True(LeftWingBodyUpDot(gearRetractedFrame) > 0.0, "Wings should still be level/parasol (+2 deg) right when gear finishes retracting");
        Assert.True(LeftWingBodyUpDot(foldedFrame) < -0.45, "Wings should fold down -30 deg after gear retraction");

        short[] canyonPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(10.0, canyonDir.AudioTelemetry, canyonDir.AudioEvents, 4207);
        Assert.True(canyonPcm.Max(s => System.Math.Abs((int)s)) > 10_000, "Canyon audio too quiet/silent");

        // 3. Space Patrol Mode (deep space starfield, wings ALREADY folded down -30 deg, Avenger-style plasma particles, GAU-20, 4x Hound missiles)
        var spaceCfg = new FilmProjectConfig
        {
            ScenarioId = "piranha_space_patrol",
            DurationSeconds = 8.0,
            Fps = 15,
            Seed = 4207,
            ModelBaseDirectory = piranhaDir
        };
        var spaceDir = FilmStudioRegistry.CreateDirector(spaceCfg, rig.Assets);
        Assert.Equal(120, spaceDir.Frames.Count);
        Assert.All(spaceDir.Frames, f => Assert.Null(f.Atmosphere));
        // Frame 0 in space patrol already has wings folded down (-30 deg anhedral)!
        var spBody = spaceDir.Frames[0].Meshes.First(m => m.AssetId == "piranha_body_shell").ModelMatrix;
        var spWingL = spaceDir.Frames[0].Meshes.First(m => m.AssetId == "piranha_wing_L").ModelMatrix;
        var bodyUp = spBody.TransformDirection(Tdcad.Core.Math.Vec3.UnitY).Normalized();
        var wingSpanDir = spWingL.TransformDirection(Tdcad.Core.Math.Vec3.UnitX).Normalized();
        Assert.True(Tdcad.Core.Math.Vec3.Dot(wingSpanDir, bodyUp) < -0.45, "Space patrol left wing should already be folded down -30 deg");
        Assert.Contains(spaceDir.Frames, f => f.Particles.Any(p => !p.IsHeatShimmer && !p.IsAlphaBlended && p.B > 0.7f));
        Assert.Contains(spaceDir.AudioEvents, e => e.Kind == FilmAudioEventKind.Gau20CannonBurst);
        Assert.Equal(4, spaceDir.AudioEvents.Count(e => e.Kind == FilmAudioEventKind.MissileLaunch));
        Assert.All(spaceDir.AudioTelemetry, t => Assert.False(t.IsAtmosphericJet));

        short[] spacePcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(8.0, spaceDir.AudioTelemetry, spaceDir.AudioEvents, 4207);
        Assert.True(spacePcm.Max(s => System.Math.Abs((int)s)) > 8_000, "Space patrol audio too quiet/silent");
    }

    private static string? FindPartisanModelDir()
    {
        var cur = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Vehicles", "Wheeled", "Partisan AA Vehicle");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        return null;
    }

    [Fact]
    public void UrbanEnvironment_RoundTripsJsonGeneratesSixTexturesAndBuildsCitySetPieces()
    {
        var cfg = UrbanEnvironmentConfig.CreateIronhavenAmbushSector(seed: 7742);
        string tmpJson = Path.Combine(Path.GetTempPath(), $"tdcad_urban_{Guid.NewGuid():N}.json");
        string tmpTex  = Path.Combine(Path.GetTempPath(), $"tdcad_urban_tex_{Guid.NewGuid():N}");
        try
        {
            cfg.SaveToFile(tmpJson);
            var loaded = UrbanEnvironmentConfig.LoadFromFile(tmpJson);
            Assert.Equal(cfg.Name, loaded.Name);
            Assert.Equal(SkyAtmospherePreset.UrbanCombatDusk, loaded.SkyPreset);
            Assert.Equal(7742, loaded.Seed);

            var lib = new FilmAssetLibrary(tmpTex);
            var anchors = UrbanEnvironmentBuilder.BuildIntoLibrary(lib, loaded, tmpTex);
            Assert.True(lib.Assets[UrbanEnvironmentBuilder.CityStreetsAssetId].Triangles.Count > 50);
            Assert.True(lib.Assets[UrbanEnvironmentBuilder.CityBuildingsAssetId].Triangles.Count > 1_000);
            Assert.True(lib.Assets[UrbanEnvironmentBuilder.CityPropsAssetId].Triangles.Count > 500);
            Assert.True(lib.Assets[UrbanEnvironmentBuilder.TrashScrapAssetId].Triangles.Count >= 4);
            Assert.True(lib.Assets[UrbanEnvironmentBuilder.GravelChunkAssetId].Triangles.Count >= 12);
            Assert.True(lib.Assets[UrbanEnvironmentBuilder.BrassCasingAssetId].Triangles.Count >= 16);
            Assert.NotEmpty(anchors.SmolderingWreckPoints);
            Assert.True(File.Exists(anchors.TireSkidDecalTexturePath));

            foreach (string f in new[]
            {
                "urban_street_asphalt.png", "urban_sidewalk_concrete.png",
                "urban_building_concrete.png", "urban_building_brick.png",
                "urban_rubble_debris.png", "urban_tire_skid_decal.png"
            })
            {
                Assert.True(File.Exists(Path.Combine(tmpTex, f)), $"Expected urban texture {f}");
            }
        }
        finally
        {
            if (File.Exists(tmpJson)) File.Delete(tmpJson);
            if (Directory.Exists(tmpTex)) Directory.Delete(tmpTex, recursive: true);
        }
    }

    [Fact]
    public void PartisanUrbanAmbush_LoadsBothRigsAnimatesEveryBeatAndSynthesizesDieselAndScreechAudio()
    {
        string? partisanDir = FindPartisanModelDir();
        if (partisanDir is null) return;

        // Verify MechWarrior minifig was removed from main Partisan.tdcad assembly
        string rootPartisanText = File.ReadAllText(Path.Combine(partisanDir, "Partisan.tdcad"));
        Assert.DoesNotContain("Mechwarrior.tdcad", rootPartisanText, StringComparison.OrdinalIgnoreCase);

        var cfg = new FilmProjectConfig
        {
            ScenarioId = "partisan_urban_ambush",
            DurationSeconds = 10.0,
            Fps = 15,
            Seed = 7742,
            ModelBaseDirectory = partisanDir
        };
        var dir = FilmStudioRegistry.CreateDirector(cfg);
        Assert.Equal(150, dir.Frames.Count);

        // Verify all 7 Partisan articulated rig meshes + Piranha + Urban city loaded cleanly
        foreach (string id in new[]
        {
            "partisan_chassis_body", "partisan_wheel", "partisan_turret_body",
            "partisan_radar_pedestal", "partisan_radar_dish",
            "partisan_lgun_body", "partisan_rgun_body", "partisan_quad_barrels",
            "piranha_body_shell", "piranha_wing_L", "piranha_wing_R",
            UrbanEnvironmentBuilder.CityStreetsAssetId,
            UrbanEnvironmentBuilder.CityBuildingsAssetId,
            UrbanEnvironmentBuilder.CityPropsAssetId
        })
        {
            Assert.True(dir.Assets.Assets.ContainsKey(id), $"Missing asset '{id}'");
            Assert.True(dir.Assets.Assets[id].Triangles.Count > 0, $"Zero triangles in '{id}'");
        }

        // Verify key urban combat choreography beats:
        // 1. Headlights OFF at start (no low ground beams/lights) -> ON with 4 volumetric beams & headlight point light once triggered
        Assert.DoesNotContain(dir.Frames[0].Beams, b => b.Start.Y < 5.0);
        Assert.DoesNotContain(dir.Frames[0].DynamicLights, l => l.Position.Y < 5.0);
        Assert.Contains(dir.Frames, f => f.Beams.Count(b => b.Start.Y < 5.0) >= 4 && f.DynamicLights.Any(l => l.Position.Y < 5.0));
        // 2. Tumbling 3D trash/gravel debris & brass casings + tire skid decals + billowing smoke
        Assert.Contains(dir.Frames, f => f.Meshes.Any(m => m.AssetId == UrbanEnvironmentBuilder.TrashScrapAssetId));
        Assert.Contains(dir.Frames, f => f.Meshes.Any(m => m.AssetId == UrbanEnvironmentBuilder.GravelChunkAssetId));
        Assert.Contains(dir.Frames, f => f.Meshes.Any(m => m.AssetId == UrbanEnvironmentBuilder.BrassCasingAssetId));
        Assert.Contains(dir.Frames, f => f.Decals.Count >= 4);
        // 3. Piranha overhead has wings folded DOWN (-30 deg attack anhedral!)
        var fMid = dir.Frames[55];
        var pBodyUp = fMid.Meshes.First(m => m.AssetId == "piranha_body_shell").ModelMatrix.TransformDirection(Tdcad.Core.Math.Vec3.UnitY).Normalized();
        var pWingSpan = fMid.Meshes.First(m => m.AssetId == "piranha_wing_L").ModelMatrix.TransformDirection(Tdcad.Core.Math.Vec3.UnitX).Normalized();
        Assert.True(Tdcad.Core.Math.Vec3.Dot(pWingSpan, pBodyUp) < -0.45, "Overhead Piranha wings should be folded down (-30 deg attack mode)");
        // 4. Final frame smash-cuts to black
        Assert.Equal(0.0f, dir.Frames[^1].Camera.ExposureBoost);

        // 5. All signature audio events & armored V12 diesel telemetry present + strong stereo PCM
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.HeadlightRelayClick);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.DieselEngineRevSurge);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.RadarTrackPing);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.SonicFlybyWhoosh);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.TireCornerChirp);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.TireScreechBrakeHalt);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.TurretHydraulicSlew);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.QuadAutocannonRound);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.PiranhaAerialHit);
        Assert.All(dir.AudioTelemetry, t => Assert.True(t.IsArmoredGroundVehicle));

        short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(10.0, dir.AudioTelemetry, dir.AudioEvents, 7742);
        Assert.True(pcm.Max(s => System.Math.Abs((int)s)) > 12_000, "Partisan urban combat audio too quiet/silent");
    }

    private static string? FindArrow4ModelDir()
    {
        var cur = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Vehicles", "Tracked", "Arrow IV Assault Vehicle");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        return null;
    }

    [Fact]
    public void SwampEnvironment_RoundTripsJsonGeneratesTexturesAndSimulatesArticulatedPlantsFogAndDemolition()
    {
        var cfg = SwampEnvironmentConfig.CreateBlackwaterSwamp(seed: 8421);
        string tmpJson = Path.Combine(Path.GetTempPath(), $"tdcad_swamp_{Guid.NewGuid():N}.json");
        string tmpTex  = Path.Combine(Path.GetTempPath(), $"tdcad_swamp_tex_{Guid.NewGuid():N}");
        try
        {
            cfg.SaveToFile(tmpJson);
            var loaded = SwampEnvironmentConfig.LoadFromFile(tmpJson);
            Assert.Equal(cfg.Name, loaded.Name);
            Assert.Equal(SkyAtmospherePreset.FoggySwampNight, loaded.SkyPreset);
            Assert.Equal(8421, loaded.Seed);

            var lib = new FilmAssetLibrary(tmpTex);
            var anchors = SwampEnvironmentBuilder.BuildIntoLibrary(lib, loaded, tmpTex);
            foreach (string id in new[]
            {
                SwampEnvironmentBuilder.TerrainAssetId,
                SwampEnvironmentBuilder.WaterAssetId,
                SwampEnvironmentBuilder.TreesAssetId,
                SwampEnvironmentBuilder.TargetCompoundAssetId,
                SwampEnvironmentBuilder.GrassSegmentAssetId,
                SwampEnvironmentBuilder.GrassTipAssetId,
                SwampEnvironmentBuilder.BushTrunkAssetId,
                SwampEnvironmentBuilder.BushBranchAssetId,
                SwampEnvironmentBuilder.LeafClusterAssetId,
                SwampEnvironmentBuilder.MudClodAssetId,
                SwampEnvironmentBuilder.TargetWallSlabAssetId,
                SwampEnvironmentBuilder.TargetCornerPillarAssetId,
                SwampEnvironmentBuilder.TargetRoofDeckAssetId,
                SwampEnvironmentBuilder.TargetSteelGirderAssetId,
                SwampEnvironmentBuilder.TargetRadarDishAssetId
            })
            {
                Assert.True(lib.Assets.ContainsKey(id), $"Missing swamp asset '{id}'");
                Assert.True(lib.Assets[id].Triangles.Count > 0, $"Empty triangles for '{id}'");
            }

            foreach (string f in new[]
            {
                "swamp_mud_ground.png", "swamp_water_murk.png",
                "swamp_bark_moss.png", "swamp_leaf_cluster.png",
                "swamp_mud_rut_decal.png", "swamp_target_bunker.png"
            })
            {
                Assert.True(File.Exists(Path.Combine(tmpTex, f)), $"Expected swamp texture '{f}'");
            }
            Assert.True(File.Exists(anchors.MudRutDecalTexturePath));

            // Verify multi-segment grass, independent multi-branch/multi-cluster bushes, volumetric fog displacement, and demolition!
            var sim = new SwampDynamicSimulation(loaded);
            Assert.True(sim.GrassBlades.Count >= 100);
            Assert.All(sim.GrassBlades, g => Assert.Equal(5, g.SegmentCount));
            Assert.True(sim.Bushes.Count >= 12);
            Assert.All(sim.Bushes, b =>
            {
                Assert.True(b.Branches.Count >= 5);
                Assert.All(b.Branches, br => Assert.True(br.LeafClusters.Count >= 3));
            });
            Assert.True(sim.FogPuffs.Count >= 200);
            Assert.Equal(36, sim.BuildingChunks.Count);

            // Roll a vehicle right through the foggy swamp & verify grass bends, bushes deflect, and fog displaces!
            for (int step = 0; step < 30; step++)
            {
                double z = -4.0 + step * 0.45;
                sim.Step(1.0 / 30.0, step / 30.0,
                    new Tdcad.Core.Math.Vec3(0, 0, z),
                    new Tdcad.Core.Math.Vec3(0, 0, 4.0),
                    Tdcad.Core.Math.Vec3.UnitZ);
            }
            Assert.Contains(sim.GrassBlades, g => System.Math.Abs(g.DeflectX) + System.Math.Abs(g.DeflectZ) > 0.35);
            Assert.Contains(sim.Bushes, b => b.Branches.Any(br => System.Math.Abs(br.DeflectXDeg) + System.Math.Abs(br.DeflectZDeg) > 4.0));
            Assert.Contains(sim.FogPuffs, p => (p.Position - p.HomePosition).Length > 0.6);

            // Detonate the distant target building and verify structural chunks fly outward!
            sim.DetonateTargetBuilding(anchors.TargetBuildingCenter, 8421);
            Assert.True(sim.BuildingDetonated);
            for (int step = 0; step < 20; step++)
                sim.Step(1.0 / 30.0, 22.5 + step / 30.0, Tdcad.Core.Math.Vec3.Zero, Tdcad.Core.Math.Vec3.Zero, Tdcad.Core.Math.Vec3.UnitZ);
            Assert.True(sim.BuildingChunks.Count(c => (c.Position - c.IntactPosition).Length > 4.0) >= 30);
        }
        finally
        {
            if (File.Exists(tmpJson)) File.Delete(tmpJson);
            if (Directory.Exists(tmpTex)) Directory.Delete(tmpTex, recursive: true);
        }
    }

    [Fact]
    public void Arrow4SwampStrike_AnimatesTracksLauncherDoorsMissileFinDeployDemolitionAndAudio()
    {
        string? arrow4Dir = FindArrow4ModelDir();
        if (arrow4Dir is null) return;

        var cfg = new FilmProjectConfig
        {
            ScenarioId = "arrow4_swamp_strike",
            DurationSeconds = 10.0,
            Fps = 15,
            Seed = 8421,
            ModelBaseDirectory = arrow4Dir
        };
        var dir = (Arrow4SwampDirector)FilmStudioRegistry.CreateDirector(cfg);
        Assert.Equal(150, dir.Frames.Count);

        // Verify all articulated Arrow IV tank + missile assets loaded
        foreach (string id in new[]
        {
            "arrow4_chassis_hull", "arrow4_roadwheel", "arrow4_drive_sprocket",
            "arrow4_track_link", "arrow4_side_laser_turret",
            "arrow4_upper_tube", "arrow4_upper_fdoor", "arrow4_upper_rdoor",
            "arrow4_lower_tube", "arrow4_lower_fdoor", "arrow4_lower_rdoor",
            "arrow4_missile_stowed", "arrow4_missile_body",
            "arrow4_tail_fin", "arrow4_canard_fin", "arrow4_elev_ram"
        })
        {
            Assert.True(dir.Assets.Assets.ContainsKey(id), $"Missing Arrow IV rig asset '{id}'");
            Assert.True(dir.Assets.Assets[id].Triangles.Count > 0, $"Empty triangles for '{id}'");
        }

        // Verify frame 10 (swamp traversal): 112 crawling track links, 12 roadwheels, 4 sprockets, 5-seg grass, bushes, mud ruts & volumetric fog!
        var fSwamp = dir.Frames[18];
        Assert.Equal(112, fSwamp.Meshes.Count(m => m.AssetId == "arrow4_track_link"));
        Assert.Equal(12,  fSwamp.Meshes.Count(m => m.AssetId == "arrow4_roadwheel"));
        Assert.Equal(4,   fSwamp.Meshes.Count(m => m.AssetId == "arrow4_drive_sprocket"));
        Assert.Contains(fSwamp.Meshes, m => m.AssetId == SwampEnvironmentBuilder.GrassSegmentAssetId);
        Assert.Contains(fSwamp.Meshes, m => m.AssetId == SwampEnvironmentBuilder.BushBranchAssetId);
        Assert.Contains(fSwamp.Meshes, m => m.AssetId == SwampEnvironmentBuilder.LeafClusterAssetId);
        Assert.True(fSwamp.Particles.Count(p => p.IsAlphaBlended) >= 150, "Expected layered volumetric swamp fog clouds");
        Assert.True(fSwamp.Atmosphere is { Mode: FilmEnvironmentMode.AtmosphereGround, VolumetricScatter: > 0.5f });

        // Verify launcher elevation, flight missile with 4 tail fins + 4 canard fins, and building demolition!
        Assert.Contains(dir.Frames, f => f.Meshes.Any(m => m.AssetId == "arrow4_elev_ram"));
        Assert.Contains(dir.Frames, f =>
            f.Meshes.Any(m => m.AssetId == "arrow4_missile_body") &&
            f.Meshes.Count(m => m.AssetId == "arrow4_tail_fin") == 4 &&
            f.Meshes.Count(m => m.AssetId == "arrow4_canard_fin") == 4);
        Assert.True(dir.SwampSimulation.BuildingDetonated, "Target building should be detonated by end of Arrow IV strike");
        Assert.Contains(dir.Frames, f => f.ShockRings.Count >= 2);

        // Verify full Arrow IV swamp strike stereo audio suite
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.LauncherHydraulicElevate);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.BlastDoorOpenClank);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.Arrow4RocketLaunch);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.MissileFinDeploySnap);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.MissileTerminalDive);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.BuildingDemolitionBlast);
        Assert.All(dir.AudioTelemetry, t => Assert.True(t.IsTrackedTank));

        short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(10.0, dir.AudioTelemetry, dir.AudioEvents, 8421);
        Assert.True(pcm.Max(s => System.Math.Abs((int)s)) > 14_000, "Arrow IV swamp strike audio too quiet/silent");
    }

    [Fact]
    public void CameraShakeRig_FootstepImpulseDisplacesCameraThenSettlesAndAttenuatesWithDistance()
    {
        var rig = new CameraShakeRig();
        rig.AddFootstepImpact(1.0, new Tdcad.Core.Math.Vec3(0, 0, 0), intensity: 1.0, seed: 7);
        var baseNear = new FilmCameraState(new Tdcad.Core.Math.Vec3(0, 3, -10), new Tdcad.Core.Math.Vec3(0, 8, 0), Tdcad.Core.Math.Vec3.UnitY, 45.0);
        var baseFar  = baseNear with { Eye = new Tdcad.Core.Math.Vec3(0, 3, -400), Target = new Tdcad.Core.Math.Vec3(0, 8, -390) };

        // Before impact & long after: unchanged
        Assert.Equal(baseNear.Eye, rig.Apply(baseNear, 0.5).Eye);
        Assert.Equal(baseNear.Eye, rig.Apply(baseNear, 3.0).Eye);

        double maxNear = 0, maxFar = 0;
        for (double t = 1.0; t < 1.7; t += 0.01)
        {
            maxNear = System.Math.Max(maxNear, (rig.Apply(baseNear, t).Eye - baseNear.Eye).Length);
            maxFar  = System.Math.Max(maxFar,  (rig.Apply(baseFar, t).Eye - baseFar.Eye).Length);
            var shaken = rig.Apply(baseNear, t);
            Assert.InRange(shaken.Up.Length, 0.999, 1.001);
            Assert.InRange(shaken.FovDeg, 18.0, 92.0);
        }
        Assert.True(maxNear > 0.08, $"Footstep shake too weak near the mech: {maxNear:0.000} m");
        Assert.True(maxFar < maxNear, "Shake should attenuate with distance");
    }

    [Fact]
    public void AtlasShowcaseClips_AnimateRigShakeCameraAndMixFreesoundAudio()
    {
        string? atlasDir = FindAtlasModelDir();
        if (atlasDir is null) return;

        FilmAssetLibrary? shared = null;
        foreach (var (id, kind, required) in new[]
        {
            ("atlas_citadel_march",          AtlasClipKind.CitadelMarch,            FilmAudioEventKind.AtlasFootstepHeavy),
            ("atlas_ams_intercept",          AtlasClipKind.AmsIntercept,            FilmAudioEventKind.AtlasAmsCiwsBurst),
            ("atlas_alpha_strike",           AtlasClipKind.AlphaStrike,             FilmAudioEventKind.AtlasAc20Cannon),
            ("atlas_march_and_alpha_strike", AtlasClipKind.FullMarchAndAlphaStrike, FilmAudioEventKind.AtlasAc20Cannon)
        })
        {
            var cfg = new FilmProjectConfig { ScenarioId = id, DurationSeconds = 8.0, Fps = 10, Seed = 77, ModelBaseDirectory = atlasDir };
            var dir = (AtlasShowcaseDirector)FilmStudioRegistry.CreateDirector(cfg, shared);
            shared = dir.Assets;
            Assert.Equal(kind, dir.ClipKind);
            Assert.Equal(80, dir.Frames.Count);

            foreach (string asset in new[]
            {
                AtlasFilmActor.TorsoAsset, AtlasFilmActor.FootAsset, AtlasFilmActor.AmsRadarAsset, AtlasFilmActor.LeftHandOpenAsset,
                AtlasCitadelEnvironment.CommandTowerAssetId, AtlasCitadelEnvironment.PlazaGroundAssetId,
                "partisan_chassis_body", "arrow4_chassis_hull"
            })
                Assert.True(dir.Assets.Assets.ContainsKey(asset), $"Missing asset {asset}");

            // Every frame contains the full 16-bone Atlas + AMS (2 feet, 2 lower legs) and both parked vehicles
            var f0 = dir.Frames[5];
            Assert.Equal(2, f0.Meshes.Count(m => m.AssetId == AtlasFilmActor.FootAsset));
            Assert.Equal(2, f0.Meshes.Count(m => m.AssetId == AtlasFilmActor.LowerLegAsset));
            Assert.Contains(f0.Meshes, m => m.AssetId == AtlasFilmActor.AmsBodyAsset);
            Assert.Contains(f0.Meshes, m => m.AssetId == "partisan_chassis_body");
            Assert.Contains(f0.Meshes, m => m.AssetId == "arrow4_chassis_hull");

            Assert.NotEmpty(dir.CameraShake.Impulses);
            Assert.Contains(dir.AudioEvents, e => e.Kind == required);
            Assert.All(dir.AudioTelemetry, t => Assert.True(t.IsBattleMech));

            short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(8.0, dir.AudioTelemetry, dir.AudioEvents, 77);
            Assert.True(pcm.Max(s => System.Math.Abs((int)s)) > 9_000, $"{id} audio too quiet/silent");
        }
    }

    [Fact]
    public void FilmAudioSampleBank_LoadsBreviceps557594MechWalkWhenPresent()
    {
        string? dir = FilmAudioSampleBank.ResolveFreesoundDirectory(AppContext.BaseDirectory);
        if (dir is null || !File.Exists(Path.Combine(dir, "mech_walk_557594.wav"))) return;

        var clip = FilmAudioSampleBank.TryGetSample("mech_walk_557594", dir);
        Assert.NotNull(clip);
        Assert.Equal(44100, clip!.SampleRate);
        Assert.InRange(clip.DurationSeconds, 6.0, 7.5);

        var l = new float[44100 * 3];
        var r = new float[44100 * 3];
        Assert.True(FilmAudioSampleBank.TryMixSlice(l, r, 44100, "mech_walk_557594", 0.5, 3.22, 1.7, 1.0f, 0f, audioDirectory: dir));
        Assert.True(l.Max(System.Math.Abs) > 0.2f);
        Assert.False(FilmAudioSampleBank.TryMixSlice(l, r, 44100, "does_not_exist_123", 0, 0, 1, 1f, 0f, audioDirectory: dir));
    }

    [Fact]
    public void FilmAudioSampleBank_ChainsAllElevenExplosionWavsAcrossDuration()
    {
        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory(AppContext.BaseDirectory);
        Assert.NotNull(expDir);

        string[] expectedWavs =
        [
            .. FilmAudioSampleBank.SmallExplosionSamples,
            .. FilmAudioSampleBank.SparkExplosionSamples,
            .. FilmAudioSampleBank.HeavyExplosionSamples
        ];
        Assert.Equal(11, expectedWavs.Length);

        foreach (string name in expectedWavs)
        {
            var sample = FilmAudioSampleBank.TryGetSample(name, expDir);
            Assert.NotNull(sample);
            Assert.True(sample!.DurationSeconds > 0.8, $"Unexpectedly short WAV sample: {name}");
        }

        var rng = new Random(2026);
        foreach (ExplosionChainStyle style in Enum.GetValues<ExplosionChainStyle>())
        {
            var l = new float[44100 * 6];
            var r = new float[44100 * 6];
            bool ok = FilmAudioSampleBank.TryMixChainedExplosions(
                l, r, 44100, style,
                startSeconds: 0.4,
                durationSeconds: 4.5,
                gain: 0.95f,
                pan: 0.15f,
                pitchScale: 1.0f,
                rng: rng,
                explosionsDirectory: expDir);
            Assert.True(ok, $"Expected {style} to mix explosion WAV files from {expDir}");
            Assert.True(l.Skip(44100).Take(44100 * 3).Max(System.Math.Abs) > 0.05f, $"Expected sustained chained audio for {style}");
            Assert.True(r.Skip(44100).Take(44100 * 3).Max(System.Math.Abs) > 0.05f, $"Expected stereo spread for {style}");
        }
    }

    [Fact]
    public void FighterDestructionDirector_RigsSabutaiSparrowhawkAndPiranhaForBreakApartWithChainedAudio()
    {
        string? avengerDir = FindAvengerModelDir();
        if (avengerDir is null) return;

        var cases = new (string ScenarioId, FighterDestructionCraft Craft, string[] ExpectedSplitAssets)[]
        {
            ("sabutai_explosion",     FighterDestructionCraft.Sabutai,     [SabutaiFighterRig.AssetFuselageFwd, SabutaiFighterRig.AssetFuselageAft]),
            ("sparrowhawk_explosion", FighterDestructionCraft.Sparrowhawk, [SparrowhawkFighterRig.AssetBoomLeft, SparrowhawkFighterRig.AssetBoomRight, SparrowhawkFighterRig.AssetCoreFwd, SparrowhawkFighterRig.AssetCoreAft]),
            ("piranha_explosion",     FighterDestructionCraft.Piranha,     [PiranhaFighterRig.AssetBodyFwd, PiranhaFighterRig.AssetBodyAft]),
            ("valkyrie_explosion",    FighterDestructionCraft.Valkyrie,    [ValkyrieFighterRig.AssetBodyFwd, ValkyrieFighterRig.AssetBodyAft, ValkyrieFighterRig.AssetWingLeft, ValkyrieFighterRig.AssetWingRight])
        };

        foreach (var (scenarioId, craft, splitAssets) in cases)
        {
            Assert.Contains(FilmStudioRegistry.Scenarios, s => s.Id == scenarioId);

            string modelDir = FilmStudioRegistry.ResolveModelDirectoryForScenario(scenarioId, AppContext.BaseDirectory);
            var cfg = new FilmProjectConfig { ScenarioId = scenarioId, DurationSeconds = 12.0, Fps = 10, Seed = 404, ModelBaseDirectory = modelDir };
            var dir = Assert.IsType<FighterDestructionDirector>(FilmStudioRegistry.CreateDirector(cfg));

            Assert.Equal(120, dir.Frames.Count);
            foreach (string assetId in splitAssets)
            {
                Assert.True(dir.Assets.Assets.ContainsKey(assetId), $"{craft} missing split fuselage asset {assetId}");
                Assert.True(dir.Assets.Assets[assetId].Triangles.Count > 50, $"{craft} split asset {assetId} empty");
            }
            Assert.True(dir.Assets.Assets.ContainsKey(FighterBreakupRig.AssetDebrisSlab));
            Assert.True(dir.Assets.Assets.ContainsKey(FighterBreakupRig.AssetDebrisGirder));

            // Frame 0: intact fuselage; Frame 100: snapped fuselage halves + 3D debris chunks + shockwaves/smoke/fire
            var fStart = dir.Frames[0];
            var fMid   = dir.Frames[40];
            var fEnd   = dir.Frames[100];
            Assert.DoesNotContain(fStart.Meshes, m => m.AssetId == FighterBreakupRig.AssetDebrisSlab);
            Assert.Contains(fEnd.Meshes, m => m.AssetId == splitAssets[0]);
            Assert.Contains(fEnd.Meshes, m => m.AssetId == splitAssets[1]);
            Assert.True(fEnd.Meshes.Count(m => m.AssetId == FighterBreakupRig.AssetDebrisSlab || m.AssetId == FighterBreakupRig.AssetDebrisGirder) >= 30);
            Assert.True(fMid.Particles.Count > 0 || dir.Frames[25].Particles.Count > 0);
            Assert.Contains(dir.Frames, fr => fr.ShockRings.Count > 0);

            // Audio events use the explosion WAV library chains and synthesize loud non-silent stereo audio
            Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.FighterExplosionSmallChain);
            Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.FighterExplosionSparksChain);
            Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.FighterExplosionCataclysmChain);

            short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(12.0, dir.AudioTelemetry, dir.AudioEvents, cfg.Seed);
            Assert.True(pcm.Max(s => System.Math.Abs((int)s)) > 12_000, $"{scenarioId} WAV audio too quiet");
        }
    }

    [Fact]
    public void KirovShipRig_LoadsAllModularSectionsAndTriggersCataclysmicBreakup()
    {
        string kirovDir = FilmStudioRegistry.ResolveDefaultKirovModelDirectory(AppContext.BaseDirectory);
        if (!File.Exists(Path.Combine(kirovDir, "Kirov.tdcad"))) return;

        var lib = new FilmAssetLibrary(kirovDir);
        KirovShipRig.LoadAssets(lib, kirovDir);

        string[] expectedAssets =
        [
            KirovShipRig.AssetHead, KirovShipRig.AssetSpine1, KirovShipRig.AssetSpine2,
            KirovShipRig.AssetRearCitadel, KirovShipRig.AssetRearSkeleton,
            KirovShipRig.AssetTopBottomDeck, KirovShipRig.AssetSideDeckL, KirovShipRig.AssetSideDeckR,
            KirovShipRig.AssetDebrisArmorSlab, KirovShipRig.AssetDebrisGirder
        ];
        foreach (string id in expectedAssets)
        {
            Assert.True(lib.Assets.ContainsKey(id), $"Missing Kirov asset {id}");
            Assert.True(lib.Assets[id].Triangles.Count > 10, $"Empty Kirov asset {id}");
        }

        var actor = new KirovActorState
        {
            WorldPosition = new Vec3(0, 0, 500),
            WorldTransform = Mat4.Translation(new Vec3(0, 0, 500)) * Mat4.RotationY(180.0) * Mat4.Scale(new Vec3(4.9672, 4.9672, 4.9672))
        };
        var dmg = new KirovDestructionState { PowerLevel01 = 1.0f };
        var frameIntact = new FilmFrameState { TimeSeconds = 0.0, FrameIndex = 0 };
        KirovShipRig.EmitIntoFrame(frameIntact, actor, dmg, 0.0, new Random(1));
        Assert.Equal(11, frameIntact.Meshes.Count);

        KirovShipRig.TriggerCataclysmicBreakup(dmg, actor.WorldTransform, 4.9672, new Vec3(0, 0, 500), new Vec3(0, 0, -12), new Random(7));
        Assert.True(dmg.IsBrokenUp);
        Assert.Equal(0.0f, dmg.PowerLevel01);
        Assert.Equal(11, dmg.BrokenSections.Count);
        Assert.Equal(64, dmg.DebrisChunks.Count);

        KirovShipRig.StepBreakup(dmg, 1.5);
        var frameBroken = new FilmFrameState { TimeSeconds = 1.5, FrameIndex = 1 };
        KirovShipRig.EmitIntoFrame(frameBroken, actor, dmg, 1.5, new Random(2));
        Assert.Equal(11 + 64, frameBroken.Meshes.Count);
    }

    [Fact]
    public void ValkyrieCarrierSortie_StagesPreflightLaunchKirovDefenseNuclearDetonationAndWavAudio()
    {
        string valkDir = FilmStudioRegistry.ResolveDefaultValkyrieModelDirectory(AppContext.BaseDirectory);
        string atlasDir = FilmStudioRegistry.ResolveDefaultAtlasCarrierModelDirectory(AppContext.BaseDirectory);
        string kirovDir = FilmStudioRegistry.ResolveDefaultKirovModelDirectory(AppContext.BaseDirectory);
        if (!File.Exists(Path.Combine(valkDir, "Valkyrie.tdcad")) ||
            !Directory.Exists(atlasDir) ||
            !File.Exists(Path.Combine(kirovDir, "Kirov.tdcad")))
            return;

        Assert.Contains(FilmStudioRegistry.Scenarios, s => s.Id == "valkyrie_carrier_sortie");
        var cfg = new FilmProjectConfig { ScenarioId = "valkyrie_carrier_sortie", DurationSeconds = 38.0, Fps = 10, Seed = 909, ModelBaseDirectory = valkDir };
        var dir = Assert.IsType<ValkyrieCarrierSortieDirector>(FilmStudioRegistry.CreateDirector(cfg));

        Assert.Equal(380, dir.Frames.Count);
        Assert.True(dir.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetNozzleGimbal));
        Assert.True(dir.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetPilotHead));
        Assert.True(dir.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetPilotArmLeft));
        Assert.True(dir.Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetPilotArmRight));

        // 1. Act 1A (0..5s): pilot head & hands animate in open cockpit; bay doors sealed
        var f1 = dir.Frames[10]; // 1.0s
        var f2 = dir.Frames[30]; // 3.0s
        var head1 = f1.Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetPilotHead);
        var head2 = f2.Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetPilotHead);
        Assert.NotEqual(head1.ModelMatrix, head2.ModelMatrix);

        // 2. Act 1B (5.2..8.2s): turbine spins up continuously
        var turbA = dir.Frames[60].Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetIntakeTurbine);
        var turbB = dir.Frames[65].Meshes.Single(m => m.AssetId == ValkyrieFighterRig.AssetIntakeTurbine);
        Assert.NotEqual(turbA.ModelMatrix, turbB.ModelMatrix);

        // 3. Act 1C (8.2..11.4s): gen-5 nozzles gimbal visibly
        var noz0 = dir.Frames[10].Meshes.Where(m => m.AssetId == ValkyrieFighterRig.AssetNozzleGimbal).First();
        var nozG = dir.Frames[92].Meshes.Where(m => m.AssetId == ValkyrieFighterRig.AssetNozzleGimbal).First();
        Assert.NotEqual(noz0.ModelMatrix, nozG.ModelMatrix);

        // 4. Act 2A (14.2..18.0s): Atlas hangar door slats slide open into J-track magazine
        var doorLeadClosed = dir.Frames[20].Meshes.First(m => m.AssetId == AtlasCarrierRig.AssetBowLeadSlat);
        var doorLeadOpen   = dir.Frames[178].Meshes.First(m => m.AssetId == AtlasCarrierRig.AssetBowLeadSlat);
        Assert.True(doorLeadOpen.ModelMatrix.M13 > doorLeadClosed.ModelMatrix.M13 + 5.0);

        // 5. Act 4A (29.0..32.0s): Kirov fires defensive pulse-laser beams & Apocalypse torpedoes fly nose-first
        var fDef = dir.Frames[302]; // 30.2s
        Assert.Contains(fDef.Meshes, m => m.AssetId == ValkyrieFighterRig.AssetApocalypse);
        Assert.Contains(dir.Frames.Skip(290).Take(25), fr => fr.Beams.Count >= 2);

        // 6. Act 4B (32.5..38.0s): Kirov shattered into 11 broken sections + 64 debris chunks + nuclear shock rings
        var fBoom = dir.Frames[340]; // 34.0s
        Assert.Contains(dir.Frames.Skip(320).Take(30), fr => fr.ShockRings.Count >= 2);
        Assert.Equal(11, KirovShipRig.SectionMounts.Length);
        Assert.True(fBoom.Meshes.Count(m => m.AssetId == KirovShipRig.AssetDebrisArmorSlab || m.AssetId == KirovShipRig.AssetDebrisGirder) == 64);

        // 7. WAV library audio cues + non-silent synthesis
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.HangarAmbienceBed);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.HangarBlastDoorOpen);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.TurbineSpoolUp);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.NozzleGimbalServo);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.TorpedoProtonLaunch);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.KirovPulseLaserFire);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.NuclearSuperDetonation);

        short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(38.0, dir.AudioTelemetry, dir.AudioEvents, cfg.Seed);
        Assert.True(pcm.Max(s => System.Math.Abs((int)s)) > 18_000, "Sortie audio peak too quiet");
    }

    [Fact]
    public void FilmAudioSampleBank_LoadsAndMixesAllAircraftEngineAmbientAndFlybyWavs()
    {
        string? engDir = FilmAudioSampleBank.ResolveAircraftEnginesDirectory(AppContext.BaseDirectory);
        if (engDir is null) return;

        Assert.Equal(17, FilmAudioSampleBank.AllAircraftEngineSamples.Length);
        foreach (string name in FilmAudioSampleBank.AllAircraftEngineSamples)
        {
            var clip = FilmAudioSampleBank.TryGetSample(name, engDir);
            Assert.NotNull(clip);
            Assert.Equal(22050, clip!.SampleRate);
            Assert.True(clip.DurationSeconds > 1.0, $"Expected duration > 1.0s for {name}, got {clip.DurationSeconds:F2}s");
        }

        EngineSoundProfile[] profiles =
        [
            EngineSoundProfile.SmallInterceptorAW,
            EngineSoundProfile.SmallSuperiorityXW,
            EngineSoundProfile.SmallStrikeYW,
            EngineSoundProfile.SmallHeavyAssaultAG,
            EngineSoundProfile.CapitalWarshipCort,
            EngineSoundProfile.CapitalEscortFalc
        ];

        foreach (var profile in profiles)
        {
            bool isSmall = FilmAudioSampleBank.IsSmallCraftProfile(profile);
            var telemetry = new List<FilmAudioTelemetry>
            {
                new(0.0, 0.85f, 0.65f, 9.0f, 1.0f, 0f, 0f, 0, IsAtmosphericJet: isSmall, Afterburner01: isSmall ? 0.5f : 0f, EngineProfile: profile),
                new(2.0, 0.90f, 0.70f, 9.5f, 1.0f, 0f, 0f, 0, IsAtmosphericJet: isSmall, Afterburner01: isSmall ? 0.6f : 0f, EngineProfile: profile)
            };

            short[] ambientPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.0, telemetry, [], seed: 101);
            int ambientPeak = ambientPcm.Max(s => System.Math.Abs((int)s));
            Assert.True(ambientPeak > 3_000, $"Ambient WAV mix for {profile} too quiet (peak={ambientPeak})");

            foreach (bool prefer3d in new[] { false, true })
            {
                var ev = new FilmAudioEvent(
                    0.2,
                    FilmAudioEventKind.SonicFlybyWhoosh,
                    0.95f,
                    0.35f,
                    1.0f,
                    1.6,
                    profile,
                    Prefer3DStereoFlyby: prefer3d);
                short[] flybyPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.2, [], [ev], seed: 202);
                int flybyPeak = flybyPcm.Max(s => System.Math.Abs((int)s));
                Assert.True(flybyPeak > 3_000, $"Flyby WAV mix for {profile} (3D={prefer3d}) too quiet (peak={flybyPeak})");

                if (prefer3d)
                {
                    int maxStereoDiff = 0;
                    for (int i = 0; i < flybyPcm.Length; i += 2)
                        maxStereoDiff = System.Math.Max(maxStereoDiff, System.Math.Abs(flybyPcm[i] - flybyPcm[i + 1]));
                    Assert.True(maxStereoDiff > 100, $"Expected genuine L/R stereo separation in 3D flyby for {profile}, got diff={maxStereoDiff}");
                }
            }
        }

        Assert.Equal(EngineSoundProfile.CapitalWarshipCort, FilmAudioSampleBank.ResolveEngineProfileForModelId("avenger_battlecruiser"));
        Assert.Equal(EngineSoundProfile.CapitalWarshipCort, FilmAudioSampleBank.ResolveEngineProfileForModelId("atlas_carrier"));
        Assert.Equal(EngineSoundProfile.CapitalWarshipCort, FilmAudioSampleBank.ResolveEngineProfileForModelId("kirov_destroyer"));
        Assert.Equal(EngineSoundProfile.CapitalWarshipCort, FilmAudioSampleBank.ResolveEngineProfileForModelId("dauntless_destroyer"));
        Assert.Equal(EngineSoundProfile.CapitalEscortFalc,  FilmAudioSampleBank.ResolveEngineProfileForModelId("alexandrovna_corvette"));
        Assert.Equal(EngineSoundProfile.CapitalEscortFalc,  FilmAudioSampleBank.ResolveEngineProfileForModelId("vigilant_frigate"));
        Assert.Equal(EngineSoundProfile.CapitalEscortFalc,  FilmAudioSampleBank.ResolveEngineProfileForModelId("petrov_frigate"));
        Assert.Equal(EngineSoundProfile.CapitalEscortFalc,  FilmAudioSampleBank.ResolveEngineProfileForModelId("mercury_transport"));
        Assert.Equal(EngineSoundProfile.SmallInterceptorAW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("sparrowhawk_interceptor"));
        Assert.Equal(EngineSoundProfile.SmallInterceptorAW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("sparrowhawk_interceptor_landed"));
        Assert.Equal(EngineSoundProfile.SmallInterceptorAW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("cheetah_fighter"));
        Assert.Equal(EngineSoundProfile.SmallInterceptorAW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("f12_vampire"));
        Assert.Equal(EngineSoundProfile.SmallSuperiorityXW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("f16_piranha"));
        Assert.Equal(EngineSoundProfile.SmallSuperiorityXW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("f09_valkyrie"));
        Assert.Equal(EngineSoundProfile.SmallSuperiorityXW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("corsair_fighter"));
        Assert.Equal(EngineSoundProfile.SmallSuperiorityXW,  FilmAudioSampleBank.ResolveEngineProfileForModelId("yak163_supercobra"));
        Assert.Equal(EngineSoundProfile.SmallStrikeYW,       FilmAudioSampleBank.ResolveEngineProfileForModelId("f11_stuka"));
        Assert.Equal(EngineSoundProfile.SmallStrikeYW,       FilmAudioSampleBank.ResolveEngineProfileForModelId("sholagar_fighter"));
        Assert.Equal(EngineSoundProfile.SmallHeavyAssaultAG, FilmAudioSampleBank.ResolveEngineProfileForModelId("sabutai_omnifighter"));
        Assert.Equal(EngineSoundProfile.SmallHeavyAssaultAG, FilmAudioSampleBank.ResolveEngineProfileForModelId("stingray_fighter"));
    }

    [Fact]
    public void Directors_UseAircraftEngineProfilesForStarshipsAndFighters()
    {
        string? avengerDir = FindAvengerModelDir();
        if (avengerDir is not null)
        {
            var avShowcase = FilmStudioRegistry.CreateDirector(new FilmProjectConfig
            {
                ScenarioId = "avenger_showcase",
                DurationSeconds = 10.0,
                Fps = 10,
                Seed = 1337,
                ModelBaseDirectory = avengerDir
            });
            Assert.All(avShowcase.AudioTelemetry, t => Assert.Equal(EngineSoundProfile.CapitalWarshipCort, t.EngineProfile));
            Assert.Contains(avShowcase.AudioEvents, e =>
                e.Kind == FilmAudioEventKind.SonicFlybyWhoosh &&
                e.EngineProfile == EngineSoundProfile.CapitalWarshipCort &&
                e.Prefer3DStereoFlyby);
            short[] showcasePcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(10.0, avShowcase.AudioTelemetry, avShowcase.AudioEvents, 1337);
            Assert.True(showcasePcm.Max(s => System.Math.Abs((int)s)) > 12_000);

            var avDestruct = FilmStudioRegistry.CreateDirector(new FilmProjectConfig
            {
                ScenarioId = "avenger_battle_damage",
                DurationSeconds = 8.0,
                Fps = 10,
                Seed = 77,
                ModelBaseDirectory = avengerDir
            });
            Assert.All(avDestruct.AudioTelemetry, t => Assert.Equal(EngineSoundProfile.CapitalWarshipCort, t.EngineProfile));

            foreach (var (id, expected) in new[]
            {
                ("sabutai_explosion",     EngineSoundProfile.SmallHeavyAssaultAG),
                ("sparrowhawk_explosion", EngineSoundProfile.SmallInterceptorAW),
                ("piranha_explosion",     EngineSoundProfile.SmallSuperiorityXW),
                ("valkyrie_explosion",    EngineSoundProfile.SmallSuperiorityXW)
            })
            {
                string craftDir = FilmStudioRegistry.ResolveModelDirectoryForScenario(id, AppContext.BaseDirectory);
                var fd = FilmStudioRegistry.CreateDirector(new FilmProjectConfig
                {
                    ScenarioId = id,
                    DurationSeconds = 8.0,
                    Fps = 10,
                    Seed = 404,
                    ModelBaseDirectory = craftDir
                });
                Assert.All(fd.AudioTelemetry, t => Assert.Equal(expected, t.EngineProfile));
                Assert.Contains(fd.AudioEvents, e =>
                    e.Kind == FilmAudioEventKind.SonicFlybyWhoosh &&
                    e.EngineProfile == expected &&
                    e.Prefer3DStereoFlyby);
            }
        }

        string? piranhaDir = FindPiranhaModelDir();
        if (piranhaDir is not null)
        {
            foreach (string scenarioId in new[] { "piranha_canyon_sortie", "piranha_space_patrol" })
            {
                var pDir = FilmStudioRegistry.CreateDirector(new FilmProjectConfig
                {
                    ScenarioId = scenarioId,
                    DurationSeconds = 12.0,
                    Fps = 10,
                    Seed = 314,
                    ModelBaseDirectory = piranhaDir
                });
                Assert.All(pDir.AudioTelemetry, t => Assert.Equal(EngineSoundProfile.SmallSuperiorityXW, t.EngineProfile));
                Assert.Contains(pDir.AudioEvents, e =>
                    e.Kind == FilmAudioEventKind.SonicFlybyWhoosh &&
                    e.EngineProfile == EngineSoundProfile.SmallSuperiorityXW &&
                    e.Prefer3DStereoFlyby);
            }
        }

        string? partisanDir = FindPartisanModelDir();
        if (partisanDir is not null)
        {
            var partisan = FilmStudioRegistry.CreateDirector(new FilmProjectConfig
            {
                ScenarioId = "partisan_urban_ambush",
                DurationSeconds = 10.0,
                Fps = 15,
                Seed = 7742,
                ModelBaseDirectory = partisanDir
            });
            Assert.All(partisan.AudioTelemetry, t => Assert.True(t.IsArmoredGroundVehicle));
            Assert.Contains(partisan.AudioEvents, e =>
                e.Kind == FilmAudioEventKind.SonicFlybyWhoosh &&
                e.EngineProfile == EngineSoundProfile.SmallSuperiorityXW &&
                e.Prefer3DStereoFlyby);
        }
    }

    [Fact]
    public void FilmAudioSampleBank_AllCataloguedWeaponAndVehicleWavsLoadCleanly()
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory(AppContext.BaseDirectory);
        string? isDir   = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory(AppContext.BaseDirectory);
        string? vehDir  = FilmAudioSampleBank.ResolveVehiclesAudioDirectory(AppContext.BaseDirectory);
        if (clanDir is null || isDir is null || vehDir is null) return;

        string[] clanWavs = Directory.GetFiles(clanDir, "*.wav", SearchOption.TopDirectoryOnly);
        string[] isWavs   = Directory.GetFiles(isDir, "*.wav", SearchOption.TopDirectoryOnly);
        string[] vehWavs  = Directory.GetFiles(vehDir, "*.wav", SearchOption.TopDirectoryOnly);

        Assert.Equal(99, clanWavs.Length);
        Assert.Equal(76, isWavs.Length);
        Assert.Equal(17, vehWavs.Length);

        foreach (string path in clanWavs.Concat(isWavs).Concat(vehWavs))
        {
            string dir = Path.GetDirectoryName(path)!;
            string stem = Path.GetFileNameWithoutExtension(path);
            var sample = FilmAudioSampleBank.TryGetSample(stem, dir);
            Assert.NotNull(sample);
            Assert.True(sample!.DurationSeconds > 0.2, $"Unexpected short duration ({sample.DurationSeconds:F2}s) for {path}");
            float peak = sample.Left.Max(System.Math.Abs);
            Assert.True(peak > 0.005f, $"Silent/empty audio in {path} (peak={peak})");
        }

        string modelsDir = ModelRegistry.ResolveModelsDirectory(AppContext.BaseDirectory);
        string catalogPath = Path.Combine(modelsDir, "Audio", "WEAPON_SOUND_CATALOG.md");
        Assert.True(File.Exists(catalogPath), $"Missing catalog file at {catalogPath}");
        string catalogText = File.ReadAllText(catalogPath);
        foreach (string required in new[]
        {
            "clan_gauss_charge_start.wav",
            "clan_gauss_charge_hold_loop.wav",
            "clan_gauss_discharge.wav",
            "mech_stomp_heavy.wav",
            "tank_motor_treads_loop.wav"
        })
        {
            Assert.Contains(required, catalogText);
        }
    }

    [Fact]
    public void FilmAudioSynthesizer_UsesCataloguedWeaponMechAndTankWavsAcrossScenarios()
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory(AppContext.BaseDirectory);
        string? isDir   = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory(AppContext.BaseDirectory);
        string? vehDir  = FilmAudioSampleBank.ResolveVehiclesAudioDirectory(AppContext.BaseDirectory);
        if (clanDir is null || isDir is null || vehDir is null) return;

        var rng = new Random(909);
        float[] bufL = new float[FilmAudioSynthesizer.SampleRate * 4];
        float[] bufR = new float[FilmAudioSynthesizer.SampleRate * 4];
        Assert.True(FilmAudioSampleBank.TryMixGaussWeaponFire(bufL, bufR, FilmAudioSynthesizer.SampleRate, false, 0.2, 0.9f, -0.2f, 1.0f, rng, clanDir, isDir));
        Assert.True(FilmAudioSampleBank.TryMixGaussWeaponFire(bufL, bufR, FilmAudioSynthesizer.SampleRate, true,  1.2, 1.0f,  0.1f, 1.0f, rng, clanDir, isDir));
        Assert.True(FilmAudioSampleBank.TryMixLoopedBurstWithTail(bufL, bufR, FilmAudioSynthesizer.SampleRate, "is_rotary_minigun_start", "is_rotary_minigun_loop", "is_rotary_minigun_tail", 0.3, 1.6, 0.9f, 0f, 1.0f, isDir));
        Assert.True(FilmAudioSampleBank.TryMixLoopedBurstWithTail(bufL, bufR, FilmAudioSynthesizer.SampleRate, null, "clan_beam_laser_loop", "clan_beam_laser_tail", 0.5, 1.8, 0.85f, 0.2f, 1.0f, clanDir));
        Assert.True(bufL.Max(System.Math.Abs) > 0.1f);

        FilmAudioEventKind[] kinds =
        [
            FilmAudioEventKind.SpinalMacCharge,
            FilmAudioEventKind.SpinalMacBlast,
            FilmAudioEventKind.HellgunShot,
            FilmAudioEventKind.PointDefenseShot,
            FilmAudioEventKind.Gau20CannonBurst,
            FilmAudioEventKind.QuadAutocannonRound,
            FilmAudioEventKind.TurretHydraulicSlew,
            FilmAudioEventKind.Arrow4RocketLaunch,
            FilmAudioEventKind.AtlasFootstepHeavy,
            FilmAudioEventKind.AtlasAc20Cannon,
            FilmAudioEventKind.AtlasMediumLaser,
            FilmAudioEventKind.AtlasMissileSalvo,
            FilmAudioEventKind.AtlasAmsCiwsBurst,
            FilmAudioEventKind.GearAndWingFoldServo,
            FilmAudioEventKind.LauncherHydraulicElevate,
            FilmAudioEventKind.BlastDoorOpenClank,
            FilmAudioEventKind.MissileBayDoorServo,
            FilmAudioEventKind.CanopySealServo,
            FilmAudioEventKind.MetalShearSnap,
            FilmAudioEventKind.HullImpactHit
        ];

        foreach (var kind in kinds)
        {
            double dur = kind is FilmAudioEventKind.SpinalMacCharge or FilmAudioEventKind.Gau20CannonBurst or FilmAudioEventKind.AtlasAmsCiwsBurst
                ? 1.5
                : 0.65;
            var ev = new FilmAudioEvent(0.3, kind, 1.0f, 0.1f, 1.0f, dur);
            short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.5, [], [ev], seed: 303);
            int peak = pcm.Max(s => System.Math.Abs((int)s));
            Assert.True(peak > 4_000, $"Expected punchy catalogued WAV output for {kind}, got peak={peak}");
        }

        var tankTelemetry = new List<FilmAudioTelemetry>
        {
            new(0.0, 0.75f, 0.45f, 0f, 0.95f, 0f, 0f, 0, IsTrackedTank: true, VehicleRpm01: 0.70f, VehicleSpeed01: 0.65f, MudSplash01: 0.3f, RocketFlightProximity: 0.8f),
            new(2.0, 0.85f, 0.55f, 0f, 0.95f, 0f, 0f, 0, IsTrackedTank: true, VehicleRpm01: 0.82f, VehicleSpeed01: 0.78f, MudSplash01: 0.4f, RocketFlightProximity: 0.8f)
        };
        short[] tankPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.0, tankTelemetry, [], seed: 404);
        int tankPeak = tankPcm.Max(s => System.Math.Abs((int)s));
        Assert.True(tankPeak > 4_000, $"Expected loud tank_motor_treads_loop + rocket trail mix, got peak={tankPeak}");
    }

    [Fact]
    public void FilmAudioSampleBank_AllCataloguedMechanicalWavsLoadCleanly()
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory(AppContext.BaseDirectory);
        if (mechDir is null) return;

        string audioRoot = Path.GetDirectoryName(mechDir)!;
        Assert.Empty(Directory.GetFiles(audioRoot, "*.wav", SearchOption.TopDirectoryOnly));
        Assert.Empty(Directory.GetFiles(audioRoot, "*.ogg", SearchOption.TopDirectoryOnly));
        Assert.Equal(33, Directory.GetFiles(mechDir, "*.wav", SearchOption.TopDirectoryOnly).Length);

        foreach (string stem in FilmAudioSampleBank.AllMechanicalAudioSamples)
        {
            var sample = FilmAudioSampleBank.TryGetSample(stem, mechDir);
            Assert.NotNull(sample);
            Assert.Equal(22050, sample!.SampleRate);
            Assert.True(sample.DurationSeconds > 0.3, $"Unexpected short duration ({sample.DurationSeconds:F2}s) for {stem}");
            float peak = sample.Left.Max(System.Math.Abs);
            Assert.True(peak > 0.05f, $"Silent/empty audio in {stem} (peak={peak})");
        }

        string catalogText = File.ReadAllText(Path.Combine(audioRoot, "WEAPON_SOUND_CATALOG.md"));
        string libraryText = File.ReadAllText(Path.Combine(audioRoot, "SOUND_LIBRARY.md"));
        foreach (string required in new[]
        {
            "landing_gear_retract.wav",
            "landing_gear_deploy.wav",
            "heavy_locking_arm_door.wav",
            "turret_motor_start.wav",
            "hull_metal_crunch_01.wav"
        })
        {
            Assert.Contains(required, catalogText);
            Assert.Contains(required, libraryText);
        }
    }

    [Fact]
    public void FilmAudioSampleBank_DemolitionChainAndBuildingBlastUseAllSixteenExplosionWavs()
    {
        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory(AppContext.BaseDirectory);
        if (expDir is null) return;

        Assert.Equal(24, FilmAudioSampleBank.AllExplosionSamples.Length);
        foreach (string stem in FilmAudioSampleBank.AllExplosionSamples)
        {
            var sample = FilmAudioSampleBank.TryGetSample(stem, expDir);
            Assert.NotNull(sample);
            Assert.True(sample!.SampleRate is 22050 or 44100, $"Unexpected explosion sample rate {sample.SampleRate} for {stem}");
            Assert.True(sample.DurationSeconds > 1.0, $"Unexpected short explosion {stem} ({sample.DurationSeconds:F2}s)");
        }

        int sr = FilmAudioSynthesizer.SampleRate;
        float[] l = new float[sr * 6];
        float[] r = new float[sr * 6];
        bool ok = FilmAudioSampleBank.TryMixChainedExplosions(
            l, r, sr, ExplosionChainStyle.DemolitionChain,
            startSeconds: 0.4, durationSeconds: 4.4, gain: 1.05f, pan: 0.05f, pitchScale: 1.0f,
            rng: new Random(5150), explosionsDirectory: expDir);
        Assert.True(ok);
        Assert.True(l.Skip((int)(0.4 * sr)).Take(sr).Max(System.Math.Abs) > 0.1f, "Expected strong opening warhead hit in DemolitionChain");
        Assert.True(l.Skip(2 * sr).Take(sr).Max(System.Math.Abs) > 0.05f, "Expected sustained mid-collapse blasts in DemolitionChain");
        Assert.True(l.Skip((int)(3.5 * sr)).Take(sr).Max(System.Math.Abs) > 0.03f, "Expected late collapse tail blasts in DemolitionChain");

        foreach (var kind in new[] { FilmAudioEventKind.BuildingDemolitionBlast, FilmAudioEventKind.SecondaryExplosion })
        {
            double dur = kind == FilmAudioEventKind.BuildingDemolitionBlast ? 4.40 : 1.80;
            var ev = new FilmAudioEvent(0.3, kind, 1.15f, -0.1f, 1.0f, dur);
            short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(5.0, [], [ev], seed: 808);
            int peak = pcm.Max(s => System.Math.Abs((int)s));
            Assert.True(peak > 8_000, $"Expected loud WAV-chained audio for {kind}, got peak={peak}");
        }

        string modelsDir = ModelRegistry.ResolveModelsDirectory(AppContext.BaseDirectory);
        string guidePath = Path.Combine(modelsDir, "Audio", "SOUND_CATALOGING_GUIDE.md");
        Assert.True(File.Exists(guidePath), $"Missing cataloging guide at {guidePath}");
        string guideText = File.ReadAllText(guidePath);
        foreach (string term in new[] { "Stage 1", "Stage 7", "ReadPcm16Wav", "SOUND_LIBRARY.md", "WEAPON_SOUND_CATALOG.md" })
            Assert.Contains(term, guideText);
    }

    [Fact]
    public void FilmAudioSynthesizer_ReplacesAllEligibleSynthesizedEventsWithRealLibraryWavs()
    {
        if (FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory(AppContext.BaseDirectory) is null)
            return;

        FilmAudioEventKind[] newlyReplaced =
        [
            FilmAudioEventKind.PowerDownSpool,
            FilmAudioEventKind.PowerFlickerBuzz,
            FilmAudioEventKind.HullBreachDecompression,
            FilmAudioEventKind.ReactorOverloadAlarm,
            FilmAudioEventKind.ReactorBreachDetonation,
            FilmAudioEventKind.JetAfterburnerIgnite,
            FilmAudioEventKind.HeadlightRelayClick,
            FilmAudioEventKind.RadarTrackPing,
            FilmAudioEventKind.PiranhaAerialHit,
            FilmAudioEventKind.MissileFinDeploySnap
        ];

        foreach (var kind in newlyReplaced)
        {
            double dur = kind == FilmAudioEventKind.ReactorBreachDetonation ? 3.5 : 0.85;
            var ev = new FilmAudioEvent(0.3, kind, 1.0f, 0.1f, 1.0f, dur);
            short[] pcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(4.2, [], [ev], seed: 919);
            int peak = pcm.Max(s => System.Math.Abs((int)s));
            Assert.True(peak > 3_000, $"Expected non-silent real WAV replacement output for {kind}, got peak={peak}");
        }

        var mechTelemetry = new List<FilmAudioTelemetry>
        {
            new(0.0, 0.75f, 0.3f, 2.5f, 0.92f, 0f, 0f, 0, IsBattleMech: true),
            new(2.0, 0.80f, 0.3f, 2.5f, 0.92f, 0f, 0f, 0, IsBattleMech: true)
        };
        short[] mechPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.0, mechTelemetry, [], seed: 101);
        Assert.True(mechPcm.Max(s => System.Math.Abs((int)s)) > 1_000, "Expected ENGINEINTFALC mech bed > 1000");

        var missileBedTelemetry = new List<FilmAudioTelemetry>
        {
            new(0.0, 0f, 0f, 0f, 0f, 0f, 0f, 6),
            new(2.0, 0f, 0f, 0f, 0f, 0f, 0f, 6)
        };
        short[] mslPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.0, missileBedTelemetry, [], seed: 202);
        Assert.True(mslPcm.Max(s => System.Math.Abs((int)s)) > 1_000, "Expected is_rocket_flight_trail_loop active missile bed > 1000");
    }

    [Fact]
    public void FilmAudioSampleBank_AllNewlyCataloguedLibraryCategoriesLoadCleanly()
    {
        var categoryChecks = new (string? Dir, int ExpectedCount)[]
        {
            (FilmAudioSampleBank.ResolvePropulsionAudioDirectory(AppContext.BaseDirectory), 8),
            (FilmAudioSampleBank.ResolveImpactsAudioDirectory(AppContext.BaseDirectory), 24),
            (FilmAudioSampleBank.ResolveSpacecraftWeaponsDirectory(AppContext.BaseDirectory), 34),
            (FilmAudioSampleBank.ResolveCockpitUiAudioDirectory(AppContext.BaseDirectory), 47),
            (FilmAudioSampleBank.ResolveAmbienceAudioDirectory(AppContext.BaseDirectory), 17),
            (FilmAudioSampleBank.ResolveVoicesAndDroidsDirectory(AppContext.BaseDirectory), 25),
        };
        if (categoryChecks.Any(c => c.Dir is null)) return;

        foreach (var (dir, expectedCount) in categoryChecks)
        {
            string[] wavs = Directory.GetFiles(dir!, "*.wav", SearchOption.TopDirectoryOnly);
            Assert.Equal(expectedCount, wavs.Length);
            foreach (string path in wavs)
            {
                string stem = Path.GetFileNameWithoutExtension(path);
                var sample = FilmAudioSampleBank.TryGetSample(stem, dir);
                Assert.NotNull(sample);
                Assert.True(sample!.DurationSeconds > 0.01, $"Empty duration for {path}");
                float peak = System.Math.Max(sample.Left.Max(System.Math.Abs), sample.Right.Max(System.Math.Abs));
                Assert.True(peak > 0.005f, $"Silent/empty audio in {path} (peak={peak})");
            }
        }

        var groundTelemetry = new List<FilmAudioTelemetry>
        {
            new(0.0, 0.70f, 0.4f, 0f, 0.90f, 0f, 0f, 0, IsArmoredGroundVehicle: true, VehicleRpm01: 0.75f, VehicleSpeed01: 0.65f),
            new(2.0, 0.75f, 0.4f, 0f, 0.90f, 0f, 0f, 0, IsArmoredGroundVehicle: true, VehicleRpm01: 0.80f, VehicleSpeed01: 0.70f),
        };
        short[] groundPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.0, groundTelemetry, [], seed: 303);
        int groundPeak = groundPcm.Max(s => System.Math.Abs((int)s));
        Assert.True(groundPeak > 3_000, $"Expected wheeled_vehicle_engine_loop continuous bed > 3000, got peak={groundPeak}");

        var revEv = new FilmAudioEvent(0.2, FilmAudioEventKind.DieselEngineRevSurge, 1.0f, 0f, 1.0f, 1.5);
        short[] revPcm = FilmAudioSynthesizer.SynthesizeStereoPcm16(2.2, [], [revEv], seed: 304);
        int revPeak = revPcm.Max(s => System.Math.Abs((int)s));
        Assert.True(revPeak > 3_000, $"Expected wheeled_vehicle_engine_start rev surge > 3000, got peak={revPeak}");
    }

    [Fact]
    public void AtlasLegIkSolver_HitsExactAnkleAndGroundTargetsAcrossPoses()
    {
        double UnevenGround(double x, double z) =>
            0.12 * System.Math.Sin(x * 0.25) + 0.18 * System.Math.Cos(z * 0.18);

        var testCases = new (AtlasFootTarget L, AtlasFootTarget R, Vec3 Pelvis, double Yaw, double Pitch, double Roll)[]
        {
            // Flat ground neutral & walking strides
            (new(6.75, 0.0, 0.0,  2.0),         new(1.65, 0.0, 0.0, -2.0),         new(4.20, 9.20, 0.0),   0.0, 0.0,  0.0),
            (new(6.75, 2.4, 0.0,  3.0),         new(1.65, -1.8, 0.0, -3.0),        new(4.20, 8.95, 0.3),   4.0, 2.5,  1.5),
            (new(6.75, 1.2, 1.35, 3.0, -10.0),  new(1.65, -0.5, 0.0, -3.0),        new(1.90, 9.00, 0.35), -5.0, 3.0, -3.5),
            (new(6.75, -1.2, 0.0, 3.0),         new(1.65, 2.1, 1.10, -3.0, +14.0), new(6.40, 8.90, 0.45),  5.0, 2.5,  3.5),
            // Wide dynamic combat pose + crouch
            (new(7.65, 19.2, 0.0, 26.0),        new(1.45, 16.2, 0.0, -10.0),       new(4.55, 8.35, 17.7), 14.0, 4.0, -2.5),
            (new(7.65, 19.2, 0.0, 26.0),        new(1.45, 16.2, 0.0, -10.0),       new(4.55, 7.60, 17.7), 16.0, 6.0, -3.0),
            // Heel-first & toe-off extremes on uneven terrain
            (new(3.8,  5.0, 0.0, 12.0, -12.0),  new(-1.8, 3.2, 0.0, -8.0, +16.0),  new(1.00, 8.85, 4.1),   8.0, 2.0,  1.0),
            (new(2.8,  8.5, 0.8, -5.0, +12.0),  new(-2.4, 7.0, 0.0,  4.0,  -8.0),  new(0.20, 9.10, 7.7),  -6.0, 3.5, -2.0),
            (new(4.5, -6.0, 0.0, 18.0,  0.0, 4),new(-1.5,-7.5, 0.0,-14.0,  0.0,-4),new(1.50, 8.55,-6.75), 10.0, 4.0,  0.0),
            (new(5.2, 12.0, 0.0, 24.0),         new(-0.8,10.0, 0.5, -12.0),        new(2.20, 8.80, 11.0), 12.0, 3.0,  2.0),
        };

        for (int pass = 0; pass < 2; pass++)
        {
            Func<double, double, double> sampler = pass == 0 ? (_, _) => 0.0 : UnevenGround;
            foreach (var tc in testCases)
            {
                var res = AtlasLegIkSolver.Solve(
                    tc.L, tc.R, tc.Pelvis, tc.Pitch, tc.Yaw, tc.Roll,
                    AtlasMechPose.NeutralStanding, sampler);

                double expectedLG = AtlasLegIkSolver.SampleFootGroundY(tc.L.WorldX, tc.L.WorldZ, tc.L.FootYawDeg, sampler);
                double expectedRG = AtlasLegIkSolver.SampleFootGroundY(tc.R.WorldX, tc.R.WorldZ, tc.R.FootYawDeg, sampler);

                // Exact ankle XZ alignment (< 2 mm!)
                Vec3 lAnkle = res.WorldState.LeftLowerLeg.TransformPoint(Vec3.Zero);
                Vec3 rAnkle = res.WorldState.RightLowerLeg.TransformPoint(Vec3.Zero);
                Assert.True(System.Math.Abs(lAnkle.X - tc.L.WorldX) < 0.002, $"Left ankle X drift: {lAnkle.X} vs {tc.L.WorldX}");
                Assert.True(System.Math.Abs(lAnkle.Z - tc.L.WorldZ) < 0.002, $"Left ankle Z drift: {lAnkle.Z} vs {tc.L.WorldZ}");
                Assert.True(System.Math.Abs(rAnkle.X - tc.R.WorldX) < 0.002, $"Right ankle X drift: {rAnkle.X} vs {tc.R.WorldX}");
                Assert.True(System.Math.Abs(rAnkle.Z - tc.R.WorldZ) < 0.002, $"Right ankle Z drift: {rAnkle.Z} vs {tc.R.WorldZ}");

                // Exact ground contact & clearance (< 2 mm!)
                double expectedLY = expectedLG + tc.L.ClearanceY;
                double expectedRY = expectedRG + tc.R.ClearanceY;
                Assert.True(System.Math.Abs(res.LeftFoot.LowestSoleY - expectedLY) < 0.002,
                    $"Left sole Y {res.LeftFoot.LowestSoleY:F4} != expected {expectedLY:F4}");
                Assert.True(System.Math.Abs(res.RightFoot.LowestSoleY - expectedRY) < 0.002,
                    $"Right sole Y {res.RightFoot.LowestSoleY:F4} != expected {expectedRY:F4}");

                // Knees never hyperextend or bend backwards
                Assert.InRange(res.Pose.LeftKneePitchDeg,  4.0, 115.0);
                Assert.InRange(res.Pose.RightKneePitchDeg, 4.0, 115.0);
            }
        }
    }

    [Fact]
    public void AtlasFullMarchAndAlphaStrike_LocksFeetZeroSlipTriggersGroundHitsAndFiresAlphaStrike()
    {
        string? atlasDir = FindAtlasModelDir();
        if (atlasDir is null) return;

        var cfg = new FilmProjectConfig
        {
            ScenarioId = "atlas_march_and_alpha_strike",
            DurationSeconds = 14.0,
            Fps = 15,
            Seed = 99,
            ModelBaseDirectory = atlasDir
        };
        var dir = (AtlasShowcaseDirector)FilmStudioRegistry.CreateDirector(cfg);
        Assert.Equal(AtlasClipKind.FullMarchAndAlphaStrike, dir.ClipKind);
        Assert.Equal(210, dir.Frames.Count);

        var plantedLockedAnchors = new List<Vec3>(2);
        int combatStartFrame = (int)(dir.Frames.Count * (15.6 / 28.0));

        for (int f = 0; f < dir.Frames.Count; f++)
        {
            var footDraws = dir.Frames[f].Meshes.Where(m => m.AssetId == AtlasFilmActor.FootAsset).ToList();
            Assert.Equal(2, footDraws.Count);

            double y0 = AtlasMechRig.ComputeFootLowestSoleY(footDraws[0].ModelMatrix);
            double y1 = AtlasMechRig.ComputeFootLowestSoleY(footDraws[1].ModelMatrix);

            // Never sink below boulevard concrete (Y = 0), and at least one foot is always planted!
            Assert.True(y0 >= -0.015 && y1 >= -0.015, $"Frame {f}: foot sunk below ground (y0={y0:F4}, y1={y1:F4})");
            Assert.True(System.Math.Min(y0, y1) <= 0.025, $"Frame {f}: both feet floating (y0={y0:F4}, y1={y1:F4})");

            // Once in Dynamic Combat Pose & Alpha Strike, BOTH feet remain simultaneously planted with zero XZ slip
            if (f >= combatStartFrame)
            {
                Assert.True(y0 <= 0.025 && y1 <= 0.025, $"Combat frame {f}: foot lifted during alpha strike (y0={y0:F4}, y1={y1:F4})");
                var p0 = AtlasMechRig.ComputeFootSoleCenter(footDraws[0].ModelMatrix);
                var p1 = AtlasMechRig.ComputeFootSoleCenter(footDraws[1].ModelMatrix);
                if (plantedLockedAnchors.Count == 0)
                {
                    plantedLockedAnchors.Add(p0);
                    plantedLockedAnchors.Add(p1);
                }
                else
                {
                    double slip0 = System.Math.Sqrt(System.Math.Pow(p0.X - plantedLockedAnchors[0].X, 2) + System.Math.Pow(p0.Z - plantedLockedAnchors[0].Z, 2));
                    double slip1 = System.Math.Sqrt(System.Math.Pow(p1.X - plantedLockedAnchors[1].X, 2) + System.Math.Pow(p1.Z - plantedLockedAnchors[1].Z, 2));
                    Assert.True(slip0 < 0.01 && slip1 < 0.01, $"Combat frame {f}: foot slipped (slip0={slip0:F4}, slip1={slip1:F4})");
                }
            }
        }

        Assert.True(dir.AudioEvents.Count(e => e.Kind == FilmAudioEventKind.AtlasFootstepHeavy) >= 7,
            "Expected >= 7 ground-hit footstep audio events from march + combat pivot");
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.AtlasMediumLaser);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.AtlasAc20Cannon);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.AtlasMissileSalvo);
        Assert.Contains(dir.AudioEvents, e => e.Kind == FilmAudioEventKind.AtlasTargetDetonation);
    }

    [Fact]
    public void AtlasMissiles_StabilizeNoseFirstAlongVelocityVectorAndStrikeTargetHeadOn()
    {
        // 1. Verify BuildOrientedMatrix locks local +Z nose onto unitForward across steep climbs, dives, and roll
        Vec3[] dirs =
        [
            new Vec3(0.35, 0.70, 0.62).Normalized(),
            new Vec3(-0.42, -0.65, 0.63).Normalized(),
            new Vec3(0.0, 0.99, 0.14).Normalized(),
            new Vec3(0.18, -0.45, 0.87).Normalized()
        ];
        foreach (var d in dirs)
        {
            foreach (double roll in new[] { 0.0, 45.0, 180.0, 540.0, 1080.0 })
            {
                Mat4 m = AtlasShowcaseDirector.BuildOrientedMatrix(new Vec3(4, 12, 30), d, roll);
                Vec3 nose = m.TransformDirection(Vec3.UnitZ).Normalized();
                double dot = Vec3.Dot(nose, d);
                Assert.True(dot > 0.9999, $"Missile nose {nose} misaligned from velocity {d} (dot={dot:F6}, roll={roll})");
            }
        }

        // 2. Verify EvaluateGuidedCubic exits cleanly along canted launcher tube and dives nose-first at impact
        Vec3 p0 = new(2.2, 13.0, 21.0);
        Vec3 launchDir = new Vec3(-0.34, 0.21, 0.91).Normalized();
        Vec3 p3 = new(6.5, 4.8, 107.2);
        Vec3 p1 = p0 + launchDir * 18.0;
        Vec3 p2 = p3 + new Vec3(0.6, 16.0, -26.0);
        var (_, fwdStart) = AtlasShowcaseDirector.EvaluateGuidedCubic(p0, p1, p2, p3, 0.0);
        var (_, fwdEnd)   = AtlasShowcaseDirector.EvaluateGuidedCubic(p0, p1, p2, p3, 1.0);
        Assert.True(Vec3.Dot(fwdStart, launchDir) > 0.999, $"Launch exit tangent {fwdStart} vs launcher {launchDir}");
        Assert.True(Vec3.Dot(fwdEnd, (p3 - p2).Normalized()) > 0.999, $"Terminal dive tangent {fwdEnd}");

        // 3. Simulate full scenario and verify every in-flight SalvoRocket faces nose-first along velocity -> bunker
        string? atlasDir = FindAtlasModelDir();
        if (atlasDir is null) return;

        var cfg = new FilmProjectConfig
        {
            ScenarioId = "atlas_march_and_alpha_strike",
            DurationSeconds = 14.0,
            Fps = 15,
            Seed = 1337,
            ModelBaseDirectory = atlasDir
        };
        var dir = (AtlasShowcaseDirector)FilmStudioRegistry.CreateDirector(cfg);

        int checkedMissiles = 0;
        int terminalChecked = 0;
        int salvoStartFrame = (int)(dir.Frames.Count * (22.35 / 28.0));
        int terminalFrame   = (int)(dir.Frames.Count * (25.80 / 28.0));
        for (int f = salvoStartFrame; f < dir.Frames.Count; f++)
        {
            foreach (var draw in dir.Frames[f].Meshes.Where(m => m.AssetId == AtlasCitadelEnvironment.SalvoRocketAssetId))
            {
                checkedMissiles++;
                Vec3 nose = draw.ModelMatrix.TransformDirection(Vec3.UnitZ).Normalized();
                Assert.True(nose.Z > 0.55, $"Frame {f}: missile pointing sideways/backwards (nose={nose})");
                if (f >= terminalFrame)
                {
                    terminalChecked++;
                    Assert.True(nose.Z > 0.55 && nose.Y < 0.05, $"Terminal frame {f}: missile not diving nose-first into target (nose={nose})");
                }
            }
        }
        Assert.True(checkedMissiles > 20, "Expected in-flight salvo rockets during salvo window");
        Assert.True(terminalChecked > 5, "Expected terminal-phase rockets diving nose-first into bunker");
    }

    private static string? FindAtlasModelDir()
    {
        var cur = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string c = Path.Combine(cur.FullName, "Models", "Mechs", "Assault", "Atlas");
            if (File.Exists(Path.Combine(c, "AtlasMW4-Torso_Modernized.tdcad"))) return c;
            cur = cur.Parent;
        }
        return null;
    }
}

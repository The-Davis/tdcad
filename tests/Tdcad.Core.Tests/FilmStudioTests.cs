using Tdcad.Core.FilmStudio;
using Tdcad.Core.Interop.LDraw;

namespace Tdcad.Core.Tests;

public sealed class FilmStudioTests
{
    private static string? FindAvengerModelDir()
    {
        var cur = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Avenger Class Battlecruiser");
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
}

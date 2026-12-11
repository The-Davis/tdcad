using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Per-section 6-DOF rigid-body breakup tracker for one of the 11 modular assemblies
/// of a shattering Kirov Class Destroyer.
/// </summary>
public sealed class KirovSectionBody
{
    public required string AssetId { get; init; }
    public Vec3 Pos { get; set; }
    public Vec3 Vel { get; set; }
    public Vec3 RotDeg { get; set; }
    public Vec3 AngVelDeg { get; set; }
    public Vec3 Scale { get; set; } = Vec3.One;
    public bool EmitFire { get; set; } = true;
    public bool EmitSmoke { get; set; } = true;
    public float Charred01 { get; set; } = 0.65f;
    public float HeatGlow01 { get; set; } = 0.95f;
}

/// <summary>
/// Live propulsion and weapon state of a Kirov Class Destroyer actor.
/// </summary>
public sealed class KirovActorState
{
    public string ActorId { get; init; } = "kirov_destroyer_1";
    public Mat4 WorldTransform { get; set; } = Mat4.Identity;
    public Vec3 WorldPosition { get; set; }
    public Vec3 WorldVelocity { get; set; }
    public double ShipScale { get; set; } = 4.9672;
    public float EngineThrottle01 { get; set; } = 0.65f;
    public float EnginePulsePhase { get; set; }
}

/// <summary>
/// Damage, power blackout, overload, and 11-section cataclysmic breakup state for a Kirov Class Destroyer.
/// </summary>
public sealed class KirovDestructionState
{
    public float PowerLevel01 { get; set; } = 1.0f;
    public float HullCharred01 { get; set; } = 0.0f;
    public float OverloadGlow01 { get; set; } = 0.0f;
    public bool IsBrokenUp { get; set; }
    public List<KirovSectionBody> BrokenSections { get; } = [];
    public List<KirovSectionBody> DebrisChunks { get; } = [];
}

/// <summary>
/// Modular Film Studio asset loader, intact emitter, and 11-section cataclysmic break-apart rig
/// for the modernized Kirov Class Destroyer (<c>Kirov.tdcad</c>).
/// </summary>
public static class KirovShipRig
{
    public const string AssetHead             = "kirov_head";
    public const string AssetSpine1           = "kirov_spine1";
    public const string AssetSpine2           = "kirov_spine2";
    public const string AssetRearCitadel      = "kirov_rear_citadel";
    public const string AssetRearSkeleton     = "kirov_rear_skeleton";
    public const string AssetTopBottomDeck    = "kirov_top_bottom_deck";
    public const string AssetSideDeckL        = "kirov_side_deck_l";
    public const string AssetSideDeckR        = "kirov_side_deck_r";
    public const string AssetDebrisArmorSlab  = "kirov_debris_armor_slab";
    public const string AssetDebrisGirder     = "kirov_debris_girder";

    public static readonly Vec3 KirovEngineCenterLocal  = new(5.5, -1.8, -42.5);
    public static readonly Vec3 KirovMidshipCenterLocal = new(5.5,  0.5,   2.0);

    // 6 Defensive Pulse-Laser Turret Muzzles in Kirov ship-local 0.10 CAD coordinates
    public static readonly Vec3[] KirovPulseLaserMuzzlesLocal =
    [
        new( 1.65, 4.35,  23.55), // Fore dorsal PD port
        new( 9.35, 4.35,  23.55), // Fore dorsal PD starboard
        new(-1.65, 2.10,  19.00), // Cheek twin-cannon port
        new(12.65, 2.10,  19.00), // Cheek twin-cannon starboard
        new(10.45, 4.15, -13.35), // Citadel PD starboard
        new( 0.55, 4.15, -13.35), // Citadel PD port
    ];

    public sealed record SectionMountSpec(string AssetId, Vec3 Pos, Vec3 RotDeg, Vec3 ExplosionBiasDir);

    // Exact 11 modular structural mounts in Kirov ship-local 0.10 CAD coordinates
    public static readonly SectionMountSpec[] SectionMounts =
    [
        new(AssetHead,          new( 7.5000,  0.0000,  21.0), new(0, 0,    0), new( 0.0,  0.2,  1.2)),
        new(AssetSpine1,        new( 4.5000,  0.0000,  -2.5), new(0, 0,    0), new(-0.5,  0.5,  0.2)),
        new(AssetSpine2,        new( 2.0000,  0.0000,  -2.5), new(0, 0,    0), new( 0.5, -0.4,  0.2)),
        new(AssetRearCitadel,   new( 7.5000,  0.0000, -15.0), new(0, 0,    0), new( 0.0,  0.8, -0.7)),
        new(AssetRearSkeleton,  new( 5.5000, -0.8000, -21.5), new(0, 0,    0), new( 0.0, -0.3, -1.2)),
        new(AssetTopBottomDeck, new( 5.5000,  4.8000, -36.5), new(0, 0,    0), new( 0.0,  1.4, -0.9)),
        new(AssetTopBottomDeck, new( 5.5000, -8.4000, -36.5), new(0, 0, -180), new( 0.0, -1.4, -0.9)),
        new(AssetSideDeckL,     new(16.7837,  2.2630, -36.5), new(0, 0,  -37), new( 1.2,  0.9, -0.8)),
        new(AssetSideDeckR,     new(-5.7688,  2.1856, -36.5), new(0, 0,   37), new(-1.2,  0.9, -0.8)),
        new(AssetSideDeckR,     new(16.8094, -5.8431, -36.5), new(0, 0, -143), new( 1.2, -0.9, -0.8)),
        new(AssetSideDeckL,     new(-5.7946, -5.7657, -36.5), new(0, 0,  143), new(-1.2, -0.9, -0.8)),
    ];

    public static void LoadAssets(FilmAssetLibrary library, string kirovDirectory)
    {
        if (library.Assets.ContainsKey(AssetHead))
            return;

        LoadSimple(library, kirovDirectory, "Kirov_head_Modernized.tdcad", AssetHead);
        LoadSimple(library, kirovDirectory, "Kirov_spine1_Modernized.tdcad", AssetSpine1);
        LoadSimple(library, kirovDirectory, "Kirov_spine2_Modernized.tdcad", AssetSpine2);
        LoadSimple(library, kirovDirectory, "Kirov_rearskeleton_Modernized.tdcad", AssetRearSkeleton);
        LoadSimple(library, kirovDirectory, "Kirov_top-bottomdeck_Modernized.tdcad", AssetTopBottomDeck);
        LoadSimple(library, kirovDirectory, "Kirov_side-deckl_Modernized.tdcad", AssetSideDeckL);
        LoadSimple(library, kirovDirectory, "Kirov_side-deckr_Modernized.tdcad", AssetSideDeckR);

        // Kirov_rear_Modernized contains external REFs to skeleton/decks; load core citadel cleanly alone
        string rearPath = Path.Combine(kirovDirectory, "Kirov_rear_Modernized.tdcad");
        var rearDoc = TdcadParser.Parse(File.ReadAllText(rearPath), rearPath);
        var filteredRear = new TdcadDocument { FilePath = rearPath };
        foreach (var kv in rearDoc.Materials) filteredRear.Materials[kv.Key] = kv.Value;
        foreach (var kv in rearDoc.Layers) filteredRear.Layers[kv.Key] = kv.Value;
        foreach (var kv in rearDoc.Submodels) filteredRear.Submodels[kv.Key] = kv.Value;
        foreach (var line in rearDoc.Lines)
        {
            if (line.Element is RefElement r && !r.Target.StartsWith('#'))
                continue;
            filteredRear.Lines.Add(line);
        }
        var builtRear = SceneBuilder.Build(filteredRear);
        ResolveTexturesAbsolute(builtRear, kirovDirectory);
        library.Assets[AssetRearCitadel] = builtRear;

        library.Assets[AssetDebrisArmorSlab] = BuildDebrisSlabScene();
        library.Assets[AssetDebrisGirder] = BuildDebrisGirderScene();
    }

    private static void LoadSimple(FilmAssetLibrary library, string dir, string fileName, string assetId)
    {
        string path = Path.Combine(dir, fileName);
        var doc = TdcadParser.Parse(File.ReadAllText(path), path);
        var scene = SceneBuilder.Build(doc);
        ResolveTexturesAbsolute(scene, dir);
        library.Assets[assetId] = scene;
    }

    private static void ResolveTexturesAbsolute(BuiltScene scene, string baseDir)
    {
        if (string.IsNullOrWhiteSpace(baseDir)) return;
        foreach (var mat in scene.Materials.Values)
        {
            if (!string.IsNullOrWhiteSpace(mat.TexturePath) && !Path.IsPathRooted(mat.TexturePath))
                mat.TexturePath = Path.GetFullPath(Path.Combine(baseDir, mat.TexturePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    private static BuiltScene BuildDebrisSlabScene()
    {
        var doc = new TdcadDocument();
        doc.Materials["kdb_bronze"] = new MaterialDef { Name = "kdb_bronze", Color = new Color4(0.58f, 0.48f, 0.36f, 1f), Roughness = 0.44f, Metallic = 0.65f };
        doc.Materials["kdb_cobalt"] = new MaterialDef { Name = "kdb_cobalt", Color = new Color4(0.24f, 0.34f, 0.48f, 1f), Roughness = 0.42f, Metallic = 0.72f };
        doc.Materials["kdb_char"]   = new MaterialDef { Name = "kdb_char",   Color = new Color4(0.14f, 0.14f, 0.16f, 1f), Roughness = 0.78f, Metallic = 0.62f };
        doc.Materials["kdb_molten"] = new MaterialDef { Name = "kdb_molten", Color = new Color4(1.00f, 0.44f, 0.10f, 1f), Roughness = 0.22f, Metallic = 0.15f, Emissive = 3.2f };

        doc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new BoxElement { Material = "kdb_bronze", Position = Vec3.Zero,              Size = new Vec3(14.0, 1.4, 11.5) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new BoxElement { Material = "kdb_char",   Position = new Vec3(0.5, -0.85, 0.4), Size = new Vec3(11.0, 0.7, 9.2) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new BoxElement { Material = "kdb_cobalt", Position = new Vec3(0.0,  0.90, 0.0), Size = new Vec3(4.5, 0.45, 9.8) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 4, Element = new BoxElement { Material = "kdb_molten", Position = new Vec3(-7.1, 0.0, 0.0),  Size = new Vec3(0.85, 1.5, 10.2) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildDebrisGirderScene()
    {
        var doc = new TdcadDocument();
        doc.Materials["kdb_steel"]  = new MaterialDef { Name = "kdb_steel",  Color = new Color4(0.24f, 0.27f, 0.32f, 1f), Roughness = 0.50f, Metallic = 0.85f };
        doc.Materials["kdb_molten"] = new MaterialDef { Name = "kdb_molten", Color = new Color4(1.00f, 0.48f, 0.12f, 1f), Roughness = 0.20f, Metallic = 0.18f, Emissive = 2.8f };
        doc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new BoxElement { Material = "kdb_steel",  Position = Vec3.Zero,            Size = new Vec3(1.8, 1.8, 18.0) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new BoxElement { Material = "kdb_steel",  Position = new Vec3(0, 0, -4.5),     Size = new Vec3(7.2, 1.2, 1.4) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new BoxElement { Material = "kdb_molten", Position = new Vec3(0, 0, 9.1),      Size = new Vec3(2.0, 2.0, 0.9) } });
        return SceneBuilder.Build(doc);
    }

    public static void TriggerCataclysmicBreakup(
        KirovDestructionState dmg,
        Mat4 shipWorldAtImpact,
        double shipScale,
        Vec3 impactWorldPos,
        Vec3 shipVel,
        Random rng)
    {
        if (dmg.IsBrokenUp)
            return;

        dmg.IsBrokenUp = true;
        dmg.PowerLevel01 = 0.0f;
        dmg.HullCharred01 = 0.92f;
        dmg.OverloadGlow01 = 0.0f;

        Vec3 uniformScale = new(shipScale, shipScale, shipScale);
        foreach (var spec in SectionMounts)
        {
            Mat4 localM = Mat4.FromTRS(spec.Pos, spec.RotDeg, Vec3.One);
            Mat4 worldM = shipWorldAtImpact * localM;
            Vec3 worldPos = new(worldM.M03, worldM.M13, worldM.M23);
            Vec3 rot = worldM.ExtractEulerDeg();

            Vec3 radial = (worldPos - impactWorldPos);
            if (radial.LengthSquared < 1.0)
                radial = spec.ExplosionBiasDir;
            Vec3 biasWorld = shipWorldAtImpact.TransformDirection(spec.ExplosionBiasDir).Normalized();
            Vec3 blastDir = (radial.Normalized() * 0.55 + biasWorld * 0.65).Normalized();
            double speed = 38.0 + rng.NextDouble() * 44.0;

            dmg.BrokenSections.Add(new KirovSectionBody
            {
                AssetId = spec.AssetId,
                Pos = worldPos,
                Vel = shipVel * 0.65 + blastDir * speed,
                RotDeg = rot,
                AngVelDeg = new Vec3(
                    (rng.NextDouble() - 0.5) * 44.0,
                    (rng.NextDouble() - 0.5) * 38.0,
                    (rng.NextDouble() - 0.5) * 48.0),
                Scale = uniformScale,
                EmitFire = true,
                EmitSmoke = true,
                Charred01 = 0.62f,
                HeatGlow01 = 1.0f
            });
        }

        // Spawn 64 massive flying armor hull plates & glowing superstructure girders
        for (int i = 0; i < 64; i++)
        {
            Vec3 d = RandomUnitSphere(rng);
            double spd = 34.0 + rng.NextDouble() * 88.0;
            bool isSlab = rng.NextDouble() < 0.65;
            double s = 0.75 + rng.NextDouble() * 1.15;
            dmg.DebrisChunks.Add(new KirovSectionBody
            {
                AssetId = isSlab ? AssetDebrisArmorSlab : AssetDebrisGirder,
                Pos = impactWorldPos + d * (8.0 + rng.NextDouble() * 46.0),
                Vel = shipVel * 0.55 + d * spd,
                RotDeg = new Vec3(rng.NextDouble() * 360.0, rng.NextDouble() * 360.0, rng.NextDouble() * 360.0),
                AngVelDeg = new Vec3(
                    (rng.NextDouble() - 0.5) * 210.0,
                    (rng.NextDouble() - 0.5) * 210.0,
                    (rng.NextDouble() - 0.5) * 210.0),
                Scale = new Vec3(s, s, s),
                Charred01 = 0.78f,
                HeatGlow01 = 0.85f + (float)rng.NextDouble() * 0.15f
            });
        }
    }

    public static void StepBreakup(KirovDestructionState dmg, double dt)
    {
        if (!dmg.IsBrokenUp)
            return;

        foreach (var sec in dmg.BrokenSections)
        {
            sec.Pos += sec.Vel * dt;
            sec.RotDeg += sec.AngVelDeg * dt;
            sec.HeatGlow01 = MathF.Max(0f, sec.HeatGlow01 - (float)(dt * 0.14));
        }

        foreach (var chunk in dmg.DebrisChunks)
        {
            chunk.Pos += chunk.Vel * dt;
            chunk.RotDeg += chunk.AngVelDeg * dt;
            chunk.HeatGlow01 = MathF.Max(0f, chunk.HeatGlow01 - (float)(dt * 0.18));
        }
    }

    public static void EmitIntoFrame(
        FilmFrameState frame,
        KirovActorState actor,
        KirovDestructionState dmg,
        double timeSec,
        Random rng)
    {
        float pwr = System.Math.Clamp(dmg.PowerLevel01, 0f, 1f);
        float albedo = 1.0f - dmg.HullCharred01 * 0.42f - (1.0f - pwr) * 0.22f;
        float ovl = System.Math.Clamp(dmg.OverloadGlow01, 0f, 1f);
        float pulseWave = 0.5f + 0.5f * MathF.Sin(actor.EnginePulsePhase);

        var matOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["kr_engine_plasma"] = new(pwr * (0.85f + actor.EngineThrottle01 * 1.15f + pulseWave * 0.45f) + ovl * 2.5f, ovl * 1.6f, 0.25f, 0.82f, 1.00f, 0.4f + ovl * 0.5f),
            ["kr_sensor_lit"]    = new(pwr + ovl * 1.5f, 0f, 1f, 0.8f, 0.6f, 0f),
            ["kr_glow_cyan"]     = new(pwr + ovl * 2.0f, 0f, 0.3f, 0.9f, 1.0f, 0f),
            ["kr_glow_amber"]    = new(pwr + ovl * 2.2f, 0f, 1.0f, 0.65f, 0.2f, 0f)
        };

        if (!dmg.IsBrokenUp)
        {
            float globalEm = pwr + ovl * 2.2f;
            foreach (var spec in SectionMounts)
            {
                Mat4 m = actor.WorldTransform * Mat4.FromTRS(spec.Pos, spec.RotDeg, Vec3.One);
                frame.Meshes.Add(new MeshDrawCall(spec.AssetId, m, matOverrides, globalEm, albedo));
            }

            if (pwr > 0.15f)
            {
                Vec3 engPos = actor.WorldTransform.TransformPoint(KirovEngineCenterLocal);
                Vec3 exhaustDir = actor.WorldTransform.TransformDirection(new Vec3(0, 0, -1)).Normalized();
                for (int k = 0; k < 4; k++)
                {
                    Vec3 jitter = new((rng.NextDouble() - 0.5) * 14.0, (rng.NextDouble() - 0.5) * 10.0, 0);
                    double dist = 4.0 + rng.NextDouble() * 34.0 * actor.EngineThrottle01;
                    frame.Particles.Add(new VfxParticle(
                        engPos + exhaustDir * dist + jitter,
                        exhaustDir * 55.0 + actor.WorldVelocity * 0.2,
                        (float)(6.5 + rng.NextDouble() * 5.0), 0.08f,
                        0.28f, 0.78f, 1.00f,
                        0.72f * pwr, 0.82f));
                }
            }
        }
        else
        {
            foreach (var sec in dmg.BrokenSections)
            {
                float secAl = 1.0f - sec.Charred01 * 0.45f;
                float secEm = 0.12f + sec.HeatGlow01 * 1.55f;
                Mat4 m = Mat4.FromTRS(sec.Pos, sec.RotDeg, sec.Scale);
                frame.Meshes.Add(new MeshDrawCall(sec.AssetId, m, matOverrides, secEm, secAl));
            }
            foreach (var chunk in dmg.DebrisChunks)
            {
                float chAl = 0.52f + (1f - chunk.HeatGlow01) * 0.14f;
                float chEm = 0.25f + chunk.HeatGlow01 * 2.10f;
                Mat4 m = Mat4.FromTRS(chunk.Pos, chunk.RotDeg, chunk.Scale);
                frame.Meshes.Add(new MeshDrawCall(chunk.AssetId, m, null, chEm, chAl));
            }
        }
    }

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double z = rng.NextDouble() * 2.0 - 1.0;
        double a = rng.NextDouble() * 2.0 * System.Math.PI;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
        return new Vec3(r * System.Math.Cos(a), r * System.Math.Sin(a), z);
    }
}

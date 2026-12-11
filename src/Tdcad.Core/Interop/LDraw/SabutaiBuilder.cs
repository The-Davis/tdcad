using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record SabutaiBuildReport(
    string FlightPath,
    string LandedPath,
    List<string> VariantPaths,
    List<string> SubmodelFiles,
    string WeaponsDirectory,
    string TexturesDirectory,
    int TextureFilesGenerated);

/// <summary>
/// Ground-up aerodynamic modernization of the **Sabutai Heavy OmniFighter** (TRO 3055 cutaway &amp; 3-view lineart):
///  - Multi-station smooth lofted teardrop fuselage, swept NACA forward delta canards, graceful crescent bat-wings
///    with rounded bulbous wingtip weapon pods, canted upper V-tails, and twin aft fusion thruster bells
///  - Embedded wing-root air intakes with angled titanium splitter louvers + mid-wing cooling radiator grilles
///  - Articulated semi-transparent teardrop bubble canopy over a glowing MFD/HUD cockpit &amp; seated pilot
///  - Folding ventral stabilizer fins (deployed `±20°` in flight, folded flush up `±102°` when parked/stowed)
///  - Retractable tricycle landing gear with recessed zinc-chromate bays &amp; hinged bay doors (`Y = -1.90 m` level tarmac)
///  - Reuses 5 shared modular aerospace weapons/ordnance in `models/Weapons/` via relative `REF ../../../Weapons/*.tdcad`
///  - Generates 4 distinct color variants (`clanred` default + Landed, `clanteal`, `jadefalcon`, `stealth`).
/// </summary>
public static class SabutaiBuilder
{
    public const string FlightFileName     = "Sabutai_Modernized.tdcad";
    public const string LandedFileName     = "Sabutai_Modernized_Landed.tdcad";
    public const string ClanTealFileName   = "Sabutai_Modernized_ClanTeal.tdcad";
    public const string JadeFalconFileName = "Sabutai_Modernized_JadeFalcon.tdcad";
    public const string StealthFileName    = "Sabutai_Modernized_Stealth.tdcad";

    public const string FuselageSubmodelFileName    = "Sabutai_Fuselage_Modernized.tdcad";
    public const string CanopySubmodelFileName      = "Sabutai_Canopy_Modernized.tdcad";
    public const string WingLeftSubmodelFileName    = "Sabutai_Wing_Left_Modernized.tdcad";
    public const string WingRightSubmodelFileName   = "Sabutai_Wing_Right_Modernized.tdcad";
    public const string VentralFinLeftFileName      = "Sabutai_VentralFin_Left_Modernized.tdcad";
    public const string VentralFinRightFileName     = "Sabutai_VentralFin_Right_Modernized.tdcad";
    public const string NoseGearSubmodelFileName    = "Sabutai_NoseGear_Modernized.tdcad";
    public const string MainGearSubmodelFileName    = "Sabutai_MainGear_Modernized.tdcad";

    // Articulation mount pivots in Sabutai ship-local space (1:1 real-world meters, +Z forward)
    public static readonly Vec3 CanopyHingePos       = new( 0.00,  0.72,  1.55);
    public static readonly Vec3 VentralFinLeftPivot  = new( 0.72, -0.30, -3.35);
    public static readonly Vec3 VentralFinRightPivot = new(-0.72, -0.30, -3.35);
    public static readonly Vec3 NoseGearPivot        = new( 0.00, -0.46,  3.60);
    public static readonly Vec3 MainGearLeftPivot    = new( 2.90, -0.18, -1.10);
    public static readonly Vec3 MainGearRightPivot   = new(-2.90, -0.18, -1.10);

    // Weapon & Hardpoint Ordnance Mounts in Sabutai ship-local space (pointing +Z)
    public static readonly Vec3 NoseErLargeLaserPos    = new( 0.00, -0.24,  4.40);
    public static readonly Vec3 WingTipErPpcLeftPos    = new( 5.32, -0.05,  1.35);
    public static readonly Vec3 WingTipErPpcRightPos   = new(-5.32, -0.05,  1.35);
    public static readonly Vec3 WingTipMplLeftPos      = new( 4.42, -0.10,  1.15);
    public static readonly Vec3 WingTipMplRightPos     = new(-4.42, -0.10,  1.15);

    public static readonly (string WeaponFile, Vec3 MountPos)[] HardpointOrdnanceMounts =
    [
        (ClanWeaponBuilder.AaMissileFileName, new( 1.85, -0.49, -0.55)),
        (ClanWeaponBuilder.HeavyBombFileName, new( 2.65, -0.56, -0.65)),
        (ClanWeaponBuilder.HeavyBombFileName, new( 3.35, -0.54, -0.55)),
        (ClanWeaponBuilder.AaMissileFileName, new(-1.85, -0.49, -0.55)),
        (ClanWeaponBuilder.HeavyBombFileName, new(-2.65, -0.56, -0.65)),
        (ClanWeaponBuilder.HeavyBombFileName, new(-3.35, -0.54, -0.55))
    ];

    private readonly record struct BodyStation(double Z, double HalfW, double TopY, double BotY, double ChineY, double V);

    // 14-station sleek aerodynamic teardrop fuselage loft (Aft Z = -5.05 -> Pointed Prow Z = +5.75)
    private static readonly BodyStation[] FuselageStations =
    [
        new(-5.05, 0.88,  0.54, -0.34,  0.08, 0.00), // 0: Aft twin thruster nacelle shroud
        new(-3.80, 0.98,  0.76, -0.48,  0.08, 0.12), // 1: Aft spine & V-tail root
        new(-2.20, 1.06,  0.86, -0.54,  0.08, 0.27), // 2: Aft wing merge bulkhead
        new(-0.50, 1.12,  0.88, -0.56,  0.06, 0.42), // 3: Mid fuselage spine peak
        new( 1.10, 1.08,  0.80, -0.56,  0.04, 0.57), // 4: Turtledeck / canopy aft hinge shoulder
        new( 1.75, 1.02,  0.72, -0.58,  0.02, 0.63), // 5: Cockpit aft sill
        new( 2.95, 0.94,  0.58, -0.60,  0.00, 0.74), // 6: Cockpit mid cockpit sill
        new( 4.10, 0.80,  0.42, -0.56, -0.02, 0.85), // 7: Cockpit forward glareshield & nose bay aft
        new( 4.65, 0.64,  0.30, -0.46, -0.04, 0.90), // 8: Prow sensor neck & canard root front
        new( 5.20, 0.42,  0.14, -0.32, -0.08, 0.95), // 9: Tapered nose cone
        new( 5.75, 0.10, -0.04, -0.14, -0.10, 1.00)  // 10: Sleek pointed aerodynamic prow tip
    ];

    // Cockpit cutout covers stations 5..7 (Z = 1.75 .. 4.10) across dorsal vertices -2..+2
    private const int CockpitStationStart = 5;
    private const int CockpitStationEnd   = 7;

    // 16-point rounded aerospace fuselage cross section (a0..a15)
    private static readonly (double Fx, double FyDir, double U)[] RingProfile = BuildRingProfile();

    private static (double Fx, double FyDir, double U)[] BuildRingProfile()
    {
        const int n = 16;
        var pts = new (double Fx, double FyDir, double U)[n];
        for (int i = 0; i < n; i++)
        {
            double ang = -System.Math.PI * 0.5 + i * (2.0 * System.Math.PI / n); // 0 = bottom (-Y), 8 = top (+Y)
            double ca = System.Math.Cos(ang);
            double sa = System.Math.Sin(ang);
            // Smooth chined-teardrop blending: wider flat belly bottom, rounded upper fuselage
            double fx = System.Math.Sign(ca) * System.Math.Pow(System.Math.Abs(ca), 0.85);
            double fy = System.Math.Sign(sa) * System.Math.Pow(System.Math.Abs(sa), 0.90);
            pts[i] = (fx, fy, (double)i / n);
        }
        return pts;
    }

    public static SabutaiBuildReport BuildModernizedSabutai(string modelDirectory, string weaponsDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        SabutaiTextureGenerator.GenerateSabutaiTextures(texDir);
        ClanWeaponBuilder.BuildAllWeapons(weaponsDirectory);

        string weaponRelPrefix = ComputeRelativeWeaponPrefix(modelDirectory, weaponsDirectory);
        var redPalette = SabutaiTextureGenerator.Variants[0];

        WriteSubmodel(Path.Combine(modelDirectory, FuselageSubmodelFileName), BuildFuselageSource(redPalette));
        WriteSubmodel(Path.Combine(modelDirectory, CanopySubmodelFileName), BuildCanopySource(redPalette));
        WriteSubmodel(Path.Combine(modelDirectory, WingLeftSubmodelFileName), BuildWingSource(redPalette, isLeftPositiveX: true));
        WriteSubmodel(Path.Combine(modelDirectory, WingRightSubmodelFileName), BuildWingSource(redPalette, isLeftPositiveX: false));
        WriteSubmodel(Path.Combine(modelDirectory, VentralFinLeftFileName), BuildVentralFinSource(redPalette, isLeftPositiveX: true));
        WriteSubmodel(Path.Combine(modelDirectory, VentralFinRightFileName), BuildVentralFinSource(redPalette, isLeftPositiveX: false));
        WriteSubmodel(Path.Combine(modelDirectory, NoseGearSubmodelFileName), BuildNoseGearSource());
        WriteSubmodel(Path.Combine(modelDirectory, MainGearSubmodelFileName), BuildMainGearSource());

        string flightPath     = Path.Combine(modelDirectory, FlightFileName);
        string landedPath     = Path.Combine(modelDirectory, LandedFileName);
        string clanTealPath   = Path.Combine(modelDirectory, ClanTealFileName);
        string jadeFalconPath = Path.Combine(modelDirectory, JadeFalconFileName);
        string stealthPath    = Path.Combine(modelDirectory, StealthFileName);

        File.WriteAllText(flightPath,     GenerateRootAssemblySource(redPalette,                          weaponRelPrefix, landed: false), Encoding.UTF8);
        File.WriteAllText(landedPath,     GenerateRootAssemblySource(redPalette,                          weaponRelPrefix, landed: true),  Encoding.UTF8);
        File.WriteAllText(clanTealPath,   GenerateRootAssemblySource(SabutaiTextureGenerator.Variants[1], weaponRelPrefix, landed: false), Encoding.UTF8);
        File.WriteAllText(jadeFalconPath, GenerateRootAssemblySource(SabutaiTextureGenerator.Variants[2], weaponRelPrefix, landed: false), Encoding.UTF8);
        File.WriteAllText(stealthPath,    GenerateRootAssemblySource(SabutaiTextureGenerator.Variants[3], weaponRelPrefix, landed: false), Encoding.UTF8);

        return new SabutaiBuildReport(
            FlightPath: flightPath,
            LandedPath: landedPath,
            VariantPaths: [clanTealPath, jadeFalconPath, stealthPath],
            SubmodelFiles:
            [
                FuselageSubmodelFileName,
                CanopySubmodelFileName,
                WingLeftSubmodelFileName,
                WingRightSubmodelFileName,
                VentralFinLeftFileName,
                VentralFinRightFileName,
                NoseGearSubmodelFileName,
                MainGearSubmodelFileName
            ],
            WeaponsDirectory: weaponsDirectory,
            TexturesDirectory: texDir,
            TextureFilesGenerated: 17);
    }

    private static string ComputeRelativeWeaponPrefix(string modelDir, string weaponsDir)
    {
        string rel = Path.GetRelativePath(Path.GetFullPath(modelDir), Path.GetFullPath(weaponsDir))
            .Replace('\\', '/').TrimEnd('/');
        return string.IsNullOrEmpty(rel) ? "" : rel + "/";
    }

    private static void WriteSubmodel(string path, string src) =>
        File.WriteAllText(path, src, Encoding.UTF8);

    // =========================================================================
    // ROOT ASSEMBLIES (SHARED MODULAR SUBMODELS + VARIANT LIVERY OVERRIDES)
    // =========================================================================
    public static string GenerateRootAssemblySource(
        SabutaiTextureGenerator.SabutaiVariantPalette palette,
        string weaponRelPrefix,
        bool landed)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# CLAN SABUTAI HEAVY OMNIFIGHTER — MODERNIZED AERODYNAMIC EDITION ({palette.DisplayName})");
        sb.AppendLine($"# Configuration: {(landed ? "LANDED (Canopy Open -46°, Ventral Fins Folded +102°, Gear Extended)" : "COMBAT FLIGHT (Canopy Sealed, Ventral Fins Deployed ±20°, Gear Retracted)")}");
        sb.AppendLine("# Modular Airframe + Reusable Weapon Submodels (models/Weapons/*.tdcad)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        // Root materials apply this color variant across ALL modular submodels cleanly!
        foreach (var mat in BuildSabutaiMaterials(palette))
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();

        foreach (string layer in new[]
        {
            "sabutai_fuselage",
            "sabutai_wings",
            "sabutai_canopy",
            "sabutai_ventral_fins",
            "sabutai_gear",
            "sabutai_weapons",
            "sabutai_ordnance"
        })
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layer, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        }
        sb.AppendLine();

        // 1. Core fuselage + swept wings
        Emit(new RefElement { Target = FuselageSubmodelFileName,  Layer = "sabutai_fuselage", Position = Vec3.Zero, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = WingLeftSubmodelFileName,  Layer = "sabutai_wings",    Position = Vec3.Zero, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = WingRightSubmodelFileName, Layer = "sabutai_wings",    Position = Vec3.Zero, RotationDeg = Vec3.Zero });

        // 2. Semi-transparent opening bubble canopy (0° closed, -46° open aft-up)
        double canopyDeg = landed ? -46.0 : 0.0;
        Emit(new RefElement { Target = CanopySubmodelFileName, Layer = "sabutai_canopy", Position = CanopyHingePos, RotationDeg = new Vec3(canopyDeg, 0, 0) });

        // 3. Folding ventral stabilizer fins anchored into aft fuselage flanks (±22° deployed, ±96° folded up)
        double finAngle = landed ? 96.0 : 22.0;
        Emit(new RefElement { Target = VentralFinLeftFileName,  Layer = "sabutai_ventral_fins", Position = VentralFinLeftPivot,  RotationDeg = new Vec3(0, 0,  finAngle) });
        Emit(new RefElement { Target = VentralFinRightFileName, Layer = "sabutai_ventral_fins", Position = VentralFinRightPivot, RotationDeg = new Vec3(0, 0, -finAngle) });

        // 4. Retractable tricycle landing gear (level tarmac at Y = -1.90 when landed, tucked inside bays in flight)
        Vec3 noseRot  = landed ? Vec3.Zero : new Vec3(92.0, 0, 0);
        Vec3 mainLRot = landed ? Vec3.Zero : new Vec3(0, 0, -86.0);
        Vec3 mainRRot = landed ? Vec3.Zero : new Vec3(0, 0,  86.0);
        Emit(new RefElement { Target = NoseGearSubmodelFileName, Layer = "sabutai_gear", Position = NoseGearPivot,      RotationDeg = noseRot });
        Emit(new RefElement { Target = MainGearSubmodelFileName, Layer = "sabutai_gear", Position = MainGearLeftPivot,  RotationDeg = mainLRot });
        Emit(new RefElement { Target = MainGearSubmodelFileName, Layer = "sabutai_gear", Position = MainGearRightPivot, RotationDeg = mainRRot });

        // 5. Primary energy weapons (1x Chin ER Large Laser + 2x Wingtip ER PPC + 2x Inboard Medium Pulse Laser)
        Emit(new RefElement { Target = weaponRelPrefix + ClanWeaponBuilder.ErLargeLaserFileName,     Layer = "sabutai_weapons", Position = NoseErLargeLaserPos });
        Emit(new RefElement { Target = weaponRelPrefix + ClanWeaponBuilder.ErPpcFileName,            Layer = "sabutai_weapons", Position = WingTipErPpcLeftPos });
        Emit(new RefElement { Target = weaponRelPrefix + ClanWeaponBuilder.ErPpcFileName,            Layer = "sabutai_weapons", Position = WingTipErPpcRightPos });
        Emit(new RefElement { Target = weaponRelPrefix + ClanWeaponBuilder.MediumPulseLaserFileName, Layer = "sabutai_weapons", Position = WingTipMplLeftPos });
        Emit(new RefElement { Target = weaponRelPrefix + ClanWeaponBuilder.MediumPulseLaserFileName, Layer = "sabutai_weapons", Position = WingTipMplRightPos });

        // 6. Hardpoint under-wing ordnance (4x Heavy Bombs + 2x Air-to-Air Interceptor Missiles)
        foreach (var (wpFile, wpPos) in HardpointOrdnanceMounts)
            Emit(new RefElement { Target = weaponRelPrefix + wpFile, Layer = "sabutai_ordnance", Position = wpPos });

        return sb.ToString();

        void Emit(TdcadElement el) => sb.AppendLine(TdcadSerializer.SerializeElement(el));
    }

    public static List<MaterialDef> BuildSabutaiMaterials(SabutaiTextureGenerator.SabutaiVariantPalette p)
    {
        float rgh = p.MetallicStealth ? 0.62f : 0.40f;
        float met = p.MetallicStealth ? 0.34f : 0.56f;
        return
        [
            new() { Name = "sb_hull_skin",     Color = new Color4(0.96f, 0.97f, 0.98f, 1f), Roughness = rgh, Metallic = met, TexturePath = $"textures/sabutai_{p.Key}_hull.png" },
            new() { Name = "sb_wing_skin",     Color = new Color4(0.96f, 0.97f, 0.98f, 1f), Roughness = rgh, Metallic = met, TexturePath = $"textures/sabutai_{p.Key}_wing.png" },
            new() { Name = "sb_tail_skin",     Color = new Color4(0.96f, 0.97f, 0.98f, 1f), Roughness = rgh, Metallic = met, TexturePath = $"textures/sabutai_{p.Key}_tail.png" },
            new() { Name = "sb_base_solid",    Color = new Color4(p.BaseR / 255f, p.BaseG / 255f, p.BaseB / 255f, 1f), Roughness = rgh, Metallic = met },
            new() { Name = "sb_accent_solid",  Color = new Color4(p.AccentR / 255f, p.AccentG / 255f, p.AccentB / 255f, 1f), Roughness = 0.38f, Metallic = 0.44f },
            new() { Name = "sb_trim_solid",    Color = new Color4(p.TrimR / 255f, p.TrimG / 255f, p.TrimB / 255f, 1f), Roughness = 0.42f, Metallic = 0.58f },
            new() { Name = "sb_belly_solid",   Color = new Color4(p.BellyR / 255f, p.BellyG / 255f, p.BellyB / 255f, 1f), Roughness = 0.46f, Metallic = 0.54f },
            new() { Name = "sb_avionics",      Color = new Color4(0.98f, 1.00f, 0.98f, 1f), Roughness = 0.16f, Metallic = 0.12f, Emissive = 1.8f, TexturePath = "textures/sabutai_cockpit_avionics.png" },
            new() { Name = "sb_gear_bay",      Color = new Color4(0.95f, 0.96f, 0.92f, 1f), Roughness = 0.55f, Metallic = 0.32f, TexturePath = "textures/sabutai_gear_bay.png" },
            new() { Name = "sb_tire_rubber",   Color = new Color4(0.94f, 0.94f, 0.96f, 1f), Roughness = 0.85f, Metallic = 0.06f, TexturePath = "textures/sabutai_tire_tread.png" },
            new() { Name = "sb_thruster_glow", Color = new Color4(0.96f, 0.99f, 1.00f, 1f), Roughness = 0.12f, Metallic = 0.08f, Emissive = 4.0f, TexturePath = "textures/sabutai_thruster_glow.png" },
            new() { Name = "sb_intake_louver", Color = new Color4(0.92f, 0.94f, 0.96f, 1f), Roughness = 0.44f, Metallic = 0.72f, TexturePath = "textures/sabutai_intake_louvers.png" },
            new() { Name = "sb_gunmetal",      Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.40f, Metallic = 0.84f },
            new() { Name = "sb_dark_steel",    Color = new Color4(0.11f, 0.12f, 0.15f, 1f), Roughness = 0.54f, Metallic = 0.78f },
            new() { Name = "sb_titanium",      Color = new Color4(0.56f, 0.60f, 0.66f, 1f), Roughness = 0.28f, Metallic = 0.90f },
            new() { Name = "sb_chrome",        Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.14f, Metallic = 0.96f },
            new() { Name = "sb_copper",        Color = new Color4(0.74f, 0.46f, 0.25f, 1f), Roughness = 0.26f, Metallic = 0.88f },
            new() { Name = "sb_cockpit_dark",  Color = new Color4(0.14f, 0.15f, 0.18f, 1f), Roughness = 0.68f, Metallic = 0.28f },
            new() { Name = "sb_canopy_glass",  Color = new Color4(0.62f, 0.86f, 0.94f, 1f), Alpha = 0.34f, Roughness = 0.06f, Metallic = 0.22f },
            new() { Name = "sb_hud_glass",     Color = new Color4(0.22f, 0.98f, 0.64f, 1f), Alpha = 0.46f, Roughness = 0.10f, Metallic = 0.10f, Emissive = 2.6f },
            new() { Name = "sb_visor_gold",    Color = new Color4(0.95f, 0.72f, 0.22f, 1f), Roughness = 0.10f, Metallic = 0.92f },
            new() { Name = "sb_nav_red",       Color = new Color4(1.00f, 0.18f, 0.14f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.4f },
            new() { Name = "sb_nav_green",     Color = new Color4(0.18f, 1.00f, 0.36f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.4f },
            new() { Name = "sb_taxi_light",    Color = new Color4(1.00f, 0.96f, 0.84f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.8f }
        ];
    }

    private static StringBuilder BeginSubmodel(string comment, string layer, SabutaiTextureGenerator.SabutaiVariantPalette p)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {comment}");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildSabutaiMaterials(p))
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layer, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        sb.AppendLine();
        return sb;
    }

    // =========================================================================
    // 1. LOFTED FUSELAGE, FORWARD CANARDS, V-TAILS, COCKPIT & TWIN THRUSTERS
    // =========================================================================
    private static string BuildFuselageSource(SabutaiTextureGenerator.SabutaiVariantPalette p)
    {
        const string L = "sabutai_fuselage";
        var sb = BeginSubmodel("CLAN SABUTAI: AERODYNAMIC LOFTED FUSELAGE, CANARDS, COCKPIT & THRUSTERS", L, p);
        var g = new List<GeometryElement>();

        // Seated aerospace pilot submodel
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "sabutai_pilot" }));
        EmitElements(sb, BuildModernPilot(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        // A. Lofted Outer Fuselage Shell (with true recessed cockpit tub around dorsal indices 6..10)
        for (int s = 0; s < FuselageStations.Length - 1; s++)
        {
            var a = FuselageStations[s];
            var b = FuselageStations[s + 1];
            bool cockpitSeg = s >= CockpitStationStart && s < CockpitStationEnd;

            Vec3 centerA = new(0, a.ChineY, a.Z);
            Vec3 centerB = new(0, b.ChineY, b.Z);
            Vec3 ringCenter = (centerA + centerB) * 0.5;

            for (int i = 0; i < 16; i++)
            {
                int iNext = (i + 1) % 16;
                // Dorsal cockpit opening covers top 2 sectors i=7..8 (X in ~[-0.45..+0.45]) matching canopy sill flush
                if (cockpitSeg && (i == 7 || i == 8))
                    continue;

                Vec3 pA0 = EvalStationVertex(a, i);
                Vec3 pA1 = EvalStationVertex(a, iNext);
                Vec3 pB0 = EvalStationVertex(b, i);
                Vec3 pB1 = EvalStationVertex(b, iNext);

                double u0 = RingProfile[i].U;
                double u1 = iNext == 0 ? 1.0 : RingProfile[iNext].U;
                EmitOutwardQuad(g, "sb_hull_skin", L, pA0, pA1, pB1, pB0,
                    new Vec2(u0, a.V), new Vec2(u1, a.V), new Vec2(u1, b.V), new Vec2(u0, b.V), ringCenter);
            }
        }
        // Seal aft fuselage bulkhead watertight behind twin fusion thrusters (FuselageStations[0], Z = -5.05)
        var aftSt = FuselageStations[0];
        Vec3 aftCenter = new(0, aftSt.ChineY, aftSt.Z);
        Vec3 aftInterior = new(0, aftSt.ChineY, aftSt.Z + 0.45);
        for (int i = 0; i < 16; i++)
        {
            int iNext = (i + 1) % 16;
            EmitOutwardTri(g, "sb_gunmetal", L, aftCenter, EvalStationVertex(aftSt, i), EvalStationVertex(aftSt, iNext), aftInterior);
        }
        // Nose bulkhead
        g.Add(new BoxElement { Material = "sb_gunmetal", Layer = L, Position = new Vec3(0, -0.09, 5.75), Size = new Vec3(0.18, 0.10, 0.08) });

        // B. Recessed Glass Cockpit Interior (Tub, MFD Avionics Console, Emerald HUD, Seat, HOTAS)
        AddCockpitInterior(g, L);

        // C. Swept NACA Diamond-Airfoil Forward Delta Canards & Forebody Cheek Intakes (Images 1-3!)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            AddSweptAerodynamicPanel(g, L,
                matTop: "sb_wing_skin", matAccent: "sb_accent_solid",
                rootPos: new Vec3(side * 0.72, -0.10, 3.65), rootFwd: 1.50, rootAft: -1.45, rootThick: 0.16,
                tipPos:  new Vec3(side * 2.52, -0.20, 2.55), tipFwd:  0.45, tipAft:  -0.55, tipThick:  0.05,
                outwardSide: side);

            // Recessed forebody air scoop under/above canard root (honoring Images 1 & 3)
            g.Add(new BoxElement { Material = "sb_intake_louver", Layer = L, Position = new Vec3(side * 0.88, 0.06, 3.60), Size = new Vec3(0.28, 0.14, 0.72), RotationDeg = new Vec3(0, side * 12, side * 10) });
            g.Add(new BoxElement { Material = "sb_gunmetal",      Layer = L, Position = new Vec3(side * 0.84, 0.13, 3.60), Size = new Vec3(0.32, 0.04, 0.76), RotationDeg = new Vec3(0, side * 12, side * 10) });
        }

        // D. Upper Twin Canted Aerodynamic V-Tail Stabilizers (Z = -2.35 .. -5.05, ±28° outward cant)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            AddVerticalTailFin(g, L, "sb_tail_skin",
                rootCenter: new Vec3(side * 0.74, 0.56, -3.70),
                rootChord: 2.35, tipChord: 1.05,
                span: 1.95, tipOffsetZ: -0.95, cantDeg: side * 28.0, rootThick: 0.14, tipThick: 0.05);
            g.Add(new BoxElement
            {
                Material = side > 0 ? "sb_nav_green" : "sb_nav_red", Layer = L,
                Position = new Vec3(side * (0.74 + 1.95 * System.Math.Sin(28 * System.Math.PI / 180)), 0.56 + 1.95 * System.Math.Cos(28 * System.Math.PI / 180), -4.65),
                Size = new Vec3(0.06, 0.06, 0.18)
            });
        }

        // E. Twin Side-by-Side Aft Fusion Thrusters (X = ±0.46, Z = -4.95 -> -5.75)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double nx = side * 0.46;
            double ny = 0.10;
            AddOffsetRevolution(g, "sb_gunmetal", L, new Vec3(nx, ny, 0), 22,
            [
                (-4.85, 0.44, 0.0),
                (-5.15, 0.45, 0.4),
                (-5.55, 0.37, 0.9)
            ]);
            for (int k = 0; k < 14; k++)
            {
                double ang = k * (2.0 * System.Math.PI / 14.0);
                g.Add(new BoxElement
                {
                    Material = k % 2 == 0 ? "sb_dark_steel" : "sb_titanium", Layer = L,
                    Position = new Vec3(nx + System.Math.Cos(ang) * 0.38, ny + System.Math.Sin(ang) * 0.38, -5.58),
                    Size = new Vec3(0.14, 0.04, 0.34),
                    RotationDeg = new Vec3(0, 0, k * (360.0 / 14.0) + 90.0)
                });
            }
            // Glowing plasma exhaust disc
            AddDiscAt(g, 20, new Vec3(nx, ny, -5.50), 0.32, faceForward: false, "sb_thruster_glow", L);
            g.Add(new PtElement { Name = side > 0 ? "sabutai_exhaust_L" : "sabutai_exhaust_R", Layer = L, Position = new Vec3(nx, ny, -5.70) });
        }

        // F. Fuselage Spine Greebling, Dorsal Sensor Dome & Recessed Nose Gear Bay
        g.Add(new BoxElement { Material = "sb_gunmetal",  Layer = L, Position = new Vec3(0, 0.88, -0.40), Size = new Vec3(0.46, 0.09, 2.95) });
        g.Add(new BoxElement { Material = "sb_copper",    Layer = L, Position = new Vec3( 0.24, 0.82, -0.45), Size = new Vec3(0.05, 0.05, 2.75) });
        g.Add(new BoxElement { Material = "sb_copper",    Layer = L, Position = new Vec3(-0.24, 0.82, -0.45), Size = new Vec3(0.05, 0.05, 2.75) });
        g.Add(new CylElement { Material = "sb_titanium",  Layer = L, Position = new Vec3(0, 0.86, 0.82), Radius = 0.26, Length = 0.14, Segments = 18 });
        g.Add(new BoxElement { Material = "sb_gear_bay",  Layer = L, Position = new Vec3(0, -0.46, 2.90), Size = new Vec3(0.44, 0.16, 1.55) });

        // Chinook laser mount fairing block at (0, -0.24, 4.40)
        g.Add(new BoxElement { Material = "sb_dark_steel", Layer = L, Position = new Vec3(0, -0.34, 4.45), Size = new Vec3(0.30, 0.20, 0.58) });

        // Lower-aft fuselage ventral stabilizer hinge fairings at (±0.72, -0.30, -3.35)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement   { Material = "sb_base_solid", Layer = L, Position = new Vec3(side * 0.68, -0.24, -3.45), Size = new Vec3(0.34, 0.26, 1.58), RotationDeg = new Vec3(0, 0, side * -18) });
            g.Add(new WedgeElement { Material = "sb_base_solid", Layer = L, Position = new Vec3(side * 0.68, -0.24, -2.52), Size = new Vec3(0.30, 0.22, 0.32), RotationDeg = new Vec3(0, 0, side * -18) });
            g.Add(new CylElement   { Material = "sb_gunmetal",   Layer = L, Position = new Vec3(side * 0.72, -0.30, -3.45), Radius = 0.11, Length = 1.48, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }

        EmitElements(sb, g);
        sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement
        {
            Target = "#sabutai_pilot", Layer = L, Position = new Vec3(0, 0.06, 2.40), RotationDeg = Vec3.Zero
        }));
        return sb.ToString();
    }

    private static Vec3 EvalStationVertex(BodyStation s, int idx)
    {
        var (fx, fy, _) = RingProfile[idx];
        double halfH = (s.TopY - s.BotY) * 0.5;
        double midY  = (s.TopY + s.BotY) * 0.5;
        return new Vec3(fx * s.HalfW, midY + fy * halfH, s.Z);
    }

    private static void AddCockpitInterior(List<GeometryElement> g, string L)
    {
        // Tub floor & armored side walls tucked cleanly inside i=7..9 hull rim (Z = 1.75 .. 4.10)
        g.Add(new BoxElement { Material = "sb_cockpit_dark", Layer = L, Position = new Vec3(0,  0.00, 2.92), Size = new Vec3(0.88, 0.14, 2.38) });
        g.Add(new BoxElement { Material = "sb_cockpit_dark", Layer = L, Position = new Vec3( 0.40, 0.22, 2.92), Size = new Vec3(0.10, 0.42, 2.32) });
        g.Add(new BoxElement { Material = "sb_cockpit_dark", Layer = L, Position = new Vec3(-0.40, 0.22, 2.92), Size = new Vec3(0.10, 0.42, 2.32) });
        g.Add(new BoxElement { Material = "sb_cockpit_dark", Layer = L, Position = new Vec3(0, 0.34, 1.78), Size = new Vec3(0.84, 0.58, 0.16) });
        g.Add(new BoxElement { Material = "sb_cockpit_dark", Layer = L, Position = new Vec3(0, 0.22, 4.02), Size = new Vec3(0.72, 0.36, 0.22) });
        // Pilot seat + headrest
        g.Add(new BoxElement { Material = "sb_gunmetal",     Layer = L, Position = new Vec3(0, 0.36, 2.02), Size = new Vec3(0.42, 0.64, 0.14), RotationDeg = new Vec3(-14, 0, 0) });
        // Glowing emerald MFD avionics dashboard + semi-transparent holographic HUD
        g.Add(new BoxElement { Material = "sb_cockpit_dark", Layer = L, Position = new Vec3(0, 0.28, 3.65), Size = new Vec3(0.76, 0.34, 0.42) });
        g.Add(new QuadElement
        {
            Material = "sb_avionics", Layer = L,
            P1 = new Vec3(-0.34, 0.16, 3.43), P2 = new Vec3(0.34, 0.16, 3.43),
            P3 = new Vec3( 0.34, 0.42, 3.50), P4 = new Vec3(-0.34, 0.42, 3.50),
            HasExplicitUv = true, Uv1 = new Vec2(0, 0), Uv2 = new Vec2(1, 0), Uv3 = new Vec2(1, 1), Uv4 = new Vec2(0, 1)
        });
        g.Add(new BoxElement { Material = "sb_hud_glass", Layer = L, Position = new Vec3(0, 0.56, 3.55), Size = new Vec3(0.30, 0.22, 0.03), RotationDeg = new Vec3(-32, 0, 0) });
        // HOTAS stick
        g.Add(new CylElement { Material = "sb_dark_steel", Layer = L, Position = new Vec3(0, 0.18, 3.12), Radius = 0.028, Length = 0.26, Segments = 8, RotationDeg = new Vec3(-12, 0, 0) });
    }

    private static List<GeometryElement> BuildModernPilot(string L) =>
    [
        new BoxElement { Material = "sb_trim_solid",  Layer = L, Position = new Vec3(0, 0.22, 0.00), Size = new Vec3(0.34, 0.40, 0.22), RotationDeg = new Vec3(-12, 0, 0) },
        new BoxElement { Material = "sb_base_solid",  Layer = L, Position = new Vec3(0, 0.48, 0.06), Size = new Vec3(0.24, 0.24, 0.24) },
        new BoxElement { Material = "sb_visor_gold",  Layer = L, Position = new Vec3(0, 0.49, 0.16), Size = new Vec3(0.20, 0.13, 0.10) },
        new BoxElement { Material = "sb_trim_solid",  Layer = L, Position = new Vec3(-0.20, 0.16, 0.16), Size = new Vec3(0.10, 0.10, 0.28), RotationDeg = new Vec3(18, 0, 0) },
        new BoxElement { Material = "sb_trim_solid",  Layer = L, Position = new Vec3( 0.20, 0.16, 0.16), Size = new Vec3(0.10, 0.10, 0.28), RotationDeg = new Vec3(18, 0, 0) }
    ];

    // =========================================================================
    // 2. SEMI-TRANSPARENT CURVED BUBBLE CANOPY (ORIGIN AT AFT HINGE Z=1.55)
    // =========================================================================
    private static string BuildCanopySource(SabutaiTextureGenerator.SabutaiVariantPalette p)
    {
        const string L = "sabutai_canopy";
        var sb = BeginSubmodel("CLAN SABUTAI: SEMI-TRANSPARENT TEARDROP CANOPY (HINGED AT Z=0)", L, p);
        var g = new List<GeometryElement>();

        // Local coordinates relative to CanopyHingePos = (0, 0.72, 1.55)
        // Front edge reaches +2.68 (= Z_world 4.23), aft lip at 0.00 (= Z_world 1.55)
        (double Z, double HalfW, double BaseY, double ArchH)[] ribs =
        [
            (0.00, 0.45, -0.02, 0.02),
            (0.35, 0.48, -0.05, 0.23),
            (0.95, 0.48, -0.11, 0.35),
            (1.65, 0.45, -0.19, 0.29),
            (2.25, 0.39, -0.27, 0.16),
            (2.68, 0.20, -0.34, 0.02)
        ];

        const int arcSegs = 8;
        for (int s = 0; s < ribs.Length - 1; s++)
        {
            var r0 = ribs[s];
            var r1 = ribs[s + 1];
            Vec3 cMid = new(0, -0.25, (r0.Z + r1.Z) * 0.5);

            for (int k = 0; k < arcSegs; k++)
            {
                double t0 = (double)k / arcSegs * System.Math.PI;
                double t1 = (double)(k + 1) / arcSegs * System.Math.PI;
                Vec3 a0 = new(System.Math.Cos(t0) * r0.HalfW, r0.BaseY + System.Math.Sin(t0) * r0.ArchH, r0.Z);
                Vec3 a1 = new(System.Math.Cos(t1) * r0.HalfW, r0.BaseY + System.Math.Sin(t1) * r0.ArchH, r0.Z);
                Vec3 b0 = new(System.Math.Cos(t0) * r1.HalfW, r1.BaseY + System.Math.Sin(t0) * r1.ArchH, r1.Z);
                Vec3 b1 = new(System.Math.Cos(t1) * r1.HalfW, r1.BaseY + System.Math.Sin(t1) * r1.ArchH, r1.Z);

                string panelMat = (s == 0) ? "sb_base_solid" : "sb_canopy_glass";
                EmitOutwardQuad(g, panelMat, L, a0, a1, b1, b0,
                    new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1), cMid);
            }
        }

        // Sculpted dark-steel composite bow frames around arch ribs
        foreach (int sIdx in new[] { 1, 2, 3 })
        {
            var r = ribs[sIdx];
            for (int k = 0; k < arcSegs; k++)
            {
                double t0 = (double)k / arcSegs * System.Math.PI;
                double t1 = (double)(k + 1) / arcSegs * System.Math.PI;
                Vec3 pA = new(System.Math.Cos(t0) * (r.HalfW + 0.012), r.BaseY + System.Math.Sin(t0) * (r.ArchH + 0.012), r.Z);
                Vec3 pB = new(System.Math.Cos(t1) * (r.HalfW + 0.012), r.BaseY + System.Math.Sin(t1) * (r.ArchH + 0.012), r.Z);
                AddAlignedStrut(g, pA, pB, 0.032, "sb_gunmetal", L);
            }
        }
        // Piecewise curved lower sill rails & twin hydraulic lift actuators
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            for (int s = 0; s < ribs.Length - 1; s++)
            {
                AddAlignedStrut(g,
                    new Vec3(sx * ribs[s].HalfW,     ribs[s].BaseY,     ribs[s].Z),
                    new Vec3(sx * ribs[s + 1].HalfW, ribs[s + 1].BaseY, ribs[s + 1].Z),
                    0.036, "sb_gunmetal", L);
            }
            AddAlignedStrut(g, new Vec3(sx * 0.36, -0.02, 0.08), new Vec3(sx * 0.36, -0.18, 0.42), 0.026, "sb_chrome", L);
        }

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 3. CRESCENT BAT-WINGS, EMBEDDED INTAKES, BAY DOORS & WINGTIP PODS
    // =========================================================================
    private readonly record struct WingStation(double XAbs, double ZLead, double ZTrail, double YMid, double HalfThick, double U);

    private static readonly WingStation[] WingProfile =
    [
        new(0.88,  1.25, -2.55,  0.04, 0.36, 0.00), // 0: Blended inner wing root
        new(1.55,  1.28, -2.42,  0.03, 0.34, 0.14), // 1: Intake & main gear bay inner shoulder
        new(2.75,  1.32, -1.95,  0.00, 0.28, 0.38), // 2: Outer gear bay / pylon bulkhead
        new(3.95,  1.25, -1.25, -0.03, 0.20, 0.66), // 3: Swept mid-outer transition
        new(4.95,  1.10, -0.55, -0.05, 0.15, 0.88), // 4: Inner wingtip weapon pod shoulder
        new(5.55,  0.75, -0.25, -0.06, 0.11, 1.00)  // 5: Outer crescent pod core
    ];

    private static string BuildWingSource(SabutaiTextureGenerator.SabutaiVariantPalette p, bool isLeftPositiveX)
    {
        string sideLabel = isLeftPositiveX ? "LEFT (+X)" : "RIGHT (-X)";
        const string L = "sabutai_wings";
        var sb = BeginSubmodel($"CLAN SABUTAI: CURVED CRESCENT BAT-WING {sideLabel} WITH EMBEDDED INTAKE & PYLONS", L, p);
        var g = new List<GeometryElement>();
        double sSign = isLeftPositiveX ? 1.0 : -1.0;

        // 9-sample supercritical NACA wing airfoil cross section
        (double C, double Top, double Bot)[] airfoil =
        [
            (0.00, 0.00,  0.00),
            (0.08, 0.62, -0.45),
            (0.22, 0.94, -0.78),
            (0.42, 1.00, -0.84),
            (0.64, 0.80, -0.66),
            (0.84, 0.44, -0.34),
            (1.00, 0.00,  0.00)
        ];

        for (int s = 0; s < WingProfile.Length - 1; s++)
        {
            var a = WingProfile[s];
            var b = WingProfile[s + 1];
            double midZ_A = (a.ZLead + a.ZTrail) * 0.5;
            double midZ_B = (b.ZLead + b.ZTrail) * 0.5;
            Vec3 interior = new(sSign * (a.XAbs + b.XAbs) * 0.5, (a.YMid + b.YMid) * 0.5, (midZ_A + midZ_B) * 0.5);

            // Top surface loft
            for (int k = 0; k < airfoil.Length - 1; k++)
            {
                Vec3 a0 = EvalAirfoil(a, airfoil[k].C, airfoil[k].Top);
                Vec3 a1 = EvalAirfoil(a, airfoil[k + 1].C, airfoil[k + 1].Top);
                Vec3 b0 = EvalAirfoil(b, airfoil[k].C, airfoil[k].Top);
                Vec3 b1 = EvalAirfoil(b, airfoil[k + 1].C, airfoil[k + 1].Top);
                EmitOutwardQuad(g, "sb_wing_skin", L, a0, a1, b1, b0,
                    new Vec2(a.U, 1 - airfoil[k].C), new Vec2(a.U, 1 - airfoil[k + 1].C),
                    new Vec2(b.U, 1 - airfoil[k + 1].C), new Vec2(b.U, 1 - airfoil[k].C), interior);
            }
            // Bottom surface loft
            for (int k = 0; k < airfoil.Length - 1; k++)
            {
                Vec3 a0 = EvalAirfoil(a, airfoil[k].C, airfoil[k].Bot);
                Vec3 a1 = EvalAirfoil(a, airfoil[k + 1].C, airfoil[k + 1].Bot);
                Vec3 b0 = EvalAirfoil(b, airfoil[k].C, airfoil[k].Bot);
                Vec3 b1 = EvalAirfoil(b, airfoil[k + 1].C, airfoil[k + 1].Bot);
                EmitOutwardQuad(g, "sb_belly_solid", L, a0, b0, b1, a1,
                    new Vec2(a.U, 1 - airfoil[k].C), new Vec2(b.U, 1 - airfoil[k].C),
                    new Vec2(b.U, 1 - airfoil[k + 1].C), new Vec2(a.U, 1 - airfoil[k + 1].C), interior);
            }
        }

        Vec3 EvalAirfoil(WingStation ws, double c, double yFrac)
        {
            double chord = ws.ZLead - ws.ZTrail;
            double z = ws.ZLead - c * chord;
            double y = ws.YMid + yFrac * ws.HalfThick;
            return new Vec3(sSign * ws.XAbs, y, z);
        }

        // B. EMBEDDED WING AIR INTAKE (Image 1 & 3 iconic dorsal-and-leading recessed intake!)
        // Flush-embedded into inner wing X = ±1.45..2.65, Z = -0.75..+0.95
        g.Add(new BoxElement { Material = "sb_dark_steel",    Layer = L, Position = new Vec3(sSign * 2.02, 0.24,  0.12), Size = new Vec3(1.16, 0.16, 1.48), RotationDeg = new Vec3(-6, 0, sSign * -4) });
        g.Add(new BoxElement { Material = "sb_intake_louver", Layer = L, Position = new Vec3(sSign * 2.02, 0.30,  0.12), Size = new Vec3(1.06, 0.08, 1.36), RotationDeg = new Vec3(-6, 0, sSign * -4) });
        g.Add(new BoxElement { Material = "sb_titanium",      Layer = L, Position = new Vec3(sSign * 2.02, 0.34,  0.86), Size = new Vec3(1.18, 0.08, 0.14), RotationDeg = new Vec3(-6, 0, sSign * -4) });
        // Forward recessed intake scoop under leading lip at X = ±1.85, Z = +1.18
        g.Add(new BoxElement { Material = "sb_dark_steel",    Layer = L, Position = new Vec3(sSign * 1.95, 0.02,  1.24), Size = new Vec3(0.92, 0.24, 0.28) });
        // Secondary mid-outer flush radiator vent louver (Images 1 & 3!)
        g.Add(new BoxElement { Material = "sb_intake_louver", Layer = L, Position = new Vec3(sSign * 3.85, 0.14, -0.35), Size = new Vec3(0.88, 0.08, 0.72), RotationDeg = new Vec3(0, sSign * -12, sSign * -5) });

        // C. RECESSED MAIN WHEEL WELL BAY & VENTRAL VENT COVER (recessed above retracted cover at Y=-0.23)
        g.Add(new BoxElement { Material = "sb_gear_bay", Layer = L, Position = new Vec3(sSign * 2.15, -0.06, -1.10), Size = new Vec3(1.60, 0.10, 0.66) });
        g.Add(new BoxElement { Material = "sb_gunmetal", Layer = L, Position = new Vec3(sSign * 2.15, -0.14, -0.72), Size = new Vec3(1.62, 0.06, 0.08) });

        // D. ROUNDED BULBOUS CRESCENT WINGTIP WEAPON PODS + DOMED TOP SENSOR CAP (Images 1-3!)
        // Pod extends from Z = -1.65 to +1.65 around X = ±5.35, tapering forward around ER PPC & MPL mounts
        AddOffsetRevolution(g, "sb_hull_skin", L, new Vec3(sSign * 5.32, -0.05, 0), 20,
        [
            (-1.65, 0.12, 0.00),
            (-1.15, 0.28, 0.18),
            (-0.25, 0.36, 0.45),
            ( 0.85, 0.35, 0.78),
            ( 1.40, 0.26, 0.94)
        ]);
        // Inner secondary MPL barrel pod cuff (X = ±4.42)
        AddOffsetRevolution(g, "sb_gunmetal", L, new Vec3(sSign * 4.42, -0.10, 0), 16,
        [
            (-0.20, 0.14, 0.0),
            ( 0.65, 0.20, 0.5),
            ( 1.15, 0.17, 1.0)
        ]);
        // Curved flat wingtip armor skirt & domed top rotary sensor cap (clearly visible in Image 1 top-right!)
        g.Add(new CylElement { Material = "sb_titanium",   Layer = L, Position = new Vec3(sSign * 5.32, 0.28, 0.35), Radius = 0.24, Length = 0.14, Segments = 18 });
        g.Add(new CylElement { Material = "sb_base_solid", Layer = L, Position = new Vec3(sSign * 5.32, 0.35, 0.35), Radius = 0.16, Length = 0.08, Segments = 16 });
        g.Add(new BoxElement { Material = "sb_base_solid", Layer = L, Position = new Vec3(sSign * 5.82, -0.06, -0.35), Size = new Vec3(0.46, 0.16, 2.35), RotationDeg = new Vec3(0, sSign * -14, 0) });
        g.Add(new BoxElement
        {
            Material = isLeftPositiveX ? "sb_nav_green" : "sb_nav_red", Layer = L,
            Position = new Vec3(sSign * 6.02, -0.06, 0.55), Size = new Vec3(0.10, 0.08, 0.34)
        });

        // E. 3 STREAMLINED UNDER-WING HARDPOINT PYLONS (holding Aero_AAMissile + 2x Aero_HeavyBomb)
        foreach (var (px, py, pz) in new[] { (sSign * 1.85, -0.32, -0.55), (sSign * 2.65, -0.32, -0.65), (sSign * 3.35, -0.31, -0.55) })
        {
            g.Add(new BoxElement   { Material = "sb_gunmetal", Layer = L, Position = new Vec3(px, py, pz), Size = new Vec3(0.08, 0.18, 0.82) });
            g.Add(new WedgeElement { Material = "sb_gunmetal", Layer = L, Position = new Vec3(px, py, pz + 0.48), Size = new Vec3(0.08, 0.18, 0.16) });
        }

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 4. FOLDING VENTRAL STABILIZER FINS (PIVOT ON Z-AXIS AT (0,0,0))
    // =========================================================================
    private static string BuildVentralFinSource(SabutaiTextureGenerator.SabutaiVariantPalette p, bool isLeftPositiveX)
    {
        const string L = "sabutai_ventral_fins";
        var sb = BeginSubmodel($"CLAN SABUTAI: FOLDING VENTRAL STABILIZER FIN ({(isLeftPositiveX ? "LEFT" : "RIGHT")})", L, p);
        var g = new List<GeometryElement>();

        // Local origin (0,0,0) IS the longitudinal hinge pin!
        // Fin hangs downward (-Y from 0 to -1.36m) and sweeps aft (Z = +0.55..-1.05).
        // When ROT 0 0 ±20 = deployed downward; when ROT 0 0 ±102 = folded flush upward/outward against lower wing!
        AddVerticalTailFin(g, L, "sb_tail_skin",
            rootCenter: new Vec3(0, 0, -0.15),
            rootChord: 1.45, tipChord: 0.72,
            span: -1.36, tipOffsetZ: -0.62, cantDeg: 0.0, rootThick: 0.11, tipThick: 0.04);

        // Titanium hinge clevis cylinder at (0, 0, 0)
        g.Add(new CylElement { Material = "sb_titanium",  Layer = L, Position = new Vec3(0, 0, -0.10), Radius = 0.075, Length = 0.95, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "sb_chrome",    Layer = L, Position = new Vec3(0, 0,  0.38), Radius = 0.045, Length = 0.20, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 5. RETRACTABLE TRICYCLE LANDING GEAR (LEVEL TARMAC AT Y_world = -1.90 m)
    // =========================================================================
    private static string BuildNoseGearSource()
    {
        const string L = "sabutai_gear";
        var sb = BeginSubmodel("CLAN SABUTAI: RETRACTABLE DUAL-WHEEL NOSE LANDING GEAR", L, SabutaiTextureGenerator.Variants[0]);
        var g = new List<GeometryElement>();

        // Mounted at NoseGearPivot = (0, -0.46, +3.60), so local Y = -1.44 hits tarmac Y_world = -1.90!
        g.Add(new CylElement { Material = "sb_titanium",    Layer = L, Position = new Vec3(0, 0, 0), Radius = 0.075, Length = 0.28, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        g.Add(new CylElement { Material = "sb_base_solid",  Layer = L, Position = new Vec3(0, -0.42, 0), Radius = 0.055, Length = 0.86, Segments = 12 });
        g.Add(new CylElement { Material = "sb_chrome",      Layer = L, Position = new Vec3(0, -1.00, 0), Radius = 0.040, Length = 0.44, Segments = 12 });
        // Diagonal drag brace + scissor torque link
        AddAlignedStrut(g, new Vec3(0, -0.22, -0.34), new Vec3(0, -0.78, -0.02), 0.032, "sb_gunmetal", L);
        AddAlignedStrut(g, new Vec3(0, -0.78, -0.04), new Vec3(0, -0.98, -0.14), 0.022, "sb_chrome", L);
        AddAlignedStrut(g, new Vec3(0, -0.98, -0.14), new Vec3(0, -1.18, -0.02), 0.022, "sb_chrome", L);
        // Taxi light on strut collar
        g.Add(new BoxElement { Material = "sb_gunmetal",   Layer = L, Position = new Vec3(0, -0.66, 0.08), Size = new Vec3(0.11, 0.11, 0.08) });
        g.Add(new BoxElement { Material = "sb_taxi_light", Layer = L, Position = new Vec3(0, -0.66, 0.13), Size = new Vec3(0.08, 0.08, 0.03) });

        // Lower wheel axle at Y = -1.24 (Tire Radius 0.20 -> bottom touches local Y = -1.44 -> world Y = -1.90!)
        g.Add(new CylElement { Material = "sb_titanium", Layer = L, Position = new Vec3(0, -1.24, 0), Radius = 0.035, Length = 0.34, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        foreach (double sx in new[] { -0.11, 0.11 })
        {
            g.Add(new CylElement { Material = "sb_tire_rubber", Layer = L, Position = new Vec3(sx, -1.24, 0), Radius = 0.20, Length = 0.11, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "sb_titanium",    Layer = L, Position = new Vec3(sx + (sx > 0 ? 0.058 : -0.058), -1.24, 0), Radius = 0.10, Length = 0.02, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        }
        // Attached flush nose bay door fairing (seals nose wheel well when retracted ROT +92 0 0!)
        g.Add(new BoxElement { Material = "sb_belly_solid", Layer = L, Position = new Vec3(0, -0.72, 0.14), Size = new Vec3(0.46, 1.48, 0.04) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    private static string BuildMainGearSource()
    {
        const string L = "sabutai_gear";
        var sb = BeginSubmodel("CLAN SABUTAI: RETRACTABLE HEAVY MAIN LANDING GEAR", L, SabutaiTextureGenerator.Variants[0]);
        var g = new List<GeometryElement>();

        // Mounted at MainGearPivot = (±2.90, -0.18, -1.10), so local Y = -1.72 hits tarmac Y_world = -1.90!
        g.Add(new CylElement { Material = "sb_titanium",   Layer = L, Position = new Vec3(0, 0, 0), Radius = 0.085, Length = 0.30, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "sb_base_solid", Layer = L, Position = new Vec3(0, -0.56, 0), Radius = 0.068, Length = 1.12, Segments = 14 });
        g.Add(new CylElement { Material = "sb_chrome",     Layer = L, Position = new Vec3(0, -1.22, 0), Radius = 0.048, Length = 0.50, Segments = 12 });
        AddAlignedStrut(g, new Vec3(0, -0.26, 0.34), new Vec3(0, -0.92, 0.02), 0.036, "sb_gunmetal", L);
        AddAlignedStrut(g, new Vec3(0, -0.94, -0.05), new Vec3(0, -1.16, -0.18), 0.024, "sb_chrome", L);
        AddAlignedStrut(g, new Vec3(0, -1.16, -0.18), new Vec3(0, -1.38, -0.04), 0.024, "sb_chrome", L);

        // Heavy main wheel axle at Y = -1.44 (Tire Radius 0.28 -> bottom touches local Y = -1.72 -> world Y = -1.90!)
        g.Add(new CylElement { Material = "sb_titanium",    Layer = L, Position = new Vec3(0, -1.44, 0), Radius = 0.045, Length = 0.24, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        g.Add(new CylElement { Material = "sb_tire_rubber", Layer = L, Position = new Vec3(0, -1.44, 0), Radius = 0.28, Length = 0.16, Segments = 22, RotationDeg = new Vec3(0, 0, 90) });
        g.Add(new CylElement { Material = "sb_titanium",    Layer = L, Position = new Vec3( 0.084, -1.44, 0), Radius = 0.14, Length = 0.02, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        g.Add(new CylElement { Material = "sb_titanium",    Layer = L, Position = new Vec3(-0.084, -1.44, 0), Radius = 0.14, Length = 0.02, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        // Attached flush main gear bay strut cover (seals wing wheel well when retracted ROT 0 0 ±86!)
        g.Add(new BoxElement { Material = "sb_belly_solid", Layer = L, Position = new Vec3(0, -0.80, 0), Size = new Vec3(0.05, 1.58, 0.68) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    // -------------------------------------------------------------------------
    // SHARED AERODYNAMIC LOFT & WINDING HELPERS
    // -------------------------------------------------------------------------
    private static void AddSweptAerodynamicPanel(
        List<GeometryElement> g, string L,
        string matTop, string matAccent,
        Vec3 rootPos, double rootFwd, double rootAft, double rootThick,
        Vec3 tipPos, double tipFwd, double tipAft, double tipThick,
        double outwardSide)
    {
        Vec3[] rRing =
        [
            rootPos + new Vec3(0,  0.00, rootFwd),
            rootPos + new Vec3(0,  rootThick * 0.60, rootFwd * 0.35),
            rootPos + new Vec3(0,  rootThick * 0.36, rootAft * 0.55),
            rootPos + new Vec3(0,  0.00, rootAft),
            rootPos + new Vec3(0, -rootThick * 0.32, rootAft * 0.55),
            rootPos + new Vec3(0, -rootThick * 0.52, rootFwd * 0.35)
        ];
        Vec3[] tRing =
        [
            tipPos + new Vec3(0,  0.00, tipFwd),
            tipPos + new Vec3(0,  tipThick * 0.60, tipFwd * 0.35),
            tipPos + new Vec3(0,  tipThick * 0.36, tipAft * 0.55),
            tipPos + new Vec3(0,  0.00, tipAft),
            tipPos + new Vec3(0, -tipThick * 0.32, tipAft * 0.55),
            tipPos + new Vec3(0, -tipThick * 0.52, tipFwd * 0.35)
        ];

        Vec3 interior = (rootPos + tipPos) * 0.5;
        double[] vs = [1.00, 0.72, 0.30, 0.00, 0.30, 0.72, 1.00];
        for (int i = 0; i < 6; i++)
        {
            int next = (i + 1) % 6;
            string m = (i <= 2) ? matTop : "sb_belly_solid";
            EmitOutwardQuad(g, m, L, rRing[i], rRing[next], tRing[next], tRing[i],
                new Vec2(0.05, vs[i]), new Vec2(0.05, vs[i + 1]), new Vec2(0.95, vs[i + 1]), new Vec2(0.95, vs[i]), interior);
        }
        // Close outer tip cap
        Vec3 tipMid = tipPos + new Vec3(outwardSide * 0.02, 0, 0);
        for (int i = 0; i < 6; i++)
        {
            int next = (i + 1) % 6;
            EmitOutwardTri(g, matTop, L, tipPos, tRing[i], tRing[next], tipMid);
        }
    }

    private static void AddVerticalTailFin(
        List<GeometryElement> g, string L, string mat,
        Vec3 rootCenter, double rootChord, double tipChord,
        double span, double tipOffsetZ, double cantDeg, double rootThick, double tipThick)
    {
        double rad = cantDeg * System.Math.PI / 180.0;
        double spanDirX = System.Math.Sin(rad);
        double spanDirY = System.Math.Cos(rad);
        Vec3 spanVec = new Vec3(spanDirX, spanDirY, 0) * span;
        Vec3 normalDir = new(spanDirY, -spanDirX, 0);

        Vec3 rFwd = rootCenter + new Vec3(0, 0, rootChord * 0.5);
        Vec3 rMid = rootCenter + new Vec3(0, 0, rootChord * 0.05);
        Vec3 rAft = rootCenter + new Vec3(0, 0, -rootChord * 0.5);

        Vec3 tCent = rootCenter + spanVec + new Vec3(0, 0, tipOffsetZ);
        Vec3 tFwd = tCent + new Vec3(0, 0, tipChord * 0.5);
        Vec3 tMid = tCent + new Vec3(0, 0, tipChord * 0.05);
        Vec3 tAft = tCent + new Vec3(0, 0, -tipChord * 0.5);

        Vec3[] rRing = [rFwd, rMid + normalDir * rootThick, rAft, rMid - normalDir * rootThick];
        Vec3[] tRing = [tFwd, tMid + normalDir * tipThick,  tAft, tMid - normalDir * tipThick];
        Vec3 interior = (rootCenter + tCent) * 0.5;

        double[] us = [1.0, 0.55, 0.0, 0.55, 1.0];
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            EmitOutwardQuad(g, mat, L, rRing[i], rRing[next], tRing[next], tRing[i],
                new Vec2(us[i], 0.0), new Vec2(us[i + 1], 0.0), new Vec2(us[i + 1], 1.0), new Vec2(us[i], 1.0), interior);
        }
        // Tip end cap (painted accent at V=0.95)
        Vec3 outwardTip = tCent + spanVec.Normalized() * 0.1;
        EmitOutwardQuad(g, mat, L, tRing[0], tRing[1], tRing[2], tRing[3],
            new Vec2(0.5, 0.92), new Vec2(0.5, 0.92), new Vec2(0.5, 0.98), new Vec2(0.5, 0.98), tCent - spanVec.Normalized() * 0.2);
        EmitOutwardQuad(g, mat, L, rRing[3], rRing[2], rRing[1], rRing[0],
            new Vec2(0.5, 0.02), new Vec2(0.5, 0.02), new Vec2(0.5, 0.05), new Vec2(0.5, 0.05), interior + spanVec.Normalized() * 0.2);
    }

    private static void AddOffsetRevolution(List<GeometryElement> g, string mat, string L, Vec3 offset, int segs, (double Z, double Radius, double V)[] profile)
    {
        var tmp = new List<GeometryElement>();
        ClanWeaponBuilder.AddLoftedRevolution(tmp, mat, L, segs, profile);
        foreach (var el in tmp)
        {
            if (el is QuadElement q)
            {
                g.Add(new QuadElement
                {
                    Material = q.Material, Layer = q.Layer,
                    P1 = q.P1 + offset, P2 = q.P2 + offset, P3 = q.P3 + offset, P4 = q.P4 + offset,
                    HasExplicitUv = q.HasExplicitUv, Uv1 = q.Uv1, Uv2 = q.Uv2, Uv3 = q.Uv3, Uv4 = q.Uv4
                });
            }
        }
    }

    private static void AddDiscAt(List<GeometryElement> g, int segs, Vec3 c, double r, bool faceForward, string mat, string L)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
            Vec3 p0 = c + new Vec3(c0 * r, s0 * r, 0);
            Vec3 p1 = c + new Vec3(c1 * r, s1 * r, 0);
            Vec2 uc = new(0.5, 0.5), u0 = new(0.5 + c0 * 0.5, 0.5 + s0 * 0.5), u1 = new(0.5 + c1 * 0.5, 0.5 + s1 * 0.5);
            if (faceForward)
                g.Add(new TriElement { Material = mat, Layer = L, P1 = c, P2 = p0, P3 = p1, HasExplicitUv = true, Uv1 = uc, Uv2 = u0, Uv3 = u1 });
            else
                g.Add(new TriElement { Material = mat, Layer = L, P1 = c, P2 = p1, P3 = p0, HasExplicitUv = true, Uv1 = uc, Uv2 = u1, Uv3 = u0 });
        }
    }

    private static void AddAlignedStrut(List<GeometryElement> g, Vec3 a, Vec3 b, double radius, string mat, string L)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.01) return;
        Vec3 dir = delta / len;
        Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 right = Vec3.Cross(refV, dir).Normalized();
        Vec3 fwd = Vec3.Cross(right, dir).Normalized(); // Right-handed basis (right=X, dir=Y, fwd=Z, det=+1)
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd).ExtractEulerDeg();
        g.Add(new CylElement { Material = mat, Layer = L, Position = (a + b) * 0.5, Radius = radius, Length = len + radius * 0.4, Segments = 10, RotationDeg = rot });
    }

    private static void EmitOutwardQuad(
        List<GeometryElement> g, string mat, string L,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4,
        Vec2 u1, Vec2 u2, Vec2 u3, Vec2 u4,
        Vec3 interiorPoint)
    {
        Vec3 center = (p1 + p2 + p3 + p4) * 0.25;
        Vec3 n = Vec3.Cross(p2 - p1, p3 - p1);
        if (Vec3.Dot(n, center - interiorPoint) >= 0)
            g.Add(new QuadElement { Material = mat, Layer = L, P1 = p1, P2 = p2, P3 = p3, P4 = p4, HasExplicitUv = true, Uv1 = u1, Uv2 = u2, Uv3 = u3, Uv4 = u4 });
        else
            g.Add(new QuadElement { Material = mat, Layer = L, P1 = p1, P2 = p4, P3 = p3, P4 = p2, HasExplicitUv = true, Uv1 = u1, Uv2 = u4, Uv3 = u3, Uv4 = u2 });
    }

    private static void EmitOutwardTri(List<GeometryElement> g, string mat, string L, Vec3 p1, Vec3 p2, Vec3 p3, Vec3 interiorPoint)
    {
        Vec3 center = (p1 + p2 + p3) / 3.0;
        Vec3 n = Vec3.Cross(p2 - p1, p3 - p1);
        if (Vec3.Dot(n, center - interiorPoint) >= 0)
            g.Add(new TriElement { Material = mat, Layer = L, P1 = p1, P2 = p2, P3 = p3 });
        else
            g.Add(new TriElement { Material = mat, Layer = L, P1 = p1, P2 = p3, P3 = p2 });
    }

    private static void EmitElements(StringBuilder sb, IEnumerable<GeometryElement> geom, string indent = "")
    {
        foreach (var el in geom)
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
    }
}

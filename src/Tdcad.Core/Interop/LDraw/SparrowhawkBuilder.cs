using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record SparrowhawkBuildReport(
    string FlightPath,
    string LandedPath,
    List<string> SubmodelFiles,
    string WeaponsDirectory,
    string TexturesDirectory,
    int TextureFilesGenerated);

/// <summary>
/// Ground-up aerodynamic modernization of the **SPR-H5 Sparrowhawk Interceptor** (BattleTech TRO lineart):
///  - Twin massive brushed-metal cylindrical forward-thrusting booms (`X = ±1.42 m`) with red-and-white
///    checkerboard squadron bands and `"AS 404"` nose stencils
///  - Twin elongated dorsal circular scoop intakes (`sparrowhawk_intake_fan.png`) tapering along the aft boom shoulders
///  - Central recessed pod with 3-section framed semi-transparent cockpit (fixed front windshield,
///    hinged middle bubble canopy `ROT -46°`, fixed aft quarter window) + backlit avionics, HUD &amp; pilot
///  - Single central swept vertical tailfin (`X = 0`) with red/white checkerboard &amp; top cylindrical ECM/thruster pod
///  - Sleek swept aerodynamic wings with embedded wing medium laser pods, bi-directional wingtip endplate
///    stabilizers (upward &amp; downward winglets), and 4x Piranha Hound air-to-air missiles on 4 under-wing pylons
///  - Retractable 5-wheel inline tandem bogie "sled" landing gear inside each boom pylon (`Y = -2.02 m` level tarmac,
///    `0.62 m` clearance beneath downward wingtip winglets) behind twin hinged ventral bay doors
///  - Reuses `IS_HeavyNoseLaser.tdcad`, `IS_WingMediumLaser.tdcad` (`models/Weapons/`), and `Piranha_Hound_Modernized.tdcad`.
/// </summary>
public static class SparrowhawkBuilder
{
    public const string FlightFileName            = "Sparrowhawk_Modernized.tdcad";
    public const string LandedFileName            = "Sparrowhawk_Modernized_Landed.tdcad";
    public const string FuselageSubmodelFileName  = "Sparrowhawk_Fuselage_Modernized.tdcad";
    public const string CanopySubmodelFileName    = "Sparrowhawk_Canopy_Modernized.tdcad";
    public const string WingLeftSubmodelFileName  = "Sparrowhawk_Wing_Left_Modernized.tdcad";
    public const string WingRightSubmodelFileName = "Sparrowhawk_Wing_Right_Modernized.tdcad";
    public const string SledGearSubmodelFileName  = "Sparrowhawk_SledGear_Modernized.tdcad";
    public const string BayDoorSubmodelFileName   = "Sparrowhawk_BayDoor_Modernized.tdcad";
    public const string PiranhaHoundFileName      = "Piranha_Hound_Modernized.tdcad";

    // Boom centerline & articulation pivots in Sparrowhawk space (1:1 real meters, +Z forward, +Y up)
    public const double BoomCenterX               = 1.42;
    public static readonly Vec3 CanopyHingePos    = new(0.00, 0.72, -0.10);
    public static readonly Vec3 SledGearLeftPos   = new( BoomCenterX, -0.58, 0.00);
    public static readonly Vec3 SledGearRightPos  = new(-BoomCenterX, -0.58, 0.00);

    public const double BayDoorHalfOffsetX        = 0.24;
    public const double BayDoorMountY             = -0.73;

    // Reusable weapon mounts (pointing +Z)
    public static readonly Vec3 NoseLaserLeftPos  = new( BoomCenterX,  0.00,  3.95);
    public static readonly Vec3 NoseLaserRightPos = new(-BoomCenterX,  0.00,  3.95);
    public static readonly Vec3 WingLaserLeftPos  = new( 3.25, -0.02,  0.35);
    public static readonly Vec3 WingLaserRightPos = new(-3.25, -0.02,  0.35);

    // 4x Piranha Hound air-to-air missiles mounted cleanly on 4 streamlined under-wing pylons
    public static readonly Vec3[] HoundMissileMounts =
    [
        new( 2.58, -0.50, -1.25),
        new( 4.35, -0.47, -1.85),
        new(-2.58, -0.50, -1.25),
        new(-4.35, -0.47, -1.85)
    ];

    private readonly record struct BoomStation(double Z, double R, double V, bool SledBayOpen = false);

    // Multi-station loft for each massive cylindrical boom pylon (Z = -4.30 -> +3.95)
    private static readonly BoomStation[] BoomStations =
    [
        new(-4.30, 0.50, 0.00), // 0: Aft thruster bell collar
        new(-3.45, 0.62, 0.11), // 1: Aft vertical tail root
        new(-2.15, 0.72, 0.24), // 2: Aft checker band start
        new(-1.78, 0.74, 0.28, SledBayOpen: true), // 3: Ventral sled bay aft bulkhead
        new(-0.90, 0.77, 0.36, SledBayOpen: true), // 4: Checker band mid-body
        new( 0.25, 0.78, 0.48, SledBayOpen: true), // 5: Wing leading merge / scoop peak
        new( 1.25, 0.74, 0.57, SledBayOpen: true), // 6: Forward "AS 404" stencil rear
        new( 1.78, 0.70, 0.62),                    // 7: Ventral sled bay fwd bulkhead
        new( 2.65, 0.62, 0.68), // 8: Forward "AS 404" stencil front
        new( 3.45, 0.50, 0.72), // 9: Tapered forward barrel cuff
        new( 3.95, 0.44, 0.74)  // 10: Precision collar meeting IS_HeavyNoseLaser
    ];

    private readonly record struct PodStation(double Z, double HalfW, double TopY, double BotY, double V);

    // Central cockpit pod & pointed aerodynamic radome nose (Z = -3.85 -> +3.62)
    private static readonly PodStation[] CenterPodStations =
    [
        new(-3.85, 0.72, 0.40, -0.34, 0.00), // 0: Aft core shroud between booms
        new(-2.35, 0.78, 0.52, -0.40, 0.18), // 1: Aft spine bridge
        new(-1.15, 0.80, 0.60, -0.42, 0.32), // 2: Aft turtledeck glass rear sill
        new(-0.10, 0.78, 0.58, -0.44, 0.46), // 3: Mid canopy hinge sill (open cockpit tub starts)
        new( 1.15, 0.74, 0.54, -0.44, 0.62), // 4: Front windshield rear bow sill
        new( 1.95, 0.68, 0.42, -0.40, 0.72), // 5: Solid nose deck forward bulkhead (seals cockpit-to-nose cleanly!)
        new( 2.46, 0.60, 0.33, -0.36, 0.80), // 6: Windshield front toe collar
        new( 3.10, 0.38, 0.14, -0.24, 0.90), // 7: Pointed nose radome taper
        new( 3.62, 0.08, -0.04, -0.10, 1.00) // 8: Sleek radome nose tip
    ];

    private static readonly (double Fx, double Fy, double U)[] PodRing = BuildPodRing();

    private static (double Fx, double Fy, double U)[] BuildPodRing()
    {
        const int n = 16;
        var pts = new (double Fx, double Fy, double U)[n];
        for (int i = 0; i < n; i++)
        {
            double ang = -System.Math.PI * 0.5 + i * (2.0 * System.Math.PI / n);
            double ca = System.Math.Cos(ang);
            double sa = System.Math.Sin(ang);
            double fx = System.Math.Sign(ca) * System.Math.Pow(System.Math.Abs(ca), 0.86);
            double fy = System.Math.Sign(sa) * System.Math.Pow(System.Math.Abs(sa), 0.90);
            pts[i] = (fx, fy, (double)i / n);
        }
        return pts;
    }

    public static SparrowhawkBuildReport BuildModernizedSparrowhawk(
        string modelDirectory,
        string weaponsDirectory,
        string? piranhaHoundRelativeRef = null)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        SparrowhawkTextureGenerator.GenerateAllTextures(texDir);
        InnerSphereWeaponBuilder.BuildAllWeapons(weaponsDirectory);

        string weaponRelPrefix = ComputeRelativePrefix(modelDirectory, weaponsDirectory);
        string houndRefTarget = piranhaHoundRelativeRef
            ?? ComputeRelativeTarget(modelDirectory, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(modelDirectory))!, "F-16 Piranha Superiority Fighter", PiranhaHoundFileName));

        File.WriteAllText(Path.Combine(modelDirectory, FuselageSubmodelFileName), BuildFuselageSource(), Encoding.UTF8);
        File.WriteAllText(Path.Combine(modelDirectory, CanopySubmodelFileName), BuildCanopySource(), Encoding.UTF8);
        File.WriteAllText(Path.Combine(modelDirectory, WingLeftSubmodelFileName), BuildWingSource(isLeftPositiveX: true), Encoding.UTF8);
        File.WriteAllText(Path.Combine(modelDirectory, WingRightSubmodelFileName), BuildWingSource(isLeftPositiveX: false), Encoding.UTF8);
        File.WriteAllText(Path.Combine(modelDirectory, SledGearSubmodelFileName), BuildSledGearSource(), Encoding.UTF8);
        File.WriteAllText(Path.Combine(modelDirectory, BayDoorSubmodelFileName), BuildBayDoorSource(), Encoding.UTF8);

        string flightPath = Path.Combine(modelDirectory, FlightFileName);
        string landedPath = Path.Combine(modelDirectory, LandedFileName);
        File.WriteAllText(flightPath, GenerateRootAssemblySource(weaponRelPrefix, houndRefTarget, landed: false), Encoding.UTF8);
        File.WriteAllText(landedPath, GenerateRootAssemblySource(weaponRelPrefix, houndRefTarget, landed: true), Encoding.UTF8);

        return new SparrowhawkBuildReport(
            FlightPath: flightPath,
            LandedPath: landedPath,
            SubmodelFiles:
            [
                FuselageSubmodelFileName,
                CanopySubmodelFileName,
                WingLeftSubmodelFileName,
                WingRightSubmodelFileName,
                SledGearSubmodelFileName,
                BayDoorSubmodelFileName
            ],
            WeaponsDirectory: weaponsDirectory,
            TexturesDirectory: texDir,
            TextureFilesGenerated: SparrowhawkTextureGenerator.GeneratedAircraftTextureCount);
    }

    private static string ComputeRelativePrefix(string fromDir, string targetDir)
    {
        string rel = Path.GetRelativePath(Path.GetFullPath(fromDir), Path.GetFullPath(targetDir))
            .Replace('\\', '/').TrimEnd('/');
        return string.IsNullOrEmpty(rel) ? "" : rel + "/";
    }

    private static string ComputeRelativeTarget(string fromDir, string targetFile) =>
        Path.GetRelativePath(Path.GetFullPath(fromDir), Path.GetFullPath(targetFile)).Replace('\\', '/');

    // =========================================================================
    // ROOT ASSEMBLIES (COMBAT FLIGHT + PARKED / LANDED)
    // =========================================================================
    public static string GenerateRootAssemblySource(string weaponRelPrefix, string houndRefTarget, bool landed)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# SPR-H5 SPARROWHAWK INTERCEPTOR — MODERNIZED AERODYNAMIC EDITION (1:1 METERS)");
        sb.AppendLine($"# Configuration: {(landed ? "LANDED (Mid Canopy Open -46 deg, Twin 5-Wheel Inline Sleds Extended Y=-2.02m)" : "COMBAT FLIGHT (Canopy Sealed, Twin 5-Wheel Sled Bays Flush Closed)")}");
        sb.AppendLine("# Reusable IS Nose/Wing Lasers + 4x Piranha Hound Missiles");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildSparrowhawkMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();

        foreach (string layer in new[]
        {
            "sparrowhawk_fuselage",
            "sparrowhawk_wings",
            "sparrowhawk_canopy",
            "sparrowhawk_sled_gear",
            "sparrowhawk_weapons",
            "sparrowhawk_ordnance"
        })
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layer, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        }
        sb.AppendLine();

        // 1. Twin-boom metallic fuselage + cockpit pod + swept wings
        Emit(new RefElement { Target = FuselageSubmodelFileName,  Layer = "sparrowhawk_fuselage", Position = Vec3.Zero });
        Emit(new RefElement { Target = WingLeftSubmodelFileName,  Layer = "sparrowhawk_wings",    Position = Vec3.Zero });
        Emit(new RefElement { Target = WingRightSubmodelFileName, Layer = "sparrowhawk_wings",    Position = Vec3.Zero });

        // 2. Section 2 hinged semi-transparent middle canopy (0 deg closed / -46 deg open)
        double canopyDeg = landed ? -46.0 : 0.0;
        Emit(new RefElement { Target = CanopySubmodelFileName, Layer = "sparrowhawk_canopy", Position = CanopyHingePos, RotationDeg = new Vec3(canopyDeg, 0, 0) });

        // 3. Ventral sled-bay doors (4 hinge-mounted flush doors: closed in flight, swung down ±84 deg when landed)
        double doorDeg = landed ? 84.0 : 0.0;
        Emit(new RefElement { Target = BayDoorSubmodelFileName, Layer = "sparrowhawk_sled_gear", Position = new Vec3( BoomCenterX - BayDoorHalfOffsetX, BayDoorMountY, 0), RotationDeg = new Vec3(0,   0, -doorDeg) });
        Emit(new RefElement { Target = BayDoorSubmodelFileName, Layer = "sparrowhawk_sled_gear", Position = new Vec3( BoomCenterX + BayDoorHalfOffsetX, BayDoorMountY, 0), RotationDeg = new Vec3(0, 180,  doorDeg) });
        Emit(new RefElement { Target = BayDoorSubmodelFileName, Layer = "sparrowhawk_sled_gear", Position = new Vec3(-BoomCenterX - BayDoorHalfOffsetX, BayDoorMountY, 0), RotationDeg = new Vec3(0,   0, -doorDeg) });
        Emit(new RefElement { Target = BayDoorSubmodelFileName, Layer = "sparrowhawk_sled_gear", Position = new Vec3(-BoomCenterX + BayDoorHalfOffsetX, BayDoorMountY, 0), RotationDeg = new Vec3(0, 180,  doorDeg) });

        // 4. Retractable 5-wheel inline sled landing gear (omitted inside closed doors during flight, extended to Y=-2.02m when landed)
        if (landed)
        {
            Emit(new RefElement { Target = SledGearSubmodelFileName, Layer = "sparrowhawk_sled_gear", Position = SledGearLeftPos });
            Emit(new RefElement { Target = SledGearSubmodelFileName, Layer = "sparrowhawk_sled_gear", Position = SledGearRightPos });
        }

        // 5. Reusable primary & secondary laser weapons (models/Weapons/)
        Emit(new RefElement { Target = weaponRelPrefix + InnerSphereWeaponBuilder.HeavyNoseLaserFileName,  Layer = "sparrowhawk_weapons", Position = NoseLaserLeftPos });
        Emit(new RefElement { Target = weaponRelPrefix + InnerSphereWeaponBuilder.HeavyNoseLaserFileName,  Layer = "sparrowhawk_weapons", Position = NoseLaserRightPos });
        Emit(new RefElement { Target = weaponRelPrefix + InnerSphereWeaponBuilder.WingMediumLaserFileName, Layer = "sparrowhawk_weapons", Position = WingLaserLeftPos });
        Emit(new RefElement { Target = weaponRelPrefix + InnerSphereWeaponBuilder.WingMediumLaserFileName, Layer = "sparrowhawk_weapons", Position = WingLaserRightPos });

        // 6. 4x Piranha Hound air-to-air interceptor missiles on under-wing pylons
        foreach (Vec3 mPos in HoundMissileMounts)
            Emit(new RefElement { Target = houndRefTarget, Layer = "sparrowhawk_ordnance", Position = mPos });

        return sb.ToString();

        void Emit(TdcadElement el) => sb.AppendLine(TdcadSerializer.SerializeElement(el));
    }

    public static List<MaterialDef> BuildSparrowhawkMaterials() =>
    [
        new() { Name = "sp_boom_skin",    Color = new Color4(0.97f, 0.98f, 1.00f, 1f), Roughness = 0.24f, Metallic = 0.84f, TexturePath = "textures/sparrowhawk_metal_boom.png" },
        new() { Name = "sp_wing_skin",    Color = new Color4(0.97f, 0.98f, 1.00f, 1f), Roughness = 0.26f, Metallic = 0.84f, TexturePath = "textures/sparrowhawk_metal_wing.png" },
        new() { Name = "sp_tail_skin",    Color = new Color4(0.97f, 0.98f, 1.00f, 1f), Roughness = 0.26f, Metallic = 0.84f, TexturePath = "textures/sparrowhawk_metal_tail.png" },
        new() { Name = "sp_pod_skin",     Color = new Color4(0.96f, 0.97f, 0.99f, 1f), Roughness = 0.28f, Metallic = 0.82f, TexturePath = "textures/sparrowhawk_metal_pod.png" },
        new() { Name = "sp_intake_fan",   Color = new Color4(0.95f, 0.96f, 0.98f, 1f), Roughness = 0.34f, Metallic = 0.74f, TexturePath = "textures/sparrowhawk_intake_fan.png" },
        new() { Name = "sp_avionics",     Color = new Color4(0.95f, 1.00f, 0.98f, 1f), Roughness = 0.18f, Metallic = 0.14f, Emissive = 1.65f, TexturePath = "textures/sparrowhawk_cockpit_avionics.png" },
        new() { Name = "sp_gear_bay",     Color = new Color4(0.94f, 0.95f, 0.92f, 1f), Roughness = 0.56f, Metallic = 0.16f, TexturePath = "textures/sparrowhawk_gear_bay.png" },
        new() { Name = "sp_tire_rubber",  Color = new Color4(0.90f, 0.90f, 0.94f, 1f), Roughness = 0.86f, Metallic = 0.06f, TexturePath = "textures/sparrowhawk_tire_tread.png" },
        new() { Name = "sp_thruster_glow",Color = new Color4(0.96f, 0.98f, 1.00f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.80f, TexturePath = "textures/sparrowhawk_thruster_glow.png" },
        new() { Name = "sp_metal_solid",  Color = new Color4(0.76f, 0.79f, 0.83f, 1f), Roughness = 0.26f, Metallic = 0.88f },
        new() { Name = "sp_frame_metal",  Color = new Color4(0.58f, 0.62f, 0.68f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "sp_titanium",     Color = new Color4(0.66f, 0.70f, 0.76f, 1f), Roughness = 0.24f, Metallic = 0.90f },
        new() { Name = "sp_chrome",       Color = new Color4(0.86f, 0.90f, 0.94f, 1f), Roughness = 0.14f, Metallic = 0.95f },
        new() { Name = "sp_gunmetal",     Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.40f, Metallic = 0.84f },
        new() { Name = "sp_dark_steel",   Color = new Color4(0.11f, 0.12f, 0.15f, 1f), Roughness = 0.54f, Metallic = 0.80f },
        new() { Name = "sp_copper",       Color = new Color4(0.74f, 0.45f, 0.24f, 1f), Roughness = 0.26f, Metallic = 0.90f },
        new() { Name = "sp_red_trim",     Color = new Color4(0.78f, 0.12f, 0.14f, 1f), Roughness = 0.34f, Metallic = 0.36f },
        new() { Name = "sp_white_trim",   Color = new Color4(0.94f, 0.95f, 0.97f, 1f), Roughness = 0.34f, Metallic = 0.24f },
        new() { Name = "sp_cockpit_dark", Color = new Color4(0.14f, 0.16f, 0.18f, 1f), Roughness = 0.68f, Metallic = 0.28f },
        new() { Name = "sp_canopy_glass", Color = new Color4(0.68f, 0.84f, 0.92f, 1f), Alpha = 0.28f, Roughness = 0.06f, Metallic = 0.25f },
        new() { Name = "sp_hud_glass",    Color = new Color4(0.22f, 0.96f, 0.62f, 1f), Alpha = 0.44f, Roughness = 0.10f, Metallic = 0.10f, Emissive = 2.4f },
        new() { Name = "sp_sapphire",     Color = new Color4(0.08f, 0.15f, 0.28f, 1f), Roughness = 0.06f, Metallic = 0.58f },
        new() { Name = "sp_nav_green",    Color = new Color4(0.14f, 0.95f, 0.40f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.0f },
        new() { Name = "sp_nav_red",      Color = new Color4(0.98f, 0.18f, 0.18f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.0f },
        new() { Name = "sp_taxi_light",   Color = new Color4(1.00f, 0.96f, 0.82f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.6f }
    ];

    private static StringBuilder BeginSubmodel(string title, string layerName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# {title}");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildSparrowhawkMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layerName, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        sb.AppendLine();
        return sb;
    }

    // =========================================================================
    // 1. FUSELAGE SUBMODEL (TWIN BOOMS + ELONGATED DORSAL SCOOPS + 3-SECTION COCKPIT + SINGLE CENTRAL TAIL)
    // =========================================================================
    private static string BuildFuselageSource()
    {
        const string L = "sparrowhawk_fuselage";
        var sb = BeginSubmodel("SPR-H5 SPARROWHAWK: TWIN-BOOM METALLIC FUSELAGE, DORSAL SCOOPS & SINGLE TAIL", L);
        var g = new List<GeometryElement>();

        // Pilot inline submodel (#sparrowhawk_pilot) inside cockpit
        sb.AppendLine($"BEGIN SUBMODEL sparrowhawk_pilot");
        foreach (var pe in BuildPilotFigure(L))
            sb.AppendLine("  " + TdcadSerializer.SerializeElement(pe));
        sb.AppendLine("END SUBMODEL");
        sb.AppendLine();

        // A. TWIN MASSIVE CYLINDRICAL BOOM PYLONS (X = ±1.42 m, Z = -4.30 -> +3.95)
        const int boomSegs = 24;
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double bx = side * BoomCenterX;
            for (int s = 0; s < BoomStations.Length - 1; s++)
            {
                var a = BoomStations[s];
                var b = BoomStations[s + 1];
                Vec3 ringCenter = new(bx, 0, (a.Z + b.Z) * 0.5);
                for (int i = 0; i < boomSegs; i++)
                {
                    int iNext = (i + 1) % boomSegs;
                    double ang0 = i * 2.0 * System.Math.PI / boomSegs;
                    double ang1 = (i + 1) * 2.0 * System.Math.PI / boomSegs;

                    // Cut ventral sled bay opening along bottom facets i=17,18 (-105..-75 deg -> X_boom ± 0.20 m) for Z in [-1.78..+1.78]
                    if (a.SledBayOpen && (i == 17 || i == 18))
                        continue;

                    Vec3 pA0 = EvalBoomVertex(bx, a.Z, a.R, ang0);
                    Vec3 pA1 = EvalBoomVertex(bx, a.Z, a.R, ang1);
                    Vec3 pB0 = EvalBoomVertex(bx, b.Z, b.R, ang0);
                    Vec3 pB1 = EvalBoomVertex(bx, b.Z, b.R, ang1);

                    // Stations 6 & 7 (Z=1.25->2.65): outer side flank quads display crisp "AS 404" banner [V in 0.78..0.98]
                    bool isBannerBand = (s == 6 || s == 7) &&
                        ((side > 0 && i is >= 22 or <= 1) || (side < 0 && i is >= 10 and <= 13));

                    if (isBannerBand)
                    {
                        // Proportional U across Z in [1.25 .. 2.65] so "AS 404" reads uniformly without squeeze
                        double tA = (a.Z - 1.25) / (2.65 - 1.25);
                        double tB = (b.Z - 1.25) / (2.65 - 1.25);
                        double vBot, vTop, u0b, u1b;
                        if (side > 0) // Port (+X): looking from +X toward -X -> left=+Z, right=-Z
                        {
                            int step = i >= 22 ? i - 22 : i + 2;
                            vBot = 0.78 + (step / 4.0) * 0.20;
                            vTop = 0.78 + ((step + 1) / 4.0) * 0.20;
                            u0b = 0.94 - tA * 0.88;
                            u1b = 0.94 - tB * 0.88;
                        }
                        else // Starboard (-X): looking from -X toward +X -> left=-Z, right=+Z
                        {
                            int step = i - 10;
                            vTop = 0.98 - (step / 4.0) * 0.20;
                            vBot = 0.98 - ((step + 1) / 4.0) * 0.20;
                            u0b = 0.06 + tA * 0.88;
                            u1b = 0.06 + tB * 0.88;
                        }
                        EmitOutwardQuad(g, "sp_boom_skin", L, pA0, pA1, pB1, pB0,
                            new Vec2(u0b, vBot), new Vec2(u0b, vTop), new Vec2(u1b, vTop), new Vec2(u1b, vBot), ringCenter);
                    }
                    else
                    {
                        double u0 = (double)i / boomSegs;
                        double u1 = (double)(i + 1) / boomSegs;
                        EmitOutwardQuad(g, "sp_boom_skin", L, pA0, pA1, pB1, pB0,
                            new Vec2(u0, a.V), new Vec2(u1, a.V), new Vec2(u1, b.V), new Vec2(u0, b.V), ringCenter);
                    }
                }
            }

            // Cap forward & aft boom bulkheads seamlessly
            AddDiscAt(g, boomSegs, new Vec3(bx, 0, 3.95), 0.44, faceForward: true, "sp_dark_steel", L);
            AddDiscAt(g, boomSegs, new Vec3(bx, 0, -4.30), 0.50, faceForward: false, "sp_dark_steel", L);

            // Structural horizontal wing-root fillet/bridge connecting inner boom wall to central cockpit pod
            g.Add(new BoxElement   { Material = "sp_metal_solid", Layer = L, Position = new Vec3(side * 0.85, -0.04, -0.60), Size = new Vec3(0.68, 0.34, 4.95) });
            g.Add(new WedgeElement { Material = "sp_metal_solid", Layer = L, Position = new Vec3(side * 0.84, -0.04,  2.22), Size = new Vec3(0.56, 0.28, 0.72), RotationDeg = new Vec3(0, side * 12, 0) });

            // Recessed zinc-chromate ventral sled landing gear bay inside lower boom belly (Z = -1.78 .. +1.78)
            g.Add(new BoxElement { Material = "sp_gear_bay",   Layer = L, Position = new Vec3(bx, -0.32, 0.00), Size = new Vec3(0.42, 0.08, 3.54) });
            g.Add(new BoxElement { Material = "sp_gear_bay",   Layer = L, Position = new Vec3(bx - 0.22, -0.52, 0.00), Size = new Vec3(0.05, 0.36, 3.54) });
            g.Add(new BoxElement { Material = "sp_gear_bay",   Layer = L, Position = new Vec3(bx + 0.22, -0.52, 0.00), Size = new Vec3(0.05, 0.36, 3.54) });
            g.Add(new BoxElement { Material = "sp_dark_steel", Layer = L, Position = new Vec3(bx, -0.52,  1.77), Size = new Vec3(0.46, 0.38, 0.06) });
            g.Add(new BoxElement { Material = "sp_dark_steel", Layer = L, Position = new Vec3(bx, -0.52, -1.77), Size = new Vec3(0.46, 0.38, 0.06) });

            // Boom side & top metallic greebling (conduits, heat-louvers, maneuvering RCS blister)
            g.Add(new BoxElement { Material = "sp_gunmetal",  Layer = L, Position = new Vec3(bx + side * 0.70, 0.08, -2.55), Size = new Vec3(0.10, 0.22, 1.35) });
            g.Add(new CylElement { Material = "sp_titanium",  Layer = L, Position = new Vec3(bx + side * 0.68, -0.10, 1.15), Radius = 0.065, Length = 1.65, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "sp_copper",    Layer = L, Position = new Vec3(bx - side * 0.72, 0.16, -2.20), Radius = 0.032, Length = 2.10, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

            // B. LENGTHENED DORSAL CIRCULAR AIR-INTAKE SCOOPS ON TOP OF BOTH BOOMS (Z = -3.55 .. +0.70)
            double ix = side * 1.40, iy = 0.74;
            AddSlopedNacelleLoft(g, "sp_pod_skin", L, ix, 22,
            [
                (-3.55, 0.48, 0.14, 0.00),
                (-2.65, 0.58, 0.34, 0.24),
                (-1.60, 0.68, 0.48, 0.50),
                (-0.45, 0.73, 0.55, 0.72),
                ( 0.45, 0.74, 0.56, 0.86),
                ( 0.70, 0.74, 0.52, 0.98)
            ]);
            // Polished chrome/titanium intake lip ring & dark compressor tunnel + radial fan face + splitter vanes
            AddOffsetRevolution(g, "sp_chrome", L, new Vec3(ix, iy, 0), 22,
            [
                (0.64, 0.525, 0.0),
                (0.74, 0.505, 0.5),
                (0.75, 0.435, 0.8),
                (0.54, 0.420, 1.0)
            ]);
            AddDiscAt(g, 22, new Vec3(ix, iy, 0.54), 0.42, faceForward: true, "sp_intake_fan", L);
            // Horizontal aerodynamic splitter vanes inside circular intake mouth (distinctive in reference drawing!)
            g.Add(new BoxElement { Material = "sp_titanium",   Layer = L, Position = new Vec3(ix, iy + 0.12, 0.62), Size = new Vec3(0.74, 0.04, 0.24) });
            g.Add(new BoxElement { Material = "sp_titanium",   Layer = L, Position = new Vec3(ix, iy - 0.10, 0.62), Size = new Vec3(0.76, 0.04, 0.24) });
            g.Add(new BoxElement { Material = "sp_dark_steel", Layer = L, Position = new Vec3(ix, iy,        0.58), Size = new Vec3(0.05, 0.76, 0.22) });

            // C. TWIN AFT FUSION THRUSTER BELLS (Z = -4.25 -> -4.65)
            AddOffsetRevolution(g, "sp_gunmetal", L, new Vec3(bx, 0.00, 0), 24,
            [
                (-4.20, 0.50, 0.0),
                (-4.42, 0.48, 0.5),
                (-4.65, 0.39, 1.0)
            ]);
            for (int k = 0; k < 14; k++)
            {
                double ang = k * (2.0 * System.Math.PI / 14.0);
                g.Add(new BoxElement
                {
                    Material = k % 2 == 0 ? "sp_dark_steel" : "sp_titanium", Layer = L,
                    Position = new Vec3(bx + System.Math.Cos(ang) * 0.40, System.Math.Sin(ang) * 0.40, -4.55),
                    Size = new Vec3(0.14, 0.04, 0.32),
                    RotationDeg = new Vec3(0, 0, k * (360.0 / 14.0) + 90.0)
                });
            }
            AddDiscAt(g, 20, new Vec3(bx, 0.00, -4.48), 0.35, faceForward: false, "sp_thruster_glow", L);
            g.Add(new PtElement { Name = side > 0 ? "sparrowhawk_exhaust_L" : "sparrowhawk_exhaust_R", Layer = L, Position = new Vec3(bx, 0.00, -4.68) });
        }

        // D. SINGLE CENTRAL VERTICAL TAILFIN + DORSAL SPINE FILLET + TOP CYLINDRICAL ECM/THRUSTER POD
        const double centralTailSpan = 2.68;
        var centralTailRoot = new Vec3(0.00, 0.34, -2.55);
        AddVerticalTailFin(g, L, "sp_tail_skin",
            rootCenter: centralTailRoot,
            rootChord: 2.45, tipChord: 1.15,
            span: centralTailSpan, tipOffsetZ: -1.18, cantDeg: 0.0, rootThick: 0.16, tipThick: 0.06);
        // Sleek dorsal spine fillet fairing blending central tail root into aft Section 3 turtledeck
        g.Add(new BoxElement   { Material = "sp_pod_skin", Layer = L, Position = new Vec3(0, 0.48, -2.50), Size = new Vec3(0.20, 0.24, 2.55) });
        g.Add(new WedgeElement { Material = "sp_pod_skin", Layer = L, Position = new Vec3(0, 0.58, -1.25), Size = new Vec3(0.18, 0.18, 0.42) });

        double cTipY = centralTailRoot.Y + centralTailSpan;
        double cTipZ = centralTailRoot.Z - 1.18;
        AddOffsetRevolution(g, "sp_metal_solid", L, new Vec3(0.0, cTipY, cTipZ), 18,
        [
            (-0.69, 0.13, 0.00),
            (-0.52, 0.24, 0.22),
            ( 0.48, 0.24, 0.80),
            ( 0.69, 0.16, 0.96)
        ]);
        g.Add(new CylElement { Material = "sp_titanium", Layer = L, Position = new Vec3(0.0, cTipY, cTipZ + 0.52), Radius = 0.245, Length = 0.06, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        AddDiscAt(g, 16, new Vec3(0.0, cTipY, cTipZ + 0.69), 0.155, faceForward: true,  "sp_sapphire", L);
        AddDiscAt(g, 16, new Vec3(0.0, cTipY, cTipZ - 0.69), 0.125, faceForward: false, "sp_gunmetal", L);

        // E. CENTRAL RECESSED COCKPIT POD & AERODYNAMIC NOSE RADOME
        for (int s = 0; s < CenterPodStations.Length - 1; s++)
        {
            var a = CenterPodStations[s];
            var b = CenterPodStations[s + 1];
            bool isOpenBay = s == 3 || s == 4; // Open recessed cockpit tub spans Z = -0.10 .. +1.95; nose Z >= 1.95 is sealed solid!
            Vec3 ringCenter = new(0, (a.TopY + a.BotY) * 0.25 + (b.TopY + b.BotY) * 0.25, (a.Z + b.Z) * 0.5);

            for (int i = 0; i < PodRing.Length; i++)
            {
                int iNext = (i + 1) % PodRing.Length;
                // Dorsal cockpit opening covers top 4 sectors i=6..9 (X in ~[-0.52, +0.52]) matching the canopy sill width cleanly
                if (isOpenBay && i is >= 6 and <= 9)
                    continue;

                Vec3 pA0 = EvalPodVertex(a, i);
                Vec3 pA1 = EvalPodVertex(a, iNext);
                Vec3 pB0 = EvalPodVertex(b, i);
                Vec3 pB1 = EvalPodVertex(b, iNext);
                double u0 = PodRing[i].U;
                double u1 = iNext == 0 ? 1.0 : PodRing[iNext].U;
                EmitOutwardQuad(g, "sp_pod_skin", L, pA0, pA1, pB1, pB0,
                    new Vec2(u0, a.V), new Vec2(u1, a.V), new Vec2(u1, b.V), new Vec2(u0, b.V), ringCenter);
            }
        }
        // Seal aft (-Z) and forward (+Z) central pod bulkheads watertight
        var aftSt = CenterPodStations[0];
        Vec3 aftCenter = new(0, (aftSt.TopY + aftSt.BotY) * 0.5, aftSt.Z);
        Vec3 aftInterior = new(0, aftCenter.Y, aftSt.Z + 0.45);
        for (int i = 0; i < PodRing.Length; i++)
        {
            int iNext = (i + 1) % PodRing.Length;
            EmitOutwardTri(g, "sp_gunmetal", L, aftCenter, EvalPodVertex(aftSt, i), EvalPodVertex(aftSt, iNext), aftInterior);
        }

        var fwdSt = CenterPodStations[^1];
        Vec3 fwdCenter = new(0, (fwdSt.TopY + fwdSt.BotY) * 0.5, fwdSt.Z);
        Vec3 fwdInterior = new(0, fwdCenter.Y, fwdSt.Z - 0.35);
        for (int i = 0; i < PodRing.Length; i++)
        {
            int iNext = (i + 1) % PodRing.Length;
            EmitOutwardTri(g, "sp_titanium", L, fwdCenter, EvalPodVertex(fwdSt, i), EvalPodVertex(fwdSt, iNext), fwdInterior);
        }

        // Central aft auxiliary vector nozzle mounting collar, radial ribs & pitot probe
        g.Add(new CylElement { Material = "sp_titanium", Layer = L, Position = new Vec3(0, 0.04, -3.86), Radius = 0.40, Length = 0.08, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        for (int k = 0; k < 4; k++)
        {
            double ang = (k * 90.0 + 45.0) * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "sp_dark_steel", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.46, 0.04 + System.Math.Sin(ang) * 0.32, -3.87),
                Size = new Vec3(0.18, 0.06, 0.08),
                RotationDeg = new Vec3(0, 0, k * 90.0 + 45.0)
            });
        }
        AddOffsetRevolution(g, "sp_gunmetal", L, new Vec3(0, 0.04, 0), 18,
        [
            (-3.82, 0.34, 0.0),
            (-4.22, 0.26, 1.0)
        ]);
        AddDiscAt(g, 16, new Vec3(0, 0.04, -4.18), 0.21, faceForward: false, "sp_thruster_glow", L);
        g.Add(new CylElement { Material = "sp_chrome", Layer = L, Position = new Vec3(0, -0.06, 3.74), Radius = 0.025, Length = 0.28, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        // F. COCKPIT TUB, AVIONICS, PILOT, AND FIXED SECTIONS 1 & 3 OF THE 3-SECTION FRAMED CANOPY
        AddCockpitInterior(g, L);
        AddFixedCanopySections1And3(g, L);

        EmitElements(sb, g);
        sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement
        {
            Target = "#sparrowhawk_pilot", Layer = L, Position = new Vec3(0, 0.08, 0.48), RotationDeg = Vec3.Zero
        }));
        return sb.ToString();
    }

    private static Vec3 EvalBoomVertex(double cx, double z, double r, double ang) =>
        new(cx + System.Math.Cos(ang) * r, System.Math.Sin(ang) * r, z);

    private static Vec3 EvalPodVertex(PodStation s, int idx)
    {
        var (fx, fy, _) = PodRing[idx];
        double halfH = (s.TopY - s.BotY) * 0.5;
        double midY  = (s.TopY + s.BotY) * 0.5;
        return new Vec3(fx * s.HalfW, midY + fy * halfH, s.Z);
    }

    private static void AddCockpitInterior(List<GeometryElement> g, string L)
    {
        // Tub floor, bulkheads & armored side consoles tucked cleanly inside the metallic hull shell (Z = -0.20 .. +1.95)
        g.Add(new BoxElement { Material = "sp_cockpit_dark", Layer = L, Position = new Vec3(0,     0.06, 0.86), Size = new Vec3(0.92, 0.16, 2.15) });
        g.Add(new BoxElement { Material = "sp_cockpit_dark", Layer = L, Position = new Vec3( 0.41, 0.22, 0.82), Size = new Vec3(0.12, 0.34, 2.02) });
        g.Add(new BoxElement { Material = "sp_cockpit_dark", Layer = L, Position = new Vec3(-0.41, 0.22, 0.82), Size = new Vec3(0.12, 0.34, 2.02) });
        g.Add(new BoxElement { Material = "sp_cockpit_dark", Layer = L, Position = new Vec3(0,     0.30, -0.14), Size = new Vec3(0.88, 0.48, 0.16) });
        g.Add(new BoxElement { Material = "sp_cockpit_dark", Layer = L, Position = new Vec3(0,     0.20,  1.88), Size = new Vec3(0.84, 0.32, 0.16) });
        // Pilot seat + headrest + ejection handle loop
        g.Add(new BoxElement { Material = "sp_gunmetal",     Layer = L, Position = new Vec3(0, 0.36, 0.16), Size = new Vec3(0.42, 0.62, 0.14), RotationDeg = new Vec3(-14, 0, 0) });
        g.Add(new BoxElement { Material = "sp_red_trim",     Layer = L, Position = new Vec3(0, 0.68, 0.08), Size = new Vec3(0.14, 0.05, 0.05) });
        // Backlit MFD dashboard + sealed dark glare shield meeting solid nose deck at Z = +1.95
        g.Add(new BoxElement { Material = "sp_cockpit_dark", Layer = L, Position = new Vec3(0, 0.24, 1.62), Size = new Vec3(0.82, 0.30, 0.52) });
        g.Add(new QuadElement
        {
            Material = "sp_avionics", Layer = L,
            P1 = new Vec3(-0.34, 0.16, 1.36), P2 = new Vec3(0.34, 0.16, 1.36),
            P3 = new Vec3( 0.34, 0.40, 1.44), P4 = new Vec3(-0.34, 0.40, 1.44),
            HasExplicitUv = true, Uv1 = new Vec2(0, 0), Uv2 = new Vec2(1, 0), Uv3 = new Vec2(1, 1), Uv4 = new Vec2(0, 1)
        });
        g.Add(new BoxElement { Material = "sp_hud_glass",  Layer = L, Position = new Vec3(0, 0.52, 1.50), Size = new Vec3(0.28, 0.20, 0.03), RotationDeg = new Vec3(-32, 0, 0) });
        g.Add(new CylElement { Material = "sp_dark_steel", Layer = L, Position = new Vec3(0, 0.18, 1.06), Radius = 0.028, Length = 0.24, Segments = 8, RotationDeg = new Vec3(-12, 0, 0) });
    }

    private static void AddFixedCanopySections1And3(List<GeometryElement> g, string L)
    {
        // SECTION 1: Fixed Front Framed Windshield (Z = +1.15 .. +2.46)
        var frontStations = new (double Z, double HalfW, double BaseY, double CrownY)[]
        {
            (1.15, 0.54, 0.45, 0.95),
            (1.75, 0.48, 0.41, 0.81),
            (2.18, 0.36, 0.36, 0.59),
            (2.46, 0.18, 0.31, 0.35)
        };
        EmitCanopyArcLoft(g, L, "sp_canopy_glass", frontStations, segments: 8, closedForwardCap: true);
        // Sculpted front framing: heavy curved aft arch joining Section 2, nose fairing arch, and piecewise curved mullions & sill rails
        AddCanopyArchRib(g, L, "sp_frame_metal", z: 1.15, halfW: 0.555, baseY: 0.44, crownY: 0.965, thick: 0.048, depth: 0.065);
        AddCanopyArchRib(g, L, "sp_frame_metal", z: 2.46, halfW: 0.195, baseY: 0.30, crownY: 0.360, thick: 0.044, depth: 0.065);
        EmitCanopyProfileStruts(g, L, "sp_frame_metal", frontStations, [0.00, 0.33, 0.67, 1.00], [0.032, 0.026, 0.026, 0.032]);

        // SECTION 3: Fixed Aft Glazed Turtledeck Quarter Window (Z = -1.15 .. -0.10)
        var aftStations = new (double Z, double HalfW, double BaseY, double CrownY)[]
        {
            (-1.15, 0.40, 0.52, 0.66),
            (-0.62, 0.50, 0.49, 0.84),
            (-0.10, 0.55, 0.46, 0.95)
        };
        EmitCanopyArcLoft(g, L, "sp_canopy_glass", aftStations, segments: 8, closedForwardCap: false);
        // Sculpted aft turtledeck arches & piecewise curved framing mullions matching the drawing
        AddCanopyArchRib(g, L, "sp_frame_metal", z: -0.10, halfW: 0.560, baseY: 0.45, crownY: 0.965, thick: 0.046, depth: 0.065);
        AddCanopyArchRib(g, L, "sp_frame_metal", z: -1.15, halfW: 0.415, baseY: 0.51, crownY: 0.680, thick: 0.048, depth: 0.080);
        EmitCanopyProfileStruts(g, L, "sp_frame_metal", aftStations, [0.00, 0.33, 0.67, 1.00], [0.032, 0.026, 0.026, 0.032]);
    }

    private static void EmitCanopyProfileStruts(
        List<GeometryElement> g, string L, string mat,
        (double Z, double HalfW, double BaseY, double CrownY)[] stations,
        double[] tFracs, double[] radii)
    {
        for (int s = 0; s < stations.Length - 1; s++)
        {
            var a = stations[s];
            var b = stations[s + 1];
            for (int k = 0; k < tFracs.Length; k++)
            {
                double theta = tFracs[k] * System.Math.PI;
                Vec3 pA = new(-System.Math.Cos(theta) * a.HalfW, a.BaseY + System.Math.Sin(theta) * (a.CrownY - a.BaseY), a.Z);
                Vec3 pB = new(-System.Math.Cos(theta) * b.HalfW, b.BaseY + System.Math.Sin(theta) * (b.CrownY - b.BaseY), b.Z);
                AddAlignedStrut(g, pA, pB, radii[k], mat, L);
            }
        }
    }

    private static List<GeometryElement> BuildPilotFigure(string L) =>
    [
        new BoxElement { Material = "sp_gunmetal",  Layer = L, Position = new Vec3(0, 0.22, 0.00), Size = new Vec3(0.32, 0.38, 0.20), RotationDeg = new Vec3(-12, 0, 0) },
        new BoxElement { Material = "sp_red_trim",  Layer = L, Position = new Vec3( 0.17, 0.34, 0.00), Size = new Vec3(0.06, 0.12, 0.14) },
        new BoxElement { Material = "sp_red_trim",  Layer = L, Position = new Vec3(-0.17, 0.34, 0.00), Size = new Vec3(0.06, 0.12, 0.14) },
        new BoxElement { Material = "sp_titanium",  Layer = L, Position = new Vec3( 0.14, 0.22, 0.22), Size = new Vec3(0.09, 0.09, 0.28), RotationDeg = new Vec3(14, 0, 0) },
        new BoxElement { Material = "sp_titanium",  Layer = L, Position = new Vec3(-0.14, 0.22, 0.22), Size = new Vec3(0.09, 0.09, 0.28), RotationDeg = new Vec3(14, 0, 0) },
        new CylElement { Material = "sp_white_trim",Layer = L, Position = new Vec3(0, 0.48, -0.02), Radius = 0.125, Length = 0.18, Segments = 14 },
        new CylElement { Material = "sp_copper",    Layer = L, Position = new Vec3(0, 0.49,  0.04), Radius = 0.105, Length = 0.12, Segments = 14 }
    ];

    // =========================================================================
    // 2. SECTION 2 ARTICULATED MIDDLE FRAMED SEMI-TRANSPARENT CANOPY
    // =========================================================================
    private static string BuildCanopySource()
    {
        const string L = "sparrowhawk_canopy";
        var sb = BeginSubmodel("SPR-H5 SPARROWHAWK: SECTION 2 HINGED FRAMED BUBBLE CANOPY (ORIGIN = HINGE)", L);
        var g = new List<GeometryElement>();

        // Hinged at world (0, 0.72, -0.10), spanning local Z = 0.00 .. +1.25 (world Z = -0.10 .. +1.15)
        var midStations = new (double Z, double HalfW, double BaseY, double CrownY)[]
        {
            (0.00, 0.550, -0.25, 0.24),
            (0.62, 0.555, -0.26, 0.27),
            (1.25, 0.540, -0.26, 0.23)
        };
        EmitCanopyArcLoft(g, L, "sp_canopy_glass", midStations, segments: 8, closedForwardCap: false);

        // Heavy curved front & aft metallic arch frames + overhead center & quarter ribs following glass curve
        AddCanopyArchRib(g, L, "sp_frame_metal", z: 0.02, halfW: 0.562, baseY: -0.26, crownY: 0.255, thick: 0.048, depth: 0.068);
        AddCanopyArchRib(g, L, "sp_frame_metal", z: 1.23, halfW: 0.552, baseY: -0.27, crownY: 0.245, thick: 0.048, depth: 0.068);
        EmitCanopyProfileStruts(g, L, "sp_frame_metal", midStations, [0.28, 0.50, 0.72], [0.022, 0.028, 0.022]);
        g.Add(new BoxElement { Material = "sp_frame_metal", Layer = L, Position = new Vec3( 0.545, -0.25, 0.625), Size = new Vec3(0.055, 0.055, 1.25) });
        g.Add(new BoxElement { Material = "sp_frame_metal", Layer = L, Position = new Vec3(-0.545, -0.25, 0.625), Size = new Vec3(0.055, 0.055, 1.25) });
        // Hinge torque tube
        g.Add(new CylElement { Material = "sp_titanium", Layer = L, Position = new Vec3(0, 0.00, 0.00), Radius = 0.036, Length = 0.66, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    private static void EmitCanopyArcLoft(
        List<GeometryElement> g, string L, string glassMat,
        (double Z, double HalfW, double BaseY, double CrownY)[] stations,
        int segments, bool closedForwardCap)
    {
        for (int s = 0; s < stations.Length - 1; s++)
        {
            var a = stations[s];
            var b = stations[s + 1];
            Vec3 interior = new(0, System.Math.Min(a.BaseY, b.BaseY) - 0.15, (a.Z + b.Z) * 0.5);
            for (int k = 0; k < segments; k++)
            {
                double t0 = (double)k / segments * System.Math.PI;
                double t1 = (double)(k + 1) / segments * System.Math.PI;
                Vec3 a0 = new(-System.Math.Cos(t0) * a.HalfW, a.BaseY + System.Math.Sin(t0) * (a.CrownY - a.BaseY), a.Z);
                Vec3 a1 = new(-System.Math.Cos(t1) * a.HalfW, a.BaseY + System.Math.Sin(t1) * (a.CrownY - a.BaseY), a.Z);
                Vec3 b0 = new(-System.Math.Cos(t0) * b.HalfW, b.BaseY + System.Math.Sin(t0) * (b.CrownY - b.BaseY), b.Z);
                Vec3 b1 = new(-System.Math.Cos(t1) * b.HalfW, b.BaseY + System.Math.Sin(t1) * (b.CrownY - b.BaseY), b.Z);
                EmitOutwardQuad(g, glassMat, L, a0, a1, b1, b0,
                    new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1), interior);
            }
        }
        if (closedForwardCap)
        {
            var last = stations[^1];
            Vec3 tipCenter = new(0, (last.BaseY + last.CrownY) * 0.5, last.Z + 0.04);
            for (int k = 0; k < segments; k++)
            {
                double t0 = (double)k / segments * System.Math.PI;
                double t1 = (double)(k + 1) / segments * System.Math.PI;
                Vec3 p0 = new(-System.Math.Cos(t0) * last.HalfW, last.BaseY + System.Math.Sin(t0) * (last.CrownY - last.BaseY), last.Z);
                Vec3 p1 = new(-System.Math.Cos(t1) * last.HalfW, last.BaseY + System.Math.Sin(t1) * (last.CrownY - last.BaseY), last.Z);
                EmitOutwardTri(g, "sp_frame_metal", L, tipCenter, p1, p0, new Vec3(0, last.BaseY - 0.1, last.Z - 0.1));
            }
        }
    }

    private static void AddCanopyArchRib(
        List<GeometryElement> g, string L, string mat,
        double z, double halfW, double baseY, double crownY, double thick, double depth)
    {
        const int segs = 8;
        for (int k = 0; k < segs; k++)
        {
            double t0 = (double)k / segs * System.Math.PI;
            double t1 = (double)(k + 1) / segs * System.Math.PI;
            Vec3 p0 = new(-System.Math.Cos(t0) * halfW, baseY + System.Math.Sin(t0) * (crownY - baseY), z);
            Vec3 p1 = new(-System.Math.Cos(t1) * halfW, baseY + System.Math.Sin(t1) * (crownY - baseY), z);
            Vec3 d = p1 - p0;
            double segLen = d.Length;
            double angZ = System.Math.Atan2(d.Y, d.X) * 180.0 / System.Math.PI;
            g.Add(new BoxElement
            {
                Material = mat, Layer = L,
                Position = (p0 + p1) * 0.5,
                Size = new Vec3(segLen + 0.015, thick, depth),
                RotationDeg = new Vec3(0, 0, angZ)
            });
        }
    }

    // =========================================================================
    // 3. SWEPT WINGS + EMBEDDED WING LASER POD + BI-DIRECTIONAL TIP ENDPLATES
    // =========================================================================
    private static string BuildWingSource(bool isLeftPositiveX)
    {
        string sideTag = isLeftPositiveX ? "LEFT (+X)" : "RIGHT (-X)";
        double sSign = isLeftPositiveX ? 1.0 : -1.0;
        const string L = "sparrowhawk_wings";
        var sb = BeginSubmodel($"SPR-H5 SPARROWHAWK: SWEPT WING, EMBEDDED LASER POD & ENDPLATES ({sideTag})", L);
        var g = new List<GeometryElement>();

        // 4 airfoil span stations overlapping solidly into outer boom wall (X = ±1.92 .. ±6.22 m)
        var stations = new (double XAbs, double ZLead, double ZTrail, double YMid, double HalfThick, double U)[]
        {
            (1.92,  1.05, -3.45, -0.04, 0.16, 0.00), // 0: Anchored 0.28 m inside boom wall!
            (3.25,  0.15, -3.55, -0.03, 0.13, 0.34), // 1: Embedded wing medium laser pod station
            (4.75, -0.82, -3.70, -0.02, 0.10, 0.68), // 2: Checkerboard wing band zone
            (6.22, -1.75, -3.85, -0.02, 0.07, 1.00)  // 3: Outer wingtip endplate mount
        };

        var airfoil = new (double C, double Top, double Bot)[]
        {
            (0.00,  0.00,  0.00),
            (0.18,  0.72, -0.45),
            (0.45,  0.66, -0.42),
            (0.75,  0.40, -0.26),
            (1.00,  0.00,  0.00)
        };

        for (int s = 0; s < stations.Length - 1; s++)
        {
            var a = stations[s];
            var b = stations[s + 1];
            Vec3 interior = new(sSign * (a.XAbs + b.XAbs) * 0.5, (a.YMid + b.YMid) * 0.5, (a.ZLead + a.ZTrail + b.ZLead + b.ZTrail) * 0.25);

            for (int k = 0; k < airfoil.Length - 1; k++)
            {
                Vec3 a0 = EvalAirfoil(a, airfoil[k].C, airfoil[k].Top);
                Vec3 a1 = EvalAirfoil(a, airfoil[k + 1].C, airfoil[k + 1].Top);
                Vec3 b0 = EvalAirfoil(b, airfoil[k].C, airfoil[k].Top);
                Vec3 b1 = EvalAirfoil(b, airfoil[k + 1].C, airfoil[k + 1].Top);
                EmitOutwardQuad(g, "sp_wing_skin", L, a0, a1, b1, b0,
                    new Vec2(a.U, 1 - airfoil[k].C), new Vec2(a.U, 1 - airfoil[k + 1].C),
                    new Vec2(b.U, 1 - airfoil[k + 1].C), new Vec2(b.U, 1 - airfoil[k].C), interior);
            }
            for (int k = 0; k < airfoil.Length - 1; k++)
            {
                Vec3 a0 = EvalAirfoil(a, airfoil[k].C, airfoil[k].Bot);
                Vec3 a1 = EvalAirfoil(a, airfoil[k + 1].C, airfoil[k + 1].Bot);
                Vec3 b0 = EvalAirfoil(b, airfoil[k].C, airfoil[k].Bot);
                Vec3 b1 = EvalAirfoil(b, airfoil[k + 1].C, airfoil[k + 1].Bot);
                EmitOutwardQuad(g, "sp_wing_skin", L, a0, b0, b1, a1,
                    new Vec2(a.U, 1 - airfoil[k].C), new Vec2(b.U, 1 - airfoil[k].C),
                    new Vec2(b.U, 1 - airfoil[k + 1].C), new Vec2(a.U, 1 - airfoil[k + 1].C), interior);
            }
        }

        Vec3 EvalAirfoil((double XAbs, double ZLead, double ZTrail, double YMid, double HalfThick, double U) ws, double c, double yFrac)
        {
            double z = ws.ZLead - c * (ws.ZLead - ws.ZTrail);
            double y = ws.YMid + yFrac * ws.HalfThick;
            return new Vec3(sSign * ws.XAbs, y, z);
        }

        // B. EMBEDDED SECONDARY WING LASER NACELLE FAIRING (|X| = 3.25 m, blends cleanly into wing)
        AddOffsetRevolution(g, "sp_pod_skin", L, new Vec3(sSign * 3.25, -0.02, 0), 20,
        [
            (-2.65, 0.08, 0.00),
            (-2.15, 0.21, 0.22),
            (-1.05, 0.24, 0.58),
            ( 0.05, 0.23, 0.90),
            ( 0.36, 0.21, 1.00)
        ]);
        AddDiscAt(g, 18, new Vec3(sSign * 3.25, -0.02, 0.36), 0.21, faceForward: true, "sp_dark_steel", L);
        g.Add(new CylElement { Material = "sp_titanium", Layer = L, Position = new Vec3(sSign * 3.25, -0.02, 0.24), Radius = 0.235, Length = 0.06, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

        // C. BI-DIRECTIONAL WINGTIP ENDPLATE STABILIZERS + TIP POD (|X| = 6.22 m)
        AddOffsetRevolution(g, "sp_metal_solid", L, new Vec3(sSign * 6.22, -0.02, 0), 18,
        [
            (-4.05, 0.12, 0.00),
            (-3.75, 0.20, 0.16),
            (-1.75, 0.20, 0.86),
            (-1.45, 0.06, 1.00)
        ]);
        // Upward-swept vertical winglet (Y = +0.08 .. +1.55)
        AddVerticalTailFin(g, L, "sp_tail_skin",
            rootCenter: new Vec3(sSign * 6.22, 0.06, -2.95),
            rootChord: 1.70, tipChord: 0.72,
            span: 1.48, tipOffsetZ: -0.78, cantDeg: sSign * 10.0, rootThick: 0.08, tipThick: 0.035);
        // Downward-swept ventral winglet (Y = -0.08 .. -1.40 — safely 0.62 m above ground at Y = -2.02 m!)
        AddVerticalTailFin(g, L, "sp_tail_skin",
            rootCenter: new Vec3(sSign * 6.22, -0.08, -2.95),
            rootChord: 1.65, tipChord: 0.70,
            span: -1.32, tipOffsetZ: -0.72, cantDeg: sSign * -10.0, rootThick: 0.08, tipThick: 0.035);
        // Navigation beacon pod (port = green, starboard = red)
        g.Add(new BoxElement
        {
            Material = isLeftPositiveX ? "sp_nav_green" : "sp_nav_red", Layer = L,
            Position = new Vec3(sSign * 6.42, -0.02, -2.35),
            Size = new Vec3(0.08, 0.08, 0.30)
        });

        // D. TWO STREAMLINED UNDER-WING HARDPOINT PYLONS PER WING (holding Piranha Hound Missiles)
        // Station 0: X = ±2.58, Z = -1.25 (clears boom 2.18 & laser pod 3.01)
        // Station 1: X = ±4.35, Z = -1.85 (outboard mid-wing)
        foreach (var (px, py, pz) in new[] { (sSign * 2.58, -0.22, -1.25), (sSign * 4.35, -0.19, -1.85) })
        {
            g.Add(new BoxElement   { Material = "sp_gunmetal", Layer = L, Position = new Vec3(px, py, pz), Size = new Vec3(0.07, 0.22, 1.35) });
            g.Add(new BoxElement   { Material = "sp_titanium", Layer = L, Position = new Vec3(px, py - 0.11, pz), Size = new Vec3(0.11, 0.05, 1.42) });
            g.Add(new WedgeElement { Material = "sp_gunmetal", Layer = L, Position = new Vec3(px, py, pz + 0.76), Size = new Vec3(0.07, 0.22, 0.22) });
        }

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 4. RETRACTABLE 5-WHEEL INLINE TANDEM "SLED" LANDING GEAR + BAY DOORS
    // =========================================================================
    private static string BuildSledGearSource()
    {
        const string L = "sparrowhawk_sled_gear";
        var sb = BeginSubmodel("SPR-H5 SPARROWHAWK: RETRACTABLE 5-WHEEL INLINE TANDEM SLED GEAR (LEVEL AT Y_WORLD = -2.02m)", L);
        var g = new List<GeometryElement>();

        // Local origin (0,0,0) mounts at boom underside (X = ±1.42, Y = -0.58, Z = 0.00).
        // 5 inline wide tires (Radius = 0.21 m) centered at Y_local = -1.23 -> tire bottoms at Y_local = -1.44 -> world Y = -2.02 m!
        // Ground clearance under lowest downward wingtip winglet (Y = -1.40 m) = +0.62 m!

        // Main longitudinal machined titanium tandem bogie sled beam (3.16 m long, Z = -1.58 .. +1.58)
        g.Add(new BoxElement   { Material = "sp_titanium",   Layer = L, Position = new Vec3(0, -1.04, 0.00), Size = new Vec3(0.32, 0.14, 3.05) });
        g.Add(new WedgeElement { Material = "sp_titanium",   Layer = L, Position = new Vec3(0, -1.04,  1.64), Size = new Vec3(0.30, 0.14, 0.24) });
        g.Add(new WedgeElement { Material = "sp_titanium",   Layer = L, Position = new Vec3(0, -1.04, -1.64), Size = new Vec3(0.30, 0.14, 0.24), RotationDeg = new Vec3(0, 180, 0) });
        // Side longitudinal suspension rails & forward taxi spotlight
        g.Add(new BoxElement { Material = "sp_gunmetal",   Layer = L, Position = new Vec3( 0.17, -1.12, 0.00), Size = new Vec3(0.05, 0.10, 2.75) });
        g.Add(new BoxElement { Material = "sp_gunmetal",   Layer = L, Position = new Vec3(-0.17, -1.12, 0.00), Size = new Vec3(0.05, 0.10, 2.75) });
        g.Add(new BoxElement { Material = "sp_taxi_light", Layer = L, Position = new Vec3(0, -1.03, 1.76), Size = new Vec3(0.14, 0.08, 0.04) });

        // Twin vertical telescoping oleo-hydraulic retract struts (forward & aft at Z = ±0.92)
        foreach (double sz in new[] { -0.92, 0.92 })
        {
            g.Add(new CylElement { Material = "sp_metal_solid", Layer = L, Position = new Vec3(0, -0.28, sz), Radius = 0.075, Length = 0.72, Segments = 14 });
            g.Add(new CylElement { Material = "sp_chrome",      Layer = L, Position = new Vec3(0, -0.78, sz), Radius = 0.052, Length = 0.56, Segments = 12 });
            // Upper trunnion crosspin + diagonal drag brace + scissor torque link
            g.Add(new CylElement { Material = "sp_titanium", Layer = L, Position = new Vec3(0, 0.00, sz), Radius = 0.065, Length = 0.42, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
            AddAlignedStrut(g, new Vec3(0, -0.18, sz - (sz > 0 ? 0.36 : -0.36)), new Vec3(0, -0.68, sz), 0.032, "sp_gunmetal", L);
            AddAlignedStrut(g, new Vec3(0, -0.58, sz - 0.05), new Vec3(0, -0.76, sz - 0.16), 0.022, "sp_chrome", L);
            AddAlignedStrut(g, new Vec3(0, -0.76, sz - 0.16), new Vec3(0, -0.94, sz - 0.04), 0.022, "sp_chrome", L);
        }

        // 5 inline treaded aerospace wheels in a tandem sled row (Z = -1.20, -0.60, 0.00, +0.60, +1.20)
        for (int w = 0; w < 5; w++)
        {
            double wz = -1.20 + w * 0.60;
            // Individual shock piston & brake caliper bracket
            g.Add(new CylElement { Material = "sp_chrome",      Layer = L, Position = new Vec3(0, -1.14, wz), Radius = 0.035, Length = 0.22, Segments = 10 });
            g.Add(new CylElement { Material = "sp_titanium",    Layer = L, Position = new Vec3(0, -1.23, wz), Radius = 0.040, Length = 0.38, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "sp_tire_rubber", Layer = L, Position = new Vec3(0, -1.23, wz), Radius = 0.21,  Length = 0.25, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
            // Left & right brushed hub rims
            g.Add(new CylElement { Material = "sp_metal_solid", Layer = L, Position = new Vec3( 0.130, -1.23, wz), Radius = 0.105, Length = 0.02, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "sp_metal_solid", Layer = L, Position = new Vec3(-0.130, -1.23, wz), Radius = 0.105, Length = 0.02, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        }

        EmitElements(sb, g);
        return sb.ToString();
    }

    private static string BuildBayDoorSource()
    {
        const string L = "sparrowhawk_sled_gear";
        var sb = BeginSubmodel("SPR-H5 SPARROWHAWK: FLUSH HINGED VENTRAL SLED BAY DOOR (HINGE AT X=0 -> EXTENDS +0.24m)", L);
        var g = new List<GeometryElement>();

        // Local hinge sits along Z-axis at (0,0,0); door slab extends inward X in [0 .. +0.24 m].
        // Mounted at (X_boom - 0.24, ROT 0 0 -doorDeg) and (X_boom + 0.24, ROT 0 180 +doorDeg)
        // so closed (0 deg) meets flush down center X_boom and open (84 deg) clears 0.38m-wide sled wheels cleanly!
        g.Add(new BoxElement { Material = "sp_metal_solid", Layer = L, Position = new Vec3(0.120, 0.000, 0), Size = new Vec3(0.245, 0.04, 3.56) });
        g.Add(new BoxElement { Material = "sp_titanium",    Layer = L, Position = new Vec3(0.120, 0.024, 0), Size = new Vec3(0.200, 0.015, 3.46) });
        g.Add(new CylElement { Material = "sp_gunmetal",    Layer = L, Position = new Vec3(0.000, 0.010,  1.25), Radius = 0.024, Length = 0.22, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "sp_gunmetal",    Layer = L, Position = new Vec3(0.000, 0.010, -1.25), Radius = 0.024, Length = 0.22, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // SHARED GEOMETRY & EMISSION HELPERS
    // =========================================================================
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

        Vec3 rFwd = rootCenter + new Vec3(0, 0,  rootChord * 0.5);
        Vec3 rMid = rootCenter + new Vec3(0, 0,  rootChord * 0.05);
        Vec3 rAft = rootCenter + new Vec3(0, 0, -rootChord * 0.5);

        Vec3 tCent = rootCenter + spanVec + new Vec3(0, 0, tipOffsetZ);
        Vec3 tFwd  = tCent + new Vec3(0, 0,  tipChord * 0.5);
        Vec3 tMid  = tCent + new Vec3(0, 0,  tipChord * 0.05);
        Vec3 tAft  = tCent + new Vec3(0, 0, -tipChord * 0.5);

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
        EmitOutwardQuad(g, mat, L, tRing[0], tRing[1], tRing[2], tRing[3],
            new Vec2(0.5, 0.90), new Vec2(0.5, 0.90), new Vec2(0.5, 0.98), new Vec2(0.5, 0.98), tCent - spanVec.Normalized() * 0.2);
        EmitOutwardQuad(g, mat, L, rRing[3], rRing[2], rRing[1], rRing[0],
            new Vec2(0.5, 0.02), new Vec2(0.5, 0.02), new Vec2(0.5, 0.05), new Vec2(0.5, 0.05), interior + spanVec.Normalized() * 0.2);
    }

    private static void AddSlopedNacelleLoft(
        List<GeometryElement> g, string mat, string L, double cx, int segs,
        (double Z, double Y, double R, double V)[] profile)
    {
        for (int s = 0; s < profile.Length - 1; s++)
        {
            var a = profile[s];
            var b = profile[s + 1];
            Vec3 interior = new(cx, (a.Y + b.Y) * 0.5, (a.Z + b.Z) * 0.5);
            for (int i = 0; i < segs; i++)
            {
                double ang0 = i * 2.0 * System.Math.PI / segs;
                double ang1 = (i + 1) * 2.0 * System.Math.PI / segs;
                double c0 = System.Math.Cos(ang0), s0 = System.Math.Sin(ang0);
                double c1 = System.Math.Cos(ang1), s1 = System.Math.Sin(ang1);
                Vec3 pA0 = new(cx + c0 * a.R, a.Y + s0 * a.R, a.Z);
                Vec3 pA1 = new(cx + c1 * a.R, a.Y + s1 * a.R, a.Z);
                Vec3 pB0 = new(cx + c0 * b.R, b.Y + s0 * b.R, b.Z);
                Vec3 pB1 = new(cx + c1 * b.R, b.Y + s1 * b.R, b.Z);
                double u0 = (double)i / segs;
                double u1 = (double)(i + 1) / segs;
                EmitOutwardQuad(g, mat, L, pA0, pA1, pB1, pB0,
                    new Vec2(u0, a.V), new Vec2(u1, a.V), new Vec2(u1, b.V), new Vec2(u0, b.V), interior);
            }
        }
        var aft = profile[0];
        AddDiscAt(g, segs, new Vec3(cx, aft.Y, aft.Z), aft.R, faceForward: false, "sp_dark_steel", L);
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
        g.Add(new CylElement { Material = mat, Layer = L, Position = (a + b) * 0.5, Radius = radius, Length = len + radius * 0.35, Segments = 10, RotationDeg = rot });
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

    private static void EmitElements(StringBuilder sb, List<GeometryElement> elements)
    {
        foreach (var el in elements)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
    }
}

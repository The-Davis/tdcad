using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerHullTopRigOptions(
    double DorsalDoorOpenDeg = 108.0,
    double LateralDoorOpenDeg = 110.0,
    double PortPdYawDeg = 90.0,
    double StarboardPdYawDeg = -90.0,
    double PdPitchDeg = 0.0,
    double DemoLaunchOffsetMeters = 0.0);

public sealed record AvengerHullTopBuildReport(
    string HullTopSubmodelPath,
    string MissileSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int DorsalVlsBayCount,
    int LateralSalvoBayCount,
    int PointDefenseCasemateCount,
    int LaunchableMissileCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the standalone, high-resolution, monolithic shipyard-forged industrial upper hull module
/// (`Avenger_Hull_Top_Modernized.tdcad`) faithfully replacing `Avenger_Hull_Top.ldr`.
/// Features animation-ready articulated weapon rigs:
///  - 18x 2-axis gimbal Point-Defense turrets (#avenger_pd_base + #avenger_pd_turret_head + #avenger_pd_barrels
///    with PT muzzle_upper/muzzle_lower anchors; ROT pitch yaw 0 aims any turret cleanly with zero roll drift)
///  - 5x Dorsal VLS bays &amp; 2x Lateral Salvo bays with true hinge-axis blast doors (ROT 0 0 0 = flush closed,
///    ROT 0 0 ±108 = swung wide open)
///  - 60x individual launchable missile sub-model instances (REF Avenger_Missile_Modernized.tdcad).
/// </summary>
public static class AvengerHullTopBuilder
{
    public const string HullTopSubmodelFileName = "Avenger_Hull_Top_Modernized.tdcad";

    // Identical mount frame to Avenger_Hull_Bottom_Modernized.tdcad -> 0.000m seam alignment across the full hull!
    public static readonly Vec3 DefaultMountPositionInAvenger = new(0.0, -5.5, 9.1);

    private readonly record struct UpperHullStation(
        double Z,
        double XBase,
        double XMid,
        double YMid,
        double XDeck,
        double YDeck,
        bool LitCasemateBelt = true);

    public static AvengerHullTopBuildReport BuildStandaloneHullTop(string modelDirectory, AvengerHullTopRigOptions? rig = null)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateAvengerHullTopTextures(texDir);
        if (!File.Exists(Path.Combine(texDir, "engine_radiator_vent.png")) ||
            !File.Exists(Path.Combine(texDir, "engine_hazard_trim.png")))
        {
            IndustrialTextureGenerator.GenerateAvengerEngineTextures(texDir);
        }

        // Always build/refresh the standalone launchable missile sub-model referenced by all 60 silos!
        var missileReport = AvengerMissileBuilder.BuildStandaloneMissile(modelDirectory);

        string outPath = Path.Combine(modelDirectory, HullTopSubmodelFileName);
        var (source, count) = GenerateHullTopTdcadSource(rig);
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new AvengerHullTopBuildReport(
            HullTopSubmodelPath: outPath,
            MissileSubmodelPath: missileReport.MissileSubmodelPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            DorsalVlsBayCount: 5,
            LateralSalvoBayCount: 2,
            PointDefenseCasemateCount: 18,
            LaunchableMissileCount: 60,
            TextureFilesGenerated: 4);
    }

    public static List<MaterialDef> BuildHullTopMaterials() =>
    [
        new() { Name = "ht_armor_sage",   Color = new Color4(0.96f, 0.97f, 0.96f, 1f), Roughness = 0.42f, Metallic = 0.60f, TexturePath = "textures/hull_top_armor_sage.png",   Tile = new Vec2(1, 1) },
        new() { Name = "ht_deck_olive",   Color = new Color4(0.95f, 0.96f, 0.94f, 1f), Roughness = 0.46f, Metallic = 0.56f, TexturePath = "textures/hull_top_deck_olive.png",   Tile = new Vec2(1, 1) },
        new() { Name = "ht_casemate_lit", Color = new Color4(0.97f, 0.97f, 0.96f, 1f), Roughness = 0.40f, Metallic = 0.58f, Emissive = 0.14f, TexturePath = "textures/hull_top_casemate_lit.png", Tile = new Vec2(1, 1) },
        new() { Name = "ht_vls_deck",     Color = new Color4(0.95f, 0.95f, 0.95f, 1f), Roughness = 0.44f, Metallic = 0.72f, TexturePath = "textures/hull_vls_silo_deck.png",    Tile = new Vec2(1, 1) },
        new() { Name = "ht_radiator",     Color = new Color4(0.95f, 0.94f, 0.92f, 1f), Roughness = 0.48f, Metallic = 0.72f, Emissive = 0.24f, TexturePath = "textures/engine_radiator_vent.png", Tile = new Vec2(1, 1) },
        new() { Name = "ht_hazard",       Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png",    Tile = new Vec2(2, 1) },
        new() { Name = "ht_gunmetal",     Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.38f, Metallic = 0.84f },
        new() { Name = "ht_dark_steel",   Color = new Color4(0.13f, 0.14f, 0.17f, 1f), Roughness = 0.52f, Metallic = 0.76f },
        new() { Name = "ht_chrome",       Color = new Color4(0.80f, 0.84f, 0.88f, 1f), Roughness = 0.18f, Metallic = 0.94f },
        new() { Name = "ht_copper",       Color = new Color4(0.58f, 0.42f, 0.30f, 1f), Roughness = 0.32f, Metallic = 0.86f },
        new() { Name = "ht_warhead_hot",  Color = new Color4(0.96f, 0.34f, 0.12f, 1f), Roughness = 0.28f, Metallic = 0.25f, Emissive = 1.4f },
        new() { Name = "ht_weapon_glow",  Color = new Color4(0.32f, 0.98f, 0.64f, 1f), Roughness = 0.18f, Metallic = 0.15f, Emissive = 3.2f },
        new() { Name = "ht_lance_cyan",   Color = new Color4(0.24f, 0.92f, 1.00f, 1f), Roughness = 0.15f, Metallic = 0.12f, Emissive = 3.8f },
        new() { Name = "ht_strobe_amber", Color = new Color4(1.00f, 0.74f, 0.22f, 1f), Roughness = 0.20f, Metallic = 0.15f, Emissive = 2.8f }
    ];

    public static (string Source, int ElementCount) GenerateHullTopTdcadSource(AvengerHullTopRigOptions? rig = null)
    {
        rig ??= new AvengerHullTopRigOptions();
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER: INDUSTRIAL UPPER HULL MODULE");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Avenger_Hull_Top.ldr");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & ARTICULATION GUIDE:");
        sb.AppendLine("#   1. Point-Defense Turrets (18x 2-axis gimbal):");
        sb.AppendLine("#      - Yaw (azimuth):   edit Ry on both #avenger_pd_turret_head & #avenger_pd_barrels");
        sb.AppendLine("#                         (Port broadside = 90 deg [30..150]; Starboard = -90 deg [-150..-30])");
        sb.AppendLine("#      - Pitch (elev.):   edit Rx on #avenger_pd_barrels (negative = aim UP, e.g. -35; positive = DOWN)");
        sb.AppendLine("#      - Laser VFX tips:  PT pd_muzzle_upper & PT pd_muzzle_lower inside #avenger_pd_barrels");
        sb.AppendLine("#   2. Dorsal VLS Bay Doors (5x hinged pairs):");
        sb.AppendLine("#      - Edit Rz on #avenger_vls_door_port (0 = CLOSED, -108 = OPEN)");
        sb.AppendLine("#        and #avenger_vls_door_starboard   (0 = CLOSED, +108 = OPEN)");
        sb.AppendLine("#   3. Lateral Broadside Salvo Doors (2x hinged pairs):");
        sb.AppendLine("#      - Port (+X):      upper Rz = 0 (CLOSED) .. +110 (OPEN), lower Rz = 0 .. -110");
        sb.AppendLine("#      - Starboard (-X): upper Rz = 0 (CLOSED) .. -110 (OPEN), lower Rz = 0 .. +110");
        sb.AppendLine("#   4. Individual Launchable Missiles (60x REF Avenger_Missile_Modernized.tdcad):");
        sb.AppendLine("#      - Dorsal silos:   translate POS.Y upward to launch (+Y)");
        sb.AppendLine("#      - Lateral tubes:  translate POS.X outward (+X port / -X starboard) to launch");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildHullTopMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = "avenger_hull_top", Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED DORSAL VLS SUBMODELS (Housing + Hinged Port & Starboard Doors)
        // =========================================================================
        sb.AppendLine("# --- Dorsal VLS Fixed Housing & 8 Open Hollow Launch Silos ---");
        Emit(new SubmodelBegin { Name = "avenger_dorsal_vls_housing" });
        foreach (var el in BuildDorsalVlsHousing()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Dorsal VLS Hinged Port Blast Door (Origin = +X Hinge Pin | Rz 0=Closed, -108=Open) ---");
        Emit(new SubmodelBegin { Name = "avenger_vls_door_port" });
        foreach (var el in BuildDorsalVlsDoor(isPortPositiveX: true)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Dorsal VLS Hinged Starboard Blast Door (Origin = -X Hinge Pin | Rz 0=Closed, +108=Open) ---");
        Emit(new SubmodelBegin { Name = "avenger_vls_door_starboard" });
        foreach (var el in BuildDorsalVlsDoor(isPortPositiveX: false)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED LATERAL SALVO SUBMODELS (Housing + Hinged Upper & Lower Doors)
        // =========================================================================
        sb.AppendLine("# --- Lateral Broadside Salvo Fixed Sponson & 10 Open Horizontal Launch Tubes ---");
        Emit(new SubmodelBegin { Name = "avenger_lateral_salvo_housing" });
        foreach (var el in BuildLateralSalvoHousing()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Lateral Salvo Hinged Upper Door (Origin = Upper Hinge Pin | Rz 0=Closed, ±110=Open) ---");
        Emit(new SubmodelBegin { Name = "avenger_salvo_door_upper" });
        foreach (var el in BuildLateralSalvoDoor(isUpper: true)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Lateral Salvo Hinged Lower Door (Origin = Lower Hinge Pin | Rz 0=Closed, ∓110=Open) ---");
        Emit(new SubmodelBegin { Name = "avenger_salvo_door_lower" });
        foreach (var el in BuildLateralSalvoDoor(isUpper: false)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED 2-AXIS POINT-DEFENSE TURRET SUBMODELS (Base + Yaw Head + Pitch Barrels)
        // =========================================================================
        sb.AppendLine("# --- Point-Defense Fixed Casemate Blister (Mounted Flush to Hull Flank) ---");
        Emit(new SubmodelBegin { Name = "avenger_pd_base" });
        foreach (var el in BuildPointDefenseBase()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Point-Defense Rotating Turret Head (Origin = Vertical Yaw Axle | Aim via ROT 0 yaw 0) ---");
        Emit(new SubmodelBegin { Name = "avenger_pd_turret_head" });
        foreach (var el in BuildPointDefenseTurretHead()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Point-Defense Elevating Twin Barrels (Origin = Horizontal Trunnion | Aim via ROT pitch yaw 0) ---");
        Emit(new SubmodelBegin { Name = "avenger_pd_barrels" });
        foreach (var el in BuildPointDefenseBarrels()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN UPPER HULL ASSEMBLY (Mount at POS 0 -5.5 9.1 in Avenger_Modernized)
        // =========================================================================
        sb.AppendLine("# --- Monolithic Lofted Capital-Ship Upper Hull Shell (Stern -54m -> Bow +54m) ---");
        foreach (var el in BuildMonolithicUpperHullShell())
            Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Bow Plasma Lance, Forecastle Targeting Booms, Armor Ribs & Dorsal Greebles ---");
        foreach (var el in BuildIndustrialHullDetailsAndFoundations())
            Emit(el);
        sb.AppendLine();

        // =========================================================================
        // 5x ARTICULATED DORSAL VLS MISSILE BATTERIES (Hinged Doors + 40x Launchable Missiles)
        // =========================================================================
        sb.AppendLine("# --- 5x Articulated Dorsal VLS Missile Batteries (Hinged Doors + 40x Launchable Missiles) ---");
        (string Label, Vec3 Pos)[] dorsalVlsBays =
        [
            ("Forecastle VLS",      new(0.0, 14.32,  24.0)), // world Z = +33.1
            ("Midship Forward VLS", new(0.0, 12.62,   0.0)), // world Z = +9.1
            ("Midship Aft VLS",     new(0.0, 12.62,  -8.0)), // world Z = +1.1
            ("Aft Forward VLS",     new(0.0, 14.22, -28.0)), // world Z = -18.9
            ("Aft Stern VLS",       new(0.0, 14.22, -50.2))  // world Z = -41.1
        ];
        for (int bIdx = 0; bIdx < dorsalVlsBays.Length; bIdx++)
        {
            var (label, p) = dorsalVlsBays[bIdx];
            sb.AppendLine($"# Dorsal VLS Bay #{bIdx + 1}: {label}");
            Emit(new RefElement { Target = "#avenger_dorsal_vls_housing", Layer = "avenger_hull_top", Position = p, RotationDeg = Vec3.Zero });
            // Hinged blast doors (Rz: 0 = closed flush, -108 / +108 = open!)
            Emit(new RefElement { Target = "#avenger_vls_door_port",      Layer = "avenger_hull_top", Position = p + new Vec3( 2.20, 0.78, 0.0), RotationDeg = new Vec3(0, 0, -rig.DorsalDoorOpenDeg) });
            Emit(new RefElement { Target = "#avenger_vls_door_starboard", Layer = "avenger_hull_top", Position = p + new Vec3(-2.20, 0.78, 0.0), RotationDeg = new Vec3(0, 0,  rig.DorsalDoorOpenDeg) });

            // 8 individual launchable missiles staged cleanly inside the 8 vertical silo tubes!
            int mIdx = 0;
            for (int row = -1; row <= 1; row += 2)
            {
                double mx = row * 1.12;
                for (int c = 0; c < 4; c++)
                {
                    double mz = -1.95 + c * 1.30;
                    // Optional staggered launch lift for animation verification poses
                    double lift = (rig.DemoLaunchOffsetMeters > 0.0 && bIdx == 1 && mIdx is 1 or 5)
                        ? rig.DemoLaunchOffsetMeters * (mIdx == 1 ? 1.0 : 0.55)
                        : 0.0;
                    // Stowed at p.Y - 1.13 -> nose tip sits at p.Y + 0.75 (clears closed doors at p.Y + 0.78 while showing glowing warheads when open!)
                    Emit(new RefElement
                    {
                        Target = AvengerMissileBuilder.MissileSubmodelFileName,
                        Layer = "avenger_hull_top",
                        Position = p + new Vec3(mx, -1.13 + lift, mz),
                        RotationDeg = Vec3.Zero
                    });
                    mIdx++;
                }
            }
        }
        sb.AppendLine();

        // =========================================================================
        // 2x ARTICULATED LATERAL BROADSIDE SALVO BAYS (Hinged Doors + 20x Launchable Missiles)
        // =========================================================================
        sb.AppendLine("# --- 2x Articulated Lateral Broadside Salvo Bays (Hinged Doors + 20x Launchable Missiles) ---");
        foreach (double side in new[] { 1.0, -1.0 })
        {
            string sideName = side > 0 ? "Port (+X)" : "Starboard (-X)";
            Vec3 bayPos = new(side * 6.02, 4.2, -6.0);
            double bayYaw = side > 0 ? 0.0 : 180.0;
            sb.AppendLine($"# Lateral Salvo Bay: {sideName}");
            Emit(new RefElement { Target = "#avenger_lateral_salvo_housing", Layer = "avenger_hull_top", Position = bayPos, RotationDeg = new Vec3(0, bayYaw, 0) });
            // Hinged upper & lower salvo blast doors (Rz: 0 = flush closed, ±110 = open!)
            Emit(new RefElement
            {
                Target = "#avenger_salvo_door_upper",
                Layer = "avenger_hull_top",
                Position = bayPos + new Vec3(side * 1.16, 1.48, 0.0),
                RotationDeg = new Vec3(0, bayYaw, side * rig.LateralDoorOpenDeg)
            });
            Emit(new RefElement
            {
                Target = "#avenger_salvo_door_lower",
                Layer = "avenger_hull_top",
                Position = bayPos + new Vec3(side * 1.16, -1.48, 0.0),
                RotationDeg = new Vec3(0, bayYaw, -side * rig.LateralDoorOpenDeg)
            });

            // 10 individual launchable missiles staged horizontally inside the 10 launch tubes!
            int smIdx = 0;
            for (int r = -1; r <= 1; r += 2)
            {
                double my = r * 0.72;
                for (int c = 0; c < 5; c++)
                {
                    double mz = -2.9 + c * 1.45;
                    double launchOut = (rig.DemoLaunchOffsetMeters > 0.0 && side > 0 && smIdx is 2 or 7)
                        ? rig.DemoLaunchOffsetMeters * (smIdx == 2 ? 0.95 : 0.48)
                        : 0.0;
                    // Stowed at bayPos.X - side*0.77 -> nose tip sits at bayPos.X + side*1.11 (clears closed doors while showing warheads brightly when open!)
                    Emit(new RefElement
                    {
                        Target = AvengerMissileBuilder.MissileSubmodelFileName,
                        Layer = "avenger_hull_top",
                        Position = bayPos + new Vec3(side * (-0.77 + launchOut), my, mz),
                        RotationDeg = new Vec3(0, 0, side > 0 ? -90.0 : 90.0)
                    });
                    smIdx++;
                }
            }
        }
        sb.AppendLine();

        // =========================================================================
        // 18x ARTICULATED 2-AXIS POINT-DEFENSE CASEMATE TURRETS (9 Port + 9 Starboard)
        // =========================================================================
        sb.AppendLine("# --- 18x Articulated 2-Axis Point-Defense Casemate Turrets (Yaw + Pitch + Muzzle PTs) ---");
        (string Name, double X, double Y, double Z)[] pdPairs =
        [
            ("Aft 1",         10.0, 5.2, -43.0),
            ("Aft 2",         10.0, 5.2, -33.0),
            ("Aft 3",         10.0, 5.2, -23.0),
            ("Fwd Lower 1",    6.0, 4.0,   7.0),
            ("Fwd Lower 2",    6.0, 4.0,  17.0),
            ("Fwd Lower 3",    6.0, 4.0,  27.0),
            ("Fwd Lower 4",    6.0, 4.0,  37.0),
            ("Forecastle 1",   6.0, 8.8,  19.0),
            ("Forecastle 2",   6.0, 8.8,  29.0)
        ];
        foreach (var (name, px, py, pz) in pdPairs)
        {
            // Port (+X) articulated 2-axis turret
            sb.AppendLine($"# PD Turret Port {name} (Yaw Ry={rig.PortPdYawDeg:0.#}, Pitch Rx={rig.PdPitchDeg:0.#})");
            Emit(new RefElement { Target = "#avenger_pd_base",        Layer = "avenger_hull_top", Position = new Vec3(px,        py, pz), RotationDeg = Vec3.Zero });
            Emit(new RefElement { Target = "#avenger_pd_turret_head", Layer = "avenger_hull_top", Position = new Vec3(px + 1.12, py, pz), RotationDeg = new Vec3(0, rig.PortPdYawDeg, 0) });
            Emit(new RefElement { Target = "#avenger_pd_barrels",     Layer = "avenger_hull_top", Position = new Vec3(px + 1.12, py, pz), RotationDeg = new Vec3(rig.PdPitchDeg, rig.PortPdYawDeg, 0) });

            // Starboard (-X) articulated 2-axis turret
            sb.AppendLine($"# PD Turret Starboard {name} (Yaw Ry={rig.StarboardPdYawDeg:0.#}, Pitch Rx={rig.PdPitchDeg:0.#})");
            Emit(new RefElement { Target = "#avenger_pd_base",        Layer = "avenger_hull_top", Position = new Vec3(-px,        py, pz), RotationDeg = new Vec3(0, 180, 0) });
            Emit(new RefElement { Target = "#avenger_pd_turret_head", Layer = "avenger_hull_top", Position = new Vec3(-px - 1.12, py, pz), RotationDeg = new Vec3(0, rig.StarboardPdYawDeg, 0) });
            Emit(new RefElement { Target = "#avenger_pd_barrels",     Layer = "avenger_hull_top", Position = new Vec3(-px - 1.12, py, pz), RotationDeg = new Vec3(rig.PdPitchDeg, rig.StarboardPdYawDeg, 0) });
        }

        return (sb.ToString(), totalCount);
    }

    private static UpperHullStation[] GetUpperHullStations() =>
    [
        // Wide Aft Superstructure Hull (exact 10m match to lower hull & Engine bulkhead!)
        new(-54.0, XBase: 10.0, XMid: 10.0, YMid: 7.2, XDeck: 5.6, YDeck: 14.2, LitCasemateBelt: true),
        new(-21.0, XBase: 10.0, XMid: 10.0, YMid: 7.2, XDeck: 5.6, YDeck: 14.2, LitCasemateBelt: true),
        // Smooth monolithic diagonal flare & deck step into midship spine
        new(-14.5, XBase:  6.0, XMid:  6.0, YMid: 7.4, XDeck: 4.3, YDeck: 12.6, LitCasemateBelt: true),
        new( 14.2, XBase:  6.0, XMid:  6.0, YMid: 7.4, XDeck: 4.3, YDeck: 12.6, LitCasemateBelt: true),
        // Sloped armored forecastle step-up glacis
        new( 17.5, XBase:  6.0, XMid:  6.0, YMid: 9.8, XDeck: 4.5, YDeck: 14.3, LitCasemateBelt: true),
        new( 34.5, XBase:  6.0, XMid:  6.0, YMid: 9.8, XDeck: 4.5, YDeck: 14.3, LitCasemateBelt: true),
        // Sweeping monolithic armored battlecruiser bow prow ramp (ZERO LEGO steps!)
        new( 43.5, XBase:  6.0, XMid:  5.8, YMid: 6.2, XDeck: 4.0, YDeck:  9.8, LitCasemateBelt: false),
        new( 49.8, XBase:  5.3, XMid:  4.9, YMid: 3.8, XDeck: 3.3, YDeck:  6.0, LitCasemateBelt: false),
        new( 54.0, XBase:  3.0, XMid:  2.8, YMid: 1.8, XDeck: 1.9, YDeck:  2.8, LitCasemateBelt: false)
    ];

    private static List<GeometryElement> BuildMonolithicUpperHullShell()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";
        var st = GetUpperHullStations();
        const double uvScale = 1.0 / 16.0;

        for (int i = 0; i < st.Length - 1; i++)
        {
            var a = st[i];
            var b = st[i + 1];
            double zLen = b.Z - a.Z;
            int zSteps = System.Math.Max(1, (int)System.Math.Round(zLen / 11.0));
            bool useLitBelt = a.LitCasemateBelt && b.LitCasemateBelt && zLen > 4.0;
            bool isBowRamp = a.Z >= 34.0;

            for (int k = 0; k < zSteps; k++)
            {
                double t0 = k / (double)zSteps;
                double t1 = (k + 1) / (double)zSteps;
                var s0 = LerpStation(a, b, t0);
                var s1 = LerpStation(a, b, t1);

                double u0 = (s0.Z + 54.0) * uvScale;
                double u1 = (s1.Z + 54.0) * uvScale;

                string beltMat = useLitBelt ? "ht_casemate_lit" : "ht_armor_sage";
                double vMid0 = s0.YMid * uvScale;
                double vMid1 = s1.YMid * uvScale;

                // 1. LOWER VERTICAL ARMORED CASEMATE WALLS (y = 0 -> YMid)
                // Right (+X): (p00, p01, p11, p10) where p00=(+xB,0,z0), p01=(+xM,yM,z0) -> Cross(+Y, +Z) = +X (OUTWARD!)
                AddUvQuad(g, beltMat, L,
                    new Vec3(s0.XBase, 0.0, s0.Z),
                    new Vec3(s0.XMid, s0.YMid, s0.Z),
                    new Vec3(s1.XMid, s1.YMid, s1.Z),
                    new Vec3(s1.XBase, 0.0, s1.Z),
                    new Vec2(u0, 0.0), new Vec2(u0, vMid0), new Vec2(u1, vMid1), new Vec2(u1, 0.0));

                // Left (-X): reverse order -> Cross(+Z, +Y) = -X (OUTWARD!)
                AddUvQuad(g, beltMat, L,
                    new Vec3(-s0.XBase, 0.0, s0.Z),
                    new Vec3(-s1.XBase, 0.0, s1.Z),
                    new Vec3(-s1.XMid, s1.YMid, s1.Z),
                    new Vec3(-s0.XMid, s0.YMid, s0.Z),
                    new Vec2(u0, 0.0), new Vec2(u1, 0.0), new Vec2(u1, vMid1), new Vec2(u0, vMid0));

                // 2. MONOLITHIC SLOPED TUMBLEHOME ARMOR GLACIS (YMid -> YDeck)
                double vSlope = 0.65;
                // Right (+X, +Y outward)
                AddUvQuad(g, "ht_armor_sage", L,
                    new Vec3(s0.XMid, s0.YMid, s0.Z),
                    new Vec3(s0.XDeck, s0.YDeck, s0.Z),
                    new Vec3(s1.XDeck, s1.YDeck, s1.Z),
                    new Vec3(s1.XMid, s1.YMid, s1.Z),
                    new Vec2(u0, 0.0), new Vec2(u0, vSlope), new Vec2(u1, vSlope), new Vec2(u1, 0.0));

                // Left (-X, +Y outward)
                AddUvQuad(g, "ht_armor_sage", L,
                    new Vec3(-s0.XMid, s0.YMid, s0.Z),
                    new Vec3(-s1.XMid, s1.YMid, s1.Z),
                    new Vec3(-s1.XDeck, s1.YDeck, s1.Z),
                    new Vec3(-s0.XDeck, s0.YDeck, s0.Z),
                    new Vec2(u0, 0.0), new Vec2(u1, 0.0), new Vec2(u1, vSlope), new Vec2(u0, vSlope));

                // 3. DORSAL WEATHER DECK / SWEPT BOW PROW GLACIS (-XDeck..+XDeck, normal +Y / +Y+Z!)
                string topMat = isBowRamp ? "ht_armor_sage" : "ht_deck_olive";
                double vDeck = (s0.XDeck + s1.XDeck) * uvScale * 0.9;
                AddUvQuad(g, topMat, L,
                    new Vec3(-s0.XDeck, s0.YDeck, s0.Z),
                    new Vec3(-s1.XDeck, s1.YDeck, s1.Z),
                    new Vec3( s1.XDeck, s1.YDeck, s1.Z),
                    new Vec3( s0.XDeck, s0.YDeck, s0.Z),
                    new Vec2(u0, 0.0), new Vec2(u1, 0.0), new Vec2(u1, vDeck), new Vec2(u0, vDeck));

                // 4. BOTTOM MATING FLOOR PLATE (y = 0, normal -Y -> seals cleanly onto lower hull!)
                AddUvQuad(g, "ht_dark_steel", L,
                    new Vec3(-s0.XBase, 0.0, s0.Z),
                    new Vec3( s0.XBase, 0.0, s0.Z),
                    new Vec3( s1.XBase, 0.0, s1.Z),
                    new Vec3(-s1.XBase, 0.0, s1.Z),
                    new Vec2(u0, 0), new Vec2(u0, 1), new Vec2(u1, 1), new Vec2(u1, 0));
            }
        }

        // 5. SOLID ARMORED STERN BULKHEAD TRANSOM (z = -54.0, normal -Z -> mates flush into Engine bulkhead!)
        var stern = st[0];
        // Cross(+X, -Y) = -Z (AFT!)
        AddUvQuad(g, "ht_armor_sage", L,
            new Vec3(-stern.XMid, stern.YMid, stern.Z),
            new Vec3( stern.XMid, stern.YMid, stern.Z),
            new Vec3( stern.XBase, 0.0, stern.Z),
            new Vec3(-stern.XBase, 0.0, stern.Z),
            new Vec2(0, 0), new Vec2(1.2, 0), new Vec2(1.2, 0.5), new Vec2(0, 0.5));
        AddUvQuad(g, "ht_armor_sage", L,
            new Vec3(-stern.XDeck, stern.YDeck, stern.Z),
            new Vec3( stern.XDeck, stern.YDeck, stern.Z),
            new Vec3( stern.XMid, stern.YMid, stern.Z),
            new Vec3(-stern.XMid, stern.YMid, stern.Z),
            new Vec2(0.2, 0), new Vec2(1.0, 0), new Vec2(1.2, 0.5), new Vec2(0, 0.5));

        // 6. SOLID BEVELED BOW PROW NOSE FACE (z = +54.0, normal +Z -> frames Axial Bow Lance!)
        var bow = st[^1];
        // Cross(+Y, +X) = -Z, so for +Z: (-x, 0) -> (+x, 0) -> (+x, y) -> (-x, y)! Cross(+X, +Y) = +Z!
        AddUvQuad(g, "ht_gunmetal", L,
            new Vec3(-bow.XBase, 0.0, bow.Z),
            new Vec3( bow.XBase, 0.0, bow.Z),
            new Vec3( bow.XMid, bow.YMid, bow.Z),
            new Vec3(-bow.XMid, bow.YMid, bow.Z),
            new Vec2(0, 0), new Vec2(0.8, 0), new Vec2(0.8, 0.3), new Vec2(0, 0.3));
        AddUvQuad(g, "ht_armor_sage", L,
            new Vec3(-bow.XMid, bow.YMid, bow.Z),
            new Vec3( bow.XMid, bow.YMid, bow.Z),
            new Vec3( bow.XDeck, bow.YDeck, bow.Z),
            new Vec3(-bow.XDeck, bow.YDeck, bow.Z),
            new Vec2(0, 0), new Vec2(0.8, 0), new Vec2(0.6, 0.3), new Vec2(0.2, 0.3));

        return g;
    }

    private static List<GeometryElement> BuildIndustrialHullDetailsAndFoundations()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";

        // 1. HEAVY AXIAL SPINAL BOW PLASMA LANCE / SIEGE CANNON (z = +54.0 -> +59.8, y = +1.45)
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 1.45, 54.6), Size = new Vec3(3.4, 2.35, 2.2) });
        g.Add(new CylElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 1.45, 56.6), Radius = 1.02, Length = 3.8, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0, 1.45, 56.2), Radius = 1.18, Length = 1.4, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "ht_chrome", Layer = L, Position = new Vec3(0, 1.45, 58.6), Radius = 0.72, Length = 1.6, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "ht_lance_cyan", Layer = L, Position = new Vec3(0, 1.45, 59.45), Radius = 0.56, Length = 0.35, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        // 4 radial recoil damper rods around bow lance barrel
        foreach (double angDeg in new[] { 45.0, 135.0, 225.0, 315.0 })
        {
            double rad = angDeg * System.Math.PI / 180.0;
            AddPipeSegment(g,
                new Vec3(System.Math.Cos(rad) * 1.15, 1.45 + System.Math.Sin(rad) * 1.15, 54.8),
                new Vec3(System.Math.Cos(rad) * 0.92, 1.45 + System.Math.Sin(rad) * 0.92, 58.2),
                radius: 0.12, mat: "ht_chrome", layer: L);
        }

        // 2. MONOLITHIC SWEPT BOW GLACIS STRUCTURAL ARMOR RIBS & RECESSED SENSOR VENTS (z = +34.5 -> +53.5)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Bold raised armored bow prow chine rails framing the iconic swept prow ramp!
            AddAlignedBeam(g, new Vec3(side * 4.25, 14.35, 34.6), new Vec3(side * 3.15, 6.08, 49.8), width: 0.58, height: 0.42, mat: "ht_deck_olive", layer: L);
            AddAlignedBeam(g, new Vec3(side * 3.15, 6.08, 49.8), new Vec3(side * 1.85, 2.88, 53.9), width: 0.50, height: 0.36, mat: "ht_gunmetal", layer: L);
            // Center-flanking structural glacis ribs running straight down the prow slope
            AddAlignedBeam(g, new Vec3(side * 1.45, 14.32, 34.8), new Vec3(side * 0.95, 6.05, 49.8), width: 0.34, height: 0.24, mat: "ht_gunmetal", layer: L);

            // TWIN ICONIC FORECASTLE AEROSPACE TARGETING / SENSOR BOOMS (upgrades the 2 long spears in Avenger_Hull_Top.ldr!)
            g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(side * 5.05, 11.8, 31.8), Size = new Vec3(1.15, 1.35, 4.4) });
            g.Add(new CylElement { Material = "ht_gunmetal",   Layer = L, Position = new Vec3(side * 5.35, 11.9, 34.4), Radius = 0.42, Length = 2.6, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddPipeSegment(g, new Vec3(side * 5.35, 11.9, 35.4), new Vec3(side * 5.35, 11.9, 46.8), radius: 0.14, mat: "ht_chrome", layer: L);
            // Sensor boom dipole rings & cyan targeting tip
            foreach (double bz in new[] { 38.5, 42.5, 45.8 })
                g.Add(new CylElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(side * 5.35, 11.9, bz), Radius = 0.24, Length = 0.35, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "ht_lance_cyan", Layer = L, Position = new Vec3(side * 5.35, 11.9, 47.05), Radius = 0.18, Length = 0.42, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Recessed thermal exhaust vent louver strip across the upper bow prow shoulder
        AddAlignedBeam(g, new Vec3(0, 12.6, 37.8), new Vec3(0, 10.6, 41.4), width: 2.35, height: 0.26, mat: "ht_radiator", layer: L);

        // 3. REINFORCED DORSAL HELLGUN ARMORED BARBETTE FOUNDATION (world Z = +19.0 -> local Z = +9.9, Y = +12.6!)
        const double hgZ = 9.9;
        AddVerticalRingWall(g, 24, y0: 12.55, r0: 3.72, y1: 13.35, r1: 3.28, mat: "ht_gunmetal", layer: L, inwardNormals: false, cz: hgZ);
        AddHorizontalAnnularRing(g, 24, y: 13.35, rInner: 2.65, rOuter: 3.30, faceUp: true, mat: "ht_deck_olive", layer: L, cz: hgZ);
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "ht_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 3.48, 12.92, hgZ + System.Math.Sin(rad) * 3.48),
                Size = new Vec3(0.55, 0.72, 0.36),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
        }

        // 4. REINFORCED BRIDGE CITADEL FOUNDATION DECK PLINTH (world Z = -32.9 -> local Z = -42.0, Y = +14.2!)
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 14.32, -42.0), Size = new Vec3(9.4, 0.42, 16.4) });

        // 5. INDUSTRIAL DORSAL CATWALK RAILS, COOLANT CONDUITS, FLANK ARMOR RIBS & RADIATOR LOUVERS!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Forecastle raised armored brow coaming rails (z = +17.5 -> +34.5)
            g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(side * 4.25, 14.52, 26.0), Size = new Vec3(0.75, 0.48, 16.6) });
            g.Add(new BoxElement { Material = "ht_radiator",   Layer = L, Position = new Vec3(side * 3.35, 14.42, 31.4), Size = new Vec3(1.25, 0.22, 4.4) });

            // Midship dorsal armored gunwale rails + twin copper/chrome power & cryo conduits (z = -14.2 -> +14.2)
            g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(side * 3.85, 12.95, 0.0), Size = new Vec3(0.72, 0.75, 28.0) });
            AddPipeSegment(g, new Vec3(side * 3.10, 12.78, -14.0), new Vec3(side * 3.10, 12.78, 14.0), radius: 0.16, mat: "ht_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 2.75, 12.76, -14.0), new Vec3(side * 2.75, 12.76, 14.0), radius: 0.10, mat: "ht_chrome", layer: L);

            // Aft dorsal armored coaming rails flanking the aft VLS bays & bridge citadel (z = -53.6 -> -21.2)
            g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(side * 5.25, 14.55, -37.4), Size = new Vec3(0.85, 0.65, 32.0) });
            AddPipeSegment(g, new Vec3(side * 4.55, 14.42, -53.2), new Vec3(side * 4.55, 14.42, -21.6), radius: 0.18, mat: "ht_copper", layer: L);

            // Heavy longitudinal lower casemate armor belt trim along hull mating seam (y = +0.42)
            g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(side * 6.05, 0.42, 14.5), Size = new Vec3(0.24, 0.42, 57.5) });
            g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(side * 10.05, 0.42, -37.5), Size = new Vec3(0.28, 0.46, 32.5) });

            // Heavy sloped transverse structural armor ribs hugging the monolithic tumblehome slopes!
            // Midship ribs (z = -12 -> +12, every 6m)
            for (double rz = -12.0; rz <= 12.0; rz += 6.0)
                AddUpperCheekRib(g, new Vec3(side * 6.02, 7.4, rz), new Vec3(side * 4.32, 12.6, rz), thicknessZ: 0.42, outHeight: 0.28, mat: "ht_gunmetal", layer: L);
            // Forecastle ribs (z = +20 -> +32, every 6m)
            for (double rz = 20.0; rz <= 32.0; rz += 6.0)
                AddUpperCheekRib(g, new Vec3(side * 6.02, 9.8, rz), new Vec3(side * 4.52, 14.3, rz), thicknessZ: 0.42, outHeight: 0.28, mat: "ht_gunmetal", layer: L);
            // Wide aft superstructure ribs (z = -24 -> -48, every 6m)
            for (double rz = -24.0; rz >= -48.0; rz -= 6.0)
                AddUpperCheekRib(g, new Vec3(side * 10.02, 7.2, rz), new Vec3(side * 5.62, 14.2, rz), thicknessZ: 0.50, outHeight: 0.34, mat: "ht_gunmetal", layer: L);

            // Recessed armored thermal radiator louver vents on the wide aft tumblehome slope!
            foreach (double vz in new[] { -27.0, -39.0, -49.0 })
            {
                Vec3 a = new(side * 8.95, 8.9, vz);
                Vec3 b = new(side * 6.75, 12.4, vz);
                AddUpperCheekRib(g, a, b, thicknessZ: 3.6, outHeight: 0.22, mat: "ht_radiator", layer: L);
            }

            // Heavy diagonal armored shoulder flare gusset beams (-21 -> -14.5)
            AddPipeSegment(g, new Vec3(side * 10.0, 7.2, -21.0), new Vec3(side * 6.0, 7.4, -14.5), radius: 0.26, mat: "ht_gunmetal", layer: L);
            AddPipeSegment(g, new Vec3(side * 5.6, 14.2, -21.0), new Vec3(side * 4.3, 12.6, -14.5), radius: 0.24, mat: "ht_gunmetal", layer: L);

            // Procedural industrial GREEBLE machinery recesses tucked neatly inside the aft dorsal deck gutters!
            g.Add(new GreebleElement
            {
                Material = "ht_gunmetal",
                AccentMaterial = "ht_copper",
                Layer = L,
                Position = new Vec3(side * 3.85, 14.38, -28.0),
                Size = new Vec3(1.55, 0.36, 9.2),
                Style = GreebleStyle.Ribs,
                Density = 4,
                Height = 0.36,
                Seed = side > 0 ? 8401 : 8402
            });
            g.Add(new GreebleElement
            {
                Material = "ht_gunmetal",
                AccentMaterial = "ht_deck_olive",
                Layer = L,
                Position = new Vec3(side * 2.95, 12.78, -4.0),
                Size = new Vec3(1.15, 0.34, 11.5),
                Style = GreebleStyle.Panels,
                Density = 4,
                Height = 0.34,
                Seed = side > 0 ? 8501 : 8502
            });
        }

        // Dorsal forecastle-to-midship sloped armored companionway ramp + glowing deck guidance strips
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 12.74, -15.6), Size = new Vec3(5.2, 0.35, 3.8) });
        g.Add(new BoxElement { Material = "ht_radiator", Layer = L, Position = new Vec3(0, 14.32, -22.2), Size = new Vec3(4.2, 0.22, 3.2) });

        return g;
    }

    /// <summary>
    /// Fixed Dorsal VLS armored coaming housing with blast-scorched deck, 8 hollow open launch collars,
    /// central exhaust plenum louver, amber strobes, and 6 physical door-hinge pin knuckles.
    /// </summary>
    private static List<GeometryElement> BuildDorsalVlsHousing()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";

        // Heavy beveled armored silo coaming housing (top deck at Y = +0.52; perimeter rim up to +0.76)
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 0.25, 0), Size = new Vec3(4.50, 0.50, 6.45) });
        // UV-mapped blast-scorched VLS silo deck (`hull_vls_silo_deck.png`)
        AddUvQuad(g, "ht_vls_deck", L,
            new Vec3(-2.20, 0.51, -3.18), new Vec3(-2.20, 0.51, 3.18),
            new Vec3( 2.20, 0.51,  3.18), new Vec3( 2.20, 0.51, -3.18),
            new Vec2(0, 0), new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0));

        // Raised perimeter armored coaming rails (Y = 0.50 -> 0.76) so stowed missiles sit cleanly below closed doors!
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 0.63,  3.06), Size = new Vec3(4.50, 0.26, 0.34) });
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 0.63, -3.06), Size = new Vec3(4.50, 0.26, 0.34) });
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(side * 2.16, 0.63, 0), Size = new Vec3(0.22, 0.26, 5.95) });
            // 3 Physical cast-steel hinge knuckles aligned on the door hinge pin axis (X = ±2.20, Y = 0.78)
            foreach (double hz in new[] { -2.2, 0.0, 2.2 })
                g.Add(new CylElement { Material = "ht_chrome", Layer = L, Position = new Vec3(side * 2.20, 0.78, hz), Radius = 0.11, Length = 0.46, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }

        // Fore & aft beveled armored blast-deflector glacis ramps + amber armed-bay status strobes
        g.Add(new WedgeElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0, 0.36,  3.65), Size = new Vec3(4.40, 0.70, 0.90) });
        g.Add(new WedgeElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0, 0.36, -3.65), Size = new Vec3(4.40, 0.70, 0.90), RotationDeg = new Vec3(0, 180, 0) });
        foreach (double sz in new[] { -3.12, 3.12 })
            foreach (double sx in new[] { -1.85, 1.85 })
                g.Add(new BoxElement { Material = "ht_strobe_amber", Layer = L, Position = new Vec3(sx, 0.79, sz), Size = new Vec3(0.28, 0.10, 0.20) });

        // Central longitudinal exhaust gas-management plenum vent grate between missile rows
        g.Add(new BoxElement { Material = "ht_radiator", Layer = L, Position = new Vec3(0, 0.56, 0), Size = new Vec3(0.58, 0.12, 5.1) });

        // 8 Open Hollow Machined Launch Silo Collars (missiles are referenced externally via Avenger_Missile_Modernized.tdcad!)
        for (int row = -1; row <= 1; row += 2)
        {
            double mx = row * 1.12;
            for (int c = 0; c < 4; c++)
            {
                double mz = -1.95 + c * 1.30;
                // Hollow circular machined launch tube collar (low profile so crimson warheads pop when doors open!)
                AddVerticalRingWallAt(g, 14, mx, mz, y0: 0.50, r0: 0.46, y1: 0.59, r1: 0.44, mat: "ht_gunmetal", layer: L, inwardNormals: false);
                AddVerticalRingWallAt(g, 14, mx, mz, y0: 0.50, r0: 0.36, y1: 0.59, r1: 0.36, mat: "ht_dark_steel", layer: L, inwardNormals: true);
                AddHorizontalAnnularRingAt(g, 14, mx, mz, y: 0.59, rInner: 0.36, rOuter: 0.45, faceUp: true, mat: "ht_gunmetal", layer: L);
            }
        }

        return g;
    }

    /// <summary>
    /// Hinged Dorsal VLS armored blast door leaf. Origin (0,0,0) lies directly on the hinge pin axis!
    /// Rz = 0 lies flat &amp; flush closed; Rz = -108 (port) / +108 (starboard) swings wide open.
    /// </summary>
    private static List<GeometryElement> BuildDorsalVlsDoor(bool isPortPositiveX)
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";
        double dir = isPortPositiveX ? -1.0 : 1.0; // leaf extends inward toward X = 0 when closed!

        // Main outer olive armored blast door leaf (extends from 0 to dir*2.18)
        g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(dir * 1.09, 0.10, 0), Size = new Vec3(2.16, 0.16, 5.76) });
        // Inner dark gunmetal blast-deflector ribbing plate
        g.Add(new BoxElement { Material = "ht_gunmetal",   Layer = L, Position = new Vec3(dir * 1.09, 0.00, 0), Size = new Vec3(1.96, 0.08, 5.36) });
        // Heavy outer reinforcing ribs + hazard leading-edge seal trim
        foreach (double rz in new[] { -2.2, 0.0, 2.2 })
            g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(dir * 1.05, 0.19, rz), Size = new Vec3(1.95, 0.08, 0.24) });
        g.Add(new BoxElement { Material = "ht_hazard", Layer = L, Position = new Vec3(dir * 2.11, 0.10, 0), Size = new Vec3(0.14, 0.17, 5.65) });
        // Twin chrome hydraulic actuator clevis knuckles mounted on inner face
        foreach (double pz in new[] { -1.45, 1.45 })
            g.Add(new BoxElement { Material = "ht_chrome", Layer = L, Position = new Vec3(dir * 0.48, -0.06, pz), Size = new Vec3(0.28, 0.12, 0.22) });

        return g;
    }

    /// <summary>
    /// Fixed Lateral Broadside Salvo armored sponson housing with 10 hollow open horizontal launch tubes,
    /// hazard border trim, amber strobes, and upper/lower door hinge pins.
    /// </summary>
    private static List<GeometryElement> BuildLateralSalvoHousing()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";

        // Heavy armored sponson housing faired cleanly into hull flank with fore/aft glacis wedges!
        g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0.45, 0, 0), Size = new Vec3(1.15, 3.35, 8.6) });
        g.Add(new WedgeElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0.42, 0,  5.05), Size = new Vec3(3.25, 1.05, 1.55), RotationDeg = new Vec3(0, 0, -90) });
        g.Add(new WedgeElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0.42, 0, -5.05), Size = new Vec3(3.25, 1.05, 1.55), RotationDeg = new Vec3(0, 180, 90) });

        // Recessed dark gunmetal launch matrix backing plate + perimeter coaming frame + hazard border trim
        g.Add(new BoxElement { Material = "ht_dark_steel", Layer = L, Position = new Vec3(0.84, 0, 0), Size = new Vec3(0.22, 2.85, 7.8) });
        g.Add(new BoxElement { Material = "ht_hazard",     Layer = L, Position = new Vec3(1.02, 0,  4.12), Size = new Vec3(0.32, 3.05, 0.34) });
        g.Add(new BoxElement { Material = "ht_hazard",     Layer = L, Position = new Vec3(1.02, 0, -4.12), Size = new Vec3(0.32, 3.05, 0.34) });

        // Upper & lower hinge pin knuckles (X = +1.16, Y = ±1.48) + amber bay-armed status strobes
        foreach (double vDir in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(1.04, vDir * 1.54, 0), Size = new Vec3(0.30, 0.24, 8.2) });
            foreach (double hz in new[] { -2.8, 0.0, 2.8 })
                g.Add(new CylElement { Material = "ht_chrome", Layer = L, Position = new Vec3(1.16, vDir * 1.48, hz), Radius = 0.09, Length = 0.44, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            foreach (double sz in new[] { -3.75, 3.75 })
                g.Add(new BoxElement { Material = "ht_strobe_amber", Layer = L, Position = new Vec3(1.12, vDir * 1.56, sz), Size = new Vec3(0.18, 0.16, 0.26) });
        }

        // 10 Hollow Horizontal Launch Tube Collars (missiles referenced externally via Avenger_Missile_Modernized.tdcad!)
        for (int r = -1; r <= 1; r += 2)
        {
            double my = r * 0.72;
            for (int c = 0; c < 5; c++)
            {
                double mz = -2.9 + c * 1.45;
                AddHorizontalXRingWallAt(g, 14, my, mz, x0: 0.85, r0: 0.46, x1: 0.96, r1: 0.44, mat: "ht_gunmetal", layer: L, inwardNormals: false);
                AddHorizontalXRingWallAt(g, 14, my, mz, x0: 0.85, r0: 0.36, x1: 0.96, r1: 0.36, mat: "ht_dark_steel", layer: L, inwardNormals: true);
            }
        }

        return g;
    }

    /// <summary>
    /// Hinged Lateral Salvo armored blast door leaf. Origin (0,0,0) lies directly on the horizontal hinge pin!
    /// Rz = 0 lies flush closed; Rz = +110 (upper port) / -110 (lower port) swings wide open.
    /// </summary>
    private static List<GeometryElement> BuildLateralSalvoDoor(bool isUpper)
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";
        double dirY = isUpper ? -1.0 : 1.0; // extends toward Y = 0 centerline when closed!

        g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0.08, dirY * 0.73, 0), Size = new Vec3(0.16, 1.44, 7.95) });
        g.Add(new BoxElement { Material = "ht_gunmetal",   Layer = L, Position = new Vec3(-0.02, dirY * 0.73, 0), Size = new Vec3(0.08, 1.30, 7.55) });
        foreach (double rz in new[] { -2.8, 0.0, 2.8 })
            g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0.17, dirY * 0.72, rz), Size = new Vec3(0.08, 1.28, 0.24) });
        g.Add(new BoxElement { Material = "ht_hazard", Layer = L, Position = new Vec3(0.08, dirY * 1.40, 0), Size = new Vec3(0.17, 0.12, 7.80) });

        return g;
    }

    /// <summary>
    /// Fixed Point-Defense armored casemate blister mounted flush to the hull flank.
    /// Turret azimuth ring axis sits cleanly at local (1.12, 0, 0).
    /// </summary>
    private static List<GeometryElement> BuildPointDefenseBase()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";

        g.Add(new BoxElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0.25, 0, 0), Size = new Vec3(1.15, 2.35, 3.45) });
        g.Add(new BoxElement { Material = "ht_gunmetal",   Layer = L, Position = new Vec3(0.75, 0, 0), Size = new Vec3(0.32, 2.05, 3.05) });
        g.Add(new BoxElement { Material = "ht_hazard",     Layer = L, Position = new Vec3(0.45, -1.20, 0), Size = new Vec3(0.95, 0.10, 3.15) });
        // Fixed upper & lower armored turret ring collars at local X = 1.12
        g.Add(new CylElement { Material = "ht_dark_steel", Layer = L, Position = new Vec3(1.12,  0.88, 0), Radius = 0.92, Length = 0.22, Segments = 16 });
        g.Add(new CylElement { Material = "ht_dark_steel", Layer = L, Position = new Vec3(1.12, -0.88, 0), Radius = 0.92, Length = 0.22, Segments = 16 });

        return g;
    }

    /// <summary>
    /// Rotating Point-Defense turret head (Origin = vertical azimuth yaw axle, facing +Z!).
    /// Aim horizontally by setting ROT 0 &lt;yawDeg&gt; 0 (Port broadside = 90, Starboard = -90).
    /// </summary>
    private static List<GeometryElement> BuildPointDefenseTurretHead()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";

        // 16-segment rotating armored turret drum + olive top hatch
        g.Add(new CylElement { Material = "ht_gunmetal",   Layer = L, Position = new Vec3(0, 0, 0), Radius = 0.84, Length = 1.56, Segments = 16 });
        g.Add(new CylElement { Material = "ht_deck_olive", Layer = L, Position = new Vec3(0, 0.82, 0), Radius = 0.74, Length = 0.16, Segments = 16 });

        // Twin open side trunnion armor cheeks (X = ±0.58) leaving central elevation slot open for barrels!
        foreach (double side in new[] { -1.0, 1.0 })
            g.Add(new BoxElement { Material = "ht_armor_sage", Layer = L, Position = new Vec3(side * 0.56, 0, 0.18), Size = new Vec3(0.32, 1.36, 1.18) });

        // Rear armored counterweight / ammo-feed drum bustle (Z = -0.78)
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 0.08, -0.78), Size = new Vec3(1.10, 0.96, 0.58) });
        g.Add(new BoxElement { Material = "ht_copper",   Layer = L, Position = new Vec3(0, -0.45, -0.74), Size = new Vec3(0.76, 0.18, 0.34) });

        // Side-mounted Electro-Optical / FLIR Fire-Control Targeting Pod with Glowing Emerald Lens facing +Z!
        g.Add(new BoxElement { Material = "ht_gunmetal",    Layer = L, Position = new Vec3(-0.82, 0.42, 0.32), Size = new Vec3(0.44, 0.46, 0.82) });
        g.Add(new CylElement { Material = "ht_weapon_glow", Layer = L, Position = new Vec3(-0.82, 0.42, 0.76), Radius = 0.14, Length = 0.12, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

        return g;
    }

    /// <summary>
    /// Elevating Twin-Barrel Point-Defense weapon pod (Origin = horizontal elevation trunnion axle, facing +Z!).
    /// Aim cleanly in 2 axes via ROT &lt;pitchDeg&gt; &lt;yawDeg&gt; 0 (negative pitch aims UP, e.g. -35; positive aims DOWN).
    /// Includes named PT muzzle_upper &amp; PT muzzle_lower anchors for future laser beam VFX!
    /// </summary>
    private static List<GeometryElement> BuildPointDefenseBarrels()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_top";

        // Named laser / muzzle-flash VFX attachment points at barrel tips!
        g.Add(new PtElement { Name = "pd_muzzle_upper", Position = new Vec3(0,  0.38, 3.28) });
        g.Add(new PtElement { Name = "pd_muzzle_lower", Position = new Vec3(0, -0.38, 3.28) });

        // Central cast-steel elevation breech block + chrome trunnion axle pins
        g.Add(new BoxElement { Material = "ht_gunmetal", Layer = L, Position = new Vec3(0, 0, 0.16), Size = new Vec3(0.74, 1.16, 0.84) });
        g.Add(new CylElement { Material = "ht_chrome",   Layer = L, Position = new Vec3(0, 0, 0.00), Radius = 0.16, Length = 1.48, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });

        // Twin heavy shrouded rapid-fire rail-autocannon barrels pointing along +Z!
        foreach (double dy in new[] { -0.38, 0.38 })
        {
            // Armored perforated cooling shroud jacket
            g.Add(new BoxElement { Material = "ht_gunmetal",    Layer = L, Position = new Vec3(0, dy, 1.18), Size = new Vec3(0.42, 0.40, 1.85) });
            // Glowing emerald magnetic accelerator rail strips embedded along shroud sides
            g.Add(new BoxElement { Material = "ht_weapon_glow", Layer = L, Position = new Vec3(0, dy, 1.28), Size = new Vec3(0.46, 0.11, 1.45) });
            // Gleaming chrome heavy reciprocating inner barrel
            g.Add(new CylElement { Material = "ht_chrome",      Layer = L, Position = new Vec3(0, dy, 2.38), Radius = 0.135, Length = 1.45, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            // Slotted heavy steel muzzle brake + glowing emerald muzzle coil
            g.Add(new BoxElement { Material = "ht_gunmetal",    Layer = L, Position = new Vec3(0, dy, 3.00), Size = new Vec3(0.34, 0.34, 0.46) });
            g.Add(new CylElement { Material = "ht_weapon_glow", Layer = L, Position = new Vec3(0, dy, 3.24), Radius = 0.11, Length = 0.16, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }

        return g;
    }

    private static void AddVerticalRingWallAt(
        List<GeometryElement> g, int segs, double cx, double cz,
        double y0, double r0, double y1, double r1,
        string mat, string layer, bool inwardNormals)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(cx + System.Math.Cos(a0) * r0, y0, cz + System.Math.Sin(a0) * r0);
            Vec3 p01 = new(cx + System.Math.Cos(a1) * r0, y0, cz + System.Math.Sin(a1) * r0);
            Vec3 p11 = new(cx + System.Math.Cos(a1) * r1, y1, cz + System.Math.Sin(a1) * r1);
            Vec3 p10 = new(cx + System.Math.Cos(a0) * r1, y1, cz + System.Math.Sin(a0) * r1);
            if (!inwardNormals)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p01, P3 = p11, P4 = p10 });
        }
    }

    private static void AddHorizontalAnnularRingAt(
        List<GeometryElement> g, int segs, double cx, double cz, double y,
        double rInner, double rOuter, bool faceUp, string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 in0 = new(cx + System.Math.Cos(a0) * rInner, y, cz + System.Math.Sin(a0) * rInner);
            Vec3 in1 = new(cx + System.Math.Cos(a1) * rInner, y, cz + System.Math.Sin(a1) * rInner);
            Vec3 out1 = new(cx + System.Math.Cos(a1) * rOuter, y, cz + System.Math.Sin(a1) * rOuter);
            Vec3 out0 = new(cx + System.Math.Cos(a0) * rOuter, y, cz + System.Math.Sin(a0) * rOuter);
            if (faceUp)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = in0, P3 = in1, P4 = out1 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = out1, P3 = in1, P4 = in0 });
        }
    }

    private static void AddHorizontalXRingWallAt(
        List<GeometryElement> g, int segs, double cy, double cz,
        double x0, double r0, double x1, double r1,
        string mat, string layer, bool inwardNormals)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(x0, cy + System.Math.Cos(a0) * r0, cz + System.Math.Sin(a0) * r0);
            Vec3 p01 = new(x0, cy + System.Math.Cos(a1) * r0, cz + System.Math.Sin(a1) * r0);
            Vec3 p11 = new(x1, cy + System.Math.Cos(a1) * r1, cz + System.Math.Sin(a1) * r1);
            Vec3 p10 = new(x1, cy + System.Math.Cos(a0) * r1, cz + System.Math.Sin(a0) * r1);
            if (!inwardNormals)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p01, P3 = p11, P4 = p10 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
        }
    }

    // === Lofted Geometry & Alignment Helpers ===

    private static UpperHullStation LerpStation(UpperHullStation a, UpperHullStation b, double t) => new(
        Z:     a.Z     + (b.Z     - a.Z)     * t,
        XBase: a.XBase + (b.XBase - a.XBase) * t,
        XMid:  a.XMid  + (b.XMid  - a.XMid)  * t,
        YMid:  a.YMid  + (b.YMid  - a.YMid)  * t,
        XDeck: a.XDeck + (b.XDeck - a.XDeck) * t,
        YDeck: a.YDeck + (b.YDeck - a.YDeck) * t,
        LitCasemateBelt: a.LitCasemateBelt && b.LitCasemateBelt);

    private static void AddUvQuad(
        List<GeometryElement> g, string mat, string layer,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4,
        Vec2 u1, Vec2 u2, Vec2 u3, Vec2 u4)
    {
        g.Add(new QuadElement
        {
            Material = mat, Layer = layer,
            P1 = p1, P2 = p2, P3 = p3, P4 = p4,
            HasExplicitUv = true,
            Uv1 = u1, Uv2 = u2, Uv3 = u3, Uv4 = u4
        });
    }

    private static void AddUpperCheekRib(List<GeometryElement> g, Vec3 bot, Vec3 top, double thicknessZ, double outHeight, string mat, string layer)
    {
        Vec3 delta = top - bot;
        double len = delta.Length;
        if (len < 0.05) return;
        Vec3 dir = delta / len;
        Vec3 fwd = Vec3.UnitZ;
        Vec3 outN = Vec3.Cross(dir, fwd).Normalized();
        if (outN.Y < 0) outN = -outN; // always protrude outward/upward from upper tumblehome slope!
        Vec3 mid = (bot + top) * 0.5 + outN * (outHeight * 0.25);
        Vec3 rot = Mat4.FromBasis(mid, outN, dir, fwd).ExtractEulerDeg();
        g.Add(new BoxElement { Material = mat, Layer = layer, Position = mid, Size = new Vec3(outHeight, len, thicknessZ), RotationDeg = rot });
    }

    private static void AddAlignedBeam(List<GeometryElement> g, Vec3 a, Vec3 b, double width, double height, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.05) return;
        Vec3 dir = delta / len;
        Vec3 side = Vec3.UnitX;
        Vec3 up = Vec3.Cross(dir, side).Normalized();
        if (up.Y < 0) up = -up;
        side = Vec3.Cross(up, dir).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, side, up, dir).ExtractEulerDeg();
        g.Add(new BoxElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Size = new Vec3(width, height, len), RotationDeg = rot });
    }

    private static void AddVerticalRingWall(
        List<GeometryElement> g, int segs,
        double y0, double r0, double y1, double r1,
        string mat, string layer, bool inwardNormals, double cz = 0.0)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(System.Math.Cos(a0) * r0, y0, cz + System.Math.Sin(a0) * r0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, y0, cz + System.Math.Sin(a1) * r0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, y1, cz + System.Math.Sin(a1) * r1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, y1, cz + System.Math.Sin(a0) * r1);

            if (!inwardNormals)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p01, P3 = p11, P4 = p10 });
        }
    }

    private static void AddHorizontalAnnularRing(
        List<GeometryElement> g, int segs, double y, double rInner, double rOuter, bool faceUp, string mat, string layer, double cz = 0.0)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 in0 = new(System.Math.Cos(a0) * rInner, y, cz + System.Math.Sin(a0) * rInner);
            Vec3 in1 = new(System.Math.Cos(a1) * rInner, y, cz + System.Math.Sin(a1) * rInner);
            Vec3 out1 = new(System.Math.Cos(a1) * rOuter, y, cz + System.Math.Sin(a1) * rOuter);
            Vec3 out0 = new(System.Math.Cos(a0) * rOuter, y, cz + System.Math.Sin(a0) * rOuter);

            if (faceUp)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = in0, P3 = in1, P4 = out1 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = out1, P3 = in1, P4 = in0 });
        }
    }

    private static void AddPipeSegment(List<GeometryElement> g, Vec3 a, Vec3 b, double radius, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.02) return;
        Vec3 dir = delta / len;
        Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 right = Vec3.Cross(refV, dir).Normalized();
        Vec3 fwd = Vec3.Cross(dir, right).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd).ExtractEulerDeg();
        g.Add(new CylElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Radius = radius, Length = len + radius * 0.5, Segments = 10, RotationDeg = rot });
    }
}

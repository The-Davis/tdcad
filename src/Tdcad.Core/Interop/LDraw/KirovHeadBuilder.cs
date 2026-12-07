using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record KirovHeadBuildReport(
    string HeadSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int ArticulatedTurretCount,
    int VlsPodCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the high-resolution, zero-stud, animation-ready modernized forward hammerhead bow
/// (`Kirov_head_Modernized.tdcad`) for the Kirov Class Destroyer (`Kirov_head.ldr`).
/// Preserves the exact local coordinate frame (`CenterX = -2.0`, aft spine mating collar at `Z = -9.5`)
/// so it drops seamlessly into `Kirov_forehull.tdcad` via `REF Kirov_head_Modernized.tdcad POS 0 0 0`.
///
/// Key upgraded &amp; rigged sub-systems:
///   - Monolithic lofted weathered-bronze &amp; royal-cobalt armored hammerhead prow (zero LEGO studs)
///   - 2x Articulated 2-axis Heavy Flank Cheek Twin-Cannons (`#kirov_cheek_turret_head` + `#kirov_cheek_barrels`)
///   - 2x Articulated 2-axis Forward Dorsal Point-Defense Turrets (`#kirov_pd_turret_head` + `#kirov_pd_barrels`)
///   - 2x Aft Dorsal Royal-Cobalt 6-Cell Rotary VLS Missile Pods with hinged armored lids (`#kirov_vls_lid`)
///   - Rotating Dorsal Twin-Horn Fire-Control Radar Yoke (`#kirov_radar_yoke`) + Vertical Comms Spire
///   - Asymmetric Starboard Deep-Space Targeting Lance + Port Heavy Axial Chin Disruptor Cannon
/// </summary>
public static class KirovHeadBuilder
{
    public const string HeadSubmodelFileName = "Kirov_head_Modernized.tdcad";
    private const double CX = -2.0; // Exact Kirov_head.ldr symmetry centerline in 0.10-scale TDCAD units!

    public static KirovHeadBuildReport BuildStandaloneHead(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateKirovTextures(texDir);

        string outPath = Path.Combine(modelDirectory, HeadSubmodelFileName);
        var (source, count) = GenerateHeadTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new KirovHeadBuildReport(
            HeadSubmodelPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            ArticulatedTurretCount: 4, // 2 heavy cheek cannons + 2 dorsal forward PD turrets
            VlsPodCount: 2,
            TextureFilesGenerated: 4);
    }

    public static List<MaterialDef> BuildKirovMaterials() =>
    [
        new() { Name = "kr_armor_bronze", Color = new Color4(0.96f, 0.94f, 0.92f, 1f), Roughness = 0.44f, Metallic = 0.62f, TexturePath = "textures/kirov_armor_bronze.png", Tile = new Vec2(1, 1) },
        new() { Name = "kr_cobalt_trim",  Color = new Color4(0.95f, 0.96f, 1.00f, 1f), Roughness = 0.36f, Metallic = 0.66f, TexturePath = "textures/kirov_cobalt_trim.png", Tile = new Vec2(1, 1) },
        new() { Name = "kr_deck_metal",   Color = new Color4(0.94f, 0.95f, 0.97f, 1f), Roughness = 0.42f, Metallic = 0.78f, TexturePath = "textures/kirov_deck_gunmetal.png", Tile = new Vec2(1, 1) },
        new() { Name = "kr_sensor_lit",   Color = new Color4(1.00f, 0.98f, 0.95f, 1f), Roughness = 0.18f, Metallic = 0.20f, Emissive = 2.6f, TexturePath = "textures/kirov_sensor_viewport.png", Tile = new Vec2(1, 1) },
        new() { Name = "kr_tan_alloy",    Color = new Color4(0.60f, 0.56f, 0.47f, 1f), Roughness = 0.40f, Metallic = 0.68f },
        new() { Name = "kr_gunmetal",     Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.36f, Metallic = 0.86f },
        new() { Name = "kr_dark_steel",   Color = new Color4(0.12f, 0.13f, 0.16f, 1f), Roughness = 0.50f, Metallic = 0.78f },
        new() { Name = "kr_chrome",       Color = new Color4(0.80f, 0.84f, 0.88f, 1f), Roughness = 0.16f, Metallic = 0.95f },
        new() { Name = "kr_copper",       Color = new Color4(0.64f, 0.42f, 0.26f, 1f), Roughness = 0.30f, Metallic = 0.88f },
        new() { Name = "kr_glow_cyan",    Color = new Color4(0.26f, 0.88f, 1.00f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.4f },
        new() { Name = "kr_glow_amber",   Color = new Color4(1.00f, 0.66f, 0.18f, 1f), Roughness = 0.16f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "kr_missile_tip",  Color = new Color4(0.92f, 0.26f, 0.14f, 1f), Roughness = 0.28f, Metallic = 0.35f, Emissive = 1.4f }
    ];

    public static (string Source, int ElementCount) GenerateHeadTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# KIROV CLASS DESTROYER — MODERNIZED HAMMERHEAD COMMAND & WEAPONS BOW");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Kirov_head.ldr");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & TURRET RIGGING GUIDE:");
        sb.AppendLine("#   1. Heavy Flank Cheek Twin-Cannons (2x 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_cheek_turret_head & #kirov_cheek_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_cheek_barrels (negative = aim UP)");
        sb.AppendLine("#      - VFX:   PT kirov_cheek_muzzle_upper & PT kirov_cheek_muzzle_lower");
        sb.AppendLine("#   2. Dorsal Forward Point-Defense Turrets (2x 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_pd_turret_head & #kirov_pd_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_pd_barrels (negative = aim UP)");
        sb.AppendLine("#      - VFX:   PT kirov_pd_muzzle_left & PT kirov_pd_muzzle_right");
        sb.AppendLine("#   3. Aft Dorsal Cobalt Rotary VLS Pods (2x hinged lids):");
        sb.AppendLine("#      - Lid open: ROT <openDeg> 0 0 on #kirov_vls_lid (0 = closed, -65 = open)");
        sb.AppendLine("#   4. Dorsal Fire-Control Radar Yoke:");
        sb.AppendLine("#      - Spin/Track: ROT 0 <yawDeg> 0 on #kirov_radar_yoke");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = "kirov_head", Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED REUSABLE SUB-MODELS (TURRETS, BARRELS, VLS PODS, RADAR YOKE)
        // =========================================================================
        sb.AppendLine("# --- Heavy Cheek Twin-Cannon Turret Head (Origin = Vertical Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_cheek_turret_head" });
        foreach (var el in BuildCheekTurretHead()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Heavy Cheek Twin-Cannon Barrels (Origin = Trunnion Axle | Pitch + Yaw) ---");
        Emit(new SubmodelBegin { Name = "kirov_cheek_barrels" });
        foreach (var el in BuildCheekTurretBarrels()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Forward Dorsal Point-Defense Turret Head (Origin = Vertical Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_pd_turret_head" });
        foreach (var el in BuildPdTurretHead()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Forward Dorsal Point-Defense Twin Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_pd_barrels" });
        foreach (var el in BuildPdTurretBarrels()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Cobalt-Blue 6-Cell Rotary VLS Missile Drum Housing ---");
        Emit(new SubmodelBegin { Name = "kirov_vls_pod_housing" });
        foreach (var el in BuildVlsPodHousing()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Hinged Cobalt-Blue VLS Blast Lid (Origin = Aft Hinge Pin | Rx 0=Closed, -65=Open) ---");
        Emit(new SubmodelBegin { Name = "kirov_vls_lid" });
        foreach (var el in BuildVlsPodLid()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Rotating Twin-Horn Fire-Control Radar Yoke ---");
        Emit(new SubmodelBegin { Name = "kirov_radar_yoke" });
        foreach (var el in BuildRadarYoke()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN HAMMERHEAD BOW CARAPACE, CHIN PROWS, SENSOR DECK & GREEBLING
        // =========================================================================
        sb.AppendLine("# --- Monolithic Hammerhead Armored Prow Shell, Ventral Ram-Chins & Spine Collar ---");
        foreach (var el in BuildHammerheadCarapace()) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Forward Bow Sensor Trench, Fire-Control Hood, Cooling Deck & Asymmetric Lance/Cannon ---");
        foreach (var el in BuildBowSubsystemsAndGreebles()) Emit(el);
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED WEAPON & SENSOR INSTANCES (RIGGED FOR 2-AXIS ANIMATION!)
        // =========================================================================
        sb.AppendLine("# --- 2x Articulated Heavy Cheek Twin-Cannons (Port & Starboard Flanks) ---");
        // Starboard (-X) cheek turret aimed slightly forward-outboard; Port (+X) mirrored
        Emit(new RefElement { Target = "#kirov_cheek_turret_head", Layer = "kirov_head", Position = new Vec3(CX - 7.15, 1.55, -2.0), RotationDeg = new Vec3(0, -14, 0) });
        Emit(new RefElement { Target = "#kirov_cheek_barrels",     Layer = "kirov_head", Position = new Vec3(CX - 7.15, 1.55, -2.0), RotationDeg = new Vec3(-6, -14, 0) });
        Emit(new RefElement { Target = "#kirov_cheek_turret_head", Layer = "kirov_head", Position = new Vec3(CX + 7.15, 1.55, -2.0), RotationDeg = new Vec3(0,  14, 0) });
        Emit(new RefElement { Target = "#kirov_cheek_barrels",     Layer = "kirov_head", Position = new Vec3(CX + 7.15, 1.55, -2.0), RotationDeg = new Vec3(-6,  14, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- 2x Articulated Forward Dorsal Point-Defense Turrets ---");
        Emit(new RefElement { Target = "#kirov_pd_turret_head", Layer = "kirov_head", Position = new Vec3(CX - 3.85, 3.82, 2.55), RotationDeg = new Vec3(0, -18, 0) });
        Emit(new RefElement { Target = "#kirov_pd_barrels",     Layer = "kirov_head", Position = new Vec3(CX - 3.85, 3.82, 2.55), RotationDeg = new Vec3(-12, -18, 0) });
        Emit(new RefElement { Target = "#kirov_pd_turret_head", Layer = "kirov_head", Position = new Vec3(CX + 3.85, 3.82, 2.55), RotationDeg = new Vec3(0,  18, 0) });
        Emit(new RefElement { Target = "#kirov_pd_barrels",     Layer = "kirov_head", Position = new Vec3(CX + 3.85, 3.82, 2.55), RotationDeg = new Vec3(-12,  18, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- 2x Aft Dorsal Cobalt Rotary 6-Cell VLS Missile Pods (Hinged Lids!) ---");
        foreach (double side in new[] { -1.0, 1.0 })
        {
            Vec3 podPos = new(CX + side * 2.25, 3.70, -9.25);
            Emit(new RefElement { Target = "#kirov_vls_pod_housing", Layer = "kirov_head", Position = podPos, RotationDeg = Vec3.Zero });
            // Hinged cobalt blast lid at aft rim (Rx = 0 closed, -62 open to reveal vertical missiles!)
            Emit(new RefElement { Target = "#kirov_vls_lid", Layer = "kirov_head", Position = podPos + new Vec3(0, 0.92, -1.78), RotationDeg = new Vec3(-62, 0, 0) });
        }
        sb.AppendLine();

        sb.AppendLine("# --- Rotating Dorsal Fire-Control Radar Yoke ---");
        Emit(new RefElement { Target = "#kirov_radar_yoke", Layer = "kirov_head", Position = new Vec3(CX, 4.95, -4.45), RotationDeg = new Vec3(0, 12, 0) });

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // 1. MONOLITHIC LOFTED HAMMERHEAD ARMORED PROW CARAPACE
    // =========================================================================

    private static List<GeometryElement> BuildHammerheadCarapace()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";

        // 1A. Smooth Lofted Octagonal-Chamfered Main Hammerhead Hull Shell (Z = -6.8 -> +6.2)
        // Honors Kirov_head's wide armored cheeks, chamfered upper brow, and heavy lower prow!
        (double Z, double XBot, double YBot, double XMid, double YMidLow, double YMidHigh, double XTop, double YTop)[] stations =
        [
            (-7.0, 4.4, -2.55, 6.2, -1.65, 2.45, 5.2, 3.45), // Aft taper transitioning to spine collar
            (-5.2, 5.4, -2.80, 7.2, -1.75, 2.60, 6.0, 3.65), // Wide flank cheek weapon bay
            ( 1.6, 5.8, -2.85, 7.2, -1.75, 2.60, 6.0, 3.65), // Broad forward hammerhead body
            ( 5.4, 5.2, -2.45, 6.5, -1.35, 2.40, 5.5, 3.35), // Forward beveled brow shoulder
            ( 6.4, 4.4, -1.75, 5.6, -0.75, 2.05, 4.7, 2.85)  // Armored prow bumper face
        ];

        const double uvScale = 1.0 / 10.0;
        for (int i = 0; i < stations.Length - 1; i++)
        {
            var a = stations[i];
            var b = stations[i + 1];
            double u0 = (a.Z + 8.0) * uvScale;
            double u1 = (b.Z + 8.0) * uvScale;

            // Dorsal deck (-XTop .. +XTop, normal +Y)
            AddUvQuad(g, "kr_deck_metal", L,
                new Vec3(CX - a.XTop, a.YTop, a.Z), new Vec3(CX - b.XTop, b.YTop, b.Z),
                new Vec3(CX + b.XTop, b.YTop, b.Z), new Vec3(CX + a.XTop, a.YTop, a.Z),
                new Vec2(u0, 0), new Vec2(u1, 0), new Vec2(u1, 1.0), new Vec2(u0, 1.0));

            // Ventral belly (-XBot .. +XBot, normal -Y)
            AddUvQuad(g, "kr_deck_metal", L,
                new Vec3(CX - a.XBot, a.YBot, a.Z), new Vec3(CX + a.XBot, a.YBot, a.Z),
                new Vec3(CX + b.XBot, b.YBot, b.Z), new Vec3(CX - b.XBot, b.YBot, b.Z),
                new Vec2(u0, 0), new Vec2(u0, 0.8), new Vec2(u1, 0.8), new Vec2(u1, 0));

            // Upper bevel cheek, vertical flank wall, and lower bevel cheek on BOTH Port (+X) & Starboard (-X)
            foreach (double side in new[] { 1.0, -1.0 })
            {
                Vec3 aTop = new(CX + side * a.XTop, a.YTop, a.Z);
                Vec3 bTop = new(CX + side * b.XTop, b.YTop, b.Z);
                Vec3 aHi  = new(CX + side * a.XMid, a.YMidHigh, a.Z);
                Vec3 bHi  = new(CX + side * b.XMid, b.YMidHigh, b.Z);
                Vec3 aLo  = new(CX + side * a.XMid, a.YMidLow, a.Z);
                Vec3 bLo  = new(CX + side * b.XMid, b.YMidLow, b.Z);
                Vec3 aBot = new(CX + side * a.XBot, a.YBot, a.Z);
                Vec3 bBot = new(CX + side * b.XBot, b.YBot, b.Z);

                if (side > 0)
                {
                    AddUvQuad(g, "kr_armor_bronze", L, aTop, bTop, bHi, aHi, new(u0, 0), new(u1, 0), new(u1, 0.25), new(u0, 0.25));
                    AddUvQuad(g, "kr_armor_bronze", L, aHi,  bHi,  bLo, aLo, new(u0, 0.25), new(u1, 0.25), new(u1, 0.75), new(u0, 0.75));
                    AddUvQuad(g, "kr_cobalt_trim",  L, aLo,  bLo,  bBot, aBot, new(u0, 0), new(u1, 0), new(u1, 0.35), new(u0, 0.35));
                }
                else
                {
                    AddUvQuad(g, "kr_armor_bronze", L, aTop, aHi, bHi, bTop, new(u0, 0), new(u0, 0.25), new(u1, 0.25), new(u1, 0));
                    AddUvQuad(g, "kr_armor_bronze", L, aHi,  aLo, bLo, bHi,  new(u0, 0.25), new(u0, 0.75), new(u1, 0.75), new(u1, 0.25));
                    AddUvQuad(g, "kr_cobalt_trim",  L, aLo,  aBot, bBot, bLo, new(u0, 0), new(u0, 0.35), new(u1, 0.35), new(u1, 0));
                }
            }
        }

        // Front & Aft armored end-bulkhead caps
        var bow = stations[^1];
        AddUvQuad(g, "kr_gunmetal", L,
            new Vec3(CX - bow.XMid, bow.YMidLow, bow.Z), new Vec3(CX + bow.XMid, bow.YMidLow, bow.Z),
            new Vec3(CX + bow.XMid, bow.YMidHigh, bow.Z), new Vec3(CX - bow.XMid, bow.YMidHigh, bow.Z),
            new(0, 0), new(1, 0), new(1, 0.4), new(0, 0.4));
        AddUvQuad(g, "kr_armor_bronze", L,
            new Vec3(CX - bow.XMid, bow.YMidHigh, bow.Z), new Vec3(CX + bow.XMid, bow.YMidHigh, bow.Z),
            new Vec3(CX + bow.XTop, bow.YTop, bow.Z), new Vec3(CX - bow.XTop, bow.YTop, bow.Z),
            new(0, 0), new(1, 0), new(0.85, 0.25), new(0.15, 0.25));
        AddUvQuad(g, "kr_armor_bronze", L,
            new Vec3(CX - bow.XBot, bow.YBot, bow.Z), new Vec3(CX + bow.XBot, bow.YBot, bow.Z),
            new Vec3(CX + bow.XMid, bow.YMidLow, bow.Z), new Vec3(CX - bow.XMid, bow.YMidLow, bow.Z),
            new(0.15, 0), new(0.85, 0), new(1, 0.25), new(0, 0.25));

        var aft = stations[0];
        AddUvQuad(g, "kr_deck_metal", L,
            new Vec3(CX + aft.XMid, aft.YMidLow, aft.Z), new Vec3(CX - aft.XMid, aft.YMidLow, aft.Z),
            new Vec3(CX - aft.XMid, aft.YMidHigh, aft.Z), new Vec3(CX + aft.XMid, aft.YMidHigh, aft.Z),
            new(0, 0), new(1, 0), new(1, 0.6), new(0, 0.6));

        // 1B. Aft Spine Structural Docking Collar & Rotary VLS Support Shelf (Z = -11.2 -> -6.8)
        // Mates flush into Kirov_spine1 (Z = -9.5) and cradles the 2 iconic dorsal cobalt VLS drums!
        g.Add(new BoxElement { Material = "kr_deck_metal",   Layer = L, Position = new Vec3(CX, 0.85, -8.9), Size = new Vec3(9.4, 4.4, 4.4) });
        g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX, 3.25, -9.2), Size = new Vec3(9.8, 0.72, 4.2) });
        g.Add(new BoxElement { Material = "kr_gunmetal",     Layer = L, Position = new Vec3(CX, -1.65, -8.5), Size = new Vec3(7.6, 1.25, 3.6) });
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Heavy diagonal structural knee braces fairing the aft VLS shelf into the spine neck
            g.Add(new WedgeElement { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX + side * 4.5, -0.45, -8.8), Size = new Vec3(1.1, 2.4, 3.4), RotationDeg = new Vec3(0, 180, 180) });
            g.Add(new BoxElement   { Material = "kr_cobalt_trim",  Layer = L, Position = new Vec3(CX + side * 5.0, 2.25, -8.9), Size = new Vec3(0.62, 1.65, 3.8) });
        }

        // 1C. Twin Heavy Ventral Armored Chin Ram-Fenders (honors the twin tan-bronze prow blocks at Y=-4.0, Z=+3.5!)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double xChin = CX + side * 2.85;
            g.Add(new BoxElement   { Material = "kr_tan_alloy",    Layer = L, Position = new Vec3(xChin, -3.10, 3.55), Size = new Vec3(3.15, 2.35, 4.40) });
            g.Add(new WedgeElement { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(xChin, -3.10, 6.25), Size = new Vec3(2.95, 2.20, 1.10), RotationDeg = new Vec3(0, 0, 180) });
            g.Add(new WedgeElement { Material = "kr_gunmetal",     Layer = L, Position = new Vec3(xChin, -3.45, 0.75), Size = new Vec3(2.80, 1.55, 1.50), RotationDeg = new Vec3(0, 180, 180) });
            // Outer cobalt-blue chin armor chevrons + ventral armored sensor lamps
            g.Add(new WedgeElement { Material = "kr_cobalt_trim",  Layer = L, Position = new Vec3(CX + side * 5.65, -2.95, 2.95), Size = new Vec3(1.85, 1.65, 3.60), RotationDeg = new Vec3(0, side > 0 ? 90 : -90, 180) });
            g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX + side * 6.45, -2.55, -2.65), Size = new Vec3(2.15, 2.05, 5.20) });
            g.Add(new CylElement   { Material = "kr_tan_alloy",    Layer = L, Position = new Vec3(CX + side * 6.95, -3.72, -2.65), Radius = 0.88, Length = 0.42, Segments = 18 });
            g.Add(new CylElement   { Material = "kr_glow_cyan",    Layer = L, Position = new Vec3(CX + side * 6.95, -3.95, -2.65), Radius = 0.45, Length = 0.14, Segments = 16 });
        }
        // Dark armored ventral recessed torpedo/sensor bay between the twin chin fenders!
        g.Add(new BoxElement { Material = "kr_dark_steel", Layer = L, Position = new Vec3(CX, -3.05, 3.65), Size = new Vec3(2.45, 1.95, 4.65) });
        g.Add(new BoxElement { Material = "kr_glow_amber", Layer = L, Position = new Vec3(CX, -2.85, 5.95), Size = new Vec3(1.45, 0.45, 0.22) });

        return g;
    }

    // =========================================================================
    // 2. BOW SUB-SYSTEMS, SENSOR HOOD, ASYMMETRIC LANCE/CANNON & GREEBLING
    // =========================================================================

    private static List<GeometryElement> BuildBowSubsystemsAndGreebles()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";

        // 2A. Forward Bow Illuminated Optical/Targeting Visor Strip (upgrades 3710.DAT trans-clear bow bar!)
        g.Add(new BoxElement { Material = "kr_dark_steel", Layer = L, Position = new Vec3(CX, 0.62, 6.38), Size = new Vec3(10.6, 1.25, 0.48) });
        AddUvQuad(g, "kr_sensor_lit", L,
            new Vec3(CX - 4.85, 0.18, 6.64), new Vec3(CX + 4.85, 0.18, 6.64),
            new Vec3(CX + 4.85, 1.06, 6.64), new Vec3(CX - 4.85, 1.06, 6.64),
            new(0, 0), new(1, 0), new(1, 1), new(0, 1));
        // Heavy armored upper prow brow overhang lip framing the forward visor!
        g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX, 1.85, 6.35), Size = new Vec3(11.4, 0.78, 1.05) });
        g.Add(new BoxElement   { Material = "kr_cobalt_trim",  Layer = L, Position = new Vec3(CX, 2.38, 6.15), Size = new Vec3(9.6, 0.34, 0.85) });
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Forward armored cheek docking horns (upgrades 50949.dat curved brow fenders!)
            g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX + side * 4.95, 2.75, 5.20), Size = new Vec3(1.55, 0.86, 2.65) });
            g.Add(new WedgeElement { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX + side * 4.95, 2.86, 6.85), Size = new Vec3(1.38, 0.62, 0.85), RotationDeg = new Vec3(0, 180, 0) });
            g.Add(new BoxElement   { Material = "kr_glow_cyan",    Layer = L, Position = new Vec3(CX + side * 4.95, 2.58, 6.62), Size = new Vec3(0.55, 0.22, 0.16) });
        }

        // 2B. Central Forward Sloped Tan-Titanium Fire-Control Sensor Hood (upgrades 47456.dat!)
        g.Add(new BoxElement   { Material = "kr_tan_alloy",  Layer = L, Position = new Vec3(CX, 4.02, 2.05), Size = new Vec3(3.65, 1.05, 4.10) });
        g.Add(new WedgeElement { Material = "kr_tan_alloy",  Layer = L, Position = new Vec3(CX, 3.88, 4.85), Size = new Vec3(3.40, 0.68, 1.55), RotationDeg = new Vec3(0, 0, 0) });
        g.Add(new WedgeElement { Material = "kr_gunmetal",   Layer = L, Position = new Vec3(CX, 4.55, 0.25), Size = new Vec3(3.25, 0.65, 1.35), RotationDeg = new Vec3(0, 180, 0) });
        // Exposed illuminated fire-control optic visor right on the upper forward hood brow!
        g.Add(new BoxElement   { Material = "kr_dark_steel", Layer = L, Position = new Vec3(CX, 4.30, 4.08), Size = new Vec3(2.90, 0.44, 0.24) });
        AddUvQuad(g, "kr_sensor_lit", L,
            new Vec3(CX - 1.25, 4.15, 4.22), new Vec3(CX + 1.25, 4.15, 4.22),
            new Vec3(CX + 1.15, 4.46, 4.22), new Vec3(CX - 1.15, 4.46, 4.22),
            new(0.05, 0.15), new(0.95, 0.15), new(0.95, 0.85), new(0.05, 0.85));

        // 2C. Flanking Dorsal Armored Bronze Shoulder Rails, Cobalt Armor Cheeks & Recessed Greeble Bays!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Raised bronze armored dorsal side-coaming rails (upgrades 69.DAT slopes on dorsal flanks!)
            g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX + side * 4.95, 4.08, -3.25), Size = new Vec3(1.85, 1.15, 6.80) });
            g.Add(new WedgeElement { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(CX + side * 4.95, 4.08,  0.95), Size = new Vec3(1.75, 1.05, 1.65), RotationDeg = new Vec3(0, 0, 0) });
            g.Add(new BoxElement   { Material = "kr_cobalt_trim",  Layer = L, Position = new Vec3(CX + side * 3.75, 4.35, -1.65), Size = new Vec3(0.68, 0.68, 3.20) });

            // Heavy cast armored flank sponsons seating the 2-axis Cheek Twin-Cannons flush!
            g.Add(new BoxElement   { Material = "kr_gunmetal",     Layer = L, Position = new Vec3(CX + side * 6.55, 1.45, -2.00), Size = new Vec3(1.65, 2.35, 4.20) });
            g.Add(new CylElement   { Material = "kr_tan_alloy",    Layer = L, Position = new Vec3(CX + side * 7.15, 0.85, -2.00), Radius = 1.18, Length = 0.68, Segments = 20 });

            // Forward Dorsal PD Turret Armored Circular Barbette Plinths (24-seg!)
            g.Add(new CylElement   { Material = "kr_gunmetal",     Layer = L, Position = new Vec3(CX + side * 3.85, 3.55,  2.55), Radius = 1.68, Length = 0.56, Segments = 24 });
            g.Add(new CylElement   { Material = "kr_cobalt_trim",  Layer = L, Position = new Vec3(CX + side * 3.85, 3.72,  2.55), Radius = 1.42, Length = 0.28, Segments = 24 });

            // Flank cooling pipes & industrial greeble machinery tucked along hull cheeks
            AddPipeSegment(g, new Vec3(CX + side * 6.85, 2.75, -5.8), new Vec3(CX + side * 6.55, 2.65, 3.8), radius: 0.14, mat: "kr_copper", layer: L);
            AddPipeSegment(g, new Vec3(CX + side * 6.85, 2.40, -5.8), new Vec3(CX + side * 6.55, 2.30, 3.8), radius: 0.09, mat: "kr_chrome", layer: L);
        }

        // Dense Dorsal Heat-Exchanger Radiator Deck & Machinery Greeble Trench (Z = -6.5 -> -0.8)
        g.Add(new BoxElement { Material = "kr_deck_metal", Layer = L, Position = new Vec3(CX, 3.82, -3.65), Size = new Vec3(7.4, 0.42, 5.8) });
        g.Add(new GreebleElement
        {
            Material = "kr_gunmetal",
            AccentMaterial = "kr_copper",
            Layer = L,
            Position = new Vec3(CX, 4.12, -3.45),
            Size = new Vec3(6.2, 0.45, 4.8),
            Style = GreebleStyle.Ribs,
            Density = 5,
            Height = 0.55,
            Seed = 6109
        });
        // Central dorsal fire-control armored bulkhead bridge block (upgrades 50746/3937 center crest!)
        g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(CX - 0.95, 4.45, -1.55), Size = new Vec3(2.45, 1.15, 2.45) });
        g.Add(new BoxElement { Material = "kr_gunmetal",    Layer = L, Position = new Vec3(CX + 0.85, 4.38, -1.55), Size = new Vec3(1.55, 0.95, 2.25) });
        AddUvQuad(g, "kr_sensor_lit", L,
            new Vec3(CX - 1.95, 4.25, -0.30), new Vec3(CX + 0.05, 4.25, -0.30),
            new Vec3(CX + 0.05, 4.82, -0.30), new Vec3(CX - 1.95, 4.82, -0.30),
            new(0, 0), new(1, 0), new(1, 1), new(0, 1));

        // 2D. Tall Dorsal Vertical Dipole Comms & Electronic Warfare Mast (upgrades 6246A.DAT at X=+1.0, Z=-1.5!)
        double mastX = CX + 3.05, mastZ = -1.55;
        g.Add(new CylElement { Material = "kr_gunmetal",   Layer = L, Position = new Vec3(mastX, 4.65, mastZ), Radius = 0.48, Length = 1.25, Segments = 16 });
        g.Add(new CylElement { Material = "kr_tan_alloy",  Layer = L, Position = new Vec3(mastX, 6.25, mastZ), Radius = 0.24, Length = 2.40, Segments = 14 });
        g.Add(new CylElement { Material = "kr_chrome",     Layer = L, Position = new Vec3(mastX, 7.95, mastZ), Radius = 0.11, Length = 1.65, Segments = 12 });
        foreach (double my in new[] { 5.65, 6.45, 7.25 })
            g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(mastX, my, mastZ), Radius = 0.38, Length = 0.14, Segments = 16 });
        g.Add(new CylElement { Material = "kr_glow_amber", Layer = L, Position = new Vec3(mastX, 8.85, mastZ), Radius = 0.15, Length = 0.22, Segments = 12 });

        // 2E. ICONIC ASYMMETRIC VENTRAL BOW SYSTEMS (Honoring Kirov_head.ldr's iconic silhouette!):
        // (i) Starboard (-X) Ultra-Long Deep-Space Targeting & Gravimetric Lance Spire (Z = +1.0 -> +19.2!)
        double lanceX = CX - 6.95, lanceY = -2.45;
        g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(lanceX, lanceY, 2.25), Size = new Vec3(1.55, 1.35, 3.20) });
        g.Add(new CylElement { Material = "kr_gunmetal",    Layer = L, Position = new Vec3(lanceX, lanceY, 4.65), Radius = 0.56, Length = 2.60, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        AddPipeSegment(g, new Vec3(lanceX, lanceY, 5.6), new Vec3(lanceX, lanceY, 18.8), radius: 0.19, mat: "kr_tan_alloy", layer: L);
        AddPipeSegment(g, new Vec3(lanceX + 1.1, lanceY + 0.5, 4.2), new Vec3(lanceX, lanceY, 10.2), radius: 0.08, mat: "kr_gunmetal", layer: L);
        foreach (double lz in new[] { 7.8, 11.4, 14.8, 17.6 })
            g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(lanceX, lanceY, lz), Radius = 0.34, Length = 0.26, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "kr_glow_cyan", Layer = L, Position = new Vec3(lanceX, lanceY, 19.05), Radius = 0.28, Length = 0.45, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new PtElement { Name = "kirov_sensor_lance_tip", Layer = L, Position = new Vec3(lanceX, lanceY, 19.3) });

        // (ii) Port (+X) Heavy Axial Chin Disruptor / Plasma Cannon (Z = +1.0 -> +10.8!)
        double gunX = CX + 6.95, gunY = -2.45;
        g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(gunX, gunY, 2.25), Size = new Vec3(1.75, 1.55, 3.50) });
        g.Add(new CylElement { Material = "kr_gunmetal",    Layer = L, Position = new Vec3(gunX, gunY, 5.20), Radius = 0.72, Length = 3.20, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "kr_tan_alloy",   Layer = L, Position = new Vec3(gunX, gunY, 8.20), Radius = 0.42, Length = 4.20, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        foreach (double gz in new[] { 6.6, 7.8, 9.0 })
            g.Add(new CylElement { Material = "kr_copper", Layer = L, Position = new Vec3(gunX, gunY, gz), Radius = 0.52, Length = 0.22, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "kr_gunmetal",   Layer = L, Position = new Vec3(gunX, gunY, 10.35), Radius = 0.50, Length = 0.65, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "kr_glow_amber", Layer = L, Position = new Vec3(gunX, gunY, 10.72), Radius = 0.34, Length = 0.18, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new PtElement { Name = "kirov_chin_cannon_muzzle", Layer = L, Position = new Vec3(gunX, gunY, 10.85) });

        return g;
    }

    // =========================================================================
    // 3. ARTICULATED WEAPON & SENSOR SUB-MODELS
    // =========================================================================

    private static List<GeometryElement> BuildCheekTurretHead()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        // Armored rotating turret housing (Origin = vertical yaw & trunnion pivot!)
        g.Add(new CylElement   { Material = "kr_gunmetal",     Layer = L, Position = new Vec3(0, -0.35, 0), Radius = 0.92, Length = 0.65, Segments = 18 });
        g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(0,  0.15, -0.35), Size = new Vec3(1.55, 1.35, 2.25) });
        g.Add(new WedgeElement { Material = "kr_cobalt_trim",  Layer = L, Position = new Vec3(0,  0.88, -0.15), Size = new Vec3(1.38, 0.42, 1.85), RotationDeg = new Vec3(0, 0, 0) });
        g.Add(new BoxElement   { Material = "kr_tan_alloy",    Layer = L, Position = new Vec3(0,  0.12, -1.65), Size = new Vec3(1.28, 1.02, 0.85) }); // Aft ammo bustle
        g.Add(new CylElement   { Material = "kr_glow_cyan",    Layer = L, Position = new Vec3(0,  0.92,  0.55), Radius = 0.24, Length = 0.35, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        return g;
    }

    private static List<GeometryElement> BuildCheekTurretBarrels()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        // Elevating heavy twin rail/autocannon cradle (Origin = trunnion axle!)
        g.Add(new BoxElement { Material = "kr_gunmetal", Layer = L, Position = new Vec3(0, 0, 0.65), Size = new Vec3(1.05, 1.12, 1.45) });
        foreach (double by in new[] { 0.34, -0.34 })
        {
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = L, Position = new Vec3(0, by, 2.45), Radius = 0.22, Length = 3.20, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_copper",     Layer = L, Position = new Vec3(0, by, 1.85), Radius = 0.27, Length = 0.32, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_cobalt_trim",Layer = L, Position = new Vec3(0, by, 2.95), Radius = 0.26, Length = 0.36, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_chrome",     Layer = L, Position = new Vec3(0, by, 4.25), Radius = 0.16, Length = 0.95, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_amber", Layer = L, Position = new Vec3(0, by, 4.76), Radius = 0.14, Length = 0.14, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }
        g.Add(new PtElement { Name = "kirov_cheek_muzzle_upper", Layer = L, Position = new Vec3(0,  0.34, 4.88) });
        g.Add(new PtElement { Name = "kirov_cheek_muzzle_lower", Layer = L, Position = new Vec3(0, -0.34, 4.88) });
        return g;
    }

    private static List<GeometryElement> BuildPdTurretHead()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        // Low-profile 24-seg armored point-defense cupola (upgrades the twin dark-grey bow discs!)
        g.Add(new CylElement   { Material = "kr_gunmetal",     Layer = L, Position = new Vec3(0, 0.12, 0), Radius = 1.24, Length = 0.42, Segments = 24 });
        g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = L, Position = new Vec3(0, 0.56, -0.15), Size = new Vec3(1.52, 0.68, 1.65) });
        g.Add(new WedgeElement { Material = "kr_tan_alloy",    Layer = L, Position = new Vec3(0, 0.96, -0.25), Size = new Vec3(1.25, 0.34, 1.35), RotationDeg = new Vec3(0, 0, 0) });
        g.Add(new BoxElement   { Material = "kr_glow_cyan",    Layer = L, Position = new Vec3(0.45, 0.72, 0.68), Size = new Vec3(0.32, 0.18, 0.14) });
        return g;
    }

    private static List<GeometryElement> BuildPdTurretBarrels()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        g.Add(new BoxElement { Material = "kr_dark_steel", Layer = L, Position = new Vec3(0, 0.55, 0.45), Size = new Vec3(0.88, 0.42, 0.75) });
        foreach (double bx in new[] { -0.28, 0.28 })
        {
            g.Add(new CylElement { Material = "kr_gunmetal",  Layer = L, Position = new Vec3(bx, 0.55, 1.55), Radius = 0.12, Length = 1.95, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_chrome",    Layer = L, Position = new Vec3(bx, 0.55, 2.75), Radius = 0.08, Length = 0.65, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_cyan", Layer = L, Position = new Vec3(bx, 0.55, 3.12), Radius = 0.075, Length = 0.12, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        }
        g.Add(new PtElement { Name = "kirov_pd_muzzle_left",  Layer = L, Position = new Vec3(-0.28, 0.55, 3.22) });
        g.Add(new PtElement { Name = "kirov_pd_muzzle_right", Layer = L, Position = new Vec3( 0.28, 0.55, 3.22) });
        return g;
    }

    private static List<GeometryElement> BuildVlsPodHousing()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        // 24-seg Royal-Cobalt Armored Cylindrical 6-Cell Rotary VLS Missile Drum!
        g.Add(new CylElement { Material = "kr_gunmetal",    Layer = L, Position = new Vec3(0, 0.25, 0), Radius = 1.92, Length = 0.55, Segments = 24 });
        g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(0, 0.65, 0), Radius = 1.78, Length = 0.52, Segments = 24 });
        g.Add(new CylElement { Material = "kr_dark_steel",  Layer = L, Position = new Vec3(0, 0.86, 0), Radius = 1.52, Length = 0.16, Segments = 24 });

        // 6 recessed vertical launch silos with glowing orange-red missile warheads peeking out!
        for (int i = 0; i < 6; i++)
        {
            double ang = i * 60.0 * System.Math.PI / 180.0;
            double mx = System.Math.Cos(ang) * 0.92;
            double mz = System.Math.Sin(ang) * 0.92;
            g.Add(new CylElement { Material = "kr_gunmetal",    Layer = L, Position = new Vec3(mx, 0.96, mz), Radius = 0.34, Length = 0.18, Segments = 14 });
            g.Add(new CylElement { Material = "kr_missile_tip", Layer = L, Position = new Vec3(mx, 1.04, mz), Radius = 0.21, Length = 0.22, Segments = 12 });
            g.Add(new PtElement  { Name = $"kirov_vls_silo_{i + 1}", Layer = L, Position = new Vec3(mx, 1.15, mz) });
        }
        // Central rotary actuator hub
        g.Add(new CylElement { Material = "kr_copper", Layer = L, Position = new Vec3(0, 0.98, 0), Radius = 0.32, Length = 0.24, Segments = 14 });
        return g;
    }

    private static List<GeometryElement> BuildVlsPodLid()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        // Origin = aft hinge pin! Lid extends forward (+Z = 0 -> +3.56) so Rx = -62 swings cleanly open!
        g.Add(new BoxElement { Material = "kr_gunmetal",    Layer = L, Position = new Vec3(0, 0.05, 0.05), Size = new Vec3(1.65, 0.24, 0.32) });
        g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(0, 0.12, 1.78), Radius = 1.78, Length = 0.22, Segments = 24 });
        g.Add(new BoxElement { Material = "kr_armor_bronze",Layer = L, Position = new Vec3(0, 0.24, 1.78), Size = new Vec3(0.45, 0.10, 3.15) });
        g.Add(new BoxElement { Material = "kr_armor_bronze",Layer = L, Position = new Vec3(0, 0.24, 1.78), Size = new Vec3(3.15, 0.10, 0.45) });
        return g;
    }

    private static List<GeometryElement> BuildRadarYoke()
    {
        var g = new List<GeometryElement>();
        const string L = "kirov_head";
        // High-res rotating Twin-Horn Fire-Control Radar Yoke (upgrades handlebars 30031.DAT!)
        g.Add(new CylElement { Material = "kr_gunmetal", Layer = L, Position = new Vec3(0, 0.35, 0), Radius = 0.42, Length = 0.72, Segments = 16 });
        g.Add(new BoxElement { Material = "kr_gunmetal", Layer = L, Position = new Vec3(0, 0.82, 0), Size = new Vec3(3.80, 0.26, 0.34) });
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = L, Position = new Vec3(side * 1.95, 0.92, 0.38), Size = new Vec3(0.42, 0.56, 1.25), RotationDeg = new Vec3(0, side * -18, 0) });
            g.Add(new CylElement { Material = "kr_tan_alloy",   Layer = L, Position = new Vec3(side * 2.15, 0.92, 0.92), Radius = 0.46, Length = 0.16, Segments = 16, RotationDeg = new Vec3(90, side * -18, 0) });
            g.Add(new CylElement { Material = "kr_glow_cyan",   Layer = L, Position = new Vec3(side * 2.18, 0.92, 1.05), Radius = 0.14, Length = 0.16, Segments = 12, RotationDeg = new Vec3(90, side * -18, 0) });
        }
        g.Add(new BoxElement { Material = "kr_tan_alloy", Layer = L, Position = new Vec3(0, 1.06, -0.15), Size = new Vec3(1.45, 0.28, 0.55) });
        return g;
    }

    // =========================================================================
    // GEOMETRY HELPERS
    // =========================================================================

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

    private static void AddPipeSegment(List<GeometryElement> g, Vec3 a, Vec3 b, double radius, string mat, string layer, int segments = 12)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.02) return;
        Vec3 dir = delta / len;
        Vec3 refUp = System.Math.Abs(dir.Y) < 0.95 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 right = Vec3.Cross(refUp, dir).Normalized();
        Vec3 up = Vec3.Cross(dir, right).Normalized();
        // Cylinder local +Y aligns with dir -> map basis (right, dir, up) -> right-handed check: Cross(right, dir) = -up, so use (right, dir, -up) or ExtractEulerDeg(right, dir, Cross(right, dir))!
        Vec3 fwd = Vec3.Cross(right, dir).Normalized();
        Vec3 rot = ExtractEulerDeg(right, dir, fwd);
        g.Add(new CylElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Radius = radius, Length = len, Segments = segments, RotationDeg = rot });
    }

    private static Vec3 ExtractEulerDeg(Vec3 c0, Vec3 c1, Vec3 c2)
    {
        double sinY = System.Math.Clamp(-c0.Z, -1.0, 1.0);
        double ry = System.Math.Asin(sinY);
        double cosY = System.Math.Cos(ry);
        double rx, rz;
        if (System.Math.Abs(cosY) > 1e-6)
        {
            rx = System.Math.Atan2(c1.Z, c2.Z);
            rz = System.Math.Atan2(c0.Y, c0.X);
        }
        else
        {
            rz = 0.0;
            rx = System.Math.Atan2(-c2.Y, c1.Y);
        }
        const double r2d = 180.0 / System.Math.PI;
        return new Vec3(rx * r2d, ry * r2d, rz * r2d);
    }
}

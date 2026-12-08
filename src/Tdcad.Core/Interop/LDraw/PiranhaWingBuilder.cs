using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record PiranhaWingBuildReport(
    string LeftWingRetractedPath,
    string RightWingRetractedPath,
    string LeftWingExtendedPath,
    string RightWingExtendedPath,
    string GearExtendedSubmodelPath,
    string GearRetractedSubmodelPath,
    string TexturesDirectory,
    int LeftWingElements,
    int RightWingElements,
    int GearExtendedElements,
    int GearRetractedElements,
    int TextureFilesGenerated);

/// <summary>
/// Builds high-resolution, aerodynamic, zero-LEGO-brick forward-swept superiority fighter wings
/// and wing-mounted main landing gear sub-models for the F-16 Piranha Superiority Fighter in the
/// **Avenger Class Battlecruiser faction color scheme** (sage military green, olive-drab belly,
/// ochre-gold tactical stripes, dark gunmetal leading edges, zinc-chromate wheel-well interior).
///
/// Key architectural features:
///   - Root hinge pivot at local `(0, 0, 0)` so parent models (`Piranha.tdcad` attack `-30 deg` fold-down
///     vs. `Piranha_A.tdcad` landed parasol `0..+2 deg`) articulate cleanly via `ROT 0 0 angle` with zero offset drift!
///   - Multi-station 9-sample supercritical cambered NACA airfoil loft with aggressive forward sweep
///     and muscular `0.64 m` root thickness housing a REAL recessed internal landing-gear wheel well!
///   - Modular wing-mounted main landing gear emitted as standalone referenced sub-models in BOTH modes:
///       * `Piranha_WingGear_Extended.tdcad` (deployed telescoping chrome oleo strut, scissor torque links,
///         side/drag braces, hydraulic lines, taxi light, wide radial treaded tire + brake discs)
///       * `Piranha_WingGear_Retracted.tdcad` (compressed & rotated flat inside the wing root wheel well)
///   - Twin articulated clamshell wheel-well bay doors (`SUBMODEL wing_gear_door_fwd` / `wing_gear_door_aft`),
///     high-lift Fowler flap, outboard roll aileron, leading-edge slats, boundary-layer fence, dorsal louvers,
///     LAU-129 wingtip missile rails + port/starboard nav beacons, and mid-span Hound weapon pylons.
/// </summary>
public static class PiranhaWingBuilder
{
    public const string LeftWingRetractedFileName  = "Piranha_Wing_Left_Modernized.tdcad";
    public const string RightWingRetractedFileName = "Piranha_Wing_Right_Modernized.tdcad";
    public const string LeftWingExtendedFileName   = "Piranha_Wing_Left_GearDown.tdcad";
    public const string RightWingExtendedFileName  = "Piranha_Wing_Right_GearDown.tdcad";
    public const string GearExtendedFileName       = "Piranha_WingGear_Extended.tdcad";
    public const string GearRetractedFileName      = "Piranha_WingGear_Retracted.tdcad";

    // Root hinge world coordinates matching Piranha_Body flank symmetry (centerline X = +0.375)
    public static readonly Vec3 LeftWingRootWorldPos  = new( 1.5602, 0.8387, -6.7500);
    public static readonly Vec3 RightWingRootWorldPos = new(-0.8102, 0.8387, -6.7500);

    // Local coordinates of the gear trunnion & Hound weapon pylons (for side = +1 Left; negate X for Right)
    public static readonly Vec3 GearMountLocalLeft     = new(1.05,  0.03, -0.18);
    public static readonly Vec3 InboardPylonLocalLeft  = new(2.90, -0.44,  0.92);
    public static readonly Vec3 WingtipRailLocalLeft   = new(6.22, -0.02,  2.15);

    private readonly record struct AirfoilSample(double ChordFrac, double UpperFrac, double LowerFrac);
    private readonly record struct WingStation(double Span, double ZLead, double ZTrail, double Thickness, double U)
    {
        public double Chord => ZLead - ZTrail;
    }

    // Smooth 9-sample supercritical cambered fighter airfoil (thick armored belly near root, sleek camber)
    private static readonly AirfoilSample[] FighterAirfoil =
    [
        new(0.00, 0.00,  0.00),
        new(0.05, 0.28, -0.20),
        new(0.14, 0.45, -0.34),
        new(0.28, 0.54, -0.42),
        new(0.45, 0.55, -0.43),
        new(0.65, 0.44, -0.34),
        new(0.82, 0.26, -0.18),
        new(0.94, 0.10, -0.07),
        new(1.00, 0.00,  0.00)
    ];

    // Forward-swept 5-station planform (Root 0.00m -> Bay Shoulder 0.30..1.85m -> Mid-Crank 3.85m -> Tip 6.10m)
    private static readonly WingStation[] WingStations =
    [
        new(Span: 0.00, ZLead: 1.75, ZTrail: -1.75, Thickness: 0.64, U: 0.00), // 0: Root fold hinge
        new(Span: 0.30, ZLead: 1.79, ZTrail: -1.62, Thickness: 0.62, U: 0.05), // 1: Gear bay inboard wall
        new(Span: 1.85, ZLead: 2.02, ZTrail: -0.92, Thickness: 0.50, U: 0.30), // 2: Gear bay outboard wall
        new(Span: 3.85, ZLead: 2.44, ZTrail:  0.28, Thickness: 0.25, U: 0.63), // 3: Mid-wing crank
        new(Span: 6.10, ZLead: 2.86, ZTrail:  1.48, Thickness: 0.13, U: 1.00)  // 4: Supersonic wingtip
    ];

    // Wheel-well cutout spans Station 1..2 (Span 0.30..1.85m), Airfoil indices 3..5 (ChordFrac 0.28..0.65)
    // Keeping cutout within the thickest cambered core prevents any ceiling poke-through!
    private const int BayStationStart = 1;
    private const int BayStationEnd   = 2;
    private const int BayChordIdxStart = 3; // 0.28
    private const int BayChordIdxEnd   = 5; // 0.65

    public static PiranhaWingBuildReport BuildStandaloneWingsAndGear(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GeneratePiranhaWingTextures(texDir);

        string gearExtPath = Path.Combine(modelDirectory, GearExtendedFileName);
        string gearRetPath = Path.Combine(modelDirectory, GearRetractedFileName);
        var (gearExtSrc, gearExtCount) = GenerateWingGearTdcadSource(extended: true);
        var (gearRetSrc, gearRetCount) = GenerateWingGearTdcadSource(extended: false);
        File.WriteAllText(gearExtPath, gearExtSrc, Encoding.UTF8);
        File.WriteAllText(gearRetPath, gearRetSrc, Encoding.UTF8);

        string leftRetPath  = Path.Combine(modelDirectory, LeftWingRetractedFileName);
        string rightRetPath = Path.Combine(modelDirectory, RightWingRetractedFileName);
        string leftExtPath  = Path.Combine(modelDirectory, LeftWingExtendedFileName);
        string rightExtPath = Path.Combine(modelDirectory, RightWingExtendedFileName);

        var (leftRetSrc, leftCount)   = GenerateWingTdcadSource(isLeft: true,  gearExtended: false);
        var (rightRetSrc, rightCount) = GenerateWingTdcadSource(isLeft: false, gearExtended: false);
        var (leftExtSrc, _)           = GenerateWingTdcadSource(isLeft: true,  gearExtended: true);
        var (rightExtSrc, _)          = GenerateWingTdcadSource(isLeft: false, gearExtended: true);

        File.WriteAllText(leftRetPath,  leftRetSrc,  Encoding.UTF8);
        File.WriteAllText(rightRetPath, rightRetSrc, Encoding.UTF8);
        File.WriteAllText(leftExtPath,  leftExtSrc,  Encoding.UTF8);
        File.WriteAllText(rightExtPath, rightExtSrc, Encoding.UTF8);

        return new PiranhaWingBuildReport(
            LeftWingRetractedPath: leftRetPath,
            RightWingRetractedPath: rightRetPath,
            LeftWingExtendedPath: leftExtPath,
            RightWingExtendedPath: rightExtPath,
            GearExtendedSubmodelPath: gearExtPath,
            GearRetractedSubmodelPath: gearRetPath,
            TexturesDirectory: texDir,
            LeftWingElements: leftCount,
            RightWingElements: rightCount,
            GearExtendedElements: gearExtCount,
            GearRetractedElements: gearRetCount,
            TextureFilesGenerated: 4);
    }

    public static List<MaterialDef> BuildWingMaterials() =>
    [
        new() { Name = "pw_skin_sage",     Color = new Color4(0.96f, 0.98f, 0.96f, 1f), Roughness = 0.44f, Metallic = 0.56f, TexturePath = "textures/piranha_wing_skin_sage.png" },
        new() { Name = "pw_belly_olive",   Color = new Color4(0.95f, 0.97f, 0.95f, 1f), Roughness = 0.50f, Metallic = 0.52f, TexturePath = "textures/piranha_wing_belly_olive.png" },
        new() { Name = "pw_bay_primer",    Color = new Color4(0.96f, 0.96f, 0.92f, 1f), Roughness = 0.54f, Metallic = 0.35f, TexturePath = "textures/piranha_gear_bay_interior.png" },
        new() { Name = "pw_tire_rubber",   Color = new Color4(0.94f, 0.94f, 0.96f, 1f), Roughness = 0.84f, Metallic = 0.06f, TexturePath = "textures/piranha_tire_tread.png" },
        new() { Name = "pw_gunmetal",      Color = new Color4(0.24f, 0.27f, 0.30f, 1f), Roughness = 0.40f, Metallic = 0.82f },
        new() { Name = "pw_titanium",      Color = new Color4(0.50f, 0.54f, 0.58f, 1f), Roughness = 0.30f, Metallic = 0.88f },
        new() { Name = "pw_chrome",        Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.12f, Metallic = 0.96f },
        new() { Name = "pw_sage_solid",    Color = new Color4(0.55f, 0.63f, 0.55f, 1f), Roughness = 0.46f, Metallic = 0.52f },
        new() { Name = "pw_olive_solid",   Color = new Color4(0.34f, 0.41f, 0.31f, 1f), Roughness = 0.48f, Metallic = 0.50f },
        new() { Name = "pw_ochre_trim",    Color = new Color4(0.78f, 0.58f, 0.16f, 1f), Roughness = 0.38f, Metallic = 0.32f },
        new() { Name = "pw_copper",        Color = new Color4(0.68f, 0.42f, 0.24f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "pw_hydro_red",     Color = new Color4(0.76f, 0.20f, 0.16f, 1f), Roughness = 0.36f, Metallic = 0.45f },
        new() { Name = "pw_nav_red",       Color = new Color4(1.00f, 0.18f, 0.14f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "pw_nav_green",     Color = new Color4(0.16f, 1.00f, 0.38f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "pw_taxi_light",    Color = new Color4(1.00f, 0.96f, 0.84f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.8f },
        new() { Name = "pw_bay_lamp",      Color = new Color4(1.00f, 0.84f, 0.56f, 1f), Roughness = 0.18f, Metallic = 0.10f, Emissive = 2.4f }
    ];

    // =========================================================================
    // 1. STANDALONE WING-MOUNTED LANDING GEAR SUB-MODELS (EXTENDED & RETRACTED)
    // =========================================================================

    public static (string Source, int ElementCount) GenerateWingGearTdcadSource(bool extended)
    {
        var sb = new StringBuilder(16_384);
        int totalCount = 0;
        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            totalCount++;
        }

        const string L = "piranha_wing_gear";
        string modeLabel = extended ? "OPEN / EXTENDED (LANDED PARASOL STANCE)" : "CLOSED / RETRACTED (STOWED IN WING WHEEL WELL)";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# F-16 PIRANHA — WING-MOUNTED MAIN LANDING GEAR ({modeLabel})");
        sb.AppendLine("# Avenger-Faction Aerospace Telescoping Oleo Strut & Heavy Radial Aircraft Wheel");
        sb.AppendLine("# Local Origin (0,0,0) = Wing Root Wheel-Well Trunnion Pivot (+Z Forward, +Y Up)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildWingMaterials())
            Emit(mat);
        sb.AppendLine();
        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        var g = new List<GeometryElement>();

        if (extended)
        {
            // ---- DEPLOYED / EXTENDED TELESCOPING MAIN LANDING GEAR (~15% SHORTER FIGHTER STANCE) ----
            // Ground contact at Y_local = -3.16m -> World Y = -2.253m (dead-level with nose gear!)
            // 1. Forged Titanium Upper Trunnion Yoke & Twin Pivot Bearings (inside wheel well)
            g.Add(new CylElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, 0.00, 0.00), Radius = 0.115, Length = 0.68, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new BoxElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(-0.28, 0.04, 0.00), Size = new Vec3(0.12, 0.24, 0.26) });
            g.Add(new BoxElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3( 0.28, 0.04, 0.00), Size = new Vec3(0.12, 0.24, 0.26) });
            g.Add(new BoxElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(0, -0.14, 0.00), Size = new Vec3(0.32, 0.26, 0.30) });

            // 2. Heavy Armored Avenger-Olive Upper Shock Cylinder (Y = -0.18 -> -1.52, L = 1.34m)
            g.Add(new CylElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(0, -0.85, 0.00), Radius = 0.128, Length = 1.34, Segments = 20 });
            // Machined titanium reinforcing clamp collars + ochre service band
            foreach (double cy in new[] { -0.32, -0.86, -1.36, -1.52 })
                g.Add(new CylElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, cy, 0.00), Radius = 0.142, Length = 0.06, Segments = 20 });
            g.Add(new CylElement { Material = "pw_ochre_trim", Layer = L, Position = new Vec3(0, -0.58, 0.00), Radius = 0.132, Length = 0.11, Segments = 20 });

            // 3. Stepped Mid-Stage Telescoping Sleeve (Y = -1.52 -> -2.08, L = 0.56m)
            g.Add(new CylElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, -1.80, 0.00), Radius = 0.104, Length = 0.56, Segments = 20 });
            g.Add(new CylElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(0, -2.06, 0.00), Radius = 0.116, Length = 0.07, Segments = 20 });

            // 4. Polished Chrome Oleo Shock Piston (Y = -2.06 -> -2.74, L = 0.68m)
            g.Add(new CylElement { Material = "pw_chrome", Layer = L, Position = new Vec3(0, -2.40, 0.00), Radius = 0.082, Length = 0.68, Segments = 20 });

            // 5. Articulated Scissor Torque Links (aft side -Z, classic fighter oleo anti-shimmy detail!)
            g.Add(new BoxElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, -2.20, -0.15), Size = new Vec3(0.085, 0.060, 0.32), RotationDeg = new Vec3(-34, 0, 0) });
            g.Add(new BoxElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, -2.46, -0.15), Size = new Vec3(0.085, 0.060, 0.32), RotationDeg = new Vec3( 34, 0, 0) });
            g.Add(new CylElement { Material = "pw_chrome",   Layer = L, Position = new Vec3(0, -2.33, -0.28), Radius = 0.034, Length = 0.12, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });

            // 6. Folding Forward Drag Brace & Lateral A-Frame Stabilizer Struts scaled cleanly to new height
            g.Add(new CylElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, -0.46, 0.42), Radius = 0.048, Length = 1.22, Segments = 12, RotationDeg = new Vec3(34.5, 0, 0) });
            g.Add(new CylElement { Material = "pw_chrome",   Layer = L, Position = new Vec3(0, -0.22, 0.58), Radius = 0.032, Length = 0.52, Segments = 10, RotationDeg = new Vec3(34.5, 0, 0) });
            g.Add(new CylElement { Material = "pw_titanium", Layer = L, Position = new Vec3(0, -0.94, 0.12), Radius = 0.052, Length = 0.22, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3( 0.14, -0.45, -0.02), Radius = 0.040, Length = 0.94, Segments = 12, RotationDeg = new Vec3(0, 0, -17.4) });
            g.Add(new CylElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(-0.14, -0.45, -0.02), Radius = 0.040, Length = 0.94, Segments = 12, RotationDeg = new Vec3(0, 0,  17.4) });

            // 7. Hydraulic Brake Conduits & High-Intensity Forward LED Taxi Spotlight!
            g.Add(new CylElement { Material = "pw_hydro_red", Layer = L, Position = new Vec3(0.135, -1.20, -0.04), Radius = 0.014, Length = 1.92, Segments = 8 });
            g.Add(new CylElement { Material = "pw_copper",    Layer = L, Position = new Vec3(-0.135, -1.20, -0.04), Radius = 0.013, Length = 1.92, Segments = 8 });
            g.Add(new CylElement { Material = "pw_gunmetal",   Layer = L, Position = new Vec3(0, -1.22, 0.18), Radius = 0.088, Length = 0.12, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "pw_taxi_light", Layer = L, Position = new Vec3(0, -1.22, 0.24), Radius = 0.072, Length = 0.025, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

            // 8. Forged Wheel Fork, Multi-Disc Carbon Brakes & Heavy Radial Aircraft Tire (Axle at Y = -2.74, R = 0.42 -> Ground Y = -3.16m)
            g.Add(new BoxElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(0, -2.60, 0.00), Size = new Vec3(0.46, 0.14, 0.22) });
            g.Add(new BoxElement { Material = "pw_titanium", Layer = L, Position = new Vec3(-0.23, -2.68, 0.00), Size = new Vec3(0.08, 0.26, 0.18) });
            g.Add(new BoxElement { Material = "pw_titanium", Layer = L, Position = new Vec3( 0.23, -2.68, 0.00), Size = new Vec3(0.08, 0.26, 0.18) });
            g.Add(new CylElement { Material = "pw_chrome",   Layer = L, Position = new Vec3(0, -2.74, 0.00), Radius = 0.068, Length = 0.56, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

            g.Add(new CylElement { Material = "pw_tire_rubber", Layer = L, Position = new Vec3(0, -2.74, 0.00), Radius = 0.42, Length = 0.34, Segments = 28, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "pw_sage_solid",  Layer = L, Position = new Vec3(0, -2.74, 0.00), Radius = 0.22, Length = 0.36, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "pw_gunmetal",    Layer = L, Position = new Vec3(0, -2.74, 0.00), Radius = 0.14, Length = 0.38, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new BoxElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(0, -2.34, -0.32), Size = new Vec3(0.38, 0.04, 0.32), RotationDeg = new Vec3(-28, 0, 0) });

            g.Add(new PtElement { Name = "gear_contact_patch", Layer = L, Position = new Vec3(0, -3.16, 0.00) });
        }
        else
        {
            // ---- RETRACTED / STOWED MAIN LANDING GEAR (PACKED FLAT INSIDE WING WHEEL WELL) ----
            // Oleo compressed & swung forward +90 deg along +Z; tire rotated 90 deg flat so total height < 0.36m!
            // Fits completely inside wing bay cavity (Z_local: -0.32 -> +1.10, Y_local: -0.22 -> +0.20)
            g.Add(new CylElement { Material = "pw_titanium",    Layer = L, Position = new Vec3(0, 0.02, 0.00), Radius = 0.105, Length = 0.62, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(0, -0.02, 0.36), Radius = 0.115, Length = 0.72, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "pw_chrome",      Layer = L, Position = new Vec3(0, -0.02, 0.76), Radius = 0.075, Length = 0.24, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            // Tire rotated FLAT (parallel to wing chord plane, axis along Y) — only 0.30m thick!
            g.Add(new CylElement { Material = "pw_tire_rubber", Layer = L, Position = new Vec3(0, -0.04, 0.96), Radius = 0.42, Length = 0.30, Segments = 24 });
            g.Add(new CylElement { Material = "pw_sage_solid",  Layer = L, Position = new Vec3(0, -0.04, 0.96), Radius = 0.22, Length = 0.32, Segments = 18 });
            g.Add(new PtElement  { Name = "gear_stowed_center", Layer = L, Position = new Vec3(0, -0.04, 0.96) });
        }

        foreach (var el in g) Emit(el);
        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // 2. AERODYNAMIC FORWARD-SWEPT WING + WHEEL WELL + ARTICULATED DOORS/FLAPS
    // =========================================================================

    public static (string Source, int ElementCount) GenerateWingTdcadSource(bool isLeft, bool gearExtended)
    {
        var sb = new StringBuilder(65_536);
        int totalCount = 0;
        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            totalCount++;
        }

        double side = isLeft ? 1.0 : -1.0;
        string sideName = isLeft ? "LEFT (PORT)" : "RIGHT (STARBOARD)";
        string gearMode = gearExtended ? "GEAR OPEN / EXTENDED" : "GEAR CLOSED / RETRACTED";
        string L = isLeft ? "piranha_wing_left" : "piranha_wing_right";
        string LBay = "piranha_wing_gear_bay";
        string navMat = isLeft ? "pw_nav_red" : "pw_nav_green";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# F-16 PIRANHA SUPERIORITY FIGHTER — MODERNIZED {sideName} WING ({gearMode})");
        sb.AppendLine("# Avenger-Faction Forward-Swept Supercritical Cambered Airfoil + Wing Gear Bay");
        sb.AppendLine("# Local Origin (0,0,0) = Root Fold-Hinge Pivot | Attack: ROT 0 0 +/-30 | Landed: ROT 0 0 +/-2");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildWingMaterials())
            Emit(mat);
        sb.AppendLine();
        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = LBay, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // Compute exact wheel-well opening corners on the lower cambered airfoil skin!
        var stBayIn  = WingStations[BayStationStart]; // Span 0.30
        var stBayOut = WingStations[BayStationEnd];   // Span 1.85
        var afFwd    = FighterAirfoil[BayChordIdxStart]; // 0.28
        var afAft    = FighterAirfoil[BayChordIdxEnd];   // 0.82

        Vec3 bayInFwd  = EvalLower(stBayIn,  afFwd, side);
        Vec3 bayOutFwd = EvalLower(stBayOut, afFwd, side);
        Vec3 bayOutAft = EvalLower(stBayOut, afAft, side);
        Vec3 bayInAft  = EvalLower(stBayIn,  afAft, side);

        // Bay door hinge centers & dimensions (spanning inboard->outboard, split mid-chord into clamshell fwd/aft doors!)
        Vec3 bayMidIn  = (bayInFwd + bayInAft) * 0.5;
        Vec3 bayMidOut = (bayOutFwd + bayOutAft) * 0.5;
        Vec3 fwdHingeCenter = (bayInFwd + bayOutFwd) * 0.5;
        Vec3 aftHingeCenter = (bayInAft + bayOutAft) * 0.5;

        // -------------------------------------------------------------------------
        // A. ARTICULATED SUB-MODEL DEFINITIONS (BAY DOORS FOR ANIMATION / TOGGLE)
        // -------------------------------------------------------------------------
        // Forward Clamshell Wheel-Well Door (local origin at forward hinge edge)
        EmitDoorSubmodel(sb, "wing_gear_door_fwd", LBay,
            hingeA: bayInFwd  - fwdHingeCenter,
            hingeB: bayOutFwd - fwdHingeCenter,
            freeB:  bayMidOut - fwdHingeCenter,
            freeA:  bayMidIn  - fwdHingeCenter,
            side, ref totalCount);

        // Aft Clamshell Wheel-Well Door (local origin at aft hinge edge)
        EmitDoorSubmodel(sb, "wing_gear_door_aft", LBay,
            hingeA: bayInAft  - aftHingeCenter,
            hingeB: bayOutAft - aftHingeCenter,
            freeB:  bayMidOut - aftHingeCenter,
            freeA:  bayMidIn  - aftHingeCenter,
            side, ref totalCount);

        var geom = new List<GeometryElement>();

        // -------------------------------------------------------------------------
        // B. LOFTED 5-STATION FORWARD-SWEPT CAMBERED AIRFOIL WING SKIN
        //    (With Real Recessed Wheel-Well Cutout on Lower Skin between Station 1 & 2!)
        // -------------------------------------------------------------------------
        for (int s = 0; s < WingStations.Length - 1; s++)
        {
            var a = WingStations[s];
            var b = WingStations[s + 1];
            bool isBaySpan = (s == BayStationStart);

            for (int i = 0; i < FighterAirfoil.Length - 1; i++)
            {
                var p0 = FighterAirfoil[i];
                var p1 = FighterAirfoil[i + 1];

                // OpenGL V=1 at Leading Edge (ChordFrac=0), V=0 at Trailing Edge (ChordFrac=1)
                double v0 = 1.0 - p0.ChordFrac;
                double v1 = 1.0 - p1.ChordFrac;

                // UPPER DORSAL SKIN (Avenger sage military-green with squadron stripes & rivets!)
                AddOrientedQuad(
                    geom, "pw_skin_sage", L, side, isUpper: true,
                    a0: EvalUpper(a, p0, side), b0: EvalUpper(b, p0, side),
                    b1: EvalUpper(b, p1, side), a1: EvalUpper(a, p1, side),
                    ua0: new(a.U, v0), ub0: new(b.U, v0), ub1: new(b.U, v1), ua1: new(a.U, v1));

                // LOWER VENTRAL SKIN (Avenger olive-drab belly; omit wheel-well cutout so cavity is truly open!)
                bool inBayCutout = isBaySpan && i >= BayChordIdxStart && i < BayChordIdxEnd;
                if (!inBayCutout)
                {
                    AddOrientedQuad(
                        geom, "pw_belly_olive", L, side, isUpper: false,
                        a0: EvalLower(a, p0, side), b0: EvalLower(b, p0, side),
                        b1: EvalLower(b, p1, side), a1: EvalLower(a, p1, side),
                        ua0: new(a.U, v0), ub0: new(b.U, v0), ub1: new(b.U, v1), ua1: new(a.U, v1));
                }
            }
        }

        // Seal Wing Root & Wingtip End-Caps watertight
        EmitAirfoilCap(geom, WingStations[0],  side, isTip: false, "pw_gunmetal", L);
        EmitAirfoilCap(geom, WingStations[^1], side, isTip: true,  "pw_gunmetal", L);

        // -------------------------------------------------------------------------
        // C. REAL RECESSED INTERNAL LANDING-GEAR WHEEL WELL (ZINC-CHROMATE PRIMER)
        // -------------------------------------------------------------------------
        // Sloped ceiling strictly underneath the upper cambered airfoil skin (zero dorsal poke-through!)
        Vec3 cInFwd  = new(bayInFwd.X,  EvalUpper(stBayIn,  afFwd, side).Y - 0.11, bayInFwd.Z);
        Vec3 cOutFwd = new(bayOutFwd.X, EvalUpper(stBayOut, afFwd, side).Y - 0.10, bayOutFwd.Z);
        Vec3 cOutAft = new(bayOutAft.X, EvalUpper(stBayOut, afAft, side).Y - 0.09, bayOutAft.Z);
        Vec3 cInAft  = new(bayInAft.X,  EvalUpper(stBayIn,  afAft, side).Y - 0.10, bayInAft.Z);

        // Ceiling facing DOWN (-Y into open bay)
        AddOrientedQuad(geom, "pw_bay_primer", LBay, side, isUpper: false,
            a0: cInFwd, b0: cOutFwd, b1: cOutAft, a1: cInAft,
            ua0: new(0, 1), ub0: new(1, 1), ub1: new(1, 0), ua1: new(0, 0));

        // 4 Perimeter Structural Bulkheads facing INWARD into the wheel well
        AddWallQuad(geom, "pw_bay_primer", LBay, bayInFwd,  bayOutFwd, cOutFwd, cInFwd,  flip: side < 0); // Forward bulkhead (normal -Z)
        AddWallQuad(geom, "pw_bay_primer", LBay, bayOutAft, bayInAft,  cInAft,  cOutAft, flip: side < 0); // Aft bulkhead (normal +Z)
        AddWallQuad(geom, "pw_bay_primer", LBay, bayInAft,  bayInFwd,  cInFwd,  cInAft,  flip: side < 0); // Inboard bulkhead (normal +X*side)
        AddWallQuad(geom, "pw_bay_primer", LBay, bayOutFwd, bayOutAft, cOutAft, cOutFwd, flip: side < 0); // Outboard bulkhead (normal -X*side)

        // Internal wheel-well hydraulic hardware, ribs, canisters & warm service lamp (safely below ceiling!)
        double bayMidX = side * 1.075;
        geom.Add(new CylElement { Material = "pw_hydro_red",  Layer = LBay, Position = new Vec3(side * 0.56, 0.08, 0.56), Radius = 0.048, Length = 0.38, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        geom.Add(new CylElement { Material = "pw_ochre_trim", Layer = LBay, Position = new Vec3(side * 1.54, 0.06, 0.58), Radius = 0.052, Length = 0.32, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new CylElement { Material = "pw_copper",     Layer = LBay, Position = new Vec3(bayMidX, 0.11, 0.72), Radius = 0.016, Length = 1.34, Segments = 8, RotationDeg = new Vec3(0, 0, 90) });
        geom.Add(new BoxElement { Material = "pw_bay_lamp",   Layer = LBay, Position = new Vec3(bayMidX, 0.10, -0.05), Size = new Vec3(0.28, 0.022, 0.09) });

        // Titanium piano-hinge knuckles along forward & aft bay door seams
        foreach (double hx in new[] { 0.52, 1.08, 1.62 })
        {
            double t = (hx - stBayIn.Span) / (stBayOut.Span - stBayIn.Span);
            Vec3 pf = bayInFwd + (bayOutFwd - bayInFwd) * t;
            Vec3 pa = bayInAft + (bayOutAft - bayInAft) * t;
            geom.Add(new CylElement { Material = "pw_titanium", Layer = LBay, Position = pf, Radius = 0.024, Length = 0.14, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
            geom.Add(new CylElement { Material = "pw_titanium", Layer = LBay, Position = pa, Radius = 0.024, Length = 0.14, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        }

        // -------------------------------------------------------------------------
        // D. HEAVY ROOT FOLD-DOWN HINGE KNUCKLES, LERX STRAKE & AERODYNAMIC GREEBLING
        // -------------------------------------------------------------------------
        // 4 Heavy Titanium Fold-Hinge Barrels along root X = 0.00 (visible mechanical fold-down attack hinge!)
        foreach (double hz in new[] { -1.25, -0.45, 0.35, 1.15 })
        {
            geom.Add(new CylElement { Material = "pw_titanium", Layer = L, Position = new Vec3(side * 0.03, 0.04, hz), Radius = 0.11, Length = 0.34, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            geom.Add(new CylElement { Material = "pw_chrome",   Layer = L, Position = new Vec3(side * 0.02, 0.04, hz), Radius = 0.065, Length = 0.44, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Dorsal armored wing-fold hydraulic actuator blister housing near root
        geom.Add(new BoxElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(side * 0.36, 0.31, -0.10), Size = new Vec3(0.46, 0.14, 1.65) });
        geom.Add(new WedgeElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(side * 0.36, 0.31, 0.94), Size = new Vec3(0.46, 0.14, 0.44) });
        geom.Add(new WedgeElement { Material = "pw_gunmetal",    Layer = L, Position = new Vec3(side * 0.36, 0.31, -1.14), Size = new Vec3(0.46, 0.14, 0.44), RotationDeg = new Vec3(0, 180, 0) });

        // Sleek Forward Leading-Edge Root Extension (LERX) blending smoothly into fuselage flank
        Vec3 lerxRootFwd = new(side * 0.02, 0.02, 2.55);
        Vec3 lerxRootAft = new(side * 0.02, 0.02, 1.72);
        Vec3 lerxOut     = new(side * 0.92, 0.02, 1.87);
        Vec3 lerxMid     = new(side * 0.34, 0.02, 2.26);
        Vec3 lerxUp      = new(0, 0.09, 0);
        AddOrientedQuad(geom, "pw_skin_sage",   L, side, isUpper: true,  lerxRootFwd + lerxUp, lerxMid + lerxUp, lerxOut + lerxUp, lerxRootAft + lerxUp, new(0, 1), new(0.1, 1), new(0.2, 0.8), new(0, 0.8));
        AddOrientedQuad(geom, "pw_belly_olive", L, side, isUpper: false, lerxRootFwd - lerxUp, lerxMid - lerxUp, lerxOut - lerxUp, lerxRootAft - lerxUp, new(0, 1), new(0.1, 1), new(0.2, 0.8), new(0, 0.8));
        AddWallQuad(geom, "pw_gunmetal", L, lerxRootFwd - lerxUp, lerxMid - lerxUp, lerxMid + lerxUp, lerxRootFwd + lerxUp, flip: side < 0);
        AddWallQuad(geom, "pw_gunmetal", L, lerxMid - lerxUp, lerxOut - lerxUp, lerxOut + lerxUp, lerxMid + lerxUp, flip: side < 0);

        // Classic Forward-Swept Supersonic Boundary-Layer Wing Fence (prevents spanwise inboard stall!)
        double fenceSpan = 2.18;
        var stFence = SampleWingStation(fenceSpan);
        double fenceLen = stFence.Chord * 0.72;
        double fenceZ = stFence.ZLead - stFence.Chord * 0.46;
        geom.Add(new BoxElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(side * fenceSpan, stFence.Thickness * 0.56, fenceZ), Size = new Vec3(0.032, 0.14, fenceLen) });
        geom.Add(new BoxElement { Material = "pw_ochre_trim", Layer = L, Position = new Vec3(side * fenceSpan, stFence.Thickness * 0.56 + 0.075, fenceZ), Size = new Vec3(0.036, 0.022, fenceLen * 0.92) });

        // Dorsal Machined Bleed-Air Louver Vents swept parallel to wing chord lines!
        for (int v = 0; v < 2; v++)
        {
            double vSpan = 2.65 + v * 0.92;
            var stV = SampleWingStation(vSpan);
            double vZ = stV.ZTrail + stV.Chord * 0.38;
            double vY = stV.Thickness * 0.45;
            double sweepYaw = -22.0 * side;
            geom.Add(new BoxElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(side * vSpan, vY, vZ), Size = new Vec3(0.68, 0.036, 0.30), RotationDeg = new Vec3(0, sweepYaw, 0) });
            for (int slat = -2; slat <= 2; slat++)
                geom.Add(new BoxElement { Material = "pw_titanium", Layer = L, Position = new Vec3(side * vSpan, vY + 0.020, vZ + slat * 0.050), Size = new Vec3(0.60, 0.015, 0.024), RotationDeg = new Vec3(18, sweepYaw, 0) });
        }

        // Articulated Trailing-Edge Fowler Flap (inboard 2.00..3.85m) & Roll Aileron (outboard 3.95..5.95m)
        double flapDefl = gearExtended ? -24.0 : 0.0; // Droop down 24 deg for landing!
        double ailDefl  = gearExtended ? -8.0  : 0.0;
        EmitControlSurfaceBlade(geom, 2.00, 3.82, chordFrac: 0.22, deflectionDeg: flapDefl, isLeadingEdge: false, side, "pw_olive_solid", L);
        EmitControlSurfaceBlade(geom, 3.92, 5.95, chordFrac: 0.20, deflectionDeg: ailDefl,  isLeadingEdge: false, side, "pw_sage_solid",  L);
        // Leading-Edge Maneuvering Slats (2.10..5.85m, sleek flush lip in flight, drooped 14 deg for landing!)
        EmitControlSurfaceBlade(geom, 2.10, 5.85, chordFrac: 0.09, deflectionDeg: gearExtended ? 14.0 : 0.0, isLeadingEdge: true, side, "pw_gunmetal", L);

        // 3 Streamlined Under-Wing Flap-Track Actuator Canoe Fairings (signature fighter wing greebling!)
        foreach (double fSpan in new[] { 2.35, 3.60, 4.95 })
        {
            var stF = SampleWingStation(fSpan);
            double fY = -stF.Thickness * 0.44 - 0.05;
            double fZ = stF.ZTrail + 0.12;
            geom.Add(new BoxElement { Material = "pw_gunmetal", Layer = L, Position = new Vec3(side * fSpan, fY, fZ), Size = new Vec3(0.085, 0.11, 0.72) });
            geom.Add(new WedgeElement { Material = "pw_titanium", Layer = L, Position = new Vec3(side * fSpan, fY, fZ - 0.48), Size = new Vec3(0.085, 0.11, 0.24), RotationDeg = new Vec3(0, 180, 0) });
            // Trailing static discharge wick
            geom.Add(new CylElement { Material = "pw_chrome", Layer = L, Position = new Vec3(side * fSpan, 0.00, stF.ZTrail - 0.14), Radius = 0.008, Length = 0.26, Segments = 6, RotationDeg = new Vec3(90, 0, 0) });
        }

        // -------------------------------------------------------------------------
        // E. MID-SPAN HOUND MISSILE PYLON & WINGTIP LAU-129 RAIL + NAV BEACON
        // -------------------------------------------------------------------------
        // 1. Mid-Span Swept Under-Wing Ordnance Pylon (at span = 2.90m, well outboard of gear bay!)
        var stPyl = SampleWingStation(InboardPylonLocalLeft.X);
        double pylTopY = -stPyl.Thickness * 0.36;
        double pylH = System.Math.Max(0.24, pylTopY - (InboardPylonLocalLeft.Y + 0.14));
        double pylMidY = InboardPylonLocalLeft.Y + 0.14 + pylH * 0.5;
        geom.Add(new BoxElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(side * InboardPylonLocalLeft.X, pylMidY, InboardPylonLocalLeft.Z + 0.08), Size = new Vec3(0.11, pylH, 1.48) });
        geom.Add(new WedgeElement { Material = "pw_gunmetal",  Layer = L, Position = new Vec3(side * InboardPylonLocalLeft.X, pylMidY, InboardPylonLocalLeft.Z + 1.00), Size = new Vec3(0.11, pylH, 0.36) });
        geom.Add(new BoxElement { Material = "pw_titanium",    Layer = L, Position = new Vec3(side * InboardPylonLocalLeft.X, InboardPylonLocalLeft.Y + 0.15, InboardPylonLocalLeft.Z), Size = new Vec3(0.14, 0.06, 1.72) });
        geom.Add(new PtElement  { Name = "mount_hound_inboard", Layer = L, Position = new Vec3(side * InboardPylonLocalLeft.X, InboardPylonLocalLeft.Y, InboardPylonLocalLeft.Z) });

        // 2. Wingtip Supersonic LAU-129 Missile Launcher Rail, ECM Cap & Aviation Navigation Light!
        double tipX = side * 6.14;
        geom.Add(new BoxElement { Material = "pw_gunmetal",   Layer = L, Position = new Vec3(tipX, 0.00, 2.18), Size = new Vec3(0.12, 0.14, 1.82) });
        geom.Add(new BoxElement { Material = "pw_titanium",   Layer = L, Position = new Vec3(side * 6.21, 0.00, 2.15), Size = new Vec3(0.05, 0.09, 1.96) });
        geom.Add(new WedgeElement { Material = "pw_olive_solid", Layer = L, Position = new Vec3(tipX, 0.00, 3.24), Size = new Vec3(0.12, 0.13, 0.30) });
        // Forward-facing Port RED / Starboard GREEN aviation nav beacon + rear white strobe
        geom.Add(new BoxElement { Material = navMat,          Layer = L, Position = new Vec3(side * 6.18, 0.02, 2.98), Size = new Vec3(0.06, 0.06, 0.16) });
        geom.Add(new BoxElement { Material = "pw_taxi_light", Layer = L, Position = new Vec3(tipX, 0.01, 1.24), Size = new Vec3(0.05, 0.05, 0.07) });
        geom.Add(new PtElement  { Name = "mount_hound_wingtip", Layer = L, Position = new Vec3(side * WingtipRailLocalLeft.X, WingtipRailLocalLeft.Y, WingtipRailLocalLeft.Z) });

        foreach (var el in geom) Emit(el);
        sb.AppendLine();

        // -------------------------------------------------------------------------
        // F. INSTANTIATE ARTICULATED WHEEL-WELL BAY DOORS & WING-MOUNTED GEAR REF!
        // -------------------------------------------------------------------------
        // Bay door rotation around X axis: 0 deg = closed flush, open swings DOWNWARD (-Y)!
        // (Right-hand rule around +X: -88 deg swings -Z door panel DOWN; +84 deg swings +Z door panel DOWN!)
        double fwdDoorAngle = gearExtended ? -88.0 : 0.0;
        double aftDoorAngle = gearExtended ?  84.0 : 0.0;

        Emit(new RefElement { Target = "#wing_gear_door_fwd", Position = fwdHingeCenter, RotationDeg = new Vec3(fwdDoorAngle, 0, 0), Layer = LBay });
        Emit(new RefElement { Target = "#wing_gear_door_aft", Position = aftHingeCenter, RotationDeg = new Vec3(aftDoorAngle, 0, 0), Layer = LBay });

        // Reference the standalone Wing-Mounted Landing Gear sub-model (Extended or Retracted!)
        string gearFile = gearExtended ? GearExtendedFileName : GearRetractedFileName;
        Emit(new RefElement
        {
            Target = gearFile,
            Position = new Vec3(side * GearMountLocalLeft.X, GearMountLocalLeft.Y, GearMountLocalLeft.Z),
            RotationDeg = Vec3.Zero,
            Layer = LBay
        });

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // GEOMETRY & LOFTING HELPERS
    // =========================================================================

    private static Vec3 EvalUpper(WingStation st, AirfoilSample af, double side) =>
        new(side * st.Span, st.Thickness * af.UpperFrac, st.ZLead - st.Chord * af.ChordFrac);

    private static Vec3 EvalLower(WingStation st, AirfoilSample af, double side) =>
        new(side * st.Span, st.Thickness * af.LowerFrac, st.ZLead - st.Chord * af.ChordFrac);

    private static WingStation SampleWingStation(double span)
    {
        span = System.Math.Clamp(span, WingStations[0].Span, WingStations[^1].Span);
        for (int i = 0; i < WingStations.Length - 1; i++)
        {
            var a = WingStations[i];
            var b = WingStations[i + 1];
            if (span <= b.Span || i == WingStations.Length - 2)
            {
                double t = (span - a.Span) / System.Math.Max(1e-6, b.Span - a.Span);
                return new WingStation(
                    Span: span,
                    ZLead: a.ZLead + (b.ZLead - a.ZLead) * t,
                    ZTrail: a.ZTrail + (b.ZTrail - a.ZTrail) * t,
                    Thickness: a.Thickness + (b.Thickness - a.Thickness) * t,
                    U: a.U + (b.U - a.U) * t);
            }
        }
        return WingStations[^1];
    }

    private static void AddOrientedQuad(
        List<GeometryElement> g, string material, string layer, double side, bool isUpper,
        Vec3 a0, Vec3 b0, Vec3 b1, Vec3 a1,
        Vec2 ua0, Vec2 ub0, Vec2 ub1, Vec2 ua1)
    {
        // For side > 0 (Left, +X): (a0, b0, b1, a1) has normal (+X) x (-Z) = +Y (upper outward!)
        bool flip = isUpper ? (side < 0) : (side > 0);
        g.Add(new QuadElement
        {
            Material = material, Layer = layer,
            P1 = a0, P2 = flip ? a1 : b0, P3 = b1, P4 = flip ? b0 : a1,
            HasExplicitUv = true,
            Uv1 = ua0, Uv2 = flip ? ua1 : ub0, Uv3 = ub1, Uv4 = flip ? ub0 : ua1
        });
    }

    private static void AddWallQuad(List<GeometryElement> g, string material, string layer,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4, bool flip)
    {
        g.Add(new QuadElement
        {
            Material = material, Layer = layer,
            P1 = p1, P2 = flip ? p4 : p2, P3 = p3, P4 = flip ? p2 : p4,
            HasExplicitUv = true,
            Uv1 = new(0, 0), Uv2 = flip ? new(0, 1) : new(1, 0), Uv3 = new(1, 1), Uv4 = flip ? new(1, 0) : new(0, 1)
        });
    }

    private static void EmitAirfoilCap(List<GeometryElement> g, WingStation st, double side, bool isTip, string material, string layer)
    {
        // Normal must point outward: (+X*side) at tip, (-X*side) at root
        bool flip = isTip ? (side < 0) : (side > 0);
        for (int i = 0; i < FighterAirfoil.Length - 1; i++)
        {
            Vec3 u0 = EvalUpper(st, FighterAirfoil[i], side);
            Vec3 u1 = EvalUpper(st, FighterAirfoil[i + 1], side);
            Vec3 l1 = EvalLower(st, FighterAirfoil[i + 1], side);
            Vec3 l0 = EvalLower(st, FighterAirfoil[i], side);
            // cross(u1 - u0, l0 - u0) = (-Z) x (-Y) = +X!
            AddWallQuad(g, material, layer, u0, u1, l1, l0, flip);
        }
    }

    private static void EmitControlSurfaceBlade(
        List<GeometryElement> g, double spanStart, double spanEnd, double chordFrac, double deflectionDeg,
        bool isLeadingEdge, double side, string material, string layer)
    {
        var a = SampleWingStation(spanStart);
        var b = SampleWingStation(spanEnd);
        double rad = deflectionDeg * (System.Math.PI / 180.0);
        double cosD = System.Math.Cos(rad);
        double sinD = System.Math.Sin(rad);

        double cA = a.Chord * chordFrac;
        double cB = b.Chord * chordFrac;
        double dirZ = isLeadingEdge ? 1.0 : -1.0;

        Vec3 hA = new(side * a.Span, 0.0, isLeadingEdge ? a.ZLead - cA * 0.35 : a.ZTrail + cA * 0.25);
        Vec3 hB = new(side * b.Span, 0.0, isLeadingEdge ? b.ZLead - cB * 0.35 : b.ZTrail + cB * 0.25);
        Vec3 eA = hA + new Vec3(0, cA * sinD, dirZ * cA * cosD);
        Vec3 eB = hB + new Vec3(0, cB * sinD, dirZ * cB * cosD);

        Vec3 thA = new(0, a.Thickness * 0.10, 0);
        Vec3 thB = new(0, b.Thickness * 0.10, 0);
        Vec3 edgeTh = new(0, 0.012, 0);

        Vec3 fA = isLeadingEdge ? eA : hA;
        Vec3 fB = isLeadingEdge ? eB : hB;
        Vec3 rA = isLeadingEdge ? hA : eA;
        Vec3 rB = isLeadingEdge ? hB : eB;
        Vec3 fThA = isLeadingEdge ? edgeTh : thA;
        Vec3 fThB = isLeadingEdge ? edgeTh : thB;
        Vec3 rThA = isLeadingEdge ? thA : edgeTh;
        Vec3 rThB = isLeadingEdge ? thB : edgeTh;

        AddOrientedQuad(g, material, layer, side, isUpper: true,  fA + fThA, fB + fThB, rB + rThB, rA + rThA, new(0, 1), new(1, 1), new(1, 0), new(0, 0));
        AddOrientedQuad(g, "pw_belly_olive", layer, side, isUpper: false, fA - fThA, fB - fThB, rB - rThB, rA - rThA, new(0, 1), new(1, 1), new(1, 0), new(0, 0));
        AddWallQuad(g, "pw_gunmetal", layer, fA - fThA, fB - fThB, fB + fThB, fA + fThA, flip: side < 0);
        AddWallQuad(g, "pw_gunmetal", layer, rB - rThB, rA - rThA, rA + rThA, rB + rThB, flip: side < 0);
        AddWallQuad(g, "pw_gunmetal", layer, fA + fThA, rA + rThA, rA - rThA, fA - fThA, flip: side > 0);
        AddWallQuad(g, "pw_gunmetal", layer, fB + fThB, rB + rThB, rB - rThB, fB - fThB, flip: side < 0);
    }

    private static void EmitDoorSubmodel(
        StringBuilder sb, string name, string layer,
        Vec3 hingeA, Vec3 hingeB, Vec3 freeB, Vec3 freeA,
        double side, ref int totalCount)
    {
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = name }));
        var g = new List<GeometryElement>();
        Vec3 thick = new(0, 0.036, 0);

        // Determine forward vs aft edge order so outward normals always face correctly
        bool hingeIsFwd = hingeA.Z > freeA.Z;
        Vec3 fIn  = hingeIsFwd ? hingeA : freeA;
        Vec3 fOut = hingeIsFwd ? hingeB : freeB;
        Vec3 aOut = hingeIsFwd ? freeB  : hingeB;
        Vec3 aIn  = hingeIsFwd ? freeA  : hingeA;

        // Outer olive-drab aerodynamic door skin (facing DOWN -Y when closed)
        AddOrientedQuad(g, "pw_belly_olive", layer, side, isUpper: false, fIn, fOut, aOut, aIn, new(0, 1), new(1, 1), new(1, 0), new(0, 0));
        // Inner zinc-chromate structural ribbed door face (facing UP +Y when closed, visible when doors swing open!)
        AddOrientedQuad(g, "pw_bay_primer", layer, side, isUpper: true, fIn + thick, fOut + thick, aOut + thick, aIn + thick, new(0, 1), new(1, 1), new(1, 0), new(0, 0));
        // 4 Beveled Gunmetal Edge Walls sealing the door watertight
        AddWallQuad(g, "pw_gunmetal", layer, fIn,  fOut, fOut + thick, fIn  + thick, flip: side < 0);
        AddWallQuad(g, "pw_gunmetal", layer, aOut, aIn,  aIn  + thick, aOut + thick, flip: side < 0);
        AddWallQuad(g, "pw_gunmetal", layer, aIn,  fIn,  fIn  + thick, aIn  + thick, flip: side < 0);
        AddWallQuad(g, "pw_gunmetal", layer, fOut, aOut, aOut + thick, fOut + thick, flip: side < 0);

        // Structural reinforcement stiffener ribs on the inner door face
        Vec3 midCenter = (fIn + fOut + aOut + aIn) * 0.25 + new Vec3(0, 0.048, 0);
        g.Add(new BoxElement { Material = "pw_titanium", Layer = layer, Position = midCenter, Size = new Vec3(1.25, 0.024, 0.055) });
        g.Add(new BoxElement { Material = "pw_ochre_trim", Layer = layer, Position = midCenter + new Vec3(0, 0.004, hingeIsFwd ? -0.26 : 0.26), Size = new Vec3(1.10, 0.018, 0.04) });

        foreach (var el in g)
        {
            sb.AppendLine("  " + TdcadSerializer.SerializeElement(el));
            totalCount++;
        }
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();
    }
}

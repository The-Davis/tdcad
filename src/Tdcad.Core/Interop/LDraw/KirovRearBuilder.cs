using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record KirovRearBuildReport(
    string RearSkeletonSubmodelPath,
    string RearSubmodelPath,
    string TexturesDirectory,
    int RearSkeletonElements,
    int RearElements,
    int ArticulatedTurretCount,
    int MainEngineNozzleCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the final Stage 5 high-resolution, zero-stud, animation-ready modernized aft propulsion &amp;
/// citadel core sub-models for the Kirov Class Destroyer:
///   1. `Kirov_rearskeleton_Modernized.tdcad` — Hexagonal armored reactor core, equatorial mid-belt armor
///      &amp; 3D louvers, twin outboard ring-sensor loops, twin massive forward-firing flank axial particle-lance
///      nacelles, 4-nozzle plasma-fusion stern engine cluster, dual curved exhaust manifolds &amp; stern PD tail turret.
///   2. `Kirov_rear_Modernized.tdcad` — Flared armored mid-aft hull transition neck, twin forward dorsal
///      cobalt VLS drums, fleet CIC command bridge superstructure with glowing viewport, rotating radar array,
///      comms mast, 2x articulated dorsal-aft PD turrets, PLUS all 7 modular `REF` links to the modernized aft sub-models.
/// </summary>
public static class KirovRearBuilder
{
    public const string RearSkeletonFileName = "Kirov_rearskeleton_Modernized.tdcad";
    public const string RearFileName         = "Kirov_rear_Modernized.tdcad";

    private const double RearCX = -2.0; // Exact Kirov_rear.ldr symmetry centerline

    public static KirovRearBuildReport BuildStandaloneRear(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateKirovTextures(texDir);

        string outSkel = Path.Combine(modelDirectory, RearSkeletonFileName);
        string outRear = Path.Combine(modelDirectory, RearFileName);

        var (srcSkel, cntSkel) = GenerateRearSkeletonSource();
        var (srcRear, cntRear) = GenerateRearSource();

        File.WriteAllText(outSkel, srcSkel, Encoding.UTF8);
        File.WriteAllText(outRear, srcRear, Encoding.UTF8);

        return new KirovRearBuildReport(
            RearSkeletonSubmodelPath: outSkel,
            RearSubmodelPath: outRear,
            TexturesDirectory: texDir,
            RearSkeletonElements: cntSkel,
            RearElements: cntRear,
            ArticulatedTurretCount: 3, // 1 stern PD tail turret + 2 mid-aft dorsal flank PD turrets
            MainEngineNozzleCount: 4,  // 2 massive central main fusion bells + 2 flanking auxiliary drive nozzles
            TextureFilesGenerated: 12);
    }

    public static List<MaterialDef> BuildKirovRearMaterials()
    {
        var mats = KirovSideDeckBuilder.BuildKirovSideDeckMaterials();
        mats.Add(new MaterialDef
        {
            Name = "kr_reactor_bulkhead",
            Color = new Color4(0.95f, 0.94f, 0.94f, 1f),
            Roughness = 0.46f,
            Metallic = 0.78f,
            TexturePath = "textures/kirov_reactor_bulkhead.png",
            Tile = new Vec2(1, 1)
        });
        mats.Add(new MaterialDef
        {
            Name = "kr_engine_plasma",
            Color = new Color4(1.00f, 1.00f, 1.00f, 1f),
            Roughness = 0.12f,
            Metallic = 0.10f,
            Emissive = 4.2f,
            TexturePath = "textures/kirov_engine_plasma.png",
            Tile = new Vec2(1, 1)
        });
        return mats;
    }

    // =========================================================================
    // PART A: KIROV_REARSKELETON_MODERNIZED.TDCAD
    // =========================================================================

    public static (string Source, int ElementCount) GenerateRearSkeletonSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        const string L = "kirov_rearskeleton";
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# KIROV CLASS DESTROYER — MODERNIZED AFT HEXAGONAL REACTOR CORE & STERN DRIVE");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Kirov_rearskeleton.ldr");
        sb.AppendLine("# Placed in Kirov_rear_Modernized.tdcad at POS -2 -0.8 -6.5");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION, ENGINE VFX & WEAPON RIGGING GUIDE:");
        sb.AppendLine("#   1. Stern Main & Auxiliary Fusion Propulsion Cluster (4 nozzles):");
        sb.AppendLine("#      - Thrust Plumes: PT kirov_engine_main_upper, PT kirov_engine_main_lower,");
        sb.AppendLine("#                       PT kirov_engine_aux_port, PT kirov_engine_aux_stbd");
        sb.AppendLine("#   2. Twin Forward-Firing Heavy Flank Axial Particle Lances:");
        sb.AppendLine("#      - VFX: PT kirov_flank_lance_port & PT kirov_flank_lance_stbd");
        sb.AppendLine("#   3. Stern Defensive 2-Axis Rear Point-Defense Tail Turret:");
        sb.AppendLine("#      - Yaw/Pitch: #kirov_stern_pd_head & #kirov_stern_pd_barrels");
        sb.AppendLine("#      - VFX: PT kirov_stern_pd_muzzle_left & PT kirov_stern_pd_muzzle_right");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovRearMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // Stern PD tail turret sub-models
        sb.AppendLine("# --- Stern Defensive 2-Axis Point-Defense Tail Turret Head ---");
        Emit(new SubmodelBegin { Name = "kirov_stern_pd_head" });
        foreach (var el in BuildSternPdHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Stern Defensive 2-Axis Point-Defense Twin Barrels ---");
        Emit(new SubmodelBegin { Name = "kirov_stern_pd_barrels" });
        foreach (var el in BuildSternPdBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Hexagonal Armored Reactor Core, Equatorial Mid-Belt & Outboard Ring Sensors ---");
        foreach (var el in BuildHexagonalCoreAndMidBelt(L)) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Twin Forward-Firing Heavy Flank Axial Particle-Lance / Coilgun Nacelles ---");
        foreach (var el in BuildForwardFlankLanceCannons(L)) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Stern Transom, 4-Nozzle Fusion Drive Cluster, Exhaust Manifolds & Baffles ---");
        foreach (var el in BuildSternPropulsionAndManifolds(L)) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Articulated Stern Defensive 2-Axis Point-Defense Tail Turret (Aiming Aft -Z) ---");
        var tailPos = new Vec3(0.0, -0.78, -30.55);
        Emit(new RefElement { Target = "#kirov_stern_pd_head",    Layer = L, Position = tailPos, RotationDeg = new Vec3(0, 180, 0) });
        Emit(new RefElement { Target = "#kirov_stern_pd_barrels", Layer = L, Position = tailPos, RotationDeg = new Vec3(-8, 180, 0) });

        return (sb.ToString(), totalCount);
    }

    private static List<GeometryElement> BuildHexagonalCoreAndMidBelt(string layer)
    {
        var g = new List<GeometryElement>();

        // 1A. Watertight Hexagonal Armored Internal Citadel Reactor Core (Z = -29.0 -> -1.0, Y_center = -1.0)
        // Core inner vertical spine box (stays strictly inside top/bottom decks Y = -6.7 -> +4.7, |X| <= 5.8)
        g.Add(new BoxElement { Material = "kr_reactor_bulkhead", Layer = layer, Position = new Vec3(0, -1.0, -15.0), Size = new Vec3(12.2, 11.4, 27.6) });
        // Mid-width octagonal step filling cleanly inside the 37-deg side decks (|X| <= 11.6, Y = -4.2 -> +2.2)
        g.Add(new BoxElement { Material = "kr_reactor_bulkhead", Layer = layer, Position = new Vec3(0, -1.0, -15.0), Size = new Vec3(22.4,  6.4, 27.6) });
        // Full-width equatorial structural hull core (|X| <= 14.3, Y = -2.45 -> +0.45)
        g.Add(new BoxElement { Material = "kr_spine_machinery",  Layer = layer, Position = new Vec3(0, -1.0, -15.0), Size = new Vec3(28.4,  2.95, 27.6) });

        // Forward armored hexagonal closure bulkhead (Z = -1.05) sealing cleanly behind Kirov_rear's neck
        g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, -1.0, -1.10), Size = new Vec3(27.8, 3.1, 0.55) });
        g.Add(new BoxElement { Material = "kr_citadel_armor", Layer = layer, Position = new Vec3(0, -1.0, -1.15), Size = new Vec3(19.5, 8.2, 0.50) });

        // 1B. Exposed Port & Starboard Equatorial Mid-Belt Armor Strip (|X| = 14.2 -> 15.1, Y = -2.45 -> +0.45)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            // Fore & Aft heavy rust-bronze armored equatorial belt strakes
            g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(s * 14.55, -1.0,  -5.6), Size = new Vec3(0.95, 2.75, 8.8) });
            g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(s * 14.55, -1.0, -24.2), Size = new Vec3(0.95, 2.75, 9.2) });
            // Signature Royal-Cobalt mid-belt armor accent collar (Z = -10.8)
            g.Add(new BoxElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(s * 14.68, -1.0, -10.9), Size = new Vec3(1.05, 2.85, 2.15) });
            g.Add(new BoxElement { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(s * 14.72, -1.0,  -8.8), Size = new Vec3(0.88, 2.45, 2.05) });

            // Mid-Belt Thermal Radiator Exhaust Trench + 10 angled 3D titanium heat-sink vanes (Z = -19.5 -> -12.1)
            g.Add(new BoxElement { Material = "kr_dark_steel",    Layer = layer, Position = new Vec3(s * 14.42, -1.0, -15.8), Size = new Vec3(0.75, 2.65, 7.6) });
            g.Add(new BoxElement { Material = "kr_radiator_fins", Layer = layer, Position = new Vec3(s * 14.82, -1.0, -15.8), Size = new Vec3(0.10, 2.25, 7.1) });
            for (int i = 0; i < 10; i++)
            {
                double zVane = -19.0 + i * 0.72;
                g.Add(new BoxElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(s * 15.02, -1.0, zVane),
                    Size = new Vec3(0.46, 2.35, 0.16),
                    RotationDeg = new Vec3(0, s > 0 ? -18 : 18, 0)
                });
            }

            // Glowing flank navigation & reactor telemetry strips along the equatorial belt
            g.Add(new BoxElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(s * 15.08, -1.0,  -4.8), Size = new Vec3(0.08, 0.24, 4.2) });
            g.Add(new BoxElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(s * 15.08, -1.0, -25.4), Size = new Vec3(0.08, 0.24, 3.6) });

            // 1C. Signature Outboard Circular Ring-Sensor / Gravity-Wave Loop Boom (X = ±16.8, Y = -1.0, Z = -22.2!)
            // Armored telescoping mast + copper feed collar
            g.Add(new CylElement { Material = "kr_gunmetal", Layer = layer, Position = new Vec3(s * 15.55, -1.0, -22.2), Radius = 0.42, Length = 1.45, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "kr_copper",   Layer = layer, Position = new Vec3(s * 16.05, -1.0, -22.2), Radius = 0.28, Length = 0.85, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
            // 12-segment precision polygonal titanium sensor ring in the Y-Z plane (Center X = s * 17.25, R = 0.92m)
            double ringX = s * 17.25;
            double ringR = 0.92;
            for (int k = 0; k < 12; k++)
            {
                double a0 = k * (System.Math.PI * 2.0 / 12.0);
                double a1 = (k + 1) * (System.Math.PI * 2.0 / 12.0);
                double am = (a0 + a1) * 0.5;
                double cy = -1.0 + System.Math.Sin(am) * ringR;
                double cz = -22.2 + System.Math.Cos(am) * ringR;
                double segLen = 2.0 * ringR * System.Math.Sin(System.Math.PI / 12.0) + 0.06;
                double pitchDeg = am * (180.0 / System.Math.PI);
                g.Add(new BoxElement
                {
                    Material = "kr_tan_alloy", Layer = layer,
                    Position = new Vec3(ringX, cy, cz),
                    Size = new Vec3(0.26, segLen, 0.22),
                    RotationDeg = new Vec3(-pitchDeg, 0, 0)
                });
            }
            // Glowing cyan focal emitter node at the center of the loop ring
            g.Add(new CylElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(ringX, -1.0, -22.2), Radius = 0.22, Length = 0.36, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        }

        return g;
    }

    private static List<GeometryElement> BuildForwardFlankLanceCannons(string layer)
    {
        var g = new List<GeometryElement>();

        // Massive Twin Forward-Firing Flank Heavy Axial Particle-Lance / Coilgun Nacelles (X = ±11.2, Y = -1.1, Z = -2..+19.2!)
        foreach (var (s, tag) in new[] { (1.0, "port"), (-1.0, "stbd") })
        {
            double xN = s * 11.4;
            double yN = -1.05;

            // Armored cheek mounting housing & cobalt tactical cowling at the forward shoulder (Z = -2.2 -> +3.8)
            g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(xN, yN, 0.6), Size = new Vec3(3.15, 2.85, 5.4) });
            g.Add(new BoxElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(xN + s * 1.48, yN + 0.55, 0.8), Size = new Vec3(0.55, 1.45, 4.2) });
            g.Add(new WedgeElement { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(xN, yN + 1.72, 1.4), Size = new Vec3(2.45, 0.72, 3.6), RotationDeg = new Vec3(0, 0, 0) });
            g.Add(new BoxElement   { Material = "kr_radiator_fins",Layer = layer, Position = new Vec3(xN, yN - 1.48, 0.6), Size = new Vec3(2.25, 0.16, 4.2) });

            // Lower Massive Heavy Plasma-Accelerator Barrel (Z = +2.8 -> +9.6)
            g.Add(new CylElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(xN + s * 0.42, yN - 0.52, 5.8), Radius = 0.96, Length = 6.2, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_tan_alloy",  Layer = layer, Position = new Vec3(xN + s * 0.42, yN - 0.52, 4.4), Radius = 1.12, Length = 1.45, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_copper",     Layer = layer, Position = new Vec3(xN + s * 0.42, yN - 0.52, 6.8), Radius = 1.06, Length = 0.55, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(xN + s * 0.42, yN - 0.52, 8.9), Radius = 0.82, Length = 1.25, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(xN + s * 0.42, yN - 0.52, 9.55), Radius = 0.56, Length = 0.18, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            // Heavy armored upper barrel blast shroud
            g.Add(new BoxElement { Material = "kr_tan_alloy",  Layer = layer, Position = new Vec3(xN + s * 0.42, yN + 0.52, 5.8), Size = new Vec3(1.15, 0.48, 4.6) });

            // Upper-Inboard Long Sniper Particle-Lance / Rail-Spire Accelerator Barrel (Z = +2.2 -> +19.2!)
            double xL = xN - s * 0.72;
            double yL = yN - 0.15;
            g.Add(new CylElement { Material = "kr_tan_alloy",   Layer = layer, Position = new Vec3(xL, yL, 10.6), Radius = 0.34, Length = 16.8, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            // Stepped magnetic rail accelerator sleeves along the lance spire
            foreach (double zCoil in new[] { 5.2, 8.6, 12.0, 15.4, 17.8 })
            {
                g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(xL, yL, zCoil), Radius = 0.46, Length = 0.65, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            }
            // Glowing cyan axial particle rail strips along the lance
            g.Add(new BoxElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(xL, yL + 0.36, 11.2), Size = new Vec3(0.12, 0.08, 13.8) });
            // Blazing cyan emitter tip & muzzle socket
            g.Add(new CylElement { Material = "kr_chrome",    Layer = layer, Position = new Vec3(xL, yL, 18.85), Radius = 0.44, Length = 0.48, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(xL, yL, 19.22), Radius = 0.32, Length = 0.28, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement  { Name = $"kirov_flank_lance_{tag}", Layer = layer, Position = new Vec3(xL, yL, 19.45) });
        }

        // Asymmetric Starboard Forward Shoulder Deep-Space EW Dish Tower (honors cup/dish at (-7.8, +2.6, +0.2) in orig!)
        g.Add(new CylElement { Material = "kr_gunmetal",  Layer = layer, Position = new Vec3(-8.2, 2.2, 0.2), Radius = 0.42, Length = 2.4, Segments = 14 });
        g.Add(new CylElement { Material = "kr_tan_alloy", Layer = layer, Position = new Vec3(-8.2, 3.65, 0.2), Radius = 0.92, Length = 0.55, Segments = 18 });
        g.Add(new CylElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(-8.2, 3.98, 0.2), Radius = 0.45, Length = 0.14, Segments = 14 });

        return g;
    }

    private static List<GeometryElement> BuildSternPropulsionAndManifolds(string layer)
    {
        var g = new List<GeometryElement>();

        // 3A. Armored Hexagonal Stern Transom Bulkhead Wall (Z = -29.15)
        g.Add(new BoxElement { Material = "kr_reactor_bulkhead", Layer = layer, Position = new Vec3(0, -1.0, -29.15), Size = new Vec3(18.8, 10.6, 0.95) });
        g.Add(new BoxElement { Material = "kr_reactor_bulkhead", Layer = layer, Position = new Vec3(0, -1.0, -29.05), Size = new Vec3(26.2,  4.4, 0.85) });
        // Upper & lower armored transom brow heat-shield slabs (honors bronze brow blocks on stern!)
        g.Add(new BoxElement { Material = "kr_armor_bronze",     Layer = layer, Position = new Vec3(0,  3.85, -29.75), Size = new Vec3(14.8, 1.35, 1.15) });
        g.Add(new BoxElement { Material = "kr_armor_bronze",     Layer = layer, Position = new Vec3(0, -5.85, -29.75), Size = new Vec3(14.8, 1.35, 1.15) });

        // 3B. UPPER CENTER MAIN FUSION THRUSTER BELL (X = 0, Y = +1.95, Z = -31.0, R = 2.55m — upgrades bronze stern cone!)
        AddFusionEngineBell(g, layer, center: new Vec3(0.0, 1.95, -30.55), outerRadius: 2.48, length: 2.35, shroudMat: "kr_armor_bronze", pointName: "kirov_engine_main_upper");

        // 3C. LOWER CENTER PRIMARY COBALT-SHROUDED FUSION DRIVE CORE (X = 0, Y = -3.65, Z = -30.7, R = 2.82m — upgrades blue core!)
        AddFusionEngineBell(g, layer, center: new Vec3(0.0, -3.65, -30.45), outerRadius: 2.72, length: 2.25, shroudMat: "kr_cobalt_trim", pointName: "kirov_engine_main_lower");

        // 3D. 2x FLANKING AUXILIARY HIGH-THRUST MANEUVERING DRIVE NOZZLES (X = ±6.45, Y = -1.05, Z = -30.2, R = 1.48m)
        AddFusionEngineBell(g, layer, center: new Vec3( 6.45, -1.05, -30.15), outerRadius: 1.48, length: 1.85, shroudMat: "kr_gunmetal", pointName: "kirov_engine_aux_port");
        AddFusionEngineBell(g, layer, center: new Vec3(-6.45, -1.05, -30.15), outerRadius: 1.48, length: 1.85, shroudMat: "kr_gunmetal", pointName: "kirov_engine_aux_stbd");

        // 3E. Signature Tall Vertical Titanium Stern Heat-Sink Baffle Arrays (X = ±10.5, Y = -1.0, Z = -30.0 — upgrades vertical stern slats!)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(s * 10.4, -1.0, -29.65), Size = new Vec3(2.45, 7.6, 0.72) });
            for (int f = 0; f < 5; f++)
            {
                double xf = s * (9.45 + f * 0.48);
                g.Add(new BoxElement
                {
                    Material = "kr_tan_alloy", Layer = layer,
                    Position = new Vec3(xf, -1.0, -30.35),
                    Size = new Vec3(0.18, 7.25 - f * 0.45, 1.15)
                });
            }
            // Glowing vertical amber reactor thermal status bar framing each baffle wing
            g.Add(new BoxElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(s * 12.1, -1.0, -29.75), Size = new Vec3(0.14, 3.6, 0.16) });
        }

        // 3F. Signature Twin Stacked Heavy Curved Reactor Exhaust Manifold Pipes Wrapping the Lower Stern!
        // Directly honors the iconic dual horizontal pipe bumpers flanking the lower cobalt drive core!
        foreach (double s in new[] { -1.0, 1.0 })
        {
            foreach (double yPipe in new[] { -2.55, -4.45 })
            {
                // Horizontal rear manifold bar (X = ±3.1 -> ±9.2 at Z = -32.25)
                g.Add(new CylElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(s * 6.15, yPipe, -32.25),
                    Radius = 0.34, Length = 6.10, Segments = 14, RotationDeg = new Vec3(0, 0, 90)
                });
                // Inner & outer 90-deg elbow stubs returning into the stern transom (Z = -32.25 -> -29.3)
                foreach (double xStub in new[] { 3.15, 9.15 })
                {
                    g.Add(new CylElement
                    {
                        Material = "kr_gunmetal", Layer = layer,
                        Position = new Vec3(s * xStub, yPipe, -30.80),
                        Radius = 0.34, Length = 2.95, Segments = 14, RotationDeg = new Vec3(90, 0, 0)
                    });
                    g.Add(new CylElement
                    {
                        Material = "kr_copper", Layer = layer,
                        Position = new Vec3(s * xStub, yPipe, -32.18),
                        Radius = 0.42, Length = 0.36, Segments = 14, RotationDeg = new Vec3(90, 0, 0)
                    });
                }
                // Flanged chrome center clamp collar
                g.Add(new CylElement
                {
                    Material = "kr_chrome", Layer = layer,
                    Position = new Vec3(s * 6.15, yPipe, -32.25),
                    Radius = 0.43, Length = 0.42, Segments = 14, RotationDeg = new Vec3(0, 0, 90)
                });
            }
            // Vertical armored pipe-clamp stanchion linking the upper & lower manifold pipes
            g.Add(new BoxElement { Material = "kr_tan_alloy", Layer = layer, Position = new Vec3(s * 8.95, -3.50, -32.15), Size = new Vec3(0.55, 2.85, 0.72) });
        }

        // 3G. Asymmetric Stern Telemetry / Comms Spike Antenna (Port-Aft at X = +4.4, Y = -0.9, Z = -33.2)
        g.Add(new CylElement { Material = "kr_tan_alloy", Layer = layer, Position = new Vec3(4.2, -0.85, -31.8), Radius = 0.24, Length = 4.6, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(4.2, -0.85, -32.6), Radius = 0.34, Length = 0.45, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(4.2, -0.85, -34.25), Radius = 0.18, Length = 0.32, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

        // Stern center armored pylon pedestal for the rear 2-axis PD tail turret
        g.Add(new BoxElement { Material = "kr_gunmetal", Layer = layer, Position = new Vec3(0.0, -0.78, -29.85), Size = new Vec3(2.35, 1.55, 1.35) });

        return g;
    }

    private static void AddFusionEngineBell(
        List<GeometryElement> g, string layer,
        Vec3 center, double outerRadius, double length,
        string shroudMat, string pointName)
    {
        // Multi-stage high-resolution convergent-divergent fusion drive bell pointing -Z
        // Outer armored structural shroud collar
        g.Add(new CylElement
        {
            Material = shroudMat, Layer = layer,
            Position = new Vec3(center.X, center.Y, center.Z + length * 0.22),
            Radius = outerRadius * 1.04, Length = length * 0.56, Segments = 28, RotationDeg = new Vec3(90, 0, 0)
        });
        // Copper regenerative thermal cooling band
        g.Add(new CylElement
        {
            Material = "kr_copper", Layer = layer,
            Position = new Vec3(center.X, center.Y, center.Z - length * 0.14),
            Radius = outerRadius * 0.96, Length = length * 0.24, Segments = 28, RotationDeg = new Vec3(90, 0, 0)
        });
        // Dark-steel thrust-vectoring exhaust nozzle lip
        g.Add(new CylElement
        {
            Material = "kr_dark_steel", Layer = layer,
            Position = new Vec3(center.X, center.Y, center.Z - length * 0.38),
            Radius = outerRadius * 0.92, Length = length * 0.32, Segments = 28, RotationDeg = new Vec3(90, 0, 0)
        });
        // 8 armored thrust-vectoring gimbal actuator petals around the outer nozzle lip!
        for (int i = 0; i < 8; i++)
        {
            double ang = i * (System.Math.PI * 2.0 / 8.0);
            double px = center.X + System.Math.Cos(ang) * (outerRadius * 0.96);
            double py = center.Y + System.Math.Sin(ang) * (outerRadius * 0.96);
            double deg = ang * (180.0 / System.Math.PI);
            g.Add(new BoxElement
            {
                Material = "kr_tan_alloy", Layer = layer,
                Position = new Vec3(px, py, center.Z - length * 0.32),
                Size = new Vec3(0.24, outerRadius * 0.34, length * 0.44),
                RotationDeg = new Vec3(0, 0, deg)
            });
        }
        // Blazing concentric plasma fusion core disk exposed cleanly at the exhaust nozzle throat!
        double throatZ = center.Z - length * 0.56;
        g.Add(new CylElement
        {
            Material = "kr_engine_plasma", Layer = layer,
            Position = new Vec3(center.X, center.Y, throatZ),
            Radius = outerRadius * 0.80, Length = 0.14, Segments = 28, RotationDeg = new Vec3(90, 0, 0)
        });
        // Luminous electric-cyan inner plasma choke ring & white-hot core dot for unmistakable stern glow
        g.Add(new CylElement
        {
            Material = "kr_glow_cyan", Layer = layer,
            Position = new Vec3(center.X, center.Y, throatZ - 0.08),
            Radius = outerRadius * 0.42, Length = 0.06, Segments = 24, RotationDeg = new Vec3(90, 0, 0)
        });
        // Film Studio Engine Plume Anchor Socket!
        g.Add(new PtElement { Name = pointName, Layer = layer, Position = new Vec3(center.X, center.Y, throatZ - 0.20) });
    }

    private static List<GeometryElement> BuildSternPdHead(string layer) =>
    [
        new CylElement { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(0, 0, 0.14),     Radius = 0.68, Length = 0.28, Segments = 18, RotationDeg = new Vec3(90, 0, 0) },
        new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, 0, 0.56),     Size = new Vec3(1.18, 0.88, 0.82) },
        new BoxElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(0, 0.48, 0.52),  Size = new Vec3(0.92, 0.18, 0.68) },
        new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(0, 0.48, 0.88),  Size = new Vec3(0.56, 0.10, 0.08) }
    ];

    private static List<GeometryElement> BuildSternPdBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0, 0.86), Radius = 0.18, Length = 1.05, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }
        };
        foreach (var (sx, tag) in new[] { (-0.30, "left"), (0.30, "right") })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(sx, 0, 1.25), Size = new Vec3(0.24, 0.26, 0.82) });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(sx, 0, 2.25), Radius = 0.08, Length = 1.65, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(sx, 0, 3.04), Radius = 0.10, Length = 0.14, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement  { Name = $"kirov_stern_pd_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, 0, 3.16) });
        }
        return g;
    }

    // =========================================================================
    // PART B: KIROV_REAR_MODERNIZED.TDCAD (MID-AFT SUPERSTRUCTURE + 7 MODERNIZED REFS)
    // =========================================================================

    public static (string Source, int ElementCount) GenerateRearSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        const string L = "kirov_rear";
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# KIROV CLASS DESTROYER — MODERNIZED MID-AFT CITADEL SUPERSTRUCTURE & AFT HULL");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Kirov_rear.ldr");
        sb.AppendLine("# Centerline X = -2.0 | Bridges Spine (Z=+8.5) into Aft Hexagonal Citadel (Z=-7.5)");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & RIGGING GUIDE:");
        sb.AppendLine("#   1. 2x Dorsal-Aft Flank Point-Defense / Flak Autocannon Turrets (2-axis gimbal):");
        sb.AppendLine("#      - Yaw/Pitch: #kirov_rear_neck_pd_head & #kirov_rear_neck_pd_barrels");
        sb.AppendLine("#      - VFX: PT kirov_rear_neck_muzzle_left & PT kirov_rear_neck_muzzle_right");
        sb.AppendLine("#   2. Rotating Fleet Command Radar / EW Dish Array:");
        sb.AppendLine("#      - Spin/Track: ROT 0 <yawDeg> 0 on #kirov_rear_radar_array");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovRearMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = "kirov_rearskeleton", Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = "kirov_side_deckl", Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = "kirov_side_deckr", Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = "kirov_top_bottomdeck", Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // Articulated sub-models on the mid-aft citadel neck
        sb.AppendLine("# --- Dorsal-Aft Flank Point-Defense Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_rear_neck_pd_head" });
        foreach (var el in BuildNeckPdHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Dorsal-Aft Flank Point-Defense Twin Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_rear_neck_pd_barrels" });
        foreach (var el in BuildNeckPdBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Rotating Fleet Command Radar & EW Sensor Dish Array ---");
        Emit(new SubmodelBegin { Name = "kirov_rear_radar_array" });
        foreach (var el in BuildFleetRadarArray(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // Flared Armored Mid-Aft Transition Hull & CIC Command Superstructure
        sb.AppendLine("# --- Flared Armored Mid-Aft Transition Neck, Twin Cobalt VLS Drums & Fleet CIC Bridge ---");
        foreach (var el in BuildMidAftSuperstructure(L)) Emit(el);
        sb.AppendLine();

        // Articulated weapon & radar instances on the mid-aft bridge neck
        sb.AppendLine("# --- 2x Articulated 2-Axis Dorsal-Aft Flank Point-Defense Turrets ---");
        Emit(new RefElement { Target = "#kirov_rear_neck_pd_head",    Layer = L, Position = new Vec3(RearCX + 4.95, 3.62, 1.65), RotationDeg = new Vec3(0,  34, 0) });
        Emit(new RefElement { Target = "#kirov_rear_neck_pd_barrels", Layer = L, Position = new Vec3(RearCX + 4.95, 3.62, 1.65), RotationDeg = new Vec3(-12, 34, 0) });
        Emit(new RefElement { Target = "#kirov_rear_neck_pd_head",    Layer = L, Position = new Vec3(RearCX - 4.95, 3.62, 1.65), RotationDeg = new Vec3(0, -34, 0) });
        Emit(new RefElement { Target = "#kirov_rear_neck_pd_barrels", Layer = L, Position = new Vec3(RearCX - 4.95, 3.62, 1.65), RotationDeg = new Vec3(-12, -34, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- Rotating Dorsal Fleet Command Radar / EW Dish Array ---");
        Emit(new RefElement { Target = "#kirov_rear_radar_array", Layer = L, Position = new Vec3(RearCX + 1.45, 5.75, -2.35), RotationDeg = new Vec3(0, -24, 0) });
        sb.AppendLine();

        // All 7 Modular Modernized Aft Sub-Model References (Exact Original Positions & Angles!)
        sb.AppendLine("# --- Preserved Modular Aft Sub-Model References (All 7 Modernized!) ---");
        Emit(new RefElement { Target = RearSkeletonFileName,                           Position = new Vec3(-2.0,    -0.8,    -6.5),  RotationDeg = Vec3.Zero,               Layer = "kirov_rearskeleton" });
        Emit(new RefElement { Target = KirovTopBottomDeckBuilder.DeckSubmodelFileName, Position = new Vec3(-2.0,     4.8,   -21.5),  RotationDeg = Vec3.Zero,               Layer = "kirov_top_bottomdeck" });
        Emit(new RefElement { Target = KirovTopBottomDeckBuilder.DeckSubmodelFileName, Position = new Vec3(-2.0,    -8.4,   -21.5),  RotationDeg = new Vec3(0, 0, -180),    Layer = "kirov_top_bottomdeck" });
        Emit(new RefElement { Target = KirovSideDeckBuilder.SideDeckLeftFileName,      Position = new Vec3( 9.2837,  2.263, -21.5),  RotationDeg = new Vec3(0, 0,  -37),    Layer = "kirov_side_deckl" });
        Emit(new RefElement { Target = KirovSideDeckBuilder.SideDeckRightFileName,     Position = new Vec3(-13.2688, 2.1856,-21.5),  RotationDeg = new Vec3(0, 0,   37),    Layer = "kirov_side_deckr" });
        Emit(new RefElement { Target = KirovSideDeckBuilder.SideDeckRightFileName,     Position = new Vec3( 9.3094, -5.8431,-21.5),  RotationDeg = new Vec3(0, 0, -143),    Layer = "kirov_side_deckr" });
        Emit(new RefElement { Target = KirovSideDeckBuilder.SideDeckLeftFileName,      Position = new Vec3(-13.2946,-5.7657,-21.5),  RotationDeg = new Vec3(0, 0,  143),    Layer = "kirov_side_deckl" });

        return (sb.ToString(), totalCount);
    }

    private static List<GeometryElement> BuildMidAftSuperstructure(string layer)
    {
        var g = new List<GeometryElement>();
        double cx = RearCX;

        // 1. Flared Armored Transition Hull Neck (Z = -7.6 -> +8.2, smoothly bridging Spine to Aft Citadel!)
        // Forward spine-mating hull block (Z = +1.0 -> +8.2, width 11.4m matching Kirov_spine1/2!)
        g.Add(new BoxElement { Material = "kr_armor_bronze",    Layer = layer, Position = new Vec3(cx,  0.35,  4.4), Size = new Vec3(11.4, 5.4, 7.2) });
        // Aft wider citadel-mating bastion (Z = -7.6 -> +1.5, width 15.8m, height 7.4m transitioning smoothly to decks!)
        g.Add(new BoxElement { Material = "kr_citadel_armor",   Layer = layer, Position = new Vec3(cx, -0.25, -3.1), Size = new Vec3(15.6, 7.6, 9.0) });
        g.Add(new BoxElement { Material = "kr_spine_machinery", Layer = layer, Position = new Vec3(cx, -1.35,  0.5), Size = new Vec3(13.2, 4.4, 15.4) });

        // Sloped side transition cheeks fairing the narrow spine neck into the wider aft citadel shoulders!
        foreach (double s in new[] { -1.0, 1.0 })
        {
            g.Add(new WedgeElement
            {
                Material = "kr_armor_bronze", Layer = layer,
                Position = new Vec3(cx + s * 6.85, 0.35, 3.2),
                Size = new Vec3(2.45, 5.2, 5.8),
                RotationDeg = new Vec3(0, s > 0 ? 0 : 0, 0)
            });
            // Bold Royal-Cobalt flank armor chevron shoulders (honors cobalt 50746.dat flanking the neck!)
            g.Add(new BoxElement
            {
                Material = "kr_cobalt_trim", Layer = layer,
                Position = new Vec3(cx + s * 5.95, 2.35, 1.4),
                Size = new Vec3(0.68, 2.15, 5.4)
            });
            g.Add(new WedgeElement
            {
                Material = "kr_cobalt_trim", Layer = layer,
                Position = new Vec3(cx + s * 7.95, 1.45, -3.2),
                Size = new Vec3(7.6, 2.25, 1.65),
                RotationDeg = new Vec3(0, s > 0 ? 90 : -90, 0)
            });
            // Glowing flank optical/marker stripes
            g.Add(new BoxElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(cx + s * 6.32, 2.15,  1.4), Size = new Vec3(0.08, 0.22, 3.2) });
            g.Add(new BoxElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(cx + s * 8.15, -0.35, -3.2), Size = new Vec3(0.08, 0.26, 4.8) });

            // Twin longitudinal copper reactor coolant trunks running along the neck flanks
            g.Add(new CylElement { Material = "kr_copper", Layer = layer, Position = new Vec3(cx + s * 6.15, -0.85, 4.2), Radius = 0.28, Length = 7.4, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

            // Ventral diagonal armored keel buttress fairings descending toward the ventral citadel deck (Y = -8.4)
            g.Add(new WedgeElement
            {
                Material = "kr_gunmetal", Layer = layer,
                Position = new Vec3(cx + s * 3.85, -4.85, -3.4),
                Size = new Vec3(2.85, 2.85, 7.6),
                RotationDeg = new Vec3(0, 180, 180)
            });
        }
        // Central ventral armored keel ramp + glowing cyan reactor power bus continuing seamlessly from the spine!
        g.Add(new BoxElement   { Material = "kr_deck_metal", Layer = layer, Position = new Vec3(cx, -3.15,  4.4), Size = new Vec3(6.4, 1.65, 7.2) });
        g.Add(new WedgeElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(cx, -5.25, -3.0), Size = new Vec3(7.8, 3.25, 8.4), RotationDeg = new Vec3(0, 0, 180) });
        g.Add(new BoxElement   { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(cx, -4.02,  4.4), Size = new Vec3(1.15, 0.12, 6.8) });

        // 2. Forward Dorsal Twin Royal-Cobalt 6-Cell Rotary VLS / Sensor Drums (Z = +6.35 — upgrades twin blue 4150.DAT!)
        g.Add(new BoxElement { Material = "kr_deck_metal", Layer = layer, Position = new Vec3(cx, 3.18, 6.25), Size = new Vec3(8.6, 0.48, 3.85) });
        foreach (double sx in new[] { -2.15, 2.15 })
        {
            g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(cx + sx, 3.68, 6.35), Radius = 1.65, Length = 0.56, Segments = 22 });
            g.Add(new CylElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(cx + sx, 4.00, 6.35), Radius = 1.44, Length = 0.14, Segments = 22 });
            g.Add(new CylElement { Material = "kr_dark_steel",  Layer = layer, Position = new Vec3(cx + sx, 4.06, 6.35), Radius = 1.24, Length = 0.10, Segments = 22 });
            for (int c = 0; c < 6; c++)
            {
                double ang = c * (System.Math.PI * 2.0 / 6.0);
                double mx = cx + sx + System.Math.Cos(ang) * 0.78;
                double mz = 6.35 + System.Math.Sin(ang) * 0.78;
                g.Add(new CylElement { Material = "kr_missile_tip", Layer = layer, Position = new Vec3(mx, 4.14, mz), Radius = 0.22, Length = 0.14, Segments = 10 });
            }
            g.Add(new CylElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(cx + sx, 4.16, 6.35), Radius = 0.24, Length = 0.08, Segments = 12 });
        }

        // 3. Armored Mid-Aft Fleet CIC Command & Fire-Control Superstructure Citadel (Z = -5.6 -> +3.6, Y = +3.3 -> +5.8!)
        g.Add(new BoxElement   { Material = "kr_armor_bronze",  Layer = layer, Position = new Vec3(cx, 4.45, -0.95), Size = new Vec3(7.4, 2.25, 8.8) });
        g.Add(new WedgeElement { Material = "kr_armor_bronze",  Layer = layer, Position = new Vec3(cx, 3.88,  4.05), Size = new Vec3(6.6, 1.08, 1.35), RotationDeg = new Vec3(0, 0, 0) });
        // Exposed glowing amber-gold & cyan forward CIC command viewport strip overlooking the spine & bow!
        g.Add(new BoxElement   { Material = "kr_dark_steel",    Layer = layer, Position = new Vec3(cx, 4.98,  3.56), Size = new Vec3(5.8, 0.78, 0.36) });
        g.Add(new QuadElement
        {
            Material = "kr_sensor_lit", Layer = layer,
            P1 = new Vec3(cx - 2.65, 4.70, 3.76), P2 = new Vec3(cx + 2.65, 4.70, 3.76),
            P3 = new Vec3(cx + 2.65, 5.26, 3.76), P4 = new Vec3(cx - 2.65, 5.26, 3.76),
            HasExplicitUv = true,
            Uv1 = new Vec2(0, 0), Uv2 = new Vec2(1, 0), Uv3 = new Vec2(1, 1), Uv4 = new Vec2(0, 1)
        });
        // Armored CIC brow overhang & royal-cobalt command roof cap
        g.Add(new BoxElement   { Material = "kr_cobalt_trim",   Layer = layer, Position = new Vec3(cx, 5.62, -0.85), Size = new Vec3(6.2, 0.34, 8.2) });
        g.Add(new BoxElement   { Material = "kr_radiator_fins", Layer = layer, Position = new Vec3(cx, 5.82,  1.25), Size = new Vec3(4.6, 0.16, 2.85) });
        g.Add(new GreebleElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx, 5.82, -3.45), Size = new Vec3(4.8, 0.22, 2.45),
            Style = GreebleStyle.Panels, Density = 5, Seed = 613
        });

        // 4. Tall Fleet Communications & Tactical Sensor Mast (honors 6246A.DAT reaching Y = +8.8!)
        g.Add(new BoxElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(cx - 1.35, 6.25, -1.35), Size = new Vec3(1.25, 0.95, 1.45) });
        g.Add(new CylElement { Material = "kr_tan_alloy",   Layer = layer, Position = new Vec3(cx - 1.35, 7.65, -1.35), Radius = 0.24, Length = 2.45, Segments = 14 });
        g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(cx - 1.35, 7.75, -1.35), Size = new Vec3(1.85, 0.18, 0.24) });
        g.Add(new BoxElement { Material = "kr_chrome",      Layer = layer, Position = new Vec3(cx - 1.35, 8.35, -1.35), Size = new Vec3(1.15, 0.12, 0.16) });
        g.Add(new CylElement { Material = "kr_glow_amber",  Layer = layer, Position = new Vec3(cx - 1.35, 8.95, -1.35), Radius = 0.14, Length = 0.22, Segments = 12 });

        // Flanking PD turret sponson barbettes on the mid-aft shoulders (X = cx ± 4.95, Z = +1.65)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(cx + s * 4.95, 3.28, 1.65), Size = new Vec3(2.15, 0.42, 2.35) });
            g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(cx + s * 4.95, 3.54, 1.65), Radius = 0.86, Length = 0.18, Segments = 18 });
        }

        return g;
    }

    private static List<GeometryElement> BuildNeckPdHead(string layer) =>
    [
        new CylElement { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(0, 0.12, 0),     Radius = 0.72, Length = 0.24, Segments = 18 },
        new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, 0.52, -0.10), Size = new Vec3(1.16, 0.64, 1.24) },
        new BoxElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(0, 0.90, -0.15), Size = new Vec3(0.92, 0.18, 0.98) },
        new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(0, 0.92,  0.36), Size = new Vec3(0.46, 0.10, 0.08) }
    ];

    private static List<GeometryElement> BuildNeckPdBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0.52, 0.44), Radius = 0.18, Length = 1.12, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }
        };
        foreach (var (sx, tag) in new[] { (-0.28, "left"), (0.28, "right") })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(sx, 0.52, 0.86), Size = new Vec3(0.22, 0.24, 0.82) });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(sx, 0.52, 1.92), Radius = 0.08, Length = 1.75, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(sx, 0.52, 2.74), Radius = 0.10, Length = 0.14, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement  { Name = $"kirov_rear_neck_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, 0.52, 2.86) });
        }
        return g;
    }

    private static List<GeometryElement> BuildFleetRadarArray(string layer) =>
    [
        // Rotating Fleet Tactical Phased-Array Radar & EW Scanner (Origin = Yaw Axle)
        new CylElement { Material = "kr_dark_steel",  Layer = layer, Position = new Vec3(0, 0.28, 0),    Radius = 0.58, Length = 0.56, Segments = 16 },
        new BoxElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(0, 0.88, -0.1), Size = new Vec3(0.75, 0.72, 0.65) },
        // Sweeping wide horizontal phased-array radar bar + twin flanking EW horn emitters
        new BoxElement { Material = "kr_tan_alloy",   Layer = layer, Position = new Vec3(0, 1.24, 0.18), Size = new Vec3(3.45, 0.52, 0.24) },
        new BoxElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(0, 1.24, 0.32), Size = new Vec3(2.95, 0.32, 0.08) },
        new BoxElement { Material = "kr_glow_cyan",   Layer = layer, Position = new Vec3(0, 1.24, 0.38), Size = new Vec3(2.45, 0.10, 0.06) },
        new CylElement { Material = "kr_chrome",      Layer = layer, Position = new Vec3(-1.78, 1.24, 0.22), Radius = 0.18, Length = 0.42, Segments = 12, RotationDeg = new Vec3(90, 0, 0) },
        new CylElement { Material = "kr_chrome",      Layer = layer, Position = new Vec3( 1.78, 1.24, 0.22), Radius = 0.18, Length = 0.42, Segments = 12, RotationDeg = new Vec3(90, 0, 0) }
    ];
}

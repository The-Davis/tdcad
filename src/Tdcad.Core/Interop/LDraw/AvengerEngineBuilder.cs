using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerEngineBuildReport(
    string EngineSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int NacelleCount,
    int ReactorTurbineCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the standalone, high-resolution, mass-produced industrial sci-fi capital drive module
/// (`Avenger_Engine_Modernized.tdcad`) faithfully honoring the 6-nacelle (4 lower + 2 upper),
/// 3-reactor-vent, dorsal-radiator-rail architecture of `Avenger_Engine.ldr` — with 32-segment
/// UV-mapped tapered nozzles, articulated turkey-feather petals, hydraulic vectoring pistons,
/// propellant pipe manifolds, recessed reactor turbines, and custom procedural PNG textures.
/// </summary>
public static class AvengerEngineBuilder
{
    public const string EngineSubmodelFileName = "Avenger_Engine_Modernized.tdcad";
    public static readonly Vec3 DefaultMountPositionInAvenger = new(0.0, 0.0, -53.0);

    public static AvengerEngineBuildReport BuildStandaloneEngine(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateAvengerEngineTextures(texDir);

        string outPath = Path.Combine(modelDirectory, EngineSubmodelFileName);
        var (source, count) = GenerateEngineTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new AvengerEngineBuildReport(
            EngineSubmodelPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            NacelleCount: 6,
            ReactorTurbineCount: 3,
            TextureFilesGenerated: 6);
    }

    public static List<MaterialDef> BuildEngineMaterials() =>
    [
        new() { Name = "eng_casing_tex",  Color = new Color4(0.88f, 0.90f, 0.94f, 1f), Roughness = 0.36f, Metallic = 0.80f, TexturePath = "textures/engine_casing_industrial.png", Tile = new Vec2(2, 1) },
        new() { Name = "eng_armor_sage",  Color = new Color4(0.95f, 0.96f, 0.95f, 1f), Roughness = 0.42f, Metallic = 0.58f, TexturePath = "textures/engine_armor_sage.png", Tile = new Vec2(2, 2) },
        new() { Name = "eng_armor_olive", Color = new Color4(0.95f, 0.96f, 0.94f, 1f), Roughness = 0.44f, Metallic = 0.55f, TexturePath = "textures/engine_armor_olive.png", Tile = new Vec2(2, 1) },
        new() { Name = "eng_radiator",    Color = new Color4(0.95f, 0.94f, 0.92f, 1f), Roughness = 0.48f, Metallic = 0.72f, TexturePath = "textures/engine_radiator_vent.png", Tile = new Vec2(1, 1) },
        new() { Name = "eng_hazard",      Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png", Tile = new Vec2(4, 1) },
        new() { Name = "eng_plasma_tex",  Color = new Color4(0.95f, 1.00f, 1.00f, 1f), Roughness = 0.12f, Metallic = 0.08f, Emissive = 4.2f, TexturePath = "textures/engine_plasma_core.png", Tile = new Vec2(1, 1) },
        new() { Name = "eng_gunmetal",    Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.38f, Metallic = 0.84f },
        new() { Name = "eng_scorched",    Color = new Color4(0.11f, 0.11f, 0.13f, 1f), Roughness = 0.62f, Metallic = 0.72f },
        new() { Name = "eng_chrome",      Color = new Color4(0.82f, 0.86f, 0.90f, 1f), Roughness = 0.16f, Metallic = 0.95f },
        new() { Name = "eng_copper_pipe", Color = new Color4(0.58f, 0.42f, 0.30f, 1f), Roughness = 0.32f, Metallic = 0.86f },
        new() { Name = "eng_plasma_core", Color = new Color4(0.45f, 0.96f, 1.00f, 1f), Roughness = 0.10f, Metallic = 0.05f, Emissive = 5.0f },
        new() { Name = "eng_reactor_hot", Color = new Color4(1.00f, 0.34f, 0.12f, 1f), Roughness = 0.22f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "eng_bus_cyan",    Color = new Color4(0.20f, 0.88f, 0.96f, 1f), Roughness = 0.20f, Metallic = 0.20f, Emissive = 2.4f }
    ];

    public static (string Source, int ElementCount) GenerateEngineTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER: INDUSTRIAL CAPITAL DRIVE MODULE");
        sb.AppendLine("# High-Resolution Modernized Replacement for Avenger_Engine.ldr");
        sb.AppendLine("# 6 Mass-Produced Industrial Fusion Nacelles (32-seg tapered nozzles,");
        sb.AppendLine("# 16 articulated thrust-vectoring petals, 8 hydraulic actuators, coolant pipes,");
        sb.AppendLine("# recessed plasma cores) + 3 Recessed Reactor Turbines + Textured Armor Core.");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        // Materials
        foreach (var mat in BuildEngineMaterials())
            Emit(mat);
        sb.AppendLine();

        // Layers
        Emit(new LayerDef { Name = "avenger_engines", Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        // =========================================================================
        // SUBMODEL 1: MASS-PRODUCED INDUSTRIAL CAPITAL THRUSTER NACELLE (32-SEG!)
        // =========================================================================
        sb.AppendLine("# --- Reusable High-Res Industrial Thruster Nacelle (instantiated 6x) ---");
        Emit(new SubmodelBegin { Name = "avenger_industrial_nacelle" });
        var nacelleEls = BuildSingleIndustrialNacelle();
        foreach (var el in nacelleEls) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // SUBMODEL 2: RECESSED REACTOR THERMAL EXHAUST TURBINE (instantiated 3x!)
        // =========================================================================
        sb.AppendLine("# --- Reusable Recessed Reactor Exhaust Turbine (replaces 3x red 4150ps1) ---");
        Emit(new SubmodelBegin { Name = "avenger_reactor_turbine" });
        var turbineEls = BuildReactorTurbine();
        foreach (var el in turbineEls) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN ENGINE BLOCK ASSEMBLY (centered at 0,0,0 -> mount at POS 0 0 -53)
        // =========================================================================
        sb.AppendLine("# --- 6x Mass-Produced Industrial Thruster Nacelles (4 Lower + 2 Upper) ---");
        Vec3[] nacelleCoords =
        [
            new(-9.0, -2.1, 0.0),
            new(-3.0, -2.1, 0.0),
            new( 3.0, -2.1, 0.0),
            new( 9.0, -2.1, 0.0),
            new(-3.0,  5.1, 0.0),
            new( 3.0,  5.1, 0.0)
        ];
        foreach (var p in nacelleCoords)
            Emit(new RefElement { Target = "#avenger_industrial_nacelle", Layer = "avenger_engines", Position = p, RotationDeg = Vec3.Zero });
        sb.AppendLine();

        sb.AppendLine("# --- 3x Recessed Reactor Heat-Exchange Turbines (Top Center + Outer Lower Flanks) ---");
        Vec3[] turbineCoords =
        [
            new( 0.0,  8.15, 3.6),
            new(-6.0,  1.05, 3.6),
            new( 6.0,  1.05, 3.6)
        ];
        foreach (var p in turbineCoords)
            Emit(new RefElement { Target = "#avenger_reactor_turbine", Layer = "avenger_engines", Position = p, RotationDeg = Vec3.Zero });
        sb.AppendLine();

        sb.AppendLine("# --- Sloped Trapezoidal Bulkhead Core, Armored Radiator Rails & Industrial Manifolds ---");
        var frameEls = BuildEngineeringCoreAndFrame();
        foreach (var el in frameEls) Emit(el);

        return (sb.ToString(), totalCount);
    }

    private static List<GeometryElement> BuildSingleIndustrialNacelle()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_engines";
        const int segs = 32;

        // 1. Forward Bolted Steel Mounting Flange Collar (Z = +11.8 -> +9.8)
        AddLoftedRingStrip(g, segs, z0: 11.8, r0: 2.94, z1: 10.2, r1: 2.98, mat: "eng_gunmetal", layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
        AddLoftedRingStrip(g, segs, z0: 10.2, r0: 2.98, z1: 9.7,  r1: 2.84, mat: "eng_hazard",   layer: L, uTiles: 3.0, v0: 0, v1: 1.0);
        // Forward cap plate sealing front face
        AddRadialDisc(g, segs, z: 11.8, rOuter: 2.94, faceForward: true, mat: "eng_gunmetal", layer: L);

        // 8 radial heavy cast mounting gusset lugs around forward bulkhead flange
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "eng_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 2.96, System.Math.Sin(rad) * 2.96, 10.8),
                Size = new Vec3(0.46, 0.38, 1.95),
                RotationDeg = new Vec3(0, 0, angDeg)
            });
        }

        // 2. Pressurized Main Turbine Compressor Drum (Z = +9.7 -> +1.4, R = 2.86, 32-seg textured!)
        AddLoftedRingStrip(g, segs, z0: 9.7, r0: 2.86, z1: 6.2, r1: 2.86, mat: "eng_casing_tex", layer: L, uTiles: 2.0, v0: 0.0, v1: 0.5);
        // Mid-drum heavy cast structural clamp band + sage armor collar
        AddLoftedRingStrip(g, segs, z0: 6.2, r0: 2.86, z1: 6.0, r1: 3.04, mat: "eng_gunmetal",   layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
        AddLoftedRingStrip(g, segs, z0: 6.0, r0: 3.04, z1: 4.8, r1: 3.04, mat: "eng_armor_sage", layer: L, uTiles: 2.0, v0: 0, v1: 0.3);
        AddLoftedRingStrip(g, segs, z0: 4.8, r0: 3.04, z1: 4.6, r1: 2.86, mat: "eng_gunmetal",   layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
        AddLoftedRingStrip(g, segs, z0: 4.6, r0: 2.86, z1: 1.4, r1: 2.86, mat: "eng_casing_tex", layer: L, uTiles: 2.0, v0: 0.5, v1: 1.0);

        // 4 External Industrial Propellant & Cryo-Coolant Pipe Manifolds on 45° diagonals (Z = +10.2 -> -6.8)
        foreach (double angDeg in new[] { 45.0, 135.0, 225.0, 315.0 })
        {
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            double ta = -sa, tb = ca; // tangent offset for twin parallel pipe!

            // Main armored propellant pipe along drum + cleanly hugging the steeper combustion cone
            Vec3 pFwd = new(ca * 3.00, sa * 3.00, 10.2);
            Vec3 pMid = new(ca * 3.00, sa * 3.00, 1.4);
            Vec3 pAft = new(ca * 2.12, sa * 2.12, -6.9);
            AddPipeSegment(g, pFwd, pMid, radius: 0.17, mat: "eng_copper_pipe", layer: L);
            AddPipeSegment(g, pMid, pAft, radius: 0.145, mat: "eng_copper_pipe", layer: L);

            // Secondary high-pressure chrome coolant line right beside it
            Vec3 cOff = new(ta * 0.28, tb * 0.28, 0);
            AddPipeSegment(g, pFwd + cOff, pMid + cOff, radius: 0.095, mat: "eng_chrome", layer: L);
            AddPipeSegment(g, pMid + cOff, pAft + cOff, radius: 0.085, mat: "eng_chrome", layer: L);

            // Pipe clamp saddle brackets seated snugly onto drum & tapered cone
            foreach (double cz in new[] { 8.4, 3.0, -2.8 })
            {
                double rCl = cz >= 1.4 ? 2.97 : 2.97 - (1.4 - cz) * (0.88 / 8.3);
                g.Add(new BoxElement
                {
                    Material = "eng_gunmetal",
                    Layer = L,
                    Position = new Vec3(ca * rCl + ta * 0.12, sa * rCl + tb * 0.12, cz),
                    Size = new Vec3(0.34, 0.72, 0.42),
                    RotationDeg = new Vec3(0, 0, angDeg)
                });
            }
        }

        // 4 Louvered Intercooler Heat-Exchanger Pods at 0°, 90°, 180°, 270° along the turbine drum
        foreach (double angDeg in new[] { 0.0, 90.0, 180.0, 270.0 })
        {
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            g.Add(new BoxElement
            {
                Material = "eng_gunmetal",
                Layer = L,
                Position = new Vec3(ca * 2.88, sa * 2.88, 7.9),
                Size = new Vec3(0.36, 1.35, 3.0),
                RotationDeg = new Vec3(0, 0, angDeg)
            });
            g.Add(new BoxElement
            {
                Material = "eng_radiator",
                Layer = L,
                Position = new Vec3(ca * 3.00, sa * 3.00, 7.9),
                Size = new Vec3(0.18, 1.12, 2.65),
                RotationDeg = new Vec3(0, 0, angDeg)
            });
        }

        // 3. Iconic Bold Tapered Conical Combustion & Magnetic Containment Cone (Z = +1.4 -> -7.2, R = 2.86 -> 1.92, 32-seg!)
        AddLoftedRingStrip(g, segs, z0: 1.4,  r0: 2.86, z1: -2.4, r1: 2.44, mat: "eng_casing_tex", layer: L, uTiles: 2.0, v0: 0.0, v1: 0.52);
        // Mid-cone armored containment coil collar + recessed cyan magnetic bus line
        AddLoftedRingStrip(g, segs, z0: -2.4, r0: 2.44, z1: -2.6, r1: 2.58, mat: "eng_gunmetal",    layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
        AddLoftedRingStrip(g, segs, z0: -2.6, r0: 2.58, z1: -2.95, r1: 2.56, mat: "eng_bus_cyan",   layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
        AddLoftedRingStrip(g, segs, z0: -2.95, r0: 2.56, z1: -3.45, r1: 2.42, mat: "eng_armor_olive", layer: L, uTiles: 2.0, v0: 0, v1: 0.3);
        AddLoftedRingStrip(g, segs, z0: -3.45, r0: 2.42, z1: -7.2, r1: 1.92, mat: "eng_casing_tex", layer: L, uTiles: 2.0, v0: 0.52, v1: 1.0);

        // Aft Gimbal Actuator Mounting Ring (Z = -7.2 -> -8.0)
        AddLoftedRingStrip(g, segs, z0: -7.2, r0: 1.92, z1: -7.4, r1: 2.16, mat: "eng_gunmetal", layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
        AddLoftedRingStrip(g, segs, z0: -7.4, r0: 2.16, z1: -7.85, r1: 2.16, mat: "eng_hazard",  layer: L, uTiles: 3.0, v0: 0, v1: 1.0);
        AddLoftedRingStrip(g, segs, z0: -7.85, r0: 2.16, z1: -8.05, r1: 1.94, mat: "eng_gunmetal", layer: L, uTiles: 2.0, v0: 0, v1: 0.2);

        // 8 Longitudinal Structural Stiffening Ribs hugging the exact tapered combustion cone!
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0 + 22.5;
            double rad = angDeg * System.Math.PI / 180.0;
            Vec3 rStart = new(System.Math.Cos(rad) * 2.88, System.Math.Sin(rad) * 2.88, 1.3);
            Vec3 rEnd = new(System.Math.Cos(rad) * 1.98, System.Math.Sin(rad) * 1.98, -7.1);
            AddAlignedBar(g, rStart, rEnd, width: 0.26, depth: 0.22, mat: "eng_gunmetal", layer: L);
        }

        // 4. 8 Angled Telescoping Hydraulic Thrust-Vectoring Actuators (Dark steel barrel + Chrome rod!)
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            Vec3 actA = new(ca * 2.22, sa * 2.22, -7.35);
            Vec3 actB = new(ca * 1.98, sa * 1.98, -11.05);
            Vec3 mid = Vec3.Lerp(actA, actB, 0.54);
            // Outer hydraulic barrel
            AddPipeSegment(g, actA, mid, radius: 0.135, mat: "eng_gunmetal", layer: L);
            // Gleaming chrome inner telescoping piston rod
            AddPipeSegment(g, mid, actB, radius: 0.080, mat: "eng_chrome", layer: L);
            // Bolted clevis mounting brackets cleanly seated on gimbal ring & outer petal ring
            g.Add(new BoxElement { Material = "eng_armor_sage", Layer = L, Position = actA, Size = new Vec3(0.30, 0.30, 0.36), RotationDeg = new Vec3(0, 0, angDeg) });
            g.Add(new BoxElement { Material = "eng_gunmetal",   Layer = L, Position = actB, Size = new Vec3(0.26, 0.26, 0.30), RotationDeg = new Vec3(0, 0, angDeg) });
        }

        // 5. 16 Overlapping Convergent Articulated "Turkey-Feather" Nozzle Petals (Z = -7.9 -> -12.2)!
        const int petals = 16;
        for (int i = 0; i < petals; i++)
        {
            double angDeg = i * (360.0 / petals);
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            // Alternate slightly in radius for authentic overlapping mechanical feathers, tapering inward!
            double rFwd = (i % 2 == 0) ? 2.04 : 1.97;
            double rAft = (i % 2 == 0) ? 1.86 : 1.79;
            string pMat = (i % 2 == 0) ? "eng_gunmetal" : "eng_scorched";

            Vec3 pStart = new(ca * rFwd, sa * rFwd, -7.95);
            Vec3 pEnd   = new(ca * rAft, sa * rAft, -12.15);
            AddAlignedBar(g, pStart, pEnd, width: 0.78, depth: 0.13, mat: pMat, layer: L);

            // Reinforced olive trailing-edge trim tab hugging each petal tip
            Vec3 tabA = Vec3.Lerp(pStart, pEnd, 0.85) + new Vec3(ca * 0.05, sa * 0.05, 0);
            Vec3 tabB = pEnd + new Vec3(ca * 0.05, sa * 0.05, 0);
            AddAlignedBar(g, tabA, tabB, width: 0.62, depth: 0.11, mat: "eng_armor_olive", layer: L);
        }

        // 6. Deep 3D Recessed Heat-Scorched Inner Exhaust Throat (real hollow 3D nozzle depth!)
        // Outer nozzle rim lip ring connecting outer petal rim to inner scorched throat
        AddAnnularRing(g, segs, z: -12.15, rInner: 1.66, rOuter: 1.88, faceAft: true, mat: "eng_scorched", layer: L);
        // Inner tapered throat wall (normals facing INWARD!)
        AddLoftedRingStrip(g, segs, z0: -12.15, r0: 1.66, z1: -9.10, r1: 1.44, mat: "eng_scorched", layer: L, uTiles: 2.0, v0: 0, v1: 1.0, inwardNormals: true);

        // 7. Recessed Magnetic Plasma Containment Core + 6 Stator Vanes + Glowing Central Injector Spike!
        AddRadialDisc(g, segs, z: -9.12, rOuter: 1.46, faceForward: false, mat: "eng_plasma_tex", layer: L);

        // Glowing inner containment halo ring halfway down the throat
        AddLoftedRingStrip(g, segs, z0: -9.65, r0: 1.47, z1: -9.15, r1: 1.43, mat: "eng_plasma_core", layer: L, uTiles: 1.0, v0: 0, v1: 1.0, inwardNormals: true);

        // 6 radial dark magnetic containment stator vanes inside the exhaust throat
        for (int i = 0; i < 6; i++)
        {
            double angDeg = i * 60.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "eng_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 0.94, System.Math.Sin(rad) * 0.94, -9.50),
                Size = new Vec3(1.12, 0.13, 0.52),
                RotationDeg = new Vec3(0, 0, angDeg)
            });
        }

        // Central glowing plasma injector spike cone projecting down the center of the throat!
        AddLoftedRingStrip(g, 18, z0: -9.12, r0: 0.50, z1: -10.85, r1: 0.21, mat: "eng_gunmetal", layer: L, uTiles: 1, v0: 0, v1: 1);
        AddLoftedRingStrip(g, 18, z0: -10.85, r0: 0.21, z1: -11.55, r1: 0.04, mat: "eng_plasma_core", layer: L, uTiles: 1, v0: 0, v1: 1);

        return g;
    }

    private static List<GeometryElement> BuildReactorTurbine()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_engines";
        const int segs = 24;

        // Open-top hollow bolted circular armored cowling housing (vertical Y axis!)
        // Outer housing skirt (Y = -0.10 -> +0.72, R = 2.16)
        AddVerticalRingWall(g, segs, y0: -0.10, r0: 2.16, y1: 0.72, r1: 2.16, mat: "eng_gunmetal", layer: L, inwardNormals: false);
        // Inner recessed turbine well wall (Y = +0.72 -> +0.36, R = 1.72, facing INWARD!)
        AddVerticalRingWall(g, segs, y0: 0.36, r0: 1.72, y1: 0.72, r1: 1.72, mat: "eng_scorched", layer: L, inwardNormals: true);
        // Top armored sage bezel rim (open ring so glowing red core shines straight out!)
        AddHorizontalAnnularRing(g, segs, y: 0.72, rInner: 1.72, rOuter: 2.22, faceUp: true, mat: "eng_armor_sage", layer: L);
        AddVerticalRingWall(g, segs, y0: 0.62, r0: 2.22, y1: 0.72, r1: 2.22, mat: "eng_armor_sage", layer: L, inwardNormals: false);

        // 8 perimeter heavy bolted rim clamps around bezel
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "eng_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 2.02, 0.74, System.Math.Sin(rad) * 2.02),
                Size = new Vec3(0.32, 0.14, 0.24),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
        }

        // Openly visible glowing red-orange industrial reactor heat-exchanger core bed (honors red 4150ps1!)
        g.Add(new CylElement { Material = "eng_reactor_hot", Layer = L, Position = new Vec3(0, 0.32, 0), Radius = 1.74, Length = 0.22, Segments = segs });

        // Central turbine rotor hub
        g.Add(new CylElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(0, 0.56, 0), Radius = 0.44, Length = 0.36, Segments = 14 });
        g.Add(new CylElement { Material = "eng_chrome",   Layer = L, Position = new Vec3(0, 0.77, 0), Radius = 0.20, Length = 0.12, Segments = 12 });

        // 12 pitched dark gunmetal turbine blades with open spacing so the crimson-orange core glows brightly between them!
        for (int i = 0; i < 12; i++)
        {
            double angDeg = i * 30.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "eng_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 1.04, 0.56, System.Math.Sin(rad) * 1.04),
                Size = new Vec3(1.18, 0.08, 0.22),
                RotationDeg = new Vec3(26, -angDeg, 0)
            });
        }

        // Protective cross blast-bars across top of turbine opening
        g.Add(new BoxElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(0, 0.76, 0), Size = new Vec3(3.5, 0.10, 0.14) });
        g.Add(new BoxElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(0, 0.76, 0), Size = new Vec3(0.14, 0.10, 3.5) });

        return g;
    }

    private static List<GeometryElement> BuildEngineeringCoreAndFrame()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_engines";

        // 1. Sloped Trapezoidal Forward Stern Bulkhead (matching Avenger_Engine.ldr's exact silhouette!)
        // Lower wide bulkhead spanning all 4 lower nacelles
        g.Add(new BoxElement { Material = "eng_armor_sage", Layer = L, Position = new Vec3(0, -1.6, 9.8), Size = new Vec3(21.6, 7.2, 5.2) });
        // Upper narrow bulkhead spanning the 2 upper nacelles
        g.Add(new BoxElement { Material = "eng_armor_sage", Layer = L, Position = new Vec3(0, 4.8, 9.8), Size = new Vec3(11.6, 6.2, 5.2) });
        // Sloped left & right armored transition wedges linking lower wide bulkhead to upper narrow deck!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new WedgeElement
            {
                Material = "eng_armor_sage",
                Layer = L,
                Position = new Vec3(side * 8.2, 4.6, 9.8),
                Size = new Vec3(5.2, 5.8, 5.0),
                RotationDeg = new Vec3(0, side > 0 ? 90 : -90, 0)
            });
            // Heavy sloped diagonal cast-steel armor rib hugging the outer trapezoid cheek slope!
            Vec3 cheekTop = new(side * 5.8, 7.5, 9.8);
            Vec3 cheekBot = new(side * 10.7, 1.9, 9.8);
            AddAlignedBar(g, cheekTop, cheekBot, width: 0.55, depth: 0.45, mat: "eng_gunmetal", layer: L);
            // Recessed armored inspection louver panel mounted cleanly on each sloped bulkhead cheek
            Vec3 cheekMid = Vec3.Lerp(cheekTop, cheekBot, 0.50);
            AddAlignedBar(g, Vec3.Lerp(cheekTop, cheekBot, 0.25) + new Vec3(0, 0, -1.4), Vec3.Lerp(cheekTop, cheekBot, 0.75) + new Vec3(0, 0, -1.4), width: 1.65, depth: 0.26, mat: "eng_radiator", layer: L);
            // Flush vertical aft bulkhead stiffening ribs tucked cleanly below the sloped cheek edge
            g.Add(new BoxElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(side * 6.0, 0.9, 7.1), Size = new Vec3(0.70, 5.8, 0.72) });
            g.Add(new BoxElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(side * 10.6, -1.6, 7.1), Size = new Vec3(0.62, 6.4, 0.72) });
            _ = cheekMid;
        }

        // Central spine manifold block bridging between the 2 upper & 2 inner lower nacelles
        g.Add(new BoxElement { Material = "eng_casing_tex", Layer = L, Position = new Vec3(0, 1.6, 3.8), Size = new Vec3(3.4, 11.2, 11.4) });
        g.Add(new BoxElement { Material = "eng_radiator",   Layer = L, Position = new Vec3(0, 1.6, -1.95), Size = new Vec3(2.8, 4.6, 0.35) });
        // Twin inter-nacelle armored manifold blocks under outer reactor turbines
        foreach (double side in new[] { -1.0, 1.0 })
            g.Add(new BoxElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(side * 6.0, -1.5, 4.4), Size = new Vec3(3.2, 4.6, 9.6) });

        // 2. Iconic Dorsal Armored Olive Radiator Rails bolted tightly onto the upper nacelles!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double rx = side * 3.0;
            // Main armored olive radiator rail beam resting flush over upper nacelle crown, ending cleanly over cone taper!
            g.Add(new BoxElement { Material = "eng_armor_olive", Layer = L, Position = new Vec3(rx, 8.42, 2.2), Size = new Vec3(2.15, 0.88, 16.4) });
            g.Add(new WedgeElement { Material = "eng_armor_olive", Layer = L, Position = new Vec3(rx, 8.42, -6.9), Size = new Vec3(2.05, 0.84, 1.8), RotationDeg = new Vec3(0, 180, 0) });
            // Recessed industrial heat-exchanger louver strip along top of each dorsal rail
            g.Add(new BoxElement { Material = "eng_radiator", Layer = L, Position = new Vec3(rx, 8.88, 2.2), Size = new Vec3(1.45, 0.14, 13.8) });
            // 3 Heavy bolted stanchion pylons clamping each dorsal rail cleanly down onto the upper nacelle drum & cone collar!
            foreach (double pz in new[] { 7.8, 2.2, -2.8 })
            {
                double hPylon = pz < 0 ? 1.10 : 0.74;
                double yPylon = 8.05 - (hPylon - 0.74) * 0.5;
                g.Add(new BoxElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(rx, yPylon, pz), Size = new Vec3(1.65, hPylon, 1.20) });
            }
            // Angled aft structural brace strut anchoring rail nose solidly to the aft combustion cone collar
            AddPipeSegment(g, new Vec3(rx, 8.02, -5.8), new Vec3(rx, 7.15, -3.6), radius: 0.16, mat: "eng_gunmetal", layer: L);
        }

        // Cross-feed industrial coolant pipes linking top reactor turbine to both upper nacelles!
        foreach (double pz in new[] { 6.2, 1.0 })
            AddPipeSegment(g, new Vec3(-3.0, 8.02, pz), new Vec3(3.0, 8.02, pz), radius: 0.24, mat: "eng_copper_pipe", layer: L);

        // 3. Iconic Sage Armored Bumper & Inter-Deck Structural Rails (honoring Avenger_Engine.ldr!)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Outer lower nacelle top armored fender rails (X = ±9.0, Y = +1.08) ending cleanly at cone shoulder
            g.Add(new BoxElement { Material = "eng_armor_sage", Layer = L, Position = new Vec3(side * 9.0, 1.08, 2.4), Size = new Vec3(2.15, 0.76, 15.8) });
            g.Add(new BoxElement { Material = "eng_radiator",   Layer = L, Position = new Vec3(side * 9.0, 1.48, 2.4), Size = new Vec3(1.35, 0.12, 13.0) });
            g.Add(new BoxElement { Material = "eng_hazard",     Layer = L, Position = new Vec3(side * 9.0, 1.08, -5.55), Size = new Vec3(2.18, 0.78, 0.35) });
            // Mid-deck inter-nacelle structural rails cleanly bridging lower & upper inner nacelles (X = ±3.0, Y = +1.50)
            g.Add(new BoxElement { Material = "eng_armor_sage", Layer = L, Position = new Vec3(side * 3.0, 1.50, 2.2), Size = new Vec3(2.30, 1.15, 16.0) });
            g.Add(new BoxElement { Material = "eng_hazard",     Layer = L, Position = new Vec3(side * 3.0, 1.50, -5.85), Size = new Vec3(2.36, 1.18, 0.42) });
            // Lower ventral keel skid armor rails underneath inner nacelles (X = ±3.0, Y = -5.28)
            g.Add(new BoxElement { Material = "eng_armor_sage", Layer = L, Position = new Vec3(side * 3.0, -5.28, 2.2), Size = new Vec3(2.25, 0.78, 16.0) });
            g.Add(new BoxElement { Material = "eng_hazard",     Layer = L, Position = new Vec3(side * 3.0, -5.28, -5.85), Size = new Vec3(2.28, 0.80, 0.38) });

            // Side Armored RCS Maneuvering Thruster Pods on outer stern flanks (upgrades 4x x978.dat clips!)
            g.Add(new BoxElement { Material = "eng_armor_olive", Layer = L, Position = new Vec3(side * 11.7, -1.6, 8.8), Size = new Vec3(1.45, 3.6, 3.8) });
            foreach (double ry in new[] { -2.5, -0.7 })
            {
                g.Add(new CylElement { Material = "eng_gunmetal", Layer = L, Position = new Vec3(side * 12.55, ry, 8.8), Radius = 0.46, Length = 0.85, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
                g.Add(new CylElement { Material = "eng_bus_cyan", Layer = L, Position = new Vec3(side * 12.98, ry, 8.8), Radius = 0.30, Length = 0.16, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
            }
        }

        // 4. Procedural Industrial GREEBLE Machinery Clusters on Top & Aft Bulkhead Faces
        g.Add(new GreebleElement
        {
            Material = "eng_armor_sage",
            AccentMaterial = "eng_gunmetal",
            Layer = L,
            Position = new Vec3(0, 7.95, 9.6),
            Size = new Vec3(8.6, 0.45, 4.4),
            Style = GreebleStyle.Panels,
            Density = 5,
            Height = 0.45,
            Seed = 9102
        });
        g.Add(new GreebleElement
        {
            Material = "eng_gunmetal",
            AccentMaterial = "eng_copper_pipe",
            Layer = L,
            Position = new Vec3(0, -5.35, 8.6),
            Size = new Vec3(14.0, 0.42, 4.6),
            Style = GreebleStyle.Ribs,
            Density = 5,
            Height = 0.42,
            Seed = 5431
        });

        return g;
    }

    // === High-Resolution Lofted Geometry Helpers (Explicit Cylindrical UVs!) ===

    private static void AddLoftedRingStrip(
        List<GeometryElement> g, int segs,
        double z0, double r0, double z1, double r1,
        string mat, string layer,
        double uTiles, double v0, double v1,
        bool inwardNormals = false)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            double u0 = (i / (double)segs) * uTiles;
            double u1 = ((i + 1) / (double)segs) * uTiles;

            Vec3 p00 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);

            if (!inwardNormals)
            {
                g.Add(new QuadElement
                {
                    Material = mat, Layer = layer,
                    P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                    HasExplicitUv = true,
                    Uv1 = new Vec2(u0, v0), Uv2 = new Vec2(u0, v1), Uv3 = new Vec2(u1, v1), Uv4 = new Vec2(u1, v0)
                });
            }
            else
            {
                g.Add(new QuadElement
                {
                    Material = mat, Layer = layer,
                    P1 = p00, P2 = p01, P3 = p11, P4 = p10,
                    HasExplicitUv = true,
                    Uv1 = new Vec2(u0, v0), Uv2 = new Vec2(u1, v0), Uv3 = new Vec2(u1, v1), Uv4 = new Vec2(u0, v1)
                });
            }
        }
    }

    private static void AddAnnularRing(
        List<GeometryElement> g, int segs, double z, double rInner, double rOuter, bool faceAft, string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 in0 = new(System.Math.Cos(a0) * rInner, System.Math.Sin(a0) * rInner, z);
            Vec3 in1 = new(System.Math.Cos(a1) * rInner, System.Math.Sin(a1) * rInner, z);
            Vec3 out1 = new(System.Math.Cos(a1) * rOuter, System.Math.Sin(a1) * rOuter, z);
            Vec3 out0 = new(System.Math.Cos(a0) * rOuter, System.Math.Sin(a0) * rOuter, z);

            if (faceAft)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = in0, P3 = in1, P4 = out1 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = out1, P3 = in1, P4 = in0 });
        }
    }

    private static void AddRadialDisc(
        List<GeometryElement> g, int segs, double z, double rOuter, bool faceForward, string mat, string layer)
    {
        Vec3 center = new(0, 0, z);
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
            Vec3 p0 = new(c0 * rOuter, s0 * rOuter, z);
            Vec3 p1 = new(c1 * rOuter, s1 * rOuter, z);
            Vec2 uvC = new(0.5, 0.5);
            Vec2 uv0 = new(0.5 + c0 * 0.5, 0.5 + s0 * 0.5);
            Vec2 uv1 = new(0.5 + c1 * 0.5, 0.5 + s1 * 0.5);

            if (faceForward)
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = center, P2 = p0, P3 = p1, HasExplicitUv = true, Uv1 = uvC, Uv2 = uv0, Uv3 = uv1 });
            else
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = center, P2 = p1, P3 = p0, HasExplicitUv = true, Uv1 = uvC, Uv2 = uv1, Uv3 = uv0 });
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
        g.Add(new CylElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Radius = radius, Length = len + radius * 0.6, Segments = 12, RotationDeg = rot });
    }

    private static void AddVerticalRingWall(
        List<GeometryElement> g, int segs,
        double y0, double r0, double y1, double r1,
        string mat, string layer,
        bool inwardNormals)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(System.Math.Cos(a0) * r0, y0, System.Math.Sin(a0) * r0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, y0, System.Math.Sin(a1) * r0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, y1, System.Math.Sin(a1) * r1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, y1, System.Math.Sin(a0) * r1);

            if (!inwardNormals)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p01, P3 = p11, P4 = p10 });
        }
    }

    private static void AddHorizontalAnnularRing(
        List<GeometryElement> g, int segs, double y, double rInner, double rOuter, bool faceUp, string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 in0 = new(System.Math.Cos(a0) * rInner, y, System.Math.Sin(a0) * rInner);
            Vec3 in1 = new(System.Math.Cos(a1) * rInner, y, System.Math.Sin(a1) * rInner);
            Vec3 out1 = new(System.Math.Cos(a1) * rOuter, y, System.Math.Sin(a1) * rOuter);
            Vec3 out0 = new(System.Math.Cos(a0) * rOuter, y, System.Math.Sin(a0) * rOuter);

            if (faceUp)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = in0, P3 = in1, P4 = out1 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = out1, P3 = in1, P4 = in0 });
        }
    }

    private static void AddAlignedBar(List<GeometryElement> g, Vec3 a, Vec3 b, double width, double depth, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.02) return;
        Vec3 dir = delta / len;
        Vec3 radial = new Vec3((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5, 0).Normalized();
        if (radial.LengthSquared < 1e-6) radial = Vec3.UnitY;
        Vec3 side = Vec3.Cross(radial, dir).Normalized();
        Vec3 up = Vec3.Cross(dir, side).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, side, up, dir).ExtractEulerDeg();
        g.Add(new BoxElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Size = new Vec3(width, depth, len), RotationDeg = rot });
    }
}

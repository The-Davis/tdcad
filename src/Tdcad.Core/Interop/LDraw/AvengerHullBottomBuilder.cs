using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerHullBottomBuildReport(
    string HullBottomSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int VentralEmitterCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the standalone, high-resolution, monolithic shipyard-forged industrial lower hull module
/// (`Avenger_Hull_Bottom_Modernized.tdcad`) faithfully replacing `Avenger_Hull_Bottom.ldr`.
/// Eliminates all LEGO studs and stepped brick seams with continuous lofted armored hull plating,
/// custom procedural naval armor PNG textures, heavy keel box-girders &amp; conduit trunks,
/// 4 recessed ventral condenser/sensor emitters with lateral heat-exchanger pods,
/// reinforced ventral Hellgun barbette, beveled aft engineering citadel with armored drop-bay doors,
/// flank sponson buttresses, and ventral RCS thruster clusters.
/// </summary>
public static class AvengerHullBottomBuilder
{
    public const string HullBottomSubmodelFileName = "Avenger_Hull_Bottom_Modernized.tdcad";

    // Mount coordinates in centered Avenger_Modernized.tdcad space (top mating deck at Y = -5.5, Z = -44.9..+63.1 -> center Z = +9.1)
    public static readonly Vec3 DefaultMountPositionInAvenger = new(0.0, -5.5, 9.1);

    private readonly record struct HullStation(
        double Z,
        double XDeck,
        double XMid,
        double YMid,
        double XKeel,
        double YKeel);

    public static AvengerHullBottomBuildReport BuildStandaloneHullBottom(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateAvengerHullBottomTextures(texDir);
        // Also ensure shared engine_radiator_vent.png & engine_hazard_trim.png exist when built standalone
        if (!File.Exists(Path.Combine(texDir, "engine_radiator_vent.png")) ||
            !File.Exists(Path.Combine(texDir, "engine_hazard_trim.png")))
        {
            IndustrialTextureGenerator.GenerateAvengerEngineTextures(texDir);
        }

        string outPath = Path.Combine(modelDirectory, HullBottomSubmodelFileName);
        var (source, count) = GenerateHullBottomTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new AvengerHullBottomBuildReport(
            HullBottomSubmodelPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            VentralEmitterCount: 4,
            TextureFilesGenerated: 5);
    }

    public static List<MaterialDef> BuildHullBottomMaterials() =>
    [
        new() { Name = "hb_armor_sage",   Color = new Color4(0.96f, 0.97f, 0.96f, 1f), Roughness = 0.42f, Metallic = 0.60f, TexturePath = "textures/hull_armor_sage_plates.png", Tile = new Vec2(1, 1) },
        new() { Name = "hb_armor_olive",  Color = new Color4(0.95f, 0.96f, 0.94f, 1f), Roughness = 0.45f, Metallic = 0.58f, TexturePath = "textures/hull_armor_olive_heavy.png", Tile = new Vec2(1, 1) },
        new() { Name = "hb_keel_tex",     Color = new Color4(0.90f, 0.92f, 0.95f, 1f), Roughness = 0.40f, Metallic = 0.80f, TexturePath = "textures/hull_keel_gunmetal.png",     Tile = new Vec2(1, 1) },
        new() { Name = "hb_bay_door",     Color = new Color4(0.96f, 0.96f, 0.95f, 1f), Roughness = 0.44f, Metallic = 0.65f, TexturePath = "textures/hull_ventral_bay_door.png",  Tile = new Vec2(1, 1) },
        new() { Name = "hb_emitter_tex",  Color = new Color4(0.95f, 1.00f, 1.00f, 1f), Roughness = 0.20f, Metallic = 0.30f, Emissive = 2.8f, TexturePath = "textures/hull_sensor_emitter.png", Tile = new Vec2(1, 1) },
        new() { Name = "hb_radiator",     Color = new Color4(0.95f, 0.94f, 0.92f, 1f), Roughness = 0.48f, Metallic = 0.72f, Emissive = 0.28f, TexturePath = "textures/engine_radiator_vent.png",   Tile = new Vec2(1, 1) },
        new() { Name = "hb_hazard",       Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png",     Tile = new Vec2(2, 1) },
        new() { Name = "hb_gunmetal",     Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.38f, Metallic = 0.84f },
        new() { Name = "hb_dark_steel",   Color = new Color4(0.13f, 0.14f, 0.17f, 1f), Roughness = 0.52f, Metallic = 0.76f },
        new() { Name = "hb_chrome",       Color = new Color4(0.80f, 0.84f, 0.88f, 1f), Roughness = 0.18f, Metallic = 0.94f },
        new() { Name = "hb_copper",       Color = new Color4(0.58f, 0.42f, 0.30f, 1f), Roughness = 0.32f, Metallic = 0.86f },
        new() { Name = "hb_nav_cyan",     Color = new Color4(0.22f, 0.90f, 1.00f, 1f), Roughness = 0.18f, Metallic = 0.15f, Emissive = 2.8f },
        new() { Name = "hb_dock_amber",   Color = new Color4(1.00f, 0.72f, 0.24f, 1f), Roughness = 0.20f, Metallic = 0.15f, Emissive = 2.6f }
    ];

    public static (string Source, int ElementCount) GenerateHullBottomTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER: INDUSTRIAL LOWER HULL MODULE");
        sb.AppendLine("# High-Resolution Monolithic Replacement for Avenger_Hull_Bottom.ldr");
        sb.AppendLine("# Smooth lofted warship armor hull (zero LEGO studs/steps), custom naval PNG");
        sb.AppendLine("# hull plating, heavy keel box-girder & conduit trunks, 4 recessed ventral");
        sb.AppendLine("# condenser/emitter domes, armored engineering citadel & ventral drop-bay.");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildHullBottomMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = "avenger_hull_bottom", Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // =========================================================================
        // SUBMODEL 1: RECESSED VENTRAL CONDENSER / SHIELD-EMITTER DOME (4x)
        // =========================================================================
        sb.AppendLine("# --- Reusable Recessed Ventral Condenser/Emitter Dome + Lateral Intercoolers (4x) ---");
        Emit(new SubmodelBegin { Name = "avenger_ventral_emitter" });
        foreach (var el in BuildVentralEmitterAssembly())
            Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // SUBMODEL 2: VENTRAL RCS MANEUVERING THRUSTER POD (4x)
        // =========================================================================
        sb.AppendLine("# --- Reusable Ventral RCS Maneuvering Thruster Pod (4x) ---");
        Emit(new SubmodelBegin { Name = "avenger_ventral_rcs" });
        foreach (var el in BuildVentralRcsPod())
            Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN LOWER HULL ASSEMBLY (Mount at POS 0 -5.5 9.1 in Avenger_Modernized)
        // =========================================================================
        sb.AppendLine("# --- Monolithic Lofted Capital-Ship Lower Hull Shell (Stern -54m -> Bow +54m) ---");
        foreach (var el in BuildMonolithicHullShell())
            Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Heavy Structural Keel Box-Girder, Sloped Frame Ribs & Conduit Trunks ---");
        foreach (var el in BuildKeelSpineAndRibs())
            Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- 4x Recessed Ventral Condenser/Emitter Assemblies along Midship Keel ---");
        // Positioned evenly between aft citadel & forward ventral bow Hellgun (honors Avenger_Hull_Bottom.ldr!)
        foreach (double ez in new[] { -8.0, 4.0, 16.0, 28.0 })
            Emit(new RefElement { Target = "#avenger_ventral_emitter", Layer = "avenger_hull_bottom", Position = new Vec3(0, -4.45, ez), RotationDeg = Vec3.Zero });
        sb.AppendLine();

        sb.AppendLine("# --- Reinforced Mid-Aft Ventral Engineering Citadel, Drop-Bay & Hellgun Barbette ---");
        foreach (var el in BuildAftCitadelAndDetails())
            Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- 4x Ventral RCS Thruster Pods (Seated Flush on 45° Bow & Stern Hull Cheeks) ---");
        Emit(new RefElement { Target = "#avenger_ventral_rcs", Layer = "avenger_hull_bottom", Position = new Vec3(-4.35, -2.35, 46.2), RotationDeg = new Vec3(0, 0, -45) });
        Emit(new RefElement { Target = "#avenger_ventral_rcs", Layer = "avenger_hull_bottom", Position = new Vec3( 4.35, -2.35, 46.2), RotationDeg = new Vec3(0, 0,  45) });
        Emit(new RefElement { Target = "#avenger_ventral_rcs", Layer = "avenger_hull_bottom", Position = new Vec3(-8.35, -2.35, -48.5), RotationDeg = new Vec3(0, 0, -45) });
        Emit(new RefElement { Target = "#avenger_ventral_rcs", Layer = "avenger_hull_bottom", Position = new Vec3( 8.35, -2.35, -48.5), RotationDeg = new Vec3(0, 0,  45) });

        return (sb.ToString(), totalCount);
    }

    private static HullStation[] GetHullStations() =>
    [
        // Stern engine-block interface (world Z = -44.9) -> wide 20m aft hull
        new(-54.0, XDeck: 10.0, XMid: 10.0, YMid: -0.95, XKeel: 7.4, YKeel: -3.35),
        new(-46.5, XDeck: 10.0, XMid: 10.0, YMid: -1.00, XKeel: 6.9, YKeel: -3.85),
        new(-21.0, XDeck: 10.0, XMid: 10.0, YMid: -1.00, XKeel: 6.9, YKeel: -3.85),
        // Smooth monolithic diagonal flare transition into slender forward warship fuselage
        new(-14.5, XDeck:  6.0, XMid:  6.0, YMid: -1.00, XKeel: 3.1, YKeel: -3.85),
        new( 43.5, XDeck:  6.0, XMid:  6.0, YMid: -1.00, XKeel: 3.1, YKeel: -3.85),
        // Swept armored prow chin tapering cleanly underneath bow lance (world Z = +63.1)
        new( 49.8, XDeck:  5.3, XMid:  5.1, YMid: -0.90, XKeel: 2.3, YKeel: -3.30),
        new( 54.0, XDeck:  3.0, XMid:  2.7, YMid: -0.45, XKeel: 1.3, YKeel: -1.45)
    ];

    private static List<GeometryElement> BuildMonolithicHullShell()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_bottom";
        var st = GetHullStations();

        // Scale for consistent naval hull armor plate UVs (~16m per 1024px texture tile)
        const double uvScale = 1.0 / 16.0;

        for (int i = 0; i < st.Length - 1; i++)
        {
            var a = st[i];
            var b = st[i + 1];
            double zLen = b.Z - a.Z;
            // Subdivide long sections longitudinally (~12m bays) for clean wireframe density & crisp UV continuity
            int zSteps = System.Math.Max(1, (int)System.Math.Round(zLen / 12.0));

            for (int k = 0; k < zSteps; k++)
            {
                double t0 = k / (double)zSteps;
                double t1 = (k + 1) / (double)zSteps;
                var s0 = LerpStation(a, b, t0);
                var s1 = LerpStation(a, b, t1);

                double u0 = (s0.Z + 54.0) * uvScale;
                double u1 = (s1.Z + 54.0) * uvScale;

                // 1. PORT (+X) & STARBOARD (-X) UPPER VERTICAL ARMOR CHINE BELT (y = 0 -> yMid)
                // Right side (+X): outward normal points +X (or +X/+Z on bevel)
                // Quad order (p00, p01, p11, p10) where p00=(s0,top), p01=(s0,mid), p11=(s1,mid), p10=(s1,top):
                // e1 = p01 - p00 = (0, -dy, 0) [-Y]; e2 = p10 - p00 = (0, 0, +dz) [+Z]; Cross(-Y, +Z) = -X (INWARD!)
                // So for +X OUTWARD normal: (p00, p10, p11, p01) -> Cross(+Z, -Y) = +X!!
                AddUvQuad(g, "hb_armor_olive", L,
                    new Vec3(s0.XDeck, 0.0, s0.Z),
                    new Vec3(s1.XDeck, 0.0, s1.Z),
                    new Vec3(s1.XMid, s1.YMid, s1.Z),
                    new Vec3(s0.XMid, s0.YMid, s0.Z),
                    new Vec2(u0, 0.0), new Vec2(u1, 0.0), new Vec2(u1, 0.25), new Vec2(u0, 0.25));

                // Left side (-X): outward normal points -X -> reverse order: (p00, p01, p11, p10)!
                AddUvQuad(g, "hb_armor_olive", L,
                    new Vec3(-s0.XDeck, 0.0, s0.Z),
                    new Vec3(-s0.XMid, s0.YMid, s0.Z),
                    new Vec3(-s1.XMid, s1.YMid, s1.Z),
                    new Vec3(-s1.XDeck, 0.0, s1.Z),
                    new Vec2(u0, 0.0), new Vec2(u0, 0.25), new Vec2(u1, 0.25), new Vec2(u1, 0.0));

                // 2. MONOLITHIC SLOPED ARMORED HULL CHEEKS (yMid -> yKeel) — Smooth seamless warship plates!
                double vCheek = 0.65;
                // Right cheek (+X, -Y outward normal): (s0.mid, s1.mid, s1.keel, s0.keel)
                AddUvQuad(g, "hb_armor_sage", L,
                    new Vec3(s0.XMid, s0.YMid, s0.Z),
                    new Vec3(s1.XMid, s1.YMid, s1.Z),
                    new Vec3(s1.XKeel, s1.YKeel, s1.Z),
                    new Vec3(s0.XKeel, s0.YKeel, s0.Z),
                    new Vec2(u0, 0.0), new Vec2(u1, 0.0), new Vec2(u1, vCheek), new Vec2(u0, vCheek));

                // Left cheek (-X, -Y outward normal): (s0.mid, s0.keel, s1.keel, s1.mid)
                AddUvQuad(g, "hb_armor_sage", L,
                    new Vec3(-s0.XMid, s0.YMid, s0.Z),
                    new Vec3(-s0.XKeel, s0.YKeel, s0.Z),
                    new Vec3(-s1.XKeel, s1.YKeel, s1.Z),
                    new Vec3(-s1.XMid, s1.YMid, s1.Z),
                    new Vec2(u0, 0.0), new Vec2(u0, vCheek), new Vec2(u1, vCheek), new Vec2(u1, 0.0));

                // 3. FLAT VENTRAL KEEL BELLY PLATE (-XKeel -> +XKeel, normal pointing DOWN -Y!)
                // p1=(-x, y, z0), p2=(+x, y, z0), p3=(+x, y, z1), p4=(-x, y, z1):
                // e1=(+dx, 0, 0), e2=(0, 0, +dz); Cross(+X, +Z) = -Y (OUTWARD DOWN!)
                double vKeel = (s0.XKeel + s1.XKeel) * uvScale;
                AddUvQuad(g, "hb_keel_tex", L,
                    new Vec3(-s0.XKeel, s0.YKeel, s0.Z),
                    new Vec3( s0.XKeel, s0.YKeel, s0.Z),
                    new Vec3( s1.XKeel, s1.YKeel, s1.Z),
                    new Vec3(-s1.XKeel, s1.YKeel, s1.Z),
                    new Vec2(u0, 0.0), new Vec2(u0, vKeel), new Vec2(u1, vKeel), new Vec2(u1, 0.0));

                // 4. TOP SEALING MATING DECK (y = 0, normal pointing UP +Y -> seals flush into Avenger_Hull_Top!)
                // e1=(0,0,+dz), e2=(+dx,0,0); Cross(+Z, +X) = +Y (UP!)
                AddUvQuad(g, "hb_dark_steel", L,
                    new Vec3(-s0.XDeck, 0.0, s0.Z),
                    new Vec3(-s1.XDeck, 0.0, s1.Z),
                    new Vec3( s1.XDeck, 0.0, s1.Z),
                    new Vec3( s0.XDeck, 0.0, s0.Z),
                    new Vec2(u0, 0.0), new Vec2(u1, 0.0), new Vec2(u1, 1.0), new Vec2(u0, 1.0));
            }
        }

        // 5. SOLID STERN TRANSOM BULKHEAD (z = -54.0, normal facing AFT -Z)
        var stern = st[0];
        // Upper rect (0 -> yMid): Cross(+X, -Y) = -Z (AFT!)
        AddUvQuad(g, "hb_armor_olive", L,
            new Vec3(-stern.XDeck, 0.0, stern.Z),
            new Vec3( stern.XDeck, 0.0, stern.Z),
            new Vec3( stern.XMid, stern.YMid, stern.Z),
            new Vec3(-stern.XMid, stern.YMid, stern.Z),
            new Vec2(0, 0), new Vec2(1.2, 0), new Vec2(1.2, 0.25), new Vec2(0, 0.25));
        // Lower trapezoid (yMid -> yKeel): Cross(+X, -Y) = -Z (AFT!)
        AddUvQuad(g, "hb_armor_sage", L,
            new Vec3(-stern.XMid, stern.YMid, stern.Z),
            new Vec3( stern.XMid, stern.YMid, stern.Z),
            new Vec3( stern.XKeel, stern.YKeel, stern.Z),
            new Vec3(-stern.XKeel, stern.YKeel, stern.Z),
            new Vec2(0, 0), new Vec2(1.2, 0), new Vec2(0.95, 0.5), new Vec2(0.25, 0.5));

        // 6. SOLID BEVELED BOW PROW CHIN PLATE (z = +54.0, normal facing FORWARD +Z)
        var bow = st[^1];
        // Cross(-Y, +X) = +Z (FORWARD!)
        AddUvQuad(g, "hb_armor_olive", L,
            new Vec3(-bow.XDeck, 0.0, bow.Z),
            new Vec3(-bow.XMid, bow.YMid, bow.Z),
            new Vec3( bow.XMid, bow.YMid, bow.Z),
            new Vec3( bow.XDeck, 0.0, bow.Z),
            new Vec2(0, 0), new Vec2(0, 0.2), new Vec2(0.5, 0.2), new Vec2(0.5, 0));
        AddUvQuad(g, "hb_armor_sage", L,
            new Vec3(-bow.XMid, bow.YMid, bow.Z),
            new Vec3(-bow.XKeel, bow.YKeel, bow.Z),
            new Vec3( bow.XKeel, bow.YKeel, bow.Z),
            new Vec3( bow.XMid, bow.YMid, bow.Z),
            new Vec2(0, 0), new Vec2(0.15, 0.4), new Vec2(0.65, 0.4), new Vec2(0.8, 0));

        // 7. Recessed Top Mating Coaming Collar (+0.45m up into upper hull so seam is 100% light-tight!)
        g.Add(new BoxElement { Material = "hb_dark_steel", Layer = L, Position = new Vec3(0, 0.25, 14.0),  Size = new Vec3(11.4, 0.55, 62.0) });
        g.Add(new BoxElement { Material = "hb_dark_steel", Layer = L, Position = new Vec3(0, 0.25, -36.5), Size = new Vec3(19.2, 0.55, 34.0) });

        return g;
    }

    private static List<GeometryElement> BuildKeelSpineAndRibs()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_bottom";

        // 1. Heavy Cast-Steel Forward Keel Box-Girder Spine (z = -15 -> +48.5, y = -3.85 -> -4.42)
        g.Add(new BoxElement { Material = "hb_keel_tex",   Layer = L, Position = new Vec3(0, -4.12, 17.5), Size = new Vec3(3.35, 0.58, 63.0) });
        // Forward armored bow icebreaker / ramming keel skeg sweeping seamlessly up into the prow chin!
        g.Add(new WedgeElement
        {
            Material = "hb_armor_olive",
            Layer = L,
            Position = new Vec3(0, -3.55, 50.8),
            Size = new Vec3(2.85, 1.85, 5.8),
            RotationDeg = new Vec3(0, 0, 180)
        });
        g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(0, -2.55, 53.6), Size = new Vec3(1.55, 1.45, 1.2) });

        // 2. Twin Industrial External Propellant & Cryo-Coolant Pipe Trunks flanking the forward keel!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Copper propellant trunk + gleaming chrome coolant return pipe running cleanly along the keel chine
            AddPipeSegment(g, new Vec3(side * 2.15, -4.02, -16.0), new Vec3(side * 2.15, -4.02, 46.5), radius: 0.16, mat: "hb_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 2.52, -3.96, -15.5), new Vec3(side * 2.52, -3.96, 46.0), radius: 0.10, mat: "hb_chrome", layer: L);

            // Pipe saddle clamps every 8m
            for (double pz = -12.0; pz <= 44.0; pz += 8.0)
                g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(side * 2.32, -3.98, pz), Size = new Vec3(0.75, 0.34, 0.44) });

            // 3. Heavy Sloped Structural Hull Armor Ribs hugging the monolithic cheek slope!
            // Forward hull ribs (z = -12 -> +42, every 6m)
            for (double rz = -12.0; rz <= 42.0; rz += 6.0)
            {
                Vec3 rTop = new(side * 5.95, -1.05, rz);
                Vec3 rBot = new(side * 3.15, -3.82, rz);
                AddCheekRib(g, rTop, rBot, thicknessZ: 0.42, outHeight: 0.26, mat: "hb_gunmetal", layer: L);
            }

            // Wide aft hull ribs (z = -24 -> -48, every 6m)
            for (double rz = -24.0; rz >= -48.0; rz -= 6.0)
            {
                Vec3 rTop = new(side * 9.95, -1.05, rz);
                Vec3 rBot = new(side * 6.95, -3.82, rz);
                AddCheekRib(g, rTop, rBot, thicknessZ: 0.48, outHeight: 0.30, mat: "hb_gunmetal", layer: L);
            }

            // 4. Heavy Diagonal Armored Shoulder Gusset Rib reinforcing the mid-hull flare (-21 -> -14.5)
            AddPipeSegment(g, new Vec3(side * 9.85, -1.2, -21.0), new Vec3(side * 6.05, -1.2, -14.5), radius: 0.24, mat: "hb_gunmetal", layer: L);
            AddPipeSegment(g, new Vec3(side * 6.95, -3.75, -21.0), new Vec3(side * 3.25, -3.75, -14.5), radius: 0.22, mat: "hb_gunmetal", layer: L);

            // 5. Recessed Longitudinal Upper Chine Trim Strakes + Subtle Cyan Running-Light Accent Bars!
            g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(side * 6.04, -0.52, 14.5), Size = new Vec3(0.24, 0.36, 56.0) });
            g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(side * 10.04, -0.52, -37.0), Size = new Vec3(0.28, 0.40, 32.0) });

            foreach (double lz in new[] { 38.0, 22.0, 6.0, -28.0, -44.0 })
            {
                double lx = lz > -15.0 ? side * 6.16 : side * 10.16;
                g.Add(new BoxElement { Material = "hb_nav_cyan", Layer = L, Position = new Vec3(lx, -0.52, lz), Size = new Vec3(0.08, 0.12, 2.2) });
            }

            // 6. Mid-Cheek Recessed Louvered Heat-Rejection Vent Strips along the forward hull flanks
            foreach (double vz in new[] { 33.0, 15.0, -3.0 })
            {
                Vec3 a = new(side * 5.25, -1.75, vz - 2.2);
                Vec3 b = new(side * 4.05, -2.95, vz - 2.2);
                Vec3 mid = (a + b) * 0.5;
                g.Add(new BoxElement
                {
                    Material = "hb_radiator",
                    Layer = L,
                    Position = new Vec3(mid.X + side * 0.06, mid.Y - 0.06, vz),
                    Size = new Vec3(0.18, 1.55, 3.8),
                    RotationDeg = new Vec3(0, 0, side > 0 ? -45 : 45)
                });
            }
        }

        return g;
    }

    private static List<GeometryElement> BuildVentralEmitterAssembly()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_bottom";
        const int segs = 24;

        // Open-bottom bolted circular armored condenser/emitter cowling ring (faces DOWN -Y, clears keel at Y=-4.41!)
        // Outer housing skirt (y = +0.55 -> -0.36, R = 1.90)
        AddVerticalRingWall(g, segs, y0: -0.36, r0: 1.90, y1: 0.55, r1: 2.04, mat: "hb_gunmetal", layer: L, inwardNormals: false);
        // Inner recessed emitter well wall (y = -0.36 -> -0.06, R = 1.50, inward normals!)
        AddVerticalRingWall(g, segs, y0: -0.36, r0: 1.50, y1: -0.06, r1: 1.50, mat: "hb_dark_steel", layer: L, inwardNormals: true);
        // Bottom beveled armored bezel ring (faces DOWN -Y!)
        AddHorizontalAnnularRing(g, segs, y: -0.36, rInner: 1.50, rOuter: 1.94, faceUp: false, mat: "hb_armor_olive", layer: L);

        // 8 radial perimeter bolt clamps around emitter bezel
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "hb_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 1.80, -0.38, System.Math.Sin(rad) * 1.80),
                Size = new Vec3(0.32, 0.14, 0.24),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
        }

        // Recessed UV-mapped glowing cyan-teal circular sensor/condenser emitter core disc (clearly visible below keel!)
        AddHorizontalDisc(g, segs, y: -0.08, rOuter: 1.52, faceUp: false, mat: "hb_emitter_tex", layer: L);

        // Protective cross blast-bars & central chrome emitter focus pin
        g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(0, -0.30, 0), Size = new Vec3(3.05, 0.09, 0.12) });
        g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(0, -0.30, 0), Size = new Vec3(0.12, 0.09, 3.05) });
        g.Add(new CylElement { Material = "hb_chrome",   Layer = L, Position = new Vec3(0, -0.24, 0), Radius = 0.24, Length = 0.32, Segments = 12 });

        // Twin Lateral Armored Heat-Exchanger Manifold Pods flanking port & starboard (upgrades 2540.dat bars!)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "hb_armor_olive", Layer = L, Position = new Vec3(side * 2.48, 0.28, 0), Size = new Vec3(0.92, 0.48, 3.60) });
            g.Add(new BoxElement { Material = "hb_radiator",    Layer = L, Position = new Vec3(side * 2.48, 0.02, 0), Size = new Vec3(0.70, 0.12, 3.10) });
            // Short twin copper manifold jumper pipes connecting lateral pods into emitter ring
            AddPipeSegment(g, new Vec3(side * 1.85, 0.22, -0.75), new Vec3(side * 2.25, 0.22, -0.75), radius: 0.09, mat: "hb_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 1.85, 0.22,  0.75), new Vec3(side * 2.25, 0.22,  0.75), radius: 0.09, mat: "hb_copper", layer: L);
        }

        return g;
    }

    private static List<GeometryElement> BuildVentralRcsPod()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_bottom";

        // Armored recessed RCS quad housing
        g.Add(new BoxElement { Material = "hb_armor_olive", Layer = L, Position = new Vec3(0, 0, 0), Size = new Vec3(1.10, 0.72, 2.80) });
        g.Add(new BoxElement { Material = "hb_hazard",      Layer = L, Position = new Vec3(0, -0.37, 0), Size = new Vec3(0.92, 0.06, 2.55) });
        foreach (double dz in new[] { -0.78, 0.78 })
        {
            g.Add(new CylElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(0, -0.42, dz), Radius = 0.28, Length = 0.42, Segments = 12 });
            g.Add(new CylElement { Material = "hb_nav_cyan", Layer = L, Position = new Vec3(0, -0.63, dz), Radius = 0.19, Length = 0.08, Segments = 12 });
        }
        return g;
    }

    private static List<GeometryElement> BuildAftCitadelAndDetails()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hull_bottom";

        // 1. Twin Reinforced Ventral Hellgun Armored Barbette Foundations (Bow Chin Z=+40.4 & Stern Apron Z=-49.2!)
        foreach (var (hgZ, yRim, yTop) in new[] { (40.4, -4.48, -3.72), (-49.2, -3.95, -3.35) })
        {
            AddVerticalRingWall(g, 24, y0: yRim, r0: 2.95, y1: yTop, r1: 3.35, mat: "hb_gunmetal", layer: L, inwardNormals: false, cz: hgZ);
            AddHorizontalAnnularRing(g, 24, y: yRim, rInner: 2.35, rOuter: 2.98, faceUp: false, mat: "hb_armor_olive", layer: L, cz: hgZ);
            AddHorizontalDisc(g, 24, y: yRim + 0.06, rOuter: 2.38, faceUp: false, mat: "hb_keel_tex", layer: L, cz: hgZ);
            for (int i = 0; i < 8; i++)
            {
                double angDeg = i * 45.0;
                double rad = angDeg * System.Math.PI / 180.0;
                g.Add(new BoxElement
                {
                    Material = "hb_gunmetal",
                    Layer = L,
                    Position = new Vec3(System.Math.Cos(rad) * 3.12, (yRim + yTop) * 0.5, hgZ + System.Math.Sin(rad) * 3.12),
                    Size = new Vec3(0.48, 0.56, 0.34),
                    RotationDeg = new Vec3(0, -angDeg, 0)
                });
            }
        }

        // 2. MONOLITHIC BEVELED AFT VENTRAL ENGINEERING CITADEL (local Z = -20.5 -> -44.0, honoring Avenger_Hull_Bottom.ldr!)
        // Smooth lofted trapezoidal armored citadel blister (zero LEGO brick ledges!)
        HullStation[] cit =
        [
            new(-44.8, XDeck: 5.8, XMid: 5.6, YMid: -4.15, XKeel: 4.5, YKeel: -5.45),
            new(-42.5, XDeck: 6.2, XMid: 6.0, YMid: -4.20, XKeel: 4.8, YKeel: -5.75),
            new(-22.0, XDeck: 6.2, XMid: 6.0, YMid: -4.20, XKeel: 4.8, YKeel: -5.75),
            new(-19.5, XDeck: 5.5, XMid: 5.3, YMid: -4.10, XKeel: 4.2, YKeel: -5.25)
        ];
        const double uvScale = 1.0 / 12.0;
        for (int i = 0; i < cit.Length - 1; i++)
        {
            var a = cit[i];
            var b = cit[i + 1];
            double u0 = (a.Z + 45.0) * uvScale;
            double u1 = (b.Z + 45.0) * uvScale;
            // Right (+X) sloped armored citadel wall (y = -3.8 -> yKeel)
            AddUvQuad(g, "hb_armor_sage", L,
                new Vec3(a.XDeck, -3.78, a.Z), new Vec3(b.XDeck, -3.78, b.Z),
                new Vec3(b.XKeel, b.YKeel, b.Z), new Vec3(a.XKeel, a.YKeel, a.Z),
                new Vec2(u0, 0), new Vec2(u1, 0), new Vec2(u1, 0.5), new Vec2(u0, 0.5));
            // Left (-X) sloped armored citadel wall
            AddUvQuad(g, "hb_armor_sage", L,
                new Vec3(-a.XDeck, -3.78, a.Z), new Vec3(-a.XKeel, a.YKeel, a.Z),
                new Vec3(-b.XKeel, b.YKeel, b.Z), new Vec3(-b.XDeck, -3.78, b.Z),
                new Vec2(u0, 0), new Vec2(u0, 0.5), new Vec2(u1, 0.5), new Vec2(u1, 0));
            // Bottom armored olive citadel keel deck (facing DOWN -Y!)
            AddUvQuad(g, "hb_armor_olive", L,
                new Vec3(-a.XKeel, a.YKeel, a.Z), new Vec3(a.XKeel, a.YKeel, a.Z),
                new Vec3( b.XKeel, b.YKeel, b.Z), new Vec3(-b.XKeel, b.YKeel, b.Z),
                new Vec2(u0, 0), new Vec2(u0, 0.8), new Vec2(u1, 0.8), new Vec2(u1, 0));
        }
        // Aft & Fore beveled glacis end caps on citadel
        var cAft = cit[0];
        AddUvQuad(g, "hb_armor_olive", L,
            new Vec3(-cAft.XDeck, -3.78, cAft.Z), new Vec3(cAft.XDeck, -3.78, cAft.Z),
            new Vec3( cAft.XKeel, cAft.YKeel, cAft.Z), new Vec3(-cAft.XKeel, cAft.YKeel, cAft.Z),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(0.85, 0.4), new Vec2(0.15, 0.4));
        var cFwd = cit[^1];
        AddUvQuad(g, "hb_armor_olive", L,
            new Vec3(-cFwd.XDeck, -3.78, cFwd.Z), new Vec3(-cFwd.XKeel, cFwd.YKeel, cFwd.Z),
            new Vec3( cFwd.XKeel, cFwd.YKeel, cFwd.Z), new Vec3( cFwd.XDeck, -3.78, cFwd.Z),
            new Vec2(0, 0), new Vec2(0.15, 0.4), new Vec2(0.85, 0.4), new Vec2(1, 0));

        // 3. 4 Reinforced Armored Sponson Mounting Pads seating the 4 ventral broadsides flush at X = ±5.45, Z = -23 & -41!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            foreach (double bz in new[] { -23.0, -41.0 })
            {
                g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(side * 5.35, -4.78, bz), Size = new Vec3(1.15, 1.95, 3.85) });
                g.Add(new BoxElement { Material = "hb_armor_olive", Layer = L, Position = new Vec3(side * 5.05, -4.15, bz), Size = new Vec3(1.65, 0.72, 4.35) });
            }
            // Longitudinal armored citadel chine bumper rails flanking the olive belly deck
            g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(side * 4.75, -5.85, -32.2), Size = new Vec3(0.55, 0.42, 20.5) });
            // Recessed industrial greeble machinery strips tucked along the wide aft flank terraces (outside citadel wall)
            g.Add(new GreebleElement
            {
                Material = "hb_gunmetal",
                AccentMaterial = "hb_copper",
                Layer = L,
                Position = new Vec3(side * 6.45, -3.98, -32.0),
                Size = new Vec3(1.45, 0.35, 18.0),
                Style = GreebleStyle.Ribs,
                Density = 4,
                Height = 0.35,
                Seed = side > 0 ? 7301 : 7302
            });
        }

        // 4. ICONIC CENTRAL VENTRAL AUXILIARY DROP-BAY / UMBILICAL DOCKING ARCH (local Z = -29.0 -> -35.5, Y = -5.75 -> -7.55!)
        // Honoring the central trapezoidal olive keel bridge/arch on Avenger_Hull_Bottom.ldr!
        g.Add(new BoxElement { Material = "hb_armor_olive", Layer = L, Position = new Vec3(0, -6.45, -32.2), Size = new Vec3(7.4, 1.55, 6.2) });
        // Sloped fore & aft armored ramps fairing the docking arch smoothly into the citadel deck
        g.Add(new WedgeElement { Material = "hb_armor_olive", Layer = L, Position = new Vec3(0, -6.35, -28.0), Size = new Vec3(7.0, 1.35, 2.4), RotationDeg = new Vec3(0, 0, 180) });
        g.Add(new WedgeElement { Material = "hb_armor_olive", Layer = L, Position = new Vec3(0, -6.35, -36.4), Size = new Vec3(7.0, 1.35, 2.4), RotationDeg = new Vec3(0, 180, 180) });

        // Armored Clamshell Ventral Drop-Bay Doors (`hull_ventral_bay_door.png`!) recessed cleanly into the arch face!
        AddUvQuad(g, "hb_bay_door", L,
            new Vec3(-2.65, -7.25, -34.9), new Vec3(2.65, -7.25, -34.9),
            new Vec3( 2.65, -7.25, -29.5), new Vec3(-2.65, -7.25, -29.5),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1));

        // Heavy Twin Transverse Armored Arch Gantry Ribs + Glowing Amber Docking Alignment Beacons!
        foreach (double az in new[] { -29.3, -35.1 })
        {
            g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(0, -7.42, az), Size = new Vec3(7.65, 0.45, 0.58) });
            foreach (double sx in new[] { -3.35, 3.35 })
                g.Add(new BoxElement { Material = "hb_dock_amber", Layer = L, Position = new Vec3(sx, -7.45, az), Size = new Vec3(0.42, 0.16, 0.62) });
        }
        // Twin hydraulic bay-door actuator pistons flanking port & starboard of clamshell doors
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(side * 3.15, -7.30, -32.2), Size = new Vec3(0.75, 0.36, 5.4) });
            AddPipeSegment(g, new Vec3(side * 3.55, -6.75, -29.8), new Vec3(side * 3.55, -6.75, -34.6), radius: 0.12, mat: "hb_chrome", layer: L);
        }

        // 5. Fore & Aft Ventral Radiator Louver Coaming Frames (framing the ventral missile bay zones at Z = -26 & -38)
        foreach (double mz in new[] { -25.2, -39.2 })
        {
            g.Add(new BoxElement { Material = "hb_gunmetal", Layer = L, Position = new Vec3(0, -5.85, mz), Size = new Vec3(6.8, 0.28, 3.2) });
            g.Add(new BoxElement { Material = "hb_radiator", Layer = L, Position = new Vec3(0, -5.98, mz), Size = new Vec3(5.6, 0.12, 2.4) });
            g.Add(new BoxElement { Material = "hb_hazard",   Layer = L, Position = new Vec3(0, -5.96, mz + (mz > -32 ? 1.72 : -1.72)), Size = new Vec3(6.8, 0.14, 0.32) });
        }

        // 6. Stern Engineering Apron Skids & Ventral Exhaust Cooling Louver Array (Z = -45.0 -> -53.8)
        // Aligns directly with Avenger_Engine_Modernized's ventral keel skids at X = ±3.0!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "hb_armor_sage", Layer = L, Position = new Vec3(side * 3.0, -3.92, -49.2), Size = new Vec3(2.20, 0.72, 8.8) });
            g.Add(new BoxElement { Material = "hb_gunmetal",   Layer = L, Position = new Vec3(side * 6.4, -3.92, -49.2), Size = new Vec3(0.95, 0.62, 8.2) });
            AddPipeSegment(g, new Vec3(side * 1.45, -4.05, -44.8), new Vec3(side * 1.45, -3.65, -53.8), radius: 0.18, mat: "hb_copper", layer: L);
        }
        // Central stern reactor heat-exchanger louver grate between the twin keel skids
        g.Add(new BoxElement { Material = "hb_radiator", Layer = L, Position = new Vec3(0, -3.82, -49.2), Size = new Vec3(3.4, 0.28, 7.6) });

        return g;
    }

    // === Lofted Geometry & Alignment Helpers ===

    private static HullStation LerpStation(HullStation a, HullStation b, double t) => new(
        Z:     a.Z     + (b.Z     - a.Z)     * t,
        XDeck: a.XDeck + (b.XDeck - a.XDeck) * t,
        XMid:  a.XMid  + (b.XMid  - a.XMid)  * t,
        YMid:  a.YMid  + (b.YMid  - a.YMid)  * t,
        XKeel: a.XKeel + (b.XKeel - a.XKeel) * t,
        YKeel: a.YKeel + (b.YKeel - a.YKeel) * t);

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

    private static void AddCheekRib(List<GeometryElement> g, Vec3 top, Vec3 bot, double thicknessZ, double outHeight, string mat, string layer)
    {
        Vec3 delta = bot - top;
        double len = delta.Length;
        if (len < 0.05) return;
        Vec3 dir = delta / len; // along the sloped cheek from top to keel
        Vec3 fwd = Vec3.UnitZ;
        // Outward normal perpendicular to cheek slope in XY plane
        Vec3 outN = Vec3.Cross(dir, fwd).Normalized();
        if (outN.Y > 0) outN = -outN; // always protrude outward/downward from lower hull!
        Vec3 mid = (top + bot) * 0.5 + outN * (outHeight * 0.25);
        Vec3 rot = Mat4.FromBasis(mid, outN, dir, fwd).ExtractEulerDeg();
        g.Add(new BoxElement { Material = mat, Layer = layer, Position = mid, Size = new Vec3(outHeight, len, thicknessZ), RotationDeg = rot });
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

    private static void AddHorizontalDisc(
        List<GeometryElement> g, int segs, double y, double rOuter, bool faceUp, string mat, string layer, double cz = 0.0)
    {
        Vec3 center = new(0, y, cz);
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
            Vec3 p0 = new(c0 * rOuter, y, cz + s0 * rOuter);
            Vec3 p1 = new(c1 * rOuter, y, cz + s1 * rOuter);
            Vec2 uvC = new(0.5, 0.5);
            Vec2 uv0 = new(0.5 + c0 * 0.5, 0.5 + s0 * 0.5);
            Vec2 uv1 = new(0.5 + c1 * 0.5, 0.5 + s1 * 0.5);

            // Cross(p0 - c, p1 - c) = Cross(+X, +Z) = -Y (DOWN!)
            if (faceUp)
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = center, P2 = p1, P3 = p0, HasExplicitUv = true, Uv1 = uvC, Uv2 = uv1, Uv3 = uv0 });
            else
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = center, P2 = p0, P3 = p1, HasExplicitUv = true, Uv1 = uvC, Uv2 = uv0, Uv3 = uv1 });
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

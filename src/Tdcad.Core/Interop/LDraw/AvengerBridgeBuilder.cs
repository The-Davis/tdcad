using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerBridgeBuildReport(
    string BridgeSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int ParabolicDishCount,
    int CiwsTurretCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the standalone, high-resolution, centerpiece Command Bridge Citadel
/// (`Avenger_Bridge_Modernized.tdcad`) faithfully honoring the tapered diamond glacis,
/// lower wraparound observation deck, panoramic upper bridge head, and aft comm bar of
/// `Avenger_Bridge.ldr` — elevated into a multi-tier naval flagship command tower with
/// smooth monolithic lofted armor plating, illuminated panoramic CIC viewports,
/// 24-segment concave 3D parabolic deep-space dishes, twin-wing AESA phased-array radar sail,
/// rotating IFF bar scanner, cantilevered observation wings with CIWS turrets, satcom radome,
/// lattice sensor mast, navigation beacons, and dense industrial roof greebling.
/// </summary>
public static class AvengerBridgeBuilder
{
    public const string BridgeSubmodelFileName = "Avenger_Bridge_Modernized.tdcad";

    // Seats dead-flush onto the aft dorsal deck plinth of Avenger_Hull_Top_Modernized.tdcad,
    // centered cleanly between Aft Forward VLS (Z=-18.9) and Aft Stern VLS (Z=-41.1)!
    public static readonly Vec3 DefaultMountPositionInAvenger = new(0.0, 8.78, -30.4);

    private readonly record struct DiamondStation(double Z, double XLow, double XTop);

    public static AvengerBridgeBuildReport BuildStandaloneBridge(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateAvengerBridgeTextures(texDir);
        if (!File.Exists(Path.Combine(texDir, "engine_radiator_vent.png")) ||
            !File.Exists(Path.Combine(texDir, "engine_hazard_trim.png")))
        {
            IndustrialTextureGenerator.GenerateAvengerEngineTextures(texDir);
        }

        string outPath = Path.Combine(modelDirectory, BridgeSubmodelFileName);
        var (source, count) = GenerateBridgeTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new AvengerBridgeBuildReport(
            BridgeSubmodelPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            ParabolicDishCount: 2,
            CiwsTurretCount: 2,
            TextureFilesGenerated: 4);
    }

    public static List<MaterialDef> BuildBridgeMaterials() =>
    [
        new() { Name = "br_armor_sage",    Color = new Color4(0.96f, 0.97f, 0.96f, 1f), Roughness = 0.40f, Metallic = 0.60f, TexturePath = "textures/bridge_citadel_armor.png", Tile = new Vec2(1, 1) },
        new() { Name = "br_deck_olive",    Color = new Color4(0.95f, 0.96f, 0.94f, 1f), Roughness = 0.44f, Metallic = 0.56f, TexturePath = "textures/bridge_deck_olive.png",    Tile = new Vec2(1, 1) },
        new() { Name = "br_viewport_glow", Color = new Color4(1.00f, 0.98f, 0.95f, 1f), Roughness = 0.14f, Metallic = 0.25f, Emissive = 1.65f, TexturePath = "textures/bridge_viewport_glow.png", Tile = new Vec2(1, 1) },
        new() { Name = "br_radar_array",   Color = new Color4(0.96f, 0.97f, 0.95f, 1f), Roughness = 0.36f, Metallic = 0.68f, Emissive = 0.35f, TexturePath = "textures/bridge_radar_array.png",   Tile = new Vec2(1, 1) },
        new() { Name = "br_radiator",      Color = new Color4(0.95f, 0.94f, 0.92f, 1f), Roughness = 0.48f, Metallic = 0.72f, Emissive = 0.25f, TexturePath = "textures/engine_radiator_vent.png", Tile = new Vec2(1, 1) },
        new() { Name = "br_hazard",        Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png",    Tile = new Vec2(2, 1) },
        new() { Name = "br_glass",         Color = new Color4(0.36f, 0.86f, 1.00f, 1f), Alpha = 0.36f, Roughness = 0.06f, Metallic = 0.40f },
        new() { Name = "br_gunmetal",      Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.38f, Metallic = 0.85f },
        new() { Name = "br_dark_steel",    Color = new Color4(0.13f, 0.14f, 0.17f, 1f), Roughness = 0.50f, Metallic = 0.78f },
        new() { Name = "br_chrome",        Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.15f, Metallic = 0.95f },
        new() { Name = "br_dish_metal",    Color = new Color4(0.74f, 0.78f, 0.80f, 1f), Roughness = 0.26f, Metallic = 0.86f },
        new() { Name = "br_copper",        Color = new Color4(0.60f, 0.42f, 0.28f, 1f), Roughness = 0.30f, Metallic = 0.88f },
        new() { Name = "br_sensor_cyan",   Color = new Color4(0.22f, 0.94f, 1.00f, 1f), Roughness = 0.14f, Metallic = 0.15f, Emissive = 3.6f },
        new() { Name = "br_radar_emerald", Color = new Color4(0.30f, 0.98f, 0.64f, 1f), Roughness = 0.16f, Metallic = 0.15f, Emissive = 3.2f },
        new() { Name = "br_beacon_amber",  Color = new Color4(1.00f, 0.76f, 0.24f, 1f), Roughness = 0.18f, Metallic = 0.12f, Emissive = 3.4f },
        new() { Name = "br_nav_red",       Color = new Color4(1.00f, 0.20f, 0.16f, 1f), Roughness = 0.18f, Metallic = 0.12f, Emissive = 3.8f },
        new() { Name = "br_nav_green",     Color = new Color4(0.18f, 1.00f, 0.36f, 1f), Roughness = 0.18f, Metallic = 0.12f, Emissive = 3.8f }
    ];

    public static (string Source, int ElementCount) GenerateBridgeTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER: COMMAND BRIDGE CITADEL");
        sb.AppendLine("# High-Resolution Flagship Centerpiece Replacement for Avenger_Bridge.ldr");
        sb.AppendLine("# Monolithic diamond-tapered CIC bastion, wraparound panoramic viewports,");
        sb.AppendLine("# cantilevered observation wings w/ CIWS turrets, concave 3D parabolic dishes,");
        sb.AppendLine("# twin-wing AESA fire-control radar sail, rotating IFF bar scanner & mast spire.");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildBridgeMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = "avenger_bridge", Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        // =========================================================================
        // REUSABLE SUBMODELS (Parabolic Dish, Wing CIWS, Satcom Radome, IFF Scanner)
        // =========================================================================
        sb.AppendLine("# --- Reusable 24-Seg Concave 3D Parabolic Deep-Space Comms Dish ---");
        Emit(new SubmodelBegin { Name = "avenger_comms_dish" });
        foreach (var el in BuildParabolicCommsDish()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Reusable Bridge Wing Close-In Defense (CIWS) Mini-Turret ---");
        Emit(new SubmodelBegin { Name = "avenger_bridge_ciws" });
        foreach (var el in BuildBridgeCiwsTurret()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Reusable Armored Satcom / ECM Dome Radome ---");
        Emit(new SubmodelBegin { Name = "avenger_satcom_radome" });
        foreach (var el in BuildSatcomRadome()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Reusable Rotating IFF Bar-Scanner Radar (Origin = Spin Axle | ROT 0 deg 0) ---");
        Emit(new SubmodelBegin { Name = "avenger_iff_scanner" });
        foreach (var el in BuildIffBarScanner()) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN COMMAND BRIDGE CITADEL ASSEMBLY (Mount at POS 0 8.78 -30.4)
        // =========================================================================
        sb.AppendLine("# --- Tier 1: Monolithic Diamond-Planform Armored CIC Bastion & Observation Wings ---");
        foreach (var el in BuildTier1DiamondBastionAndWings()) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Tier 2 & 3: Armored Tower Neck, 270-Deg Panoramic Bridge Head & Blast Brow ---");
        foreach (var el in BuildTier2And3CommandTowerAndBridgeHead()) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Tier 4: Hero Swept Lattice Mast, Twin-Wing AESA Radar Sail, Spire & Antennae ---");
        foreach (var el in BuildTier4HeroMastAndRadarSuperstructure()) Emit(el);
        sb.AppendLine();

        // Instantiate animated/modular sensor & defense sub-models on their pedestals!
        sb.AppendLine("# --- Hero Parabolic Comms Dishes, Satcom Radome, Rotating IFF Scanner & Wing CIWS ---");
        // Primary hero parabolic deep-space dish perched prominently on starboard-aft pedestal (unobstructed from bow & stern!)
        Emit(new RefElement { Target = "#avenger_comms_dish", Layer = "avenger_bridge", Position = new Vec3(-2.35, 9.65, -3.55), RotationDeg = new Vec3(-24, -26, 0), Scale = new Vec3(0.95, 0.95, 0.95) });
        // Secondary port-forward tactical tracking dish (angled outward & up!)
        Emit(new RefElement { Target = "#avenger_comms_dish", Layer = "avenger_bridge", Position = new Vec3(2.75, 8.72, 2.25), RotationDeg = new Vec3(-22, 42, 0), Scale = new Vec3(0.56, 0.56, 0.56) });
        // Starboard-forward armored Satcom / ECM radome
        Emit(new RefElement { Target = "#avenger_satcom_radome", Layer = "avenger_bridge", Position = new Vec3(-2.65, 7.90, 2.15), RotationDeg = Vec3.Zero });
        // Rotating IFF bar-scanner radar perched high on the main mast cross-tree (edit Ry to spin!)
        Emit(new RefElement { Target = "#avenger_iff_scanner", Layer = "avenger_bridge", Position = new Vec3(0.0, 14.35, -1.75), RotationDeg = new Vec3(0, 24, 0) });
        // Twin close-in defense mini-turrets crowning the cantilevered port & starboard bridge wings!
        Emit(new RefElement { Target = "#avenger_bridge_ciws", Layer = "avenger_bridge", Position = new Vec3( 5.45, 3.62, 0.65), RotationDeg = new Vec3(0,  20, 0) });
        Emit(new RefElement { Target = "#avenger_bridge_ciws", Layer = "avenger_bridge", Position = new Vec3(-5.45, 3.62, 0.65), RotationDeg = new Vec3(0, -20, 0) });

        return (sb.ToString(), totalCount);
    }

    private static List<GeometryElement> BuildTier1DiamondBastionAndWings()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";

        // Monolithic Diamond-Planform Bastion Stations (honors Avenger_Bridge.ldr's iconic diamond wedge!)
        // Spans Z = -6.4 (aft) -> +7.2 (fore), widest at midship Z = -2.2..+2.2 (X = ±4.55 -> 9.1m wide!)
        DiamondStation[] st =
        [
            new(-6.4, XLow: 2.8, XTop: 2.3),
            new(-2.2, XLow: 4.55, XTop: 3.45),
            new( 2.4, XLow: 4.55, XTop: 3.45),
            new( 7.2, XLow: 2.6, XTop: 2.1)
        ];

        const double yBase = 0.0;
        const double yWinBot = 0.85;
        const double yWinTop = 1.75;
        const double yGlacisTop = 3.85;
        const double uvScale = 1.0 / 10.0;

        for (int i = 0; i < st.Length - 1; i++)
        {
            var a = st[i];
            var b = st[i + 1];
            double u0 = (a.Z + 6.5) * uvScale;
            double u1 = (b.Z + 6.5) * uvScale;

            // 1. Lower Armored Base Skirt (y = 0.0 -> 0.85)
            AddSideQuad(g, "br_deck_olive", L, +1, a.Z, b.Z, a.XLow, b.XLow, yBase, a.XLow, b.XLow, yWinBot, u0, u1, 0.22);
            AddSideQuad(g, "br_deck_olive", L, -1, a.Z, b.Z, a.XLow, b.XLow, yBase, a.XLow, b.XLow, yWinBot, u0, u1, 0.22);

            // 2. Iconic Lower Wraparound Illuminated CIC / Observation Window Band (y = 0.85 -> 1.75, recessed 0.22m!)
            AddSideQuad(g, "br_viewport_glow", L, +1, a.Z, b.Z, a.XLow - 0.22, b.XLow - 0.22, yWinBot, a.XLow - 0.22, b.XLow - 0.22, yWinTop, 0.0, 1.0, 1.0);
            AddSideQuad(g, "br_viewport_glow", L, -1, a.Z, b.Z, a.XLow - 0.22, b.XLow - 0.22, yWinBot, a.XLow - 0.22, b.XLow - 0.22, yWinTop, 0.0, 1.0, 1.0);
            // Outer tinted translucent armored glass overlay
            AddSideQuad(g, "br_glass", L, +1, a.Z, b.Z, a.XLow - 0.06, b.XLow - 0.06, yWinBot, a.XLow - 0.06, b.XLow - 0.06, yWinTop, 0.0, 1.0, 1.0);
            AddSideQuad(g, "br_glass", L, -1, a.Z, b.Z, a.XLow - 0.06, b.XLow - 0.06, yWinBot, a.XLow - 0.06, b.XLow - 0.06, yWinTop, 0.0, 1.0, 1.0);

            // 3. Monolithic Swept Armored Diamond Glacis Shoulders (y = 1.75 -> 3.85, tapering smoothly inward!)
            AddSideQuad(g, "br_armor_sage", L, +1, a.Z, b.Z, a.XLow + 0.08, b.XLow + 0.08, yWinTop, a.XTop, b.XTop, yGlacisTop, u0, u1, 0.55);
            AddSideQuad(g, "br_armor_sage", L, -1, a.Z, b.Z, a.XLow + 0.08, b.XLow + 0.08, yWinTop, a.XTop, b.XTop, yGlacisTop, u0, u1, 0.55);

            // 4. Tier-1 Armored Top Deck Crown (y = 3.85)
            AddUvQuad(g, "br_deck_olive", L,
                new Vec3(-a.XTop, yGlacisTop, a.Z), new Vec3(-b.XTop, yGlacisTop, b.Z),
                new Vec3( b.XTop, yGlacisTop, b.Z), new Vec3( a.XTop, yGlacisTop, a.Z),
                new Vec2(u0, 0), new Vec2(u1, 0), new Vec2(u1, 0.8), new Vec2(u0, 0.8));

            // 5. Bottom Sealing Plate (y = 0.0)
            AddUvQuad(g, "br_dark_steel", L,
                new Vec3(-a.XLow, yBase, a.Z), new Vec3(a.XLow, yBase, a.Z),
                new Vec3( b.XLow, yBase, b.Z), new Vec3(-b.XLow, yBase, b.Z),
                new Vec2(u0, 0), new Vec2(u0, 1), new Vec2(u1, 1), new Vec2(u1, 0));
        }

        // Fore & Aft End Faces on Diamond Bastion (with illuminated bow & stern observation windows!)
        var aft = st[0];
        // Aft lower skirt, lit observation gallery, sloped glacis (facing -Z!)
        AddEndQuad(g, "br_deck_olive", L, aft.Z, -1, aft.XLow, yBase, aft.XLow, yWinBot);
        AddEndQuad(g, "br_viewport_glow", L, aft.Z + 0.15, -1, aft.XLow - 0.15, yWinBot, aft.XLow - 0.15, yWinTop);
        AddEndQuad(g, "br_glass", L, aft.Z + 0.02, -1, aft.XLow - 0.04, yWinBot, aft.XLow - 0.04, yWinTop);
        AddEndQuad(g, "br_armor_sage", L, aft.Z, -1, aft.XLow + 0.06, yWinTop, aft.XTop, yGlacisTop);

        var fore = st[^1];
        // Fore lower skirt, lit observation gallery, sloped armored prow glacis (facing +Z!)
        AddEndQuad(g, "br_deck_olive", L, fore.Z, +1, fore.XLow, yBase, fore.XLow, yWinBot);
        AddEndQuad(g, "br_viewport_glow", L, fore.Z - 0.15, +1, fore.XLow - 0.15, yWinBot, fore.XLow - 0.15, yWinTop);
        AddEndQuad(g, "br_glass", L, fore.Z - 0.02, +1, fore.XLow - 0.04, yWinBot, fore.XLow - 0.04, yWinTop);
        AddEndQuad(g, "br_armor_sage", L, fore.Z, +1, fore.XLow + 0.06, yWinTop, fore.XTop, yGlacisTop);

        // Heavy Sloped Armor Corner Ribs & Flush Tapered Copper Conduits
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Slim dark gunmetal corner mullions hugging the exact diamond vertices
            foreach (double cz in new[] { -6.32, -2.20, 2.40, 7.12 })
            {
                double xLo = (cz is -2.20 or 2.40) ? 4.55 : (cz < 0 ? 2.78 : 2.58);
                double xHi = (cz is -2.20 or 2.40) ? 3.45 : (cz < 0 ? 2.28 : 2.08);
                AddPipeSegment(g, new Vec3(side * xLo, yBase + 0.05, cz), new Vec3(side * xLo, yWinTop, cz), radius: 0.11, mat: "br_gunmetal", layer: L);
                AddPipeSegment(g, new Vec3(side * xLo, yWinTop, cz), new Vec3(side * xHi, yGlacisTop, cz), radius: 0.12, mat: "br_gunmetal", layer: L);
            }

            // Cantilevered Armored Observation & Fire-Control Sponson Wings (X = ±5.35, Y = 2.55, Z = -0.3)
            g.Add(new BoxElement { Material = "br_armor_sage", Layer = L, Position = new Vec3(side * 5.25, 2.55, -0.35), Size = new Vec3(2.45, 1.72, 6.20) });
            g.Add(new WedgeElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(side * 5.25, 2.55,  3.65), Size = new Vec3(2.25, 1.55, 1.85) });
            g.Add(new WedgeElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(side * 5.25, 2.55, -4.35), Size = new Vec3(2.25, 1.55, 1.85), RotationDeg = new Vec3(0, 180, 0) });
            // Wing roof olive armor cap & diagonal under-wing support struts
            g.Add(new BoxElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(side * 5.30, 3.48, -0.35), Size = new Vec3(2.30, 0.24, 5.80) });
            foreach (double sz in new[] { -2.2, 1.4 })
                AddPipeSegment(g, new Vec3(side * 4.45, 0.95, sz), new Vec3(side * 5.95, 1.75, sz), radius: 0.14, mat: "br_gunmetal", layer: L);

            // Illuminated Wing Observation Gallery Strip + Naval Running Navigation Light (Port Red / Starboard Green!)
            g.Add(new BoxElement { Material = "br_viewport_glow", Layer = L, Position = new Vec3(side * 6.50, 2.65, -0.35), Size = new Vec3(0.10, 0.62, 4.40) });
            g.Add(new BoxElement { Material = "br_gunmetal",      Layer = L, Position = new Vec3(side * 6.44, 2.15, -0.35), Size = new Vec3(0.24, 0.22, 4.80) });
            string navMat = side > 0 ? "br_nav_green" : "br_nav_red";
            g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(side * 6.52, 2.85,  2.55), Size = new Vec3(0.32, 0.36, 0.55) });
            g.Add(new BoxElement { Material = navMat,        Layer = L, Position = new Vec3(side * 6.68, 2.85,  2.65), Size = new Vec3(0.14, 0.22, 0.32) });

            // Segmented Copper Power Conduit hugging the exact tapered diamond deck perimeter (ZERO floating overhang!)
            AddPipeSegment(g, new Vec3(side * 2.25, 3.92, -5.8), new Vec3(side * 3.35, 3.92, -2.2), radius: 0.10, mat: "br_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 3.35, 3.92, -2.2), new Vec3(side * 3.35, 3.92,  2.4), radius: 0.10, mat: "br_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 3.35, 3.92,  2.4), new Vec3(side * 2.35, 3.92,  6.2), radius: 0.10, mat: "br_copper", layer: L);
        }

        // Forward prow armored equipment bay & twin recessed thermal louvers
        g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, 3.96, 5.35), Size = new Vec3(3.4, 0.24, 2.6) });
        g.Add(new BoxElement { Material = "br_radiator", Layer = L, Position = new Vec3(0, 4.08, 5.45), Size = new Vec3(2.4, 0.12, 1.8) });
        g.Add(new GreebleElement
        {
            Material = "br_deck_olive",
            AccentMaterial = "br_gunmetal",
            Layer = L,
            Position = new Vec3(0, 3.98, 5.10),
            Size = new Vec3(3.6, 0.24, 2.2),
            Style = GreebleStyle.Panels,
            Density = 3,
            Height = 0.24,
            Seed = 6102
        });

        return g;
    }

    private static List<GeometryElement> BuildTier2And3CommandTowerAndBridgeHead()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";

        // =========================================================================
        // TIER 2: RAKED ARMORED COMMAND TOWER NECK (Y = 3.85 -> 5.85, Z = -4.6 -> +3.8)
        // =========================================================================
        DiamondStation[] neck =
        [
            new(-4.6, XLow: 2.75, XTop: 2.45),
            new(-2.0, XLow: 3.35, XTop: 2.95),
            new( 1.8, XLow: 3.35, XTop: 2.95),
            new( 3.8, XLow: 2.70, XTop: 2.35)
        ];
        for (int i = 0; i < neck.Length - 1; i++)
        {
            var a = neck[i];
            var b = neck[i + 1];
            double u0 = (a.Z + 5.0) / 9.0, u1 = (b.Z + 5.0) / 9.0;
            AddSideQuad(g, "br_armor_sage", L, +1, a.Z, b.Z, a.XLow, b.XLow, 3.85, a.XTop, b.XTop, 5.85, u0, u1, 0.45);
            AddSideQuad(g, "br_armor_sage", L, -1, a.Z, b.Z, a.XLow, b.XLow, 3.85, a.XTop, b.XTop, 5.85, u0, u1, 0.45);
        }
        AddEndQuad(g, "br_armor_sage", L, neck[0].Z, -1, neck[0].XLow, 3.85, neck[0].XTop, 5.85);
        AddEndQuad(g, "br_armor_sage", L, neck[^1].Z, +1, neck[^1].XLow, 3.85, neck[^1].XTop, 5.85);

        // Secondary Ops-Deck Lit Viewport Slits & Twin Aft Cryo-Radiator Stacks flanking Tier-2 Neck!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "br_gunmetal",      Layer = L, Position = new Vec3(side * 3.16, 4.85, 0.0), Size = new Vec3(0.24, 0.56, 3.60) });
            g.Add(new BoxElement { Material = "br_viewport_glow", Layer = L, Position = new Vec3(side * 3.28, 4.85, 0.0), Size = new Vec3(0.08, 0.34, 3.20) });
            // Twin armored aft vertical thermal radiator stacks
            g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(side * 2.15, 4.95, -4.85), Size = new Vec3(1.15, 2.25, 0.95) });
            g.Add(new BoxElement { Material = "br_radiator", Layer = L, Position = new Vec3(side * 2.15, 4.95, -5.34), Size = new Vec3(0.85, 1.85, 0.14) });
            // Diagonal armored corner buttresses bracing tower neck down to Tier-1 deck
            AddPipeSegment(g, new Vec3(side * 3.45, 3.85, 2.2), new Vec3(side * 2.95, 5.85, 1.8), radius: 0.18, mat: "br_gunmetal", layer: L);
            AddPipeSegment(g, new Vec3(side * 3.45, 3.85, -2.2), new Vec3(side * 2.95, 5.85, -2.0), radius: 0.18, mat: "br_gunmetal", layer: L);
        }

        // =========================================================================
        // TIER 3: PROMINENT 270-DEG PANORAMIC COMMAND BRIDGE HEAD & SLEEK BLAST BROW (Y = 5.85 -> 8.05)
        // =========================================================================
        // Lower armored bridge floor sill
        g.Add(new BoxElement { Material = "br_gunmetal",   Layer = L, Position = new Vec3(0, 5.92, 0.15), Size = new Vec3(6.6, 0.44, 8.6) });
        g.Add(new WedgeElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(0, 5.92, 4.85), Size = new Vec3(5.6, 0.42, 0.85) });

        // Recessed Dark Armored Command Deck Core surrounded by prominently visible 270-deg Panoramic Lit Windows!
        g.Add(new BoxElement { Material = "br_dark_steel", Layer = L, Position = new Vec3(0, 6.62, 0.05), Size = new Vec3(5.8, 1.22, 8.0) });

        // FORWARD Panoramic Command Bridge Window — pushed boldly forward (Z=4.12->4.42) so it shines clearly from EVERY angle!
        AddUvQuad(g, "br_viewport_glow", L,
            new Vec3(-2.78, 6.08, 4.12), new Vec3( 2.78, 6.08, 4.12),
            new Vec3( 2.78, 7.20, 4.42), new Vec3(-2.78, 7.20, 4.42),
            new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));
        AddUvQuad(g, "br_glass", L,
            new Vec3(-2.85, 6.08, 4.24), new Vec3( 2.85, 6.08, 4.24),
            new Vec3( 2.85, 7.20, 4.54), new Vec3(-2.85, 7.20, 4.54),
            new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));

        // Port & Starboard Side Panoramic Bridge Windows + Armored Titanium Corner Pillars!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Side panoramic bridge window (Z = -2.6 -> +3.8)
            AddSideQuad(g, "br_viewport_glow", L, side > 0 ? +1 : -1, -2.6, 3.8, 2.98, 2.98, 6.08, 3.18, 3.18, 7.20, 0, 1, 1);
            AddSideQuad(g, "br_glass", L, side > 0 ? +1 : -1, -2.6, 3.8, 3.10, 3.10, 6.08, 3.30, 3.30, 7.20, 0, 1, 1);
            // Heavy armored titanium corner blast pillars framing the wraparound bridge glass!
            AddPipeSegment(g, new Vec3(side * 2.92, 6.02, 4.10), new Vec3(side * 3.04, 7.24, 4.44), radius: 0.16, mat: "br_gunmetal", layer: L);
            AddPipeSegment(g, new Vec3(side * 3.00, 6.02, -2.65), new Vec3(side * 3.18, 7.24, -2.65), radius: 0.16, mat: "br_gunmetal", layer: L);
            // Side armored bridge cheek bolsters aft of the side windows
            g.Add(new BoxElement { Material = "br_armor_sage", Layer = L, Position = new Vec3(side * 3.15, 6.62, -3.45), Size = new Vec3(0.65, 1.22, 1.55) });
        }

        // AFT Flag-Bridge / Engine-Control Observation Window overlooking Stern VLS & 6 Fusion Engines!
        AddUvQuad(g, "br_viewport_glow", L,
            new Vec3( 2.25, 6.12, -4.06), new Vec3(-2.25, 6.12, -4.06),
            new Vec3(-2.25, 7.12, -4.22), new Vec3( 2.25, 7.12, -4.22),
            new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));

        // Sleek Armored Bridge Blast Brow Roof (Y = 7.20 -> 7.90 — crisp visor that frames without hiding the front windows!)
        g.Add(new BoxElement { Material = "br_armor_sage", Layer = L, Position = new Vec3(0, 7.52,  0.10), Size = new Vec3(7.15, 0.66, 9.05) });
        g.Add(new WedgeElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(0, 7.52,  4.95), Size = new Vec3(6.65, 0.60, 0.72) });
        g.Add(new WedgeElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(0, 7.52, -4.95), Size = new Vec3(6.45, 0.60, 1.15), RotationDeg = new Vec3(0, 180, 0) });
        // Textured dark olive top command roof deck + perimeter low armored coaming walls
        AddUvQuad(g, "br_deck_olive", L,
            new Vec3(-3.55, 7.87, -4.40), new Vec3(-3.55, 7.87, 4.60),
            new Vec3( 3.55, 7.87,  4.60), new Vec3( 3.55, 7.87, -4.40),
            new Vec2(0, 0), new Vec2(0, 1.2), new Vec2(1.0, 1.2), new Vec2(1.0, 0));
        g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, 7.98,  4.52), Size = new Vec3(6.6, 0.24, 0.22) });
        g.Add(new BoxElement { Material = "br_hazard",   Layer = L, Position = new Vec3(0, 7.98, -4.35), Size = new Vec3(6.2, 0.20, 0.24) });

        // Upgraded Iconic Aft Cylindrical Comm/Waveguide Crossbar (honors 2540.dat in Avenger_Bridge.ldr!)
        g.Add(new CylElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, 7.65, -5.55), Radius = 0.42, Length = 5.60, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
        foreach (double sx in new[] { -2.2, 0.0, 2.2 })
            g.Add(new CylElement { Material = "br_armor_sage", Layer = L, Position = new Vec3(sx, 7.65, -5.55), Radius = 0.54, Length = 0.65, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
        // Copper waveguide feed loops & twin aft raked whip comm antennae
        foreach (double side in new[] { -1.0, 1.0 })
        {
            AddPipeSegment(g, new Vec3(side * 1.4, 7.65, -5.20), new Vec3(side * 1.4, 7.85, -4.40), radius: 0.10, mat: "br_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 2.65, 7.85, -5.55), new Vec3(side * 3.15, 11.45, -6.45), radius: 0.055, mat: "br_chrome", layer: L);
            g.Add(new CylElement { Material = "br_beacon_amber", Layer = L, Position = new Vec3(side * 3.16, 11.55, -6.47), Radius = 0.08, Length = 0.16, Segments = 10 });
        }

        // Primary Hero Parabolic Dish Pedestal Tower perched prominently on starboard-aft roof (-2.35, 9.65, -3.55)!
        g.Add(new CylElement { Material = "br_gunmetal",   Layer = L, Position = new Vec3(-2.35, 8.55, -3.55), Radius = 0.78, Length = 1.40, Segments = 16 });
        g.Add(new CylElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(-2.35, 9.32, -3.55), Radius = 0.58, Length = 0.30, Segments = 16 });
        // Port-aft tactical electronics chiller unit balancing the roof composition
        g.Add(new BoxElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(2.35, 8.22, -3.25), Size = new Vec3(1.65, 0.72, 1.85) });
        g.Add(new BoxElement { Material = "br_radiator",   Layer = L, Position = new Vec3(2.35, 8.60, -3.25), Size = new Vec3(1.25, 0.12, 1.45) });

        // Secondary Port Tactical Dish Pedestal + Sleek Low-Profile Roof Equipment Greebles!
        g.Add(new CylElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(2.75, 8.22, 2.25), Radius = 0.46, Length = 0.72, Segments = 14 });
        g.Add(new GreebleElement
        {
            Material = "br_deck_olive",
            AccentMaterial = "br_gunmetal",
            Layer = L,
            Position = new Vec3(0.0, 7.98, 2.15),
            Size = new Vec3(3.1, 0.26, 2.8),
            Style = GreebleStyle.Panels,
            Density = 4,
            Height = 0.26,
            Seed = 9901
        });

        return g;
    }

    private static List<GeometryElement> BuildTier4HeroMastAndRadarSuperstructure()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";

        // =========================================================================
        // TIER 4: SWEPT ARMORED LATTICE MAST, TWIN-WING AESA RADAR SAIL & FLAGSHIP SPIRE!
        // =========================================================================
        // Armored Mast Base Bunkhouse (Y = 7.85 -> 9.35, Z = -1.25)
        g.Add(new BoxElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(0, 8.60, -1.25), Size = new Vec3(3.2, 1.50, 3.4) });
        g.Add(new WedgeElement { Material = "br_armor_sage", Layer = L, Position = new Vec3(0, 8.60, 0.95), Size = new Vec3(2.9, 1.40, 1.1) });

        // Swept Central Armored Mast Box-Girder Spine (Y = 9.2 -> 14.3, raked slightly aft Z = -1.1 -> -1.75!)
        AddAlignedBeam(g, new Vec3(0, 9.1, -1.10), new Vec3(0, 14.3, -1.75), width: 1.15, height: 1.25, mat: "br_gunmetal", layer: L);
        // Twin Flanking Lattice Truss Struts + Diagonal Cross-Bracing for rich industrial battleship silhouette!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            Vec3 bBot = new(side * 1.15, 9.2, -0.95);
            Vec3 bTop = new(side * 0.62, 14.1, -1.70);
            AddPipeSegment(g, bBot, bTop, radius: 0.13, mat: "br_gunmetal", layer: L);
            // Aft diagonal brace legs anchoring mast solidly to roof
            AddPipeSegment(g, new Vec3(side * 1.35, 7.9, -3.15), new Vec3(side * 0.72, 11.4, -1.42), radius: 0.12, mat: "br_gunmetal", layer: L);
            // Cross-bracing X rungs between outer strut & central mast
            AddPipeSegment(g, new Vec3(side * 1.02, 10.1, -1.10), new Vec3(0, 11.0, -1.35), radius: 0.065, mat: "br_chrome", layer: L);
            AddPipeSegment(g, new Vec3(side * 0.84, 12.1, -1.40), new Vec3(0, 13.0, -1.60), radius: 0.065, mat: "br_chrome", layer: L);
        }

        // HERO TWIN-WING PHASED-ARRAY AESA FIRE-CONTROL RADAR SAIL (Y = 11.65, W = 7.6m!)
        const double ry = 11.65;
        const double rz = -1.42;
        g.Add(new BoxElement { Material = "br_armor_sage", Layer = L, Position = new Vec3(0, ry, rz), Size = new Vec3(7.4, 1.15, 0.92) });
        // Tapered armored wingtip shrouds + vertical dipole sensor rods + port/stbd mast strobes!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "br_deck_olive", Layer = L, Position = new Vec3(side * 3.95, ry, rz), Size = new Vec3(0.65, 0.85, 0.72) });
            AddPipeSegment(g, new Vec3(side * 4.25, ry - 0.95, rz), new Vec3(side * 4.25, ry + 1.35, rz), radius: 0.055, mat: "br_chrome", layer: L);
            g.Add(new CylElement { Material = "br_sensor_cyan", Layer = L, Position = new Vec3(side * 4.25, ry + 1.42, rz), Radius = 0.08, Length = 0.16, Segments = 10 });
            // Forward-pointing dual optical / laser rangefinder director blisters under radar wings!
            g.Add(new BoxElement { Material = "br_gunmetal",    Layer = L, Position = new Vec3(side * 2.35, ry - 0.82, rz + 0.35), Size = new Vec3(0.75, 0.52, 1.15) });
            g.Add(new CylElement { Material = "br_sensor_cyan", Layer = L, Position = new Vec3(side * 2.35, ry - 0.82, rz + 0.96), Radius = 0.16, Length = 0.12, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Textured AESA Phased-Array Radar Emitter Faces (`bridge_radar_array.png`) on Fore (+Z) & Aft (-Z) Sail Sides!
        AddUvQuad(g, "br_radar_array", L,
            new Vec3(-3.45, ry - 0.44, rz + 0.49), new Vec3( 3.45, ry - 0.44, rz + 0.49),
            new Vec3( 3.45, ry + 0.44, rz + 0.49), new Vec3(-3.45, ry + 0.44, rz + 0.49),
            new Vec2(0, 0), new Vec2(3, 0), new Vec2(3, 1), new Vec2(0, 1));
        AddUvQuad(g, "br_radar_array", L,
            new Vec3( 3.45, ry - 0.44, rz - 0.49), new Vec3(-3.45, ry - 0.44, rz - 0.49),
            new Vec3(-3.45, ry + 0.44, rz - 0.49), new Vec3( 3.45, ry + 0.44, rz - 0.49),
            new Vec2(0, 0), new Vec2(3, 0), new Vec2(3, 1), new Vec2(0, 1));
        // Glowing Emerald Active-Targeting Strip across radar sail brow
        g.Add(new BoxElement { Material = "br_radar_emerald", Layer = L, Position = new Vec3(0, ry + 0.62, rz + 0.36), Size = new Vec3(5.8, 0.14, 0.14) });

        // Top Mast Platform (supports rotating #avenger_iff_scanner at Y = 14.35!) + Anti-Collision Amber Strobe
        g.Add(new BoxElement { Material = "br_deck_olive",   Layer = L, Position = new Vec3(0, 14.12, -1.75), Size = new Vec3(2.2, 0.36, 1.95) });
        g.Add(new BoxElement { Material = "br_beacon_amber", Layer = L, Position = new Vec3(0, 14.18, -0.74), Size = new Vec3(0.45, 0.16, 0.12) });

        // HERO MULTI-STAGE TAPERED FLAGSHIP COMMS SPIRE (Y = 14.3 -> 17.85!)
        g.Add(new CylElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, 15.25, -2.05), Radius = 0.22, Length = 1.95, Segments = 14 });
        g.Add(new CylElement { Material = "br_chrome",   Layer = L, Position = new Vec3(0, 16.95, -2.05), Radius = 0.10, Length = 1.85, Segments = 12 });
        // Triple Horizontal Dipole Cross-Trees descending in width toward the peak!
        g.Add(new BoxElement { Material = "br_chrome", Layer = L, Position = new Vec3(0, 15.65, -2.05), Size = new Vec3(2.45, 0.08, 0.08) });
        g.Add(new BoxElement { Material = "br_chrome", Layer = L, Position = new Vec3(0, 16.45, -2.05), Size = new Vec3(1.65, 0.07, 0.07) });
        g.Add(new BoxElement { Material = "br_chrome", Layer = L, Position = new Vec3(0, 17.15, -2.05), Size = new Vec3(0.95, 0.06, 0.06) });
        // Glowing Flagship Peak Transponder Beacon!
        g.Add(new CylElement { Material = "br_sensor_cyan", Layer = L, Position = new Vec3(0, 17.92, -2.05), Radius = 0.13, Length = 0.24, Segments = 12 });

        return g;
    }

    /// <summary>
    /// 24-segment true concave 3D parabolic deep-space comms dish (facing +Z, origin = gimbal yoke!).
    /// Features both outer sage backing &amp; bright metallic inner reflector, bolted rim collar,
    /// and 3 chrome tripod feed struts converging onto a glowing cyan transceiver feed horn.
    /// </summary>
    private static List<GeometryElement> BuildParabolicCommsDish()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";
        const int segs = 24;

        // Cast-steel elevation gimbal yoke & rear transceiver housing
        g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, -0.35, -0.15), Size = new Vec3(0.76, 0.72, 0.56) });
        g.Add(new CylElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, 0, -0.12), Radius = 0.42, Length = 0.42, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

        // 3-ring lofted concave parabolic dish profile (Z advances forward as R widens -> concave bowl facing +Z!)
        (double R, double Z)[] prof =
        [
            (0.18, 0.06),
            (0.62, 0.15),
            (1.08, 0.31),
            (1.42, 0.50)
        ];
        for (int k = 0; k < prof.Length - 1; k++)
        {
            var (r0, z0) = prof[k];
            var (r1, z1) = prof[k + 1];
            // Outer dish backing (facing aft/outward -Z)
            AddZRingStrip(g, segs, z0 - 0.06, r0, z1 - 0.06, r1, "br_armor_sage", L, faceForwardInward: false);
            // Inner bright metallic concave parabolic reflector surface (facing forward/inward +Z!)
            AddZRingStrip(g, segs, z0, r0, z1, r1, "br_dish_metal", L, faceForwardInward: true);
        }
        // Bolted gunmetal rim collar closing outer & inner dish walls cleanly
        AddZRingStrip(g, segs, 0.44, 1.44, 0.52, 1.44, "br_gunmetal", L, faceForwardInward: false);
        AddZRingStrip(g, segs, 0.52, 1.44, 0.50, 1.40, "br_gunmetal", L, faceForwardInward: true);

        // 3 Slender Chrome Tripod Feed Struts converging onto Glowing Cyan Focal Sub-Reflector!
        Vec3 feedPos = new(0, 0, 0.96);
        for (int i = 0; i < 3; i++)
        {
            double ang = (i * 120.0 + 30.0) * System.Math.PI / 180.0;
            Vec3 rimPt = new(System.Math.Cos(ang) * 1.24, System.Math.Sin(ang) * 1.24, 0.42);
            AddPipeSegment(g, rimPt, feedPos, radius: 0.042, mat: "br_chrome", layer: L);
        }
        g.Add(new CylElement { Material = "br_gunmetal",    Layer = L, Position = new Vec3(0, 0, 0.98), Radius = 0.22, Length = 0.26, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "br_sensor_cyan", Layer = L, Position = new Vec3(0, 0, 0.83), Radius = 0.16, Length = 0.08, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "br_chrome",      Layer = L, Position = new Vec3(0, 0, 1.18), Radius = 0.05, Length = 0.24, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        return g;
    }

    private static List<GeometryElement> BuildBridgeCiwsTurret()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";

        g.Add(new PtElement { Name = "ciws_muzzle", Position = new Vec3(0, 0.42, 2.15) });
        g.Add(new CylElement { Material = "br_gunmetal",      Layer = L, Position = new Vec3(0, 0.28, 0), Radius = 0.62, Length = 0.56, Segments = 14 });
        g.Add(new BoxElement { Material = "br_armor_sage",    Layer = L, Position = new Vec3(0, 0.52, -0.05), Size = new Vec3(0.92, 0.48, 0.96) });
        g.Add(new CylElement { Material = "br_radar_emerald", Layer = L, Position = new Vec3(0.48, 0.58, 0.22), Radius = 0.11, Length = 0.22, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        foreach (double bx in new[] { -0.22, 0.22 })
        {
            AddPipeSegment(g, new Vec3(bx, 0.48, 0.35), new Vec3(bx, 0.60, 2.05), radius: 0.075, mat: "br_chrome", layer: L);
            g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(bx, 0.52, 0.85), Size = new Vec3(0.20, 0.20, 0.78), RotationDeg = new Vec3(-4, 0, 0) });
        }
        return g;
    }

    private static List<GeometryElement> BuildSatcomRadome()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";
        const int segs = 20;

        g.Add(new CylElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(0, 0.16, 0), Radius = 0.96, Length = 0.32, Segments = segs });
        // 3-tier lofted armored geodesic dome
        (double Y, double R)[] dome = [(0.30, 0.92), (0.68, 0.82), (0.98, 0.56), (1.14, 0.18)];
        for (int k = 0; k < dome.Length - 1; k++)
            AddVerticalRingStrip(g, segs, dome[k].Y, dome[k].R, dome[k + 1].Y, dome[k + 1].R, "br_armor_sage", L);
        g.Add(new CylElement { Material = "br_chrome",      Layer = L, Position = new Vec3(0, 1.38, 0), Radius = 0.045, Length = 0.55, Segments = 10 });
        g.Add(new CylElement { Material = "br_sensor_cyan", Layer = L, Position = new Vec3(0, 1.68, 0), Radius = 0.075, Length = 0.10, Segments = 10 });
        return g;
    }

    private static List<GeometryElement> BuildIffBarScanner()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_bridge";

        // Origin = exact vertical spin axle (ROT 0 deg 0 to spin!)
        g.Add(new CylElement { Material = "br_gunmetal",      Layer = L, Position = new Vec3(0, 0.25, 0), Radius = 0.32, Length = 0.50, Segments = 14 });
        g.Add(new BoxElement { Material = "br_armor_sage",    Layer = L, Position = new Vec3(0, 0.62, 0), Size = new Vec3(3.40, 0.34, 0.42) });
        g.Add(new BoxElement { Material = "br_radar_emerald", Layer = L, Position = new Vec3(0, 0.62, 0.22), Size = new Vec3(2.90, 0.14, 0.08) });
        foreach (double sx in new[] { -1.72, 1.72 })
            g.Add(new BoxElement { Material = "br_gunmetal", Layer = L, Position = new Vec3(sx, 0.62, 0), Size = new Vec3(0.18, 0.44, 0.52) });
        return g;
    }

    // === Lofted Geometry Helpers ===

    private static void AddSideQuad(
        List<GeometryElement> g, string mat, string layer,
        int sideSign, double z0, double z1,
        double xBot0, double xBot1, double yBot,
        double xTop0, double xTop1, double yTop,
        double u0, double u1, double vTop)
    {
        if (sideSign > 0)
        {
            // Right (+X outward): (bot0, top0, top1, bot1) -> Cross(+Y, +Z) = +X!
            AddUvQuad(g, mat, layer,
                new Vec3(xBot0, yBot, z0), new Vec3(xTop0, yTop, z0),
                new Vec3(xTop1, yTop, z1), new Vec3(xBot1, yBot, z1),
                new Vec2(u0, 1.0), new Vec2(u0, 1.0 - vTop), new Vec2(u1, 1.0 - vTop), new Vec2(u1, 1.0));
        }
        else
        {
            // Left (-X outward): (bot0, bot1, top1, top0) -> Cross(+Z, +Y) = -X!
            AddUvQuad(g, mat, layer,
                new Vec3(-xBot0, yBot, z0), new Vec3(-xBot1, yBot, z1),
                new Vec3(-xTop1, yTop, z1), new Vec3(-xTop0, yTop, z0),
                new Vec2(u0, 1.0), new Vec2(u1, 1.0), new Vec2(u1, 1.0 - vTop), new Vec2(u0, 1.0 - vTop));
        }
    }

    private static void AddEndQuad(
        List<GeometryElement> g, string mat, string layer,
        double z, int dirZ, double xBot, double yBot, double xTop, double yTop)
    {
        if (dirZ > 0)
        {
            // Facing +Z: (-xBot, yBot) -> (+xBot, yBot) -> (+xTop, yTop) -> (-xTop, yTop) => Cross(+X, +Y) = +Z!
            AddUvQuad(g, mat, layer,
                new Vec3(-xBot, yBot, z), new Vec3( xBot, yBot, z),
                new Vec3( xTop, yTop, z), new Vec3(-xTop, yTop, z),
                new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));
        }
        else
        {
            // Facing -Z: (+xBot, yBot) -> (-xBot, yBot) -> (-xTop, yTop) -> (+xTop, yTop) => Cross(-X, +Y) = -Z!
            AddUvQuad(g, mat, layer,
                new Vec3( xBot, yBot, z), new Vec3(-xBot, yBot, z),
                new Vec3(-xTop, yTop, z), new Vec3( xTop, yTop, z),
                new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));
        }
    }

    private static void AddZRingStrip(
        List<GeometryElement> g, int segs,
        double z0, double r0, double z1, double r1,
        string mat, string layer, bool faceForwardInward)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);
            // At a=0: p00=(r0,0,z0), p01=(r0, +dy, z0), p10=(r1, 0, z1) with r1>r0, z1>z0.
            // e1 = p01-p00 = +Y; e2 = p10-p00 = (+dr, 0, +dz); Cross(+Y, (+dr,0,+dz)) = (+dz, 0, -dr) -> aft/outward!
            if (!faceForwardInward)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p01, P3 = p11, P4 = p10 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
        }
    }

    private static void AddVerticalRingStrip(
        List<GeometryElement> g, int segs,
        double y0, double r0, double y1, double r1,
        string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(System.Math.Cos(a0) * r0, y0, System.Math.Sin(a0) * r0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, y0, System.Math.Sin(a1) * r0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, y1, System.Math.Sin(a1) * r1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, y1, System.Math.Sin(a0) * r1);
            g.Add(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
        }
    }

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

    private static void AddAlignedBeam(List<GeometryElement> g, Vec3 a, Vec3 b, double width, double height, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.05) return;
        Vec3 dir = delta / len;
        Vec3 right = Vec3.UnitX;
        Vec3 fwd = Vec3.Cross(right, dir).Normalized();
        right = Vec3.Cross(dir, fwd).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd).ExtractEulerDeg();
        g.Add(new BoxElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Size = new Vec3(width, len, height), RotationDeg = rot });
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
        g.Add(new CylElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Radius = radius, Length = len + radius * 0.4, Segments = 10, RotationDeg = rot });
    }
}

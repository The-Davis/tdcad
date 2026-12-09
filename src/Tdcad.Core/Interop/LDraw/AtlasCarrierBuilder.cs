using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.FilmStudio;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasCarrierRigOptions(
    double BowDoorOpen01 = 1.0,
    double PortWingDoorOpen01 = 1.0,
    double StarboardWingDoorOpen01 = 1.0);

public sealed record AtlasCarrierBuildReport(
    string CarrierPath,
    string HalfOpenCarrierPath,
    string ClosedCarrierPath,
    string TexturesDirectory,
    int TotalRootElements,
    int HangarBayCount,
    int TotalDoorSlats,
    int NacelleCount,
    int PointDefenseTurretCount,
    int TextureFilesGenerated,
    List<string> SubmodelFiles);

/// <summary>
/// Reimagines and builds the modular, Avenger-faction modernized Atlas Class Carrier
/// (`Atlas_Modernized.tdcad`, `Atlas_Modernized_HalfOpen.tdcad`, `Atlas_Modernized_Closed.tdcad` + 10 modular sub-models):
///  - Preserves the iconic carrier silhouette: broad bow hangar bay, deep forward ventral keel fin,
///    4 long forward bow approach/guidance lances (to Z=+78.2), pinched midship waist with dual dorsal
///    armored radomes, twin wide aft wing-sponson launch bays, stepped aft Command Bridge Citadel,
///    and 6 Avenger-faction industrial fusion nacelles (to Z=-78.2, total LengthZ = 156.4 CAD units).
///  - Features 3 articulated sectional roll-up "garage door" armored shutters (12 Bow slats + 2x11 Wing slats)
///    driven by <see cref="AtlasCarrierRig"/> C1-continuous J-tracks that glide inside cheek guide channels,
///    curve smoothly around armored brow roller elbows, and recess cleanly inside internal hull/sponson pockets when open.
/// </summary>
public static class AtlasCarrierBuilder
{
    public const string CarrierFileName = "Atlas_Modernized.tdcad";
    public const string HalfOpenCarrierFileName = "Atlas_Modernized_HalfOpen.tdcad";
    public const string ClosedCarrierFileName = "Atlas_Modernized_Closed.tdcad";
    public const string HullSubmodelFileName = "Atlas_Hull_Modernized.tdcad";
    public const string BowHangarSubmodelFileName = "Atlas_BowHangar_Modernized.tdcad";
    public const string BowSlatSubmodelFileName = "Atlas_BowHangar_Slat.tdcad";
    public const string BowLeadSlatSubmodelFileName = "Atlas_BowHangar_LeadSlat.tdcad";
    public const string WingPortSubmodelFileName = "Atlas_WingSponson_Port_Modernized.tdcad";
    public const string WingStarboardSubmodelFileName = "Atlas_WingSponson_Starboard_Modernized.tdcad";
    public const string WingSlatSubmodelFileName = "Atlas_WingHangar_Slat.tdcad";
    public const string WingLeadSlatSubmodelFileName = "Atlas_WingHangar_LeadSlat.tdcad";
    public const string BridgeSubmodelFileName = "Atlas_Bridge_Modernized.tdcad";
    public const string EngineSubmodelFileName = "Atlas_Engine_Modernized.tdcad";

    public static readonly Vec3 PortWingPos = new(16.0, 0.0, -39.0);
    public static readonly Vec3 StarboardWingPos = new(-16.0, 0.0, -39.0);
    public static readonly Vec3 BridgeMountPos = new(0.0, 8.60, -39.0);
    public static readonly Vec3 EngineMountPos = new(0.0, 0.0, -61.50);

    private readonly record struct HullSection(
        double Z,
        double XBot,
        double YBot,
        double XMid,
        double YMid,
        double XDeck,
        double YDeck,
        double XOlive,
        bool LitCasemate = true);

    public static AtlasCarrierBuildReport BuildStandaloneCarrier(string modelDirectory, AtlasCarrierRigOptions? rig = null)
    {
        rig ??= new AtlasCarrierRigOptions();
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateAtlasCarrierTextures(texDir);

        // Remove obsolete single-leaf swing-door submodels if upgrading an existing carrier folder
        foreach (string obsolete in new[] { "Atlas_BowHangar_Door.tdcad", "Atlas_WingHangar_Door.tdcad" })
        {
            string obsPath = Path.Combine(modelDirectory, obsolete);
            if (File.Exists(obsPath))
                File.Delete(obsPath);
        }

        WriteSubmodel(Path.Combine(modelDirectory, HullSubmodelFileName), BuildHullSource());
        WriteSubmodel(Path.Combine(modelDirectory, BowHangarSubmodelFileName), BuildBowHangarSource());

        WriteSubmodel(Path.Combine(modelDirectory, BowSlatSubmodelFileName), BuildGarageDoorSlatSource(
            layer: "atlas_bow_door",
            slatWidth: AtlasCarrierRig.BowBayTrack.SlatWidth,
            slatLength: AtlasCarrierRig.BowBayTrack.SlatLength,
            halfThickness: AtlasCarrierRig.BowBayTrack.SlatHalfThickness,
            isLeadSlat: false,
            bayLabel: "BOW LAUNCH BAY #1"));
        WriteSubmodel(Path.Combine(modelDirectory, BowLeadSlatSubmodelFileName), BuildGarageDoorSlatSource(
            layer: "atlas_bow_door",
            slatWidth: AtlasCarrierRig.BowBayTrack.SlatWidth,
            slatLength: AtlasCarrierRig.BowBayTrack.SlatLength,
            halfThickness: AtlasCarrierRig.BowBayTrack.SlatHalfThickness,
            isLeadSlat: true,
            bayLabel: "BOW LAUNCH BAY #1"));

        WriteSubmodel(Path.Combine(modelDirectory, WingPortSubmodelFileName), BuildWingSponsonSource(isPortPositiveX: true));
        WriteSubmodel(Path.Combine(modelDirectory, WingStarboardSubmodelFileName), BuildWingSponsonSource(isPortPositiveX: false));

        WriteSubmodel(Path.Combine(modelDirectory, WingSlatSubmodelFileName), BuildGarageDoorSlatSource(
            layer: "atlas_wing_doors",
            slatWidth: AtlasCarrierRig.PortWingBayTrack.SlatWidth,
            slatLength: AtlasCarrierRig.PortWingBayTrack.SlatLength,
            halfThickness: AtlasCarrierRig.PortWingBayTrack.SlatHalfThickness,
            isLeadSlat: false,
            bayLabel: "WING LAUNCH BAY"));
        WriteSubmodel(Path.Combine(modelDirectory, WingLeadSlatSubmodelFileName), BuildGarageDoorSlatSource(
            layer: "atlas_wing_doors",
            slatWidth: AtlasCarrierRig.PortWingBayTrack.SlatWidth,
            slatLength: AtlasCarrierRig.PortWingBayTrack.SlatLength,
            halfThickness: AtlasCarrierRig.PortWingBayTrack.SlatHalfThickness,
            isLeadSlat: true,
            bayLabel: "WING LAUNCH BAY"));

        WriteSubmodel(Path.Combine(modelDirectory, BridgeSubmodelFileName), BuildBridgeSource());
        WriteSubmodel(Path.Combine(modelDirectory, EngineSubmodelFileName), BuildEngineSource());

        string openPath = Path.Combine(modelDirectory, CarrierFileName);
        var (openSrc, openCount) = GenerateRootAssemblySource(
            rig.BowDoorOpen01, rig.PortWingDoorOpen01, rig.StarboardWingDoorOpen01,
            "LAUNCH BAYS RETRACTED INSIDE HULL (OPEN)");
        File.WriteAllText(openPath, openSrc, Encoding.UTF8);

        string halfOpenPath = Path.Combine(modelDirectory, HalfOpenCarrierFileName);
        var (halfSrc, _) = GenerateRootAssemblySource(
            0.48, 0.48, 0.48,
            "LAUNCH BAY GARAGE DOORS MID-RETRACTION (50%)");
        File.WriteAllText(halfOpenPath, halfSrc, Encoding.UTF8);

        string closedPath = Path.Combine(modelDirectory, ClosedCarrierFileName);
        var (closedSrc, _) = GenerateRootAssemblySource(
            0.0, 0.0, 0.0,
            "LAUNCH BAY GARAGE DOORS SEALED SHUT (CRUISE)");
        File.WriteAllText(closedPath, closedSrc, Encoding.UTF8);

        List<string> submodels =
        [
            HullSubmodelFileName,
            BowHangarSubmodelFileName,
            BowSlatSubmodelFileName,
            BowLeadSlatSubmodelFileName,
            WingPortSubmodelFileName,
            WingStarboardSubmodelFileName,
            WingSlatSubmodelFileName,
            WingLeadSlatSubmodelFileName,
            BridgeSubmodelFileName,
            EngineSubmodelFileName
        ];

        return new AtlasCarrierBuildReport(
            CarrierPath: openPath,
            HalfOpenCarrierPath: halfOpenPath,
            ClosedCarrierPath: closedPath,
            TexturesDirectory: texDir,
            TotalRootElements: openCount,
            HangarBayCount: 3,
            TotalDoorSlats: AtlasCarrierRig.TotalSlatCount,
            NacelleCount: 6,
            PointDefenseTurretCount: 24,
            TextureFilesGenerated: 22,
            SubmodelFiles: submodels);
    }

    private static void WriteSubmodel(string path, string source) =>
        File.WriteAllText(path, source, Encoding.UTF8);

    private static (string Source, int ElementCount) GenerateRootAssemblySource(
        double bowOpen01,
        double portWingOpen01,
        double stbdWingOpen01,
        string configLabel)
    {
        var sb = new StringBuilder();
        int count = 0;

        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            count++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — ATLAS CLASS CARRIER (Avenger-Faction Modernized Edition)");
        sb.AppendLine("# Modular Capital Carrier with 3 Retractable Sectional Garage-Door Launch Bays:");
        sb.AppendLine("#   - Bay #1: Bow Launch Bay  (12 articulated slats along internal C1 J-track)");
        sb.AppendLine("#   - Bay #2: Port Wing Bay   (11 articulated slats recessed inside wing sponson)");
        sb.AppendLine("#   - Bay #3: Stbd Wing Bay   (11 articulated slats recessed inside wing sponson)");
        sb.AppendLine("#   - Driven deterministically via Tdcad.Core.FilmStudio.AtlasCarrierRig");
        sb.AppendLine($"# Configuration: {configLabel} (Bow={bowOpen01:0.00}, Port={portWingOpen01:0.00}, Stbd={stbdWingOpen01:0.00})");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (string layerName in new[]
        {
            "atlas_hull",
            "atlas_bow_hangar",
            "atlas_bow_door",
            "atlas_wing_sponsons",
            "atlas_wing_doors",
            "atlas_bridge",
            "atlas_engines"
        })
        {
            Emit(new LayerDef { Name = layerName, Hidden = false, Cutaway = false, Alpha = 0.24f });
        }
        sb.AppendLine();

        Emit(new RefElement { Target = HullSubmodelFileName, Layer = "atlas_hull", Position = Vec3.Zero, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = BowHangarSubmodelFileName, Layer = "atlas_bow_hangar", Position = Vec3.Zero, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = WingPortSubmodelFileName, Layer = "atlas_wing_sponsons", Position = PortWingPos, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = WingStarboardSubmodelFileName, Layer = "atlas_wing_sponsons", Position = StarboardWingPos, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = BridgeSubmodelFileName, Layer = "atlas_bridge", Position = BridgeMountPos, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = EngineSubmodelFileName, Layer = "atlas_engines", Position = EngineMountPos, RotationDeg = Vec3.Zero });
        sb.AppendLine();

        sb.AppendLine("# --- Articulated Sectional Garage-Door Slats (Bow #1: 12 Slats) ---");
        EmitSlatSequence(AtlasCarrierRig.BowBayTrack, bowOpen01, "atlas_bow_door", BowLeadSlatSubmodelFileName, BowSlatSubmodelFileName);

        sb.AppendLine("# --- Articulated Sectional Garage-Door Slats (Port Wing #2: 11 Slats) ---");
        EmitSlatSequence(AtlasCarrierRig.PortWingBayTrack, portWingOpen01, "atlas_wing_doors", WingLeadSlatSubmodelFileName, WingSlatSubmodelFileName);

        sb.AppendLine("# --- Articulated Sectional Garage-Door Slats (Starboard Wing #3: 11 Slats) ---");
        EmitSlatSequence(AtlasCarrierRig.StarboardWingBayTrack, stbdWingOpen01, "atlas_wing_doors", WingLeadSlatSubmodelFileName, WingSlatSubmodelFileName);

        return (sb.ToString(), count);

        void EmitSlatSequence(GarageDoorTrackSpec track, double open01, string layer, string leadTarget, string stdTarget)
        {
            SlatTrackPose[] poses = track.EvaluateSlats(open01);
            for (int i = 0; i < poses.Length; i++)
            {
                var p = poses[i];
                Emit(new RefElement
                {
                    Target = i == 0 ? leadTarget : stdTarget,
                    Layer = layer,
                    Position = p.Position,
                    RotationDeg = new Vec3(p.PitchDeg, 0.0, 0.0)
                });
            }
            sb.AppendLine();
        }
    }

    private static List<MaterialDef> BuildSharedMaterials() =>
    [
        new() { Name = "at_armor_sage",   Color = new Color4(0.96f, 0.97f, 0.96f, 1f), Roughness = 0.42f, Metallic = 0.60f, TexturePath = "textures/hull_top_armor_sage.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_armor_olive",  Color = new Color4(0.95f, 0.96f, 0.94f, 1f), Roughness = 0.46f, Metallic = 0.56f, TexturePath = "textures/hull_top_deck_olive.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_armor_mint",   Color = new Color4(0.62f, 0.76f, 0.62f, 1f), Roughness = 0.38f, Metallic = 0.54f },
        new() { Name = "at_casemate_lit", Color = new Color4(0.97f, 0.97f, 0.96f, 1f), Roughness = 0.40f, Metallic = 0.58f, Emissive = 0.18f, TexturePath = "textures/hull_top_casemate_lit.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_keel_steel",   Color = new Color4(0.88f, 0.90f, 0.92f, 1f), Roughness = 0.44f, Metallic = 0.78f, TexturePath = "textures/hull_keel_gunmetal.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_flight_deck",  Color = new Color4(0.96f, 0.97f, 0.98f, 1f), Roughness = 0.42f, Metallic = 0.68f, TexturePath = "textures/atlas_flight_deck.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_hangar_door",  Color = new Color4(0.95f, 0.96f, 0.94f, 1f), Roughness = 0.44f, Metallic = 0.60f, TexturePath = "textures/atlas_hangar_door.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_roundel",      Color = new Color4(0.96f, 0.97f, 0.96f, 1f), Roughness = 0.42f, Metallic = 0.58f, TexturePath = "textures/atlas_squadron_roundel.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_radiator",     Color = new Color4(0.95f, 0.94f, 0.92f, 1f), Roughness = 0.48f, Metallic = 0.72f, Emissive = 0.24f, TexturePath = "textures/engine_radiator_vent.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_hazard",       Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png", Tile = new Vec2(2, 1) },
        new() { Name = "at_casing_tex",   Color = new Color4(0.88f, 0.90f, 0.94f, 1f), Roughness = 0.36f, Metallic = 0.80f, TexturePath = "textures/engine_casing_industrial.png", Tile = new Vec2(2, 1) },
        new() { Name = "at_plasma_tex",   Color = new Color4(0.95f, 1.00f, 1.00f, 1f), Roughness = 0.12f, Metallic = 0.08f, Emissive = 4.2f, TexturePath = "textures/engine_plasma_core.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_bridge_glow",  Color = new Color4(1.00f, 0.98f, 0.95f, 1f), Roughness = 0.14f, Metallic = 0.25f, Emissive = 1.75f, TexturePath = "textures/bridge_viewport_glow.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_radar_array",  Color = new Color4(0.96f, 0.97f, 0.95f, 1f), Roughness = 0.36f, Metallic = 0.68f, Emissive = 0.35f, TexturePath = "textures/bridge_radar_array.png", Tile = new Vec2(1, 1) },
        new() { Name = "at_gunmetal",     Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.38f, Metallic = 0.84f },
        new() { Name = "at_dark_steel",   Color = new Color4(0.13f, 0.14f, 0.17f, 1f), Roughness = 0.52f, Metallic = 0.78f },
        new() { Name = "at_scorched",     Color = new Color4(0.11f, 0.11f, 0.13f, 1f), Roughness = 0.62f, Metallic = 0.72f },
        new() { Name = "at_chrome",       Color = new Color4(0.82f, 0.86f, 0.90f, 1f), Roughness = 0.16f, Metallic = 0.95f },
        new() { Name = "at_copper",       Color = new Color4(0.58f, 0.42f, 0.30f, 1f), Roughness = 0.32f, Metallic = 0.86f },
        new() { Name = "at_glass",        Color = new Color4(0.36f, 0.86f, 1.00f, 1f), Alpha = 0.40f, Roughness = 0.08f, Metallic = 0.35f },
        new() { Name = "at_plasma_core",  Color = new Color4(0.35f, 0.94f, 1.00f, 1f), Roughness = 0.12f, Metallic = 0.05f, Emissive = 4.6f },
        new() { Name = "at_weapon_glow",  Color = new Color4(0.32f, 0.98f, 0.64f, 1f), Roughness = 0.18f, Metallic = 0.15f, Emissive = 3.2f },
        new() { Name = "at_hangar_glow",  Color = new Color4(0.42f, 0.90f, 1.00f, 1f), Roughness = 0.14f, Metallic = 0.12f, Emissive = 2.8f },
        new() { Name = "at_strobe_amber", Color = new Color4(1.00f, 0.74f, 0.22f, 1f), Roughness = 0.20f, Metallic = 0.15f, Emissive = 2.8f },
        new() { Name = "at_reactor_hot",  Color = new Color4(1.00f, 0.34f, 0.12f, 1f), Roughness = 0.22f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "at_nav_red",      Color = new Color4(1.00f, 0.20f, 0.16f, 1f), Roughness = 0.18f, Metallic = 0.12f, Emissive = 3.8f },
        new() { Name = "at_nav_green",    Color = new Color4(0.18f, 1.00f, 0.36f, 1f), Roughness = 0.18f, Metallic = 0.12f, Emissive = 3.8f }
    ];

    private static string BeginSubmodelDocument(string commentHeader, string layerName, out StringBuilder sb)
    {
        sb = new StringBuilder();
        sb.AppendLine($"# {commentHeader}");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildSharedMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layerName, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        sb.AppendLine();
        return layerName;
    }

    private static void EmitElements(StringBuilder sb, IEnumerable<TdcadElement> elements, string indent = "")
    {
        foreach (var el in elements)
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
    }

    // =========================================================================
    // 1. MONOLITHIC LOFTED HULL, VENTRAL KEEL FIN, RADOMES, ANTENNAS & PD TURRETS
    // =========================================================================
    private static string BuildHullSource()
    {
        string L = BeginSubmodelDocument("EXODUS WARS — ATLAS CLASS CARRIER: MAIN HULL & KEEL FIN", "atlas_hull", out var sb);
        var g = new List<GeometryElement>();

        // Reusable articulated 2-axis PD turret submodels inside hull
        sb.AppendLine("# --- Reusable 2-Axis Point-Defense Turret Submodels ---");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_pd_base" }));
        EmitElements(sb, BuildPointDefenseBase(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_pd_turret" }));
        EmitElements(sb, BuildPointDefenseTurretHead(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_pd_barrels" }));
        EmitElements(sb, BuildPointDefenseBarrels(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        sb.AppendLine("# --- Reusable Mint-Sage Armored Sensor Radome ---");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_sensor_radome" }));
        EmitElements(sb, BuildSensorRadome(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        // A. Midship & Aft Lofted Monolithic Hull Shell (Z = -58.5 -> +34.5)
        HullSection[] sections =
        [
            new(-58.5, 11.2, -5.6, 13.8,  0.5, 11.4, 8.6, 5.2, LitCasemate: false),
            new(-42.0, 11.6, -5.8, 14.2,  0.8, 11.8, 8.6, 5.2, LitCasemate: true),
            new(-21.0, 11.2, -5.6, 13.8,  0.8, 11.4, 8.6, 5.0, LitCasemate: true),
            new(-12.0,  8.8, -5.2, 10.6,  0.6,  8.6, 8.2, 4.4, LitCasemate: true),
            new(  6.0,  6.2, -5.0,  7.4,  0.5,  6.2, 7.6, 3.8, LitCasemate: true),
            new( 20.0,  7.2, -5.2,  8.8,  0.6,  7.4, 8.2, 4.2, LitCasemate: true),
            new( 34.5,  9.2, -5.6, 11.0,  1.2, 10.8, 8.6, 6.2, LitCasemate: false)
        ];

        for (int i = 0; i < sections.Length - 1; i++)
            AddLoftedHullSegment(g, sections[i], sections[i + 1], L);

        // Seal aft stern bulkhead of main hull (Z = -58.5)
        AddFlatEndCapQuad(g, "at_dark_steel", L, -58.5, sections[0].XBot, sections[0].YBot, sections[0].XMid, sections[0].YMid, sections[0].XDeck, sections[0].YDeck, faceAft: true);
        // Forward bulkhead wall at Z = +34.5: closes lower hull & side gussets while leaving a clean dark pocket slot
        // at X in [-7.25, +7.25], Y in [7.20, 8.20] so Bow garage-door slats retract cleanly inside the hull!
        AddUvQuad(g, "at_dark_steel", L,
            new Vec3(-9.2, -5.6, 34.5), new Vec3(9.2, -5.6, 34.5),
            new Vec3(11.0,  1.2, 34.5), new Vec3(-11.0, 1.2, 34.5),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 0.5), new Vec2(0, 0.5));
        AddUvQuad(g, "at_dark_steel", L,
            new Vec3(-11.0, 1.2, 34.5), new Vec3(11.0, 1.2, 34.5),
            new Vec3(10.8, 7.20, 34.5), new Vec3(-10.8, 7.20, 34.5),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 0.5), new Vec2(0, 0.5));
        foreach (double sSign in new[] { -1.0, 1.0 })
        {
            double ax = sSign < 0 ? -10.8 : 7.25;
            double bx = sSign < 0 ? -7.25 : 10.8;
            AddUvQuad(g, "at_dark_steel", L,
                new Vec3(ax, 7.20, 34.5), new Vec3(bx, 7.20, 34.5),
                new Vec3(bx, 8.60, 34.5), new Vec3(ax, 8.60, 34.5),
                new Vec2(0, 0), new Vec2(0.3, 0), new Vec2(0.3, 0.3), new Vec2(0, 0.3));
        }
        AddUvQuad(g, "at_dark_steel", L,
            new Vec3(-7.25, 8.18, 34.5), new Vec3(7.25, 8.18, 34.5),
            new Vec3( 7.25, 8.60, 34.5), new Vec3(-7.25, 8.60, 34.5),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 0.1), new Vec2(0, 0.1));
        // Interior recessed shutter slot shadow liners behind Z = 34.5 so looking inside the open slot stays dark
        g.Add(new BoxElement { Material = "at_dark_steel", Layer = L, Position = new Vec3(0, 7.12, 33.4), Size = new Vec3(14.5, 0.25, 2.2) });
        g.Add(new BoxElement { Material = "at_dark_steel", Layer = L, Position = new Vec3(-7.35, 7.70, 33.4), Size = new Vec3(0.30, 1.15, 2.2) });
        g.Add(new BoxElement { Material = "at_dark_steel", Layer = L, Position = new Vec3( 7.35, 7.70, 33.4), Size = new Vec3(0.30, 1.15, 2.2) });

        // B. Bow Cheek Sponsons framing the central Bow Hangar Bay (|X| in [7.2, 11.0], Z = +34.5 -> +61.5)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double xIn = side * 7.2;
            double xOut = side * 11.0;
            // Lower under-bay hull belly bridging port & starboard cheeks (Y = -5.6 -> +0.8)
            if (side > 0)
            {
                AddLoftedBowBelly(g, L);
            }

            // Cheek sponson sloped hull wall (from Z=34.5 Y_top=8.6 down to Z=61.5 Y_top=1.6)
            AddBowCheekSponson(g, side, xIn, xOut, L);

            // Squadron Roundel plaque on outer vertical bow cheek (Z = 47..53, Y = -2.8..+2.8)
            double rx = side * 11.04;
            if (side > 0)
            {
                AddUvQuad(g, "at_roundel", L,
                    new Vec3(rx, -2.6, 53.0), new Vec3(rx, -2.6, 47.0),
                    new Vec3(rx,  2.6, 47.0), new Vec3(rx,  2.6, 53.0),
                    new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));
            }
            else
            {
                AddUvQuad(g, "at_roundel", L,
                    new Vec3(rx, -2.6, 47.0), new Vec3(rx, -2.6, 53.0),
                    new Vec3(rx,  2.6, 53.0), new Vec3(rx,  2.6, 47.0),
                    new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0), new Vec2(0, 0));
            }

            // Iconic circular armored emitter port at bow-waist transition (X = ±11.05, Y = 3.2, Z = 34.8)
            g.Add(new CylElement { Material = "at_armor_mint", Layer = L, Position = new Vec3(side * 11.0, 3.2, 34.8), Radius = 1.95, Length = 0.65, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "at_gunmetal",   Layer = L, Position = new Vec3(side * 11.35, 3.2, 34.8), Radius = 0.92, Length = 0.35, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "at_hangar_glow", Layer = L, Position = new Vec3(side * 11.50, 3.2, 34.8), Radius = 0.42, Length = 0.16, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        }

        // C. Deep Forward Ventral Keel Fin (signature silhouette from side profile! Z = +24.5 -> +54.0, Y = -5.6 -> -18.5)
        AddVentralKeelFin(g, L);

        // D. 4 Forward Bow Guidance Lances / Approach Antennas (reaching Z = +78.2!)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Upper cheek targeting lances (mounted at X = ±9.6, Y = 1.4, Z = 51 -> 78.2)
            AddGuidanceLance(g, new Vec3(side * 9.6, 1.4, 51.0), zTip: 78.2, L);
            // Lower ventral keel approach antennas (mounted at X = ±4.2, Y = -8.8, Z = 50 -> 78.2)
            AddGuidanceLance(g, new Vec3(side * 4.2, -8.8, 50.0), zTip: 78.2, L);
        }

        // E. Midship & Aft Structural Armor Ribs + Dorsal Olive Deck Trim
        foreach (double rz in new[] { -16.0, -4.0, 6.0, 16.0, 26.0 })
        {
            double xOut = EvalHullXMid(rz) + 0.16;
            g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(0, 8.35, rz), Size = new Vec3(xOut * 1.45, 0.35, 0.55) });
        }
        // Dorsal spine armored bridge-to-bow conduit spine
        g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(0, 8.75, 10.0), Size = new Vec3(1.6, 0.35, 44.0) });

        EmitElements(sb, g);
        sb.AppendLine();

        // F. Twin Dorsal + Twin Ventral Armored Mint-Sage Radomes
        sb.AppendLine("# --- Twin Dorsal & Twin Ventral Armored Sensor Radomes ---");
        EmitElements(sb,
        [
            new RefElement { Target = "#atlas_sensor_radome", Layer = L, Position = new Vec3(0, 8.60, 21.5), RotationDeg = Vec3.Zero },
            new RefElement { Target = "#atlas_sensor_radome", Layer = L, Position = new Vec3(0, 8.05, -4.5), RotationDeg = Vec3.Zero },
            new RefElement { Target = "#atlas_sensor_radome", Layer = L, Position = new Vec3(0, -5.65, -28.0), RotationDeg = new Vec3(180, 0, 0) },
            new RefElement { Target = "#atlas_sensor_radome", Layer = L, Position = new Vec3(0, -5.75, -42.0), RotationDeg = new Vec3(180, 0, 0) }
        ]);
        sb.AppendLine();

        // G. Articulated 2-Axis Point-Defense Turret Batteries across Hull, Waist & Ventral Keel
        sb.AppendLine("# --- Articulated 2-Axis Point-Defense Turrets (Bow, Waist Clusters, Aft Flanks, Ventral Keel) ---");
        var pdMounts = new (Vec3 Pos, double BaseYaw, double BarrelYaw, double BarrelPitch)[]
        {
            // Bow upper flank PDs
            (new( 10.6,  4.8,  41.0),   0,  90,  -8),
            (new(-10.6,  4.8,  41.0), 180, -90,  -8),
            (new( 10.6,  4.4,  28.0),   0,  90,  -6),
            (new(-10.6,  4.4,  28.0), 180, -90,  -6),
            // Pinched midship waist 3-gun broadside clusters (Z = 2, 6, 10)
            (new(  7.4,  2.8,   2.0),   0,  90,   0),
            (new(  7.2,  2.8,   6.0),   0,  90,   0),
            (new(  7.4,  2.8,  10.0),   0,  90,   0),
            (new( -7.4,  2.8,   2.0), 180, -90,   0),
            (new( -7.2,  2.8,   6.0), 180, -90,   0),
            (new( -7.4,  2.8,  10.0), 180, -90,   0),
            // Mid-aft flank PDs
            (new( 13.6,  3.2, -18.0),   0,  90,  -5),
            (new(-13.6,  3.2, -18.0), 180, -90,  -5),
            // Ventral forward keel fin PDs
            (new(  3.2, -13.5, 42.0),   0,  90,  10),
            (new( -3.2, -13.5, 42.0), 180, -90,  10),
            // Ventral aft under-hull PDs
            (new(  8.8, -5.0, -35.0),   0,  90,  14),
            (new( -8.8, -5.0, -35.0), 180, -90,  14)
        };

        foreach (var m in pdMounts)
            EmitPdTurretInstance(sb, L, m.Pos, m.BaseYaw, m.BarrelYaw, m.BarrelPitch);

        return sb.ToString();
    }

    private static void AddLoftedHullSegment(List<GeometryElement> g, HullSection a, HullSection b, string layer)
    {
        foreach (double side in new[] { -1.0, 1.0 })
        {
            Vec3 aBot = new(side * a.XBot, a.YBot, a.Z);
            Vec3 bBot = new(side * b.XBot, b.YBot, b.Z);
            Vec3 aMid = new(side * a.XMid, a.YMid, a.Z);
            Vec3 bMid = new(side * b.XMid, b.YMid, b.Z);
            Vec3 aDeck = new(side * a.XDeck, a.YDeck, a.Z);
            Vec3 bDeck = new(side * b.XDeck, b.YDeck, b.Z);
            Vec3 aOlv = new(side * a.XOlive, a.YDeck + 0.02, a.Z);
            Vec3 bOlv = new(side * b.XOlive, b.YDeck + 0.02, b.Z);

            double segLen = System.Math.Abs(b.Z - a.Z);
            double uSpan = System.Math.Max(1.0, System.Math.Round(segLen / 16.0));
            string wallMat = (a.LitCasemate && b.LitCasemate) ? "at_casemate_lit" : "at_armor_sage";

            // Lower chine bevel (bot -> mid)
            AddOrientedStripQuad(g, "at_armor_sage", layer, aBot, bBot, bMid, aMid, uSpan, 0.5, side > 0);
            // Upper tumblehome armor belt (mid -> deck)
            AddOrientedStripQuad(g, wallMat, layer, aMid, bMid, bDeck, aDeck, uSpan, 0.8, side > 0);
            // Dorsal outer sage shoulder (deck -> olive spine border)
            AddOrientedStripQuad(g, "at_armor_sage", layer, aDeck, bDeck, bOlv, aOlv, uSpan, 0.6, side > 0);
        }

        // Bottom keel belly plate (XBot port -> XBot starboard, facing down)
        Vec3 aBotP = new(a.XBot, a.YBot, a.Z);
        Vec3 bBotP = new(b.XBot, b.YBot, b.Z);
        Vec3 aBotS = new(-a.XBot, a.YBot, a.Z);
        Vec3 bBotS = new(-b.XBot, b.YBot, b.Z);
        AddOrientedQuadDown(g, "at_armor_sage", layer, aBotS, bBotS, bBotP, aBotP);

        // Dorsal central dark-olive armor spine deck (XOlive starboard -> XOlive port, facing up)
        Vec3 aOlvP = new(a.XOlive, a.YDeck + 0.02, a.Z);
        Vec3 bOlvP = new(b.XOlive, b.YDeck + 0.02, b.Z);
        Vec3 aOlvS = new(-a.XOlive, a.YDeck + 0.02, a.Z);
        Vec3 bOlvS = new(-b.XOlive, b.YDeck + 0.02, b.Z);
        double dLen = System.Math.Max(1.0, System.Math.Round(System.Math.Abs(b.Z - a.Z) / 14.0));
        AddUvQuad(g, "at_armor_olive", layer,
            aOlvS, aOlvP, bOlvP, bOlvS,
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, dLen), new Vec2(0, dLen));
    }

    private static void AddLoftedBowBelly(List<GeometryElement> g, string layer)
    {
        // Connects Z=34.5 (XBot=9.2, Y=-5.6, XMid=11.0, Y=0.8) to Z=61.5 (XBot=6.8, Y=-2.2, XMid=10.4, Y=0.2)
        double z0 = 34.5, z1 = 61.5;
        double xb0 = 9.2, yb0 = -5.6, xm0 = 11.0, ym0 = 0.8;
        double xb1 = 6.8, yb1 = -2.2, xm1 = 10.4, ym1 = 0.2;

        foreach (double side in new[] { -1.0, 1.0 })
        {
            Vec3 p00 = new(side * xb0, yb0, z0);
            Vec3 p10 = new(side * xb1, yb1, z1);
            Vec3 p11 = new(side * xm1, ym1, z1);
            Vec3 p01 = new(side * xm0, ym0, z0);
            AddOrientedStripQuad(g, "at_armor_sage", layer, p00, p10, p11, p01, 1.5, 0.8, side > 0);
        }

        // Bottom keel soffit under bow
        AddOrientedQuadDown(g, "at_armor_sage", layer,
            new Vec3(-xb0, yb0, z0), new Vec3(-xb1, yb1, z1),
            new Vec3( xb1, yb1, z1), new Vec3( xb0, yb0, z0));

        // Sloped bow prow apron (facing +Z / down)
        AddUvQuad(g, "at_armor_olive", layer,
            new Vec3(-xb1, yb1, z1), new Vec3(xb1, yb1, z1),
            new Vec3( xm1, ym1, z1), new Vec3(-xm1, ym1, z1),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1));
    }

    private static void AddBowCheekSponson(List<GeometryElement> g, double side, double xIn, double xOut, string layer)
    {
        // Solid beveled armored cheek wall flanking the recessed bow launch bay (Z = 34.5 -> 61.5)
        double zAft = 34.5, zFwd = 61.5;
        double yBaseAft = 0.8, yTopAft = 8.6;
        double yBaseFwd = 0.2, yTopFwd = 1.8;

        double xA = System.Math.Min(xIn, xOut);
        double xB = System.Math.Max(xIn, xOut);

        // Top sloped armor cheek surface (facing +Y / +Z)
        AddUvQuad(g, "at_armor_sage", layer,
            new Vec3(xA, yTopAft, zAft), new Vec3(xA, yTopFwd, zFwd),
            new Vec3(xB, yTopFwd, zFwd), new Vec3(xB, yTopAft, zAft),
            new Vec2(0, 0), new Vec2(0, 1.5), new Vec2(0.5, 1.5), new Vec2(0.5, 0));

        // Inner hangar cheek wall (facing inward toward X = 0)
        Vec3 i00 = new(xIn, yBaseAft, zAft);
        Vec3 i10 = new(xIn, yBaseFwd, zFwd);
        Vec3 i11 = new(xIn, yTopFwd, zFwd);
        Vec3 i01 = new(xIn, yTopAft, zAft);
        AddOrientedStripQuad(g, "at_gunmetal", layer, i00, i10, i11, i01, 1.5, 0.8, side < 0);

        // Outer flank wall (facing outward)
        Vec3 o00 = new(xOut, yBaseAft, zAft);
        Vec3 o10 = new(xOut, yBaseFwd, zFwd);
        Vec3 o11 = new(xOut, yTopFwd, zFwd);
        Vec3 o01 = new(xOut, yTopAft, zAft);
        AddOrientedStripQuad(g, "at_armor_sage", layer, o00, o10, o11, o01, 1.5, 0.8, side > 0);

        // Forward prow lip face (Z = 61.5)
        AddUvQuad(g, "at_armor_sage", layer,
            new Vec3(xA, yBaseFwd, zFwd), new Vec3(xB, yBaseFwd, zFwd),
            new Vec3(xB, yTopFwd, zFwd), new Vec3(xA, yTopFwd, zFwd),
            new Vec2(0, 0), new Vec2(0.5, 0), new Vec2(0.5, 0.5), new Vec2(0, 0.5));

        // Aft cheek shoulder face (Z = 34.5)
        AddUvQuad(g, "at_armor_sage", layer,
            new Vec3(xB, yBaseAft, zAft), new Vec3(xA, yBaseAft, zAft),
            new Vec3(xA, yTopAft, zAft), new Vec3(xB, yTopAft, zAft),
            new Vec2(0, 0), new Vec2(0.5, 0), new Vec2(0.5, 0.5), new Vec2(0, 0.5));
    }

    private static void AddVentralKeelFin(List<GeometryElement> g, string layer)
    {
        // Signature deep ventral keel fin beneath the bow (Z = 25.0 .. 53.5, Y = -4.2 .. -18.5)
        // Tapered from X = ±2.8 at top hull root down to X = ±1.7 at dark-olive bottom shoe
        double zAftTop = 25.5, zFwdTop = 53.5;
        double zAftBot = 29.5, zFwdBot = 50.5;
        double yTop = -4.0, yShoeTop = -17.1, yBot = -18.5;
        double xTop = 2.8, xShoe = 1.9, xBot = 1.7;

        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Upper sage armor fin flank
            AddOrientedStripQuad(g, "at_armor_sage", layer,
                new Vec3(side * xShoe, yShoeTop, zAftBot), new Vec3(side * xShoe, yShoeTop, zFwdBot),
                new Vec3(side * xTop,  yTop,     zFwdTop), new Vec3(side * xTop,  yTop,     zAftTop),
                1.5, 1.0, side > 0);
            // Lower dark-olive armored keel shoe flank
            AddOrientedStripQuad(g, "at_armor_olive", layer,
                new Vec3(side * xBot,  yBot,     zAftBot), new Vec3(side * xBot,  yBot,     zFwdBot),
                new Vec3(side * xShoe, yShoeTop, zFwdBot), new Vec3(side * xShoe, yShoeTop, zAftBot),
                1.5, 0.3, side > 0);
        }

        // Forward leading edge & aft trailing edge
        AddUvQuad(g, "at_armor_sage", layer,
            new Vec3(-xShoe, yShoeTop, zFwdBot), new Vec3(xShoe, yShoeTop, zFwdBot),
            new Vec3( xTop,  yTop,     zFwdTop), new Vec3(-xTop,  yTop,     zFwdTop),
            new Vec2(0, 0), new Vec2(0.4, 0), new Vec2(0.4, 1), new Vec2(0, 1));
        AddUvQuad(g, "at_armor_sage", layer,
            new Vec3( xShoe, yShoeTop, zAftBot), new Vec3(-xShoe, yShoeTop, zAftBot),
            new Vec3(-xTop,  yTop,     zAftTop), new Vec3( xTop,  yTop,     zAftTop),
            new Vec2(0, 0), new Vec2(0.4, 0), new Vec2(0.4, 1), new Vec2(0, 1));

        // Bottom dark-olive keel shoe sole (Y = -18.5)
        AddOrientedQuadDown(g, "at_armor_olive", layer,
            new Vec3(-xBot, yBot, zAftBot), new Vec3(-xBot, yBot, zFwdBot),
            new Vec3( xBot, yBot, zFwdBot), new Vec3( xBot, yBot, zAftBot));
        AddUvQuad(g, "at_armor_olive", layer,
            new Vec3(-xBot, yBot, zFwdBot), new Vec3(xBot, yBot, zFwdBot),
            new Vec3( xShoe, yShoeTop, zFwdBot), new Vec3(-xShoe, yShoeTop, zFwdBot),
            new Vec2(0, 0), new Vec2(0.4, 0), new Vec2(0.4, 0.2), new Vec2(0, 0.2));
        AddUvQuad(g, "at_armor_olive", layer,
            new Vec3( xBot, yBot, zAftBot), new Vec3(-xBot, yBot, zAftBot),
            new Vec3(-xShoe, yShoeTop, zAftBot), new Vec3( xShoe, yShoeTop, zAftBot),
            new Vec2(0, 0), new Vec2(0.4, 0), new Vec2(0.4, 0.2), new Vec2(0, 0.2));

        // Keel sensor louver strips
        g.Add(new BoxElement { Material = "at_radiator", Layer = layer, Position = new Vec3(0, -10.5, 40.0), Size = new Vec3(4.95, 1.4, 10.5) });
    }

    private static void AddGuidanceLance(List<GeometryElement> g, Vec3 mountBase, double zTip, string layer)
    {
        double len = zTip - mountBase.Z;
        // Heavy armored emitter housing
        g.Add(new BoxElement { Material = "at_gunmetal", Layer = layer, Position = mountBase + new Vec3(0, 0, 2.5), Size = new Vec3(1.15, 1.15, 5.2) });
        g.Add(new CylElement { Material = "at_armor_mint", Layer = layer, Position = mountBase + new Vec3(0, 0, 6.2), Radius = 0.62, Length = 2.6, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        // Long tapered approach/guidance spar extending to zTip (Z = +78.2)
        double sparStart = mountBase.Z + 7.2;
        double sparLen = zTip - sparStart - 0.6;
        g.Add(new CylElement { Material = "at_armor_mint", Layer = layer, Position = new Vec3(mountBase.X, mountBase.Y, sparStart + sparLen * 0.5), Radius = 0.24, Length = sparLen, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        // Beacon bulb tip right at zTip
        g.Add(new CylElement { Material = "at_armor_mint", Layer = layer, Position = new Vec3(mountBase.X, mountBase.Y, zTip - 0.55), Radius = 0.44, Length = 0.65, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "at_armor_mint", Layer = layer, Position = new Vec3(mountBase.X, mountBase.Y, zTip - 0.14), Radius = 0.28, Length = 0.28, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "at_hangar_glow", Layer = layer, Position = new Vec3(mountBase.X, mountBase.Y, zTip - 1.4), Radius = 0.30, Length = 0.45, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
    }

    private static double EvalHullXMid(double z)
    {
        if (z <= -21.0) return 14.0;
        if (z <= 6.0) return 13.8 + (7.4 - 13.8) * ((z + 21.0) / 27.0);
        return 7.4 + (11.0 - 7.4) * ((z - 6.0) / 28.5);
    }

    // =========================================================================
    // 2. BOW FIGHTER LAUNCH BAY, GUIDE RAILS & SECTIONAL GARAGE-DOOR SLAT
    // =========================================================================
    private static string BuildBowHangarSource()
    {
        string L = BeginSubmodelDocument("EXODUS WARS — ATLAS CLASS CARRIER: BOW LAUNCH BAY #1", "atlas_bow_hangar", out var sb);
        var g = new List<GeometryElement>();

        // Recessed sloped twin-lane flight deck ramp: aft Z = 35.0 (Y = 3.0) -> forward lip Z = 61.2 (Y = 0.6)
        double zAft = 35.0, zFwd = 61.2;
        double yAft = 3.0, yFwd = 0.6;
        double halfW = 7.15;

        AddUvQuad(g, "at_flight_deck", L,
            new Vec3(-halfW, yAft, zAft), new Vec3( halfW, yAft, zAft),
            new Vec3( halfW, yFwd, zFwd), new Vec3(-halfW, yFwd, zFwd),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1.5), new Vec2(0, 1.5));

        // Glowing cyan electromagnetic catapult launch rails on twin deck lanes (X = ±2.86)
        foreach (double lx in new[] { -2.86, 2.86 })
            AddAlignedBeam(g, new Vec3(lx, yAft + 0.06, zAft + 1.2), new Vec3(lx, yFwd + 0.06, zFwd - 0.6), 0.28, 0.10, "at_hangar_glow", L);

        // Forward lower blast-seal threshold sill so leading slat docks flush when closed
        g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(0, 1.00, 60.20), Size = new Vec3(14.3, 0.80, 1.95) });
        g.Add(new BoxElement { Material = "at_hazard",   Layer = L, Position = new Vec3(0, 1.42, 59.35), Size = new Vec3(14.1, 0.14, 0.38) });

        // Pressurized glowing aft hangar throat bulkhead below overhead shutter slot (Y = 3.2 .. 7.05)
        AddUvQuad(g, "at_hangar_glow", L,
            new Vec3(-6.8, 3.2, 34.85), new Vec3(6.8, 3.2, 34.85),
            new Vec3( 6.8, 7.05, 34.85), new Vec3(-6.8, 7.05, 34.85),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1));
        for (int i = -2; i <= 2; i++)
            g.Add(new BoxElement { Material = "at_dark_steel", Layer = L, Position = new Vec3(i * 2.8, 5.12, 35.1), Size = new Vec3(0.45, 3.9, 0.55) });

        // Armored overhead roller-shutter header hood & recessed brow slot (pitched flush along cheek crest at Z=34.5..35.7)
        g.Add(new BoxElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, 8.24, 34.95), Size = new Vec3(14.5, 0.42, 1.35), RotationDeg = new Vec3(14.1, 0, 0) });
        g.Add(new BoxElement { Material = "at_dark_steel",  Layer = L, Position = new Vec3(0, 7.12, 34.95), Size = new Vec3(14.4, 0.32, 1.05) });
        g.Add(new CylElement { Material = "at_gunmetal",    Layer = L, Position = new Vec3(0, 7.26, 35.15), Radius = 0.21, Length = 14.3, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        g.Add(new CylElement { Material = "at_chrome",      Layer = L, Position = new Vec3(0, 7.98, 34.70), Radius = 0.14, Length = 14.3, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        for (int i = -3; i <= 3; i++)
            g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(i * 2.1, 8.38, 34.95), Size = new Vec3(0.55, 0.24, 1.25), RotationDeg = new Vec3(14.1, 0, 0) });

        // Recessed cheek guide-track channels (X = ±7.06) guiding slat rollers along Seg A
        AddBayGuideRails(g, bayCenterX: 0.0, railOffsetX: 7.06,
            pStart: new Vec3(0, AtlasCarrierRig.BowBayTrack.EvaluatePoseAtArcLength(0.0).Position.Y, AtlasCarrierRig.BowBayTrack.EvaluatePoseAtArcLength(0.0).Position.Z),
            pEnd: new Vec3(0, AtlasCarrierRig.BowBayTrack.YSegAEnd, AtlasCarrierRig.BowBayTrack.ZSegAEnd),
            normalYOffset: 0.30, L);

        // Amber launch-bay status strobes flanking forward launch lip
        foreach (double side in new[] { -1.0, 1.0 })
            g.Add(new BoxElement { Material = "at_strobe_amber", Layer = L, Position = new Vec3(side * 6.8, yFwd + 0.45, zFwd - 1.2), Size = new Vec3(0.38, 0.35, 0.85) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    private static void AddBayGuideRails(List<GeometryElement> g, double bayCenterX, double railOffsetX, Vec3 pStart, Vec3 pEnd, double normalYOffset, string layer)
    {
        Vec3 dir = (pEnd - pStart).Normalized();
        Vec3 upNormal = new(0, dir.Z, -dir.Y);
        foreach (double sSign in new[] { -1.0, 1.0 })
        {
            double rx = bayCenterX + sSign * railOffsetX;
            Vec3 baseA = new(rx, pStart.Y, pStart.Z);
            Vec3 baseB = new(rx, pEnd.Y, pEnd.Z);
            AddAlignedBeam(g, baseA + upNormal * normalYOffset, baseB + upNormal * normalYOffset, 0.24, 0.14, "at_dark_steel", layer);
            AddAlignedBeam(g, baseA - upNormal * normalYOffset, baseB - upNormal * normalYOffset, 0.24, 0.14, "at_dark_steel", layer);
            AddAlignedBeam(g, baseA + new Vec3(sSign * 0.11, 0, 0), baseB + new Vec3(sSign * 0.11, 0, 0), 0.10, normalYOffset * 2.1, "at_gunmetal", layer);
        }
    }

    /// <summary>
    /// Modular interlocking sectional armored garage-door slat centered at local (0, 0, 0).
    /// Width runs along X, travel chord runs along Z, outward armor face points +Y.
    /// Includes cylindrical inter-slat hinge knuckles and chrome guide-track trolley rollers.
    /// </summary>
    private static string BuildGarageDoorSlatSource(
        string layer,
        double slatWidth,
        double slatLength,
        double halfThickness,
        bool isLeadSlat,
        string bayLabel)
    {
        string kind = isLeadSlat ? "LEADING HAZARD SLAT" : "INTERLOCKING SHUTTER SLAT";
        string L = BeginSubmodelDocument($"EXODUS WARS — ATLAS CLASS CARRIER: {bayLabel} ({kind})", layer, out var sb);
        var g = new List<GeometryElement>();

        double hw = slatWidth * 0.5;
        double hl = slatLength * 0.5;
        double ht = halfThickness;

        // Main outer armored slab top (+Y) UV-mapped with industrial blast door texture
        AddUvQuad(g, "at_hangar_door", L,
            new Vec3(-hw, ht, -hl), new Vec3( hw, ht, -hl),
            new Vec3( hw, ht,  hl), new Vec3(-hw, ht,  hl),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 0.22), new Vec2(0, 0.22));

        // Inner gunmetal backing underside (-Y)
        AddUvQuad(g, "at_gunmetal", L,
            new Vec3(-hw, -ht,  hl), new Vec3( hw, -ht,  hl),
            new Vec3( hw, -ht, -hl), new Vec3(-hw, -ht, -hl),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 0.22), new Vec2(0, 0.22));

        // Structural solid core box & raised horizontal olive corrugation ribs
        g.Add(new BoxElement { Material = "at_dark_steel", Layer = L, Position = Vec3.Zero, Size = new Vec3(slatWidth - 0.08, ht * 1.85, slatLength - 0.10) });
        g.Add(new BoxElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, ht + 0.05, 0), Size = new Vec3(slatWidth - 0.35, 0.11, slatLength * 0.38) });
        g.Add(new BoxElement { Material = "at_gunmetal",    Layer = L, Position = new Vec3(0, ht + 0.03, -hl * 0.55), Size = new Vec3(slatWidth - 0.35, 0.08, 0.18) });

        // Interlocking cylindrical hinge knuckles & chrome hinge pins along aft seam (Z = -hl)
        g.Add(new CylElement { Material = "at_dark_steel", Layer = L, Position = new Vec3(0, 0, -hl), Radius = 0.13, Length = slatWidth - 0.3, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        for (int i = -3; i <= 3; i++)
            g.Add(new CylElement { Material = "at_chrome", Layer = L, Position = new Vec3(i * 1.9, 0.04, -hl), Radius = 0.09, Length = 0.55, Segments = 8, RotationDeg = new Vec3(0, 0, 90) });

        // Lateral guide-track trolley rollers (riding cleanly inside cheek channels)
        foreach (double sSign in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(sSign * (hw - 0.12), 0, 0), Size = new Vec3(0.28, ht * 1.95, slatLength - 0.04) });
            g.Add(new CylElement { Material = "at_chrome",   Layer = L, Position = new Vec3(sSign * (hw + 0.06), 0, 0), Radius = 0.14, Length = 0.22, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        }

        // Overhead interior bay LED strip on slat underside
        foreach (double lx in new[] { -hw * 0.55, hw * 0.55 })
            g.Add(new BoxElement { Material = "at_hangar_glow", Layer = L, Position = new Vec3(lx, -ht - 0.02, 0), Size = new Vec3(0.36, 0.06, slatLength * 0.62) });

        if (isLeadSlat)
        {
            // Leading hazard bumper sill (+Z lip), magnetic blast seal & amber status markers
            g.Add(new BoxElement { Material = "at_hazard",       Layer = L, Position = new Vec3(0, 0.02, hl + 0.06), Size = new Vec3(slatWidth - 0.18, ht * 1.65, 0.24) });
            g.Add(new BoxElement { Material = "at_dark_steel",   Layer = L, Position = new Vec3(0, -ht - 0.04, hl + 0.02), Size = new Vec3(slatWidth - 0.28, 0.10, 0.22) });
            foreach (double sSign in new[] { -1.0, 1.0 })
                g.Add(new BoxElement { Material = "at_strobe_amber", Layer = L, Position = new Vec3(sSign * (hw - 1.15), ht + 0.08, hl - 0.10), Size = new Vec3(0.65, 0.10, 0.24) });
        }

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 3. TWIN AFT WING SPONSON FIGHTER LAUNCH BAYS (PORT +X & STARBOARD -X)
    // =========================================================================
    private static string BuildWingSponsonSource(bool isPortPositiveX)
    {
        string sideLabel = isPortPositiveX ? "PORT" : "STARBOARD";
        string L = BeginSubmodelDocument($"EXODUS WARS — ATLAS CLASS CARRIER: {sideLabel} WING SPONSON LAUNCH BAY", "atlas_wing_sponsons", out var sb);
        var g = new List<GeometryElement>();
        double s = isPortPositiveX ? 1.0 : -1.0;

        // Mounted at (±16.0, 0.0, -39.0), so local X=0 is 16m from ship centerline, local Z=0 is Z=-39.0!
        // Wing Bay Door hinge in world is (±25.5, 8.6, -45.5) -> local (+9.5*s, 8.6, -6.5)!
        double bayCx = s * 9.5;
        double bayHalfW = 7.25;
        double xInCheek = bayCx - s * bayHalfW;   // inner edge (~±2.25*s, world ±18.25)
        double xOutCheek = bayCx + s * bayHalfW;  // outer edge (~±16.75*s, world ±32.75)
        double xWingTip = bayCx + s * 11.8;       // outer sponson bevel tip (world ±37.8, matching reference beam!)

        // A. Heavy Structural Wing Root connecting main hull (local X = -4.0*s) to wing sponson (local X = +2.25*s)
        g.Add(new BoxElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(-s * 1.1, 1.8, -1.5), Size = new Vec3(7.4, 9.2, 29.0) });
        g.Add(new BoxElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(-s * 1.1, 6.55, -1.5), Size = new Vec3(7.2, 0.55, 27.5) });
        // Forward & aft swept wing-root fairings
        g.Add(new WedgeElement { Material = "at_armor_sage", Layer = L, Position = new Vec3(-s * 1.1, 1.8, 14.5), Size = new Vec3(7.0, 8.8, 4.0) });
        g.Add(new WedgeElement { Material = "at_armor_sage", Layer = L, Position = new Vec3(-s * 1.1, 1.8, -17.5), Size = new Vec3(7.0, 8.8, 4.0), RotationDeg = new Vec3(0, 180, 0) });

        // B. Wing Sponson Lower Hull Belly, Hollow Internal J-Track Vault & Aft Olive Armor Deck (local Z = -17.5 .. +17.5)
        // Hollow shell leaves Y in [-3.4, +8.3], Z_local in [-17.2, -6.5], |X - bayCx| < 7.25 open inside for retracted door slats!
        g.Add(new BoxElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(bayCx, -1.4,   5.5), Size = new Vec3(17.8, 5.2, 22.8) }); // Under bay floor (-6 .. +17)
        g.Add(new BoxElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(bayCx, -3.6, -12.0), Size = new Vec3(17.8, 0.8, 11.8) }); // Belly under J-track pocket (-4.0..-3.2)
        g.Add(new BoxElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(bayCx,  1.9, -11.0), Size = new Vec3(14.5, 10.4, 8.6) }); // Forward inner block ahead of vertical drop
        g.Add(new BoxElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(bayCx,  8.65, -12.2), Size = new Vec3(15.2, 0.55, 11.6) }); // Top roof deck above Y_ceiling=7.80
        g.Add(new BoxElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(bayCx,  2.45, -17.65), Size = new Vec3(17.8, 12.9, 0.75) }); // Aft pocket back wall (-17.3..-18.0)
        foreach (double cheekX in new[] { xInCheek, xOutCheek })
            g.Add(new BoxElement { Material = "at_armor_sage", Layer = L, Position = new Vec3(cheekX + (cheekX > bayCx ? 0.65 : -0.65), 2.45, -12.2), Size = new Vec3(2.0, 12.9, 11.4) });
        // Sloped aft sponson bevel
        g.Add(new WedgeElement { Material = "at_armor_sage", Layer = L, Position = new Vec3(bayCx, 4.2, -18.8), Size = new Vec3(17.4, 8.4, 3.2), RotationDeg = new Vec3(0, 180, 0) });

        // C. Recessed Wing Flight Deck Ramp (local Z = -6.2 Y=3.2 -> local Z = +17.2 Y=0.8)
        double zAft = -6.2, zFwd = 17.2;
        double yAft = 3.2, yFwd = 0.8;
        AddUvQuad(g, "at_flight_deck", L,
            new Vec3(bayCx - 7.1, yAft, zAft), new Vec3(bayCx + 7.1, yAft, zAft),
            new Vec3(bayCx + 7.1, yFwd, zFwd), new Vec3(bayCx - 7.1, yFwd, zFwd),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1.5), new Vec2(0, 1.5));

        // Twin glowing cyan electromagnetic catapult tracks
        foreach (double lx in new[] { -2.86, 2.86 })
            AddAlignedBeam(g, new Vec3(bayCx + lx, yAft + 0.06, zAft + 1.0), new Vec3(bayCx + lx, yFwd + 0.06, zFwd - 0.6), 0.28, 0.10, "at_hangar_glow", L);

        // Forward wing blast-seal threshold sill so leading slat docks flush when closed
        g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(bayCx, 1.25, 16.35), Size = new Vec3(14.3, 0.85, 1.65) });
        g.Add(new BoxElement { Material = "at_hazard",   Layer = L, Position = new Vec3(bayCx, 1.70, 15.62), Size = new Vec3(14.1, 0.14, 0.36) });

        // Pressurized glowing aft hangar throat bulkhead below shutter slot (local Z = -6.35, Y = 3.3 .. 7.10)
        AddUvQuad(g, "at_hangar_glow", L,
            new Vec3(bayCx - 6.8, 3.3, -6.35), new Vec3(bayCx + 6.8, 3.3, -6.35),
            new Vec3(bayCx + 6.8, 7.10, -6.35), new Vec3(bayCx - 6.8, 7.10, -6.35),
            new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1));
        for (int i = -2; i <= 2; i++)
            g.Add(new BoxElement { Material = "at_dark_steel", Layer = L, Position = new Vec3(bayCx + i * 2.8, 5.20, -6.1), Size = new Vec3(0.45, 3.85, 0.55) });

        // Armored overhead roller-shutter header hood & recessed brow slot (pitched flush along cheek crest at local Z=-6.5..-5.4)
        g.Add(new BoxElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(bayCx, 8.30, -6.10), Size = new Vec3(14.6, 0.40, 1.25), RotationDeg = new Vec3(15.1, 0, 0) });
        g.Add(new BoxElement { Material = "at_dark_steel",  Layer = L, Position = new Vec3(bayCx, 7.18, -6.10), Size = new Vec3(14.4, 0.32, 1.05) });
        g.Add(new CylElement { Material = "at_gunmetal",    Layer = L, Position = new Vec3(bayCx, 7.32, -5.90), Radius = 0.20, Length = 14.4, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        g.Add(new CylElement { Material = "at_chrome",      Layer = L, Position = new Vec3(bayCx, 8.04, -6.35), Radius = 0.14, Length = 14.4, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        for (int i = -3; i <= 3; i++)
            g.Add(new BoxElement { Material = "at_gunmetal", Layer = L, Position = new Vec3(bayCx + i * 2.1, 8.42, -6.10), Size = new Vec3(0.55, 0.22, 1.15), RotationDeg = new Vec3(15.1, 0, 0) });

        // Recessed cheek guide-track channels along inner wing cheek walls (relative to Wing mount Z = -39.0)
        var wingTrack = isPortPositiveX ? AtlasCarrierRig.PortWingBayTrack : AtlasCarrierRig.StarboardWingBayTrack;
        var wStart = wingTrack.EvaluatePoseAtArcLength(0.0).Position;
        AddBayGuideRails(g, bayCenterX: bayCx, railOffsetX: 7.18,
            pStart: new Vec3(0, wStart.Y, wStart.Z + 39.0),
            pEnd: new Vec3(0, wingTrack.YSegAEnd, wingTrack.ZSegAEnd + 39.0),
            normalYOffset: 0.30, L);

        // D. Flanking Armored Wing Cheeks & Beveled Outer Wing Armor (sloping down to xWingTip)
        foreach (double cheekX in new[] { xInCheek, xOutCheek })
        {
            double xA = cheekX - s * 1.3;
            double xB = cheekX + s * 1.3;
            double minX = System.Math.Min(xA, xB), maxX = System.Math.Max(xA, xB);
            double wCheek = maxX - minX;
            double midX = (minX + maxX) * 0.5;
            // Solid cheek curb tapering along the bay slope
            AddUvQuad(g, "at_armor_sage", L,
                new Vec3(minX, 8.6, -6.5), new Vec3(minX, 2.2, 17.2),
                new Vec3(maxX, 2.2, 17.2), new Vec3(maxX, 8.6, -6.5),
                new Vec2(0, 0), new Vec2(0, 1.4), new Vec2(0.4, 1.4), new Vec2(0.4, 0));
            g.Add(new BoxElement { Material = "at_armor_sage", Layer = L, Position = new Vec3(midX, 3.0, 5.2), Size = new Vec3(wCheek, 4.4, 23.8) });
        }

        // Outer beveled wing-sponson armor winglet (|X_local| from 17.9 to 21.3)
        double xOuterStart = bayCx + s * 8.4;
        AddOrientedStripQuad(g, "at_armor_sage", L,
            new Vec3(xOuterStart, 8.5, -17.0), new Vec3(xOuterStart, 4.5, 17.0),
            new Vec3(xWingTip,    2.0,  15.5), new Vec3(xWingTip,    2.0, -16.5),
            1.5, 0.8, isPortPositiveX);
        AddOrientedStripQuad(g, "at_armor_sage", L,
            new Vec3(xOuterStart, -3.8, -17.0), new Vec3(xOuterStart, -3.8, 17.0),
            new Vec3(xWingTip,     1.4,  15.5), new Vec3(xWingTip,     1.4, -16.5),
            1.5, 0.8, !isPortPositiveX);
        g.Add(new BoxElement { Material = "at_armor_sage", Layer = L, Position = new Vec3((xOuterStart + xWingTip) * 0.5, 1.7, -0.5), Size = new Vec3(3.2, 1.0, 32.5) });

        // Outer wing cheek PD turrets (2x per sponson) + green/red navigation strobe
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_wing_pd_base" }));
        EmitElements(sb, BuildPointDefenseBase(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_wing_pd_turret" }));
        EmitElements(sb, BuildPointDefenseTurretHead(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_wing_pd_barrels" }));
        EmitElements(sb, BuildPointDefenseBarrels(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));

        g.Add(new BoxElement { Material = isPortPositiveX ? "at_nav_green" : "at_nav_red", Layer = L, Position = new Vec3(xWingTip, 1.7, 14.2), Size = new Vec3(0.35, 0.35, 0.95) });

        EmitElements(sb, g);
        sb.AppendLine();

        foreach (double pdZ in new[] { -8.5, 2.5 })
        {
            double baseYaw = isPortPositiveX ? 0.0 : 180.0;
            double barrelYaw = isPortPositiveX ? 90.0 : -90.0;
            Vec3 p = new(xWingTip - s * 1.4, 2.2, pdZ);
            EmitPdTurretInstance(sb, L, p, baseYaw, barrelYaw, -4.0,
                baseName: "#atlas_wing_pd_base", turretName: "#atlas_wing_pd_turret", barrelsName: "#atlas_wing_pd_barrels");
        }

        return sb.ToString();
    }

    // =========================================================================
    // 4. AVENGER-FACTION STEPPED COMMAND BRIDGE CITADEL
    // =========================================================================
    private static string BuildBridgeSource()
    {
        string L = BeginSubmodelDocument("EXODUS WARS — ATLAS CLASS CARRIER: COMMAND BRIDGE CITADEL", "atlas_bridge", out var sb);
        var g = new List<GeometryElement>();

        // Local origin (0,0,0) mounts onto dorsal deck at (0, 8.60, -39.0)
        // Tier 1: Sloped Forward Armored Glacis Apron & Dark-Olive Citadel Plinth (Z = -18 -> +18)
        g.Add(new BoxElement   { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, 0.75, -1.5), Size = new Vec3(14.5, 1.5, 28.0) });
        g.Add(new WedgeElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(0, 1.25, 14.5), Size = new Vec3(14.2, 2.5, 4.5) });
        g.Add(new WedgeElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(0, 1.25, -17.5), Size = new Vec3(14.2, 2.5, 4.0), RotationDeg = new Vec3(0, 180, 0) });

        // Tier 2: Main Armored CIC Bastion Core with Sloped Side Glacis Cheeks (Y = 1.5 .. 6.2)
        g.Add(new BoxElement   { Material = "at_armor_sage",  Layer = L, Position = new Vec3(0, 3.6, -2.5), Size = new Vec3(11.6, 4.2, 20.5) });
        g.Add(new WedgeElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(0, 3.5, 10.2), Size = new Vec3(11.4, 4.0, 5.2) });
        g.Add(new BoxElement   { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, 5.95, -2.5), Size = new Vec3(10.8, 0.55, 19.8) });
        g.Add(new BoxElement   { Material = "at_casemate_lit", Layer = L, Position = new Vec3(0, 3.8, -2.5), Size = new Vec3(11.75, 1.2, 16.0) });

        // Tier 3: Stepped Command Bridge Tower & Panoramic Illuminated Viewport (Y = 6.2 .. 11.4)
        g.Add(new BoxElement   { Material = "at_armor_sage",  Layer = L, Position = new Vec3(0, 7.6, -4.0), Size = new Vec3(6.4, 2.8, 10.6) });
        g.Add(new WedgeElement { Material = "at_armor_sage",  Layer = L, Position = new Vec3(0, 7.6, 2.8),  Size = new Vec3(6.2, 2.8, 3.2) });
        // Wraparound Glowing Cyan Panoramic CIC Viewport (under curved dark-olive blast brow)
        g.Add(new BoxElement   { Material = "at_bridge_glow", Layer = L, Position = new Vec3(0, 9.65, -2.5), Size = new Vec3(5.6, 1.35, 8.8) });
        g.Add(new BoxElement   { Material = "at_glass",       Layer = L, Position = new Vec3(0, 9.65, -2.4), Size = new Vec3(5.78, 1.42, 9.0) });
        // Curved Dark-Olive Armored Blast Hood Roof (matches reference curved top brow!)
        g.Add(new BoxElement   { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, 10.75, -3.2), Size = new Vec3(6.0, 0.85, 9.6) });
        g.Add(new WedgeElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, 10.55, -8.8), Size = new Vec3(5.8, 1.25, 2.2), RotationDeg = new Vec3(0, 180, 0) });

        // Tier 4: Compact Avenger AESA Phased-Array Radar Sail & Twin Comms Masts
        g.Add(new BoxElement { Material = "at_gunmetal",    Layer = L, Position = new Vec3(0, 11.65, -4.8), Size = new Vec3(3.2, 0.95, 2.2) });
        g.Add(new BoxElement { Material = "at_radar_array", Layer = L, Position = new Vec3(0, 11.85, -4.5), Size = new Vec3(4.6, 1.25, 0.42) });
        g.Add(new BoxElement { Material = "at_strobe_amber", Layer = L, Position = new Vec3(0, 12.65, -4.5), Size = new Vec3(0.45, 0.35, 0.45) });
        foreach (double side in new[] { -1.0, 1.0 })
            g.Add(new CylElement { Material = "at_chrome", Layer = L, Position = new Vec3(side * 1.85, 12.1, -6.2), Radius = 0.09, Length = 2.6, Segments = 8 });

        EmitElements(sb, g);
        sb.AppendLine();

        // 4 Bridge Citadel Defensive PD Turrets
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_br_pd_base" }));
        EmitElements(sb, BuildPointDefenseBase(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_br_pd_turret" }));
        EmitElements(sb, BuildPointDefenseTurretHead(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_br_pd_barrels" }));
        EmitElements(sb, BuildPointDefenseBarrels(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));

        foreach (double side in new[] { -1.0, 1.0 })
        {
            foreach (double pz in new[] { 4.2, -9.2 })
            {
                double baseYaw = side > 0 ? 0.0 : 180.0;
                double barrelYaw = side > 0 ? 90.0 : -90.0;
                EmitPdTurretInstance(sb, L, new Vec3(side * 5.8, 5.2, pz), baseYaw, barrelYaw, -8.0,
                    baseName: "#atlas_br_pd_base", turretName: "#atlas_br_pd_turret", barrelsName: "#atlas_br_pd_barrels");
            }
        }

        return sb.ToString();
    }

    // =========================================================================
    // 5. AVENGER-FACTION 6-NACELLE INDUSTRIAL FUSION DRIVE CLUSTER (TO Z = -78.2)
    // =========================================================================
    private static string BuildEngineSource()
    {
        string L = BeginSubmodelDocument("EXODUS WARS — ATLAS CLASS CARRIER: 6-NACELLE INDUSTRIAL FUSION PROPULSION", "atlas_engines", out var sb);

        // Submodel A: Primary Avenger-Style 32-Seg Industrial Fusion Nacelle (2x Outer Main + 2x Under-Wing)
        sb.AppendLine("# --- Primary Avenger Industrial Fusion Nacelle (32-seg drum, pipes, actuators, petals) ---");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_primary_nacelle" }));
        EmitElements(sb, BuildIndustrialNacelle(L, withAerospikeRing: false), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        // Submodel B: Inner Ringed Magnetic-Vane Aerospike Fusion Nacelle (honoring reference ringed cones!)
        sb.AppendLine("# --- Inner Heavy Magnetic-Ring Aerospike Fusion Nacelle (to Z_world = -78.2) ---");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_aerospike_nacelle" }));
        EmitElements(sb, BuildIndustrialNacelle(L, withAerospikeRing: true), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        // Submodel C: Recessed Reactor Thermal Exhaust Turbine
        sb.AppendLine("# --- Recessed Reactor Heat-Exchange Turbine ---");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "atlas_reactor_turbine" }));
        EmitElements(sb, BuildReactorTurbine(L), "  ");
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();

        // Mounted at EngineMountPos = (0, 0, -61.5): local Z = -16.7 -> world Z = -78.2!
        sb.AppendLine("# --- 6x Industrial Fusion Nacelles (2 Outer Primary + 2 Inner Aerospike + 2 Under-Wing Boosters) ---");
        EmitElements(sb,
        [
            new RefElement { Target = "#atlas_primary_nacelle",   Layer = L, Position = new Vec3(-10.2, -1.8, -1.0), RotationDeg = Vec3.Zero },
            new RefElement { Target = "#atlas_primary_nacelle",   Layer = L, Position = new Vec3( 10.2, -1.8, -1.0), RotationDeg = Vec3.Zero },
            new RefElement { Target = "#atlas_aerospike_nacelle", Layer = L, Position = new Vec3( -3.8, -0.4,  0.0), RotationDeg = Vec3.Zero },
            new RefElement { Target = "#atlas_aerospike_nacelle", Layer = L, Position = new Vec3(  3.8, -0.4,  0.0), RotationDeg = Vec3.Zero },
            new RefElement { Target = "#atlas_primary_nacelle",   Layer = L, Position = new Vec3(-21.8, -4.4,  9.5), RotationDeg = Vec3.Zero, Scale = new Vec3(0.84, 0.84, 0.90) },
            new RefElement { Target = "#atlas_primary_nacelle",   Layer = L, Position = new Vec3( 21.8, -4.4,  9.5), RotationDeg = Vec3.Zero, Scale = new Vec3(0.84, 0.84, 0.90) }
        ]);
        sb.AppendLine();

        // Stern engineering bulkhead core & 3 recessed reactor turbines
        var core = new List<GeometryElement>
        {
            new BoxElement { Material = "at_armor_olive", Layer = L, Position = new Vec3(0, 1.5, 4.2), Size = new Vec3(17.5, 7.2, 6.2) },
            new BoxElement { Material = "at_dark_steel",  Layer = L, Position = new Vec3(0, -1.5, 2.2), Size = new Vec3(22.5, 5.4, 8.2) },
            new BoxElement { Material = "at_radiator",    Layer = L, Position = new Vec3(0, 5.25, 4.2), Size = new Vec3(13.5, 0.35, 5.2) },
            new BoxElement { Material = "at_hazard",      Layer = L, Position = new Vec3(0, 2.4, 0.9), Size = new Vec3(17.8, 0.45, 0.35) }
        };
        EmitElements(sb, core);

        foreach (double tx in new[] { -6.8, 0.0, 6.8 })
            sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement { Target = "#atlas_reactor_turbine", Layer = L, Position = new Vec3(tx, 3.6, 2.2), RotationDeg = Vec3.Zero }));

        return sb.ToString();
    }

    private static List<GeometryElement> BuildIndustrialNacelle(string layer, bool withAerospikeRing)
    {
        var g = new List<GeometryElement>();
        const int segs = 32;

        // Forward bolted mounting flange + hazard ring (Z = +10.0 -> +8.2)
        AddLoftedRingStrip(g, segs, z0: 10.0, r0: 2.82, z1: 8.6, r1: 2.86, mat: "at_gunmetal", layer, 2.0, 0, 0.2);
        AddLoftedRingStrip(g, segs, z0: 8.6,  r0: 2.86, z1: 8.1, r1: 2.74, mat: "at_hazard",   layer, 3.0, 0, 1.0);
        AddRadialDisc(g, segs, z: 10.0, rOuter: 2.82, faceForward: true, mat: "at_gunmetal", layer);

        // Pressurized main compressor drum (Z = +8.1 -> -1.0)
        AddLoftedRingStrip(g, segs, z0: 8.1, r0: 2.74, z1: 4.0, r1: 2.74, mat: "at_casing_tex", layer, 2.0, 0.0, 0.5);
        AddLoftedRingStrip(g, segs, z0: 4.0, r0: 2.74, z1: 2.8, r1: 2.92, mat: "at_armor_olive", layer, 2.0, 0.0, 0.3);
        AddLoftedRingStrip(g, segs, z0: 2.8, r0: 2.92, z1: -1.0, r1: 2.74, mat: "at_casing_tex", layer, 2.0, 0.5, 1.0);

        // 4 diagonal copper propellant & chrome coolant pipes
        foreach (double angDeg in new[] { 45.0, 135.0, 225.0, 315.0 })
        {
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            double ta = -sa, tb = ca;
            Vec3 pFwd = new(ca * 2.86, sa * 2.86, 8.2);
            Vec3 pMid = new(ca * 2.86, sa * 2.86, -1.0);
            Vec3 pAft = new(ca * 2.04, sa * 2.04, -7.8);
            AddPipeSegment(g, pFwd, pMid, 0.16, "at_copper", layer);
            AddPipeSegment(g, pMid, pAft, 0.13, "at_copper", layer);
            Vec3 cOff = new(ta * 0.25, tb * 0.25, 0);
            AddPipeSegment(g, pFwd + cOff, pMid + cOff, 0.085, "at_chrome", layer);
            AddPipeSegment(g, pMid + cOff, pAft + cOff, 0.075, "at_chrome", layer);
        }

        // Conical combustion nozzle & cyan magnetic containment coil (Z = -1.0 -> -8.2)
        AddLoftedRingStrip(g, segs, z0: -1.0, r0: 2.74, z1: -4.2, r1: 2.34, mat: "at_casing_tex", layer, 2.0, 0.0, 0.5);
        AddLoftedRingStrip(g, segs, z0: -4.2, r0: 2.34, z1: -4.6, r1: 2.46, mat: "at_plasma_core", layer, 2.0, 0.0, 0.2);
        AddLoftedRingStrip(g, segs, z0: -4.6, r0: 2.46, z1: -8.2, r1: 1.88, mat: "at_casing_tex", layer, 2.0, 0.5, 1.0);

        // 8 hydraulic thrust-vectoring actuators + 16 turkey-feather nozzle petals (Z = -8.2 -> -12.2)
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            Vec3 actA = new(ca * 2.16, sa * 2.16, -7.8);
            Vec3 actB = new(ca * 1.92, sa * 1.92, -11.4);
            Vec3 mid = Vec3.Lerp(actA, actB, 0.55);
            AddPipeSegment(g, actA, mid, 0.125, "at_gunmetal", layer);
            AddPipeSegment(g, mid, actB, 0.075, "at_chrome", layer);
        }
        for (int i = 0; i < 16; i++)
        {
            double angDeg = i * 22.5;
            double rad = angDeg * System.Math.PI / 180.0;
            double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
            double rFwd = (i % 2 == 0) ? 1.98 : 1.91;
            double rAft = (i % 2 == 0) ? 1.80 : 1.73;
            AddAlignedBar(g, new Vec3(ca * rFwd, sa * rFwd, -8.2), new Vec3(ca * rAft, sa * rAft, -12.2), 0.74, 0.12, (i % 2 == 0) ? "at_gunmetal" : "at_scorched", layer);
        }

        // Recessed inner nozzle liner + glowing cyan fusion plasma core
        AddLoftedRingStrip(g, segs, z0: -12.2, r0: 1.66, z1: -8.4, r1: 1.56, mat: "at_scorched", layer, 2.0, 0, 1, inwardNormals: true);
        AddRadialDisc(g, segs, z: -8.5, rOuter: 1.56, faceForward: false, mat: "at_plasma_tex", layer);

        if (withAerospikeRing)
        {
            // Iconic circular magnetic thrust-vectoring ring + 4 radial struts + aerospike cone (reaching Z = -16.7 -> world Z = -78.2!)
            double ringZ = -12.8;
            AddLoftedRingStrip(g, segs, z0: ringZ + 0.45, r0: 2.38, z1: ringZ - 0.45, r1: 2.38, mat: "at_gunmetal", layer, 2.0, 0, 1);
            AddLoftedRingStrip(g, segs, z0: ringZ - 0.45, r0: 2.04, z1: ringZ + 0.45, r1: 2.04, mat: "at_gunmetal", layer, 2.0, 0, 1, inwardNormals: true);
            AddAnnularRing(g, segs, ringZ - 0.45, 2.04, 2.38, faceAft: true,  mat: "at_gunmetal", layer);
            AddAnnularRing(g, segs, ringZ + 0.45, 2.04, 2.38, faceAft: false, mat: "at_gunmetal", layer);

            for (int k = 0; k < 4; k++)
            {
                double ka = k * System.Math.PI * 0.5;
                g.Add(new BoxElement
                {
                    Material = "at_gunmetal",
                    Layer = layer,
                    Position = new Vec3(System.Math.Cos(ka) * 1.32, System.Math.Sin(ka) * 1.32, ringZ),
                    Size = new Vec3(1.55, 0.24, 0.56),
                    RotationDeg = new Vec3(0, 0, k * 90.0)
                });
            }

            // Tapered dark-steel aerospike cone extending to Z = -16.70 (with glowing cyan annular throat collar)
            AddLoftedRingStrip(g, 24, z0: -9.8,  r0: 1.36, z1: -13.2, r1: 1.16, mat: "at_plasma_core", layer, 1.0, 0, 1);
            AddLoftedRingStrip(g, 24, z0: -13.2, r0: 1.16, z1: -16.7, r1: 0.48, mat: "at_dark_steel",  layer, 1.0, 0, 1);
            AddRadialDisc(g, 24, z: -16.7, rOuter: 0.48, faceForward: false, mat: "at_gunmetal", layer);
        }

        return g;
    }

    private static List<GeometryElement> BuildReactorTurbine(string layer)
    {
        var g = new List<GeometryElement>();
        AddLoftedRingStrip(g, 24, z0: 0.8, r0: 1.90, z1: -1.6, r1: 1.90, mat: "at_gunmetal", layer, 2, 0, 1);
        AddLoftedRingStrip(g, 24, z0: -1.6, r0: 1.62, z1: 0.6, r1: 1.62, mat: "at_scorched", layer, 2, 0, 1, inwardNormals: true);
        AddAnnularRing(g, 24, -1.6, 1.62, 1.90, faceAft: true, mat: "at_gunmetal", layer);
        AddRadialDisc(g, 24, z: -0.9, rOuter: 1.62, faceForward: false, mat: "at_reactor_hot", layer);
        for (int b = 0; b < 8; b++)
            g.Add(new BoxElement { Material = "at_gunmetal", Layer = layer, Position = new Vec3(0, 0, -1.25), Size = new Vec3(0.18, 3.12, 0.22), RotationDeg = new Vec3(0, 0, b * 22.5) });
        return g;
    }

    // =========================================================================
    // REUSABLE RADOME & 2-AXIS POINT-DEFENSE TURRET SUBMODELS
    // =========================================================================
    private static List<GeometryElement> BuildSensorRadome(string layer)
    {
        var g = new List<GeometryElement>();
        const int segs = 24;
        // Heavy gunmetal deck plinth + chrome ring + mint-sage armored radome dome + top sensor nipple
        AddVerticalRingWall(g, segs, 0.0, 3.25, 0.48, 3.10, "at_gunmetal", layer, false);
        AddVerticalRingWall(g, segs, 0.48, 2.88, 1.35, 2.25, "at_armor_mint", layer, false);
        AddVerticalRingWall(g, segs, 1.35, 2.25, 2.02, 1.15, "at_armor_mint", layer, false);
        AddVerticalRingWall(g, segs, 2.02, 1.15, 2.25, 0.45, "at_armor_mint", layer, false);
        AddHorizontalAnnularRing(g, segs, 0.48, 2.88, 3.10, faceUp: true, "at_chrome", layer);
        g.Add(new CylElement { Material = "at_armor_mint",  Layer = layer, Position = new Vec3(0, 2.38, 0), Radius = 0.46, Length = 0.34, Segments = 14 });
        g.Add(new CylElement { Material = "at_hangar_glow", Layer = layer, Position = new Vec3(0, 0.56, 0), Radius = 2.90, Length = 0.10, Segments = 24 });
        return g;
    }

    private static List<GeometryElement> BuildPointDefenseBase(string layer) =>
    [
        new BoxElement { Material = "at_armor_olive", Layer = layer, Position = new Vec3(0.20, 0, 0), Size = new Vec3(0.95, 1.85, 2.75) },
        new BoxElement { Material = "at_gunmetal",    Layer = layer, Position = new Vec3(0.60, 0, 0), Size = new Vec3(0.28, 1.62, 2.40) },
        new CylElement { Material = "at_dark_steel",  Layer = layer, Position = new Vec3(0.92,  0.70, 0), Radius = 0.72, Length = 0.18, Segments = 14 },
        new CylElement { Material = "at_dark_steel",  Layer = layer, Position = new Vec3(0.92, -0.70, 0), Radius = 0.72, Length = 0.18, Segments = 14 }
    ];

    private static List<GeometryElement> BuildPointDefenseTurretHead(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "at_gunmetal",    Layer = layer, Position = Vec3.Zero, Radius = 0.66, Length = 1.22, Segments = 14 },
            new CylElement { Material = "at_armor_olive", Layer = layer, Position = new Vec3(0, 0.64, 0), Radius = 0.58, Length = 0.14, Segments = 14 },
            new BoxElement { Material = "at_gunmetal",    Layer = layer, Position = new Vec3(0, 0.06, -0.62), Size = new Vec3(0.86, 0.76, 0.46) },
            new BoxElement { Material = "at_gunmetal",    Layer = layer, Position = new Vec3(-0.64, 0.32, 0.25), Size = new Vec3(0.34, 0.36, 0.64) },
            new CylElement { Material = "at_weapon_glow", Layer = layer, Position = new Vec3(-0.64, 0.32, 0.60), Radius = 0.11, Length = 0.10, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }
        };
        foreach (double side in new[] { -1.0, 1.0 })
            g.Add(new BoxElement { Material = "at_armor_mint", Layer = layer, Position = new Vec3(side * 0.44, 0, 0.14), Size = new Vec3(0.26, 1.08, 0.94) });
        return g;
    }

    private static List<GeometryElement> BuildPointDefenseBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new BoxElement { Material = "at_gunmetal", Layer = layer, Position = new Vec3(0, 0, 0.12), Size = new Vec3(0.58, 0.92, 0.66) },
            new CylElement { Material = "at_chrome",   Layer = layer, Position = Vec3.Zero, Radius = 0.12, Length = 1.16, Segments = 10, RotationDeg = new Vec3(0, 0, 90) }
        };
        foreach (double dy in new[] { -0.30, 0.30 })
        {
            g.Add(new BoxElement { Material = "at_gunmetal",    Layer = layer, Position = new Vec3(0, dy, 0.94), Size = new Vec3(0.32, 0.32, 1.46) });
            g.Add(new BoxElement { Material = "at_weapon_glow", Layer = layer, Position = new Vec3(0, dy, 1.02), Size = new Vec3(0.36, 0.09, 1.14) });
            g.Add(new CylElement { Material = "at_chrome",      Layer = layer, Position = new Vec3(0, dy, 1.88), Radius = 0.105, Length = 1.15, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "at_weapon_glow", Layer = layer, Position = new Vec3(0, dy, 2.52), Radius = 0.085, Length = 0.14, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }
        return g;
    }

    private static void EmitPdTurretInstance(
        StringBuilder sb,
        string layer,
        Vec3 basePos,
        double baseYawDeg,
        double barrelYawDeg,
        double barrelPitchDeg,
        string baseName = "#atlas_pd_base",
        string turretName = "#atlas_pd_turret",
        string barrelsName = "#atlas_pd_barrels")
    {
        double rad = baseYawDeg * System.Math.PI / 180.0;
        Vec3 offset = new(System.Math.Cos(rad) * 0.92, 0, -System.Math.Sin(rad) * 0.92);
        Vec3 turretPos = basePos + offset;

        sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement { Target = baseName, Layer = layer, Position = basePos, RotationDeg = new Vec3(0, baseYawDeg, 0) }));
        sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement { Target = turretName, Layer = layer, Position = turretPos, RotationDeg = new Vec3(0, barrelYawDeg, 0) }));
        sb.AppendLine(TdcadSerializer.SerializeElement(new RefElement { Target = barrelsName, Layer = layer, Position = turretPos, RotationDeg = new Vec3(barrelPitchDeg, barrelYawDeg, 0) }));
    }

    // =========================================================================
    // GEOMETRY & WINDING HELPERS (CCW OUTWARD-FACING NORMALS)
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

    private static void AddOrientedStripQuad(
        List<GeometryElement> g, string mat, string layer,
        Vec3 p00, Vec3 p10, Vec3 p11, Vec3 p01,
        double uTiles, double vTiles, bool outwardPositiveX)
    {
        Vec3 n = Vec3.Cross(p10 - p00, p11 - p00);
        bool wantsPosX = outwardPositiveX;
        bool isPosX = n.X >= 0;
        if (isPosX == wantsPosX)
        {
            AddUvQuad(g, mat, layer, p00, p10, p11, p01,
                new Vec2(0, 0), new Vec2(uTiles, 0), new Vec2(uTiles, vTiles), new Vec2(0, vTiles));
        }
        else
        {
            AddUvQuad(g, mat, layer, p00, p01, p11, p10,
                new Vec2(0, 0), new Vec2(0, vTiles), new Vec2(uTiles, vTiles), new Vec2(uTiles, 0));
        }
    }

    private static void AddOrientedQuadDown(List<GeometryElement> g, string mat, string layer, Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4)
    {
        Vec3 n = Vec3.Cross(p2 - p1, p3 - p1);
        if (n.Y <= 0)
            AddUvQuad(g, mat, layer, p1, p2, p3, p4, new Vec2(0, 0), new Vec2(1, 0), new Vec2(1, 1), new Vec2(0, 1));
        else
            AddUvQuad(g, mat, layer, p1, p4, p3, p2, new Vec2(0, 0), new Vec2(0, 1), new Vec2(1, 1), new Vec2(1, 0));
    }

    private static void AddFlatEndCapQuad(
        List<GeometryElement> g, string mat, string layer, double z,
        double xBot, double yBot, double xMid, double yMid, double xDeck, double yDeck, bool faceAft)
    {
        Vec3[] poly =
        [
            new(-xBot, yBot, z), new(xBot, yBot, z),
            new( xMid, yMid, z), new(xDeck, yDeck, z),
            new(-xDeck, yDeck, z), new(-xMid, yMid, z)
        ];
        // Triangulate from center (0, (yBot+yDeck)*0.5, z)
        Vec3 center = new(0, (yBot + yDeck) * 0.5, z);
        for (int i = 0; i < poly.Length; i++)
        {
            Vec3 a = poly[i];
            Vec3 b = poly[(i + 1) % poly.Length];
            Vec3 n = Vec3.Cross(a - center, b - center);
            bool isAft = n.Z <= 0;
            if (isAft == faceAft)
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = center, P2 = a, P3 = b });
            else
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = center, P2 = b, P3 = a });
        }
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

    private static void AddLoftedRingStrip(
        List<GeometryElement> g, int segs,
        double z0, double r0, double z1, double r1,
        string mat, string layer,
        double uTiles, double v0, double v1,
        bool inwardNormals = false)
    {
        for (int i = 0; i < segs; i++)
        {
            double u0 = (double)i / segs * uTiles;
            double u1 = (double)(i + 1) / segs * uTiles;
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;

            Vec3 p00 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);

            if (!inwardNormals)
                AddUvQuad(g, mat, layer, p00, p10, p11, p01, new Vec2(u0, v0), new Vec2(u0, v1), new Vec2(u1, v1), new Vec2(u1, v0));
            else
                AddUvQuad(g, mat, layer, p00, p01, p11, p10, new Vec2(u0, v0), new Vec2(u1, v0), new Vec2(u1, v1), new Vec2(u0, v1));
        }
    }

    private static void AddAnnularRing(List<GeometryElement> g, int segs, double z, double rInner, double rOuter, bool faceAft, string mat, string layer)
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

    private static void AddRadialDisc(List<GeometryElement> g, int segs, double z, double rOuter, bool faceForward, string mat, string layer)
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

    private static void AddVerticalRingWall(
        List<GeometryElement> g, int segs,
        double y0, double r0, double y1, double r1,
        string mat, string layer, bool inwardNormals)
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

    private static void AddHorizontalAnnularRing(List<GeometryElement> g, int segs, double y, double rInner, double rOuter, bool faceUp, string mat, string layer)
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
}

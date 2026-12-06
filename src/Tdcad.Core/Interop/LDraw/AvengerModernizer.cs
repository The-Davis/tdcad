using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerModernizationReport(
    int BaseHullElements,
    int ModernizedElements,
    int BroadsideBatteriesUpgraded,
    int MissileBaysUpgraded,
    int EngineNacellesUpgraded,
    int HellgunTurretsUpgraded,
    BBox FinalBoundsMeters);

/// <summary>
/// Bespoke serious sci-fi modernization of Justin Rahn / James Davis's Exodus Wars
/// "Avenger Class Battlecruiser" (Avenger.ldr).
/// Retains the iconic de-studded, brick-joined dorsal &amp; ventral hull silhouette while replacing
/// blocky LEGO sub-models (Bridge, Dorsal/Ventral Hellguns, 6-Nacelle Engine Block, Broadside Handle Clips,
/// and Flat Missile Bay Tiles) with high-detail sci-fi naval capital-ship assemblies, recessed missile bays,
/// glowing plasma drive cores, lit capital window strips, and panel greebling.
/// </summary>
public static class AvengerModernizer
{
    public static (string TdcadSource, AvengerModernizationReport Report) Modernize(
        string avengerLdrPath,
        string ldrawLibraryRoot = "ldraw",
        double scale = 0.10)
    {
        // Pass 1: Full import solely to measure the exact centered coordinates of every original submodel & part!
        var probeOpts = new LDrawImportOptions
        {
            LDrawLibraryRoot = ldrawLibraryRoot,
            LduToMeters = scale,
            StripLegoStuds = true,
            StripUndersideCavities = true,
            WeldInternalFaces = true,
            JoinAdjacentBlocks = true,
            CenterModelOnOrigin = true,
            KeepLayerPerSubmodel = true,
            ModernizeSciFiMaterials = true
        };
        var (_, probeElements, probeReport) = LDrawConverter.ConvertModelToTdcad(avengerLdrPath, probeOpts);

        // Compute exact bounding boxes of the original legacy sub-models in centered TDCAD space
        BBox bridgeBox = ComputeLayerBounds(probeElements, "avenger_bridge");
        BBox engineBox = ComputeLayerBounds(probeElements, "avenger_engine");
        BBox topHullBox = ComputeLayerBounds(probeElements, "avenger_hull_top");
        BBox botHullBox = ComputeLayerBounds(probeElements, "avenger_hull_bottom");

        // Find the 6 original engine nacelle centers (30360.dat) & all broadside mounts (2921.dat) & missile tiles (3070bpub.dat)
        var engineNacelles = probeReport.PartInstances
            .Where(p => p.SubmodelLayer.Equals("avenger_engine", StringComparison.OrdinalIgnoreCase) &&
                        p.PartName.Equals("30360.dat", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.PositionTdcad)
            .ToList();

        var broadsideHandles = probeReport.PartInstances
            .Where(p => !p.SubmodelLayer.Equals("avenger_engine", StringComparison.OrdinalIgnoreCase) &&
                        p.PartName.Equals("2921.dat", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.PositionTdcad)
            .ToList();

        var missileTiles = probeReport.PartInstances
            .Where(p => p.PartName.Equals("3070bpub.dat", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.PositionTdcad)
            .ToList();

        // Separate dorsal vs ventral Hellguns directly from probeElements on layer 'avenger_hellgun'!
        var hellgunPos = new List<(Vec3 Center, bool IsVentral)>();
        var dorsalHgBox = ComputeLayerBoundsFiltered(probeElements, "avenger_hellgun", y => y > 0);
        var ventralHgBox = ComputeLayerBoundsFiltered(probeElements, "avenger_hellgun", y => y <= 0);
        if (dorsalHgBox.IsValid) hellgunPos.Add((new Vec3(dorsalHgBox.Center.X, dorsalHgBox.Min.Y + 0.5, dorsalHgBox.Center.Z), false));
        if (ventralHgBox.IsValid) hellgunPos.Add((new Vec3(ventralHgBox.Center.X, ventralHgBox.Max.Y - 0.5, ventralHgBox.Center.Z), true));

        // Pass 2: Import clean base hull (avenger_hull_top + avenger_hull_bottom) excluding legacy LEGO Bridge, Hellguns, Engine, 2921 handles & x978 stubs!
        var baseOpts = new LDrawImportOptions
        {
            LDrawLibraryRoot = ldrawLibraryRoot,
            LduToMeters = scale,
            StripLegoStuds = true,
            StripUndersideCavities = true,
            WeldInternalFaces = true,
            JoinAdjacentBlocks = true,
            CenterModelOnOrigin = false, // We apply the EXACT same centering offset as Pass 1 so every assembly lines up to the millimeter!
            KeepLayerPerSubmodel = true,
            ModernizeSciFiMaterials = true
        };
        baseOpts.ExcludedSubmodels.Add("Avenger_Bridge.ldr");
        baseOpts.ExcludedSubmodels.Add("Avenger_Engine.ldr");
        baseOpts.ExcludedSubmodels.Add("Avenger_Hellgun.ldr");
        baseOpts.ExcludedParts.Add("2921.dat");
        baseOpts.ExcludedParts.Add("x978.dat");
        baseOpts.ExcludedParts.Add("3070bpub.dat");

        var (_, rawBaseElements, _) = LDrawConverter.ConvertModelToTdcad(avengerLdrPath, baseOpts);

        // Compute the exact shift that Pass 1 applied when centering the full ship
        var probeUnshifted = new LDrawImportOptions
        {
            LDrawLibraryRoot = ldrawLibraryRoot,
            LduToMeters = scale,
            StripLegoStuds = true,
            StripUndersideCavities = true,
            WeldInternalFaces = false,
            JoinAdjacentBlocks = true,
            CenterModelOnOrigin = false,
            KeepLayerPerSubmodel = true
        };
        var (_, _, unshiftedRep) = LDrawConverter.ConvertModelToTdcad(avengerLdrPath, probeUnshifted);
        Vec3 shipShift = -unshiftedRep.BoundsMeters.Center;

        // Shift all base hull geometry by shipShift
        var baseGeom = new List<GeometryElement>();
        var baseMats = new List<MaterialDef>();
        foreach (var el in rawBaseElements)
        {
            if (el is MaterialDef md) baseMats.Add(md);
            else if (el is GeometryElement g) baseGeom.Add(ShiftElement(g, shipShift));
        }

        // Build our bespoke serious sci-fi assemblies!
        var modernMats = BuildAvengerModernMaterials();
        var modernLayers = new List<LayerDef>
        {
            new() { Name = "avenger_hull_top", Hidden = false, Cutaway = false, Alpha = 0.24f },
            new() { Name = "avenger_hull_bottom", Hidden = false, Cutaway = false, Alpha = 0.24f },
            new() { Name = "avenger_bridge", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "avenger_engines", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "avenger_hellgun", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "avenger_broadsides", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "missile_bays_open", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "missile_bays_closed", Hidden = true, Cutaway = false, Alpha = 0.25f },
            new() { Name = "avenger_greebling", Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        var upgradedEls = new List<TdcadElement>();

        // 1. Modernized Command Bridge Citadel
        Vec3 bridgeBase = bridgeBox.IsValid
            ? new Vec3(bridgeBox.Center.X, bridgeBox.Min.Y - 0.35, bridgeBox.Center.Z)
            : new Vec3(0, 7.6, -29.0);
        BuildModernBridge(upgradedEls, bridgeBase);

        // 2. Modernized Heavy Dual-Barrel Rail/Plasma Hellgun Turrets (Dorsal raised cleanly over forecastle VLS + Ventral chin!)
        foreach (var (hgPos, isVentral) in hellgunPos)
        {
            Vec3 adjusted = isVentral ? hgPos + new Vec3(0, -0.4, 0) : hgPos + new Vec3(0, 1.35, -0.6);
            BuildModernHellgunTurret(upgradedEls, adjusted, isVentral);
        }

        // 3. Modernized 6-Nacelle Capital Drive Block
        BuildModernEngineBlock(upgradedEls, engineNacelles, engineBox);

        // 4. Modernized Broadside Twin-Barrel Casemate Batteries (replacing 2921 + missing x978 clips!)
        var broadsideClusters = ClusterPoints(broadsideHandles, mergeDist: 3.2);
        foreach (var pos in broadsideClusters)
            BuildModernBroadsideCasemate(upgradedEls, pos);

        // 5. Modernized Recessed Armored Missile Bays (Open / Closed Toggleable Layers!)
        var missileClusters = ClusterPoints(missileTiles, mergeDist: 4.5);
        foreach (var pos in missileClusters)
            BuildModernMissileBay(upgradedEls, pos, topHullBox);

        // 6. Serious Sci-Fi Hull Greebling, Seam Fairings, Bow Lance & Multi-Deck Lit Viewport Strips!
        BuildModernHullGreeblingAndWindows(upgradedEls, topHullBox, botHullBox, bridgeBase);

        // 7. Bolt-On Hardpoint PT Mounts for further editing in TDCAD Starships Mode
        upgradedEls.Add(new PtElement { Name = "mount_bridge", Position = bridgeBase + new Vec3(0, 8.2, 0) });
        upgradedEls.Add(new PtElement { Name = "mount_engines", Position = new Vec3(0, 0, engineBox.IsValid ? engineBox.Min.Z : -65.0) });
        upgradedEls.Add(new PtElement { Name = "mount_prow_spine", Position = new Vec3(0, 0, topHullBox.IsValid ? topHullBox.Max.Z : 65.0) });

        // Serialize final modernized Avenger_Modernized.tdcad
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER (Modernized Sci-Fi Edition)");
        sb.AppendLine("# Original LDraw Design: Justin Rahn & James Davis");
        sb.AppendLine("# Modernized in TDCAD: De-studded & brick-joined hull + upgraded Command Bridge,");
        sb.AppendLine("# Heavy Rail/Plasma Hellguns, 6-Nacelle Fusion Drive, Broadside Casemates,");
        sb.AppendLine("# Toggleable Open/Closed Missile Bays, Lit Capital Viewports & Hull Greebling.");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        // Materials (deduplicated)
        var emittedMatNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in modernMats.Concat(baseMats))
        {
            if (emittedMatNames.Add(m.Name))
                sb.AppendLine(TdcadSerializer.SerializeElement(m));
        }
        sb.AppendLine();

        // Layers
        foreach (var ld in modernLayers)
            sb.AppendLine(TdcadSerializer.SerializeElement(ld));
        sb.AppendLine();

        // Bespoke Modernized Assemblies FIRST (easy to inspect & hand-edit at top of file!)
        sb.AppendLine("# === MODERNIZED CAPITAL SHIP SUPERSTRUCTURE, WEAPONS, ENGINES & GREEBLING ===");
        foreach (var el in upgradedEls)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
        sb.AppendLine();

        // De-studded, Brick-Joined Original Hull Shell
        sb.AppendLine($"# === ORIGINAL AVENGER BASE HULL (De-Studded & Joined: {baseGeom.Count} elements) ===");
        foreach (var el in baseGeom)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));

        // Measure final bounds
        var finalBounds = BBox.Empty;
        finalBounds.Expand(topHullBox.Min); finalBounds.Expand(topHullBox.Max);
        finalBounds.Expand(botHullBox.Min); finalBounds.Expand(botHullBox.Max);
        finalBounds.Expand(engineBox.Min); finalBounds.Expand(engineBox.Max);
        finalBounds.Expand(bridgeBase + new Vec3(0, 12.0, 0));

        var report = new AvengerModernizationReport(
            BaseHullElements: baseGeom.Count,
            ModernizedElements: upgradedEls.Count,
            BroadsideBatteriesUpgraded: broadsideClusters.Count,
            MissileBaysUpgraded: missileClusters.Count,
            EngineNacellesUpgraded: System.Math.Max(6, engineNacelles.Count),
            HellgunTurretsUpgraded: hellgunPos.Count,
            FinalBoundsMeters: finalBounds);

        return (sb.ToString(), report);
    }

    private static List<MaterialDef> BuildAvengerModernMaterials() =>
    [
        new() { Name = "av_armor_sage",   Color = new Color4(0.58f, 0.65f, 0.58f, 1f), Roughness = 0.42f, Metallic = 0.62f },
        new() { Name = "av_armor_mid",    Color = new Color4(0.36f, 0.44f, 0.34f, 1f), Roughness = 0.46f, Metallic = 0.60f },
        new() { Name = "av_armor_dark",   Color = new Color4(0.24f, 0.30f, 0.25f, 1f), Roughness = 0.48f, Metallic = 0.68f },
        new() { Name = "av_gunmetal",     Color = new Color4(0.18f, 0.20f, 0.23f, 1f), Roughness = 0.40f, Metallic = 0.82f },
        new() { Name = "av_chrome",       Color = new Color4(0.76f, 0.80f, 0.84f, 1f), Roughness = 0.22f, Metallic = 0.92f },
        new() { Name = "av_bridge_glass", Color = new Color4(0.32f, 0.84f, 1.00f, 1f), Alpha = 0.42f, Roughness = 0.08f, Metallic = 0.35f },
        new() { Name = "av_engine_glow",  Color = new Color4(0.16f, 0.90f, 1.00f, 1f), Roughness = 0.15f, Metallic = 0.10f, Emissive = 4.2f },
        new() { Name = "av_window_glow",  Color = new Color4(1.00f, 0.80f, 0.38f, 1f), Roughness = 0.20f, Metallic = 0.10f, Emissive = 2.6f },
        new() { Name = "av_weapon_glow",  Color = new Color4(0.34f, 1.00f, 0.62f, 1f), Roughness = 0.18f, Metallic = 0.15f, Emissive = 3.2f },
        new() { Name = "av_warhead_tip",  Color = new Color4(0.92f, 0.36f, 0.16f, 1f), Roughness = 0.32f, Metallic = 0.35f, Emissive = 0.4f }
    ];

    private static void BuildModernBridge(List<TdcadElement> els, Vec3 b)
    {
        const string L = "avenger_bridge";
        // Lower armored citadel plinth integrating smoothly into aft dorsal deck
        els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = b + new Vec3(0, 1.2, 0), Size = new Vec3(8.6, 2.4, 15.2) });
        els.Add(new WedgeElement { Material = "av_armor_sage", Layer = L, Position = b + new Vec3(0, 1.3, 9.6), Size = new Vec3(7.6, 2.2, 4.2) });
        els.Add(new WedgeElement { Material = "av_armor_mid", Layer = L, Position = b + new Vec3(0, 1.3, -9.2), Size = new Vec3(7.6, 2.2, 3.6), RotationDeg = new Vec3(0, 180, 0) });

        // Side armored observation wings & fire-control blisters
        foreach (double side in new[] { -1.0, 1.0 })
        {
            els.Add(new BoxElement { Material = "av_armor_sage", Layer = L, Position = b + new Vec3(side * 5.2, 2.4, -0.8), Size = new Vec3(2.8, 1.8, 7.2) });
            els.Add(new BoxElement { Material = "av_window_glow", Layer = L, Position = b + new Vec3(side * 6.62, 2.5, -0.8), Size = new Vec3(0.14, 0.55, 4.6) });
            // Point-defense twin micro-turret on bridge wing
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = b + new Vec3(side * 5.4, 3.6, 1.2), Radius = 0.55, Length = 0.65, Segments = 12 });
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = b + new Vec3(side * 5.4, 3.7, 2.3), Radius = 0.10, Length = 2.0, Segments = 8, RotationDeg = new Vec3(84, 0, 0) });
        }

        // Main armored command tower neck & angled citadel bridge head
        els.Add(new BoxElement { Material = "av_armor_sage", Layer = L, Position = b + new Vec3(0, 3.7, -0.6), Size = new Vec3(6.8, 2.8, 10.6) });
        els.Add(new WedgeElement { Material = "av_armor_sage", Layer = L, Position = b + new Vec3(0, 3.7, 6.2), Size = new Vec3(6.4, 2.6, 3.2) });

        // Recessed panoramic armored command viewport deck (warm glow interior + tinted cyan armored glass!)
        els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = b + new Vec3(0, 5.6, -0.4), Size = new Vec3(5.6, 1.35, 7.6) });
        els.Add(new BoxElement { Material = "av_window_glow", Layer = L, Position = b + new Vec3(0, 5.65, 3.42), Size = new Vec3(4.6, 0.68, 0.14) });
        els.Add(new BoxElement { Material = "av_bridge_glass", Layer = L, Position = b + new Vec3(0, 5.65, 3.62), Size = new Vec3(5.2, 0.96, 0.24) });
        foreach (double side in new[] { -1.0, 1.0 })
            els.Add(new BoxElement { Material = "av_bridge_glass", Layer = L, Position = b + new Vec3(side * 2.88, 5.65, 0.6), Size = new Vec3(0.22, 0.85, 5.2) });

        // Overhanging armored bridge brow roof
        els.Add(new BoxElement { Material = "av_armor_sage", Layer = L, Position = b + new Vec3(0, 6.65, -0.2), Size = new Vec3(6.4, 0.85, 8.8) });
        els.Add(new WedgeElement { Material = "av_armor_mid", Layer = L, Position = b + new Vec3(0, 7.35, -1.2), Size = new Vec3(5.2, 0.70, 6.4) });

        // Dorsal Fire-Control Radar Mast, Phased-Array Sensor Wings & Comms Spires!
        els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = b + new Vec3(0, 9.2, -2.4), Size = new Vec3(1.1, 3.6, 1.6) });
        els.Add(new BoxElement { Material = "av_armor_sage", Layer = L, Position = b + new Vec3(0, 10.6, -2.4), Size = new Vec3(5.8, 0.65, 0.9) });
        els.Add(new BoxElement { Material = "av_weapon_glow", Layer = L, Position = b + new Vec3(0, 10.6, -1.92), Size = new Vec3(4.8, 0.22, 0.12) });
        els.Add(new CylElement { Material = "av_chrome", Layer = L, Position = b + new Vec3(0, 12.6, -2.4), Radius = 0.12, Length = 4.2, Segments = 10 });
        foreach (double side in new[] { -1.4, 1.4 })
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = b + new Vec3(side, 9.0, -4.2), Radius = 0.08, Length = 3.6, Segments = 8, RotationDeg = new Vec3(-14, 0, 0) });
    }

    private static void BuildModernHellgunTurret(List<TdcadElement> els, Vec3 pos, bool isVentral)
    {
        const string L = "avenger_hellgun";
        double dirY = isVentral ? -1.0 : 1.0;

        // Heavy Armored Barbette Ring
        els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = pos + new Vec3(0, dirY * 0.7, 0), Radius = 3.1, Length = 1.4, Segments = 18 });
        els.Add(new CylElement { Material = "av_armor_mid", Layer = L, Position = pos + new Vec3(0, dirY * 1.45, 0), Radius = 2.7, Length = 0.6, Segments = 18 });

        // Sloped Armored Heavy Gunhouse + Rear Counterweight Bustle
        Vec3 ghCenter = pos + new Vec3(0, dirY * 2.75, -0.6);
        els.Add(new BoxElement { Material = "av_armor_sage", Layer = L, Position = ghCenter, Size = new Vec3(5.4, 2.3, 6.2) });
        els.Add(new WedgeElement { Material = "av_armor_sage", Layer = L, Position = ghCenter + new Vec3(0, 0, 4.1), Size = new Vec3(5.0, 2.1, 2.2), RotationDeg = new Vec3(0, 0, isVentral ? 180 : 0) });
        els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = ghCenter + new Vec3(0, dirY * 0.2, -3.6), Size = new Vec3(4.6, 1.8, 1.8) });

        // Targeting Rangefinder Optics & Side Armor Cheeks
        foreach (double side in new[] { -1.0, 1.0 })
        {
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = ghCenter + new Vec3(side * 2.95, dirY * 0.35, -0.8), Size = new Vec3(0.75, 0.95, 2.6) });
            els.Add(new BoxElement { Material = "av_weapon_glow", Layer = L, Position = ghCenter + new Vec3(side * 2.95, dirY * 0.35, 0.52), Size = new Vec3(0.45, 0.42, 0.12) });
        }

        // Twin Heavy Long-Barreled Shrouded Rail/Plasma Hellgun Cannons (~13.5m reach!)
        double pitchDeg = isVentral ? 8.0 : -10.0; // commanding combat elevation clearing forecastle!
        double pitchRad = System.Math.Abs(pitchDeg) * System.Math.PI / 180.0;
        foreach (double bx in new[] { -1.45, 1.45 })
        {
            Vec3 root = ghCenter + new Vec3(bx, dirY * 0.15, 2.4);
            Vec3 dir = new(0, dirY * System.Math.Sin(pitchRad), System.Math.Cos(pitchRad));

            // Armored breech recoil shroud
            els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = root + dir * 2.4, Size = new Vec3(1.15, 1.15, 4.8), RotationDeg = new Vec3(pitchDeg, 0, 0) });
            // Twin upper/lower rail barrel jackets
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = root + dir * 7.6 + new Vec3(0, 0.30, 0), Size = new Vec3(0.72, 0.34, 8.8), RotationDeg = new Vec3(pitchDeg, 0, 0) });
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = root + dir * 7.6 + new Vec3(0, -0.30, 0), Size = new Vec3(0.72, 0.34, 8.8), RotationDeg = new Vec3(pitchDeg, 0, 0) });
            // Glowing emerald-mint plasma accelerator channel between rails!
            els.Add(new BoxElement { Material = "av_weapon_glow", Layer = L, Position = root + dir * 7.4, Size = new Vec3(0.28, 0.28, 8.4), RotationDeg = new Vec3(pitchDeg, 0, 0) });
            // Heavy muzzle brake
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = root + dir * 12.2, Size = new Vec3(0.95, 1.05, 1.25), RotationDeg = new Vec3(pitchDeg, 0, 0) });
        }
    }

    private static void BuildModernEngineBlock(List<TdcadElement> els, List<Vec3> nacelleCenters, BBox engineBox)
    {
        const string L = "avenger_engines";
        if (nacelleCenters.Count < 4)
        {
            // Fallback to Avenger's exact 4-lower + 2-upper stern layout
            double ez = engineBox.IsValid ? engineBox.Center.Z : -52.0;
            nacelleCenters =
            [
                new(-9.0, -3.5, ez), new(-3.0, -3.5, ez), new(3.0, -3.5, ez), new(9.0, -3.5, ez),
                new(-3.0,  3.6, ez), new(3.0,  3.6, ez)
            ];
        }

        double maxZ = engineBox.IsValid ? engineBox.Max.Z : -36.0;
        double minZ = engineBox.IsValid ? engineBox.Min.Z : -65.0;
        double engLen = System.Math.Max(18.0, maxZ - minZ);
        double midZ = (maxZ + minZ) * 0.5;

        // Armored Engineering Bulkhead Spine & Dorsal Radiator Strakes linking into aft hull
        els.Add(new BoxElement { Material = "av_armor_dark", Layer = L, Position = new Vec3(0, 0, maxZ - 3.5), Size = new Vec3(18.5, 10.5, 7.5) });
        els.Add(new BoxElement { Material = "av_armor_sage", Layer = L, Position = new Vec3(0, 6.2, midZ + 4.5), Size = new Vec3(10.8, 2.2, engLen * 0.68) });
        foreach (double sx in new[] { -5.4, 5.4 })
        {
            // Signature dorsal olive-armored engine radiator rails
            els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = new Vec3(sx, 7.4, midZ + 1.5), Size = new Vec3(1.8, 1.2, engLen * 0.85) });
            // Glowing recessed reactor thermal vents
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = new Vec3(sx * 0.55, 7.45, midZ + 3.0), Radius = 1.65, Length = 0.5, Segments = 14 });
            els.Add(new CylElement { Material = "av_warhead_tip", Layer = L, Position = new Vec3(sx * 0.55, 7.72, midZ + 3.0), Radius = 1.15, Length = 0.25, Segments = 14 });
        }

        // 6 Massive Armored Capital Fusion/Ion Thruster Nacelles!
        foreach (var nc in nacelleCenters)
        {
            Vec3 p = new(nc.X, nc.Y, midZ);
            // Forward armored cowling sleeve
            els.Add(new CylElement { Material = "av_armor_dark", Layer = L, Position = p + new Vec3(0, 0, engLen * 0.16), Radius = 2.85, Length = engLen * 0.52, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            // Main ribbed gunmetal engine barrel
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = p + new Vec3(0, 0, -engLen * 0.16), Radius = 2.60, Length = engLen * 0.44, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            // Cooling clamp collar rings
            els.Add(new CylElement { Material = "av_armor_sage", Layer = L, Position = p + new Vec3(0, 0, -engLen * 0.04), Radius = 3.02, Length = 1.35, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            els.Add(new CylElement { Material = "av_armor_mid", Layer = L, Position = p + new Vec3(0, 0, -engLen * 0.36), Radius = 2.95, Length = 1.45, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            // Flared vectored thrust bell + blazing cyan-blue plasma drive core!
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = p + new Vec3(0, 0, -engLen * 0.44), Radius = 2.75, Length = 2.2, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            els.Add(new CylElement { Material = "av_engine_glow", Layer = L, Position = p + new Vec3(0, 0, -engLen * 0.49), Radius = 2.18, Length = 0.95, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            // Side longitudinal heat-sink radiator fins
            foreach (double angDeg in new[] { 0.0, 90.0, 180.0, 270.0 })
            {
                double rad = angDeg * System.Math.PI / 180.0;
                els.Add(new BoxElement
                {
                    Material = "av_gunmetal",
                    Layer = L,
                    Position = p + new Vec3(System.Math.Cos(rad) * 2.85, System.Math.Sin(rad) * 2.85, -engLen * 0.14),
                    Size = new Vec3(0.32, 0.65, engLen * 0.48),
                    RotationDeg = new Vec3(0, 0, angDeg + 90)
                });
            }
        }
    }

    private static void BuildModernBroadsideCasemate(List<TdcadElement> els, Vec3 pos)
    {
        const string L = "avenger_broadsides";
        double side = pos.X >= 0 ? 1.0 : -1.0;

        // Armored side casemate sponson blister
        els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = pos + new Vec3(side * 0.45, 0, 0), Size = new Vec3(1.6, 2.2, 3.2) });
        els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = pos + new Vec3(side * 1.15, 0, 0), Radius = 0.85, Length = 1.6, Segments = 12 });

        // Twin broadside plasma/rail gun barrels pointing outward & slightly forward!
        foreach (double dy in new[] { -0.42, 0.42 })
        {
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = pos + new Vec3(side * 2.15, dy, 0.35), Radius = 0.20, Length = 2.8, Segments = 10, RotationDeg = new Vec3(0, side * 12, 90) });
            els.Add(new CylElement { Material = "av_weapon_glow", Layer = L, Position = pos + new Vec3(side * 3.55, dy, 0.65), Radius = 0.15, Length = 0.35, Segments = 10, RotationDeg = new Vec3(0, side * 12, 90) });
        }
    }

    private static void BuildModernMissileBay(List<TdcadElement> els, Vec3 pos, BBox topHull)
    {
        // Determine whether this missile cluster sits on the dorsal deck (Y high) or on a port/starboard flank!
        bool isLateral = System.Math.Abs(pos.X) > 4.2 && pos.Y < (topHull.IsValid ? topHull.Max.Y - 2.2 : 6.0);

        if (!isLateral)
        {
            // DORSAL VLS MISSILE SILO BANK (4x2 vertical launch cells!)
            // Open layer: dark armored coaming + 8 recessed missile tubes with warhead caps + hinged open blast doors!
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = "missile_bays_open", Position = pos + new Vec3(0, 0.15, 0), Size = new Vec3(3.6, 0.55, 5.2) });
            for (int r = -1; r <= 1; r += 2)
            {
                for (int c = 0; c < 4; c++)
                {
                    double cz = -1.65 + c * 1.10;
                    els.Add(new CylElement { Material = "av_armor_dark", Layer = "missile_bays_open", Position = pos + new Vec3(r * 0.85, 0.42, cz), Radius = 0.36, Length = 0.45, Segments = 10 });
                    els.Add(new CylElement { Material = "av_warhead_tip", Layer = "missile_bays_open", Position = pos + new Vec3(r * 0.85, 0.68, cz), Radius = 0.24, Length = 0.28, Segments = 10 });
                }
            }
            // Hinged open armored blast doors swung outward along X
            foreach (double sx in new[] { -1.0, 1.0 })
                els.Add(new BoxElement { Material = "av_armor_mid", Layer = "missile_bays_open", Position = pos + new Vec3(sx * 2.15, 1.05, 0), Size = new Vec3(0.24, 1.65, 5.1), RotationDeg = new Vec3(0, 0, sx * -18) });

            // Closed layer: flush armored VLS hatch panels
            els.Add(new BoxElement { Material = "av_armor_mid", Layer = "missile_bays_closed", Position = pos + new Vec3(-0.92, 0.42, 0), Size = new Vec3(1.75, 0.28, 5.1) });
            els.Add(new BoxElement { Material = "av_armor_mid", Layer = "missile_bays_closed", Position = pos + new Vec3( 0.92, 0.42, 0), Size = new Vec3(1.75, 0.28, 5.1) });
            els.Add(new BoxElement { Material = "av_warhead_tip", Layer = "missile_bays_closed", Position = pos + new Vec3(0, 0.58, 0), Size = new Vec3(0.18, 0.08, 4.8) });
        }
        else
        {
            // PORT / STARBOARD LATERAL BROADSIDE MISSILE SALVO BAY!
            double side = pos.X >= 0 ? 1.0 : -1.0;
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = "missile_bays_open", Position = pos + new Vec3(side * 0.25, 0, 0), Size = new Vec3(0.65, 2.8, 7.6) });
            for (int r = -1; r <= 1; r += 2)
            {
                for (int c = 0; c < 5; c++)
                {
                    double cz = -2.8 + c * 1.4;
                    els.Add(new CylElement { Material = "av_armor_dark", Layer = "missile_bays_open", Position = pos + new Vec3(side * 0.55, r * 0.65, cz), Radius = 0.36, Length = 0.55, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
                    els.Add(new CylElement { Material = "av_warhead_tip", Layer = "missile_bays_open", Position = pos + new Vec3(side * 0.85, r * 0.65, cz), Radius = 0.24, Length = 0.30, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
                }
            }
            // Open upper & lower armored salvo doors
            foreach (double sy in new[] { -1.0, 1.0 })
                els.Add(new BoxElement { Material = "av_armor_mid", Layer = "missile_bays_open", Position = pos + new Vec3(side * 1.05, sy * 1.75, 0), Size = new Vec3(1.25, 0.22, 7.6), RotationDeg = new Vec3(0, 0, side * sy * 22) });

            // Closed layer: flush armored flank bay doors
            els.Add(new BoxElement { Material = "av_armor_mid", Layer = "missile_bays_closed", Position = pos + new Vec3(side * 0.52, 0, 0), Size = new Vec3(0.28, 2.8, 7.6) });
        }
    }

    private static void BuildModernHullGreeblingAndWindows(List<TdcadElement> els, BBox topHull, BBox botHull, Vec3 bridgeBase)
    {
        const string L = "avenger_greebling";

        // 1. Multi-Deck Illuminated Capital Ship Viewport Strips positioned cleanly on the upper aft armor belt (above broadside casemates!)
        double aftHalfX = topHull.IsValid ? topHull.Size.X * 0.502 : 11.4;
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Upper aft citadel flank windows (2 crisp deck rows at Y=+3.0 and Y=+4.8, Z=-37..-11)
            for (int row = 0; row < 2; row++)
            {
                double wy = 2.8 + row * 1.9;
                els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = new Vec3(side * aftHalfX, wy, -24.0), Size = new Vec3(0.32, 0.54, 24.5) });
                for (int c = 0; c < 11; c++)
                {
                    if ((c + row * 2) % 4 == 0) continue;
                    double wz = -35.0 + c * 2.2;
                    els.Add(new BoxElement { Material = "av_window_glow", Layer = L, Position = new Vec3(side * (aftHalfX + 0.14), wy, wz), Size = new Vec3(0.14, 0.30, 1.15) });
                }
            }

            // Armored hull seam strake ribs along upper aft flank (breaks up flat LEGO walls!)
            for (int r = 0; r < 5; r++)
            {
                double rz = -36.5 + r * 6.2;
                els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = new Vec3(side * (aftHalfX + 0.16), 3.6, rz), Size = new Vec3(0.40, 4.8, 0.68) });
            }

            // Sleek armored deck railing / radiator strakes framing the long midship dorsal deck
            els.Add(new BoxElement { Material = "av_armor_mid", Layer = L, Position = new Vec3(side * 4.8, 6.7, -4.0), Size = new Vec3(0.75, 0.65, 34.0) });
            els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = new Vec3(side * 5.2, 6.95, -4.0), Size = new Vec3(0.35, 0.35, 32.0) });
        }

        // 2. Integrated Armored Prow Nose Cannon Shroud (tucked flush into the bow tip around the original nose gun!)
        double bowZ = topHull.IsValid ? topHull.Max.Z : 65.0;
        els.Add(new BoxElement { Material = "av_gunmetal", Layer = L, Position = new Vec3(0, -6.1, bowZ - 1.4), Size = new Vec3(2.8, 2.0, 5.2) });
        els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = new Vec3(0, -6.1, bowZ + 1.6), Radius = 0.72, Length = 2.4, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        els.Add(new CylElement { Material = "av_weapon_glow", Layer = L, Position = new Vec3(0, -6.1, bowZ + 2.8), Radius = 0.48, Length = 0.55, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });

        // 3. Dorsal Spine Armored Conduit Runs, Escape Pod Hatches & Procedural Greeble Panel Strips!
        els.Add(new BoxElement { Material = "av_armor_dark", Layer = L, Position = new Vec3(0, 6.65, -4.0), Size = new Vec3(1.8, 0.75, 36.0) });
        foreach (double sx in new[] { -1.35, 1.35 })
            els.Add(new CylElement { Material = "av_gunmetal", Layer = L, Position = new Vec3(sx, 6.95, -4.0), Radius = 0.24, Length = 34.0, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        // Procedural GREEBLE armor detail patches breaking up the long midship & aft dorsal decks!
        els.Add(new GreebleElement
        {
            Material = "av_armor_sage",
            AccentMaterial = "av_gunmetal",
            Layer = L,
            Position = new Vec3(0, bridgeBase.Y - 0.05, bridgeBase.Z + 14.5),
            Size = new Vec3(11.5, 0.50, 12.0),
            Style = GreebleStyle.Panels,
            Density = 5,
            Height = 0.50,
            Seed = 4201
        });
        els.Add(new GreebleElement
        {
            Material = "av_armor_mid",
            AccentMaterial = "av_gunmetal",
            Layer = L,
            Position = new Vec3(0, 6.55, -2.0),
            Size = new Vec3(8.2, 0.45, 22.0),
            Style = GreebleStyle.Ribs,
            Density = 5,
            Height = 0.45,
            Seed = 7712
        });
    }

    private static List<Vec3> ClusterPoints(List<Vec3> pts, double mergeDist)
    {
        var clusters = new List<(Vec3 Sum, int Count)>();
        foreach (var p in pts)
        {
            int best = -1;
            for (int i = 0; i < clusters.Count; i++)
            {
                Vec3 avg = clusters[i].Sum / clusters[i].Count;
                if (Vec3.Distance(avg, p) <= mergeDist)
                {
                    best = i;
                    break;
                }
            }
            if (best >= 0)
                clusters[best] = (clusters[best].Sum + p, clusters[best].Count + 1);
            else
                clusters.Add((p, 1));
        }
        return clusters.Select(c => c.Sum / c.Count).ToList();
    }

    private static BBox ComputeLayerBounds(List<TdcadElement> elements, string layerName) =>
        ComputeLayerBoundsFiltered(elements, layerName, _ => true);

    private static BBox ComputeLayerBoundsFiltered(List<TdcadElement> elements, string layerName, Func<double, bool> yPred)
    {
        var bb = BBox.Empty;
        foreach (var el in elements)
        {
            if (el is not GeometryElement g || !g.Layer.Equals(layerName, StringComparison.OrdinalIgnoreCase))
                continue;
            switch (g)
            {
                case BoxElement b when yPred(b.Position.Y):
                    bb.Expand(b.Position - b.Size * 0.5); bb.Expand(b.Position + b.Size * 0.5); break;
                case QuadElement q when yPred(q.P1.Y):
                    bb.Expand(q.P1); bb.Expand(q.P2); bb.Expand(q.P3); bb.Expand(q.P4); break;
                case TriElement t when yPred(t.P1.Y):
                    bb.Expand(t.P1); bb.Expand(t.P2); bb.Expand(t.P3); break;
            }
        }
        return bb;
    }

    private static GeometryElement ShiftElement(GeometryElement el, Vec3 delta)
    {
        var clone = (GeometryElement)el.Clone();
        switch (clone)
        {
            case BoxElement b: b.Position += delta; break;
            case WedgeElement w: w.Position += delta; break;
            case CylElement c: c.Position += delta; break;
            case QuadElement q: q.P1 += delta; q.P2 += delta; q.P3 += delta; q.P4 += delta; break;
            case TriElement t: t.P1 += delta; t.P2 += delta; t.P3 += delta; break;
            case LineElement l: l.P1 += delta; l.P2 += delta; break;
            case PtElement p: p.Position += delta; break;
        }
        return clone;
    }
}

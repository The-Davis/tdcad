using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerHellgunBuildReport(
    string ShowcaseSubmodelPath,
    string BaseSubmodelPath,
    string TurretSubmodelPath,
    string BarrelsSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int TextureFilesGenerated);

/// <summary>
/// Builds the standalone, high-resolution, 2-axis articulated Dual-Railgun Hellgun battery
/// faithfully capturing the sleek cylindrical-drum core, wide-set outboard railgun barrels,
/// and tapered conical magnetic-focus muzzle shrouds of `Avenger_Hellgun.ldr`.
/// Exports three reusable animation-ready kinematic sub-models:
///  - `Avenger_Hellgun_Base.tdcad`    (fixed beveled armored barbette &amp; turret bearing neck)
///  - `Avenger_Hellgun_Turret.tdcad`  (azimuth yaw gimbal; origin = trunnion height; ROT 0 yaw roll)
///  - `Avenger_Hellgun_Barrels.tdcad` (elevation pitch + yaw; origin = trunnion axle; ROT pitch yaw roll)
/// plus the complete standalone showcase file `Avenger_Hellgun_Modernized.tdcad`.
/// </summary>
public static class AvengerHellgunBuilder
{
    public const string ShowcaseFileName = "Avenger_Hellgun_Modernized.tdcad";
    public const string BaseFileName     = "Avenger_Hellgun_Base.tdcad";
    public const string TurretFileName   = "Avenger_Hellgun_Turret.tdcad";
    public const string BarrelsFileName  = "Avenger_Hellgun_Barrels.tdcad";

    // Vertical offset from deck mounting base to the shared Turret/Barrels gimbal pivot!
    public const double TrunnionPivotHeight = 2.65;

    // Exact authentic mounting coordinates of all 3 Avenger_Hellgun.ldr batteries in Avenger_Modernized.tdcad!
    public static readonly Vec3 DorsalMountBase        = new(0.0,  7.12,  19.0); // Upper hull dorsal barbette (aiming forward)
    public static readonly Vec3 VentralBowMountBase    = new(0.0, -9.90,  49.5); // Lower hull bow chin barbette (aiming forward)
    public static readonly Vec3 VentralSternMountBase  = new(0.0, -9.35, -40.1); // Lower hull stern apron barbette (aiming aft!)

    public static AvengerHellgunBuildReport BuildStandaloneHellgun(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateAvengerHellgunTextures(texDir);
        if (!File.Exists(Path.Combine(texDir, "engine_radiator_vent.png")) ||
            !File.Exists(Path.Combine(texDir, "engine_hazard_trim.png")))
        {
            IndustrialTextureGenerator.GenerateAvengerEngineTextures(texDir);
        }

        string basePath     = Path.Combine(modelDirectory, BaseFileName);
        string turretPath   = Path.Combine(modelDirectory, TurretFileName);
        string barrelsPath  = Path.Combine(modelDirectory, BarrelsFileName);
        string showcasePath = Path.Combine(modelDirectory, ShowcaseFileName);

        var (baseSrc, c1)     = GenerateBaseSource();
        var (turretSrc, c2)   = GenerateTurretSource();
        var (barrelsSrc, c3)  = GenerateBarrelsSource();
        var (showcaseSrc, c4) = GenerateShowcaseSource();

        File.WriteAllText(basePath, baseSrc, Encoding.UTF8);
        File.WriteAllText(turretPath, turretSrc, Encoding.UTF8);
        File.WriteAllText(barrelsPath, barrelsSrc, Encoding.UTF8);
        File.WriteAllText(showcasePath, showcaseSrc, Encoding.UTF8);

        return new AvengerHellgunBuildReport(
            ShowcaseSubmodelPath: showcasePath,
            BaseSubmodelPath: basePath,
            TurretSubmodelPath: turretPath,
            BarrelsSubmodelPath: barrelsPath,
            TexturesDirectory: texDir,
            TotalElements: c1 + c2 + c3 + c4,
            TextureFilesGenerated: 3);
    }

    public static List<MaterialDef> BuildHellgunMaterials() =>
    [
        new() { Name = "hg_armor_sage",   Color = new Color4(0.96f, 0.97f, 0.96f, 1f), Roughness = 0.38f, Metallic = 0.62f, TexturePath = "textures/hellgun_turret_armor.png",  Tile = new Vec2(1, 1) },
        new() { Name = "hg_barrel_coil",  Color = new Color4(0.96f, 0.98f, 0.98f, 1f), Roughness = 0.30f, Metallic = 0.82f, Emissive = 0.45f, TexturePath = "textures/hellgun_barrel_coil.png", Tile = new Vec2(2, 1) },
        new() { Name = "hg_cap_drum",     Color = new Color4(0.95f, 0.98f, 0.98f, 1f), Roughness = 0.36f, Metallic = 0.78f, Emissive = 0.35f, TexturePath = "textures/hellgun_capacitor_drum.png", Tile = new Vec2(2, 1) },
        new() { Name = "hg_radiator",     Color = new Color4(0.95f, 0.94f, 0.92f, 1f), Roughness = 0.48f, Metallic = 0.72f, Emissive = 0.28f, TexturePath = "textures/engine_radiator_vent.png", Tile = new Vec2(1, 1) },
        new() { Name = "hg_hazard",       Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png",   Tile = new Vec2(3, 1) },
        new() { Name = "hg_armor_olive",  Color = new Color4(0.32f, 0.40f, 0.30f, 1f), Roughness = 0.44f, Metallic = 0.60f },
        new() { Name = "hg_gunmetal",     Color = new Color4(0.19f, 0.21f, 0.25f, 1f), Roughness = 0.36f, Metallic = 0.86f },
        new() { Name = "hg_dark_steel",   Color = new Color4(0.12f, 0.13f, 0.16f, 1f), Roughness = 0.50f, Metallic = 0.78f },
        new() { Name = "hg_chrome",       Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.14f, Metallic = 0.96f },
        new() { Name = "hg_copper",       Color = new Color4(0.62f, 0.42f, 0.28f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "hg_rail_emerald", Color = new Color4(0.26f, 1.00f, 0.68f, 1f), Roughness = 0.12f, Metallic = 0.15f, Emissive = 4.2f },
        new() { Name = "hg_core_cyan",    Color = new Color4(0.20f, 0.94f, 1.00f, 1f), Roughness = 0.10f, Metallic = 0.10f, Emissive = 4.8f },
        new() { Name = "hg_amber_strobe", Color = new Color4(1.00f, 0.74f, 0.20f, 1f), Roughness = 0.18f, Metallic = 0.12f, Emissive = 3.2f }
    ];

    private static (string Source, int Count) WrapStandaloneFile(string title, string notes, List<GeometryElement> elements)
    {
        var sb = new StringBuilder();
        int count = 0;
        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            count++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# EXODUS WARS — AVENGER CLASS BATTLECRUISER: {title}");
        sb.AppendLine($"# {notes}");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildHellgunMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = "avenger_hellgun", Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        foreach (var el in elements)
            Emit(el);

        return (sb.ToString(), count);
    }

    public static (string Source, int Count) GenerateShowcaseSource(double yawDeg = 0.0, double pitchDeg = -10.0)
    {
        var sb = new StringBuilder();
        int count = 0;
        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            count++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER: DUAL-RAILGUN HELLGUN BATTERY");
        sb.AppendLine("# Standalone Articulated Showcase Assembly (Avenger_Hellgun_Modernized.tdcad)");
        sb.AppendLine("#   - Edit Ry on Turret + Barrels for 360-deg azimuth rotation");
        sb.AppendLine("#   - Edit Rx on Barrels (negative = aim UP, e.g. -10..-60) for elevation");
        sb.AppendLine("#   - Set Rz = 180 on Base + Turret + Barrels for ventral upside-down mounts");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        Emit(new LayerDef { Name = "avenger_hellgun", Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        Emit(new RefElement { Target = BaseFileName,    Layer = "avenger_hellgun", Position = Vec3.Zero, RotationDeg = Vec3.Zero });
        Emit(new RefElement { Target = TurretFileName,  Layer = "avenger_hellgun", Position = new Vec3(0, TrunnionPivotHeight, 0), RotationDeg = new Vec3(0, yawDeg, 0) });
        Emit(new RefElement { Target = BarrelsFileName, Layer = "avenger_hellgun", Position = new Vec3(0, TrunnionPivotHeight, 0), RotationDeg = new Vec3(pitchDeg, yawDeg, 0) });

        return (sb.ToString(), count);
    }

    /// <summary>
    /// Fixed armored Hellgun barbette mounting ring &amp; rotary turret pedestal neck (Y = 0 -> 1.45).
    /// </summary>
    private static (string Source, int Count) GenerateBaseSource()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hellgun";
        const int segs = 24;

        // Heavy beveled octagonal/24-seg armored deck barbette flange (Y = 0.0 -> 0.85)
        AddVerticalRingStrip(g, segs, y0: 0.00, r0: 2.85, y1: 0.65, r1: 2.52, mat: "hg_gunmetal", layer: L);
        AddVerticalRingStrip(g, segs, y0: 0.65, r0: 2.52, y1: 0.88, r1: 2.48, mat: "hg_hazard",   layer: L);
        AddHorizontalAnnularRing(g, segs, y: 0.88, rInner: 1.55, rOuter: 2.50, faceUp: true, mat: "hg_armor_olive", layer: L);

        // 8 radial heavy cast mounting gusset lugs around barbette flange
        for (int i = 0; i < 8; i++)
        {
            double angDeg = i * 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "hg_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 2.68, 0.34, System.Math.Sin(rad) * 2.68),
                Size = new Vec3(0.55, 0.68, 0.38),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
        }

        // Sleek elevated rotary turret bearing pedestal neck (honors 3680/6141 neck of Avenger_Hellgun.ldr!)
        g.Add(new CylElement { Material = "hg_dark_steel", Layer = L, Position = new Vec3(0, 1.15, 0), Radius = 1.62, Length = 0.56, Segments = segs });
        g.Add(new CylElement { Material = "hg_chrome",     Layer = L, Position = new Vec3(0, 1.46, 0), Radius = 1.48, Length = 0.14, Segments = segs });

        return WrapStandaloneFile(
            "HELLGUN FIXED BARBETTE BASE",
            "Origin (0,0,0) = hull deck mount; turret & barrels pivot sits cleanly at Y = +2.65",
            g);
    }

    /// <summary>
    /// Sleek cylindrical-drum / domed-flank armored Hellgun turret body with outboard trunnion yoke arms,
    /// dorsal optical fire-control pod, rotary supercapacitor drums, cryo heat-exchangers, and dense greebles!
    /// Origin (0,0,0) = exact trunnion/yaw pivot center (facing +Z). Rotate via ROT 0 &lt;yawDeg&gt; &lt;rollDeg&gt;.
    /// </summary>
    private static (string Source, int Count) GenerateTurretSource()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hellgun";
        const int segs = 24;

        // 1. Sleek Turret Pedestal Neck Extension mating cleanly into Base bearing ring (local Y = -1.25 -> -0.75)
        g.Add(new CylElement { Material = "hg_gunmetal", Layer = L, Position = new Vec3(0, -1.05, 0), Radius = 1.42, Length = 0.72, Segments = segs });
        g.Add(new BoxElement { Material = "hg_armor_olive", Layer = L, Position = new Vec3(0, -0.78, -0.35), Size = new Vec3(2.35, 0.52, 2.55) });

        // 2. ICONIC SLEEK CENTRAL DRUM & ROUNDED OLIVE ARMOR SIDE DOMES (honors 4740.dat domes of Avenger_Hellgun.ldr!)
        // Central cylindrical armored reactor/turret drum oriented along X-axis (R = 1.72, width X = -1.45..+1.45)
        AddXLoftedRing(g, segs, x0: -1.35, r0: 1.72, x1: 1.35, r1: 1.72, mat: "hg_armor_sage", layer: L, uTiles: 2.0);
        // Sculpted curved 3-ring armored olive side domes tapering smoothly outboard on Port (+X) & Starboard (-X)!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double xA = side * 1.35;
            double xB = side * 1.85;
            double xC = side * 2.22;
            double xD = side * 2.42;
            if (side > 0)
            {
                AddXLoftedRing(g, segs, xA, 1.72, xB, 1.54, "hg_armor_olive", L, 2.0);
                AddXLoftedRing(g, segs, xB, 1.54, xC, 1.12, "hg_armor_olive", L, 2.0);
                AddXLoftedRing(g, segs, xC, 1.12, xD, 0.56, "hg_gunmetal",    L, 1.5);
            }
            else
            {
                AddXLoftedRing(g, segs, xB, 1.54, xA, 1.72, "hg_armor_olive", L, 2.0);
                AddXLoftedRing(g, segs, xC, 1.12, xB, 1.54, "hg_armor_olive", L, 2.0);
                AddXLoftedRing(g, segs, xD, 0.56, xC, 1.12, "hg_gunmetal",    L, 1.5);
            }

            // Heavy cast-steel armored ring collar framing the dome seam
            g.Add(new CylElement { Material = "hg_gunmetal", Layer = L, Position = new Vec3(side * 1.38, 0, 0), Radius = 1.78, Length = 0.22, Segments = segs, RotationDeg = new Vec3(0, 0, 90) });

            // OUTBOARD CAST-STEEL TRUNNION YOKE ARMS (honors 2555.dat side arms!) reaching X = ±2.4 -> ±3.05!
            g.Add(new BoxElement { Material = "hg_gunmetal",    Layer = L, Position = new Vec3(side * 2.48, 0.0, 0.0), Size = new Vec3(0.62, 1.15, 1.55) });
            g.Add(new BoxElement { Material = "hg_armor_olive", Layer = L, Position = new Vec3(side * 2.66, 0.0, 0.0), Size = new Vec3(0.32, 0.92, 1.30) });
            // Gleaming chrome horizontal trunnion gimbal axle spindle (connects cleanly into Barrels at X = ±3.05!)
            g.Add(new CylElement { Material = "hg_chrome",      Layer = L, Position = new Vec3(side * 2.75, 0.0, 0.0), Radius = 0.34, Length = 0.92, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

            // High-Voltage Copper Superconducting Feed Conduit arcing from dome bustle into each outboard trunnion!
            AddPipeSegment(g, new Vec3(side * 1.55, -0.62, -1.55), new Vec3(side * 2.38, -0.42, -0.72), radius: 0.13, mat: "hg_copper", layer: L);
            AddPipeSegment(g, new Vec3(side * 2.38, -0.42, -0.72), new Vec3(side * 2.48, -0.35,  0.00), radius: 0.13, mat: "hg_copper", layer: L);
            // Glowing emerald capacitor status strip on each side dome shoulder
            g.Add(new BoxElement { Material = "hg_rail_emerald", Layer = L, Position = new Vec3(side * 1.98, 0.92, 0.35), Size = new Vec3(0.16, 0.18, 0.95), RotationDeg = new Vec3(0, 0, side * -32) });
        }

        // 3. SLEEK SCULPTED DORSAL ARMORED CARAPACE SPINE & FRONT TARGETING VISOR (curves cleanly over drum!)
        g.Add(new BoxElement   { Material = "hg_armor_sage",  Layer = L, Position = new Vec3(0,  0.72,  0.35), Size = new Vec3(2.35, 1.45, 2.85) });
        g.Add(new WedgeElement { Material = "hg_armor_sage",  Layer = L, Position = new Vec3(0,  0.65,  2.35), Size = new Vec3(2.15, 1.32, 1.25) });
        g.Add(new BoxElement   { Material = "hg_gunmetal",    Layer = L, Position = new Vec3(0,  0.42,  2.05), Size = new Vec3(1.65, 0.56, 1.25) });
        // Forward blazing emerald-cyan fire-control laser rangefinder eye strip!
        g.Add(new BoxElement   { Material = "hg_core_cyan",   Layer = L, Position = new Vec3(0,  0.46,  2.72), Size = new Vec3(1.28, 0.22, 0.14) });
        g.Add(new BoxElement   { Material = "hg_hazard",      Layer = L, Position = new Vec3(0, -0.10,  2.10), Size = new Vec3(2.10, 0.20, 0.45) });

        // 4. HEAVY AFT SUPERCAPACITOR BUSTLE, CRYO HEAT-EXCHANGERS & DENSE INDUSTRIAL GREEBLING!
        g.Add(new BoxElement   { Material = "hg_armor_olive", Layer = L, Position = new Vec3(0,  0.22, -2.05), Size = new Vec3(2.55, 1.65, 2.35) });
        g.Add(new WedgeElement { Material = "hg_armor_sage",  Layer = L, Position = new Vec3(0,  0.62, -3.55), Size = new Vec3(2.25, 0.95, 0.85), RotationDeg = new Vec3(0, 180, 0) });
        // Twin high-energy rotary capacitor drums mounted horizontally inside the aft bustle (`hellgun_capacitor_drum.png`)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new CylElement { Material = "hg_cap_drum", Layer = L, Position = new Vec3(side * 1.18, 0.15, -2.15), Radius = 0.62, Length = 1.95, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            // Sloped aft cryo-radiator heat-rejection fins glowing faintly warm behind the bustle
            g.Add(new BoxElement { Material = "hg_gunmetal", Layer = L, Position = new Vec3(side * 0.78, -0.35, -3.28), Size = new Vec3(0.95, 0.88, 0.36) });
            g.Add(new BoxElement { Material = "hg_radiator", Layer = L, Position = new Vec3(side * 0.78, -0.35, -3.48), Size = new Vec3(0.75, 0.68, 0.10) });
        }

        // Dense dorsal turret GREEBLE capacitor/servo machinery cluster + dorsal armored targeting cupola!
        g.Add(new GreebleElement
        {
            Material = "hg_gunmetal",
            AccentMaterial = "hg_copper",
            Layer = L,
            Position = new Vec3(0, 1.25, -1.85),
            Size = new Vec3(2.15, 0.45, 2.25),
            Style = GreebleStyle.Panels,
            Density = 5,
            Height = 0.45,
            Seed = 7741
        });

        // Dorsal Multi-Spectrum Targeting Optics Cupola & Swept Micro-Sensor Fin atop the turret crown!
        g.Add(new CylElement { Material = "hg_gunmetal",     Layer = L, Position = new Vec3(0, 1.68, 0.25), Radius = 0.68, Length = 0.46, Segments = 16 });
        g.Add(new BoxElement { Material = "hg_armor_sage",   Layer = L, Position = new Vec3(0, 2.02, 0.18), Size = new Vec3(0.96, 0.36, 1.05) });
        g.Add(new CylElement { Material = "hg_rail_emerald", Layer = L, Position = new Vec3(0, 2.02, 0.74), Radius = 0.16, Length = 0.12, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        // Swept comms/tracking antenna fin + amber status strobe
        AddPipeSegment(g, new Vec3(-0.62, 1.52, -0.95), new Vec3(-0.78, 2.75, -1.55), radius: 0.045, mat: "hg_chrome", layer: L);
        g.Add(new CylElement { Material = "hg_amber_strobe", Layer = L, Position = new Vec3(-0.79, 2.82, -1.58), Radius = 0.075, Length = 0.12, Segments = 10 });

        return WrapStandaloneFile(
            "HELLGUN ROTATING TURRET HEAD (AZIMUTH GIMBAL)",
            "Origin (0,0,0) = shared yaw/trunnion pivot. Aim horizontally via ROT 0 <yawDeg> <rollDeg>.",
            g);
    }

    /// <summary>
    /// Twin wide-set outboard rapid-fire electromagnetic dual-railgun barrels with rotary capacitor breeches,
    /// custom coil-textured accelerator barrels, split glowing plasma-rail tracks, sequential induction rings,
    /// and iconic tapered conical magnetic-focus muzzle shrouds!
    /// Origin (0,0,0) = exact horizontal elevation trunnion axle (facing +Z). Aim via ROT &lt;pitchDeg&gt; &lt;yawDeg&gt; &lt;rollDeg&gt;.
    /// </summary>
    private static (string Source, int Count) GenerateBarrelsSource()
    {
        var g = new List<GeometryElement>();
        const string L = "avenger_hellgun";
        const int segs = 24;
        const double barrelX = 3.15; // iconic wide outboard stance matching Avenger_Hellgun.ldr!

        // Named Laser / Hypervelocity Rail-Slug VFX Muzzle Anchors!
        g.Add(new PtElement { Name = "hellgun_muzzle_left",  Position = new Vec3(-barrelX, 0, 10.65) });
        g.Add(new PtElement { Name = "hellgun_muzzle_right", Position = new Vec3( barrelX, 0, 10.65) });

        foreach (double side in new[] { -1.0, 1.0 })
        {
            double bx = side * barrelX;

            // 1. Heavy Cast-Steel Trunnion Cradle Housing & Aft Rotary Supercapacitor Breech (Z = -3.3 -> +1.1)
            g.Add(new BoxElement { Material = "hg_gunmetal",    Layer = L, Position = new Vec3(bx, 0, -0.25), Size = new Vec3(1.18, 1.24, 2.65) });
            g.Add(new BoxElement { Material = "hg_armor_olive", Layer = L, Position = new Vec3(bx, 0.56, -0.35), Size = new Vec3(1.06, 0.34, 2.35) });
            // Aft rotary supercapacitor breech drum (`hellgun_capacitor_drum.png`) + glowing charge cap!
            AddZLoftedRingAt(g, 20, bx, 0, z0: -3.25, r0: 0.62, z1: -1.45, r1: 0.68, mat: "hg_cap_drum", layer: L, uTiles: 2.0, v0: 0, v1: 1.0);
            g.Add(new CylElement { Material = "hg_gunmetal",   Layer = L, Position = new Vec3(bx, 0, -3.32), Radius = 0.56, Length = 0.22, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "hg_core_cyan",  Layer = L, Position = new Vec3(bx, 0, -3.45), Radius = 0.32, Length = 0.08, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });

            // Twin Gleaming Chrome Hydraulic Recoil Dampers flanking the breech cradle!
            foreach (double dy in new[] { -0.58, 0.58 })
            {
                AddPipeSegment(g, new Vec3(bx + side * 0.45, dy, -2.4), new Vec3(bx + side * 0.45, dy, 2.15), radius: 0.11, mat: "hg_chrome", layer: L);
                g.Add(new BoxElement { Material = "hg_gunmetal", Layer = L, Position = new Vec3(bx + side * 0.45, dy, 1.15), Size = new Vec3(0.32, 0.32, 0.46) });
            }

            // 2. SLEEK MULTI-STAGE RAPID-FIRE ELECTROMAGNETIC RAILGUN BARREL (Z = +1.0 -> +7.6)
            // Primary textured electromagnetic coil barrel (`hellgun_barrel_coil.png`) — 20-seg UV lofted!
            AddZLoftedRingAt(g, 20, bx, 0, z0: 1.00, r0: 0.56, z1: 7.55, r1: 0.52, mat: "hg_barrel_coil", layer: L, uTiles: 2.0, v0: 0, v1: 1.0);

            // Split Upper & Lower Open-Track Armored Accelerator Rails framing a blazing Emerald-Cyan Plasma Channel!
            foreach (double dy in new[] { -0.44, 0.44 })
            {
                g.Add(new BoxElement { Material = "hg_gunmetal",   Layer = L, Position = new Vec3(bx, dy * 1.32, 4.25), Size = new Vec3(0.38, 0.22, 6.45) });
                g.Add(new BoxElement { Material = "hg_armor_sage", Layer = L, Position = new Vec3(bx, dy * 1.56, 3.65), Size = new Vec3(0.28, 0.14, 4.95) });
            }
            // Blazing longitudinal emerald-cyan plasma accelerator rail channels on BOTH lateral barrel flanks!
            foreach (double dxOff in new[] { -0.52, 0.52 })
                g.Add(new BoxElement { Material = "hg_rail_emerald", Layer = L, Position = new Vec3(bx + dxOff, 0, 4.30), Size = new Vec3(0.10, 0.24, 6.15) });

            // 5 Sequential Raised Machined Induction Accelerator Rings along the barrel (high-tech rapid-fire look!)
            foreach (double rz in new[] { 1.85, 3.15, 4.45, 5.75, 6.95 })
            {
                g.Add(new CylElement { Material = "hg_gunmetal",  Layer = L, Position = new Vec3(bx, 0, rz), Radius = 0.68, Length = 0.28, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                g.Add(new CylElement { Material = "hg_core_cyan", Layer = L, Position = new Vec3(bx, 0, rz), Radius = 0.70, Length = 0.08, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            }

            // Twin Underside Copper Cryo-Cooling Return Conduits feeding the rapid-fire muzzle shroud!
            AddPipeSegment(g, new Vec3(bx - 0.28, -0.68, -1.2), new Vec3(bx - 0.28, -0.62, 7.6), radius: 0.085, mat: "hg_copper", layer: L);
            AddPipeSegment(g, new Vec3(bx + 0.28, -0.68, -1.2), new Vec3(bx + 0.28, -0.62, 7.6), radius: 0.085, mat: "hg_copper", layer: L);

            // 3. ICONIC SLEEK TAPERED CONICAL MAGNETIC-FOCUS MUZZLE ACCELERATOR SHROUD (Z = +7.35 -> +10.25!)
            // Directly elevates the iconic tapered 4589.dat muzzle cones of Avenger_Hellgun.ldr!
            // Rear collar flare step (Z = 7.35 -> 7.65, R = 0.56 -> 1.06)
            AddZLoftedRingAt(g, segs, bx, 0, z0: 7.35, r0: 0.58, z1: 7.65, r1: 1.06, mat: "hg_gunmetal",    layer: L, uTiles: 2.0, v0: 0, v1: 0.2);
            AddZLoftedRingAt(g, segs, bx, 0, z0: 7.65, r0: 1.06, z1: 7.98, r1: 1.08, mat: "hg_hazard",      layer: L, uTiles: 3.0, v0: 0, v1: 1.0);
            // Main sleek tapered conical magnetic-focus shroud (Z = 7.98 -> 10.15, R = 1.08 -> 0.64, olive + coil!)
            AddZLoftedRingAt(g, segs, bx, 0, z0: 7.98, r0: 1.08, z1: 9.65, r1: 0.74, mat: "hg_armor_olive", layer: L, uTiles: 2.0, v0: 0.0, v1: 0.75);
            AddZLoftedRingAt(g, segs, bx, 0, z0: 9.65, r0: 0.74, z1: 10.18, r1: 0.64, mat: "hg_gunmetal",   layer: L, uTiles: 2.0, v0: 0.75, v1: 1.0);

            // Deep Hollow Glowing Cyan Internal Muzzle Accelerator Throat + Glowing Energy Bore Core!
            AddZAnnularRingAt(g, segs, bx, 0, z: 10.18, rInner: 0.46, rOuter: 0.65, faceForward: true, mat: "hg_gunmetal", layer: L);
            AddZLoftedRingAt(g, segs, bx, 0, z0: 8.20, r0: 0.42, z1: 10.18, r1: 0.46, mat: "hg_core_cyan", layer: L, uTiles: 1.0, v0: 0, v1: 1.0, inwardNormals: true);
            g.Add(new CylElement { Material = "hg_core_cyan", Layer = L, Position = new Vec3(bx, 0, 8.22), Radius = 0.44, Length = 0.12, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

            // 4 Longitudinal Slotted Cooling Fins & Protruding Razor Magnetic-Focus Muzzle Forks!
            for (int f = 0; f < 4; f++)
            {
                double fAng = f * 90.0;
                double rad = fAng * System.Math.PI / 180.0;
                double ca = System.Math.Cos(rad), sa = System.Math.Sin(rad);
                // Sloped fin hugging the tapered muzzle cone
                AddPipeSegment(g,
                    new Vec3(bx + ca * 1.08, sa * 1.08, 7.95),
                    new Vec3(bx + ca * 0.66, sa * 0.66, 10.15),
                    radius: 0.085, mat: "hg_gunmetal", layer: L);
                // Razor-sleek protruding chrome magnetic focus prong at muzzle tip (horizontal/vertical pair!)
                if (f is 0 or 2)
                {
                    g.Add(new BoxElement
                    {
                        Material = "hg_chrome",
                        Layer = L,
                        Position = new Vec3(bx + ca * 0.56, sa * 0.56, 10.48),
                        Size = new Vec3(0.14, 0.24, 0.85)
                    });
                }
            }
        }

        return WrapStandaloneFile(
            "HELLGUN ELEVATING TWIN RAILGUN BARRELS (PITCH + YAW GIMBAL)",
            "Origin (0,0,0) = shared horizontal trunnion axle. Aim via ROT <pitchDeg> <yawDeg> <rollDeg>. Attach laser/slug VFX to PT hellgun_muzzle_left / PT hellgun_muzzle_right.",
            g);
    }

    // === Lofted Geometry Helpers ===

    private static void AddXLoftedRing(
        List<GeometryElement> g, int segs,
        double x0, double r0, double x1, double r1,
        string mat, string layer, double uTiles)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            double u0 = (i / (double)segs) * uTiles;
            double u1 = ((i + 1) / (double)segs) * uTiles;
            Vec3 p00 = new(x0, System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0);
            Vec3 p01 = new(x0, System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0);
            Vec3 p11 = new(x1, System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1);
            Vec3 p10 = new(x1, System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1);
            // At a=0: p00=(x0, r0, 0), p01=(x0, r0, +dz), p10=(x1, r1, 0) with x1>x0.
            // e1 = p01-p00 = +Z; e2 = p10-p00 = +X; Cross(+Z, +X) = +Y (OUTWARD!)
            g.Add(new QuadElement
            {
                Material = mat, Layer = layer,
                P1 = p00, P2 = p01, P3 = p11, P4 = p10,
                HasExplicitUv = true,
                Uv1 = new Vec2(u0, 0), Uv2 = new Vec2(u1, 0), Uv3 = new Vec2(u1, 1), Uv4 = new Vec2(u0, 1)
            });
        }
    }

    private static void AddZLoftedRingAt(
        List<GeometryElement> g, int segs, double cx, double cy,
        double z0, double r0, double z1, double r1,
        string mat, string layer, double uTiles, double v0, double v1,
        bool inwardNormals = false)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            double u0 = (i / (double)segs) * uTiles;
            double u1 = ((i + 1) / (double)segs) * uTiles;
            Vec3 p00 = new(cx + System.Math.Cos(a0) * r0, cy + System.Math.Sin(a0) * r0, z0);
            Vec3 p01 = new(cx + System.Math.Cos(a1) * r0, cy + System.Math.Sin(a1) * r0, z0);
            Vec3 p11 = new(cx + System.Math.Cos(a1) * r1, cy + System.Math.Sin(a1) * r1, z1);
            Vec3 p10 = new(cx + System.Math.Cos(a0) * r1, cy + System.Math.Sin(a0) * r1, z1);
            // With z1 > z0: at a=0, p00=(r0,0,z0), p01=(r0,+dy,z0), p10=(r1,0,z1).
            // Cross(p01-p00, p10-p00) = Cross(+Y, +Z) = +X (OUTWARD!)
            if (!inwardNormals)
            {
                g.Add(new QuadElement
                {
                    Material = mat, Layer = layer,
                    P1 = p00, P2 = p01, P3 = p11, P4 = p10,
                    HasExplicitUv = true,
                    Uv1 = new Vec2(u0, v0), Uv2 = new Vec2(u1, v0), Uv3 = new Vec2(u1, v1), Uv4 = new Vec2(u0, v1)
                });
            }
            else
            {
                g.Add(new QuadElement
                {
                    Material = mat, Layer = layer,
                    P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                    HasExplicitUv = true,
                    Uv1 = new Vec2(u0, v0), Uv2 = new Vec2(u0, v1), Uv3 = new Vec2(u1, v1), Uv4 = new Vec2(u1, v0)
                });
            }
        }
    }

    private static void AddZAnnularRingAt(
        List<GeometryElement> g, int segs, double cx, double cy, double z,
        double rInner, double rOuter, bool faceForward, string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 in0  = new(cx + System.Math.Cos(a0) * rInner, cy + System.Math.Sin(a0) * rInner, z);
            Vec3 in1  = new(cx + System.Math.Cos(a1) * rInner, cy + System.Math.Sin(a1) * rInner, z);
            Vec3 out1 = new(cx + System.Math.Cos(a1) * rOuter, cy + System.Math.Sin(a1) * rOuter, z);
            Vec3 out0 = new(cx + System.Math.Cos(a0) * rOuter, cy + System.Math.Sin(a0) * rOuter, z);
            // Cross(out1-out0, in0-out0) = Cross(+Y, -X) = +Z (FORWARD!)
            if (faceForward)
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = out1, P3 = in1, P4 = in0 });
            else
                g.Add(new QuadElement { Material = mat, Layer = layer, P1 = out0, P2 = in0, P3 = in1, P4 = out1 });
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

    private static void AddHorizontalAnnularRing(
        List<GeometryElement> g, int segs, double y, double rInner, double rOuter, bool faceUp, string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 in0  = new(System.Math.Cos(a0) * rInner, y, System.Math.Sin(a0) * rInner);
            Vec3 in1  = new(System.Math.Cos(a1) * rInner, y, System.Math.Sin(a1) * rInner);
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
        // Right-handed basis: Cross(right, dir) = +fwd (det = +1 so ExtractEulerDeg never mirrors!)
        Vec3 fwd = Vec3.Cross(right, dir).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd).ExtractEulerDeg();
        g.Add(new CylElement { Material = mat, Layer = layer, Position = (a + b) * 0.5, Radius = radius, Length = len + radius * 0.4, Segments = 10, RotationDeg = rot });
    }
}

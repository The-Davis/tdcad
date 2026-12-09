using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record PartisanGunBuildReport(
    string LeftGunPath,
    string RightGunPath,
    string TexturesDirectory,
    int TextureFilesGenerated,
    int ElementsPerPod,
    int BarrelClusterElements,
    double TotalLengthMeters);

/// <summary>
/// Builds high-resolution, futuristic industrial urban-camouflage modernized quad-autocannon gun pods
/// (<c>PartisanLGun_Modernized.tdcad</c> and <c>PartisanRGun_Modernized.tdcad</c>) for the MWDA
/// <b>Partisan AA Vehicle</b>.
/// <para>
/// Preserves the exact local origin &amp; mounting envelope of the original LDraw gun pods so they drop
/// straight into <c>Partisan.tdcad</c>, while packaging the rotating 4-barrel Gatling cluster into an
/// articulated <c>BEGIN SUBMODEL partisan_quad_barrels</c> (arranged in a 0/90/180/270 deg cross so the
/// 12-o'clock top cannon fires as the cluster spins) and exposing <c>PT</c> rigging markers for pod pitch
/// elevation, barrel spin axis, top muzzle firing tip, and spent-casing ejection.
/// </para>
/// </summary>
public static class PartisanGunBuilder
{
    public const string LeftGunFileName  = "PartisanLGun_Modernized.tdcad";
    public const string RightGunFileName = "PartisanRGun_Modernized.tdcad";

    // Exact centerline & rigging anchors matching Partisan.tdcad REF offsets!
    public const double PodCenterX = -0.1875;
    public const double PodCenterY =  0.0060;
    public const double TrunnionPivotZ  = -1.55;
    public const double BarrelSpinAxisZ = -0.78;
    public const double BarrelClusterRadius = 0.235;
    public const double MuzzleTipZ = 2.66;

    public static readonly Vec3 TrunnionPivotLocal  = new(PodCenterX, PodCenterY, TrunnionPivotZ);
    public static readonly Vec3 BarrelSpinAxisLocal = new(PodCenterX, PodCenterY, BarrelSpinAxisZ);
    public static readonly Vec3 TopMuzzleFireLocal  = new(PodCenterX, PodCenterY + BarrelClusterRadius, MuzzleTipZ);

    public static PartisanGunBuildReport BuildStandaloneGunPods(string partisanModelDir, bool updateRootPartisan = true)
    {
        Directory.CreateDirectory(partisanModelDir);
        string texDir = Path.Combine(partisanModelDir, "textures");
        int texCount = IndustrialTextureGenerator.GeneratePartisanGunTextures(texDir);

        string leftPath  = Path.Combine(partisanModelDir, LeftGunFileName);
        string rightPath = Path.Combine(partisanModelDir, RightGunFileName);

        var (leftSrc, leftEls, barrelEls) = BuildGunPodTdcad(isLeft: true);
        var (rightSrc, _, _)              = BuildGunPodTdcad(isLeft: false);

        File.WriteAllText(leftPath, leftSrc, Encoding.UTF8);
        File.WriteAllText(rightPath, rightSrc, Encoding.UTF8);

        if (updateRootPartisan)
            UpdateRootAssemblyRefs(Path.Combine(partisanModelDir, "Partisan.tdcad"));

        return new PartisanGunBuildReport(
            leftPath, rightPath, texDir, texCount,
            leftEls, barrelEls,
            TotalLengthMeters: System.Math.Round(MuzzleTipZ - (-4.52), 3));
    }

    private static void UpdateRootAssemblyRefs(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        string txt = File.ReadAllText(rootPath);
        txt = txt.Replace("REF PartisanLGun.tdcad ", $"REF {LeftGunFileName} ", StringComparison.OrdinalIgnoreCase);
        txt = txt.Replace("REF PartisanRGun.tdcad ", $"REF {RightGunFileName} ", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(rootPath, txt, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int BarrelElements) BuildGunPodTdcad(bool isLeft)
    {
        string sideTag = isLeft ? "LEFT (PORT)" : "RIGHT (STARBOARD)";
        string layerPod = isLeft ? "partisan_lgun" : "partisan_rgun";
        string layerBarrels = isLeft ? "partisan_lgun_barrels" : "partisan_rgun_barrels";
        // For Left gun (+X side of turret): +X is OUTBOARD, -X is INBOARD (toward turret at X=0).
        // For Right gun (-X side of turret): -X is OUTBOARD, +X is INBOARD (toward turret at X=0).
        double outSign = isLeft ? 1.0 : -1.0;

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Urban Splinter Camo Zones (preserving the Partisan's distinct 3-tone silhouette without bright LEGO plastic!)
        AddMat("pg_camo_slate",    new Color4(0.96f, 0.97f, 0.99f, 1f), 0.50f, 0.38f, 0f, "textures/partisan_camo_urban_slate.png");
        AddMat("pg_camo_concrete", new Color4(0.97f, 0.97f, 0.98f, 1f), 0.56f, 0.28f, 0f, "textures/partisan_camo_urban_concrete.png");
        AddMat("pg_camo_charcoal", new Color4(0.96f, 0.97f, 0.98f, 1f), 0.52f, 0.44f, 0f, "textures/partisan_camo_urban_charcoal.png");
        AddMat("pg_cannon_steel",  new Color4(0.96f, 0.97f, 0.99f, 1f), 0.28f, 0.88f, 0f, "textures/partisan_cannon_steel.png");
        AddMat("pg_mech_detail",   new Color4(0.96f, 0.97f, 0.98f, 1f), 0.36f, 0.80f, 0f, "textures/partisan_gun_mech_detail.png");

        // Hardware / Accent Greeble Materials (recessed bores, hydraulic rods, brushed gun-bronze, optics & status lights)
        AddMat("pg_chrome",        new Color4(0.76f, 0.80f, 0.85f, 1f), 0.16f, 0.94f);
        AddMat("pg_copper",        new Color4(0.58f, 0.44f, 0.28f, 1f), 0.30f, 0.88f);
        AddMat("pg_bore_black",    new Color4(0.06f, 0.07f, 0.08f, 1f), 0.92f, 0.12f);
        AddMat("pg_flir_lens",     new Color4(0.11f, 0.26f, 0.42f, 1f), 0.06f, 0.62f);
        AddMat("pg_sensor_cyan",   new Color4(0.28f, 0.92f, 1.00f, 1f), 0.12f, 0.10f, 3.0f);
        AddMat("pg_status_amber",  new Color4(1.00f, 0.72f, 0.18f, 1f), 0.14f, 0.10f, 2.8f);
        AddMat("pg_beacon_red",    new Color4(1.00f, 0.18f, 0.14f, 1f), 0.14f, 0.10f, 2.8f);

        doc.Layers[layerPod] = new LayerDef { Name = layerPod };
        doc.Lines.Add(new DocumentLine { Element = doc.Layers[layerPod] });
        doc.Layers[layerBarrels] = new LayerDef { Name = layerBarrels };
        doc.Lines.Add(new DocumentLine { Element = doc.Layers[layerBarrels] });

        int barrelElements = 0;
        int totalElements = 0;

        void AddRoot(GeometryElement el)
        {
            el.Layer = string.IsNullOrEmpty(el.Layer) ? layerPod : el.Layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalElements++;
        }

        // =====================================================================
        // 1. ARTICULATED ROTATING QUAD-AUTOCANNON SUBMODEL (THE STAR!)
        //    Local (0,0,0) = Spin Axis at breech face (Z_world = -0.78).
        //    4 Heavy Autocannons at 0 (TOP 12 o'clock firing), 90, 180, 270 deg!
        //    Rotate submodel around local Z by +90 deg per firing cycle!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "partisan_quad_barrels" } });
        void AddBarrelEl(GeometryElement el)
        {
            el.Layer = layerBarrels;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "partisan_quad_barrels" });
            barrelElements++;
            totalElements++;
        }

        // Central heavy rotary drive shaft & machined spline hub (Z_rel = 0.00 .. 3.06 m)
        AddBarrelEl(new CylElement { Material = "pg_mech_detail", Position = new Vec3(0, 0, 1.54), Radius = 0.092, Length = 3.08, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_chrome",      Position = new Vec3(0, 0, 3.12), Radius = 0.068, Length = 0.14, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_copper",      Position = new Vec3(0, 0, 0.34), Radius = 0.115, Length = 0.12, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

        // Rear Rotary Drive Gear Drum (Z_rel = 0.08 m) with 16 machined radial drive teeth
        AddBarrelEl(new CylElement { Material = "pg_mech_detail", Position = new Vec3(0, 0, 0.09), Radius = 0.365, Length = 0.18, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        for (int g = 0; g < 16; g++)
        {
            double angDeg = g * 22.5;
            double rad = angDeg * System.Math.PI / 180.0;
            AddBarrelEl(new BoxElement
            {
                Material = "pg_cannon_steel",
                Position = new Vec3(System.Math.Cos(rad) * 0.378, System.Math.Sin(rad) * 0.378, 0.09),
                Size = new Vec3(0.048, 0.052, 0.14),
                RotationDeg = new Vec3(0, 0, angDeg)
            });
        }

        // Breech Cluster Heavy Collar Ring (Z_rel = 0.68 m) — echoes the thick stepped breech shroud in both references!
        AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(0, 0, 0.68), Radius = 0.372, Length = 0.24, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_mech_detail",  Position = new Vec3(0, 0, 0.68), Radius = 0.386, Length = 0.07, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_copper",       Position = new Vec3(0, 0, 0.81), Radius = 0.340, Length = 0.032, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });

        // Mid-Span Iconic Heavy Stabilizing Spider Clamp Collar (Z_rel = 1.76 m) — prominent feature in BOTH reference images!
        AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(0, 0, 1.76), Radius = 0.338, Length = 0.26, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_mech_detail",  Position = new Vec3(0, 0, 1.76), Radius = 0.354, Length = 0.10, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_camo_concrete",Position = new Vec3(0, 0, 1.76), Radius = 0.362, Length = 0.04, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        // Diagonal spider web struts & external hex clamping bolts at 45/135/225/315 deg
        foreach (double dAng in new[] { 45.0, 135.0, 225.0, 315.0 })
        {
            double dr = dAng * System.Math.PI / 180.0;
            AddBarrelEl(new BoxElement
            {
                Material = "pg_mech_detail",
                Position = new Vec3(System.Math.Cos(dr) * 0.22, System.Math.Sin(dr) * 0.22, 1.76),
                Size = new Vec3(0.24, 0.075, 0.24),
                RotationDeg = new Vec3(0, 0, dAng)
            });
            AddBarrelEl(new CylElement
            {
                Material = "pg_chrome",
                Position = new Vec3(System.Math.Cos(dr) * 0.348, System.Math.Sin(dr) * 0.348, 1.76),
                Radius = 0.022, Length = 0.29, Segments = 10, RotationDeg = new Vec3(90, 0, 0)
            });
        }

        // Forward Muzzle-End Spider Bridge Collar (Z_rel = 3.00 m) tying all 4 heavy muzzle brakes rigid!
        AddBarrelEl(new CylElement { Material = "pg_mech_detail",  Position = new Vec3(0, 0, 2.98), Radius = 0.312, Length = 0.16, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(0, 0, 3.08), Radius = 0.295, Length = 0.07, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });

        // FOUR HIGH-RESOLUTION HEAVY AUTOCANNON BARRELS (0 deg = 12 o'clock TOP FIRING BARREL!)
        double[] barrelAnglesDeg = [90.0, 0.0, 270.0, 180.0]; // 90 deg in XY = +Y (12 o'clock top!), 0 = +X, 270 = -Y, 180 = -X
        foreach (double bDeg in barrelAnglesDeg)
        {
            double br = bDeg * System.Math.PI / 180.0;
            double bx = System.Math.Cos(br) * BarrelClusterRadius;
            double by = System.Math.Sin(br) * BarrelClusterRadius;

            // Stage 1: Heavy Fluted Breech Cooling Jacket (Z_rel = 0.00 .. 1.06 m)
            AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(bx, by, 0.53), Radius = 0.132, Length = 1.06, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            AddBarrelEl(new CylElement { Material = "pg_mech_detail",  Position = new Vec3(bx, by, 1.08), Radius = 0.120, Length = 0.12, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            // 6 Longitudinal Machined Cooling Ribs around each heavy breech jacket!
            for (int fin = 0; fin < 6; fin++)
            {
                double fDeg = fin * 60.0;
                double fr = fDeg * System.Math.PI / 180.0;
                AddBarrelEl(new BoxElement
                {
                    Material = "pg_mech_detail",
                    Position = new Vec3(bx + System.Math.Cos(fr) * 0.134, by + System.Math.Sin(fr) * 0.134, 0.52),
                    Size = new Vec3(0.022, 0.026, 0.94),
                    RotationDeg = new Vec3(0, 0, fDeg)
                });
            }

            // Stage 2: Mid-Span Heavy Stepped Ordnance Barrel (Z_rel = 1.12 .. 2.28 m)
            AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(bx, by, 1.70), Radius = 0.098, Length = 1.16, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            AddBarrelEl(new CylElement { Material = "pg_copper",       Position = new Vec3(bx, by, 1.24), Radius = 0.106, Length = 0.06, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            // Recoil gas-return tube tucked slightly inward toward center shaft
            double gx = System.Math.Cos(br) * (BarrelClusterRadius - 0.108);
            double gy = System.Math.Sin(br) * (BarrelClusterRadius - 0.108);
            AddBarrelEl(new CylElement { Material = "pg_chrome", Position = new Vec3(gx, gy, 1.65), Radius = 0.022, Length = 1.75, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

            // Stage 3: Forward Precision Barrel Tube (Z_rel = 2.28 .. 3.04 m)
            AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(bx, by, 2.66), Radius = 0.084, Length = 0.78, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            AddBarrelEl(new CylElement { Material = "pg_mech_detail",  Position = new Vec3(bx, by, 2.34), Radius = 0.094, Length = 0.09, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

            // Stage 4: Iconic Heavy Multi-Slotted Muzzle Brake & Flash-Hider Crown (Z_rel = 3.04 .. 3.44 m)
            AddBarrelEl(new CylElement { Material = "pg_cannon_steel", Position = new Vec3(bx, by, 3.24), Radius = 0.108, Length = 0.40, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            AddBarrelEl(new CylElement { Material = "pg_copper",       Position = new Vec3(bx, by, 3.08), Radius = 0.114, Length = 0.05, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            AddBarrelEl(new CylElement { Material = "pg_mech_detail",  Position = new Vec3(bx, by, 3.41), Radius = 0.112, Length = 0.06, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            // 4 Recessed Blast-Deflector Vent Ports around each muzzle brake + machined side lugs
            for (int p = 0; p < 4; p++)
            {
                double pDeg = p * 90.0 + 45.0;
                double pr = pDeg * System.Math.PI / 180.0;
                AddBarrelEl(new BoxElement
                {
                    Material = "pg_bore_black",
                    Position = new Vec3(bx + System.Math.Cos(pr) * 0.102, by + System.Math.Sin(pr) * 0.102, 3.24),
                    Size = new Vec3(0.024, 0.044, 0.18),
                    RotationDeg = new Vec3(0, 0, pDeg)
                });
                double lugDeg = p * 90.0;
                double lr = lugDeg * System.Math.PI / 180.0;
                AddBarrelEl(new BoxElement
                {
                    Material = "pg_cannon_steel",
                    Position = new Vec3(bx + System.Math.Cos(lr) * 0.112, by + System.Math.Sin(lr) * 0.112, 3.25),
                    Size = new Vec3(0.022, 0.036, 0.34),
                    RotationDeg = new Vec3(0, 0, lugDeg)
                });
            }
            // Deep Pitch-Black Rifled Muzzle Bore
            AddBarrelEl(new CylElement { Material = "pg_bore_black", Position = new Vec3(bx, by, 3.435), Radius = 0.060, Length = 0.04, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        }

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate the rotating quad-autocannon cluster at its exact breech spin centerline!
        AddRoot(new RefElement
        {
            Target = "#partisan_quad_barrels",
            Position = BarrelSpinAxisLocal,
            RotationDeg = Vec3.Zero,
            Layer = layerBarrels
        });

        // =====================================================================
        // 2. FORWARD ROTARY BEARING DRUM & ARMORED RECOIL SHROUD (Z = -0.82 .. -0.10 m)
        // =====================================================================
        AddRoot(new CylElement { Material = "pg_mech_detail",   Position = new Vec3(PodCenterX, PodCenterY, -0.58), Radius = 0.445, Length = 0.48, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new CylElement { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX, PodCenterY, -0.74), Radius = 0.478, Length = 0.18, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new CylElement { Material = "pg_cannon_steel",  Position = new Vec3(PodCenterX, PodCenterY, -0.32), Radius = 0.420, Length = 0.10, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        // Stepped Upper Armored Blast-Brow Shroud overhanging the top firing breech (matching 2D reference!)
        AddRoot(new BoxElement   { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX, PodCenterY + 0.455, -0.56), Size = new Vec3(0.46, 0.11, 0.48) });
        AddRoot(new WedgeElement { Material = "pg_camo_slate",    Position = new Vec3(PodCenterX, PodCenterY + 0.455, -0.24), Size = new Vec3(0.42, 0.10, 0.18) });
        // 4 External Hydraulic Recoil Damper Cylinders flanking the rotary collar!
        foreach (double rAng in new[] { 45.0, 135.0, 225.0, 315.0 })
        {
            double rr = rAng * System.Math.PI / 180.0;
            double rx = PodCenterX + System.Math.Cos(rr) * 0.435;
            double ry = PodCenterY + System.Math.Sin(rr) * 0.435;
            AddRoot(new CylElement { Material = "pg_camo_charcoal", Position = new Vec3(rx, ry, -0.62), Radius = 0.064, Length = 0.56, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "pg_chrome",        Position = new Vec3(rx, ry, -0.22), Radius = 0.036, Length = 0.30, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "pg_copper",        Position = new Vec3(rx, ry, -0.35), Radius = 0.072, Length = 0.05, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }

        // =====================================================================
        // 3. CENTER FACETED OCTAGONAL ARMORED BREECH RECEIVER (Z = -2.28 .. -0.78 m)
        //    Urban Slate-Blue Camo replacing the bright blue LEGO section while
        //    matching the bold chamfered hexagonal/octagonal profile of both refs!
        // =====================================================================
        EmitLoftedOctagon(AddRoot, "pg_camo_slate",
            z0: -2.28, halfW0: 0.56, halfH0: 0.54, cham0: 0.21,
            z1: -0.96, halfW1: 0.56, halfH1: 0.54, cham1: 0.21,
            cx: PodCenterX, cy: PodCenterY, uvScale: 0.62);
        // Tapered forward receiver nose bevel narrowing smoothly onto the rotary drum
        EmitLoftedOctagon(AddRoot, "pg_camo_slate",
            z0: -0.96, halfW0: 0.56, halfH0: 0.54, cham0: 0.21,
            z1: -0.76, halfW1: 0.47, halfH1: 0.46, cham1: 0.17,
            cx: PodCenterX, cy: PodCenterY, uvScale: 0.62);
        // End-cap plates for receiver
        EmitOctagonCap(AddRoot, "pg_camo_charcoal", -2.28, 0.56, 0.54, 0.21, PodCenterX, PodCenterY, faceForward: false);
        EmitOctagonCap(AddRoot, "pg_mech_detail",   -0.76, 0.47, 0.46, 0.17, PodCenterX, PodCenterY, faceForward: true);

        // Upper Urban-Concrete Armored Breech Access Hood & Twin Recessed Cooling Louvers
        AddRoot(new BoxElement { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX, PodCenterY + 0.555, -1.56), Size = new Vec3(0.66, 0.09, 1.24) });
        AddRoot(new WedgeElement { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX, PodCenterY + 0.555, -0.86), Size = new Vec3(0.62, 0.09, 0.18) });
        for (int lv = 0; lv < 4; lv++)
        {
            double lz = -1.16 - lv * 0.24;
            AddRoot(new BoxElement { Material = "pg_bore_black",  Position = new Vec3(PodCenterX, PodCenterY + 0.602, lz), Size = new Vec3(0.46, 0.025, 0.11) });
            AddRoot(new BoxElement { Material = "pg_mech_detail", Position = new Vec3(PodCenterX, PodCenterY + 0.614, lz - 0.03), Size = new Vec3(0.48, 0.022, 0.07), RotationDeg = new Vec3(-22, 0, 0) });
        }

        // Outboard Armored Side Cheek Panel, Structural Armor Ribs & Forward FLIR/Laser Tracker Pod!
        double outX = PodCenterX + outSign * 0.585;
        AddRoot(new BoxElement { Material = "pg_camo_concrete", Position = new Vec3(outX, PodCenterY - 0.06, -1.58), Size = new Vec3(0.08, 0.34, 1.18) });
        for (int rib = 0; rib < 3; rib++)
        {
            AddRoot(new BoxElement { Material = "pg_mech_detail", Position = new Vec3(PodCenterX + outSign * 0.62, PodCenterY - 0.06, -1.18 - rib * 0.40), Size = new Vec3(0.05, 0.38, 0.10) });
        }
        // Outboard Upper-Shoulder Optical Target-Tracking FLIR / Laser Rangefinder Pod
        double flirX = PodCenterX + outSign * 0.50;
        double flirY = PodCenterY + 0.44;
        AddRoot(new BoxElement   { Material = "pg_camo_charcoal", Position = new Vec3(flirX, flirY, -1.18), Size = new Vec3(0.24, 0.22, 0.54) });
        AddRoot(new WedgeElement { Material = "pg_camo_concrete", Position = new Vec3(flirX, flirY + 0.01, -1.54), Size = new Vec3(0.22, 0.20, 0.20), RotationDeg = new Vec3(0, 180, 0) });
        AddRoot(new CylElement   { Material = "pg_mech_detail",   Position = new Vec3(flirX, flirY, -0.90), Radius = 0.086, Length = 0.08, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new CylElement   { Material = "pg_flir_lens",     Position = new Vec3(flirX, flirY, -0.86), Radius = 0.066, Length = 0.03, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new BoxElement   { Material = "pg_sensor_cyan",   Position = new Vec3(flirX + outSign * 0.06, flirY + 0.05, -0.89), Size = new Vec3(0.04, 0.022, 0.03) });
        // Warm amber rotary-drive status beacon on outboard receiver cheek
        AddRoot(new BoxElement   { Material = "pg_status_amber",  Position = new Vec3(PodCenterX + outSign * 0.615, PodCenterY + 0.18, -1.04), Size = new Vec3(0.03, 0.05, 0.14) });

        // INBOARD HEAVY TRUNNION PITCH AXLE & ARMORED AMMO FEED CHUTE (plugs directly into turret wall!)
        double inX = PodCenterX - outSign * 0.64;
        AddRoot(new CylElement { Material = "pg_mech_detail",   Position = new Vec3(inX, PodCenterY, TrunnionPivotZ), Radius = 0.255, Length = 0.42, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddRoot(new CylElement { Material = "pg_cannon_steel",  Position = new Vec3(PodCenterX - outSign * 0.56, PodCenterY, TrunnionPivotZ), Radius = 0.325, Length = 0.10, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddRoot(new CylElement { Material = "pg_copper",        Position = new Vec3(PodCenterX - outSign * 0.66, PodCenterY, TrunnionPivotZ), Radius = 0.275, Length = 0.05, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        // Armored Belt-Feed Ammo Chute & Ventral Brass Casing Ejection Hood
        AddRoot(new BoxElement { Material = "pg_mech_detail",   Position = new Vec3(PodCenterX - outSign * 0.60, PodCenterY - 0.16, -2.02), Size = new Vec3(0.32, 0.26, 0.42) });
        AddRoot(new BoxElement { Material = "pg_camo_charcoal", Position = new Vec3(PodCenterX - outSign * 0.28, PodCenterY - 0.58, -1.35), Size = new Vec3(0.30, 0.14, 0.46) });
        AddRoot(new BoxElement { Material = "pg_bore_black",    Position = new Vec3(PodCenterX - outSign * 0.28, PodCenterY - 0.65, -1.35), Size = new Vec3(0.22, 0.03, 0.34) });

        // =====================================================================
        // 4. AFT ARMORED AMMO DRUM, COUNTERWEIGHT & COOLING BUSTLE (Z = -4.52 .. -2.26 m)
        //    Urban Charcoal Camo + Concrete Spine Trim matching the iconic angular
        //    rear silhouette in BOTH reference drawings!
        // =====================================================================
        // Main Armored Aft Ammo Drum Hull (lofted chamfered section)
        EmitLoftedOctagon(AddRoot, "pg_camo_charcoal",
            z0: -4.48, halfW0: 0.42, halfH0: 0.38, cham0: 0.12,
            z1: -2.26, halfW1: 0.46, halfH1: 0.42, cham1: 0.14,
            cx: PodCenterX, cy: PodCenterY - 0.06, uvScale: 0.55);
        EmitOctagonCap(AddRoot, "pg_mech_detail", -4.48, 0.42, 0.38, 0.12, PodCenterX, PodCenterY - 0.06, faceForward: false);

        // Iconic Sloped Dorsal Heat-Exchanger / Ammo Hopper Hood (rises cleanly to Y = +0.74 m!)
        EmitLoftedTrapezoidBlock(AddRoot, "pg_camo_charcoal",
            zBack: -4.18, zFront: -2.30,
            yBot: PodCenterY + 0.30, yTop: PodCenterY + 0.72,
            halfWBot: 0.42, halfWTop: 0.28,
            zTopBack: -3.76, zTopFront: -2.92,
            cx: PodCenterX, uvScale: 0.65);
        // Urban-Concrete Armored Spine Crest & Twin Angled Exhaust Louver Banks along the dorsal hood
        AddRoot(new BoxElement { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX, PodCenterY + 0.735, -3.34), Size = new Vec3(0.46, 0.055, 0.86) });
        for (int i = 0; i < 4; i++)
        {
            double vz = -3.02 - i * 0.20;
            AddRoot(new BoxElement { Material = "pg_mech_detail", Position = new Vec3(PodCenterX + outSign * 0.36, PodCenterY + 0.52, vz), Size = new Vec3(0.08, 0.16, 0.10), RotationDeg = new Vec3(0, 0, outSign * 22.0) });
            AddRoot(new BoxElement { Material = "pg_mech_detail", Position = new Vec3(PodCenterX - outSign * 0.36, PodCenterY + 0.52, vz), Size = new Vec3(0.08, 0.16, 0.10), RotationDeg = new Vec3(0, 0, -outSign * 22.0) });
        }

        // Heavy Outboard Side Counterweight & Spare-Ammo Cheek Pod (mirrors cleanly Left vs Right!)
        double cheekX = PodCenterX + outSign * 0.52;
        EmitLoftedOctagon(AddRoot, "pg_camo_charcoal",
            z0: -4.22, halfW0: 0.20, halfH0: 0.30, cham0: 0.08,
            z1: -2.44, halfW1: 0.22, halfH1: 0.32, cham1: 0.09,
            cx: cheekX, cy: PodCenterY - 0.36, uvScale: 0.72);
        EmitOctagonCap(AddRoot, "pg_mech_detail",   -4.22, 0.20, 0.30, 0.08, cheekX, PodCenterY - 0.36, faceForward: false);
        EmitOctagonCap(AddRoot, "pg_camo_concrete", -2.44, 0.22, 0.32, 0.09, cheekX, PodCenterY - 0.36, faceForward: true);
        // Outboard Recessed Louver Cooling Plate + External Hydraulic Accumulator & Braided Copper Line!
        AddRoot(new BoxElement { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX + outSign * 0.725, PodCenterY - 0.32, -3.32), Size = new Vec3(0.04, 0.30, 1.32) });
        AddRoot(new CylElement { Material = "pg_mech_detail",   Position = new Vec3(PodCenterX + outSign * 0.56,  PodCenterY + 0.04, -3.02), Radius = 0.082, Length = 1.15, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new CylElement { Material = "pg_copper",        Position = new Vec3(PodCenterX + outSign * 0.56,  PodCenterY + 0.04, -2.52), Radius = 0.092, Length = 0.07, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new CylElement { Material = "pg_copper",        Position = new Vec3(PodCenterX + outSign * 0.56,  PodCenterY + 0.04, -3.48), Radius = 0.092, Length = 0.07, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        AddRoot(new CylElement { Material = "pg_chrome",        Position = new Vec3(PodCenterX + outSign * 0.62,  PodCenterY - 0.08, -2.62), Radius = 0.026, Length = 0.84, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        // Ventral Heavy Elevation Cradle & Hydraulic Actuator Spine (Z = -4.15 .. -2.10 m, Y = -0.74 m)
        AddRoot(new BoxElement   { Material = "pg_camo_concrete", Position = new Vec3(PodCenterX, PodCenterY - 0.56, -3.22), Size = new Vec3(0.68, 0.32, 1.72) });
        AddRoot(new WedgeElement { Material = "pg_camo_charcoal", Position = new Vec3(PodCenterX, PodCenterY - 0.56, -4.22), Size = new Vec3(0.64, 0.30, 0.30), RotationDeg = new Vec3(180, 0, 0) });
        AddRoot(new CylElement   { Material = "pg_mech_detail",   Position = new Vec3(PodCenterX, PodCenterY - 0.72, -2.68), Radius = 0.14, Length = 0.12, Segments = 16 });
        // Rear Warning Lights, Exhaust Vent Grille & Armored Lift Shackles (Z = -4.51 m)
        AddRoot(new BoxElement { Material = "pg_mech_detail",  Position = new Vec3(PodCenterX, PodCenterY - 0.06, -4.50), Size = new Vec3(0.56, 0.42, 0.06) });
        AddRoot(new BoxElement { Material = "pg_beacon_red",   Position = new Vec3(PodCenterX + outSign * 0.28, PodCenterY + 0.16, -4.51), Size = new Vec3(0.10, 0.055, 0.04) });
        AddRoot(new BoxElement { Material = "pg_status_amber", Position = new Vec3(PodCenterX - outSign * 0.28, PodCenterY + 0.16, -4.51), Size = new Vec3(0.10, 0.055, 0.04) });

        // =====================================================================
        // 5. RIGGING ANCHOR POINTS FOR FILM STUDIO TARGET TRACKING & FIRING!
        // =====================================================================
        AddRoot(new PtElement { Name = "trunnion_pivot",     Position = TrunnionPivotLocal });
        AddRoot(new PtElement { Name = "barrel_spin_axis",   Position = BarrelSpinAxisLocal });
        AddRoot(new PtElement { Name = "muzzle_top_fire",    Position = TopMuzzleFireLocal });
        AddRoot(new PtElement { Name = "shell_ejection_port",Position = new Vec3(PodCenterX - outSign * 0.28, PodCenterY - 0.66, -1.35) });

        // Format cleanly into TDCAD text
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# PARTISAN AA VEHICLE (MWDA) — MODERNIZED {sideTag} QUAD-AUTOCANNON POD");
        sb.AppendLine("# Urban Splinter Camouflage Armor (Slate/Concrete/Charcoal), Sculpted Octagonal");
        sb.AppendLine("# Breech, FLIR Tracker & Articulated Rotating 4-Barrel Heavy Autocannon Cluster");
        sb.AppendLine("# Rigging: Pitch pod around PT trunnion_pivot; spin #partisan_quad_barrels around Z");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalElements, barrelElements);
    }

    private static Vec3[] BuildOctagonRing(double z, double hw, double hh, double cham, double cx, double cy) =>
    [
        new(cx - hw + cham, cy + hh,        z),
        new(cx + hw - cham, cy + hh,        z),
        new(cx + hw,        cy + hh - cham, z),
        new(cx + hw,        cy - hh + cham, z),
        new(cx + hw - cham, cy - hh,        z),
        new(cx - hw + cham, cy - hh,        z),
        new(cx - hw,        cy - hh + cham, z),
        new(cx - hw,        cy + hh - cham, z)
    ];

    private static void EmitLoftedOctagon(
        Action<GeometryElement> emit, string mat,
        double z0, double halfW0, double halfH0, double cham0,
        double z1, double halfW1, double halfH1, double cham1,
        double cx, double cy, double uvScale)
    {
        var r0 = BuildOctagonRing(z0, halfW0, halfH0, cham0, cx, cy);
        var r1 = BuildOctagonRing(z1, halfW1, halfH1, cham1, cx, cy);
        double uSpan = (z1 - z0) * uvScale;
        double vAcc = 0.0;
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            double segLen = (r0[next] - r0[i]).Length * uvScale;
            emit(new QuadElement
            {
                Material = mat,
                P1 = r0[i], P2 = r1[i], P3 = r1[next], P4 = r0[next],
                HasExplicitUv = true,
                Uv1 = new(0, vAcc),
                Uv2 = new(uSpan, vAcc),
                Uv3 = new(uSpan, vAcc + segLen),
                Uv4 = new(0, vAcc + segLen)
            });
            vAcc += segLen;
        }
    }

    private static void EmitOctagonCap(
        Action<GeometryElement> emit, string mat,
        double z, double hw, double hh, double cham, double cx, double cy, bool faceForward)
    {
        var r = BuildOctagonRing(z, hw, hh, cham, cx, cy);
        var center = new Vec3(cx, cy, z);
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            emit(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = faceForward ? r[next] : r[i],
                P3 = faceForward ? r[i] : r[next],
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = new(0.5 + (r[next].X - cx) * 0.8, 0.5 + (r[next].Y - cy) * 0.8),
                Uv3 = new(0.5 + (r[i].X - cx) * 0.8, 0.5 + (r[i].Y - cy) * 0.8)
            });
        }
    }

    private static void EmitLoftedTrapezoidBlock(
        Action<GeometryElement> emit, string mat,
        double zBack, double zFront, double yBot, double yTop,
        double halfWBot, double halfWTop, double zTopBack, double zTopFront,
        double cx, double uvScale)
    {
        Vec3 bbl = new(cx - halfWBot, yBot, zBack);
        Vec3 bbr = new(cx + halfWBot, yBot, zBack);
        Vec3 bfr = new(cx + halfWBot, yBot, zFront);
        Vec3 bfl = new(cx - halfWBot, yBot, zFront);

        Vec3 tbl = new(cx - halfWTop, yTop, zTopBack);
        Vec3 tbr = new(cx + halfWTop, yTop, zTopBack);
        Vec3 tfr = new(cx + halfWTop, yTop, zTopFront);
        Vec3 tfl = new(cx - halfWTop, yTop, zTopFront);

        void Quad(Vec3 a, Vec3 b, Vec3 c, Vec3 d)
        {
            double u = (b - a).Length * uvScale;
            double v = (d - a).Length * uvScale;
            emit(new QuadElement { Material = mat, P1 = a, P2 = b, P3 = c, P4 = d, HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(u, 0), Uv3 = new(u, v), Uv4 = new(0, v) });
        }

        Quad(tbl, tfl, tfr, tbr); // Top roof
        Quad(bbl, tbl, tbr, bbr); // Rear slope
        Quad(bfr, tfr, tfl, bfl); // Front slope
        Quad(bfl, tfl, tbl, bbl); // Left slope
        Quad(bbr, tbr, tfr, bfr); // Right slope
    }
}
